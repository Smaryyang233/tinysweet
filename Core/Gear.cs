namespace TinySweet.Sim;

public record Spec(string Name,int Grams,int W,int H,int Columns=0,int Rows=0,long Mount=0);
public record Place(long Parent,int X=0,int Y=0,bool Turned=false,float FloorX=0,float FloorZ=0,int Since=0);
public record Access(long Item,float Seconds,int Part);

public static class Gear
{
    public const long Pocket=-1, Chest=-2, Waist=-3, Holster=-4, Back=-5, Head=-6, Torso=-7,
        Stash=-8, Factory=-9, Home=-10, Scavenger=-11, Shop=-12, Used=-13, Lan=-14, Captor=-15, Greenhouse=-16, Room=-17, Sold=-18;
    public static readonly Spec[] Specs=[
        new("应急口粮",350,1,1),new("机械零件",950,2,1),new("饮用水",600,1,2),
        new("工具箱",800,3,2,3,3),new("帆布背包",1200,4,4,7,6,Back),
        new("战术胸挂",620,3,2,4,2,Chest),new("工具腰带",300,3,1,4,1,Waist),
        new("手枪",930,2,2,Mount:Holster),new("安全帽",560,2,2,Mount:Head),
        new("防护背心",2900,3,3,Mount:Torso),new("急救包",280,2,2,3,2),
        new("绷带",80,1,1),new("扳手",500,1,3),new("螺丝刀",300,1,2),
        new("鲜蔬",450,1,1),new("炖菜",700,1,1)];
    public static Spec Info(Goods k)=>Specs[(int)k];
    public static string Name(long root)=>root switch {
        Pocket=>"口袋",Chest=>"胸挂",Waist=>"腰带",Holster=>"枪套",Back=>"背包",Head=>"头部",Torso=>"躯干",
        Greenhouse=>"废弃温室",Room=>"我的房间",Sold=>"市集已收",Stash=>"储物柜",Factory=>"旧工厂",Home=>"避难所",Scavenger=>"拾荒者",Shop=>"旧货商",Used=>"已消耗",Lan=>"林岚",Captor=>"俘获者",_=>"容器"};
    public static int Owner(long root)=>root switch {
        Factory or Home or Greenhouse or Room=>-1,Sold=>6,Used=>-2,Stash=>-3,Lan=>1,Scavenger=>2,Shop=>3,Captor=>4,_=>0};
    public static bool OnBody(long root)=>root is >=Torso and <=Pocket;
    public static bool OnFloor(long root)=>root is Home or Factory or Greenhouse or Room;
}

public sealed partial class World
{
    // Each physical object has just one parent. Owner is an index of the current root for NPC transfers.
    public Dictionary<long,Place> Places {get;set;}=[];
    public bool WeaponDrawn {get;set;}=true;
    public bool Armed=>Raid.Active && WeaponDrawn && Worn(Gear.Holster)!=0;
    public string SwitchWeapon()
    {
        if(Worn(Gear.Holster)==0)
        {
            long gun=Places.Keys.FirstOrDefault(id=>Carried(id) && Items[id].Kind==Goods.Pistol);
            if(gun==0 || MoveGear(gun,new(Gear.Holster))!="")return "没有随身手枪";
            WeaponDrawn=true;
        }
        else WeaponDrawn=!WeaponDrawn;
        if(!WeaponDrawn)Raid.Reload=0;
        return WeaponDrawn?"已拔枪":"已收枪";
    }
    public string FirstAid()
    {
        if(Pending!=null)return "正在取用其他物品";
        if(!Injured)return "当前没有伤口";
        var id=Places.Keys.Where(n=>Items[n].Kind==Goods.Bandage && Carried(n)).OrderBy(Delay).FirstOrDefault();
        int part=Array.IndexOf(Wounds,Wounds.Max());
        return QueueUse(id,part)?$"正在包扎{Parts[part]}":"没有随身绷带";
    }
    public Access? Pending {get;set;}
    public List<string> History {get;set;}=[];
    public long Site=>Raid.Active?(Raid.Greenhouse?Gear.Greenhouse:Gear.Factory):Town.Room?Gear.Room:Gear.Home;
    public IEnumerable<long> Children(long parent)=>Places.Where(x=>x.Value.Parent==parent).Select(x=>x.Key);
    public long Worn(long mount)=>Children(mount).FirstOrDefault();
    public Spec Describe(long id)=>Gear.Info(Items[id].Kind);
    public string Label(long key)=>key<=0?Gear.Name(key):Describe(key).Name;
    public long Root(long id)
    {
        int left=Places.Count;
        while(id>0)
        {
            if(left--<=0 || !Places.TryGetValue(id,out var p) || p==null) throw new InvalidDataException("Cyclic or orphaned item");
            id=p.Parent;
        }
        return id;
    }
    public int Grams(long id)=>Describe(id).Grams+Children(id).Sum(Grams);
    public int LoadGrams=>Places.Keys.Where(id=>Gear.OnBody(Root(id))).Sum(id=>Describe(id).Grams);
    public bool Carried(long id)=>Places.ContainsKey(id) && Gear.OnBody(Root(id));
    public bool CanGift(int to)=>Places.TryGetValue(1001,out var p) && (to==1?Carried(1001):p.Parent==Gear.Lan);
    public (int W,int H) Grid(long parent)=>parent switch {
        Gear.Pocket=>(4,1),>0=>(Describe(parent).Columns,Describe(parent).Rows),_=>(0,0)};
    public (int W,int H) Size(long id,bool turn)
    {
        var d=Describe(id);
        return turn?(d.H,d.W):(d.W,d.H);
    }
    bool InTree(long id,long ancestor)
    {
        while(id>0)
        {
            if(id==ancestor)return true;
            id=Places[id].Parent;
        }
        return false;
    }
    public string Fit(long id,Place p)
    {
        if(!Items.TryGetValue(id,out var item))return "找不到物品";
        var d=Describe(id);
        if(p.Parent is >=Gear.Torso and <=Gear.Chest)
        {
            if(d.Mount!=p.Parent)return "装备与栏位不匹配";
            return Children(p.Parent).Any(n=>n!=id)?"栏位已占用":"";
        }
        if(p.Parent>0 && (!Places.ContainsKey(p.Parent) || InTree(p.Parent,id)))return "不能把容器套进自身";
        var (cols,rows)=Grid(p.Parent);
        var (w,h)=Size(id,p.Turned);
        if(p.X<0 || p.Y<0 || w>cols || h>rows || p.X>cols-w || p.Y>rows-h)return "超出格子范围";
        if(p.Parent==Gear.Pocket && item.Kind is not (Goods.Greens or Goods.Stew or Goods.Meal or Goods.Bandage or Goods.Driver or Goods.Parts)) return "口袋只放小件";
        if(p.Parent>0)
        {
            bool allowed=Items[p.Parent].Kind switch {
                Goods.Pack=>item.Kind!=Goods.Pack,
                Goods.Rig=>item.Kind is Goods.Stew or Goods.Greens or Goods.Meal or Goods.Bandage or Goods.Water or Goods.Medkit or Goods.Parts or Goods.Driver,
                Goods.Belt=>item.Kind is Goods.Wrench or Goods.Driver or Goods.Bandage or Goods.Parts,
                Goods.Medkit=>item.Kind==Goods.Bandage,
                Goods.Tools=>item.Kind is Goods.Parts or Goods.Wrench or Goods.Driver,
                _=>false};
            if(!allowed)return "容器不接受这类物品";
        }
        foreach(var other in Children(p.Parent))
        {
            if(other==id)continue;
            var q=Places[other];var (a,b)=Size(other,q.Turned);
            if(p.X<q.X+a && q.X<p.X+w && p.Y<q.Y+b && q.Y<p.Y+h)return "已有物品占用";
        }
        return "";
    }
    public Place? Free(long id,long parent)
    {
        var (w,h)=Grid(parent);
        for(int y=0;y<h;y++)for(int x=0;x<w;x++)for(int t=0;t<=1;t++)
        {
            Place p=new(parent,x,y,t==1);
            if(Fit(id,p)=="")return p;
        }
        return null;
    }
    void Log(string text)
    {
        History.Insert(0,$"第{Day}天 {Time/60:00}:{Time%60:00}  {text}");
        if(History.Count>20)History.RemoveAt(20);
    }
    void RelocateItem(long id,Place place)
    {
        if(Pending!=null && InTree(Pending.Item,id)) Pending=null;
        if(Places.TryGetValue(id,out var previous) && previous.Parent==Gear.Holster && place.Parent!=Gear.Holster)
            Raid.Reload=0;
        if(place.Parent==Gear.Holster)WeaponDrawn=true;
        Places[id]=place;
        int owner=Gear.Owner(Root(id));
        void SetOwner(long n)
        {
            Items[n]=Items[n] with{Owner=owner};
            foreach(var child in Children(n))SetOwner(child);
        }
        SetOwner(id);
    }
    bool AutoPlace(long id)
    {
        var mount=Describe(id).Mount;
        if(mount!=0 && Worn(mount)==0){RelocateItem(id,new(mount));return true;}
        foreach(long parent in new[]{Worn(Gear.Back),Worn(Gear.Chest),Gear.Pocket,Worn(Gear.Waist)})
        {
            if(parent!=0 && Free(id,parent) is Place p){RelocateItem(id,p);return true;}
        }
        return false;
    }
    public string MoveGear(long id,Place place)
    {
        if(!Carried(id) || (place.Parent>0 && !Carried(place.Parent)))return "物品不在身上";
        var reason=Fit(id,place);
        if(reason!="")return reason;
        RelocateItem(id,place);
        return "";
    }
    public bool Store(long id)
    {
        if(Raid.Active || !Carried(id))return false;
        RelocateItem(id,new(Gear.Stash));
        return true;
    }
    public bool NearDrop(long id)
    {
        if(!Places.TryGetValue(id,out var p) || p.Parent!=Site)return false;
        float x=PlayerX-p.FloorX,z=PlayerZ-p.FloorZ;
        return x*x+z*z<=4;
    }
    public bool Drop(long id)
    {
        if(!Carried(id))return false;
        RelocateItem(id,new(Site,FloorX:PlayerX,FloorZ:PlayerZ,Since:Minutes));
        BeginLoss(id,Places[id]);
        Log($"放下 {Label(id)} #{id} · {Label(Site)}");
        return true;
    }
    public bool Recover(long id)
    {
        if(!Places.TryGetValue(id,out var p))return false;
        int cost=0;
        if(p.Parent==Gear.Shop)
        {
            if(RedemptionPrice(id) is not int price)return false;
            cost=price;
        }
        else if(!NearDrop(id) && (Raid.Active || p.Parent!=Gear.Stash))return false;
        if(Credits<cost || !AutoPlace(id))return false;
        if(cost>0)Record("赎回"+Label(id),-cost);
        if(KnownLoss(id) is Loss l)
        {
            CloseLoss(id);
            if(Incident==Outcome.None)
                Witness(Topic.Lost,$"在{Label(p.Parent)}取回 {Label(id)} #{id}",id,LostEvent.Recovered,l.Round);
        }
        Log($"取回 {Label(id)} #{id}");
        return true;
    }
    public void ProcessLostGoods()
    {
        foreach(var (id,p) in Places.ToArray())
        {
            if(p.Parent is Gear.Factory or Gear.Greenhouse && Minutes-p.Since>=360 && !NearDrop(id))
            {
                long take=id;
                if(Items[id].Kind==Goods.Pack)
                {
                    long kit=Children(id).FirstOrDefault(n=>Items[n].Kind==Goods.Medkit);
                    if(kit!=0){take=kit; Places[id]=p with{Since=Minutes};}
                }
                RelocateItem(take,new(Gear.Scavenger,Since:Minutes));
                float x=PlayerX-p.FloorX,z=PlayerZ-p.FloorZ;
                LostTransfer(take,false,Incident==Outcome.None && Site==p.Parent && x*x+z*z<=25);
            }
            if(p.Parent==Gear.Scavenger && Minutes-p.Since>=360)
            {
                RelocateItem(id,new(Gear.Shop,Since:Minutes));
                LostTransfer(id,true);
            }
        }
    }
    public bool Pickup(int index)
    {
        if(!Raid.Active || index<0 || index>=6 || Raid.Has(index))return false;
        long id=Issue(Raid.Contents[index],0);
        if(!AutoPlace(id)){Items.Remove(id);NextId--;return false;}
        Raid.Collected|=1<<index;
        Raid.Loot[index]=id;
        return true;
    }
    public int Gathered=>Raid.Loot.Count(Carried);
    public float Delay(long id)
    {
        float duration=.2f;
        for(long at=Places[id].Parent;at>0;at=Places[at].Parent)
            duration+=Items[at].Kind switch {Goods.Pack=>1.65f,Goods.Belt=>.18f,Goods.Rig=>.1f,_=>.95f};
        return duration*HandFactor;
    }
    public bool QueueUse(long id,int part=-1)
    {
        if(id==1001 || Incident!=Outcome.None || !Carried(id) || Pending!=null || part is < -1 or >5)return false;
        var k=Items[id].Kind;
        if(k==Goods.Bandage && (part<0 || Wounds[part]==0))return false;
        if(k is Goods.Stew or Goods.Water or Goods.Meal && !Raid.Active)return false;
        if(k is not (Goods.Stew or Goods.Water or Goods.Meal or Goods.Bandage))return false;
        Pending=new(id,Delay(id),part);
        return true;
    }
    public void CancelUse()=>Pending=null;
    public string AdvanceUse(float seconds)
    {
        if(Pending is not Access a || seconds<=0)return "";
        if(!Carried(a.Item)){Pending=null;return "物品已离开身边";}
        if(a.Seconds>seconds){Pending=a with{Seconds=a.Seconds-seconds};return "";}
        Pending=null;
        switch(Items[a.Item].Kind)
        {
            case Goods.Bandage:
                if(Wounds[a.Part]==0)return "该部位已康复";
                Wounds[a.Part]=Math.Max(0,Wounds[a.Part]-35);
                Raid.Health=Math.Min(100,Raid.Health+24);
                break;
            case Goods.Stew: Raid.Energy=100;break;
            case Goods.Meal: Raid.Energy=Math.Min(100,Raid.Energy+50);break;
            case Goods.Water: Raid.Water=Math.Min(100,Raid.Water+50);break;
        }
        RelocateItem(a.Item,new(Gear.Used));
        return $"已使用{Label(a.Item)}";
    }

    void Outfit()
    {
        foreach(var (id,item) in Items.Where(x=>x.Key>1001 && x.Value.Owner==0).ToArray())RelocateItem(id,new(Gear.Stash));
        if(Items[1001].Owner==0)RelocateItem(1001,new(Gear.Pocket));
        else if(Items[1001].Owner==1)RelocateItem(1001,new(Gear.Lan));
        long Add(Goods k,long parent,int x=0,int y=0)
        {
            long id=Issue(k,0);RelocateItem(id,new(parent,x,y));return id;
        }
        var bag=Add(Goods.Pack,Gear.Back);
        var rig=Add(Goods.Rig,Gear.Chest);
        Add(Goods.Belt,Gear.Waist);Add(Goods.Pistol,Gear.Holster);
        Add(Goods.Helmet,Gear.Head);Add(Goods.Armor,Gear.Torso);
        var box=Add(Goods.Tools,bag);
        Add(Goods.Wrench,box);Add(Goods.Driver,box,1);
        var kit=Add(Goods.Medkit,bag,4,0);
        Add(Goods.Bandage,kit);Add(Goods.Bandage,kit,1);Add(Goods.Bandage,rig);
    }
    public void Upgrade()
    {
        if(Version!=1)return;
        if(Places==null || Places.Count!=0 || Raid==null)throw new InvalidDataException("Invalid v1 save");
        Raid.Validate();
        ValidateItems();
        long needed=13L+(Raid.Active?Enumerable.Range(0,Raid.Contents.Length).Count(Raid.Packed):0);
        if(NextId>long.MaxValue-needed)throw new InvalidDataException("NextId overflow");
        Version=2;
        Outfit();
        if(Raid.Active)
            for(int i=0;i<Raid.Contents.Length;i++)
                if(Raid.Packed(i))
                {
                    Raid.Collected&=~(1<<i);
                    if(!Pickup(i))throw new InvalidDataException("Legacy cargo overflow");
                }
    }
    void ValidateGear(int version)
    {
        if(Breath is <0 or >100 || Hits<0 || (Incident!=Outcome.None && (!Raid.Active || Raid.Health!=0 || Pending!=null)) ||
           Places==null || !Places.ContainsKey(1001) || Wounds==null || Wounds.Length!=6 || Wounds.Any(n=>n<0||n>100) || Credits<0 ||
           History==null || History.Count>20 || History.Any(string.IsNullOrWhiteSpace) || !Enum.IsDefined(typeof(Outcome),Incident) || Raid.Loot==null || Raid.Loot.Length!=6 ||
           Raid.Loot.Any(id=>id!=0&&!Places.ContainsKey(id)) || Raid.Loot.Where(i=>i!=0).Distinct().Count()!=Raid.Loot.Count(i=>i!=0))
            throw new InvalidDataException("Invalid loadout");
        if(Places.Values.Any(p=>p==null) || Items.Keys.Any(id=>id>=1001 && !Places.ContainsKey(id) && Items[id].Owner<0))
            throw new InvalidDataException("Missing item placement");
        for(int i=0;i<Raid.Loot.Length;i++)
        {
            long id=Raid.Loot[i];
            if(id!=0 && (!Raid.Has(i) || Raid.Contents.Length!=6 || !Items.ContainsKey(id) || Items[id].Kind!=Raid.Contents[i]) ||
               Raid.Active && Raid.Packed(i) && id==0)throw new InvalidDataException("Lost cache identity");
        }
        foreach(var (id,p) in Places)
        {
            if(p==null || id<1001 || !Items.TryGetValue(id,out var it) || it.Owner!=Gear.Owner(Root(id)) ||
               p.Parent<Gear.Sold || p.Parent==0 || (p.Parent>=Gear.Torso && Fit(id,p)!=""))
                throw new InvalidDataException("Invalid item placement");
            if(p.Parent is Gear.Scavenger or Gear.Shop)
            {
                bool legacyZero=version<5 && p.Since==0;
                if(!legacyZero && (p.Since<Start || p.Since>Minutes))
                    throw new InvalidDataException("Invalid item timestamp");
            }
            else if(Gear.OnFloor(p.Parent) && (p.Since<0 || p.Since>Minutes))
                throw new InvalidDataException("Invalid floor timestamp");
        }
        if(Pending is Access a && (!Carried(a.Item) || a.Seconds<=0 || a.Part is <-1 or >5 ||
           (Items[a.Item].Kind==Goods.Bandage && a.Part<0) || a.Item==1001 ||
           Items[a.Item].Kind is not (Goods.Stew or Goods.Meal or Goods.Water or Goods.Bandage)))throw new InvalidDataException("Invalid use");
    }
}
