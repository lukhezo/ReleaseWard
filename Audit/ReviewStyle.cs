using System.Drawing;
using System.Windows.Forms;

namespace BeautifyCode;

internal static class ReviewStyle
{
    static readonly Color Canvas = Color.FromArgb(17,22,25);
    static readonly Color Surface = Color.FromArgb(26,34,39);
    static readonly Color Divider = Color.FromArgb(56,70,78);
    static readonly Color Ink = Color.FromArgb(240,245,243);
    static readonly Color Muted = Color.FromArgb(186,202,199);
    static readonly Color Accent = Color.FromArgb(163,235,207);
    static readonly Color OnAccent = Color.FromArgb(19,40,31);
    static readonly Font Body = new Font("Segoe UI",10f);
    static readonly Font Heading = new Font("Segoe UI Semibold",18f);
    static readonly Font Semibold = new Font("Segoe UI Semibold",10f);

    static readonly Icon BrandIcon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
    internal static void Apply(Form form,string heading,Button primary=null)
    {
        form.Icon=BrandIcon;
        form.ShowInTaskbar=form.StartPosition!=FormStartPosition.CenterParent;
        form.SuspendLayout();
        form.Font=Body;
        form.BackColor=Canvas;
        form.ForeColor=Ink;
        form.Padding=new Padding(18,12,18,12);
        foreach(Control control in form.Controls) Style(control,primary);
        var title=new Label{Text=heading,Font=Heading,Dock=DockStyle.Top,Height=45};
        var brand=new Label{Text="BeautifyCode",Font=Semibold,ForeColor=Accent,Dock=DockStyle.Top,Height=22};
        form.Controls.Add(title);
        form.Controls.Add(brand);
        form.ResumeLayout(true);
    }

    static void Style(Control control,Button primary)
    {
        if(control is DataGridView grid)
        {
            grid.BorderStyle=BorderStyle.None;
            grid.BackgroundColor=Surface;
            grid.EnableHeadersVisualStyles=false;
            grid.RowHeadersVisible=false;
            grid.CellBorderStyle=DataGridViewCellBorderStyle.SingleHorizontal;
            grid.ColumnHeadersBorderStyle=DataGridViewHeaderBorderStyle.None;
            grid.GridColor=Divider;
            grid.ColumnHeadersHeightSizeMode=DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
            grid.ColumnHeadersHeight=36;
            grid.RowTemplate.Height=34;
            grid.ColumnHeadersDefaultCellStyle=new DataGridViewCellStyle{
                BackColor=Canvas,ForeColor=Muted,Font=Semibold,Padding=new Padding(5,0,5,0),
                SelectionBackColor=Canvas,SelectionForeColor=Ink};
            grid.DefaultCellStyle=new DataGridViewCellStyle{BackColor=Surface,ForeColor=Ink,Font=Body,
                Padding=new Padding(5,2,5,2),SelectionBackColor=Accent,SelectionForeColor=OnAccent};
        }
        else if(control is FlowLayoutPanel bar)
        {
            bar.Padding=new Padding(0,4,0,8);
            foreach(Control item in bar.Controls) Style(item,primary);
        }
        else if(control is Button button)
        {
            button.FlatStyle=FlatStyle.Flat;
            button.UseVisualStyleBackColor=false;
            button.BackColor=button==primary?Accent:Surface;
            button.ForeColor=button==primary?OnAccent:Ink;
            button.FlatAppearance.BorderColor=button==primary?Accent:Divider;
            button.Padding=new Padding(8,4,8,4);
            button.Margin=new Padding(0,2,6,2);
            button.AutoSize=true;
        }
        else if(control is TextBox input)
        {
            input.BorderStyle=BorderStyle.FixedSingle;
            input.BackColor=Surface;
            input.ForeColor=Ink;
        }
        else if(control is Label label)
        {
            label.ForeColor=Muted;
            label.Padding=new Padding(0,8,0,3);
        }
    }
}
