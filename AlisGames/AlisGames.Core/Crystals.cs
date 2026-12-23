using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace AlisGames.Core;

public enum CrystalPower { None, Flower, Star, Prism }

public sealed class Crystals
{
    public const int Width=8, Height=10, Count=Width*Height, LastLevel=100, EnergyPrice=5;
    public int MaxEnergy => 50+5*(Level-1);
    private readonly GameProfile profile;
    private readonly TimeProvider clock;
    private readonly Random rng;
    private readonly byte[] board=new byte[Count];
    private long stamp;
    private long Now => clock.GetUtcNow().ToUnixTimeSeconds();
    public int Energy { get; private set; }=50;
    public int Gems { get; private set; }=250;
    public int Level { get; private set; }=1;
    public int Progress { get; private set; }
    public bool Sound { get; set; }=true;
    public static int TargetAt(int level) => 30+5*(level-1);
    public static int RewardAt(int level) => (15+2*level+9)/10*10;
    public int Target => TargetAt(Level);
    public int Reward => RewardAt(Level);
    public int Bonus => Math.Max(0,Progress-Target);
    public int BonusEnergy => Bonus>0 ? 5 : 0;
    public bool Won => Progress>=Target;
    public int SecondsLeft => Energy>=MaxEnergy ? 0 : (int)Math.Clamp(300-(Now-stamp),0,300);
    public byte this[int i] => board[i];
    public static int Color(byte cell) => cell%10;
    public static CrystalPower Power(byte cell) => (CrystalPower)(cell/10);
    public static int Price(CrystalPower power) => power switch
    {
        CrystalPower.Flower=>25, CrystalPower.Star=>50, CrystalPower.Prism=>100,
        _=>throw new ArgumentOutOfRangeException(nameof(power))
    };

    // Snapshots let the UI animate each wave while the save already contains the final state.
    public record Wave(byte[] Before,byte[] Cleared,byte[] After,int Progress,List<(int Cell,CrystalPower Kind)> Effects);
    public List<Wave> Waves { get; }=new();
    public Crystals(GameProfile profile,TimeProvider clock,Random? random=null)
    {
        this.profile=profile;
        this.clock=clock;
        rng=random??Random.Shared;
        stamp=Now;
        Deal();
    }

    public void Recover()
    {
        long now=Now;
        if (Energy>=MaxEnergy || now<stamp) { stamp=now; return; }
        int amount=(int)Math.Min(MaxEnergy-Energy,(now-stamp)/300);
        Energy+=amount;
        stamp=Energy==MaxEnergy ? now : stamp+amount*300;
    }

    internal void AddResources(int energy,int gems)
    {
        Recover();
        Energy+=energy;
        Gems+=gems;
    }

    public bool BuyEnergy(int amount)
    {
        if(amount<1 || amount>Gems/EnergyPrice) return false;
        AddResources(amount,-amount*EnergyPrice);
        return true;
    }

    public void Reset()
    {
        Level=1;
        Progress=0;
        Energy=MaxEnergy;
        Gems=250;
        stamp=Now;
        Waves.Clear();
        Deal();
    }

    public bool Exchange()
    {
        if (!profile.Spend()) return false;
        Gems+=100;
        return true;
    }

    public bool Next()
    {
        if (!Won || Level==LastLevel) return false;
        Recover();
        Level++;
        Energy+=5;
        BeginRound();
        return true;
    }

    public void ReplayFinal()
    {
        if (Level==LastLevel && Won) BeginRound();
    }

    private void BeginRound()
    {
        Progress=0;
        Waves.Clear();
    }

    private byte Draw() => (byte)rng.Next(1,Level<16 ? 6 : 7);
    private void Deal()
    {
        do
        {
            for(int i=0;i<Count;i++)
            {
                byte c;
                do c=Draw();
                while ((i%Width>=2 && board[i-1]==c && board[i-2]==c) ||
                       (i>=2*Width && board[i-Width]==c && board[i-2*Width]==c));
                board[i]=c;
            }
        } while (FindMove()==null);
    }

    private static bool Adjacent(int a,int b) =>
        Math.Abs(a%Width-b%Width)+Math.Abs(a/Width-b/Width)==1;

    private void Swap(int a,int b) => (board[a],board[b])=(board[b],board[a]);

    private bool LineAt(int i)
    {
        int color=Color(board[i]);
        foreach(int step in new[]{1,Width})
        {
            int length=1;
            for(int j=i+step;j<Count && Adjacent(j-step,j) && Color(board[j])==color;j+=step) length++;
            for(int j=i-step;j>=0 && Adjacent(j+step,j) && Color(board[j])==color;j-=step) length++;
            if(length>=3) return true;
        }
        return false;
    }

    public (int A,int B)? FindMove()
    {

        for(int i=0;i<Count;i++)
        foreach(int j in new[]{i+1,i+Width})
        {
            if(j>=Count || !Adjacent(i,j)) continue;
            if(Color(board[i])==Color(board[j])) continue;
            Swap(i,j);
            bool valid=LineAt(i)||LineAt(j);
            Swap(i,j);
            if(valid) return (i,j);
        }
        for(int i=0;i<Count;i++) if(Power(board[i])!=0) return (i,i%Width==0 ? i+1 : i-1);
        return null;
    }

    public bool Play(int a,int b,CrystalPower buy=CrystalPower.None)
    {
        Recover();
        if(Won || Energy==0 || (uint)a>=Count || (uint)b>=Count) return false;
        bool trigger=false;
        if(buy!=0)
        {
            if(a!=b || !Enum.IsDefined(buy) || Gems<Price(buy)) return false;
            Gems-=Price(buy);
        }
        else if(a==b)
        {
            if(Power(board[a])==0) return false;
        }
        else
        {
            if(!Adjacent(a,b)) return false;
            Swap(a,b);
            if(!LineAt(a) && !LineAt(b))
            {
                if(Power(board[b])==0) { Swap(a,b); return false; }
                trigger=true;
            }
        }
        Energy--;
        Waves.Clear();
        if(a==b || trigger) Resolve(new HashSet<int>{b},new(),buy);
        while(true)
        {
            var matches=Matches(Waves.Count==0 ? b : -1,Waves.Count==0 ? a : -1);
            if(matches.hit.Count==0) break;
            Resolve(matches.hit,matches.spawn,CrystalPower.None);
        }
        if (FindMove()==null) Deal();
        if (Won)
        {
            Gems+=Reward+Bonus;
            Energy+=BonusEnergy;
        }
        return true;
    }

    // Intersecting horizontal/vertical runs form one group, parallel runs stay independent.
    private (HashSet<int> hit,Dictionary<int,CrystalPower> spawn) Matches(int first,int second)
    {
        var runs=new List<HashSet<int>>();
        foreach(int step in new[]{1,Width})
        for(int i=0;i<Count;i++)
        {
            int color=Color(board[i]);
            if(i>=step && Adjacent(i-step,i) && Color(board[i-step])==color) continue;
            int end=i+step;
            while(end<Count && Adjacent(end-step,end) && Color(board[end])==color) end+=step;
            if(end-i>=3*step) runs.Add(Enumerable.Range(0,(end-i)/step).Select(n=>i+n*step).ToHashSet());
        }
        var hit=new HashSet<int>();
        var spawn=new Dictionary<int,CrystalPower>();
        while(runs.Count>0)
        {
            var group=runs[0];
            runs.RemoveAt(0);
            int longest=group.Count, cross=-1;
            int index;
            while((index=runs.FindIndex(group.Overlaps))>=0)
            {
                var other=runs[index];
                cross=other.First(group.Contains);
                longest=Math.Max(longest,other.Count);
                group.UnionWith(other);
                runs.RemoveAt(index);
            }
            hit.UnionWith(group);
            var kind=longest>=5 ? CrystalPower.Prism : cross>=0 ? CrystalPower.Star :
                longest==4 ? CrystalPower.Flower : CrystalPower.None;
            if(kind==0) continue;
            int pos=new[]{cross,first,second}.Concat(group).FirstOrDefault(i=>group.Contains(i) && Power(board[i])==0,-1);
            if(pos>=0) spawn[pos]=kind;
        }
        return (hit,spawn);
    }

    private void Resolve(HashSet<int> hit,Dictionary<int,CrystalPower> spawn,CrystalPower buy)
    {
        var before=(byte[])board.Clone();
        var effects=new List<(int,CrystalPower)>();
        var queue=new Queue<int>(hit);
        while(queue.TryDequeue(out int i))
        {
            void Expand(CrystalPower kind)
            {
                if(kind==0) return;
                effects.Add((i,kind));
                profile.Advance(DailyGoal.Powers);
                for(int j=0;j<Count;j++)
                {
                    int dx=Math.Abs(i%Width-j%Width),dy=Math.Abs(i/Width-j/Width);
                    bool remove=kind switch
                    {
                        CrystalPower.Flower=>dx<=1 && dy<=1,
                        CrystalPower.Star=>dx==0 || dy==0,
                        _=>Color(board[i])==Color(board[j])
                    };
                    if(remove && hit.Add(j)) queue.Enqueue(j);
                }
            }
            Expand(Power(board[i]));
            Expand(buy);
            buy=CrystalPower.None;
        }
        foreach(int i in hit) board[i]=0;
        foreach(var (pos,power) in spawn) board[pos]=(byte)(Color(before[pos])+10*(int)power);
        int removed=hit.Count-spawn.Count;
        profile.Advance(DailyGoal.Crystals,removed);
        Progress+=removed;
        var cleared=(byte[])board.Clone();
        for(int x=0;x<Width;x++)
        {
            int dest=Count-Width+x;
            for(int src=dest;src>=0;src-=Width)
                if(board[src]!=0) { board[dest]=board[src]; dest-=Width; }
            for(;dest>=0;dest-=Width) board[dest]=Draw();
        }
        Waves.Add(new(before,cleared,(byte[])board.Clone(),Progress,effects));
    }

    internal void Write(BinaryWriter w)
    {
        w.Write(Level); w.Write(Progress); w.Write(Energy); w.Write(Gems);
        w.Write(stamp); w.Write(Sound); w.Write(board);
    }
    internal void Read(BinaryReader r)
    {
        Level=r.ReadInt32(); Progress=r.ReadInt32(); Energy=r.ReadInt32(); Gems=r.ReadInt32();
        stamp=r.ReadInt64(); Sound=r.ReadBoolean();
        r.BaseStream.ReadExactly(board);
        if(Level is <1 or >LastLevel || Progress<0 || Progress>1000000 || Energy<0 || Gems<0 ||
           board.Any(c=>Color(c) is <1 or >6 || !Enum.IsDefined(Power(c))) ||
           Enumerable.Range(0,Count).Any(LineAt)) throw new InvalidDataException();
        Recover();
        if(FindMove()==null) Deal();
    }
}
