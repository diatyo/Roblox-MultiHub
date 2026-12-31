using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;

namespace RobloxMultiHub
{
    public partial class MainForm
    {
        Label accountTitle, emptyTitle;
        RoundButton toggleListed, editAccount, emptyAction;
        Panel emptyAccounts;

        static Panel AccountBand(TableLayoutPanel host, int row)
        {
            var band = new BufferedPanel { Tag = "card", Dock = DockStyle.Fill, Margin = Padding.Empty };
            host.Controls.Add(band, 0, row);
            return band;
        }

        void BuildAccountToolbar(TableLayoutPanel host)
        {
            var top = AccountBand(host, 0);
            accountTitle = Ui.Lbl("Accounts", "");
            accountTitle.Font = Theme.Section;
            accountTitle.AutoSize = false;
            accountTitle.TextAlign = ContentAlignment.MiddleLeft;
            var add = Ui.Btn("Add", 76, null, "primary");
            add.Glyph = "Add";
            add.Click += delegate { ShowAddOptions(add); };
            Ui.Tips.SetToolTip(add, "Add accounts or import a file");
            editAccount = ToolButton("Edit", "Edit selected accounts", delegate { EditSelected(); }, 30);
            var check = ToolButton("Check", "Check logins for the selection, or all accounts if none are selected", delegate { CheckAccounts(); }, 30);
            var more = ToolButton("More", "More actions, sorting and removal", null, 30);
            more.Click += delegate { accMenu.Show(more, new Point(0, more.Height)); };
            top.Controls.AddRange(new Control[] { accountTitle, add, editAccount, check, more });
            top.Resize += delegate {
                int right = Math.Max(300, top.ClientSize.Width);
                accountTitle.SetBounds(2, 3, right - 180, 33);
                add.SetBounds(right - 177, 4, 75, 31);
                editAccount.SetBounds(right - 95, 4, 30, 31);
                check.SetBounds(right - 63, 4, 30, 31);
                more.SetBounds(right - 31, 4, 30, 31);
            };

            var filters = AccountBand(host, 1);
            tbSearch = Ui.Txt(155, "");
            tbSearch.SearchHint("Search accounts");
            tbSearch.AccessibleName = "Search accounts";
            tbSearch.Tip("Find accounts (Ctrl+F)");
            tbSearch.TextChanged += delegate { RefreshAccountList(); NudgeList(); };
            cbGroupFilter = new DarkCombo { AccessibleName = "Filter accounts by group" };
            cbGroupFilter.SelectedIndexChanged += delegate { if (!suspendSel) { RefreshAccountList(); NudgeList(); } };
            btnViewList = ToolButton("List", "List view", delegate { SetView(false); }, 31);
            btnViewCards = ToolButton("Cards", "Card view", delegate { SetView(true); }, 31);
            btnViewList.Kind = btnViewCards.Kind = "toggle";
            lblCount = Ui.Lbl("", "muted");
            lblCount.AutoSize = false;
            lblCount.TextAlign = ContentAlignment.MiddleLeft;
            toggleListed = Ui.Btn("Select all", 78, delegate { ToggleListedAccounts(); }, "quiet");
            toggleListed.Font = Theme.Caption;
            footUp = ToolButton("Up", "Move selected accounts up", delegate { MoveSelected(-1); }, 31);
            footDown = ToolButton("Down", "Move selected accounts down", delegate { MoveSelected(1); }, 31);
            filters.Controls.AddRange(new Control[] { tbSearch, cbGroupFilter, btnViewList, btnViewCards, lblCount, toggleListed, footUp, footDown });
            filters.Resize += delegate {
                int w = Math.Max(300, filters.ClientSize.Width);
                int group = Math.Min(154, Math.Max(95, (w - 80) * 39 / 100));
                tbSearch.SetBounds(0, 2, w - 82 - group, 30);
                cbGroupFilter.SetBounds(w - 75 - group, 2, group, 30);
                btnViewList.SetBounds(w - 66, 2, 31, 30);
                btnViewCards.SetBounds(w - 31, 2, 31, 30);
                lblCount.SetBounds(4, 35, w - 156, 28);
                toggleListed.SetBounds(w - 151, 35, 79, 28);
                footUp.SetBounds(w - 66, 35, 31, 28);
                footDown.SetBounds(w - 31, 35, 31, 28);
            };
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == (Keys.Control | Keys.F) && tbSearch != null && tbSearch.Visible)
            {
                tbSearch.BeginEdit();
                return true;
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        void ToggleListedAccounts()
        {
            var listed = FilteredAccounts();
            bool clear = listed.All(a => selected.Contains(a.Id));
            foreach (Account a in listed)
                if (clear) selected.Remove(a.Id); else selected.Add(a.Id);
            ApplySelectionToViews();
            OnAccountSelectionChanged();
        }

        void ShowAddOptions(Control anchor)
        {
            addMenu.Show(anchor, new Point(0, anchor.Height));
        }

        void BuildEmptyAccounts(Panel host)
        {
            emptyAccounts = new BufferedPanel { Dock = DockStyle.Fill, Tag = "card", Visible = false, AllowDrop = true };
            emptyAccounts.DragEnter += LvDragEnter;
            emptyAccounts.DragDrop += LvDragDrop;
            emptyTitle = Ui.Lbl("", "");
            emptyTitle.Font = Theme.Section;
            emptyTitle.AutoSize = false;
            emptyTitle.TextAlign = ContentAlignment.MiddleCenter;
            emptyAction = Ui.Btn("", 140, delegate {
                if (Store.Accounts.Count == 0) ShowAddOptions(emptyAction);
                else
                {
                    cbGroupFilter.SelectedIndex = 0;
                    tbSearch.Text = "";
                    tbSearch.BeginEdit();
                }
            }, "");
            emptyAccounts.Controls.AddRange(new Control[] { emptyTitle, emptyAction });
            emptyAccounts.Resize += delegate {
                int cx = emptyAccounts.Width / 2, cy = emptyAccounts.Height / 2;
                emptyTitle.SetBounds(0, cy - 29, emptyAccounts.Width, 25);
                emptyAction.SetBounds(cx - 72, cy + 7, 144, 32);
            };
            emptyAccounts.Paint += delegate(object sender, PaintEventArgs e) {
                int cy = emptyAccounts.Height / 2;
                if (cy > 80)
                    InterfaceArt.Icon(e.Graphics, Store.Accounts.Count == 0 ? "People" : "Search",
                        new Rectangle(emptyAccounts.Width / 2 - 17, cy - 74, 34, 34), Theme.Link);
            };
            host.Controls.Add(emptyAccounts);
        }

        void BuildAccountFooter(TableLayoutPanel host)
        {
            var foot = AccountBand(host, 3);
            footLaunch = Ui.Btn("Launch selected", 148, delegate { LaunchSelected(); }, "primary");
            footAll = Ui.Btn("Launch all", 92, delegate { LaunchAllListed(); }, "");
            footStop = Ui.Btn("Stop all", 82, delegate { StopAll(); }, "danger");
            Ui.Tips.SetToolTip(footLaunch, "Launch selected accounts using their saved games or the current Launch settings");
            Ui.Tips.SetToolTip(footAll, "Launch every account shown by the current filters");
            Ui.Tips.SetToolTip(footStop, "Close all Roblox windows started by MultiHub");
            foot.Controls.AddRange(new Control[] { footLaunch, footAll, footStop });
            foot.Resize += delegate {
                int w = Math.Max(300, foot.ClientSize.Width) - 14;
                int all = w * 30 / 100, stop = w * 26 / 100;
                int primary = w - all - stop;
                footLaunch.Glyph = primary >= 150 ? "Launch" : "";
                footLaunch.SetBounds(0, 8, primary, 35);
                footAll.SetBounds(primary + 7, 8, all, 35);
                footStop.SetBounds(primary + all + 14, 8, stop, 35);
            };
            UpdateFooterButtons();
        }

        void UpdateFooterButtons()
        {
            if (footStop == null) return;
            bool hasSelection = false, canLaunch = false;
            foreach (Account a in FilteredAccounts())
            {
                if (selected.Contains(a.Id)) hasSelection = true;
                if (!runningIds.Contains(a.Id)) canLaunch = true;
                if (hasSelection && canLaunch) break;
            }
            footLaunch.Enabled = !launching && hasSelection;
            footAll.Enabled = !launching && canLaunch;
            footStop.Enabled = runningIds.Count > 0;
            editAccount.Enabled = footUp.Enabled = footDown.Enabled = hasSelection;
        }

        void UpdateCount()
        {
            if (lblCount == null || lv == null) return;
            int shown = lv.Items.Count, count = SelectedAccounts().Count;
            bool none = Store.Accounts.Count == 0;
            accountTitle.Text = "Accounts  " + Store.Accounts.Count;
            lblCount.Text = count + " selected" + (shown == Store.Accounts.Count ? "" : "   /   " + shown + " shown");
            toggleListed.Text = count > 0 && count == shown ? "Clear" : "Select all";
            toggleListed.Enabled = shown > 0;
            emptyAccounts.Visible = shown == 0;
            if (shown == 0)
            {
                emptyTitle.Text = none ? "No accounts yet" : "No matching accounts";
                emptyAction.Glyph = none ? "Add" : "";
                emptyAction.Text = none ? "Add account" : "Clear filters";
                emptyAccounts.BringToFront();
                emptyAccounts.Invalidate();
            }
            UpdateFooterButtons();
        }

        // Keep native Ctrl / Shift selection for the row. The checkbox toggles just
        // one entry so mouse-only users can also select non-adjacent accounts.
        sealed class AccountList : BufferedListView
        {
            protected override void WndProc(ref Message m)
            {
                const int Down = 0x201, Double = 0x203;
                if (m.Msg == Down || m.Msg == Double)
                {
                    Point pt = new Point(m.LParam.ToInt32());
                    var item = pt.X >= 0 && pt.X < 34 ? GetItemAt(pt.X, pt.Y) : null;
                    if (item != null)
                    {
                        if (m.Msg == Down)
                        {
                            Focus();
                            item.Focused = true;
                            item.Selected = !item.Selected;
                        }
                        return;
                    }
                }
                base.WndProc(ref m);
            }
        }

        string AccountTip(Account a)
        {
            return "@" + a.Username + "   ·   " + StatusText(a) + Environment.NewLine +
                (a.LastUsedTicks > 0 ? "Last used " + Util.Ago(a.LastUsedTicks) : "Never launched here");
        }

        void LvDrawItem(object sender, DrawListViewItemEventArgs e)
        {
            Graphics g = e.Graphics;
            using (var brush = new SolidBrush(lv.BackColor)) g.FillRectangle(brush, e.Bounds);
            Account a = e.Item.Tag as Account;
            if (a == null || e.Bounds.Width < 100) return;
            var row = Rectangle.Inflate(e.Bounds, -2, -3);
            bool on = e.Item.Selected;
            Color surface = on ? Theme.Sel : Theme.Panel2;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var path = Shapes.Round(row, 9))
            {
                using (var fill = new SolidBrush(surface)) g.FillPath(fill, path);
                if (on || (lv.Focused && e.Item.Focused))
                    using (var p = new Pen(lv.Focused && e.Item.Focused ? Theme.Link : Theme.Accent)) g.DrawPath(p, path);
            }
            int cy = row.Y + row.Height / 2;
            var box = new Rectangle(row.X + 10, cy - 7, 14, 14);
            using (var path = Shapes.Round(box, 4))
            {
                using (var b = new SolidBrush(on ? Theme.Accent : Theme.Panel)) g.FillPath(b, path);
                using (var p = new Pen(on ? Theme.Accent : Tint.Mix(Theme.Muted, Theme.Border, .35f))) g.DrawPath(p, path);
            }
            if (on) using (var tick = new Pen(Color.White, 1.7f))
                g.DrawLines(tick, new[] { new Point(box.Left + 3, cy), new Point(box.Left + 6, cy + 3), new Point(box.Right - 3, cy - 3) });
            var av = new Rectangle(box.Right + 11, cy - 17, 34, 34);
            Shapes.Avatar(g, a, av);
            string status;
            Color color;
            PillFor(a, out status, out color);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var dot = new Rectangle(av.Right - 9, av.Bottom - 9, 10, 10);
            using (var ring = new SolidBrush(surface)) g.FillEllipse(ring, Rectangle.Inflate(dot, 2, 2));
            using (var b = new SolidBrush(color)) g.FillEllipse(b, dot);

            int left = av.Right + 10, right = row.Right - 11;
            int width = Math.Max(1, right - left);
            const TextFormatFlags flags = TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis |
                TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine;
            int sw = Math.Min(width / 2, TextRenderer.MeasureText(g, status, Theme.Caption, new Size(240, 20), flags).Width + 2);
            string name = DisplayName(a);
            TextRenderer.DrawText(g, name, Theme.Nav, new Rectangle(left, cy - 20, Math.Max(1, width - sw - 8), 21), Theme.Text, flags);
            TextRenderer.DrawText(g, status, Theme.Caption, new Rectangle(right - sw, cy - 18, sw, 18), color, flags | TextFormatFlags.Right);
            string usage = UsageText(a);
            int uw = string.IsNullOrEmpty(usage) ? 0 : Math.Min(width / 2, TextRenderer.MeasureText(g, usage, Theme.Small, new Size(230, 20), flags).Width + 3);
            int pos = Store.Settings.DesktopSlots.IndexOf(a.Id);
            string detail = pos >= 0 ? "Desktop " + (pos / 4 + 1) : "Unassigned";
            if (!string.IsNullOrWhiteSpace(a.Group)) detail += "   ·   " + a.Group;
            if (name != a.Username) detail += "   ·   @" + a.Username;
            TextRenderer.DrawText(g, detail, Theme.Small, new Rectangle(left, cy, Math.Max(1, width - uw - 7), 19), Theme.Muted, flags);
            if (uw > 0) TextRenderer.DrawText(g, usage, Theme.Small, new Rectangle(right - uw, cy, uw, 19), Theme.Muted, flags | TextFormatFlags.Right);
        }
    }
}
