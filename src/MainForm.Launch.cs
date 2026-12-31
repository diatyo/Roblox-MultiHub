using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace RobloxMultiHub
{
    public partial class MainForm
    {
        RadioButton rbGame, rbJob, rbPrivate, rbFollow;
        ComboBox cbPlace;
        RoundTextBox tbJob, tbPrivate, tbFollow;
        Button btnRandom;
        NumericUpDown numDelay;
        CheckBox chkUseSaved;
        Button btnLaunch, btnLaunchAll, btnStop;
        Label lblLaunchSel;
        CancellationTokenSource launchCts;
        bool launching;
        readonly Random rng = new Random();

        const int PageW = 600;

        const int LaunchWidth = 556;
        const AnchorStyles StretchAcross = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
        const AnchorStyles PinRight = AnchorStyles.Top | AnchorStyles.Right;
        Panel launchBoard, launchOptions, launchJobRow;
        Label lblLaunchField;
        RoundButton btnSaveLaunch, btnSearchLaunch;

        // The canvas follows the host width. Only the extra Job ID row changes its height.
        static void LaunchItem(Control host, Control control, int x, int y, int width, int height,
                               AnchorStyles anchor = AnchorStyles.Top | AnchorStyles.Left)
        {
            control.AutoSize = false;
            control.SetBounds(x, y, width, height);
            control.Anchor = anchor;
            host.Controls.Add(control);
        }

        static Label LaunchLabel(string caption, string role, Font font)
        {
            Label label = Ui.Lbl(Lang.T(caption), role);
            label.Font = font;
            label.UseMnemonic = false;
            label.AutoEllipsis = true;
            label.TextAlign = ContentAlignment.MiddleLeft;
            return label;
        }

        // A real radio group retains tab, arrow keys and accessibility semantics.
        sealed class DestinationChoice : RadioButton
        {
            bool hot;
            internal DestinationChoice(string text, bool selected, string explanation)
            {
                SetStyle(ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer |
                         ControlStyles.AllPaintingInWmPaint | ControlStyles.ResizeRedraw, true);
                AutoSize = false;
                Text = Lang.T(text);
                Checked = selected;
                Cursor = Cursors.Hand;
                AccessibleDescription = explanation;
                Ui.Tips.SetToolTip(this, explanation);
            }

            protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); hot = true; Invalidate(); }
            protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hot = false; Invalidate(); }
            protected override void OnPaint(PaintEventArgs e)
            {
                if (Width < 8 || Height < 8) return;
                var g = e.Graphics;
                g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                var bounds = new Rectangle(0, 0, Width - 1, Height - 1);
                using (var path = Shapes.Round(bounds, 7))
                using (var brush = new SolidBrush(Checked ? Theme.Sel : (hot ? Theme.Panel2 : Theme.Panel)))
                using (var pen = new Pen(Focused && ShowFocusCues ? Theme.Link : Checked ? Theme.Accent : Theme.Border))
                {
                    g.FillPath(brush, path);
                    g.DrawPath(pen, path);
                }
                TextRenderer.DrawText(g, Text, Checked ? Theme.Bold : Theme.Base, bounds,
                    Checked ? Theme.Link : hot ? Theme.Text : Theme.Muted,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter |
                    TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
            }
        }

        void BuildLaunchPage()
        {
            Panel page = NewPage("Launch");
            page.AutoScroll = true;
            page.Padding = new Padding(PageBuilder.PadX, 16, PageBuilder.PadX, 12);
            // The page host is briefly 200 px wide during construction and page changes.
            // Don't let anchor math collapse edit fields to zero and permanently lose
            // the gap between them and the buttons pinned to the right.
            launchBoard = new BufferedPanel { Tag = "card", Width = LaunchWidth, Height = 490,
                MinimumSize = new Size(458, 0) };
            launchBoard.SuspendLayout();
            LaunchItem(launchBoard, LaunchLabel("Launch", "title", Theme.Big), 0, 0, LaunchWidth, 32, StretchAcross);
            BuildDesktopLaunch(launchBoard);

            LaunchItem(launchBoard, LaunchLabel("Destination", "", Theme.Section), 0, 199, 210, 30);
            btnSaveLaunch = Ui.Btn("Save to selected accounts", 184, delegate { SaveToSelected(); }, "");
            Ui.Tips.SetToolTip(btnSaveLaunch, "Save this place and optional Job ID to the accounts selected on the left. A blank place clears their saved game.");
            LaunchItem(launchBoard, btnSaveLaunch, LaunchWidth - 186, 199, 186, 30, PinRight);

            var modes = new BufferedPanel { Tag = "card" };
            LaunchItem(launchBoard, modes, 0, 239, LaunchWidth, 34, StretchAcross);
            string mode = Store.Settings.LastMode;
            rbGame = new DestinationChoice("Public game", mode == "Game", "Roblox chooses an available server for each account.");
            rbJob = new DestinationChoice("Specific server", mode == "Job", "Pick a public server or paste its Job ID to join that exact server.");
            rbPrivate = new DestinationChoice("Private server", mode == "Private", "Use an invitation or share link for a private server.");
            rbFollow = new DestinationChoice("Follow player", mode == "Follow", "Join a player who allows others to join their current game.");
            var choices = new RadioButton[] { rbGame, rbJob, rbPrivate, rbFollow };
            modes.Controls.AddRange(choices);
            EventHandler positionModes = delegate
            {
                int gap = Math.Max(4, modes.Height / 6);
                for (int i = 0; i < choices.Length; i++)
                {
                    int start = i * (modes.Width + gap) / choices.Length;
                    int end = (i + 1) * (modes.Width + gap) / choices.Length;
                    choices[i].SetBounds(start, 0, Math.Max(1, end - start - gap), modes.Height);
                }
            };
            modes.SizeChanged += positionModes;
            positionModes(null, EventArgs.Empty);

            lblLaunchField = LaunchLabel("Place ID or link", "", Theme.Base);
            LaunchItem(launchBoard, lblLaunchField, 0, 283, 108, 30);
            cbPlace = new DarkCombo { DropDownStyle = ComboBoxStyle.DropDown, Text = Store.Settings.LastPlaceId,
                                      AccessibleName = "Place ID or game link" };
            Ui.Tips.SetToolTip(cbPlace, "Enter a Place ID, paste a game URL or select a recently played game.");
            LaunchItem(launchBoard, cbPlace, 114, 284, 318, 28, StretchAcross);
            btnSearchLaunch = Ui.Btn("Search", 114, delegate { SearchGameForLaunch(); }, "");
            btnSearchLaunch.Glyph = "Search";
            Ui.Tips.SetToolTip(btnSearchLaunch, "Search for a game by name.");
            LaunchItem(launchBoard, btnSearchLaunch, 442, 283, 114, 30, PinRight);
            RefreshRecentCombo();

            tbPrivate = Ui.Txt(442, Store.Settings.LastPrivate);
            tbPrivate.AccessibleName = "Private server link";
            tbPrivate.Tip("Paste the full private server or share link. Your accounts need permission to join.");
            LaunchItem(launchBoard, tbPrivate, 114, 284, 442, 28, StretchAcross);
            tbFollow = Ui.Txt(442, Store.Settings.LastFollow);
            tbFollow.AccessibleName = "Roblox username";
            tbFollow.Tip("Enter the Roblox username of the player you want to join.");
            LaunchItem(launchBoard, tbFollow, 114, 284, 442, 28, StretchAcross);

            launchJobRow = new BufferedPanel { Tag = "card" };
            LaunchItem(launchBoard, launchJobRow, 0, 322, LaunchWidth, 39, StretchAcross);
            LaunchItem(launchJobRow, LaunchLabel("Job ID", "", Theme.Base), 0, 0, 108, 30);
            tbJob = Ui.Txt(232, Store.Settings.LastJobId);
            tbJob.AccessibleName = "Server Job ID";
            tbJob.Tip("Paste the server's Job ID or use a button to choose an open server for this game.");
            LaunchItem(launchJobRow, tbJob, 114, 1, 232, 28, StretchAcross);
            btnRandom = Ui.Btn("Random", 76, delegate { PickRandomServer(); }, "");
            LaunchItem(launchJobRow, btnRandom, 356, 0, 76, 30, PinRight);
            LaunchItem(launchJobRow, Ui.Btn("Pick server...", 114, delegate { PickServerForLaunch(); }, ""), 442, 0, 114, 30, PinRight);

            launchOptions = new BufferedPanel { Tag = "card" };
            LaunchItem(launchBoard, launchOptions, 0, 322, LaunchWidth, 131, StretchAcross);
            chkUseSaved = Ui.Chk(Lang.T("Prefer saved games"), Store.Settings.UseSavedPerAccount, null);
            chkUseSaved.CheckedChanged += delegate { Store.Settings.UseSavedPerAccount = chkUseSaved.Checked; Store.SaveSettings(); };
            string preference = "Accounts with a saved game use it instead of this destination. If all accounts have one, you can leave the destination blank.";
            Ui.Tips.SetToolTip(chkUseSaved, preference);
            LaunchItem(launchOptions, chkUseSaved, 0, 0, 149, 28);
            LaunchItem(launchOptions, new InfoIcon(preference), 150, 4, 20, 20);
            numDelay = Ui.Num(0, 600, Store.Settings.LaunchDelaySec, 68);
            numDelay.AccessibleName = "Seconds between launches";
            numDelay.ValueChanged += delegate { Store.Settings.LaunchDelaySec = (int)numDelay.Value; Store.SaveSettings(); };
            Ui.Tips.SetToolTip(numDelay, "Wait this many seconds before starting the next account.");
            var seconds = LaunchLabel("Delay (seconds)", "muted", Theme.Base);
            seconds.TextAlign = ContentAlignment.MiddleRight;
            LaunchItem(launchOptions, seconds, 340, 0, 138, 28, PinRight);
            LaunchItem(launchOptions, numDelay, 488, Math.Max(0, (28 - numDelay.Height) / 2), 68, numDelay.Height, PinRight);

            LaunchItem(launchOptions, new Panel { Tag = "line" }, 0, 43, LaunchWidth, 1, StretchAcross);
            LaunchItem(launchOptions, LaunchLabel("Manual launch", "", Theme.Section), 0, 55, 140, 27);
            lblLaunchSel = LaunchLabel("Select accounts on the left", "muted", Theme.Base);
            lblLaunchSel.TextAlign = ContentAlignment.MiddleRight;
            LaunchItem(launchOptions, lblLaunchSel, 142, 55, 414, 27, StretchAcross);
            btnLaunch = Ui.Btn("Launch selected", 140, delegate { LaunchSelected(); }, "");
            btnLaunchAll = Ui.Btn("Launch all listed", 140, delegate { LaunchAllListed(); }, "");
            btnStop = Ui.Btn("Stop queue", 98, delegate { StopLaunch(); }, "danger");
            btnStop.Enabled = false;
            Ui.Tips.SetToolTip(btnLaunch, "Start just the accounts selected on the left.");
            Ui.Tips.SetToolTip(btnLaunchAll, "Start every account visible under the current filters, including unselected accounts.");
            Ui.Tips.SetToolTip(btnStop, "Stop the queue after the current account.");
            LaunchItem(launchOptions, btnLaunch, 0, 92, 163, 32);
            LaunchItem(launchOptions, btnLaunchAll, 172, 92, 163, 32);
            LaunchItem(launchOptions, btnStop, 458, 92, 98, 32, PinRight);

            if (!choices.Any(r => r.Checked)) rbGame.Checked = true;
            foreach (RadioButton choice in choices)
                choice.CheckedChanged += delegate(object sender, EventArgs e)
                {
                    if (((RadioButton)sender).Checked) UpdateLaunchModeUi();
                };
            UpdateLaunchModeUi();
            launchBoard.ResumeLayout(true);
            launchBoard.Dock = DockStyle.Top;
            page.Controls.Add(launchBoard);
        }

        void UpdateLaunchModeUi()
        {
            if (cbPlace == null) return;
            bool place = rbGame.Checked || rbJob.Checked;
            // Keep the editable combo enabled while hidden. DarkCombo otherwise
            // changes its style, which can replace a pasted link with empty text.
            cbPlace.Visible = btnSearchLaunch.Visible = btnSaveLaunch.Visible = place;
            tbPrivate.Visible = rbPrivate.Checked;
            tbFollow.Visible = rbFollow.Checked;
            lblLaunchField.Text = Lang.T(place ? "Place ID or link" : rbPrivate.Checked ? "Server link" : "Username");
            launchJobRow.Visible = rbJob.Checked;
            launchOptions.Top = rbJob.Checked ? launchJobRow.Bottom : launchJobRow.Top;
            launchBoard.Height = launchOptions.Bottom;
        }

        // Called whenever the selection in the account list changes.
        void OnAccountSelectionChanged()
        {
            if (lblLaunchSel == null) return;
            List<Account> sel = SelectedAccounts();
            string summary = sel.Count == 0 ? "Select accounts on the left" :
                sel.Count + " selected   ·   " + string.Join(", ", sel.Take(4).Select(a => AppState.Name(a)).ToArray())
                + (sel.Count > 4 ? "  +" + (sel.Count - 4) : "");
            lblLaunchSel.Text = summary;
            Ui.Tips.SetToolTip(lblLaunchSel, summary);
            btnSaveLaunch.Enabled = !launching && sel.Count > 0;
            btnLaunch.Enabled = !launching && sel.Count > 0;
            btnLaunchAll.Enabled = !launching && FilteredAccounts().Count > 0;
        }

        void RefreshRecentCombo()
        {
            string keep = cbPlace.Text;
            cbPlace.Items.Clear();
            foreach (GameEntry g in Store.Settings.Recent)
                cbPlace.Items.Add(g.PlaceId + "  -  " + (string.IsNullOrEmpty(g.Name) ? "(unknown name)" : g.Name));
            cbPlace.Text = keep;
        }

        async void AddRecent(long placeId)
        {
            try
            {
                GameEntry entry = Store.Settings.Recent.FirstOrDefault(x => x.PlaceId == placeId);
                if (entry == null)
                {
                    entry = new GameEntry();
                    entry.PlaceId = placeId;
                    Store.Settings.Recent.Insert(0, entry);
                }
                entry.Ticks = DateTime.UtcNow.Ticks;
                if (string.IsNullOrEmpty(entry.Name)) entry.Name = await Api.PlaceName(placeId);
                Store.Settings.Recent = Store.Settings.Recent.OrderByDescending(x => x.Ticks).Take(25).ToList();
                Store.SaveSettings();
                RefreshRecentCombo();
            }
            catch (Exception ex) { Log.Error("AddRecent", ex); }
        }

        void SaveLaunchFields()
        {
            Store.Settings.LastMode = rbJob.Checked ? "Job" : (rbPrivate.Checked ? "Private" : (rbFollow.Checked ? "Follow" : "Game"));
            Store.Settings.LastPlaceId = cbPlace.Text.Trim();
            Store.Settings.LastJobId = tbJob.Text.Trim();
            Store.Settings.LastPrivate = tbPrivate.Text.Trim();
            Store.Settings.LastFollow = tbFollow.Text.Trim();
            Store.SaveSettings();
        }

        void SaveToSelected()
        {
            List<Account> sel = SelectedAccounts();
            if (sel.Count == 0) { AddLog("Select one or more accounts first."); return; }
            long pid = Util.ParsePlaceId(cbPlace.Text);
            foreach (Account a in sel)
            {
                a.SavedPlaceId = pid > 0 ? pid.ToString() : "";
                a.GameLink = pid > 0 ? "https://www.roblox.com/games/" + pid : "";
                a.SavedJobId = rbJob.Checked ? tbJob.Text.Trim() : "";
            }
            Store.SaveAccounts();
            UpdateStatusCells();
            AddLog("Saved Place " + (pid > 0 ? pid.ToString() : "(none)") + " to " + sel.Count + " account(s).");
        }

        string AnyCookie()
        {
            Account a = FirstSelected();
            if (a == null) a = Store.Accounts.FirstOrDefault(x => x.Cookie.Length > 0 && !AppState.Live(x).CookieBad);
            return a == null ? null : a.Cookie;
        }

        async void PickRandomServer()
        {
            long pid = Util.ParsePlaceId(cbPlace.Text);
            if (pid <= 0) { AddLog("Enter a Place ID first."); return; }
            AddLog("Looking up servers of place " + pid + "...");
            ServerPage sp = await Api.Servers(pid, false, "", AnyCookie());
            if (sp.Error.Length > 0) { AddLog("Could not load servers: " + sp.Error); return; }
            List<ServerInfo> open = sp.Servers.Where(x => x.Playing < x.Max).ToList();
            if (open.Count == 0) { AddLog("No joinable servers found for that place."); return; }
            ServerInfo pick = open[rng.Next(open.Count)];
            tbJob.Text = pick.Id;
            AddLog("Picked server " + pick.Id + " (" + pick.Playing + "/" + pick.Max + " players).");
        }

        void SearchGameForLaunch()
        {
            GameInfo g = Pickers.PickGame(this, AnyCookie());
            if (g == null) return;
            cbPlace.Text = g.PlaceId.ToString();
            if (rbPrivate.Checked || rbFollow.Checked) rbGame.Checked = true;
            AddLog("Game selected: " + g.Name + " (" + g.PlaceId + ").");
            AddRecent(g.PlaceId);
        }

        void PickServerForLaunch()
        {
            long pid = Util.ParsePlaceId(cbPlace.Text);
            if (pid <= 0) { AddLog("Enter a Place ID or use Search to choose a game first."); return; }
            string job = Pickers.PickServer(this, pid, AnyCookie());
            if (job == null) return;
            tbJob.Text = job;
            rbJob.Checked = true;
            AddLog("Server selected: " + job);
        }

        // ---------------- building the join request ----------------
        async Task<LaunchSpec> BuildSpec(Account first)
        {
            LaunchSpec s = new LaunchSpec();
            if (rbGame.Checked || rbJob.Checked)
            {
                long pid = Util.ParsePlaceId(cbPlace.Text);
                if (pid <= 0) { AddLog("Enter a valid Place ID (or paste a game link)."); return null; }
                s.Kind = rbJob.Checked ? "Job" : "Game";
                s.PlaceId = pid;
                if (rbJob.Checked)
                {
                    string j = tbJob.Text.Trim();
                    if (!Util.LooksLikeGuid(j)) { AddLog("The Job ID must look like xxxxxxxx-xxxx-xxxx-xxxx-xxxxxxxxxxxx."); return null; }
                    s.JobId = j;
                }
                return s;
            }
            if (rbPrivate.Checked)
            {
                string link = tbPrivate.Text.Trim();
                if (link.Length == 0) { AddLog("Paste a private server link first."); return null; }
                Match game = Regex.Match(link, @"/games/(\d+)");
                Match code = Regex.Match(link, @"privateServerLinkCode=([^&#\s]+)");
                Match share = Regex.Match(link, @"[?&]code=([A-Za-z0-9]+)");
                if (game.Success && code.Success)
                {
                    s.Kind = "Private";
                    s.PlaceId = long.Parse(game.Groups[1].Value);
                    s.LinkCode = code.Groups[1].Value;
                    return s;
                }
                if (share.Success && link.IndexOf("share", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    AddLog("Resolving the share link...");
                    LaunchSpec r = await Api.ResolveShare(share.Groups[1].Value, first.Cookie);
                    if (r == null)
                    {
                        AddLog("Could not resolve that link. The first selected account must be allowed to use this private server.");
                        return null;
                    }
                    return r;
                }
                AddLog("That does not look like a private server link.");
                return null;
            }
            string name = tbFollow.Text.Trim();
            if (name.Length == 0) { AddLog("Type the username of the player to follow."); return null; }
            UserInfo u = await Api.UserByName(name);
            if (!u.Valid) { AddLog("Could not find user '" + name + "' (" + u.Error + ")."); return null; }
            s.Kind = "Follow";
            s.FollowUserId = u.Id;
            s.FollowName = u.Name;
            List<long> ids = new List<long>();
            ids.Add(u.Id);
            Dictionary<long, PresenceInfo> pr = await Api.Presence(first.Cookie, ids);
            PresenceInfo pi;
            if (pr.TryGetValue(u.Id, out pi))
            {
                if (pi.Type == 2) AddLog(u.Name + " is in a game: " + pi.Location);
                else AddLog("Heads-up: " + u.Name + " does not look like they are in a game right now (or hide it). Roblox may refuse the follow. Launching anyway.");
            }
            return s;
        }

        // The share-link code (new-style roblox.com/share?code=...&type=Server), or "" if the text is not one.
        static string ShareCodeOf(string link)
        {
            if (string.IsNullOrEmpty(link)) return "";
            if (link.IndexOf("share", StringComparison.OrdinalIgnoreCase) < 0) return "";
            Match m = Regex.Match(link, @"[?&]code=([A-Za-z0-9]+)");
            return m.Success ? m.Groups[1].Value : "";
        }

        // The game stored on one account (card field / Edit dialog / "save to selected"), or null if none.
        LaunchSpec SavedSpec(Account acc)
        {
            string link = acc.GameLink ?? "";
            // New-style share link: has no place id, so it is resolved per account (with that account's
            // login) at launch time. Mark it here so the account counts as having its own game.
            string share = ShareCodeOf(link);
            if (share.Length > 0)
            {
                LaunchSpec sh = new LaunchSpec();
                sh.Kind = "Private";
                sh.ShareCode = share;
                return sh;
            }
            long pid = Util.ParsePlaceId(link);
            if (pid <= 0) pid = Util.ParsePlaceId(acc.SavedPlaceId);
            if (pid <= 0) return null;
            LaunchSpec s = new LaunchSpec();
            s.PlaceId = pid;
            Match code = Regex.Match(link, @"privateServerLinkCode=([^&#\s]+)");
            if (code.Success) { s.Kind = "Private"; s.LinkCode = code.Groups[1].Value; }
            else if (Util.LooksLikeGuid(acc.SavedJobId)) { s.Kind = "Job"; s.JobId = acc.SavedJobId.Trim(); }
            else s.Kind = "Game";
            return s;
        }

        // An account's own saved game / private server always wins over the Launch page choice
        // (this whole call is already gated on the "use saved game per account" setting).
        LaunchSpec ApplySaved(Account acc, LaunchSpec spec)
        {
            LaunchSpec s = SavedSpec(acc);
            return s != null ? s : spec;
        }

        // Turn an account's unresolved share-link spec into a real place+link by looking it up with that
        // account's login. On success the saved link is rewritten to the old-style form so next time is instant.
        // Returns false (and logs why) if the account cannot open the server - the caller then skips it.
        async Task<bool> ResolveSavedShare(Account acc, LaunchSpec per)
        {
            AddLog(AppState.Name(acc) + ": resolving its private server link...");
            LaunchSpec r = await Api.ResolveShare(per.ShareCode, acc.Cookie);
            if (r == null || r.PlaceId <= 0 || string.IsNullOrEmpty(r.LinkCode))
            {
                AddLog(AppState.Name(acc) + ": skipped - could not open its private server link (the account must own this server or be invited to it).");
                return false;
            }
            per.Kind = "Private";
            per.PlaceId = r.PlaceId;
            per.LinkCode = r.LinkCode;
            per.ShareCode = "";
            try
            {
                acc.GameLink = "https://www.roblox.com/games/" + r.PlaceId + "?privateServerLinkCode=" + r.LinkCode;
                acc.SavedPlaceId = r.PlaceId.ToString();
                Store.SaveAccounts();
            }
            catch (Exception ex) { Log.Write("Could not save resolved share link: " + ex.Message); }
            return true;
        }

        // ---------------- running a launch ----------------
        void LaunchSelected()
        {
            List<Account> sel = SelectedAccounts();
            if (sel.Count == 0)
            {
                AddLog("Select one or more accounts in the list first.");
                ShowPage("Launch");
                return;
            }
            StartLaunch(sel);
        }

        void LaunchAllListed()
        {
            List<Account> all = FilteredAccounts();
            if (all.Count == 0) { AddLog("There are no accounts in the list."); return; }
            if (all.Count > 3 && MessageBox.Show(this, "Launch all " + all.Count + " listed accounts?", "Launch all", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            StartLaunch(all);
        }

        void SetLaunching(bool on)
        {
            launching = on;
            UpdateFooterButtons();
            OnAccountSelectionChanged();
            if (btnStop != null) btnStop.Enabled = on;
            RefreshDesktopPicker();
        }

        void StopLaunch()
        {
            if (launchCts != null) { launchCts.Cancel(); AddLog("Stopping after the current account..."); }
        }

        async void StartLaunch(List<Account> accs, int desktopNumber = 0)
        {
            if (launching) { AddLog("A launch is already running. Press Stop to cancel it."); return; }
            launchingDesktop = desktopNumber;
            SetLaunching(true);
            try
            {
                LaunchSpec spec;
                bool allSaved = Store.Settings.UseSavedPerAccount && accs.All(x => SavedSpec(x) != null);
                if (allSaved) spec = SavedSpec(accs[0]);
                else
                {
                    SaveLaunchFields();
                    spec = await BuildSpec(accs[0]);
                }
                if (spec != null) await RunLaunch(accs, spec, true);
            }
            catch (Exception ex) { Log.Error("StartLaunch", ex); AddLog("Launch failed: " + ex.Message); }
            finally
            {
                launchingDesktop = 0;
                launchCts = null;
                SetLaunching(false);
            }
        }

        // Used by the Servers page: put the selected accounts into one exact server.
        async void JoinServerWithSelected(long placeId, string jobId)
        {
            List<Account> accs = SelectedAccounts();
            if (accs.Count == 0) { AddLog("Select one or more accounts in the list first."); return; }
            if (launching) { AddLog("A launch is already running. Press Stop to cancel it."); return; }
            SetLaunching(true);
            try
            {
                LaunchSpec spec = new LaunchSpec();
                spec.Kind = "Job";
                spec.PlaceId = placeId;
                spec.JobId = jobId;
                await RunLaunch(accs, spec, false);
            }
            catch (Exception ex) { Log.Error("JoinServer", ex); AddLog("Launch failed: " + ex.Message); }
            SetLaunching(false);
        }

        // Launch button on an account card: uses that account's own game, otherwise the Launch page.
        async void LaunchOne(Account acc)
        {
            if (launching) { AddLog("A launch is already running. Press Stop to cancel it."); return; }
            SetLaunching(true);
            try
            {
                LaunchSpec spec = SavedSpec(acc);
                if (spec == null)
                {
                    SaveLaunchFields();
                    spec = await BuildSpec(acc);
                }
                if (spec != null)
                {
                    List<Account> one = new List<Account>();
                    one.Add(acc);
                    await RunLaunch(one, spec, true);
                }
            }
            catch (Exception ex) { Log.Error("LaunchOne", ex); AddLog("Launch failed: " + ex.Message); }
            SetLaunching(false);
        }

        void StopAccount(Account acc)
        {
            Launcher.CloseInstancesOf(acc, AddLog);
            UpdateStatusCells();
        }

        // Closes every Roblox window that THIS app started (windows you opened yourself are left alone).
        void StopAll()
        {
            StopLaunch();
            int n = 0;
            foreach (Instance i in Launcher.Instances.ToList())
            {
                i.UserClosed = true;
                if (Launcher.IsAlive(i.Pid)) { Launcher.KillPid(i.Pid); n++; }
                Launcher.Instances.Remove(i);
            }
            AddLog(n > 0 ? "Stopped " + n + " Roblox window(s) started by this app." : "No Roblox windows started by this app are running.");
            UpdateStatusCells();
        }

        async Task RunLaunch(List<Account> accs, LaunchSpec spec, bool allowSaved)
        {
            launchCts = new CancellationTokenSource();
            CancellationToken ct = launchCts.Token;
            UpdateDesktopLaunchInfo();
            int delay = Math.Max(0, Store.Settings.LaunchDelaySec);
            int started = 0;
            AddLog("Launching " + accs.Count + " account(s): " + spec.Describe());
            if (spec.PlaceId > 0) AddRecent(spec.PlaceId);
            try
            {
                for (int i = 0; i < accs.Count; i++)
                {
                    if (ct.IsCancellationRequested) break;
                    Account acc = accs[i];
                    if (!StillQueuedForDesktop(acc)) continue;
                    Launcher.BreakerClear(acc);     // a launch you started yourself resets its crash breaker
                    LaunchSpec per = ((allowSaved && Store.Settings.UseSavedPerAccount) ? ApplySaved(acc, spec) : spec).Copy();
                    // A saved new-style share link needs resolving with this account's login before we can join it.
                    if (per.Kind == "Private" && !string.IsNullOrEmpty(per.ShareCode) && string.IsNullOrEmpty(per.LinkCode))
                    {
                        if (!await ResolveSavedShare(acc, per)) { UpdateStatusCells(); continue; }
                    }
                    // If Roblox started an update (e.g. the previous account triggered one), let it finish before
                    // launching the next account, so we don't pile clients into a half-installed update.
                    if (Launcher.RobloxUpdating())
                    {
                        AddLog("Roblox is updating - waiting before launching the next account...");
                        for (int w = 0; w < 720 && Launcher.RobloxUpdating() && !ct.IsCancellationRequested; w++)
                            await Task.Delay(500, ct);
                    }
                    if (ct.IsCancellationRequested) break;
                    if (!StillQueuedForDesktop(acc)) continue;
                    if (await Launcher.LaunchAsync(acc, per, AddLog)) started++;
                    UpdateStatusCells();
                    if (i < accs.Count - 1 && !ct.IsCancellationRequested) await Task.Delay(delay * 1000, ct);
                }
            }
            catch (OperationCanceledException) { }
            bool cancelled = ct.IsCancellationRequested;
            launchCts = null;
            AddLog(cancelled ? "Launch cancelled." : "Launch sequence finished.");
            if (!cancelled && Store.Settings.WebhookBatch)
                Webhook.Send("Launch finished", "Started " + started + " account(s): " + spec.Describe(), Webhook.Green);
        }

        // ================= Discord bot: remote control =================
        // Runs a text command coming from the Discord bot. Called on the bot's background thread, so it marshals
        // onto the UI thread (every launch/stop and the shared instance list must run there) and returns the reply
        // text the bot posts back. Only ever returns text - it never exposes cookies or any account secret.
        string RunBotCommand(string cmd, string arg)
        {
            try
            {
                if (IsDisposed || Disposing) return null;
                if (InvokeRequired) return (string)Invoke(new Func<string, string, string>(RunBotCommand), cmd, arg);
            }
            catch (Exception) { return null; }   // form closing mid-command
            try
            {
                switch (cmd)
                {
                    case "!help": return BotHelp();
                    case "!status": return BotStatus();
                    case "!launch":
                    case "!start": return BotLaunch(arg);
                    case "!stop": return BotStop(arg);
                    case "!relaunch": return BotRelaunch(arg);
                    case "!cap": return BotCap(arg);
                }
                return null;
            }
            catch (Exception ex) { Log.Error("RunBotCommand", ex); return "Error: " + ex.Message; }
        }

        static string BotHelp()
        {
            return "**Roblox MultiHub — remote control**\n```"
                + "\n!status            how many accounts are running + who"
                + "\n!shot              screenshot grid of all running windows"
                + "\n!launch <name|all> launch one account (by name) or all listed"
                + "\n!stop <name|all>   close one account or all windows this app started"
                + "\n!relaunch <name|all> restart one account or every running one"
                + "\n!cap <MB|off>      set the Max-RAM-per-window cap"
                + "\n!help              this message"
                + "\n```Names match an account's alias or username (part of the name is enough).";
        }

        string BotStatus()
        {
            List<Account> all = Store.Accounts;
            int running = all.Count(a => runningIds.Contains(a.Id));
            System.Text.StringBuilder sb = new System.Text.StringBuilder();
            sb.Append("**Farm status** — ").Append(running).Append(" of ").Append(all.Count).Append(" account(s) running");
            if (MultiInstance.Enabled) sb.Append("  (multi-instance: ").Append(MultiInstance.State).Append(")");
            if (Launcher.RobloxUpdating()) sb.Append("\n⏳ Roblox is updating right now.");
            int shown = 0;
            foreach (Account a in all)
            {
                if (!runningIds.Contains(a.Id)) continue;
                if (shown >= 25) { sb.Append("\n…and ").Append(running - shown).Append(" more."); break; }
                LiveInfo li = AppState.Live(a);
                string state = li.PresenceType == 2 ? "in game" : li.PresenceType == 3 ? "studio"
                    : li.PresenceType == 1 ? "online" : li.CookieBad ? "cookie expired" : "running";
                sb.Append("\n🟢 ").Append(AppState.Name(a)).Append(" — ").Append(state);
                shown++;
            }
            if (running == 0) sb.Append("\nNo windows are running. Use `!launch all` to start the listed accounts.");
            return sb.ToString();
        }

        string BotLaunch(string arg)
        {
            if (launching) return "A launch is already running — try again when it finishes.";
            if (Eq(arg, "all") || arg.Length == 0)
            {
                List<Account> all = FilteredAccounts();
                if (all.Count == 0) return "There are no accounts in the list.";
                StartLaunch(all);
                return "Launching " + all.Count + " account(s)…";
            }
            string err; Account acc = FindAccount(arg, out err);
            if (acc == null) return err;
            if (runningIds.Contains(acc.Id)) return AppState.Name(acc) + " is already running.";
            LaunchOne(acc);
            return "Launching " + AppState.Name(acc) + "…";
        }

        string BotStop(string arg)
        {
            if (Eq(arg, "all") || arg.Length == 0) { StopAll(); return "Closing every Roblox window this app started."; }
            string err; Account acc = FindAccount(arg, out err);
            if (acc == null) return err;
            if (!runningIds.Contains(acc.Id)) return AppState.Name(acc) + " is not running.";
            StopAccount(acc);
            return "Closed " + AppState.Name(acc) + ".";
        }

        string BotRelaunch(string arg)
        {
            if (launching) return "A launch is already running — try again when it finishes.";
            if (Eq(arg, "all"))
            {
                List<Account> run = Store.Accounts.Where(a => runningIds.Contains(a.Id)).ToList();
                if (run.Count == 0) return "Nothing is running to relaunch.";
                StopAll();
                StartLaunch(run);
                return "Relaunching " + run.Count + " account(s)…";
            }
            string err; Account acc = FindAccount(arg, out err);
            if (acc == null) return err;
            StopAccount(acc);
            LaunchOne(acc);
            return "Relaunching " + AppState.Name(acc) + "…";
        }

        string BotCap(string arg)
        {
            int mb;
            if (Eq(arg, "off") || arg == "0") mb = 0;
            else if (!int.TryParse(arg.Trim(), out mb) || mb < 0) return "Give a number of MB, or `off`. Example: `!cap 700`.";
            Store.Settings.MaxRamMb = Math.Min(32768, mb);
            Store.SaveSettings();
            try { RamCap.Tick(); UpdateBetaLive(); } catch (Exception) { }
            return mb == 0 ? "RAM cap turned off." : "RAM cap set to " + Store.Settings.MaxRamMb + " MB per window.";
        }

        static bool Eq(string a, string b) { return string.Equals((a ?? "").Trim(), (b ?? "").Trim(), StringComparison.OrdinalIgnoreCase); }

        // Finds one account by alias / username / display name: exact match first, then a unique partial match.
        Account FindAccount(string q, out string err)
        {
            err = null;
            q = (q ?? "").Trim();
            if (q.Length == 0) { err = "Give an account name, for example `!launch alice`."; return null; }
            List<Account> all = Store.Accounts;
            List<Account> exact = all.Where(a => Eq(a.Alias, q) || Eq(a.Username, q) || Eq(a.DisplayName, q)).ToList();
            if (exact.Count == 1) return exact[0];
            if (exact.Count > 1) { err = "More than one account is called '" + q + "'."; return null; }
            List<Account> part = all.Where(a => Contains(a.Alias, q) || Contains(a.Username, q) || Contains(a.DisplayName, q)).ToList();
            if (part.Count == 1) return part[0];
            if (part.Count > 1) { err = "'" + q + "' matches " + part.Count + " accounts — be more specific."; return null; }
            err = "No account called '" + q + "'. Use `!status` to see names."; return null;
        }

        static bool Contains(string hay, string needle)
        {
            return !string.IsNullOrEmpty(hay) && hay.IndexOf(needle, StringComparison.OrdinalIgnoreCase) >= 0;
        }
    }
}
