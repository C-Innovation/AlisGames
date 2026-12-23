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
        // The treasury progresses from rank 3 directly to 5. Keep the ruby chest
        // for older games which may still request rank 4.
        if (family==3 && rank==4)
        {
            MagicArt.Draw(context,43,false);
            return;
        }
        var image=Atlas.Value;
        int column=rank==5 ? 3 : rank-1;
        double w=image.Size.Width/4, h=image.Size.Height/4;
        var source=new Rect(column*w+1,family*h+1,w-2,h-2);
        context.DrawImage(image,source,new Rect(2,1,96,96));
    }
}
