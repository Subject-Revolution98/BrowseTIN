using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;
using System.Diagnostics;
using System.Reflection;

namespace BrowseTIN
{
    internal sealed partial class Browser
    {
        enum Section { General, Home, Appearance, Speed, Privacy, Notes, Extensions, Import, Feedback, About, Welcome }

        void StudioPage(Section section)
        {
            if (closing) return;
            DismissFinder(false);
            Action after;
            bool greeted;
            using (var dialog=new Studio(this,section))
            {
                dialog.ShowDialog(this);
                after=dialog.After;
                greeted=dialog.DisplayedWelcome;
            }
            ApplyOptions();
            Flush();
            if (after!=null) Later(after);
            else { FocusPage(); Ignite(); if(greeted){StartGreeting();StartLaunch();} }
        }

        sealed class Tile : Button
        {
            public bool Bright, Selected, Switch, Checked, Rail, Picker, CenterText;
            public int SymbolIndex=-1;
            public float Knob;
            public float Dpi;
            bool hot;
            public Tile()
            {
                FlatStyle=FlatStyle.Flat;
                FlatAppearance.BorderSize=0;
                UseVisualStyleBackColor=false;
                Cursor=Cursors.Hand;
                DoubleBuffered=true;
            }
            protected override void OnMouseEnter(EventArgs e) { hot=true; Invalidate(); base.OnMouseEnter(e); }
            protected override void OnMouseLeave(EventArgs e) { hot=false; Invalidate(); base.OnMouseLeave(e); }
            protected override void OnPaint(PaintEventArgs e)
            {
                Graphics g=e.Graphics;
                g.Clear(Rail?Art.Gray(7):Parent.BackColor);
                g.SmoothingMode=SmoothingMode.AntiAlias;
                g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
                g.ScaleTransform(Dpi,Dpi);
                float w=Width/Dpi, h=Height/Dpi;
                Color fill=Bright?(hot?Art.Blend(Tail,Color.White,.22f):Tail):
                    Selected?Art.Blend(Art.Gray(18),Tail,.15f):Art.Gray(hot?40:Switch?23:31);
                if (!Rail || hot || Selected || (Focused && ShowFocusCues))
                    Art.PaintBox(g,1,1,w-2,h-2,11,fill,Focused && ShowFocusCues?Tail:Bright||Rail?Color.Transparent:Art.Gray(44));
                if(Rail && SymbolIndex>=0) Art.Icon(g,new[]{"tune","home","moon","leaf","lock","grid","add","download","globe","brand"}[SymbolIndex],22,h/2,18,Selected?-1:182);
                if (Picker) Art.Icon(g,"down",w-20,h/2,16,181);
                if (Switch)
                {
                    Art.PaintBox(g,w-56,h/2-10,40,20,10,Art.Blend(Art.Gray(67),Tail,Knob),Color.Transparent);
                    using(var ink=new SolidBrush(Art.Gray((int)(220-200*Knob))))
                        g.FillEllipse(ink,w-53+20*Knob,h/2-7,14,14);
                }
                if (!Picker && !Switch && !Rail && !Bright && !CenterText && w>310) Art.Icon(g,"forward",w-26,h/2,16,hot?-1:165);
                float padding=Picker && w<100?10:Rail?41:CenterText && !Switch && !Picker && w<64 ? 3 : 14;
                Art.Label(g,Text,padding,0,Math.Max(1,w-(Switch?82:Picker?48:Rail?51:!Bright && !CenterText && w>310?51:2*padding)),h,14,
                    !Enabled?113:Bright?14:Selected?254:225,Bright||CenterText,Selected||Bright?"Segoe UI Semibold":"Segoe UI");
            }
        }

        sealed partial class Studio : Form
        {
            readonly Browser b;
            readonly Preferences p;
            readonly float d;
            readonly Timer effect=new Timer { Interval=16 };
            readonly ToolTip details=new ToolTip { InitialDelay=600, ReshowDelay=100, AutoPopDelay=7000 };
            readonly Stopwatch elapsed=Stopwatch.StartNew();
            Panel page;
            Section current;
            int y;
            int generation;
            bool busy;
            Tile changing;
            long changeAt;
            public Action After;
            public bool DisplayedWelcome;
            const int Side=226, Wide=594, High=606;
            int P(float n) { return (int)Math.Round(n*d); }

            public Studio(Browser owner,Section start)
            {
                b=owner;
                p=b.prefs;
                var screen=Screen.FromControl(b).WorkingArea;
                d=Math.Min(b.scale,Math.Min((screen.Width-18)/878f,(screen.Height-22)/(float)High));
                AutoScaleMode=AutoScaleMode.None;
                ShowInTaskbar=false;
                FormBorderStyle=FormBorderStyle.None;
                DoubleBuffered=true;
                KeyPreview=true;
                StartPosition=FormStartPosition.CenterParent;
                ClientSize=new Size(P(878),P(High));
                BackColor=Art.Gray(15);
                ForeColor=Color.White;
                Font=new Font("Segoe UI",14*d,GraphicsUnit.Pixel);
                effect.Tick+=delegate { Frame(); };
                FormClosing+=delegate(object s,FormClosingEventArgs e) {
                    if (busy && e.CloseReason==CloseReason.UserClosing) e.Cancel=true;
                    if (!e.Cancel && current==Section.Welcome) p.Welcomed=true;
                };
                ShowPage(start);
                Shown+=delegate { if (current==Section.Welcome) PlayWelcome(); };
                if (start!=Section.Welcome && b.Animated && !b.testing)
                {
                    Opacity=.72;
                    Shown+=delegate { fading=true; fadeAt=elapsed.ElapsedMilliseconds; effect.Start(); };
                }
            }

            protected override void Dispose(bool disposing)
            {
                if (disposing) { details.Dispose(); effect.Dispose(); DropWelcome(); }
                base.Dispose(disposing);
            }

            protected override bool ProcessCmdKey(ref Message msg,Keys key)
            {
                if (key==Keys.Escape) { Close(); return true; }
                return base.ProcessCmdKey(ref msg,key);
            }

            protected override void OnMouseDown(MouseEventArgs e)
            {
                base.OnMouseDown(e);
                if (e.Button==MouseButtons.Left) { ReleaseCapture(); SendMessage(Handle,0xA1,(IntPtr)2,IntPtr.Zero); }
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                base.OnPaint(e);
                var g=e.Graphics;
                g.SmoothingMode=SmoothingMode.AntiAlias;
                g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
                g.ScaleTransform(d,d);
                Art.Box(g,0,0,Side,High,0,7,-1);
                Art.Box(g,0,0,877,High-1,0,-1,65);
                Art.Wordmark(g,Side/2,32,22);
                Art.Label(g,"v"+Program.ReleaseName+"   ·   x64",24,High-54,185,28,12,137,false,"Consolas");
                if (current==Section.Welcome) PaintWelcome(g);
            }

            const int WelcomeDuration=1050;
            long welcomeAt=-1;
            Bitmap welcomeStrip;
            void DropWelcome()
            {
                if (welcomeStrip!=null) welcomeStrip.Dispose();
                welcomeStrip=null;
            }
            void PlayWelcome()
            {
                if (current!=Section.Welcome || !b.Animated) return;
                welcomeAt=elapsed.ElapsedMilliseconds;
                effect.Start();
                Invalidate();
            }
            float IntroTime()
            {
                return welcomeAt<0 || !b.Animated?1:Math.Min(1,(elapsed.ElapsedMilliseconds-welcomeAt)/(float)WelcomeDuration);
            }
            void PaintWelcome(Graphics g)
            {
                float t=IntroTime();
                float entry=Ease(Math.Min(1,t*1.8f));
                if (welcomeStrip==null)
                {
                    welcomeStrip=new Bitmap(P(Side-1),P(340));
                    using(var plate=Graphics.FromImage(welcomeStrip))
                    using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("night.jpg"))
                    using(var image=Image.FromStream(stream))
                    {
                        plate.ScaleTransform(d,d);
                        plate.InterpolationMode=InterpolationMode.HighQualityBicubic;
                        plate.SmoothingMode=SmoothingMode.AntiAlias;
                        plate.Clear(Art.Gray(7));
                        using(var clip=Art.Shape(14,9,Side-28,320,22)) plate.SetClip(clip);
                        plate.DrawImage(image,new Rectangle(-90,0,510,340));
                        using(var tint=new SolidBrush(Color.FromArgb(32,Tail))) plate.FillRectangle(tint,0,0,Side,340);
                        
                        
                    }
                }
                var saved=g.Save();
                g.SetClip(new RectangleF(1,127,Side-1,340),CombineMode.Intersect);
                g.DrawImage(welcomeStrip,new RectangleF(1,127,Side-1,340));
                if (t<1)
                {
                    float sweep=(Side+95)*Math.Min(1,t*1.9f)-94;
                    using(var cover=new LinearGradientBrush(new PointF(sweep,0),new PointF(sweep+94,0),
                        Color.FromArgb(0,8,8,8),Art.Gray(8)))
                        g.FillRectangle(cover,sweep,127,94,340);
                    using(var solid=new SolidBrush(Art.Gray(8)))
                        g.FillRectangle(solid,sweep+93,127,Math.Max(0,Side-sweep-92),340);
                    float glow=(float)Math.Pow(Math.Max(0,Math.Sin(Math.PI*(t-.33f)/.67f)),2);
                    if (glow>.01f)
                        foreach(float x in new[]{38f,53f,135f,155f}) Halo(g,x,322,45,glow);
                }
                g.Restore(saved);
                Art.Label(g,L.T("Добро пожаловать!"),260+28*(1-entry),21,536,49,27,
                    (int)(86+166*entry),false,"Segoe UI Semibold");
                if (t<=1)
                {
                    using(var light=new Pen(Color.FromArgb((int)(150+90*Math.Sin(Math.PI*t)),Tail),2))
                        g.DrawLine(light,262,74,262+64*entry,74);
                }
            }

            bool fading;
            long fadeAt;
            void Frame()
            {
                if (welcomeAt>=0)
                {
                    if (IntroTime()>=1 || current!=Section.Welcome) welcomeAt=-1;
                    Invalidate(new Rectangle(P(1),P(127),P(Side-1),P(340)));
                    Invalidate(new Rectangle(P(251),P(17),P(550),P(65)));
                }
                if (fading)
                {
                    float amount=Ease((elapsed.ElapsedMilliseconds-fadeAt)/155f);
                    if (amount>=1) { fading=false; Opacity=1; }
                    else Opacity=.72+.28*amount;
                }
                if (changing==null || changing.IsDisposed || !b.Animated)
                {
                    if (changing!=null && !changing.IsDisposed) { changing.Knob=changing.Checked?1:0; changing.Invalidate(); }
                    if (welcomeAt<0 && !fading) effect.Stop();
                    return;
                }
                float a=Ease((elapsed.ElapsedMilliseconds-changeAt)/158f);
                changing.Knob=changing.Checked?a:1-a;
                changing.Invalidate();
                if (a>=1 && welcomeAt<0 && !fading) { effect.Stop(); changing=null; }
            }

            T Put<T>(Control box,T c,int x,int top,int w,int h) where T:Control
            {
                c.SetBounds(P(x),P(top),P(w),P(h));
                box.Controls.Add(c);
                return c;
            }

            Tile Btn(Control box,string label,int x,int top,int w,int h,Action action,bool white=false)
            {
                var tile=Put(box,new Tile { Dpi=d,Text=label,AccessibleName=label,Bright=white },x,top,w,h);
                details.SetToolTip(tile,label);
                tile.Click+=delegate { if (!busy) action(); };
                return tile;
            }
            Tile Row(string label,Action action,bool white=false)
            {
                var tile=Btn(page,label,0,y,Wide,42,action,white);
                y+=49;
                return tile;
            }
            Label Caption(string text,int x,int top,int w,int h,int size,int gray)
            {
                return Put(page,new Label { Text=text,UseMnemonic=false,ForeColor=Art.Gray(gray),
                    Font=new Font(size>18?"Segoe UI Semibold":"Segoe UI",size*d,GraphicsUnit.Pixel),
                    TextAlign=ContentAlignment.MiddleLeft },x,top,w,h);
            }
            void Hint(string value,int lines=2)
            {
                int h=lines*21;
                Caption(value,2,y,Wide-6,h,14,175);
                y+=h+11;
            }
            void Line(string title,string value)
            {
                Caption(title,3,y,320,34,14,177);
                Caption(value,350,y,240,34,14,238);
                y+=35;
            }
            void Toggle(string label,bool initial,Action<bool> save)
            {
                Tile item=null;
                item=Row(label,delegate {
                    if (changing!=null && changing!=item && !changing.IsDisposed)
                    {
                        changing.Knob=changing.Checked?1:0;
                        changing.Invalidate();
                    }
                    item.Checked=!item.Checked;
                    save(item.Checked);
                    b.Changed();
                    item.AccessibleDescription=item.Checked?L.T("Вкл."):L.T("Выкл.");
                    changing=item;
                    changeAt=elapsed.ElapsedMilliseconds;
                    effect.Start();
                    Frame();
                });
                item.AccessibleRole=AccessibleRole.CheckButton;
                item.AccessibleDescription=initial?L.T("Вкл."):L.T("Выкл.");
                item.Checked=initial;
                item.Switch=true;
                item.Knob=initial?1:0;
            }
            void Picker(string label,string[] choices,int value,Action<int> save)
            {
                Caption(label,3,y,286,39,15,219);
                Tile pick=null;
                int selected=Math.Max(0,Math.Min(choices.Length-1,value));
                pick=Btn(page,choices[selected],302,y+1,290,38,delegate {
                    var menu=new ContextMenuStrip {
                        BackColor=Art.Gray(24),ForeColor=Color.White,ShowImageMargin=false,
                        Font=Font,Renderer=new ToolStripProfessionalRenderer(new Palette()) {RoundedEdges=false}
                    };
                    for(int n=0;n<choices.Length;n++)
                    {
                        int index=n;
                        var option=new ToolStripMenuItem(choices[n]) { ForeColor=Color.White,
                            ShortcutKeyDisplayString=index==selected?"✓":"",Padding=new Padding(P(8),P(6),P(8),P(6)) };
                        option.Click+=delegate {
                            selected=index;
                            pick.Text=choices[index];
                            pick.AccessibleName=label+"  "+pick.Text;
                            details.SetToolTip(pick,pick.AccessibleName);
                            save(index);
                            b.Changed();
                        };
                        menu.Items.Add(option);
                    }
                    menu.Closed+=delegate { b.Later(menu.Dispose); };
                    menu.Show(pick,new Point(0,pick.Height));
                });
                pick.Picker=true;
                pick.AccessibleName=label+"  "+pick.Text;
                details.SetToolTip(pick,pick.AccessibleName);
                y+=49;
            }
            Input Field(string label,string value,int length,Action<string> save)
            {
                Caption(label,3,y,286,39,15,219);
                var frame=Put(page,new Panel {BackColor=page.BackColor},302,y+2,290,36);
                frame.Paint+=delegate(object sender,PaintEventArgs e) {
                    e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;
                    Art.PaintBox(e.Graphics,1,1,frame.Width-2,frame.Height-2,P(10),Art.Gray(36),frame.ContainsFocus?Tail:Art.Gray(52));
                };
                frame.Enter+=delegate {frame.Invalidate();};
                frame.Leave+=delegate {frame.Invalidate();};
                var field=Put(frame,new Input(36,15,d){AccessibleName=label,MaxLength=length,Text=value},10,7,269,25);
                field.TextChanged+=delegate { save(field.Text); b.Changed(); };
                y+=49;
                return field;
            }
            void ExitTo(Action work)
            {
                After=work;
                Close();
            }
            void Open(string url) { ExitTo(delegate { b.NewTab(url); }); }
            void Alert(string value) { MessageBox.Show(this,value,"BrowseTIN",MessageBoxButtons.OK,MessageBoxIcon.Information); }
            bool Confirm(string value)
            {
                return MessageBox.Show(this,value,"BrowseTIN",MessageBoxButtons.YesNo,MessageBoxIcon.Question,
                    MessageBoxDefaultButton.Button2)==DialogResult.Yes;
            }
            public void ShowPage(Section s)
            {
                if (IsDisposed || busy) return;
                generation++;
                current=s;
                welcomeAt=-1;
                if (s==Section.Welcome) DisplayedWelcome=true;
                else DropWelcome();
                if (!fading) effect.Stop();
                changing=null;
                SuspendLayout();
                details.RemoveAll();
                while(Controls.Count>0) Controls[0].Dispose();
                string[] sections={L.T("Основные"),L.T("Новая вкладка"),L.T("Оформление"),L.T("Быстродействие"),L.T("Приватность"),L.T("Заметки"),
                    L.T("Расширения"),L.T("Импорт данных"),L.T("Обратная связь"),L.T("О BrowseTIN"),L.T("Добро пожаловать!")};
                Text=sections[(int)s]+"   ·   BrowseTIN";
                Tile selectedNav=null;
                if (s!=Section.Welcome)
                {
                    for (int i=0;i<(int)Section.Welcome;i++)
                    {
                        var key=(Section)i;
                        var nav=Btn(this,sections[i],15,78+i*45,196,40,delegate { ShowPage(key); });
                        nav.Rail=true; nav.SymbolIndex=i;
                        nav.Selected=key==s;
                        if (nav.Selected) selectedNav=nav;
                    }
                }
                var close=Btn(this,"×",820,23,35,34,Close);
                close.AccessibleName=L.T("Закрыть");
                close.CenterText=true;
                details.SetToolTip(close,close.AccessibleName);
                if (s==Section.Welcome)
                {
                    var repeat=Btn(this,L.T("Повторить анимацию"),14,474,198,40,PlayWelcome);
                    repeat.CenterText=true;
                    repeat.Enabled=b.Animated;
                    if (Visible) PlayWelcome();
                }
                else Put(this,new Label {Text=sections[(int)s],Font=new Font("Segoe UI Semibold",27*d,GraphicsUnit.Pixel),
                    ForeColor=Color.White,TextAlign=ContentAlignment.MiddleLeft},255,23,558,45);
                page=Put(this,new Panel { AutoScroll=true },256,90,619,s==Section.Welcome?436:495);
                page.SuspendLayout();
                y=0;
                switch (s)
                {
                    case Section.General: case Section.Welcome: General(s==Section.Welcome); break;
                    case Section.Home: Home(); break;
                    case Section.Appearance: Appearance();break;
                    case Section.Speed: Speed(); break;
                    case Section.Privacy: Privacy(); break;
                    case Section.Notes: Notes(); break;
                    case Section.Import: Import(); break;
                    case Section.Feedback: Feedback(); break;
                    case Section.About: About(); break;
                    case Section.Extensions: ExtensionPage(); break;
                }
                page.ResumeLayout(true);
                if (s==Section.Welcome)
                    Btn(this,L.T("Начать работу"),256,540,594,46,delegate { p.Welcomed=true; Close(); },true).CenterText=true;
                ResumeLayout(true);
                if (selectedNav!=null && s!=Section.Notes) ActiveControl=selectedNav;
                else if (s==Section.Welcome)
                {
                    var first=page.Controls.OfType<Tile>().FirstOrDefault(t=>t.Picker);
                    if (first!=null) ActiveControl=first;
                }
                Invalidate();
            }

            void General(bool welcome)
            {
                if (welcome)
                {
                    Caption(L.T("Настройте BrowseTIN под себя. Эти параметры всегда можно изменить."),3,y,Wide-6,40,14,186);
                    y+=54;
                }
                Picker(L.T("Язык интерфейса"),L.Names,Array.IndexOf(L.Codes,p.Locale),delegate(int i) {
                    p.Locale=L.Codes[i];
                    L.Use(p.Locale);
                    BeginInvoke(new Action(delegate { ShowPage(current); }));
                });
                Field(L.T("Как вас называть?"),p.Nick,22,v=>p.Nick=v);
                var engines=Address.Engines.Keys.ToArray();
                Picker(L.T("Поисковая система"),engines,Array.IndexOf(engines,p.Engine),i=>p.Engine=engines[i]);
                if (welcome)
                {
                    Toggle(L.T("Анимации"),b.MotionAllowed,delegate(bool value) {
                        b.SetMotion(value);
                        foreach(Tile button in Controls.OfType<Tile>())
                            if(button.Text==L.T("Повторить анимацию")) button.Enabled=b.Animated;
                        if (b.Animated) PlayWelcome();
                        else { welcomeAt=-1; Invalidate(); }
                    });

                    Toggle(L.T("Показывать приветствие"),p.Greet,v=>p.Greet=v);
                    Row(L.T("Виджеты на главной"),delegate { b.ConfigureWidgets(this,true); });
                    y+=8;
                    Row(L.T("Перенести данные из другого браузера"),delegate {
                        p.Welcomed=true;
                        b.Changed();
                        ShowPage(Section.Import);
                    });
                    return;
                }
                if(!b.privateSession)
                {
                    Toggle(L.T("Восстанавливать вкладки"),p.RestoreSession,b.ToggleRestoreSession);
                    Hint(L.T("До 40 страниц сохраняются в зашифрованных настройках. После запуска открываются только при выборе вкладки."),3);
                }
                int[] zoom=new[]{50,75,90,100,110,125,150,175,200,p.DefaultZoom}.Distinct().OrderBy(v=>v).ToArray();
                Picker(L.T("Масштаб новых страниц"),zoom.Select(v=>v+"%").ToArray(),Array.IndexOf(zoom,p.DefaultZoom),
                    i=>p.DefaultZoom=zoom[i]);
                Toggle(L.T("Медиапанель во вкладках"),!p.HidePlayer,v=>p.HidePlayer=!v);
                Toggle(L.T("Запрашивать тёмную тему сайтов"),p.DarkSites,v=>p.DarkSites=v);
                Toggle(L.T("Анимации"),b.MotionAllowed,b.SetMotion);
                Row(L.T("Оформление"),delegate{ShowPage(Section.Appearance);});
                if (!b.systemMotion) Hint(L.T("Эффекты можно включить только для BrowseTIN."),1);
                y+=17;
                Row(L.T("Повторить настройку первого запуска"),delegate { ShowPage(Section.Welcome); });
            }
            void Home()
            {
                Row(L.T("Виджеты на главной"),delegate { b.ConfigureWidgets(this,true); ShowPage(Section.Home); });
                Row(L.T("Мои раскладки")+"   ·   Ctrl + Alt + G",delegate{ExitTo(b.GridMenu);});
                Hint(L.T("Верхние виджеты настраиваются отдельно от карточек."),1);
                Toggle(L.T("Показывать приветствие"),p.Greet,v=>p.Greet=v);
                Toggle(L.T("Часы и дата"),p.ShowClock,v=>p.ShowClock=v);
                Toggle(L.T("Заметки"),p.ShowNotes,v=>p.ShowNotes=v);
                Toggle(L.T("Таймер фокусировки"),p.ShowFocus,v=>p.ShowFocus=v);
                Caption(L.T("Изменить время"),3,y,286,39,15,219);
                Tile duration=null;
                duration=Btn(page,DurationText(b.Duration),302,y,290,39,delegate {
                    b.EditDuration(this);
                    duration.Text=DurationText(b.Duration);
                    duration.AccessibleName=L.T("Изменить время")+"  "+duration.Text;
                    details.SetToolTip(duration,duration.AccessibleName);
                });
                duration.Picker=true;
                duration.AccessibleName=L.T("Изменить время")+"  "+duration.Text;
                details.SetToolTip(duration,duration.AccessibleName);
                y+=49;
                Toggle(L.T("Быстрые ссылки"),p.ShowLinks,v=>p.ShowLinks=v);
                Toggle(L.T("Показывать логотип"),p.ShowArtwork,delegate(bool v){ p.ShowArtwork=v; b.DropBanner(); b.LayoutPage(); });
                Row(L.T("Выбрать свою картинку…"),delegate { ExitTo(b.ChooseImage); });
                if (p.CustomImage) Row(L.T("Вернуть стандартную картинку"),delegate {
                    p.CustomImage=false;
                    p.ShowArtwork=true;
                    b.DropBanner();
                    Close();
                });
            }
            void Speed()
            {
                Toggle(L.T("Быстрый запуск страниц"),p.PrepareNextPage,v=>p.PrepareNextPage=v);
                Hint(L.T("Готовит следующую вкладку, пока открыт хотя бы один сайт. Требуется дополнительная память."));
                Toggle(L.T("Экономия памяти"),p.SaveMemory,v=>p.SaveMemory=v);
                Toggle(L.T("Экономия памяти активной вкладки (эксперимент)"),p.LowMemoryActive,v=>{
                    p.LowMemoryActive=v;
                    b.UpdateMemoryTargets();
                });
                Hint(L.T("WebView2 может выгружать часть памяти на диск. Видео и прокрутка могут замедлиться; снижение расхода не гарантируется."),3);
                Row(L.T("Освободить JS-память вкладки"),delegate { ExitTo(b.ReclaimPageMemory); });
                Row(L.T("Выгрузить фоновые вкладки"),delegate { ExitTo(delegate { b.UnloadTabs(); }); });
                Hint(L.T("Выгрузка закрывает движок фоновой страницы. При выборе вкладка загружается заново."),2);
                int[] delays={15,60,300};
                Picker(L.T("Сон через"),delays.Select(DelayName).ToArray(),Array.IndexOf(delays,p.SleepSeconds),
                    i=>p.SleepSeconds=delays[i]);
                Hint(L.T("Вкладки с музыкой, загрузками или открывающейся страницей остаются активными."));
                Row(L.T("Усыпить фоновые вкладки"),delegate { p.SaveMemory=true; ExitTo(delegate { b.SleepHidden(true); }); });
                Row(L.T("Расход памяти"),delegate { ExitTo(b.MemoryReport); });
            }
            void Privacy()
            {
                if(b.privateSession)
                    Hint(L.T("Приватное окно не сохраняет историю BrowseTIN и использует отдельный InPrivate профиль. IP и DNS не скрываются."),3);
                else Row(L.T("Приватное окно"),delegate { ExitTo(b.OpenPrivate); });
                Toggle(L.T("Только HTTPS"),p.HttpsOnly,v=>p.HttpsOnly=v);
                Hint(L.T("HTTP-адреса заменяются на HTTPS, а небезопасные переходы блокируются. Localhost разрешён. IP и DNS не скрываются."),3);
                if(!b.privateSession) Toggle(L.T("Записывать историю"),p.KeepHistory,v=>p.KeepHistory=v);
                int[] limits={150,500,5000};
                Picker(L.T("Лимит новых записей истории"),limits.Select(v=>v.ToString()).ToArray(),Array.IndexOf(limits,p.HistorySize),
                    i=>p.HistorySize=limits[i]);
                Toggle(L.T("Строгая защита от отслеживания"),p.StrictTracking,v=>p.StrictTracking=v);
                Hint(L.T("Строгий режим блокирует трекеры, но не скрывает IP или DNS. Может нарушать работу сайтов."),3);
                Toggle(L.T("Запрещать новые запросы доступа к устройствам"),p.BlockSensitivePermissions,v=>p.BlockSensitivePermissions=v);
                Hint(L.T("Запрещает новые запросы камеры, микрофона, геолокации и чтения буфера. Не отзывает ранее выданные разрешения."),3);
                y+=12;
                Caption(L.T("Сеть и IP"),2,y,Wide,33,19,245); y+=42;
                Hint(L.T("По умолчанию используются сетевые настройки Windows. VPN не входит в BrowseTIN."),2);
                Line(L.T("Прокси текущего сеанса"),ProxyLabel(b.sessionProxy));
                Line(L.T("Прокси после перезапуска"),ProxyLabel(p.ProxyEndpoint));
                if (p.ProxyEndpoint!=b.sessionProxy)
                    Hint(L.T("Для применения полностью закройте и снова запустите BrowseTIN."),2);
                Row(L.T("Настроить свой прокси (экспериментально)"),EditProxy);
                Row(L.T("Вернуть системный прокси"),delegate {
                    if (!Confirm(L.T("Вернуть сетевые настройки Windows при следующем запуске?"))) return;
                    p.ProxyEndpoint=""; b.Changed(); b.Flush(); ShowPage(Section.Privacy);
                });
                Hint(L.T("Прокси влияет на HTTP(S), не гарантирует отсутствие утечек DNS и WebRTC. Политики WebView2 могут переопределить флаги. Маршрут не проверен."),4);
                y+=12;
                Caption(L.T("Защищённый DNS"),2,y,Wide,33,19,245); y+=42;
                Hint(L.T("Для шифрования DNS используйте DNS через HTTPS в Windows 11 или доверенный VPN. DNS через HTTPS не скрывает ваш IP. BrowseTIN не меняет DNS самостоятельно."),4);
                Row(L.T("Открыть настройки сети Windows"),delegate {
                    try { System.Diagnostics.Process.Start("ms-settings:network"); }
                    catch (Exception) { Alert(L.T("Откройте в Windows: Параметры → Сеть и Интернет.")); }
                });
                Row(L.T("Очистить историю BrowseTIN"),delegate {
                    if (!Confirm(L.T("Удалить список посещённых страниц BrowseTIN и закрытых вкладок? Файлы сайтов и cookie сохранятся."))) return;
                    p.History.Clear();
                    b.closed.Clear();
                    b.Changed();
                    b.Flush();
                });
                Row(L.T("Очистить cookie и кеш сайтов"),ClearSites);
                y+=9;
                Line(L.T("Шифрование профиля"),"Windows DPAPI");
                Hint(L.T("Заметки, история, закладки и настройки привязаны к вашей учётной записи Windows. Картинка и данные сайтов хранятся отдельно."),3);
            }
            string ProxyLabel(string value)
            {
                string normalized;
                if (!NetworkPrivacy.TryProxy(value,out normalized)) return L.T("Некорректный адрес");
                return normalized.Length==0?L.T("Системные настройки"):normalized;
            }
            void EditProxy()
            {
                string initial=String.IsNullOrEmpty(p.ProxyEndpoint)?"https://":p.ProxyEndpoint;
                string value=Microsoft.VisualBasic.Interaction.InputBox(
                    L.T("Введите адрес доверенного прокси: http://, https:// или socks5://, имя сервера и порт. Без логина и пароля."),
                    L.T("Свой прокси"),initial);
                if (String.IsNullOrWhiteSpace(value)) return;
                string endpoint;
                if (!NetworkPrivacy.TryProxy(value,out endpoint) || endpoint.Length==0)
                {
                    Alert(L.T("Некорректный адрес. Пример формата: https://proxy.example:443"));
                    return;
                }
                if (!Confirm(L.T("Использовать этот прокси после перезапуска? Это экспериментальная настройка; сайты могут не загрузиться. Проверяйте маршрут самостоятельно."))) return;
                p.ProxyEndpoint=endpoint;
                b.Changed(); b.Flush(); ShowPage(Section.Privacy);
            }
            async void ClearSites()
            {
                if (!Confirm(L.T("Очистить cookie и кеш? Потребуется снова войти на сайты."))) return;
                busy=true;
                try
                {
                    var profile=await b.GetProfile();
                    await profile.ClearBrowsingDataAsync(Microsoft.Web.WebView2.Core.CoreWebView2BrowsingDataKinds.Cookies |
                        Microsoft.Web.WebView2.Core.CoreWebView2BrowsingDataKinds.DiskCache);
                    Alert(L.T("Готово"));
                }
                catch (Exception) { Alert(L.T("Операция не удалась.")); }
                finally { busy=false; }
            }
            void About()
            {
                var hero=Put(page,new Panel { BackColor=Color.Black },0,0,Wide,104);
                hero.Paint+=delegate(object sender,PaintEventArgs e) {
                    e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;
                    e.Graphics.ScaleTransform(d,d);
                    Art.Wordmark(e.Graphics,Wide/2,34,36);
                };
                y=121;
                Line(L.T("Версия"),Program.ReleaseName+"   /   Windows x64");
                string runtime=RuntimeVersion();
                Line("Microsoft Edge WebView2",runtime);
                Line(L.T("Быстрый поиск"),"Ctrl + K");
                Line(L.T("Заметки"),"Ctrl + Shift + N");
                Line(L.T("Расширения"),"Ctrl + Shift + X");
                Line(L.T("Настройки"),"Ctrl + ,");
                y+=20;
                Row(L.T("Обратная связь"),delegate { ShowPage(Section.Feedback); });
            }
        }
    }
}
