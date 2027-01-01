using System;
using System.Drawing;
using System.Linq;
using System.Diagnostics;
using System.Windows.Forms;

namespace BrowseTIN
{
    internal sealed class Palette : ProfessionalColorTable
    {
        public override Color ToolStripDropDownBackground { get { return Art.Gray(24); } }
        public override Color MenuItemSelected { get { return Art.Gray(53); } }
        public override Color MenuItemBorder { get { return Art.Gray(53); } }
        public override Color MenuBorder { get { return Art.Gray(62); } }
        public override Color SeparatorDark { get { return Art.Gray(51); } }
        public override Color SeparatorLight { get { return Art.Gray(51); } }
        public override Color ImageMarginGradientBegin { get { return Art.Gray(24); } }
        public override Color ImageMarginGradientMiddle { get { return Art.Gray(24); } }
        public override Color ImageMarginGradientEnd { get { return Art.Gray(24); } }
    }

    internal sealed partial class Browser
    {
        ContextMenuStrip popup;

        ContextMenuStrip MenuBox()
        {
            if (popup!=null) popup.Close();
            // Keep menu keyboard navigation in WinForms while the page owns a child HWND.
            if (active.Controller!=null && !address.Focused) address.Focus();
            var menu = new ContextMenuStrip {
                BackColor=Art.Gray(24), ForeColor=Art.Gray(234), ShowImageMargin=false,
                Renderer=new ToolStripProfessionalRenderer(new Palette()) { RoundedEdges=false },
                Font = new Font("Segoe UI",14*scale,GraphicsUnit.Pixel),
                Padding = new Padding(Px(5)), ShowItemToolTips=true
            };
            popup=menu;
            menu.Closed += delegate {
                if (popup==menu) popup=null;
                Later(menu.Dispose);
            };
            return menu;
        }

        ToolStripMenuItem Option(ContextMenuStrip menu,string title,Action handler,string keys="")
        {
            return Option(menu.Items,title,handler,keys);
        }

        ToolStripMenuItem Option(ToolStripItemCollection items,string title,Action handler,string keys="")
        {
            var opt = new ToolStripMenuItem(title.Replace("&","&&")) {
                ShortcutKeyDisplayString=keys, Enabled=handler!=null, ForeColor=Art.Gray(235),
                Padding=new Padding(Px(10),Px(6),Px(10),Px(6))
            };
            if (handler!=null) opt.Click+=delegate { Later(handler); };
            items.Add(opt);
            return opt;
        }

        void TopMenu(ContextMenuStrip menu)
        {
            menu.Show(this,new Point(Width-Px(12),Px(Header-4)),ToolStripDropDownDirection.BelowLeft);
        }

        void MainMenu()
        {
            var m=MenuBox();
            if(privateSession) Option(m,L.T("Приватный режим: IP не скрывается"),null);
            Option(m,L.T("Новая вкладка"),delegate { NewTab(null); },"Ctrl+T");
            if(!privateSession) Option(m,L.T("Приватное окно"),OpenPrivate,"Ctrl+Shift+P");
            Option(m,L.T("Быстрый поиск"),OpenFinder,"Ctrl+K");
            if (closed.Count!=0) Option(m,L.T("Вернуть закрытую вкладку"),UndoClose,"Ctrl+Shift+T");
            m.Items.Add(new ToolStripSeparator());
            Option(m,L.T("Закладки"),delegate { LibraryMenu(false); },"Ctrl+Shift+O");
            Option(m,L.T("История"),delegate { LibraryMenu(true); },"Ctrl+H");
            Option(m,L.T("Загрузки"),Downloads,"Ctrl+J");
            if (active.Web!=null)
            {
                m.Items.Add(new ToolStripSeparator());
                Option(m,L.T("Уменьшить масштаб"),delegate { Zoom(1/1.1); },"Ctrl+−");
                Option(m,L.T("Сбросить масштаб"),delegate { Zoom(0); },"Ctrl+0");
                Option(m,L.T("Увеличить масштаб"),delegate { Zoom(1.1); },"Ctrl++");
            }
            m.Items.Add(new ToolStripSeparator());
            Option(m,L.T("Расход памяти"),MemoryReport,"Shift+Esc");
            Option(m,L.T("Заметки"),OpenNotes,"Ctrl+Shift+N");
            Option(m,L.T("Расширения"),Extensions,"Ctrl+Shift+X");
            Option(m,L.T("Настройки"),SettingsMenu,"Ctrl+,");
            Option(m,L.T("О BrowseTIN"),delegate { StudioPage(Section.About); });
            Option(m,L.T("Выход"),Close,"Alt+F4");
            TopMenu(m);
        }

        static string MiB(long bytes)
        {
            return (bytes/1048576.0).ToString("0.0")+L.T(" МиБ");
        }

        // Sample only on request. Private bytes and resident working set measure different things.
        void MemoryReport()
        {
            long ui,uiWorking;
            using (var process=Process.GetCurrentProcess())
            {
                ui=process.PrivateMemorySize64;
                uiWorking=process.WorkingSet64;
            }
            long sites=0,sitesWorking=0;
            int count=0;
            bool partial=false;
            var groups=new System.Collections.Generic.SortedDictionary<string,long>();
            if (engine!=null && engine.Status==System.Threading.Tasks.TaskStatus.RanToCompletion)
            {
                try
                {
                    foreach (var info in engine.Result.GetProcessInfos().GroupBy(x=>x.ProcessId).Select(x=>x.First()))
                    {
                        try
                        {
                            using (var process=Process.GetProcessById(info.ProcessId))
                            {
                                long bytes=process.PrivateMemorySize64;
                                long resident=process.WorkingSet64;
                                sites+=bytes;
                                sitesWorking+=resident;
                                string kind=info.Kind.ToString();
                                long previous;
                                groups.TryGetValue(kind,out previous);
                                groups[kind]=previous+bytes;
                            }
                            count++;
                        }
                        catch (Exception) { partial=true; }
                    }
                }
                catch (Exception) { partial=true; }
            }
            string report=String.Format(L.T("Вкладок открыто   {0}     •     Спят   {1}\r\n\r\n")+
                L.T("Интерфейс BrowseTIN     {2}\r\nWebView2 и сайты ({3})     {4}\r\n\r\n")+
                L.T("Всего     {5}\r\n\r\nПриватная память процессов на момент открытия меню.\r\n")+
                L.T("Часть этой памяти может быть выгружена на диск."),
                tabs.Count,tabs.Count(t=>t.Sleeping),MiB(ui),count,MiB(sites),MiB(ui+sites));
            report+="\r\n\r\n"+L.T("Рабочий набор процессов")+"  ·  "+MiB(uiWorking+sitesWorking)+
                "\r\n"+L.T("Общие страницы могут учитываться несколько раз.");
            if (tabs.Any(t=>t.Unloaded)) report+="\r\n"+String.Format(L.T("Выгружено вкладок: {0}"),tabs.Count(t=>t.Unloaded));
            if (groups.Count>0)
            {
                report+="\r\n\r\n"+L.T("WebView2: приватная память по типам процессов");
                foreach(var group in groups) report+="\r\n"+group.Key+"  ·  "+MiB(group.Value);
            }
            if (prefs.LowMemoryActive && active.MemoryTargetUnavailable)
                report+="\r\n"+L.T("Лимит памяти не поддерживается текущим Runtime.");
            if (partial) report+=L.T("\r\nДоступны данные только части процессов WebView2.");
            var menu=MenuBox();
            foreach (string line in report.Split(new[]{"\r\n"},StringSplitOptions.None))
            {
                if (line.Length==0) menu.Items.Add(new ToolStripSeparator());
                else Option(menu,line,delegate { });
            }
            menu.Items.Add(new ToolStripSeparator());
            Option(menu,L.T("Экономия памяти активной вкладки (эксперимент)"),ToggleActiveMemoryTarget,
                prefs.LowMemoryActive?"✓":"");
            Option(menu,L.T("Освободить JS-память вкладки"),active.Web!=null && !active.Busy && active.Transfers==0 && !active.CollectingHeap?(Action)ReclaimPageMemory:null);
            Option(menu,L.T("Выгрузить фоновые вкладки"),tabs.Any(t=>t.Controller!=null && CanUnload(t,active))?(Action)delegate { UnloadTabs(); }:null);
            TopMenu(menu);
        }

        void Zoom(double factor)
        {
            if (active.Controller==null) return;
            var c=active.Controller;
            c.ZoomFactor=factor==0?1:Math.Max(.25,Math.Min(5,c.ZoomFactor*factor));
        }

        void ListEngines(ContextMenuStrip menu)
        {
            Option(menu,L.T("Поисковая система"),null);
            foreach (var entry in Address.Engines.Keys)
            {
                string provider=entry;
                Option(menu,provider,delegate { prefs.Engine=provider; LayoutPage(); Changed(); },
                    prefs.Engine==provider ? "✓" : "");
            }
        }

        void EngineMenu()
        {
            var menu=MenuBox();
            ListEngines(menu);
            menu.Show(this,new Point(Px(cx-searchWidth/2),Px(searchTop-7)),ToolStripDropDownDirection.AboveRight);
        }

        static string DelayName(int seconds)
        {
            return seconds==15?L.T("15 секунд"):seconds==300?L.T("5 минут"):L.T("1 минуту");
        }

        void SleepMenu()
        {
            var m=MenuBox();
            Option(m,L.T("Экономия памяти"),ToggleSaving,prefs.SaveMemory?L.T("Вкл."):L.T("Выкл."));
            m.Items.Add(new ToolStripSeparator());
            foreach (int n in new[]{15,60,300})
            {
                int seconds=n;
                Option(m,L.T("Сон через ")+DelayName(n),delegate {
                    prefs.SleepSeconds=seconds;
                    prefs.SaveMemory=true;
                    UpdateTimer();
                    Changed();
                },prefs.SleepSeconds==n && prefs.SaveMemory?"✓":"");
            }
            m.Items.Add(new ToolStripSeparator());
            Option(m,L.T("Усыпить фоновые вкладки"),prefs.SaveMemory ?
                (Action)delegate { SleepHidden(true); } : null);
            Option(m,L.T("Расход памяти"),MemoryReport,"Shift+Esc");
            if (active.Home)
                m.Show(this,new Point(Px(22),Height-Px(58)),ToolStripDropDownDirection.AboveRight);
            else TopMenu(m);
        }

        void SettingsMenu() { StudioPage(Section.General); }
        void OpenNotes() { StudioPage(Section.Notes); }
        void Extensions() { StudioPage(Section.Extensions); }

        static string Short(string text)
        {
            return text.Length>52 ? text.Substring(0,49)+"…" : text;
        }

        void LibraryMenu(bool history)
        {
            var menu=MenuBox();
            var items=history ? prefs.History : prefs.Bookmarks;
            if (items.Count==0) Option(menu,history?L.T("История пуста"):L.T("Пока нет закладок"),null);
            else
            {
                Option(menu,history?L.T("Очистить историю BrowseTIN"):L.T("Закладки"),history ? (Action)delegate {
                    if (MessageBox.Show(this,L.T("Удалить список посещённых страниц BrowseTIN и закрытых вкладок? Файлы сайтов и cookie сохранятся."),
                        L.T("Очистить историю"),MessageBoxButtons.YesNo, MessageBoxIcon.Question)==DialogResult.Yes)
                    {
                        prefs.History.Clear();
                        closed.Clear();
                        Changed();
                        Flush();
                    }
                } : null);
                menu.Items.Add(new ToolStripSeparator());
                foreach (var item in items.Take(100))
                {
                    var link=item;
                    var owner=menu.Items;
                    if(!history)
                        foreach(string folder in Link.NormalizeFolders(link.Folders))
                        {
                            var group=owner.OfType<ToolStripMenuItem>().FirstOrDefault(x=>x.Tag is string && (string)x.Tag==folder);
                            if(group==null)
                            {
                                group=Option(owner,Short(folder),delegate { });
                                group.Tag=folder;
                                group.ToolTipText=folder;
                            }
                            owner=group.DropDownItems;
                        }
                    var option=Option(owner,Short(link.Name), delegate { Navigate(link.Url); });
                    option.ToolTipText=link.Url;
                    option.ShortcutKeyDisplayString=Short(new Uri(link.Url).Host);
                }
                if (items.Count>100) {
                    Option(menu,L.T("Быстрый поиск"),OpenFinder,"Ctrl+K");
                }
            }
            TopMenu(menu);
        }

        void TabMenu()
        {
            var m=MenuBox();
            foreach (var item in tabs)
            {
                var tab=item;
                Option(m, Short(tab.Title),delegate { ActivateTab(tab); },
                    tab==active?"✓":tab.Sleeping?L.T("Сон"):"");
            }
            m.Show(this,new Point(Width-Px(144),Px(40)),ToolStripDropDownDirection.BelowLeft);
        }

        void TabOptions(Tab t)
        {
            var menu=MenuBox();
            Option(menu,L.T("Дублировать"),delegate { NewTab(t.Url); });
            if(t.Controller!=null && CanUnload(t,active))
                Option(menu,L.T("Выгрузить вкладку"),delegate { UnloadTabs(t); });
            if(t.Web!=null && !prefs.HidePlayer) Option(menu,L.T("Медиапанель во вкладках"),delegate{ShowPlayer(t);});
            if (t.Web!=null) Option(menu,t.Muted?L.T("Включить звук"):L.T("Выключить звук"),
                delegate { if (t.Web!=null) t.Web.IsMuted=!t.Muted; });
            Option(menu,L.T("Закрыть вкладку"),delegate { CloseTab(t); });
            if (tabs.Count>1) Option(menu,L.T("Закрыть остальные"),delegate {
                ActivateTab(t);
                foreach (var other in tabs.Where(x=>x!=t).ToArray()) CloseTab(other);
            });
            if (closed.Count>0) Option(menu,L.T("Открыть закрытую вкладку"),UndoClose);
            menu.Show(Cursor.Position);
        }

        void LinkMenu(Link link)
        {
            var menu=MenuBox();
            Option(menu,L.T("Открыть в новой вкладке"),delegate { NewTab(link.Url); });
            Option(menu,L.T("Изменить"),delegate { EditLink(link); });
            Option(menu,L.T("Убрать"),delegate { prefs.Shortcuts.Remove(link); Changed(); });
            menu.Show(Cursor.Position);
        }

        void EditLink(Link link)
        {
            using (var dialog=new Form {
                Text=link==null?L.T("Добавить сайт"):L.T("Изменить сайт"), BackColor=Art.Gray(19), ForeColor=Color.White,
                ShowInTaskbar=false,StartPosition=FormStartPosition.CenterParent,
                ClientSize=new Size(Px(414),Px(268)), FormBorderStyle=FormBorderStyle.FixedDialog,
                MaximizeBox=false, MinimizeBox=false, Font=new Font("Segoe UI",14*scale,GraphicsUnit.Pixel)
            })
            {
                var name=new TextBox { Text=link==null?"":link.Name,MaxLength=28 };
                var url=new TextBox { Text=link==null?"":link.Url,MaxLength=4096 };
                for (int i=0;i<2;i++)
                {
                    var box=i==0?name:url;
                    var label=new Label { Text=i==0?L.T("Название"):L.T("Адрес сайта") };
                    label.SetBounds(Px(20),Px(17+73*i),Px(370),Px(23));
                    box.SetBounds(Px(21),Px(43+73*i),Px(372),Px(29));
                    box.ForeColor=Color.White;
                    box.BackColor=Art.Gray(38);
                    box.BorderStyle=BorderStyle.FixedSingle;
                    dialog.Controls.Add(label);
                    dialog.Controls.Add(box);
                }
                var error=new Label {ForeColor=Art.Gray(206)};
                error.SetBounds(Px(20),Px(154),Px(377),Px(48));
                var ok=new Button { Text=L.T("Сохранить"),ForeColor=Color.Black,BackColor=Color.White,FlatStyle=FlatStyle.Flat };
                var cancel=new Button { Text=L.T("Отмена"),DialogResult=DialogResult.Cancel,FlatStyle=FlatStyle.Flat };
                cancel.SetBounds(Px(162),Px(209),Px(104),Px(36));
                ok.SetBounds(Px(276),Px(209),Px(117),Px(36));
                ok.Click+=delegate {
                    string target=Address.Resolve(url.Text,prefs.Engine,false);
                    if (target==null || name.Text.Trim()=="")
                    { error.Text=L.T("Укажите название и адрес сайта, например example.org");return; }
                    var entry=new Link(name.Text.Trim(),target);
                    if (link!=null) prefs.Shortcuts[prefs.Shortcuts.IndexOf(link)]=entry;
                    else if (prefs.Shortcuts.Count<6) prefs.Shortcuts.Add(entry);
                    Changed();
                    dialog.DialogResult=DialogResult.OK;
                };
                dialog.AcceptButton=ok;dialog.CancelButton=cancel;
                dialog.Controls.AddRange(new Control[]{error,ok,cancel});
                dialog.ShowDialog(this);
            }
        }
    }
}
