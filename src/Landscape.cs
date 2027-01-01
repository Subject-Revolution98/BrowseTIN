using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Windows.Forms;

namespace BrowseTIN
{
    internal sealed partial class Browser
    {
        Bitmap backdrop;
        int backdropKind;
        long launchAt=-1;
        const int LaunchDuration=780;

        static Bitmap Landscape(int kind,int width,int height)
        {
            var bitmap=new Bitmap(width,height,PixelFormat.Format32bppPArgb);
            using(var g=Graphics.FromImage(bitmap))
            {
                g.SmoothingMode=SmoothingMode.AntiAlias;
                g.ScaleTransform(width/1000f,height/600f);
                var bounds=new RectangleF(-1,-1,1002,602);
                if(kind==0){g.Clear(Art.Gray(4));return bitmap;}
                bool dusk=kind==2;
                using(var sky=new LinearGradientBrush(bounds,Color.Black,Color.Black,90f))
                {
                    sky.InterpolationColors=new ColorBlend {
                        Colors=dusk?new[]{Color.FromArgb(21,18,53),Color.FromArgb(91,50,97),Color.FromArgb(244,126,87),Color.FromArgb(32,29,55)}
                            :new[]{Color.FromArgb(6,14,32),Color.FromArgb(13,30,55),Color.FromArgb(20,55,72),Color.FromArgb(7,16,33)},
                        Positions=new[]{0f,.31f,.57f,1f}};
                    g.FillRectangle(sky,bounds);
                }
                var rnd=new Random(53);
                for(int i=0;i<360;i++)
                {
                    float x=rnd.Next(1000),y=rnd.Next(290),r=i%17==0?1.8f:1;
                    using(var brush=new SolidBrush(Color.FromArgb(rnd.Next(40,175),221,240,255)))g.FillEllipse(brush,x,y,r,r);
                }
                if(dusk)
                {
                    using(var sun=new SolidBrush(Color.FromArgb(255,217,159)))g.FillEllipse(sun,782,199,107,107);
                    using(var p=new Pen(Color.FromArgb(85,249,157,137),2))
                        for(int i=0;i<6;i++)g.DrawLine(p,724+i*7,262+i*6,974,262+i*6);
                }
                else
                {
                    for(int k=0;k<2;k++)
                    for(int i=0;i<105;i++)
                    {
                        float t=i/105f;
                        float h=125+80*k-i*1.8f;
                        using(var p=new Pen(Color.FromArgb((int)(43*(1-t)*(1-t)),k==0?Color.FromArgb(42,232,192):Color.FromArgb(142,110,250)),4))
                            g.DrawBezier(p,-40,h+128,310,h-240,520,h+286,1060,h-95);
                    }
                    using(var moon=new SolidBrush(Color.FromArgb(224,226,252,255)))g.FillEllipse(moon,816,115,42,42);
                }
                Color[] ranges=dusk?new[]{Color.FromArgb(125,67,97),Color.FromArgb(74,46,85),Color.FromArgb(41,32,66),Color.FromArgb(17,18,37)}
                    :new[]{Color.FromArgb(29,72,84),Color.FromArgb(19,49,74),Color.FromArgb(16,32,58),Color.FromArgb(7,16,29)};
                for(int k=0;k<4;k++)
                {
                    var points=new PointF[254];
                    float noise=0;
                    for(int i=0;i<=250;i++)
                    {
                        double x=i*4;
                        noise=noise*.8f+rnd.Next(-5,6);
                        float y=(float)(283+k*55+Math.Sin(x*.009+k*2.1)*41+Math.Sin(x*.025+k)*18+Math.Sin(x*.056)*6)+noise;
                        points[i]=new PointF((float)x,y);
                    }
                    points[251]=new PointF(1001,600);points[252]=new PointF(-1,600);points[253]=points[0];
                    using(var b=new SolidBrush(ranges[k]))g.FillPolygon(b,points);
                }
                using(var shade=new LinearGradientBrush(bounds,Color.FromArgb(10,5,9,17),Color.FromArgb(225,5,9,17),90f))
                    g.FillRectangle(shade,bounds);
            }
            return bitmap;
        }
        void DropWallpaper()
        {
            if(backdrop!=null)backdrop.Dispose();
            backdrop=null;
        }
        void PaintWallpaper(Graphics g)
        {
            if(prefs.Wallpaper==0)return;
            if(backdrop==null || backdropKind!=prefs.Wallpaper)
            {
                DropWallpaper();backdropKind=prefs.Wallpaper;
                backdrop=backdropKind==3?ReadWallpaper():Landscape(backdropKind,1000,600);
            }
            var saved=g.Save();
            var area=new Rectangle(0,Header,W+1,H-Header+1);
            g.SetClip(area,CombineMode.Intersect);
            float s=Math.Max(area.Width/(float)backdrop.Width,area.Height/(float)backdrop.Height);
            float width=backdrop.Width*s,height=backdrop.Height*s;
            float top=Header+(backdropKind==3?(area.Height-height)/2f:0);
            g.DrawImage(backdrop,new RectangleF((area.Width-width)/2f,top,width,height));
            if(backdropKind==3)using(var shade=new SolidBrush(Color.FromArgb(85,5,9,16)))g.FillRectangle(shade,area);
            if(ShowSky){if(!skyTimer.Enabled)skyTimer.Start();DrawSky(g);}
            if(prefs.DimWallpaper)using(var ink=new SolidBrush(Color.FromArgb(125,4,8,15)))g.FillRectangle(ink,area);
            g.Restore(saved);
        }
        void StartLaunch()
        {
            if(!Animated || !prefs.LaunchMotion || !active.Home || !Visible)return;
            launchAt=clock.ElapsedMilliseconds;
            reveal=launchAt;
            Play();Invalidate();
        }
        float LaunchPhase()
        {
            return launchAt<0?1:Math.Min(1,(clock.ElapsedMilliseconds-launchAt)/(float)LaunchDuration);
        }
        void LaunchSweep(Graphics g)
        {
            float t=LaunchPhase();
            if(t>=1)return;
            float span=searchWidth*.48f*Ease(t);
            float y=searchTop-5;
            using(var beam=new Pen(Color.FromArgb((int)(240*Math.Sin(t*Math.PI)),Tail),2))
                g.DrawLine(beam,cx-span,y,cx+span,y);
        }
        sealed class ThemeButton : Button
        {
            internal int Kind;
            internal float D;
            internal bool Selected;
            Bitmap image;
            public ThemeButton(){DoubleBuffered=true;Cursor=Cursors.Hand;FlatStyle=FlatStyle.Flat;FlatAppearance.BorderSize=0;}
            protected override void Dispose(bool disposing){if(disposing && image!=null)image.Dispose();base.Dispose(disposing);}
            protected override void OnPaint(PaintEventArgs e)
            {
                var g=e.Graphics;g.Clear(Parent.BackColor);
                g.ScaleTransform(D,D);g.SmoothingMode=SmoothingMode.AntiAlias;
                g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
                if(image==null)image=Landscape(Kind,300,180);
                float w=Width/D,h=Height/D;
                using(var path=Art.Shape(2,2,w-4,h-4,14))
                {
                    g.SetClip(path);g.DrawImage(image,new RectangleF(0,0,w,h));
                    using(var b=new SolidBrush(Color.FromArgb(160,9,12,24)))g.FillRectangle(b,0,h-35,w,35);
                    g.ResetClip();
                    using(var p=new Pen(Selected||Focused?Tail:Art.Gray(60),Selected?2:1))g.DrawPath(p,path);
                }
                Art.Label(g,Text,14,h-36,w-45,34,14,243,false,"Segoe UI Semibold");
                if(Selected)Art.Icon(g,"saved",w-22,h-19,15,-1);
            }
        }
        sealed partial class Studio
        {
            void Appearance()
            {
                Tile myBackground=null;
                var group=new ThemeButton[3];
                string[] names={L.T("Графит"),L.T("Сияние"),L.T("Закат")};
                for(int i=0;i<3;i++)
                {
                    int id=i;
                    var tile=group[i]=Put(page,new ThemeButton{Kind=i,D=d,Text=names[i],AccessibleName=names[i],Selected=p.Wallpaper==i},i*201,y,192,110);
                    tile.Click+=delegate {
                        p.Wallpaper=id;
                        if(myBackground!=null){myBackground.Selected=false;myBackground.Invalidate();}
                        foreach(var item in group){item.Selected=item.Kind==id;item.Invalidate();}
                        b.DropWallpaper();b.Changed();b.Invalidate(true);
                    };
                }
                y+=124;
                if(!b.privateSession && !b.readOnly)
                {
                    Row(L.T("Выбрать фон с компьютера…"),delegate{ExitTo(b.ChooseWallpaper);});
                    if(p.WallpaperId!=Guid.Empty)
                    {
                        myBackground=Row(L.T("Мой фон"),delegate{p.Wallpaper=3;b.DropWallpaper();b.Changed();b.Invalidate(true);ShowPage(Section.Appearance);});
                        myBackground.Selected=p.Wallpaper==3;
                    }
                }
                Toggle(L.T("Живое небо"),p.LiveSky,v=>{p.LiveSky=v;b.Invalidate();});
                Hint(L.T("Для тем «Сияние» и «Закат». При смене вкладки или окна движение останавливается."));
                Toggle(L.T("Затемнить фон"),p.DimWallpaper,v=>{p.DimWallpaper=v;b.Invalidate(true);});
                Toggle(L.T("Анимация запуска"),p.LaunchMotion,v=>p.LaunchMotion=v);
                Toggle(L.T("Надпись BrowseTIN"),p.ShowBrand,v=>p.ShowBrand=v);
                Toggle(L.T("Компактные ссылки"),p.CompactLinks,v=>p.CompactLinks=v);
                Toggle(L.T("24-часовой формат"),p.Use24Hour,v=>p.Use24Hour=v);
                Toggle(L.T("Секунды на главной"),p.ShowSeconds,v=>p.ShowSeconds=v);
                Picker(L.T("Карточек в ряду"),new[]{L.T("Авто"),"1","2","3","4"},p.WidgetColumns,v=>{b.RememberGrid();p.WidgetColumns=v;b.pinOffset=0;});
                Picker(L.T("Рядов на главной"),new[]{L.T("Авто"),"1","2","3"},p.WidgetRows,v=>{b.RememberGrid();p.WidgetRows=v;b.pinOffset=0;});
                Hint(L.T("Размер сетки зависит от окна. Alt + PgUp / PgDn листает страницы."));
                Toggle(L.T("Зафиксировать порядок"),p.LockWidgets,v=>p.LockWidgets=v);
                Toggle(L.T("Редкие обновления виджетов"),p.QuietWidgets,v=>p.QuietWidgets=v);
                Hint(L.T("Без секунд на часах. Память обновляется раз в 30 секунд."));
                var intervals=new[]{5,10,15,30};
                Picker(L.T("Шаг перемотки"),new[]{"5 s","10 s","15 s","30 s"},Array.IndexOf(intervals,p.SeekInterval),v=>p.SeekInterval=intervals[v]);
                Toggle(L.T("Поиск в новой вкладке"),p.OpenSearchTab,v=>p.OpenSearchTab=v);
                Row(L.T("Повторить анимацию"),delegate{ExitTo(b.StartLaunch);});
                ColorSettings();
            }
        }
    }
}
