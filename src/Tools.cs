using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;

namespace BrowseTIN
{
    internal static class Community
    {
        // Set this once before publishing a build for an existing GitHub repository.
        public static readonly string DefaultRepository="";
        public static string Url(string value,int action)
        {
            string repo=String.IsNullOrWhiteSpace(value)?DefaultRepository:value.Trim();
            if (!Regex.IsMatch(repo,@"\A[A-Za-z0-9][A-Za-z0-9-]{0,38}/[A-Za-z0-9_.-]{1,100}\z") ||
                repo.EndsWith("/.") || repo.EndsWith("/..")) return null;
            return "https://github.com/"+repo+(action==2 ? "/discussions" :
                "/issues/new?template="+(action==0?"feature":"bug")+".yml");
        }
    }

    internal sealed partial class Browser
    {
        sealed partial class Studio
        {
            void Notes()
            {
                if (b.readOnly) { Hint(L.T("Не удалось прочитать настройки. Старый файл сохранён, изменения временные.")); return; }
                var find=Put(page,new Input(34,15,d){Hint=L.T("Поиск"),AccessibleName=L.T("Поиск")},0,10,178,30);
                var list=Put(page,new ListBox {BorderStyle=BorderStyle.None,BackColor=Art.Gray(25),
                    ForeColor=Color.White,IntegralHeight=false,AccessibleName=L.T("Заметки")},0,51,178,346);
                list.DrawMode=DrawMode.OwnerDrawFixed;
                list.ItemHeight=P(34);
                list.DrawItem+=delegate(object sender,DrawItemEventArgs e) {
                    if (e.Index<0 || e.Index>=list.Items.Count) return;
                    bool on=(e.State & DrawItemState.Selected)!=0;
                    using(var bg=new SolidBrush(Art.Gray(on?54:25))) e.Graphics.FillRectangle(bg,e.Bounds);
                    var rect=e.Bounds;
                    rect.Inflate(-P(9),0);
                    TextRenderer.DrawText(e.Graphics,list.Items[e.Index].ToString(),list.Font,rect,Art.Gray(on?250:175),
                        TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine);
                };
                var padding=Put(page,new Panel {BackColor=Art.Gray(26)},189,0,405,397);
                var editor=Put(padding,new TextBox { Multiline=true,AcceptsReturn=true,MaxLength=64000,
                    BackColor=Art.Gray(26),ForeColor=Color.White,BorderStyle=BorderStyle.None,
                    Font=new Font("Segoe UI",16*d,GraphicsUnit.Pixel),ScrollBars=ScrollBars.Vertical,
                    AccessibleName=L.T("Текст заметки") },13,13,379,370);
                Note selected=null;
                bool syncing=false;
                var add=Btn(page,"+  "+L.T("Новая заметка"),0,409,178,40,delegate {});
                var insert=Btn(page,L.T("Вставить адрес страницы"),189,409,270,40,delegate {
                    if (!editor.Enabled || !Address.IsWeb(b.active.Url)) return;
                    editor.SelectedText=b.active.Url;
                    editor.Focus();
                });
                var remove=Btn(page,L.T("Удалить"),466,409,128,40,delegate {});
                Caption(L.T("Автосохранение   ·   Windows DPAPI"),0,456,580,28,13,153);
                Action select=delegate {
                    if (syncing) return;
                    selected=list.SelectedItem as Note;
                    editor.Enabled=remove.Enabled=selected!=null;
                    insert.Enabled=selected!=null && Address.IsWeb(b.active.Url);
                    syncing=true;
                    editor.Text=selected==null?"":selected.Body;
                    syncing=false;
                };
                Action refresh=delegate {
                    syncing=true;
                    list.BeginUpdate();
                    list.Items.Clear();
                    foreach(var note in p.Notes)
                        if (note.Body.IndexOf(find.Text,StringComparison.CurrentCultureIgnoreCase)>=0)
                            list.Items.Add(note);
                    if (list.Items.Count>0) list.SelectedIndex=0;
                    list.EndUpdate();
                    syncing=false;
                    select();
                };
                add.Click+=delegate {
                    find.Clear();
                    p.Notes.Insert(0,new Note {Body=""});
                    refresh();
                    editor.Focus();
                    b.Changed();
                };
                remove.Click+=delegate {
                    if (selected==null || !Confirm(L.T("Удалить заметку?"))) return;
                    p.Notes.Remove(selected);
                    refresh();
                    b.Changed();
                };
                find.TextChanged+=delegate { refresh(); };
                list.SelectedIndexChanged+=delegate { select(); };
                editor.TextChanged+=delegate {
                    if (syncing || selected==null) return;
                    string before=selected.ToString();
                    selected.Body=editor.Text;
                    if (before!=selected.ToString() && list.SelectedIndex>=0)
                    {
                        syncing=true;
                        list.Items[list.SelectedIndex]=selected;
                        syncing=false;
                    }
                    b.Changed();
                };
                refresh();
                if (p.Notes.Count==0) add.Select();
                else editor.Select();
            }

            void Feedback()
            {
                Hint(L.T("Формы откроются на GitHub. Решение об отправке принимаете вы."));
                var repo=Field("GitHub   /   owner/repo",p.Repo,140,v=>p.Repo=v);
                var target=Caption("",3,y,Wide-6,25,14,175);
                Action status=delegate { target.Text=Community.Url(p.Repo,0)==null?L.T("Укажите адрес репозитория в формате owner/repo."):"GitHub  ·  "+(p.Repo.Trim()==""?Community.DefaultRepository:p.Repo); };
                status();
                repo.TextChanged+=delegate { status(); };
                y+=36;
                string[] names={L.T("Предложить функцию"),L.T("Сообщить об ошибке"),L.T("Обсуждения")};
                for(int i=0;i<names.Length;i++)
                {
                    int action=i;
                    Row(names[i],delegate {
                        string url=Community.Url(p.Repo,action);
                        if (url==null) { Alert(L.T("Укажите адрес репозитория в формате owner/repo.")); return; }
                        Open(url);
                    },i==0);
                }
            }

            void ExtensionPage()
            {
                Hint(L.T("Каталоги для просмотра. Установка из папки с manifest.json. Поддерживаются совместимые расширения Chromium, файлы XPI не запускаются."),3);
                Btn(page,"Chrome Web Store   ↗",0,y,291,41,delegate { Open("https://chromewebstore.google.com/category/extensions"); });
                Btn(page,"Firefox Add-ons   ↗",301,y,293,41,delegate { Open("https://addons.mozilla.org/firefox/extensions/"); });
                y+=52;
                Row(L.T("Установить из папки…"),Install,true);
                Hint(L.T("Оставьте папку на месте. Некоторые функции расширений, включая кнопки панели, могут быть недоступны."));
                if (b.reserve==null && b.tabs.All(t=>t.Controller==null))
                {
                    Tile show=null;
                    show=Row(L.T("Показать установленные расширения"),delegate {
                        show.Visible=false;
                        y-=49;
                        RequestExtensions();
                    });
                }
                else RequestExtensions();
            }

            void RequestExtensions()
            {
                var status=Caption(L.T("Загрузка…"),0,y,Wide,35,14,173);
                if (!b.testing) LoadExtensions(generation,status);
            }

            async void LoadExtensions(int token,Label status)
            {
                try
                {
                    var profile=await b.GetProfile();
                    var items=await profile.GetBrowserExtensionsAsync();
                    if (token!=generation || IsDisposed) return;
                    status.Text=items.Count==0?L.T("Расширений пока нет"):L.T("Расширения")+"   /   "+items.Count;
                    y+=40;
                    foreach(var item in items)
                    {
                        var ext=item;
                        Caption(ext.Name,2,y,290,40,15,229).AutoEllipsis=true;
                        Btn(page,ext.IsEnabled?L.T("Отключить"):L.T("Включить"),293,y,145,40,delegate { Manage(ext,false); });
                        Btn(page,L.T("Удалить"),446,y,145,40,delegate { Manage(ext,true); });
                        y+=48;
                    }
                }
                catch (Exception) { if (!status.IsDisposed) status.Text=L.T("Не удалось открыть менеджер. Обновите WebView2."); }
            }

            async void Manage(CoreWebView2BrowserExtension ext,bool remove)
            {
                if (remove && !Confirm(L.T("Удалить")+"  "+ext.Name+"?")) return;
                busy=true;
                try
                {
                    if (remove) await ext.RemoveAsync();
                    else await ext.EnableAsync(!ext.IsEnabled);
                }
                catch(Exception) { Alert(L.T("Операция не удалась.")); }
                finally { busy=false; ShowPage(Section.Extensions); }
            }

            async void Install()
            {
                using (var dialog=new OpenFileDialog {Filter="manifest.json|manifest.json",CheckFileExists=true})
                {
                    if (dialog.ShowDialog(this)!=DialogResult.OK) return;
                    if (!String.Equals(Path.GetFileName(dialog.FileName),"manifest.json",StringComparison.OrdinalIgnoreCase))
                    { Alert(L.T("Выберите manifest.json")); return; }
                    string folder=Path.GetDirectoryName(dialog.FileName);
                    if (!Confirm(L.T("Расширение может читать и менять данные сайтов. Продолжайте, только если доверяете источнику.")+
                        Environment.NewLine+folder)) return;
                    busy=true;
                    try
                    {
                        var profile=await b.GetProfile();
                        await profile.AddBrowserExtensionAsync(folder);
                    }
                    catch (Exception) { Alert(L.T("Проверьте папку и совместимость расширения с WebView2.")); }
                    finally { busy=false; ShowPage(Section.Extensions); }
                }
            }
        }
    }
}
