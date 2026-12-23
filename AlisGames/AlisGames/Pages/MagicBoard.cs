using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using AlisGames.Core;

namespace AlisGames;

public sealed class MagicBoard : Control
{
    public Workshop Game { get; set; } = new();
    public int Selected { get; set; } = -1;
    public event Action<bool>? Changed;
    public event Action<int>? Cooling;
    private int merged = -1;
    private long mergeTime;
    private IPointer? pointer;
    private Point start, position;
    private int pressed;
    private bool dragging, repeated;
    private readonly Avalonia.Threading.DispatcherTimer repeat = new();

    public void StopInput()
    {
        repeat.Stop();
        pointer?.Capture(null);
    }

    public void ResetVisuals()
    {
        StopInput();
        flights.Clear();
        merged = Selected = -1;
        timer.Stop();
        InvalidateVisual();
    }

    private bool Emit(int index)
    {
        int end = Game.Generate(index);
        if (end < 0) return false;
        Fly(index,end);
        if (Game.Sound) GameAudio.Play?.Invoke("spawn");
        return true;
    }

    private void RepeatTick(object? sender, EventArgs e)
    {
        if (pointer == null || dragging || Selected != pressed || !IsEffectivelyEnabled ||
            !Workshop.Source(Game[pressed]) || !Emit(pressed))
        {
            repeat.Stop();
            return;
        }
        repeated = true;
        if (Game.Full || Game.Energy == 0 || Game.Remaining(Workshop.Family(Game[pressed]))>0)
            repeat.Stop();
        else repeat.Interval = TimeSpan.FromMilliseconds(165);
        Changed?.Invoke(true);
    }

    private static int Index(Point p) => p.X >= 0 && p.Y >= 0 && p.X < 700 && p.Y < 900
        ? (int)(p.Y / 100) * 7 + (int)(p.X / 100) : -1;

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        if (pointer != null || !e.GetCurrentPoint(this).Properties.IsLeftButtonPressed) return;
        start = e.GetPosition(this);
        pressed = Index(start);
        if (pressed < 0) return;
        pointer = e.Pointer;
        pointer.Capture(this);
        repeated = false;
        if (pressed == Selected && Workshop.Source(Game[pressed]))
        {
            repeat.Interval = TimeSpan.FromMilliseconds(390);
            repeat.Start();
        }
        e.Handled = true;
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        if (e.Pointer != pointer || Game[pressed] == 0) return;
        position = e.GetPosition(this);
        dragging |= double.Hypot(position.X - start.X, position.Y - start.Y) > 14;
        if (dragging) repeat.Stop();
        InvalidateVisual();
    }

    protected override void OnPointerCaptureLost(PointerCaptureLostEventArgs e)
    {
        repeat.Stop();
        pointer = null;
        dragging = false;
        InvalidateVisual();
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        if (e.Pointer != pointer) return;
        int target = Index(e.GetPosition(this));
        bool drag = dragging || target != pressed;
        e.Pointer.Capture(null);
        if (target < 0 || repeated) return;
        bool changed = false;
        if (drag)
        {
            bool pair = Game[pressed] == Game[target];
            changed = Game.Move(pressed, target);
            if (changed && pair)
            {
                merged = target;
                mergeTime = Environment.TickCount64;
                timer.Start();
                if (Game.Sound) GameAudio.Play?.Invoke("merge");
            }
            Selected = changed ? target : Game[pressed] == 0 ? -1 : pressed;
        }
        else if (Workshop.Source(Game[target]))
        {
            if (Selected == target)
            {
                changed = Emit(target);
                if (!changed && Game.Remaining(Workshop.Family(Game[target])) > 0)
                    Cooling?.Invoke(Workshop.Family(Game[target]));
            }
            Selected = target;
        }
        else Selected = target == Selected || Game[target] == 0 ? -1 : target;
        Changed?.Invoke(changed);
    }

    private static readonly IBrush[] Tiles = [Brush.Parse("#453765"), Brush.Parse("#514075")];
    private static readonly Pen Active = new(Brush.Parse("#FFD574"), 5);
    private static readonly Pen Pair = new(Brush.Parse("#76EBD4"), 4);

    public override void Render(DrawingContext context)
    {
        context.DrawRectangle(Brush.Parse("#30264E"), null, new Rect(Bounds.Size), 20, 20);
        int focus = dragging ? pressed : Selected;
        for (int i = 0; i < Workshop.Count; i++)
        {
            using var offset = context.PushTransform(Matrix.CreateTranslation(i % 7 * 100, i / 7 * 100));
            int id = Game[i];
            bool match = focus >= 0 && id != 0 && Game[focus] == id && !Workshop.Source(id) && Workshop.Tier(id) < Workshop.Limit(id);
            var pen = i == focus || dragging && Index(position) == i ? Active : match ? Pair : null;
            context.DrawRectangle(Tiles[i % 2], pen, new Rect(4, 4, 92, 92), 15, 15);
            if (id != 0 && !(dragging && pressed == i) && !flights.Exists(f => f.To == i && f.Id == id))
            {
                double elapsed = (Environment.TickCount64 - mergeTime) / 480d;
                if (merged == i && elapsed < 1)
                {
                    double s = 1 + .29 * Math.Sin(Math.PI * elapsed * 2) * (1-elapsed);
                    using var pop = context.PushTransform(Matrix.CreateTranslation(-50,-50) *
                        Matrix.CreateScale(s,s) * Matrix.CreateTranslation(50,50));
                    MagicArt.Draw(context,id);
                    for (int k=0; k<9; k++)
                    {
                        double a = k * Math.Tau / 9 + elapsed;
                        double r = 18 + 35 * elapsed, size = 6 * (1-elapsed);
                        context.DrawEllipse(k%2 == 0 ? Brushes.Gold : Brushes.White, null,
                            new Point(50+r*Math.Cos(a),50+r*Math.Sin(a)), size,size);
                    }
                }
                else MagicArt.Draw(context, id, true, Workshop.Source(id) ? Game.Rank(Workshop.Family(id)) : 0);
                if (Workshop.Source(id)) DrawCharges(context,Workshop.Family(id));
            }
        }
        DrawFlights(context);
        if (dragging)
        {
            using var offset = context.PushTransform(Matrix.CreateTranslation(position.X - 50, position.Y - 50));
            MagicArt.Draw(context, Game[pressed]);
        }
    }


    private void DrawCharges(DrawingContext c, int f)
    {
        int left = Game.Remaining(f);
        if (left == 0)
        {
            c.DrawRectangle(Brushes.MidnightBlue,null,new Rect(10,86,50,6),3,3);
            c.DrawRectangle(Brushes.Aquamarine,null,new Rect(10,86,50d*Game.Available(f)/Game.Capacity(f),6),3,3);
            return;
        }
        c.DrawRectangle(Brush.Parse("#C01D153E"),null,new Rect(4,4,92,92),15,15);
        var label = new FormattedText(left+"с", System.Globalization.CultureInfo.InvariantCulture,
            FlowDirection.LeftToRight, new Typeface(FontFamily.Default, FontStyle.Normal,FontWeight.Bold),
            30, Brushes.Gold);
        c.DrawText(label,new Point(50-label.Width/2,50-label.Height/2));
    }

    private record Flight(int From, int To, int Id, long Start);
    private readonly System.Collections.Generic.List<Flight> flights = new();
    private readonly Avalonia.Threading.DispatcherTimer timer = new() { Interval = TimeSpan.FromMilliseconds(16) };

    public MagicBoard()
    {
        repeat.Tick += RepeatTick;
        DetachedFromVisualTree += (_,_) => StopInput();
        timer.Tick += (_, _) =>
        {
            flights.RemoveAll(f => Environment.TickCount64 - f.Start >= 370 || Game[f.To] != f.Id);
            if (Environment.TickCount64 - mergeTime >= 480) merged = -1;
            if (flights.Count == 0 && merged < 0) timer.Stop();
            InvalidateVisual();
        };
    }

    private void Fly(int from, int to)
    {
        flights.Add(new(from, to, Game[to], Environment.TickCount64));
        timer.Start();
    }

    private void DrawFlights(DrawingContext c)
    {
        foreach (var f in flights)
        {
            double t = Math.Clamp((Environment.TickCount64 - f.Start) / 370d, 0, 1);
            double u = 1 - (1 - t) * (1 - t);
            double x = 100 * (f.From % 7 * (1-u) + f.To % 7 * u);
            double y = 100 * (f.From / 7 * (1-u) + f.To / 7 * u);
            double arc = Math.Sin(Math.PI * t);
            using var p = c.PushTransform(Matrix.CreateTranslation(x + 50, Math.Max(0, y - arc * 85) + 50));
            double s = .5 + .5 * u + .25 * arc;
            using var scale = c.PushTransform(Matrix.CreateScale(s,s));
            using var origin = c.PushTransform(Matrix.CreateTranslation(-50,-50));
            MagicArt.Draw(c, f.Id);
        }
    }
}
