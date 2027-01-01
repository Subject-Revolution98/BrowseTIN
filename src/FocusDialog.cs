using System;
using System.Drawing;
using System.Globalization;
using System.Windows.Forms;

namespace BrowseTIN
{
    internal sealed partial class Browser
    {
        internal static bool TryDuration(string input,out int seconds)
        {
            seconds=0;
            string[] parts=(input??"").Trim().Split(':');
            int minutes,extra=0;
            if (parts.Length>2 || !Int32.TryParse(parts[0],NumberStyles.None,CultureInfo.InvariantCulture,out minutes) ||
                minutes>180 || minutes<0) return false;
            if (parts.Length==2 && (parts[1].Length!=2 ||
                !Int32.TryParse(parts[1],NumberStyles.None,CultureInfo.InvariantCulture,out extra) || extra>59)) return false;
            int total=minutes*60+extra;
            if (total<1 || total>10800) return false;
            seconds=total;
            return true;
        }

        static string DurationText(int seconds)
        {
            return (seconds/60).ToString("00",CultureInfo.InvariantCulture)+":"+
                (seconds%60).ToString("00",CultureInfo.InvariantCulture);
        }

        int Duration { get { return prefs.FocusMinutes*60+prefs.FocusRemainder; } }

        void SetDuration(int seconds)
        {
            if (seconds<1 || seconds>10800) return;
            if (Duration==seconds) { if (timerCompleted) ResetFocus(); return; }
            prefs.FocusMinutes=seconds/60;
            prefs.FocusRemainder=seconds%60;
            ResetFocus();
            Changed();
            Flush();
        }

        void EditDuration(Form owner)
        {
            using (var dialog=new FocusDialog(this))
                if (dialog.ShowDialog(owner)==DialogResult.OK) SetDuration(dialog.Seconds);
        }

        sealed class FocusDialog : Form
        {
            readonly float d;
            readonly Input field;
            readonly Label hint;
            readonly Tile save;
            readonly Tile[] shortcuts=new Tile[5];
            readonly int[] minutes={5,15,25,45,60};
            readonly int original;
            readonly bool activeTimer;
            int P(float n) { return (int)Math.Round(n*d); }
            public int Seconds { get; private set; }

            T Put<T>(T control,int x,int y,int w,int h) where T:Control
            {
                control.SetBounds(P(x),P(y),P(w),P(h));
                Controls.Add(control);
                return control;
            }
            Tile ButtonAt(string label,int x,int top,int width,int height,Action click,bool primary=false)
            {
                var tile=Put(new Tile {Text=label, AccessibleName=label, Dpi=d, Bright=primary, CenterText=true},
                    x,top,width,height);
                tile.Click+=delegate { click(); };
                return tile;
            }
            public FocusDialog(Browser b)
            {
                d=b.scale;
                original=b.Duration;
                activeTimer=b.running || b.remaining!=0;
                Text=L.T("Таймер фокусировки");
                BackColor=Art.Gray(17);
                ForeColor=Color.White;
                FormBorderStyle=FormBorderStyle.None;
                StartPosition=FormStartPosition.CenterParent;
                ShowInTaskbar=false;
                AutoScaleMode=AutoScaleMode.None;
                DoubleBuffered=true;
                ClientSize=new Size(P(420),P(324));
                Put(new Label { Text=Text,TextAlign=ContentAlignment.MiddleLeft,
                    Font=new Font("Segoe UI Semibold",19*d,GraphicsUnit.Pixel)},20,14,344,36);
                var close=ButtonAt("×",366,15,34,34,Close);
                close.AccessibleName=L.T("Закрыть");
                ButtonAt("−",20,68,55,55,delegate { Step(-1); }).AccessibleName=L.T("Минус минута");
                ButtonAt("+",345,68,55,55,delegate { Step(1); }).AccessibleName=L.T("Плюс минута");
                field=Put(new Input(30,33,d) { AccessibleName=L.T("Изменить время"),
                    MaxLength=6,TextAlign=HorizontalAlignment.Center,
                    Font=new Font("Consolas",34*d,GraphicsUnit.Pixel),Text=DurationText(original) },95,75,230,43);
                for(int n=0;n<minutes.Length;n++)
                {
                    int i=n;
                    shortcuts[i]=ButtonAt(DurationText(minutes[i]*60),20+i*77,141,72,39,
                        delegate { Value(minutes[i]*60); });
                }
                hint=Put(new Label { TextAlign=ContentAlignment.MiddleCenter,Font=new Font("Segoe UI",14*d,GraphicsUnit.Pixel) },
                    16,186,388,61);
                var cancel=ButtonAt(L.T("Отмена"),20,260,150,43,Close);
                cancel.DialogResult=DialogResult.Cancel;
                save=ButtonAt(L.T("Сохранить"),180,260,220,43,delegate {
                    if (ValidateInput()) DialogResult=DialogResult.OK;
                },true);
                AcceptButton=save;
                CancelButton=cancel;
                field.TextChanged+=delegate { ValidateInput(); };
                field.KeyDown+=delegate(object sender,KeyEventArgs e) {
                    if (e.KeyCode!=Keys.Up && e.KeyCode!=Keys.Down) return;
                    e.SuppressKeyPress=true;
                    Step(e.KeyCode==Keys.Up?1:-1);
                };
                Shown+=delegate { field.Focus(); field.SelectAll(); };
                ValidateInput();
            }

            void Step(int direction)
            {
                int current;
                if (!TryDuration(field.Text,out current)) current=original;
                Value(Math.Max(1,Math.Min(10800,current+60*direction)));
            }
            void Value(int value)
            {
                field.Text=DurationText(value);
                field.Focus();
                field.SelectAll();
            }
            bool ValidateInput()
            {
                int result;
                bool valid=TryDuration(field.Text,out result);
                Seconds=result;
                save.Enabled=valid;
                hint.ForeColor=valid?Art.Gray(185):Tail;
                hint.Text=!valid?L.T("Введите время от 00:01 до 180:00."):
                    activeTimer && result!=original?L.T("Смена времени остановит текущий отсчёт."):
                    L.T("Введите минуты или ММ:СС, например 7 или 07:30.");
                for (int i=0;i<minutes.Length;i++)
                {
                    shortcuts[i].Selected=valid && minutes[i]*60==result;
                    shortcuts[i].Invalidate();
                }
                return valid;
            }
            protected override void OnPaint(PaintEventArgs e)
            {
                base.OnPaint(e);
                var g=e.Graphics;
                g.ScaleTransform(d,d);
                g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                Art.Box(g,0,0,419,323,0,-1,73);
                Art.Box(g,84,64,252,63,10,30,88);
            }
        }
    }
}
