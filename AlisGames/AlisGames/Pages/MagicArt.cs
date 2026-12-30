using System;
using System.Globalization;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using AlisGames.Core;

namespace AlisGames;

// Each sheet contains a generator, ten main items and five secondary items.
public sealed class MagicArt : Control
{
    private static readonly IBrush Gold = Brush.Parse("#FFDB76"), Ink = Brush.Parse("#211638"),
        Teal = Brush.Parse("#00796D");
    private static readonly Geometry Diamond = Geometry.Parse("M50 16 L75 50 50 84 25 50 Z");
    private static readonly Pen Outline = new(Ink, 2);
    private static readonly Geometry Star = Geometry.Parse("M0,-12 Q2,-2 10,0 Q2,2 0,12 Q-2,2 -10,0 Q-2,-2 0,-12Z");
    private static readonly FormattedText[] Labels = Enumerable.Range(0,11).Select(i =>
        new FormattedText(i==0 ? "+" : i.ToString(), CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
            new Typeface(FontFamily.Default, FontStyle.Normal, FontWeight.Bold), 21, Brushes.White)).ToArray();
    static readonly Lazy<Bitmap> ResourcesSheet=new(()=>{
        using var stream=AssetLoader.Open(new Uri("avares://AlisGames/Assets/Workshop/resources.png"));
        return new Bitmap(stream);
    });
    internal static void Resource(DrawingContext context,int cell,Rect destination)
    {
        var sheet=ResourcesSheet.Value;
        double w=sheet.Size.Width/4,h=sheet.Size.Height/3;
        context.DrawImage(sheet,new Rect(cell%4*w,cell/4*h,w,h),destination);
    }
    private static readonly Lazy<Bitmap>[] Sheets = Enumerable.Range(0,5).Select(f =>
        new Lazy<Bitmap>(() =>
        {
            using var stream = AssetLoader.Open(new Uri($"avares://AlisGames/Assets/Workshop/family{f}.png"));
            return Bitmap.DecodeToWidth(stream, 800, BitmapInterpolationMode.HighQuality);
        })).ToArray();

    // Guides in a normalized 360-unit image. Keep gutters outside adjacent sprites.
    private static readonly int[][] Rows = [
        [0,88,175,267,360], [0,90,180,268,360], [0,90,180,270,360], [0,93,181,270,360], [0,90,180,269,360]
    ];

    public override void Render(DrawingContext c)
    {
        void Icon(int id, int x, int y, double scale)
        {
            using var move = c.PushTransform(Matrix.CreateTranslation(x,y));
            using var size = c.PushTransform(Matrix.CreateScale(scale,scale));
            Draw(c,id,false);
        }
        Icon(20,0,49,1.1);
        Icon(32,230,44,1.1);
        Icon(1,81,0,1.76);
        foreach (var p in new[] { (34,33), (104,20), (248,34), (309,19), (217,12) })
        {
            using var move = c.PushTransform(Matrix.CreateTranslation(p.Item1,p.Item2));
            c.DrawGeometry(Gold,null,Star);
        }
    }

    internal static void Draw(DrawingContext c, int id, bool badge = true, int rank = 0)
    {
        if (id==Workshop.Joker)
        {
            c.DrawRectangle(Gold,Outline,new Rect(16,4,68,92),10,10);
            c.DrawRectangle(Brushes.Indigo,null,new Rect(21,9,58,82),7,7);
            c.DrawGeometry(Brushes.Orchid,new Pen(Gold,3),Diamond);
            using var center=c.PushTransform(Matrix.CreateScale(1.5,1.5)*Matrix.CreateTranslation(50,50));
            c.DrawGeometry(Brushes.White,null,Star);
            return;
        }
        int f = Workshop.Family(id), tier = Workshop.Tier(id);
        if(f==5)
        {
            int cell=id switch { 82=>10,87=>8,92=>9,<87=>id-83,_=>id-84 };
            Resource(c,cell,new Rect(1,5,98,88));
            if(id==Workshop.ResourceBox) return;
        }
        else if (rank>0 && f!=4 && Workshop.Source(id))
            GeneratorArt.Draw(c,f,rank);
        else
        {
            int index = f==4 ? id-Workshop.Box : id > 44 ? tier+10 : tier;
            int row = index/4, col = index%4;
            var sheet = Sheets[f].Value;
            double sx = sheet.Size.Width/360, sy = sheet.Size.Height/360;
            int top = Rows[f][row], bottom = Rows[f][row+1];
            var source = new Rect((col*90+1)*sx,(top+1)*sy,88*sx,(bottom-top-2)*sy);
            // Keep the sculpted three-toed fossils from the original sprite sheet.
            if(id is >=61 and <=64)
            {
                var (sxPrint,syPrint,angle)=tier switch {
                    2=>(.84,1d,-.10), 3=>(1d,.85,.08), 4=>(.92,1d,.11), _=>(1d,1d,0d) };
                using var pose=c.PushTransform(Matrix.CreateTranslation(-50,-50)*
                    Matrix.CreateScale(sxPrint,syPrint)*Matrix.CreateRotation(angle)*Matrix.CreateTranslation(50,50));
                c.DrawImage(sheet,source,new Rect(3,2,94,94));
            }
            else c.DrawImage(sheet,source,new Rect(3,2,94,94));
        }
        if (!badge) return;
        void Tag(int value, int x, int y, IBrush bg)
        {
            var label = Labels[value];
            c.DrawEllipse(bg,Outline,new Point(x,y),16,16);
            c.DrawText(label,new Point(x-label.Width/2,y-label.Height/2));
        }
        if (rank>0) Tag(rank,18,18,rank==1 ? Teal : Ink);
        Tag(tier,81,80,tier==0 ? Teal : Ink);
    }
}

public sealed class ItemIcon : Control
{
    public int Item { get; init; }
    public int Rank { get; init; }
    public override void Render(DrawingContext c)
    {
        using var scale = c.PushTransform(Matrix.CreateScale(Bounds.Width/100,Bounds.Height/100));
        if (Item>0) MagicArt.Draw(c,Item,true,Rank);
    }
}
