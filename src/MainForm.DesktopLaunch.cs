using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace RobloxMultiHub
{
    // Use the same 4-slot pages as the layout editor. Gaps never renumber
    // desktops and the left-hand search/selection does not affect a group.
    internal sealed class DesktopLaunchGroup
    {
        internal readonly int Number;
        internal readonly List<Account> Members = new List<Account>();
        internal int Missing;

        DesktopLaunchGroup(int number) { Number = number; }

        internal static List<DesktopLaunchGroup> Read(IList<string> slots, IEnumerable<Account> accounts)
        {
            var groups = new List<DesktopLaunchGroup>();
            var byId = new Dictionary<string, Account>(StringComparer.Ordinal);
            foreach (Account account in accounts)
                if (account != null && !String.IsNullOrEmpty(account.Id) && !byId.ContainsKey(account.Id))
                    byId.Add(account.Id, account);
            var seen = new HashSet<string>(StringComparer.Ordinal);
            for (int start = 0; start < slots.Count; start += DesktopGrid.Capacity)
            {
                var group = new DesktopLaunchGroup(DesktopGrid.Page(start) + 1);
                for (int i = start; i < Math.Min(start + DesktopGrid.Capacity, slots.Count); i++)
                {
                    string id = slots[i];
                    if (String.IsNullOrEmpty(id) || !seen.Add(id)) continue;
                    Account found;
                    if (byId.TryGetValue(id, out found)) group.Members.Add(found);
                    else group.Missing++;
                }
                if (group.Members.Count + group.Missing > 0) groups.Add(group);
            }
            return groups;
        }

        internal List<Account> Ready(HashSet<string> running)
        {
            return Members.Where(a => !running.Contains(a.Id)).ToList();
        }

        internal bool SameAs(DesktopLaunchGroup other)
        {
            return other != null && Number == other.Number && Missing == other.Missing &&
                   Members.SequenceEqual(other.Members);
        }

        public override string ToString()
        {
            return "Desktop " + Number + "   (" + Members.Count + (Members.Count == 1 ? " account)" : " accounts)");
        }
    }

    public partial class MainForm
    {
        DarkCombo cbLaunchDesktop;
        RoundButton btnLaunchDesktop, btnEditLaunchGroups;
        Label lblDesktopLaunchInfo;
        bool updatingDesktopPicker;
        int launchingDesktop;

        Label desktopSummary;

        void ShowDesktopLaunch(int displayedDesktopNumber)
        {
            ShowPage("Launch");
            if (launching || cbLaunchDesktop == null) return;
            RefreshDesktopPicker();
            if (cbLaunchDesktop.Enabled)
                cbLaunchDesktop.SelectedIndex = cbLaunchDesktop.Items.Cast<DesktopLaunchGroup>().ToList()
                    .FindIndex(group => group.Number == displayedDesktopNumber);
            pages["Launch"].AutoScrollPosition = Point.Empty;
        }

        void BuildDesktopLaunch(Panel board)
        {
            var card = new RoundPanel { Tag = "preview", Radius = 12 };
            LaunchItem(board, card, 0, 42, LaunchWidth, 144, StretchAcross);
            var heading = LaunchLabel("Launch by desktop", "", Theme.Section);
            LaunchItem(card, heading, 14, 9, 179, 24);
            desktopSummary = LaunchLabel("", "muted", Theme.Base);
            desktopSummary.TextAlign = ContentAlignment.MiddleRight;
            LaunchItem(card, desktopSummary, 196, 9, 346, 24, StretchAcross);
            cbLaunchDesktop = new DarkCombo { AccessibleName = "Saved desktop group" };
            cbLaunchDesktop.SelectedIndexChanged += delegate { if (!updatingDesktopPicker) UpdateDesktopLaunchInfo(); };
            btnLaunchDesktop = Ui.Btn("Launch desktop", 161, delegate { LaunchDesktopGroup(); }, "primary");
            btnEditLaunchGroups = Ui.Btn("Edit groups", 106, delegate {
                EditDesktopGroups();
                RefreshDesktopPicker();
            }, "");
            btnEditLaunchGroups.Glyph = "Edit";
            Ui.Tips.SetToolTip(cbLaunchDesktop, "Saved desktop assignments stay separate from manual selections and filters.");
            Ui.Tips.SetToolTip(btnEditLaunchGroups, "Assign accounts to desktop slots or edit existing groups.");
            LaunchItem(card, cbLaunchDesktop, 14, 43, 243, 28, StretchAcross);
            LaunchItem(card, btnEditLaunchGroups, 266, 41, 106, 32, PinRight);
            LaunchItem(card, btnLaunchDesktop, 381, 41, 161, 32, PinRight);
            lblDesktopLaunchInfo = new DesktopSlotsLabel { AutoSize = false, UseMnemonic = false, Tag = "muted" };
            LaunchItem(card, lblDesktopLaunchInfo, 14, 84, 528, 48, StretchAcross);
            RefreshDesktopPicker();
        }

        // Keep the four positions visible even when a member is missing. Text
        // supplies the complete, untruncated summary for assistive technologies.
        sealed class DesktopSlotsLabel : Label
        {
            readonly string[] names = new string[DesktopGrid.Capacity];
            readonly string[] states = new string[DesktopGrid.Capacity];
            bool hasGroup;

            internal DesktopSlotsLabel()
            {
                SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint |
                    ControlStyles.AllPaintingInWmPaint | ControlStyles.ResizeRedraw, true);
            }

            internal void Display(DesktopLaunchGroup group, HashSet<string> running)
            {
                bool changed = hasGroup != (group != null);
                hasGroup = group != null;
                if (hasGroup)
                {
                    var slots = Store.Settings.DesktopSlots;
                    for (int i = 0; i < names.Length; i++)
                    {
                        int index = (group.Number - 1) * DesktopGrid.Capacity + i;
                        string id = index < slots.Count ? slots[index] : null;
                        if (!string.IsNullOrEmpty(id) && slots.IndexOf(id) != index) id = null;
                        var account = !string.IsNullOrEmpty(id) ? group.Members.FirstOrDefault(a => a.Id == id) : null;
                        string name = account != null ? AppState.Name(account) : "Slot " + (i + 1);
                        string state = account == null ? (string.IsNullOrEmpty(id) ? "Empty" : "Unavailable")
                            : running.Contains(id) ? "Running" : "Ready";
                        if (names[i] != name || states[i] != state) changed = true;
                        names[i] = name;
                        states[i] = state;
                    }
                }
                if (changed) Invalidate();
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                if (!hasGroup)
                {
                    TextRenderer.DrawText(e.Graphics, Text, Theme.Base, ClientRectangle, Theme.Muted,
                        TextFormatFlags.VerticalCenter | TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
                    return;
                }
                var g = e.Graphics;
                g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                int gap = Math.Max(5, Height / 7), pad = Math.Max(6, Height / 5);
                var flags = TextFormatFlags.NoPadding | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine
                    | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix;
                for (int i = 0; i < names.Length; i++)
                {
                    int x = i * (Width + gap) / names.Length;
                    int width = (i + 1) * (Width + gap) / names.Length - x - gap;
                    if (width < pad * 3 || Height < 24) continue;
                    bool running = states[i] == "Running", empty = states[i] == "Empty";
                    Color stateColor = running ? Theme.Good : empty ? Theme.Muted :
                        states[i] == "Unavailable" ? Theme.Warn : Theme.Link;
                    using (var path = Shapes.Round(new Rectangle(x, 0, width - 1, Height - 1), 7))
                    using (var fill = new SolidBrush(Theme.Panel))
                    using (var pen = new Pen(empty ? Theme.Border : Tint.Mix(Theme.Panel, stateColor, .32f)))
                    {
                        if (empty) pen.DashStyle = System.Drawing.Drawing2D.DashStyle.Dash;
                        g.FillPath(fill, path);
                        g.DrawPath(pen, path);
                    }
                    TextRenderer.DrawText(g, names[i], Theme.Bold, new Rectangle(x + pad, 2, width - 2 * pad, Height / 2),
                        empty ? Theme.Muted : Theme.Text, flags);
                    int dot = Math.Max(5, Height / 8);
                    using (var fill = new SolidBrush(stateColor))
                        g.FillEllipse(fill, x + pad, Height * 3 / 4 - dot / 2 - 2, dot, dot);
                    TextRenderer.DrawText(g, Lang.T(states[i]), Theme.Small,
                        new Rectangle(x + pad + dot + 5, Height / 2 - 2, width - 2 * pad - dot - 5, Height / 2),
                        running ? Theme.Good : Theme.Muted, flags);
                }
            }
        }

        void RefreshDesktopPicker()
        {
            if (cbLaunchDesktop == null || cbLaunchDesktop.IsDisposed || updatingDesktopPicker) return;
            var groups = DesktopLaunchGroup.Read(Store.Settings.DesktopSlots, Store.Accounts);
            var current = cbLaunchDesktop.SelectedItem as DesktopLaunchGroup;
            bool same = groups.Count == cbLaunchDesktop.Items.Count && groups.Count > 0;
            for (int i = 0; same && i < groups.Count; i++)
                same = groups[i].SameAs(cbLaunchDesktop.Items[i] as DesktopLaunchGroup);
            if (groups.Count == 0 && cbLaunchDesktop.Items.Count == 1 && cbLaunchDesktop.Items[0] is string) same = true;
            if (!same)
            {
                updatingDesktopPicker = true;
                cbLaunchDesktop.BeginUpdate();
                try
                {
                    cbLaunchDesktop.Items.Clear();
                    foreach (var group in groups) cbLaunchDesktop.Items.Add(group);
                    if (groups.Count == 0)
                    {
                        cbLaunchDesktop.Items.Add("No desktop groups");
                        cbLaunchDesktop.SelectedIndex = 0;
                    }
                    else
                    {
                        int keep = current == null ? groups.FindIndex(g => g.Members.Count > 0)
                                                   : groups.FindIndex(g => g.Number == current.Number);
                        cbLaunchDesktop.SelectedIndex = current == null ? Math.Max(0, keep) : keep;
                    }
                }
                finally { cbLaunchDesktop.EndUpdate(); updatingDesktopPicker = false; }
            }
            UpdateDesktopLaunchInfo();
        }

        void UpdateDesktopLaunchInfo()
        {
            if (lblDesktopLaunchInfo == null || lblDesktopLaunchInfo.IsDisposed) return;
            var group = cbLaunchDesktop.SelectedItem as DesktopLaunchGroup;
            cbLaunchDesktop.Enabled = !launching && cbLaunchDesktop.Items.Count > 0 && cbLaunchDesktop.Items[0] is DesktopLaunchGroup;
            btnEditLaunchGroups.Enabled = !launching && !desktopEditorOpen;
            bool canStop = launchingDesktop > 0 && launchCts != null;
            btnLaunchDesktop.Text = canStop ? "Stop queue" : group == null ? "Launch desktop" : "Launch Desktop " + group.Number;
            string actionHint = canStop ? "Stop the queue after the current account."
                : "Launch this desktop in slot order using the destination below. Accounts already running are skipped.";
            if (Ui.Tips.GetToolTip(btnLaunchDesktop) != actionHint) Ui.Tips.SetToolTip(btnLaunchDesktop, actionHint);
            btnLaunchDesktop.Enabled = canStop ? !launchCts.IsCancellationRequested
                : !launching && !watcherBusy && group != null && group.Members.Any(a => !runningIds.Contains(a.Id));
            string message, headline = "";
            if (group == null)
                message = Store.Accounts.Count == 0 ? "Add an account on the left, then use Edit groups to assign its desktop."
                    : cbLaunchDesktop.Enabled ? "Choose a desktop to see its accounts." : "Use Edit groups to assign saved accounts before launch.";
            else
            {
                var ready = group.Ready(runningIds);
                int running = group.Members.Count - ready.Count;
                string counts = ready.Count + " ready";
                if (running > 0) counts += "   |   " + running + " already running";
                if (group.Missing > 0) counts += "   |   " + group.Missing + " unavailable";
                if (!Store.Settings.Layout.UseDesktopGrid) counts += "   |   Auto-arrange is off";
                if (watcherBusy && !launching) counts += "   |   Waiting for watcher";
                if (launchingDesktop > 0) counts = "Launching Desktop " + launchingDesktop + "   |   " + counts;
                headline = counts.Replace("already running", "running").Replace("   |   ", "  ·  ");
                var names = group.Members.Select(a => AppState.Name(a) + (runningIds.Contains(a.Id) ? " (running)" : ""));
                message = counts + Environment.NewLine + (group.Members.Count == 0
                    ? "Use Edit groups to replace unavailable accounts." : String.Join(", ", names));
            }
            btnLaunchDesktop.Kind = canStop ? "danger" : "primary";
            btnLaunchDesktop.Glyph = canStop ? "" : "Launch";
            if (desktopSummary.Text != headline)
            {
                desktopSummary.Text = headline;
                Ui.Tips.SetToolTip(desktopSummary, headline);
            }
            ((DesktopSlotsLabel)lblDesktopLaunchInfo).Display(group, runningIds);
            if (lblDesktopLaunchInfo.Text != message)
            {
                lblDesktopLaunchInfo.Text = message;
                Ui.Tips.SetToolTip(lblDesktopLaunchInfo, message);
            }
        }

        void LaunchDesktopGroup()
        {
            if (launchingDesktop > 0 && launchCts != null) { StopLaunch(); UpdateDesktopLaunchInfo(); return; }
            if (launching || watcherBusy || desktopEditorOpen) return;
            var chosen = cbLaunchDesktop.SelectedItem as DesktopLaunchGroup;
            RebuildRunningIds();
            RefreshDesktopPicker();
            var group = cbLaunchDesktop.SelectedItem as DesktopLaunchGroup;
            if (chosen == null || !chosen.SameAs(group))
            {
                AddLog("Desktop assignments changed. Review the group before launching.");
                return;
            }
            List<Account> queue = group.Ready(runningIds);
            if (queue.Count == 0) { AddLog("No accounts to start on Desktop " + group.Number + "."); return; }
            AddLog("Desktop " + group.Number + " - queued " + GridCount(queue.Count, "account") + " in slot order.");
            StartLaunch(queue, group.Number);
        }

        bool StillQueuedForDesktop(Account account)
        {
            if (launchingDesktop == 0) return true;
            int index = Store.Settings.DesktopSlots.IndexOf(account.Id);
            if (!Store.Accounts.Contains(account) || index < 0 || DesktopGrid.Page(index) + 1 != launchingDesktop)
            {
                AddLog("Skipped an account that is no longer assigned to Desktop " + launchingDesktop + ".");
                return false;
            }
            if (!Launcher.Instances.Any(i => i.Account.Id == account.Id && Launcher.IsAlive(i.Pid))) return true;
            AddLog(AppState.Name(account) + " is already running. Skipped.");
            return false;
        }
    }
}
