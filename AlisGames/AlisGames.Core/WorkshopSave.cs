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

    public bool Refill(string password)
    {
        if (!HasPassword || !CryptographicOperations.FixedTimeEquals(digest, Derive(password, salt))) return false;
        RewardEnergy(100);
        return true;
    }

    public void Save(string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        using (var w = new BinaryWriter(File.Create(path + ".tmp")))
        {
            w.Write(7);
            w.Write(cells);
            w.Write(storage);
            w.Write(orders);
            w.Write(Level);
            w.Write(Xp);
            w.Write(Gems);
            w.Write(Energy);
            w.Write(Slots);
            w.Write(stamp);
            w.Write(Sound);
            w.Write(used);
            w.Write(inherited);
            foreach (long at in readyAt) w.Write(at);
            w.Write(third);
            w.Write(energyMask);
            Profile.Write(w);
            Flasks.Write(w);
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
            int version = r.ReadInt32();
            if (!(version == 2 && stream.Length is 111 or 159 ||
                  version == 3 && stream.Length is 152 or 200 ||
                  version == 4 && stream.Length is 158 or 206 ||
                  version == 5 && (stream.Length - GameProfile.Size) is 158 or 206 ||
                  version == 6 && stream.Length is >= 250 and <= 768 ||
                  version == 7 && stream.Length is >= 650 and <= 2048)) throw new InvalidDataException();
            stream.ReadExactly(g.cells);
            stream.ReadExactly(g.storage);
            stream.ReadExactly(g.orders);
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
                stream.ReadExactly(g.inherited);
                for (int f = 0; f < 4; f++)
                {
                    g.readyAt[f] = r.ReadInt64();
                    if (g.inherited[f] > 4 || g.used[f] >= g.Capacity(f)) throw new InvalidDataException();
                }
            }
            else
            {
                // Keep upgrades already awarded by the earlier, faster first four levels.
                for (int f = 0; f < 4; f++)
                    if (g.Level >= 2 + f) g.inherited[f] = 2;
            }
            if (version >= 4)
            {
                stream.ReadExactly(g.third);
                stream.ReadExactly(g.energyMask);
                if (g.third.Any(x => x > 64 || (x != 0 && Tier(x)<2)) ||
                    g.energyMask.Any(x => x>7)) throw new InvalidDataException();
            }
            else
            {
                Array.Clear(g.third);
                for (int i=0; i<g.orders.Length; i++)
                    if (Tier(g.orders[i]) == 1 && g.orders[i] <= 64) g.orders[i]++;
                // Stable rewards until the first move saves the migrated version.
                for (int i=0; i<3; i++) g.energyMask[i]=(byte)((g.orders[2*i]+g.orders[2*i+1])%4);
            }
            if (version >= 5) g.Profile.Read(r);
            if (version >= 6) g.Flasks.Read(r,version);
            if (version < 6 && !g.Profile.WorkshopStarted && g.Gems==0) g.Gems=250;
            if (stream.Length-stream.Position is not (0 or 48)) throw new InvalidDataException();
            if (stream.Position < stream.Length)
            {
                g.salt = r.ReadBytes(16);
                g.digest = r.ReadBytes(32);
            }
            if (g.Level is < 1 or > 100 || g.Slots is < 2 or > 10 || g.Energy < 0 ||
                g.Xp < 0 || g.Gems < 0 || g.stamp < 0 ||
                g.storage.Any(x => Source(x) || x > 64) ||
                g.orders.Any(x => x is 0 or > 64 || Tier(x)<2)) throw new InvalidDataException();
        }
        if (g.cells.Any(x => x > 64) || Enumerable.Range(0,4).Any(f => g.Amount(SourceId(f)) != 1))
            throw new InvalidDataException();
        g.Recover();
        return g;
    }
}
