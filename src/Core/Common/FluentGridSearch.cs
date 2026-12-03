using System;
using System.Linq;
using System.Windows.Forms;
using System.Drawing;

namespace PBCord
{
    internal static class FluentGridSearch
    {
        internal static void Attach(Control parent)
        {
            foreach(Control child in parent.Controls.Cast<Control>().ToArray())
            {
                if(child is DataGridView grid && grid.Columns.Count==4 && grid.Columns[1].HeaderText=="Модель")
                {
                    var bounds=grid.Bounds;
                    var search=new TextBox { Location=bounds.Location, Width=bounds.Width, Anchor=grid.Anchor, AccessibleName="Поиск модели или раздела" };
                    var hint=new Label { Text="Поиск модели или раздела", AutoSize=true, Location=new Point(bounds.Left,bounds.Top) };
                    search.Top=hint.Bottom+4;
                    int shift=search.Bottom+6-bounds.Top;
                    foreach(Control other in parent.Controls.Cast<Control>().ToArray())
                        if(other!=grid && other.Top>=bounds.Bottom) other.Top+=shift;
                    grid.Top+=shift;
                    parent.Height+=shift;
                    parent.Controls.Add(hint); parent.Controls.Add(search);
                    search.TextChanged+=(s,e)=>
                    {
                        if(!grid.EndEdit()) return;
                        grid.CurrentCell=null;
                        string q=search.Text.Trim();
                        foreach(DataGridViewRow row in grid.Rows)
                        {
                            if(row.IsNewRow) continue;
                            string name=Convert.ToString(row.Cells[1].Value);
                            string section=Convert.ToString(row.Cells[2].Value);
                            row.Visible=q.Length==0 || name.IndexOf(q,StringComparison.CurrentCultureIgnoreCase)>=0 || section.IndexOf(q,StringComparison.CurrentCultureIgnoreCase)>=0;
                        }
                    };
                }
                else if(!(child is DataGridView || child is ComboBox || child is NumericUpDown || child is TextBoxBase))
                    Attach(child);
            }
        }
    }
}
