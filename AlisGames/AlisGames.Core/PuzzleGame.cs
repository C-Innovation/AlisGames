using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;

namespace AlisGames.Core;

public sealed class PuzzleGame : AttemptGame
{
    public override int AttemptLimit=>5;
    public override int Interval=>7200;
    public override int Price=>2000;
    public const int UnlockCost=3000;
    public static readonly int[] Widths=[6,9,12,18,24,30];
    public static readonly int[] Prizes=[200,500,800,1000,1500,2000];
    public static int CountAt(int difficulty)=>Widths[difficulty]*Widths[difficulty]*2/3;
    public sealed class Part
    {
        // All joined parts share a displacement from their solved coordinates.
        public double X,Y;
        public int Group,Box;
    }
    public Part[] Parts {get;private set;}=[];
    public int ImageId {get;private set;}
    public int Difficulty {get;private set;}
    public int Columns=>Widths[Difficulty];
    public int Rows=>Columns*2/3;
    public bool Active=>Parts.Length>0;
    public int Joined=>Parts.Length-Parts.Select(p=>p.Group).Distinct().Count();
    readonly bool[] open=new bool[175];
    readonly Dictionary<int,byte> stars=new();
    public PuzzleGame(GameProfile profile,TimeProvider clock):base(profile,clock)
    {
        Attempts=AttemptLimit;
        for(int i=0;i<175;i++) open[i]=i%25<3;
    }
    public bool Available(int id)=>id>=175 || id>=0 && open[id];
    public int Stars(int id)=>stars.GetValueOrDefault(id);
    public bool Unlock(int id)
    {
        if(id<0 || Available(id) || Gems<UnlockCost) return false;
        Gems-=UnlockCost;
        return open[id]=true;
    }
    public bool Begin(int id,int difficulty)
    {
        Recover();
        if(Active || !Available(id) || (uint)difficulty>=6 || Attempts==0) return false;
        if(Attempts==AttemptLimit) stamp=Now;
        Attempts--;
        ImageId=id;
        Difficulty=difficulty;
        Parts=new Part[CountAt(difficulty)];
        // Random centres with enough exposed area to grab each piece.
        for(int i=0;i<Parts.Length;i++)
        {
            double x,y;
            int tries=0;
            bool crowded;
            do
            {
                x=(Random.Shared.NextDouble()-.5)*(Columns*1.6-1);
                y=(Random.Shared.NextDouble()-.5)*(Rows*1.6-1);
                crowded=false;
                for(int j=0;j<i;j++)
                    if(Math.Abs(x-Parts[j].X-j%Columns)<.92 && Math.Abs(y-Parts[j].Y-j/Columns)<.92)
                    {
                        crowded=true;
                        break;
                    }
            } while(crowded && ++tries<250);
            Parts[i]=new Part { Group=i,X=x-i%Columns,Y=y-i/Columns };
        }
        return true;
    }
    public void End()=>Parts=[];
    public void Store(int index,int box)
    {
        if(box is <0 or >3) throw new ArgumentOutOfRangeException(nameof(box));
        int group=Parts[index].Group;
        if(Parts[index].Box==box) return;
        var occupied=Enumerable.Range(0,Parts.Length).Where(i=>Parts[i].Box==box).ToArray();
        var members=Enumerable.Range(0,Parts.Length).Where(i=>Parts[i].Group==group).ToArray();
        double x=0,y=0;
        // Find a free spot near the centre without splitting an assembled group.
        for(int k=0;;k++)
        {
            double radius=1.4*Math.Sqrt(k);
            x=radius*Math.Cos(k*2.4)-index%Columns;
            y=radius*Math.Sin(k*2.4)-index/Columns;
            if(!members.Any(i=>occupied.Any(j=>
                Math.Abs(x+i%Columns-Parts[j].X-j%Columns)<1.15 &&
                Math.Abs(y+i/Columns-Parts[j].Y-j/Columns)<1.15))) break;
        }
        foreach(int i in members) { Parts[i].Box=box; Parts[i].X=x; Parts[i].Y=y; }
    }
    public void EmptyBox(int box)
    {
        if(box is <1 or >3) throw new ArgumentOutOfRangeException(nameof(box));
        var ids=Enumerable.Range(0,Parts.Length);
        var contents=ids.Where(i=>Parts[i].Box==box).ToArray();
        if(contents.Length==0) return;
        // Move the entire layout beside the board, retaining relative positions.
        double left=contents.Min(i=>Parts[i].X+i%Columns);
        double offset=ids.Where(i=>Parts[i].Box==0).Select(i=>Parts[i].X+i%Columns)
            .DefaultIfEmpty(left-1.5).Max()+1.5-left;
        foreach(int i in contents) { Parts[i].Box=0; Parts[i].X+=offset; }
    }
    public bool Drop(int index,double x,double y,int box=0)
    {
        if((uint)box>3 || !double.IsFinite(x) || !double.IsFinite(y)) return false;
        int group=Parts[index].Group;
        void Place(int id)
        {
            foreach(var p in Parts)
                if(p.Group==id) { p.Group=group; p.X=x; p.Y=y; p.Box=box; }
        }
        Place(group);
        bool joined=false;
        int neighbour;
        do
        {
            neighbour=-1;
            double distance=joined ? .000001 : .31*.31;
            void Test(int i)
            {
                var p=Parts[i];
                if(p.Group==group || p.Box!=box) return;
                double d=(p.X-x)*(p.X-x)+(p.Y-y)*(p.Y-y);
                if(d<distance) { distance=d; neighbour=i; }
            }
            for(int i=0;i<Parts.Length;i++)
            {
                if(Parts[i].Group!=group) continue;
                if(i%Columns>0) Test(i-1);
                if(i%Columns<Columns-1) Test(i+1);
                if(i>=Columns) Test(i-Columns);
                if(i+Columns<Parts.Length) Test(i+Columns);
            }
            if(neighbour<0) break;
            var other=Parts[neighbour];
            x=other.X; y=other.Y;
            Place(group);
            Place(other.Group);
            joined=true;
            profile.Advance(DailyGoal.PuzzleJoin);
        } while(true);
        if(joined && Parts.All(p=>p.Group==group))
        {
            profile.Advance(DailyGoal.PuzzleWin);
            Gems+=Prizes[Difficulty];
            stars[ImageId]=(byte)(Stars(ImageId)|(1<<Difficulty));
            if(ImageId<175) UnlockNext(ImageId/25);
            End();
        }
        return joined;
    }
    void UnlockNext(int group)
    {
        var ids=Enumerable.Range(group*25,25);
        if(ids.Where(Available).All(i=>(Stars(i)&0b111110)!=0))
        {
            int next=ids.FirstOrDefault(i=>!open[i],-1);
            if(next>=0) open[next]=true;
        }
    }
    internal void Write(BinaryWriter w)
    {
        Recover();
        w.Write(Gems); w.Write(Attempts); w.Write(stamp); w.Write(Sound);
        foreach(bool b in open) w.Write(b);
        w.Write(stars.Count);
        foreach(var pair in stars) { w.Write(pair.Key); w.Write(pair.Value); }
        w.Write(Active);
        if(!Active) return;
        w.Write(ImageId); w.Write(Difficulty);
        foreach(var p in Parts) { w.Write(p.Group); w.Write(p.Box); w.Write(p.X); w.Write(p.Y); }
    }
    internal void Read(BinaryReader r)
    {
        Gems=r.ReadInt32(); Attempts=r.ReadInt32(); stamp=r.ReadInt64(); Sound=r.ReadBoolean();
        if(Gems<0 || Attempts is <0 or >5 || stamp<0) throw new InvalidDataException();
        for(int i=0;i<open.Length;i++) open[i]=r.ReadBoolean();
        int n=r.ReadInt32();
        if(n is <0 or >100000) throw new InvalidDataException();
        for(int i=0;i<n;i++) stars[r.ReadInt32()]=r.ReadByte();
        for(int group=0;group<7;group++) UnlockNext(group);
        Recover();
        if(!r.ReadBoolean()) return;
        ImageId=r.ReadInt32(); Difficulty=r.ReadInt32();
        if(!Available(ImageId) || (uint)Difficulty>=6) throw new InvalidDataException();
        Parts=new Part[CountAt(Difficulty)];
        for(int i=0;i<Parts.Length;i++)
        {
            var p=new Part { Group=r.ReadInt32(), Box=r.ReadInt32(), X=r.ReadDouble(), Y=r.ReadDouble() };
            if((uint)p.Group>=Parts.Length || (uint)p.Box>3 || !double.IsFinite(p.X+p.Y)) throw new InvalidDataException();
            Parts[i]=p;
        }
    }
}
