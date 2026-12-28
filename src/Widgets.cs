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
        bool running;
        long reveal=-1000;

        void ScheduleWidgets()
        {
            if (closing) return;
            widgetTick.Stop();
            if (!running && (!Visible || Minimized || !active.Home || (!prefs.ShowClock && !prefs.Greet))) return;
            var now=DateTime.Now;
            int delay=60000-(now.Second*1000+now.Millisecond);
            if (running)
            {
                long ms=Math.Max(1,finishAt-clock.ElapsedMilliseconds);
                delay=active.Home && !Minimized && prefs.ShowFocus ?
                    (int)((ms-1)%1000)+6 : (int)Math.Min(3600000,ms);
                if (active.Home && !Minimized && !prefs.ShowFocus) delay=Math.Min(delay,60000);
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
                Notice(L.T("Время вышло. Пора отдохнуть!"));
            }
            if (active.Home && !Minimized) Invalidate(new Rectangle(0,Px(Header),Width,Px(110)));
            ScheduleWidgets();
        }

        int LeftSeconds()
        {
            if (running) return Math.Max(0,(int)Math.Ceiling((finishAt-clock.ElapsedMilliseconds)/1000.0));
            return remaining>0 ? remaining : Duration;
        }

        void ToggleFocus()
        {
            if (running) remaining=LeftSeconds();
            else finishAt=clock.ElapsedMilliseconds+LeftSeconds()*1000L;
            running=!running;
            TickWidgets();
        }

        void ResetFocus()
        {
            running=false;
            remaining=0;
            TickWidgets();
        }

        void DrawWidgets(Graphics g)
        {
            var now=DateTime.Now;
            int w=W<920 ? 160 : 238;
            int y=Header+22;
            if (prefs.ShowClock)
            {
                Art.Label(g,now.ToString("HH:mm"),27,y-2,89,35,29,244,false,"Segoe UI Semibold");
                string date=now.ToString("dd MMM",L.Culture);
                Art.Label(g,date,114,y+6,w-70,27,14,164);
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
                Art.Box(g,x,y,144,34,10,hot?33:16,hot?85:46);
                using(var pen=new Pen(Art.Gray(222),1.3f))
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
                Art.Box(g,x,y,144,34,10,16,play||edit||reset?80:46);
                if (edit) Art.Box(g,x+35,y+3,76,28,7,39,-1);
                using (var p=new Pen(running?Tail:Art.Gray(play?255:206),1.6f))
                {
                    g.DrawEllipse(p,x+11,y+9,16,16);
                    if (running)
                    {
                        g.DrawLine(p,x+17,y+14,x+17,y+20);
                        g.DrawLine(p,x+21,y+14,x+21,y+20);
                    }
                    else g.FillPolygon(Brushes.White,new[]{new Point(x+17,y+13),new Point(x+23,y+17),new Point(x+17,y+21)});
                }
                Art.Label(g,DurationText(seconds),x+35,y,62,34,16,edit?255:231,true,"Consolas");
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
