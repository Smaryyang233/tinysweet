namespace TinySweet.Sim;

public enum Deal { Greens, Water, Parts, Repair, Cook, Dinner, Supply, Sell, Help, Board, Sleep, Wait }
public record Entry(int When,string Text,int Change,int Balance,int Duration=0);
public sealed class Household
{
    public int Greens {get;set;}=5;
    public int Water {get;set;}=6;
    public int Parts {get;set;}=3;
    public bool Stove {get;set;}
    public bool Trusted {get;set;}
    public bool Assisted {get;set;}
    public bool Fed {get;set;}
    public int Dinner {get;set;}
    public int Delivered {get;set;}
    public int BoughtBack {get;set;}
    public int Relief {get;set;}
    public int Opening {get;set;}=35;
    public bool Room {get;set;}
    public List<Entry> Book {get;set;}=[];
}
public record Neighbor(string Name,string Job,int Start,int End);
public sealed partial class World
{
    public Household Town {get;set;}=new();
    public static readonly Neighbor[] Neighbors=[
        new("林岚","厨房摊主",7,21),new("许禾","菜贩",7,17),new("周衡","五金商",7,19),
        new("程露","跑腿员",8,18),new("沈青","医务员",6,20),new("陈叔","收货商",7,21)];
    public bool Absent=>Day%3==2;
    public bool Substitute=>Absent && Town.Trusted;
    public bool Working(int i)=>Time>=Neighbors[i].Start*60 && Time<Neighbors[i].End*60 && !(i==1 && Absent);
    public string Routine(int i)
    {
        if(i==1 && Absent)return "请病假 · 医疗站";
        if(!Working(i))return Time<360 || Time>=1320?"回房睡觉":"下班休息";
        return i switch {
            0=>Town.Stove?(Time>=1020?"晚市出餐":"厨房备餐"):"等待修炉",
            1=>"市集卖菜",2=>"供应零件",3 when Substitute && Time<900=>"代守菜摊",
            3=>"采购送货",4 when Absent=>"照料许禾",4=>"医疗站值班",_=>"市集收货"};
    }
    public string Bulletin=>!Absent?(Town.Trusted?"许禾与程露已约好，病假时由程露代卖。":"帮许禾送一次菜，能让程露熟悉她的摊位。"):
        Substitute?"许禾看病，程露代卖至 15 时。零件采购推迟到下午。":"许禾请病假，菜摊停业。厨房高价收鲜蔬，可去温室找货。";
    public bool VegOpen=>Working(1) || (Substitute && Working(3) && Time<900);
    public int VegPrice=>Substitute?7:5;
    public int DinnerLimit=>Absent && !Substitute?2:3+Day%2;
    public int DinnerPrice=>Time>=1020?23:18;
    public Goods Wanted=>Absent && !Substitute?Goods.Greens:Goods.Parts;
    public int Bid=>Wanted==Goods.Greens?18:15;
    public int LeftOrders=>Math.Max(0,(Absent && !Substitute?3:2)-Town.Delivered);
    public static readonly Goods[] SaleGoods=[Goods.Greens,Goods.Parts,Goods.Water,Goods.Meal,Goods.Tools,Goods.Stew];
    public static int Salvage(Goods k)=>k switch {
        Goods.Greens=>4,Goods.Parts=>8,Goods.Water=>3,Goods.Meal=>6,Goods.Tools=>14,Goods.Stew=>7,_=>0};
    public IEnumerable<long> Stock(Goods kind)=>Places.Keys.Where(id=>id!=1001 && Carried(id) && Items[id].Kind==kind && !Children(id).Any());
    public int Have(Goods k)=>Stock(k).Count();
    public int TodayNet=>Credits-Town.Opening;
    public void Record(string text,int amount=0,int duration=0)
    {
        Credits=checked(Credits+amount);
        Town.Book.Insert(0,new(Minutes,text,amount,Credits,duration));
        if(Town.Book.Count>40)Town.Book.RemoveAt(40);
    }
    void NewDay()
    {
        int fee=Town.Fed?4:12, paid=Math.Min(fee,Credits);
        Town.Relief+=fee-paid;
        Record($"第 {Day-1} 天结账 · "+(Town.Fed?"床位":"床位与伙食")+(paid<fee?$" · 救济 {fee-paid}":""),-paid);
        Town.Opening=Credits;
        Town.Fed=Town.Assisted=false;
        Town.Greens=5;Town.Parts=3;Town.Water=6;
        Town.Delivered=Town.Dinner=Town.BoughtBack=0;
        if(Day%3==1)Town.Stove=false;
        if(Absent)Record(Substitute?"许禾病假 · 程露代卖":"许禾病假 · 厨房加急收菜");
        PostMarket();
    }
    public bool ToggleRoom()
    {
        if(Raid.Active || Pending!=null || !Grounded)return false;
        Town.Room=!Town.Room;
        Relocate(Town.Room?1:6.7f);
        return true;
    }
    public int WorkMinutes=> (int)Math.Ceiling(60*HandFactor);
    public string Trade(Deal deal,Goods good=Goods.Meal)
    {
        if(Raid.Active || Pending!=null)return "请先回到住处或结束取用";
        const string closed="摊主已离岗，请查看居民作息";
        const string empty="今日已售罄";
        const string missing="随身材料不足，请检查背包或从柜中取出";
        string Buy(Goods kind,int cost)
        {
            if(Credits<cost)return "代金券不足，可接维修零工";
            long id=Issue(kind,0);
            if(!AutoPlace(id)){Items.Remove(id);NextId--;return "随身空间不足";}
            return "";
        }
        void Give(Goods kind,long where)=>RelocateItem(Stock(kind).First(),new(where));
        int change=0,minutes=5;
        string text,why;
        switch(deal)
        {
            case Deal.Greens:
                if(!VegOpen)return closed;
                if(Town.Greens==0)return empty;
                change=-VegPrice;
                if((why=Buy(Goods.Greens,-change))!="")return why;
                Town.Greens--;text="买入鲜蔬";break;
            case Deal.Parts:
                if(!Working(2))return closed;
                if(Town.Parts==0)return empty;
                if((why=Buy(Goods.Parts,10))!="")return why;
                change=-10;Town.Parts--;text="买入零件";break;
            case Deal.Water:
                if(!Working(5))return closed;
                if(Town.Water==0)return empty;
                if((why=Buy(Goods.Water,4))!="")return why;
                change=-4;Town.Water--;text="买入饮用水";break;
            case Deal.Repair:
                if(!Working(0) || Time+WorkMinutes>1260)return "修炉需在 21 时前完工";
                if(Town.Stove)return "炉具已修好";
                if(Have(Goods.Parts)==0)return missing;
                Give(Goods.Parts,Gear.Used);Town.Stove=true;
                text="为林岚修炉";change=28;minutes=WorkMinutes;break;
            case Deal.Cook:
                if(!Town.Stove)return "先交一份零件修好炉具";
                if(!Working(0) || Time+35>1260)return "厨房 07 至 21 时开放，需留出 35 分钟";
                if(Have(Goods.Greens)==0 || Have(Goods.Water)==0)return missing;
                Give(Goods.Greens,Gear.Used);Give(Goods.Water,Gear.Used);
                long batch=Issue(Goods.Stew,0);
                text="煮好一份炖菜";
                if(!AutoPlace(batch)){RelocateItem(batch,new(Gear.Stash));text+=" · 已入柜";}
                minutes=35;break;
            case Deal.Dinner:
                if(!Working(0))return closed;
                if(Town.Dinner>=DinnerLimit)return "今日餐单已满";
                if(Have(Goods.Stew)==0)return missing;
                Give(Goods.Stew,Gear.Sold);Town.Dinner++;
                text="交付炖菜";change=DinnerPrice;break;
            case Deal.Supply:
                if(Wanted==Goods.Parts && (!Working(3) || (Substitute && Time<900)))return "程露采购时间未到或已结束";
                if(Wanted==Goods.Greens && !Working(0))return closed;
                if(LeftOrders==0)return "今日采购单已满";
                if(Have(Wanted)==0)return missing;
                Give(Wanted,Gear.Sold);Town.Delivered++;
                text="交付"+Gear.Info(Wanted).Name;change=Bid;break;
            case Deal.Sell:
                if(!Working(5))return closed;
                if(Town.BoughtBack>=8)return "陈叔今天已收够 8 件";
                if(!SaleGoods.Contains(good) || Have(good)==0)return "没有可出售的散货，工具箱需先清空";
                Give(good,Gear.Sold);Town.BoughtBack++;
                change=Salvage(good);text="售出"+Gear.Info(good).Name;break;
            case Deal.Help:
                if(Town.Assisted || !Working(1) || !Working(3) || Time+40>1020)return "送菜委托每日一次，需在两人当班时完成";
                Town.Assisted=Town.Trusted=true;
                Connect(Person(2),Person(4),10);
                PostMarket();
                text="帮忙送菜 · 程露愿意代卖";change=8;minutes=40;break;
            case Deal.Board:
                if(Town.Fed)return "今天已有伙食";
                if(Have(Goods.Stew)==0)return missing;
                Give(Goods.Stew,Gear.Used);Town.Fed=true;text="留作今日伙食";minutes=10;break;
            case Deal.Sleep:
                if(!Town.Room)return "请先回房";
                minutes=1440-Time+420;
                text="睡到明早 07:00";break;
            case Deal.Wait:
                minutes=Time<480?480-Time:Time<1020?1020-Time:60;
                text="等候市集";break;
            default:return "无效操作";
        }
        if(deal is Deal.Greens or Deal.Water or Deal.Parts or Deal.Dinner or Deal.Sell or Deal.Supply)
        {
            Transfers++;
            Witness(Topic.Market,$"{text} · {change} 券");
        }
        Record(text,change,minutes);
        Advance(minutes);
        if(deal==Deal.Sleep)RecoverRest(false);
        return "";
    }

    void ValidateTown()
    {
        if(Town==null || (Town.Room && Raid.Active) || Town.Greens is <0 or >5 || Town.Parts is <0 or >3 ||
           Town.Water is <0 or >6 || Town.Dinner is <0 or >4 || Town.Delivered is <0 or >3 ||
           Town.BoughtBack is <0 or >8 || Town.Book==null || Town.Book.Count>40 || Town.Relief<0 || Town.Opening<0 ||
           Town.Book.Any(e=>e==null || e.Text==null || e.When>Minutes || e.Balance<0))
            throw new InvalidDataException("Invalid market");
    }
}
