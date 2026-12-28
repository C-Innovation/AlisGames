using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;

namespace AlisGames;

internal static class PuzzlePictures
{
    public static Bitmap FullPicture(int id)
    {
        using var stream=Open("HD",id);
        return new Bitmap(stream);
    }

    public static Bitmap Preview(int id)
    {
        using var stream=Open("Preview",id);
        return new Bitmap(stream);
    }

    private static System.IO.Stream Open(string folder,int id) =>
        AssetLoader.Open(new Uri($"avares://AlisGames/Assets/Puzzles/{folder}/{id}.jpg"));
}
public sealed class PuzzleCover:Control
{
    private static readonly Lazy<IImage> Cover=new(()=>PuzzlePictures.Preview(0));
    public override void Render(DrawingContext c)
    {
        using var clip=c.PushGeometryClip(new RectangleGeometry(new Rect(0,0,340,176),18,18));
        c.DrawImage(Cover.Value,new Rect(0,-24,340,224));
        var seam=new Pen(Brush.Parse("#DDE5FCFF"),2);
        for(int x=85;x<340;x+=85)
        {
            using var shift=c.PushTransform(Matrix.CreateTranslation(x,0));
            c.DrawGeometry(null,seam,Geometry.Parse("M0 0 V34 C0 45 17 30 17 45 C17 60 0 45 0 56 V121 C0 133 -17 116 -17 132 C-17 148 0 132 0 143 V176"));
        }
        c.DrawGeometry(null,seam,Geometry.Parse("M0 88 H34 Q39 88 36 82 C26 63 61 63 51 82 Q48 88 54 88 H115 C127 88 107 106 125 106 C143 106 123 88 135 88 H201 C213 88 193 70 211 70 C229 70 209 88 221 88 H287 C299 88 279 106 297 106 C315 106 295 88 307 88 H340"));
    }
}
