using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace AlisGames.Core;

public sealed class Honeycomb : AttemptGame
{
    public const int BreakCost=100,MoveCost=75,RefreshCost=50,Threshold=10;
    public record struct Cell(int Q,int R,int Unlock);
    public record Step(int From,int To,int Count,byte[][] Before,int Points,int Multiplier=1);
    public List<Step> Steps {get;}=new();
    public Cell[] Cells {get;private set;}=[];
    // The last three piles are offered in the tray. Bottom chip comes first.
    private List<byte>[] piles=[];
    private int[][] neighbors=[];
    private int batch;
    public int Score {get;private set;}
    public bool Active {get;private set;}
    public bool Won=>Score>=Target;
    private bool legacy;
    internal bool OldLayout { get; private set; }
    public int Target=>legacy ? (Level<=4 ? 50+100*(Level-1) : 350+10*(Level-4)) : OldLayout ? OriginalTarget(Level) : TargetAt(Level);
    private static int OriginalTarget(int level)=>50+10*((level-1)*3/4);
    public static int TargetAt(int level)=>OriginalTarget(level)+5*Math.Max(0,level-30);
    public static int ColorsAt(int level)=>level switch
    {
        <3=>4, <8=>5, <16=>6, <30=>7, <45=>8, <62=>9, <80=>10,
        <100=>11, <123=>12, <148=>13, <175=>14, _=>15
    };
    public int Count=>Cells.Length;
    public bool Full=>!Enumerable.Range(0,Count).Any(Free);
    public bool Changed=>Active || batch>1;
    public IReadOnlyList<byte> this[int i]=>piles[i];
    public bool Free(int i)=>i>=0 && i<Count && Cells[i].Unlock<=Score && piles[i].Count==0;
    public bool Occupied(int i)=>i>=0 && i<Count && piles[i].Count>0;
    public byte[][] Snapshot()=>piles.Select(p=>p.ToArray()).ToArray();

    public Honeycomb(GameProfile profile,TimeProvider clock):base(profile,clock)=>Start();

    private void Start(bool oldLayout=false)
    {
        OldLayout=oldLayout;
        legacy=false;
        Score=batch=0;
        Active=false;
        Steps.Clear();
        int width=Level==1 ? 3 : Level<=3 ? 4 : Math.Min(11,5+(Level-4)/27);
        int height=Level<=2 ? 3 : Math.Min(12,4+(Level-3)/23);
        if(!oldLayout && Level>=4) { width=5; height=4; }
        var cells=new List<Cell>();
        for(int q=0;q<width;q++)
        for(int y=0;y<height;y++)
            cells.Add(new(q,y-q/2,0));
        if(oldLayout && Level>=4) cells.Add(new(width/2,height-width/4,0));
        if(!oldLayout && Level>=4)
        {
            // Complete one centred row or column at a time, keeping existing coordinates.
            while(cells.Count<Level+17)
            {
                bool row=height<width;
                int length=row ? width : height;
                for(int k=0;k<length && cells.Count<Level+17;k++)
                {
                    int offset=(length-1)/2+(k%2==0 ? -k/2 : (k+1)/2);
                    int q=row ? offset : width;
                    cells.Add(new(q,(row ? height : offset)-q/2,0));
                }
                if(row) height++; else width++;
            }
        }
        Cells=cells.ToArray();
        if(Level>=3)
        {
            int locks=Level==3 ? 1 : Math.Min(Count/3,3+(Level-4)/(oldLayout ? 8 : 4));
            var ids=Enumerable.Range(0,Count).ToArray();
            new Random(7841+Level).Shuffle(ids);
            for(int j=0;j<locks;j++)
            {
                int need=Math.Max(10,Target*(j+1)/(locks+2)/5*5);
                if(!oldLayout && Level>30)
                    need=5*(int)(Target*(.04+.9*(j+1)/(locks+1))/5);
                Cells[ids[j]]=Cells[ids[j]] with { Unlock=need };
            }
        }
        var indices=new Dictionary<(int,int),int>(Count);
        for(int i=0;i<Count;i++) indices[(Cells[i].Q,Cells[i].R)]=i;
        (int q,int r)[] directions=[(-1,0),(-1,1),(0,-1),(0,1),(1,-1),(1,0)];
        neighbors=new int[Count][];
        for(int i=0;i<Count;i++)
        {
            var adjacent=new List<int>(6);
            foreach(var d in directions)
                if(indices.TryGetValue((Cells[i].Q+d.q,Cells[i].R+d.r),out int id)) adjacent.Add(id);
            adjacent.Sort();
            neighbors[i]=adjacent.ToArray();
        }
        piles=Enumerable.Range(0,Count+3).Select(_=>new List<byte>()).ToArray();
        Deal();
    }

    private void Deal()
    {
        var random=new Random(unchecked(317*Level+7919*batch++));
        int colors=legacy ? Math.Min(8,Level+2) : ColorsAt(Level);
        double progress=Math.Min(1,(double)Score/Target);
        for(int i=Count;i<Count+3;i++)
        {
            var pile=piles[i];
            var previous=pile.ToArray();
            pile.Clear();
            int n=random.Next(100)<16 ? random.Next(1,3) : random.Next(3,8);
            byte top=(byte)random.Next(1,colors+1);
            // Show newly unlocked colours immediately instead of waiting for a random draw.
            if(!legacy && Level==1 && batch==1) top=(byte)(i-Count+1);
            if(!legacy && i==Count && (Level==1 && batch==2 || batch==1 && colors>ColorsAt(Level-1)))
                top=(byte)colors;
            int bands=1;
            if(n>=2 && progress>=.18 && random.NextDouble()<.15+progress*.27+Level*.0008)
                bands=Level>=25 && progress>=.60 && n>=6 && random.NextDouble()<.20 ? 3 : 2;
            int split=random.Next(1,Math.Max(2,n));
            if(bands==2 && n>=4 && random.Next(2)==0)
                split=random.Next(2)==0 ? random.Next(1,3) : n-random.Next(1,3);
            for(int b=0;b<bands;b++)
            {
                if(b>0) top=(byte)((top-1+random.Next(1,colors))%colors+1);
                int end=bands==2 && b==0 ? split : n*(b+1)/bands;
                while(pile.Count<end) pile.Add(top);
            }
            if(pile.SequenceEqual(previous)) pile.Add(top);
        }
    }

    private void Record(int from,int to,int count)=>Steps.Add(new(from,to,count,Snapshot(),Score));
    public bool Place(int slot,int to)
    {
        if(Won || !Free(to) || (uint)slot>=3 || piles[Count+slot].Count==0) return false;
        Recover();
        if(!Active)
        {
            if(Attempts==0) return false;
            if(Attempts==MaxAttempts) stamp=Now;
            Attempts--;
            Active=true;
        }
        Steps.Clear();
        int src=Count+slot;
        Record(src,to,piles[src].Count);
        piles[to].AddRange(piles[src]);
        piles[src].Clear();
        Resolve(to);
        if(!Won && piles.Skip(Count).All(p=>p.Count==0)) { Record(-1,-1,0); Deal(); }
        return true;
    }

    public bool Move(int from,int to)
    {
        if(Won || !Occupied(from) || !Free(to) || Gems<MoveCost) return false;
        Gems-=MoveCost;
        Steps.Clear();
        Record(from,to,piles[from].Count);
        (piles[from],piles[to])=(piles[to],piles[from]);
        Resolve(to);
        return true;
    }

    public bool Break(int i)
    {
        if(Won || !Occupied(i) || Gems<BreakCost) return false;
        Gems-=BreakCost;
        Steps.Clear();
        Record(i,-1,piles[i].Count);
        piles[i].Clear();
        return true;
    }

    public bool Refresh()
    {
        if(Won || Gems<RefreshCost) return false;
        Gems-=RefreshCost;
        Steps.Clear();
        Record(-1,-1,0);
        Deal();
        return true;
    }

    private int Run(int i)
    {
        var p=piles[i];
        int n=p.Count;
        while(n>0 && p[n-1]==p[^1]) n--;
        return p.Count-n;
    }

    // Every pour removes one colour segment, including when it exposes another match.
    private void Resolve(int focus)
    {
        // Keep a bridge intact until every matching neighbour has poured into it.
        bool bridge=neighbors[focus].Count(j=>Occupied(j) && piles[j][^1]==piles[focus][^1])>=2;
        while(true)
        {
            int from=-1,to=-1;
            for(int pass=-1;pass<Count && from<0;pass++)
            {
                int i=pass<0 ? focus : pass;
                if(!Occupied(i)) continue;
                foreach(int j in neighbors[i])
                {
                    if(!Occupied(j) || piles[i][^1]!=piles[j][^1]) continue;
                    bool uncover=!(bridge && pass==-1) && Run(i)<piles[i].Count && Run(j)==piles[j].Count;
                    (from,to)=uncover ? (i,j) : (j,i);
                    break;
                }
            }
            if(from>=0)
            {
                if(to!=focus) bridge=false;
                int n=Run(from);
                Record(from,to,n);
                piles[to].AddRange(piles[from].GetRange(piles[from].Count-n,n));
                piles[from].RemoveRange(piles[from].Count-n,n);
                focus=to;
                continue;
            }
            int clear=Array.FindIndex(piles,0,Count,p=>p.Count>=Threshold && p.TakeLast(Threshold).All(c=>c==p[^1]));
            if(clear<0) break;
            int amount=Run(clear);
            Record(clear,-2,amount);
            piles[clear].RemoveRange(piles[clear].Count-amount,amount);
            Score+=amount;
            bridge=false;
            focus=clear;
        }
        int collected=Steps.Sum(s=>s.To==-2 ? s.Count : 0);
        int multiplier=Steps.Count(s=>s.To==-2);
        if(multiplier>1)
        {
            int bonus=0;
            for(int k=0;k<Steps.Count;k++)
            {
                var s=Steps[k];
                Steps[k]=s with { Points=s.Points+bonus, Multiplier=multiplier };
                if(s.To==-2) bonus+=s.Count*(multiplier-1);
            }
            Score+=bonus;
        }
        if(collected>0) profile.Advance(DailyGoal.Honey,collected);
        if(Won)
        {
            Gems+=Reward;
            profile.Advance(DailyGoal.HoneyLevel);
        }
    }

    public bool Restart()
    {
        Recover();
        if(!Changed || Won || Attempts==0) return false;
        Start();
        return true;
    }
    public bool Next()
    {
        if(!Won || Level==LastLevel) return false;
        Level++;
        Start();
        return true;
    }
    public void NewGame()
    {
        Level=1;
        Gems=250;
        Attempts=MaxAttempts;
        stamp=Now;
        Start();
    }
    internal void Write(BinaryWriter w)
    {
        w.Write(Level); w.Write(Gems); w.Write(Attempts); w.Write(stamp); w.Write(Sound);
        w.Write(Active); w.Write(Score); w.Write(batch); w.Write(legacy);
        foreach(var pile in piles) { w.Write(pile.Count); w.Write(pile.ToArray()); }
    }
    internal void Read(BinaryReader r,bool current,bool expanded)
    {
        Level=r.ReadInt32(); Gems=r.ReadInt32(); Attempts=r.ReadInt32(); stamp=r.ReadInt64(); Sound=r.ReadBoolean();
        if(Level is <1 or >LastLevel || Attempts is <0 or >MaxAttempts || Gems<0 || stamp<0) throw new InvalidDataException();
        Start(!expanded);
        Active=r.ReadBoolean(); Score=r.ReadInt32(); batch=r.ReadInt32();
        legacy=current ? r.ReadBoolean() : Active;
        if(Score<0 || Score>Target+Count*Count*20 || batch<1) throw new InvalidDataException();
        for(int i=0;i<piles.Length;i++)
        {
            int n=r.ReadInt32();
            if(n<0 || n>20*Count || n>0 && i<Count && Cells[i].Unlock>Score) throw new InvalidDataException();
            byte[] data=r.ReadBytes(n);
            if(data.Length!=n || data.Any(c=>c is <1 or >15)) throw new InvalidDataException();
            piles[i]=new(data);
        }
        if(!expanded && !Changed && Score==0) Start();
        Recover();
    }
}
