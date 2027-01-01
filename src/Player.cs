using System;
using System.Drawing;
using System.Linq;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;

namespace BrowseTIN
{
    internal sealed partial class Browser
    {
        // Only inspect a tab that WebView2 reported as audible, or a tab selected
        // by the user. No persistent script, page bridge or listener on blank tabs.
        readonly Timer mediaClock=new Timer {Interval=1000};
        long mediaSequence;
        enum PlayerAction { Read, Pause, Back, Forward, Play, Seek, Volume }
        Tab Player
        {
            get
            {
                if(prefs.HidePlayer)return null;
                Tab best=null;
                foreach(var t in tabs)
                    if(t.Controller!=null && t.MediaOrder>0 && (best==null ||
                        (best.Paused && !t.Paused) || (best.Paused==t.Paused && t.MediaOrder>best.MediaOrder))) best=t;
                return best;
            }
        }
        static void ClearMedia(Tab t)
        {
            ++t.MediaGeneration;
            t.MediaOrder=0;
            t.Paused=t.HasElement=t.MediaPending=false;
            t.MediaPosition=t.MediaDuration=0;
        }
        void PlanPlayer()
        {
            if(closing)return;
            var t=Player;
            if(deck!=null)
            {
                if(!deck.Valid())deck.Menu.Close();
                else deck.Invalidate();
            }
            mediaClock.Enabled=Visible && !Minimized && t!=null && !t.Paused && t.HasElement && t.MediaDuration>0;
        }
        int PlayerWidth { get {return Math.Min(408,W-425);} }
        int PlayerLeft { get {return W-191-PlayerWidth;} }
        void TickPlayer()
        {
            var t=Player;
            if(closing || t==null || Minimized || t.Paused){PlanPlayer();return;}
            if(deck!=null)deck.Invalidate();
            if(clock.ElapsedMilliseconds-t.MediaAt>12000) ProbeMedia(t);
            Invalidate(new Rectangle(Px(PlayerLeft-1),Px(4),Px(PlayerWidth+2),Px(37)));
        }
        async void ProbeMedia(Tab t)
        {
            if(!t.MediaPending)await MediaAction(t,PlayerAction.Read);
        }
        async void ShowPlayer(Tab t)
        {
            if(!await MediaAction(t,PlayerAction.Read) && !closing)
                Notice(L.T("Управление доступно на самой странице."));
        }
        void AudioChanged(Tab t)
        {
            if(closing || !tabs.Contains(t) || t.Controller==null || prefs.HidePlayer)return;
            if(t.Playing)
            {
                t.MediaOrder=++mediaSequence;
                t.Paused=false;
            }
            if(t.MediaOrder>0)ProbeMedia(t);
            RefreshHeader();
        }

        const string MediaScript=@"(()=>{
          const elements=Array.from(document.querySelectorAll('video,audio')).filter(m=>!m.ended && m.readyState>0);
          const m=elements.find(x=>!x.paused && !x.muted && x.volume>0) ||
            elements.find(x=>!x.paused) || elements.find(x=>x.currentTime>0) || elements[0];
          if(!m)return [];
          const action=ACTION;
          if(action===1)m.pause();
          if(action===4)m.play().catch(()=>{});
          if(action===6)m.volume=VALUE/10000;
          if(action===5){
            if(!Number.isFinite(m.duration)||!m.seekable.length)return [-1];
            m.currentTime=m.duration*VALUE/10000;
          }
          if(action===2||action===3){
            if(!Number.isFinite(m.duration)||!m.seekable.length)return [-1];
            m.currentTime=Math.max(0,Math.min(m.duration,m.currentTime+(action===2?-STEP:STEP)));
          }
          return [m.paused?1:0,Number.isFinite(m.currentTime)?m.currentTime:0,
             Number.isFinite(m.duration)?m.duration:0,Math.max(0,m.playbackRate),m.volume];
        })()";

        async Task<bool> MediaAction(Tab t,PlayerAction action,int basis=0)
        {
            if(closing || t==null || t.Controller==null || !tabs.Contains(t) || prefs.HidePlayer)return false;
            int generation=++t.MediaGeneration;
            t.MediaPending=true;
            try
            {
                var web=t.Web;
                if(t.Sleeping && action!=PlayerAction.Read)Wake(t);
                string json=await web.ExecuteScriptAsync(MediaScript.Replace("VALUE",Math.Max(0,Math.Min(10000,basis)).ToString(System.Globalization.CultureInfo.InvariantCulture)).Replace("ACTION",((int)action).ToString()).Replace("STEP",prefs.SeekInterval.ToString(System.Globalization.CultureInfo.InvariantCulture)));
                if(closing || generation!=t.MediaGeneration || !tabs.Contains(t) || t.Controller==null)return false;
                if(json==null || json.Length>256)throw new FormatException();
                var result=new JavaScriptSerializer().Deserialize<double[]>(json);
                if(result==null || result.Length!=5 || result.Any(v=>double.IsInfinity(v)||double.IsNaN(v)||v<0) || result[4]>1)
                {
                    if(action!=PlayerAction.Read) Notice(L.T("Управление доступно на самой странице."));
                    else if(!t.Playing)ClearMedia(t);
                    else t.HasElement=false;
                    return false;
                }
                t.HasElement=true;
                t.Paused=result[0]!=0;
                t.MediaPosition=result[1];
                t.MediaDuration=result[2];
                t.MediaRate=result[3];
                t.ElementVolume=result[4];
                t.MediaAt=clock.ElapsedMilliseconds;
                if(t.MediaOrder==0 || action==PlayerAction.Play)t.MediaOrder=++mediaSequence;
                return true;
            }
            catch(Exception)
            {
                if(!closing && generation==t.MediaGeneration)
                {
                    if(action!=PlayerAction.Read)Notice(L.T("Управление доступно на самой странице."));
                    else if(!t.Playing)ClearMedia(t);
                    else t.HasElement=false;
                }
                return false;
            }
            finally
            {
                if(generation==t.MediaGeneration)t.MediaPending=false;
                if(!closing){PlanPlayer();RefreshHeader();}
            }
        }
        async void ControlPlayer(Tab t,PlayerAction action,int basis=0)
        {
            int epoch=t.InitEpoch;
            ulong navigation=t.Navigation;
            if(!await MediaAction(t,action,basis) || action!=PlayerAction.Play)return;
            // Recheck if a site's autoplay policy refused a resume request.
            await Task.Delay(380);
            if(!closing && t.InitEpoch==epoch && t.Navigation==navigation && t.MediaOrder>0)ProbeMedia(t);
        }
        void ToggleMute(Tab t)
        {
            if(t.Controller==null || !tabs.Contains(t))return;
            try {t.Web.IsMuted=!t.Muted;}catch(Exception){Notice(L.T("Управление доступно на самой странице."));}
        }

        MediaDeck deck;
        void OpenDeck(Tab t)
        {
            if(Player!=t || !t.HasElement)return;
            var menu=MenuBox();
            var panel=deck=new MediaDeck(this,t,menu);
            menu.Items.Add(new ToolStripControlHost(panel) {
                AutoSize=false, Size=panel.Size, Margin=Padding.Empty, Padding=Padding.Empty
            });
            menu.Closed+=delegate{if(deck==panel)deck=null;};
            Option(menu,L.T(t.Paused?"Воспроизвести":"Пауза"),delegate{
                if(panel.Valid())ControlPlayer(t,t.Paused?PlayerAction.Play:PlayerAction.Pause);
            });
            Option(menu,L.T("Переключить звук"),delegate{if(panel.Valid())ToggleMute(t);});
            Option(menu,L.T("Перейти"),delegate{if(panel.Valid())ActivateTab(t);});
            menu.Show(this,new Point(Px(PlayerLeft+PlayerWidth),Px(42)),ToolStripDropDownDirection.BelowLeft);
            if(!t.Sleeping)ProbeMedia(t);
        }

        sealed class MediaDeck : Control
        {
            readonly Browser b;
            readonly Tab t;
            readonly int epoch;
            readonly ulong nav;
            internal readonly ContextMenuStrip Menu;
            int drag;
            double preview;

            internal MediaDeck(Browser host,Tab tab,ContextMenuStrip menu)
            {
                b=host;t=tab;Menu=menu;epoch=t.InitEpoch;nav=t.Navigation;
                DoubleBuffered=true;
                Size=new Size(b.Px(340),b.Px(134));
                AccessibleName=L.T("Медиапанель во вкладках");
            }
            internal bool Valid()
            {
                return !b.closing && b.Player==t && t.HasElement && epoch==t.InitEpoch && nav==t.Navigation;
            }
            static string TimeLabel(double seconds)
            {
                int s=(int)Math.Min(3599999,Math.Max(0,seconds));
                return (s>=3600?s/3600+":":"")+(s/60%60).ToString("00")+":"+(s%60).ToString("00");
            }
            static void Bar(Graphics g,int y,double value,bool enabled)
            {
                float w=(float)Math.Max(0,Math.Min(1,value))*300;
                Art.Box(g,20,y-2,300,4,2,64,-1);
                if(!enabled)return;
                if(w>0)Art.PaintBox(g,20,y-2,w,4,2,Art.Accent,Color.Transparent);
                Art.PaintBox(g,14+w,y-6,12,12,6,Art.Accent,Color.Transparent);
            }
            protected override void OnPaint(PaintEventArgs e)
            {
                var g=e.Graphics;
                g.Clear(Art.Gray(24));
                g.ScaleTransform(b.scale,b.scale);
                g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                Art.Label(g,t.Title,17,4,306,28,15,244,false,"Segoe UI Semibold");
                double dur=t.MediaDuration;
                double pos=t.MediaPosition+(t.Paused?0:(b.clock.ElapsedMilliseconds-t.MediaAt)*.001*t.MediaRate);
                if(drag==1)pos=preview*dur;
                double vol=drag==2?preview:t.ElementVolume;
                string stamp=dur>0?TimeLabel(Math.Min(pos,dur))+"  /  "+TimeLabel(dur):"—  /  —";
                Art.Label(g,stamp,18,33,304,21,13,205,false,"Consolas");
                Bar(g,64,dur>0?pos/dur:0,dur>0);
                Art.Icon(g,t.Muted||vol==0?"mute":"sound",26,91,17,218);
                Art.Label(g,Math.Round(100*vol)+" %",45,80,270,22,13,227);
                Bar(g,114,vol,true);
            }
            int Zone(MouseEventArgs e)
            {
                float y=e.Y/b.scale;
                if(e.X<b.Px(9)||e.X>b.Px(331))return 0;
                return Math.Abs(y-64)<=14 && t.MediaDuration>0?1:Math.Abs(y-114)<=14?2:0;
            }
            void Preview(MouseEventArgs e)
            {
                preview=Math.Max(0,Math.Min(1,(e.X/b.scale-20)/300));
                Invalidate();
            }
            protected override void OnMouseDown(MouseEventArgs e)
            {
                base.OnMouseDown(e);
                if(e.Button!=MouseButtons.Left || !Valid())return;
                drag=Zone(e);
                if(drag!=0){Capture=true;Preview(e);}
            }
            protected override void OnMouseMove(MouseEventArgs e)
            {
                base.OnMouseMove(e);
                Cursor=drag!=0 || Zone(e)!=0?Cursors.Hand:Cursors.Default;
                if(drag!=0)Preview(e);
            }
            protected override void OnMouseCaptureChanged(EventArgs e)
            {
                base.OnMouseCaptureChanged(e);
                if(!Capture){drag=0;Invalidate();}
            }
            protected override void OnMouseUp(MouseEventArgs e)
            {
                base.OnMouseUp(e);
                if(e.Button!=MouseButtons.Left || drag==0)return;
                int zone=drag;
                drag=0;Capture=false;
                Preview(e);
                if(Valid())b.ControlPlayer(t,zone==1?PlayerAction.Seek:PlayerAction.Volume,(int)Math.Round(preview*10000));
            }
        }

        void DrawPlayer(Graphics g,Tab t)
        {
            int x=PlayerLeft,w=PlayerWidth,end=x+w;
            bool seek=t.HasElement && t.MediaDuration>0 && w>=320;
            int play=end-(seek?111:79);
            int body=play-x-(seek?40:17);
            Art.PaintBox(g,x,5,w,33,16,Art.Blend(Art.Gray(10),Tail,t.Paused?.045f:.12f),Color.FromArgb(86,Tail));
            for(int i=0;i<5;i++)
            {
                float size=t.Paused?3:6+(i*7%13);
                Art.PaintBox(g,x+12+i*3.6f,21-size/2,2.2f,size,1,Tail,Color.Transparent);
            }
            string title=t.Title;
            if(title.EndsWith(" - YouTube",StringComparison.Ordinal))title=title.Substring(0,title.Length-10);
            Art.Label(g,title,x+37,5,body-40,31,13,239,false,"Segoe UI Semibold");
            int inset=t.HasElement?35:0;
            Area(x+inset,5,body-inset,33,t.Title,delegate{ActivateTab(t);},TabMenu);
            if(t.HasElement)
            {
                if(Over(x,5,35,33))
                {
                    Art.Box(g,x+5,8,28,27,13,50,-1);
                    Art.Icon(g,"down",x+19,21,16,-1);
                }
                Area(x,5,35,33,L.T("Медиапанель во вкладках"),()=>OpenDeck(t),TabMenu);
            }
            if(t.HasElement && t.MediaDuration>0)
            {
                double position=t.MediaPosition+(t.Paused?0:(clock.ElapsedMilliseconds-t.MediaAt)*.001*t.MediaRate);
                float fraction=(float)Math.Min(1,Math.Max(0,position/t.MediaDuration));
                Art.Box(g,x+37,32,body-45,2,1,66,-1);
                if(fraction>0)Art.PaintBox(g,x+37,32,(body-45)*fraction,2,1,Tail,Color.Transparent);
            }
            if(seek)
            {
                foreach(int dir in new[]{-1,1})
                {
                    int mid=play+dir*32;
                    if(Over(mid-15,6,30,31))Art.Box(g,mid-14,8,28,27,12,48,-1);
                    Art.Label(g,(dir<0?"−":"+")+prefs.SeekInterval,mid-15,5,30,32,11,222,true,"Segoe UI Semibold");
                    Area(mid-15,6,30,31,(dir<0?"−":"+")+prefs.SeekInterval+" s",()=>ControlPlayer(t,dir<0?PlayerAction.Back:PlayerAction.Forward));
                }
            }
            Art.PaintBox(g,play-12,9,24,24,12,Over(play-15,6,30,31)?Color.White:Tail,Color.Transparent);
            using(var b=new SolidBrush(Art.Gray(10)))
            {
                if(t.Paused)g.FillPolygon(b,new[]{new Point(play-3,16),new Point(play+5,21),new Point(play-3,26)});
                else {g.FillRectangle(b,play-4,16,3,10);g.FillRectangle(b,play+1,16,3,10);}
            }
            var command=t.Paused?PlayerAction.Play:PlayerAction.Pause;
            Area(play-15,6,30,31,L.T(t.Paused?"Воспроизвести":"Пауза"),()=>ControlPlayer(t,command));
            Art.Icon(g,t.Muted?"mute":"sound",end-47,21,17,t.Muted?-1:219);
            Area(end-61,6,29,31,L.T("Переключить звук"),()=>ToggleMute(t));
            Art.Icon(g,"close",end-18,21,14,Over(end-32,6,30,31)?255:160);
            Area(end-32,6,30,31,L.T("Скрыть плеер"),delegate{ClearMedia(t);PlanPlayer();RefreshHeader();});
        }
    }
}
