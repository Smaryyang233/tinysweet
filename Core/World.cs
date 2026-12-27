namespace TinySweet.Sim;

public enum Activity { Sleeping, Working, Market, Eating, Resting }
public enum Goods { Meal, Parts, Water, Tools, Pack, Rig, Belt, Pistol, Helmet, Armor, Medkit, Bandage, Wrench, Driver, Greens, Stew }
public sealed class Resident
{
    public int Id { get; init; }
    public int Home { get; init; }
    public int Job { get; init; }
    public int Hunger { get; set; }
    public Activity State { get; set; }
}
public sealed record Item(long Id, Goods Kind, int Owner);

public sealed partial class World
{
    public const int Population = 1000, Start = 7 * 60, Week = 7 * 1440;
    public int Version { get; set; } = 3;
    public int Seed { get; init; }
    public float PlayerX { get; set; }
    public float PlayerZ { get; set; } = 2;
    [System.Text.Json.Serialization.JsonInclude]
    public int Minutes { get; private set; } = Start;
    public int Day => Minutes / 1440 + 1;
    public int Time => Minutes % 1440;
    public Resident[] People { get; init; } = [];
    public Dictionary<long,Item> Items { get; init; } = [];
    [System.Text.Json.Serialization.JsonInclude]
    public long NextId { get; private set; } = 1;
    [System.Text.Json.Serialization.JsonInclude]
    public int Transfers { get; private set; }
    [System.Text.Json.Serialization.JsonInclude]
    public int Shifts { get; private set; }

    public static World Create(int seed = 7301)
    {
        var r = new Random(seed);
        var w = new World { Seed = seed, People = new Resident[Population] };
        for (int i=0; i<Population; i++)
        {
            var p = new Resident { Id=i+1, Home=r.Next(12), Job=r.Next(4), Hunger=r.Next(25,65) };
            p.State = w.Schedule(p, w.Time);
            w.People[i] = p;
            w.Issue((Goods)p.Job,p.Id);
        }
        w.Issue(Goods.Meal,0); // Owner 0 is the player, separate from the simulated population.
        w.Outfit();
        return w;
    }

    public long Issue(Goods kind,int owner)
    {
        if (owner < 0 || owner > Population || !Enum.IsDefined(kind)) throw new ArgumentOutOfRangeException();
        var id = NextId;
        NextId = checked(id+1);
        Items.Add(id,new Item(id,kind,owner));
        return id;
    }

    public bool Transfer(long id,int from,int to)
    {
        if (to < 0 || to > Population || to==from || !Items.TryGetValue(id,out var item) || item.Owner!=from) return false;
        if(Places.ContainsKey(id))
        {
            if(id!=1001 || (from!=0 && from!=1) || (to!=0 && to!=1) || !CanGift(to)) return false;
            if(to==1) RelocateItem(id,new(Gear.Lan));
            else if(!AutoPlace(id)) return false;
        }
        Items[id] = item with { Owner = to };
        Transfers++;
        return true;
    }

    private Activity Schedule(Resident p,int time)
    {
        if(p.Id<=Neighbors.Length)
        {
            if(Working(p.Id-1))return Activity.Working;
            if(time<360 || time>=1320)return Activity.Sleeping;
            if(p.Id==2 && Absent)return Activity.Resting;
            return time<420 || time>=1200 && time<1320?Activity.Eating:Activity.Resting;
        }
        int local=(time+1440-(p.Id%7)*10)%1440;
        if(local < 360 || local >= 1320) return Activity.Sleeping;
        if(local < 420 || local is >= 720 and < 780 || local is >= 1080 and < 1140) return Activity.Eating;
        if(local < 1020) return Activity.Working;
        return local < 1080 ? Activity.Market : Activity.Resting;
    }

    public void Advance(int minutes)
    {
        if (minutes < 0) throw new ArgumentOutOfRangeException(nameof(minutes));
        int end=checked(Minutes+minutes);
        while(Minutes < end)
        {
            Minutes += Math.Min(end-Minutes, 10-Minutes%10);
            if(Time%10!=0) continue;
            if(Time==0)NewDay();
            ProcessLostGoods();
            foreach(var p in People)
            {
                var next=Schedule(p,Time);
                if (next==Activity.Working && next!=p.State) Shifts++;
                p.State=next;
                p.Hunger=Math.Clamp(p.Hunger + (next==Activity.Eating ? -9 : next==Activity.Sleeping ? 0 : 1),0,100);
            }
            // Two residents at market swap their original trade lots. Player items are never selected.
            if (Time is >= 1030 and < 1140)
            {
                int a=(int)(((long)(uint)Seed+Minutes/10*37L)%Population)+1;
                var x=Items[a];
                var y=Items[a%Population+1];
                if(x.Owner>0 && y.Owner>0 && x.Owner!=y.Owner &&
                   People[x.Owner-1].State==Activity.Market && People[y.Owner-1].State==Activity.Market)
                {
                    Transfer(x.Id,x.Owner,y.Owner);
                    Transfer(y.Id,y.Owner,x.Owner);
                }
            }
        }
    }

    public void Validate()
    {
        if(Raid==null || Height is <0 or >5 || VerticalSpeed is < -24 or >12)
            throw new InvalidDataException("Invalid player state");
        Raid.Validate();
        if(Version!=3 || Minutes<Start || People is null || People.Length!=Population || Items is null ||
           NextId!=Items.Count+1L || NextId<=Population+1 || Shifts<0 || Transfers<0) throw new InvalidDataException("Invalid world");
        for(int i=0;i<People.Length;i++)
        {
            var p=People[i];
            if(p==null || p.Id!=i+1 || p.Home is <0 or >=12 || p.Job is <0 or >=4 ||
               p.Hunger is <0 or >100 || !Enum.IsDefined(p.State)) throw new InvalidDataException("Invalid resident");
        }
        foreach(var (id,item) in Items)
            if(item==null || id<=0 || id>=NextId || id!=item.Id || !Enum.IsDefined(item.Kind) ||
               item.Owner is < -3 or >Population) throw new InvalidDataException("Invalid item");
        ValidateTown();
        ValidateGear();
    }
}

public sealed class Clock
{
    public bool Paused { get; set; }
    public int Speed { get; set; } = 1;
    private double fraction;
    public void Tick(World world,double seconds)
    {
        if(Paused) return;
        fraction+=seconds*Speed;
        int whole=(int)fraction;
        if(whole>0) { world.Advance(whole); fraction-=whole; }
    }
}
