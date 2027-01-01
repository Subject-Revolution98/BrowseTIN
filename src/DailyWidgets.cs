using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;
using System.Collections.Generic;

namespace BrowseTIN
{
    internal sealed partial class Browser
    {
        sealed class DayChart : Control
        {
            readonly float d;
            int minute=-1;
            public DayChart(float dpi)
            {
                d=dpi;DoubleBuffered=true;ResizeRedraw=true;
                Size=new Size((int)(268*d),(int)(166*d));Margin=Padding.Empty;
            }
            public void UpdateTime()
            {
                int value=(int)DateTime.Now.TimeOfDay.TotalMinutes;
                if(value==minute)return;
                minute=value;Invalidate();
            }
            protected override void OnPaint(PaintEventArgs e)
            {
                var g=e.Graphics;
                g.ScaleTransform(d,d);
                g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
                float fraction=minute/1440f;
                float span=Width/d;
                Art.Label(g,fraction.ToString("P1",L.Culture),0,0,span-2,42,30,243,true,"Segoe UI Semibold");
                Art.Label(g,DateTime.Now.ToString("dddd, d MMMM",L.Culture),0,42,span-2,22,14,176,true);
                for(int i=0;i<=48;i++)
                {
                    float portion=i/48f;
                    float h=(float)Math.Sin(Math.PI*portion)*42+8;
                    var color=portion>fraction?Art.Gray(54):Art.Blend(Color.FromArgb(122,162,255),Tail,portion);
                    Art.PaintBox(g,8+portion*(span-20),126-h,Math.Max(3,span/92f),h,1.6f,color,Color.Transparent);
                }
                Art.Label(g,"00:00",6,130,53,24,12,165);
                Art.Label(g,"12:00",span/2-24,130,47,24,12,165,true);
                Art.Label(g,"24:00",span-42,130,44,24,12,165);
            }
        }

        void AddTasks(FlowLayoutPanel card,List<Action> updates,bool pinned)
        {
            var list=new Panel {Size=new Size(Px(268),Px(166)),Margin=Padding.Empty,BackColor=card.BackColor};
            card.Controls.Add(list);
            var entry=new Input(32,14,scale) {Hint=L.T("Добавить задачу"),AccessibleName=L.T("Добавить задачу"),MaxLength=500};
            if(pinned){entry.Text=taskDraft;entry.TextChanged+=delegate{taskDraft=entry.Text;};}
            var add=WidgetButton("+",delegate { },true,36);
            entry.SetBounds(Px(12),Px(10),Px(204),entry.PreferredHeight);
            add.SetBounds(Px(230),0,Px(36),Px(36));add.AccessibleName=entry.Hint;
            list.Controls.Add(entry);list.Controls.Add(add);
            var rows=new FlowLayoutPanel {WrapContents=false,FlowDirection=FlowDirection.TopDown,AutoScroll=true};
            rows.SetBounds(0,Px(44),Px(268),Px(118));list.Controls.Add(rows);
            Action fit=delegate{
                int width=list.Width;
                entry.Width=Math.Max(1,width-Px(64));add.Left=width-Px(38);rows.Width=width;
                foreach(Control line in rows.Controls)line.Width=Math.Max(1,width-Px(26));
                list.Invalidate();
            };
            list.Resize+=delegate{fit();};
            list.Paint+=delegate(object s,PaintEventArgs e){
                e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;
                Art.PaintBox(e.Graphics,1,1,list.Width-Px(44),Px(35),Px(10),Art.Gray(32),Art.Gray(52));
            };
            string snapshot=null;
            bool raw=false;
            Action rebuild=null;
            Action<int,string> replace=delegate(int index,string value)
            {
                if(snapshot!=prefs.DashboardTasks){rebuild();return;}
                var lines=snapshot.Replace("\r","").Split('\n').ToList();
                if(index<0)lines.Insert(0,value);
                else if(value==null) lines.RemoveAt(index);
                else lines[index]=value;
                string result=String.Join("\r\n",lines).TrimEnd('\r','\n');
                if(result.Length>16000){Notice(L.T("Список заполнен"));return;}
                prefs.DashboardTasks=result;Changed();rebuild();
                if(index<0){entry.Clear();entry.Focus();}
            };
            rebuild=delegate {
                if(snapshot==prefs.DashboardTasks)return;
                snapshot=prefs.DashboardTasks;
                rows.SuspendLayout();
                while(rows.Controls.Count>0)rows.Controls[0].Dispose();
                string[] lines=snapshot.Replace("\r","").Split('\n');
                if(raw || lines.Length>80)
                {
                    // Existing long lists stay editable without creating thousands of controls.
                    var editor=WidgetInput(snapshot,true);editor.Width=Px(250);
                    editor.TextChanged+=delegate{snapshot=prefs.DashboardTasks=editor.Text;Changed();};
                    rows.Controls.Add(editor);
                }
                else for(int i=0;i<lines.Length;i++)
                {
                    int index=i; string str=lines[i];
                    if(String.IsNullOrWhiteSpace(str))continue;
                    bool done=str.StartsWith("✓ ",StringComparison.Ordinal);
                    var row=new Panel {Size=new Size(Px(244),Px(36)),Margin=Padding.Empty};
                    var check=new CheckBox {Text=done?str.Substring(2):str,Checked=done,AutoEllipsis=true,UseMnemonic=false,
                        ForeColor=done?Tail:Color.White,Dock=DockStyle.Fill,Cursor=Cursors.Hand};
                    var remove=WidgetButton("×",()=>replace(index,null),false,30);
                    remove.Dock=DockStyle.Right;remove.AccessibleName=L.T("Удалить");
                    check.CheckedChanged+=delegate{replace(index,done?str.Substring(2):"✓ "+str);};
                    row.Controls.Add(check);row.Controls.Add(remove);rows.Controls.Add(row);
                }
                if(rows.Controls.Count==0)
                {
                    var hint=WidgetLabel(L.T("Новая задача по Enter"));
                    hint.ForeColor=Art.Gray(168);rows.Controls.Add(hint);
                }
                fit();rows.ResumeLayout(true);
            };
            add.Click+=delegate{if(entry.Text.Trim().Length>0)replace(-1,entry.Text.Trim());else entry.Focus();};
            entry.KeyDown+=delegate(object s,KeyEventArgs e){if(e.KeyCode==Keys.Enter){e.SuppressKeyPress=true;add.PerformClick();}};
            var edit=new ContextMenuStrip {ShowImageMargin=false,BackColor=Art.Gray(24),ForeColor=Color.White,
                Renderer=new ToolStripProfessionalRenderer(new Palette())};
            var mode=edit.Items.Add(L.T("Редактировать список"));
            mode.Click+=delegate{raw=!raw;snapshot=null;rebuild();mode.Text=L.T(raw?"Готово":"Редактировать список");};
            rows.ContextMenuStrip=edit;list.Disposed+=delegate{edit.Dispose();};
            updates.Add(rebuild);rebuild();
        }
    }
}
