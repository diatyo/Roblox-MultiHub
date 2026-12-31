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
        Panel homeBanner;
        Label homeTitle,homeSummary,homeGroups,homeNote;
        RoundButton homeGo,homeEdit,homeBack,homeNext;
        DesktopTile[] homeTiles;
        int homeIndex;
        string homeStamp;

        void BuildHomePage()
        {
            var page=NewPage("Home");
            page.AutoScroll=true;
            homeIndex=0;
            homeTitle=Ui.Lbl("Workspace","title");
            homeSummary=Ui.Lbl("","muted");
            homeSummary.AutoSize=false;
            homeSummary.AutoEllipsis=true;
            homeGroups=Ui.Lbl("Desktop groups","");
            homeGroups.Font=Theme.Section;
            homeNote=Ui.Lbl("","muted");
            homeNote.AutoSize=false;
            homeNote.TextAlign=ContentAlignment.MiddleLeft;
            homeNote.AutoEllipsis=true;
            homeBanner=new BufferedPanel { Tag="card" };
            homeStamp=null;
            homeBanner.Paint+=PaintWorkspace;
            homeGo=Ui.Btn("Open Launch",141,delegate
            {
                if(Store.Accounts.Count==0) addMenu.Show(homeGo,new Point(0,homeGo.Height));
                else ShowPage("Launch");
            },"primary");
            homeGo.Height=36;
            homeGo.Font=Theme.Bold;
            homeBanner.Controls.Add(homeGo);
            homeEdit=Ui.Btn("Edit groups",115,delegate
            {
                if(Store.Accounts.Count==0) { ShowPage("Layout"); return; }
                EditDesktopGroups();
                RefreshOverview();
            },"");
            homeEdit.Glyph="Edit";
            homeBack=ToolButton("Up","Previous desktops",delegate {homeIndex=Math.Max(0,homeIndex-2); RefreshOverview();},30);
            homeNext=ToolButton("Down","Next desktops",delegate {homeIndex+=2; RefreshOverview();},30);
            homeTiles=new[]{new DesktopTile(),new DesktopTile { Second=true }};
            foreach(var tile in homeTiles)
            {
                var item=tile;
                item.Click+=delegate
                {
                    if (item.Number>0 && item.CanOpen) ShowDesktopLaunch(item.Number);
                    else if (item.OpensLayout) ShowPage("Layout");
                    else if (Store.Accounts.Count>0) { EditDesktopGroups(Math.Max(0,item.Number-1)); RefreshOverview(); }
                    else ShowAddOptions(item);
                };
                page.Controls.Add(tile);
            }
            var layout=Ui.Btn("Layout",98,delegate {ShowPage("Layout");},"");
            layout.Glyph="Layout";
            var monitor=Ui.Btn("Monitor",103,delegate {ShowPage("Monitor");},"");
            monitor.Glyph="Monitor";
            page.Controls.AddRange(new Control[]{homeTitle,homeSummary,homeBanner,homeGroups,homeEdit,
                homeBack,homeNext,homeNote,layout,monitor});
            Action position=delegate
            {
                int w=Math.Max(430,page.ClientSize.Width-44);
                int x=22,y=16;
                var scroll=page.AutoScrollPosition; x+=scroll.X;y+=scroll.Y;
                homeTitle.Location=new Point(x,y);
                homeSummary.SetBounds(x+2,y+38,w-3,22);
                int hero=Math.Max(139,Math.Min(184,(page.ClientSize.Height-350)/2+53));
                homeBanner.SetBounds(x,y+72,w,hero);
                homeGo.Location=new Point(24,hero-57);
                int band=homeBanner.Bottom+18;
                homeGroups.Location=new Point(x,band+5);
                homeEdit.Location=new Point(x+w-homeEdit.Width,band);
                homeNext.Location=new Point(homeEdit.Left-37,band);
                homeBack.Location=new Point(homeNext.Left-34,band);
                int tileWidth=(w-12)/2;
                homeTiles[0].SetBounds(x,band+43,tileWidth,158);
                homeTiles[1].SetBounds(x+tileWidth+12,band+43,w-12-tileWidth,158);
                int bottom=band+217;
                layout.Location=new Point(x+w-layout.Width,bottom);
                monitor.Location=new Point(layout.Left-monitor.Width-8,bottom);
                homeNote.SetBounds(x+2,bottom,Math.Max(50,monitor.Left-x-12),30);
                page.AutoScrollMinSize=new Size(0,bottom-scroll.Y+42);
            };
            page.ClientSizeChanged+=delegate { position(); };
            position();
        }

        void RefreshOverview()
        {
            if (homeBanner==null || homeBanner.IsDisposed || homeTiles==null) return;
            var groups=DesktopLaunchGroup.Read(Store.Settings.DesktopSlots,Store.Accounts);
            int count=Store.Accounts.Count;
            int assigned=groups.Sum(group=>group.Members.Count);
            homeIndex=Math.Max(0,Math.Min(homeIndex,Math.Max(0,(groups.Count-1)/2*2)));
            bool empty=count==0;
            homeGroups.Text=empty ? "Getting started" : "Desktop groups";
            homeSummary.Text=empty ? "Manage accounts, desktop groups and game launches here." :
                GridCount(count,"saved account")+"    /    "+GridCount(groups.Count,"desktop group")+"    /    "+
                (count-assigned==0 ? "All assigned" : (count-assigned)+" unassigned");
            homeGo.Text=empty ? "Add account" : "Open Launch";
            homeGo.Glyph=empty ? "Add" : "Launch";
            homeEdit.Text=empty ? "Layout" : "Edit groups";
            homeEdit.Visible=!empty;
            homeBack.Visible=homeNext.Visible=groups.Count>2;
            homeBack.Enabled=homeIndex>0;
            homeNext.Enabled=homeIndex+2<groups.Count;
            homeNote.Text=groups.Count>2 ? "Showing "+(homeIndex+1)+"–"+Math.Min(homeIndex+2,groups.Count)+" of "+groups.Count+" groups"
                : Store.Settings.Layout.UseDesktopGrid ? "2×2 auto-arrange is on" : "Auto-arrange is off";
            for(int i=0;i<homeTiles.Length;i++)
            {
                var group=groups.ElementAtOrDefault(homeIndex+i);
                homeTiles[i].Bind(group, runningIds, empty, groups.Count==0);
            }
            string stamp=empty+"|"+runningIds.Count+"|"+count+"|"+Theme.Dark;
            homeBanner.BackColor=Color.FromArgb(22,44,79);
            if (stamp!=homeStamp)
            {
                homeStamp=stamp;
                homeBanner.Invalidate();
            }
        }

        void PaintWorkspace(object sender,PaintEventArgs e)
        {
            Panel host=(Panel)sender;
            Graphics g=e.Graphics;
            g.SmoothingMode=SmoothingMode.AntiAlias;
            g.Clear(Theme.Panel);
            int w=host.ClientSize.Width,h=host.ClientSize.Height;
            if(w<100 || h<80)return;
            var area=new Rectangle(0,0,w-1,h-1);
            using(var shape=Shapes.Round(area,13))
            using(var fill=new LinearGradientBrush(area,Color.FromArgb(22,44,79),Color.FromArgb(27,64,122),4f))
            {
                var clip=g.Save();
                g.SetClip(shape);
                g.FillPath(fill,shape);
                var art=g.Save();
                float scale=Math.Min(h/158f,w/530f);
                g.TranslateTransform(w-119*scale,h*.495f);
                g.ScaleTransform(scale,scale);
                using(var pen=new Pen(Color.FromArgb(35,125,179,249),.85f))
                {
                    for(int i=-19;i<=19;i++)
                    {
                        int k=i*24;
                        g.DrawLine(pen,k-240,-120,k+240,120);
                        g.DrawLine(pen,k+240,-120,k-240,120);
                    }
                }
                g.Restore(art);
                var fadeArea=new Rectangle(0,0,Math.Max(1,w-90),h);
                using (var fade=new LinearGradientBrush(fadeArea,Color.FromArgb(22,44,79),Color.FromArgb(0,22,44,79),0f))
                {
                    fade.WrapMode=WrapMode.TileFlipX;
                    fade.Blend=new Blend { Positions=new float[]{0f,.38f,1f}, Factors=new float[]{0f,.08f,1f} };
                    g.FillRectangle(fade,fadeArea);
                }
                art=g.Save();
                g.TranslateTransform(w-119*scale,h*.495f);
                g.ScaleTransform(scale,scale);
                for(int i=2;i>=0;i--)
                {
                    var tileState=g.Save();
                    g.TranslateTransform(0,i*18-18);
                    using(var tilt=new Matrix(.78f,.39f,-.78f,.39f,0,0))
                    {
                        g.MultiplyTransform(tilt);
                        var rect=new Rectangle(-51,-51,102,102);
                        using(var p=Shapes.Round(rect,12))
                        using(var gradient=new LinearGradientBrush(rect,
                            i==0?Color.FromArgb(83,161,255):Color.FromArgb(35,79,162),
                            i==0?Color.FromArgb(39,87,223):Color.FromArgb(15,40,102),70f))
                        using(var pen=new Pen(i==0?Color.FromArgb(148,206,255):Color.FromArgb(77,134,229),1.6f))
                        {
                            g.FillPath(gradient,p);g.DrawPath(pen,p);
                        }
                        if(i==0) for(int n=0;n<4;n++)
                        {
                            var cell=new Rectangle(-42+n%2*45,-42+n/2*45,39,39);
                            using(var p=Shapes.Round(cell,6))
                            using(var gradient=new LinearGradientBrush(cell,
                                n==1?Color.FromArgb(143,249,236):Color.FromArgb(227,242,255),
                                n==1?Color.FromArgb(61,207,211):Color.FromArgb(134,186,255),65f))
                                g.FillPath(gradient,p);
                        }
                    }
                    g.Restore(tileState);
                }
                g.Restore(art);
                g.Restore(clip);
            }
            bool empty=Store.Accounts.Count==0;
            string main=empty ? "Set up your first desktop" :
                runningIds.Count==0 ? "Ready to launch" : GridCount(runningIds.Count,"account")+" running";
            string detail=empty ? "Add accounts, then assign them to desktops." :
                runningIds.Count==0 ? "Choose a game and a desktop group." : "Open Launch to choose a game or switch groups.";
            var flags=TextFormatFlags.NoPadding|TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine|TextFormatFlags.EndEllipsis;
            TextRenderer.DrawText(g,main,Theme.Big,new Rectangle(24,17,w-218,38),Color.White,flags);
            TextRenderer.DrawText(g,detail,Theme.Base,new Rectangle(25,54,w-216,23),Color.FromArgb(197,218,249),flags);
        }

        sealed class DesktopTile : Button
        {
            public int Number;
            public bool CanOpen, Second;
            public bool OpensLayout { get { return Number==0 && Second && first; } }
            readonly string[] names=new string[4];
            readonly bool[] on=new bool[4];
            bool hover, empty, first;
            int active,assigned;
            string stamp;
            public DesktopTile()
            {
                SetStyle(ControlStyles.AllPaintingInWmPaint|ControlStyles.UserPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw,true);
                FlatStyle=FlatStyle.Flat;
                FlatAppearance.BorderSize=0;
                Cursor=Cursors.Hand;
            }
            public void Bind(DesktopLaunchGroup group, HashSet<string> running, bool noAccounts, bool noGroups)
            {
                Number=group==null ? 0 : group.Number;
                CanOpen=group!=null && group.Members.Count>0;
                first=noGroups;empty=noAccounts;
                active=assigned=0;
                for(int n=0;n<4;n++)
                {
                    int slot=(Number-1)*4+n;
                    string id=Number>0 ? Store.Settings.DesktopSlots.ElementAtOrDefault(slot) : null;
                    Account a=group==null ? null : group.Members.FirstOrDefault(v=>v.Id==id);
                    names[n]=a==null ? (String.IsNullOrEmpty(id)?"Empty":"Unavailable") : AppState.Name(a);
                    on[n]=a!=null && running.Contains(a.Id);
                    if(a!=null)assigned++;
                    if(on[n])active++;
                }
                string next=Number+"/"+empty+"/"+first+"/"+String.Join("|",names)+"/"+String.Join("",on.Select(b=>b?"1":"0"))+"/"+Theme.Dark;
                if(stamp==next)return;
                stamp=next;
                AccessibleName=Number>0?"Desktop "+Number+(CanOpen?" · Open in Launch":" · Edit groups"):
                    OpensLayout?"Open layout":empty?"Add account":"Assign accounts";
                Ui.Tips.SetToolTip(this,AccessibleName);
                Invalidate();
            }
            protected override void OnMouseEnter(EventArgs e) {base.OnMouseEnter(e);hover=true;Invalidate();}
            protected override void OnMouseLeave(EventArgs e) {base.OnMouseLeave(e);hover=false;Invalidate();}
            protected override void OnPaint(PaintEventArgs e)
            {
                Graphics g=e.Graphics;
                g.SmoothingMode=SmoothingMode.AntiAlias;
                g.Clear(Theme.Panel);
                int w=Width,h=Height;
                if(w<50 || h<40)return;
                using(var p=Shapes.Round(new Rectangle(0,0,w-1,h-1),11))
                using(var b=new SolidBrush(hover ? Theme.Sel : Tint.Mix(Theme.Panel,Theme.Panel2,.50f)))
                using(var pen=new Pen(hover||Focused&&ShowFocusCues ? Theme.Link : Theme.Border))
                {g.FillPath(b,p);g.DrawPath(pen,p);}
                var flags=TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine|TextFormatFlags.NoPadding|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix;
                if(Number==0)
                {
                    string title=OpensLayout?"Arrange windows":empty?"Add an account":first?"Assign accounts":"Edit assignments";
                    string note=OpensLayout?"Use a 2×2 grid on each desktop.":empty?"Sign in or import an account.":"Save a spot for each account.";
                    InterfaceArt.Icon(g,OpensLayout?"Layout":"People",new Rectangle(16,18,24,24),Theme.Link);
                    TextRenderer.DrawText(g,title,Theme.Section,new Rectangle(16,53,w-32,28),Theme.Text,flags);
                    TextRenderer.DrawText(g,note,Theme.Base,new Rectangle(16,81,w-32,26),Theme.Muted,flags);
                    TextRenderer.DrawText(g,OpensLayout?"Open Layout":empty?"Add account":"Edit groups",Theme.Nav,new Rectangle(16,h-38,w-50,26),Theme.Link,flags);
                }
                else
                {
                    InterfaceArt.Icon(g,"Layout",new Rectangle(15,15,18,18),Theme.Link);
                    TextRenderer.DrawText(g,"Desktop "+Number,Theme.Nav,new Rectangle(40,11,w-120,26),Theme.Text,flags);
                    TextRenderer.DrawText(g,active+" / "+assigned+" running",Theme.Small,new Rectangle(w-103,13,88,22),active>0?Theme.Good:Theme.Muted,flags|TextFormatFlags.Right);
                    for(int i=0;i<4;i++)
                    {
                        int cellW=(w-28)/2;
                        int x=15+i%2*cellW,y=48+i/2*29;
                        using(var b=new SolidBrush(on[i]?Theme.Good:Theme.Muted))g.FillEllipse(b,x,y+9,6,6);
                        TextRenderer.DrawText(g,names[i],Theme.Base,new Rectangle(x+13,y,cellW-17,24),Theme.Text,flags);
                    }
                    using(var p=new Pen(Theme.Border))g.DrawLine(p,15,h-44,w-15,h-44);
                    TextRenderer.DrawText(g,CanOpen?"Open in Launch":"Edit groups",Theme.Nav,new Rectangle(16,h-36,w-54,28),Theme.Link,flags);
                }
                InterfaceArt.Icon(g,"Arrow",new Rectangle(w-33,h-30,17,17),Theme.Link);
            }
        }
    }
}
