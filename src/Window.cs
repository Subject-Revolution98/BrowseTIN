using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace BrowseTIN
{
    internal sealed class Input : TextBox
    {
        public string Hint { get; set; }
        public Input(int shade, float size, float scale)
        {
            AutoSize = true;
            BorderStyle = BorderStyle.None;
            ForeColor = Color.White;
            BackColor = Art.Gray(shade);
            Font = new Font("Segoe UI", size*scale, GraphicsUnit.Pixel);
            MaxLength = 8192;
            ShortcutsEnabled = true;
        }
        protected override void WndProc(ref Message m)
        {
            base.WndProc(ref m);
            if ((m.Msg == 15 || m.Msg == 0x318 || m.Msg == 0x317) && TextLength == 0 && !String.IsNullOrEmpty(Hint))
                using (var g = m.Msg == 15 ? CreateGraphics() : Graphics.FromHdc(m.WParam))
                    TextRenderer.DrawText(g, Hint, Font, new Rectangle(1,0,Width-1,Height), Art.Gray(156),
                        TextFormatFlags.NoPadding | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine |
                        TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        }
    }

    internal sealed partial class Browser
    {
        [DllImport("user32.dll")] static extern bool ReleaseCapture();
        [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr hwnd,int msg,IntPtr w,IntPtr l);
        const int Header = 96;
        Input address, search;
        readonly ToolTip tips = new ToolTip { ShowAlways = true, InitialDelay = 450, ReshowDelay=100 };
        readonly ToolTip notice = new ToolTip { ShowAlways = true };
        float scale;
        int cx, searchTop, searchWidth, logoHeight, quickTop, artworkLimit;
        bool addressEdited, settingAddress;
        int WidgetWidth { get { return W<920 ? 160 : 238; } }

        // Preserve intentional typing when an asynchronous navigation updates its URL.
        void SetAddress(string value)
        {
            settingAddress=true;
            try { address.Text=value??""; }
            finally { settingAddress=false; addressEdited=false; }
        }
        void SyncAddress(string value)
        {
            if (!addressEdited) SetAddress(value);
        }
        int W { get { return (int)(ClientSize.Width/scale); } }
        int H { get { return (int)(ClientSize.Height/scale); } }
        int Px(float n) { return (int)Math.Round(n*scale); }
        Rectangle ViewBounds { get { return new Rectangle(0,Px(Header),ClientSize.Width,
            Math.Max(1, ClientSize.Height-Px(Header))); } }
        bool Maxed { get { return WindowState == FormWindowState.Maximized; } }

        sealed class Hit
        {
            public RectangleF Rect;
            public string Tip;
            public Action Click, Other, Middle;
            public Tab Drag;
        }
        readonly List<Hit> headerHits = new List<Hit>(30), bodyHits = new List<Hit>(16);
        List<Hit> hits;
        Hit At(Point pos)
        {
            var list = pos.Y<Px(Header) ? headerHits : bodyHits;
            float x=pos.X/scale, y=pos.Y/scale;
            for (int i=list.Count-1;i>=0;i--) if (list[i].Rect.Contains(x,y)) return list[i];
            return null;
        }
        Point pointer = new Point(-1,-1);
        Hit pressed;
        bool dragging;
        Point mouseOrigin;
        bool Over(float x, float y, float w, float h)
        {
            return new RectangleF(x,y,w,h).Contains(pointer.X/scale, pointer.Y/scale);
        }
        void Area(float x, float y, float w, float h, string tip, Action click,
            Action other = null, Action middle = null, Tab drag = null)
        {
            hits.Add(new Hit {Rect = new RectangleF(x,y,w,h), Tip=tip,
                Click=click, Other=other, Middle=middle, Drag=drag });
        }
        void SetupWindow()
        {
            AutoScaleMode = AutoScaleMode.None;
            using (var g = CreateGraphics()) scale = Math.Max(1, g.DpiX/96);
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.CenterScreen;
            DoubleBuffered = true;
            ResizeRedraw = true;
            BackColor = Art.Gray(4);
            Icon = System.Drawing.Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            var screen = Screen.FromPoint(Cursor.Position).WorkingArea;
            MinimumSize = new Size(Px(680),Px(530));
            Size = new Size(Math.Min(Px(1280),screen.Width), Math.Min(Px(830),screen.Height));
            if (Width >= screen.Width || Height >= screen.Height)
            {
                MaximizedBounds = screen;
                WindowState = FormWindowState.Maximized;
            }
            InitMotion();InitSky();
            address = new Input(13,14,scale) { Hint = L.T("Поиск или адрес сайта"), AccessibleName = L.T("Адресная строка") };
            search = new Input(21,16,scale) { AccessibleName = L.T("Поиск на новой вкладке") };
            address.TextChanged+=delegate {
                if (!settingAddress && address.Focused) addressEdited=true;
            };
            address.Leave+=delegate { if (active!=null && addressEdited) SetAddress(active.Url); };
            foreach (var box in new[] {address,search})
            {
                box.Enter += delegate { InputFocusChanged(box); };
                box.Leave += delegate { InputFocusChanged(box); };
                box.KeyDown += delegate(object sender, KeyEventArgs e) {
                    if (e.KeyCode == Keys.Enter)
                    {
                        e.SuppressKeyPress = true;
                        string q = box.Text;
                        if ((e.Alt || (box==search && prefs.OpenSearchTab && !String.IsNullOrWhiteSpace(q))) && Address.Resolve(q,prefs.Engine,true)!=null) NewTab(null);
                        Submit(q);
                    }
                    else if (e.KeyCode == Keys.Escape)
                    {
                        e.SuppressKeyPress = true;
                        if (box == search) box.Clear();
                        else { SetAddress(active.Url); FocusPage(); }
                    }
                };
                Controls.Add(box);
            }
        }

        void DisposeUI()
        {
            skyTimer.Dispose();motion.Dispose();DropWallpaper();
            DropBanner();
            Art.ReleaseFonts();
            notice.Dispose();
            tips.Dispose();
        }

        void Notice(string msg)
        {
            if (IsHandleCreated && !closing) notice.Show(msg,this, Px(25), ClientSize.Height-Px(78), 2600);
        }

        void LayoutPage()
        {
            if (search == null || active == null || WindowState == FormWindowState.Minimized) return;
            cx = W/2;
            int room = H-Header;
            int available = room - (prefs.ShowLinks ? 322 : 210);
            logoHeight = prefs.ShowArtwork ? Math.Max(80, Math.Min(364, Math.Min(available, (int)(room*0.424)))) : 0;
            // Reserve symmetric space for widgets; keep both built-in and custom
            // artwork away from the clock, greeting, notes and timer.
            int side=0;
            if (prefs.Greet || prefs.ShowClock) side=WidgetWidth+44;
            if (prefs.ShowFocus || prefs.ShowNotes) side=Math.Max(side,182);
            artworkLimit=Math.Max(1,W-2*side-12);
            if (side>0) logoHeight=Math.Min(logoHeight,(int)(artworkLimit/2.14f));
            searchWidth = Math.Min(644,W-78);
            int block = logoHeight + 76 + 58 + (prefs.ShowLinks ? 114 : 0);
            searchTop = Header + (room - block)/2 + logoHeight + 76 - Math.Min(34,Math.Max(0,(room-block)/5));
            int widgetBottom=Header;
            if (prefs.ShowClock || prefs.Greet)
                widgetBottom=Math.Max(widgetBottom,Header+22+(prefs.ShowClock?36:0)+(prefs.Greet?27:0));
            if (prefs.ShowNotes || prefs.ShowFocus)
                widgetBottom=Math.Max(widgetBottom,Header+22+(prefs.ShowNotes?42:0)+(prefs.ShowFocus?34:0));
            // The wordmark follows the photo; even without artwork this band must
            // sit below the widgets. Bound the shortcuts above the bottom toolbar.
            if (widgetBottom>Header)
                searchTop=Math.Max(searchTop,widgetBottom+8+76);
            searchTop=Math.Min(searchTop,H-(prefs.ShowLinks?222:132));
            quickTop = searchTop + (H<620?78:90);
            if(active.Home && Shelf)MeasurePins();
            if(Shelf)
            {
                // Keep the row fully interactive even on a 680 x 530 window.
                int gap=prefs.ShowLinks?(SmallLinks?122:176):80;
                searchTop=PinTop-gap;
                if(CompactHome)searchTop=Header+Math.Max(7,(searchTop-Header)/2);
                logoHeight=prefs.ShowArtwork && !CompactHome?Math.Min(logoHeight,Math.Max(0,searchTop-Header-90)):0;
                if(logoHeight<54)logoHeight=0;
                quickTop=searchTop+(SmallLinks?68:77);
            }
            address.SetBounds(Px(209),Px(68)-address.PreferredHeight/2,
                Math.Max(30,Px(W-209-176)),address.PreferredHeight);
            search.SetBounds(Px(cx-searchWidth/2+70),Px(searchTop+29)-search.PreferredHeight/2,
                Px(searchWidth-136),search.PreferredHeight);
            search.Visible = active.Home;
            LayoutPins(active.Home && Shelf);
            if(Visible && active.Home)ScheduleWidgets();
            search.Hint = String.Format(L.T("Поиск в {0} или адрес сайта"),prefs.Engine);
            search.Invalidate();
            if (active.Controller != null) active.Controller.Bounds = ViewBounds;
        }

        bool wasMinimized;
        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            if (active==null) return;
            DismissFinder(false);
            PlanPlayer();
            if (Minimized!=wasMinimized)
            {
                wasMinimized=Minimized;
                if (Minimized)
                {
                    active.HiddenAt=DateTime.UtcNow;
                    active.RetryAt=DateTime.MinValue;
                    if (active.Controller!=null) active.Controller.IsVisible=false;
                    pinClock.Stop();
                    StopMotion();
                    DiscardReserve();
                    DropBanner();DropWallpaper();
                }
                else if (active.Controller!=null)
                {
                    Wake(active);
                    active.Controller.IsVisible=true;
                }
                if (!Minimized && active.Home) Warm();
                UpdateTimer();
                ScheduleWidgets();
            }
            LayoutPage();
        }

        protected override void OnMove(EventArgs e)
        {
            base.OnMove(e);
            if (active != null && active.Controller != null)
                active.Controller.NotifyParentWindowPositionChanged();
        }

        void Maximize()
        {
            if (Maxed) WindowState = FormWindowState.Normal;
            else
            {
                var monitor = Screen.FromHandle(Handle);
                var bounds = monitor.WorkingArea;
                bounds.Offset(-monitor.Bounds.X, -monitor.Bounds.Y);
                MaximizedBounds = bounds;
                WindowState = FormWindowState.Maximized;
            }
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == 0x84 && !Maxed && scale > 0) // Resize handles
            {
                long lp = m.LParam.ToInt64();
                var p = PointToClient(new Point((short)lp,(short)(lp>>16)));
                int edge = Px(5);
                bool l=p.X<edge, r=p.X>=Width-edge, t=p.Y<edge, b=p.Y>=Height-edge;
                int hit=t ? (l?13:r?14:12) : b ? (l?16:r?17:15) : l?10:r?11:0;
                if (hit != 0) { m.Result=(IntPtr)hit; return; }
            }
            base.WndProc(ref m);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (finder!=null) { DismissFinder(true); pressed=null; return; }
            pressed = At(e.Location);
            dragging=false;
            mouseOrigin=e.Location;
            if (e.Button == MouseButtons.XButton1) Back();
            if (e.Button == MouseButtons.XButton2) Forward();
            if (pressed == null && e.Y < Px(42) && e.Button == MouseButtons.Left)
            {
                if (e.Clicks == 2) Maximize();
                else
                {
                    ReleaseCapture();
                    SendMessage(Handle,0xA1,(IntPtr)2,IntPtr.Zero);
                }
            }
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            var hit = At(e.Location);
            var before = pressed;
            pressed = null;
            if (dragging) { dragging=false; Cursor=Cursors.Default; RefreshHeader(); return; }
            if (hit == null || before == null || before.Rect != hit.Rect) return;
            Action act = e.Button == MouseButtons.Right ? hit.Other :
                e.Button == MouseButtons.Middle ? hit.Middle : hit.Click;
            if (act != null) act();
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            var old = At(pointer);
            pointer = e.Location;
            if (e.Button==MouseButtons.Left && pressed!=null && pressed.Drag!=null &&
                (dragging || Math.Abs(e.X-mouseOrigin.X)>Px(7)))
            {
                dragging=true;
                Cursor=Cursors.SizeWE;
                tips.SetToolTip(this,"");
                foreach (var zone in headerHits)
                {
                    if (zone.Drag==null || zone.Drag==pressed.Drag || !zone.Rect.Contains(pointer.X/scale,22)) continue;
                    MoveTab(pressed.Drag,zone.Drag);
                    break;
                }
                return;
            }
            var next = At(pointer);
            if (next == old) return;
            HoverMotion();
            Cursor = next == null || next.Click == null ? Cursors.Default : Cursors.Hand;
            tips.SetToolTip(this,next == null ? "" : next.Tip);
            if (old != null) Redraw(old);
            if (next != null) Redraw(next);
        }

        void MoveTab(Tab from,Tab to)
        {
            int source=tabs.IndexOf(from), target=tabs.IndexOf(to);
            if (source<0 || target<0 || source==target) return;
            tabs.RemoveAt(source);
            tabs.Insert(target,from);
            SessionChanged();
            if (Animated) { switching=clock.ElapsedMilliseconds; Play(); }
            RefreshHeader();
        }

        void Redraw(Hit h)
        {
            var r = h.Rect;
            Invalidate(new Rectangle(Px(r.X-4),Px(r.Y-4),Px(r.Width+8),Px(r.Height+8)));
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            var old = At(pointer);
            pointer = new Point(-1,-1);
            tips.SetToolTip(this,"");
            HoverMotion();
            if (old != null) Redraw(old);
            Cursor = Cursors.Default;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            if (active == null || W < 400 || H < 240) return;
            var g = e.Graphics;
            g.ScaleTransform(scale,scale);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            var clip=e.ClipRectangle;
            if (clip.Top>=Px(5) && clip.Bottom<=Px(10) &&
                activeLine.Width>0 && clip.Left>=activeLine.Left && clip.Right<=activeLine.Right)
            {
                using (var fill=new SolidBrush(Art.Gray(26)))
                    g.FillRectangle(fill,activeX+10,6,activeWidth-21,4);
                DrawActiveLine(g,activeX,activeWidth,active.Busy);
                return;
            }
            if (clip.Top<Px(Header))
            {
                hits=headerHits;
                hits.Clear();
                DrawChrome(g);
            }
            if (clip.Bottom<=Px(Header)) return;
            hits=bodyHits;
            if(active.Home)PaintWallpaper(g);
            if (active.Home && !CompactHome && logoHeight>0 && clip.Bottom<=Px(searchTop-20) && clip.Top>Px(Header+106) && hits.Count!=0)
            {
                DrawBanner(g);
                return;
            }
            hits.Clear();
            if (active.Home) DrawHome(g,clip);
            else if (active.Controller==null) DrawStatus(g);
        }

        void DrawStatus(Graphics g)
        {
            int cy = (H + Header) / 2;
            Art.Icon(g,"globe",cx,cy-70,38,163);
            Art.Label(g,active.Busy?L.T("Открываем страницу…"):active.Title,20,cy-34,W-40,38,23,240,true,"Segoe UI Semibold");
            Art.Label(g,active.Busy? active.Url : active.Error,20,cy+9,W-40,28,14,170,true);
            if (active.Busy) return;
            Art.Box(g,cx-73,cy+58,146,40,10,Over(cx-73,cy+58,146,40)?210:248,-1);
            Art.Label(g,L.T("Повторить"),cx-73,cy+58,146,40,15,10,true,"Segoe UI Semibold");
            Area(cx-73,cy+58,146,40,L.T("Перезагрузить"),Reload);
        }

    }
}
