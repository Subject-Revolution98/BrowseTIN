using System;
using System.Drawing;
using System.Globalization;
using System.Windows.Forms;

namespace BrowseTIN
{
    internal sealed partial class Browser
    {
        readonly Timer widgetTick=new Timer();
        long finishAt;
        int remaining;
        bool running, timerCompleted;
        long reveal=-1000;

        void ScheduleWidgets()
        {
            if (closing) return;
            widgetTick.Stop();
            bool homeVisible=Visible && !Minimized && active.Home;
            bool showTime=homeVisible && !CompactHome && (prefs.ShowClock || prefs.Greet);
            if (!running && !showTime) return;
            var now=DateTime.Now;
            int delay=showTime ? 60000-(now.Second*1000+now.Millisecond) : 3600000;
            if(showTime && prefs.ShowClock && prefs.ShowSeconds && !prefs.QuietWidgets)delay=1000-now.Millisecond;
            if (running)
            {
                long ms=Math.Max(1,finishAt-clock.ElapsedMilliseconds);
                delay=(int)Math.Min(delay,ms);
                if (homeVisible && ((!CompactHome && prefs.ShowFocus) || (Shelf && pinCards.Exists(c=>c.Id==3))))
                    delay=Math.Min(delay,(int)((ms-1)%1000)+6);
            }
            widgetTick.Interval=Math.Max(40,delay);
            widgetTick.Start();
        }

        void TickWidgets()
        {
            if (running && finishAt<=clock.ElapsedMilliseconds)
            {
                running=false;
                remaining=0;
                timerCompleted=true;
                Notice(L.T("Время вышло. Пора отдохнуть!"));
            }
            if (active.Home && !Minimized) Invalidate(new Rectangle(0,Px(Header),Width,Px(110)));
            RefreshPins();
            ScheduleWidgets();
        }

        int LeftSeconds()
        {
            if (running) return Math.Max(0,(int)Math.Ceiling((finishAt-clock.ElapsedMilliseconds)/1000.0));
            return timerCompleted ? 0 : remaining>0 ? remaining : Duration;
        }

        void ToggleFocus()
        {
            if (running)
            {
                // A click arriving at the deadline must not silently pause an
                // already-finished timer or suppress the completion notice.
                if (finishAt<=clock.ElapsedMilliseconds) { TickWidgets(); return; }
                remaining=LeftSeconds();
                running=false;
            }
            else
            {
                int seconds=timerCompleted ? Duration : LeftSeconds();
                timerCompleted=false;
                finishAt=clock.ElapsedMilliseconds+seconds*1000L;
                running=true;
            }
            TickWidgets();
        }

        void ResetFocus()
        {
            running=false;
            remaining=0;
            timerCompleted=false;
            TickWidgets();
        }

        void DrawWidgets(Graphics g)
        {
            var now=DateTime.Now;
            int w=WidgetWidth;
            int y=Header+22;
            if (prefs.ShowClock || prefs.Greet)
            {
                int h=(prefs.ShowClock?36:0)+(prefs.Greet?27:0);
                Art.PaintBox(g,16,y-6,w+22,h+12,16,Art.Gray(15),Art.Gray(36));
                Art.PaintBox(g,17,y+9,3,h-18,1.5f,Tail,Color.Transparent);
            }
            if (prefs.ShowClock)
            {
                bool seconds=prefs.ShowSeconds && !prefs.QuietWidgets;
                string stamp=now.ToString((prefs.Use24Hour?"HH:mm":"h:mm")+(seconds?":ss":"")+(prefs.Use24Hour?"":" tt"),CultureInfo.InvariantCulture);
                Art.Label(g,stamp,27,y-2,89,35,stamp.Length>8?14:stamp.Length>5?19:29,244,false,"Segoe UI Semibold");
                string date=now.ToString("dd MMMM",L.Culture);
                // Reserve the whole remaining left column, fit long month names.
                float dateWidth=w-78, dateSize=W<920?12:14;
                using(var font=new Font("Segoe UI",dateSize,GraphicsUnit.Pixel))
                {
                    float measured=g.MeasureString(date,font).Width;
                    if (measured>dateWidth) dateSize=Math.Max(8,(int)(dateSize*dateWidth/measured));
                }
                Art.Label(g,date,114,y+6,dateWidth,27,dateSize,164);
                Area(114,y+6,dateWidth,27,date,null);
            }
            if (prefs.Greet)
            {
                string greet=now.Hour<5?L.T("Доброй ночи"):now.Hour<12?L.T("Доброе утро"):now.Hour<18?L.T("Добрый день"):L.T("Добрый вечер");
                if (!String.IsNullOrWhiteSpace(prefs.Nick)) greet+=", "+prefs.Nick.Trim();
                float phase=GreetingPhase();
                float amount=Ease(phase);
                int gy=y+(prefs.ShowClock?36:0);
                var saved=g.Save();
                float width=(w+6)*Math.Min(1,phase*1.45f);
                g.SetClip(new RectangleF(28,gy,width+1,27),System.Drawing.Drawing2D.CombineMode.Intersect);
                Art.Label(g,greet,29,gy+(1-amount)*9,w+6,25,15,85+(int)(107*amount));
                g.Restore(saved);
                if (phase<1) using(var pen=new Pen(Color.FromArgb((int)(205*Math.Sin(Math.PI*phase)),Tail),1.4f))
                    g.DrawLine(pen,29,gy+26,29+Math.Min(156,w)*amount,gy+26);
                if (Animated) Area(28,gy,w+6,25,L.T("Повторить анимацию"),StartGreeting);
            }
            int x=W-170;
            if (prefs.ShowNotes)
            {
                bool hot=Over(x,y,144,34);
                Art.PaintBox(g,x,y,144,34,12,Art.Gray(hot?33:16),hot?Tail:Art.Gray(46));
                using(var pen=new Pen(Tail,1.3f))
                {
                    g.DrawRectangle(pen,x+14,y+10,12,14);
                    g.DrawLine(pen,x+17,y+14,x+23,y+14);
                    g.DrawLine(pen,x+17,y+18,x+21,y+18);
                }
                Art.Label(g,L.T("Заметки"),x+36,y,80,34,14,235);
                Art.Label(g,prefs.Notes.Count.ToString(),x+112,y,28,34,13,159,true);
                Area(x,y,144,34,L.T("Заметки"),OpenNotes);
                y+=42;
            }
            if (prefs.ShowFocus)
            {
                int seconds=LeftSeconds();
                bool play=Over(x,y,34,34), edit=Over(x+34,y,78,34), reset=Over(x+112,y,32,34);
                Art.PaintBox(g,x,y,144,34,12,Art.Gray(16),play||edit||reset||running?Tail:Art.Gray(46));
                if (edit) Art.Box(g,x+35,y+3,76,28,7,39,-1);
                using (var p=new Pen(running?Tail:Art.Gray(play?255:206),1.6f))
                {
                    g.DrawEllipse(p,x+11,y+9,16,16);
                    if (running)
                    {
                        g.DrawLine(p,x+17,y+14,x+17,y+20);
                        g.DrawLine(p,x+21,y+14,x+21,y+20);
                    }
                    else using(var ink=new SolidBrush(Tail)) g.FillPolygon(ink,new[]{new Point(x+17,y+13),new Point(x+23,y+17),new Point(x+17,y+21)});
                }
                Art.Label(g,DurationText(seconds),x+35,y,66,34,seconds>=6000?14:16,
                    timerCompleted?255:edit?255:231,true,"Consolas");
                if (timerCompleted) Art.Box(g,x+35,y+28,64,2,1,205,-1);
                Art.Icon(g,"down",x+103,y+17,11,edit?255:160);
                using (var pen=new Pen(Art.Gray(reset?255:165),1.45f))
                {
                    g.DrawArc(pen,x+121,y+10,13,13,-87,298);
                    g.DrawLines(pen,new[]{new Point(x+120,y+10),new Point(x+120,y+15),new Point(x+125,y+15)});
                }
                Area(x,y,34,34,running?L.T("Пауза"):L.T("Запустить таймер"),ToggleFocus,delegate { EditDuration(this); });
                Area(x+34,y,78,34,L.T("Изменить время"),delegate { EditDuration(this); },delegate { EditDuration(this); });
                Area(x+112,y,32,34,L.T("Сбросить таймер"),ResetFocus,delegate { EditDuration(this); });
            }
        }
    }
}
