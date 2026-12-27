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
    int residentFilter,residentPage,journalFilter,journalPage,selectedResident=1;
    string lastReplyHead="",lastReplyBody="";
    long inquiryItem;
    static string Stamp(int minutes)=>$"第{minutes/1440+1}天 {minutes/60%24:00}:{minutes%60:00}";
    void ResetSocietyUi(bool full=false)
    {
        residentPage=journalPage=0;
        inquiryItem=0;
        lastReplyHead=lastReplyBody="";
        if(full)
        {
            residentFilter=journalFilter=bookPage=0;
            selectedResident=1;
        }
        else selectedResident=Math.Clamp(selectedResident,1,World.Population);
    }
    int[] FilteredResidents()
    {
        if(residentFilter==0)return Enumerable.Range(1,World.Neighbors.Length).ToArray();
        if(residentFilter==1)return Enumerable.Range(1,World.Population).ToArray();
        string target=World.SettlementNames[residentFilter-2];
        var ids=new List<int>(260);
        for(int id=1;id<=World.Population;id++)
            if(world.Profile(id).Settlement==target)ids.Add(id);
        return ids.ToArray();
    }
    JournalEntry[] FilteredJournal()=>journalFilter switch
    {
        1=>world.Journal.Where(n=>n.Topic==Topic.Lost).ToArray(),
        2=>world.Journal.Where(n=>n.Topic==Topic.Market).ToArray(),
        3=>world.Journal.Where(n=>n.Topic==Topic.Distant).ToArray(),
        _=>world.Journal.ToArray()
    };
    void AskResident(int id,Topic topic)
    {
        if(!CanTrade)return;
        long item=topic==Topic.Lost?inquiryItem:0;
        if(topic==Topic.Lost && !world.InquiryIds().Contains(item))return;
        var entry=world.Ask(id,topic,item,out bool added);
        string who=world.Profile(id).Name;
        string label=topic switch {Topic.Lost=>"失物线索",Topic.Market=>"市集动态",_=>"远方传闻"};
        if(entry==null)
        {
            lastReplyHead=$"{who}   ·   未闻{label}";
            lastReplyBody=$"暂时没有听说相关的{label}。";
            note=$"{who}：暂时没有听说相关的{label}。";
            return;
        }
        lastReplyHead=$"{entry.Source}   ·   转述   ·   发生 {Stamp(entry.Happened)}";
        lastReplyBody=entry.Text;
        note=added
            ?$"已写入手记 · {entry.Source}：{entry.Text}"
            :$"手记已有该条 · {entry.Source}：{entry.Text}";
    }
    void SyncJournalBulletin()
    {
        if(!CanTrade)return;
        var entry=world.SyncBulletin(out bool added);
        journalPage=0;
        lastReplyHead=$"市集公告   ·   已同步   ·   {Stamp(entry.Learned)}";
        lastReplyBody=entry.Text;
        note=added
            ?$"已同步市集公告：{entry.Text}"
            :"市集公告已是最新，手记中已有该条记录";
    }
    void DrawResidents()
    {
        selectedResident=Math.Clamp(selectedResident,1,World.Population);
        var list=FilteredResidents();
        int pages=Math.Max(1,(list.Length+7)/8);
        residentPage=Math.Clamp(residentPage,0,pages-1);
        R(46,119,532,681,Panel);
        T(70,160,"居民名录",24,TextColor,true);
        T(340,159,$"共 {list.Length:N0} 人",17,Mint,true,214,HorizontalAlignment.Right);
        void Filter(int filter)
        {
            residentFilter=filter;
            residentPage=0;
            var next=FilteredResidents();
            if(next.Length>0 && !next.Contains(selectedResident))selectedResident=next[0];
        }
        int towns=World.SettlementNames.Count,index=Math.Max(0,residentFilter-2);
        Chip(70,178,84,"街坊",()=>Filter(0),residentFilter==0,true,36,15);
        Chip(160,178,84,"全部",()=>Filter(1),residentFilter==1,true,36,15);
        Chip(250,178,42,"‹",()=>Filter(2+(index+towns-1)%towns),false,true,36);
        Chip(298,178,208,$"{World.SettlementNames[index]}   {index+1}/{towns}",()=>Filter(2+index),residentFilter>=2,true,36,15);
        Chip(512,178,42,"›",()=>Filter(2+(index+1)%towns),false,true,36);
        int rowY=228;
        foreach(int id in list.Skip(residentPage*8).Take(8))
        {
            var p=world.Profile(id);
            bool active=id==selectedResident;
            bool local=id<=World.Neighbors.Length;
            var box=new Rect2(70,rowY,484,54);
            bool hover=box.HasPoint(GetLocalMousePosition());
            R(70,rowY,484,54,active?"285149":hover?"2c434b":"1c3038");
            R(70,rowY,4,54,local?(world.Working(id-1)?Mint:Gold):Colors[(int)p.State]);
            T(88,rowY+24,p.Name,16,active?Mint:TextColor,true,178);
            T(270,rowY+24,p.Occupation,15,Dim,false,88);
            string st=local?world.Routine(id-1):Names[(int)p.State];
            T(330,rowY+24,st,15,local?(world.Working(id-1)?Mint:Gold):Colors[(int)p.State],true,210,HorizontalAlignment.Right);
            T(88,rowY+45,$"#{p.Id:0000}   ·   {p.Settlement} · {p.District}",14,Dim,false,284);
            string rightSub=local?$"{World.Neighbors[id-1].Start:00}:00—{World.Neighbors[id-1].End:00}:00":$"{p.Cash} 券";
            T(380,rowY+45,rightSub,14,Dim,false,160,HorizontalAlignment.Right);
            int targetId=id;
            buttons.Add((box,()=>{selectedResident=targetId;}));
            rowY+=60;
        }
        Chip(70,732,74,"« -10",()=>residentPage=Math.Max(0,residentPage-10),false,residentPage>0,44,15);
        Chip(150,732,86,"上一页",()=>residentPage--,false,residentPage>0,44,15);
        T(240,761,$"{residentPage+1} / {pages}",16,Dim,true,144,HorizontalAlignment.Center);
        Chip(388,732,86,"下一页",()=>residentPage++,false,residentPage+1<pages,44,15);
        Chip(480,732,74,"+10 »",()=>residentPage=Math.Min(pages-1,residentPage+10),false,residentPage+1<pages,44,15);

        R(594,119,556,681,Panel);
        var prof=world.Profile(selectedResident);
        var rels=world.Relations(selectedResident);
        bool isLocal=prof.Id<=World.Neighbors.Length;
        R(618,142,5,42,isLocal?Mint:Gold);
        T(636,174,prof.Name,20,TextColor,true,214);
        T(852,173,$"#{prof.Id:0000} · {prof.Occupation}",14,Dim,true,140);
        string statusText=isLocal?world.Routine(prof.Id-1):Names[(int)prof.State];
        T(994,173,statusText,14,isLocal?(world.Working(prof.Id-1)?Mint:Gold):Colors[(int)prof.State],true,132,HorizontalAlignment.Right);

        R(618,198,508,176,"1c3138");
        T(636,228,"聚落 / 街区",15,Dim);
        T(732,228,$"{prof.Settlement} · {prof.District}",17,TextColor,true,184);
        T(924,228,"现金",15,Dim);
        T(978,228,$"{prof.Cash} 券",18,Gold,true,130,HorizontalAlignment.Right);
        T(636,264,"性格",15,Dim);
        T(732,264,prof.Personality,17,Mint,true,120);
        T(856,264,"目标",15,Dim);
        T(912,264,prof.Goal,17,TextColor,true,196,HorizontalAlignment.Right);
        string shiftInfo=isLocal?$"班次  {World.Neighbors[prof.Id-1].Start:00}:00 — {World.Neighbors[prof.Id-1].End:00}:00":$"当前作息  {Names[(int)prof.State]}";
        T(636,300,shiftInfo,16,Dim,false,472);
        R(636,320,472,1,Line);
        T(636,352,$"出工  {prof.Workdays} 天      ·      交易  {prof.Trades} 次      ·      迁居  {prof.Moves} 次",16,Dim,false,472);

        T(618,412,"关系摘要",20,TextColor,true);
        T(860,411,$"熟人 {rels.Length} 位   ·   点击可跳转档案",15,Dim,false,266,HorizontalAlignment.Right);
        for(int r=0;r<Math.Min(6,rels.Length);r++)
        {
            int rx=618+(r%2)*260,ry=426+(r/2)*36;
            var rel=rels[r];
            var rbox=new Rect2(rx,ry,248,32);
            bool hover=rbox.HasPoint(GetLocalMousePosition());
            R(rx,ry,248,32,hover?"304a52":"1c3138");
            R(rx,ry,3,32,rel.Id<=World.Neighbors.Length?Mint:Gold);
            T(rx+8,ry+22,rel.Name,14,TextColor,true,146);
            R(rx+156,ry+13,42,6,Ink);
            R(rx+156,ry+13,.42f*rel.Strength,6,rel.Strength>=40?Mint:Gold);
            T(rx+198,ry+22,$"{rel.Strength}",15,Dim,true,40,HorizontalAlignment.Right);
            int target=rel.Id;
            buttons.Add((rbox,()=>{selectedResident=target;}));
        }

        R(618,544,508,1,Line);
        bool canAsk=CanTrade;
        var ids=world.InquiryIds();
        int selected=Array.IndexOf(ids,inquiryItem);
        if(selected<0 && ids.Length>0){selected=0;inquiryItem=ids[0];}
        if(ids.Length==0)inquiryItem=0;
        Chip(618,551,40,"‹",()=>inquiryItem=ids[(selected+ids.Length-1)%ids.Length],false,ids.Length>1,36);
        string targetLabel=inquiryItem==0?"暂无遗失编号":$"{world.Label(inquiryItem)} #{inquiryItem}   {selected+1}/{ids.Length}";
        T(664,575,targetLabel,16,Gold,true,236,HorizontalAlignment.Center);
        Chip(904,551,40,"›",()=>inquiryItem=ids[(selected+1)%ids.Length],false,ids.Length>1,36);
        string askHint=world.Raid.Active?"外出中不可打听":world.Pending!=null?"等待取用结束":!canAsk?"请先继续计时":"向此人打听";
        T(950,575,askHint,15,canAsk?Mint:Coral,true,176,HorizontalAlignment.Right);
        Chip(618,594,162,"打听选中失物",()=>AskResident(prof.Id,Topic.Lost),false,canAsk && inquiryItem!=0,48,17);
        Chip(791,594,162,"市集动态",()=>AskResident(prof.Id,Topic.Market),false,canAsk,48,17);
        Chip(964,594,162,"远方传闻",()=>AskResident(prof.Id,Topic.Distant),false,canAsk,48,17);
        R(618,654,508,68,"1c3138");
        if(lastReplyBody!="")
        {
            T(634,682,lastReplyHead,15,Mint,true,476);
            T(634,708,lastReplyBody,16,TextColor,false,476);
        }
        else
        {
            T(634,684,"点击上方主题即可打听，结果将即时写入个人手记。",16,Dim,false,476);
            T(634,709,"居民仅转述已知消息，未打听前不会剧透失物去向。",15,Dim,false,476);
        }
        Chip(618,732,248,$"打开个人手记  ({world.Journal.Count})",()=>fieldTab=6,true,true,44,16);
        Chip(878,732,248,"同步市集公告",SyncJournalBulletin,false,canAsk,44,16);

        DrawPanel();
    }
    void DrawJournal()
    {
        bool canSync=CanTrade;
        int total=world.Journal.Count;
        int witnessed=world.Journal.Count(n=>n.Evidence==Evidence.Witnessed);
        int reported=total-witnessed;
        int lostCount=world.Journal.Count(n=>n.Topic==Topic.Lost);
        int marketCount=world.Journal.Count(n=>n.Topic==Topic.Market);
        int distantCount=world.Journal.Count(n=>n.Topic==Topic.Distant);

        R(46,119,1508,92,"1c3438");
        R(46,119,5,92,Mint);
        T(76,161,"个人手记",24,Mint,true);
        T(76,189,"仅录目击与已打听",15,Dim);
        T(260,160,$"已记录 {total} 条     ·     亲眼目击 {witnessed} 条     ·     街坊转述 {reported} 条",20,TextColor,true,1000);
        string statusHint=world.Raid.Active?"外出期间仅可查阅已有手记，返回避难所后可同步市集公告"
            :world.Pending!=null?"等待取用结束"
            :!canSync?"请先继续计时或结束快进后再同步公告"
            :"未目击的失物下落不会自动写入，请前往「居民」页向街坊打听";
        T(260,190,statusHint,16,Dim,false,1000);
        Chip(1292,142,230,"同步市集公告",SyncJournalBulletin,true,canSync);

        R(46,229,1508,571,Panel);
        Chip(76,248,126,$"全部 ({total})",()=>{journalFilter=0;journalPage=0;},journalFilter==0,true,40,16);
        Chip(210,248,142,$"失物线索 ({lostCount})",()=>{journalFilter=1;journalPage=0;},journalFilter==1,true,40,16);
        Chip(360,248,142,$"市集动态 ({marketCount})",()=>{journalFilter=2;journalPage=0;},journalFilter==2,true,40,16);
        Chip(510,248,142,$"远方传闻 ({distantCount})",()=>{journalFilter=3;journalPage=0;},journalFilter==3,true,40,16);
        R(732,261,14,14,Mint);
        T(754,274,"亲眼目击",16,Mint,true);
        R(848,261,14,14,Gold);
        T(870,274,"街坊转述 / 公告",16,Gold,true);
        Chip(1344,248,180,"去居民页打听",()=>fieldTab=3,false,true,40,16);

        var items=FilteredJournal();
        int pages=Math.Max(1,(items.Length+5)/6);
        journalPage=Math.Clamp(journalPage,0,pages-1);
        if(items.Length==0)
        {
            T(76,356,total==0?"手记暂无记录。":"当前分类下暂无记录。",22,TextColor,true);
            T(76,398,"未目击的事件不会自动写入；可点右上角「同步市集公告」，或在「居民」页向街坊打听失物、市集与远方消息。",18,Dim);
        }
        int row=0;
        foreach(var e in items.Skip(journalPage*6).Take(6))
        {
            int y=304+row++*68;
            bool isWitnessed=e.Evidence==Evidence.Witnessed;
            string topicLabel=e.Topic switch {Topic.Lost=>"失物",Topic.Market=>"市集",_=>"远方"};
            string topicColor=e.Topic switch {Topic.Lost=>Coral,Topic.Market=>Gold,_=>"87aeef"};
            R(76,y,1448,60,"1c3138");
            R(76,y,5,60,isWitnessed?Mint:Gold);
            R(94,y+14,72,32,isWitnessed?"234d45":"4a3c24");
            T(94,y+36,isWitnessed?"目击":"转述",16,isWitnessed?Mint:Gold,true,72,HorizontalAlignment.Center);
            R(176,y+14,60,32,"14242a");
            T(176,y+36,topicLabel,15,topicColor,true,60,HorizontalAlignment.Center);
            T(250,y+26,e.Source,17,isWitnessed?Mint:Gold,true,172);
            T(250,y+49,e.ItemId>0?$"物品 #{e.ItemId}":isWitnessed?"亲历记录":"消息来源",14,Dim,false,172);
            T(432,y+37,e.Text,18,TextColor,true,710);
            T(1152,y+25,$"获知  {Stamp(e.Learned)}",15,isWitnessed?Mint:TextColor,true,356,HorizontalAlignment.Right);
            T(1152,y+49,e.Happened==e.Learned?"发生时间同上":$"发生  {Stamp(e.Happened)}",14,Dim,false,356,HorizontalAlignment.Right);
        }
        Chip(76,728,136,"较新",()=>journalPage--,false,journalPage>0);
        Chip(224,728,136,"较早",()=>journalPage++,false,journalPage+1<pages);
        T(382,759,$"{journalPage+1} / {pages}    ·    共 {items.Length} 条",18,Dim);
        T(954,759,"失物保留 64 条，市集和远方各 32 条，按获知顺序更新",16,Dim,false,570,HorizontalAlignment.Right);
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
