using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace AlisGames.Core;

public sealed class Flasks
{
    public const int LastLevel=100, MaxAttempts=20, ShowCost=50, UndoCost=10, ExtraCost=100, AttemptCost=100;
    private readonly GameProfile profile;
    private readonly TimeProvider clock;
    // Each layer has a stable ID. Paid reveals follow the original layer even after restart.
    private readonly List<List<byte>> tubes = new();
    private string colors="";
    private ulong visible, purchased;
    private long stamp;
    private (int From,int To,int Amount,ulong Seen)? undo;
    public int Level { get; private set; } = 1;
    public int Gems { get; private set; } = 250;
    public int Attempts { get; private set; } = MaxAttempts;
    public int Moves { get; private set; }
    public bool Extra { get; private set; }
    public bool Won { get; private set; }
    public bool Sound { get; set; } = true;
    public bool Hidden => Level>=16 && Level%3!=0;
    public int Count => tubes.Count;
    public int ColorCount => colors.Length/4;
    public int Reward => Level switch
    {
        1=>10, 2=>25, 3=>50, 4=>75, 5=>100,
        _=> 25*(ColorCount + Level/10 + (Hidden ? 2 : 0))
    };
    public int Capacity(int i) => Extra && i==Count-1 ? 1 : 4;
    public int Height(int i) => tubes[i].Count;
    public int Color(int i,int layer) => colors[tubes[i][layer]]-'A';
    private static ulong Bit(byte token) => 1UL<<token;
    public bool Known(int i,int layer) => !Hidden || ((visible|purchased)&Bit(tubes[i][layer]))!=0;
    public bool Finished(int i) => Height(i)==4 && tubes[i].All(x=>colors[x]==colors[tubes[i][0]]);
    public bool CanUndo => !Won && undo!=null;
    public bool Active => started;
    private bool started;
    private long Now => clock.GetUtcNow().ToUnixTimeSeconds();
    public int NextAttempt => Attempts==MaxAttempts ? 0 : (int)Math.Clamp(3600-(Now-stamp),0,3600);

    internal Flasks(GameProfile profile,TimeProvider clock)
    {
        this.profile=profile;
        this.clock=clock;
        stamp=Now;
        ResetLayout();
    }

    private void ResetLayout()
    {
        colors=FlaskLayouts.All[Level-1].Replace(" ","");
        tubes.Clear();
        visible=0;
        int count=ColorCount+(ColorCount==2 ? 1 : 2)+(Extra ? 1 : 0);
        for (int i=0;i<count;i++)
        {
            tubes.Add(new List<byte>(4));
            if (i>=ColorCount) continue;
            for (int j=0;j<4;j++) tubes[i].Add((byte)(i*4+j));
            visible |= Bit(tubes[i][3]);
        }
        started=false;
        Moves=0;
        undo=null;
    }

    public bool Recover()
    {
        long now=Now;
        if (Attempts==MaxAttempts || now<stamp) { stamp=now; return false; }
        int gain=(int)Math.Min(MaxAttempts-Attempts,(now-stamp)/3600);
        Attempts+=gain;
        stamp=Attempts==MaxAttempts ? now : stamp+3600*gain;
        return gain>0;
    }

    public bool BuyAttempt()
    {
        Recover();
        if (Attempts>=MaxAttempts || Gems<AttemptCost) return false;
        Gems-=AttemptCost;
        Attempts++;
        return true;
    }

    public bool Exchange()
    {
        if (!profile.Spend()) return false;
        Gems+=100;
        return true;
    }

    public void NewGame()
    {
        Level=1;
        Gems=250;
        Attempts=MaxAttempts;
        stamp=Now;
        Extra=Won=false;
        purchased=0;
        ResetLayout();
    }

    public bool Restart()
    {
        Recover();
        if (Won || Attempts==0 || !Active) return false;
        ResetLayout();
        return true;
    }

    public bool Next()
    {
        if (!Won || Level==LastLevel) return false;
        Level++;
        Extra=Won=false;
        purchased=0;
        ResetLayout();
        return true;
    }

    public bool BuyExtra()
    {
        if (Extra || Gems<ExtraCost || Won) return false;
        Gems-=ExtraCost;
        Extra=true;
        tubes.Add(new List<byte>(1));
        return true;
    }

    public int Unknown => Hidden ? tubes.Sum(t=>t.Count(x=>((purchased|visible)&Bit(x))==0)) : 0;
    public int Reveal()
    {
        if (Won || Gems<ShowCost || Unknown==0) return 0;
        int amount=Math.Min(Unknown,Random.Shared.Next(5,11));
        for (int n=0;n<amount;n++)
        {
            var choices=tubes.Select(t=>t.FindLastIndex(x=>((purchased|visible)&Bit(x))==0))
                .Select((layer,i)=>(layer,i)).Where(x=>x.layer>=0).ToArray();
            var (layer,i)=choices[Random.Shared.Next(choices.Length)];
            purchased|=Bit(tubes[i][layer]);
        }
        Gems-=ShowCost;
        return amount;
    }

    public int PourSize(int from,int to)
    {
        if (Won || from==to || Height(from)==0 || Finished(from) || Height(to)==Capacity(to)) return 0;
        int top=Height(from)-1, color=Color(from,top);
        if (Height(to)>0 && Color(to,Height(to)-1)!=color) return 0;
        int n=1;
        while (n<=top && Known(from,top-n) && Color(from,top-n)==color) n++;
        return Math.Min(n,Capacity(to)-Height(to));
    }

    public bool Stuck => !Won && !Enumerable.Range(0,Count).Any(i=>
        Enumerable.Range(0,Count).Any(j=>PourSize(i,j)>0 && (Height(j)>0 || Height(i)>PourSize(i,j))));

    private void Transfer(int from,int to,int amount)
    {
        var source=tubes[from];
        int index=source.Count-amount;
        tubes[to].AddRange(source.GetRange(index,amount));
        source.RemoveRange(index,amount);
    }

    public bool Pour(int from,int to)
    {
        int amount=PourSize(from,to);
        if (amount==0) return false;
        if (!started)
        {
            Recover();
            if (Attempts==0) return false;
            Attempts--;
            started=true;
        }
        ulong seen=visible;
        Transfer(from,to,amount);
        if (Height(from)>0) visible|=Bit(tubes[from][^1]);
        undo=Height(to)==Capacity(to) ? null : (from,to,amount,seen);
        Moves++;
        if (Enumerable.Range(0,Count).All(i=>Height(i)==0 || Finished(i)))
        {
            Won=true;
            Gems+=Reward;
            if (Hidden) profile.Advance(DailyGoal.Victory);
        }
        return true;
    }

    public bool Undo()
    {
        if (!CanUndo || Gems<UndoCost || undo is not {} step) return false;
        Transfer(step.To,step.From,step.Amount);
        visible=step.Seen;
        undo=null;
        Moves--;
        Gems-=UndoCost;
        return true;
    }

    internal void Write(BinaryWriter w)
    {
        w.Write(Level); w.Write(Gems); w.Write(Attempts); w.Write(stamp);
        w.Write(Extra); w.Write(Won); w.Write(Sound); w.Write(started);
        w.Write(Moves); w.Write(visible); w.Write(purchased);
        foreach (var tube in tubes)
        {
            w.Write((byte)tube.Count);
            foreach(byte layer in tube) w.Write(layer);
        }
        w.Write(undo.HasValue);
        if (undo is {} step)
        {
            w.Write(step.From); w.Write(step.To); w.Write(step.Amount); w.Write(step.Seen);
        }
    }

    internal void Read(BinaryReader r)
    {
        Level=r.ReadInt32(); Gems=r.ReadInt32(); Attempts=r.ReadInt32(); stamp=r.ReadInt64();
        if (Level is <1 or >LastLevel || Gems<0 || Attempts is <0 or >MaxAttempts || stamp<0)
            throw new InvalidDataException();
        Extra=r.ReadBoolean(); Won=r.ReadBoolean(); Sound=r.ReadBoolean();
        ResetLayout();
        started=r.ReadBoolean();
        Moves=r.ReadInt32(); visible=r.ReadUInt64(); purchased=r.ReadUInt64();
        ulong found=0;
        for(int i=0;i<Count;i++)
        {
            tubes[i].Clear();
            int size=r.ReadByte();
            if (size>Capacity(i)) throw new InvalidDataException();
            for(int j=0;j<size;j++)
            {
                byte id=r.ReadByte();
                if (id>=colors.Length || (found&Bit(id))!=0) throw new InvalidDataException();
                found|=Bit(id);
                tubes[i].Add(id);
            }
            if (size>0 && !Known(i,size-1)) throw new InvalidDataException();
        }
        if (found!=(1UL<<colors.Length)-1 || Moves<0 ||
            Won!=Enumerable.Range(0,Count).All(i=>Height(i)==0 || Finished(i))) throw new InvalidDataException();
        if (r.ReadBoolean())
        {
            int a=r.ReadInt32(),b=r.ReadInt32(),n=r.ReadInt32();
            if ((uint)a>=Count || (uint)b>=Count || a==b || n<1 || n>Height(b) ||
                Height(a)+n>Capacity(a) || Height(b)==Capacity(b)) throw new InvalidDataException();
            undo=(a,b,n,r.ReadUInt64());
        }
        Recover();
    }
}
