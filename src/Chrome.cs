using System;
using System.Drawing;
using System.Windows.Forms;

namespace BrowseTIN
{
    internal sealed partial class Browser
    {
        void Tool(Graphics g, string name, int x, int y, string tip, Action action, bool enabled=true)
        {
            if (enabled && Over(x-16,y-16,32,32)) Art.Box(g,x-16,y-16,32,32,16,48,-1);
            float extra=name=="saved" || name=="star" ? PulseSize() : 0;
            Art.Icon(g,name,x,y,20+extra,enabled?220:86);
            if (enabled) Area(x-16,y-16,32,32,tip,action);
        }

        void DrawChrome(Graphics g)
        {
            Art.Box(g,0,0,W,Header,0,12,-1);
            Art.Box(g,0,42,W,Header-42,0,26,-1);
            using (var p=new Pen(Art.Gray(48))) g.DrawLine(p,0,Header-1,W,Header-1);
            Art.Icon(g,privateSession?"private":"brand",26,22,26,-1);
            Area(9,6,35,33,privateSession?L.T("Приватный режим: IP не скрывается"):L.T("BrowseTIN  •  Новая вкладка"),GoHome);
            if(privateSession) using(var pen=new Pen(Art.Accent,2)) g.DrawLine(pen,0,0,W,0);
            var player=Player;
            DrawTabs(g,player==null?0:PlayerWidth);
            if(player!=null)DrawPlayer(g,player);
            Tool(g,"down",W-162,22,L.T("Все вкладки"),TabMenu);
            for (int i=0;i<3;i++)
            {
                int x = W-46*(3-i), middle=x+23;
                if (Over(x,0,46,41)) Art.Box(g,x,0,46,41,0,i==2?70:42,-1);
                using (var pen=new Pen(Art.Gray(228),1.15f))
                {
                    if (i==0) g.DrawLine(pen,middle-5,21,middle+5,21);
                    else if (i==1)
                    {
                        if (Maxed)
                        {
                            g.DrawLines(pen,new [] {new Point(middle-2,17), new Point(middle-2,15),
                                new Point(middle+6,15), new Point(middle+6,23), new Point(middle+4,23)});
                            g.DrawRectangle(pen,middle-5,18,8,8);
                        }
                        else g.DrawRectangle(pen,middle-5,16,10,10);
                    }
                    else Art.Icon(g,"close",middle,21,16,229);
                }
                int which=i;
                Area(x,0,46,41,i==0?L.T("Свернуть"):i==1?L.T("Изменить размер"):L.T("Закрыть"),delegate {
                    if (which==0) WindowState=FormWindowState.Minimized;
                    else if (which==1) Maximize();
                    else Close();
                });
            }
            var w=active.Web;
            Tool(g,"back",24,68,L.T("Назад  (Alt+←)"),Back,w!=null && active.BackAvailable);
            Tool(g,"forward",61,68,L.T("Вперёд  (Alt+→)"),Forward,w!=null && active.ForwardAvailable);
            if (active.Busy) Tool(g,"close",98,68,L.T("Остановить"),StopLoading);
            else Tool(g,"reload",98,68,L.T("Обновить  (Ctrl+R)"),Reload);
            Tool(g,"home",135,68,L.T("Новая вкладка  (Alt+Home)"),GoHome);
            int end=W-139;
            Art.PaintBox(g,164,50,end-164,36,18,Art.Gray(13),address.Focused?Tail:Art.Gray(50));
            using(var divider=new Pen(Art.Gray(61))) g.DrawLine(divider,W-44,59,W-44,77);
            Uri pageUri;
            bool webAddress=Uri.TryCreate(active.Url,UriKind.Absolute,out pageUri) && Address.IsWeb(active.Url);
            bool secure=webAddress && pageUri.Scheme=="https";
            Art.Icon(g,active.Home?"search":secure?"lock":webAddress?"warning":"globe",185,68,18,secure||address.Focused?-1:180);
            Area(164,50,end-164,36,L.T("Адресная строка  (Ctrl+L)"),FocusAddress);
            if(webAddress) Area(170,51,30,34,secure?L.T("HTTPS-адрес; сертификат проверяет WebView2."):L.T("HTTP-адрес: трафик не зашифрован."),FocusAddress);
            Tool(g,prefs.Marked(active.Url)?"saved":"star",end-20,68,active.Home?L.T("Закладки"):L.T("Закладка  (Ctrl+D)"),Favorite);
            Tool(g,"download",W-104,68,L.T("Загрузки  (Ctrl+J)"),Downloads);
            Tool(g,"history",W-65,68,L.T("История  (Ctrl+H)"),delegate { LibraryMenu(true); });
            Tool(g,"menu",W-25,68,L.T("Меню BrowseTIN"),MainMenu);
        }

        void DrawTabs(Graphics g,int reserved)
        {
            int room = W-279-reserved;
            int visible = Math.Max(1, Math.Min(tabs.Count,room/106));
            int width = Math.Min(235,room/visible);
            firstTab = Math.Min(firstTab, tabs.Count-visible);
            int selected = tabs.IndexOf(active);
            if (selected < firstTab) firstTab = selected;
            if (selected >= firstTab+visible) firstTab = selected-visible+1;
            int x=51;
            for (int i=firstTab;i<firstTab+visible;i++,x+=width)
            {
                var t = tabs[i];
                bool current=t==active, hover=Over(x,6,width-3,36);
                if (current || hover)
                {
                    Art.Box(g,x,6,width-3,36,12,current?26:21,-1);
                    if (current) Art.Box(g,x,27,width-3,16,0,26,-1);
                    else Art.Box(g,x+7,39,width-17,1,0,46,-1);
                }
                int tone = current?239:158;
                string glyph = t.Muted?"mute":t.Playing?"sound":t.Home?"home":(t.Sleeping || t.Unloaded)?"moon":"globe";
                Art.Icon(g,glyph,x+20,24,16,current?-1:tone);
                Art.Label(g,t.Title,x+36,8,width-74,31,13,tone,false,current?"Segoe UI Semibold":"Segoe UI");
                Area(x,6,width-3,36,t.Title,delegate {ActivateTab(t);},
                    delegate {TabOptions(t);},delegate {CloseTab(t);},t);
                if (t.Playing || t.Muted)
                    Area(x+8,10,24,28,L.T("Переключить звук"),delegate { ToggleMute(t); });
                bool closeHot=Over(x+width-35,12,24,24);
                if (closeHot) Art.Box(g,x+width-35,12,24,24,6,65,87);
                Art.Icon(g,"close",x+width-23,24,14,closeHot?255:tone);
                Area(x+width-35,12,24,24,L.T("Закрыть вкладку  (Ctrl+W)"),delegate {CloseTab(t);},
                    delegate {TabOptions(t);},delegate {CloseTab(t);});
                if (current) DrawActiveLine(g,x,width,t.Busy);
                else if (t.Busy) Art.Box(g,x+8,40,width-20,1,0,137,-1);
            }
            Art.Box(g,x+6,9,28,28,14,25,-1);
            Tool(g,"add",x+20,23,L.T("Новая вкладка  (Ctrl+T)"),delegate { NewTab(null); });
        }
    }
}
