using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;

namespace AlisGames.Core;

public sealed partial class Workshop
{
    private byte[] salt = [], digest = [];
    public bool HasPassword => digest.Length != 0;
    private static byte[] Derive(string password, byte[] salt) =>
        Rfc2898DeriveBytes.Pbkdf2(password, salt, 600000, HashAlgorithmName.SHA256, 32);

    public bool SetPassword(string password)
    {
        if (HasPassword || password.Trim().Length < 6) return false;
        salt = RandomNumberGenerator.GetBytes(16);
        digest = Derive(password, salt);
        return true;
    }

    public const int MaxEnergyGift=300, MaxGemGift=1000;
    private bool CheckPassword(string password) =>
        HasPassword && CryptographicOperations.FixedTimeEquals(digest,Derive(password,salt));

    public bool Refill(string password,int energy,int gems)
    {
        if (energy is <1 or >MaxEnergyGift || gems is <1 or >MaxGemGift || !CheckPassword(password)) return false;
        RewardEnergy(energy);
        Gems+=gems;
        return true;
    }

    public bool RefillCrystals(string password,int energy,int gems)
    {
        if (energy is <1 or >MaxEnergyGift || gems is <1 or >MaxGemGift || !CheckPassword(password)) return false;
        Crystals.AddResources(energy,gems);
        return true;
    }

    public bool RefillTriples(string password,int attempts,int gems)
    {
        if(attempts is <0 or >AttemptGame.MaxAttempts || gems is <1 or >MaxGemGift || !CheckPassword(password)) return false;
        Triples.AddResources(attempts,gems);
        return true;
    }

    public bool RefillPuzzle(string password,int attempts,int gems)
    {
        if(attempts<0 || attempts>Puzzle.AttemptLimit || gems is <1 or >MaxGemGift || !CheckPassword(password)) return false;
        Puzzle.AddResources(attempts,gems);
        return true;
    }

    public bool RefillHoney(string password,int attempts,int gems)
    {
        if(attempts is <0 or >AttemptGame.MaxAttempts || gems is <1 or >MaxGemGift || !CheckPassword(password)) return false;
        Honey.AddResources(attempts,gems);
        return true;
    }

    public bool RefillBeads(string password,int attempts,int gems)
    {
        if(attempts is <0 or >AttemptGame.MaxAttempts || gems is <1 or >MaxGemGift || !CheckPassword(password)) return false;
        Beads.AddResources(attempts,gems);
        return true;
    }

    public bool RefillFlasks(string password,int attempts,int gems)
    {
        if (attempts is <0 or >Flasks.MaxAttempts || gems is <1 or >MaxGemGift || !CheckPassword(password)) return false;
        Flasks.AddResources(attempts,gems);
        return true;
    }

    public void Save(string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        using (var w = new BinaryWriter(File.Create(path + ".tmp")))
        {
            int format=beads==null ? (triples==null ? 15 : 16) : (triples==null ? 19 : 20);
            bool resources=ResourceBoxes>0 || third[BoxOrder]!=0 || cells.Any(x=>(x&127)>=ResourceBox) || storage.Any(x=>x>=ResourceBox);
            bool extended=resources || HasBoxOrder || Boxes>0 || cells.Any(x=>(x&127)>=Box) || storage.Any(x=>x>=Box) || Flasks.HasMoreScores;
            w.Write((resources ? 4000 : 0)+(HasPuzzle ? 2000 : 0)+format+(extended ? 6 : 0)+(HasHoney ? 400 : 0));
            w.Write(cells);
            w.Write(storage);
            w.Write(orders,0,6);
            w.Write(Level);
            w.Write(Xp);
            w.Write(Gems);
            w.Write(Energy);
            w.Write(Slots);
            w.Write(stamp);
            w.Write(Sound);
            w.Write(used);
            w.Write(ranks);
            foreach (long at in readyAt) w.Write(at);
            w.Write(third,0,3);
            w.Write(energyMask,0,3);
            Profile.Write(w,triples!=null,beads!=null,HasHoney);
            Flasks.Write(w);
            Crystals.Write(w);
            // Append the new fields after the v7 board so older layouts remain readable.
            w.Write(orders,6,2);
            w.Write(third[3]);
            w.Write(energyMask[3]);
            w.Write(Jokers);
            for (int i=0; i<Count; i++)
                if (IsClone(i)) w.Write(expires[i]);
            triples?.Write(w);
            beads?.Write(w);
            if(extended)
            {
                Flasks.WriteScores(w);
                w.Write(Boxes);
                w.Write(charges);
                w.Write(orders,8,2);
                w.Write(energyMask[BoxOrder]);
            }
            if(resources) { w.Write(ResourceBoxes); w.Write(third[BoxOrder]); }
            honey?.Write(w);
            puzzle?.Write(w);
            if(HasPuzzle) Profile.WritePuzzleGoals(w);
            w.Write(salt);
            w.Write(digest);
        }
        File.Move(path + ".tmp", path, true);
    }

    public static Workshop Load(string path, TimeProvider? time = null)
    {
        var g = new Workshop(time: time);
        if (!File.Exists(path)) return g;
        g.Profile.WorkshopStarted = true;
        using var stream = File.OpenRead(path);
        using var r = new BinaryReader(stream);
        bool resources=false, extended=false, manual=false, hasBeads=false;
        int version = 1;
        if (stream.Length == Count)
        {
            stream.ReadExactly(g.cells);
            if (g.cells.Any(x => x > 33)) throw new InvalidDataException();
            int pos = Array.IndexOf(g.cells, (byte)0);
            if (pos < 0)
            {
                pos = Array.FindIndex(g.cells, x => !Source(x));
                if (pos < 0) throw new InvalidDataException();
                g.storage[0] = g.cells[pos];
            }
            g.cells[pos] = 34;
        }
        else
        {
            if (stream.Length < 4) throw new InvalidDataException();
            version = r.ReadInt32();
            resources=version>=4000;
            if(resources) version-=4000;
            bool hasPuzzle=version>=1000;
            bool puzzleGoals=version>=2000;
            if(hasPuzzle) version-=puzzleGoals ? 2000 : 1000;
            bool balanced=version is 415 or 416 or 419 or 420 or 421 or 422 or 425 or 426;
            if(balanced) version-=100;
            bool expanded=version is 315 or 316 or 319 or 320 or 321 or 322 or 325 or 326;
            if(expanded) version-=100;
            bool honeyGoals=version is 215 or 216 or 219 or 220 or 221 or 222 or 225 or 226;
            if(honeyGoals) version-=100;
            bool hasHoney=version is 115 or 116 or 119 or 120 or 121 or 122 or 125 or 126;
            if(hasHoney) version-=100;
            // 15/16 use the 12/14 payload with actual ranks in the legacy rank slots.
            extended=version is 21 or 22 or 25 or 26;
            if(extended) version-=6;
            bool multiple=version is 19 or 20;
            if(multiple) version-=2;
            hasBeads=version is 17 or 18;
            if(hasBeads) version-=2;
            manual=version is 15 or 16;
            if(manual) version=version==15 ? 12 : 14;
            if (!(hasPuzzle && manual && stream.Length is >=650 and <=1000000 ||
                  version == 2 && stream.Length is 111 or 159 ||
                  version == 3 && stream.Length is 152 or 200 ||
                  version == 4 && stream.Length is 158 or 206 ||
                  version == 5 && (stream.Length - GameProfile.Size) is 158 or 206 ||
                  version == 6 && stream.Length is >= 250 and <= 768 ||
                  version is 7 or 8 or 9 or 10 or 11 or 12 && stream.Length is >= 650 and <= 3072 ||
                  version is 13 or 14 && stream.Length is >= 650 and <= 6000)) throw new InvalidDataException();
            stream.ReadExactly(g.cells);
            stream.ReadExactly(g.storage);
            stream.ReadExactly(g.orders.AsSpan(0,6));
            g.Level = r.ReadInt32();
            g.Xp = r.ReadInt32();
            g.Gems = r.ReadInt32();
            g.Energy = r.ReadInt32();
            g.Slots = r.ReadInt32();
            g.stamp = r.ReadInt64();
            if (version >= 3)
            {
                g.Sound = r.ReadBoolean();
                stream.ReadExactly(g.used);
                stream.ReadExactly(g.ranks);
                for (int f = 0; f < 4; f++)
                {
                    g.readyAt[f] = r.ReadInt64();
                    if (g.ranks[f] > (manual ? 6 : 4)) throw new InvalidDataException();
                }
            }
            else
            {
                // Keep upgrades already awarded by the earlier, faster first four levels.
                for (int f = 0; f < 4; f++)
                    if (g.Level >= 2 + f) g.ranks[f] = 2;
            }
            if (version >= 4)
            {
                stream.ReadExactly(g.third.AsSpan(0,3));
                stream.ReadExactly(g.energyMask.AsSpan(0,3));
                if (g.third.Any(x => x > 64 || (x != 0 && Tier(x)<2)) ||
                    g.energyMask.Any(x => x>7)) throw new InvalidDataException();
            }
            else
            {
                Array.Clear(g.third);
                for (int i=0; i<6; i++)
                    if (Tier(g.orders[i]) == 1 && g.orders[i] <= 64) g.orders[i]++;
                // Stable rewards until the first move saves the migrated version.
                for (int i=0; i<3; i++) g.energyMask[i]=(byte)((g.orders[2*i]+g.orders[2*i+1])%4);
            }
            if (version >= 5) g.Profile.Read(r,version,multiple,honeyGoals);
            if (version >= 6) g.Flasks.Read(r,version);
            if (version>=10) g.Crystals.Read(r,version);
            if (version < 6 && !g.Profile.WorkshopStarted && g.Gems==0) g.Gems=250;
            if (version >= 8)
            {
                stream.ReadExactly(g.orders.AsSpan(6,2));
                g.third[3]=r.ReadByte();
                g.energyMask[3]=r.ReadByte();
                g.Jokers=r.ReadInt32();
                if (g.Jokers<0 || g.energyMask[3]>7 ||
                    g.third[3]>64 || (g.third[3]!=0 && Tier(g.third[3])<2)) throw new InvalidDataException();
                for (int i=0; i<Count; i++)
                    if (g.IsClone(i)) g.expires[i]=r.ReadInt64();
            }
            if(version>=13) g.Triples.Read(r,version);
            if(hasBeads) g.Beads.Read(r,multiple);
            if(extended)
            {
                g.Flasks.ReadScores(r);
                g.Boxes=r.ReadInt32();
                stream.ReadExactly(g.charges);
                stream.ReadExactly(g.orders.AsSpan(8,2));
                g.energyMask[BoxOrder]=r.ReadByte();
                if(g.Boxes<0 || g.energyMask[BoxOrder]>3 ||
                    g.HasBoxOrder && (g.orders[8] is <69 or >81 || Tier(g.orders[8])<3 ||
                    g.orders[9]!=0 && (g.orders[9] is >81 or Joker || Tier(g.orders[9])<2)))
                    throw new InvalidDataException();
            }
            if(resources)
            {
                g.ResourceBoxes=r.ReadInt32();
                byte extra=g.third[BoxOrder]=r.ReadByte();
                if(!extended || g.ResourceBoxes<0 || extra!=0 &&
                    (!g.HasBoxOrder || extra>81 || extra==Joker || Tier(extra)<(extra>=Box ? 3 : 2)))
                    throw new InvalidDataException();
            }
            if(hasHoney) g.Honey.Read(r,honeyGoals,expanded,balanced);
            if(hasPuzzle) g.Puzzle.Read(r);
            if(puzzleGoals) g.Profile.ReadPuzzleGoals(r);
            if (stream.Length-stream.Position is not (0 or 48)) throw new InvalidDataException();
            if (stream.Position < stream.Length)
            {
                g.salt = r.ReadBytes(16);
                g.digest = r.ReadBytes(32);
            }
            if (g.Level is < 1 or > 100 || g.Slots is < 2 or > 10 || g.Energy < 0 ||
                g.Xp < 0 || g.Gems < 0 || g.stamp < 0 ||
                g.storage.Any(x => Source(x) || x==Joker || x > (resources ? 92 : extended ? 81 : 64)) ||
                g.orders.Take(version<8 ? 6 : 2*g.OrderCount).Any(x => x is 0 or > 64 || Tier(x)<2))
                throw new InvalidDataException();
        }
        if (version<8)
        {
            // Preserve all previously unlocked generators, including their old ranks.
            for (int f=0; f<4; f++)
            {
                int oldRank = 1 + Enumerable.Range(0,3).Count(n => g.Level >= 2+2*f+8*n);
                g.ranks[f]=(byte)Math.Max(oldRank,g.ranks[f]);
            }
            if (g.OrderCount==4) g.Roll(3);
        }
        for (int i=0; i<Count; i++)
            if (g[i]>(resources ? 92 : extended ? 81 : 65) || g[i]==Joker && (version<9 || g.IsClone(i)) ||
                (g[i] is Box or ResourceBox ? g.charges[i] is 0 or >20 : g.charges[i]!=0) || (g.IsClone(i) && (version<8 || Tier(g[i])<2)))
                throw new InvalidDataException();
        if(!manual)
        {
            int[] formerFifth=[25,30,20,15], formerSixth=[60,70,50,40];
            for(int f=0;f<4;f++)
            {
                int awarded=g.Level>=formerSixth[f] ? 6 : g.Level>=formerFifth[f] ? 5 : Math.Min(4,RankAt(f,g.Level));
                g.ranks[f]=(byte)Math.Max(g.ranks[f],awarded);
            }
        }
        // Old treasury held 60 charges at levels 5–14. Keep at least one available.
        if(!manual && g.Level is >=5 and <15 && g.used[3] is >=45 and <60)
            g.used[3]=(byte)(g.used[3]*45/60);
        if(!extended && g.HasBoxOrder) g.Roll(BoxOrder);
        if(g.HasBoxOrder && g.orders[9]==0) g.orders[9]=g.ExtraRequest();
        g.RaiseOrderFloors();
        for (int f=0; f<4; f++)
        {
            int count=g.Amount(SourceId(f));
            if (g.Rank(f)==0 && RankAt(f,g.Level)>0 || g.Rank(f)>Math.Max(4,RankAt(f,g.Level)) ||
                count!=(g.Rank(f)>0 ? 1 : 0) && !(manual && count==2 && g.NeedsMerge(f)) ||
                g.used[f]>=Math.Max(1,g.Capacity(f))) throw new InvalidDataException();
        }
        g.PlaceUpgrades();
        g.ExpireClones();
        g.Recover();
        return g;
    }
}
