using System;
using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;

namespace AlisGames;

internal static class GeneratorArt
{
    private static readonly Lazy<Bitmap> Atlas = new(() =>
    {
        using var stream = AssetLoader.Open(new Uri("avares://AlisGames/Assets/Workshop/generators.png"));
        return Bitmap.DecodeToWidth(stream, 800, BitmapInterpolationMode.HighQuality);
    });

    public static void Draw(DrawingContext context,int family,int rank)
    {
        var image=Atlas.Value;
        int column=Math.Min(rank,4)-1;
        double w=image.Size.Width/4, h=image.Size.Height/4;
        var source=new Rect(column*w+1,family*h+1,w-2,h-2);
        if(rank<5)
        {
            context.DrawImage(image,source,new Rect(2,1,96,96));
            return;
        }
        bool royal=rank==6;
        if(royal) context.DrawGeometry(Brushes.LightSkyBlue,Edge,Wings);
        context.DrawImage(image,source,new Rect(9,13,82,82));
        context.DrawGeometry(royal ? Brushes.Gold : Brushes.Lavender,Edge,Crown);
        context.DrawGeometry(royal ? Brushes.Crimson : Brushes.DeepSkyBlue,new Pen(Brushes.White,1.5),Gem);
    }

    private static readonly Pen Edge=new(Brush.Parse("#461E46"),2);
    private static readonly Geometry Crown=Geometry.Parse("M29 9 L41 16 50 2 59 16 71 9 66 28 Q50 23 34 28 Z");
    private static readonly Geometry Gem=Geometry.Parse("M50 10 L56 18 50 25 44 18 Z");
    private static readonly Geometry Wings=Geometry.Parse("M24 51 Q10 48 2 33 Q1 48 9 55 L3 54 Q6 69 23 72 Z M76 51 Q90 48 98 33 Q99 48 91 55 L97 54 Q94 69 77 72 Z");
}
