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
        Button WidgetButton(string text,Action action)
        {
            var button=new Button {Text=text,BackColor=Art.Gray(42),ForeColor=Color.White,
                FlatStyle=FlatStyle.Flat,AutoSize=true,MinimumSize=new Size(Px(80),Px(30)),
                Cursor=Cursors.Hand,UseVisualStyleBackColor=false,Margin=new Padding(Px(3))};
            button.FlatAppearance.BorderColor=Art.Gray(90);
            button.Click+=delegate {action();};
            return button;
        }
        Form WidgetForm(string name,int width,int height,Form owner)
        {
            var screen=Screen.FromControl(owner).WorkingArea;
            return new Form {Text=name,StartPosition=FormStartPosition.CenterParent,ShowInTaskbar=false,
                BackColor=Art.Gray(16),ForeColor=Color.White,
                Font=new Font("Segoe UI",12*scale,GraphicsUnit.Pixel),
                ClientSize=new Size(Math.Min(Px(width),screen.Width-40),Math.Min(Px(height),screen.Height-70)),
                MinimizeBox=false,MaximizeBox=false};
        }
        void ConfigureWidgets(Form owner)
        {
            using(Form f=WidgetForm(L.T("Выбрать виджеты"),560,540,owner))
            {
                var pane=new FlowLayoutPanel {Dock=DockStyle.Fill,FlowDirection=FlowDirection.TopDown,
                    WrapContents=false,AutoScroll=true,Padding=new Padding(Px(14)),BackColor=Art.Gray(20)};
                var boxes=new CheckBox[20];
                for(int i=0;i<boxes.Length;i++)
                {
                    boxes[i]=new CheckBox {Text=L.T(WidgetCatalog.Names[i]),Checked=WidgetEnabled(i),
                        AutoSize=true,ForeColor=Color.White,Margin=new Padding(2,2,2,5)};
                    pane.Controls.Add(boxes[i]);
                }
                var bottom=new FlowLayoutPanel {Dock=DockStyle.Bottom,Height=Px(46),Padding=new Padding(Px(6)),WrapContents=false};
                bottom.Controls.Add(WidgetButton(L.T("Сохранить"),delegate {
                    for(int i=0;i<boxes.Length;i++) WidgetEnabled(i,boxes[i].Checked);
                    f.DialogResult=DialogResult.OK;
                    f.Close();
                }));
                bottom.Controls.Add(WidgetButton(L.T("Отмена"),delegate {f.Close();}));
                f.Controls.Add(pane); f.Controls.Add(bottom);
                if(f.ShowDialog(owner)==DialogResult.OK) {Changed();LayoutPage();ScheduleWidgets();Invalidate();}
            }
        }

        Label WidgetLabel(string text)
        {
            return new Label {AutoSize=true,MaximumSize=new Size(Px(284),0),Text=text,
                ForeColor=Art.Gray(220),Margin=new Padding(3,5,3,6)};
        }
        TextBox WidgetInput(string text,bool multiline=false)
        {
            return new TextBox {Text=text,Multiline=multiline,ScrollBars=multiline?ScrollBars.Vertical:ScrollBars.None,
                MaxLength=multiline?16000:180,BackColor=Art.Gray(31),ForeColor=Color.White,
                BorderStyle=BorderStyle.FixedSingle,Width=Px(264),Height=Px(multiline?82:26)};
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
            using(var f=WidgetForm(L.T("Виджеты"),940,660,this))
            using(var tick=new Timer {Interval=1000})
            {
                var pane=new FlowLayoutPanel {Dock=DockStyle.Fill,AutoScroll=true,Padding=new Padding(Px(10)),BackColor=Art.Gray(16)};
                var top=new FlowLayoutPanel {Dock=DockStyle.Top,Height=Px(50),Padding=new Padding(Px(7))};
                var updates=new List<Action>();
                top.Controls.Add(WidgetButton(L.T("Выбрать виджеты"),delegate{ConfigureWidgets(f); RebuildWidgetCards(pane,updates,f,a=>{after=a;f.Close();});}));
                top.Controls.Add(WidgetButton(L.T("Закрыть"),delegate{f.Close();}));
                f.Controls.Add(pane);f.Controls.Add(top);
                RebuildWidgetCards(pane,updates,f,a=>{after=a;f.Close();});
                tick.Tick+=delegate {foreach(Action refresh in updates) refresh();};
                tick.Start(); f.ShowDialog(this); tick.Stop();
            }
            Flush();
            if(after!=null) Later(after);
        }

        void RebuildWidgetCards(FlowLayoutPanel pane,List<Action> updates,Form owner,Action<Action> go)
        {
            pane.SuspendLayout(); updates.Clear();
            while(pane.Controls.Count>0) pane.Controls[0].Dispose();
            for(int i=0;i<20;i++) if(WidgetEnabled(i))
            {
                var card=new FlowLayoutPanel {Width=Px(300),Height=Px(185),FlowDirection=FlowDirection.TopDown,
                    WrapContents=false,AutoScroll=true,Padding=new Padding(Px(8)),Margin=new Padding(Px(6)),BackColor=Art.Gray(25)};
                card.AccessibleName=L.T(WidgetCatalog.Names[i]);
                card.Controls.Add(new Label {Text=L.T(WidgetCatalog.Names[i]),AutoSize=true,
                    Font=new Font("Segoe UI Semibold",16*scale,GraphicsUnit.Pixel),ForeColor=Color.White});
                AddWidget(card,i,updates,owner,go);
                pane.Controls.Add(card);
            }
            if(pane.Controls.Count==0) pane.Controls.Add(WidgetLabel(L.T("Выбрать виджеты")));
            pane.ResumeLayout();
            foreach(Action refresh in updates) refresh();
        }

        void AddWidget(FlowLayoutPanel c,int index,List<Action> updates,Form owner,Action<Action> go)
        {
            Func<string,Label> label=s=>{var l=WidgetLabel(s);c.Controls.Add(l);return l;};
            Action<string,Action> btn=(s,a)=>c.Controls.Add(WidgetButton(s,a));
            Action<Label,Func<string>> live=(l,fn)=>updates.Add(delegate{l.Text=fn();});
            switch(index)
            {
                case 0:live(label(""),()=>DateTime.Now.Hour<5?L.T("Доброй ночи"):DateTime.Now.Hour<12?L.T("Доброе утро"):DateTime.Now.Hour<18?L.T("Добрый день"):L.T("Добрый вечер"));break;
                case 1:live(label(""),()=>DateTime.Now.ToString("HH:mm:ss  ·  dd MMMM yyyy",L.Culture));break;
                case 2:label(prefs.Notes.Count.ToString(L.Culture));btn(L.T("Открыть"),()=>go(OpenNotes));break;
                case 3:
                    live(label(""),()=>DurationText(LeftSeconds()));
                    btn(L.T("Старт / пауза"),ToggleFocus);btn(L.T("Сбросить таймер"),ResetFocus);
                    btn(L.T("Изменить время"),()=>EditDuration(owner));break;
                case 4:
                    var calendar=new MonthCalendar {MaxSelectionCount=1,CalendarDimensions=new Size(1,1)};
                    c.Controls.Add(calendar);break;
                case 5:
                    live(label(""),()=>dashboardWatch.Elapsed.ToString(@"hh\:mm\:ss"));
                    btn(L.T("Старт / пауза"),()=>{if(dashboardWatch.IsRunning)dashboardWatch.Stop();else dashboardWatch.Start();});
                    btn(L.T("Сбросить таймер"),dashboardWatch.Reset);break;
                case 6:
                    var a=WidgetInput("0"); var b=WidgetInput("0");var op=new ComboBox {DropDownStyle=ComboBoxStyle.DropDownList,Width=Px(260)};
                    op.Items.AddRange(new object[]{"+","−","×","÷"});op.SelectedIndex=0;c.Controls.Add(a);c.Controls.Add(op);c.Controls.Add(b);
                    var result=label("0");Action calc=delegate{double x,y;if(!Number(a.Text,out x)||!Number(b.Text,out y)){result.Text="—";return;}
                        double z=op.SelectedIndex==0?x+y:op.SelectedIndex==1?x-y:op.SelectedIndex==2?x*y:y==0?Double.NaN:x/y;
                        result.Text=Double.IsInfinity(z)||Double.IsNaN(z)?"—":z.ToString("G12",L.Culture);};
                    a.TextChanged+=delegate{calc();};b.TextChanged+=delegate{calc();};op.SelectedIndexChanged+=delegate{calc();};break;
                case 7:
                    var todo=WidgetInput(prefs.DashboardTasks,true); c.Controls.Add(todo);
                    todo.TextChanged+=delegate{prefs.DashboardTasks=todo.Text;Changed();};break;
                case 8:
                    var date=new DateTimePicker {Format=DateTimePickerFormat.Short,Width=Px(260)};
                    DateTime target;if(DateTime.TryParseExact(prefs.DashboardTarget,"yyyy-MM-dd",CultureInfo.InvariantCulture,DateTimeStyles.None,out target)
                        && target>=date.MinDate && target<=date.MaxDate) date.Value=target;
                    else date.Value=DateTime.Today.AddDays(7);
                    c.Controls.Add(date); var due=label("");Action days=delegate{due.Text=(date.Value.Date-DateTime.Today).Days.ToString(L.Culture)+" "+L.T("дн.");};
                    date.ValueChanged+=delegate{prefs.DashboardTarget=date.Value.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture);Changed();days();};
                    updates.Add(days);break;
                case 9:
                    var input=WidgetInput("1");c.Controls.Add(input);var units=new ComboBox {DropDownStyle=ComboBoxStyle.DropDownList,Width=Px(260)};
                    units.Items.AddRange(new object[]{"mi → km","km → mi","°C → °F","°F → °C","kg → lb","lb → kg"});units.SelectedIndex=0;c.Controls.Add(units);
                    var converted=label("");Action conv=delegate{double n;converted.Text=Number(input.Text,out n)?WidgetCatalog.ConvertValue(n,units.SelectedIndex).ToString("G10",L.Culture):"—";};
                    input.TextChanged+=delegate{conv();};units.SelectedIndexChanged+=delegate{conv();};conv();break;
                case 10:
                    var max=new NumericUpDown {Minimum=2,Maximum=1000000,Value=100,Width=Px(260)};c.Controls.Add(max);var random=label("—");
                    btn(L.T("Сгенерировать"),()=>random.Text=widgetRandom.Next(1,(int)max.Value+1).ToString(L.Culture));break;
                case 11:
                    live(label(""),()=>tabs.Count+" / "+tabs.Count(t=>t.Sleeping)+" "+L.T("Спят"));
                    btn(L.T("Новая вкладка"),()=>go(()=>NewTab(null)));break;
                case 12:label(prefs.Bookmarks.Count.ToString(L.Culture));btn(L.T("Открыть"),()=>go(()=>LibraryMenu(false)));break;
                case 13:label(prefs.History.Count.ToString(L.Culture));btn(L.T("Открыть"),()=>go(()=>LibraryMenu(true)));break;
                case 14:
                    foreach(Link link in prefs.Shortcuts.Take(6)) {Link current=link;btn(current.Name,()=>go(()=>Navigate(current.Url)));} break;
                case 15:btn(L.T("Загрузки"),()=>go(Downloads));break;
                case 16:
                    using(var proc=Process.GetCurrentProcess()) label((proc.PrivateMemorySize64/1048576L).ToString(L.Culture)+" MiB · BrowseTIN");
                    btn(L.T("Расход памяти"),()=>go(MemoryReport));break;
                case 17:
                    live(label(""),()=>DateTime.UtcNow.ToString("HH:mm:ss",L.Culture)+" UTC\n"+DateTime.Now.ToString("HH:mm:ss",L.Culture)+"  "+TimeZoneInfo.Local.StandardName);break;
                case 18:
                    var bar=new ProgressBar {Minimum=0,Maximum=1440,Width=Px(260)};c.Controls.Add(bar);var percent=label("");
                    updates.Add(delegate{bar.Value=(int)(DateTime.Now.TimeOfDay.TotalMinutes);percent.Text=(bar.Value/14.4).ToString("0.0",L.Culture)+"%";});break;
                case 19:
                    var words=WidgetInput("",true);c.Controls.Add(words);var count=label("0");
                    words.TextChanged+=delegate{count.Text=WidgetCatalog.WordCount(words.Text)+" / "+words.Text.Length;};break;
            }
        }
    }
}
