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
        public static readonly string DefaultRepository="Subject-Revolution98/BrowseTIN";
        public static string Url(string value,int action)
        {
            string repo=String.IsNullOrWhiteSpace(value)?DefaultRepository:value.Trim();
            const string prefix="https://github.com/";
            if (repo.StartsWith(prefix,StringComparison.OrdinalIgnoreCase))
            {
                string[] pieces=repo.Substring(prefix.Length).Trim('/').Split('/');
                if (pieces.Length>=2) repo=pieces[0]+"/"+pieces[1];
            }
            if (!Regex.IsMatch(repo,@"\A[A-Za-z0-9][A-Za-z0-9-]{0,38}/[A-Za-z0-9_.-]{1,100}\z") ||
                repo.EndsWith("/.") || repo.EndsWith("/..")) return null;
            return "https://github.com/"+repo+(action==2 ? "/discussions" :
                "/issues/new?template="+(action==0?"feature":"bug")+".yml");
        }
        public static string IssueDraft(string value,bool bug,string title,string first,string second)
        {
            string url=Url(value,bug?1:0);
            if (url==null || String.IsNullOrWhiteSpace(title) || String.IsNullOrWhiteSpace(first) ||
                String.IsNullOrWhiteSpace(second)) return null;
            url+="&title="+Uri.EscapeDataString(title.Trim());
            if (bug)
            {
                url+="&version="+Uri.EscapeDataString("BrowseTIN "+Program.ReleaseName);
                url+="&steps="+Uri.EscapeDataString(first.Trim())+"&result="+Uri.EscapeDataString(second.Trim());
            }
            else url+="&use="+Uri.EscapeDataString(first.Trim())+"&idea="+Uri.EscapeDataString(second.Trim());
            return url.Length<=7000?url:null;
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
                list.ItemHeight=P(54);
                list.DrawItem+=delegate(object sender,DrawItemEventArgs e) {
                    if (e.Index<0 || e.Index>=list.Items.Count) return;
                    bool on=(e.State & DrawItemState.Selected)!=0;
                    using(var bg=new SolidBrush(Art.Gray(on?44:25))) e.Graphics.FillRectangle(bg,e.Bounds);
                    if (on) using (var ink=new SolidBrush(Art.Accent))
                        e.Graphics.FillRectangle(ink,e.Bounds.X,e.Bounds.Y+P(6),P(3),e.Bounds.Height-P(12));
                    var rect=new Rectangle(e.Bounds.X+P(12),e.Bounds.Y+P(5),e.Bounds.Width-P(21),P(23));
                    var note=list.Items[e.Index] as Note;
                    TextRenderer.DrawText(e.Graphics,(note.Pinned?"★  ":"")+note.ToString(),list.Font,rect,Art.Gray(on?250:215),
                        TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine);
                    string body=(note.Body??"").Trim();
                    int newline=body.IndexOfAny(new[]{'\r','\n'});
                    string preview=newline>=0?body.Substring(newline).Trim():body;
                    preview=preview.Replace('\r',' ').Replace('\n',' ');
                    rect.Y+=P(23);
                    TextRenderer.DrawText(e.Graphics,preview.Length==0?L.T("Пустая заметка"):preview,list.Font,rect,Art.Gray(149),
                        TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine);
                };
                var padding=Put(page,new Panel {BackColor=Art.Gray(26)},189,0,405,397);
                var heading=Put(padding,new Label { ForeColor=Art.Gray(245),AutoEllipsis=true,
                    Font=new Font("Segoe UI Semibold",17*d,GraphicsUnit.Pixel),TextAlign=ContentAlignment.MiddleLeft },16,10,373,31);
                Put(padding,new Panel {BackColor=Art.Gray(66)},16,46,373,1);
                var editor=Put(padding,new TextBox { Multiline=true,AcceptsReturn=true,MaxLength=64000,
                    BackColor=Art.Gray(26),ForeColor=Color.White,BorderStyle=BorderStyle.None,
                    Font=new Font("Segoe UI",16*d,GraphicsUnit.Pixel),ScrollBars=ScrollBars.Vertical,
                    AccessibleName=L.T("Текст заметки") },16,59,373,301);
                var stats=Put(padding,new Label {ForeColor=Art.Gray(160),TextAlign=ContentAlignment.MiddleRight},16,367,373,23);
                Note selected=null;
                Action noteStatus=delegate {
                    heading.Text=String.IsNullOrWhiteSpace(editor.Text)?L.T("Новая заметка"):
                        new Note{Body=editor.Text}.ToString();
                    stats.Text=(selected==null || selected.ModifiedUtc==DateTime.MinValue?"":selected.ModifiedUtc.ToLocalTime().ToString("dd MMM HH:mm",L.Culture)+"   |   ")+editor.TextLength.ToString()+"  /  "+WidgetCatalog.WordCount(editor.Text).ToString()+" "+L.T("слов");
                };
                bool syncing=false;
                Tile pin=null,export=null;
                var add=Btn(page,"+  "+L.T("Новая заметка"),0,409,178,40,delegate {});
                var insert=Btn(page,L.T("Вставить адрес страницы"),189,409,270,40,delegate {
                    if (!editor.Enabled || !Address.IsWeb(b.active.Url)) return;
                    editor.SelectedText=b.active.Url;
                    editor.Focus();
                });
                var remove=Btn(page,L.T("Удалить"),466,409,128,40,delegate {});
                Caption(L.T("Автосохранение   ·   Windows DPAPI"),0,456,245,28,13,153);
                Action select=delegate {
                    if (syncing) return;
                    selected=list.SelectedItem as Note;
                    editor.Enabled=remove.Enabled=selected!=null;
                    pin.Enabled=export.Enabled=selected!=null;
                    pin.Text=selected!=null && selected.Pinned?L.T("Открепить"):L.T("Закрепить");
                    insert.Enabled=selected!=null && Address.IsWeb(b.active.Url);
                    syncing=true;
                    editor.Text=selected==null?"":selected.Body;
                    noteStatus();
                    syncing=false;
                };
                Action refresh=delegate {
                    syncing=true;
                    Note previous=selected;
                    list.BeginUpdate();
                    list.Items.Clear();
                    foreach(var note in p.Notes.OrderByDescending(n=>n.Pinned))
                        if (note.Body.IndexOf(find.Text,StringComparison.CurrentCultureIgnoreCase)>=0)
                            list.Items.Add(note);
                    if (list.Items.Count>0)
                    {
                        int prior=previous==null?-1:list.Items.IndexOf(previous);
                        list.SelectedIndex=prior>=0?prior:0;
                    }
                    list.EndUpdate();
                    syncing=false;
                    select();
                };
                add.Click+=delegate {
                    find.Clear();
                    p.Notes.Insert(0,new Note {Body="",ModifiedUtc=DateTime.UtcNow});
                    selected=p.Notes[0];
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
                    selected.ModifiedUtc=DateTime.UtcNow;
                    noteStatus();
                    if (before!=selected.ToString() && list.SelectedIndex>=0)
                    {
                        syncing=true;
                        list.Items[list.SelectedIndex]=selected;
                        syncing=false;
                    }
                    list.Invalidate();
                    b.Changed();
                };
                pin=Btn(page,L.T("Закрепить"),256,453,157,35,delegate {
                    if(selected==null) return;
                    selected.Pinned=!selected.Pinned; b.Changed(); refresh();
                });
                export=Btn(page,L.T("Экспорт TXT"),421,453,173,35,delegate {
                    if(selected==null) return;
                    using(var dialog=new SaveFileDialog {Filter="Text|*.txt",DefaultExt="txt",FileName="BrowseTIN-note.txt",OverwritePrompt=true})
                    {
                        if(dialog.ShowDialog(this)!=DialogResult.OK) return;
                        try { Preferences.WriteSafely(dialog.FileName,System.Text.Encoding.UTF8.GetBytes(selected.Body)); }
                        catch(Exception) { Alert(L.T("Не удалось сохранить заметку.")); }
                    }
                });
                refresh();
                if (p.Notes.Count==0) add.Select();
                else editor.Select();
            }

            void Feedback()
            {
                Hint(L.T("Отправка на GitHub публичная: не вводите пароли, IP, историю и личные данные. Перед публикацией GitHub покажет заполненный черновик."),3);
                Field("GitHub   /   owner/repo",String.IsNullOrWhiteSpace(p.Repo)?Community.DefaultRepository:p.Repo,140,v=>p.Repo=v);
                Row(L.T("Предложить функцию"),delegate { ComposeFeedback(false); },true);
                Row(L.T("Сообщить об ошибке"),delegate { ComposeFeedback(true); });
                Row(L.T("Обсуждения"),delegate {
                    string url=Community.Url(p.Repo,2);
                    if (url==null) { Alert(L.T("Укажите адрес репозитория в формате owner/repo.")); return; }
                    Open(url);
                });
                Row("GitHub Releases",delegate {
                    string url=Community.Url(p.Repo,2);
                    if (url!=null) Open(url.Substring(0,url.Length-"/discussions".Length)+"/releases");
                });
            }

            void ExtensionPage()
            {
                if(b.privateSession)
                {
                    Hint(L.T("Расширения отключены в приватном окне."),2);
                    return;
                }
                Hint(L.T("WebView2: совместимые распакованные расширения Chromium. Магазин нужен для просмотра, не для прямой установки. CRX/XPI напрямую не поддерживаются."),3);
                Btn(page,"Chrome Web Store   ↗",0,y,291,41,delegate { Open("https://chromewebstore.google.com/category/extensions"); });
                Btn(page,"Microsoft Edge Add-ons   ↗",301,y,293,41,delegate { Open("https://microsoftedge.microsoft.com/addons/"); });
                y+=52;
                Row(L.T("Установить из папки…"),Install,true);
                Row(L.T("Выбрать файл manifest.json"),InstallManifest);
                Row(L.T("Установить ZIP расширения"),InstallZip);
                Row(L.T("Из установленных в Chrome или Edge"),InstallExisting);
                Hint(L.T("Выберите папку конкретной версии с manifest.json. Установленные Chrome и Edge расширения можно выбрать из списка. Не все API и кнопки расширений доступны в WebView2."),4);
                Hint(L.T("Расширения копируются в профиль BrowseTIN. Обновления расширений производятся вручную."),2);
                Hint("WebView2   ·   "+RuntimeVersion(),1);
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

            static string RuntimeVersion()
            {
                try { PrepareLoader(); return CoreWebView2Environment.GetAvailableBrowserVersionString(); }
                catch { return L.T("Не удалось определить версию"); }
            }

            static string ExtensionError(Exception ex)
            {
                uint code=unchecked((uint)ex.HResult);
                string note;
                if (code==0x80070032u)
                    note=L.T("WebView2 не разрешил расширения в этом окружении. Закройте другие экземпляры BrowseTIN и попробуйте отдельный тестовый профиль.");
                else if (ex is NotImplementedException || code==0x80004001u)
                    note=L.T("Не поддерживается текущим WebView2 Runtime. Обновите Runtime и повторите.");
                else if (ex is FileNotFoundException || code==0x80070002u)
                    note=L.T("Файл manifest.json не найден или несовместим.");
                else if (code==0x80070005u)
                    note=L.T("Нет доступа к папке расширения. Проверьте права и имена файлов.");
                else if (code==0x8007139Fu)
                    note=L.T("Конфликт настроек профиля WebView2. Закройте BrowseTIN и откройте снова.");
                else note=L.T("Не удалось установить или открыть расширение. Проверьте совместимость и Runtime.");
                string detail=new string((ex.Message??"").Where(c=>!Char.IsControl(c)).Take(320).ToArray());
                return note+"\r\n"+detail+"\r\nHRESULT 0x"+code.ToString("X8")+"  ·  WebView2 "+RuntimeVersion();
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
                catch (Exception ex) { if (!status.IsDisposed && token==generation) { status.Text=ExtensionError(ex).Replace("\r\n","  ·  "); status.AutoEllipsis=true; details.SetToolTip(status,ExtensionError(ex)); } }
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
                catch(Exception ex) { Alert(ExtensionError(ex)); }
                finally { busy=false; ShowPage(Section.Extensions); }
            }

            async void Install()
            {
                using (var dialog=new FolderBrowserDialog { Description=L.T("Выберите папку расширения с manifest.json"),ShowNewFolderButton=false })
                    if (dialog.ShowDialog(this)==DialogResult.OK) await InstallFolder(dialog.SelectedPath);
            }

            sealed class InstalledExtension
            {
                internal string Label,Folder;
                public override string ToString() { return Label; }
            }
            static System.Collections.Generic.List<InstalledExtension> FindInstalledExtensions()
            {
                // Only enumerate known extension directories after the user chooses this action.
                string local=Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
                string[] roots={Path.Combine(local,@"Google\Chrome\User Data"),Path.Combine(local,@"Microsoft\Edge\User Data"),Path.Combine(local,@"BraveSoftware\Brave-Browser\User Data")};
                string[] names={"Chrome","Edge","Brave"};
                var choices=new System.Collections.Generic.List<InstalledExtension>();
                for(int browser=0;browser<roots.Length;browser++)
                {
                    try
                    {
                        if(!Directory.Exists(roots[browser])) continue;
                        foreach(string profile in Directory.GetDirectories(roots[browser]).Take(40))
                        {
                            string extensions=Path.Combine(profile,"Extensions");
                            if(!Directory.Exists(extensions)) continue;
                            foreach(string id in Directory.GetDirectories(extensions).Take(200))
                            {
                                foreach(string folder in Directory.GetDirectories(id).OrderByDescending(x=>Directory.GetLastWriteTimeUtc(x)).Take(1))
                                {
                                    try
                                    {
                                        var entry=ExtensionManifest.Read(folder);
                                        choices.Add(new InstalledExtension{Folder=folder,Label=names[browser]+"  /  "+
                                            Path.GetFileName(profile)+"  ·  "+entry.Name+"  v"+entry.Version});
                                    }
                                    catch(Exception) { }
                                    if(choices.Count>=400) break;
                                }
                                if(choices.Count>=400) break;
                            }
                            if(choices.Count>=400) break;
                        }
                    }
                    catch(Exception) { }
                }
                return choices;
            }
            async void InstallExisting()
            {
                if(busy) return;
                System.Collections.Generic.List<InstalledExtension> choices;
                busy=true;
                try { choices=await System.Threading.Tasks.Task.Run(()=>FindInstalledExtensions()); }
                catch(Exception ex) { if(!IsDisposed) Alert(ExtensionError(ex)); return; }
                finally { busy=false; }
                if(IsDisposed) return;
                if(choices.Count==0) { Alert(L.T("Совместимые папки установленных расширений не найдены.")); return; }
                using(var dialog=new Form {Text=L.T("Из установленных в Chrome или Edge"),StartPosition=FormStartPosition.CenterParent,
                    ClientSize=new Size(P(560),P(350)),BackColor=Art.Gray(20),ForeColor=Color.White,
                    FormBorderStyle=FormBorderStyle.FixedDialog,AutoScaleMode=AutoScaleMode.None,MaximizeBox=false,MinimizeBox=false,ShowInTaskbar=false})
                {
                    var list=new ListBox {Dock=DockStyle.Fill,BackColor=Art.Gray(26),ForeColor=Color.White,IntegralHeight=false,HorizontalScrollbar=true};
                    foreach(var item in choices.OrderBy(x=>x.Label)) list.Items.Add(item);
                    list.SelectedIndex=0;
                    var bottom=new FlowLayoutPanel {Dock=DockStyle.Bottom,Height=P(48),Padding=new Padding(P(6))};
                    var ok=new Button {Text=L.T("Установить из папки…"),AutoSize=true,DialogResult=DialogResult.OK};
                    var cancel=new Button {Text=L.T("Отмена"),AutoSize=true,DialogResult=DialogResult.Cancel};
                    bottom.Controls.Add(ok);bottom.Controls.Add(cancel);
                    dialog.Controls.Add(list);dialog.Controls.Add(bottom);dialog.AcceptButton=ok;dialog.CancelButton=cancel;
                    if(dialog.ShowDialog(this)!=DialogResult.OK) return;
                    var chosen=list.SelectedItem as InstalledExtension;
                    if(chosen!=null) await InstallFolder(chosen.Folder);
                }
            }

            async void InstallManifest()
            {
                using (var dialog=new OpenFileDialog {Filter="manifest.json|manifest.json",CheckFileExists=true})
                {
                    if (dialog.ShowDialog(this)!=DialogResult.OK) return;
                    if (!String.Equals(Path.GetFileName(dialog.FileName),"manifest.json",StringComparison.OrdinalIgnoreCase))
                    { Alert(L.T("Выберите manifest.json")); return; }
                    await InstallFolder(Path.GetDirectoryName(dialog.FileName));
                }
            }

            async void InstallZip()
            {
                if(busy) return;
                using(var dialog=new OpenFileDialog {Filter="ZIP unpacked extension|*.zip",CheckFileExists=true})
                {
                    if(dialog.ShowDialog(this)!=DialogResult.OK) return;
                    busy=true;
                    ExtensionArchive archive=null;
                    try
                    {
                        archive=await System.Threading.Tasks.Task.Run(()=>ExtensionArchive.Open(dialog.FileName,b.root));
                        busy=false;
                        if(!IsDisposed) await InstallFolder(archive.Folder);
                    }
                    catch(Exception ex) { if(!IsDisposed) Alert(ExtensionError(ex)); }
                    finally { busy=false; if(archive!=null) archive.Dispose(); }
                }
            }

            async System.Threading.Tasks.Task InstallFolder(string folder)
            {
                if (busy) return;
                ExtensionManifest manifest;
                try { manifest=ExtensionManifest.Read(folder); }
                catch (Exception ex) { Alert(L.T("Нужна папка распакованного расширения с корректным manifest.json.")+"  "+ex.GetType().Name); return; }
                string preview=manifest.Name+"  v"+manifest.Version+"   ·   MV"+manifest.ManifestVersion+
                    Environment.NewLine+folder+Environment.NewLine+
                    L.T("Заявленные разрешения")+": "+String.Join(", ",manifest.Permissions.Take(12));
                if(manifest.Permissions.Length>12) preview+=" … ("+manifest.Permissions.Length+")";
                if (!Confirm(preview+Environment.NewLine+L.T("Расширения копируются в профиль BrowseTIN. Обновления расширений производятся вручную.")+Environment.NewLine+L.T("Расширение может читать и менять данные сайтов. Продолжайте, только если доверяете источнику."))) return;
                busy=true;
                try
                {
                    string snapshot=await System.Threading.Tasks.Task.Run(()=>ExtensionStore.Snapshot(folder,b.root));
                    if(IsDisposed || b.closing) return;
                    var profile=await b.GetProfile();
                    var added=await profile.AddBrowserExtensionAsync(snapshot);
                    Alert(L.T("Расширение установлено")+": "+added.Name+"   ·   "+added.Id);
                }
                catch (Exception ex) { Alert(ExtensionError(ex)); }
                finally { busy=false; if (!IsDisposed) ShowPage(Section.Extensions); }
            }
        }
    }
}
