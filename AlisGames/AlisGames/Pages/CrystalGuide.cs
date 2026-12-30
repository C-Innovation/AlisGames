using System.Globalization;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Media;
using AlisGames.Core;

namespace AlisGames;

public sealed class CrystalGuide : Control
{
    private static readonly IBrush Panel=Brush.Parse("#282146");
    private static readonly IBrush Highlight=Brush.Parse("#257B89");
    private static readonly Pen ArrowPen=new(Brushes.Aquamarine,2.5);
    private static readonly Geometry ArrowShape=Geometry.Parse("M-10 0 H10 M3 -7 L10 0 3 7");
    private static readonly Geometry Finger=Geometry.Parse("M-6 15 L-15 3 Q-14 -2 -9 2 L-5 5 V-12 Q-2 -17 1 -12 V-3 L11 0 Q15 3 11 15 Z");

    public CrystalGuide()
    {
        Width=300;
        Height=552;
        AutomationProperties.SetName(this,"Обменяйте соседние камни. Четыре в ряд дают Цветок, уголок — Звезду, пять в ряд — Призму. Нажмите на особый камень или купите его. Он появится на случайном камне того же цвета.");
    }

    private static void Text(DrawingContext c,string value,double x,double y,double size,IBrush color)
    {
        var text=new FormattedText(value,CultureInfo.CurrentCulture,FlowDirection.LeftToRight,
            new Typeface(FontFamily.Default,FontStyle.Normal,FontWeight.Bold),size,color);
        Currency.Draw(c,text,value,new Point(x-text.Width/2,y-text.Height/2));
    }

    public override void Render(DrawingContext c)
    {
        void Gem(int id,double x,double y,double size)=>CrystalCover.Gem(c,id,x,y,size);
        void Arrow(double x,double y)
        {
            using var offset=c.PushTransform(Matrix.CreateTranslation(x,y));
            c.DrawGeometry(null,ArrowPen,ArrowShape);
        }
        void Tap(double x,double y)
        {
            using var offset=c.PushTransform(Matrix.CreateTranslation(x,y));
            c.DrawGeometry(Brushes.White,new Pen(Panel,1.6),Finger);
        }
        void Card(int top,int height)=>c.DrawRectangle(Panel,null,new Rect(0,top,300,height),13,13);

        Card(0,72);
        Gem(0,21,51,27); Gem(1,54,51,27); Gem(0,87,51,27);
        Gem(0,54,18,27);
        Text(c,"⇅",77,27,20,Brushes.Aquamarine);
        Arrow(117,36);
        for(int k=0;k<3;k++) Gem(0,148+29*k,36,28);
        Text(c,"−1 ϟ",262,36,18,Brushes.Gold);

        Text(c,"Соберите",57,93,14,Brushes.Lavender);
        Text(c,"Нажмите",150,93,14,Brushes.Lavender);
        Text(c,"Эффект",250,93,14,Brushes.Lavender);
        for(int row=0;row<3;row++)
        {
            int y=144+86*row;
            Card(y-40,80);
            if(row==1)
            {
                for(int j=0;j<3;j++) Gem(3,34,y-23+23*j,23);
                Gem(3,57,y+23,23); Gem(3,80,y+23,23);
            }
            else
            {
                int count=row==0 ? 4 : 5;
                for(int j=0;j<count;j++) Gem(row==0 ? 2 : 4,56+(j-(count-1)/2d)*20,y,20);
            }
            Arrow(117,y);
            Gem(6+row,151,y,47);
            Tap(164,y+17);
            Arrow(193,y);
            for(int j=0;j<25;j++)
            {
                int col=j%5, line=j/5;
                int x=250+(col-2)*14, yy=y+(line-2)*14;
                bool lit=row switch
                {
                    0=>col>=1 && col<=3 && line>=1 && line<=3,
                    1=>col==2 || line==2,
                    _=>j is 0 or 3 or 7 or 10 or 12 or 14 or 18 or 21 or 24
                };
                c.DrawRectangle(lit ? Highlight : Brushes.DarkSlateBlue,null,new Rect(x-6,yy-6,12,12),3,3);
                if(lit) Gem(row==2 ? 4 : 7,x,yy,13);
            }
        }

        Card(364,70);
        for(int k=0;k<3;k++)
        {
            Gem(6+k,27+53*k,385,32);
            Text(c,Crystals.Price((CrystalPower)(k+1))+" ◆",27+53*k,418,14,Brushes.Aquamarine);
        }
        Arrow(177,398);
        Gem(1,211,398,37);
        Gem(6,222,407,22);
        Tap(224,419);
        Text(c,"−1 ϟ",269,398,16,Brushes.Gold);
        Card(486,64);
        Gem(1,34,517,43);
        CrystalBoard.ShieldIcon(c,34,517,.48);
        Text(c,"10+",84,517,16,Brushes.Gold);
        Text(c,"ряд рядом",134,517,13,Brushes.White);
        for(int k=0;k<3;k++) Gem(6+k,196+39*k,517,35);
        Text(c,"5 мин  →  +1 ϟ",73,462,16,Brushes.Wheat);
        Text(c,"5 ◆  →  +1 ϟ",229,462,16,Brushes.Aquamarine);
    }
}
