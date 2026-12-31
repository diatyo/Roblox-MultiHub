using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace RobloxMultiHub
{
    public partial class MainForm
    {
        CheckBox chkDesktopGrid;
        Label lblDesktopStatus;
        HashSet<string> desktopWindows;
        DateTime desktopDue = DateTime.MaxValue;
        int desktopAttempts;
        bool arrangingDesktops;
        bool desktopEditorOpen;
        int previewFirst;
        Panel previewNav;
        RoundButton previewBack, previewNext, resetDesktopButton;
        Label previewCounter;

        void BuildDesktopControls(PageBuilder p, LayoutSettings layout)
        {
            previewFirst = 0;
            chkDesktopGrid = Ui.Chk("Auto-arrange 4 windows per desktop (2 × 2)", layout.UseDesktopGrid, null);
            p.Opt("", "Use Desktop 1, 2, 3 and so on in Win+Tab order. Use Assign accounts to choose positions before launch. "
                + "Each account keeps its slot when closed. Relaunch the account to fill its slot again. "
                + "MultiHub creates missing desktops, but never deletes them. Pinned and excluded windows stay outside the grid. "
                + "Turn this off for a single desktop and choose the layout on the Display tab.", chkDesktopGrid);
            lblDesktopStatus = Ui.Lbl("", "muted");
            lblDesktopStatus.AutoSize = false;
            lblDesktopStatus.Size = new Size(525, 34);
            lblDesktopStatus.AutoEllipsis = true;
            lblDesktopStatus.TextAlign = ContentAlignment.MiddleLeft;
        }

        void PreviewNavigation(PageBuilder p)
        {
            previewNav = new BufferedPanel { Tag = "card", Size = new Size(PageW - 2 * PageBuilder.PadX, 32) };
            previewCounter = Ui.Lbl("", "muted");
            previewCounter.AutoSize = false;
            previewCounter.TextAlign = ContentAlignment.MiddleLeft;
            previewCounter.AutoEllipsis = true;
            previewBack = Ui.Btn("Previous", 80, delegate { previewFirst -= 2; UpdatePreviewNavigation(); }, "");
            previewNext = Ui.Btn("Next", 70, delegate { previewFirst += 2; UpdatePreviewNavigation(); }, "");
            resetDesktopButton = Ui.Btn("Reset groups", 108, delegate { ResetDesktopGroups(); }, "quiet");
            Ui.Tips.SetToolTip(resetDesktopButton, "Clear assignments and group open windows in list order.");
            previewNav.Controls.AddRange(new Control[] {previewCounter, previewBack, previewNext, resetDesktopButton});
            previewNav.Resize += delegate { FitPreviewNavigation(); };
            p.Add(previewNav);
        }

        void FitPreviewNavigation()
        {
            int edge = previewNav.ClientSize.Width;
            resetDesktopButton.Left = edge - resetDesktopButton.Width;
            previewNext.Left = resetDesktopButton.Left - 10 - previewNext.Width;
            previewBack.Left = previewNext.Left - 6 - previewBack.Width;
            int limit = previewBack.Visible ? previewBack.Left : resetDesktopButton.Visible ? resetDesktopButton.Left : edge;
            previewCounter.SetBounds(0, 0, Math.Max(1, limit - 8), previewNav.Height);
        }

        void ResizeOverview(Panel host)
        {
            int margin = previewPanel.Left - host.AutoScrollPosition.X;
            int width = host.ClientSize.Width - margin * 2;
            if (width < 160) return;
            int gap = Math.Max(5, previewNav.Height / 4);
            int available = host.ClientSize.Height - (previewPanel.Top - host.AutoScrollPosition.Y)
                - previewNav.Height - lblMinInfo.Height - lblDesktopStatus.Height - gap * 6;
            int height = Math.Max(6 * previewNav.Height, Math.Min(10 * previewNav.Height, available));
            previewPanel.Size = new Size(width, height);
            previewNav.Width = lblDesktopStatus.Width = width;
            previewNav.Top = previewPanel.Bottom + gap;
            lblMinInfo.Top = previewNav.Bottom + gap;
            remeasureButton.Top = lblMinInfo.Top + (lblMinInfo.Height - remeasureButton.Height) / 2;
            lblDesktopStatus.Top = lblMinInfo.Bottom;
            lblMinInfo.Width = Math.Max(50, width - (chkDesktopGrid.Checked ? 0 : remeasureButton.Width + 10));
            remeasureButton.Left = width + previewPanel.Left - remeasureButton.Width;
            FitPreviewNavigation();
        }

        void UpdatePreviewNavigation()
        {
            if (previewNav == null || previewNav.IsDisposed) return;
            bool multi = chkDesktopGrid.Checked;
            var plan = multi ? PlanDesktops() : null;
            int pages = multi ? Math.Max(1, DesktopGrid.Required(plan.Windows.Count)) : 1;
            previewFirst = Math.Min(Math.Max(0, previewFirst), (pages - 1) / 2 * 2);
            previewBack.Visible = previewNext.Visible = pages > 2;
            previewBack.Enabled = previewFirst > 0;
            previewNext.Enabled = previewFirst + 2 < pages;
            bool hasSlots = Store.Settings.DesktopSlots.Any(id => !String.IsNullOrEmpty(id));
            resetDesktopButton.Visible = multi || hasSlots;
            resetDesktopButton.Enabled = hasSlots || (multi && plan.Windows.Count > 0);
            if (!multi) previewCounter.Text = "Single desktop    ·    Change layout options in Display";
            else if (pages <= 2) previewCounter.Text = GridCount(plan.Windows.Count(w => w != null), "open window") + "    ·    " + plan.Waiting + " reserved";
            else
            {
                string range = previewFirst + 2 > pages ? "Desktop " + pages : "Desktops " + (previewFirst + 1) + "–" + (previewFirst + 2);
                previewCounter.Text = range + " of " + pages;
            }
            ResizeOverview((Panel)previewPanel.Parent);
            previewPanel.Invalidate();
        }

        void DesktopPreviewClick(object sender, MouseEventArgs e)
        {
            if (!chkDesktopGrid.Checked || e.Button != MouseButtons.Left) return;
            int pages = Math.Max(1, DesktopGrid.Required(PlanDesktops().Windows.Count));
            int shown = Math.Min(2, pages - previewFirst);
            for (int i = 0; i < shown; ++i)
                if (DesktopCard(i, shown).Contains(e.Location)) { EditDesktopGroups(previewFirst + i); return; }
        }

        Rectangle DesktopCard(int index, int shown)
        {
            int gap = 12;
            int width = (previewPanel.Width - (shown - 1) * gap) / shown;
            return new Rectangle(index * (width + gap), 0, Math.Max(1, width - 1), Math.Max(1, previewPanel.Height - 1));
        }

        bool SaveDesktopGroups(List<string> slots)
        {
            try { Store.SaveDesktopSlots(slots); }
            catch (Exception ex)
            {
                MessageBox.Show(Form.ActiveForm ?? this, "Could not save desktop groups. " + ex.Message,
                    "Desktop groups", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return false;
            }
            foreach (WinRow row in winRows) row.DesktopSlot = -1;
            return true;
        }

        void EditDesktopGroups(int initialPage = 0)
        {
            if (desktopEditorOpen || arrangingDesktops) return;
            desktopEditorOpen = true;
            try
            {
                using (var editor = new DesktopAssignmentEditor(Store.Accounts, Store.Settings.DesktopSlots, SaveDesktopGroups))
                {
                    editor.SelectDesktop(initialPage);
                    if (!editor.Show(this)) return;
                }
            }
            finally { desktopEditorOpen = false; }
            RequestDesktopLayout();
            RefreshWindowList();
            previewPanel.Invalidate();
            DesktopStatus(Store.Settings.Layout.UseDesktopGrid
                ? "Positions saved. Open clients will use the new layout."
                : "Positions saved. Enable Auto-arrange to use these groups.", false);
        }

        void DesktopStatus(string message, bool warning)
        {
            lblDesktopStatus.ForeColor = warning ? Theme.Warn : Theme.Muted;
            lblDesktopStatus.Text = message;
            Ui.Tips.SetToolTip(lblDesktopStatus, message);
        }

        List<WinRow> DesktopTiles()
        {
            return winRows.Where(r => r.Info.HasWindow && r.Include && !r.Pin.HasValue).ToList();
        }

        DesktopPlan PlanDesktops()
        {
            return new DesktopPlan(DesktopTiles(), Store.Settings.DesktopSlots);
        }

        void ResetDesktopGroups()
        {
            if (MessageBox.Show(this, "Clear all reserved desktop slots and regroup the open windows in list order? "
                + "No accounts or desktops will be deleted.", "Reset desktop groups",
                MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
            if (!SaveDesktopGroups(new List<string>())) return;
            if (Store.Settings.Layout.UseDesktopGrid) ArrangeDesktops(false);
            else RefreshWindowList();
        }

        static string GridCount(int n, string noun)
        {
            return n + " " + noun + (n == 1 ? "" : "s");
        }

        void RequestDesktopLayout()
        {
            if (Store.Settings.Layout.UseDesktopGrid)
            {
                autoArmed = false;
                changeSince = DateTime.MinValue;
            }
            desktopWindows = null;
            desktopDue = DateTime.MaxValue;
            desktopAttempts = 0;
            lastWinSig = "";
            if (Store.Settings.Layout.UseDesktopGrid)
                DesktopStatus("Automatic layout is on. Waiting for Roblox windows.", false);
        }

        static HashSet<string> DesktopHandles(IEnumerable<WinInfo> windows)
        {
            // A client window can arrive before the launcher has matched it to
            // an account. Re-evaluate when just the account changes, too.
            return new HashSet<string>(windows.Where(w => w.HasWindow)
                .Select(w => w.Pid + "/" + w.Hwnd.ToInt64() + "/" + w.AccountId));
        }

        // The existing one-second timer runs on the STA that owns the form.
        // Schedule work on startup and on changes, never on every timer tick.
        void DesktopAutoTick()
        {
            if (arrangingDesktops || desktopEditorOpen || AntiAfk.Busy) return;
            HashSet<string> current = DesktopHandles(WindowLayout.FindRobloxWindows());
            DateTime now = DateTime.UtcNow;
            if (desktopWindows == null || !current.SetEquals(desktopWindows))
            {
                desktopWindows = current;
                desktopAttempts = 0;
                if (current.Count == 0)
                {
                    desktopDue = DateTime.MaxValue;
                    int held = Store.Settings.DesktopSlots.Count(id => !string.IsNullOrEmpty(id));
                    DesktopStatus(held == 0 ? "Ready. New desktops are created automatically when needed."
                        : GridCount(held, "slot") + " reserved. Accounts will use their assigned positions at launch.", false);
                    return;
                }
                int delay = Math.Max(300, Math.Min(20000, Store.Settings.Layout.AutoCaptureDelayMs));
                desktopDue = now.AddMilliseconds(delay);
                DesktopStatus("Waiting for " + GridCount(current.Count, "Roblox window") + " to settle...", false);
            }
            if (now >= desktopDue) ArrangeDesktops(true);
        }

        static void CheckDesktopWindow(WinInfo w)
        {
            uint pid;
            if (!w.HasWindow || Native.GetWindowThreadProcessId(w.Hwnd, out pid) == 0 || pid != (uint)w.Pid)
                throw new InvalidOperationException("A Roblox window closed or changed during layout.");
        }

        void ArrangeDesktops(bool automatic)
        {
            if (arrangingDesktops || desktopEditorOpen) return;
            arrangingDesktops = true;
            desktopDue = DateTime.MaxValue;
            if (!automatic) desktopAttempts = 0;
            try
            {
                RefreshWindowList();
                desktopWindows = DesktopHandles(winRows.Select(r => r.Info));
                DesktopPlan plan = PlanDesktops();
                var tile = plan.Windows;
                int live = tile.Count(w => w != null);
                if ((Launcher.IdentifyingClient || RobloxVersions.Launching) && tile.Any(w => w != null && string.IsNullOrEmpty(w.AccountId)))
                {
                    desktopDue = DateTime.UtcNow.AddSeconds(1);
                    DesktopStatus("Waiting for MultiHub to identify the new client...", false);
                    return;
                }
                if (!plan.Reservations.SequenceEqual(Store.Settings.DesktopSlots))
                {
                    Store.SaveDesktopSlots(plan.Reservations);
                }
                List<WinRow> pinned = winRows.Where(r => r.Info.HasWindow && r.Pin.HasValue).ToList();
                LayoutSettings settings = Store.Settings.Layout;
                MonitorDesc mon = CurrentMonitor();
                Rectangle area = settings.UseWorkArea ? mon.Work : mon.Bounds;
                int created = 0;
                int resized = 0;
                if (live > 0)
                {
                    List<Rectangle> cells = DesktopGrid.Cells(area, settings);
                    using (WindowsDesktops service = new WindowsDesktops())
                        created = DesktopGrid.Distribute(service, tile, CheckDesktopWindow);

                    using (new DpiScope())
                    {
                        for (int i = 0; i < tile.Count; i++)
                        {
                            WinInfo w = tile[i];
                            if (w == null) continue;
                            CheckDesktopWindow(w);
                            Rectangle target = cells[DesktopGrid.Slot(i)];
                            Rectangle actual = WindowLayout.Place(w, target, settings, false, true);
                            if (Math.Abs(actual.Width - target.Width) > 3 || Math.Abs(actual.Height - target.Height) > 3 ||
                                Math.Abs(actual.Left - target.Left) > 3 || Math.Abs(actual.Top - target.Top) > 3)
                                resized++;
                            if (settings.LabelTitles && !string.IsNullOrEmpty(w.Account))
                                WindowLayout.SetTitle(w.Hwnd, "Roblox - " + w.Account);
                        }
                    }
                }
                using (new DpiScope())
                    foreach (WinRow row in pinned)
                    {
                        CheckDesktopWindow(row.Info);
                        WindowLayout.Place(row.Info, row.Pin.Value, settings, false, true);
                    }
                if (resized > 0)
                    throw new InvalidOperationException(GridCount(resized, "window") + " did not fit. Exit full screen or try removing window borders.");
                int occupied = tile.Select((w, i) => w == null ? -1 : DesktopGrid.Page(i)).Where(i => i >= 0).Distinct().Count();
                string result = live == 0 ? "No open windows in the grid."
                    : GridCount(live, "window") + " on " + GridCount(occupied, "desktop") + ".";
                if (plan.Waiting > 0) result += " " + GridCount(plan.Waiting, "slot") + " reserved.";
                if (created > 0) result += " Created " + GridCount(created, "desktop") + ".";
                DesktopStatus(result, false);
                AddLog("Virtual desktops: " + result);
                desktopAttempts = 0;
                RefreshWindowList();
            }
            catch (Exception ex)
            {
                // Explorer may still be registering a newly opened window. Each retry
                // reads the live desktop list, so it will reuse any desktop just made.
                bool retry = automatic && !(ex is PlatformNotSupportedException) && ++desktopAttempts <= 2;
                if (retry) desktopDue = DateTime.UtcNow.AddSeconds(3 * desktopAttempts);
                DesktopStatus((retry ? "Retrying. " : "Layout paused. ") + ex.Message, true);
                AddLog("Virtual desktops: " + ex.Message + (retry ? " Retrying." : " Use Arrange now to retry."));
            }
            finally { arrangingDesktops = false; }
        }

        // The slot view uses the same sparse plan as Arrange, including closed accounts.
        void PaintDesktopGrid(Graphics g, MonitorDesc mon, LayoutSettings settings)
        {
            DesktopPlan plan = PlanDesktops();
            int pages = Math.Max(1, DesktopGrid.Required(plan.Windows.Count));
            int shown = Math.Min(2, pages - previewFirst);
            Rectangle area = settings.UseWorkArea ? mon.Work : mon.Bounds;
            try { DesktopGrid.Cells(area, settings); }
            catch (InvalidOperationException ex)
            {
                TextRenderer.DrawText(g, ex.Message, Theme.Base, previewPanel.ClientRectangle, Theme.Warn,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.WordBreak);
                return;
            }
            if (previewPanel.Width < 160 || previewPanel.Height < 100) return;
            const TextFormatFlags text = TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding |
                TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix;
            var names = Store.Accounts.Where(a => !String.IsNullOrEmpty(a.Id))
                .GroupBy(a => a.Id).ToDictionary(group => group.Key, group => AppState.Name(group.First()));
            for (int i = 0; i < shown; i++)
            {
                int page = previewFirst + i;
                Rectangle frame = DesktopCard(i, shown);
                int pad = Math.Max(10, previewNav.Height * 3 / 8);
                int gap = Math.Max(6, previewNav.Height / 4);
                int head = Math.Max(40, Theme.Nav.Height + 21);
                int w = (frame.Width - 2 * pad - gap) / 2, h = (frame.Height - head - pad - gap) / 2;
                if (w < 20 || h < 15) continue;
                using (var path = Shapes.Round(frame, 11))
                using (var fill = new SolidBrush(Theme.Bg))
                using (var edge = new Pen(Theme.Border))
                {
                    g.FillPath(fill, path);
                    g.DrawPath(edge, path);
                }
                InterfaceArt.Icon(g, "Monitor", new Rectangle(frame.Left + 13, frame.Top + (head - 18)/2, 18, 18), Theme.Link);
                TextRenderer.DrawText(g, "Desktop " + (page + 1), Theme.Nav,
                    new Rectangle(frame.Left + 39, frame.Top, frame.Width - 65, head), Theme.Text, text);
                InterfaceArt.Icon(g, "Edit", new Rectangle(frame.Right - 30, frame.Top + (head-16)/2, 16, 16), Theme.Muted);

                for (int slot = 0; slot < DesktopGrid.Capacity; slot++)
                {
                    int index = page * DesktopGrid.Capacity + slot;
                    WinInfo win = index < plan.Windows.Count ? plan.Windows[index] : null;
                    bool running = win != null;
                    bool waiting = !running && index < plan.Reservations.Count && !String.IsNullOrEmpty(plan.Reservations[index]);
                    Rectangle cell = new Rectangle(frame.Left + pad + (slot%2)*(w+gap), frame.Top + head + (slot/2)*(h+gap), w, h);
                    Color accent = running ? Theme.Good : waiting ? Theme.Link : Theme.Muted;
                    Color fillColor = running ? Tint.Mix(Theme.Panel, Theme.Good, .09f) : waiting ? Tint.Mix(Theme.Panel, Theme.Link, .09f) : Theme.Panel;
                    using (var path = Shapes.Round(cell, 7))
                    using (var fill = new SolidBrush(fillColor))
                    using (var pen = new Pen(running || waiting ? Tint.Mix(Theme.Border, accent, .32f) : Theme.Border))
                    {
                        if (!running && !waiting) pen.DashStyle = System.Drawing.Drawing2D.DashStyle.Dash;
                        g.FillPath(fill, path);
                        g.DrawPath(pen, path);
                    }
                    string label = running ? win.Account : "";
                    if (running && !String.IsNullOrEmpty(win.AccountId) && names.ContainsKey(win.AccountId))
                        label = names[win.AccountId];
                    if (waiting && !names.TryGetValue(plan.Reservations[index], out label)) label = "Unavailable";
                    if (String.IsNullOrWhiteSpace(label)) label = running ? "Roblox" : "Empty";
                    int middle = cell.Top + cell.Height / 2;
                    int line = Math.Min(cell.Height/2, Theme.Bold.Height + 5);
                    var nameRect = new Rectangle(cell.Left + 10, middle-line, cell.Width-20, line);
                    if (!running && !waiting) nameRect.Y = middle - line/2;
                    TextRenderer.DrawText(g, label, running || waiting ? Theme.Bold : Theme.Base, nameRect,
                        running || waiting ? Theme.Text : Theme.Muted, text | TextFormatFlags.HorizontalCenter);
                    if (!running && !waiting) continue;
                    TextRenderer.DrawText(g, running ? "Open" : "Reserved", Theme.Small,
                        new Rectangle(cell.Left+6, middle, cell.Width-12, line), accent, text | TextFormatFlags.HorizontalCenter);
                }
            }
        }
    }
}
