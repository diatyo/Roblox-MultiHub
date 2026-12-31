using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace RobloxMultiHub
{
    public partial class MainForm : Form
    {
        readonly bool startMinimized;

        // shell
        TableLayoutPanel root;
        SplitContainer split;
        Panel leftHost;
        Label lblMulti;
        StatBlock statRun, statCpu, statRam;
        TextBox logBox;
        Panel pageHost;
        RoundPanel logHost;
        TableLayoutPanel rightTable;
        Label logHeader;
        bool logOpen;
        RoundPanel topBarRef;
        RoundButton themeSwitch, btnWinMax;
        Control[] headerInteractive = new Control[0];
        RoundButton btnWinMin, btnWinClose;
        System.Windows.Forms.Timer logAnim;
        float logHFrom, logHTo;
        int logT0;
        const int LogAnimMs = 220;
        const float LogClosedH = 44F, LogOpenH = 190F;
        int logClosedPx = 44, logOpenPx = 190;         // real pixel heights (DPI scaled in ScaleLayout)
        TableLayoutPanel bodyTable;
        string currentPage = "";
        readonly Dictionary<string, Panel> pages = new Dictionary<string, Panel>();
        readonly Dictionary<string, RoundButton> navButtons = new Dictionary<string, RoundButton>();
        readonly List<string> logLines = new List<string>();
        System.Windows.Forms.Timer tick;
        int tickN;
        bool presenceBusy;
        bool watcherBusy;

        // accounts
        BufferedListView lv;
        FlowLayoutPanel cardHost;
        readonly Dictionary<string, AccountCard> cards = new Dictionary<string, AccountCard>();
        RoundButton btnViewList, btnViewCards;
        RoundTextBox tbSearch;
        ComboBox cbGroupFilter;
        Label lblCount;
        ContextMenuStrip accMenu;
        ContextMenuStrip addMenu;
        ToolStripMenuItem miGroup;
        int sortCol = -1;
        bool sortAsc = true;
        bool suspendSel;
        bool cardsView;
        HashSet<string> selected = new HashSet<string>();
        HashSet<string> runningIds = new HashSet<string>();
        System.Threading.CancellationTokenSource browserCts;
        RoundButton footLaunch;
        RoundButton footAll, footStop, footUp, footDown;

        public MainForm(bool minimized)
        {
            startMinimized = minimized;
            Theme.Set(Store.Settings.Theme != "Light");
            // RTL languages (Arabic, Hebrew): text direction flips, layout does not - the manual
            // positioning does not mirror safely, and Windows shapes the scripts either way
            RightToLeft = (Store.Settings.Language == "ar" || Store.Settings.Language == "he")
                ? RightToLeft.Yes : RightToLeft.No;
            RightToLeftLayout = false;
            Text = "Roblox MultiHub - Desktop Grid 2x2";
            Font = Theme.Base;
            AutoScaleDimensions = new SizeF(96F, 96F);
            AutoScaleMode = AutoScaleMode.Dpi;
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(Math.Max(1180, Store.Settings.WinW), Math.Max(660, Store.Settings.WinH));
            MinimumSize = new Size(1180, 660);
            FormBorderStyle = FormBorderStyle.None;          // custom chrome: the top bar is the title bar
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch (Exception) { }

            BuildUi();

            Log.Line += OnLogLine;
            Avatars.Updated += OnAvatarsUpdated;
            Application.AddMessageFilter(new WheelRedirect());   // mouse wheel scrolls the page, not a hovered text box
            tick = new System.Windows.Forms.Timer();
            tick.Interval = 1000;
            tick.Tick += OnTick;
            tick.Start();
        }

        // Builds EVERYTHING visible. Runs once at start and again when the language changes -
        // rebuilding in place applies the new language to all text with no restart (a restart also
        // collided with the single-instance mutex, which is why it said 'already running').
        void BuildUi()
        {
            // stop everything that still points at the old controls
            try
            {
                if (tick != null) tick.Stop();
                if (logAnim != null) { logAnim.Stop(); logAnim = null; }
                Anim.Clear();
                if (root != null)
                {
                    foreach (Control c in root.Controls) c.Dispose();
                    Controls.Remove(root);
                    root.Dispose();
                }
                pages.Clear();
                navButtons.Clear();
                cards.Clear();
                monCards.Clear();
                winRows.Clear();
            }
            catch (Exception) { }

            BuildShell();
            BuildHomePage();
            BuildAccounts();
            BuildLaunchPage();
            BuildServersPage();
            BuildLayoutPage();
            BuildMonitorPage();
            BuildPresetsPage();
            BuildPerfPage();
            BuildSettingsPage();
            BuildHelpPage();
            BuildBetaPage();
            ApplyTheme();
            ShowPage(currentPage != "" ? currentPage : "Home");
            RefreshAccountList();
            SetView(Store.Settings.View == "Cards");
            if (tick != null) tick.Start();
        }

        // =====================================================================
        //  Shell
        // =====================================================================
        void BuildShell()
        {
            root = new TableLayoutPanel();
            root.Dock = DockStyle.Fill;
            root.ColumnCount = 1;
            root.RowCount = 2;
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 68F));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            root.Margin = Padding.Empty;
            root.Padding = new Padding(10);          // the top bar ends where the body ends - no overhang
            Controls.Add(root);

            BuildHeader();

            // ---- body: sidebar | (accounts | page), with a draggable splitter ----
            TableLayoutPanel body = new TableLayoutPanel();
            bodyTable = body;
            body.Dock = DockStyle.Fill;
            body.ColumnCount = 2;
            body.RowCount = 1;
            body.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 190F));
            body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            body.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            body.Padding = new Padding(0, 10, 0, 0);
            body.Margin = Padding.Empty;
            root.Controls.Add(body, 0, 1);

            BuildSidebar(body);

            split = new SplitContainer();
            split.Size = new Size(1024, 600);
            try
            {
                split.Orientation = Orientation.Vertical;
                split.SplitterWidth = 10;
                split.FixedPanel = FixedPanel.Panel1;
                split.Panel1MinSize = 334;
                split.Panel2MinSize = 610;
            }
            catch (Exception ex) { Log.Error("split", ex); }
            split.BorderStyle = BorderStyle.None;
            split.TabStop = false;
            split.Dock = DockStyle.Fill;
            split.Margin = Padding.Empty;
            split.SplitterMoved += delegate { LayoutCards(); };
            body.Controls.Add(split, 1, 0);

            leftHost = new RoundPanel();
            leftHost.Dock = DockStyle.Fill;
            leftHost.Tag = "card";
            leftHost.Padding = new Padding(12, 8, 12, 9);
            split.Panel1.Controls.Add(leftHost);

            rightTable = new TableLayoutPanel();
            rightTable.Dock = DockStyle.Fill;
            rightTable.ColumnCount = 1;
            rightTable.RowCount = 2;
            rightTable.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            rightTable.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));     // page
            rightTable.RowStyles.Add(new RowStyle(SizeType.Absolute, LogClosedH));     // log (collapsed by default)
            rightTable.Margin = Padding.Empty;
            split.Panel2.Controls.Add(rightTable);

            pageHost = new RoundPanel();
            pageHost.Dock = DockStyle.Fill;
            pageHost.Tag = "card";
            pageHost.Padding = new Padding(4);
            pageHost.Margin = Padding.Empty;
            rightTable.Controls.Add(pageHost, 0, 0);

            // ---- collapsible activity log (closed by default to keep the screen calm) ----
            logHost = new RoundPanel();
            logHost.Dock = DockStyle.Fill;
            logHost.Tag = "card";
            logHost.Radius = 8;                    // smaller radius: 14 on the collapsed strip looks like a pill
            logHost.Padding = new Padding(8, 0, 8, 0);
            logHost.Margin = new Padding(0, 10, 0, 0);

            logBox = new TextBox();
            logBox.Multiline = true;
            logBox.ReadOnly = true;
            logBox.ScrollBars = ScrollBars.Vertical;
            logBox.Dock = DockStyle.Fill;
            logBox.Font = Theme.Mono;
            logBox.Tag = "log";
            logBox.Visible = false;
            logHost.Controls.Add(logBox);

            logHeader = Ui.Lbl("▸  Activity log", "muted");
            logHeader.AutoSize = false;
            logHeader.Dock = DockStyle.Top;
            logHeader.Height = logClosedPx;               // fills the collapsed band completely, so the
            logHeader.TextAlign = ContentAlignment.MiddleLeft;   // centered text sits dead-center at ANY DPI
            logHeader.Cursor = Cursors.Hand;
            logHeader.Click += delegate { ToggleLog(); };
            Ui.Tips.SetToolTip(logHeader, "Everything the app does is written here. Click to open or close it.");
            logHost.Controls.Add(logHeader);
            // self-correcting: while collapsed the header always EXACTLY matches the real strip
            // height (DPI scale, collapse animation, row changes - whatever resized it), so the
            // centered text cannot end up off-center through any code path
            logHost.Resize += delegate
            {
                if (!logOpen) logHeader.Height = logHost.ClientSize.Height;
            };
            rightTable.Controls.Add(logHost, 0, 1);
        }

        // Left navigation sidebar. Main pages on top, Settings / Help / Macro pinned at the bottom
        // so they are always in the same place and easy to find.
        // TableLayoutPanel Absolute row/column sizes are NOT scaled by Windows DPI scaling - only the
        // controls inside them are. At 125%/150% the rows then clip their contents (window buttons on
        // top of the top bar, the nav highlight cut off on the right). Re-applied with the real factor
        // once the form has been scaled. Also fixes the log heights for the same reason.
        void ScaleLayout()
        {
            float sx = AutoScaleFactor.Width, sy = AutoScaleFactor.Height;
            if (root != null) root.RowStyles[0] = new RowStyle(SizeType.Absolute, 68F * sy);
            if (bodyTable != null) bodyTable.ColumnStyles[0] = new ColumnStyle(SizeType.Absolute, 190F * sx);
            logClosedPx = Math.Max(34, (int)(LogClosedH * sy));
            logOpenPx = Math.Max(60, (int)(LogOpenH * sy));
            if (logHeader != null && !logOpen) logHeader.Height = logClosedPx;   // stay dead-center at this DPI
            if (rightTable != null && !logOpen)
                rightTable.RowStyles[1] = new RowStyle(SizeType.Absolute, logClosedPx);
        }

        void HookHeaderDrag(Control c, MouseEventHandler handler, params Control[] skip)
        {
            foreach (Control x in skip) if (x == c) return;
            c.MouseDown += handler;
            foreach (Control ch in c.Controls) HookHeaderDrag(ch, handler, skip);
        }

        void BuildSidebar(TableLayoutPanel body)
        {
            RoundPanel side = new RoundPanel();
            side.Dock = DockStyle.Fill;
            side.Tag = "card";
            side.Padding = new Padding(10, 12, 10, 12);
            side.Margin = new Padding(0, 0, 10, 0);
            side.AutoScroll = true;
            body.Controls.Add(side, 0, 0);

            // bottom group first, so Dock=Bottom keeps it pinned under the top group
            FlowLayoutPanel bottom = NewNavFlow();
            bottom.Dock = DockStyle.Bottom;
            Panel sep = new Panel();
            sep.Tag = "line";
            sep.Height = 1;
            sep.Width = 158;
            sep.Margin = new Padding(1, 6, 1, 8);
            bottom.Controls.Add(sep);
            bottom.Controls.Add(NavBtn("Settings", Lang.T("⚙  Settings"), false, "Open all options and toggles. Multi-instance, performance, alerts, startup and more."));
            bottom.Controls.Add(NavBtn("Help", Lang.T("❓  Help"), false, "Guides, FAQ and troubleshooting."));
            bottom.Controls.Add(NavBtn("Macro", Lang.T("\U0001F3AC  Macro"), true, "Record and replay mouse + keyboard (like TinyTask) in its own window."));

            FlowLayoutPanel top = NewNavFlow();
            top.Dock = DockStyle.Top;
            top.Controls.Add(NavHeading("WORKSPACE"));
            top.Controls.Add(NavBtn("Home", Lang.T("\U0001F3E0  Home"), false, null));
            top.Controls.Add(NavBtn("Launch", Lang.T("\U0001F680  Launch"), false, null));
            top.Controls.Add(NavBtn("Servers", Lang.T("\U0001F310  Servers"), false, null));
            top.Controls.Add(NavBtn("Layout", Lang.T("\u25A6  Layout"), false, null));
            top.Controls.Add(NavBtn("Monitor", Lang.T("\U0001F4CA  Monitor"), false, null));
            top.Controls.Add(NavBtn("Presets", Lang.T("\U0001F4BE  Presets"), false, null));
            top.Controls.Add(NavHeading("TOOLS"));
            top.Controls.Add(NavBtn("Perf", Lang.T("⚡  Perf"), false, null));
            top.Controls.Add(NavBtn("Beta", Lang.T("\U0001F9EA  Beta"), false, "New features that are still being tested. They move to their proper page once proven."));

            side.Controls.Add(bottom);
            side.Controls.Add(top);
            side.SizeChanged += delegate
            {
                int available = side.ClientSize.Height - side.Padding.Vertical;
                bool showSections = available >= 515;
                foreach (Label label in top.Controls.OfType<Label>()) label.Visible = showSections;
                int unit = Math.Max(26, Math.Min(42, (available - 20 - (showSections ? 56 : 0)) / 11));
                foreach (var b in navButtons.Values) b.Height = unit - 4;
            };
        }

        Label NavHeading(string text)
        {
            var heading = Ui.Lbl(text, "muted");
            heading.AutoSize = false;
            heading.Font = Theme.Caption;
            heading.Size = new Size(143, 22);
            heading.TextAlign = ContentAlignment.MiddleLeft;
            heading.Margin = new Padding(12, 4, 0, 2);
            return heading;
        }

        FlowLayoutPanel NewNavFlow()
        {
            FlowLayoutPanel f = new FlowLayoutPanel();
            f.FlowDirection = FlowDirection.TopDown;
            f.WrapContents = false;
            f.AutoSize = true;
            f.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            f.Margin = Padding.Empty;
            f.Tag = "card";
            return f;
        }

        RoundButton NavBtn(string key, string label, bool macro, string tip)
        {
            // The localized strings may contain an emoji prefix. The sidebar draws
            // its own vector icons so the baseline is consistent on all systems.
            int start = 0;
            while (start < label.Length && !char.IsLetterOrDigit(label, start)) start++;
            string name = start < label.Length ? label.Substring(start) : key;
            if (key == "Perf" && name == "Perf") name = "Performance";
            RoundButton b = Ui.Btn(name, 158, null, "nav");
            b.Glyph = key;
            b.Font = Theme.Nav;
            b.Width = 158;
            b.Height = 37;
            b.LeftAlign = true;
            b.Margin = new Padding(0, 2, 0, 2);
            b.Click += delegate { if (macro) OpenMacro(); else ShowPage(key); };
            if (!string.IsNullOrEmpty(tip)) Ui.Tips.SetToolTip(b, tip);
            navButtons[key] = b;
            return b;
        }

        void ToggleLog()
        {
            logOpen = !logOpen;
            logBox.Visible = true;                     // stays visible while animating; clipped by the shrinking row
            logHeader.Text = (logOpen ? "▾" : "▸") + "  Activity log";
            if (rightTable == null) return;
            logHFrom = rightTable.RowStyles[1].Height;
            logHTo = logOpen ? logOpenPx : logClosedPx;
            if (logHFrom == logHTo) { logBox.Visible = logOpen; return; }
            if (logAnim == null)
            {
                logAnim = new System.Windows.Forms.Timer();
                logAnim.Interval = 15;
                logAnim.Tick += delegate { LogAnimTick(); };
            }
            logT0 = Environment.TickCount;
            logAnim.Start();
        }

        // One frame of the log collapse/expand: ease-out cubic over ~220 ms. New RowStyle objects each
        // frame (assigning .Height alone never re-runs the table layout - see FitAccountBars).
        void LogAnimTick()
        {
            float t = Math.Min(1f, (Environment.TickCount - logT0) / (float)LogAnimMs);
            float e = 1f - (1f - t) * (1f - t) * (1f - t);
            rightTable.RowStyles[1] = new RowStyle(SizeType.Absolute, logHFrom + (logHTo - logHFrom) * e);
            if (t >= 1f)
            {
                logAnim.Stop();
                if (!logOpen) logBox.Visible = false;
            }
        }

        // ---- custom chrome for the borderless window ----

        // subtle drop shadow behind the borderless window
        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ClassStyle |= 0x20000;               // CS_DROPSHADOW
                return cp;
            }
        }

        // Rounded window shape on every Windows version (DWM corner preference is 11+ only).
        // DROPPED while the window is being dragged: a shaped window makes DWM re-composite the
        // region on every move, which is what made the window trail the cursor on fast drags.
        // (MainForm.Layout.cs removes the region on WM_ENTERSIZEMOVE and reapplies it after.)
        void ApplyRoundRegion()
        {
            if (Width > 8 && Height > 8)
            {
                IntPtr rgn = CreateRoundRectRgn(0, 0, Width + 1, Height + 1, 16, 16);
                SetWindowRgn(Handle, rgn, true);
            }
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            ApplyRoundRegion();
        }

        [DllImport("gdi32.dll")]
        static extern IntPtr CreateRoundRectRgn(int x1, int y1, int x2, int y2, int w, int h);

        [DllImport("user32.dll")]
        static extern int SetWindowRgn(IntPtr hWnd, IntPtr hRgn, bool bRedraw);

        // Dragging = top bar (except its interactive controls); resizing = a thin band at every edge.
        // Called from the shared WndProc in MainForm.Layout.cs after the hotkey handling.
        void ChromeHitTest(ref Message m)
        {
            base.WndProc(ref m);
            if ((int)m.Result != 1) return;             // HTCLIENT
            long lp = m.LParam.ToInt64();
            Point screen = new Point((short)(lp & 0xFFFF), (short)((lp >> 16) & 0xFFFF));
            Point c = PointToClient(screen);
            const int edge = 6, corner = 14;
            bool l = c.X < edge, r = c.X >= ClientSize.Width - edge, t = c.Y < edge, b = c.Y >= ClientSize.Height - edge;
            if (t && l) { m.Result = (IntPtr)13; return; }        // HTTOPLEFT
            if (t && r) { m.Result = (IntPtr)14; return; }        // HTTOPRIGHT
            if (b && l) { m.Result = (IntPtr)16; return; }        // HTBOTTOMLEFT
            if (b && r) { m.Result = (IntPtr)17; return; }        // HTBOTTOMRIGHT
            if (l) { m.Result = (IntPtr)10; return; }             // HTLEFT
            if (r) { m.Result = (IntPtr)11; return; }             // HTRIGHT
            if (t) { m.Result = (IntPtr)12; return; }             // HTTOP
            if (b) { m.Result = (IntPtr)15; return; }             // HTBOTTOM
            if (topBarRef != null && c.Y < topBarRef.Bottom)
            {
                // the whole header band is the title bar except over interactive controls. Pure
                // rectangle math on a cached list - GetChildAtPoint is far too slow for a message
                // (WM_NCHITTEST) that fires on every mouse move, which made dragging feel laggy.
                Point inBar = topBarRef.PointToClient(screen);
                bool interactive = false;
                foreach (Control ic in headerInteractive)
                {
                    if (inBar.X >= ic.Left && inBar.X < ic.Right && inBar.Y >= ic.Top && inBar.Y < ic.Bottom)
                    {
                        interactive = true;
                        break;
                    }
                }
                if (!interactive)
                    m.Result = (IntPtr)2;                          // HTCAPTION - drag / snap / double-click
            }
        }

        Panel NewPage(string key)
        {
            Panel p = new Panel();
            p.Dock = DockStyle.Fill;
            p.Tag = "card";
            p.Visible = false;
            Util.SetBuf(p);                     // pages slide; without buffering they tear
            pages[key] = p;
            pageHost.Controls.Add(p);
            return p;
        }

        static readonly string[] PageOrder = new string[] { "Home", "Launch", "Servers", "Layout", "Monitor", "Presets", "Perf", "Beta", "Settings", "Help" };

        void ShowPage(string key)
        {
            // the page that is really visible right now (a page still sliding in is not docked)
            Panel fromP = null;
            foreach (KeyValuePair<string, Panel> kv in pages)
            {
                if (kv.Value.Visible && kv.Value.Dock == DockStyle.Fill && kv.Key != key) fromP = kv.Value;
                else if (kv.Key != key) { kv.Value.Visible = false; kv.Value.Dock = DockStyle.None; }
            }
            currentPage = key;
            Panel toP;
            if (!pages.TryGetValue(key, out toP)) { StyleNav(); return; }
            StyleNav();
            if (key == "Home") RefreshOverview();
            if (key == "Layout") RefreshWindowList();
            if (key == "Launch") { RebuildRunningIds(); RefreshDesktopPicker(); }
            if (key == "Monitor") RefreshMonitor();
            if (key == "Presets") RefreshPresetList();

            if (fromP == null || toP == fromP) { toP.Visible = true; toP.Dock = DockStyle.Fill; toP.BringToFront(); return; }

            // slide the new page in over the old one, from the side the button was on
            int fromIdx = Array.IndexOf(PageOrder, pages.FirstOrDefault(x => x.Value == fromP).Key);
            int toIdx = Array.IndexOf(PageOrder, key);
            int dir = toIdx > fromIdx ? 1 : -1;
            Padding pad = pageHost.Padding;
            Size sz = new Size(pageHost.ClientSize.Width - pad.Horizontal, pageHost.ClientSize.Height - pad.Vertical);
            Point home = new Point(pad.Left, pad.Top);
            fromP.Dock = DockStyle.None;
            fromP.Location = home;
            fromP.Size = sz;
            toP.Size = sz;
            toP.Visible = true;
            toP.BringToFront();
            int travel = 46;
            Util.SetBuf(toP);
            Anim.Cancel("page");
            Anim.Go("page", Anim.Ms, delegate(float e)
            {
                toP.Location = new Point(home.X + (int)((1f - e) * travel * dir), home.Y);
            }, delegate
            {
                fromP.Visible = false;
                toP.Dock = DockStyle.Fill;
            });
        }

        // Separate top-level window (no owner), so its 'Stay on top' never lifts the hub with it.
        MacroForm macroForm;

        void OpenMacro()
        {
            if (macroForm == null || macroForm.IsDisposed) macroForm = new MacroForm();
            if (!macroForm.Visible) macroForm.Show();
            if (macroForm.WindowState == FormWindowState.Minimized) macroForm.WindowState = FormWindowState.Normal;
            macroForm.Activate();
        }

        // The active highlight is painted by the buttons themselves, exactly like it always was.
        // On a switch the new tab's highlight evolves out of the click point on the same clock as
        // the ripple, and the old tab's dissolves.
        void StyleNav()
        {
            foreach (KeyValuePair<string, RoundButton> kv in navButtons)
            {
                bool act = kv.Key == currentPage;
                RoundButton b = kv.Value;
                if (b.Active != act) b.Evolve(act ? 1f : 0f);
                else if (act && b.Wipe != 1f && !b.Evolving) { b.Wipe = 1f; }
                b.Active = act;
                b.Invalidate();
            }
        }

        void StyleViewButtons()
        {
            if (btnViewList == null) return;
            btnViewList.Active = !cardsView;
            btnViewCards.Active = cardsView;
            btnViewList.Invalidate();
            btnViewCards.Invalidate();
        }

        void ApplyTheme()
        {
            Theme.Apply(this);
            if (accMenu != null) StyleMenus();
            StyleNav();
            StyleViewButtons();
            if (lv != null) lv.Invalidate();
            if (previewPanel != null) previewPanel.Invalidate();
            if (cardsView) RebuildCards();
            if (themeSwitch != null)
            {
                themeSwitch.Glyph = Theme.Dark ? "Light" : "Dark";
                themeSwitch.AccessibleName = Theme.Dark ? "Use light theme" : "Use dark theme";
                Ui.Tips.SetToolTip(themeSwitch, themeSwitch.AccessibleName);
            }
            if (homeBanner != null) homeBanner.Invalidate();
            if (currentPage == "Home") RefreshOverview();
        }

        void StyleMenus()
        {
            foreach (ContextMenuStrip m in new ContextMenuStrip[] { accMenu, addMenu })
            {
                m.Renderer = new ToolStripProfessionalRenderer(new DarkColors());
                m.BackColor = Theme.Panel;
                m.ForeColor = Theme.Text;
                foreach (ToolStripItem it in m.Items) StyleItem(it);
            }
        }

        void StyleItem(ToolStripItem it)
        {
            it.BackColor = Theme.Panel;
            it.ForeColor = Theme.Text;
            ToolStripMenuItem mi = it as ToolStripMenuItem;
            if (mi != null)
                foreach (ToolStripItem sub in mi.DropDownItems) StyleItem(sub);
        }

        void OnLogLine(string line, bool replaceLast)
        {
            if (IsDisposed) return;
            if (InvokeRequired) { try { BeginInvoke(new Action<string, bool>(OnLogLine), line, replaceLast); } catch (Exception) { } return; }
            if (replaceLast && logLines.Count > 0)
            {
                logLines[logLines.Count - 1] = line;
                logBox.Text = string.Join("\r\n", logLines.ToArray()) + "\r\n";
            }
            else
            {
                logLines.Add(line);
                if (logLines.Count > 400)
                {
                    logLines.RemoveRange(0, 150);
                    logBox.Text = string.Join("\r\n", logLines.ToArray()) + "\r\n";
                }
                else logBox.AppendText(line + "\r\n");
            }
            logBox.SelectionStart = logBox.TextLength;
            logBox.ScrollToCaret();
        }

        void AddLog(string s) { Log.Write(s); }

        void OnAvatarsUpdated()
        {
            if (IsDisposed) return;
            if (lv != null) lv.Invalidate();
            foreach (Control c in cardHost.Controls) c.Invalidate();
        }

        // =====================================================================
        //  Timer
        // =====================================================================
        void OnTick(object sender, EventArgs e)
        {
            try
            {
                tickN++;
                // Background mode: while minimized to the taskbar, keep the watcher / webhook / screenshots
                // running but skip the purely-visual refreshes the user cannot see.
                bool bg = Store.Settings.BackgroundLight && WindowState == FormWindowState.Minimized;
                if (!bg) UpdateMultiChip();
                AutoCaptureTick();
                if (tickN % 2 == 0)
                {
                    UsageMonitor.Update();
                    WebhookStatus.Tick();
                    WebhookShots.Tick();
                    Launcher.SweepZombies();
                    Launcher.ApplyLowMemoryPriority();
                    Launcher.ApplyTaskbarHiding();
                    CapProber.Tick(UsageMonitor.Count, AddLog);
                    MaxAlts.Tick();
                    RamCap.Tick();
                    DiscordRpc.Update(UsageMonitor.Count, Store.Accounts.Count);
                    if (!bg)
                    {
                        UpdateStatusCells();
                        UpdateMemUi();
                        UpdateBetaLive();
                    }
                }
                if (!bg && currentPage == "Layout" && tickN % 2 == 0) RefreshWindowList();
                if (!bg && currentPage == "Monitor" && tickN % 2 == 0) RefreshMonitor();
                if (!bg && Store.Settings.ShowPresence && tickN % Math.Max(10, Store.Settings.PresenceSec) == 0) RefreshPresence();
                if (tickN % Math.Max(10, Store.Settings.WatcherSec) == 0) RunWatcher();
                if (Store.Settings.AntiAfk && (DateTime.Now - lastAntiAfk).TotalMinutes >= Math.Max(1, Store.Settings.AntiAfkMin)
                    && (macroForm == null || macroForm.IsDisposed || !macroForm.Busy)) RunAntiAfk();
            }
            catch (Exception ex) { Log.Error("timer", ex); }
        }

        void UpdateMultiChip()
        {
            string st = MultiInstance.Enabled ? MultiInstance.State : "Off";
            string label = "Multi-instance   " + st;
            if (lblMulti.Text != label)
            {
                lblMulti.Text = label;
                string hint = st == "Waiting" ? "Close Roblox first, then reopen MultiHub." :
                    st == "Active" ? "Multi-instance is active." : "Review multi-instance settings.";
                Ui.Tips.SetToolTip(lblMulti, hint + " Click to open Settings.");
            }
            lblMulti.ForeColor = st == "Active" ? Theme.Good : st == "Off" ? Theme.Muted :
                st == "Waiting" ? Theme.Warn : Theme.Bad;
        }

        string CpuText(double v)
        {
            return UsageMonitor.CpuAvailable ? v.ToString("0.0") + "%" : "n/a";
        }

        void UpdateStats()
        {
            if (statRun == null) return;
            int count = UsageMonitor.Count;
            statRun.Value.Text = runningIds.Count + " / " + Store.Accounts.Count;
            statRun.Sub.Text = count == 0 ? "nothing running" : count + " Roblox window(s)";
            statCpu.Value.Text = count == 0 ? "0%" : CpuText(UsageMonitor.TotalCpu);
            statRam.Value.Text = Util.FormatBytes(UsageMonitor.TotalRam);
            if (count == 0)
            {
                statCpu.Sub.Text = "-";
                statRam.Sub.Text = "-";
            }
            else
            {
                statCpu.Sub.Text = "avg " + CpuText(UsageMonitor.TotalCpu / count) + " per account";
                statRam.Sub.Text = "avg " + Util.FormatBytes(UsageMonitor.TotalRam / count) + " per account";
            }
            if (lblPerfLive != null)
                lblPerfLive.Text = count == 0
                    ? "Right now: no Roblox window is running."
                    : count + (count == 1 ? " client" : " clients") + "   ·   CPU " + CpuText(UsageMonitor.TotalCpu) + "   ·   RAM " + Util.FormatBytes(UsageMonitor.TotalRam)
                      + Environment.NewLine + "Average per client   ·   CPU " + CpuText(UsageMonitor.TotalCpu / count) + "   ·   RAM " + Util.FormatBytes(UsageMonitor.TotalRam / count);
            UpdateFooterButtons();
            if (currentPage == "Home") RefreshOverview();
        }

        async void RunWatcher()
        {
            if (watcherBusy || launchingDesktop > 0) return;
            watcherBusy = true;
            try { await Launcher.WatcherTick(AddLog); }
            catch (Exception ex) { Log.Error("watcher", ex); }
            watcherBusy = false;
            UpdateStatusCells();
        }

        // =====================================================================
        //  Form lifecycle
        // =====================================================================
        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            ScaleLayout();
            // never let the window be bigger than the screen (small laptops / high DPI scaling)
            Rectangle wa = Screen.FromControl(this).WorkingArea;
            MinimumSize = new Size(Math.Min(MinimumSize.Width, wa.Width), Math.Min(MinimumSize.Height, wa.Height));
            if (Width > wa.Width || Height > wa.Height)
            {
                Size = new Size(Math.Min(Width, wa.Width), Math.Min(Height, wa.Height));
                Location = new Point(wa.Left + (wa.Width - Width) / 2, wa.Top + (wa.Height - Height) / 2);
            }
            RestoreWorkspaceSplit();
            UpdateMultiChip();
            UsageMonitor.Update();
            UpdateStatusCells();
            if (startMinimized) WindowState = FormWindowState.Minimized;
            FirstRun();
            if (Store.Settings.MultiInstance) MultiInstance.Start();
            StartupChecks();
            RefreshPresence();
            StartMemOnLaunch();
            DiscordBot.CommandRunner = RunBotCommand;
            DiscordBot.Apply();
            if (Store.Settings.UpdateShield) RobloxVersions.StartGuard();
            if (Store.Settings.CheckLoginsAtStartup) CheckLoginsOnStartup();
            if (Store.Settings.CheckUpdates) CheckUpdatesOnStartup();
            if (!string.IsNullOrEmpty(Store.Settings.StartupPreset)) RunStartupPreset();
        }

        void FirstRun()
        {
            if (Store.Settings.FirstRunDone) return;
            string msg = "Welcome to Roblox MultiHub!\r\n\r\n"
                + "To run several Roblox accounts at once the app has to hold Roblox's 'single instance' lock objects "
                + "(ROBLOX_singletonMutex / ROBLOX_singletonEvent). Nothing is injected into Roblox or modified.\r\n\r\n"
                + "Please know: Roblox's anti-cheat team has said that running multiple clients may be treated as abusive behaviour, "
                + "and Roblox can change the client at any time. You use this at your own risk, with your own accounts.\r\n\r\n"
                + "Turn multi-instance ON now?  (You can change this any time in Settings.)";
            DialogResult r = MessageBox.Show(this, msg, "Roblox MultiHub - first run", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
            Store.Settings.FirstRunDone = true;
            Store.Settings.MultiInstance = r == DialogResult.Yes;
            Store.SaveSettings();
            SyncSettingsControls();
        }

        void StartupChecks()
        {
            try
            {
                if (Store.Settings.MultiInstance && Launcher.RobloxPids().Count > 0 && Launcher.Instances.Count == 0)
                    AddLog("NOTE: Roblox is already running (started by Windows or by you earlier). Multi-instance only works for clients started AFTER this app is holding the lock. Use Settings > 'Close all Roblox processes'.");
                if (Launcher.FindRobloxExe() == null && !Launcher.ProtocolRegistered())
                    AddLog("NOTE: Roblox does not seem to be installed for this Windows user. Install it from roblox.com first.");
            }
            catch (Exception ex) { Log.Error("StartupChecks", ex); }
        }

        // ---- run lighter while minimized ----
        bool bgModeOn;

        [System.Runtime.InteropServices.DllImport("psapi.dll")]
        static extern bool EmptyWorkingSet(IntPtr hProcess);

        protected override void OnSizeChanged(EventArgs e)
        {
            base.OnSizeChanged(e);
            try { SetBackgroundMode(Store.Settings.BackgroundLight && WindowState == FormWindowState.Minimized); }
            catch (Exception ex) { Log.Error("bgmode", ex); }
        }

        void SetBackgroundMode(bool on)
        {
            if (on == bgModeOn) return;
            bgModeOn = on;
            try
            {
                using (System.Diagnostics.Process me = System.Diagnostics.Process.GetCurrentProcess())
                {
                    me.PriorityClass = on
                        ? System.Diagnostics.ProcessPriorityClass.BelowNormal
                        : System.Diagnostics.ProcessPriorityClass.Normal;
                    if (on)
                    {
                        // pause the UI animation loop and hand idle pages back to the OS
                        if (logAnim != null) logAnim.Stop();
                        Anim.Clear();
                        try { EmptyWorkingSet(me.Handle); } catch (Exception) { }
                    }
                }
            }
            catch (Exception ex) { Log.Error("bgmode set", ex); }
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            try
            {
                if (WindowState == FormWindowState.Normal)
                {
                    Store.Settings.WinW = ClientSize.Width;
                    Store.Settings.WinH = ClientSize.Height;
                    Store.Settings.SplitW = split.SplitterDistance;
                }
                Store.SaveSettings();
                Store.SaveAccounts();
                UnregisterHotkeys();
                DiscordRpc.Stop();
                DiscordBot.CommandRunner = null;
                DiscordBot.Stop();
                if (Store.Settings.MaxAlts) MaxAlts.Reset();
                RamCap.Reset();

                // full reset: close EVERY Roblox process and confirm they are gone before we release
                // anything, so the machine is exactly as before the app ran - and a restart is clean
                int n = Launcher.KillAllRoblox();
                if (n > 0)
                {
                    Log.Write("Close: closing " + n + " Roblox process(es)...");
                    for (int i = 0; i < 40 && Launcher.RobloxPids().Count > 0; i++) System.Threading.Thread.Sleep(250);
                    foreach (int pid in Launcher.RobloxPids()) Launcher.KillPid(pid);   // stubborn ones
                    for (int i = 0; i < 8 && Launcher.RobloxPids().Count > 0; i++) System.Threading.Thread.Sleep(250);
                    Log.Write(Launcher.RobloxPids().Count == 0
                        ? "Close: all Roblox processes confirmed gone."
                        : "Close: " + Launcher.RobloxPids().Count + " Roblox process(es) would not close - close them yourself.");
                }

                // release the multi-instance locks ONLY after the clients are dead, so the next
                // start finds a clean slate (this also releases the memory helper's parent link)
                MultiInstance.Stop();
                if (browserCts != null) browserCts.Cancel();
            }
            catch (Exception) { }
            base.OnFormClosing(e);
        }

        // =====================================================================
        //  Accounts panel
        // =====================================================================
        void BuildAccounts()
        {
            TableLayoutPanel t = new TableLayoutPanel();
            t.Dock = DockStyle.Fill;
            t.ColumnCount = 1;
            t.RowCount = 4;
            t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            t.RowStyles.Add(new RowStyle(SizeType.Absolute, 43));
            t.RowStyles.Add(new RowStyle(SizeType.Absolute, 65));
            t.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            t.RowStyles.Add(new RowStyle(SizeType.Absolute, 46));
            t.Margin = Padding.Empty;
            t.Tag = "card";
            leftHost.Controls.Add(t);

            BuildMenus();

            BuildAccountToolbar(t);

            // ---- the two views share one cell ----
            Panel viewHost = new Panel();
            viewHost.Dock = DockStyle.Fill;
            viewHost.Margin = new Padding(0, 6, 0, 0);   // breathing room below the filter band
            viewHost.Tag = "card";

            lv = new AccountList { ShowItemToolTips = true, AccessibleName = "Accounts" };
            lv.Dock = DockStyle.Fill;
            lv.View = View.Details;
            lv.FullRowSelect = true;
            lv.MultiSelect = true;
            lv.HideSelection = false;
            lv.OwnerDraw = true;
            lv.HeaderStyle = ColumnHeaderStyle.None;     // no table header: every row draws its own, resizable layout
            lv.Tag = "rows";
            ImageList rowHeight = new ImageList();
            rowHeight.ImageSize = new Size(1, 56);        // makes every row tall enough for the profile picture
            lv.SmallImageList = rowHeight;
            lv.Columns.Add("", 400);
            lv.AllowDrop = true;
            lv.DrawItem += LvDrawItem;
            lv.DrawSubItem += delegate(object s, DrawListViewSubItemEventArgs e) { };
            lv.ClientSizeChanged += delegate { FitListColumn(); };
            lv.HandleCreated += delegate { FitListColumn(); };
            lv.DoubleClick += delegate { EditSelected(); };
            lv.SelectedIndexChanged += LvSelectionChanged;
            lv.ContextMenuStrip = accMenu;
            lv.DragEnter += LvDragEnter;
            lv.DragDrop += LvDragDrop;
            lv.KeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Delete) RemoveSelected();
                else if (e.Control && e.KeyCode == Keys.A) { foreach (ListViewItem it in lv.Items) it.Selected = true; }
            };

            cardHost = new FlowLayoutPanel();
            Util.SetBuf(cardHost);                 // cards glide to new slots; buffer so they do not tear
            cardHost.Dock = DockStyle.Fill;
            cardHost.AutoScroll = true;
            cardHost.WrapContents = true;
            cardHost.FlowDirection = FlowDirection.LeftToRight;
            cardHost.Padding = new Padding(2, 4, 2, 4);
            cardHost.Tag = "card";
            cardHost.Visible = false;
            cardHost.AllowDrop = true;
            cardHost.DragEnter += LvDragEnter;
            cardHost.DragDrop += LvDragDrop;
            cardHost.Resize += delegate { LayoutCards(); };

            viewHost.Controls.Add(lv);
            viewHost.Controls.Add(cardHost);
            BuildEmptyAccounts(viewHost);
            t.Controls.Add(viewHost, 0, 2);
            BuildAccountFooter(t);
        }

        void FitListColumn()
        {
            if (lv == null || lv.Columns.Count == 0) return;
            int w = Math.Max(200, lv.ClientSize.Width);
            if (lv.Columns[0].Width != w) lv.Columns[0].Width = w;
        }

        void BuildMenus()
        {
            addMenu = Ui.Menu();
            addMenu.Items.Add(Ui.Item("Log in with a browser...", delegate { AddByBrowser(); }));
            addMenu.Items.Add(Ui.Item("Add several with username:password...", delegate { AddSeveralByBrowser(); }));
            addMenu.Items.Add(Ui.Item("Paste cookie(s)...", delegate { AddByPaste(); }));
            addMenu.Items.Add(Ui.Item("Import cookies from a file...", delegate { AddByFile(); }));
            addMenu.Items.Add(new ToolStripSeparator());
            addMenu.Items.Add(Ui.Item("Tip: you can also drag a text file or text onto the accounts", null));
            addMenu.Items[addMenu.Items.Count - 1].Enabled = false;

            accMenu = Ui.Menu();
            accMenu.Items.Add(Ui.Item("Launch selected", delegate { LaunchSelected(); }));
            accMenu.Items.Add(new ToolStripSeparator());
            ToolStripMenuItem copy = Ui.Item("Copy", null);
            copy.DropDownItems.Add(Ui.Item("Username", delegate { CopyField(delegate(Account a) { return a.Username; }); }));
            copy.DropDownItems.Add(Ui.Item("Password", delegate { CopyField(delegate(Account a) { return a.Password; }); }));
            copy.DropDownItems.Add(Ui.Item("Username:Password", delegate { CopyField(delegate(Account a) { return a.Username + ":" + a.Password; }); }));
            copy.DropDownItems.Add(Ui.Item("User ID", delegate { CopyField(delegate(Account a) { return a.UserId.ToString(); }); }));
            copy.DropDownItems.Add(Ui.Item("Cookie (.ROBLOSECURITY) - keep secret!", delegate { CopyField(delegate(Account a) { return a.Cookie; }); }));
            accMenu.Items.Add(copy);
            accMenu.Items.Add(Ui.Item("Show account details (age, Robux, Premium)", delegate { ShowDetails(); }));
            accMenu.Items.Add(Ui.Item("Copy a fresh login ticket", delegate { CopyTicket(); }));
            accMenu.Items.Add(Ui.Item("Open profile in browser", delegate { OpenProfile(); }));
            accMenu.Items.Add(Ui.Item("Refresh cookie (rotates it, signs out other sessions)", delegate { RotateSelected(); }));
            accMenu.Items.Add(new ToolStripSeparator());
            ToolStripMenuItem sort = Ui.Item("Sort accounts by", null);
            sort.DropDownItems.Add(Ui.Item("My own order (Up / Down buttons)", delegate { SetSort(-1); }));
            sort.DropDownItems.Add(Ui.Item("Name  (click again to reverse)", delegate { SetSort(1); }));
            sort.DropDownItems.Add(Ui.Item("Group", delegate { SetSort(2); }));
            sort.DropDownItems.Add(Ui.Item("Status", delegate { SetSort(3); }));
            sort.DropDownItems.Add(Ui.Item("CPU usage", delegate { SetSort(4); }));
            sort.DropDownItems.Add(Ui.Item("Last used", delegate { SetSort(5); }));
            accMenu.Items.Add(sort);
            miGroup = Ui.Item("Move to group", null);
            accMenu.Items.Add(miGroup);
            accMenu.Items.Add(Ui.Item("Check logins", delegate { CheckAccounts(); }));
            accMenu.Items.Add(Ui.Item("Edit...", delegate { EditSelected(); }));
            accMenu.Items.Add(Ui.Item("Remove", delegate { RemoveSelected(); }));
            accMenu.Opening += delegate { RebuildGroupMenu(); };
            StyleMenus();
        }

        void RebuildGroupMenu()
        {
            miGroup.DropDownItems.Clear();
            miGroup.DropDownItems.Add(Ui.Item("(no group)", delegate { SetGroup(""); }));
            foreach (string g in Store.AllGroups())
            {
                string name = g;
                miGroup.DropDownItems.Add(Ui.Item(name, delegate { SetGroup(name); }));
            }
            miGroup.DropDownItems.Add(new ToolStripSeparator());
            miGroup.DropDownItems.Add(Ui.Item("New group...", delegate
            {
                string n = Dialogs.Prompt(this, "New group", "Name of the new group:", "");
                if (!string.IsNullOrEmpty(n)) SetGroup(n);
            }));
            foreach (ToolStripItem it in miGroup.DropDownItems) StyleItem(it);
        }

        // =====================================================================
        //  Accounts and selection
        // =====================================================================
        void SetSort(int col)
        {
            if (col < 0) { sortCol = -1; sortAsc = true; }
            else if (sortCol == col) sortAsc = !sortAsc;
            else { sortCol = col; sortAsc = true; }
            RefreshAccountList();
            NudgeList();
        }

        void LvSelectionChanged(object sender, EventArgs e)
        {
            if (suspendSel) return;
            HashSet<string> ids = new HashSet<string>();
            foreach (ListViewItem it in lv.SelectedItems)
            {
                Account a = it.Tag as Account;
                if (a != null) ids.Add(a.Id);
            }
            selected = ids;
            UpdateCount();
            OnAccountSelectionChanged();
        }

        // =====================================================================
        //  Card view
        // =====================================================================
        void SetView(bool cardsOn)
        {
            Control from = cardsView ? (cardHost.Visible ? (Control)cardHost : null) : (lv.Visible ? (Control)lv : null);
            cardsView = cardsOn;
            Store.Settings.View = cardsOn ? "Cards" : "List";
            Store.SaveSettings();
            Control to = cardsOn ? (Control)cardHost : lv;
            if (cardsOn) RebuildCards();
            ApplySelectionToViews();
            StyleViewButtons();

            // the views cross-fade by sliding the incoming one over the outgoing, same as pages -
            // an instant swap here was one of the remaining snaps
            if (lv.Items.Count == 0 || from == null || to == from || !Store.Settings.Animations)
            {
                lv.Visible = lv.Items.Count > 0 && !cardsOn;
                cardHost.Visible = lv.Items.Count > 0 && cardsOn;
                return;
            }
            Size sz = from.Size;
            Point home = from.Location;
            to.Size = sz;
            to.Location = home;
            to.Visible = true;
            to.BringToFront();
            Anim.Go("setview", Anim.Ms, delegate(float e)
            {
                to.Location = new Point(home.X, home.Y + (int)((1f - e) * 26));       // slides up into place
            }, delegate
            {
                from.Visible = false;
                to.Dock = DockStyle.Fill;
            });
        }

        void RebuildCards()
        {
            if (cardHost == null) return;
            cardHost.SuspendLayout();
            Dictionary<string, Point> oldPos = new Dictionary<string, Point>();
            foreach (AccountCard c in cardHost.Controls.Cast<Control>().OfType<AccountCard>().ToList())
                oldPos[c.Account.Id] = c.Location;
            foreach (Control old in cardHost.Controls.Cast<Control>().ToList())
            {
                cardHost.Controls.Remove(old);
                old.Dispose();
            }
            cards.Clear();
            RebuildRunningIds();
            foreach (Account a in FilteredAccounts())
            {
                AccountCard card = new AccountCard(a);
                card.CardClicked += OnCardClicked;
                card.LaunchClicked += OnCardLaunch;
                card.MenuClicked += OnCardMenu;
                card.GameCommitted += OnCardGame;
                cards[a.Id] = card;
                cardHost.Controls.Add(card);
                Theme.Apply(card);
                RefreshCard(card);
            }
            LayoutCards();
            cardHost.ResumeLayout(true);
            // cards that already existed glide to their new slot instead of teleporting (sorting, filtering)
            foreach (KeyValuePair<string, AccountCard> kv in cards)
            {
                Point from;
                if (!oldPos.TryGetValue(kv.Key, out from) || from == kv.Value.Location) continue;
                AccountCard c = kv.Value;
                Point to = c.Location;
                Point d = new Point(to.X - from.X, to.Y - from.Y);
                c.Location = from;
                Anim.Go("card" + kv.Key, 260, delegate(float e)
                {
                    c.Location = new Point(from.X + (int)(d.X * e), from.Y + (int)(d.Y * e));
                }, delegate { c.Location = to; });
            }
        }

        // the list briefly settles down into place after its order changed (sort, filter, view switch)
        void NudgeList()
        {
            if (lv == null || !lv.Visible) return;
            Anim.Go("lvnudge", 170, delegate(float e) { lv.Padding = new Padding(0, (int)((1f - e) * 12), 0, 0); }, null);
        }

        // 1 column in a narrow panel, 2+ columns when you drag the splitter wider.
        void LayoutCards()
        {
            if (cardHost == null || cardHost.Controls.Count == 0) return;
            int avail = cardHost.ClientSize.Width - cardHost.Padding.Horizontal - 2;
            int gap = 10;
            int minW = 330;
            int cols = Math.Max(1, (avail + gap) / (minW + gap));
            int w = Math.Max(262, avail / cols - gap);
            cardHost.SuspendLayout();
            foreach (Control c in cardHost.Controls) c.Width = w;
            cardHost.ResumeLayout(true);
        }

        void PillFor(Account a, out string text, out Color color)
        {
            LiveInfo li = AppState.Live(a);
            if (li.Locked) { text = "Account locked"; color = Theme.Bad; return; }
            if (li.CookieBad) { text = "Cookie expired"; color = Theme.Bad; return; }
            if (runningIds.Contains(a.Id)) { text = "Running"; color = Theme.Good; return; }
            if (li.PresenceType == 2) { text = "In game"; color = Theme.Good; }
            else if (li.PresenceType == 3) { text = "Studio"; color = Theme.Purple; }
            else if (li.PresenceType == 1) { text = "Online"; color = Theme.Info; }
            else if (li.PresenceType == 0) { text = "Offline"; color = Theme.Muted; }
            else { text = "Not checked"; color = Theme.Muted; }
        }

        string GameText(Account a)
        {
            if (!string.IsNullOrEmpty(a.GameLink)) return a.GameLink;
            if (Util.ParsePlaceId(a.SavedPlaceId) > 0) return "https://www.roblox.com/games/" + a.SavedPlaceId.Trim();
            return "";
        }

        void RefreshCard(AccountCard card)
        {
            Account a = card.Account;
            string pill;
            Color pc;
            PillFor(a, out pill, out pc);
            bool running = runningIds.Contains(a.Id);
            string last = a.LastUsedTicks > 0 ? "last used " + Util.Ago(a.LastUsedTicks) : "never launched here";
            string info;
            double cpu;
            long ram;
            if (running && UsageFor(a, out cpu, out ram)) info = "CPU " + CpuText(cpu) + "   ·   RAM " + Util.FormatBytes(ram);
            else info = last;
            int slot = Store.Settings.DesktopSlots.IndexOf(a.Id);
            string user = slot < 0 ? "Unassigned" : "Desktop " + (slot / 4 + 1);
            if (!string.IsNullOrEmpty(a.Group)) user += "   ·   " + a.Group;
            if (DisplayName(a) != a.Username) user += "   ·   @" + a.Username;
            card.SetState(DisplayName(a), user, info, pill, pc, running, GameText(a), selected.Contains(a.Id));
        }

        void OnCardClicked(AccountCard card, bool ctrl)
        {
            string id = card.Account.Id;
            if (ctrl) { if (!selected.Remove(id)) selected.Add(id); }
            else { selected.Clear(); selected.Add(id); }
            ApplySelectionToViews();
            OnAccountSelectionChanged();
            UpdateCount();
        }

        void OnCardLaunch(AccountCard card)
        {
            Account a = card.Account;
            if (runningIds.Contains(a.Id)) StopAccount(a);
            else LaunchOne(a);
        }

        void OnCardMenu(AccountCard card)
        {
            if (!selected.Contains(card.Account.Id))
            {
                selected.Clear();
                selected.Add(card.Account.Id);
                ApplySelectionToViews();
                OnAccountSelectionChanged();
                UpdateCount();
            }
            accMenu.Show(card.MenuButton, new Point(0, card.MenuButton.Height));
        }

        void OnCardGame(AccountCard card, string text)
        {
            Account a = card.Account;
            a.GameLink = text;
            long pid = Util.ParsePlaceId(text);
            a.SavedPlaceId = pid > 0 ? pid.ToString() : "";
            string share = ShareCodeOf(text);
            if (pid > 0) AddLog(AppState.Name(a) + " will join place " + pid + " when launched.");
            else if (share.Length > 0) AddLog(AppState.Name(a) + " will join its private server (share link) when launched.");
            else if (text.Length > 0) AddLog("No Place ID found in the game text of " + AppState.Name(a) + " - use a roblox.com/games/... link, a share link, or a number.");
            Store.SaveAccounts();
        }

        void ApplySelectionToViews()
        {
            suspendSel = true;
            foreach (ListViewItem it in lv.Items)
            {
                Account a = it.Tag as Account;
                bool on = a != null && selected.Contains(a.Id);
                if (it.Selected != on) it.Selected = on;
            }
            suspendSel = false;
            foreach (KeyValuePair<string, AccountCard> kv in cards)
            {
                bool on = selected.Contains(kv.Key);
                if (kv.Value.Selected != on) { kv.Value.Selected = on; kv.Value.Invalidate(); }
            }
            UpdateCount();
        }

        // =====================================================================
        //  List content
        // =====================================================================
        string DisplayName(Account a)
        {
            if (!string.IsNullOrEmpty(a.Alias)) return a.Alias;
            if (!string.IsNullOrEmpty(a.DisplayName)) return a.DisplayName;
            return a.Username;
        }

        string StatusText(Account a)
        {
            LiveInfo li = AppState.Live(a);
            if (li.Locked) return "Account locked (HTTP 403) - Roblox blocked this account";
            if (li.CookieBad) return "Cookie expired - Edit > replace cookie";
            string s = li.Where;
            if (runningIds.Contains(a.Id)) return string.IsNullOrEmpty(s) ? "Running (launched here)" : "Running - " + s;
            return s;
        }

        bool UsageFor(Account a, out double cpu, out long ram)
        {
            cpu = 0;
            ram = 0;
            bool any = false;
            foreach (Instance i in Launcher.Instances.ToList())
            {
                if (i.Account != a) continue;
                UsageSample s;
                if (UsageMonitor.Samples.TryGetValue(i.Pid, out s))
                {
                    cpu += s.Cpu;
                    ram += s.Ram;
                    any = true;
                }
            }
            return any;
        }

        string UsageText(Account a)
        {
            double cpu;
            long ram;
            if (runningIds.Contains(a.Id) && UsageFor(a, out cpu, out ram)) return CpuText(cpu) + "  ·  " + Util.FormatBytes(ram);
            return "";
        }

        double CpuOf(Account a)
        {
            double cpu;
            long ram;
            return UsageFor(a, out cpu, out ram) ? cpu : -1;
        }

        List<Account> FilteredAccounts()
        {
            string q = tbSearch == null ? "" : tbSearch.Text.Trim().ToLowerInvariant();
            string grp = (cbGroupFilter == null || cbGroupFilter.SelectedItem == null) ? "All groups" : cbGroupFilter.SelectedItem.ToString();
            IEnumerable<Account> list = Store.Accounts;
            if (q.Length > 0)
                list = list.Where(a => (a.Username + " " + a.Alias + " " + a.Description + " " + a.Group + " " + a.DisplayName).ToLowerInvariant().Contains(q));
            if (grp == "(no group)") list = list.Where(a => string.IsNullOrEmpty(a.Group));
            else if (grp != "All groups") list = list.Where(a => a.Group == grp);

            if (sortCol == 1) list = sortAsc ? list.OrderBy(a => DisplayName(a), StringComparer.OrdinalIgnoreCase) : list.OrderByDescending(a => DisplayName(a), StringComparer.OrdinalIgnoreCase);
            else if (sortCol == 2) list = sortAsc ? list.OrderBy(a => a.Group, StringComparer.OrdinalIgnoreCase) : list.OrderByDescending(a => a.Group, StringComparer.OrdinalIgnoreCase);
            else if (sortCol == 3) list = sortAsc ? list.OrderBy(a => StatusText(a), StringComparer.OrdinalIgnoreCase) : list.OrderByDescending(a => StatusText(a), StringComparer.OrdinalIgnoreCase);
            else if (sortCol == 4) list = sortAsc ? list.OrderBy(a => CpuOf(a)) : list.OrderByDescending(a => CpuOf(a));
            else if (sortCol == 5) list = sortAsc ? list.OrderByDescending(a => a.LastUsedTicks) : list.OrderBy(a => a.LastUsedTicks);
            else list = list.OrderBy(a => a.Group ?? "", StringComparer.OrdinalIgnoreCase).ThenBy(a => a.Order);
            return list.ToList();
        }

        public List<Account> SelectedAccounts()
        {
            List<Account> res = new List<Account>();
            foreach (Account a in FilteredAccounts())
                if (selected.Contains(a.Id)) res.Add(a);
            return res;
        }

        void RebuildGroupFilter()
        {
            string keep = cbGroupFilter.SelectedItem == null ? "All groups" : cbGroupFilter.SelectedItem.ToString();
            suspendSel = true;
            cbGroupFilter.Items.Clear();
            cbGroupFilter.Items.Add("All groups");
            cbGroupFilter.Items.Add("(no group)");
            foreach (string g in Store.AllGroups()) cbGroupFilter.Items.Add(g);
            int idx = cbGroupFilter.Items.IndexOf(keep);
            cbGroupFilter.SelectedIndex = idx >= 0 ? idx : 0;
            suspendSel = false;
        }

        public void RefreshAccountList()
        {
            if (lv == null) return;
            selected.IntersectWith(Store.Accounts.Select(x => x.Id));
            RebuildGroupFilter();
            RebuildRunningIds();
            RefreshDesktopPicker();
            suspendSel = true;
            lv.BeginUpdate();
            lv.Items.Clear();
            foreach (Account a in FilteredAccounts())
            {
                ListViewItem it = new ListViewItem("");
                it.Tag = a;
                it.Text = DisplayName(a);
                it.ToolTipText = AccountTip(a);
                it.SubItems.Add(DisplayName(a));
                it.SubItems.Add(a.Group ?? "");
                it.SubItems.Add(StatusText(a));
                it.SubItems.Add(UsageText(a));
                lv.Items.Add(it);
                if (selected.Contains(a.Id)) it.Selected = true;
            }
            lv.EndUpdate();
            lv.Visible = lv.Items.Count > 0 && !cardsView;
            cardHost.Visible = lv.Items.Count > 0 && cardsView;
            suspendSel = false;
            if (cardsView) RebuildCards();
            UpdateCount();
            OnAccountSelectionChanged();
            UpdateStats();
        }

        void RebuildRunningIds()
        {
            HashSet<string> ids = new HashSet<string>();
            foreach (Instance i in Launcher.Instances.ToList())
                if (Launcher.IsAlive(i.Pid)) ids.Add(i.Account.Id);
            runningIds = ids;
        }

        // Cheap in-place refresh (keeps selection, scroll position and typing in the card fields).
        void UpdateStatusCells()
        {
            if (lv == null) return;
            RebuildRunningIds();
            if (currentPage == "Launch") RefreshDesktopPicker();
            if (cardsView)
            {
                foreach (AccountCard c in cardHost.Controls.OfType<AccountCard>()) RefreshCard(c);
            }
            else
            {
                lv.BeginUpdate();
                foreach (ListViewItem it in lv.Items)
                {
                    Account a = it.Tag as Account;
                    if (a == null) continue;
                    it.ToolTipText = AccountTip(a);
                    it.SubItems[3].Text = StatusText(a);
                    it.SubItems[4].Text = UsageText(a);
                }
                lv.EndUpdate();
                lv.Invalidate();
            }
            UpdateStats();
        }

        // =====================================================================
        //  Adding accounts
        // =====================================================================
        async Task<bool> AddCookie(string cookie)
        {
            UserInfo u = await Api.Authenticated(cookie);
            if (!u.Valid)
            {
                AddLog("Cookie rejected (" + u.Error + "): " + Util.Trunc(cookie, 38));
                return false;
            }
            Account existing = Store.Accounts.FirstOrDefault(x => x.UserId == u.Id);
            if (existing != null)
            {
                existing.Cookie = cookie;
                existing.Username = u.Name;
                existing.DisplayName = u.Display;
                AppState.Live(existing).CookieBad = false;
                existing.LoginLost = false;
                AddLog("Updated the cookie of existing account " + u.Name + ".");
            }
            else
            {
                Account a = new Account();
                a.Cookie = cookie;
                a.UserId = u.Id;
                a.Username = u.Name;
                a.DisplayName = u.Display;
                a.Order = Store.Accounts.Count;
                Store.Accounts.Add(a);
                AddLog("Added account " + u.Name + ".");
            }
            Store.SaveAccounts();
            return true;
        }

        async void AddByBrowser()
        {
            if (browserCts != null)
            {
                browserCts.Cancel();
                return;
            }
            browserCts = new System.Threading.CancellationTokenSource();
            try
            {
                string cookie = await BrowserLogin.GetCookie(AddLog, browserCts.Token, async delegate(string c)
                {
                    UserInfo u = await Api.Authenticated(c);
                    return u.Valid;
                });
                if (cookie != null)
                {
                    await AddCookie(cookie);
                    RefreshAccountList();
                    RefreshPresence();
                }
            }
            catch (Exception ex) { Log.Error("AddByBrowser", ex); }
            browserCts = null;
        }

        // Opens a prefilled browser login for each "username:password" line, one after another.
        // The user presses Log In on each; the cookie is captured and the account added automatically.
        async void AddSeveralByBrowser()
        {
            if (browserCts != null) { browserCts.Cancel(); return; }
            string raw = Dialogs.PasteUserPass(this);
            if (raw == null) return;

            List<string[]> pairs = new List<string[]>();
            foreach (string line in raw.Replace("\r\n", "\n").Split('\n'))
            {
                string s = line.Trim();
                int sep = s.IndexOf(':');
                if (sep <= 0) continue;
                string user = s.Substring(0, sep).Trim();
                string pass = s.Substring(sep + 1);     // keep the password exactly, even with spaces
                if (user.Length > 0) pairs.Add(new string[] { user, pass });
            }
            if (pairs.Count == 0) { AddLog("No valid username:password lines were found."); return; }

            AddLog("Adding " + pairs.Count + " account(s) with username:password. A browser opens for each - press 'Log In' on each window.");
            int added = 0;
            browserCts = new System.Threading.CancellationTokenSource();
            try
            {
                for (int i = 0; i < pairs.Count; i++)
                {
                    if (browserCts.IsCancellationRequested) break;
                    AddLog("Account " + (i + 1) + " of " + pairs.Count + ": " + pairs[i][0] + " - waiting for you to log in...");
                    string cookie = await BrowserLogin.GetCookie(AddLog, browserCts.Token, async delegate(string c)
                    {
                        UserInfo u = await Api.Authenticated(c);
                        return u.Valid;
                    }, pairs[i][0], pairs[i][1]);
                    if (cookie != null) { if (await AddCookie(cookie)) added++; RefreshAccountList(); RefreshPresence(); }
                    else AddLog("Account " + (i + 1) + " (" + pairs[i][0] + ") was skipped (no login detected).");
                }
            }
            catch (Exception ex) { Log.Error("AddSeveralByBrowser", ex); }
            browserCts = null;
            AddLog("Finished: " + added + " of " + pairs.Count + " account(s) added.");
        }

        void AddByPaste()
        {
            string raw = Dialogs.PasteCookies(this);
            if (raw != null) AddFromText(raw);
        }

        void AddByFile()
        {
            using (OpenFileDialog d = new OpenFileDialog())
            {
                d.Title = "Choose a text file that contains cookies";
                d.Filter = "Text / JSON files|*.txt;*.json;*.csv;*.log|All files|*.*";
                if (d.ShowDialog(this) != DialogResult.OK) return;
                try { AddFromText(File.ReadAllText(d.FileName)); }
                catch (Exception ex) { MessageBox.Show(this, "Could not read that file: " + ex.Message); }
            }
        }

        async void AddFromText(string raw)
        {
            List<string> cookies = Util.ExtractCookies(raw);
            if (cookies.Count == 0)
            {
                MessageBox.Show(this, "No Roblox cookies were found in that text.\r\nA cookie starts with  _|WARNING:-DO-NOT-SHARE-THIS...", "Roblox MultiHub");
                return;
            }
            int ok = 0;
            int bad = 0;
            AddLog("Checking " + cookies.Count + " cookie(s)...");
            foreach (string c in cookies)
            {
                if (await AddCookie(c)) ok++; else bad++;
                await Task.Delay(300);
            }
            AddLog("Import finished: " + ok + " account(s) added/updated, " + bad + " cookie(s) did not work.");
            RefreshAccountList();
            RefreshPresence();
        }

        void LvDragEnter(object sender, DragEventArgs e)
        {
            if (e.Data.GetDataPresent(DataFormats.FileDrop) || e.Data.GetDataPresent(DataFormats.UnicodeText)) e.Effect = DragDropEffects.Copy;
        }

        void LvDragDrop(object sender, DragEventArgs e)
        {
            try
            {
                StringBuilder sb = new StringBuilder();
                string[] files = e.Data.GetData(DataFormats.FileDrop) as string[];
                if (files != null)
                    foreach (string f in files) { try { sb.AppendLine(File.ReadAllText(f)); } catch (Exception) { } }
                string text = e.Data.GetData(DataFormats.UnicodeText) as string;
                if (text != null) sb.AppendLine(text);
                AddFromText(sb.ToString());
            }
            catch (Exception ex) { Log.Error("drop", ex); }
        }

        // =====================================================================
        //  Account actions
        // =====================================================================
        Account FirstSelected()
        {
            List<Account> s = SelectedAccounts();
            return s.Count > 0 ? s[0] : null;
        }

        void EditSelected()
        {
            List<Account> sel = SelectedAccounts();
            if (sel.Count == 0) { AddLog("Select an account first."); return; }
            if (Dialogs.EditAccounts(this, sel))
            {
                foreach (Account a in sel)
                    if (!string.IsNullOrEmpty(a.Group) && !Store.Settings.Groups.Contains(a.Group)) Store.Settings.Groups.Add(a.Group);
                Store.SaveSettings();
                if (sel.Count > 1) AddLog("Saved the changes to " + sel.Count + " accounts.");
                Store.SaveAccounts();
                RefreshAccountList();
            }
        }

        void RemoveSelected()
        {
            List<Account> sel = SelectedAccounts();
            if (sel.Count == 0) return;
            string msg = sel.Count == 1 ? "Remove account '" + AppState.Name(sel[0]) + "' from this app?" : "Remove " + sel.Count + " accounts from this app?";
            if (MessageBox.Show(this, msg + "\r\n(The Roblox account itself is not touched.)", "Remove", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
            foreach (Account a in sel) Store.Accounts.Remove(a);
            Store.RenumberOrder();
            Store.SaveAccounts();
            RefreshAccountList();
        }

        void SetGroup(string group)
        {
            foreach (Account a in SelectedAccounts()) a.Group = group;
            if (!string.IsNullOrEmpty(group) && !Store.Settings.Groups.Contains(group)) Store.Settings.Groups.Add(group);
            Store.SaveAccounts();
            Store.SaveSettings();
            RefreshAccountList();
        }

        void MoveSelected(int dir)
        {
            if (selected.Count == 0) return;
            sortCol = -1;
            List<Account> vis = FilteredAccounts();
            if (vis.Count < 2) return;
            // every selected account shifts one slot; selected accounts that touch each other move
            // as one block (they only swap with an unselected neighbour), keeping their relative order
            if (dir < 0)
            {
                for (int i = 1; i < vis.Count; i++)
                    if (selected.Contains(vis[i].Id) && !selected.Contains(vis[i - 1].Id))
                    {
                        Account t = vis[i]; vis[i] = vis[i - 1]; vis[i - 1] = t;
                    }
            }
            else
            {
                for (int i = vis.Count - 2; i >= 0; i--)
                    if (selected.Contains(vis[i].Id) && !selected.Contains(vis[i + 1].Id))
                    {
                        Account t = vis[i]; vis[i] = vis[i + 1]; vis[i + 1] = t;
                    }
            }
            for (int i = 0; i < vis.Count; i++) vis[i].Order = (i + 1) * 10;
            Store.SaveAccounts();
            RefreshAccountList();
            NudgeList();
        }

        void CopyField(Func<Account, string> get)
        {
            List<Account> sel = SelectedAccounts();
            if (sel.Count == 0) { AddLog("Select an account first."); return; }
            string text = string.Join("\r\n", sel.Select(a => get(a)).ToArray());
            if (string.IsNullOrEmpty(text.Trim())) { AddLog("That field is empty for the selected account."); return; }
            Util.Copy(text);
            AddLog("Copied to clipboard (" + sel.Count + " account(s)).");
        }

        async void CheckAccounts()
        {
            List<Account> list = SelectedAccounts();
            if (list.Count == 0) list = Store.Accounts.ToList();
            if (list.Count == 0) return;
            int good = 0;
            int bad = 0;
            AddLog("Checking " + list.Count + " account(s)...");
            foreach (Account a in list)
            {
                UserInfo u = await Api.Authenticated(a.Cookie);
                LiveInfo li = AppState.Live(a);
                if (u.Valid)
                {
                    a.UserId = u.Id;
                    a.Username = u.Name;
                    a.DisplayName = u.Display;
                    li.CookieBad = false;
                    li.Locked = false;
                    li.LockedAlerted = false;
                    a.LoginLost = false;
                    good++;
                }
                else
                {
                    if (u.Locked)
                    {
                        if (!li.LockedAlerted && Store.Settings.WebhookLocked)
                        {
                            Webhook.Send("Account locked", AppState.Name(a) + " — Roblox returned HTTP 403 (locked / blocked). Unlock it on roblox.com.", Webhook.Red);
                            li.LockedAlerted = true;
                        }
                        li.Locked = true;
                    }
                    else if (u.Error.Contains("expired")) li.CookieBad = true;
                    bad++;
                    AddLog(AppState.Name(a) + ": " + u.Error);
                }
                await Task.Delay(250);
            }
            Store.SaveAccounts();
            RefreshAccountList();
            AddLog("Check done: " + good + " working, " + bad + " not working.");
        }

        async void ShowDetails()
        {
            List<Account> sel = SelectedAccounts();
            if (sel.Count == 0) { AddLog("Select an account first."); return; }
            if (sel.Count > 1) AddLog("Loading the details of " + sel.Count + " accounts...");
            StringBuilder sb = new StringBuilder();
            foreach (Account a in sel)
            {
                if (sel.Count > 1)
                {
                    if (sb.Length > 0) sb.AppendLine();
                    sb.AppendLine("==== " + DisplayName(a) + " (@" + a.Username + ") ====");
                }
                sb.Append(await Api.Details(a));
            }
            string title = "Account details - " + string.Join(" - ", sel.Select(x => x.Username).ToArray());
            Dialogs.ShowText(this, title, sb.ToString());
        }

        async void CopyTicket()
        {
            Account a = FirstSelected();
            if (a == null) { AddLog("Select an account first."); return; }
            TicketResult t = await Api.GetTicket(a.Cookie);
            if (t.Ticket == null) { AddLog("Could not get a ticket: " + t.Error); return; }
            Util.Copy(t.Ticket);
            AddLog("Login ticket copied. It is single-use and expires quickly - do not share it.");
        }

        void OpenProfile()
        {
            Account a = FirstSelected();
            if (a == null || a.UserId <= 0) { AddLog("Select an account first."); return; }
            try { Process.Start(new ProcessStartInfo("https://www.roblox.com/users/" + a.UserId + "/profile") { UseShellExecute = true }); }
            catch (Exception ex) { AddLog("Could not open the browser: " + ex.Message); }
        }

        async void RotateSelected()
        {
            List<Account> sel = SelectedAccounts();
            if (sel.Count == 0) { AddLog("Select an account first."); return; }
            foreach (Account a in sel)
            {
                string nc = await Api.RotateCookie(a.Cookie, AddLog);
                if (nc != null)
                {
                    a.Cookie = nc;
                    AppState.Live(a).CookieBad = false;
                    Store.SaveAccounts();
                    AddLog(AppState.Name(a) + ": cookie refreshed.");
                }
            }
        }

        // =====================================================================
        //  Presence
        // =====================================================================
        async void RefreshPresence()
        {
            if (presenceBusy || !Store.Settings.ShowPresence) return;
            Account src = Store.Accounts.FirstOrDefault(x => x.Cookie.Length > 0 && !AppState.Live(x).CookieBad);
            if (src == null) return;
            List<long> ids = Store.Accounts.Where(x => x.UserId > 0).Select(x => x.UserId).Distinct().ToList();
            if (ids.Count == 0) return;
            presenceBusy = true;
            try
            {
                Dictionary<long, PresenceInfo> map = await Api.Presence(src.Cookie, ids);
                foreach (Account acc in Store.Accounts)
                {
                    PresenceInfo pi;
                    if (!map.TryGetValue(acc.UserId, out pi)) continue;
                    LiveInfo li = AppState.Live(acc);
                    li.PresenceType = pi.Type;
                    if (pi.Type == 2) li.Where = "In game: " + (string.IsNullOrEmpty(pi.Location) ? "(unknown)" : pi.Location);
                    else if (pi.Type == 3) li.Where = "In Roblox Studio";
                    else if (pi.Type == 1) li.Where = "Online (website / app)";
                    else li.Where = "Offline";
                }
            }
            catch (Exception ex) { Log.Error("presence", ex); }
            presenceBusy = false;
            UpdateStatusCells();
        }
    }
}
