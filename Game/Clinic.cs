using Godot;
using TinySweet;
using TinySweet.Sim;

public partial class Main
{
    void DrawBody()
    {
        R(46,119,773,681,Panel);
        T(84,180,"身体检查",30,TextColor,true);
        T(485,179,$"生命   {world.Raid.Health} / 100",21,Gold,true,290,HorizontalAlignment.Right);
        T(84,228,"选择需要处理的部位",18,Dim);
        string[] effects=["转动视角后需要稳枪","耐力上限下降","取用与装填变慢","取用与装填变慢","快跑消耗增加","快跑消耗增加"];
        for(int i=0;i<6;i++)
        {
            int index=i,y=265+82*i,n=world.Wounds[i];
            var box=new Rect2(83,y,698,71);
            DrawRect(box,new Color(i==limb?"2b4b4b":box.HasPoint(GetLocalMousePosition())?"31444c":"1d323a"));
            if(i==limb)R(83,y,4,71,Mint);
            T(108,y+43,World.Parts[i],21,TextColor,true);
            R(206,y+32,176,9,Ink);
            R(206,y+32,1.76f*(100-n),9,n==0?Mint:n<50?Gold:Coral);
            T(404,y+43,$"{100-n}%",18,n>0?Coral:Mint,true);
            T(508,y+43,n==0?"完好":effects[i],18,n>0?Gold:Dim);
            buttons.Add((box,()=>limb=index));
        }
        var supplies=world.Places.Keys.Where(n=>world.Items[n].Kind==Goods.Bandage && world.Carried(n)).OrderBy(world.Delay).ToArray();
        long use=supplies.Contains(chosen)?chosen:supplies.FirstOrDefault();
        R(840,119,714,290,Panel);
        T(879,180,$"现场处理   /   {World.Parts[limb]}",26,TextColor,true);
        T(880,226,$"随身绷带  × {supplies.Length}     每次减轻 35 点伤势，恢复 24 点生命",19,Dim);
        T(880,270,use==0?"没有随身绷带":$"{world.Label(world.Places[use].Parent)}   ·   #{use}   /   取用 {world.Delay(use):0.0} 秒",18,Gold,true);
        Chip(880,310,306,"包扎选定部位",()=>world.QueueUse(use,limb),true,world.Wounds[limb]>0 && use!=0 && world.Pending==null,57);
        Chip(1204,310,309,"取消取用",world.CancelUse,false,world.Pending!=null,57);
        R(840,429,714,371,Panel);
        T(880,489,"避难所服务",26,TextColor,true);
        bool home=!world.Raid.Active && weekLeft==0;
        bool can=home && !clock.Paused && world.Pending==null;
        T(880,535,!home?"回到避难所并结束快进后可用":clock.Paused?"请先继续计时":world.Pending!=null?"请先完成或取消取用":"免费休息减轻各处伤势，诊疗一次完全康复。",19,Dim);
        Chip(880,578,306,"休息 8 小时    /    免费",()=>{world.Rest(false);note="休息结束，各处伤势减轻 35 点";},true,can,62);
        Chip(1204,578,309,"诊疗 3 小时    /    20 券",()=>{world.Rest(true);note="治疗完成，伤势已恢复";},false,can && world.Credits>=20,62);
        Chip(880,660,306,"购买绷带    /    5 券",()=>{world.BuyBandage();note=world.Carried(world.NextId-1)?"绷带已放入随身物品":"空间不足，绷带已送到储物柜";},false,can && world.Credits>=5,62);
        Chip(1204,660,309,$"维修 {Math.Ceiling(90*world.HandFactor)} 分钟    /    +20 券",()=>{world.OddJob();note="零工完成，获得 20 券";},false,can,62);
        T(880,769,"顾客提供维修工具和材料。手臂受伤会延长工时。",17,Dim);
    }
    string KnownLocation(long id)=>world.KnownRoot(id) switch {
        0=>"下落不明",Gear.Shop=>"旧货商（已打听）",Gear.Scavenger=>"拾荒者（线索）",
        var root when Gear.OnFloor(root)=>world.Label(root)+"（上次）",
        var root=>world.Label(root)};
    void Retrieve(long id,bool quoted)
    {
        if(quoted && (!CanTrade || world.RedemptionPrice(id)==null))return;
        if(!quoted && !world.NearDrop(id) && world.KnownLoss(id)!=null)return;
        note=world.Recover(id)?"已取回原物":"请检查位置、收纳空间与代金券";
    }
    void DrawLost()
    {
        var roots=world.LostRoots();
        int last=Math.Max(0,(roots.Length-1)/7);
        lostPage=Math.Clamp(lostPage,0,last);
        R(46,119,910,681,Panel);R(976,119,578,681,Panel);
        T(80,176,"物品去向",27,TextColor,true);
        T(80,221,$"你在{world.Label(world.Site)}   X {world.PlayerX:0.0}    Z {world.PlayerZ:0.0}    /    地表标记为上次所见，靠近后核实",17,Dim);
        int y=249;
        if(roots.Length==0)T(80,321,"储物柜为空，暂无已获知去向的遗失物品。",21,Dim);
        foreach(long id in roots.Skip(lostPage*7).Take(7))
        {
            var loss=world.KnownLoss(id);
            var p=loss?.Last;
            bool floor=p!=null && Gear.OnFloor(p.Parent);
            string where=floor
                ?(loss!.Rough?world.Label(p!.Parent)+"（上次）":$"{world.Label(p!.Parent)}  X {p.FloorX:0.0}   Z {p.FloorZ:0.0}")
                :KnownLocation(id);
            bool shop=world.KnowsSale(id);
            int? price=world.RedemptionPrice(id);
            R(80,y,842,58,"20353d");
            T(96,y+36,$"{world.Label(id)}  #{id}",18,TextColor,true);
            T(318,y+36,Kg(id),17,Dim);
            T(445,y+(p==null?36:24),where,17,shop || floor || loss==null?Gold:Mint);
            if(p!=null)T(445,y+46,p.Since==0?"时间不详":$"上次线索 · {Stamp(p.Since)}",14,Dim);
            bool can=world.NearDrop(id) || loss==null && !world.Raid.Active || price!=null && CanTrade;
            bool ask=loss!=null && !shop && !can;
            string actionLabel=shop?(price==null?(world.Raid.Active?"回城赎回":"等待取用"):$"赎回  {price} 券"):ask?"打听此物":"取回";
            Chip(753,y+6,160,actionLabel,()=>{
                if(ask){inquiryItem=id;fieldTab=3;}
                else Retrieve(id,shop);
            },can,can || ask,46);
            y+=65;
        }
        Chip(80,724,136,"上一页",()=>lostPage--,false,lostPage>0);
        Chip(229,724,136,"下一页",()=>lostPage++,false,lostPage<last);
        T(405,755,$"{lostPage+1} / {last+1}",18,Dim);
        T(1012,176,"流转记录",27,TextColor,true);
        T(1012,221,"仅记录个人操作。未目击的流转请向街坊打听。",17,Dim);
        int row=0;
        foreach(string entry in world.History.Take(9))T(1012,284+row++*44,entry,17,row==1?Mint:Dim,false,516);
        Chip(1012,724,244,"查看个人手记",()=>fieldTab=6);
        Chip(1272,724,244,"前往居民打听",()=>fieldTab=3,true);
    }
    void DrawIncident()
    {
        R(0,0,1600,900,"071119e8");
        R(250,169,1100,563,Panel);R(250,169,1100,5,Gold);
        var (title,story)=world.Incident switch {
            Outcome.Friend=>("林岚赶到了","她认出了你的背包，把附近的装备也带了回来。"),
            Outcome.Stranger=>("陌生人伸出援手","有人把你扶上了返程的车。随身武器可能已被带走。"),
            Outcome.Captured when world.CaptureVariant==0=>("被困在岗亭","巡逻员扣下了你。用代金券或随身零件换路条，也可以等换岗。"),
            Outcome.Captured=>("临时扣留","仓库缺人搬货，守卫愿意用一班工换你离开。你也可以等待放行。"),
            _=>("独自醒来","车间里安静了下来。你能沿着旧管线慢慢回到南门。")};
        T(315,239,world.Label(world.Site)+"    /    脱险",20,Gold,true);
        T(315,313,title,43,TextColor,true);
        T(315,372,story,22);
        T(315,425,$"代金券  {world.Credits}     随身零件  {(world.PaymentPart==0?"无":"#"+world.PaymentPart)}     受伤部位  {world.Wounds.Count(x=>x>0)}",20,Dim);
        void Option(int x,int y,int width,RescueChoice c,string text)
        {
            int min=world.RescueMinutes(c);
            Chip(x,y,width,$"{text}   /   {min/60f:0.#} 小时",()=>{
                if(world.Resolve(c))ChangeMap($"已回到避难所。按 {Keys[Act.Panel]} 查看伤病和遗失物品。");
            },c==RescueChoice.Wait,world.Allowed(c),62);
        }
        bool held=world.Incident==Outcome.Captured;
        if(held)
        {
            Option(315,466,313,RescueChoice.Pay,"支付 25 券");
            Option(644,466,313,RescueChoice.Parts,"交出零件");
            Option(973,466,313,RescueChoice.Labor,"出工");
        }
        Option(315,548,971,RescueChoice.Wait,held?"免费等待放行":"返回避难所");
        T(315,674,noticeTime>0 && note.Contains("保存")?note:"回到避难所后可以免费休息。地面遗留物会随时间流转。",19,Dim);
    }
}
