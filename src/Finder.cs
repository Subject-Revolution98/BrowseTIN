using System;
using System.Linq;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace BrowseTIN
{
    internal sealed partial class Browser
    {
        sealed class Result
        {
            public readonly string Label,Kind,Symbol,Url;
            public readonly Action Run;
            public Result(string label,string kind,string symbol,string url,Action run)
            {
                Label=label; Kind=kind; Symbol=symbol; Url=url; Run=run;
            }
        }

        // Matching never asks a search engine for suggestions.
        List<Result> Matches(string query)
        {
            string q=query.Trim();
            var choices=new List<Result>();
            var seen=new HashSet<string>(StringComparer.Ordinal);
            Func<string,bool> match=s=>s.IndexOf(q,StringComparison.CurrentCultureIgnoreCase)>=0;
            foreach (var item in tabs)
            {
                var t=item;
                if (t==active || (!match(t.Title) && !match(t.Url))) continue;
                choices.Add(new Result(t.Title,t.Sleeping?L.T("Спит"):L.T("Вкладка"),t.Sleeping?"moon":"globe",t.Url,
                    delegate { ActivateTab(t); }));
                seen.Add(t.Url);
            }
            Action<string,string,Action> command=(name,symbol,act)=>{
                if (match(name)) choices.Add(new Result(name,L.T("Команда"),symbol,"",act));
            };
            command(L.T("Новая вкладка"),"add",delegate { NewTab(null); });
            command(L.T("Расход памяти"),"leaf",MemoryReport);
            command(L.T("Настройки"),"tune",SettingsMenu);
            command(L.T("Заметки"),"add",OpenNotes);
            command(L.T("Расширения"),"globe",Extensions);
            command(L.T("Импорт данных"),"forward",delegate { StudioPage(Section.Import); });
            command(L.T("Обратная связь"),"globe",delegate { StudioPage(Section.Feedback); });
            if (prefs.SaveMemory) command(L.T("Усыпить фоновые вкладки"),"moon",delegate { SleepHidden(true); });
            if (closed.Count>0) command(L.T("Вернуть закрытую вкладку"),"history",UndoClose);
            foreach (var source in new [] { prefs.Bookmarks, prefs.Shortcuts, prefs.History })
            {
                foreach (var item in source)
                {
                    Link l=item;
                    if ((!match(l.Name) && !match(l.Url) && !match(l.FolderLabel)) || !seen.Add(l.Url)) continue;
                    string kind=source==prefs.Bookmarks?L.T("Закладка"):source==prefs.Shortcuts?L.T("Быстрая ссылка"):L.T("История");
                    if(source==prefs.Bookmarks && l.FolderLabel.Length>0) kind+=" / "+l.FolderLabel;
                    choices.Add(new Result(l.Name,kind,source==prefs.Bookmarks?"star":source==prefs.History?"history":Symbol(l),
                        l.Url,delegate { Navigate(l.Url); }));
                }
            }
            if (q.Length>0)
            {
                string url=Address.Resolve(q,prefs.Engine,true);
                if (url!=null) choices.Add(new Result(q,Address.Resolve(q,prefs.Engine,false)==null?L.T("Искать"):L.T("Перейти"),
                    "search",url,delegate { Navigate(url); }));
            }
            return choices;
        }

        Finder finder;
        void OpenFinder()
        {
            if (finder!=null) { DismissFinder(true); return; }
            tips.SetToolTip(this,"");
            finder=new Finder(this);
            Controls.Add(finder);
            finder.BringToFront();
            finder.FocusQuery();
        }

        void DismissFinder(bool restoreFocus)
        {
            var panel=finder;
            finder=null;
            if (panel==null) return;
            Controls.Remove(panel);
            panel.Dispose();
            if (restoreFocus && !closing) FocusPage();
        }

        sealed class Finder : UserControl
        {
            readonly Browser parent;
            readonly Input query;
            readonly int maxRows;
            int rows;
            readonly int width;
            List<Result> results;
            int selection,offset;
            const int Row=49,Start=69;
            int U(float n) { return parent.Px(n); }
            public Finder(Browser browser)
            {
                parent=browser;
                width=Math.Min(610,parent.W-44);
                maxRows=Math.Max(3,Math.Min(7,(parent.H-227)/Row));
                AutoScaleMode=AutoScaleMode.None;
                DoubleBuffered=true;
                BackColor=Art.Gray(19);
                Text=L.T("Быстрый поиск BrowseTIN");
                ClientSize=new Size(U(width),U(Start+maxRows*Row+43));
                Location=new Point((parent.ClientSize.Width-Width)/2,U(Header+22));
                query=new Input(19,16,parent.scale) {
                    AccessibleName=L.T("Поиск по вкладкам, закладкам и истории"),Hint=L.T("Вкладки, закладки, история и команды…")
                };
                query.SetBounds(U(52),U(31)-query.PreferredHeight/2,U(width-125),query.PreferredHeight);
                Controls.Add(query);
                query.TextChanged+=delegate { Rebuild(); };
                query.KeyDown+=delegate(object sender, KeyEventArgs e) {
                    if (e.KeyCode!=Keys.Enter && e.KeyCode!=Keys.Escape && e.KeyCode!=Keys.Down && e.KeyCode!=Keys.Up) return;
                    e.SuppressKeyPress=true;
                    if (e.KeyCode==Keys.Enter) Execute();
                    else if (e.KeyCode==Keys.Escape) Close();
                    else SelectRow(selection+(e.KeyCode==Keys.Down?1:-1));
                };
                query.MouseWheel+=delegate(object sender, MouseEventArgs e) {
                    SelectRow(selection-Math.Sign(e.Delta));
                };
                Leave+=delegate { parent.Later(delegate {
                    if (parent.finder==this && !ContainsFocus) parent.DismissFinder(false);
                }); };
                Rebuild();
            }
            public void FocusQuery() { query.Focus(); }
            void Close() { parent.DismissFinder(true); }
            void Rebuild()
            {
                selection=offset=0;
                results=parent.Matches(query.Text);
                rows=Math.Max(1,Math.Min(maxRows,results.Count));
                Height=U(Start+rows*Row+43);
                Invalidate();
            }
            void SelectRow(int n)
            {
                if (results.Count==0) return;
                selection=(n+results.Count)%results.Count;
                if (selection<offset) offset=selection;
                if (selection>=offset+rows) offset=selection-rows+1;
                Invalidate();
            }
            void Execute()
            {
                if (selection>=results.Count) return;
                var action=results[selection].Run;
                Close();
                parent.Later(action);
            }
            protected override bool ProcessCmdKey(ref Message m, Keys k)
            {
                if (k==Keys.Escape || k==(Keys.Control|Keys.K)) { Close(); return true; }
                if (k==Keys.Down || k==Keys.Up) { SelectRow(selection+(k==Keys.Down?1:-1)); return true; }
                if (k==Keys.Enter) { Execute(); return true; }
                return base.ProcessCmdKey(ref m,k);
            }
            int RowAt(Point p)
            {
                int y=(int)(p.Y/parent.scale)-Start;
                return y<0 || y>=rows*Row ? -1 : offset+y/Row;
            }
            protected override void OnMouseMove(MouseEventArgs e)
            {
                base.OnMouseMove(e);
                int index=RowAt(e.Location);
                bool over=index>=0 && index<results.Count;
                Cursor=over?Cursors.Hand:Cursors.Default;
                if (over && index!=selection) SelectRow(index);
            }
            protected override void OnMouseWheel(MouseEventArgs e)
            {
                SelectRow(selection-Math.Sign(e.Delta));
            }
            protected override void OnMouseDown(MouseEventArgs e)
            {
                base.OnMouseDown(e);
                if (e.Y<U(60) && e.X>U(width-60)) { Close();return; }
                int index=RowAt(e.Location);
                if (index>=0 && index<results.Count) { SelectRow(index); Execute(); }
            }
            protected override void OnPaint(PaintEventArgs e)
            {
                var g=e.Graphics;
                g.ScaleTransform(parent.scale,parent.scale);
                g.SmoothingMode=SmoothingMode.AntiAlias;
                int bottom=Start+rows*Row+42;
                Art.Box(g,0,0,width-1,bottom,0,19,77);
                Art.Icon(g,"search",26,31,21,222);
                Art.Box(g,width-56,20,38,22,5,31,67);
                Art.Label(g,"Esc",width-56,20,38,22,12,179,true,"Consolas");
                Art.Box(g,1,60,width-2,1,0,53,-1);
                if (results.Count==0) Art.Label(g,L.T("Нет совпадений"),0,Start,width,Row,15,164,true);
                for(int i=0;i<rows && i+offset<results.Count;i++)
                {
                    var item=results[i+offset];
                    int y=Start+i*Row;
                    bool picked=i+offset==selection;
                    if (picked) Art.Box(g,9,y,width-18,Row-2,9,43,-1);
                    Art.Icon(g,item.Symbol,33,y+24,18,picked?246:168);
                    bool web=item.Url!="";
                    Art.Label(g,item.Label,56,y+(web?4:12),width-215,23,14,picked?255:224);
                    if (web)
                        Art.Label(g,new Uri(item.Url).Host,56,y+24,width-215,19,12,158);
                    Art.Label(g,item.Kind,width-147,y,125,Row,12,161,true);
                }
                Art.Box(g,1,bottom-37,width-2,1,0,48,-1);
                Art.Label(g,L.T("↑  ↓   Выбрать           Enter   Открыть"),22,bottom-36,width-136,35,12,173);
                Art.Label(g,results.Count==0?"0":(selection+1)+" / "+results.Count,width-110,bottom-36,90,35,12,167,true);
            }
        }
    }
}
