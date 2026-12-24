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
        var original=grid.RowDefinitions;
        double gap=grid.RowSpacing;
        int mode=0;
        page.SizeChanged+=(_,e)=>{
            var size=e.NewSize;
            bool desktop=!System.OperatingSystem.IsAndroid() && size.Width>=460 && size.Width>=size.Height;
            int next=!desktop ? 0 : size.Height<520 ? 1 : 2;
            if(next==mode) return;
            mode=next;
            bool compact=mode==1;
            grid.MaxWidth=desktop ? 1040 : double.PositiveInfinity;
            grid.ColumnDefinitions=new ColumnDefinitions(desktop ? "*,*" : "*");
            grid.ColumnSpacing=desktop ? 12 : 0;
            grid.RowDefinitions=mode switch
            {
                1=>new RowDefinitions("Auto,*,Auto"),
                2=>new RowDefinitions("Auto,*,Auto,Auto"),
                _=>original
            };
            grid.RowSpacing=desktop ? 5 : gap;
            foreach(var (control,row,alignment) in rows)
            {
                bool split=desktop && (row<2 || compact && row>=3);
                Grid.SetColumn(control,split && (row==1 || row==4) ? 1 : 0);
                Grid.SetColumnSpan(control,desktop && !split ? 2 : 1);
                Grid.SetRow(control,!desktop ? row : row<2 ? 0 : compact && row==4 ? 2 : row-1);
                control.VerticalAlignment=split ? VerticalAlignment.Center : alignment;
            }
        };
    }
}
