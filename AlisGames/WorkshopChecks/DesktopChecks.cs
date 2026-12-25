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
        void ResizeCheck(string name)
        {
            if(window.Width!=900) return;
            var surface=((Control)window.Content!).FindControl<Grid>("Surface")!;
            foreach(var (width,height) in new[]{(700,860),(480,320),(950,965),(480,660),(900,600)})
            {
                window.Width=width;
                window.Height=height;
                Wait(80);
                if(width==700) Capture("portrait-"+name,60);
                var children=surface.Children;
                var field=children[2].Bounds;
                if(field.Height<90 || field.Width<90 ||
                   children.Take(2).Any(c=>c.Bounds.Bottom>field.Y+1) ||
                   children.Skip(3).Any(c=>c.Bounds.Y<field.Bottom-1))
                    throw new Exception($"Resize {name} {width} {field} {string.Join(", ",children.Select(c=>c.Bounds))}");
            }
        }
        try
        {
            foreach(var (w,h) in new[]{(900,600),(1366,768),(480,320)})
            {
                window.Width=w; window.Height=h;
                string prefix=w+"-";
                window.Content=new MainPage();
                Capture(prefix+"menu",200);
                var preview=window.GetVisualDescendants().OfType<TripleBoard>().Single();
                if(preview.IsHitTestVisible) throw new Exception("Menu preview intercepts scrolling");
                preview.BringIntoView();
                Wait(120);
                var center=preview.TranslatePoint(new Point(170,88),window)!.Value;
                window.MouseDown(center,MouseButton.Left);
                window.MouseMove(center-new Vector(0,65));
                window.MouseUp(center-new Vector(0,65),MouseButton.Left);
                if(window.Content is not MainPage) throw new Exception("Preview opened a game");
                var temp=Directory.CreateTempSubdirectory("ProfileUI-");
                try
                {
                    var profiles=new PlayerProfiles(temp.FullName);
                    var settings=new SettingsPage(null,profiles);
                    window.Content=settings;
                    Wait(120);
                    settings.FindControl<TextBox>("NewName")!.Text="Алиса 2";
                    if(w==900)
                    {
                        Click("Создать");
                        if(profiles.Active.Name!="Алиса 2") throw new Exception("Create player");
                    }
                    Capture(prefix+"settings",160);
                    if(w==900)
                    {
                        var rows=settings.FindControl<StackPanel>("PlayerRows")!;
                        void Press(int row,int column)
                        {
                            var b=((Grid)rows.Children[row]).Children[column];
                            Tap(b.TranslatePoint(new Point(20,20),window)!.Value);
                            Wait(120);
                        }
                        Press(1,0);
                        if(profiles.Active.Name!="Alisa") throw new Exception("Profile selection");
                        Press(1,1);
                        settings.FindControl<TextBox>("Confirmation")!.Text="Алиса 2";
                        var delete=settings.FindControl<StackPanel>("DeletePanel")!.GetVisualDescendants()
                            .OfType<Button>().Last();
                        Tap(delete.TranslatePoint(new Point(20,20),window)!.Value);
                        if(profiles.All.Count!=1 || profiles.Active.Name!="Alisa") throw new Exception("Profile deletion");
                    }
                }
                finally { temp.Delete(true); }
                oldBoard(path,TimeProvider.System);
                var beadsPage=new BeadsPage(path);
                window.Content=beadsPage;
                Capture(prefix+"beads",180);
                ResizeCheck("beads");
                if(w==900)
                {
                    var cues=new List<string>();
                    GameAudio.Play=cues.Add;
                    var beads=beadsPage.FindControl<BeadBoard>("Board")!;
                    void BeadTap(double x,double y)=>Tap(beads.TranslatePoint(new Point(x,y),window)!.Value);
                    BeadTap(156,707);
                    Capture("beads-flight",230);
                    Wait(480);
                    BeadTap(687,707);
                    Wait(850);
                    BeadTap(115,367);
                    Wait(730);
                    if(beads.Game.Strand.Count!=0 || beads.Game.Attempts!=19 || beads.Busy)
                        throw new Exception("Bead return to hidden chest");
                    BeadTap(688,707);
                    Wait(850);
                    BeadTap(156,707);
                    Wait(700);
                    if(beads.Game.Strand.Count!=1 || beads.Game.Strand[0]!=beads.Game.Boxes[3])
                        throw new Exception("Carousel selection");
                    GameAudio.Play=null;
                    if(!cues.SequenceEqual(new[]{"beadOn","beadOff","beadOn"})) throw new Exception("Bead audio events");
                    oldBoard(path,TimeProvider.System);
                }
                if(w==900)
                {
                    var trial=new Workshop(new AlwaysClone());
                    int a=trial.Generate(13), b=trial.Generate(13);
                    if(!trial.Move(a,b)) throw new Exception("Missing clone");
                    trial.Save(path);
                    var shop=new MagicPage(path);
                    window.Content=shop;
                    Wait(180);
                    var field=shop.FindControl<MagicBoard>("Board")!;
                    Point Center(int i)=>field.TranslatePoint(new Point(50+i%7*100,50+i/7*100),window)!.Value;
                    int from=Enumerable.Range(0,Workshop.Count).Single(field.Game.IsClone);
                    int to=Enumerable.Range(0,Workshop.Count).Last(i=>field.Game[i]==0);
                    window.MouseDown(Center(from),MouseButton.Left);
                    window.MouseMove(Center(to));
                    window.MouseUp(Center(to),MouseButton.Left);
                    Wait(100);
                    if(!field.Game.IsClone(to) || shop.FindControl<Border>("Shade")!.IsVisible) throw new Exception("Clone drag");
                    Tap(Center(to));
                    Capture("clone-buy",150);
                    if(!shop.FindControl<Border>("Shade")!.IsVisible) throw new Exception("Clone tap");
                    oldBoard(path,TimeProvider.System);
                }
                var magic=new MagicPage(path);
                window.Content=magic;
                Capture(prefix+"magic",180);
                ResizeCheck("magic");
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
                    Click("Обмен тройки");
                    Capture("exchange-fade",230);
                    if(!trading.FindControl<MagicBoard>("Board")!.IsFading || Workshop.Load(path).Gems!=350)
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
                ResizeCheck("flasks");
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
                ResizeCheck("crystals");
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
                    var final=File.ReadAllBytes(path);
                    int offset=final.Length-8-Crystals.SaveSize;
                    BitConverter.GetBytes(74).CopyTo(final,offset);
                    BitConverter.GetBytes(500).CopyTo(final,offset+4);
                    Array.Fill(final,(byte)100,offset+106,6);
                    BitConverter.GetBytes(Crystals.ShieldTargetAt(74)).CopyTo(final,offset+112);
                    File.WriteAllBytes(path,final);
                    var victory=new CrystalsPage(path);
                    window.Content=victory;
                    Capture("crystal-victory",200);
                    var choices=victory.FindControl<StackPanel>("Body")!.Children.OfType<Button>();
                    if(choices.Single().Content?.ToString()!="Следующий уровень") throw new Exception("Victory choices");
                    Click("Следующий уровень");
                    Capture("shield-lightning",250);
                    var crystalField=victory.FindControl<CrystalBoard>("Board")!;
                    if(!victory.FindControl<CrystalFlight>("Flight")!.Active ||
                        crystalField.Game.NewShields.Count!=Crystals.ShieldTargetAt(75)) throw new Exception("Shield flight");
                    Capture("shield-arrived",520);
                    if(!crystalField.IsHitTestVisible) throw new Exception("Shield input");
                }
                var triples=new TriplesPage(path);
                window.Content=triples;
                Capture(prefix+"spin",330);
                Capture(prefix+"triples",570);
                ResizeCheck("triples");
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
