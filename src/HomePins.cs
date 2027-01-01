using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace BrowseTIN
{
    internal sealed partial class Browser
    {
        string wordsDraft="",taskDraft="";
        bool pinsFolded;
        int pinOffset, pinColumns, pinPage, pinRows=1;
        readonly List<int> pinStarts=new List<int>();
        readonly Dictionary<int,WidgetCard> pinCache=new Dictionary<int,WidgetCard>();
        readonly Dictionary<int,List<Action>> pinUpdates=new Dictionary<int,List<Action>>();
        int PinRoom {get{return H-(pinRows-1)*260;}}
        readonly List<WidgetCard> pinCards=new List<WidgetCard>();
        readonly List<Action> pinRefresh=new List<Action>();
        readonly Timer pinClock=new Timer();
        string pinKey="";
        bool Shelf {get{return !pinsFolded && prefs.HomeWidgets.Count>0;}}
        bool CompactHome {get{return Shelf && PinRoom<650;}}
        bool SmallLinks {get{return prefs.CompactLinks || (Shelf && PinRoom<780);}}
        int PinTop {get{return PinRoom-310;}}

        int SpanAt(int i) {return pinColumns>1 && prefs.WideCards.Contains(prefs.HomeWidgets[i])?2:1;}

        // One packed sequence provides the page boundaries and the drawing order.
        void MeasurePins()
        {
            pinStarts.Clear();
            pinRows=1;
            pinPage=0;
            if(!Shelf || !active.Home)return;
            pinColumns=Math.Max(1,Math.Min(prefs.WidgetColumns==0?4:prefs.WidgetColumns,(W-32)/314));
            int limit=prefs.WidgetRows==0?Math.Min(3,1+Math.Max(0,H-650)/260):
                Math.Min(prefs.WidgetRows,1+Math.Max(0,H-530)/260);
            int used=0,row=1;
            pinStarts.Add(0);
            for(int i=0;i<prefs.HomeWidgets.Count;i++)
            {
                int span=SpanAt(i);
                if(used+span>pinColumns)
                {
                    used=0;
                    if(++row>limit){pinStarts.Add(i);row=1;}
                }
                used+=span;
                pinRows=Math.Max(pinRows,row);
                if(i<=pinOffset)pinPage=pinStarts.Count-1;
            }
            pinOffset=pinStarts[pinPage];
        }

        void LayoutPins(bool measured=false)
        {
            if(closing)return;
            FinishPin(false);
            if(!measured)MeasurePins();
            if(!active.Home || !Shelf)
            {
                foreach(var c in pinCards)c.Visible=false;
                pinClock.Stop();
                return;
            }
            int width=Math.Min(336,(W-32)/pinColumns-14);
            int end=pinPage+1<pinStarts.Count?pinStarts[pinPage+1]:prefs.HomeWidgets.Count;
            string key=prefs.Nick+"|"+prefs.Use24Hour+"|"+scale+"|"+prefs.Locale+"|"+prefs.SurfaceColor+"|"+prefs.AccentColor+"|"+
                String.Join("\n",prefs.Shortcuts.Select(l=>l.Name+" "+l.Url));
            SuspendLayout();
            try
            {
                if(pinKey!=key)
                {
                    foreach(var stale in pinCache.Values){tips.SetToolTip(stale,null);stale.Dispose();}
                    pinCache.Clear();pinUpdates.Clear();pinCards.Clear();pinKey=key;
                }
                var previous=pinCards.ToArray();
                pinCards.Clear();pinRefresh.Clear();
                int row=0;
                for(int pos=pinOffset;pos<end;row++)
                {
                    int units=0,last=pos;
                    while(last<end && units+SpanAt(last)<=pinColumns){units+=SpanAt(last);last++;}
                    int x=cx-((width+14)*units-14)/2;
                    while(pos<last)
                    {
                        int id=Array.IndexOf(WidgetCatalog.Keys,prefs.HomeWidgets[pos]);
                        WidgetCard card;
                        if(!pinCache.TryGetValue(id,out card))
                        {
                            card=new WidgetCard {D=scale,Id=id,BackColor=Art.Gray(20),AccessibleName=L.T(WidgetCatalog.Names[id]),
                                Font=new Font("Segoe UI",14*scale,GraphicsUnit.Pixel),WrapContents=false,FlowDirection=FlowDirection.TopDown,
                                Visible=false};
                            pinUpdates[id]=new List<Action>();
                            AddWidget(card,id,pinUpdates[id],this,action=>Later(action));
                            WirePin(card);
                            pinCache.Add(id,card);Controls.Add(card);
                        }
                        pinCards.Add(card);pinRefresh.AddRange(pinUpdates[id]);
                        int w=(width+14)*SpanAt(pos)-14;
                        card.SuspendLayout();
                        card.TabIndex=pos+10;
                        card.SetBounds(Px(x),Px(PinTop+row*260),Px(w),Px(246));
                        int content=w>400 && id!=4 && id!=14 && id!=6 && id!=3 && id!=5 ? w-54 : 270;
                        card.Padding=new Padding(Px((w-content)/2),Px(60),0,0);
                        foreach(Control child in card.Controls)
                        {
                            if(child is Label || child is Strip || child is Input || child is Tile || child is NumericUpDown)
                                child.Width=Px(content-6);
                            else if(child is DayChart || id==7)child.Width=Px(content-2);
                        }
                        card.ResumeLayout(true);card.Visible=true;
                        pos++;x+=w+14;
                    }
                }
                foreach(var cached in previous)if(!pinCards.Contains(cached))cached.Visible=false;
                if(finder!=null)finder.BringToFront();
            }
            finally {ResumeLayout(true);}
            RefreshPins();
            PlanPins();
        }
        void RefreshPins()
        {
            if(closing || !active.Home || !Shelf || Minimized)return;
            foreach(var update in pinRefresh)update();
        }
        void PlanPins()
        {
            if(closing)return;
            pinClock.Stop();
            if(!active.Home || !Shelf || Minimized || !Visible || pinRefresh.Count==0)return;
            bool seconds=pinCards.Any(c=>c.Id==1 || c.Id==17 || (c.Id==5 && dashboardWatch.IsRunning));
            var now=DateTime.Now;
            if(prefs.QuietWidgets)seconds=dashboardWatch.IsRunning && pinCards.Any(c=>c.Id==5);
            pinClock.Interval=seconds?1000:pinCards.Any(c=>c.Id==16)?(prefs.QuietWidgets?30000:5000):Math.Max(50,60000-now.Second*1000-now.Millisecond);
            pinClock.Start();
        }
        void ChangePins(int delta)
        {
            if(!active.Home || !Shelf || pinStarts.Count<2 || heldPin!=null || finder!=null || popup!=null)return;
            pinOffset=pinStarts[(pinPage+delta+pinStarts.Count)%pinStarts.Count];
            LayoutPage();ScheduleWidgets();Invalidate();
        }
        void FoldPins()
        {
            prefs.Folded=pinsFolded=!pinsFolded;
            Changed();
            LayoutPage();ScheduleWidgets();Invalidate();
        }
        void DrawShelfButtons(Graphics g,int fy)
        {
            int left=cx-134;
            if(Shelf && pinStarts.Count>1)
            {
                int n=pinPage+1,total=pinStarts.Count;
                int start=W<1060?16:left-146;
                Art.Box(g,start,fy-17,122,34,14,17,45);
                Art.Icon(g,"back",start+20,fy,16,Over(start,fy-17,38,34)?-1:204);
                Art.Label(g,n+" / "+total,start+36,fy-16,50,32,13,232,true);
                Art.Icon(g,"forward",start+102,fy,16,Over(start+84,fy-17,38,34)?-1:204);
                Area(start,fy-17,38,34,L.T("Назад"),()=>ChangePins(-1));
                Area(start+84,fy-17,38,34,L.T("Далее"),()=>ChangePins(1));
            }
            bool add=Over(left,fy-18,134,36);
            Art.PaintBox(g,left,fy-17,134,34,13,Art.Blend(Art.Gray(15),Tail,add?.26f:.13f),Color.FromArgb(85,Tail));
            Art.Icon(g,"add",left+20,fy,16,-1);
            Art.Label(g,L.T("На главную"),left+32,fy-16,95,32,13,238,true,"Segoe UI Semibold");
            Area(left,fy-18,134,36,L.T("Виджеты на главной"),delegate{ConfigureWidgets(this,true);},GridMenu);
            int right=left+141;
            Art.Box(g,right,fy-17,124,34,13,Over(right,fy-17,124,34)?36:17,46);
            Art.Icon(g,"grid",right+17,fy,15,212);
            Art.Label(g,L.T("Виджеты"),right+28,fy-16,89,32,13,228,true);
            Area(right,fy-17,124,34,L.T("Виджеты"),OpenWidgets,OpenFinder);
            if(prefs.HomeWidgets.Count==0)return;
            int fold=right+130;
            Art.Box(g,fold,fy-16,32,32,12,Over(fold,fy-16,32,32)?39:19,46);
            var state=g.Save();
            g.TranslateTransform(fold+16,fy);
            if(pinsFolded)g.RotateTransform(180);
            Art.Icon(g,"down",0,0,16,-1);
            g.Restore(state);
            Area(fold,fy-16,32,32,L.T(pinsFolded?"Показать карточки":"Скрыть карточки"),FoldPins);
        }
    }
}
