using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace AlisGames.Core;

public sealed class Triples : AttemptGame
{
    public const int StorePrice=100, UndoPrice=20, ShufflePrice=75;
    public const int Pile=0, Removed=-1, Reserve=10;
    public record struct Slot(int X,int Y);
    private Slot[] slots=[];
    private byte[] original=[], faces=[];
    // Each card keeps its ID even as it changes location. Tray = 1..7, reserve = 10 + 3*depth + column.
    private int[] places=[];
    private int last=-1, source;
    private readonly Random random;
    public int Count => slots.Length;
    public int Remaining => places.Count(p=>p!=Removed);
    public bool Won => Remaining==0;
    public bool Active { get; private set; }
    public int[] Row => Enumerable.Range(0,Count).Where(i=>places[i] is >=1 and <=7).OrderBy(i=>places[i]).ToArray();
    public bool Full => Row.Length==7;
    public bool CanUndo => last>=0;
    public bool CanShuffle => Enumerable.Range(0,Count).Where(i=>places[i]==Pile).Select(i=>faces[i]).Distinct().Take(2).Count()==2;
    public Slot Position(int i)=>slots[i];
    public int Place(int i)=>places[i];
    public int Face(int i)=>faces[i];
    public int[] Match { get; private set; }=[];
    public Triples(GameProfile profile,TimeProvider clock,Random? rng=null) : base(profile,clock)
    {
        random=rng??Random.Shared;
        Deal();
    }

    private static int OldSize(int level)=>3*(6+(level-1)/2);
    public static int SizeAt(int level)=>3*(6+level-1-Math.Max(0,level-24)/3);
    private int Size => SizeAt(Level);
    public const int FaceCount=45;
    private int Kinds => Math.Min(FaceCount,4+(Level-1)/3);

    // Coordinates are in half-card units, centred on (6,6).
    private static bool InShape(int shape,int x,int y,int side)
    {
        int dx=Math.Abs(2*x-side+1), dy=Math.Abs(2*y-side+1);
        return shape switch
        {
            0=>true,
            1=>dx+dy<=side,                           // diamond
            2=>dx<side-1 || dy<side-1,               // clipped corners
            3=>dx<=side/3 || dy<=side/3,             // cross
            4=>Math.Abs(dx-dy)<=2,                   // diagonal wings
            5=>Math.Max(dx,dy)>=side/2,              // ring
            6=>dx<=dy+1,                             // hourglass
            7=>dy<=dx+1,                             // bow
            8=>Math.Min(dx,dy)<=1 || dx+dy<=side+1, // star
            _=>dy>=side-2 || dx>=side-2 || dx<=1    // double arch
        };
    }

    private void Deal()
    {
        var layout=new List<Slot>();
        int width=Level<7 ? 4 : Level<15 ? 5 : Level<24 ? 6 : 7;
        int shape=(Level-1+random.Next(3)*3)%10;
        for(int z=0;layout.Count<Size;z++)
        {
            int side=width-z%2;
            var layer=new List<Slot>();
            for(int y=0;y<side;y++)
            for(int x=0;x<side;x++)
            {
                if(!InShape(shape,x,y,side)) continue;
                layer.Add(new(7-side+2*x,7-side+2*y));
            }
            // Keep both mirror axes even when only part of the top layer fits.
            // An even grid uses groups of four. Carry its remainder to the odd grid.
            int take=Math.Min(Size-layout.Count,z==0 ? Size-3 : Size);
            if(side%2==1 && take%2==1 && take<layer.Count && !layer.Contains(new Slot(6,6)))
                layer.Add(new Slot(6,6));
            var orbits=layer.GroupBy(p=>(X:Math.Abs(p.X-6),Y:Math.Abs(p.Y-6))).ToArray();
            random.Shuffle(orbits);
            var chosen=new List<Slot>();
            foreach(var group in orbits.OrderBy(g=>g.Key.X+g.Key.Y))
            {
                if(group.Count()==1 && take%2==0 && take<layer.Count) continue;
                if(chosen.Count+group.Count()<=take) chosen.AddRange(group);
            }
            var selected=chosen.ToArray();
            random.Shuffle(selected);
            layout.AddRange(selected);
        }
        slots=layout.ToArray();
        // Reverse placement is always a legal path. Mix at most three complete triples
        // per block so this path needs at most six unmatched cards plus the next pick.
        var types=Enumerable.Range(0,FaceCount).Select(i=>(byte)i).ToArray();
        random.Shuffle(types);
        var groups=Enumerable.Range(0,Count/3).Select(i=>types[i%Kinds]).ToArray();
        // Cycling through the shuffled faces avoids a starting block of six identical cards.
        original=groups.SelectMany(f=>new[]{f,f,f}).ToArray();
        int block=Level<4 ? 6 : 9;
        for(int i=0;i<Count;i+=block) random.Shuffle(original.AsSpan(i,Math.Min(block,Count-i)));
        // Spread matches across layers, retaining a solution within the seven-slot limit.
        for(int n=0;n<(Level-1)*2;n++)
        {
            int a=random.Next(Count), b=random.Next(Count);
            (original[a],original[b])=(original[b],original[a]);
            if(!FitsTray()) (original[a],original[b])=(original[b],original[a]);
        }
        Restore();
    }

    private bool FitsTray()
    {
        Span<byte> counts=stackalloc byte[FaceCount];
        counts.Clear();
        int used=0;
        for(int i=original.Length-1;i>=0;i--)
        {
            ref byte count=ref counts[original[i]];
            used++;
            if(++count==3) { used-=3; count=0; }
            if(used==7) return false;
        }
        return true;
    }

    private void Restore()
    {
        faces=(byte[])original.Clone();
        places=new int[Count];
        last=-1;
        Match=[];
        Active=false;
    }

    public bool Exposed(int i) => ExposedAfter(i,-1);

    private bool ExposedAfter(int i,int picked)
    {
        if(i==picked) return false;
        if((uint)i>=Count) return false;
        if(places[i]>=Reserve)
        {
            int above=Array.IndexOf(places,places[i]+3);
            return above<0 || above==picked;
        }
        if(places[i]!=Pile) return false;
        for(int j=i+1;j<Count;j++)
            if(j!=picked && places[j]==Pile && Math.Abs(slots[i].X-slots[j].X)<2 && Math.Abs(slots[i].Y-slots[j].Y)<2) return false;
        return true;
    }

    public int[] FindTriple()
    {
        var row=Row;
        if(row.Length==7 || Won || !Active && Attempts==0) return [];
        // Prefer completing a pair already in the tray, then freeing reserve stacks.
        var available=Enumerable.Range(0,Count).Where(Exposed).OrderByDescending(i=>places[i]>=Reserve);
        return row.Concat(available).GroupBy(Face)
            .Where(group=>group.Count()>=3)
            .Select(group=>group.Take(3).ToArray())
            .Where(cards=>cards.Count(i=>!row.Contains(i))<=7-row.Length)
            .OrderByDescending(cards=>cards.Count(row.Contains))
            .ThenByDescending(cards=>cards.Count(i=>places[i]>=Reserve))
            .FirstOrDefault() ?? [];
    }

    public int[] FindHint()
    {
        var direct=FindTriple();
        var row=Row;
        if(direct.Length!=0 || row.Length>=6 || Won || !Active && Attempts==0) return direct;

        // A move can uncover a pile card or the next card of a reserve stack.
        // Count the picked card in the tray, including when it belongs to the new triple.
        var available=Enumerable.Range(0,Count).Where(Exposed).ToArray();
        var visible=new int[FaceCount];
        var held=new int[FaceCount];
        foreach(int i in row) { held[Face(i)]++; visible[Face(i)]++; }
        foreach(int i in available) visible[Face(i)]++;
        int best=-1, fewest=8;
        foreach(int pick in available.OrderByDescending(i=>Place(i)>=Reserve))
        {
            var totals=(int[])visible.Clone();
            for(int i=0;i<Count;i++)
            {
                if(!ExposedAfter(i,pick) || Exposed(i)) continue;
                int face=Face(i);
                if(++totals[face]!=3) continue;
                int needed=1+3-held[face]-(Face(pick)==face ? 1 : 0);
                if(needed<=7-row.Length && needed<fewest)
                {
                    best=pick;
                    fewest=needed;
                }
            }
        }
        return best<0 ? [] : [best];
    }

    public bool Pick(int id)
    {
        if(!Exposed(id) || Full) return false;
        if(!Active)
        {
            Recover();
            if(Attempts==0) return false;
            Attempts--;
            Active=true;
        }
        Match=[];
        source=places[id];
        last=id;
        var row=Row.ToList();
        int after=row.FindLastIndex(i=>faces[i]==faces[id]);
        row.Insert(after<0 ? row.Count : after+1,id);
        var same=row.Where(i=>faces[i]==faces[id]).ToArray();
        if(same.Length==3)
        {
            profile.Advance(DailyGoal.Triples);
            Match=same;
            last=-1;
            foreach(int i in same) { places[i]=Removed; row.Remove(i); }
        }
        for(int i=0;i<row.Count;i++) places[row[i]]=i+1;
        if(Won)
        {
            Gems+=Reward;
            profile.Advance(DailyGoal.TripleLevel);
        }
        return true;
    }

    public bool Undo()
    {
        if(!CanUndo || Gems<UndoPrice) return false;
        Gems-=UndoPrice;
        places[last]=source;
        last=-1;
        int n=0;
        foreach(int i in Row) places[i]=++n;
        Match=[];
        return true;
    }

    public bool Store()
    {
        var row=Row;
        if(row.Length<3 || Gems<StorePrice) return false;
        Gems-=StorePrice;
        for(int i=0;i<3;i++)
        {
            int p=Reserve+i;
            while(places.Contains(p)) p+=3;
            places[row[i]]=p;
        }
        foreach(int i in row.Skip(3)) places[i]-=3;
        last=-1;
        Match=[];
        return true;
    }

    public bool Shuffle()
    {
        if(Gems<ShufflePrice || !CanShuffle) return false;
        var ids=Enumerable.Range(0,Count).Where(i=>places[i]==Pile).ToArray();
        var values=ids.Select(i=>faces[i]).ToArray();
        random.Shuffle(values);
        if(ids.Select(i=>faces[i]).SequenceEqual(values))
        {
            int other=Array.FindIndex(values,v=>v!=values[0]);
            (values[0],values[other])=(values[other],values[0]);
        }
        for(int i=0;i<ids.Length;i++) faces[ids[i]]=values[i];
        Gems-=ShufflePrice;
        Match=[];
        return true;
    }

    public bool Changed => Active || !faces.SequenceEqual(original);
    public bool Restart()
    {
        Recover();
        if(Won || Attempts==0 || !Changed) return false;
        Restore();
        return true;
    }
    public void NewGame()
    {
        Level=1;
        Gems=250;
        Attempts=MaxAttempts;
        stamp=Now;
        Deal();
    }
    public bool Next()
    {
        if(!Won || Level>=LastLevel) return false;
        Level++;
        Deal();
        return true;
    }

    internal void Write(BinaryWriter w)
    {
        w.Write(Level); w.Write(Gems); w.Write(Attempts); w.Write(stamp); w.Write(Sound);
        w.Write(Active); w.Write(last); w.Write(source); w.Write(Count);
        for(int i=0;i<Count;i++)
        {
            w.Write((byte)slots[i].X); w.Write((byte)slots[i].Y);
            w.Write(original[i]); w.Write(faces[i]); w.Write((short)places[i]);
        }
    }

    internal void Read(BinaryReader r,int version)
    {
        Level=r.ReadInt32(); Gems=r.ReadInt32(); Attempts=r.ReadInt32(); stamp=r.ReadInt64(); Sound=r.ReadBoolean();
        Active=r.ReadBoolean(); last=r.ReadInt32(); source=r.ReadInt32();
        if(Level is <1 or >LastLevel || Gems<0 || Attempts is <0 or >MaxAttempts || stamp<0) throw new InvalidDataException();
        int size=version>=14 ? r.ReadInt32() : OldSize(Level);
        if(size!=Size && size!=OldSize(Level)) throw new InvalidDataException();
        slots=new Slot[size]; original=new byte[size]; faces=new byte[size]; places=new int[size];
        for(int i=0;i<Count;i++)
        {
            slots[i]=new(r.ReadByte(),r.ReadByte());
            original[i]=r.ReadByte(); faces[i]=r.ReadByte(); places[i]=r.ReadInt16();
            if(slots[i].X>12 || slots[i].Y>12 || original[i]>=FaceCount || places[i] is < -1 or 8 or 9 ||
                places[i]>Reserve+3*Count) throw new InvalidDataException();
        }
        var row=Row;
        if(!original.Order().SequenceEqual(faces.Order()) || original.GroupBy(f=>f).Any(g=>g.Count()%3!=0) ||
           !row.Select(i=>places[i]).SequenceEqual(Enumerable.Range(1,row.Length)) ||
           row.GroupBy(i=>faces[i]).Any(g=>g.Count()>2) ||
           places.Where(p=>p>=Reserve).Any(p=>places.Count(v=>v==p)!=1 || p>=Reserve+3 && !places.Contains(p-3)) ||
           last< -1 || last>=0 && (!row.Contains(last) || source!=Pile && (source<Reserve || source>Reserve+3*Count || places.Contains(source))) ||
           !Active && places.Any(p=>p!=Pile)) throw new InvalidDataException();
        Recover();
    }
}
