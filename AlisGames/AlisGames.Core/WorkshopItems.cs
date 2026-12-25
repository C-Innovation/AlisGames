using System;
using System.Linq;

namespace AlisGames.Core;

public sealed partial class Workshop
{
    public const byte Joker = 65;
    public const int JokerPrice = 5;
    public int Jokers { get; private set; }
    public bool BuyJoker()
    {
        if (!Profile.Spend(JokerPrice)) return false;
        Jokers++;
        return true;
    }

    public int PlaceJoker()
    {
        int cell = Array.IndexOf(cells,(byte)0);
        if (Jokers<=0 || cell<0) return -1;
        cells[cell]=Joker;
        Jokers--;
        return cell;
    }

    public bool StoreJoker(int i)
    {
        if (i<0 || i>=Count || cells[i]!=Joker) return false;
        cells[i]=0;
        Jokers++;
        PlaceUpgrades();
        return true;
    }

    public bool CanUpgrade(int i) => i >= 0 && i < Count && !IsClone(i) &&
        cells[i] is not (0 or Joker) && !Source(cells[i]) && Tier(cells[i]) < Limit(cells[i]);

    public bool CanMerge(int from,int to)
    {
        if (from==to) return false;
        if (Source(cells[from]) && !IsClone(from))
            return cells[from]==cells[to] && NeedsMerge(Family(cells[from]));
        if (cells[from]==Joker) return CanUpgrade(to);
        if (cells[to]==Joker) return CanUpgrade(from);
        return cells[from]==cells[to] && CanUpgrade(from);
    }

    // The high bit keeps offers distinct from owned items during all board scans.
    private const byte CloneFlag = 128;
    private readonly long[] expires = new long[Count];
    private static readonly int[] PricesByTier = [0,0,10,20,50,75,100,200,500,700,1000];
    public event Action<int,int>? CloneCreated;
    public bool IsClone(int i) => (cells[i] & CloneFlag) != 0;
    public int ClonePrice(int i) => PricesByTier[Tier(this[i])];
    public int SecondsLeft(int i) => (int)Math.Clamp(expires[i]-Now,0,30);

    private void TryClone(int from, byte item)
    {
        if (random.Next(100) >= 5) return;
        var free = Enumerable.Range(0,Count).Where(i => cells[i]==0 && i!=from).ToArray();
        if (free.Length==0) return;
        int target = free[random.Next(free.Length)];
        cells[target] = (byte)(item | CloneFlag);
        expires[target] = Now + 30;
        CloneCreated?.Invoke(from,target);
    }

    public bool ExpireClones()
    {
        bool changed = false;
        for (int i=0; i<Count; i++)
            if (IsClone(i) && SecondsLeft(i)==0)
            {
                cells[i]=0;
                expires[i]=0;
                changed=true;
            }
        if(changed) PlaceUpgrades();
        return changed;
    }

    public bool BuyClone(int i)
    {
        if (!IsClone(i) || SecondsLeft(i)==0 || Gems<ClonePrice(i)) return false;
        Gems -= ClonePrice(i);
        cells[i] = (byte)this[i];
        expires[i]=0;
        return true;
    }
}
