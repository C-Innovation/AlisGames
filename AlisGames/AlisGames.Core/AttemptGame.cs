using System;

namespace AlisGames.Core;

public abstract class AttemptGame
{
    public const int LastLevel=200, MaxAttempts=10, AttemptCost=100;
    public virtual int AttemptLimit=>MaxAttempts;
    public virtual int Interval=>3600;
    public virtual int Price=>AttemptCost;
    protected readonly GameProfile profile;
    protected readonly TimeProvider clock;
    protected long stamp;
    protected long Now => clock.GetUtcNow().ToUnixTimeSeconds();
    public int Level { get; protected set; }=1;
    public int Gems { get; protected set; }=250;
    public int Attempts { get; protected set; }=MaxAttempts;
    public bool Sound { get; set; }=true;
    public int NextAttempt => Attempts==AttemptLimit ? 0 : (int)Math.Clamp(Interval-(Now-stamp),0,Interval);

    protected AttemptGame(GameProfile profile,TimeProvider clock)
    {
        this.profile=profile;
        this.clock=clock;
        stamp=Now;
    }

    private static bool HiddenAt(int level) => level>=16 && level%3!=0;
    protected bool OldHidden => HiddenAt(Level);
    // Both games use the original Flasks difficulty curve.
    public int Reward => RewardAt(Level);
    public static int RewardAt(int level) => level switch
    {
        1=>10, 2=>25, 3=>50, 4=>75, 5=>100,
        >100=>25*(12+(level-101)/25+level/10+2),
        _=>25*((LegacyFlaskLayouts.All[level-1].Length+1)/5 + level/10 + (HiddenAt(level) ? 2 : 0))
    };
    // Earlier saves allowed up to 20 attempts.
    protected int ReadAttempts(int saved)=>saved is >=0 and <=20
        ? Math.Min(saved,AttemptLimit) : throw new System.IO.InvalidDataException();

    public bool Recover()
    {
        long now=Now;
        if (Attempts==AttemptLimit || now<stamp) { stamp=now; return false; }
        int gain=(int)Math.Min(AttemptLimit-Attempts,(now-stamp)/Interval);
        Attempts+=gain;
        stamp=Attempts==AttemptLimit ? now : stamp+Interval*gain;
        return gain>0;
    }

    internal void AddResources(int attempts,int gems)
    {
        Recover();
        Attempts=Math.Min(AttemptLimit,Attempts+attempts);
        Gems+=gems;
    }

    public bool BuyAttempt()
    {
        Recover();
        if (Attempts>=AttemptLimit || Gems<Price) return false;
        Gems-=Price;
        Attempts++;
        return true;
    }

    public bool Exchange()
    {
        if (!profile.Spend()) return false;
        Gems+=100;
        return true;
    }

}
