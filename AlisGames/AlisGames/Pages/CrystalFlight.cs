using System;
using AlisGames.Core;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Threading;

namespace AlisGames;

// Both endpoints are translated every frame so resizing the window keeps the flight aligned.
public sealed class CrystalFlight : Control
{
    private readonly DispatcherTimer timer=new() { Interval=TimeSpan.FromMilliseconds(16) };
    private Control source=null!;
    private CrystalBoard board=null!;
    private CrystalPower kind;
    private long started;
    private int[] cells=[];
    public bool Active=>timer.IsEnabled;
    private double Phase=>(Environment.TickCount64-started)/(kind==0 ? 680d : 480d);

    public CrystalFlight()
    {
        DetachedFromVisualTree+=(_,_)=>Stop(false);
        timer.Tick+=(_,_)=>{
            if(Phase>=1) Stop(true);
            else if(kind==0 && Phase>.53 && board.Arriving.Length>0)
            {
                board.Arriving=[];
                board.InvalidateVisual();
            }
            InvalidateVisual();
        };
    }

    internal void Start(Control origin,CrystalBoard field,int[] targets,CrystalPower power)
    {
        Stop(false);
        source=origin;
        board=field;
        cells=board.Arriving=targets;
        kind=power;
        started=Environment.TickCount64;
        board.IsHitTestVisible=false;
        board.InvalidateVisual();
        timer.Start();
        InvalidateVisual();
    }

    private void Stop(bool reveal)
    {
        if(!Active) return;
        timer.Stop();
        board.Arriving=[];
        board.IsHitTestVisible=true;
        if(reveal && kind!=0) board.RevealPurchase(cells[0]);
        board.InvalidateVisual();
        InvalidateVisual();
    }

    public override void Render(DrawingContext c)
    {
        if(!Active || source.TranslatePoint(new Point(source.Bounds.Width/2,source.Bounds.Height/2),this) is not Point start) return;
        double t=Math.Clamp(Phase,0,1);
        foreach(int i in cells)
        {
            if(board.TranslatePoint(new Point(i%8*100+50,i/8*100+50),this) is not Point end) continue;
            if(kind==0)
            {
                using var fade=c.PushOpacity(Math.Clamp((1-t)*3,0,1));
                using var scale=c.PushTransform(Matrix.CreateScale(.45,.45));
                CrystalBoard.Lightning(c,new Point(start.X/.45,start.Y/.45),new Point(end.X/.45,end.Y/.45),Brushes.Aqua,t,i);
                continue;
            }
            Point Path(double u)=>start+(end-start)*(u*u*(3-2*u))+new Vector(38*Math.Sin(Math.PI*u),-58*Math.Sin(Math.PI*u));
            for(int j=8;j>0;j--)
            {
                double size=9-j;
                c.DrawEllipse(j%2==0 ? Brushes.Gold : Brushes.White,null,Path(Math.Max(0,t-j*.018)),size,size);
            }
            var pos=Path(t);
            CrystalCover.Gem(c,5+(int)kind,pos.X,pos.Y,36+24*Math.Sin(Math.PI*t));
        }
    }
}
