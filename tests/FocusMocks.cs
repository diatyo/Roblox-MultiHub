// RunFocusTests.bat compiles this file with src/AntiAfk.cs and no other app sources.
// All handles, process ids, desktop ids and input functions are in-memory fakes.
using System;
using System.Collections.Generic;
using System.Linq;

namespace RobloxMultiHub
{
    internal static class FocusMocks
    {
        internal static readonly Guid One = Guid.NewGuid(), Two = Guid.NewGuid(), Three = Guid.NewGuid();
        internal static bool FailOpen, CloseOne;
        internal static readonly Dictionary<int, Guid> Places = new Dictionary<int, Guid>();
        internal static readonly HashSet<int> Minimized = new HashSet<int>();
        internal static readonly List<int> Visits = new List<int>();
        internal static readonly List<Guid> Transitions = new List<Guid>();
        internal static readonly List<string> Errors = new List<string>();
        internal static readonly List<WinInfo> Windows = new List<WinInfo>();
        internal static Guid Current;
        internal static int Foreground, Original, Restores;

        internal static void Switch(Guid target)
        {
            if (target == Current) return;
            if (target != One && target != Two && target != Three) throw new Exception("Unknown desktop");
            Transitions.Add(target);
            Current = target;
            Foreground = 0;
            if (CloseOne && target == Two) Places.Remove(6);
        }

        internal static void Focus(int handle)
        {
            if (!Places.ContainsKey(handle) || handle == 99 || handle == 98)
                throw new Exception("Invalid or unmanaged client received focus.");
            Switch(Places[handle]);
            if (handle == Original && Foreground != Original) Restores++;
            Foreground = handle;
        }

        static void Check(bool ok, string message)
        {
            if (!ok) throw new Exception(message);
        }

        static void Run(string name, int fg, int[] minimized, bool moved, params int[] expected)
        {
            Places.Clear(); Minimized.Clear(); Windows.Clear(); Visits.Clear();
            Errors.Clear(); Transitions.Clear(); Restores = 0;
            Store.Settings.DesktopSlots.Clear();
            for (int h=1; h<=8; ++h)
            {
                Places[h] = h <= 4 ? One : Two;
                Store.Settings.DesktopSlots.Add("slot" + h);
            }
            if (moved) { Places[4] = Two; Places[5] = One; }
            Places[77] = Places[99] = One;  // Unrelated foreground app and unmanaged client.
            Original = Foreground = fg;
            Current = Places[fg];
            Guid start = Current;
            Minimized.UnionWith(minimized);

            // Deliberately interleave desktops, reverse slot order, and include a closed window,
            // an untracked client, and a process without a window.
            foreach (int h in new[] {8, 4, 99, 5, 1, 98, 7, 3, 6, 2, 0})
                Windows.Add(new WinInfo { Hwnd=(IntPtr)h, Pid=h, HasWindow=h!=0,
                    AccountId="slot"+h, Minimized=Minimized.Contains(h) });

            int count = AntiAfk.Pulse(delegate(string message) { Console.WriteLine(message); })
                               .GetAwaiter().GetResult();
            Console.WriteLine(name + " visited " + string.Join(",", Visits) + " | desktops " +
                string.Join("->", new[] {start}.Concat(Transitions).Select(d => d == One ? "1" : "2")));
            Check(Errors.Count == 0, string.Join(" / ", Errors));
            Check(count == expected.Length && Visits.SequenceEqual(expected), name + " wrong visits");
            Check(Transitions.SequenceEqual(new[] { start == One ? Two : One, start }),
                  name + " switched away early or too often");
            Check(Current == start && Foreground == Original && Restores == 1,
                  name + " failed to restore the initial foreground exactly once");
            Check(Minimized.SetEquals(minimized), name + " changed minimized states");
        }

        static void Additional()
        {
            Visits.Clear(); Transitions.Clear(); Errors.Clear(); Restores = 0;
            Places[4] = One; Places[5] = Two;
            Current = One; Original = Foreground = 1;
            Windows.Add(new WinInfo { Hwnd=(IntPtr)9, Pid=9, HasWindow=true, AccountId="slot9" });
            Places[9] = Three;
            CloseOne = true;
            var pass = AntiAfk.Pulse(Console.WriteLine);
            Check(AntiAfk.Busy && AntiAfk.Pulse(Console.WriteLine).Result == 0, "Second pass must not interleave");
            pass.GetAwaiter().GetResult();
            Check(!AntiAfk.Busy && Errors.Count==0 && Restores==1 && Foreground==1,"cleanup");
            Check(Transitions.SequenceEqual(new[]{Two,Three,One}),"Third desktop");
            Check(Visits.SequenceEqual(new[]{2,3,4,5,7,8,9}),"Closed window");
            Console.WriteLine("PASS 1->2->3->1, closing a client mid-pass, concurrent tick");
            Visits.Clear(); Transitions.Clear(); Errors.Clear(); Restores = 0;
            Windows.RemoveAll(w=>w.Pid!=1 && w.Pid!=2 && w.Pid!=5 && w.Pid!=7);
            CloseOne = false; FailOpen = true;
            AntiAfk.Pulse(Console.WriteLine).GetAwaiter().GetResult();
            Check(Transitions.SequenceEqual(new[]{Two,One}) && Visits.SequenceEqual(new[]{2,5,7}),"Order without shell");
            Check(!AntiAfk.Busy && Errors.Count==0 && Restores==1, "Fallback cleanup");
            Windows.Clear(); FailOpen = false;
            Check(AntiAfk.Pulse(Console.WriteLine).Result==0 && !AntiAfk.Busy && Restores==1,"Empty pass");
            Console.WriteLine("PASS saved-slot fallback and no windows");
        }
        static int Main()
        {
            try
            {
                Run("Start at 1", 1, new[] {2,5,6,7,8}, false, 2,3,4,5,6,7,8);
                Run("Start at 2", 5, new[] {1,4,7}, false, 6,7,8,1,2,3,4);
                Run("Moved windows, external foreground", 77, new int[0], true, 1,2,3,5,4,6,7,8);
                Additional();
                Console.WriteLine("PASS focus order, desktop switches, filtering, minimization and restore");
                return 0;
            }
            catch (Exception ex) { Console.Error.WriteLine(ex); return 1; }
        }
    }

    internal sealed class WindowsDesktops : IDisposable
    {
        public List<Guid> GetIds() {
            if (FocusMocks.FailOpen) throw new InvalidOperationException("Simulated shell unavailable");
            return new List<Guid> { FocusMocks.One, FocusMocks.Two, FocusMocks.Three };
        }
        public Guid CurrentId() { return FocusMocks.Current; }
        public Guid DesktopOf(IntPtr hwnd)
        {
            Guid id;
            return FocusMocks.Places.TryGetValue((int)hwnd, out id) ? id : Guid.Empty;
        }
        public void SwitchTo(Guid id) { FocusMocks.Switch(id); }
        public void Dispose() {}
    }
    internal static class DesktopGrid
    {
        internal static bool OnAllDesktops(Guid id) { return false; }
        internal static int Page(int index) { return index / 4; }
    }
    internal class WinInfo
    {
        public IntPtr Hwnd;
        public int Pid;
        public bool HasWindow, Minimized;
        public string AccountId;
    }
    internal static class WindowLayout
    {
        public static List<WinInfo> FindRobloxWindows() { return FocusMocks.Windows.ToList(); }
    }
    internal class Account { public string Id; }
    internal class Instance { public Account Account; }
    internal static class Launcher
    {
        public static Instance FindInstance(int pid)
        {
            if (pid == 99) return null;
            return new Instance { Account = new Account { Id = "slot"+pid } };
        }
    }
    internal static class AppState { public static string Name(Account a) { return a.Id; } }
    internal sealed class LayoutSettings { public bool UseDesktopGrid = true; }
    internal class AppSettings
    {
        public LayoutSettings Layout = new LayoutSettings();
        public List<string> DesktopSlots = new List<string>();
        public string AntiAfkAction = "Space";
        public bool AntiAfk = true;
    }
    internal static class Store { public static AppSettings Settings = new AppSettings(); }
    internal static class Log
    {
        public static void Error(string label, Exception e) { FocusMocks.Errors.Add(label + " " + e); }
        public static void Write(string message) { Console.WriteLine(message); }
    }
    internal static class Native
    {
        public const int SW_RESTORE=9, SW_MINIMIZE=6, SW_SHOWMINNOACTIVE=7;
        public const uint KEYEVENTF_KEYUP=2, MOUSEEVENTF_MOVE=1;
        public struct POINT { public int X,Y; }
        public struct RECT { public int Left,Top,Right,Bottom,Width,Height; }
        public static bool IsWindow(IntPtr h) { return FocusMocks.Places.ContainsKey((int)h); }
        public static bool IsIconic(IntPtr h) { return FocusMocks.Minimized.Contains((int)h); }
        public static uint GetWindowThreadProcessId(IntPtr h, out uint pid)
        {
            pid = IsWindow(h) ? (uint)h.ToInt32() : 0u;
            return pid;
        }
        public static IntPtr GetForegroundWindow() { return (IntPtr)FocusMocks.Foreground; }
        public static bool ForceForeground(IntPtr h) { FocusMocks.Focus((int)h); return true; }
        public static bool ShowWindow(IntPtr h, int mode)
        {
            int i = (int)h;
            if (mode == SW_RESTORE) { FocusMocks.Minimized.Remove(i); FocusMocks.Focus(i); }
            else if (mode == SW_SHOWMINNOACTIVE) FocusMocks.Minimized.Add(i);
            else if (mode == SW_MINIMIZE)
            {
                FocusMocks.Minimized.Add(i);
                if (FocusMocks.Foreground == i) FocusMocks.Focus(FocusMocks.Original);
            }
            else throw new Exception("Unexpected show mode");
            return true;
        }
        public static void keybd_event(byte vk, byte scan, uint flags, UIntPtr extra)
        {
            if (flags == 0) FocusMocks.Visits.Add(FocusMocks.Foreground);
        }
        public static bool GetCursorPos(out POINT p) { p = new POINT(); return false; }
        public static bool GetWindowRect(IntPtr h, out RECT r) { r = new RECT(); return false; }
        public static bool SetCursorPos(int x, int y) { throw new Exception("Unexpected mouse"); }
        public static void mouse_event(uint f, int x, int y, uint d, UIntPtr e) { throw new Exception("Unexpected mouse"); }
    }
}
