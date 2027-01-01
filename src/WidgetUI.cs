using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using System.Linq;
using System.Runtime.InteropServices;

namespace BrowseTIN
{
    internal sealed partial class Browser
    {
        [DllImport("dwmapi.dll")]
        static extern int DwmSetWindowAttribute(IntPtr window,int property,ref int value,int size);

        static readonly string[] Symbols={"\uE706","\uE823","\uE70F","\uE916","\uE787","\uE916","\uE8EF","\uE73A","\uE81C","\uE8AB",
            "\uE8B1","\uE8A7","\uE734","\uE81C","\uE71B","\uE896","\uE9D9","\uE774","\uE9D2","\uE8C1"};
        static Color Category(int id)
        {
            switch(id) {
                case 1:case 3:case 5:case 8:case 17:case 18:return Tail;
                case 2:case 7:case 4:case 19:return Color.FromArgb(195,173,255);
                case 0:case 6:case 9:case 10:return Color.FromArgb(255,192,127);
                default:return Color.FromArgb(135,192,255);
            }
        }
        static void Badge(Graphics g,int id,float x,float y)
        {
            var color=Category(id);
            Art.PaintBox(g,x,y,32,32,10,Art.Blend(Art.Gray(21),color,.13f),Color.Transparent);
            using(var font=new Font("Segoe MDL2 Assets",16,GraphicsUnit.Pixel))
            using(var brush=new SolidBrush(color))
            using(var fmt=new StringFormat {Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center})
                g.DrawString(Symbols[id],font,brush,new RectangleF(x,y,32,32),fmt);
        }

        sealed class WidgetChoice : CheckBox
        {
            internal int Id;
            internal float D;
            bool hot;
            public WidgetChoice() { DoubleBuffered=true; AutoSize=false; Cursor=Cursors.Hand; }
            protected override void OnMouseEnter(EventArgs e) { hot=true; Invalidate(); base.OnMouseEnter(e); }
            protected override void OnMouseLeave(EventArgs e) { hot=false; Invalidate(); base.OnMouseLeave(e); }
            protected override void OnPaint(PaintEventArgs e)
            {
                var g=e.Graphics;
                g.Clear(Parent.BackColor);
                g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
                g.ScaleTransform(D,D);
                float w=Width/D,h=Height/D;
                Art.PaintBox(g,1,1,w-2,h-2,14,Checked?Art.Blend(Art.Gray(18),Tail,.09f):Art.Gray(hot?31:20),
                    (Focused && ShowFocusCues)||hot?Tail:Checked?Art.Blend(Art.Gray(30),Tail,.47f):Art.Gray(41));
                Badge(g,Id,12,h/2-16);
                Art.Label(g,Text,56,0,w-108,h,14,Checked?248:210,false,"Segoe UI Semibold");
                Art.PaintBox(g,w-43,h/2-9,32,18,9,Checked?Tail:Art.Gray(70),Color.Transparent);
                using(var brush=new SolidBrush(Art.Gray(Checked?14:215)))
                    g.FillEllipse(brush,w-(Checked?26:40),h/2-6,12,12);
            }
        }

        sealed class WidgetCard : FlowLayoutPanel
        {
            internal int Id;
            internal float D;
            internal Browser LibraryOwner;
            public WidgetCard() {DoubleBuffered=true;ResizeRedraw=true;}
            protected override void OnPaintBackground(PaintEventArgs e)
            {
                base.OnPaintBackground(e);
                var g=e.Graphics;
                var state=g.Save();
                g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
                g.ScaleTransform(D,D);
                float w=Width/D,h=Height/D;
                var host=Parent as Browser;
                using(var path=Art.Shape(1,1,w-2,h-2,18))
                using(var outside=new Region(new RectangleF(0,0,w,h)))
                {
                    outside.Exclude(path);
                    if(host!=null && host.prefs.Wallpaper!=0)
                    {
                        var corner=g.Save();
                        g.SetClip(outside,CombineMode.Intersect);
                        g.TranslateTransform(-Left/D,-Top/D);
                        host.PaintWallpaper(g);
                        g.Restore(corner);
                    }
                    else using(var b=new SolidBrush(Parent.BackColor)) g.FillRegion(b,outside);
                    using(var pen=new Pen(Art.Gray(45))) g.DrawPath(pen,path);
                }
                using(var mask=Art.Shape(1,1,w-2,h-2,18))
                {
                    g.SetClip(mask,CombineMode.Intersect);
                    using(var wash=new LinearGradientBrush(new RectangleF(0,0,w,66),Color.FromArgb(17,Category(Id)),Color.Transparent,90f))
                        g.FillRectangle(wash,0,0,w,65);
                    if(Id==0)
                    {
                        float t=(float)DateTime.Now.TimeOfDay.TotalDays;
                        var sky=Color.FromArgb(90,120,184);
                        using(var brush=new LinearGradientBrush(new RectangleF(0,h-79,w,80),Color.FromArgb(0,sky),Color.FromArgb(95,sky),90f))
                            g.FillRectangle(brush,0,h-78,w,78);
                        using(var sun=new SolidBrush(t>.25f&&t<.76f?Category(0):Color.AliceBlue))
                            g.FillEllipse(sun,w*.70f,h-64,34,34);
                        using(var pen=new Pen(Color.FromArgb(60,201,207,255),1))
                            for(int i=0;i<8;i++)
                                g.DrawBezier(pen,0,h-19+i*4,w*.28f,h-86+i*6,w*.53f,h+10+i*4,w,h-50+i*4);
                        using(var hills=new SolidBrush(Art.Gray(13)))
                            g.FillPolygon(hills,new[]{new PointF(0,h-14),new PointF(w*.19f,h-35),new PointF(w*.43f,h-13),
                                new PointF(w*.65f,h-42),new PointF(w*.78f,h-28),new PointF(w,h-50),new PointF(w,h),new PointF(0,h)});
                    }
                }
                Badge(g,Id,17,15);
                Art.Label(g,AccessibleName,60,14,w-104,34,15,237,false,"Segoe UI Semibold");
                if(host!=null)
                {
                    if(host.movingPin && (host.dropPin==this || host.heldPin==this))
                        Art.PaintBox(g,2,2,w-4,h-4,18,Color.FromArgb(19,Tail),host.dropPin==this?Tail:Art.Gray(100));
                    if(host.prefs.LockWidgets)Art.Icon(g,"lock",w-24,31,16,162);
                    else using(var ink=new SolidBrush(Art.Gray(155)))
                        for(int i=0;i<6;i++)g.FillEllipse(ink,w-29+(i%2)*6,24+i/2*6,3,3);
                }
                else if(LibraryOwner!=null)
                {
                    bool pinned=LibraryOwner.prefs.HomeWidgets.Contains(WidgetCatalog.Keys[Id]);
                    Art.PaintBox(g,w-40,17,28,28,10,pinned?Art.Blend(Art.Gray(22),Tail,.15f):Art.Gray(36),Color.Transparent);
                    Art.Icon(g,pinned?"saved":"add",w-26,31,16,pinned?-1:220);
                }
                g.Restore(state);
            }
        }

        sealed class Strip : Control
        {
            public double Fraction {get;set;}
            public bool Ticks {get;set;}
            public Strip() {DoubleBuffered=true;}
            protected override void OnPaint(PaintEventArgs e)
            {
                float x=Width*(float)Math.Max(0,Math.Min(1,Fraction));
                e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;
                if(Ticks)
                {
                    using(var past=new Pen(Tail,Width/110f))
                    using(var future=new Pen(Art.Gray(72),Width/110f))
                    for(int i=0;i<60;i++)
                    {
                        float pos=(i+.5f)*Width/60;
                        e.Graphics.DrawLine(pos<=x?past:future,pos,i%5==0?0:Height*.35f,pos,Height);
                    }
                    return;
                }
                Art.PaintBox(e.Graphics,0,1,Width,Height-2,5,Art.Gray(53),Color.Transparent);
                if(x>0) Art.PaintBox(e.Graphics,0,1,x,Height-2,5,Tail,Color.Transparent);
            }
        }

        Button WidgetButton(string text,Action action,bool primary=false,int width=0)
        {
            int size;
            using(var font=new Font("Segoe UI",14*scale,GraphicsUnit.Pixel))
                size=width==0?Math.Max(Px(86),TextRenderer.MeasureText(text,font).Width+Px(32)):Px(width);
            var button=new Tile {Text=text,AccessibleName=text,Dpi=scale,CenterText=true,Bright=primary,
                Size=new Size(size,Px(36)),Margin=new Padding(Px(3))};
            button.Click+=delegate {action();};
            return button;
        }

        Form WidgetForm(string name,int width,int height,Form owner)
        {
            var screen=Screen.FromControl(owner).WorkingArea;
            var f=new Form {Text=name+"    ·    BrowseTIN",StartPosition=FormStartPosition.CenterParent,ShowInTaskbar=false,
                AutoScaleMode=AutoScaleMode.None,BackColor=Art.Gray(7),ForeColor=Color.White,Icon=Icon,
                Font=new Font("Segoe UI",14*scale,GraphicsUnit.Pixel),
                MinimumSize=new Size(Math.Min(Px(540),screen.Width),Math.Min(Px(410),screen.Height)),
                ClientSize=new Size(Math.Min(Px(width),screen.Width-40),Math.Min(Px(height),screen.Height-70)),
                KeyPreview=true,MinimizeBox=false};
            f.HandleCreated+=delegate {int dark=1; DwmSetWindowAttribute(f.Handle,20,ref dark,4);};
            f.KeyDown+=delegate(object sender,KeyEventArgs e) {if(e.KeyCode==Keys.Escape) f.Close();};
            return f;
        }

        bool ConfigureWidgets(Form owner,bool home=false)
        {
            using(Form f=WidgetForm(L.T(home?"Виджеты на главной":"Выбор виджетов"),798,736,owner))
            {
                var pane=new FlowLayoutPanel {Dock=DockStyle.Fill,AutoScroll=true,Padding=new Padding(Px(15),0,Px(15),0)};
                var top=new Panel {Dock=DockStyle.Top,Height=Px(119),Padding=new Padding(Px(17))};
                var query=new Input(27,15,scale) {Hint=L.T("Поиск виджетов"),AccessibleName=L.T("Поиск виджетов"),
                    Anchor=AnchorStyles.Left|AnchorStyles.Right|AnchorStyles.Top};
                var field=new Panel {Dock=DockStyle.Top,Height=Px(42)};
                field.Paint+=delegate(object sender,PaintEventArgs e) {
                    var g=e.Graphics; g.ScaleTransform(scale,scale);g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
                    Art.PaintBox(g,2,1,field.Width/scale-4,39,14,Art.Gray(27),query.Focused?Tail:Art.Gray(55));
                    Art.Icon(g,"search",24,21,18,-1);
                };
                query.SetBounds(Px(44),Px(11),Math.Max(1,field.Width-Px(60)),query.PreferredHeight);
                query.Enter+=delegate{field.Invalidate();};query.Leave+=delegate{field.Invalidate();};
                field.Controls.Add(query);
                var presets=new FlowLayoutPanel {Dock=DockStyle.Bottom,Height=Px(42),WrapContents=false,AutoScroll=true};
                var boxes=new WidgetChoice[20];
                var count=new Label {ForeColor=Tail,TextAlign=ContentAlignment.MiddleLeft,AutoEllipsis=true,
                    Dock=DockStyle.Fill,Padding=new Padding(Px(7),0,0,0)};
                Action update=delegate { count.Text=String.Format(L.T("Выбрано: {0} из 20"),boxes.Count(b=>b!=null && b.Checked)); };
                for(int i=0;i<boxes.Length;i++)
                {
                    var box=boxes[i]=new WidgetChoice {Text=L.T(WidgetCatalog.Names[i]),Checked=home?prefs.HomeWidgets.Contains(WidgetCatalog.Keys[i]):WidgetEnabled(i),Id=i,D=scale,
                        AccessibleName=L.T(WidgetCatalog.Names[i]),Height=Px(55),Margin=new Padding(Px(5))};
                    box.CheckedChanged+=delegate {update();};
                    pane.Controls.Add(box);
                }
                var empty=WidgetLabel(L.T("Ничего не найдено"));
                empty.Visible=false; pane.Controls.Add(empty);
                Action layout=delegate {
                    int avail=pane.Width-pane.Padding.Horizontal-SystemInformation.VerticalScrollBarWidth-Px(2);
                    int cols=Math.Max(1,Math.Min(3,avail/Px(311)));
                    pane.SuspendLayout();
                    foreach(var box in boxes) box.Width=avail/cols-box.Margin.Horizontal;
                    pane.ResumeLayout(true);
                };
                pane.SizeChanged+=delegate { layout(); };
                query.TextChanged+=delegate {
                    pane.SuspendLayout();
                    pane.AutoScrollPosition=Point.Empty;
                    foreach(var box in boxes)
                        box.Visible=box.Text.IndexOf(query.Text.Trim(),StringComparison.CurrentCultureIgnoreCase)>=0;
                    empty.Visible=!boxes.Any(x=>x.Visible);
                    pane.ResumeLayout(true);
                };
                presets.Controls.Add(WidgetButton(L.T("Рекомендуемые"),delegate { for(int i=0;i<boxes.Length;i++) boxes[i].Checked=home?(i==4||i==7||i==18):i<8; }));
                presets.Controls.Add(WidgetButton(L.T("Все виджеты"),delegate { foreach(var box in boxes) box.Checked=true; }));
                presets.Controls.Add(WidgetButton(L.T("Снять выбор"),delegate { foreach(var box in boxes) box.Checked=false; }));
                top.Controls.Add(field); top.Controls.Add(presets);
                var bottom=new Panel {Dock=DockStyle.Bottom,Height=Px(70),Padding=new Padding(Px(15))};
                var buttons=new FlowLayoutPanel {Dock=DockStyle.Right,Width=Px(248),WrapContents=false};
                buttons.Controls.Add(WidgetButton(L.T("Отмена"),delegate {f.Close();},false,106));
                var save=WidgetButton(L.T("Сохранить"),delegate {
                    if(home)
                    {
                        var chosen=boxes.Where(x=>x.Checked).Select(x=>WidgetCatalog.Keys[x.Id]).ToList();
                        var added=chosen.Except(prefs.HomeWidgets).FirstOrDefault();
                        if(added!=null || chosen.Count!=prefs.HomeWidgets.Count || pinsFolded)RememberGrid();
                        prefs.HomeWidgets=MergePins(prefs.HomeWidgets,chosen);
                        prefs.Folded=pinsFolded=false;
                        if(added!=null)pinOffset=prefs.HomeWidgets.IndexOf(added);
                    }
                    if(!home)for(int i=0;i<boxes.Length;i++) WidgetEnabled(i,boxes[i].Checked);
                    f.DialogResult=DialogResult.OK;
                    f.Close();
                },true,126);
                buttons.Controls.Add(save);
                f.AcceptButton=save;
                bottom.Controls.Add(count);bottom.Controls.Add(buttons);
                f.Controls.Add(pane); f.Controls.Add(top); f.Controls.Add(bottom);
                f.Shown+=delegate {layout();update();query.Focus();};
                if(f.ShowDialog(owner)!=DialogResult.OK) return false;
                Changed();LayoutPage();ScheduleWidgets();Invalidate();return true;
            }
        }
    }
}
