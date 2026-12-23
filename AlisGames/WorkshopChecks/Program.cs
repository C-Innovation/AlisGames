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

// Reproduce the old starting board and v7 save for migration and interaction tests.
static byte[] LegacyPrefix(string path)
{
    var bytes=File.ReadAllBytes(path);
    return bytes[..208].Concat(bytes[210..^(8+105)]).ToArray();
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
var crystalProfile=new GameProfile(crystalTime);
var campaign3=new Crystals(crystalProfile,crystalTime,new Random(37));
Check(!campaign3.Play(7,8) && !campaign3.Play(0,0) && campaign3.Energy==50 && campaign3.Gems==250);
var formed=new HashSet<CrystalPower>();
for(int level=1;level<=100;level++)
{
    int balance=campaign3.Gems;
    while(!campaign3.Won)
    {
        if(campaign3.Energy==0) { crystalTime.Seconds+=15000; campaign3.Recover(); }
        var move=campaign3.FindMove()!.Value;
        int power=campaign3.Energy;
        Check(campaign3.Play(move.A,move.B) && campaign3.Energy==power-1+campaign3.BonusEnergy);
        foreach(var wave in campaign3.Waves)
            for(int i=0;i<Crystals.Count;i++)
                if(wave.Cleared[i]!=wave.Before[i] && wave.Cleared[i]!=0)
                    formed.Add(Crystals.Power(wave.Cleared[i]));
    }
    Check(campaign3.Gems==balance+campaign3.Reward+campaign3.Bonus && !campaign3.Play(0,0,CrystalPower.Prism));
    Check(campaign3.Reward%10==0 && campaign3.MaxEnergy==50+5*(level-1));
    int beforeLevel=campaign3.Energy;
    var kept=Enumerable.Range(0,80).Select(i=>campaign3[i]).ToArray();
    Check(campaign3.Next()==(level<100));
    Check(campaign3.Energy==beforeLevel+(level<100 ? 5 : 0));
    Check(Enumerable.Range(0,80).All(i=>campaign3[i]==kept[i]));
}
Check(formed.Count==3);
campaign3.ReplayFinal();
Check(!campaign3.Won && campaign3.Level==100 && campaign3.Progress==0);
Check(Enum.GetValues<DailyGoal>().Sum(GameProfile.Prize)==15);
Console.WriteLine("100 crystal levels passed");
var clock = new ManualTime();
var freshGame = new Workshop(rng,clock);
Check(freshGame.OrderCount==1 && freshGame.MergePrice==0 && freshGame[13]==34);
Check(Enumerable.Range(0,Workshop.Count).Count(i=>freshGame[i]!=0)==1);
Check(Enumerable.Range(0,freshGame.Length(0)).All(j=>Workshop.Family(freshGame.Request(0,j))==3));
var file = Path.GetTempFileName();
try
{
    // Advance wall time with no dispatcher ticks. Compare resuming a suspended
    // session with a fresh load from exactly the same saved state.
    var dailyAccount=new Workshop(time:clock);
    while(dailyAccount.Profile.Earned<5 && dailyAccount.Crystals.Energy>0)
    {
        var puzzle=dailyAccount.Crystals;
        if(puzzle.Won) Check(puzzle.Next());
        if(dailyAccount.Profile.Progress(DailyGoal.Powers)<3) Check(puzzle.Play(35,35,CrystalPower.Flower));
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
    Check(crystalGame.Play(35,35,CrystalPower.Flower) && crystalGame.Waves[0].Cleared.Count(x=>x==0)==9);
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
        int color=Crystals.Color(isolated[35]);
        int expected=kind==CrystalPower.Star ? 17 : Enumerable.Range(0,80).Count(i=>Crystals.Color(isolated[i])==color);
        Check(isolated.Play(35,35,kind) && isolated.Waves[0].Cleared.Count(x=>x==0)==expected);
        Check(isolated.Gems==250-Crystals.Price(kind)+(isolated.Won ? isolated.Reward+isolated.Bonus : 0));
    }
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
    Check(!offers.Move(clone,right) && !offers.Move(right,clone) && !offers.Transfer(0,clone));
    offers.Remove(clone);
    Check(offers.IsClone(clone) && offers.MergePrice==0 && !offers.CanUpgrade(clone));
    offers.Save(file);
    clock.Seconds=29;
    var bought=Workshop.Load(file,clock);
    Check(bought.BuyClone(clone) && bought.Gems==240 && bought.Amount(36)==2 && !bought.BuyClone(clone));
    clock.Seconds=30;
    Check(!offers.BuyClone(clone) && offers.ExpireClones() && Workshop.Load(file,clock)[clone]==0);
    clock.Seconds=0;
    var progression=new Workshop(rng,clock);
    string[] ranks=["0001","0002","0013","0023","0035","0045","1045","2045","3045","4145","4245","4345","4445"];
    foreach (var expected in ranks)
    {
        Check(string.Concat(Enumerable.Range(0,4).Select(progression.Rank))==expected);
        Check(progression.OrderCount==expected.Count(x=>x!='0'));
        Check(progression.Needed%10==0 && progression.Needed>=60 && (progression.Level!=1 || progression.Needed==60));
        Check(progression.MaxEnergy==195+5*progression.Level && progression.Jokers==progression.Level/5);
        for(int i=0;i<progression.OrderCount;i++)
        for(int j=0;j<progression.Length(i);j++)
        {
            int id=progression.Request(i,j);
            Check(Workshop.Tier(id)>=2 && progression.Rank(Workshop.Family(id))>=(id>44 ? 2 : 1));
        }
        progression.Save(file);
        var bytes=File.ReadAllBytes(file);
        BitConverter.GetBytes(progression.Needed-2).CopyTo(bytes,87);
        bytes[77]=bytes[78]=36;
        bytes[152]=0;
        var free=Enumerable.Range(0,Workshop.Count).Where(i=>progression[i]==0).Take(2).ToArray();
        foreach(int index in free) bytes[4+index]=36;
        File.WriteAllBytes(file,bytes);
        progression=Workshop.Load(file,clock);
        Check(progression.Complete(0));
    }
    int target=progression.Generate(13), original=progression[target];
    int joker=progression.PlaceJoker();
    Check(joker>=0 && progression[joker]==Workshop.Joker && !progression.Move(joker,13));
    Check(!progression.Transfer(0,joker) && progression.StoreJoker(joker) && progression.Jokers==2);
    joker=progression.PlaceJoker();
    progression.Save(file);
    progression=Workshop.Load(file,clock);
    Check(progression[joker]==Workshop.Joker && progression.CanMerge(joker,target));
    Check(progression.Move(joker,target) && progression[target]==original+1 && progression[joker]==0);
    progression.Save(file);
    Check(Workshop.Load(file,clock).Jokers==1 && progression.Restart().Jokers==0);
    var full=File.ReadAllBytes(file);
    for(int i=0;i<Workshop.Count;i++) if(full[4+i]==0) full[4+i]=35;
    File.WriteAllBytes(file,full);
    var packed=Workshop.Load(file,clock);
    Check(packed.Full && packed.PlaceJoker()<0 && packed.Jokers==1 && packed.Generate(13)<0);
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
        Check(campaign.Flasks.Attempts==20 && campaign.Flasks.Next()==(level<100));
    }
    clock.Seconds=0;
    var practice=new Workshop(rng,clock);
    Check(practice.Flasks.Gems==250 && !practice.Flasks.Pour(0,1) && practice.Flasks.Attempts==20);
    Check(practice.Flasks.Pour(0,2) && practice.Flasks.CanUndo && practice.Flasks.Attempts==19);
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
    Check(three.Complete(0) && three.Gems==11 && three.Energy==201 && three.Xp==3);
    for(int tier=2;tier<=10;tier++)
    {
        fixture[77]=fixture[78]=(byte)(tier+1);
        fixture[152]=0;
        fixture[155]=1;
        File.WriteAllBytes(file,fixture);
        var priced=Workshop.Load(file,clock);
        Check(priced.Points(0)==2*new[]{1,2,3,4,5,6,8,10,12}[tier-2]);
        Check(priced.Bonus(0)==new[]{1,3,5,10,20,50,75,100,250}[tier-2]);
        Check(priced.Bonus(0,true)==new[]{1,2,3,4,5,6,8,10,25}[tier-2]);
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
    Check(!game.Exchange(60,true) && game.Exchange(64,true) && game.Energy==310 && game.Exchange(64,false) && game.Exchange(64,false));
    Check(!game.Exchange(60,true) && game.Unlock() && game.Slots==3 && game.Gems==251);
    var fresh=game.Restart();
    Check(fresh.HasPassword && fresh.Refill("secret1",300,1000) && fresh.Slots==2 && fresh.Gems==1250 && fresh.Energy==500);
    Check(!fresh.Refill("secret1",301,1) && !fresh.Refill("secret1",1,1001));
    Check(fresh.Flasks.Pour(0,2) && !fresh.RefillFlasks("wrong",1,1000));
    Check(fresh.Flasks.Attempts==19 && fresh.Flasks.Gems==250 && fresh.RefillFlasks("secret1",1,1000));
    Check(fresh.Flasks.Attempts==20 && fresh.Flasks.Gems==1250 && fresh.Gems==1250);
    int previous=1;
    for(int n=0;n<100 && game.Level<100;n++)
    {
        Check(Enumerable.Range(0,game.Length(0)).All(j=>Workshop.Tier(game.Request(0,j))>=2));
        game.Save(file);
        data=File.ReadAllBytes(file);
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
        Check(game.Bonus(0)==500 && game.Complete(0));
        Check(game.Level>=previous && game.Gems==gems+500+Enumerable.Range(previous+1,game.Level-previous).Sum(Workshop.LevelGems));
        previous=game.Level;
    }
    Check(game.Level==100 && game.MaxEnergy==695 && game.Jokers==20 && game.Energy==10210);
    Check(Enumerable.Range(0,4).All(f=>game.Rank(f)==(f==3 ? 5 : 4)));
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
            if (f!=3 || rank!=4) row.Children.Add(new ItemIcon { Item=Workshop.SourceId(f),Rank=rank,Width=72,Height=72 });
        gallery.Children.Add(row);
    }
    shell.Height=288;
    shell.Content=gallery;
    Snapshot("generators");
    shell.Height=740;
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
foreach (var entry in new[]{("Special","special"),("Cards","cards"),("Автообъединение","auto"),("Начать заново","reset"),("Коллекции","book"),("Склад","store"),("Ур.","levels"),("+","parent")})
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
    var hit=crystalBoard.TranslatePoint(new Point(350,450),shell)!.Value;
    shell.MouseDown(hit,MouseButton.Left);
    shell.MouseUp(hit,MouseButton.Left);
    Check(crystalBoard.Busy && crystalBoard.Game.Energy==49+crystalBoard.Game.BonusEnergy);
    Pump(730*crystalBoard.Game.Waves.Count+800);
    Check(!crystalBoard.Busy && Workshop.Load(mergeFile).Crystals.Progress>=9);
    foreach(string effect in new[]{"Star","Prism"})
    {
        new Workshop().Save(mergeFile);
        matchPage=new CrystalsPage(mergeFile);
        shell.Content=matchPage;
        Pump(180);
        crystalBoard=matchPage.FindControl<CrystalBoard>("Board")!;
        ClickButton(effect);
        Pump(60);
        var point=Center(35);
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
    Check(Workshop.Load(mergeFile).Flasks.Gems==350 && Workshop.Load(mergeFile).Flasks.Attempts==20);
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
    Check(orders.Children.Count==3 && orders.Parent is ScrollViewer);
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
    Check(!Checked(0) && Checked(1) && !Checked(2));
    var pos=orders.Children[0].TranslatePoint(new Point(30,30),shell)!.Value;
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

sealed class AlwaysClone : Random
{
    public override int Next(int maxValue) => 0;
}

sealed class ManualTime : TimeProvider
{
    public long Seconds;
    public override DateTimeOffset GetUtcNow() => DateTimeOffset.FromUnixTimeSeconds(Seconds);
}
