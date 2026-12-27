using System.Text.Json.Serialization;
namespace TinySweet.Sim;

public sealed record ResidentProfile(int Id,string Name,string Occupation,string Settlement,string District,
    string Personality,string Goal,int Cash,Activity State,int Workdays,int Trades,int Moves);
public sealed record Relation(int Id,string Name,int Strength);
internal record Bond(int Id,int Strength);

public sealed partial class Resident
{
    [JsonInclude,JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] internal string? FormerName {get;set;}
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
    sealed class Culture(string town,string streets,string family,string given,bool familyFirst=false,bool inflect=false)
    {
        public readonly string Town=town;
        public readonly string[] Streets=streets.Split(' ');
        readonly string[] families=family.Split(' '),names=given.Split(' ');

        public string Name(Random random,HashSet<string> used)
        {
            int size=families.Length*names.Length;
            int start=random.Next(size);
            // Probe the complete pool before using compound given names in a crowded home.
            for(int i=0;i<size*(names.Length+1);i++)
            {
                int pair=(start+i)%size;
                string surname=families[pair/names.Length],first=names[pair%names.Length];
                // In the Slavic pool, alternating given names take the feminine suffix.
                if(inflect && pair%2==1)surname=surname.Substring(0,surname.Length-1)+"娃";
                if(i>=size)first+=(familyFirst?"":"·")+names[i/size-1];
                string name=familyFirst?surname+first:first+"·"+surname;
                if(used.Add(name))return name;
            }
            throw new InvalidDataException("Name pool exhausted");
        }

        public bool Matches(string fullName)
        {
            if(familyFirst)
            {
                foreach(var s in families)
                {
                    if(!fullName.StartsWith(s,StringComparison.Ordinal))continue;
                    string rest=fullName.Substring(s.Length);
                    if(names.Contains(rest))return true;
                    foreach(var a in names)if(rest.StartsWith(a,StringComparison.Ordinal) && names.Contains(rest.Substring(a.Length)))return true;
                }
                return false;
            }
            var parts=fullName.Split('·');
            if(parts.Length is <2 or >3)return false;
            string sur=parts[^1];
            bool surnameOk=families.Contains(sur) ||
                (inflect && sur.EndsWith("娃",StringComparison.Ordinal) && families.Any(f=>f.Substring(0,f.Length-1)+"娃"==sur));
            return surnameOk && parts.Take(parts.Length-1).All(g=>names.Contains(g));
        }
    }
    static readonly Culture[] Cultures=[
        new("第七避难所","市集街 维修巷 旧仓区",
            "李 王 张 刘 林 何 方 郑 齐 秦 陈 夏 高 叶 姜 沈 韩 顾 余 陆 江 徐 周 唐 苏 许",
            "文青 子宁 小禾 云岚 晓川 嘉言 知林 雨明 清远 安松 怀舟 景月 予南 明星 思秋 新雪 若竹 书澄",true),
        new("白桦港","潮汐通 驿前町 干船坞",
            "佐藤 高桥 铃木 田中 渡边 山本 伊藤 小林 中村 加藤 吉田 山田 佐佐木 山口 松本 井上",
            "悠真 葵 莲 樱 阳菜 翔太 美咲 凛 大翔 结衣 健太 七海 直树 亮太 未来 明日香",true),
        new("锈铁镇","熔炉区 轨道坊 钟楼街",
            "韦伯 舒尔茨 穆勒 施密特 费舍尔 迈尔 瓦格纳 霍夫曼 贝克尔 鲍尔 克莱因 科赫 里希特 施耐德 朗 布劳恩",
            "汉斯 格蕾塔 弗里茨 赫尔曼 奥托 弗朗茨 克劳斯 卡尔 海因里希 露易丝 海蒂 莉泽 英格 埃尔莎 玛塔 尤塔"),
        new("河谷农场","谷仓路 水泵站 橡树坪",
            "霍顿 布鲁克斯 史密斯 米勒 克拉克 泰勒 格林 威尔逊 怀特 戴维斯 摩根 伍德 贝克 科林斯 希尔 特纳",
            "克莱尔 亚瑟 詹姆斯 艾米莉 威廉 莉莉 杰克 亨利 艾玛 约翰 乔治 夏洛特 乔伊 爱丽丝 诺亚 露西"),
        new("冻土站","锅炉区 铁道口 雪松街",
            "沃尔科夫 索科洛夫 彼得罗夫 斯米尔诺夫 伊万诺夫 库兹涅佐夫 奥尔洛夫 波波夫 莫罗佐夫 罗曼诺夫 巴甫洛夫 别洛夫 格罗莫夫 叶戈罗夫 佐托夫 科兹洛夫",
            "伊万 安娜 米哈伊尔 奥尔加 阿列克谢 娜塔莉娅 德米特里 伊琳娜 尼古拉 塔季扬娜 谢尔盖 维拉 安德烈 卡佳 鲍里斯 柳德米拉",inflect:true),
        new("风车坡","拱廊街 磨坊巷 喷泉坪",
            "洛朗 莫罗 杜邦 马丁 勒鲁 杜兰 丰丹 佩蒂 罗贝尔 吉拉尔 布朗 贝尔纳 勒菲弗 鲁索 富尼耶 梅西耶",
            "卡米尔 朱利安 马塞尔 路易 皮埃尔 让 吕西安 安托万 雅克 艾洛伊丝 玛丽 塞西尔 克洛伊 苏菲 薇奥莱特 艾米莉"),
        new("红砂驿","太阳广场 陶瓦巷 商队门",
            "瓦尔加斯 门多萨 加西亚 罗德里格斯 佩雷斯 马丁内斯 洛佩斯 桑切斯 托雷斯 迪亚斯 克鲁斯 莫拉莱斯 罗哈斯 奥尔蒂斯 鲁伊斯 卡斯特罗",
            "马特奥 索菲亚 胡安 卡洛斯 迭戈 何塞 米格尔 路易斯 哈维尔 伊莎贝尔 露西亚 卡门 埃琳娜 罗莎 安娜 玛丽亚"),
        new("海盐岬","渔网阶 石桥街 盐仓岸",
            "罗西 孔蒂 罗马诺 里奇 费拉里 科隆博 维塔莱 里佐 科斯塔 加洛 曼奇尼 埃斯波西托 马里诺 丰塔纳 隆戈 罗素",
            "马可 露西亚 卢卡 安东尼奥 乔瓦尼 洛伦佐 保罗 马泰奥 恩佐 朱莉娅 基娅拉 弗朗切斯卡 罗莎 贝拉 朱塞佩 阿莱西亚"),
        new("星漠绿洲","坎儿井 香料棚 驼铃门",
            "哈桑 曼苏尔 哈达德 纳赛尔 阿里 拉希德 哈利勒 哈基姆 萨利姆 卡里姆 阿明 法里斯 萨巴赫 哈马德 贾比尔 法赫德",
            "塔里克 莱拉 奥马尔 优素福 哈立德 易卜拉欣 赛义德 哈米德 阿米娜 法蒂玛 萨拉 努尔 玛丽亚姆 雅丝敏 萨米尔 扎伊德"),
        new("青铜市","铜匠坊 梯井街 织布棚",
            "夏尔马 帕特尔 辛格 古普塔 库马尔 拉奥 梅塔 乔希 沙阿 艾耶尔 德赛 卡普尔 雷迪 纳尔 维尔马 查特吉",
            "阿琼 普里亚 拉维 阿米特 维克拉姆 拉杰什 基兰 尼哈 迪帕 安妮塔 阿迪蒂 维杰 萨米尔 阿莎 米拉 罗希特"),
        new("松岭堡","松坡路 暖炕坊 哨塔街",
            "金 朴 李 崔 郑 姜 赵 尹 张 林 韩 吴 徐 申 权 黄 宋 柳",
            "敏俊 智妍 俊昊 书妍 恩智 东贤 志勋 秀彬 珉宇 智恩 瑞俊 允儿 贤宇 泰勋 佳恩 秀珍",true),
        new("金合欢营","鼓楼坪 蓄水池 集市口",
            "奥卡福 门萨 恩杜尔 姆旺吉 奥科耶 阿德巴约 奥乌苏 卡马拉 迪奥普 巴洛贡 恩乔罗格 基马尼 阿桑特 科内 凯塔 奥尼扬戈",
            "阿马尼 扎拉 科菲 阿玛 阿约 伊曼尼 夸梅 尼娅 贾巴里 阿达 恩迪迪 图马尼 巴拉卡 祖里 阿金 萨迪克")
    ];
    public static IReadOnlyList<string> SettlementNames {get;}=Array.AsReadOnly(Cultures.Select(c=>c.Town).ToArray());
    internal static bool MatchesCulture(int home,string name)=>home is >=0 and <12 && Cultures[home].Matches(name);
    static readonly string[] Jobs=["炊事员","拆解工","送水员","拾荒者"];
    static readonly string[] Traits=["爽快","谨慎","热心","寡言","好奇","节俭"];
    static readonly string[] Goals=["攒钱搬家","学修发电机","开一家饭铺","寻访旧友","照料家人","组建商队"];
    const int MaxLinks=8;

    Resident Person(int id)=>id is >=1 and <=Population?People[id-1]:throw new ArgumentOutOfRangeException(nameof(id));
    static string TownName(Resident p)=>Cultures[p.Home].Town;
    int District(Resident p)=>p.Id<=Neighbors.Length?0:(int)(unchecked((uint)(Seed+p.Id+p.Moves))%3);
    string Street(Resident p)=>Cultures[p.Home].Streets[District(p)];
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
        if(Version<4)StartSociety();
        else AssignNames(true);
        UpgradeLost();
    }

    void AssignNames(bool upgrading)
    {
        var initial=new Random(Seed);
        var random=new Random(Seed^0x5712);
        var names=new HashSet<string>(Neighbors.Select(n=>n.Name),StringComparer.Ordinal);
        foreach(var p in People)
        {
            // Replay only the three draws from Create to recover a migrant's original home in v4.
            int home=initial.Next(12);
            initial.Next(4);
            initial.Next(25,65);
            if(p.Id<=Neighbors.Length)p.Home=0;
            string name=p.Id<=Neighbors.Length?Neighbors[p.Id-1].Name:
                Cultures[p.Moves==0?p.Home:home].Name(random,names);
            if(upgrading && name!=p.Name)p.FormerName=p.Name;
            p.Name=name;
        }
    }

    void StartSociety()
    {
        AssignNames(false);
        var random=new Random(Seed^0x5712);
        foreach(var p in People)
        {
            p.Personality=Traits[random.Next(Traits.Length)];
            p.Goal=Goals[random.Next(Goals.Length)];
            p.Cash=random.Next(24,91);
            p.Workdays=p.Trades=p.Moves=0;
            p.Links=[];
            p.Memories=[];
        }
        // A street forms a ring. Each household also knows a market contact.
        foreach(var street in People.GroupBy(p=>p.Id<=Neighbors.Length?-1:p.Home*3+District(p)))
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
            if(a.Links.Count==MaxLinks)a.Links.Remove(a.Links.OrderBy(x=>x.Strength).First());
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
                p.Home=(p.Home+random.Next(1,Cultures.Length))%Cultures.Length;
                p.Moves++;
                var neighbor=People.FirstOrDefault(q=>q.Id>Neighbors.Length && q!=p && q.Home==p.Home && District(q)==District(p));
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
        if(People.Select(p=>p.Name).Distinct().Count()!=Population)
            throw new InvalidDataException("Duplicate names");
        foreach(var p in People)
        {
            if(string.IsNullOrWhiteSpace(p.Name) || p.Name.Length>MaxSource || p.FormerName?.Length>MaxSource || string.IsNullOrWhiteSpace(p.Personality) || string.IsNullOrWhiteSpace(p.Goal) ||
               p.Id<=Neighbors.Length && (p.Name!=Neighbors[p.Id-1].Name || Version>=5 && p.Home!=0) || p.Cash<0 || p.Workdays<0 || p.Trades<0 || p.Moves<0 ||
               p.Links==null || p.Links.Count is <1 or >MaxLinks ||
               p.Links.Any(b=>b==null || b.Id is <1 or >Population || b.Id==p.Id || b.Strength is <1 or >100) ||
               p.Links.Select(b=>b.Id).Distinct().Count()!=p.Links.Count)
                throw new InvalidDataException("Invalid profile");
        }
        ValidateNews();
    }
}
