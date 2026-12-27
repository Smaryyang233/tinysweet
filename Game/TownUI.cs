using Godot;
using TinySweet;
using TinySweet.Sim;

public partial class Main
{
    void OpenTown(int tab)
    {
        ResetGear();fieldTab=tab;details=true;buttons.Clear();SyncPointer();
    }
    void RoomChange()
    {
        if(!world.ToggleRoom()){note="请先落地并结束取用";return;}
        ChangeMap(world.Town.Room?$"欢迎回家。按 {Keys[Act.Use]} 查看生活页，走到门边可离开。":"已回到避难所大厅");
    }
    void Travel(bool garden)
    {
        if(!world.Grounded || world.Pending!=null){note="请先落地并结束取用";return;}
        if(!world.EnterFactory(garden))return;
        ChangeMap(garden?"已到废弃温室。搜集鲜蔬和水，从身后的绿色南门撤离。":"已到旧工厂。搜集黄色物资箱，返回身后的南门撤离。");
    }
    bool CanTrade=>!clock.Paused && !world.Raid.Active && weekLeft==0 && world.Pending==null;
    void Exchange(Deal deal,Goods item=Goods.Meal)
    {
        if(!CanTrade)return;
        string result=world.Trade(deal,item);
        if(result!=""){note=result;return;}
        var last=world.Town.Book.FirstOrDefault();
        note=deal==Deal.Sleep?"已休息到次日早上，昨夜收支见账本":last==null?"已完成":$"{last.Text}   ·   余额 {world.Credits} 券";
    }
    void DrawRoster()
    {
        R(55,372,1023,428,Panel);
        T(82,420,"街坊作息",24,TextColor,true);
        T(255,418,"本地时间   /   每日轮班",17,Dim);
        for(int i=0;i<World.Neighbors.Length;i++)
        {
            var who=World.Neighbors[i];
            int y=443+i*55;
            R(81,y,971,49,"1c3038");
            R(81,y,4,49,world.Working(i)?Mint:Gold);
            T(104,y+32,who.Name,20,TextColor,true);
            T(234,y+32,who.Job,18,Dim);
            T(410,y+32,$"{who.Start:00}:00   —   {who.End:00}:00",18,Dim);
            T(697,y+32,world.Routine(i),18,world.Working(i)?Mint:Gold,true);
        }
    }
    void DrawMarket()
    {
        var t=world.Town;
        bool can=CanTrade;
        R(46,119,1508,92,"1c3438");
        R(46,119,5,92,Gold);
        T(76,161,"市集告示",24,Gold,true);
        T(76,189,world.Absent?"病假调整":"今日营业",15,Dim);
        T(237,160,world.Bulletin,20,TextColor,true,1040);
        T(237,190,world.Raid.Active?"外出时只能查看行情":world.Pending!=null?"等待取用结束":!can?"请先继续计时或结束快进":$"随身    鲜蔬 ×{world.Have(Goods.Greens)}      水 ×{world.Have(Goods.Water)}      零件 ×{world.Have(Goods.Parts)}      炖菜 ×{world.Have(Goods.Stew)}     /     交易每次 5 分钟",17,Dim);
        Chip(1292,142,230,world.Time<480?"等到 08:00":world.Time<1020?"等到晚市 17:00":"等候 1 小时",()=>Exchange(Deal.Wait),false,can);
        R(46,229,466,571,Panel);
        T(73,275,"摊位进货",24,TextColor,true);
        T(329,273,"库存每日补货",16,Dim);
        void Buy(int y,string name,string vendor,int remaining,int price,bool open,Deal deal)
        {
            R(70,y,417,81,"1c3138");
            T(88,y+32,name,20,TextColor,true);
            T(214,y+32,$"余 {remaining}",16,Dim);
            T(88,y+62,vendor,16,Dim);
            Chip(327,y+16,144,!open?"休摊":remaining==0?"售罄":$"买入  {price} 券",()=>Exchange(deal),false,can && open && remaining>0);
        }
        Buy(299,"鲜蔬",world.Substitute?"程露代卖  08—15":"许禾  07—17",t.Greens,world.VegPrice,world.VegOpen,Deal.Greens);
        Buy(393,"机械零件","周衡  07—19",t.Parts,10,world.Working(2),Deal.Parts);
        Buy(487,"饮用水","陈叔  07—21",t.Water,4,world.Working(5),Deal.Water);
        T(74,618,"邻里委托",21,Gold,true);
        T(74,654,"帮许禾送菜   /   08:00 至 16:20",17,Dim);
        Chip(72,692,414,t.Assisted?"今日已帮忙": "跑腿 40 分钟    +8 券",()=>Exchange(Deal.Help),false,can && !t.Assisted && world.Working(1) && world.Working(3) && world.Time<=980,57);

        R(529,229,512,571,Panel);
        T(558,275,"林岚的厨房",24,TextColor,true);
        T(784,272,t.Stove?"炉具可用":"炉具故障",18,t.Stove?Mint:Coral,true,222,HorizontalAlignment.Right);
        T(558,323,"用一份机械零件修炉，修好后可借用。",17,Dim);
        Chip(557,343,455,t.Stove?"已修好":$"修炉  {world.WorkMinutes} 分钟    +28 券",()=>Exchange(Deal.Repair),!t.Stove,can && !t.Stove && world.Working(0),54);
        T(558,438,"鲜蔬 ×1  +  饮用水 ×1     →     炖菜 ×1",18,TextColor,true);
        Chip(557,458,455,"烹饪  35 分钟",()=>Exchange(Deal.Cook),t.Stove,can && t.Stove && world.Working(0),54);
        T(558,554,$"今日还收 {world.DinnerLimit-t.Dinner} 份    /    晚市每份 23 券",17,Dim);
        Chip(557,570,455,$"交付炖菜    +{world.DinnerPrice} 券",()=>Exchange(Deal.Dinner),false,can && world.Working(0) && t.Dinner<world.DinnerLimit,54);
        T(558,672,t.Fed?"已备好伙食，今晚只收 4 券床位费。":"留一份炖菜，今晚可省 8 券伙食费。",17,Dim);
        Chip(557,692,455,"留作伙食",()=>Exchange(Deal.Board),false,can && !t.Fed,57);

        R(1058,229,496,571,Panel);
        T(1086,275,"采购单",24,TextColor,true);
        bool veg=world.Wanted==Goods.Greens;
        T(1086,319,veg?"林岚收鲜蔬   /   07—21":world.Substitute?"程露收零件   /   15—18":"程露收零件   /   08—18",18,Gold,true);
        Chip(1086,342,439,$"交一份    +{world.Bid} 券    /    余 {world.LeftOrders} 单",()=>Exchange(Deal.Supply),true,can && world.LeftOrders>0,55);
        T(1086,449,"陈叔收货",22,TextColor,true);
        T(1294,447,$"还收 {8-t.BoughtBack} 件",17,Dim,true,220,HorizontalAlignment.Right);
        T(1086,482,"点选出售一件。工具箱须先清空。",17,Dim);
        int n=0;
        foreach(Goods k in World.SaleGoods)
        {
            int x=1086+(n%2)*224,y=509+(n/2)*79;
            int count=world.Have(k);
            Chip(x,y,214,$"{Gear.Info(k).Name} ×{count}   +{World.Salvage(k)}",()=>Exchange(Deal.Sell,k),false,
                can && count>0 && t.BoughtBack<8 && world.Working(5),63);
            n++;
        }
    }

    int bookPage;
    void DrawLife()
    {
        bool inside=world.Town.Room,home=!world.Raid.Active;
        var town=world.Town;
        R(46,119,653,681,Panel);
        T(78,177,inside?"07-B   /   我的房间":"07-B   /   个人宿舍",28,TextColor,true);
        T(78,220,$"储物柜   {world.Children(Gear.Stash).Count()} 件     ·     每晚床位 4 券，伙食 8 券",18,Dim);
        Chip(78,250,282,inside?"回到大厅":"进入房间",RoomChange,true,CanTrade,56);
        Chip(373,250,289,"打开储物柜",()=>fieldTab=2,false,home,56);
        Chip(78,321,584,"睡到明早 07:00    /    休养并结算今日开销",()=>Exchange(Deal.Sleep),false,CanTrade && inside,54);
        T(78,411,inside?"请先回大厅再出发。":"入住房间后可睡到明早。费用不足时由避难所补贴差额。",16,Dim);
        R(78,449,584,1,Line);
        T(78,501,"出发地点",24,TextColor,true);
        T(78,548,"旧工厂有巡逻员，适合搜零件和工具箱。",18,Dim);
        T(78,587,"废弃温室没有巡逻员，能找到鲜蔬和饮用水。",18,Dim);
        Chip(78,622,282,"04   旧工厂",()=>Travel(false),false,CanTrade && !inside,65);
        Chip(373,622,289,"05   废弃温室",()=>Travel(true),true,CanTrade && !inside,65);
        T(78,735,"南门撤离需 45 分钟，路费最多 4 券。",18,Gold);
        string next=!town.Stove?"炉具待修，可去工厂找零件。":
            world.Have(Goods.Stew)>0?"带着炖菜，17 时起可交晚市订单。":
            world.Absent && !world.Substitute?"菜摊休息，可去温室补货。":"温室有鲜蔬和水，可带回厨房做炖菜。";
        T(78,769,"下一趟  /  "+next,16,Dim);
        R(717,119,837,681,Panel);
        T(751,177,"收支账本",28,TextColor,true);
        T(1102,175,$"今日净收支  {world.TodayNet:+0;-0;0} 券",22,world.TodayNet<0?Coral:Mint,true,415,HorizontalAlignment.Right);
        T(751,225,$"今日起始  {town.Opening} 券     /     现有  {world.Credits} 券     /     累计救济  {town.Relief} 券",18,Dim);
        int pages=Math.Max(1,(town.Book.Count+7)/8);
        bookPage=Math.Clamp(bookPage,0,pages-1);
        if(town.Book.Count==0)T(751,313,"暂无收支。到市集接一单修炉活，或前往温室采集。",19,Dim);
        int row=0;
        foreach(var e in town.Book.Skip(8*bookPage).Take(8))
        {
            int y=257+row++*54;
            R(751,y,768,49,"1c3138");
            T(767,y+32,$"第{e.When/1440+1}天  {e.When/60%24:00}:{e.When%60:00}",16,Dim,true,154);
            T(919,y+32,e.Text,17,TextColor,false,320);
            if(e.Duration>0)T(1235,y+32,$"{e.Duration} 分",15,Dim,false,84,HorizontalAlignment.Right);
            T(1327,y+32,$"{e.Change:+0;-0;—}",18,e.Change<0?Coral:Mint,true,77,HorizontalAlignment.Right);
            T(1405,y+32,$"余 {e.Balance}",16,Dim,false,99,HorizontalAlignment.Right);
        }
        Chip(752,719,140,"较新",()=>bookPage--,false,bookPage>0);
        Chip(904,719,140,"较早",()=>bookPage++,false,bookPage+1<pages);
        T(1083,750,$"{bookPage+1} / {pages}    ·    最近 40 笔",17,Dim);
    }
}
