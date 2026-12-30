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

void CheckPuzzles()
{
    var clock=new ManualTime();
    var root=new Workshop(time:clock);
    var game=root.Puzzle;
    var file=Path.GetTempFileName();
    try
    {
        Check(game.Attempts==5 && !game.Begin(3,0) && !game.Unlock(3));
        Check(root.SetPassword("puzzle-check"));
        int earned=250;
        foreach(int d in new[]{1,1,1,0,2,3,4,5})
        {
            int id=d==1 ? (game.Stars(0)==0 ? 0 : game.Stars(1)==0 ? 1 : 2) : 25;
            Check(game.Begin(id,d) && game.Attempts==4 && !game.Begin(id,d));
            Check(game.Parts.Length==new[]{24,54,96,216,384,600}[d]);
            game.Drop(0,100,100);
            Check(game.Drop(1,100.15,100.05));
            game.Store(0,2);
            Check(game.Parts[1].Box==2);
            root.Save(file);
            root=Workshop.Load(file,clock);
            game=root.Puzzle;
            Check(root.HasPassword && game.Parts[0].Box==2 && game.Parts[1].Box==2 && game.Attempts==4);
            Check(root.Profile.Progress(DailyGoal.PuzzleJoin)>=1);
            Check(game.Drop(2,game.Parts[0].X,game.Parts[0].Y,2));
            Check(game.Parts[2].Box==2 && game.Joined==2);
            game.EmptyBox(2);
            Check(game.Parts.All(p=>p.Box==0));
            game.Drop(1,100,100);
            for(int i=3;i<PuzzleGame.CountAt(d);i++) Check(game.Drop(i,100,100));
            Check(root.Profile.Progress(DailyGoal.PuzzleWin)==1 && root.Profile.Progress(DailyGoal.PuzzleJoin)==10);
            earned+=PuzzleGame.Prizes[d];
            Check(!game.Active && game.Gems==earned && game.Available(3)==(game.Stars(2)!=0));
            clock.Seconds+=7199;
            Check(!game.Recover() && game.Attempts==4);
            clock.Seconds++;
            Check(game.Recover() && game.Attempts==5);
        }
        Check(!game.Available(4) && game.Unlock(23) && game.Gems==earned-3000);
        Check(game.Begin(175,5));
        game.End();
        Check(game.Attempts==4 && game.BuyAttempt() && game.Attempts==5 && game.Gems==earned-5000);
        Check(game.Begin(175,5));
        root.Save(file);
        root=Workshop.Load(file,clock);
        Check(root.RefillPuzzle("puzzle-check",1,50) && root.Puzzle.Attempts==5 && root.Puzzle.ImageId==175);
        Check(root.Restart().Puzzle.Active);
        Console.WriteLine("Puzzle checks passed");
    }
    finally { File.Delete(file); }
}
CheckPuzzles();
if(args.Contains("--puzzles")) return;
var profileRoot=Directory.CreateTempSubdirectory("AlisGames-");
try
{
    var original=Path.Combine(profileRoot.FullName,"magic-v1.bin");
    var existing=new Workshop();
    Check(existing.Flasks.Pour(0,2));
    existing.Save(original);
    byte[] untouched=File.ReadAllBytes(original);
    var players=new PlayerProfiles(profileRoot.FullName);
    var alisa=players.Active;
    Check(alisa.Name=="Alisa" && players.SavePath==original);
    players.Create("  Вика  ");
    var second=players.Active;
    var otherFile=players.SavePath;
    Check(second.Name=="Вика" && otherFile!=original && Workshop.Load(otherFile).Flasks.Attempts==10);
    new Workshop().Save(otherFile);
    players=new PlayerProfiles(profileRoot.FullName);
    Check(players.Active==second && players.All.Count==2);
    try { players.Create("вика"); Check(false); } catch(ArgumentException) {}
    players.Select(alisa);
    Check(Workshop.Load(players.SavePath).Flasks.Attempts==9);
    try { players.Delete(second,"Alisa"); Check(false); } catch(ArgumentException) {}
    Check(File.Exists(otherFile));
    players.Select(second);
    players.Delete(second,"Вика");
    Check(!File.Exists(otherFile) && new PlayerProfiles(profileRoot.FullName).Active==alisa);
    try { players.Delete(alisa,"Alisa"); Check(false); } catch(ArgumentException) {}
    Check(File.ReadAllBytes(original).SequenceEqual(untouched));
    Console.WriteLine("Player profiles passed");
}
finally { profileRoot.Delete(true); }

{
    string honeyFile=Path.GetTempFileName();
    try
    {
        var root=new Workshop();
        root.Save(honeyFile);
        var baseline=File.ReadAllBytes(honeyFile);
        int start=baseline.Length+2;
        var game=root.Honey;
        Check(game.Place(0,0) && game.Attempts==9);
        root.Save(honeyFile);
        var saved=File.ReadAllBytes(honeyFile);
        // A mixed centre must not pour away from either end of the line.
        using(var stream=File.OpenWrite(honeyFile))
        using(var writer=new BinaryWriter(stream))
        {
            stream.Position=start+31;
            for(int i=0;i<game.Count+3;i++)
            {
                byte[] pile=i==0 || i==2 ? [1,1,1,1] : i==game.Count ? [2,2,1,1] : [];
                writer.Write(pile.Length);
                writer.Write(pile);
            }
            stream.SetLength(stream.Position);
        }
        var lineGame=Workshop.Load(honeyFile).Honey;
        Check(lineGame.Place(0,1) && lineGame.Score==10);
        Check(lineGame.Steps[1].From==0 && lineGame.Steps[1].To==1 &&
              lineGame.Steps[2].From==2 && lineGame.Steps[2].To==1);
        Check(lineGame[1].SequenceEqual(new byte[]{2,2}) && !lineGame.Occupied(0) && !lineGame.Occupied(2));
        // The second colour jumps off the bridge and exposes a line of three.
        using(var stream=File.OpenWrite(honeyFile))
        using(var writer=new BinaryWriter(stream))
        {
            stream.Position=start+31;
            for(int i=0;i<game.Count+3;i++)
            {
                byte[] pile=i==0 || i==2 ? [1,1,1,1] : i==1 ? [1,1,2,2] : i==game.Count ? [2,2] : [];
                writer.Write(pile.Length);
                writer.Write(pile);
            }
            stream.SetLength(stream.Position);
        }
        var cascade=Workshop.Load(honeyFile).Honey;
        const int near=4;
        Check(cascade.Place(0,near) && cascade.Score==10 && !cascade.Occupied(1));
        // Previous layout used 133 cells at level 200. Its tray follows cell 132.
        File.WriteAllBytes(honeyFile,saved);
        using(var stream=File.OpenWrite(honeyFile))
        using(var writer=new BinaryWriter(stream))
        {
            writer.Write(215);
            stream.Position=start;
            writer.Write(200);
            stream.Position=start+22;
            writer.Write(1450);
            stream.Position=start+31;
            for(int i=0;i<136;i++)
            {
                writer.Write(i>=132 ? 1 : 0);
                if(i>=132) writer.Write((byte)(i-131));
            }
            stream.SetLength(stream.Position);
        }
        var previousGame=Workshop.Load(honeyFile);
        Check(previousGame.Honey.Count==133 && previousGame.Honey[132][0]==1 && previousGame.Honey[135][0]==4);
        previousGame.Save(honeyFile);
        var reloadedHoney=Workshop.Load(honeyFile).Honey;
        Check(reloadedHoney.Score==1450 && reloadedHoney.Restart() && reloadedHoney.Count==207);
        // Version 315 used a larger board and the old attempt cap.
        File.WriteAllBytes(honeyFile,saved);
        using(var stream=File.OpenWrite(honeyFile))
        using(var writer=new BinaryWriter(stream))
        {
            writer.Write(315);
            stream.Position=start;
            writer.Write(200);
            stream.Position=start+8;
            writer.Write(18);
            stream.Position=start+22;
            writer.Write(2000);
            stream.Position=start+31;
            for(int i=0;i<220;i++)
            {
                writer.Write(i>=217 ? 1 : 0);
                if(i>=217) writer.Write((byte)15);
            }
            stream.SetLength(stream.Position);
        }
        var expandedGame=Workshop.Load(honeyFile);
        Check(expandedGame.Honey.Count==217 && expandedGame.Honey.Attempts==10);
        Check(expandedGame.Honey[219][0]==15 && expandedGame.Honey.Target==4780);
        expandedGame.Save(honeyFile);
        var retained=Workshop.Load(honeyFile).Honey;
        Check(retained.Count==217 && retained.Score==2000 && !retained.Won);
        Check(retained.Restart() && retained.Count==207);
        // Pre-daily save: no two counters in Profile, no legacy flag after batch.
        BitConverter.GetBytes(115).CopyTo(baseline,0);
        File.WriteAllBytes(honeyFile,baseline.Concat(saved[start..(start+30)]).Concat(saved[(start+31)..]).ToArray());
        var migrated=Workshop.Load(honeyFile);
        Check(migrated.Honey.Attempts==9 && migrated.Honey[0].SequenceEqual(game[0]));
        migrated.Save(honeyFile);
        Check(Workshop.Load(honeyFile).Honey[0].SequenceEqual(game[0]));
        Check(!game.Move(0,0) && !game.Break(1) && game.Gems==250);
        Check(game.Move(0,1) && game.Break(1) && game.Refresh() && game.Gems==25);
        root.Save(honeyFile);
        root=Workshop.Load(honeyFile);
        game=root.Honey;
        Check(game.Attempts==9 && game.Gems==25 && game.Restart());
        int previousSize=0, mixed=0;
        var sizes=new HashSet<int>();
        for(int level=1;level<=200;level++)
        {
            Check(game.Count==9+3*((level-1)/3));
            Check(game.Target==2*(50+10*((level-1)*3/4)+5*Math.Max(0,level-30)));
            Check(game.Cells.Count(c=>c.Unlock>0)==(level<3 ? 0 : level==3 ? 1 : 3+(level-4)/4));
            if(level==200) Check(game.Cells.Max(c=>c.Q)>=13 && game.Cells.Max(c=>c.R+c.Q/2)>=13);
            previousSize=game.Count;
            foreach(var pile in game.Snapshot().Skip(game.Count)) sizes.Add(pile.Length);
            Check(game.Snapshot().Skip(game.Count).All(stack=>stack.Distinct().Count()==1));
            if(level is 3 or 8 or 16 or 25 or 35 or 45 or 55 or 65 or 75 or 87 or 100)
                Check(game[game.Count][0]==Honeycomb.ColorsAt(level));
            Check(game.Level==level && game.Cells.DistinctBy(c=>(c.Q,c.R)).Count()==game.Count);
            Check(game.Cells.Any(c=>c.Unlock>0)==(level>=3) && game.Cells.All(c=>c.Unlock<game.Target));
            root.Save(honeyFile);
            var trialHoney=Workshop.Load(honeyFile).Honey;
            if(level==100) Check(trialHoney[game.Count][0]==15);
            if(trialHoney.Gems<Honeycomb.RefreshCost)
            {
                using(var funded=File.OpenWrite(honeyFile))
                {
                    funded.Position=start+4;
                    funded.Write(BitConverter.GetBytes(250));
                }
                trialHoney=Workshop.Load(honeyFile).Honey;
            }
            Check(trialHoney.Refresh());
            mixed+=trialHoney.Snapshot().Skip(game.Count).Count(p=>p.Distinct().Count()>1);
            using(var stream=File.OpenWrite(honeyFile))
            using(var writer=new BinaryWriter(stream))
            {
                stream.Position=start+8;
                writer.Write(20);
                stream.Position=start+22;
                writer.Write(game.Target-10);
                writer.Write(1);
                writer.Write(false);
                for(int i=0;i<game.Count+3;i++)
                {
                    int n=i==0 && level==1 ? 11 : (i==3 && level==1 || i>=game.Count) ? 5 : 0;
                    writer.Write(n);
                    for(int j=0;j<n;j++) writer.Write((byte)(level==1 && i<game.Count && j<5 ? 2 : 1));
                }
                stream.SetLength(stream.Position);
            }
            root=Workshop.Load(honeyFile);
            game=root.Honey;
            Check(game.Attempts==10);
            if(level>1) Check(game.Place(1,0));
            Check(game.Place(0,1) && game.Won && game.Steps.Any(s=>s.To==-2));
            if(level==1)
            {
                Check(game.Score==game.Target-10+42 && game.Steps.Count(s=>s.To==-2 && s.Multiplier==2)==2);
                root.Save(honeyFile);
                root=Workshop.Load(honeyFile);
                game=root.Honey;
                Check(root.Profile.Progress(DailyGoal.Honey)==21 && root.Profile.Progress(DailyGoal.HoneyLevel)==1);
            }
            Check(game.Next()==(level<200));
        }
        Check(sizes.Contains(1) && sizes.Contains(2) && mixed>=150 && previousSize==207 && Honeycomb.ColorsAt(200)==15);
        Console.WriteLine($"200 honey levels passed, mixed second offers {mixed}/600");
    }
    finally { File.Delete(honeyFile); }
}
var rng = new Random(10);
for (int f=0; f<4; f++)
for (int rank=1; rank<=6; rank++)
{
    var drops = Enumerable.Range(0,5000).Select(_=>Workshop.Drop(f,rank,rng)).ToArray();
    Check(drops.All(x=>Workshop.Family(x)==f && !Workshop.Source(x)));
    Check(drops.Distinct().Count()==new[] {0,1,2,4,6,8,8}[rank]);
    Check(drops.Max(x=>Workshop.Tier(x))==(rank>=5 ? 4 : Math.Clamp(rank-1,1,3)));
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

// Reproduce the old starting board and v7 save for migration and interaction tests.
static byte[] LegacyPrefix(string path)
{
    var bytes=File.ReadAllBytes(path);
    return bytes[..208].Concat(bytes[210..^(8+Crystals.SaveSize)]).ToArray();
}
static byte[] OldBoard(string path, TimeProvider time)
{
    new Workshop(time:time).Save(path);
    var data=LegacyPrefix(path);
    BitConverter.GetBytes(7).CopyTo(data,0);
    for (int f=0; f<4; f++)
    {
        int id=Workshop.SourceId(f);
        data[4+7+2*f]=(byte)id;
        data[4+21+2*f]=data[4+28+2*f]=(byte)(id+1);
        data[4+42+2*f]=(byte)(id+2);
    }
    Array.Fill(data,(byte)3,77,6);
    Array.Clear(data,152,6);
    File.WriteAllBytes(path,data);
    return data;
}

var crystalTime=new ManualTime();
var tripleTime=new ManualTime();
var dailyTriples=new GameProfile(tripleTime);
var tripleCampaign=new Triples(dailyTriples,tripleTime,new Random(421));
bool seventh=false;
for(int level=1;level<=200;level++)
{
    int initial=tripleCampaign.Gems;
    var positions=Enumerable.Range(0,tripleCampaign.Count).Select(tripleCampaign.Position).ToArray();
    // Each half-step change starts a new layer.
    for(int first=0;first<positions.Length;)
    {
        int end=first+1;
        while(end<positions.Length && positions[end].X%2==positions[first].X%2) end++;
        var layer=positions[first..end].ToHashSet();
        foreach(var p in layer)
            Check(layer.Contains(new(12-p.X,p.Y)) && layer.Contains(new(p.X,12-p.Y)));
        first=end;
    }
    Check(tripleCampaign.Count==Triples.SizeAt(level) && tripleCampaign.Reward==Triples.RewardAt(level));
    Check(tripleCampaign.Level==level && tripleCampaign.Attempts==10);
    for(int i=tripleCampaign.Count-1;i>=0;i--)
    {
        int prior=tripleCampaign.Row.Length;
        Check(tripleCampaign.Pick(i) && !tripleCampaign.Full && tripleCampaign.Attempts==9);
        if(prior==6) { seventh=true; Check(tripleCampaign.Row.Length==4); }
        if(tripleCampaign.Match.Length==3) Check(!tripleCampaign.Undo());
        var row=tripleCampaign.Row.Select(tripleCampaign.Face).ToArray();
        Check(row.All(face=>Array.LastIndexOf(row,face)-Array.IndexOf(row,face)<=1));
    }
    Check(tripleCampaign.Won && tripleCampaign.Gems==initial+tripleCampaign.Reward);
    if(level==1) Check(dailyTriples.Stars==3 && dailyTriples.Progress(DailyGoal.Triples)==6);
    if(level==2) Check(dailyTriples.Stars==5 && dailyTriples.Earned==5);
    tripleTime.Seconds+=3600;
    Check(tripleCampaign.Recover() && tripleCampaign.Next()==(level<200));
}
Check(seventh);
Console.WriteLine("200 triple layouts passed");

var crystalProfile=new GameProfile(crystalTime);
var campaign3=new Crystals(crystalProfile,crystalTime,new Random(37));
Check(!campaign3.Play(7,8) && !campaign3.Play(0,0) && campaign3.Energy==50 && campaign3.Gems==250);
var formed=new HashSet<CrystalPower>();
for(int level=1;level<=200;level++)
{
    int balance=campaign3.Gems;
    Check(campaign3.GoalCount==Crystals.GoalCountAt(level));
    if(level==20)
        for(int n=0;n<3;n++) Check(Crystals.GoalColor(level,n)==n+1 && Crystals.GoalAmount(level,n)==23-5*n);
    Check(campaign3.NewShields.Count==(level<10 ? 0 : Math.Min(12,1+level/10)));
    foreach(int pos in campaign3.NewShields)
        Check(pos%8 is >=1 and <=6 && pos/8 is >=1 and <=8 && Crystals.Layers(campaign3[pos])==Crystals.LayersAt(level));
    bool cyan=false,shield=campaign3.NewShields.Count>0;
    while(!campaign3.Won)
    {
        if(campaign3.Energy==0) { crystalTime.Seconds+=15000; campaign3.Recover(); }
        var move=campaign3.FindMove()!.Value;
        int special=Enumerable.Range(0,80).FirstOrDefault(i=>Crystals.Power(campaign3[i])!=0,-1);
        if(special>=0) move=(special,special);
        int power=campaign3.Energy;
        Check(campaign3.Play(move.A,move.B) && campaign3.Energy==power-1+campaign3.BonusEnergy);
        cyan|=Enumerable.Range(0,80).Any(i=>Crystals.Color(campaign3[i])==6);
        shield|=Enumerable.Range(0,80).Any(i=>Crystals.Shielded(campaign3[i]));
        foreach(var wave in campaign3.Waves)
            for(int i=0;i<Crystals.Count;i++)
                if(wave.Cleared[i]!=wave.Before[i] && Crystals.Power(wave.Cleared[i])!=0)
                    formed.Add(Crystals.Power(wave.Cleared[i]));
    }
    Check(cyan==(level>=5) && shield==(level>=10) && campaign3.ColorsDone && campaign3.ShieldsRemoved>=campaign3.ShieldTarget);
    Check(campaign3.Gems==balance+campaign3.Reward+campaign3.Bonus && campaign3.BuyPower(CrystalPower.Prism)<0);
    Check(campaign3.Reward%10==0 && campaign3.MaxEnergy==50+5*(level-1));
    int beforeLevel=campaign3.Energy;
    var kept=Enumerable.Range(0,80).Select(i=>campaign3[i]).ToArray();
    Check(campaign3.Next()==(level<200));
    Check(campaign3.Energy==beforeLevel+(level<200 ? 5 : 0));
    Check(Enumerable.Range(0,80).All(i=>campaign3[i]==kept[i] || campaign3.NewShields.Contains(i) && Crystals.Color(campaign3[i])==kept[i]));
}
Check(formed.Count==3);
campaign3.ReplayFinal();
Check(!campaign3.Won && campaign3.Level==200 && campaign3.Progress==0);
Check(Enum.GetValues<DailyGoal>().Sum(GameProfile.Prize)==35);
Console.WriteLine("200 crystal levels passed");
var clock = new ManualTime();
var freshGame = new Workshop(rng,clock);
Check(freshGame.OrderCount==1 && freshGame.MergePrice==0 && freshGame[13]==34);
Check(Enumerable.Range(0,Workshop.Count).Count(i=>freshGame[i]!=0)==1);
Check(Enumerable.Range(0,freshGame.Length(0)).All(j=>Workshop.Family(freshGame.Request(0,j))==3));
var file = Path.GetTempFileName();
try
{
    // Emulate the previous single-strand layout at level 21, with and without Triples.
    foreach(bool withCards in new[]{false,true})
    {
        var oldNecklace=new Workshop(time:clock);
        if(withCards) Check(oldNecklace.Triples.Pick(17));
        Check(oldNecklace.Beads.Pick(0));
        oldNecklace.Save(file);
        var raw=File.ReadAllBytes(file).ToList();
        int offset=raw.Count-(23+2+1+6+4+1+1);
        raw[offset]=21;
        raw.RemoveRange(offset+23,2);
        raw.InsertRange(raw.Count-2,new byte[]{raw[offset+24],raw[offset+25]});
        raw.RemoveRange(withCards ? 212 : 210,2);
        raw[0]=(byte)(withCards ? 18 : 17);
        File.WriteAllBytes(file,raw.ToArray());
        var fromOld=Workshop.Load(file,clock);
        Check(fromOld.Beads.Level==21 && fromOld.Beads.Length==6 && fromOld.Beads.Threads==1 && fromOld.Beads.Strand.Count==1);
        fromOld.Save(file);
        Check(Workshop.Load(file,clock).Beads.Sample.SequenceEqual(fromOld.Beads.Sample));
    }
    var jewelry=new Workshop(time:clock);
    var necklace=jewelry.Beads;
    Check(necklace.Pick(0) && necklace.Undo() && necklace.Attempts==9 && !necklace.Undo());
    jewelry.Save(file);
    jewelry=Workshop.Load(file,clock);
    necklace=jewelry.Beads;
    Check(necklace.Active && necklace.Strand.Count==0 && necklace.Attempts==9);
    for(int i=0;i<necklace.Count;i++) Check(necklace.Pick((i+1)%necklace.Boxes.Count));
    if(necklace.Sample.SequenceEqual(necklace.Strand)) Check(necklace.Undo() && necklace.Pick(0));
    Check(!necklace.Submit() && necklace.Strand.Count==0 && necklace.Attempts==9);
    Check(necklace.BuyAttempt() && necklace.Attempts==10 && necklace.Gems==150);
    Check(jewelry.Triples.Pick(17) && jewelry.SetPassword("beads1"));
    for(int n=1;n<=200;n++)
    {
        Check(necklace.Threads==(n<=20 ? 1 : n<=55 ? 2 : n<=100 ? 3 : 4) && necklace.Length<=20);
        Check(n==1 || necklace.Count>=Beads.SizeAt(n-1));
        if(n==100) Check(necklace.Count==60);
        if(n==21 || n==56)
        {
            for(int i=0;i<=necklace.Length;i++) Check(necklace.Pick(Array.IndexOf(necklace.Boxes.ToArray(),necklace.Sample[i])));
            Check(necklace.Undo() && necklace.Strand.Count==necklace.Length && necklace.Undo());
            necklace.Restart();
            Check(necklace.BuyAttempt());
        }
        int balance=necklace.Gems;
        foreach(byte bead in necklace.Sample)
            Check(necklace.Pick(Array.IndexOf(necklace.Boxes.ToArray(),bead)));
        jewelry.Save(file);
        jewelry=Workshop.Load(file,clock);
        necklace=jewelry.Beads;
        Check(necklace.Level==n && necklace.Submit() && !necklace.Submit() && necklace.Gems==balance+Flasks.RewardAt(n));
        jewelry.Save(file);
        jewelry=Workshop.Load(file,clock);
        necklace=jewelry.Beads;
        if(n==1) Check(jewelry.Profile.Progress(DailyGoal.Beads)==4 && jewelry.Profile.Progress(DailyGoal.BeadLevel)==1);
        if(n==5) Check(jewelry.Profile.Earned==5 && jewelry.Profile.Stars==5);
        Check(necklace.Won && !necklace.Submit() && necklace.Next()==(n<200));
        clock.Seconds+=3600;
        Check(necklace.Recover() && necklace.Attempts==10);
    }
    Check(jewelry.Restart().Beads.Won && jewelry.Triples.Changed && jewelry.HasPassword);
    necklace.NewGame();
    Check(necklace.Level==1 && !necklace.Active && necklace.Gems==250 && jewelry.Triples.Changed);
    clock.Seconds=0;
    Console.WriteLine("200 necklace levels passed");
    // Convert a live 18-card session into the v13 level 2 layout (no count or daily counters).
    var oldCards=new Workshop(time:clock);
    Check(oldCards.Triples.Pick(17));
    oldCards.Save(file);
    var bytes14=File.ReadAllBytes(file);
    int countOffset=bytes14.Length-18*6-4;
    BitConverter.GetBytes(2).CopyTo(bytes14,countOffset-30);
    var bytes13=bytes14[..210].Concat(bytes14[212..countOffset]).Concat(bytes14[(countOffset+4)..]).ToArray();
    BitConverter.GetBytes(13).CopyTo(bytes13,0);
    File.WriteAllBytes(file,bytes13);
    var migratedCards=Workshop.Load(file,clock);
    Check(migratedCards.Triples.Level==2 && migratedCards.Triples.Count==18 && migratedCards.Triples.Row.Single()==17);
    migratedCards.Save(file);
    var resumedCards=Workshop.Load(file,clock);
    for(int i=16;i>=0;i--) Check(resumedCards.Triples.Pick(i));
    Check(resumedCards.Triples.Next() && resumedCards.Triples.Count==Triples.SizeAt(3));
    Check(resumedCards.Profile.Stars==3 && resumedCards.Profile.Progress(DailyGoal.Triples)==6);

    // Advance wall time with no dispatcher ticks. Compare resuming a suspended
    // session with a fresh load from exactly the same saved state.
    var dailyAccount=new Workshop(time:clock);
    while(dailyAccount.Profile.Earned<5 && dailyAccount.Crystals.Energy>0)
    {
        var puzzle=dailyAccount.Crystals;
        if(puzzle.Won) Check(puzzle.Next());
        if(dailyAccount.Profile.Progress(DailyGoal.Powers)<3) { int chosen=puzzle.BuyPower(CrystalPower.Flower); Check(puzzle.Play(chosen,chosen)); }
        else
        {
            var hint=puzzle.FindMove()!.Value;
            Check(puzzle.Play(hint.A,hint.B));
        }
    }
    dailyAccount.Save(file);
    var reloadDaily=Workshop.Load(file,clock);
    Check(reloadDaily.Profile.Earned==5 && reloadDaily.Profile.Stars==5);
    int wallet=reloadDaily.Crystals.Gems;
    Check(reloadDaily.Crystals.Exchange() && reloadDaily.Crystals.Gems==wallet+100 && reloadDaily.Profile.Stars==4);
    Check(reloadDaily.Restart().Crystals==reloadDaily.Crystals);
    var legacy9=LegacyPrefix(file).Concat(File.ReadAllBytes(file)[^8..]).ToArray();
    BitConverter.GetBytes(9).CopyTo(legacy9,0);
    File.WriteAllBytes(file,legacy9);
    Check(Workshop.Load(file,clock).Crystals.Level==1 && Workshop.Load(file,clock).Profile.Stars==5);
    var account=new Workshop(time:clock);
    var crystalGame=account.Crystals;
    var beforePower=Enumerable.Range(0,80).Select(i=>crystalGame[i]).ToArray();
    int flower=crystalGame.BuyPower(CrystalPower.Flower);
    Check(crystalGame.Energy==50 && crystalGame.Progress==0 && crystalGame.Gems==225);
    Check(Crystals.Color(crystalGame[flower])==beforePower[flower] && Crystals.Power(crystalGame[flower])==CrystalPower.Flower);
    Check(Enumerable.Range(0,80).Count(i=>beforePower[i]!=crystalGame[i])==1);
    account.Save(file);
    Check(Workshop.Load(file,clock).Crystals[flower]==crystalGame[flower]);
    int area=(flower%8 is 0 or 7 ? 2 : 3)*(flower/8 is 0 or 9 ? 2 : 3);
    Check(crystalGame.Play(flower,flower) && crystalGame.Waves[0].Cleared.Count(x=>x==0)==area);
    Check(crystalGame.Gems==225+(crystalGame.Won ? crystalGame.Reward+crystalGame.Bonus : 0) && crystalGame.Energy==49+crystalGame.BonusEnergy);
    clock.Seconds=299;
    account.Save(file);
    var resumed=Workshop.Load(file,clock);
    Check(resumed.Crystals.Energy==crystalGame.Energy && resumed.Crystals.SecondsLeft==(crystalGame.Energy<50 ? 1 : 0));
    Check(Enumerable.Range(0,80).All(i=>resumed.Crystals[i]==crystalGame[i]));
    clock.Seconds++;
    resumed.Crystals.Recover();
    Check(resumed.Crystals.Energy==Math.Max(50,crystalGame.Energy) && resumed.Crystals.Gems==crystalGame.Gems);
    Check(resumed.SetPassword("abcdef") && !resumed.RefillCrystals("wrong",100,100));
    Check(resumed.RefillCrystals("abcdef",300,1000) && resumed.Crystals.Energy==Math.Max(50,crystalGame.Energy)+300 && resumed.Crystals.Gems==crystalGame.Gems+1000);
    Check(resumed.Gems==250 && resumed.Flasks.Gems==250);
    foreach(var kind in new[]{CrystalPower.Star,CrystalPower.Prism})
    {
        var isolated=new Workshop(time:clock).Crystals;
        int chosen=isolated.BuyPower(kind);
        int color=Crystals.Color(isolated[chosen]);
        int expected=kind==CrystalPower.Star ? 17 : Enumerable.Range(0,80).Count(i=>Crystals.Color(isolated[i])==color);
        Check(isolated.Play(chosen,chosen) && isolated.Waves[0].Cleared.Count(x=>x==0)==expected);
        Check(isolated.Gems==250-Crystals.Price(kind)+(isolated.Won ? isolated.Reward+isolated.Bonus : 0));
    }
    // Put a protected trio on the top row, directly above a star.
    new Workshop(time:clock).Save(file);
    var puzzleData=File.ReadAllBytes(file);
    int start3=puzzleData.Length-8-Crystals.SaveSize;
    BitConverter.GetBytes(20).CopyTo(puzzleData,start3);
    int gridStart=start3+25;
    puzzleData[start3+105]=13; // A saved round under the preceding shield rules.
    Array.Fill(puzzleData,(byte)41,gridStart,3);
    puzzleData[gridStart+9]+=20;
    File.WriteAllBytes(file,puzzleData);
    var locked=Workshop.Load(file,clock);
    Check(locked.Crystals.GoalCount==3 && !locked.Crystals.Play(0,0));
    var initialShieldBoard=Enumerable.Range(0,80).Select(i=>locked.Crystals[i]).ToArray();
    int shieldEnergy=locked.Crystals.Energy;
    Check(!locked.Crystals.Play(0,8) && !locked.Crystals.Play(8,0));
    Check(locked.Crystals.Energy==shieldEnergy && locked.Crystals.ShieldsRemoved==0);
    Check(Enumerable.Range(0,80).All(i=>initialShieldBoard[i]==locked.Crystals[i]));
    Check(locked.Crystals.Play(9,9));
    var hitRow=locked.Crystals.Waves[0].Cleared;
    Check(hitRow[1]==0);
    locked.Save(file);
    var loaded3=Workshop.Load(file,clock).Crystals;
    Check(loaded3.ShieldsRemoved==locked.Crystals.ShieldsRemoved && loaded3.ShieldsRemoved>=1);
    Check(Enumerable.Range(1,6).All(c=>loaded3.Collected(c)==locked.Crystals.Collected(c)));
    Check(Enumerable.Range(0,80).All(i=>loaded3[i]==locked.Crystals[i]));
    BitConverter.GetBytes(Crystals.TargetAt(20)).CopyTo(puzzleData,start3+4);
    File.WriteAllBytes(file,puzzleData);
    Check(!Workshop.Load(file,clock).Crystals.Won);
    var shieldData=(byte[])puzzleData.Clone();
    BitConverter.GetBytes(15).CopyTo(shieldData,start3);
    File.WriteAllBytes(file,shieldData);
    var shieldGame=Workshop.Load(file,clock).Crystals;
    Check(shieldGame.ColorsDone && !shieldGame.Won && shieldGame.ShieldTarget==1);
    Check(shieldGame.Play(9,9) && shieldGame.Won && shieldGame.ShieldsRemoved>=1);
    var layers=(byte[])puzzleData.Clone();
    layers[gridStart+1]=61;
    File.WriteAllBytes(file,layers);
    var anchored=Workshop.Load(file,clock).Crystals;
    Check(!anchored.Play(1,9) && anchored.Play(9,9));
    Check(anchored.Waves[0].After[1]==51 && anchored.Waves[0].Cleared[1]==51);
    var v11=puzzleData[..^12].Concat(puzzleData[^8..]).ToArray();
    BitConverter.GetBytes(11).CopyTo(v11,0);
    v11[start3+105]=0;
    File.WriteAllBytes(file,v11);
    Check(Workshop.Load(file,clock).Crystals.RequiredColor(0)==20);
    var v10=puzzleData[..^19].Concat(puzzleData[^8..]).ToArray();
    BitConverter.GetBytes(10).CopyTo(v10,0);
    File.WriteAllBytes(file,v10);
    Check(Workshop.Load(file,clock).Crystals.Won);
    var shop=resumed.Crystals;
    shop.Reset();
    Check(!shop.BuyEnergy(0) && !shop.BuyEnergy(51) && shop.BuyEnergy(4));
    Check(shop.Energy==54 && shop.Gems==230 && shop.MaxEnergy==50);
    shop.Reset();
    Check(shop.Gems==250 && shop.Energy==50 && shop.Progress==0 && resumed.HasPassword);
    clock.Seconds=0;
    var offers=new Workshop(new AlwaysClone(),clock);
    int left=offers.Generate(13),right=offers.Generate(13);
    Check(offers.Move(left,right));
    int clone=Enumerable.Range(0,Workshop.Count).Single(offers.IsClone);
    Check(offers.Amount(36)==1 && offers.ClonePrice(clone)==10 && offers.SecondsLeft(clone)==30);
    Check(!offers.CanMerge(clone,right) && !offers.Transfer(0,clone));
    int moved=Enumerable.Range(0,Workshop.Count).First(i=>offers[i]==0);
    clock.Seconds=7;
    Check(offers.Move(clone,moved) && !offers.IsClone(clone) && offers.SecondsLeft(moved)==23);
    Check(offers.Move(moved,right) && offers.IsClone(right) && offers.Move(right,moved));
    clone=moved;
    offers.Remove(clone);
    Check(offers.IsClone(clone) && offers.MergePrice==0 && !offers.CanUpgrade(clone));
    offers.Save(file);
    clock.Seconds=29;
    var bought=Workshop.Load(file,clock);
    Check(bought.BuyClone(clone) && bought.Gems==240 && bought.Amount(36)==2 && !bought.BuyClone(clone));
    clock.Seconds=30;
    Check(!offers.BuyClone(clone) && offers.ExpireClones() && Workshop.Load(file,clock)[clone]==0);
    clock.Seconds=0;
    void MergeGenerators(Workshop w)
    {
        for(int f=0;f<4;f++)
        while(w.NeedsMerge(f))
        {
            var pair=Enumerable.Range(0,Workshop.Count).Where(i=>w[i]==Workshop.SourceId(f)).ToArray();
            if(pair.Length==2 && pair[0]==13) Array.Reverse(pair);
            int rank=w.Rank(f), energy=w.Energy;
            Check(pair.Length==2 && pair.All(i=>w.Generate(i)<0) && w.Energy==energy);
            Check(w.Move(pair[0],pair[1]) && w.Rank(f)==rank+1 && w[pair[1]]==Workshop.SourceId(f));
        }
    }
    var progression=new Workshop(rng,clock);
    string[] ranks=["0001","0002","0013","0023","0034","0044","1044","2044","3044","4144","4244","4344","4444","4445","4455","5455","5555","5556","5566","6566","6666"];
    foreach (var expected in ranks)
    {
        Check(string.Concat(Enumerable.Range(0,4).Select(progression.Rank))==expected);
        Check(progression.OrderCount==expected.Count(x=>x!='0'));
        Check(progression.Needed%10==0 && progression.Needed>=60 && (progression.Level!=1 || progression.Needed==60));
        Check(progression.MaxEnergy==195+5*progression.Level && progression.Jokers==progression.Level/3);
        for(int i=0;i<progression.OrderCount;i++)
        for(int j=0;j<progression.Length(i);j++)
        {
            int id=progression.Request(i,j);
            Check(Workshop.Tier(id)>=Math.Clamp(progression.Rank(Workshop.Family(id)),2,5) && progression.Rank(Workshop.Family(id))>=(id>44 ? 2 : 1));
        }
        progression.Save(file);
        var bytes=File.ReadAllBytes(file);
        BitConverter.GetBytes(progression.Needed-2).CopyTo(bytes,87);
        if(progression.Level==5)
        {
            BitConverter.GetBytes(12).CopyTo(bytes,0);
            bytes[115]=59; // Last charge in a former 60-charge treasury.
            bytes[77]=36;
            bytes[152]=61;
            File.WriteAllBytes(file,bytes);
            var legacyChest=Workshop.Load(file,clock);
            Check(legacyChest.Available(3)==1 && legacyChest.Request(0,0)==38 && legacyChest.Request(0,2)==63);
            BitConverter.GetBytes(15).CopyTo(bytes,0);
            bytes[115]=0;
        }
        byte targetId=(byte)(34+Math.Clamp(progression.Rank(3),2,5));
        bytes[77]=bytes[78]=targetId;
        bytes[152]=0;
        var free=Enumerable.Range(0,Workshop.Count).Where(i=>progression[i]==0).Take(2).ToArray();
        foreach(int index in free) bytes[4+index]=targetId;
        File.WriteAllBytes(file,bytes);
        progression=Workshop.Load(file,clock);
        Check(progression.Complete(0));
        progression.Save(file);
        progression=Workshop.Load(file,clock);
        MergeGenerators(progression);
    }
    int target=progression.Generate(13), original=progression[target];
    int joker=progression.PlaceJoker();
    Check(joker>=0 && progression[joker]==Workshop.Joker && !progression.Move(joker,13));
    Check(!progression.Transfer(0,joker) && progression.StoreJoker(joker) && progression.Jokers==7);
    joker=progression.PlaceJoker();
    progression.Save(file);
    progression=Workshop.Load(file,clock);
    Check(progression[joker]==Workshop.Joker && progression.CanMerge(joker,target));
    Check(progression.Move(joker,target) && progression[target]==original+1 && progression[joker]==0);
    progression.Save(file);
    Check(Workshop.Load(file,clock).Jokers==6 && progression.Restart().Jokers==0);
    var full=File.ReadAllBytes(file);
    for(int i=0;i<Workshop.Count;i++) if(full[4+i]==0) full[4+i]=35;
    File.WriteAllBytes(file,full);
    var packed=Workshop.Load(file,clock);
    Check(packed.Full && packed.PlaceJoker()<0 && packed.Jokers==6 && packed.Generate(13)<0);
    // A full pre-upgrade board owes two promotions per family at level 22.
    full=full[..^(400+4+Workshop.Count+3+(BitConverter.ToInt32(full)>=4000 ? 5 : 0))];
    BitConverter.GetBytes(12).CopyTo(full,0);
    Array.Clear(full,116,4);
    File.WriteAllBytes(file,full);
    var backlog=Workshop.Load(file,clock);
    Check(backlog.Full && backlog.Rank(3)==5 && backlog.Rank(0)==4);
    int vacancy=Enumerable.Range(0,Workshop.Count).First(i=>backlog[i]==35);
    backlog.Remove(vacancy);
    Check(backlog.Full && backlog[vacancy]==Workshop.SourceId(0));
    backlog.Save(file);
    backlog=Workshop.Load(file,clock);
    MergeGenerators(backlog);
    Check(Enumerable.Range(0,4).All(f=>backlog.Rank(f)==6 && backlog.Amount(Workshop.SourceId(f))==1));
    OldBoard(file,clock);
    var game=Workshop.Load(file,clock);
    var suspended = Workshop.Load(file,clock);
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
    foreach (var (seconds,energy,lives) in new[]{(59,140,7),(60,141,7),(175,142,7),
        (3599,199,7),(3600,200,8),(7199,200,8),(7200,200,9),(86400,200,10)})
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
    for(int level=1;level<=200;level++)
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
            level>100 ? 25*(12+(level-101)/25+level/10+2) : 25*(originalColors+level/10+(level>=16 && level%3!=0?2:0));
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
            var natural=Workshop.Load(file,clock).Flasks;
            Check(natural.Next());
            int before=natural.Unknown;
            Check(natural.Pour(0,natural.Count-1) && natural.Unknown<before);
            int after=natural.Unknown;
            Check(natural.Restart() && natural.Unknown==after);
            int total=replay.Flasks.Unknown;
            int shown=replay.Flasks.Reveal();
            Check(shown is >=5 and <=10 && replay.Flasks.BuyExtra());
            int extra=replay.Flasks.Count-1;
            Check(replay.Flasks.Capacity(extra)==1 && replay.Flasks.Pour(0,extra) && !replay.Flasks.CanUndo);
            int unknownAfterPour=replay.Flasks.Unknown;
            Check(unknownAfterPour<=total-shown);
            Check(replay.Flasks.Restart() && replay.Flasks.Extra && replay.Flasks.Unknown==unknownAfterPour);
            replay.Restart().Save(file);
            var checkSave=Workshop.Load(file,clock).Flasks;
            Check(checkSave.Extra && checkSave.Unknown==unknownAfterPour && checkSave.Level==17);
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
        Check(campaign.Flasks.Attempts==10 && campaign.Flasks.Next()==(level<200));
    }
    clock.Seconds=0;
    var practice=new Workshop(rng,clock);
    Check(practice.Flasks.Gems==250 && !practice.Flasks.Pour(0,1) && practice.Flasks.Attempts==10);
    Check(practice.Flasks.Pour(0,2) && practice.Flasks.CanUndo && practice.Flasks.Attempts==9);
    practice.Save(file);
    // Version 6 stored Level before the wallet and had no records or suspended board.
    var currentSave=LegacyPrefix(file);
    OldBoard(file,clock).AsSpan(4,79).CopyTo(currentSave.AsSpan(4));
    var previousSave=currentSave[..208].Concat(currentSave[624..628]).Concat(currentSave[208..224])
        .Concat(currentSave[629..^1]).ToArray();
    BitConverter.GetBytes(6).CopyTo(previousSave,0);
    File.WriteAllBytes(file,previousSave);
    var flaskMigration=Workshop.Load(file,clock);
    Check(flaskMigration.Flasks.Moves==1 && flaskMigration.Flasks.Height(2)==2 && flaskMigration.Flasks.CanUndo);
    flaskMigration.Save(file);
    var loaded=Workshop.Load(file,clock).Flasks;
    Check(loaded.Undo() && loaded.Gems==240 && loaded.Moves==0 && !loaded.Undo());
    for(int n=0;n<9;n++) Check(loaded.Restart() && loaded.Pour(0,2));
    Check(!loaded.Restart() && loaded.Attempts==0 && loaded.BuyAttempt() && loaded.Gems==140);
    clock.Seconds=3599;
    Check(!loaded.Recover() && loaded.NextAttempt==1);
    clock.Seconds++;
    Check(loaded.Recover() && loaded.Attempts==2);
    clock.Seconds=0;
    Console.WriteLine("200 flask solutions passed");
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
        clock.Seconds+=31;
        daily.ExpireClones();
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
    Check(daily.BuyJoker() && daily.Jokers==1 && daily.Profile.Stars==2 && !daily.BuyJoker());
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
    Check(three.Complete(0) && three.Gems==15 && three.Energy==203 && three.Xp==3);
    for(int tier=2;tier<=10;tier++)
    {
        fixture[77]=fixture[78]=(byte)(tier+1);
        fixture[152]=0;
        fixture[155]=1;
        File.WriteAllBytes(file,fixture);
        var priced=Workshop.Load(file,clock);
        Check(priced.Points(0)==2*new[]{1,2,3,4,5,6,8,10,12}[tier-2]);
        Check(priced.Bonus(0)==4*new[]{1,3,5,10,20,50,75,100,250}[tier-2]);
        Check(priced.Bonus(0,true)==2*new[]{1,2,3,4,5,6,8,10,25}[tier-2]);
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
    BitConverter.GetBytes(12).CopyTo(snapshot,0);
    foreach (var (level,limit,timeout) in new[]{(1,15,10),(8,20,20),(9,30,45),(10,45,60)})
    {
        clock.Seconds = 0;
        BitConverter.GetBytes(level).CopyTo(snapshot,83);
        snapshot[^8]=snapshot[^7]=3;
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
    Check(!game.Refill("incorrect",300,1000) && game.Refill("secret1",100,1) && game.Energy==300 && game.Gems==251);
    Check(!game.Transfer(0,7) && game.Transfer(0,21) && game.Stored(0)==2);
    Check(game.Transfer(0,-1) && game.Stored(0)==0 && game.Gems==251);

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
    Check(!game.Exchange(60) && game.Exchange(64) && game.Energy==310 && game.Exchange(64) && game.Exchange(64));
    Check(!game.Exchange(60) && game.Unlock() && game.Slots==3 && game.Gems==751);
    var fresh=game.Restart();
    Check(fresh.HasPassword && fresh.Refill("secret1",300,1000) && fresh.Slots==2 && fresh.Gems==1250 && fresh.Energy==500);
    Check(!fresh.Refill("secret1",301,1) && !fresh.Refill("secret1",1,1001));
    Check(fresh.Flasks.Pour(0,2) && !fresh.RefillFlasks("wrong",1,1000));
    Check(fresh.Flasks.Attempts==9 && fresh.Flasks.Gems==250 && fresh.RefillFlasks("secret1",1,1000));
    Check(fresh.Flasks.Attempts==10 && fresh.Flasks.Gems==1250 && fresh.Gems==1250);
    int previous=1, delivered=0;
    for(int n=0;n<100 && game.Level<100;n++)
    {
        for(int slot=0;slot<game.OrderCount;slot++)
        for(int j=0;j<game.Length(slot);j++)
        {
            int item=game.Request(slot,j);
            Check(Workshop.Tier(item)>=new[]{0,2,2,3,4,5,5}[game.Rank(Workshop.Family(item))]);
        }
        game.Save(file);
        data=File.ReadAllBytes(file);
        Check(game.Needed==Math.Min(250,60+10*(game.Level-1)));
        BitConverter.GetBytes(game.Needed-24).CopyTo(data,87);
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
        Check(game.Bonus(0)==1000 && game.Bonus(0,true)==50 && game.Complete(0));
        delivered++;
        MergeGenerators(game);
        Check(game.Level>=previous && game.Gems==gems+1000+Enumerable.Range(previous+1,game.Level-previous).Sum(Workshop.LevelGems));
        previous=game.Level;
    }
    Check(game.Level==100 && game.MaxEnergy==695 && game.Jokers==33 && game.Energy==10230+50*delivered);
    Check(Enumerable.Range(0,4).All(f=>game.Rank(f)==6));
    Check(game.HasBoxOrder && game.Length(Workshop.BoxOrder) is 2 or 3);
    int order=Workshop.BoxOrder;
    game.Save(file);
    var supply=File.ReadAllBytes(file);
    var spaces=Enumerable.Range(0,Workshop.Count).Where(i=>game[i]==0).Take(6).ToArray();
    for(int j=0;j<3;j++) supply[4+spaces[j]]=Workshop.Scepter;
    for(int j=0;j<game.Length(order);j++) supply[4+spaces[j+3]]=(byte)game.Request(order,j);
    File.WriteAllBytes(file,supply);
    var armory=Workshop.Load(file,clock);
    int reward=armory.Bonus(order), walletBefore=armory.Gems;
    Check(Workshop.Family(armory.Request(order,0))==4 && Workshop.Tier(armory.Request(order,0))>=3);
    Check(armory.Complete(order) && armory.Gems==walletBefore+reward && armory.Points(order)%3==0);
    Check(armory.Exchange(Workshop.Scepter) && armory.Boxes==1 && armory.Gems==walletBefore+reward);
    armory.Save(file);
    armory=Workshop.Load(file,clock);
    int chest=armory.PlaceBox();
    Check(chest>=0 && armory.Charges(chest)==20 && armory.Boxes==0);
    int other=Enumerable.Range(0,Workshop.Count).First(i=>armory[i]==0);
    Check(armory.Move(chest,other) && armory.Charges(chest)==0);
    for(int j=20;j>0;j--)
    {
        if(j==10) { armory.Save(file); armory=Workshop.Load(file,clock); }
        Check(armory.Charges(other)==j);
        int drop=armory.Generate(other);
        Check(drop>=0 && armory[drop] is >=67 and <=81 && Workshop.Tier(armory[drop])<=4);
        armory.Remove(drop);
    }
    Check(armory[other]==0 && armory.Charges(other)==0);
    armory.Save(file);
    supply=File.ReadAllBytes(file);
    var emptyCells=Enumerable.Range(0,Workshop.Count).Where(i=>armory[i]==0).Take(13).ToArray();
    for(int j=0;j<3;j++) supply[4+emptyCells[j]]=Workshop.Armor;
    File.WriteAllBytes(file,supply);
    armory=Workshop.Load(file,clock);
    int oldGems=armory.Gems,oldEnergy=armory.Energy;
    Check(armory.Exchange(Workshop.Armor) && armory.ResourceBoxes==1);
    Check(armory.Gems==oldGems+1000 && armory.Energy==oldEnergy+100);
    armory.Save(file);
    supply=File.ReadAllBytes(file);
    for(int j=3;j<13;j++) supply[4+emptyCells[j]]=(byte)(80+j);
    File.WriteAllBytes(file,supply);
    armory=Workshop.Load(file,clock);
    for(int j=3;j<13;j++) Check(armory.Redeem(emptyCells[j]) && !armory.Redeem(emptyCells[j]));
    Check(armory.Gems==oldGems+1393 && armory.Energy==oldEnergy+301);
    int dispenser=armory.PlaceBox(true);
    Check(dispenser>=0 && armory.ResourceBoxes==0);
    for(int j=20;j>0;j--)
    {
        if(j==12) {armory.Save(file);armory=Workshop.Load(file,clock);}
        Check(armory.Charges(dispenser)==j);
        int dropped=armory.Generate(dispenser);
        Check(Workshop.IsResource(armory[dropped]) && Workshop.Tier(armory[dropped]) is >=1 and <=3 && armory.Redeem(dropped));
    }
    Check(armory[dispenser]==0);
    while(game.Slots<10) Check(game.Unlock());
    Check(!game.Unlock());
}
finally { File.Delete(file); }

AppBuilder.Configure<App>().UseSkia()
    .UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false })
    .SetupWithoutStarting();
var effects=GameAudio.Keys;
foreach(string key in "spawn merge upgrade order cardFlip cardBack pair pairWin tile triple tripleWin shuffle beadOn beadOff beadWin retry glass pour1 pour2 pour3 pour4 flaskWin crystalMatch crystalCascade crystalFlower crystalStar crystalPrism crystalWin".Split(' '))
{
    Check(effects.Contains(key));
    using var wav=Avalonia.Platform.AssetLoader.Open(new Uri($"avares://AlisGames/Assets/Audio/{key}.wav"));
    using var reader=new BinaryReader(wav);
    Check(reader.ReadUInt32()==0x46464952 && reader.ReadUInt32()+8==wav.Length && reader.ReadUInt32()==0x45564157);
}
Console.WriteLine($"Audio resources passed: {effects.Length}");
if(args is ["--desktop" or "--puzzle600",var output])
{
    DesktopChecks.Run(output,OldBoard,args[0]=="--puzzle600");
    return;
}
var played = new List<string>();
GameAudio.Play = played.Add;
var board = new MagicBoard { Width = 700, Height = 900 };
var boardFile=Path.GetTempFileName();
try
{
    OldBoard(boardFile,clock);
    board.Game=Workshop.Load(boardFile,clock);
}
finally { File.Delete(boardFile); }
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
if (args.Length>0)
{
    var menu=shell.Content;
    var gallery=new StackPanel { Background=Avalonia.Media.Brush.Parse("#514075") };
    for(int f=0;f<4;f++)
    {
        var row=new StackPanel { Orientation=Avalonia.Layout.Orientation.Horizontal };
        for(int rank=1;rank<=Workshop.RankAt(f,100);rank++)
            row.Children.Add(new ItemIcon { Item=Workshop.SourceId(f),Rank=rank,Width=72,Height=72 });
        gallery.Children.Add(row);
    }
    var prints=new StackPanel { Orientation=Avalonia.Layout.Orientation.Horizontal };
    for(int id=60;id<=64;id++) prints.Children.Add(new ItemIcon { Item=id,Width=72,Height=72 });
    gallery.Children.Add(prints);
    shell.Width=432;
    shell.Height=360;
    shell.Content=gallery;
    Snapshot("generators");
    var equipment=new Avalonia.Controls.Primitives.UniformGrid { Columns=4,Rows=4,
        Background=Avalonia.Media.Brush.Parse("#514075") };
    for(int id=Workshop.Box;id<=81;id++)
        equipment.Children.Add(new ItemIcon { Item=id, Rank=id==Workshop.Box ? 6 : 0,Width=80,Height=80 });
    shell.Width=360;
    shell.Content=equipment;
    Snapshot("armory");
    equipment.Children.Clear();
    for(int id=Workshop.ResourceBox;id<=92;id++)
        equipment.Children.Add(new ItemIcon { Item=id, Rank=id==Workshop.ResourceBox ? 6 : 0,Width=80,Height=80 });
    Snapshot("resources");
    shell.Width=360;
    shell.Height=740;
    var jewelPath=Path.GetTempFileName();
    File.Delete(jewelPath);
    try
    {
        var beadPage=new BeadsPage(jewelPath);
        shell.Content=beadPage;
        Snapshot("beads");
        var thread=beadPage.FindControl<BeadBoard>("Board")!;
        Point ChestPoint(int x)=>thread.TranslatePoint(new Point(x,707),shell)!.Value;
        shell.MouseDown(ChestPoint(560),MouseButton.Left);
        shell.MouseMove(ChestPoint(356));
        shell.MouseUp(ChestPoint(356),MouseButton.Left);
        Pump(150);
        Check(thread.Game.Strand.Count==0 && thread.Game.Attempts==10);
        thread.ResetScroll();
        int pageIndex=0;
        void TapBead(int box)
        {
            if(box/3!=pageIndex)
            {
                shell.MouseDown(ChestPoint(688),MouseButton.Left);
                shell.MouseUp(ChestPoint(688),MouseButton.Left);
                pageIndex=box/3;
                Pump(850);
            }
            var at=ChestPoint(156+204*(box%3));
            shell.MouseDown(at,MouseButton.Left);
            shell.MouseUp(at,MouseButton.Left);
            Pump(670);
        }
        foreach(byte id in thread.Game.Sample) TapBead(Array.IndexOf(thread.Game.Boxes.ToArray(),id));
        Snapshot("beads-finished");
        Check(thread.Game.Strand.Count==4);
        ClickButton("Done");
        Snapshot("beads-victory");
        Check(thread.Game.Won);
        ClickButton("Accept");
        Check(thread.Game.Level==2);
        var late=new Workshop();
        for(int l=1;l<200;l++)
        {
            foreach(byte id in late.Beads.Sample)
                Check(late.Beads.Pick(Array.IndexOf(late.Beads.Boxes.ToArray(),id)));
            Check(late.Beads.Submit() && late.Beads.Next() && late.Beads.BuyAttempt());
        }
        late.Save(jewelPath);
        shell.Content=new BeadsPage(jewelPath);
        Snapshot("beads-200");
    }
    finally { File.Delete(jewelPath); }
    shell.Content=menu;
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
        .First(b => b.IsEffectivelyVisible && b.IsEffectivelyEnabled && (b.Content?.ToString()?.StartsWith(title) == true || b.Name==title || Avalonia.Automation.AutomationProperties.GetName(b)==title));
    var point = button.TranslatePoint(new Point(button.Bounds.Width/2,button.Bounds.Height/2),shell)!.Value;
    shell.MouseDown(point,MouseButton.Left);
    shell.MouseUp(point,MouseButton.Left);
}
var liveBoard=Avalonia.VisualTree.VisualExtensions.GetVisualDescendants(shell).OfType<MagicBoard>().Single();
var beforeSelection=liveBoard.TranslatePoint(default,shell);
int gen=Enumerable.Range(0,Workshop.Count).First(i=>liveBoard.Game[i]==34);
var location=liveBoard.TranslatePoint(new Point(50+100*(gen%7),50+100*(gen/7)),shell)!.Value;
shell.MouseDown(location,MouseButton.Left);
shell.MouseUp(location,MouseButton.Left);
Snapshot("selected");
Check(liveBoard.Selected==gen && beforeSelection==liveBoard.TranslatePoint(default,shell));
foreach (var entry in new[]{("Special","special"),("Cards","cards"),("Автообъединение","auto"),("Начать заново","reset"),("Коллекции","book"),("Склад","store"),("Rank","levels"),("+","parent")})
{
    ClickButton(entry.Item1);
    Snapshot(entry.Item2);
    if (entry.Item1=="Cards")
    {
        ClickButton("JokerSlot");
        Snapshot("joker-shop");
    }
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
    // A single blocker hides the third copy. Either five or six tray cards.
    Triples BlockedTriple(bool reserve,bool sixth,bool same=false)
    {
        var fixture=new Workshop();
        var game=fixture.Triples;
        Check(game.Pick(game.Count-1));
        fixture.Save(mergeFile);
        var data=File.ReadAllBytes(mergeFile);
        int baseAt=data.Length-6*game.Count;
        BitConverter.GetBytes(-1).CopyTo(data,baseAt-12);
        for(int i=0;i<game.Count;i++)
        {
            int at=baseAt+6*i;
            data[at]=(byte)(i is 2 or 3 ? 4 : 8);
            data[at+1]=6;
            data[at+2]=data[at+3]=(byte)(same && i==1 ? 1 : same && i==3 ? 0 : i/3);
            int place=i switch
            {
                0=>1,1=>2,6=>3,9=>4,12=>5,17 when sixth=>6,
                2 when reserve=>Triples.Reserve,3 when reserve=>Triples.Reserve+3,
                _=>Triples.Pile
            };
            BitConverter.GetBytes((short)place).CopyTo(data,at+4);
        }
        File.WriteAllBytes(mergeFile,data);
        return Workshop.Load(mergeFile).Triples;
    }
    foreach(bool reserve in new[]{false,true})
    {
        Check(BlockedTriple(reserve,true).FindHint().Length==0);
        foreach(bool same in new[]{true,false})
        {
            var test=BlockedTriple(reserve,false,same);
            Check(test.FindTriple().Length==0 && test.FindHint().SequenceEqual(new[]{3}));
            Check(test.Row.Length==5 && test.Pick(3) && test.FindHint().Contains(2));
            Check(test.Pick(2) && test.Match.Length==3);
        }
    }
    var openingPage=new TriplesPage(mergeFile);
    shell.Content=openingPage;
    Pump(10300);
    Check(openingPage.FindControl<TripleBoard>("Board")!.HintCards.SequenceEqual(new[]{3}));
    Snapshot("triples-opening");
    // Controlled open layout with two copies in the tray and the third on a reserve stack.
    var hintGame=new Workshop();
    var hintDeck=hintGame.Triples;
    hintGame.Save(mergeFile);
    var hintBytes=File.ReadAllBytes(mergeFile);
    int hintOffset=hintBytes.Length-hintDeck.Count*6;
    for(int n=0;n<hintDeck.Count;n++)
    {
        int at=hintOffset+6*n;
        hintBytes[at]=(byte)(2+n%5*2);
        hintBytes[at+1]=(byte)(2+n/5*2);
        hintBytes[at+2]=hintBytes[at+3]=(byte)(n/3);
    }
    File.WriteAllBytes(mergeFile,hintBytes);
    hintGame=Workshop.Load(mergeFile);
    hintDeck=hintGame.Triples;
    foreach(int id in new[]{0,3,6,9,12,15}) Check(hintDeck.Pick(id));
    Check(hintDeck.FindTriple().Length==0);
    Check(hintDeck.Store() && hintDeck.Store());
    Check(hintDeck.Pick(1) && hintDeck.Pick(2));
    Check(!hintDeck.FindTriple().Contains(0));
    Check(hintDeck.Pick(9) && hintDeck.Store()==false);
    Check(hintDeck.Pick(10) && hintDeck.Pick(11));
    Check(hintDeck.FindTriple().Order().SequenceEqual(new[]{0,1,2}));
    hintGame.Save(mergeFile);
    var hintPage=new TriplesPage(mergeFile);
    shell.Content=hintPage;
    var hintBoard=hintPage.FindControl<TripleBoard>("Board")!;
    Pump(9400);
    Check(hintBoard.HintCards.Length==0);
    Pump(900);
    Check(hintBoard.HintCards.Order().SequenceEqual(new[]{0,1,2}));
    Snapshot("triples-hint");
    var reservePoint=hintBoard.TranslatePoint(new Point(217,791),shell)!.Value;
    shell.MouseDown(reservePoint,MouseButton.Left);
    shell.MouseUp(reservePoint,MouseButton.Left);
    Check(hintBoard.HintCards.Length==0 && hintDeck.Gems==hintBoard.Game.Gems && hintBoard.Game.Match.Length==3);
    Pump(700);
    new Workshop().Save(mergeFile);
    var triplesPage=new TriplesPage(mergeFile);
    shell.Content=triplesPage;
    Pump(850);
    Snapshot("triples");
    var cards=triplesPage.FindControl<TripleBoard>("Board")!;
    var cardPosition=cards.Game.Position(cards.Game.Count-1);
    var cardPoint=cards.TranslatePoint(new Point(360+(cardPosition.X-6)*64,355+(cardPosition.Y-6)*64),shell)!.Value;
    shell.MouseDown(cardPoint,MouseButton.Left);
    shell.MouseUp(cardPoint,MouseButton.Left);
    Check(cards.Busy && cards.Game.Attempts==9);
    Snapshot("triples-row");
    ClickButton("Undo");
    Pump(100);
    ClickButton("Accept");
    Pump(400);
    Check(cards.Game.Row.Length==0 && cards.Game.Gems==230 && cards.Game.Attempts==9);
    var cardSave=Workshop.Load(mergeFile);
    Check(cardSave.SetPassword("secret1") && cardSave.RefillTriples("secret1",1,500));
    var deck=cardSave.Triples;
    Check(deck.Attempts==10 && deck.Gems==730 && cardSave.Flasks.Gems==250);
    for(int level=1;level<100;level++)
    {
        for(int i=deck.Count-1;i>=0;i--) Check(deck.Pick(i));
        Check(deck.Next() && (deck.Attempts==10 || deck.BuyAttempt()));
    }
    cardSave.Save(mergeFile);
    shell.Content=new TriplesPage(mergeFile);
    Pump(850);
    Snapshot("triples-100");
    ClickButton("Levels");
    Snapshot("triples-levels");
    Check(((TriplesPage)shell.Content!).FindControl<StackPanel>("LevelList")!.Children.Count==200);
    ClickButton("Закрыть");
    Pump(150);
    Check(Workshop.Load(mergeFile).Profile.Earned==5);
    var ids=Enumerable.Range(0,deck.Count).ToArray();
    var initialCards=ids.Select(i=>(deck.Position(i),deck.Face(i))).ToArray();
    for(int n=0;n<7;n++)
    {
        int id=ids.First(i=>deck.Exposed(i) && deck.Row.Count(j=>deck.Face(j)==deck.Face(i))<2);
        Check(deck.Pick(id));
    }
    Check(deck.Full && deck.FindTriple().Length==0 && !deck.Pick(ids.First(deck.Exposed)));
    int[] held=deck.Row;
    int gemsBefore=deck.Gems;
    Check(deck.Store() && deck.Store());
    Check(!deck.Exposed(held[0]) && deck.Exposed(held[3]));
    Check(deck.Shuffle() && deck.Gems==gemsBefore-275);
    Check(held.All(i=>deck.Face(i)==initialCards[i].Item2));
    Check(deck.Pick(held[3]) && deck.Exposed(held[0]));
    cardSave.Save(mergeFile);
    var restoredDeck=Workshop.Load(mergeFile);
    Check(restoredDeck.HasPassword && restoredDeck.Triples.Undo() && !restoredDeck.Triples.Exposed(held[0]));
    Check(restoredDeck.Triples.Restart() && ids.All(i=>(restoredDeck.Triples.Position(i),restoredDeck.Triples.Face(i))==initialCards[i]));
    shell.Content=new TriplesPage(mergeFile);
    shell.MouseMove(new Point(3,3));
    Snapshot("triples-stacks");
    ClickButton("Shuffle");
    Pump(150);
    ClickButton("Accept");
    Pump(900);
    var shuffled=Workshop.Load(mergeFile).Triples;
    Check(shuffled.Gems==deck.Gems-75 && held.All(i=>shuffled.Face(i)==deck.Face(i) && shuffled.Place(i)==deck.Place(i)));
    ClickButton("Начать заново");
    Pump(150);
    ClickButton("Accept");
    Pump(900);
    var repeated=Workshop.Load(mergeFile).Triples;
    Check(!repeated.Active && repeated.Level==100 && ids.All(i=>repeated.Face(i)==initialCards[i].Item2));
    ClickButton("NewGameButton");
    Pump(150);
    ClickButton("Accept");
    Pump(900);
    var resetCards=Workshop.Load(mergeFile);
    Check(resetCards.Triples.Level==1 && resetCards.Triples.Attempts==10 && resetCards.Triples.Gems==250 && resetCards.HasPassword);
    new Workshop().Save(mergeFile);
    var matchPage=new CrystalsPage(mergeFile);
    shell.Content=matchPage;
    Snapshot("crystals");
    ClickButton("Level");
    Snapshot("crystal-levels");
    Check(matchPage.FindControl<StackPanel>("Body")!.Children.Count==Crystals.LastLevel);
    Check(Crystals.TargetAt(100)==525 && Crystals.RewardAt(100)==220);
    ClickButton("Закрыть");
    Pump(100);
    ClickButton("Guide");
    Snapshot("crystal-guide");
    ClickButton("Закрыть");
    Pump(100);
    var crystalBoard=matchPage.FindControl<CrystalBoard>("Board")!;
    ClickButton("Energy");
    Snapshot("crystal-shop");
    ClickButton("Купить");
    Pump(120);
    Check(crystalBoard.Game.Gems==245 && crystalBoard.Game.Energy==51);
    ClickButton("Restart");
    Snapshot("crystal-reset");
    ClickButton("Закрыть");
    Check(crystalBoard.Game.Gems==245);
    Pump(10200);
    Check(crystalBoard.HintPair!=null && crystalBoard.HintPair==crystalBoard.Game.FindMove());
    Snapshot("crystal-hint");
    var suggestion=crystalBoard.HintPair!.Value;
    Point Center(int i)=>crystalBoard.TranslatePoint(new Point(i%8*100+50,i/8*100+50),shell)!.Value;
    var press=Center(suggestion.A);
    var release=Center(suggestion.B);
    shell.MouseDown(press,MouseButton.Left);
    shell.MouseUp(press,MouseButton.Left);
    Check(crystalBoard.Selected==suggestion.A && crystalBoard.HintPair==null);
    shell.MouseDown(press,MouseButton.Left);
    shell.MouseMove(release);
    shell.MouseUp(release,MouseButton.Left);
    Check(crystalBoard.Busy && crystalBoard.Selected==-1);
    Pump(730*crystalBoard.Game.Waves.Count+800);
    new Workshop().Save(mergeFile);
    matchPage=new CrystalsPage(mergeFile);
    shell.Content=matchPage;
    Pump(200);
    crystalBoard=matchPage.FindControl<CrystalBoard>("Board")!;
    ClickButton("Restart");
    Pump(120);
    ClickButton("Начать заново");
    Pump(150);
    Check(crystalBoard.Game.Level==1 && crystalBoard.Game.Gems==250);
    ClickButton("Flower");
    Pump(60);
    ClickButton("Купить за");
    Pump(100);
    int flowerIndex=Enumerable.Range(0,80).Single(i=>Crystals.Power(crystalBoard.Game[i])==CrystalPower.Flower);
    var hit=Center(flowerIndex);
    Check(crystalBoard.Game.Energy==50 && crystalBoard.Game.Gems==225);
    Snapshot("crystal-purchase");
    Pump(500);
    shell.MouseDown(hit,MouseButton.Left);
    shell.MouseUp(hit,MouseButton.Left);
    Check(crystalBoard.Busy && crystalBoard.Game.Energy==49+crystalBoard.Game.BonusEnergy);
    Pump(730*crystalBoard.Game.Waves.Count+800);
    Check(!crystalBoard.Busy && Workshop.Load(mergeFile).Crystals.Progress>=4);
    foreach(string effect in new[]{"Star","Prism"})
    {
        new Workshop().Save(mergeFile);
        matchPage=new CrystalsPage(mergeFile);
        shell.Content=matchPage;
        Pump(180);
        crystalBoard=matchPage.FindControl<CrystalBoard>("Board")!;
        ClickButton(effect);
        Pump(60);
        ClickButton("Купить за");
        Pump(560);
        var point=Center(Enumerable.Range(0,80).Single(i=>Crystals.Power(crystalBoard.Game[i])!=0));
        shell.MouseDown(point,MouseButton.Left);
        shell.MouseUp(point,MouseButton.Left);
        Check(crystalBoard.Busy);
        Pump(210);
        if(args.Length>0)
        {
            using var frame=shell.CaptureRenderedFrame();
            frame!.Save(Path.Combine(args[0],effect+".png"),new Avalonia.Media.Imaging.PngBitmapEncoderOptions());
        }
        Pump(310);
        if(args.Length>0)
        {
            using var frame=shell.CaptureRenderedFrame();
            frame!.Save(Path.Combine(args[0],"meter-"+effect+".png"),new Avalonia.Media.Imaging.PngBitmapEncoderOptions());
        }
    }
    new Workshop().Save(mergeFile);
    var colorSave=File.ReadAllBytes(mergeFile);
    int offset3=colorSave.Length-8-Crystals.SaveSize;
    BitConverter.GetBytes(36).CopyTo(colorSave,offset3);
    colorSave[offset3+25]=6; // Unique color and shield below prevent matches when swapping 0 and 1.
    foreach(int i in new[]{8,10,16,41,59}) colorSave[offset3+25+i]+=(byte)(40+10*(i%3));
    File.WriteAllBytes(mergeFile,colorSave);
    matchPage=new CrystalsPage(mergeFile);
    shell.Content=matchPage;
    Snapshot("color-goals");
    crystalBoard=matchPage.FindControl<CrystalBoard>("Board")!;
    int swipeEnergy=crystalBoard.Game.Energy;
    foreach(var (a,b) in new[]{(8,9),(9,8),(0,1),(1,0)})
    {
        shell.MouseDown(Center(a),MouseButton.Left);
        shell.MouseMove(Center(b));
        shell.MouseUp(Center(b),MouseButton.Left);
        Check(a==8 || b==8 ? crystalBoard.ReturningPair==null : crystalBoard.ReturningPair==(a,b));
        Pump(80);
        Check(!crystalBoard.Busy && crystalBoard.Game.Energy==swipeEnergy);
        Check(crystalBoard.Game[a]==colorSave[offset3+25+a] && crystalBoard.Game[b]==colorSave[offset3+25+b]);
    }
    Pump(300);
    Check(crystalBoard.ReturningPair==null);
    ClickButton("Level");
    Snapshot("color-levels");
    OldBoard(mergeFile,TimeProvider.System);
    var parentGame=Workshop.Load(mergeFile);
    Check(parentGame.SetPassword("secret1"));
    parentGame.Save(mergeFile);
    var testPage=new MagicPage(mergeFile);
    shell.Content=testPage;
    Pump(200);
    var field=testPage.FindControl<MagicBoard>("Board")!;
    var warehouse=testPage.FindControl<GameButton>("Store")!;
    var startPoint=field.TranslatePoint(new Point(50,350),shell)!.Value;
    var endPoint=warehouse.TranslatePoint(new Point(22,22),shell)!.Value;
    shell.MouseDown(startPoint,MouseButton.Left);
    var dragLayer=testPage.FindControl<Canvas>("DragLayer")!;
    shell.MouseMove(endPoint);
    Snapshot("drag-to-storage");
    var moving=(ItemIcon)dragLayer.Children.Single();
    Check(!ToolTip.GetIsOpen(warehouse) && ToolTip.GetTip(warehouse)==null);
    Check(moving.Item==2 && moving.Bounds.Width>0 && moving.Bounds.Contains(endPoint));
    shell.MouseUp(endPoint,MouseButton.Left);
    Check(dragLayer.Children.Count==0 && ToolTip.GetTip(warehouse)!=null);
    Check(Workshop.Load(mergeFile).Stored(0)==2 && field.Game[21]==0);
    Pump(1500);
    ClickButton("+");
    Snapshot("parent-workshop");
    var sliders=Avalonia.VisualTree.VisualExtensions.GetVisualDescendants(shell).OfType<Slider>().ToArray();
    Check(sliders.Length==2 && sliders[0].Maximum==300 && sliders[1].Maximum==1000);
    sliders[0].Value=173;
    sliders[1].Value=419;
    Avalonia.VisualTree.VisualExtensions.GetVisualDescendants(shell).OfType<TextBox>().Single().Text="secret1";
    ClickButton("Подтвердить");
    var refill=Workshop.Load(mergeFile);
    Check(refill.Gems==669 && refill.Energy==373);
    ClickButton("+");
    Pump(200);
    Avalonia.VisualTree.VisualExtensions.GetVisualDescendants(shell).OfType<TextBox>().Single().Text="wrong";
    ClickButton("Подтвердить");
    Check(!testPage.FindControl<Border>("Shade")!.IsVisible && Workshop.Load(mergeFile).Gems==669);
    Check(refill.Flasks.Pour(0,2));
    refill.Save(mergeFile);
    shell.Content=new FlasksPage(mergeFile);
    Pump(200);
    ClickButton("ParentButton");
    Snapshot("parent-flasks");
    Avalonia.VisualTree.VisualExtensions.GetVisualDescendants(shell).OfType<TextBox>().Single().Text="bad";
    ClickButton("Подтвердить");
    Pump(100);
    Check(!Avalonia.VisualTree.VisualExtensions.GetVisualDescendants(shell).OfType<TextBox>().Any());
    Check(Workshop.Load(mergeFile).Flasks.Gems==250);
    ClickButton("ParentButton");
    Pump(150);
    Avalonia.VisualTree.VisualExtensions.GetVisualDescendants(shell).OfType<TextBox>().Single().Text="secret1";
    ClickButton("Подтвердить");
    Check(Workshop.Load(mergeFile).Flasks.Gems==350 && Workshop.Load(mergeFile).Flasks.Attempts==10);
    var filled=OldBoard(mergeFile,TimeProvider.System);
    for(int i=4;i<4+Workshop.Count;i++) if(filled[i]==0) filled[i]=2;
    File.WriteAllBytes(mergeFile,filled);
    var fullPage=new MagicPage(mergeFile);
    shell.Content=fullPage;
    Pump(200);
    var fullBoard=fullPage.FindControl<MagicBoard>("Board")!;
    var origin=fullBoard.TranslatePoint(new Point(50,150),shell)!.Value;
    for(int n=0;n<2;n++)
    {
        shell.MouseDown(origin,MouseButton.Left);
        shell.MouseUp(origin,MouseButton.Left);
    }
    Check(!fullPage.FindControl<Border>("Shade")!.IsVisible && fullBoard.Game.Energy==200);
    Snapshot("no-space");
    var bytes=OldBoard(mergeFile,TimeProvider.System);
    BitConverter.GetBytes(7).CopyTo(bytes,83);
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
    Check(orders.Children.Count==4 && orders.Parent is ScrollViewer);
    Check(orders.Children.SelectMany(child=>Avalonia.VisualTree.VisualExtensions.GetVisualDescendants(child))
        .OfType<ItemIcon>().All(icon=>icon.Width==49 && icon.Height==49));
    Check(Checked(0) && !Checked(1) && !Checked(2));
    Check(Workshop.Load(mergeFile).PreviewMerge().LostOrders.SequenceEqual(new[]{1}));
    ClickButton("Автообъединение");
    Pump(100);
    ClickButton("Подтвердить");
    Pump(1550);
    Snapshot("after-merge");
    var saved=Workshop.Load(mergeFile);
    Check(saved.Amount(3)==0 && saved.Amount(14)==0 && !saved.Ready(0) && !saved.Complete(0));
    Check(Checked(0) && !Checked(1) && !Checked(2) && (int)orders.Children[0].Tag! == 1);
    var pos=orders.Children[1].TranslatePoint(new Point(30,30),shell)!.Value;
    shell.MouseDown(pos,MouseButton.Left);
    shell.MouseUp(pos,MouseButton.Left);
    Pump(120);
    var confirm=Avalonia.VisualTree.VisualExtensions.GetVisualDescendants(shell).OfType<GameButton>()
        .Single(b=>b.IsEffectivelyVisible && b.Symbol=="Подтвердить");
    Check(!confirm.IsEnabled);
    Check(saved.Collected(0)==0 && saved.Collected(2)==0);
    // Upgraded generators can now produce different tiers. Supply exact pairs.
    bytes=File.ReadAllBytes(mergeFile);
    var empty=Enumerable.Range(0,Workshop.Count).Where(i=>saved[i]==0).Take(4).ToArray();
    for(int k=0;k<4;k++) bytes[4+empty[k]]=(byte)(k<2 ? 2 : 13);
    File.WriteAllBytes(mergeFile,bytes);
    saved=Workshop.Load(mergeFile);
    Check(saved.Move(empty[0],empty[1]) && saved.Move(empty[2],empty[3]));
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
    Check(saved.Moves==2 && saved.Height(3)==1 && saved.Attempts==9);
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
    Check(reset.Flasks.Level==1 && reset.Flasks.Gems==250 && reset.Flasks.Attempts==10);
    Check(!reset.Flasks.Extra && !reset.Flasks.Active && !reset.Flasks.Won && reset.Flasks.Moves==0);
    Check(reset.Profile.Stars==original.Profile.Stars && reset.Gems==original.Gems);
    Check(Enumerable.Range(0,Workshop.Count).All(i=>reset[i]==original[i]));
}
finally { File.Delete(flaskFile); }
shell.Close();
Check(holdWorked);


Console.WriteLine("Workshop checks passed");

sealed class AlwaysClone : Random
{
    public override int Next(int maxValue) => 0;
}

sealed class ManualTime : TimeProvider
{
    public long Seconds;
    public override DateTimeOffset GetUtcNow() => DateTimeOffset.FromUnixTimeSeconds(Seconds);
}
