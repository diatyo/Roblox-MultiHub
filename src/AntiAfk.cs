using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace RobloxMultiHub
{
    // Keeps accounts from being kicked for idling (Roblox kicks after about 20 minutes without input).
    // Every X minutes each Roblox window started by this app is brought to the front for a fraction of a
    // second, gets a small input (exactly like your own mouse / keyboard), and the window you were using is
    // put back. "Mouse nudge" is the default: it resets the idle timer without moving your character, so it
    // does not interrupt things like auto-hatch. "Jump" presses Space (older behaviour).
    public static class AntiAfk
    {
        public const int DefaultMin = 12;
        internal static bool Busy { get; private set; }

        public static readonly string[] ActionNames = new string[]
        {
            "Mouse nudge  (no gameplay effect - recommended)",
            "Jump  (press Space)",
            "Zoom camera  (press I then O)"
        };
        public static readonly string[] ActionIds = new string[] { "Nudge", "Space", "Zoom" };

        public static async Task<int> Pulse(Action<string> log)
        {
            if (Busy) return 0;
            Busy = true;
            int n = 0;
            IntPtr fg = Native.GetForegroundWindow();
            Guid home = Guid.Empty;
            WindowsDesktops desktops = null;
            var minimizeLater = new List<WinInfo>();
            try
            {
                var targets = WindowLayout.FindRobloxWindows()
                    .Where(w => w.HasWindow && w.Hwnd != fg && Launcher.FindInstance(w.Pid) != null).ToList();
                if (targets.Count == 0) return 0;

                // Process order can alternate between desktops. Snapshot the actual
                // Windows groups first, using the saved slots only for ordering.
                List<Guid> order = new List<Guid> { Guid.Empty };
                if (Store.Settings.Layout.UseDesktopGrid)
                {
                    var slots = Store.Settings.DesktopSlots;
                    targets = targets.OrderBy(w =>
                    {
                        int slot = string.IsNullOrEmpty(w.AccountId) ? -1 : slots.IndexOf(w.AccountId);
                        return slot < 0 ? int.MaxValue : slot;
                    }).ToList();
                    desktops = OpenDesktops(log, out order);
                    home = order[0];
                }
                var groups = targets.ToLookup(w => DesktopFor(desktops, w, home));
                foreach (Guid id in order)
                {
                    if (!groups[id].Any(w => StillOpen(w) && DesktopFor(desktops, w, home) == id)) continue;
                    if (desktops != null && desktops.CurrentId() != id)
                    {
                        desktops.SwitchTo(id);
                        for (int wait = 0; wait < 10 && desktops.CurrentId() != id; wait++)
                            await Task.Delay(30);
                    }
                    foreach (WinInfo w in groups[id])
                    {
                        // A moved window must not take us back to a previous desktop.
                        if (desktops != null && desktops.CurrentId() != id) break;
                        Instance inst = Launcher.FindInstance(w.Pid);
                        if (inst == null || !StillOpen(w) || DesktopFor(desktops, w, home) != id) continue;
                        if (Native.IsIconic(w.Hwnd))
                        {
                            minimizeLater.Add(w);
                            Native.ShowWindow(w.Hwnd, Native.SW_RESTORE);
                        }
                        if (await FocusPoke(w.Hwnd)) n++;
                        else log("Anti-AFK: could not keep focus on " + AppState.Name(inst.Account) + ".");
                        await Task.Delay(50);
                    }
                }
            }
            catch (Exception ex) { Log.Error("AntiAfk", ex); }
            finally
            {
                try { RestoreFocus(desktops, home, fg, minimizeLater); }
                finally
                {
                    Busy = false;
                    if (desktops != null) desktops.Dispose();
                }
            }
            return n;
        }

        static WindowsDesktops OpenDesktops(Action<string> log, out List<Guid> order)
        {
            WindowsDesktops desktops = null;
            try
            {
                desktops = new WindowsDesktops();
                Guid current = desktops.CurrentId();
                order = desktops.GetIds();
                if (current == Guid.Empty || !order.Remove(current))
                    throw new InvalidOperationException("The active desktop changed.");
                order.Insert(0, current);
                return desktops;
            }
            catch (Exception ex)
            {
                if (desktops != null) desktops.Dispose();
                log("Anti-AFK: using saved slot order. " + ex.Message);
                order = new List<Guid> { Guid.Empty };
                return null;
            }
        }

        static void RestoreFocus(WindowsDesktops desktops, Guid home, IntPtr fg, List<WinInfo> minimizeLater)
        {
            try
            {
                if (desktops != null && desktops.CurrentId() != home) desktops.SwitchTo(home);
            }
            catch (Exception ex) { Log.Error("AntiAfk return to desktop", ex); }
            if (fg != IntPtr.Zero && Native.IsWindow(fg) && Native.GetForegroundWindow() != fg)
                Native.ForceForeground(fg);
            // Minimizing a focused window immediately lets Windows pick another
            // foreground window, possibly on a different desktop.
            foreach (WinInfo w in minimizeLater)
                if (StillOpen(w)) Native.ShowWindow(w.Hwnd, Native.SW_SHOWMINNOACTIVE);
        }

        static bool StillOpen(WinInfo window)
        {
            uint pid;
            return Native.GetWindowThreadProcessId(window.Hwnd, out pid) != 0 && pid == (uint)window.Pid;
        }

        static Guid DesktopFor(WindowsDesktops desktops, WinInfo w, Guid home)
        {
            if (desktops == null) return Guid.Empty;
            try
            {
                Guid id = desktops.DesktopOf(w.Hwnd);
                return DesktopGrid.OnAllDesktops(id) ? home : id;
            }
            catch (System.Runtime.InteropServices.COMException) { return Guid.Empty; } // closed or not registered yet
        }

        static async Task<bool> FocusPoke(IntPtr h)
        {
            if (!Native.IsWindow(h)) return false;
            if (!Native.ForceForeground(h))
            {
                await Task.Delay(100);
                if (!Native.ForceForeground(h)) return false;
            }
            await Task.Delay(120);                          // let Roblox notice it has the focus
            if (Native.GetForegroundWindow() != h) return false;
            await DoAction(h);
            await Task.Delay(80);
            return true;
        }

        static async Task DoAction(IntPtr h)
        {
            string act = Store.Settings.AntiAfkAction ?? "Nudge";
            if (act == "Space")
            {
                await Key(0x20, 0x39);                      // Space = jump
            }
            else if (act == "Zoom")
            {
                await Key(0x49, 0x17);                      // I = zoom in
                await Task.Delay(60);
                await Key(0x4F, 0x18);                      // O = zoom out (back to where it was)
            }
            else
            {
                // Mouse nudge. Roblox only sees mouse movement that happens OVER its own window, so first move
                // the cursor to the middle of this window (the old code nudged wherever the cursor happened to
                // be, which did nothing unless it was already on top of the window), nudge a few pixels, then
                // put the cursor back where you had it. No character movement, so auto-hatch / auto-farm keeps
                // running.
                Native.POINT orig;
                bool haveOrig = Native.GetCursorPos(out orig);
                Native.RECT r;
                if (Native.GetWindowRect(h, out r) && r.Width > 20 && r.Height > 20)
                {
                    int cx = (r.Left + r.Right) / 2;
                    int cy = (r.Top + r.Bottom) / 2;
                    Native.SetCursorPos(cx, cy);
                    await Task.Delay(30);
                    Native.mouse_event(Native.MOUSEEVENTF_MOVE, 4, 2, 0, UIntPtr.Zero);
                    await Task.Delay(40);
                    Native.mouse_event(Native.MOUSEEVENTF_MOVE, -4, -2, 0, UIntPtr.Zero);
                    await Task.Delay(20);
                    if (haveOrig) Native.SetCursorPos(orig.X, orig.Y);   // restore your cursor
                }
                else
                {
                    // fallback if the window rectangle is unavailable: plain relative nudge
                    Native.mouse_event(Native.MOUSEEVENTF_MOVE, 4, 0, 0, UIntPtr.Zero);
                    await Task.Delay(40);
                    Native.mouse_event(Native.MOUSEEVENTF_MOVE, -4, 0, 0, UIntPtr.Zero);
                }
            }
        }

        static async Task Key(byte vk, byte scan)
        {
            Native.keybd_event(vk, scan, 0, UIntPtr.Zero);
            await Task.Delay(70);
            Native.keybd_event(vk, scan, Native.KEYEVENTF_KEYUP, UIntPtr.Zero);
        }
    }
}
