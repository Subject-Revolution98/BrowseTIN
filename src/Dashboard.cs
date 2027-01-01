using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;
using System.Diagnostics;
using System.Text.RegularExpressions;

namespace BrowseTIN
{
    internal static class WidgetCatalog
    {
        internal static readonly string[] Keys={"greeting","clock","notes","focus","calendar","stopwatch","calculator","todo","countdown","converter","random","session","bookmarks","history","shortcuts","downloads","memory","timezone","progress","words"};
        internal static readonly string[] Names={"Приветствие","Часы и дата","Заметки","Таймер фокусировки","Календарь","Секундомер","Калькулятор","Список дел","Обратный отсчёт","Конвертер единиц","Случайное число","Вкладки","Закладки","История","Быстрые ссылки","Загрузки","Память","Часовые пояса","Прогресс дня","Счётчик слов"};
        internal static bool IsExtra(string key) { return Array.IndexOf(Keys,key)>=4; }
        internal static double ConvertValue(double value,int mode)
        {
            switch(mode) {
                case 0:return value*1.609344;
                case 1:return value/1.609344;
                case 2:return value*9/5+32;
                case 3:return (value-32)*5/9;
                case 4:return value*2.2046226218;
                case 5:return value/2.2046226218;
                default:throw new ArgumentOutOfRangeException("mode");
            }
        }
        internal static int WordCount(string value)
        { return Regex.Matches(value??"",@"\S+").Count; }
    }

    internal sealed partial class Browser
    {
        readonly Stopwatch dashboardWatch=new Stopwatch();
        readonly Random widgetRandom=new Random();

        bool WidgetEnabled(int i)
        {
            switch(i) {
                case 0:return prefs.Greet;
                case 1:return prefs.ShowClock;
                case 2:return prefs.ShowNotes;
                case 3:return prefs.ShowFocus;
                default:return prefs.DashboardWidgets.Contains(WidgetCatalog.Keys[i]);
            }
        }
        void WidgetEnabled(int i,bool enabled)
        {
            switch(i) {
                case 0:prefs.Greet=enabled;break;
                case 1:prefs.ShowClock=enabled;break;
                case 2:prefs.ShowNotes=enabled;break;
                case 3:prefs.ShowFocus=enabled;break;
                default:
                    string key=WidgetCatalog.Keys[i];
                    if (enabled && !prefs.DashboardWidgets.Contains(key)) prefs.DashboardWidgets.Add(key);
                    else if(!enabled) prefs.DashboardWidgets.Remove(key);
                    break;
            }
        }
        int EnabledWidgetCount() { return Enumerable.Range(0,20).Count(WidgetEnabled); }
        Label WidgetLabel(string text)
        {
            return new Label {AutoSize=true,MaximumSize=new Size(Px(284),0),Text=text,
                ForeColor=Art.Gray(220),Margin=new Padding(3,5,3,6)};
        }
        TextBox WidgetInput(string text,bool multiline=false)
        {
            return new TextBox {Text=text,Multiline=multiline,ScrollBars=ScrollBars.None,
                MaxLength=multiline?16000:180,BackColor=Art.Gray(31),ForeColor=Color.White,
                Margin=new Padding(Px(3)),BorderStyle=BorderStyle.FixedSingle,Width=Px(264),Height=Px(multiline?112:26)};
        }
        bool Number(string value,out double n)
        {
            return (Double.TryParse(value,NumberStyles.Float,L.Culture,out n) ||
                Double.TryParse(value,NumberStyles.Float,CultureInfo.InvariantCulture,out n)) &&
                !Double.IsNaN(n) && !Double.IsInfinity(n);
        }

        void OpenWidgets()
        {
            Action after=null;
            using(var f=WidgetForm(L.T("Виджеты"),1040,736,this))
            using(var tick=new Timer {Interval=1000})
            {
                var pane=new FlowLayoutPanel {Dock=DockStyle.Fill,AutoScroll=true,Padding=new Padding(Px(12),0,Px(12),Px(16))};
                var top=new Panel {Dock=DockStyle.Top,Height=Px(76),Padding=new Padding(Px(18))};
                var title=new Label {Text=L.T("Виджеты"),Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleLeft,
                    Font=new Font("Segoe UI Semibold",23*scale,GraphicsUnit.Pixel)};
                var updates=new List<Action>();
                Action rebuild=delegate {RebuildWidgetCards(pane,updates,f,a=>{after=a;f.Close();});};
                var edit=WidgetButton(L.T("Выбрать виджеты"),delegate {
                    tick.Stop();
                    if(ConfigureWidgets(f)) rebuild();
                    tick.Start();
                },true,208);
                var homeButton=WidgetButton(L.T("На главную"),delegate {
                    tick.Stop();
                    if(ConfigureWidgets(f,true)) rebuild();
                    tick.Start();
                },false,136);
                homeButton.Dock=DockStyle.Right;
                edit.Dock=DockStyle.Right;
                var close=WidgetButton(L.T("Закрыть"),delegate{f.Close();},false,112);
                close.Dock=DockStyle.Right;
                top.Controls.Add(title);top.Controls.Add(homeButton);top.Controls.Add(edit);top.Controls.Add(close);
                f.Controls.Add(pane);f.Controls.Add(top);
                pane.SizeChanged+=delegate {FitCards(pane);};
                rebuild();
                tick.Tick+=delegate {foreach(Action refresh in updates) refresh();};
                tick.Start(); f.ShowDialog(this); tick.Stop();
            }
            RefreshPins();
            Flush();
            if(after!=null) Later(after);
        }

        void FitCards(FlowLayoutPanel pane)
        {
            int room=pane.Width-pane.Padding.Horizontal-SystemInformation.VerticalScrollBarWidth-Px(2);
            int cols=Math.Min(5,Math.Max(1,room/Px(314)));
            pane.SuspendLayout();
            foreach(var card in pane.Controls.OfType<WidgetCard>())
            {
                card.Width=Math.Max(Px(300),room/cols-card.Margin.Horizontal);
                int pad=(card.Width-Px(270))/2;
                card.Padding=new Padding(pad,Px(60),Px(5),0);
            }
            pane.ResumeLayout(true);
        }

        void RebuildWidgetCards(FlowLayoutPanel pane,List<Action> updates,Form owner,Action<Action> go)
        {
            pane.SuspendLayout(); updates.Clear();
            pane.AutoScrollPosition=Point.Empty;
            while(pane.Controls.Count>0) pane.Controls[0].Dispose();
            for(int i=0;i<20;i++) if(WidgetEnabled(i))
            {
                var card=new WidgetCard {Id=i,D=scale,Width=Px(310),Height=Px(246),FlowDirection=FlowDirection.TopDown,
                    WrapContents=false,Margin=new Padding(Px(6)),BackColor=Art.Gray(20),AccessibleName=L.T(WidgetCatalog.Names[i])};
                card.LibraryOwner=this;
                card.MouseMove+=delegate(object s,MouseEventArgs e){card.Cursor=e.X>card.Width-Px(44)&&e.Y<Px(52)?Cursors.Hand:Cursors.Default;};
                card.MouseClick+=delegate(object s,MouseEventArgs e){
                    if(e.X>card.Width-Px(44) && e.Y<Px(52) && e.Button==MouseButtons.Left)
                    {TogglePin(card.Id);card.Invalidate();}
                };
                AddWidget(card,i,updates,owner,go);
                pane.Controls.Add(card);
            }
            if(pane.Controls.Count==0) pane.Controls.Add(WidgetLabel(L.T("Выбрать виджеты")));
            FitCards(pane);
            pane.ResumeLayout(true);
            foreach(Action refresh in updates) refresh();
        }

        Label Metric(FlowLayoutPanel card,string text,int size)
        {
            var label=new Label {Text=text,AutoEllipsis=true,UseMnemonic=false,TextAlign=ContentAlignment.MiddleLeft,
                Size=new Size(Px(264),Px(size+16)),Margin=new Padding(Px(3),0,Px(3),Px(4)),
                Font=new Font("Segoe UI Semibold",size*scale,GraphicsUnit.Pixel),ForeColor=Color.White};
            card.Controls.Add(label);
            return label;
        }
        Tile SelectUnit(string[] items,Action<int> changed,int width=264)
        {
            var box=new Tile {Text=items[0],AccessibleName=items[0],Dpi=scale,Picker=true,
                Width=Px(width),Height=Px(34),Margin=new Padding(Px(3))};
            box.Click+=delegate {
                var menu=new ContextMenuStrip {BackColor=Art.Gray(24),ForeColor=Color.White,ShowImageMargin=false,
                    Renderer=new ToolStripProfessionalRenderer(new Palette()),Font=box.Font};
                for(int i=0;i<items.Length;i++)
                {
                    int index=i;
                    var option=new ToolStripMenuItem(items[i]) {Padding=new Padding(Px(10),Px(6),Px(10),Px(6)),
                        ForeColor=items[i]==box.Text?Tail:Color.White};
                    option.Click+=delegate {box.Text=box.AccessibleName=items[index];changed(index);};
                    menu.Items.Add(option);
                }
                menu.Closed+=delegate {Later(menu.Dispose);};
                menu.Show(box,new Point(0,box.Height));
            };
            return box;
        }

        void AddWidget(FlowLayoutPanel c,int index,List<Action> updates,Form owner,Action<Action> go)
        {
            Func<string,Label> label=s=>{var l=Metric(c,s,14);l.ForeColor=Art.Gray(184);return l;};
            Func<string,Label> value=s=>Metric(c,s,32);
            Action<string,Action> btn=(s,a)=>c.Controls.Add(WidgetButton(s,a,false,264));
            Action<Label,Func<string>> live=(l,fn)=>updates.Add(delegate{l.Text=fn();});
            var row=new Func<FlowLayoutPanel>(delegate {
                var group=new FlowLayoutPanel {Width=Px(273),Height=Px(44),Margin=Padding.Empty,WrapContents=false};
                c.Controls.Add(group);return group;
            });
            switch(index)
            {
                case 0:
                    live(Metric(c,"",25),()=>DateTime.Now.Hour<5?L.T("Доброй ночи"):DateTime.Now.Hour<12?L.T("Доброе утро"):DateTime.Now.Hour<18?L.T("Добрый день"):L.T("Добрый вечер"));
                    if(!String.IsNullOrWhiteSpace(prefs.Nick)) Metric(c,prefs.Nick,22).ForeColor=Category(index);
                    live(label(""),()=>DateTime.Now.ToString("dddd, d MMMM",L.Culture));
                    break;
                case 1:
                    live(Metric(c,"",prefs.Use24Hour?32:27),()=>DateTime.Now.ToString((prefs.Use24Hour?"HH:mm":"h:mm")+(prefs.QuietWidgets?"":":ss")+(prefs.Use24Hour?"":" tt"),CultureInfo.InvariantCulture));
                    live(label(""),()=>DateTime.Now.ToString("ddd, d MMMM yyyy",L.Culture));
                    var seconds=new Strip {Width=Px(264),Height=Px(10),Ticks=true,Margin=new Padding(Px(3),Px(18),0,0)};
                    c.Controls.Add(seconds);updates.Add(delegate{double part=(prefs.QuietWidgets?DateTime.Now.Minute:DateTime.Now.Second)/60d;if(seconds.Fraction!=part){seconds.Fraction=part;seconds.Invalidate();}});break;
                case 2:
                    live(value(""),()=>prefs.Notes.Count.ToString(L.Culture));
                    live(label(""),()=>prefs.Notes.Count==0?"Ctrl + Shift + N":prefs.Notes.OrderByDescending(n=>n.Pinned).First().ToString());
                    btn(L.T("Открыть"),()=>go(OpenNotes));break;
                case 3:case 5:
                    bool focus=index==3;
                    var display=value("");
                    Action toggle=delegate {
                        if(focus)ToggleFocus();else if(dashboardWatch.IsRunning)dashboardWatch.Stop();else dashboardWatch.Start();
                        PlanPins();
                    };
                    var tools=row();
                    Action refresh=null;
                    var play=WidgetButton(L.T("Запустить таймер"),delegate{toggle();refresh();},true,159);
                    tools.Controls.Add(play);
                    tools.Controls.Add(WidgetButton(L.T("Сброс"),delegate{if(focus) ResetFocus();else dashboardWatch.Reset();PlanPins();refresh();},false,95));
                    tools.Controls[1].AccessibleName=L.T("Сбросить таймер");
                    if(focus) btn(L.T("Изменить время"),()=>{EditDuration(owner);refresh();});
                    refresh=delegate {
                        display.Text=focus?DurationText(LeftSeconds()):dashboardWatch.Elapsed.ToString(@"hh\:mm\:ss");
                        play.Text=play.AccessibleName=(focus?running:dashboardWatch.IsRunning)?L.T("Пауза"):L.T("Старт");
                    };
                    updates.Add(refresh);break;
                case 4:
                    c.Controls.Add(new CalendarGrid(scale));break;
                case 6:
                    var a=WidgetInput("0");var b=WidgetInput("0");int operation=0;
                    Action calc=null;
                    var op=SelectUnit(new[]{"+","−","×","÷"},i=>{operation=i;calc();},72);
                    var equation=row();
                    a.Width=b.Width=Px(86);
                    a.Margin=b.Margin=new Padding(Px(3),Px(8),Px(3),0);
                    equation.Controls.AddRange(new Control[]{a,op,b});
                    var result=Metric(c,"= 0",24);calc=delegate{double x,y;if(!Number(a.Text,out x)||!Number(b.Text,out y)){result.Text="—";return;}
                        double z=operation==0?x+y:operation==1?x-y:operation==2?x*y:y==0?Double.NaN:x/y;
                        result.Text=Double.IsInfinity(z)||Double.IsNaN(z)?"—":"= "+z.ToString("G10",L.Culture);};
                    a.TextChanged+=delegate{calc();};b.TextChanged+=delegate{calc();};break;
                case 7:
                    AddTasks(c,updates,owner==this);break;
                case 8:
                    var date=new Tile {Dpi=scale,Picker=true,Width=Px(264),Height=Px(38),Margin=new Padding(Px(3))};
                    DateTime target;
                    if(!DateTime.TryParseExact(prefs.DashboardTarget,"yyyy-MM-dd",CultureInfo.InvariantCulture,DateTimeStyles.None,out target))
                        target=DateTime.Today.AddDays(7);
                    var due=value(""); c.Controls.Add(date);
                    Action days=delegate {
                        if(prefs.DashboardTarget!="")
                        {
                            DateTime saved;
                            if(DateTime.TryParseExact(prefs.DashboardTarget,"yyyy-MM-dd",CultureInfo.InvariantCulture,DateTimeStyles.None,out saved))target=saved;
                        }
                        date.Text=date.AccessibleName=target.ToString("d MMMM yyyy",L.Culture);
                        due.Text=(target.Date-DateTime.Today).Days.ToString(L.Culture)+" "+L.T("дн.");
                    };
                    date.Click+=delegate {
                        var calendar=new CalendarGrid(scale) {Value=target,BackColor=Art.Gray(24)};
                        var host=new ToolStripControlHost(calendar) {Margin=new Padding(Px(6))};
                        var popupDate=new ToolStripDropDown {BackColor=Art.Gray(24),Padding=Padding.Empty};
                        popupDate.Items.Add(host);
                        calendar.Accept+=delegate {
                            target=calendar.Value;
                            prefs.DashboardTarget=target.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture);
                            Changed();days();popupDate.Close();
                        };
                        popupDate.Closed+=delegate {Later(popupDate.Dispose);};
                        popupDate.Show(date,new Point(0,date.Height));calendar.Focus();
                    };
                    updates.Add(days);break;
                case 9:
                    var input=WidgetInput("1");c.Controls.Add(input);
                    int unit=0;Action conv=null;
                    var units=SelectUnit(new[]{"mi → km","km → mi","°C → °F","°F → °C","kg → lb","lb → kg"},i=>{unit=i;conv();});c.Controls.Add(units);
                    var converted=Metric(c,"",24);conv=delegate{double n;converted.Text=Number(input.Text,out n)?WidgetCatalog.ConvertValue(n,unit).ToString("G10",L.Culture):"—";};
                    input.TextChanged+=delegate{conv();};conv();break;
                case 10:
                    var random=value("—");
                    var max=new NumericUpDown {Minimum=2,Maximum=1000000,Value=100,Width=Px(264),BackColor=Art.Gray(40),ForeColor=Color.White};c.Controls.Add(max);
                    btn(L.T("Сгенерировать"),()=>random.Text=widgetRandom.Next(1,(int)max.Value+1).ToString(L.Culture));break;
                case 11:
                    live(value(""),()=>tabs.Count.ToString(L.Culture));
                    live(label(""),()=>L.T("Спят")+"   "+tabs.Count(t=>t.Sleeping));
                    btn(L.T("Новая вкладка"),()=>go(()=>NewTab(null)));break;
                case 12:case 13:
                    var links=index==12?prefs.Bookmarks:prefs.History;
                    live(value(""),()=>links.Count.ToString(L.Culture));live(label(""),()=>links.Count==0?L.T(index==12?"Пока нет закладок":"История пуста"):links[0].Name);
                    btn(L.T("Открыть"),()=>go(()=>LibraryMenu(index==13)));break;
                case 14:
                    FlowLayoutPanel shortcuts=null;
                    foreach(Link link in prefs.Shortcuts.Take(6)) {
                        Link current=link;
                        if(shortcuts==null||shortcuts.Controls.Count==2) shortcuts=row();
                        shortcuts.Controls.Add(WidgetButton(current.Name,()=>go(()=>Navigate(current.Url)),false,127));
                    }
                    if(shortcuts==null)btn(L.T("Добавить сайт"),()=>go(()=>EditLink(null)));
                    break;
                case 15:
                    live(value(""),()=>tabs.Sum(t=>t.Transfers).ToString(L.Culture));
                    label(L.T("Активные загрузки"));btn(L.T("Загрузки  (Ctrl+J)"),()=>go(Downloads));break;
                case 16:
                    live(value(""),()=>{using(var proc=Process.GetCurrentProcess())return (proc.PrivateMemorySize64/1048576L).ToString(L.Culture)+" MiB";});
                    label("BrowseTIN   ·   Private Bytes");
                    btn(L.T("Расход памяти"),()=>go(MemoryReport));break;
                case 17:
                    live(Metric(c,"",23),()=>DateTime.Now.ToString(prefs.QuietWidgets?"HH:mm":"HH:mm:ss",L.Culture));
                    label(TimeZoneInfo.Local.StandardName);
                    live(Metric(c,"",23),()=>DateTime.UtcNow.ToString(prefs.QuietWidgets?"HH:mm":"HH:mm:ss",L.Culture)+"   UTC");break;
                case 18:
                    var chart=new DayChart(scale);c.Controls.Add(chart);updates.Add(chart.UpdateTime);break;
                case 19:
                    var words=WidgetInput(owner==this?wordsDraft:"",true);c.Controls.Add(words);var count=label("");
                    Action recount=delegate {count.Text=WidgetCatalog.WordCount(words.Text)+" "+L.T("слов")+"   ·   "+words.Text.Length+" "+L.T("символов");};
                    words.TextChanged+=delegate{if(owner==this)wordsDraft=words.Text;recount();};recount();break;
            }
        }
    }
}
