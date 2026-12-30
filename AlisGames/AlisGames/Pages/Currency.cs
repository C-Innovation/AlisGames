using System;
using System.Text.RegularExpressions;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Media;
using Avalonia.VisualTree;

namespace AlisGames;

internal static class Currency
{
    static readonly Regex Prices=new(@"[◆◈] *\+?\d+|\+?\d+ *[◆◈](?! *\d)|[◆◈]");
    static readonly IBrush Blue=Brush.Parse("#86E6FF"),Pink=Brush.Parse("#FFB5F7");
    static bool installed;

    sealed class Gem(bool special):Control
    {
        public override void Render(DrawingContext c)=>Paint(c,special,new Rect(Bounds.Size));
    }

    static void Paint(DrawingContext c,bool special,Rect rect)
    {
        var size=rect.Height*1.18;
        MagicArt.Resource(c,special?11:0,new Rect(rect.Center.X-size/2,rect.Center.Y-size/2,size,size));
    }

    public static void Install()
    {
        if(installed)return;
        installed=true;
        TextBlock.TextProperty.Changed.AddClassHandler<TextBlock>((block,change)=>{
            if(block.Text is string raw && raw.IndexOfAny(['◆','◈'])>=0)
            {
                if(block.IsAttachedToVisualTree()) Format(block,raw);
                else
                {
                    block.AttachedToVisualTree-=OnAttached;
                    block.AttachedToVisualTree+=OnAttached;
                }
            }
        });
    }

    static void OnAttached(object? sender,VisualTreeAttachmentEventArgs args)
    {
        var block=(TextBlock)sender!;
        block.AttachedToVisualTree-=OnAttached;
        if(block.Text is string raw && raw.IndexOfAny(['◆','◈'])>=0) Format(block,raw);
    }

    // Populating Inlines clears Text. Keep the source for frequently refreshed counters.
    static readonly AttachedProperty<string?> SourceProperty=
        AvaloniaProperty.RegisterAttached<Gem,TextBlock,string?>("CurrencySource");

    public static void Set(TextBlock block,string value)
    {
        if(block.Text==value || (block.Text==null && block.GetValue(SourceProperty)==value)) return;
        block.Text=value;
    }

    static void Format(TextBlock block,string raw)
    {
        if(block.Text!=raw || block.Inlines is not {} lines)return;
        double size=block.FontSize;
        block.Text=null;
        block.SetValue(SourceProperty,raw);
        lines.Clear();
        int start=0;
        foreach(Match m in Prices.Matches(raw))
        {
            if(start<m.Index)lines.Add(new Run(raw[start..m.Index]));
            bool special=m.Value.Contains('◈');
            int index=m.Value.IndexOf(special?'◈':'◆');
            var brush=special?Pink:Blue;
            if(index>0)lines.Add(new Run(m.Value[..index]){Foreground=brush});
            lines.Add(new InlineUIContainer(new Gem(special){Width=size,Height=size,IsHitTestVisible=false}){BaselineAlignment=BaselineAlignment.Center});
            if(index+1<m.Length)lines.Add(new Run(m.Value[(index+1)..]){Foreground=brush});
            start=m.Index+m.Length;
        }
        if(start<raw.Length)lines.Add(new Run(raw[start..]));
    }

    public static void Draw(DrawingContext c,FormattedText text,string raw,Point origin)
    {
        foreach(Match m in Prices.Matches(raw))
        {
            bool special=m.Value.Contains('◈');
            int i=m.Index+m.Value.IndexOf(special?'◈':'◆');
            text.SetForegroundBrush(special?Pink:Blue,m.Index,m.Length);
            text.SetForegroundBrush(Brushes.Transparent,i,1);
            if(text.BuildHighlightGeometry(origin,i,1) is {} g)Paint(c,special,g.Bounds);
        }
        c.DrawText(text,origin);
    }
}
