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
    private enum Layout : byte { Current, Original, Expanded }
    private Layout layout;
    public int Target=>TargetAt(Level);
    private static int OriginalTarget(int level)=>50+10*((level-1)*3/4);
    private static int ExpandedTarget(int level)=>OriginalTarget(level)+5*Math.Max(0,level-30);
    public static int TargetAt(int level)=>2*ExpandedTarget(level);
    public static int ColorsAt(int level)=>level switch
    {
        <3=>4, <8=>5, <16=>6, <25=>7, <35=>8, <45=>9, <55=>10,
        <65=>11, <75=>12, <87=>13, <100=>14, _=>15
    };
    public int Count=>Cells.Length;
    public bool Full=>!Enumerable.Range(0,Count).Any(Free);
    public bool Changed=>Active || batch>1;
    public IReadOnlyList<byte> this[int i]=>piles[i];
    public bool Free(int i)=>i>=0 && i<Count && Cells[i].Unlock<=Score && piles[i].Count==0;
    public bool Occupied(int i)=>i>=0 && i<Count && piles[i].Count>0;
    public byte[][] Snapshot()=>piles.Select(p=>p.ToArray()).ToArray();

    public Honeycomb(GameProfile profile,TimeProvider clock):base(profile,clock)=>Start();

    private void Start(Layout shape=Layout.Current)
    {
        layout=shape;
        bool oldLayout=shape==Layout.Original;
        bool current=shape==Layout.Current;
        Score=batch=0;
        Active=false;
        Steps.Clear();
        int width=Level==1 ? 3 : Level<=3 ? 4 : Math.Min(11,5+(Level-4)/27);
        int height=Level<=2 ? 3 : Math.Min(12,4+(Level-3)/23);
        if(current) width=height=3;
        else if(!oldLayout && Level>=4) { width=5; height=4; }
        var cells=new List<Cell>();
        for(int q=0;q<width;q++)
        for(int y=0;y<height;y++)
            cells.Add(new(q,y-q/2,0));
        if(oldLayout && Level>=4) cells.Add(new(width/2,height-width/4,0));
        if(!oldLayout && Level>=4)
        {
            // Complete one centred row or column at a time, keeping existing coordinates.
            int size=current ? 9+3*((Level-1)/3) : Level+17;
            while(cells.Count<size)
            {
                bool row=height<width;
                int length=row ? width : height;
                for(int k=0;k<length && cells.Count<size;k++)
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
                int goal=current ? Target : oldLayout ? OriginalTarget(Level) : ExpandedTarget(Level);
                int need=Math.Max(10,goal*(j+1)/(locks+2)/5*5);
                if(!oldLayout && Level>30)
                    need=5*(int)(goal*(.04+.9*(j+1)/(locks+1))/5);
                if(current) need=Math.Min(goal-5,5*(int)Math.Ceiling(need*1.05/5));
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
        int colors=ColorsAt(Level);
        double progress=Math.Min(1,(double)Score/Target);
        for(int i=Count;i<Count+3;i++)
        {
            var pile=piles[i];
            var previous=pile.ToArray();
            pile.Clear();
            int n=random.Next(100)<16 ? random.Next(1,3) : random.Next(3,8);
            byte top=(byte)random.Next(1,colors+1);
            // Show newly unlocked colours immediately instead of waiting for a random draw.
            if(Level==1 && batch==1) top=(byte)(i-Count+1);
            if(i==Count && (Level==1 && batch==2 || batch==1 && colors>ColorsAt(Level-1)))
                top=(byte)colors;
            int bands=1;
            if(n>=2 && batch>1 && random.NextDouble()<.35+progress*.25+Math.Min(100,Level)*.001)
                bands=Level>=20 && progress>=.40 && n>=5 && random.NextDouble()<.30 ? 3 : 2;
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
        while(true)
        {
            // Gather one connected top colour from the leaves inward. Removing
            // a bridge first would strand the piles on its far side.
            int root=-1;
            bool Matches(int i,int j)=>Occupied(j) && piles[i][^1]==piles[j][^1];
            for(int pass=-1;pass<Count;pass++)
            {
                int i=pass<0 ? focus : pass;
                if(!Occupied(i)) continue;
                int degree=0;
                foreach(int j in neighbors[i]) if(Matches(i,j)) degree++;
                if(degree>=2) { root=i; break; }
                if(degree==1 && root<0) root=i;
            }
            if(root>=0)
            {
                var seen=new bool[Count];
                var tree=new List<(int cell,int parent)>{(root,-1)};
                seen[root]=true;
                for(int k=0;k<tree.Count;k++)
                {
                    int i=tree[k].cell;
                    foreach(int j in neighbors[i].Reverse())
                        if(!seen[j] && Matches(i,j)) { tree.Add((j,i)); seen[j]=true; }
                }
                for(int k=tree.Count-1;k>0;k--)
                {
                    var (from,to)=tree[k];
                    if(tree.Count==2 && Run(to)<piles[to].Count && Run(from)==piles[from].Count)
                        (from,to)=(to,from);
                    int n=Run(from);
                    Record(from,to,n);
                    piles[to].AddRange(piles[from].GetRange(piles[from].Count-n,n));
                    piles[from].RemoveRange(piles[from].Count-n,n);
                    focus=to;
                }
                continue;
            }
            int clear=Array.FindIndex(piles,0,Count,p=>p.Count>=Threshold && p.TakeLast(Threshold).All(c=>c==p[^1]));
            if(clear<0) break;
            int amount=Run(clear);
            Record(clear,-2,amount);
            piles[clear].RemoveRange(piles[clear].Count-amount,amount);
            Score+=amount;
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
        w.Write(Active); w.Write(Score); w.Write(batch); w.Write((byte)layout);
        foreach(var pile in piles) { w.Write(pile.Count); w.Write(pile.ToArray()); }
    }
    internal void Read(BinaryReader r,bool current,bool expanded,bool balanced)
    {
        Level=r.ReadInt32(); Gems=r.ReadInt32(); Attempts=ReadAttempts(r.ReadInt32()); stamp=r.ReadInt64(); Sound=r.ReadBoolean();
        if(Level is <1 or >LastLevel || Gems<0 || stamp<0) throw new InvalidDataException();
        bool active=r.ReadBoolean();
        int score=r.ReadInt32(), deals=r.ReadInt32();
        byte flag=current ? r.ReadByte() : (byte)(active ? 1 : 0);
        if(flag>(balanced ? 2 : 1)) throw new InvalidDataException();
        Start(balanced ? (Layout)flag : expanded ? Layout.Expanded : Layout.Original);
        Active=active; Score=score; batch=deals;
        // A completed level must stay completed without paying the prize twice.
        if(!balanced)
        {
            int former=flag==1 ? (Level<=4 ? 50+100*(Level-1) : 350+10*(Level-4))
                : expanded ? ExpandedTarget(Level) : OriginalTarget(Level);
            if(Score>=former) Score=Math.Max(Target,Score);
        }
        if(Score<0 || Score>Target+Count*Count*20 || batch<1) throw new InvalidDataException();
        for(int i=0;i<piles.Length;i++)
        {
            int n=r.ReadInt32();
            if(n<0 || n>20*Count || n>0 && i<Count && Cells[i].Unlock>Score) throw new InvalidDataException();
            byte[] data=r.ReadBytes(n);
            if(data.Length!=n || data.Any(c=>c is <1 or >15)) throw new InvalidDataException();
            piles[i]=new(data);
        }
        if(layout!=Layout.Current && !Changed && Score==0) Start();
        Recover();
    }
}
