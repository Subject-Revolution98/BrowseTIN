using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Collections.Generic;

namespace BrowseTIN
{
    internal static class Art
    {
        public static Color Accent=Color.FromArgb(114,228,206);
        static Color surface=Color.Black;
        public static void SetTheme(string accent,string tint)
        {
            Accent=ThemeColors.Parse(accent,"#72E4CE");
            // Keep selection and status indicators legible with very dark choices.
            if (Accent.R*.299+Accent.G*.587+Accent.B*.114<147)
                Accent=Color.FromArgb((Accent.R+255)/2,(Accent.G+255)/2,(Accent.B+255)/2);
            surface=ThemeColors.Parse(tint,"#192E55");
        }
        public static Color Gray(int v)
        {
            // Only tint dark UI surfaces. Light text retains its original contrast.
            if (v>=91 || surface.ToArgb()==Color.Black.ToArgb()) return Color.FromArgb(v,v,v);
            float k=(91-v)/91f*.22f;
            return Color.FromArgb(Math.Min(255,v+(int)(surface.R*k)),
                Math.Min(255,v+(int)(surface.G*k)),Math.Min(255,v+(int)(surface.B*k)));
        }
        public static Color Blend(Color a,Color b,float amount)
        {
            return Color.FromArgb((int)(a.R+(b.R-a.R)*amount),(int)(a.G+(b.G-a.G)*amount),(int)(a.B+(b.B-a.B)*amount));
        }
        public static void PaintBox(Graphics g,float x,float y,float w,float h,float r,Color fill,Color border)
        {
            using(var path=Shape(x,y,w,h,r))
            {
                using(var brush=new SolidBrush(fill)) g.FillPath(brush,path);
                if(border.A>0) using(var pen=new Pen(border)) g.DrawPath(pen,path);
            }
        }
        public static GraphicsPath Shape(float x, float y, float w, float h, float r)
        {
            var p = new GraphicsPath();
            float d = 2 * Math.Min(r, Math.Min(w,h) / 2);
            if (d <= 0) p.AddRectangle(new RectangleF(x,y,w,h));
            else
            {
                p.AddArc(x,y,d,d,180,90);
                p.AddArc(x+w-d,y,d,d,270,90);
                p.AddArc(x+w-d,y+h-d,d,d,0,90);
                p.AddArc(x,y+h-d,d,d,90,90);
                p.CloseFigure();
            }
            return p;
        }

        public static void Box(Graphics g, float x, float y, float w, float h, float r, int fill, int stroke)
        {
            if (r==0 && stroke<0 && fill>=0)
            {
                using (var brush=new SolidBrush(Gray(fill))) g.FillRectangle(brush,x,y,w,h);
                return;
            }
            using (var p = Shape(x,y,w,h,r))
            {
                if (fill >= 0) using (var b = new SolidBrush(Gray(fill))) g.FillPath(b,p);
                if (stroke >= 0) using (var pen = new Pen(Gray(stroke))) g.DrawPath(pen,p);
            }
        }

        // All call sites use fixed sizes. Keep these GDI+ objects on the UI thread.
        static readonly Dictionary<Tuple<string,float>,Font> fonts=new Dictionary<Tuple<string,float>,Font>();
        static readonly StringFormat normal=Format(false), centered=Format(true);
        static StringFormat Format(bool center)
        {
            var f=new StringFormat(StringFormat.GenericTypographic);
            f.Alignment=center?StringAlignment.Center:StringAlignment.Near;
            f.LineAlignment=StringAlignment.Center;
            f.FormatFlags=StringFormatFlags.NoWrap;
            f.Trimming=StringTrimming.EllipsisCharacter;
            return f;
        }
        public static void ReleaseFonts()
        {
            foreach (var f in fonts.Values) f.Dispose();
            fonts.Clear();
        }

        public static void Label(Graphics g, string text, float x, float y, float w, float h,
            float size, int v, bool center = false, string family = "Segoe UI")
        {
            var key=Tuple.Create(family,size);
            Font f;
            if (!fonts.TryGetValue(key,out f))
            {
                f=new Font(family,size,GraphicsUnit.Pixel);
                fonts.Add(key,f);
            }
            using (var b = new SolidBrush(Gray(v)))
                g.DrawString(text,f,b,new RectangleF(x,y,w,h),center?centered:normal);
        }

        public static void Wordmark(Graphics g, float center, float y, float height)
        {
            var saved = g.Save();
            g.TranslateTransform(center, y);
            g.ScaleTransform(height/44, height/44);
            using (var left = new GraphicsPath())
            using (var right = new GraphicsPath())
            using (var font = new FontFamily("Arial Black"))
            using (var format=new StringFormat(StringFormat.GenericTypographic))
            
            {
                float x = 0;
                foreach (char ch in "BrowseTIN")
                {
                    using (var p = new GraphicsPath())
                    {
                        p.AddString(ch.ToString(), font, 0, 56, new PointF(0,0), format);
                        RectangleF b = p.GetBounds();
                        using (var m = new Matrix(1,0,-0.23f,1,x-b.X,0)) p.Transform(m);
                        ("TIN".IndexOf(ch) < 0 ? left : right).AddPath(p,false);
                        x += b.Width + (ch == 'e' ? 4f : 1.45f);
                    }
                }
                var bounds = RectangleF.Union(left.GetBounds(), right.GetBounds());
                g.TranslateTransform(-bounds.X - bounds.Width/2, -bounds.Y);
                g.FillPath(Brushes.White,left);
                using(var ink=new SolidBrush(Accent)) g.FillPath(ink,right);
            }
            g.Restore(saved);
        }

        static PointF[] Points(params float[] data)
        {
            var p = new PointF[data.Length/2];
            for (int i=0;i<p.Length;i++) p[i]=new PointF(data[2*i], data[2*i+1]);
            return p;
        }

        // All toolbar symbols are drawn on a 24-unit grid.
        public static void Icon(Graphics g, string key, float x, float y, float size, int value)
        {
            Color inkColor=value<0?Accent:key=="youtube"?Color.FromArgb(255,98,115):
                key=="telegram"?Color.FromArgb(92,192,255):key=="reddit"?Color.Coral:Gray(value);
            var saved = g.Save();
            g.TranslateTransform(x-size/2,y-size/2);
            g.ScaleTransform(size/24,size/24);
            using (var p = new Pen(inkColor,1.7f))
            using (var b = new SolidBrush(inkColor))
            using (var dark = new SolidBrush(Gray(25)))
            {
                p.StartCap = p.EndCap = LineCap.Round;
                p.LineJoin = LineJoin.Round;
                switch (key)
                {
                    case "grid":
                        for(int i=0;i<4;i++) using(var path=Shape(3+i%2*11,3+i/2*11,7,7,2)) g.DrawPath(p,path);
                        break;
                    case "lock":
                        g.DrawArc(p,6,2,12,13,180,180);
                        using(var shape=Shape(4,10,16,12,3)) g.DrawPath(p,shape);
                        g.FillEllipse(b,10.5f,14,3,3);
                        break;
                    case "warning":
                        g.DrawPolygon(p,Points(12,2,23,21,1,21));
                        g.DrawLine(p,12,8,12,14);
                        g.FillEllipse(b,10.9f,16.5f,2.2f,2.2f);
                        break;
                    case "private":
                        g.DrawArc(p,3,3,18,18,0,360);
                        g.DrawLine(p,6,18,18,6);
                        g.DrawEllipse(p,7,8,10,8);
                        g.FillEllipse(b,10.4f,10.4f,3.2f,3.2f);
                        break;
                    case "brand":
                        g.FillPolygon(b, Points(6,4,19,4,23,6,21,11,18,12,20,14,18,19,15,20,1,20,3.8f,13,10,13,8.5f,16.3f,14,16.3f,15,13.5f,10,13.5f,11,10.4f,16,10.4f,17,7.8f,4.5f,7.8f));
                        g.FillPolygon(b,Points(0,9,10,9,9,11.7f,4,11.7f));
                        break;
                    case "back": case "forward":
                        if (key == "forward") { g.TranslateTransform(24,0); g.ScaleTransform(-1,1); }
                        g.DrawLine(p,4,12,20,12); g.DrawLines(p,Points(11,5,4,12,11,19)); break;
                    case "reload":
                        g.DrawArc(p,3.5f,3.5f,17,17,30,289);
                        g.DrawLines(p,Points(19,3,19,9,13,9)); break;
                    case "home":
                        g.DrawPolygon(p,Points(3.5f,10.5f,12,3,20.5f,10.5f,20.5f,20,14.5f,20,14.5f,14,9.5f,14,9.5f,20,3.5f,20)); break;
                    case "globe":
                        g.DrawEllipse(p,2.5f,2.5f,19,19); g.DrawEllipse(p,8,2.5f,8,19);
                        g.DrawLine(p,3,12,21,12); break;
                    case "secure":
                        g.DrawArc(p,7,2,10,11,180,180);
                        g.DrawLine(p,7,7,7,10);g.DrawLine(p,17,7,17,10);
                        using (var path = Shape(4.5f,9.4f,15,12,3)) g.DrawPath(p,path);
                        g.DrawLine(p,12,14,12,17);break;
                    case "search":
                        g.DrawEllipse(p,3,3,14.5f,14.5f);g.DrawLine(p,15.5f,15.5f,21,21);break;
                    case "star": case "saved":
                        var star = Points(12,2,15,8.5f,22,9.5f,17,14.5f,18,21.5f,12,18,6,21.5f,7,14.5f,2,9.5f,9,8.5f);
                        if (key == "saved") g.FillPolygon(b,star);
                        g.DrawPolygon(p,star); break;
                    case "history":
                        g.DrawArc(p,3,3,18,18,190,320);
                        g.DrawLines(p,Points(2,4,2,10,8,10));g.DrawLines(p,Points(12,7,12,12,15.5f,14.4f)); break;
                    case "download":
                        g.DrawLine(p,12,3,12,15); g.DrawLines(p,Points(7,10,12,15,17,10));
                        g.DrawLines(p,Points(4,16,4,20,20,20,20,16)); break;
                    case "menu":
                        for (int i=5;i<=19;i+=7) g.FillEllipse(b,i-1.6f,10.4f,3.2f,3.2f);break;
                    case "add":
                        g.DrawLine(p,12,4,12,20);g.DrawLine(p,4,12,20,12);break;
                    case "close":
                        g.DrawLine(p,5,5,19,19); g.DrawLine(p,19,5,5,19);break;
                    case "down": g.DrawLines(p,Points(5,9,12,16,19,9));break;
                    case "tune":
                        g.DrawLine(p,3,7,6,7);g.DrawLine(p,12,7,21,7);g.DrawEllipse(p,6,4,6,6);
                        g.DrawLine(p,3,17,12,17);g.DrawLine(p,18,17,21,17);g.DrawEllipse(p,12,14,6,6);break;
                    case "leaf":
                        g.DrawBezier(p,6,18,0,12,6,6,12,6);
                        g.DrawBezier(p,12,6,16,6,19,4,20,3);
                        g.DrawBezier(p,20,3,23,17,15,24,6,18);
                        g.DrawBezier(p,3,21,6,17,10,16,15,11);break;
                    case "moon": g.DrawArc(p,3,3,18,18,12,248);g.DrawArc(p,10,0,14,14,65,134); break;
                    case "sound": case "mute":
                        g.FillPolygon(b,Points(2,9,6,9,12,4,12,20,6,15,2,15));
                        if (key=="sound") {g.DrawArc(p,9,7,9,10,-55,110);g.DrawArc(p,5,3,17,18,-49,98);}
                        else {g.DrawLine(p,16,9,22,15);g.DrawLine(p,16,15,22,9);}break;
                    case "youtube":
                        using (var rect=Shape(0,3.5f,24,17,5)) g.FillPath(b,rect);
                        g.FillPolygon(dark,Points(10,8,16.5f,12,10,16));break;
                    case "telegram":
                        g.FillEllipse(b,0,0,24,24);
                        g.FillPolygon(dark,Points(4,11.5f,18.8f,5.8f,16.3f,18,10,13.6f,15.7f,8.4f,8.1f,12.8f));break;
                    case "github":
                        g.FillEllipse(b,0,0,24,24);
                        g.FillEllipse(dark,4.5f,6,15,11.5f);
                        g.FillPolygon(dark,Points(5.5f,10,5.8f,4.5f,11,7,13,7,18,4.5f,18.4f,10));
                        g.FillEllipse(dark,9,16,6,11);
                        using (var pen=new Pen(dark,1.5f)) g.DrawBezier(pen,10,20,5,21,6,17,3,17);
                        break;
                    case "reddit":
                        g.FillEllipse(b,0,0,24,24);
                        g.FillEllipse(dark,4,9,16,11);
                        g.FillEllipse(dark,2.5f,10,5,5);g.FillEllipse(dark,16.5f,10,5,5);
                        g.FillEllipse(b,7.4f,12,2.6f,2.6f);g.FillEllipse(b,14,12,2.6f,2.6f);
                        using (var pen=new Pen(dark,1.3f)) g.DrawLines(pen,Points(12,10,13.5f,5,17,6));
                        g.FillEllipse(dark,16,4.5f,3,3);
                        p.Width=1.1f;g.DrawArc(p,9,15,6,2.5f,0,180);break;
                    case "wikipedia":
                        Label(g,"W",-1,-2,26,27,25,value,true,"Times New Roman");break;
                    default:
                        Label(g,key,0,0,24,24,18,value,true,"Segoe UI Semibold");break;
                }
            }
            g.Restore(saved);
        }
    }
}
