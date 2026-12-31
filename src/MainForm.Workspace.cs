using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;

namespace RobloxMultiHub
{
    public partial class MainForm
    {
        // Keep enough space for the longest settings row at normal laptop sizes.
        // Respect an explicitly dragged divider within the available screen width.
        void RestoreWorkspaceSplit()
        {
            int usable = split.ClientSize.Width - split.SplitterWidth;
            if (usable <= split.Panel1MinSize + split.Panel2MinSize) return;
            int preferred = Store.Settings.SplitW;
            if (preferred <= 0 || preferred == 600)
                preferred = Math.Min(550, (int)Math.Round(usable * .405));
            int pageMin = Math.Min(640, usable - split.Panel1MinSize);
            split.SplitterDistance = Math.Max(split.Panel1MinSize, Math.Min(usable - pageMin,preferred));
        }

        RoundButton ToolButton(string glyph, string tip, EventHandler click, int width)
        {
            var b = Ui.Btn("", width, click, "quiet");
            b.Glyph = glyph;
            b.IconOnly = true;
            b.AccessibleName = tip;
            b.Size = new Size(width,32);
            Ui.Tips.SetToolTip(b,tip);
            return b;
        }

        void BuildHeader()
        {
            var header = new RoundPanel { Dock=DockStyle.Fill, Tag="card", Margin=Padding.Empty };
            topBarRef = header;
            var title = Ui.Lbl("Roblox MultiHub", "");
            title.Font = new Font("Segoe UI Semibold", 13F);
            var sub = Ui.Lbl("Desktop Grid 2×2", "muted");
            header.Controls.Add(title);
            header.Controls.Add(sub);
            header.Paint += delegate(object sender, PaintEventArgs e)
            {
                int d = Math.Min(40,header.Height-20);
                if (d>10) InterfaceArt.Mark(e.Graphics,new Rectangle(18,(header.Height-d)/2,d,d));
            };

            statRun = new StatBlock(Lang.T("Running"),135) { Glyph="People" };
            statCpu = new StatBlock(Lang.T("Roblox CPU"),145) { Glyph="Cpu" };
            statRam = new StatBlock(Lang.T("Roblox memory"),155) { Glyph="Memory" };
            statRun.SetTip("Running accounts / saved accounts");
            statCpu.SetTip("Combined CPU usage of Roblox clients");
            statRam.SetTip("Combined memory usage of Roblox clients");
            header.Controls.AddRange(new Control[] { statRun,statCpu,statRam });
            lblMulti = Ui.Lbl("","good");
            lblMulti.AutoSize = false;
            lblMulti.Font = Theme.Nav;
            lblMulti.TextAlign = ContentAlignment.MiddleRight;
            lblMulti.Cursor = Cursors.Hand;
            lblMulti.Click += delegate { ShowPage("Settings"); };
            header.Controls.Add(lblMulti);

            var discord = new DiscordIcon();
            discord.Click += delegate { OpenLink(DiscordUrl,"Discord"); };
            Ui.Tips.SetToolTip(discord,"MultiHub community on Discord");
            header.Controls.Add(discord);
            themeSwitch = ToolButton(Theme.Dark ? "Light" : "Dark", "Change theme", delegate {
                if (cbTheme != null) cbTheme.SelectedIndex = Theme.Dark ? 1 : 0;
            },34);
            btnWinMin = ToolButton("Minimize","Minimize",delegate { WindowState=FormWindowState.Minimized; },34);
            btnWinMax = ToolButton("Maximize","Maximize",delegate { ToggleWorkspaceSize(); },34);
            btnWinClose = ToolButton("Close","Close MultiHub and all Roblox clients",delegate { Close(); },34);
            header.Controls.AddRange(new Control[] { themeSwitch,btnWinMin,btnWinMax,btnWinClose });
            headerInteractive = new Control[] { themeSwitch,discord,lblMulti,btnWinMin,btnWinMax,btnWinClose };
            MouseEventHandler drag = delegate(object s, MouseEventArgs e)
            {
                if(e.Button != MouseButtons.Left) return;
                if(e.Clicks > 1) ToggleWorkspaceSize();
                else Native.DragWindow((Control)s);
            };
            HookHeaderDrag(header, drag, headerInteractive);
            header.Resize += delegate
            {
                int y=header.ClientSize.Height/2;
                title.Location = new Point(70,y-title.Height+2);
                sub.Location = new Point(72,y+6);
                int x=header.ClientSize.Width-12;
                foreach (var b in new[] {btnWinClose,btnWinMax,btnWinMin,themeSwitch})
                {
                    x-=b.Width;
                    b.Location = new Point(x,y-b.Height/2);
                    x-=3;
                }
                discord.Location=new Point(x-discord.Width-10,y-discord.Height/2);
                int left=Math.Max(260,Math.Max(title.Right,sub.Right)+24);
                int gap=discord.Left-16-left;
                int info=Math.Min(205,Math.Max(130,gap/4));
                lblMulti.SetBounds(discord.Left-info-20,4,info,Math.Max(16,header.Height-8));
                int step=Math.Max(84,Math.Min(180,(lblMulti.Left-left-8)/3));
                foreach (StatBlock block in new[] {statRun,statCpu,statRam})
                {
                    block.SetBounds(left,y-22,step,44);
                    left+=step;
                }
                btnWinMax.Glyph = WindowState==FormWindowState.Maximized ? "Restore" : "Maximize";
                Ui.Tips.SetToolTip(btnWinMax,btnWinMax.Glyph);
                btnWinMax.AccessibleName=btnWinMax.Glyph;
            };
            root.Controls.Add(header,0,0);
        }

        void ToggleWorkspaceSize()
        {
            if (WindowState == FormWindowState.Maximized) WindowState=FormWindowState.Normal;
            else
            {
                Rectangle workArea=Screen.FromControl(this).WorkingArea;
                MaximizedBounds=new Rectangle(Point.Empty,workArea.Size);
                WindowState=FormWindowState.Maximized;
            }
        }
    }
}
