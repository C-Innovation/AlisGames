using System.Linq;
using Avalonia.Controls;
using Avalonia.Layout;

namespace AlisGames;

// Keep the same visual parents during resize, including while dragging a piece.
internal static class GameLayout
{
    public static void Adapt(BasePage page,Grid grid)
    {
        var rows=grid.Children.Select(c=>(Control:c,Row:Grid.GetRow(c),Alignment:c.VerticalAlignment)).ToArray();
        if(System.OperatingSystem.IsAndroid()) return;
        grid.ColumnDefinitions=new ColumnDefinitions("*,*");
        grid.MaxWidth=800;
        grid.MaxHeight=1000;
        foreach(var child in grid.Children) Grid.SetColumnSpan(child,2);
        double gap=grid.RowSpacing;
        int mode=0;
        page.SizeChanged+=(_,e)=>{
            var size=e.NewSize;
            bool desktop=size.Width>=760 || size.Width>=460 && size.Height<520;
            int next=!desktop ? 0 : size.Height<520 ? 1 : 2;
            if(next==mode) return;
            mode=next;
            bool compact=mode==1;
            grid.ColumnSpacing=desktop ? 12 : 0;
            grid.RowDefinitions[1].Height=desktop ? new Avalonia.Controls.GridLength(0) : GridLength.Auto;
            grid.RowDefinitions[3].Height=compact ? new GridLength(0) : GridLength.Auto;
            grid.RowSpacing=desktop ? 5 : gap;
            foreach(var (control,row,alignment) in rows)
            {
                bool split=desktop && (row<2 || compact && row>=3);
                Grid.SetColumn(control,split && (row==1 || row==4) ? 1 : 0);
                Grid.SetColumnSpan(control,split ? 1 : 2);
                Grid.SetRow(control,desktop && row==1 ? 0 : compact && row==3 ? 4 : row);
                control.VerticalAlignment=split ? VerticalAlignment.Center : alignment;
            }
        };
    }
}
