using AlisGames;
using AlisGames.Core;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using Avalonia.VisualTree;

internal static class DesktopChecks
{
    public static void Run(string directory, Func<string,TimeProvider,byte[]> oldBoard)
    {
        Directory.CreateDirectory(directory);
        string path=Path.GetTempFileName();
        var window=new Window { Width=900,Height=600 };
        window.Show();
        void Wait(int ms)
        {
            using var token=new CancellationTokenSource(ms);
            Dispatcher.UIThread.MainLoop(token.Token);
        }
        void Tap(Point p)
        {
            window.MouseDown(p,MouseButton.Left);
            window.MouseUp(p,MouseButton.Left);
        }
        void Click(string name)
        {
            var b=window.GetVisualDescendants().OfType<Button>().First(b=>b.IsEffectivelyVisible &&
                (Avalonia.Automation.AutomationProperties.GetName(b)==name || b.Content?.ToString()==name));
            Tap(b.TranslatePoint(new Point(b.Bounds.Width/2,b.Bounds.Height/2),window)!.Value);
        }
        void Capture(string key,int delay)
        {
            Wait(delay);
            using var frame=window.CaptureRenderedFrame()!;
            frame.Save(Path.Combine(directory,key+".png"),new PngBitmapEncoderOptions());
        }
        try
        {
            foreach(var (w,h) in new[]{(900,600),(1366,768),(480,320)})
            {
                window.Width=w; window.Height=h;
                string prefix=w+"-";
                window.Content=new MainPage();
                Capture(prefix+"menu",200);
                oldBoard(path,TimeProvider.System);
                var magic=new MagicPage(path);
                window.Content=magic;
                Capture(prefix+"magic",180);
                var board=magic.FindControl<MagicBoard>("Board")!;
                var first=board.TranslatePoint(new Point(50,350),window)!.Value;
                var second=board.TranslatePoint(new Point(50,450),window)!.Value;
                window.MouseDown(first,MouseButton.Left);
                window.MouseMove(second);
                Capture(prefix+"drag",60);
                window.MouseUp(second,MouseButton.Left);
                Capture(prefix+"merge",95);
                if(board.Game[28]!=3) throw new Exception("Merge failed "+w);

                if(w==900)
                {
                    var fixture=oldBoard(path,TimeProvider.System);
                    fixture[4+35]=3;
                    BitConverter.GetBytes(25).CopyTo(fixture,87);
                    File.WriteAllBytes(path,fixture);
                    var orderPage=new MagicPage(path);
                    window.Content=orderPage;
                    Wait(200);
                    var order=orderPage.FindControl<StackPanel>("Orders")!.Children[0];
                    Tap(order.TranslatePoint(new Point(35,35),window)!.Value);
                    Wait(150);
                    Click("Подтвердить");
                    Capture("order-fade",220);
                    var field=orderPage.FindControl<MagicBoard>("Board")!;
                    if(!field.IsFading || Workshop.Load(path).Xp!=27 || orderPage.FindControl<ProgressBar>("Experience")!.Value!=27)
                        throw new Exception("Order animation or XP failed");
                    Capture("order-done",500);
                    if(field.IsFading || !field.IsEffectivelyEnabled || !orderPage.FindControl<Grid>("Surface")!.IsHitTestVisible) throw new Exception("Board locked after order");

                    fixture=oldBoard(path,TimeProvider.System);
                    fixture[4+29]=fixture[4+30]=fixture[4+31]=49;
                    File.WriteAllBytes(path,fixture);
                    var trading=new MagicPage(path);
                    window.Content=trading;
                    Wait(200);
                    Click("◆  +50");
                    Capture("exchange-fade",230);
                    if(!trading.FindControl<MagicBoard>("Board")!.IsFading || Workshop.Load(path).Gems!=300)
                        throw new Exception("Exchange animation failed");
                    Capture("exchange-done",500);
                }
                window.Content=new PairsPage();
                Wait(180);
                Click("Сложно");
                Capture(prefix+"pairs",200);
                Click("Карта 1");
                Capture(prefix+"flip",70);
                Capture(prefix+"face",270);

                new Workshop().Save(path);
                var flasks=new FlasksPage(path);
                window.Content=flasks;
                Capture(prefix+"flasks",170);
                var tubes=flasks.FindControl<TubeArt>("Board")!;
                double scale=Math.Min(1.65,Math.Min(tubes.Bounds.Width/255,tubes.Bounds.Height/340));
                foreach(int i in new[]{0,2})
                    Tap(tubes.TranslatePoint(new Point(tubes.Bounds.Width/2+(i-1)*85*scale,tubes.Bounds.Height/2+57*scale),window)!.Value);
                Capture(prefix+"pour",550);
                if(!tubes.IsPouring) throw new Exception("Pour failed "+w);
                Capture(prefix+"poured",1200);

                var crystals=new CrystalsPage(path);
                window.Content=crystals;
                Capture(prefix+"crystals",180);
                var gems=crystals.FindControl<CrystalBoard>("Board")!;
                Point Gem(int i)=>gems.TranslatePoint(new Point(50+i%8*100,50+i/8*100),window)!.Value;
                var move=gems.Game.FindMove()!.Value;
                window.MouseDown(Gem(move.A),MouseButton.Left);
                window.MouseMove(Gem(move.B));
                window.MouseUp(Gem(move.B),MouseButton.Left);
                Capture(prefix+"burst",215);
                if(gems.Game.Progress==0) throw new Exception("Crystal move failed "+w);
                Capture(prefix+"refill",750*gems.Game.Waves.Count);

                if(w==900)
                {
                    var won=new Workshop();
                    while(!won.Crystals.Won)
                    {
                        var next=won.Crystals.FindMove()!.Value;
                        if(!won.Crystals.Play(next.A,next.B)) throw new Exception("Crystal fixture");
                    }
                    won.Save(path);
                    var victory=new CrystalsPage(path);
                    window.Content=victory;
                    Capture("crystal-victory",200);
                    var choices=victory.FindControl<StackPanel>("Body")!.Children.OfType<Button>();
                    if(choices.Single().Content?.ToString()!="Следующий уровень") throw new Exception("Victory choices");
                }
                var triples=new TriplesPage(path);
                window.Content=triples;
                Capture(prefix+"spin",330);
                Capture(prefix+"triples",570);
                var cards=triples.FindControl<TripleBoard>("Board")!;
                var pos=cards.Game.Position(cards.Game.Count-1);
                Tap(cards.TranslatePoint(new Point(360+(pos.X-6)*64,355+(pos.Y-6)*64),window)!.Value);
                Capture(prefix+"fly",85);
                Capture(prefix+"row",290);
                if(cards.Game.Row.Length!=1) throw new Exception("Card move failed "+w);
                Console.WriteLine($"Desktop {w}x{h} passed");
            }
        }
        finally { window.Close(); File.Delete(path); }
    }
}
