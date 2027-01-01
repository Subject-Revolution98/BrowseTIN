using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;

namespace BrowseTIN
{
    internal sealed partial class Browser
    {
        readonly List<string> gridUndo=new List<string>();
        string GridState()
        {
            return String.Join("|",String.Join(",",prefs.HomeWidgets),String.Join(",",prefs.WideCards),
                prefs.WidgetRows.ToString(CultureInfo.InvariantCulture),prefs.WidgetColumns.ToString(CultureInfo.InvariantCulture),
                pinsFolded?"1":"0",pinOffset.ToString(CultureInfo.InvariantCulture));
        }
        void RememberGrid()
        {
            string state=GridState();
            if(gridUndo.Count==0 || gridUndo.Last()!=state)gridUndo.Add(state);
            if(gridUndo.Count>20)gridUndo.RemoveAt(0);
        }
        void ToggleWidth(string key)
        {
            if(prefs.LockWidgets || !prefs.HomeWidgets.Contains(key))return;
            RememberGrid();
            if(!prefs.WideCards.Remove(key))prefs.WideCards.Add(key);
            PinChanged(prefs.HomeWidgets.IndexOf(key));
            if(pinColumns==1 && prefs.WideCards.Contains(key))Notice(L.T("Для широкой карточки нужны две колонки."));
        }
        bool RestoreGrid(string state,bool remember)
        {
            if(String.IsNullOrEmpty(state) || state.Length>1024 || prefs.LockWidgets)return false;
            string[] f=state.Split('|');
            int rows,cols,offset;
            if(f.Length!=6 || !Int32.TryParse(f[2],out rows) || rows<0 || rows>3 ||
               !Int32.TryParse(f[3],out cols) || cols<0 || cols>4 ||
               !Int32.TryParse(f[5],out offset) || offset<0 || offset>19 ||
               (f[4]!="0" && f[4]!="1"))return false;
            var ids=f[0].Split(new[]{','},StringSplitOptions.RemoveEmptyEntries);
            var wide=f[1].Split(new[]{','},StringSplitOptions.RemoveEmptyEntries);
            if(ids.Concat(wide).Any(k=>!WidgetCatalog.Keys.Contains(k)))return false;
            if(remember)RememberGrid();
            prefs.HomeWidgets=ids.Distinct().ToList();prefs.WideCards=wide.Distinct().ToList();
            prefs.WidgetRows=rows;prefs.WidgetColumns=cols;
            prefs.Folded=pinsFolded=f[4]=="1";
            if(!active.Home)NewTab(null);
            PinChanged(offset);return true;
        }
        void UndoGrid()
        {
            if(prefs.LockWidgets){Notice(L.T("Зафиксировать порядок")+"   ✓");return;}
            while(gridUndo.Count>0)
            {
                string state=gridUndo.Last();
                gridUndo.RemoveAt(gridUndo.Count-1);
                if(state!=GridState() && RestoreGrid(state,false))return;
            }
        }
        string GridSlot(int i){return i==0?prefs.DeskOne:i==1?prefs.DeskTwo:prefs.DeskThree;}
        void SaveGrid(int i,string title)
        {
            if(!String.IsNullOrEmpty(GridSlot(i)) &&
                MessageBox.Show(this,L.T("Обновить сохранённую раскладку?"),title,MessageBoxButtons.YesNo,
                    MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
            string data=GridState();
            if(i==0)prefs.DeskOne=data;else if(i==1)prefs.DeskTwo=data;else prefs.DeskThree=data;
            Changed();Notice(title+"   ✓");
        }
        void GridMenu()
        {
            var menu=MenuBox();
            Option(menu,L.T("Виджеты на главной"),delegate{ConfigureWidgets(this,true);});
            Option(menu,L.T("Оформление"),delegate{StudioPage(Section.Appearance);});
            Option(menu,L.T("Зафиксировать порядок"),delegate{prefs.LockWidgets=!prefs.LockWidgets;Changed();Invalidate(true);},prefs.LockWidgets?"✓":"");
            if(!prefs.LockWidgets && gridUndo.Count!=0)Option(menu,L.T("Отменить изменение сетки"),UndoGrid,"Ctrl+Alt+Z");
            menu.Items.Add(new ToolStripSeparator());
            var names=new[]{L.T("Работа"),L.T("Отдых"),L.T("Учёба")};
            for(int i=0;i<3;i++)
            {
                int n=i;string title=names[i],state=GridSlot(n);
                if(!String.IsNullOrEmpty(state) && !prefs.LockWidgets)
                    Option(menu,title,delegate{if(!RestoreGrid(state,true))Notice(L.T("Не удалось открыть раскладку."));},state==GridState()?"✓":"");
                Option(menu,L.T("Сохранить")+"   ·   "+title,()=>SaveGrid(n,title));
            }
            menu.Show(this,new Point(Px(cx-134),Height-Px(57)),ToolStripDropDownDirection.AboveRight);
        }
    }
}
