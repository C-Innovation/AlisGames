using System;
using System.IO;
using System.Linq;

namespace AlisGames.Core;

// Each family occupies eleven IDs: a source followed by ten merge tiers.
public sealed partial class Workshop
{
    public const int Columns = 7, Rows = 9, Count = Columns * Rows;
    private static readonly string[] Names = [
        "Котёл", "Капля росы", "Лунная вода", "Мятный настой", "Зелье бодрости",
        "Зелье удачи", "Радужный отвар", "Звёздный тоник", "Эликсир снов", "Свет зари", "Эликсир чудес",
        "Жеода", "Искра", "Осколок", "Кварц", "Бирюза", "Сапфир", "Аметист",
        "Рубин", "Солнечный камень", "Лунный алмаз", "Сердце звезды",
        "Волшебный горшок", "Семечко", "Росток", "Клевер", "Бутон", "Ромашка",
        "Лесная лилия", "Огненный цветок", "Ночная роза", "Цветок феи", "Цветок вечности",
        "Сокровищница", "Монетка", "Две монетки", "Горстка монет", "Гора монет",
        "Зелёный сундук", "Синий сундук", "Фиолетовый сундук", "Оранжевый сундук", "Красный сундук", "Золотой сундук",
        "Черника", "Вишня", "Виноград", "Яблоко", "Груша",
        "Кольцо", "Подвеска", "Диадема", "Корона", "Скипетр",
        "Дубовый лист", "Шишка", "Гриб", "Жёлудь", "Тыква",
        "Серый след динозавра", "Коричневый след динозавра", "Зелёный след динозавра", "Оранжевый след динозавра", "Красный след динозавра"
    ];

    public static int Family(int id) => id > 44 ? (id - 45) / 5 : (id - 1) / 11;
    public static int Tier(int id) => id > 44 ? (id - 45) % 5 + 1 : (id - 1) % 11;
    public static int Limit(int id) => id > 44 ? 5 : 10;
    public static bool Source(int id) => id > 0 && Tier(id) == 0;
    public static string Name(int id) => id==Joker ? "Джокер" : Names[id - 1];
    public static int SourceId(int family) => 1 + 11 * family;
    public static int Secondary(int family) => 45 + 5 * family;

    private readonly byte[] cells = new byte[Count];
    private readonly byte[] storage = new byte[10];
    private readonly byte[] orders = new byte[8];
    private readonly Random random;
    private readonly TimeProvider clock;
    private long stamp;
    public int this[int index] => cells[index] & 127;
    public bool Full => !cells.Contains((byte)0);
    public int Level { get; private set; } = 1;
    public int Xp { get; private set; }
    public int Needed => 60 + ((Level-1)*12 + 9)/10*10;
    public int Gems { get; private set; } = 250;
    public Crystals Crystals { get; private set; }
    private Triples? triples;
    public Triples Triples => triples ??= new Triples(Profile,clock);
    public Flasks Flasks { get; private set; }
    public int Energy { get; private set; } = 200;
    public int MaxEnergy => 200 + 5 * (Level - 1);
    public int Slots { get; private set; } = 2;
    private static readonly int[] Prices = [100,500,1000,2000,5000,10000,20000,50000];
    public int Price => Slots < 10 ? Prices[Slots - 2] : 0;
    public bool Sound { get; set; } = true;
    private readonly byte[] used = new byte[4];
    private readonly long[] readyAt = new long[4];
    private readonly byte[] inherited = new byte[4];
    public int Capacity(int f) => Rank(f) switch { 1 => 15, 2 => 20, 3 => 30, 4 => 45, 5 => 60, _ => 0 };
    public int Remaining(int f) => (int)Math.Clamp(readyAt[f] - Now, 0, 60);
    public int Available(int f) => Remaining(f) > 0 ? 0 : Capacity(f) - used[f];
    public int SkipPrice(int f) => Remaining(f) switch { 0 => 0, <=30 => 50, _ => 100 };
    public bool Skip(int f)
    {
        int cost = SkipPrice(f);
        if (cost == 0 || Gems < cost) return false;
        Gems -= cost;
        readyAt[f] = 0;
        return true;
    }
    private long Now => clock.GetUtcNow().ToUnixTimeSeconds();

    public GameProfile Profile { get; private set; }

    public bool TradeStar(bool energy)
    {
        if (!Profile.Spend()) return false;
        if (energy) RewardEnergy(50);
        else Gems += 100;
        return true;
    }

    public Workshop(Random? rng = null, TimeProvider? time = null)
    {
        random = rng ?? Random.Shared;
        clock = time ?? TimeProvider.System;
        Profile = new GameProfile(clock);
        Crystals = new Crystals(Profile,clock);
        Flasks = new Flasks(Profile,clock);
        stamp = Now;
        cells[13] = (byte)SourceId(3);
        Roll(0);
    }

    public bool Recover()
    {
        long now = Now;
        if (Energy >= MaxEnergy || now < stamp) { stamp = now; return false; }
        int amount = (int)Math.Min(MaxEnergy - Energy, (now - stamp) / 60);
        Energy += amount;
        stamp = Energy == MaxEnergy ? now : stamp + amount * 60;
        return amount > 0;
    }

    private void RewardEnergy(int amount)
    {
        Recover();
        Energy += amount;
        if (Energy >= MaxEnergy) stamp = Now;
    }

    public static int RankAt(int f, int level) => f switch
    {
        3 => level >= 5 ? 5 : Math.Min(3,level),
        2 => Math.Clamp(level-2,0,4),
        0 => Math.Clamp(level-6,0,4),
        1 => Math.Clamp(level-9,0,4),
        _ => throw new ArgumentOutOfRangeException(nameof(f))
    };
    public int OrderCount => Level switch { <3 => 1, <7 => 2, <10 => 3, _ => 4 };
    public int Cooldown(int f) => Rank(f) switch { 1 => 10, 2 => 20, 3 => 45, _ => 60 };

    public static int LevelGems(int level) => level switch
    {
        2 => 25, 3 => 30, 4 => 40, 5 => 50, 6 => 70,
        _ => 10 * ((105 + 30 * (level - 7) + (level - 7) * (level - 7) / 2) / 10)
    };
    public int Rank(int f) => Math.Max(inherited[f],RankAt(f,Level));

    public static byte Drop(int f, int rank, Random rng)
    {
        int start = rank >= 2 && rng.Next(100) < 30 ? Secondary(f) : SourceId(f) + 1;
        int roll = rng.Next(100);
        int extra = rank switch { 3 when roll < 12 => 1, 5 when roll < 12 => 2, 5 when roll < 50 => 1, 4 when roll < 6 => 2,
            4 when roll < 36 => 1, _ => 0 };
        return (byte)(start + extra);
    }

    public int Generate(int from)
    {
        Recover();
        if (IsClone(from) || !Source(cells[from]) || Full || Energy <= 0 || Remaining(Family(cells[from])) > 0) return -1;
        var free = Enumerable.Range(0, Count).Where(i => cells[i] == 0).ToArray();
        int target = free[random.Next(free.Length)], f = Family(cells[from]);
        cells[target] = Drop(f, Rank(f), random);
        if (++used[f] >= Capacity(f))
        {
            used[f] = 0;
            readyAt[f] = Now + Cooldown(f);
        }
        Energy--;
        return target;
    }

    public bool Move(int from, int to)
    {
        byte item = cells[from];
        if (IsClone(from) || IsClone(to) || from == to || item == 0) return false;
        if (CanMerge(from,to))
        {
            byte baseItem = item==Joker ? cells[to] : item;
            cells[from] = 0;
            cells[to] = (byte)(baseItem+1);
            TryClone(to,cells[to]);
            Profile.Advance(DailyGoal.Merge);
        }
        else if (item==cells[to] || (cells[to]!=0 && (item==Joker || cells[to]==Joker))) return false;
        else (cells[from], cells[to]) = (cells[to], item);
        return true;
    }

    public void Remove(int i)
    {
        if (cells[i]!=Joker && !IsClone(i) && !Source(cells[i])) cells[i] = 0;
    }

    public int Stored(int slot) => storage[slot];
    public bool Unlock()
    {
        if (Slots >= 10 || Gems < Price) return false;
        Gems -= Price;
        Slots++;
        return true;
    }

    public bool Transfer(int slot, int selected)
    {
        if (slot < 0 || slot >= Slots) return false;
        if (storage[slot] != 0)
        {
            int i = Array.IndexOf(cells, (byte)0);
            if (i < 0) return false;
            cells[i] = storage[slot];
            storage[slot] = 0;
        }
        else
        {
            if (selected < 0 || cells[selected]==Joker || IsClone(selected) || cells[selected] == 0 || Source(cells[selected])) return false;
            storage[slot] = cells[selected];
            cells[selected] = 0;
        }
        return true;
    }

    public int Amount(int id) => cells.Count(x => x == id);
    public bool Exchange(int id, bool energy)
    {
        if (id <= 44 || Tier(id) != 5 || Amount(id) < 3) return false;
        for (int i = 0; i < 3; i++) cells[Array.IndexOf(cells, (byte)id)] = 0;
        if (energy) RewardEnergy(10); else Gems += 50;
        return true;
    }

    public Workshop Restart() => new Workshop(random, clock)
    {
        Profile = this.Profile, Crystals = this.Crystals, Flasks = this.Flasks, triples = this.triples, salt = this.salt, digest = this.digest, Sound = this.Sound
    };

    // Simulate on a copy so the quote and the actual transaction use identical cascades.
    private int Resolve(byte[] field, System.Collections.Generic.List<(int To, byte Item)>? merges = null)
    {
        int cost = 0;
        for (byte id = 1; id <= Names.Length; id++)
        {
            if (Source(id) || Tier(id) == Limit(id)) continue;
            int first = -1;
            for (int i=0; i<field.Length; i++)
            {
                if (field[i] != id) continue;
                if (first < 0) { first = i; continue; }
                field[first] = 0;
                field[i]++;
                merges?.Add((i,field[i]));
                first = -1;
                cost++;
            }
        }
        return cost;
    }

    public int MergePrice => PreviewMerge().Cost;

    public (int Cost, int[] LostOrders) PreviewMerge()
    {
        var field = (byte[])cells.Clone();
        int cost = Resolve(field);
        var lost = Enumerable.Range(0,OrderCount)
            .Where(i => Ready(i) && Collected(i,field) < Length(i))
            .Select(i => i+1).ToArray();
        return (cost,lost);
    }
    public bool MergeAll(int quoted)
    {
        var field = (byte[])cells.Clone();
        var merges = new System.Collections.Generic.List<(int,byte)>();
        int cost = Resolve(field,merges);
        if (cost == 0 || cost != quoted || cost > Gems) return false;
        field.CopyTo(cells,0);
        foreach (var (to,item) in merges) TryClone(to,item);
        Gems -= cost;
        Profile.Advance(DailyGoal.Merge,cost);
        return true;
    }

    private readonly byte[] third = new byte[4];
    private readonly byte[] energyMask = new byte[4];
    private static readonly int[] GemRates = [0,0,1,3,5,10,20,50,75,100,250];
    private static readonly int[] EnergyRates = [0,0,1,2,3,4,5,6,8,10,25];

    private void Roll(int index)
    {
        int max = Math.Min(10,4 + index * 3);
        var families = Enumerable.Range(0,4).Where(f => Rank(f)>0).ToArray();
        int length = random.Next(10) == 0 ? 3 : 2;
        third[index] = 0;
        energyMask[index] = (byte)random.Next(1 << length);
        for (int j = 0; j < length; j++)
        {
            int f = families[random.Next(families.Length)];
            // Roll difficulty before choosing a collection so unlocks never bias the tier.
            int tier = random.Next(2, max + 1);
            bool side = random.Next(5) == 0 && tier <= 5 && Rank(f) > 1;
            byte id = (byte)((side ? Secondary(f) - 1 : SourceId(f)) + tier);
            if (j == 2) third[index] = id;
            else orders[index * 2 + j] = id;
        }
    }

    public int Length(int i) => third[i] == 0 ? 2 : 3;
    public int Request(int i, int j) => j == 2 ? third[i] : orders[2 * i + j];
    // Each slot needs a separate copy, even if two or three requests are identical.
    private bool Ready(int i, int j, byte[] field)
    {
        int id = Request(i,j);
        return field.Count(x => x == id) >= Enumerable.Range(0,j+1).Count(k => Request(i,k)==id);
    }
    public bool Ready(int i, int j) => Ready(i,j,cells);
    private int Collected(int i, byte[] field) => Enumerable.Range(0,Length(i)).Count(j => Ready(i,j,field));
    public int Collected(int i) => Collected(i,cells);
    public bool Ready(int i) => i>=0 && i<OrderCount && Collected(i) == Length(i);
    public bool GivesEnergy(int i,int j) => (energyMask[i] & (1<<j)) != 0;
    public int ItemReward(int i,int j) => (GivesEnergy(i,j) ? EnergyRates : GemRates)[Tier(Request(i,j))];
    public int Bonus(int i, bool energy=false) => Enumerable.Range(0,Length(i))
        .Where(j => GivesEnergy(i,j)==energy).Sum(j => ItemReward(i,j));
    private static readonly int[] XpRates = [0,0,1,2,3,4,5,6,8,10,12];
    public int Points(int i) => Enumerable.Range(0,Length(i)).Sum(j => XpRates[Tier(Request(i,j))]);

    public bool Complete(int i)
    {
        if (!Ready(i)) return false;
        for (int j=0; j<Length(i); j++) cells[Array.IndexOf(cells,(byte)Request(i,j))] = 0;
        Gems += Bonus(i);
        RewardEnergy(Bonus(i,true));
        Xp += Points(i);
        while (Level < 100 && Xp >= Needed)
        {
            Xp -= Needed;
            int oldCount = OrderCount;
            Level++;
            for (int f=0; f<4; f++)
                if (RankAt(f,Level)==1 && !cells.Contains((byte)SourceId(f)))
                    cells[Array.IndexOf(cells,(byte)0)] = (byte)SourceId(f);
            for (int n=oldCount; n<OrderCount; n++) Roll(n);
            if (Level%5==0) Jokers++;
            Gems += LevelGems(Level);
            RewardEnergy(100);
        }
        if (Level == 100) Xp = 0;
        Profile.Advance(DailyGoal.Orders);
        Roll(i);
        return true;
    }
}
