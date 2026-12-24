using System;
using System.Linq;
using Avalonia.Controls;

namespace AlisGames;

// The four portrait boards share the same rows: wallet, goals, board, hints and tools.
// Reuse controls across resizes so a drag or animation keeps the same visual parent.
internal static class GameLayout
{
    public static void Adapt(BasePage page,Grid grid)
    {
        var rows=grid.Children.Select(c=>(Control:c,Row:Grid.GetRow(c))).ToArray();
        var original=grid.RowDefinitions;
        double gap=grid.RowSpacing;
        bool wide=false;
        page.SizeChanged+=(_,e)=>{
            var size=e.NewSize;
            bool landscape=size.Width>=460 && size.Width>=1.16*size.Height;
            if(landscape==wide) return;
            wide=landscape;
            grid.MaxWidth=wide ? 1230 : double.PositiveInfinity;
            grid.ColumnDefinitions=new ColumnDefinitions(wide ? "1.1*,*" : "*");
            grid.ColumnSpacing=wide ? 14 : 0;
            grid.RowDefinitions=wide ? new RowDefinitions("*,Auto,Auto,Auto,Auto,*") : original;
            grid.RowSpacing=wide ? 10 : gap;
            foreach(var (control,row) in rows)
            {
                bool board=row==2;
                Grid.SetColumn(control,wide && !board ? 1 : 0);
                Grid.SetRow(control,!wide ? row : board ? 0 : row<2 ? row+1 : row);
                Grid.SetRowSpan(control,wide && board ? 6 : 1);
            }
        };
    }
}
