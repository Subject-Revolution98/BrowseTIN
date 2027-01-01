using System;
using System.Drawing;
using System.Globalization;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace BrowseTIN
{
    internal static class ThemeColors
    {
        internal static string Normalize(string raw,string fallback)
        {
            return raw!=null && Regex.IsMatch(raw,@"\A#[0-9a-fA-F]{6}\z")?raw.ToUpperInvariant():fallback;
        }
        internal static Color Parse(string text,string fallback)
        {
            string value=Normalize(text,fallback);
            int rgb=Int32.Parse(value.Substring(1),NumberStyles.AllowHexSpecifier,CultureInfo.InvariantCulture);
            return Color.FromArgb((rgb>>16)&255,(rgb>>8)&255,rgb&255);
        }
        internal static string Hex(Color value)
        {
            return "#"+value.R.ToString("X2")+value.G.ToString("X2")+value.B.ToString("X2");
        }
    }

    internal sealed partial class Browser
    {
        void ApplyTheme()
        {
            Art.SetTheme(prefs.AccentColor,prefs.SurfaceColor);
            BackColor=Art.Gray(4);
            if (address!=null) address.BackColor=Art.Gray(13);
            if (search!=null) search.BackColor=Art.Gray(21);
            DropBanner();
            Invalidate();
        }

        sealed partial class Studio
        {
            void ColorSettings()
            {
                y+=10;
                Caption(L.T("Цветовая тема"),3,y,Wide,30,19,244);
                y+=34;
                string[] accents={"#72E4CE","#A8B9FF","#FBB878","#FF96BA","#C4A2FF","#B8EA72"};
                string[] surfaces={"#192E55","#182663","#522A26","#511B3A","#382061","#203F28"};
                for(int i=0;i<accents.Length;i++)
                {
                    int n=i;
                    var chip=Put(page,new Button {BackColor=ThemeColors.Parse(accents[i],"#72E4CE"),ForeColor=Color.Black,
                        FlatStyle=FlatStyle.Flat,Cursor=Cursors.Hand,UseVisualStyleBackColor=false,
                        Text=p.AccentColor==accents[i] && p.SurfaceColor==surfaces[i]?"✓":"",
                        AccessibleName=L.T("Цветовая тема")+" "+(i+1)},3+i*99,y,90,34);
                    chip.FlatAppearance.BorderSize=0;
                    details.SetToolTip(chip,accents[i]+"  /  "+surfaces[i]);
                    chip.Click+=delegate{p.AccentColor=accents[n];p.SurfaceColor=surfaces[n];RefreshTheme();};
                }
                y+=46;
                AddColor(L.T("Акцент"),true);
                AddColor(L.T("Оттенок интерфейса"),false);
                Row(L.T("Вернуть стандартную тему"),delegate {
                    p.AccentColor="#72E4CE"; p.SurfaceColor="#192E55";
                    RefreshTheme();
                });
            }
            void AddColor(string name,bool accent)
            {
                Caption(name,3,y,286,39,15,221);
                string current=accent?p.AccentColor:p.SurfaceColor;
                var swatch=Put(page,new Panel {BackColor=ThemeColors.Parse(current,accent?"#72E4CE":"#192E55"),
                    BorderStyle=BorderStyle.FixedSingle},303,y+7,28,28);
                swatch.AccessibleName=name+" "+current;
                Btn(page,current??"#192E55",342,y+1,250,38,delegate {
                    using(var dialog=new ColorDialog {Color=ThemeColors.Parse(current,accent?"#72E4CE":"#192E55"),FullOpen=true})
                    {
                        if (dialog.ShowDialog(this)!=DialogResult.OK) return;
                        if (accent) p.AccentColor=ThemeColors.Hex(dialog.Color);
                        else p.SurfaceColor=ThemeColors.Hex(dialog.Color);
                        RefreshTheme();
                    }
                }).AccessibleName=name+" "+current;
                y+=49;
            }
            void RefreshTheme()
            {
                int scroll=-page.AutoScrollPosition.Y;
                b.ApplyTheme();
                BackColor=Art.Gray(15);
                b.Changed();
                ShowPage(current);
                page.AutoScrollPosition=new Point(0,scroll);
            }

            TextBox DraftField(string label,int height,int max)
            {
                Caption(label,3,y,Wide,25,15,226);
                y+=29;
                var control=Put(page,new TextBox {Multiline=height>42,BorderStyle=BorderStyle.FixedSingle,
                    BackColor=Art.Gray(25),ForeColor=Color.White,Font=new Font("Segoe UI",15*d,GraphicsUnit.Pixel),
                    AccessibleName=label,MaxLength=max,ScrollBars=height>42?ScrollBars.Vertical:ScrollBars.None},
                    0,y,Wide-4,height);
                y+=height+12;
                return control;
            }
            void ComposeFeedback(bool bug)
            {
                if (busy || IsDisposed) return;
                details.RemoveAll();
                page.SuspendLayout();
                while(page.Controls.Count>0) page.Controls[0].Dispose();
                page.AutoScrollPosition=Point.Empty;
                y=0;
                Caption(bug?L.T("Сообщить об ошибке"):L.T("Предложить функцию"),3,y,Wide,34,20,244);
                y+=39;
                Hint(L.T("Отправка на GitHub публичная: не вводите пароли, IP, историю и личные данные. Перед публикацией GitHub покажет заполненный черновик."),3);
                var title=DraftField(L.T("Тема"),34,120);
                var first=DraftField(bug?L.T("Как повторить ошибку?"):L.T("Что вы хотите сделать?"),95,600);
                var second=DraftField(bug?L.T("Что произошло и что ожидалось?"):L.T("Как должна работать функция?"),95,600);
                Row(L.T("Открыть заполненную форму GitHub"),delegate {
                    string url=Community.IssueDraft(p.Repo,bug,title.Text,first.Text,second.Text);
                    if (url==null)
                    {
                        Alert(L.T("Заполните три поля; если текст слишком длинный, скопируйте черновик и откройте пустую форму."));
                        return;
                    }
                    Open(url);
                },true);
                Row(L.T("Скопировать черновик"),delegate {
                    string draft=title.Text+"\r\n\r\n"+first.Text+"\r\n\r\n"+second.Text+
                        (bug?"\r\n\r\nBrowseTIN "+Program.ReleaseName:"");
                    try { Clipboard.SetText(draft); Alert(L.T("Черновик скопирован.")); }
                    catch (Exception) { Alert(L.T("Операция не удалась.")); }
                });
                Row(L.T("Открыть пустую форму GitHub"),delegate {
                    string url=Community.Url(p.Repo,bug?1:0);
                    if (url!=null) Open(url);
                    else Alert(L.T("Укажите адрес репозитория в формате owner/repo."));
                });
                Row(L.T("Назад"),delegate { ShowPage(Section.Feedback); });
                page.ResumeLayout(true);
                title.Focus();
            }
        }
    }
}
