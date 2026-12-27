using System.Text.Json.Serialization;
namespace TinySweet.Sim;

public sealed record ResidentProfile(int Id,string Name,string Occupation,string Settlement,string District,
    string Personality,string Goal,int Cash,Activity State,int Workdays,int Trades,int Moves);
public sealed record Relation(int Id,string Name,int Strength);
internal record Bond(int Id,int Strength);

public sealed partial class Resident
{
    [JsonInclude] internal string Name {get;set;}="";
    [JsonInclude] internal string Personality {get;set;}="";
    [JsonInclude] internal string Goal {get;set;}="";
    [JsonInclude] internal int Cash {get;set;}
    [JsonInclude] internal int Workdays {get;set;}
    [JsonInclude] internal int Trades {get;set;}
    [JsonInclude] internal int Moves {get;set;}
    [JsonInclude] internal List<Bond> Links {get;set;}=[];
    [JsonInclude] internal List<Memory> Memories {get;set;}=[];
}

public sealed partial class World
{
    static readonly string[] Settlements=["白杨站","北湖镇","青石坝","河湾营地"];
    static readonly string[] Districts=["车站街","水塔巷","旧仓区"];
    static readonly string[] Jobs=["炊事员","拆解工","送水员","拾荒者"];
    static readonly string[] Traits=["爽快","谨慎","热心","寡言","好奇","节俭"];
    static readonly string[] Goals=["攒钱搬家","学修发电机","开一家饭铺","寻访旧友","照料家人","组建商队"];
    const int MaxLinks=8;

    Resident Person(int id)=>id is >=1 and <=Population?People[id-1]:throw new ArgumentOutOfRangeException(nameof(id));
    static string TownName(Resident p)=>p.Id<=Neighbors.Length?"第七避难所":Settlements[p.Home/Districts.Length];
    static string Street(Resident p)=>p.Id<=Neighbors.Length?"市集街":Districts[p.Home%Districts.Length];
    static string JobName(Resident p)=>p.Id<=Neighbors.Length?Neighbors[p.Id-1].Job:Jobs[p.Job];

    public ResidentProfile Profile(int id)
    {
        var p=Person(id);
        return new(id,p.Name,JobName(p),TownName(p),Street(p),p.Personality,p.Goal,p.Cash,p.State,p.Workdays,p.Trades,p.Moves);
    }

    public Relation[] Relations(int id)=>Person(id).Links.OrderByDescending(b=>b.Strength).ThenBy(b=>b.Id)
        .Select(b=>new Relation(b.Id,Person(b.Id).Name,b.Strength)).ToArray();

    internal void UpgradeSociety()
    {
        StartSociety();
        // Old saves have no player knowledge timestamps. Only the current holders know.
        foreach(var (id,p) in Places.OrderBy(pair=>pair.Value.Since))
            if(p.Parent is Gear.Scavenger or Gear.Shop)LostTransfer(id,p.Parent==Gear.Shop);
    }

    void StartSociety()
    {
        const string surnames="李王张刘林何方郑齐秦陈夏高叶姜沈韩顾余陆江徐周唐苏许罗谢白孟魏杨杜朱赵陶";
        const string first="文子小云晓嘉知雨清安怀景予明思新向若书沐远长亦";
        const string last="青宁禾岚川言林明远松舟月南星秋冬雪阳乐平泉竹澄";
        var random=new Random(Seed^0x5712);
        var names=new HashSet<string>();
        char Pick(string s)=>s[random.Next(s.Length)];
        foreach(var p in People)
        {
            if(p.Id<=Neighbors.Length)p.Name=Neighbors[p.Id-1].Name;
            else do p.Name=$"{Pick(surnames)}{Pick(first)}{Pick(last)}";while(!names.Add(p.Name));
            p.Personality=Traits[random.Next(Traits.Length)];
            p.Goal=Goals[random.Next(Goals.Length)];
            p.Cash=random.Next(24,91);
            p.Workdays=p.Trades=p.Moves=0;
            p.Links=[];
            p.Memories=[];
        }
        // A street forms a ring. Each household also knows a market contact.
        foreach(var street in People.GroupBy(p=>p.Id<=Neighbors.Length?-1:p.Home))
        {
            var row=street.ToArray();
            for(int i=0;i<row.Length;i++)
            {
                var p=row[i];
                if(row.Length>1)Connect(p,row[(i+1)%row.Length],random.Next(15,41));
                if(p.Id>Neighbors.Length)Befriend(p,Person(random.Next(1,Neighbors.Length+1)),random.Next(5,15));
            }
        }
        if(Town.Trusted)Connect(Person(2),Person(4),10);
        Notes=[];
        PostMarket();
    }

    static void Befriend(Resident a,Resident b,int gain)
    {
        int i=a.Links.FindIndex(x=>x.Id==b.Id);
        if(i>=0)a.Links[i]=new(b.Id,Math.Min(100,a.Links[i].Strength+gain));
        else
        {
            if(a.Links.Count==MaxLinks)a.Links.Remove(a.Links.MinBy(x=>x.Strength)!);
            a.Links.Add(new(b.Id,gain));
        }
    }
    static void Connect(Resident a,Resident b,int gain)
    {
        Befriend(a,b,gain);
        Befriend(b,a,gain);
    }

    void SettleSociety()
    {
        // Each staggered shift visits exactly one of the two evening markets.
        if(Time is 1050 or 1110)
        {
            var market=People.Where(p=>p.State==Activity.Market).ToArray();
            var random=new Random(Seed^Minutes);
            foreach(var p in market)
            {
                int pay=12+p.Job;
                p.Cash+=pay;
                p.Workdays++;
                Remember(p,Topic.Distant,$"{TownName(p)}的{p.Name}做完一天{JobName(p)}的活，领了 {pay} 券");
            }
            // Only original trade lots may circulate here, never gear or player loot.
            for(int id=Neighbors.Length+1;id<=Population;id++)
            {
                var lot=Items[id];
                if(lot.Owner<=Neighbors.Length || Person(lot.Owner).State!=Activity.Market || random.Next(4)!=0)continue;
                var seller=Person(lot.Owner);
                var buyer=market[random.Next(market.Length)];
                int price=Salvage(lot.Kind);
                if(buyer.Cash<price || !Transfer(id,seller.Id,buyer.Id))continue;
                seller.Cash+=price;buyer.Cash-=price;
                seller.Trades++;buyer.Trades++;
                Connect(seller,buyer,8);
                string text=$"{seller.Name}以 {price} 券卖给{buyer.Name}一份{Gear.Info(lot.Kind).Name}";
                Remember(seller,Topic.Distant,text);
                Remember(buyer,Topic.Distant,text);
                Exchange(seller,buyer);
                var contact=seller.Links.FirstOrDefault(b=>b.Id<=Neighbors.Length && Working(b.Id-1));
                var broker=Person(contact?.Id??6);
                Remember(broker,Topic.Distant,text);
                Exchange(seller,broker);
            }
        }
        if(Time==1200)
        {
            var random=new Random(Seed^Minutes);
            // Move a few households to another settlement after the evening market.
            for(int i=Neighbors.Length+random.Next(120);i<Population;i+=120)
            {
                var p=People[i];
                string old=TownName(p);
                int town=(p.Home/Districts.Length+random.Next(1,Settlements.Length))%Settlements.Length;
                p.Home=town*Districts.Length+random.Next(Districts.Length);
                p.Moves++;
                var neighbor=People.FirstOrDefault(q=>q.Id>Neighbors.Length && q!=p && q.Home==p.Home);
                string text=$"{p.Name}从{old}搬到了{TownName(p)}{Street(p)}";
                Remember(p,Topic.Distant,text);
                if(neighbor!=null)
                {
                    Connect(p,neighbor,12);
                    Remember(neighbor,Topic.Distant,text);
                }
            }
        }
        if(Time%60==0)SpreadNews();
    }

    void ValidateSociety()
    {
        foreach(var p in People)
        {
            if(string.IsNullOrWhiteSpace(p.Name) || string.IsNullOrWhiteSpace(p.Personality) || string.IsNullOrWhiteSpace(p.Goal) ||
               p.Id<=Neighbors.Length && p.Name!=Neighbors[p.Id-1].Name || p.Cash<0 || p.Workdays<0 || p.Trades<0 || p.Moves<0 ||
               p.Links==null || p.Links.Count is <1 or >MaxLinks ||
               p.Links.Any(b=>b==null || b.Id is <1 or >Population || b.Id==p.Id || b.Strength is <1 or >100) ||
               p.Links.DistinctBy(b=>b.Id).Count()!=p.Links.Count)
                throw new InvalidDataException("Invalid profile");
        }
        ValidateNews();
    }
}
