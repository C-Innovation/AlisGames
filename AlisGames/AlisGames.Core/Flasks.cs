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
    // Old saves stored a Boolean here, encoded as a single byte (0 or 1).
    public byte ExtraCount { get; private set; }
    public bool Extra => ExtraCount>0;
    public bool Won { get; private set; }
    public bool Sound { get; set; } = true;
    private readonly int[] best=new int[LastLevel];
    private bool legacy;
    private Flasks? campaign;
    public bool IsReplay => campaign!=null;
    public int CampaignLevel => campaign?.Level??Level;
    public int Completed => campaign?.Completed??(Won?Level:Level-1);
    public int Best(int level) => best[level-1];
    private bool OldHidden => Level>=16 && Level%3!=0;
    public bool Hidden => legacy ? OldHidden : (Level>=10 && Level%3!=0) || Level>=55;
    // Rewards are tied to the original difficulty curve, even on the new layouts.
    private int RewardColors => (LegacyFlaskLayouts.All[Level-1].Length+1)/5;
    public int Count => tubes.Count;
    public int ColorCount => colors.Length/4;
    public int Reward => Level switch
    {
        1=>10, 2=>25, 3=>50, 4=>75, 5=>100,
        _=> 25*(RewardColors + Level/10 + (OldHidden ? 2 : 0))
    };
    public int Capacity(int i) => i>=Count-ExtraCount ? 1 : 4;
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
        colors=(legacy?LegacyFlaskLayouts.All:FlaskLayouts.All)[Level-1].Replace(" ","");
        tubes.Clear();
        visible=0;
        int count=ColorCount+(ColorCount==2 ? 1 : 2)+ExtraCount;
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

    internal void AddResources(int attempts,int gems)
    {
        Recover();
        Attempts=Math.Min(MaxAttempts,Attempts+attempts);
        Gems+=gems;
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
        campaign=null;
        Array.Clear(best);
        legacy=false;
        Level=1;
        Gems=250;
        Attempts=MaxAttempts;
        stamp=Now;
        ExtraCount=0;
        Won=false;
        purchased=0;
        ResetLayout();
    }

    public bool Restart()
    {
        Recover();
        if (Won || Attempts==0 || !Active) return false;
        purchased |= visible;
        ResetLayout();
        return true;
    }

    public bool Next()
    {
        if(!Won) return false;
        if(IsReplay) return ResumeCampaign();
        if(Level==LastLevel) return false;
        StartLevel(Level+1);
        return true;
    }

    public bool ReplayLevel(int level)
    {
        if(level<1 || level>Completed) return false;
        if(campaign==null)
        {
            campaign=new Flasks(profile,clock);
            campaign.CopyBoard(this);
        }
        StartLevel(level);
        return true;
    }

    public bool ResumeCampaign()
    {
        if(campaign==null) return false;
        CopyBoard(campaign);
        campaign=null;
        return true;
    }

    // Only the puzzle is suspended. Attempts, currency and audio remain shared.
    private void CopyBoard(Flasks source)
    {
        using var data=new MemoryStream();
        using var writer=new BinaryWriter(data);
        source.WriteBoard(writer);
        data.Position=0;
        using var reader=new BinaryReader(data);
        bool sound=Sound;
        ReadBoard(reader);
        Sound=sound;
    }

    private void StartLevel(int level)
    {
        Level=level;
        legacy=false;
        ExtraCount=0;
        Won=false;
        purchased=0;
        ResetLayout();
    }

    public bool BuyExtra()
    {
        if (ExtraCount==byte.MaxValue || Gems<ExtraCost || Won) return false;
        Gems-=ExtraCost;
        ExtraCount++;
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
            if(Best(Level)==0 || Moves<Best(Level)) best[Level-1]=Moves;
            if(!IsReplay)
            {
                Gems+=Reward;
                if (Hidden) profile.Advance(DailyGoal.Victory);
            }
        }
        return true;
    }

    public bool Undo()
    {
        if (!CanUndo || Gems<UndoCost || undo is not {} step) return false;
        Transfer(step.To,step.From,step.Amount);
        purchased |= visible;
        visible=step.Seen;
        undo=null;
        Moves--;
        Gems-=UndoCost;
        return true;
    }

    internal void Write(BinaryWriter w)
    {
        w.Write(Gems); w.Write(Attempts); w.Write(stamp);
        foreach(int score in best) w.Write(score);
        WriteBoard(w);
        w.Write(IsReplay);
        campaign?.WriteBoard(w);
    }

    private void WriteBoard(BinaryWriter w)
    {
        w.Write(Level); w.Write(legacy);
        w.Write(ExtraCount); w.Write(Won); w.Write(Sound); w.Write(started);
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

    internal void Read(BinaryReader r,int version)
    {
        if(version==6) Level=r.ReadInt32();
        Gems=r.ReadInt32(); Attempts=r.ReadInt32(); stamp=r.ReadInt64();
        if(Gems<0 || Attempts is <0 or >MaxAttempts || stamp<0) throw new InvalidDataException();
        if(version==6)
        {
            ReadBoard(r,true);
            if(Won) best[Level-1]=Moves;
            else if(!Active && !Extra && purchased==0) StartLevel(Level);
        }
        else
        {
            for(int i=0;i<LastLevel;i++)
            {
                best[i]=r.ReadInt32();
                if(best[i]<0) throw new InvalidDataException();
            }
            ReadBoard(r);
            if(r.ReadBoolean())
            {
                campaign=new Flasks(profile,clock);
                campaign.ReadBoard(r);
                if(Level>Completed) throw new InvalidDataException();
            }
        }
        Recover();
    }

    private void ReadBoard(BinaryReader r,bool old=false)
    {
        if(!old) Level=r.ReadInt32();
        if(Level is <1 or >LastLevel) throw new InvalidDataException();
        legacy=old || r.ReadBoolean();
        undo=null;
        ExtraCount=r.ReadByte(); Won=r.ReadBoolean(); Sound=r.ReadBoolean();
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
    }
}
