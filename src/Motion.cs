using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using System.Diagnostics;

namespace BrowseTIN
{
    internal sealed partial class Browser
    {
        // All effects have a bounded lifetime. No drawing or polling loop when settled.
        readonly Timer motion=new Timer { Interval=16 };
        readonly Stopwatch clock=Stopwatch.StartNew();
        readonly float[] lift=new float[6];
        Rectangle activeLine;
        int activeX,activeWidth;
        long greetingAt=-5000;
        long ignition=-1500, pulse=-1000, switching=-1000, loadStart=-5000, lastFrame;
        bool systemMotion=true;
        int hoverSlot=-1;
        bool MotionAllowed { get { return prefs.Animate && (systemMotion || prefs.AllowMotionOverride); } }
        bool Animated { get { return MotionAllowed && !Minimized; } }
        void SetMotion(bool on)
        {
            prefs.Animate=on;
            prefs.AllowMotionOverride=on && !systemMotion;
            if (!on) StopMotion();
        }
        static Color Tail { get { return Art.Accent; } }

        [DllImport("user32.dll",EntryPoint="SystemParametersInfoW")]
        static extern bool QuerySystem(uint action,uint parameter,out int value,uint flags);

        void InitMotion()
        {
            int enabled;
            if (QuerySystem(0x1042,0,out enabled,0)) systemMotion=enabled!=0;
            motion.Tick+=delegate { AnimateFrame(); };
        }

        void RefreshHeader()
        {
            if (!Minimized) Invalidate(new Rectangle(0,0,Width,Px(Header)));
        }
        void RefreshFooter()
        {
            if (active.Home && !Minimized) Invalidate(new Rectangle(0,Height-Px(58),Width,Px(58)));
        }
        void InputFocusChanged(Input box)
        {
            if (box==address) RefreshHeader();
            else Invalidate(new Rectangle(Px(cx-searchWidth/2-5),Px(searchTop-5),Px(searchWidth+10),Px(68)));
        }
        void Play()
        {
            if (!Animated || !Visible || motion.Enabled) return;
            lastFrame=clock.ElapsedMilliseconds;
            motion.Start();
        }
        void StopMotion()
        {
            motion.Stop();launchAt=-1;
            greetingAt=reveal=ignition=pulse=switching=loadStart=-5000;
            Array.Clear(lift,0,lift.Length);
            hoverSlot=-1;
        }
        void StartGreeting()
        {
            if (!Animated || !active.Home || !prefs.Greet) return;
            greetingAt=clock.ElapsedMilliseconds;
            Play();
        }
        float GreetingPhase()
        {
            return Animated && greetingAt>=0?Math.Min(1,(clock.ElapsedMilliseconds-greetingAt)/1350f):1;
        }
        void Ignite()
        {
            if (logoHeight==0 || !Animated || !active.Home || !prefs.ShowArtwork || prefs.CustomImage) return;
            ignition=clock.ElapsedMilliseconds;
            Play();
        }
        void StartLoading()
        {
            loadStart=clock.ElapsedMilliseconds;
            Play();
        }
        void StarPulse()
        {
            pulse=clock.ElapsedMilliseconds;
            Play();
        }
        void TabTransition(Tab tab)
        {
            switching=clock.ElapsedMilliseconds;
            if (tab.Home) { reveal=switching; StartGreeting(); Ignite(); HoverMotion(); }
            else { greetingAt=ignition=-5000; hoverSlot=-1; Array.Clear(lift,0,lift.Length); }
            Play();
        }

        static float Ease(float t)
        {
            float clamped=Math.Max(0,Math.Min(t,1));
            return 1-(1-clamped)*(1-clamped)*(1-clamped);
        }
        float PulseSize()
        {
            long elapsed=clock.ElapsedMilliseconds-pulse;
            return Animated && elapsed<270 ? 5f*(float)Math.Sin(Math.PI*elapsed/270) : 0;
        }
        int CountShortcuts { get { return Math.Min(6,prefs.Shortcuts.Count+1); } }
        int SlotStep { get { return Math.Min(99,(W-64)/CountShortcuts); } }
        int SlotX(int i) { return cx-(CountShortcuts-1)*SlotStep/2+i*SlotStep; }

        void HoverMotion()
        {
            if (!Animated || !active.Home || !prefs.ShowLinks) return;
            int target=-1;
            for(int i=0;i<CountShortcuts;i++)
                if (Over(SlotX(i)-SlotStep/2+2,quickTop-7,SlotStep-4,SmallLinks?49:90)) target=i;
            if (target==hoverSlot) return;
            hoverSlot=target;
            Play();
        }

        void AnimateFrame()
        {
            if (!Animated || closing || !Visible) { StopMotion(); return; }
            long now=clock.ElapsedMilliseconds;
            float dt=Math.Min(1f,Math.Max(1,now-lastFrame)/155f);
            lastFrame=now;
            bool keep=false;
            if(launchAt>=0)
            {
                if(!active.Home || now-launchAt>=LaunchDuration)launchAt=-1;
                else keep=true;
                if(active.Home)Invalidate(new Rectangle(Px(cx-Math.Max(360,bannerWidth/2+8)),Px(Header),Px(Math.Max(720,bannerWidth+16)),Px(Math.Max(12,searchTop-Header))));
            }
            if (switching>=0 || pulse>=0 || loadStart>=0)
            {
                if (pulse>=0 || activeLine.Width==0) RefreshHeader();
                else Invalidate(activeLine);
                if (now-switching>=210) switching=-5000;
                if (now-pulse>=270) pulse=-5000;
                if (!active.Busy || now-loadStart>=2450) loadStart=-5000;
                keep=keep || switching>=0 || pulse>=0 || loadStart>=0;
            }
            if (active.Home && greetingAt>=0)
            {
                Invalidate(new Rectangle(Px(22),Px(Header+16),Px(261),Px(79)));
                if (!prefs.Greet || now-greetingAt>=1350) greetingAt=-5000;
                else keep=true;
            }
            if (active.Home && ignition>=0)
            {
                Invalidate(LampArea());
                if (now-ignition>=850) ignition=-5000;
                else keep=true;
            }
            if (active.Home && prefs.ShowLinks)
            {
                if (reveal>=0)
                {
                    Invalidate(new Rectangle(Px(cx-316),Px(quickTop-8),Px(632),Px(104)));
                    if (now-reveal>=390) reveal=-1000;
                    else keep=true;
                }
                for(int i=0;i<CountShortcuts;i++)
                {
                    float target=hoverSlot==i?1f:0f;
                    if (lift[i]==target) continue;
                    lift[i]=target>0 ? Math.Min(1,lift[i]+dt) : Math.Max(0,lift[i]-dt);
                    if (lift[i]!=target) keep=true;
                    Invalidate(new Rectangle(Px(SlotX(i)-SlotStep/2),Px(quickTop-10),Px(SlotStep),Px(96)));
                }
            }
            if (!keep) motion.Stop();
        }

        void DrawActiveLine(Graphics g,int x,int width,bool busy)
        {
            activeX=x;
            activeWidth=width;
            activeLine=Rectangle.FromLTRB(Px(x+10),Px(6),Px(x+width-11),Px(10));
            long now=clock.ElapsedMilliseconds;
            float t=Animated ? Ease((now-switching)/210f):1;
            float len=Math.Min(48,width-24)*t;
            if (busy) len=Animated?(width-24)*(0.16f+0.74f*Ease((now-loadStart)/2450f)):width-24;
            using (var pen=new Pen(Tail,1.5f))
                g.DrawLine(pen,x+13,7,x+13+len,7);
        }
    }
}
