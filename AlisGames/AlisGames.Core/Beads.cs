using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace AlisGames.Core;

public sealed class Beads : AttemptGame
{
    public const int Kinds=40;
    public static int ThreadsAt(int level)=>level<=20 ? 1 : level<=55 ? 2 : level<=100 ? 3 : 4;
    public static int LengthAt(int level)=>level switch
    {
        <=20=>4+(level-1)/2,
        <=55=>7+(level-21)*8/34,
        <=100=>10+(level-56)*10/44,
        _=>15+(level-101)*5/99
    };
    public static int SizeAt(int level)=>ThreadsAt(level)*LengthAt(level);
    public int Threads {get;private set;}
    public int Length=>Count/Threads;
    public int Count=>sample.Length;
    public bool Active {get;private set;}
    public bool Won {get;private set;}
    public bool Changed=>Active || Won;
    private readonly List<byte> strand=new();
    public IReadOnlyList<byte> Strand=>strand;
    private byte[] sample=[], boxes=[];
    public IReadOnlyList<byte> Sample=>sample;
    public IReadOnlyList<byte> Boxes=>boxes;
    public int Stock(int box)
    {
        byte id=boxes[box];
        return Math.Max(2,sample.Count(x=>x==id)+1)-strand.Count(x=>x==id);
    }

    public Beads(GameProfile profile,TimeProvider clock):base(profile,clock)=>Arrange();

    private void Arrange()
    {
        strand.Clear();
        Active=Won=false;
        var rng=new Random(731*Level+157);
        var ids=Enumerable.Range(0,Kinds).Select(x=>(byte)x).ToArray();
        rng.Shuffle(ids);
        // Start with distinct colours, then introduce similar shades in different cuts.
        if(Level<=12) ids=ids.DistinctBy(x=>x%8).Concat(ids).Distinct().ToArray();
        boxes=ids.Take(Level<=100 ? 6+(Level-1)/8 : 19+(Level-101)/19).ToArray();
        Threads=ThreadsAt(Level);
        sample=new byte[SizeAt(Level)];
        int variety=Math.Min(boxes.Length-2,3+(Level-1)/7);
        for(int i=0;i<Count;i++)
            sample[i]=i<variety ? boxes[i] : boxes[rng.Next(variety)];
        rng.Shuffle(sample);
        rng.Shuffle(boxes);
    }

    public bool Pick(int box)
    {
        if(Won || strand.Count==Count || (uint)box>=boxes.Length || Stock(box)==0) return false;
        if(!Active)
        {
            Recover();
            if(Attempts==0) return false;
            Attempts--;
            Active=true;
        }
        strand.Add(boxes[box]);
        return true;
    }

    public bool Undo()
    {
        if(!Active || strand.Count==0) return false;
        strand.RemoveAt(strand.Count-1);
        return true;
    }
    public bool Submit()
    {
        if(!Active || strand.Count!=Count) return false;
        Active=false;
        Won=strand.SequenceEqual(sample);
        if(Won)
        {
            Gems+=Reward;
            profile.Advance(DailyGoal.Beads,Count);
            profile.Advance(DailyGoal.BeadLevel);
        }
        else strand.Clear();
        return Won;
    }
    public void Restart()
    {
        if(!Won) { Active=false; strand.Clear(); }
    }
    public bool Next()
    {
        if(!Won || Level>=LastLevel) return false;
        Level++;
        Arrange();
        return true;
    }
    public void NewGame()
    {
        Level=1;
        Gems=250;
        Attempts=MaxAttempts;
        stamp=Now;
        Arrange();
    }
    internal void Write(BinaryWriter w)
    {
        w.Write(Level); w.Write(Gems); w.Write(Attempts); w.Write(stamp);
        w.Write(Sound); w.Write(Active); w.Write(Won);
        // Keep the exact pattern and box order even if the generator changes.
        w.Write((byte)Threads);
        w.Write((byte)Length);
        w.Write((byte)boxes.Length);
        w.Write(boxes);
        w.Write(sample);
        w.Write((byte)strand.Count);
        foreach(byte id in strand) w.Write(id);
    }
    internal void Read(BinaryReader r,bool multiple)
    {
        Level=r.ReadInt32(); Gems=r.ReadInt32(); Attempts=r.ReadInt32(); stamp=r.ReadInt64();
        if(Level is <1 or >LastLevel || Gems<0 || Attempts is <0 or >MaxAttempts || stamp<0) throw new InvalidDataException();
        strand.Clear();
        Sound=r.ReadBoolean(); Active=r.ReadBoolean(); Won=r.ReadBoolean();
        Threads=multiple ? r.ReadByte() : 1;
        int length=multiple ? r.ReadByte() : 4+(Level-1)*10/99;
        if(Threads is <1 or >4 || length is <4 or >20) throw new InvalidDataException();
        int kinds=r.ReadByte();
        if(kinds is <6 or >24) throw new InvalidDataException();
        boxes=r.ReadBytes(kinds);
        sample=r.ReadBytes(length*Threads);
        if(boxes.Length!=kinds || boxes.Distinct().Count()!=kinds || boxes.Any(x=>x>=Kinds) ||
            sample.Length!=length*Threads || sample.Any(x=>!boxes.Contains(x))) throw new InvalidDataException();
        int n=r.ReadByte();
        if(n>Count || Won && Active || !Won && !Active && n!=0) throw new InvalidDataException();
        for(int i=0;i<n;i++)
        {
            byte id=r.ReadByte();
            int box=Array.IndexOf(boxes,id);
            if(box<0 || Stock(box)==0) throw new InvalidDataException();
            strand.Add(id);
        }
        if(Won && !strand.SequenceEqual(sample)) throw new InvalidDataException();
        if(!multiple && !Changed) Arrange();
        Recover();
    }
}
