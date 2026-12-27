using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace AlisGames.Core;

public enum CrystalPower { None, Flower, Star, Prism }

public sealed class Crystals
{
    public const int Width=8, Height=10, Count=Width*Height, LastLevel=200, EnergyPrice=5;
    public int MaxEnergy => 50+5*(Level-1);
    private readonly GameProfile profile;
    private readonly TimeProvider clock;
    private readonly Random rng;
    private readonly byte[] board=new byte[Count];
    private readonly byte[] collected=new byte[6];
    private int rules=14;
    public int ShieldsRemoved { get; private set; }
    public static int ShieldTargetAt(int level) => level<10 ? 0 : Math.Min(12,2+(level-10)/10);
    public static int LayersAt(int level)=>level<50 ? 3 : level<100 ? 4 : level<150 ? 5 : 6;
    public List<int> NewShields { get; }=new();
    public int ShieldTarget => rules<12 ? 0 : rules==12 ? (Level>=15 && Level%3==0 ? 1+(Level-15)/15 : 0) : rules==13 ? (Level<15 ? 0 : 1+(Level-15)/16) : ShieldTargetAt(Level);
    public int GoalTotal => GoalCount+(ShieldTarget>0 ? 1 : 0);
    private long stamp;
    private long Now => clock.GetUtcNow().ToUnixTimeSeconds();
    public int Energy { get; private set; }=50;
    public int Gems { get; private set; }=250;
    public int Level { get; private set; }=1;
    public int Progress { get; private set; }
    public bool Sound { get; set; }=true;
    public static int TargetAt(int level) => 30+5*(level-1)-2*Math.Max(0,level-100);
    public static int RewardAt(int level) => (15+2*level+9)/10*10;
    public int Target => TargetAt(Level);
    public int Reward => RewardAt(Level);
    public static int GoalCountAt(int level) =>
        level<8 || level<100 && level%4==3 ? 0 : level<12 ? 1 : level<18 ? 2 :
        3+((level-18)/6)%4;
    public static int GoalColor(int level,int slot) => 1+(level/2+2+slot)%6;
    public static int GoalAmount(int level,int slot) => Math.Max(6,level+(level+7)/8-5*slot);
    public int RequiredColor(int slot) => rules==11 ? Math.Max(5,Level-5*slot) : GoalAmount(Level,slot);
    public int GoalCount => rules switch
    {
        10 => 0,
        11 => Level<8 || Level%2!=0 ? 0 : Level<12 ? 1 : Level<20 ? 2 : 3,
        _ => GoalCountAt(Level)
    };
    public int Collected(int color) => collected[color-1];
    public bool ColorsDone
    {
        get
        {
            for(int n=0;n<GoalCount;n++)
                if(Collected(GoalColor(Level,n))<RequiredColor(n)) return false;
            return true;
        }
    }
    public int Bonus => Won ? Math.Max(0,Progress-Target) : 0;
    public int BonusEnergy => Bonus>0 ? 5 : 0;
    public bool Won => Progress>=Target && ColorsDone && ShieldsRemoved>=ShieldTarget;
    public int SecondsLeft => Energy>=MaxEnergy ? 0 : (int)Math.Clamp(300-(Now-stamp),0,300);
    public byte this[int i] => board[i];
    public static int Color(byte cell) => cell%10;
    // A shield blocks a match, but keeps its color for prism effects.
    private static bool Interior(int i)=>i>=Width && i<Count-Width && i%Width!=0 && i%Width!=Width-1;
    public static bool Shielded(byte cell) => cell is >=41 and <=96 && Color(cell) is >=1 and <=6;
    public static int Layers(byte cell)=>Shielded(cell) ? cell/10-3 : 0;
    public static CrystalPower Power(byte cell) => Shielded(cell) ? CrystalPower.None : (CrystalPower)(cell/10);
    private static int MatchColor(byte cell) => Shielded(cell) ? 0 : Color(cell);

    public int BuyPower(CrystalPower power)
    {
        if(Won || power==0 || !Enum.IsDefined(power) || Gems<Price(power)) return -1;
        var choices=Enumerable.Range(0,Count).Where(i=>board[i] is >=1 and <=6).ToArray();
        if(choices.Length==0) return -1;
        int target=choices[rng.Next(choices.Length)];
        board[target]+=(byte)(10*(int)power);
        Gems-=Price(power);
        return target;
    }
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
        Array.Clear(board);
        BeginRound();
        Energy=MaxEnergy;
        Gems=250;
        stamp=Now;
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
        Array.Clear(collected);
        rules=14;
        ShieldsRemoved=0;
        Waves.Clear();
        NewShields.Clear();
        for(int i=0;i<Count;i++) if(Shielded(board[i])) board[i]=(byte)Color(board[i]);
        if(ShieldTarget==0) return;
        var candidates=Enumerable.Range(0,Count).Where(Interior).ToArray();
        rng.Shuffle(candidates);
        foreach(int i in candidates.OrderBy(i=>Power(board[i])!=0).Take(ShieldTarget))
        {
            int depth=LayersAt(Level);
            board[i]=(byte)(Color(board[i])+10*(3+depth));
            NewShields.Add(i);
        }
        EnsureMoves();
    }

    private byte Draw() => (byte)rng.Next(1,Level<5 ? 6 : 7);
    private void Deal()
    {
        do
        {
            for(int i=0;i<Count;i++)
            {
                if(Shielded(board[i])) continue;
                byte c;
                do c=Draw();
                while ((i%Width>=2 && board[i-1]==c && board[i-2]==c) ||
                       (i>=2*Width && board[i-Width]==c && board[i-2*Width]==c));
                board[i]=c;
            }
        } while (FindMove()==null);
    }

    private void EnsureMoves()
    {
        if(!Enumerable.Range(0,Count).Any(LineAt) && FindMove()!=null) return;
        var slots=Enumerable.Range(0,Count).Where(i=>!Shielded(board[i])).ToArray();
        var original=(byte[])board.Clone();
        var loose=slots.Select(i=>board[i]).ToArray();
        for(int attempt=0;attempt<512;attempt++)
        {
            rng.Shuffle(loose);
            for(int k=0;k<slots.Length;k++) board[slots[k]]=loose[k];
            if(!Enumerable.Range(0,Count).Any(LineAt) && FindMove()!=null) return;
        }
        // A strongly skewed colour distribution can defeat random shuffles.
        // Search small permutations on the original field without replacing its pieces.
        original.CopyTo(board,0);
        rng.Shuffle(slots);
        foreach(int a in slots)
        foreach(int b in slots)
        {
            if(a>=b || Color(board[a])==Color(board[b])) continue;
            Swap(a,b);
            if(!Enumerable.Range(0,Count).Any(LineAt) && FindMove()!=null) return;
            Swap(a,b);
        }
        // Even a pathological layout must remain playable. Keep every colour and pin.
        if(FindMove()==null) board[slots[0]]+=10;
    }

    private static bool Adjacent(int a,int b) =>
        Math.Abs(a%Width-b%Width)+Math.Abs(a/Width-b/Width)==1;

    private void Swap(int a,int b) => (board[a],board[b])=(board[b],board[a]);

    private bool LineAt(int i)
    {
        int color=MatchColor(board[i]);
        if(color==0) return false;
        foreach(int step in new[]{1,Width})
        {
            int length=1;
            for(int j=i+step;j<Count && Adjacent(j-step,j) && MatchColor(board[j])==color;j+=step) length++;
            for(int j=i-step;j>=0 && Adjacent(j+step,j) && MatchColor(board[j])==color;j-=step) length++;
            if(length>=3) return true;
        }
        return false;
    }

    public (int A,int B)? FindMove()
    {

        for(int i=0;i<Count;i++)
        foreach(int j in new[]{i+1,i+Width})
        {
            if(j>=Count || !Adjacent(i,j) || Shielded(board[i]) || Shielded(board[j])) continue;
            if(MatchColor(board[i])==MatchColor(board[j])) continue;
            Swap(i,j);
            bool valid=LineAt(i)||LineAt(j);
            Swap(i,j);
            if(valid) return (i,j);
        }
        for(int i=0;i<Count;i++) if(Power(board[i])!=0) return (i,i);
        return null;
    }

    public bool Play(int a,int b)
    {
        Recover();
        if(Won || Energy==0 || (uint)a>=Count || (uint)b>=Count) return false;
        if(Shielded(board[a]) || Shielded(board[b])) return false;
        int trigger=-1;
        if(a==b)
        {
            if(Power(board[a])==0) return false;
            trigger=a;
        }
        else
        {
            if(!Adjacent(a,b)) return false;
            Swap(a,b);
            if(!LineAt(a) && !LineAt(b))
            {
                if(Power(board[b])!=0) trigger=b;
                else { Swap(a,b); return false; }
            }
        }
        Energy--;
        Waves.Clear();
        if(trigger>=0) Resolve(new HashSet<int>{trigger},new());
        while(true)
        {
            var matches=Matches(Waves.Count==0 ? b : -1,Waves.Count==0 ? a : -1);
            if(matches.hit.Count==0) break;
            Resolve(matches.hit,matches.spawn);
        }
        if (FindMove()==null) EnsureMoves();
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
            int color=MatchColor(board[i]);
            if(color==0) continue;
            if(i>=step && Adjacent(i-step,i) && MatchColor(board[i-step])==color) continue;
            int end=i+step;
            while(end<Count && Adjacent(end-step,end) && MatchColor(board[end])==color) end+=step;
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

    private void Resolve(HashSet<int> hit,Dictionary<int,CrystalPower> spawn)
    {
        var before=(byte[])board.Clone();
        var effects=new List<(int,CrystalPower)>();
        var damage=new int[Count];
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
                    if(remove && Shielded(board[j])) damage[j]++;
                    else if(remove && hit.Add(j)) queue.Enqueue(j);
                }
            }
            Expand(Power(board[i]));

        }
        for(int s=0;s<Count;s++)
        {
            if(!Shielded(before[s])) continue;
            if(hit.Any(j=>Adjacent(s,j) && before[j]==Color(before[s]) && !spawn.ContainsKey(j))) damage[s]++;
            if(damage[s]>=Layers(before[s])) hit.Add(s);
            else board[s]-=(byte)(10*damage[s]);
        }
        foreach(int i in hit)
        {
            if(Shielded(board[i])) ShieldsRemoved++;
            int slot=Color(board[i])-1;
            if(!spawn.ContainsKey(i) && collected[slot]<byte.MaxValue) collected[slot]++;
            board[i]=0;
        }
        foreach(var (pos,power) in spawn) board[pos]=(byte)(Color(before[pos])+10*(int)power);
        int removed=hit.Count-spawn.Count;
        profile.Advance(DailyGoal.Crystals,removed);
        Progress+=removed;
        var cleared=(byte[])board.Clone();
        for(int x=0;x<Width;x++)
        {
            int dest=Count-Width+x;
            for(int src=dest;src>=0;src-=Width)
            {
                if(board[src]==0 || Shielded(board[src])) continue;
                while(Shielded(board[dest])) dest-=Width;
                board[dest]=board[src];
                dest-=Width;
            }
            for(;dest>=0;dest-=Width)
                if(!Shielded(board[dest])) board[dest]=Draw();
        }
        Waves.Add(new(before,cleared,(byte[])board.Clone(),Progress,effects));
    }

    public const int SaveSize=116;
    internal void Write(BinaryWriter w)
    {
        w.Write(Level); w.Write(Progress); w.Write(Energy); w.Write(Gems);
        w.Write(stamp); w.Write(Sound); w.Write(board);
        w.Write((byte)rules); w.Write(collected); w.Write(ShieldsRemoved);
    }
    internal void Read(BinaryReader r,int version)
    {
        Level=r.ReadInt32(); Progress=r.ReadInt32(); Energy=r.ReadInt32(); Gems=r.ReadInt32();
        stamp=r.ReadInt64(); Sound=r.ReadBoolean();
        r.BaseStream.ReadExactly(board);
        if(version>=11)
        {
            rules=version>=12 ? r.ReadByte() : r.ReadBoolean() ? 10 : Progress>0 ? 11 : 12;
            r.BaseStream.ReadExactly(collected);
            if(version>=12) ShieldsRemoved=r.ReadInt32();
        }
        else if(Progress>0) rules=10; // Keep the old objective for an unfinished round.
        if(rules is <10 or >14 || ShieldsRemoved<0 || ShieldsRemoved>Progress ||
           Level is <1 or >LastLevel || Progress<0 || Progress>1000000 || Energy<0 || Gems<0 ||
           board.Count(Shielded)>12 || (Level<(rules==14 ? 10 : 15) && board.Any(Shielded)) ||
           board.Any(c=>Color(c) is <1 or >6 || !Enum.IsDefined(Power(c))) ||
           Enumerable.Range(0,Count).Any(LineAt)) throw new InvalidDataException();
        Recover();
        if(rules<13 && Level>=15 && !Won)
        {
            // Preserve an old round's objective while filling missing targets.
            int missing=ShieldTarget-ShieldsRemoved-board.Count(Shielded);
            foreach(int i in Enumerable.Range(0,Count).Where(i=>Interior(i) && board[i]<=6).Take(missing)) board[i]+=40;
        }
        EnsureMoves();
    }
}
