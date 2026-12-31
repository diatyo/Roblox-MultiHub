using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace RobloxMultiHub
{
    public static class Shapes
    {
        public static GraphicsPath Round(Rectangle r, int radius)
        {
            int d = radius * 2;
            GraphicsPath p = new GraphicsPath();
            p.AddArc(r.Left, r.Top, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Top, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.Left, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        static readonly Color[] Palette = new Color[]
        {
            Color.FromArgb(57, 100, 195), Color.FromArgb(15, 131, 125), Color.FromArgb(166, 92, 59),
            Color.FromArgb(53, 115, 170), Color.FromArgb(116, 91, 175), Color.FromArgb(156, 71, 119)
        };

        // Round profile picture, or a coloured circle with the first letter while it is still loading.
        public static void Avatar(Graphics g, Account a, Rectangle r)
        {
            SmoothingMode oldMode = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Image img = Avatars.Get(a.UserId);
            if (img != null)
            {
                using (GraphicsPath path = new GraphicsPath())
                {
                    path.AddEllipse(r);
                    GraphicsState st = g.Save();
                    g.SetClip(path);
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    g.DrawImage(img, r);
                    g.Restore(st);
                }
            }
            else
            {
                int idx = (int)(Math.Abs(a.UserId % Palette.Length));
                if (a.UserId == 0 && !String.IsNullOrEmpty(a.Username))
                    foreach (char ch in a.Username) idx = (idx * 31 + ch) % Palette.Length;
                using (SolidBrush b = new SolidBrush(Palette[idx])) g.FillEllipse(b, r);
                string name = string.IsNullOrEmpty(a.Username) ? "?" : a.Username.Substring(0, 1).ToUpperInvariant();
                using (Font f = new Font("Segoe UI Semibold", r.Height * 0.42f, FontStyle.Regular, GraphicsUnit.Pixel))
                using (StringFormat sf = new StringFormat())
                {
                    sf.Alignment = StringAlignment.Center;
                    sf.LineAlignment = StringAlignment.Center;
                    g.DrawString(name, f, Brushes.White, r, sf);
                }
            }
            using (Pen pen = new Pen(Theme.Border, 1.5f)) g.DrawEllipse(pen, r);
            g.SmoothingMode = oldMode;
        }
    }

    // Purple -> cyan gradient button, like the Launch buttons in the reference design.
    public class GradientButton : Button
    {
        bool hover;
        public Color From = Color.FromArgb(41, 108, 224);
        public Color To = Color.FromArgb(42, 87, 204);
        public Color CornerColor = Color.Empty;     // what shows behind the rounded corners (default: parent's colour)

        public GradientButton()
        {
            FlatStyle = FlatStyle.Flat;
            FlatAppearance.BorderSize = 0;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer, true);
            Cursor = Cursors.Hand;
            Height = 34;
            Tag = "gradient";
            Font = Theme.Bold;
        }

        public void SetStop(bool stop)
        {
            if (stop)
            {
                From = Color.FromArgb(235, 70, 90);
                To = Color.FromArgb(200, 50, 80);
            }
            else
            {
                From = Color.FromArgb(41, 108, 224);
                To = Color.FromArgb(42, 87, 204);
            }
            Invalidate();
        }

        static Color Lighten(Color c)
        {
            return Color.FromArgb(Math.Min(255, c.R + 25), Math.Min(255, c.G + 25), Math.Min(255, c.B + 25));
        }

        protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; Invalidate(); base.OnMouseLeave(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(!CornerColor.IsEmpty ? CornerColor : (Parent != null ? Parent.BackColor : Theme.Panel));
            if (Width < 4 || Height < 4) return;
            Rectangle r = new Rectangle(0, 0, Width - 1, Height - 1);
            Color a = Enabled ? From : Theme.Border;
            Color b = Enabled ? To : Theme.Border;
            if (hover && Enabled) { a = Lighten(a); b = Lighten(b); }
            using (GraphicsPath path = Shapes.Round(r, 9))
            using (LinearGradientBrush br = new LinearGradientBrush(r, a, b, LinearGradientMode.Horizontal))
            {
                g.FillPath(br, path);
            }
            TextRenderer.DrawText(g, Text, Font, r, Enabled ? Color.White : Theme.Muted,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
        }
    }

    // One of the three numbers in the top bar: caption, big value, small extra line.
    public class StatBlock : Panel
    {
        public readonly Label Caption;
        public readonly Label Value;
        public readonly Label Sub;

        public string Glyph = "";
        string hint;
        const TextFormatFlags Flags = TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding
            | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis;

        public StatBlock(string caption, int width)
        {
            Size = new Size(width, 52);
            Tag = "card";
            DoubleBuffered = true;
            ResizeRedraw = true;
            Caption = Ui.Lbl(caption, "muted");
            Value = Ui.Lbl("-", "");
            Value.Font = Theme.Stat;
            Sub = Ui.Lbl("", "muted");
            foreach (Label l in new Label[] { Caption, Value, Sub }) l.TextChanged += delegate { Invalidate(); };
            Height = NeededHeight();
        }

        public int NeededHeight() { return Math.Max(42,Caption.Font.Height + Value.Font.Height + 5); }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            int x=2;
            if (Width >= 118)
            {
                InterfaceArt.Icon(e.Graphics,Glyph,new Rectangle(12,(Height-21)/2,21,21),
                    Glyph=="People" ? Theme.Good : Glyph=="Memory" ? Theme.Purple : Theme.Link);
                x=44;
            }
            int h=Math.Max(20,Value.Font.Height+2), cap=Caption.Font.Height+2;
            int top=(Height-h-cap)/2;
            TextRenderer.DrawText(e.Graphics, Caption.Text,Caption.Font,new Rectangle(x,top,Math.Max(1,Width-x-2),cap), Theme.Muted,Flags);
            TextRenderer.DrawText(e.Graphics, Value.Text,Value.Font,new Rectangle(x,top+cap,Math.Max(1,Width-x-2),h), Theme.Text,Flags);
            using (Pen pen=new Pen(Theme.Border)) e.Graphics.DrawLine(pen,0,6,0,Height-6);
        }

        public void SetTip(string tip)
        {
            hint = tip;
            Ui.Tips.SetToolTip(this,tip);
            MouseEnter += delegate { Ui.Tips.SetToolTip(this, hint + (Sub.Text.Length > 1 ? Environment.NewLine + Sub.Text : "")); };
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) { Caption.Dispose(); Value.Dispose(); Sub.Dispose(); }
            base.Dispose(disposing);
        }
    }

    // Expanded account view: profile picture, name, status, the game for this account and a Launch button.
    public class AccountCard : Panel
    {
        public readonly Account Account;
        public bool Selected;
        public readonly Button MenuButton;
        public readonly GradientButton LaunchButton;

        public event Action<AccountCard, bool> CardClicked;
        public event Action<AccountCard> LaunchClicked;
        public event Action<AccountCard> MenuClicked;
        public event Action<AccountCard, string> GameCommitted;

        readonly Label lblName;
        readonly Label lblUser;
        readonly Label lblInfo;
        readonly RoundTextBox tbGame;
        string pill = "";
        Color pillColor = Color.Gray;
        int pillW = 80;
        string lastGame = "";

        public AccountCard(Account a)
        {
            Account = a;
            DoubleBuffered = true;
            ResizeRedraw = true;
            Size = new Size(340, 186);
            Margin = new Padding(0, 0, 10, 10);
            Tag = "card2";

            lblName = Ui.Lbl("", "");
            lblName.AutoSize = false;
            lblName.AutoEllipsis = true;
            lblName.Font = Theme.CardName;
            lblName.Location = new Point(84, 14);
            lblName.Size = new Size(150, 24);

            lblUser = Ui.Lbl("", "muted");
            lblUser.AutoSize = false;
            lblUser.AutoEllipsis = true;
            lblUser.Location = new Point(84, 42);
            lblUser.Size = new Size(200, 16);

            lblInfo = Ui.Lbl("", "muted");
            lblInfo.AutoSize = false;
            lblInfo.AutoEllipsis = true;
            lblInfo.Location = new Point(84, 60);
            lblInfo.Size = new Size(200, 16);

            Label cap = Ui.Lbl("Game link or Place ID (optional)", "muted");
            cap.Location = new Point(14, 86);

            tbGame = Ui.Txt(312, "");
            tbGame.Tag = "inset";
            tbGame.Location = new Point(14, 104);
            tbGame.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            tbGame.Tip("Paste a roblox.com game link (or a private server link) or a Place ID. This account will join it when launched. Leave empty to use the Launch page.");
            tbGame.KeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; CommitGame(); }
            };
            tbGame.Leave += delegate { CommitGame(); };

            var menu = Ui.Btn("", 34, null, "quiet");
            menu.Glyph = "More";
            menu.IconOnly = true;
            menu.AccessibleName = "Account actions";
            Ui.Tips.SetToolTip(menu, menu.AccessibleName);
            MenuButton = menu;
            MenuButton.Height = 28;
            MenuButton.Width = 34;
            MenuButton.Location = new Point(340 - 14 - 34, 14);
            MenuButton.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            MenuButton.Click += delegate { Action<AccountCard> h = MenuClicked; if (h != null) h(this); };

            LaunchButton = new GradientButton();
            LaunchButton.Text = "Launch";
            LaunchButton.Location = new Point(14, 138);
            LaunchButton.Size = new Size(312, 36);
            LaunchButton.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            LaunchButton.Click += delegate { Action<AccountCard> h = LaunchClicked; if (h != null) h(this); };

            Controls.Add(lblName);
            Controls.Add(lblUser);
            Controls.Add(lblInfo);
            Controls.Add(cap);
            Controls.Add(tbGame);
            Controls.Add(MenuButton);
            Controls.Add(LaunchButton);

            Click += OnAnyClick;
            lblName.Click += OnAnyClick;
            lblUser.Click += OnAnyClick;
            lblInfo.Click += OnAnyClick;
            cap.Click += OnAnyClick;
        }

        void OnAnyClick(object sender, EventArgs e)
        {
            Action<AccountCard, bool> h = CardClicked;
            if (h != null) h(this, (Control.ModifierKeys & Keys.Control) == Keys.Control);
        }

        void CommitGame()
        {
            string t = tbGame.Text.Trim();
            if (t == lastGame) return;
            lastGame = t;
            Action<AccountCard, string> h = GameCommitted;
            if (h != null) h(this, t);
        }

        public void SetState(string name, string user, string info, string pillText, Color pillCol, bool running, string game, bool selected)
        {
            lblName.Text = name;
            lblUser.Text = user;
            lblInfo.Text = info;
            if (!tbGame.Focused)
            {
                tbGame.Text = game;
                lastGame = game.Trim();
            }
            LaunchButton.CornerColor = Theme.Panel2;
            LaunchButton.Text = running ? "Stop" : "Launch";
            LaunchButton.SetStop(running);
            bool changed = pill != pillText || pillColor != pillCol || Selected != selected;
            pill = pillText;
            pillColor = pillCol;
            Selected = selected;
            pillW = TextRenderer.MeasureText(pill, Theme.Small).Width + 34;
            ArrangeIdentity();
            if (changed) Invalidate();
        }

        bool Compact { get { return Width < 368; } }

        void ArrangeIdentity()
        {
            int x = Compact ? 60 : 74;
            int reserved = Compact ? 52 : 64 + pillW;
            lblName.SetBounds(x, 11, Math.Max(40, Width - x - reserved), 24);
            lblUser.SetBounds(x, 35, Math.Max(40, Width - x - 14), 17);
            lblInfo.SetBounds(14, 60, Math.Max(40, Width - 28 - (Compact ? pillW + 6 : 0)), 19);
        }

        protected override void OnResize(EventArgs eventargs)
        {
            base.OnResize(eventargs);
            if (lblInfo != null) ArrangeIdentity();
        }

        protected override void OnPaintBackground(PaintEventArgs e) { }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Parent != null ? Parent.BackColor : Theme.Panel);
            Rectangle r = new Rectangle(1, 1, Width - 3, Height - 3);
            using (GraphicsPath path = Shapes.Round(r, 14))
            {
                using (SolidBrush b = new SolidBrush(Theme.Panel2)) g.FillPath(b, path);
                using (Pen pen = new Pen(Selected ? Theme.Accent : Theme.Border, Selected ? 2f : 1f)) g.DrawPath(pen, path);
            }
            Shapes.Avatar(g, Account, Compact ? new Rectangle(14, 14, 37, 37) : new Rectangle(14, 10, 48, 48));
            Rectangle pr = Compact ? new Rectangle(Width - 14 - pillW, 57, pillW, 24)
                : new Rectangle(Width - 14 - 34 - 8 - pillW, 15, pillW, 24);
            using (GraphicsPath pp = Shapes.Round(pr, 12))
            {
                using (SolidBrush b = new SolidBrush(Theme.Bg)) g.FillPath(b, pp);
                using (Pen pen = new Pen(Theme.Border)) g.DrawPath(pen, pp);
            }
            using (SolidBrush b = new SolidBrush(pillColor)) g.FillEllipse(b, pr.Left + 11, pr.Top + 8, 8, 8);
            TextRenderer.DrawText(g, pill, Theme.Small, new Rectangle(pr.Left + 24, pr.Top, pr.Width - 26, pr.Height), Theme.Text,
                TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.NoPrefix);
        }
    }
}
