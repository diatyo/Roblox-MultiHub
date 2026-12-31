using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace RobloxMultiHub
{
    public partial class MainForm
    {
        FlowLayoutPanel monitorHost;
        Label lblMonitorEmpty;
        readonly Dictionary<int, MonitorCard> monCards = new Dictionary<int, MonitorCard>();

        void BuildMonitorPage()
        {
            Panel page = NewPage("Monitor");

            Label title = Ui.Lbl(Lang.T("Monitor"), "title");
            title.Location = new Point(PageBuilder.PadX, 14);
            page.Controls.Add(title);
            Label sub = Ui.Lbl("Watch each client’s CPU and memory usage. Focus, minimize or close a window here.", "muted");
            sub.AutoSize = false;
            sub.Width = PageW - PageBuilder.PadX * 2;
            sub.Height = 20;
            sub.Location = new Point(PageBuilder.PadX, 50);
            page.Controls.Add(sub);

            lblMonitorEmpty = Ui.Lbl(Lang.T("No Roblox window is running. Launch some accounts and they will show up here."), "muted");
            lblMonitorEmpty.AutoSize = false;
            lblMonitorEmpty.Width = PageW - PageBuilder.PadX * 2;
            lblMonitorEmpty.Height = 24;
            lblMonitorEmpty.Location = new Point(PageBuilder.PadX, 84);
            page.Controls.Add(lblMonitorEmpty);

            monitorHost = new FlowLayoutPanel();
            monitorHost.Tag = "card";
            monitorHost.AutoScroll = true;
            monitorHost.Location = new Point(PageBuilder.PadX - 6, 78);
            monitorHost.Padding = new Padding(0);
            monitorHost.Margin = new Padding(0);
            page.Controls.Add(monitorHost);
            page.Resize += delegate { SizeMonitorHost(page); };
            SizeMonitorHost(page);
        }

        void SizeMonitorHost(Panel page)
        {
            if (monitorHost == null) return;
            monitorHost.Size = new Size(Math.Max(1, page.ClientSize.Width - (PageBuilder.PadX - 6) * 2), Math.Max(100, page.ClientSize.Height - 86));
            SizeMonitorCards();
        }

        void SizeMonitorCards()
        {
            // Reserve the scrollbar gutter only if we actually need another row.
            int width = monitorHost.Width;
            int columns = Math.Max(1, width / 275);
            if (monCards.Count > columns * (monitorHost.Height / 212))
            {
                width -= SystemInformation.VerticalScrollBarWidth + 2;
                columns = Math.Max(1, width / 268);
            }
            int cardWidth = Math.Max(250, width / columns - 12);
            monitorHost.SuspendLayout();
            foreach (MonitorCard card in monCards.Values) card.Width = cardWidth;
            monitorHost.ResumeLayout(true);
        }

        void RefreshMonitor()
        {
            if (monitorHost == null) return;
            List<WinInfo> wins = WindowLayout.FindRobloxWindows();
            HashSet<int> seen = new HashSet<int>();

            monitorHost.SuspendLayout();
            foreach (WinInfo w in wins)
            {
                seen.Add(w.Pid);
                MonitorCard card;
                if (!monCards.TryGetValue(w.Pid, out card))
                {
                    card = new MonitorCard(FocusCard, MinimizeCard, CloseCard);
                    card.Pid = w.Pid;
                    monCards[w.Pid] = card;
                    monitorHost.Controls.Add(card);
                    // new cards grow into place; the flow panel pushes the others down smoothly
                    int full = card.Height;
                    card.Height = 24;
                    Anim.Go("moncard" + w.Pid, 200, delegate(float e)
                    {
                        card.Height = 24 + (int)((full - 24) * e);
                    }, delegate { card.Height = full; });
                }
                UsageSample s;
                UsageMonitor.Samples.TryGetValue(w.Pid, out s);
                List<double> cpuH, ramH;
                UsageMonitor.CpuHist.TryGetValue(w.Pid, out cpuH);
                UsageMonitor.RamHist.TryGetValue(w.Pid, out ramH);
                card.Update(w, s, cpuH, ramH, w.Pid == MaxAlts.ActiveRobloxPid(), Store.Settings.MaxAlts);
            }

            // drop cards whose process is gone
            foreach (int pid in new List<int>(monCards.Keys))
            {
                if (seen.Contains(pid)) continue;
                MonitorCard card = monCards[pid];
                monitorHost.Controls.Remove(card);
                card.Dispose();
                monCards.Remove(pid);
            }
            SizeMonitorCards();
            monitorHost.ResumeLayout();
            lblMonitorEmpty.Visible = monCards.Count == 0;
        }

        void FocusCard(MonitorCard c) { WindowLayout.Focus(c.Hwnd); }
        void MinimizeCard(MonitorCard c) { WindowLayout.Minimize(c.Hwnd); }

        void CloseCard(MonitorCard c)
        {
            Instance inst = Launcher.FindInstance(c.Pid);
            if (inst != null) { inst.UserClosed = true; Launcher.Instances.Remove(inst); }
            Launcher.KillPid(c.Pid);
            AddLog("Closed Roblox window (PID " + c.Pid + ") from the Monitor.");
            RefreshMonitor();
            UpdateStatusCells();
        }
    }

    // One live card on the Monitor page: name, a best-effort preview, CPU and memory sparklines and controls.
    public class MonitorCard : RoundPanel
    {
        public int Pid;
        public IntPtr Hwnd;

        readonly Label name = Ui.Lbl("", "cardname");
        readonly Label desktop = Ui.Lbl("", "link");
        readonly Label status = Ui.Lbl("", "muted");
        readonly PictureBox thumb = new PictureBox();
        readonly Label cpuLbl = Ui.Lbl("", "");
        readonly Label ramLbl = Ui.Lbl("", "");
        readonly Label upLbl = Ui.Lbl("", "muted");
        readonly Sparkline cpuSpark = new Sparkline();
        readonly Sparkline ramSpark = new Sparkline();
        readonly RoundButton bFocus, bMin, bClose;
        DateTime lastShot = DateTime.MinValue;

        public MonitorCard(Action<MonitorCard> onFocus, Action<MonitorCard> onMin, Action<MonitorCard> onClose)
        {
            Tag = "card2";
            Size = new Size(336, 200);
            Margin = new Padding(6);
            BackColor = Theme.Panel2;
            name.Font = Theme.CardName;
            name.AutoSize = status.AutoSize = desktop.AutoSize = false;
            desktop.Font = Theme.Caption;
            desktop.TextAlign = ContentAlignment.MiddleRight;
            name.AutoEllipsis = status.AutoEllipsis = true;
            cpuLbl.AutoSize = ramLbl.AutoSize = upLbl.AutoSize = false;
            thumb.BackColor = Theme.Bg;
            thumb.SizeMode = PictureBoxSizeMode.Zoom;
            thumb.Paint += delegate(object sender, PaintEventArgs e) {
                if (thumb.Image == null)
                    TextRenderer.DrawText(e.Graphics, "Preview unavailable", Theme.Small, thumb.ClientRectangle,
                        Theme.Muted, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            };
            bFocus = Ui.Btn("Focus", 56, delegate { onFocus(this); }, "");
            bMin = Ui.Btn("Min", 44, delegate { onMin(this); }, "");
            bClose = Ui.Btn("Close", 54, delegate { onClose(this); }, "danger");
            Ui.Tips.SetToolTip(bMin, "Minimize this window");
            Ui.Tips.SetToolTip(bClose, "Close this Roblox window");
            Controls.AddRange(new Control[] { name, desktop, status, thumb, cpuLbl, cpuSpark, ramLbl, ramSpark, upLbl, bFocus, bMin, bClose });
            Resize += delegate { PositionControls(); };
            PositionControls();
        }

        void PositionControls()
        {
            int right = Width - 12;
            name.SetBounds(10, 7, right - 90, 22);
            desktop.SetBounds(right - 79, 6, 79, 22);
            status.SetBounds(10, 29, right - 10, 17);
            thumb.SetBounds(12, 49, right - 12, 63);
            cpuLbl.SetBounds(10, 117, 105, 18);
            ramLbl.SetBounds(10, 138, 105, 18);
            cpuSpark.SetBounds(119, 117, right - 119, 17);
            ramSpark.SetBounds(119, 138, right - 119, 17);
            upLbl.SetBounds(10, 167, right - 174, 21);
            bFocus.SetBounds(right - 162, 163, 56, 27);
            bMin.SetBounds(right - 102, 163, 44, 27);
            bClose.SetBounds(right - 54, 163, 54, 27);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && thumb.Image != null)
            {
                Image image = thumb.Image;
                thumb.Image = null;
                image.Dispose();
            }
            base.Dispose(disposing);
        }

        public void Update(WinInfo w, UsageSample s, List<double> cpuH, List<double> ramH, bool active, bool maxAlts)
        {
            Hwnd = w.Hwnd;
            string nm = string.IsNullOrEmpty(w.Account) ? ("PID " + w.Pid) : w.Account;
            name.Text = nm + (active && maxAlts ? "   ▶ playing" : "");
            name.ForeColor = Theme.Text;
            int slot = string.IsNullOrEmpty(w.AccountId) ? -1 : Store.Settings.DesktopSlots.IndexOf(w.AccountId);
            desktop.Text = slot < 0 ? "" : "Desktop " + (slot / 4 + 1);
            desktop.ForeColor = Theme.Link;
            thumb.BackColor = Theme.Bg;
            cpuSpark.BackColor = ramSpark.BackColor = Theme.Panel2;
            cpuSpark.LineColor = Theme.Info;
            ramSpark.LineColor = Theme.Purple;

            string st;
            if (!w.HasWindow) st = "starting / no window yet";
            else if (w.Minimized) st = "minimized";
            else st = Util.Short(string.IsNullOrEmpty(w.Title) ? "running" : w.Title, 46);
            if (maxAlts && !active && w.HasWindow) st += "  • throttled";
            status.Text = st;
            status.ForeColor = active && maxAlts ? Theme.Good : Theme.Muted;

            if (s != null)
            {
                cpuLbl.Text = "CPU  " + (UsageMonitor.CpuAvailable ? s.Cpu.ToString("0.0") + "%" : "n/a");
                ramLbl.Text = "RAM  " + Util.FormatBytes(s.Ram);
            }
            else { cpuLbl.Text = "CPU  -"; ramLbl.Text = "RAM  -"; }
            cpuLbl.ForeColor = Theme.Text;
            ramLbl.ForeColor = Theme.Text;
            cpuSpark.SetData(cpuH, 0);
            ramSpark.SetData(ramH, 0);

            Instance inst = Launcher.FindInstance(w.Pid);
            upLbl.Text = inst != null ? "up " + Fmt(DateTime.Now - inst.Started) : "";

            // refresh the preview at most every 3 s (PrintWindow is not free)
            if (w.HasWindow && !w.Minimized && (DateTime.UtcNow - lastShot).TotalSeconds >= 3)
            {
                lastShot = DateTime.UtcNow;
                Bitmap bmp = Thumb.Capture(w.Hwnd, thumb.Width, thumb.Height);
                Image old = thumb.Image;
                thumb.Image = bmp;              // may be null (GPU window came back black) - placeholder shows
                if (old != null) old.Dispose();
            }
        }

        static string Fmt(TimeSpan t)
        {
            if (t.TotalHours >= 1) return ((int)t.TotalHours) + "h " + t.Minutes + "m";
            if (t.TotalMinutes >= 1) return t.Minutes + "m " + t.Seconds + "s";
            return t.Seconds + "s";
        }
    }
}
