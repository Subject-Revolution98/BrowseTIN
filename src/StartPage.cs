using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;

namespace BrowseTIN
{
    internal sealed partial class Browser
    {
        Bitmap banner;
        RectangleF photo;
        int bannerWidth, bannerTop, bannerArtworkLimit;
        string CustomFile { get { return Path.Combine(root,"cover.jpg"); } }

        void DropBanner()
        {
            if (banner!=null) banner.Dispose();
            banner=null;
        }
        void EnsureBanner()
        {
            bannerTop=searchTop-76-logoHeight;
            bannerWidth=Math.Min(W-8,Math.Max(496,(int)(logoHeight*2.25f)));
            var dimensions=new Size(Px(bannerWidth),Px(logoHeight+54));
            if (banner!=null && banner.Size==dimensions && bannerArtworkLimit==artworkLimit) return;
            DropBanner();
            banner=new Bitmap(dimensions.Width,dimensions.Height,PixelFormat.Format32bppPArgb);
            bannerArtworkLimit=artworkLimit;
            using (var g=Graphics.FromImage(banner))
            {
                g.Clear(Color.Black);
                g.ScaleTransform(scale,scale);
                g.SmoothingMode=SmoothingMode.AntiAlias;
                g.InterpolationMode=InterpolationMode.HighQualityBicubic;
                float center=bannerWidth/2f;
                if (logoHeight>0)
                {
                    if (prefs.CustomImage)
                    {
                        try
                        {
                            using (var image=new Bitmap(CustomFile))
                            {
                                float ratio=Math.Min(Math.Max(1,logoHeight-14f)/image.Height,Math.Min(bannerWidth-30f,artworkLimit)/image.Width);
                                float w=ratio*image.Width,h=ratio*image.Height;
                                var rect=new RectangleF(center-w/2,(logoHeight-14-h)/2,w,h);
                                using (var mask=Art.Shape(rect.X,rect.Y,w,h,16))
                                {
                                    g.SetClip(mask);
                                    g.DrawImage(image,rect);
                                    g.ResetClip();
                                }
                            }
                        }
                        catch (Exception) { prefs.CustomImage=false; }
                    }
                    if (!prefs.CustomImage)
                    {
                        using (var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("night.jpg"))
                        using (var image=Image.FromStream(stream))
                        {
                            float width=Math.Min(artworkLimit,Math.Min(bannerWidth-2,logoHeight*2.14f));
                            float height=width*image.Height/image.Width;
                            photo=new RectangleF(center-width/2,logoHeight-height*.837f,width,height);
                            g.DrawImage(image,photo);
                        }
                        Fade(g,new RectangleF(0,0,bannerWidth,logoHeight*.20f),true,false);
                        Fade(g,new RectangleF(0,logoHeight*.83f,bannerWidth,logoHeight*.18f),false,false);
                        Fade(g,new RectangleF(photo.X-1,0,photo.Width*.15f,logoHeight),true,true);
                        Fade(g,new RectangleF(photo.Right-photo.Width*.15f,0,photo.Width*.15f+1,logoHeight),false,true);
                        g.FillRectangle(Brushes.Black,0,logoHeight,bannerWidth,54);
                    }
                }
                float textHeight=logoHeight>0 && logoHeight<160?35:44;
                Art.Wordmark(g,center,logoHeight+(44-textHeight)/2,textHeight);
                // The two pairs of slashes echo the taillight silhouette.
                for(int side=-1;side<=1;side+=2)
                {
                    float inner=center+side*(textHeight*3.74f+19),y=logoHeight+20;
                    using (var ink=new SolidBrush(Art.Gray(130)))
                    {
                        for(int j=0;j<2;j++)
                        {
                            float left=inner+side*j*10-3;
                            g.FillPolygon(ink,new [] { new PointF(left,y-3), new PointF(left+7,y-3),
                                new PointF(left+3,y+3),new PointF(left-4,y+3) });
                        }
                    }
                    float x=inner+side*23;
                    using (var line=new LinearGradientBrush(new PointF(x,y),new PointF(x+side*80,y),Art.Gray(72),Color.Black))
                    using (var p=new Pen(line)) g.DrawLine(p,x,y,x+side*78,y);
                }
            }
        }

        static void Fade(Graphics g,RectangleF r,bool reverse,bool horizontal)
        {
            var clear=Color.FromArgb(0,0,0,0);
            using (var brush=new LinearGradientBrush(r,reverse?Color.Black:clear,reverse?clear:Color.Black,
                horizontal?LinearGradientMode.Horizontal:LinearGradientMode.Vertical))
                g.FillRectangle(brush,r);
        }

        Rectangle LampArea()
        {
            if (banner==null) return new Rectangle(0,Px(Header),Width,Px(Math.Max(0,searchTop-Header-20)));
            return new Rectangle(Px(cx-bannerWidth/2+photo.X+photo.Width*.12f),Px(bannerTop+photo.Y+photo.Height*.44f),
                Px(photo.Width*.48f+4),Px(photo.Height*.28f+4));
        }

        static void Halo(Graphics g,float x,float y,float size, float amount)
        {
            using (var path=new GraphicsPath())
            {
                path.AddEllipse(x-size,y-size*.62f,size*2,size*1.24f);
                using(var glow=new PathGradientBrush(path))
                {
                    glow.CenterColor=Color.FromArgb((int)(165*amount),255,45,82);
                    glow.SurroundColors=new[]{Color.FromArgb(0,255,14,52)};
                    g.FillPath(glow,path);
                }
            }
            using (var core=new SolidBrush(Color.FromArgb((int)(230*amount),255,233,236)))
                g.FillEllipse(core,x-size*.17f,y-size*.046f,size*.34f,size*.092f);
        }

        void DrawBanner(Graphics g)
        {
            EnsureBanner();
            int x=cx-bannerWidth/2;
            var state=g.Save();
            g.ResetTransform();
            g.CompositingMode=CompositingMode.SourceCopy;
            g.DrawImageUnscaled(banner,Px(x),Px(bannerTop));
            g.Restore(state);
            if (!Animated || ignition<0 || prefs.CustomImage || !prefs.ShowArtwork) return;
            float phase=(clock.ElapsedMilliseconds-ignition)/850f;
            if (phase<0 || phase>=1) return;
            float light=(float)Math.Pow(Math.Max(0,Math.Sin(Math.PI*Ease(phase))),1.5);
            float y=bannerTop+photo.Y+photo.Height*.573f;
            foreach(float f in new[]{.250f,.279f,.439f,.479f})
                Halo(g,x+photo.X+f*photo.Width,y,photo.Width*.064f,light);
        }

        void DrawHome(Graphics g,Rectangle clip)
        {
            if (clip.Top<Px(searchTop-20)) DrawBanner(g);
            if (prefs.ShowArtwork && !prefs.CustomImage && Animated)
            {
                int w=Math.Min(artworkLimit,Math.Min(480,(int)(logoHeight*1.42f)));
                Area(cx-w/2,searchTop-76-logoHeight*.74f,w,logoHeight*.70f,"",Ignite);
            }
            DrawWidgets(g);
            int left=cx-searchWidth/2, right=left+searchWidth;
            if (clip.Bottom>=Px(searchTop-3) && clip.Top<=Px(searchTop+61))
            {
                bool hot=Over(right-52,searchTop+9,42,40);
                Art.Box(g,left,searchTop,searchWidth,58,17,21,search.Focused?93:56);
                bool picker=Over(left+6,searchTop+7,53,44);
                if (picker) Art.Box(g,left+7,searchTop+7,49,44,11,38,-1);
                Art.Icon(g,prefs.Engine.Substring(0,1),left+25,searchTop+28,26,241);
                Art.Icon(g,"down",left+44,searchTop+29,12,179);
                using (var pen=new Pen(Art.Gray(63))) g.DrawLine(pen,left+59,searchTop+17,left+59,searchTop+41);
                Art.Box(g,right-51,searchTop+9,42,40,11,hot?211:246,-1);
                Art.Icon(g,"forward",right-30+(hot?2:0),searchTop+29,22,12);
            }
            Area(left,searchTop,searchWidth,58,L.T("Поиск"),delegate { search.Focus(); });
            Area(left+6,searchTop+7,53,44,L.T("Выбрать поисковик"),EngineMenu);
            Area(right-53,searchTop+6,48,46,L.T("Перейти  (Enter)"),delegate {
                if (search.TextLength>0) Submit(search.Text); else search.Focus();
            });
            if (prefs.ShowLinks) DrawShortcuts(g,clip);
            int fy=H-34;
            if (clip.Bottom>=Px(fy-25))
            {
                bool eco=Over(20,fy-16,220,32);
                Art.Icon(g,"leaf",38,fy,19,eco?255:160);
                int n=tabs.Count(t=>t.Sleeping);
                string status=prefs.SaveMemory?L.T("Экономия памяти"):L.T("Экономия выключена");
                if (prefs.SaveMemory && n>0) status+=L.T("   ·   Спят ")+n;
                Art.Label(g,status,55,fy-14,190,28,13,eco?255:169);
                bool tune=Over(W-164,fy-18,140,36);
                Art.Box(g,W-158,fy-17,134,34,10,tune?36:17,tune?75:46);
                Art.Icon(g,"tune",W-135,fy,17,207);
                Art.Label(g,L.T("Настроить"),W-116,fy-15,92,30,14,218);
                bool dash=Over(cx-91,fy-18,182,36);
                Art.Box(g,cx-91,fy-17,182,34,10,dash?36:17,dash?75:46);
                Art.Label(g,L.T("Виджеты") + "  ·  " + EnabledWidgetCount(),cx-86,fy-16,172,32,14,dash?255:218,true);
            }
            Area(20,fy-16,220,32,L.T("Режим сна и использование памяти"),SleepMenu,MemoryReport);
            Area(W-164,fy-18,140,36,L.T("Настройки новой вкладки"),delegate { StudioPage(Section.Home); });
            Area(cx-91,fy-18,182,36,L.T("Виджеты"),OpenWidgets,OpenFinder);
        }

        static string Symbol(Link item)
        {
            if (item==null) return "add";
            string host=new Uri(item.Url).Host;
            if (host.StartsWith("www.")) host=host.Substring(4);
            switch (host)
            {
                case "github.com":return "github";
                case "youtube.com":return "youtube";
                case "web.telegram.org":case "t.me":return "telegram";
                case "reddit.com":return "reddit";
                case "ru.wikipedia.org":case "wikipedia.org":return "wikipedia";
                default:return System.Globalization.StringInfo.GetNextTextElement(item.Name).ToUpperInvariant();
            }
        }

        void DrawShortcuts(Graphics g,Rectangle clip)
        {
            int step=SlotStep;
            for (int i=0;i<CountShortcuts;i++)
            {
                Link item=i<prefs.Shortcuts.Count?prefs.Shortcuts[i]:null;
                int x=SlotX(i),y=quickTop;
                if (clip.Top<Px(y+95) && clip.Bottom>Px(y-10) &&
                    clip.Left<Px(x+step/2) && clip.Right>Px(x-step/2))
                {
                    bool hot=Over(x-step/2+2,y-7,step-4,90);
                    float a=Animated ? Ease(lift[i]) : (hot?1:0);
                    float entry=Animated ? 1-Ease((clock.ElapsedMilliseconds-reveal-i*28)/210f) : 0;
                    float top=y-a*4+entry*9;
                    Art.Box(g,x-27,top,54,54,16,22+(int)(a*19),48+(int)(a*54));
                    Art.Icon(g,Symbol(item),x,top+27,(item==null?22:27)+a*2,item==null?172:245);
                    Art.Label(g,item==null?L.T("Добавить"):item.Name,x-step/2+1,y+61,step-2,21,13,
                        (int)((hot?255:item==null?155:205)*(1-entry*.65f)),true);
                }
                Area(x-step/2+2,y-7,step-4,90,item==null?L.T("Добавить сайт"):item.Url+L.T("  •  ПКМ — изменить"),
                    delegate { if (item==null) EditLink(null); else Navigate(item.Url); },
                    delegate { if (item!=null) LinkMenu(item); },
                    delegate { if (item!=null) NewTab(item.Url); });
            }
        }
    }
}
