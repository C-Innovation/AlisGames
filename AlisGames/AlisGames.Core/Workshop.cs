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
        "Серый след динозавра", "Коричневый след динозавра", "Зелёный след динозавра", "Оранжевый след динозавра", "Красный след динозавра",
        "Джокер","Волшебный ящик","Кинжал","Короткий меч","Охотничий лук","Звёздный посох","Сабля",
        "Лунный лук","Копьё света","Рунный меч","Посох дракона","Меч солнца",
        "Кольчуга","Кираса","Латы","Рыцарский доспех","Солнечные доспехи",
        "Ресурсный бонус","Алмаз","Горсть алмазов","Куча алмазов","Ящик алмазов","Сундук алмазов",
        "Жетон энергии","Горсть жетонов энергии","Куча жетонов энергии","Ящик жетонов энергии","Сундук жетонов энергии"
    ];

    public const int ResourceBox=82, Armor=81, Box=66, Scepter=54, BoxOrder=4;
    public static int Family(int id) => id>=ResourceBox ? 5 : id>=Box ? 4 : id > 44 ? (id - 45) / 5 : (id - 1) / 11;
    public static int Tier(int id) => id==ResourceBox ? 0 : id>ResourceBox ? (id-83)%5+1 : id>=77 ? id-76 : id>=Box ? id-Box : id > 44 ? (id - 45) % 5 + 1 : (id - 1) % 11;
    public static int Limit(int id) => id is >44 and <=64 or >=77 ? 5 : 10;
    public static bool Source(int id) => id > 0 && Tier(id) == 0;
    public static string Name(int id) => id==Joker ? "Джокер" : Names[id - 1];
    public static int SourceId(int family) => family==5 ? ResourceBox : family==4 ? Box : 1 + 11 * family;
    public static int Secondary(int family) => family==5 ? 88 : family==4 ? 77 : 45 + 5 * family;

    private readonly byte[] cells = new byte[Count];
    private readonly byte[] storage = new byte[10];
    private readonly byte[] orders = new byte[10];
    private readonly Random random;
    private readonly TimeProvider clock;
    private long stamp;
    public int this[int index] => cells[index] & 127;
    public bool Full => !cells.Contains((byte)0);
    public int Level { get; private set; } = 1;
    public int Xp { get; private set; }
    public int Needed => Math.Min(250,60+10*(Level-1));
    public int Gems { get; private set; } = 250;
    public Crystals Crystals { get; private set; }
    private PuzzleGame? puzzle;
    public PuzzleGame Puzzle=>puzzle??=new PuzzleGame(Profile,clock);
    public bool HasPuzzle=>puzzle!=null;
    private Honeycomb? honey;
    public Honeycomb Honey=>honey??=new Honeycomb(Profile,clock);
    public bool HasHoney=>honey!=null;
    private Beads? beads;
    public Beads Beads => beads ??= new Beads(Profile,clock);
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
    private readonly byte[] ranks = new byte[4];
    public int Capacity(int f) => Rank(f) switch { 1 => 15, 2 => 20, 3 => 30, 4 => 45, 5 => 60, 6 => 75, _ => 0 };
    public int Remaining(int f) => f>=4 ? 0 : (int)Math.Clamp(readyAt[f] - Now, 0, 60);
    public int Available(int f) => f>=4 || NeedsMerge(f) || Remaining(f) > 0 ? 0 : Capacity(f) - used[f];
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
        ranks[3]=1;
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

    private static readonly int[][] Promotions = [
        [7,8,9,10,16,20], [10,11,12,13,17,21],
        [3,4,5,6,15,19], [1,2,3,5,14,18]
    ];
    public static int RankAt(int f, int level)
    {
        int rank=0;
        foreach(int unlock in Promotions[f])
            if(level>=unlock) rank++;
        return rank;
    }

    private int MinimumTier(int f) => Math.Clamp(Rank(f),2,5);

    private void RaiseOrderFloors()
    {
        foreach(int i in OrderIndices)
        for(int j=0;j<Length(i);j++)
        {
            int id=Request(i,j);
            if(Family(id)==4) continue;
            int delta=MinimumTier(Family(id))-Tier(id);
            if(delta<=0) continue;
            if(j==2) third[i]+=(byte)delta;
            else orders[2*i+j]+=(byte)delta;
        }
    }

    public int OrderCount => Level switch { <3 => 1, <7 => 2, <10 => 3, _ => 4 };
    public int Cooldown(int f) => Rank(f) switch { 1 => 10, 2 => 20, 3 => 45, _ => 60 };

    public static int LevelGems(int level) => 2 * (level switch
    {
        2 => 25, 3 => 30, 4 => 40, 5 => 50, 6 => 70,
        _ => 10 * ((105 + 30 * (level - 7) + (level - 7) * (level - 7) / 2) / 10)
    });
    public int Rank(int f) => f>=4 ? 6 : ranks[f];
    public bool NeedsMerge(int f) => f<4 && Rank(f)>0 && Rank(f)<RankAt(f,Level);

    // One pair per family. Later promotions wait for the preceding merge.
    private void PlaceUpgrades()
    {
        for(int f=0;f<4;f++)
        {
            if(!NeedsMerge(f) || Amount(SourceId(f))>=2) continue;
            int free=Array.IndexOf(cells,(byte)0);
            if(free<0) break;
            cells[free]=(byte)SourceId(f);
        }
    }

    public static byte Drop(int f, int rank, Random rng)
    {
        if(f==5) return (byte)(83+5*rng.Next(2)+rng.Next(3));
        int start = rank >= 2 && rng.Next(100) < 30 ? Secondary(f) : SourceId(f) + 1;
        int roll = rng.Next(100);
        int extra = rank switch { 6 when roll < 10 => 3, 6 when roll < 30 => 2, 6 when roll < 75 => 1,
            3 when roll < 12 => 1, 5 when roll < 5 => 3, 5 when roll < 17 => 2, 5 when roll < 55 => 1, 4 when roll < 6 => 2,
            4 when roll < 36 => 1, _ => 0 };
        return (byte)(start + extra);
    }

    public int Generate(int from)
    {
        Recover();
        if (IsClone(from) || !Source(cells[from]) || Full || Energy <= 0 ||
            cells[from]<Box && Available(Family(cells[from])) == 0) return -1;
        var free = Enumerable.Range(0, Count).Where(i => cells[i] == 0).ToArray();
        int target = free[random.Next(free.Length)], f = Family(cells[from]);
        cells[target] = Drop(f, Rank(f), random);
        if(f>=4)
        {
            if(--charges[from]==0) { cells[from]=0; PlaceUpgrades(); }
        }
        else if (++used[f] >= Capacity(f))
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
        if(from==to || item==0) return false;
        if(IsClone(from) || IsClone(to))
        {
            if(IsClone(from) && SecondsLeft(from)==0 || IsClone(to) && SecondsLeft(to)==0) return false;
            (cells[from],cells[to])=(cells[to],cells[from]);
            (charges[from],charges[to])=(charges[to],charges[from]);
            (expires[from],expires[to])=(expires[to],expires[from]);
            return true;
        }
        if (CanMerge(from,to))
        {
            if(Source(item))
            {
                int f=Family(item);
                cells[from]=0;
                ranks[f]++;
                if(f==1 && ranks[f]==2) Roll(BoxOrder);
                used[f]=0;
                readyAt[f]=0;
                PlaceUpgrades();
                RaiseOrderFloors();
                Profile.Advance(DailyGoal.Merge);
                return true;
            }
            byte baseItem = item==Joker ? cells[to] : item;
            cells[from] = 0;
            cells[to] = (byte)(baseItem+1);
            PlaceUpgrades();
            TryClone(to,cells[to]);
            Profile.Advance(DailyGoal.Merge);
        }
        else if (item==cells[to] || (cells[to]!=0 && (item==Joker || cells[to]==Joker))) return false;
        else
        {
            (charges[from],charges[to])=(charges[to],charges[from]);
            (cells[from], cells[to]) = (cells[to], item);
        }
        return true;
    }

    public void Remove(int i)
    {
        if (cells[i]!=Joker && !IsClone(i) && !Source(cells[i])) { cells[i] = 0; PlaceUpgrades(); }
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
            PlaceUpgrades();
        }
        return true;
    }

    public int Amount(int id) => cells.Count(x => x == id);
    private readonly byte[] charges=new byte[Count];
    public int Boxes {get;private set;}
    public int Charges(int index)=>charges[index];
    public bool HasBoxOrder=>Rank(1)>=2;
    public int ResourceBoxes {get;private set;}
    public static bool IsResource(int id)=>id is >=83 and <=92;
    static readonly int[] Values=[3,10,30,100,250,1,5,20,50,125];
    public static int ResourceValue(int id)=>Values[id-83];
    public bool Redeem(int index)
    {
        int id=cells[index];
        if(!IsResource(id)) return false;
        if(id<88) Gems+=ResourceValue(id);
        else RewardEnergy(ResourceValue(id));
        cells[index]=0;
        PlaceUpgrades();
        return true;
    }
    public int PlaceBox(bool resource=false)
    {
        int cell=Array.IndexOf(cells,(byte)0);
        if((resource ? ResourceBoxes : Boxes)==0 || cell<0) return -1;
        if(resource) ResourceBoxes--; else Boxes--;
        cells[cell]=(byte)(resource ? ResourceBox : Box);
        charges[cell]=20;
        return cell;
    }
    public const int TradeGems=200;
    public bool Exchange(int id)
    {
        if(id is not (49 or 54 or 59 or 64 or 81) || Amount(id)<3) return false;
        for(int i=0;i<3;i++) cells[Array.IndexOf(cells,(byte)id)]=0;
        if(id==Scepter) Boxes++;
        else if(id==Armor) { ResourceBoxes++; Gems+=1000; RewardEnergy(100); }
        else { Gems+=TradeGems; RewardEnergy(10); }
        Profile.Advance(DailyGoal.Orders);
        PlaceUpgrades();
        return true;
    }

    public Workshop Restart() => new Workshop(random, clock)
    {
        Profile = this.Profile, Crystals = this.Crystals, Flasks = this.Flasks, triples = this.triples, beads = this.beads, honey = this.honey, puzzle = this.puzzle, salt = this.salt, digest = this.digest, Sound = this.Sound
    };

    // Simulate on a copy so the quote and the actual transaction use identical cascades.
    private int Resolve(byte[] field, System.Collections.Generic.List<(int To, byte Item)>? merges = null)
    {
        int cost = 0;
        for (byte id = 1; id <= Names.Length; id++)
        {
            if (id==Joker || Source(id) || Tier(id) == Limit(id)) continue;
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
        var lost = OrderIndices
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
        PlaceUpgrades();
        foreach (var (to,item) in merges) TryClone(to,item);
        Gems -= cost;
        Profile.Advance(DailyGoal.Merge,cost);
        return true;
    }

    private readonly byte[] third = new byte[5];
    private readonly byte[] energyMask = new byte[5];
    private static readonly int[] GemRates = [0,0,2,6,10,20,40,100,150,200,500];
    private static readonly int[] EnergyRates = [0,0,1,2,3,4,5,6,8,10,25];

    public System.Collections.Generic.IEnumerable<int> OrderIndices =>
        HasBoxOrder ? Enumerable.Range(0,OrderCount).Append(BoxOrder) : Enumerable.Range(0,OrderCount);

    private byte ExtraRequest()
    {
        int f=random.Next(2)==0 ? 4 : random.Next(4);
        if(Rank(f)==0) f=4;
        return (byte)(SourceId(f)+random.Next(f==4 ? 3 : MinimumTier(f),7));
    }

    private void Roll(int index)
    {
        if(index==BoxOrder)
        {
            energyMask[index]=0; // Reserved for older save formats.
            orders[8]=(byte)(random.Next(4)==0 ? 76+random.Next(3,6) : Box+random.Next(3,Math.Min(10,5+Level/12)+1));
            orders[9]=ExtraRequest();
            third[index]=random.Next(2)==0 ? ExtraRequest() : (byte)0;
            return;
        }
        int max = Math.Min(10,4 + index * 3);
        var families = Enumerable.Range(0,4).Where(f => Rank(f)>0).ToArray();
        int length = random.Next(10) == 0 ? 3 : 2;
        third[index] = 0;
        energyMask[index] = 0;
        for (int j = 0; j < length; j++)
        {
            int f = families[random.Next(families.Length)];
            // Roll difficulty before choosing a collection so unlocks never bias the tier.
            int min = MinimumTier(f);
            int tier = random.Next(min, Math.Max(min,max) + 1);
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
    public bool Ready(int i) => (i==BoxOrder ? HasBoxOrder : i>=0 && i<OrderCount) && Collected(i) == Length(i);
    public int ItemReward(int i,int j,bool energy=false) =>
        (i==BoxOrder ? 3 : 1)*(energy ? EnergyRates : GemRates)[Tier(Request(i,j))];
    public int Bonus(int i,bool energy=false) =>
        Enumerable.Range(0,Length(i)).Sum(j=>ItemReward(i,j,energy));
    private static readonly int[] XpRates = [0,0,1,2,3,4,5,6,8,10,12];
    public int Points(int i) => (i==BoxOrder ? 3 : 1)* Enumerable.Range(0,Length(i)).Sum(j => XpRates[Tier(Request(i,j))]);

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
                {
                    ranks[f]=1;
                    cells[Array.IndexOf(cells,(byte)0)] = (byte)SourceId(f);
                }
            PlaceUpgrades();
            for (int n=oldCount; n<OrderCount; n++) Roll(n);
            if (Level%3==0) Jokers++;
            Gems += LevelGems(Level);
            RewardEnergy(100);
        }
        if (Level == 100) Xp = 0;
        Profile.Advance(DailyGoal.Orders);
        Roll(i);
        RaiseOrderFloors();
        return true;
    }
}
