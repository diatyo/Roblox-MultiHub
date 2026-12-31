using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace RobloxMultiHub
{
    // A single stroke style for the shell and its actions, independent of emoji fonts.
    internal static class InterfaceArt
    {
        public static void Icon(Graphics g, string name, Rectangle r, Color color)
        {
            if (r.Width < 2 || r.Height < 2) return;
            var state = g.Save();
            g.TranslateTransform(r.X, r.Y);
            g.ScaleTransform(r.Width / 24f, r.Height / 24f);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var p = new Pen(color, 1.85f))
            {
                p.StartCap = p.EndCap = LineCap.Round;
                p.LineJoin = LineJoin.Round;
                switch (name)
                {
                    case "Home":
                        Line(g,p,2,11,12,3,22,11); Line(g,p,5,9,5,21,10,21,10,14,14,14,14,21,19,21,19,9); break;
                    case "Launch":
                        Line(g,p,6,3,20,12,6,21,6,3); break;
                    case "Servers":
                        Box(g,p,2,4,20,6); Box(g,p,2,14,20,6); Line(g,p,6,7,7,7); Line(g,p,6,17,7,17); break;
                    case "Layout":
                        for (int n=0;n<4;n++) Box(g,p,3+n%2*11,3+n/2*11,7,7); break;
                    case "Monitor":
                        Box(g,p,2,3,20,14); Line(g,p,8,21,16,21); Line(g,p,12,17,12,21); Line(g,p,5,11,8,11,10,7,13,13,15,10,19,10); break;
                    case "Presets":
                        Line(g,p,2,8,12,3,22,8,12,13,2,8); Line(g,p,2,12,12,17,22,12); Line(g,p,2,16,12,21,22,16); break;
                    case "Perf":
                        g.DrawArc(p,2,4,20,20,150,240); Line(g,p,12,14,17,9); g.DrawEllipse(p,11,13,2,2);Line(g,p,4,19,20,19); break;
                    case "Beta":
                        Line(g,p,8,3,16,3); Line(g,p,10,3,10,9,4,19,5,21,19,21,20,19,14,9,14,3); Line(g,p,8,14,16,14);break;
                    case "Settings":
                        g.DrawEllipse(p,4,4,16,16);g.DrawEllipse(p,9,9,6,6);
                        for(int i=0;i<8;i++){double a=i*Math.PI/4;float x=(float)Math.Cos(a), y=(float)Math.Sin(a);g.DrawLine(p,12+8*x,12+8*y,12+10*x,12+10*y);}break;
                    case "Help":
                        g.DrawEllipse(p,2,2,20,20);g.DrawArc(p,9,6,6,6,193,251);Line(g,p,12,12,12,13);Line(g,p,12,17,12,17.2f);break;
                    case "Macro":
                        g.DrawEllipse(p,2,2,20,20); g.DrawEllipse(p,8,8,8,8); break;
                    case "People":
                        g.DrawEllipse(p,5,4,7,7);g.DrawArc(p,2,14,13,10,180,180);
                        g.DrawArc(p,12,4,7,7,288,143);g.DrawArc(p,12,14,10,10,278,80);break;
                    case "Cpu":
                        Box(g,p,5,5,14,14);g.DrawRectangle(p,9,9,6,6);
                        for(int k=8;k<=16;k+=4){g.DrawLine(p,k,2,k,4);g.DrawLine(p,k,20,k,22);g.DrawLine(p,2,k,4,k);g.DrawLine(p,20,k,22,k);}break;
                    case "Memory":
                        Box(g,p,2,6,20,12);for(int k=6;k<=18;k+=4){g.DrawLine(p,k,10,k,12);g.DrawLine(p,k,16,k,19);}break;
                    case "Search":
                        g.DrawEllipse(p,3,3,13,13);Line(g,p,14.5f,14.5f,21,21);break;
                    case "Add":Line(g,p,5,12,19,12);Line(g,p,12,5,12,19);break;
                    case "Edit":Line(g,p,4,16,17,3,21,7,8,20,3,21,4,16);Line(g,p,14,6,18,10);break;
                    case "Check":g.DrawEllipse(p,2,2,20,20);Line(g,p,7,12,10,15,17,8);break;
                    case "More":for(int k=5;k<=19;k+=7)g.DrawEllipse(p,k-1,11,2,2);break;
                    case "Close":Line(g,p,5,5,19,19);Line(g,p,19,5,5,19);break;
                    case "Minimize":Line(g,p,4,12,20,12);break;
                    case "Maximize":g.DrawRectangle(p,5,5,14,14);break;
                    case "Restore":g.DrawRectangle(p,4,8,12,12);Line(g,p,8,7,8,4,20,4,20,16,17,16);break;
                    case "Light":
                        g.DrawEllipse(p,7,7,10,10);for(int i=0;i<8;i++){double a=i*Math.PI/4;float x=(float)Math.Cos(a),y=(float)Math.Sin(a);g.DrawLine(p,12+8*x,12+8*y,12+10*x,12+10*y);}break;
                    case "Dark":
                        g.DrawArc(p,3,3,18,18,15,240);g.DrawArc(p,9,-1,16,16,63,143);break;
                    case "Next":Line(g,p,9,5,16,12,9,19);break;
                    case "Arrow":Line(g,p,3,12,20,12);Line(g,p,13,5,20,12,13,19);break;
                    case "Up":Line(g,p,5,15,12,8,19,15);break;
                    case "Down":Line(g,p,5,9,12,16,19,9);break;
                    case "List":
                        for(int y=6;y<=18;y+=6){g.DrawLine(p,3,y,4,y); g.DrawLine(p,9,y,21,y);}break;
                    case "Cards":Box(g,p,3,4,18,16);Line(g,p,3,10,21,10);Line(g,p,10,10,10,20);break;
                }
            }
            g.Restore(state);
        }

        static void Line(Graphics g, Pen p, params float[] coordinates)
        {
            PointF[] points = new PointF[coordinates.Length/2];
            for(int i=0;i<points.Length;i++) points[i]=new PointF(coordinates[i*2],coordinates[i*2+1]);
            g.DrawLines(p,points);
        }

        static void Box(Graphics g, Pen p, int x, int y, int w, int h)
        {
            using (var path = Shapes.Round(new Rectangle(x,y,w,h),2)) g.DrawPath(p,path);
        }

        public static void Mark(Graphics g, Rectangle r)
        {
            var s = g.Save();
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TranslateTransform(r.Left, r.Top);
            g.ScaleTransform(r.Width/40f, r.Height/40f);
            using (var path = Shapes.Round(new Rectangle(0,0,40,40),11))
            using (var gradient = new LinearGradientBrush(new Point(2,0), new Point(38,40), Color.FromArgb(85,160,255),Color.FromArgb(41,77,204)))
                g.FillPath(gradient,path);
            using (var b = new SolidBrush(Color.White))
            {
                for (int i=0;i<4;i++)
                {
                    b.Color = Color.FromArgb(i==3 ? 135 : 246,Color.White);
                    using (var tile=Shapes.Round(new Rectangle(9+i%2*12,9+i/2*12,10,10),2)) g.FillPath(b,tile);
                }
            }
            g.Restore(s);
        }
    }
}
