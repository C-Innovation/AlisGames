using AlisGames;
using AlisGames.Core;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;

static void Check(bool result, [System.Runtime.CompilerServices.CallerLineNumber] int line = 0)
{
    if (!result) throw new Exception($"Workshop check failed at {line}");
}

var rng = new Random(10);
for (int f=0; f<4; f++)
for (int rank=1; rank<=4; rank++)
{
    var drops = Enumerable.Range(0,5000).Select(_=>Workshop.Drop(f,rank,rng)).ToArray();
    Check(drops.All(x=>Workshop.Family(x)==f && !Workshop.Source(x)));
    Check(drops.Distinct().Count()==new[] {0,1,2,4,6}[rank]);
    Check(drops.Max(x=>Workshop.Tier(x))==Math.Max(1,rank-1));
}

for (int level=0;level<3;level++)
{
    var round=new PairRound(level,rng);
    Check(round.Count==new[]{12,20,36}[level]);
    var pairs=Enumerable.Range(0,round.Count).GroupBy(i=>round[i]).ToArray();
    Check(pairs.Length==round.Count/2 && pairs.All(p=>p.Count()==2 && !Workshop.Source(p.Key)));
    Check(round.Turn(0) && !round.Turn(0) && round.Turn(pairs[1].First()) && !round.Turn(pairs[2].First()));
    round.Resolve();
    Check(!round.Visible(0) && round.Found==0);
    foreach(var pair in pairs)
    {
        Check(round.Turn(pair.First()) && round.Turn(pair.Last()));
        round.Resolve();
        Check(!round.Turn(pair.First()));
    }
    Check(round.Won && round.Moves==pairs.Length+1);
}

var clock = new ManualTime();
var game = new Workshop(rng,clock);
var file = Path.GetTempFileName();
try
{
    // Advance wall time with no dispatcher ticks. Compare resuming a suspended
    // session with a fresh load from exactly the same saved state.
    var suspended = new Workshop(rng,clock);
    foreach (int generator in new[]{7,9,11,13})
        for (int n=0;n<15;n++)
        {
            int item=suspended.Generate(generator);
            Check(item>=0);
            suspended.Remove(item);
        }
    for(int i=0;i<3;i++)
    {
        if(i>0) Check(suspended.Flasks.Restart());
        Check(suspended.Flasks.Pour(0,2));
    }
    suspended.Save(file);
    foreach (var (seconds,energy,lives) in new[]{(59,140,17),(60,141,17),(175,142,17),
        (3599,199,17),(3600,200,18),(7199,200,18),(7200,200,19),(86400,200,20)})
    {
        clock.Seconds=seconds;
        suspended.Recover();
        suspended.Flasks.Recover();
        var reopened=Workshop.Load(file,clock);
        Check(suspended.Energy==energy && reopened.Energy==energy);
        Check(suspended.Flasks.Attempts==lives && reopened.Flasks.Attempts==lives);
        Check(suspended.Flasks.NextAttempt==reopened.Flasks.NextAttempt);
        reopened.Save(file);
    }
    clock.Seconds=0;
    Console.WriteLine("Sleep and reload recovery checks passed");
    Check(game.MergePrice==8 && game.Gems==250);
    var campaign=new Workshop(rng,clock);
    for(int level=1;level<=100;level++)
    {
        var flasks=campaign.Flasks;
        Check(flasks.Level==level && !flasks.Won && !flasks.Extra);
        if (flasks.Hidden) Check(flasks.Unknown==3*flasks.ColorCount);
        string moves=FlaskSolutions.All[level-1];
        int balance=flasks.Gems;
        for(int i=0;i<moves.Length;i+=2)
        {
            Check(flasks.Pour(moves[i]-'A',moves[i+1]-'A'));
            if (flasks.Won) break;
        }
        Check(flasks.Won && !flasks.CanUndo && flasks.Gems==balance+flasks.Reward);
        int originalColors=Enumerable.Range(0,10).Count(i=>level>new[]{2,5,9,14,21,31,45,62,80,100}[i])+2;
        int expected=level<=5 ? new[]{10,25,50,75,100}[level-1] :
            25*(originalColors+level/10+(level>=16 && level%3!=0?2:0));
        Check(flasks.Reward==expected && flasks.Best(level)==flasks.Moves);
        campaign.Save(file);
        if(level==100)
        {
            var end=Workshop.Load(file,clock).Flasks;
            Check(end.Completed==100 && end.ReplayLevel(100) && end.ResumeCampaign() && end.Won);
        }
        if (level==16)
        {
            Check(campaign.Profile.Stars==4);
            var replay=Workshop.Load(file,clock);
            Check(replay.Flasks.Next() && replay.Flasks.Hidden);
            int total=replay.Flasks.Unknown;
            int shown=replay.Flasks.Reveal();
            Check(shown is >=5 and <=10 && replay.Flasks.BuyExtra());
            int extra=replay.Flasks.Count-1;
            Check(replay.Flasks.Capacity(extra)==1 && replay.Flasks.Pour(0,extra) && !replay.Flasks.CanUndo);
            Check(replay.Flasks.Restart() && replay.Flasks.Extra && replay.Flasks.Unknown==total-shown);
            replay.Restart().Save(file);
            var checkSave=Workshop.Load(file,clock).Flasks;
            Check(checkSave.Extra && checkSave.Unknown==total-shown && checkSave.Level==17);
            var trial=Workshop.Load(file,clock);
            var f=trial.Flasks;
            int gems=f.Gems,stars=trial.Profile.Stars;
            Check(f.Pour(0,extra) && !f.ReplayLevel(17) && f.ReplayLevel(1));
            int record=f.Best(1);
            Check(f.Pour(0,2));
            trial.Save(file);
            trial=Workshop.Load(file,clock);
            f=trial.Flasks;
            Check(f.IsReplay && f.CampaignLevel==17 && f.Moves==1);
            Check(f.Pour(1,0) && f.Pour(1,2) && f.Won && f.Best(1)==Math.Min(3,record));
            Check(f.Gems==gems && trial.Profile.Stars==stars);
            Check(f.Next() && f.Level==17 && f.Extra && f.Moves==1 && f.Height(extra)==1);
            Check(f.ReplayLevel(16));
            string path16=FlaskSolutions.All[15];
            for(int k=0;k<path16.Length && !f.Won;k+=2) Check(f.Pour(path16[k]-'A',path16[k+1]-'A'));
            Check(f.Won && f.Gems==gems && trial.Profile.Stars==stars);
            campaign.Save(file);
        }
        clock.Seconds+=3600;
        campaign=Workshop.Load(file,clock);
        Check(campaign.Flasks.Attempts==20 && campaign.Flasks.Next()==(level<100));
    }
    clock.Seconds=0;
    var practice=new Workshop(rng,clock);
    Check(practice.Flasks.Gems==250 && !practice.Flasks.Pour(0,1) && practice.Flasks.Attempts==20);
    Check(practice.Flasks.Pour(0,2) && practice.Flasks.CanUndo && practice.Flasks.Attempts==19);
    practice.Save(file);
    // Version 6 stored Level before the wallet and had no records or suspended board.
    var currentSave=File.ReadAllBytes(file);
    var previousSave=currentSave[..208].Concat(currentSave[624..628]).Concat(currentSave[208..224])
        .Concat(currentSave[629..^1]).ToArray();
    BitConverter.GetBytes(6).CopyTo(previousSave,0);
    File.WriteAllBytes(file,previousSave);
    var flaskMigration=Workshop.Load(file,clock);
    Check(flaskMigration.Flasks.Moves==1 && flaskMigration.Flasks.Height(2)==2 && flaskMigration.Flasks.CanUndo);
    flaskMigration.Save(file);
    var loaded=Workshop.Load(file,clock).Flasks;
    Check(loaded.Undo() && loaded.Gems==240 && loaded.Moves==0 && !loaded.Undo());
    for(int n=0;n<19;n++) Check(loaded.Restart() && loaded.Pour(0,2));
    Check(!loaded.Restart() && loaded.Attempts==0 && loaded.BuyAttempt() && loaded.Gems==140);
    clock.Seconds=3599;
    Check(!loaded.Recover() && loaded.NextAttempt==1);
    clock.Seconds++;
    Check(loaded.Recover() && loaded.Attempts==2);
    clock.Seconds=0;
    Console.WriteLine("100 flask solutions passed");
    game.Save(file);
    var fixture=File.ReadAllBytes(file);
    var v5=fixture[..208];
    BitConverter.GetBytes(5).CopyTo(v5,0);
    BitConverter.GetBytes(17).CopyTo(v5,91);
    v5[171]=1;
    File.WriteAllBytes(file,v5);
    var oldAccount=Workshop.Load(file,clock);
    Check(oldAccount.Gems==17 && oldAccount.Flasks.Gems==250 && oldAccount.Restart().Gems==250);
    Check(Enumerable.Range(7,94).All(l=>Workshop.LevelGems(l)%10==0));
    var legacy = fixture[..158];
    BitConverter.GetBytes(4).CopyTo(legacy,0);
    File.WriteAllBytes(file,legacy);
    var migrated=Workshop.Load(file,clock);
    Check(migrated.Profile.WorkshopStarted && !migrated.TradeStar(true) && migrated.Profile.Stars==0);
    BitConverter.GetBytes(9).CopyTo(fixture,91);
    File.WriteAllBytes(file,fixture);
    var rich=Workshop.Load(file,clock);
    Check(!rich.MergeAll(7) && rich.MergeAll(8) && rich.Gems==1 && rich.MergePrice==0);
    var daily=rich;
    for(int pass=0;pass<4;pass++)
    {
        daily.Save(file);
        var d=File.ReadAllBytes(file);
        d[4]=d[5]=d[77]=d[78]=3;
        d[6]=d[7]=2;
        d[152]=0;
        File.WriteAllBytes(file,d);
        daily=Workshop.Load(file,clock);
        Check(daily.Move(2,3) && daily.Complete(0));
    }
    Check(daily.Profile.Earned==4);
    for(int level=0;level<3;level++)
    for(int attempt=0;attempt<2;attempt++)
    {
        var round=new PairRound(level,rng,daily.Profile);
        var pairs=Enumerable.Range(0,round.Count).GroupBy(i=>round[i]).ToArray();
        if (attempt==0)
        {
            round.Turn(0);
            round.Turn(pairs[1].First());
            round.Resolve();
        }
        foreach(var pair in pairs)
        {
            round.Turn(pair.First());
            round.Turn(pair.Last());
            round.Resolve(20000+attempt*10000+level);
        }
        Check(daily.Profile.BestMoves(level)==round.Count/2+1-attempt && daily.Profile.BestTime(level)==20000+level);
    }
    Check(daily.Profile.Stars==10 && daily.Profile.Earned==10);
    Check(daily.Flasks.Exchange() && daily.Flasks.Gems==350 && daily.Profile.Stars==9);
    daily.Profile.PairSound=false;
    daily=daily.Restart();
    Check(daily.TradeStar(false) && daily.TradeStar(true) && daily.Gems==350 && daily.Energy==250);
    daily.Save(file);
    daily=Workshop.Load(file,clock);
    Check(daily.Profile.Stars==7 && daily.Profile.Earned==10 && !daily.Profile.PairSound &&
        daily.Profile.BestTime(2)==20002 && daily.Profile.BestMoves(1)==10);
    clock.Seconds=86400;
    Check(daily.Profile.Earned==0 && daily.Profile.Stars==7);
    clock.Seconds=0;
    fixture[77]=fixture[78]=fixture[152]=3;
    fixture[155]=2;
    fixture[4]=3;
    File.WriteAllBytes(file,fixture);
    var three=Workshop.Load(file,clock);
    Check(three.Length(0)==3 && !three.Ready(0) && !three.Complete(0));
    fixture[5]=3;
    File.WriteAllBytes(file,fixture);
    three=Workshop.Load(file,clock);
    Check(three.Complete(0) && three.Gems==11 && three.Energy==201 && three.Xp==3);
    for(int tier=2;tier<=10;tier++)
    {
        fixture[77]=fixture[78]=(byte)(tier+1);
        fixture[152]=0;
        fixture[155]=1;
        File.WriteAllBytes(file,fixture);
        var priced=Workshop.Load(file,clock);
        Check(priced.Bonus(0)==new[]{1,3,5,10,20,50,100,150,250}[tier-2]);
        Check(priced.Bonus(0,true)==new[]{1,3,5,10,20,50,50,75,100}[tier-2]);
    }
    BitConverter.GetBytes(3).CopyTo(fixture,0);
    fixture[77]=2;
    File.WriteAllBytes(file,fixture[..152]);
    var upgraded=Workshop.Load(file,clock);
    Check(upgraded.Request(0,0)==3 && upgraded.Gems==9 && upgraded.Length(0)==2);
    var old = Enumerable.Repeat((byte)2,63).ToArray();
    old[1]=1; old[2]=12; old[3]=23;
    File.WriteAllBytes(file,old);
    var migration = Workshop.Load(file);
    Check(migration.Stored(0)==2 && migration.Full && migration.Amount(34)==1);
    Check(migration.Generate(1)==-1 && migration.Energy==200);
    game.Sound = false;
    game.Save(file);
    var snapshot = File.ReadAllBytes(file);
    foreach (var (level,limit,timeout) in new[]{(1,15,10),(2,20,20),(10,30,45),(18,45,60)})
    {
        clock.Seconds = 0;
        BitConverter.GetBytes(level).CopyTo(snapshot,83);
        BitConverter.GetBytes(100).CopyTo(snapshot,91);
        File.WriteAllBytes(file,snapshot);
        var charged = Workshop.Load(file,clock);
        Check(!charged.Sound && charged.Capacity(0)==limit);
        for(int i=0;i<limit;i++)
        {
            int pos=charged.Generate(7);
            Check(pos>=0);
            charged.Remove(pos);
        }
        Check(charged.Generate(7)<0 && charged.Energy==200-limit && charged.Generate(9)>=0);
        charged.Save(file);
        charged=Workshop.Load(file,clock);
        Check(charged.Remaining(0)==timeout && charged.SkipPrice(0)==(timeout>30?100:50));
        clock.Seconds=Math.Max(0,timeout-30);
        Check(charged.Skip(0) && charged.Gems==50 && !charged.Skip(0));
        clock.Seconds=timeout;
        Check(Workshop.Load(file,clock).Available(0)==limit);
    }
    clock.Seconds=0;
    game.Save(file);
    snapshot=File.ReadAllBytes(file);
    BitConverter.GetBytes(0).CopyTo(snapshot,95);
    BitConverter.GetBytes(2).CopyTo(snapshot,0);
    File.WriteAllBytes(file,snapshot[..111]);
    clock.Seconds=181;
    game=Workshop.Load(file,clock);
    Check(game.Energy==3);
    clock.Seconds=240;
    Check(game.Recover() && game.Energy==4);
    clock.Seconds=20000;
    Check(game.Recover() && game.Energy==200);
    Check(game.SetPassword("secret1") && !game.SetPassword("secret2"));
    game.Save(file);
    game=Workshop.Load(file,clock);
    Check(!game.Refill("incorrect") && game.Refill("secret1") && game.Energy==300);
    Check(!game.Transfer(0,7) && game.Transfer(0,21) && game.Stored(0)==2);
    Check(game.Transfer(0,-1) && game.Stored(0)==0 && game.Gems==250);

    // Prepare deterministic board and order fixtures using the version 4 layout.
    game.Save(file);
    var data=File.ReadAllBytes(file);
    Array.Fill(data,(byte)60,4+14,3);
    Array.Fill(data,(byte)64,4+17,4);
    Array.Fill(data,(byte)64,4+35,3);
    data[4+21]=data[4+22]=64;
    File.WriteAllBytes(file,data);
    game=Workshop.Load(file,clock);
    Check(!game.Move(21,22));
    Check(!game.Exchange(60,true) && game.Exchange(64,true) && game.Energy==310 && game.Exchange(64,false) && game.Exchange(64,false));
    Check(!game.Exchange(60,true) && game.Unlock() && game.Slots==3 && game.Gems==250);
    var fresh=game.Restart();
    Check(fresh.HasPassword && fresh.Refill("secret1") && fresh.Slots==2 && fresh.Gems==250);
    int previous=1;
    for(int n=0;n<150 && game.Level<100;n++)
    {
        Check(Enumerable.Range(0,game.Length(0)).All(j=>Workshop.Tier(game.Request(0,j))>=2));
        game.Save(file);
        data=File.ReadAllBytes(file);
        data[4]=data[77]=data[78]=11;
        data[152]=data[155]=0;
        data[5]=0;
        File.WriteAllBytes(file,data);
        game=Workshop.Load(file,clock);
        Check(!game.Complete(0));
        data[5]=11;
        File.WriteAllBytes(file,data);
        game=Workshop.Load(file,clock);
        int gems=game.Gems;
        Check(game.Bonus(0)==500 && game.Complete(0));
        Check(game.Level>=previous && game.Gems==gems+500+Enumerable.Range(previous+1,game.Level-previous).Sum(Workshop.LevelGems));
        previous=game.Level;
    }
    Check(game.Level==100 && game.MaxEnergy==2180 && game.Energy==10210);
    Check(Enumerable.Range(0,4).All(f=>game.Rank(f)==4));
    while(game.Slots<10) Check(game.Unlock());
    Check(!game.Unlock());
}
finally { File.Delete(file); }

AppBuilder.Configure<App>().UseSkia()
    .UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false })
    .SetupWithoutStarting();
var played = new List<string>();
GameAudio.Play = played.Add;
var board = new MagicBoard { Width = 700, Height = 900 };
var window = new Window { Content = board, Width = 700, Height = 900 };
window.Show();
void Drag(Point a, Point b)
{
    window.MouseDown(a, MouseButton.Left);
    window.MouseMove(b);
    window.MouseUp(b, MouseButton.Left);
}
Drag(new(50, 350), new(50, 450));
Check(board.Game[21] == 0 && board.Game[28] == 3);
Drag(new(50, 150), new(50, 150));
Check(board.Game.Energy==200 && board.Selected==7);
Drag(new(50,150),new(50,150));
Check(board.Game.Energy == 199 && board.Game.Amount(2) == 1);
Drag(new(250, 350), new(250, 350));
Drag(new(250, 450), new(250, 450));
Check(board.Game[30] == 13 && board.Game[23]==13);
Drag(new(250,350),new(250,450));
Check(board.Game[30]==14);
Check(played.SequenceEqual(new[]{"merge","spawn","merge"}));
board.Game.Sound=false;
Drag(new(50,150),new(50,150));
window.MouseDown(new Point(50,150),MouseButton.Left);
void Pump(int ms)
{
    using var stop=new CancellationTokenSource(ms);
    Avalonia.Threading.Dispatcher.UIThread.MainLoop(stop.Token);
}
Pump(3500);
window.MouseUp(new Point(50,150),MouseButton.Left);
Console.WriteLine($"After hold {board.Game.Energy} {board.Game.Remaining(0)}");
bool holdWorked=board.Game.Energy==185 && board.Game.Remaining(0)>0;
Check(played.Count==3);
GameAudio.Play=null;

window.Close();

var shell = new Window { Width = 360, Height = 740, Content = new AlisGames.Views.MainView() };
shell.Show();
void Snapshot(string name)
{
    Pump(650);
    using var frame = shell.CaptureRenderedFrame();
    if (args.Length > 0) frame!.Save(Path.Combine(args[0], name + ".png"), new Avalonia.Media.Imaging.PngBitmapEncoderOptions());
}
Snapshot("menu");
ClickButton("DailyButton");
Snapshot("daily");
ClickButton("Закрыть");
Pump(80);
var play = Avalonia.VisualTree.VisualExtensions.GetVisualDescendants(shell).OfType<Button>().Single(b => b.Name == "Play");
var center = play.TranslatePoint(new Point(play.Bounds.Width/2,play.Bounds.Height/2), shell)!.Value;
shell.MouseDown(center, MouseButton.Left);
shell.MouseUp(center, MouseButton.Left);
Snapshot("workshop");
Check(Avalonia.VisualTree.VisualExtensions.GetVisualDescendants(shell).OfType<MagicBoard>().Any());
void ClickButton(string title)
{
    var button = Avalonia.VisualTree.VisualExtensions.GetVisualDescendants(shell).OfType<Button>()
        .First(b => b.IsEffectivelyVisible && (b.Content?.ToString()?.StartsWith(title) == true || b.Name==title || Avalonia.Automation.AutomationProperties.GetName(b)==title));
    var point = button.TranslatePoint(new Point(button.Bounds.Width/2,button.Bounds.Height/2),shell)!.Value;
    shell.MouseDown(point,MouseButton.Left);
    shell.MouseUp(point,MouseButton.Left);
}
var liveBoard=Avalonia.VisualTree.VisualExtensions.GetVisualDescendants(shell).OfType<MagicBoard>().Single();
var beforeSelection=liveBoard.TranslatePoint(default,shell);
int gen=Enumerable.Range(0,Workshop.Count).First(i=>liveBoard.Game[i]==23);
var location=liveBoard.TranslatePoint(new Point(50+100*(gen%7),50+100*(gen/7)),shell)!.Value;
shell.MouseDown(location,MouseButton.Left);
shell.MouseUp(location,MouseButton.Left);
Snapshot("selected");
Check(liveBoard.Selected==gen && beforeSelection==liveBoard.TranslatePoint(default,shell));
foreach (var entry in new[]{("Special","special"),("Автообъединение","auto"),("Начать заново","reset"),("Коллекции","book"),("Склад","store"),("Ур.","levels"),("+","parent")})
{
    ClickButton(entry.Item1);
    Snapshot(entry.Item2);
    ClickButton("Закрыть");
    Avalonia.Threading.Dispatcher.UIThread.RunJobs();
}
var back = new Avalonia.Interactivity.RoutedEventArgs(TopLevel.BackRequestedEvent);
shell.RaiseEvent(back);
Check(back.Handled);
Snapshot("back");
ClickButton("Закрыть");
Avalonia.Threading.Dispatcher.UIThread.RunJobs();
ClickButton("Главное меню");
Snapshot("returned");
shell.Width=900;
shell.Height=600;
Snapshot("wide");
shell.Width=360;
shell.Height=740;
Pump(250);
ClickButton("Pairs");
Snapshot("choose");
ClickButton("Средне");
Snapshot("pairs");
ClickButton("Карта 1");
Snapshot("flipped");
var score=Avalonia.VisualTree.VisualExtensions.GetVisualDescendants(shell).OfType<TextBlock>().Single(b=>b.Name=="Score");
var running=score.Text;
Pump(250);
Check(score.Text!=running);
Check(Avalonia.VisualTree.VisualExtensions.GetVisualDescendants(shell).OfType<CardArt>().Any(c=>c.IsEffectivelyVisible && c.Item>0));
ClickButton("Сложность");
var stopped=score.Text;
Snapshot("change");
Check(stopped==score.Text);
ClickButton("Сложно");
Snapshot("hard");
ClickButton("Сложность");
Snapshot("change2");
ClickButton("Легко");
Snapshot("easy");

// Drive the real confirmation dialog without touching the player's save.
var mergeFile=Path.GetTempFileName();
try
{
    new Workshop().Save(mergeFile);
    var bytes=File.ReadAllBytes(mergeFile);
    BitConverter.GetBytes(10).CopyTo(bytes,91);
    new byte[]{3,14,4,15,3,3}.CopyTo(bytes,77);
    Array.Clear(bytes,152,3);
    File.WriteAllBytes(mergeFile,bytes);
    var page=new MagicPage(mergeFile);
    shell.Content=page;
    Snapshot("before-merge");
    var orders=page.FindControl<StackPanel>("Orders")!;
    bool Checked(int index) => Avalonia.VisualTree.VisualExtensions.GetVisualDescendants(orders.Children[index])
        .OfType<TextBlock>().Any(x=>x.Text?.Contains('✓')==true);
    Check(Checked(0) && !Checked(1) && !Checked(2));
    Check(Workshop.Load(mergeFile).PreviewMerge().LostOrders.SequenceEqual(new[]{1}));
    ClickButton("Автообъединение");
    Pump(100);
    ClickButton("Подтвердить");
    Pump(1550);
    Snapshot("after-merge");
    var saved=Workshop.Load(mergeFile);
    Check(saved.Amount(3)==0 && saved.Amount(14)==0 && !saved.Ready(0) && !saved.Complete(0));
    Check(!Checked(0) && Checked(1) && !Checked(2));
    var pos=orders.Children[0].TranslatePoint(new Point(30,30),shell)!.Value;
    shell.MouseDown(pos,MouseButton.Left);
    shell.MouseUp(pos,MouseButton.Left);
    Pump(120);
    var confirm=Avalonia.VisualTree.VisualExtensions.GetVisualDescendants(shell).OfType<GameButton>()
        .Single(b=>b.IsEffectivelyVisible && b.Symbol=="Подтвердить");
    Check(!confirm.IsEnabled);
    Check(saved.Collected(0)==0 && saved.Collected(2)==0);
    foreach (int source in new[]{7,9})
    {
        int a=saved.Generate(source), b=saved.Generate(source);
        Check(saved.Move(a,b));
    }
    Check(saved.Ready(0) && !saved.Ready(2) && saved.Collected(2)==1);
    Check(saved.Complete(0));

}
finally { File.Delete(mergeFile); }
var flaskFile=Path.GetTempFileName();
try
{
    var progress=new Workshop(rng,clock);
    progress.Save(flaskFile);
    var screen=new FlasksPage(flaskFile);
    shell.Content=screen;
    shell.MouseMove(new Point(185,125));
    Snapshot("flasks");
    void TapTube(int i)
    {
        var art=screen.FindControl<TubeArt>("Board")!;
        var point=art.TranslatePoint(new Point(art.Bounds.Width*(i+.5)/art.Game!.Count,art.Bounds.Height/2),shell)!.Value;
        shell.MouseDown(point,MouseButton.Left);
        shell.MouseUp(point,MouseButton.Left);
        Pump(50);
    }
    TapTube(0);
    var pouring=screen.FindControl<TubeArt>("Board")!;
    void Frame(int i)
    {
        if (args.Length<2 || args[1]!="capture") return;
        using var frame=shell.CaptureRenderedFrame();
        frame!.Save(Path.Combine(args[0],$"pour-{i:D2}.png"), new Avalonia.Media.Imaging.PngBitmapEncoderOptions());
    }
    Frame(0);
    TapTube(2);
    Check(pouring.IsPouring);
    if (args.Length>1 && args[1]=="capture")
    {
        var elapsed=System.Diagnostics.Stopwatch.StartNew();
        for(int i=1;i<=29;i++)
        {
            Pump(Math.Max(1,(int)((i-1)*50-elapsed.ElapsedMilliseconds)));
            Frame(i);
        }
        Pump(150);
    }
    else
    {
        Snapshot("pour");
        Pump(900);
    }
    Check(!pouring.IsPouring);
    Check(Workshop.Load(flaskFile,clock).Flasks.CanUndo);
    ClickButton("Undo");
    Pump(160);
    ClickButton("Accept");
    Pump(160);
    Check(Workshop.Load(flaskFile,clock).Flasks.Gems==240);
    TapTube(0); TapTube(2);
    Pump(1470);
    TapTube(1); TapTube(0);
    Pump(530);
    Snapshot("burst");
    Pump(610);
    TapTube(1); TapTube(2);
    Pump(1380);
    Snapshot("cleared");
    Check(Workshop.Load(flaskFile,clock).Flasks.Won);
    var dual=new Workshop(rng,clock);
    Check(dual.Flasks.BuyExtra());
    dual.Save(flaskFile);
    screen=new FlasksPage(flaskFile);
    shell.Content=screen;
    Pump(300);
    var dualBoard=screen.FindControl<TubeArt>("Board")!;
    played.Clear();
    GameAudio.Play=played.Add;
    TapTube(0); TapTube(2);
    TapTube(1); TapTube(0); TapTube(2);
    Check(dualBoard.Selected==1 && dualBoard.IsBusy(0) && dualBoard.IsBusy(2));
    TapTube(3);
    Check(Enumerable.Range(0,4).All(dualBoard.IsBusy));
    Snapshot("dual");
    Pump(1050);
    Check(!dualBoard.IsPouring && played.Count(x=>x.StartsWith("pour"))==2);
    var saved=Workshop.Load(flaskFile,clock).Flasks;
    Check(saved.Moves==2 && saved.Height(3)==1 && saved.Attempts==19);
    Check(saved.BuyExtra() && saved.ExtraCount==2 && saved.Gems==50 && !saved.BuyExtra());
    Check(saved.Restart() && saved.Count==5 && saved.Capacity(3)==1 && saved.Capacity(4)==1);
    GameAudio.Play=null;
    for (int level=1;level<97;level++)
    {
        string steps=FlaskSolutions.All[level-1];
        for (int j=0;j<steps.Length && !progress.Flasks.Won;j+=2)
            Check(progress.Flasks.Pour(steps[j]-'A',steps[j+1]-'A'));
        clock.Seconds+=3600;
        Check(progress.Flasks.Next());
    }
    progress.Save(flaskFile);
    screen=new FlasksPage(flaskFile);
    shell.Content=screen;
    Snapshot("mystery");
    ClickButton("Levels");
    Snapshot("levels");
    ClickButton("Level96");
    Pump(300);
    Check(Workshop.Load(flaskFile,clock).Flasks.IsReplay);
    ClickButton("Levels");
    Pump(250);
    ClickButton("↩");
    Pump(250);
    Check(Workshop.Load(flaskFile,clock).Flasks.Level==97);
    ClickButton("Numbers");
    Snapshot("numbered");
    ClickButton("Numbers");
    ClickButton("Reveal");
    Pump(150);
    ClickButton("Accept");
    Pump(150);
    ClickButton("Extra");
    Pump(150);
    ClickButton("Accept");
    Pump(160);
    ClickButton("Extra");
    Pump(150);
    ClickButton("Accept");
    Snapshot("helpers");
    var original=Workshop.Load(flaskFile,clock);
    Check(original.Flasks.ExtraCount==2);
    ClickButton("NewGameButton");
    Snapshot("reset-flasks");
    ClickButton("Закрыть");
    Pump(100);
    Check(Workshop.Load(flaskFile,clock).Flasks.Level==97);
    ClickButton("NewGameButton");
    Pump(100);
    ClickButton("Accept");
    Pump(150);
    var reset=Workshop.Load(flaskFile,clock);
    Check(reset.Flasks.Level==1 && reset.Flasks.Gems==250 && reset.Flasks.Attempts==20);
    Check(!reset.Flasks.Extra && !reset.Flasks.Active && !reset.Flasks.Won && reset.Flasks.Moves==0);
    Check(reset.Profile.Stars==original.Profile.Stars && reset.Gems==original.Gems);
    Check(Enumerable.Range(0,Workshop.Count).All(i=>reset[i]==original[i]));
}
finally { File.Delete(flaskFile); }
shell.Close();
Check(holdWorked);


Console.WriteLine("Workshop checks passed");

sealed class ManualTime : TimeProvider
{
    public long Seconds;
    public override DateTimeOffset GetUtcNow() => DateTimeOffset.FromUnixTimeSeconds(Seconds);
}
