using Godot;
using TinySweet;
using TinySweet.Sim;

public partial class Main
{
    int fieldTab,limb,lostPage;
    long chosen,opened;
    Vector2 fieldClick;
    bool turned;
    const string Ink="0b1920", Line="30454c", Coral="ff957e";
    static readonly long[] Mounts=[Gear.Head,Gear.Torso,Gear.Holster,Gear.Chest,Gear.Waist,Gear.Back];
    void ResetGear()
    {
        fieldTab=lostPage=0;
        ResetSocietyUi();
        opened=world.Worn(Gear.Back);
        limb=Array.IndexOf(world.Wounds,world.Wounds.Max());
        Pick(opened);
    }
    void Pick(long id)
    {
        chosen=id;
        turned=id>0 && world.Places[id].Turned;
    }
    bool FieldInput(InputEvent evt)
    {
        bool down=world.Incident!=Outcome.None;
        if(!down && !details)return false;
        if(evt is InputEventMouseButton {Pressed:true,ButtonIndex:MouseButton.Left} click)
        {
            fieldClick=click.Position;
            foreach(var b in buttons)
                if(b.Box.HasPoint(click.Position)){b.Click();break;}
            buttons.Clear();
            return true;
        }
        var key=Keys.Find(BindingMap.Code(evt));
        if(evt is InputEventKey {Pressed:true,Echo:false,Keycode:Key.Escape})return false;
        if(key==Act.Save || key==Act.Load)return false;
        if(down)return true;
        if(key==Act.Panel || key==Act.Pause)return false;
        if(key==Act.Reload && fieldTab==0)turned=!turned;
        if(evt is InputEventMouseButton {Pressed:true,ButtonIndex:MouseButton.Right})Pick(0);
        return true;
    }
    void Chip(int x,int y,int w,string label,Action action,bool active=false,bool enabled=true,int h=47,int size=18)
    {
        var bounds=new Rect2(x,y,w,h);
        bool hover=enabled && bounds.HasPoint(GetLocalMousePosition());
        R(x,y,w,h,!enabled?"1c2d33":active?(hover?"b9fde3":Mint):hover?"425f65":"283f47");
        T(x,y+h/2+size/3+1,label,size,!enabled?"789093":active?Ink:TextColor,true,w,HorizontalAlignment.Center);
        if(enabled)buttons.Add((bounds,action));
    }
    string Kg(long id)
    {
        int grams=world.KnownLoss(id)?.Weight??world.Grams(id);
        return grams==0?"重量不详":$"{grams/1000f:0.00} kg";
    }
    void DrawField()
    {
        if(!world.Carried(chosen))Pick(0);
        if(!world.Carried(opened))opened=world.Worn(Gear.Back);
        R(0,0,1600,900,"071219f5");
        R(46,44,6,42,Mint);
        T(66,76,"个人档案",28,TextColor,true);
        string[] names=["随身装备","伤病与康复","储物与失物","居民","市集","生活","手记"];
        int[] edges=[202,328,468,608,690,772,854,936];
        for(int i=0;i<names.Length;i++)
        {
            int tab=i;
            Chip(edges[i],41,edges[i+1]-edges[i]-6,names[i],()=>fieldTab=tab,i==fieldTab);
        }
        T(952,74,$"{world.Credits} 券",21,Gold,true);
        T(1068,74,$"第 {world.Day} 天   {world.Time/60:00}:{world.Time%60:00}",20,TextColor,true);
        Chip(1275,41,142,clock.Paused?"继续计时":weekLeft>0?"停止快进":"暂停时间",()=>ActionAt(0),clock.Paused);
        Chip(1429,41,125,"关闭  ×",()=>{details=false;SyncPointer();});
        switch(fieldTab)
        {
            case 0: DrawLoadout();break;
            case 1: DrawBody();break;
            case 2: DrawLost();break;
            case 3: DrawResidents();break;
            case 4: DrawMarket();break;
            case 5: DrawLife();break;
            case 6: DrawJournal();break;
        }
        R(46,823,1508,1,Line);
        string hint=fieldTab switch {
            0=>$"选中后点空格或容器放置    /    {Keys[Act.Reload]} 旋转    /    右键取消选择",
            3=>"点选街坊或居民查看档案与关系    /    在避难所未暂停时可快捷打听并写入手记",
            6=>"个人手记仅保留亲眼目击与已打听的消息快照    /    未打听前不剧透失物下落",
            _=>"外出时世界仍在运行，可暂停时间查看档案"};
        if(world.Pending is Access a)
        {
            string route=world.Label(a.Item);
            for(long at=world.Places[a.Item].Parent;at>0;at=world.Places[at].Parent)route=world.Label(at)+"  /  "+route;
            T(49,868,$"取用中   {route}    {a.Seconds:0.0} 秒"+(clock.Paused?"   ·   已暂停":""),20,Gold,true,760);
            Chip(825,838,140,"取消取用",world.CancelUse);
        }
        else T(49,868,noticeTime>0?note:hint,19,noticeTime>0?Gold:Dim,true,948);
        T(998,868,world.Raid.Active?$"生命 {world.Raid.Health}     水分 {world.Raid.Water:0}     体力 {world.Raid.Energy:0}":world.Town.Room?"07-B 宿舍":"第七避难所",19,scene.Danger && world.Raid.Active?Coral:Dim,true,328,HorizontalAlignment.Right);
        T(1343,868,clock.Paused?"时间暂停":$"时间流动  ×{clock.Speed}",19,clock.Paused?Gold:Mint,true,208,HorizontalAlignment.Right);
    }
    void MoveTo(Place p)
    {
        if(chosen==0)return;
        var reason=world.MoveGear(chosen,p);
        if(reason!=""){note=reason;return;}
        note=$"已放置  ·  {world.Label(chosen)}";
        Pick(0);
    }
    void GridView(long parent,int left,int top,int cell)
    {
        if(parent==0)return;
        var (cols,rows)=world.Grid(parent);
        for(int y=0;y<rows;y++) for(int x=0;x<cols;x++)
        {
            int px=left+x*cell,py=top+y*cell;
            var rect=new Rect2(px,py,cell,cell);
            var place=new Place(parent,x,y,turned);
            R(px,py,cell-3,cell-3,"20353d");
            if(rect.HasPoint(GetLocalMousePosition()) && chosen>0 && chosen!=parent)
            {
                var (w,h)=world.Size(chosen,turned);
                DrawRect(new Rect2(px,py,Math.Min(w,cols-x)*cell-3,Math.Min(h,rows-y)*cell-3),
                    new Color(world.Fit(chosen,place)==""?Mint:Coral),false,3);
            }
        }
        foreach(long id in world.Children(parent))
        {
            var p=world.Places[id];
            var (w,h)=world.Size(id,p.Turned);
            int x=left+p.X*cell,y=top+p.Y*cell;
            var bounds=new Rect2(x,y,w*cell-3,h*cell-3);
            bool over=bounds.HasPoint(GetLocalMousePosition());
            bool med=world.Items[id].Kind is Goods.Medkit or Goods.Bandage;
            string color=chosen==id?Mint:med?Coral:Gold;
            DrawRect(bounds,new Color(chosen==id?"245349":over?"39545a":med?"453337":"3c3b32"));
            DrawRect(bounds,new Color(color),false,chosen==id?3:1);
            int cx=x+w*cell/2,cy=y+h*cell/2;
            if(h*cell>=106 && (med || world.Items[id].Kind==Goods.Tools))
            {
                if(med){R(cx-20,cy-24,40,12,color);R(cx-6,cy-38,12,40,color);}
                else
                {
                    R(cx-22,cy-31,44,26,color);R(cx-11,cy-38,22,9,color);R(cx-21,cy-21,42,3,Ink);
                    R(cx-4,cy-23,8,9,Ink);
                }
                cy+=20;
            }
            string label=world.Label(id);
            if(w==1 && label.Length>2)label=world.Items[id].Kind switch {Goods.Meal=>"口粮",Goods.Driver=>"改锥",Goods.Water=>"水",_=>label[..2]};
            T(x,cy+6,label,cell<65?16:18,color,true,w*cell-3,HorizontalAlignment.Center);
            buttons.Add((bounds,()=>{if(world.Grid(id).W>0 && chosen>0 && chosen!=id && chosen!=parent && world.Free(chosen,id) is Place target)
                {
                    MoveTo(target);
                    return;
                }
                if(chosen==id && world.Grid(id).W>0)opened=id;
                Pick(id);}));
        }
        buttons.Add((new Rect2(left,top,cols*cell,rows*cell),()=>{
            var at=fieldClick-new Vector2(left,top);
            MoveTo(new(parent,(int)at.X/cell,(int)at.Y/cell,turned));
        }));
    }
    void DrawLoadout()
    {
        R(46,119,354,681,Panel);
        T(72,165,"穿戴栏",24,TextColor,true);
        T(221,163,"06  /  装备位",17,Dim,true,152,HorizontalAlignment.Right);
        for(int i=0;i<6;i++)
        {
            long slotId=Mounts[i],id=world.Worn(slotId);
            int y=192+i*79;
            var rect=new Rect2(66,y,314,71);
            bool active=id!=0 && chosen==id;
            DrawRect(rect,new Color(active?"285149":rect.HasPoint(GetLocalMousePosition())?"304750":"1d323a"));
            R(66,y,4,71,active?Mint:Line);
            T(84,y+42,world.Label(slotId),17,Dim,true);
            T(155,y+31,id==0?"空位":world.Label(id),19,active?Mint:TextColor,true);
            if(id>0)T(155,y+55,$"#{id}    ·    {Kg(id)}",15,Dim);
            if(id>0 && world.Grid(id).W>0)T(345,y+43,"›",25,Mint,true);
            buttons.Add((rect,()=>{
                if(id==0)MoveTo(new(slotId));
                else {Pick(id);if(world.Grid(id).W>0)opened=id;}
            }));
        }
        T(72,708,"实际负重",18,Dim,true);
        T(177,709,$"{world.LoadGrams/1000f:0.00} kg",23,Gold,true,191,HorizontalAlignment.Right);
        R(72,727,298,7,Line);R(72,727,298*Math.Min(1,world.LoadGrams/24000f),7,Gold);
        T(72,771,"达到 24 kg 后无法快跑",17,Dim);
        R(420,119,594,681,Panel);
        T(459,165,opened>0?$"{world.Label(opened)}   /   {Kg(opened)}":"未装备背包",22,TextColor,true);
        if(opened>0 && opened!=world.Worn(Gear.Back))Chip(807,135,164,"返回背包",()=>opened=world.Worn(Gear.Back),h:40);
        GridView(opened,459,198,74);
        T(459,690,"口袋   /   小件",18,Dim,true);
        GridView(Gear.Pocket,459,710,64);
        T(747,749,$"耐力  {world.Breath:0} / {world.StaminaCap:0}",19,Mint,true,224,HorizontalAlignment.Right);
        R(1034,119,520,307,Panel);
        T(1063,165,"快速取用",24,TextColor,true);
        T(1063,253,"胸挂",18,Dim,true);GridView(world.Worn(Gear.Chest),1170,190,63);
        T(1063,371,"腰带",18,Dim,true);GridView(world.Worn(Gear.Waist),1170,334,63);
        R(1034,444,520,356,Panel);
        if(chosen==0){T(1065,500,"选择一件物品查看详情",21,Dim);return;}
        long key=chosen;
        var spec=world.Describe(key);
        var (cols,rows)=world.Size(key,turned);
        T(1064,494,spec.Name,27,TextColor,true);
        T(1350,494,$"#{key}",19,Dim,true,172,HorizontalAlignment.Right);
        T(1064,540,$"{Kg(key)}     /     {cols} × {rows} 格     /     取用 {world.Delay(key):0.0} 秒",18,Dim,true);
        bool equip=spec.Mount!=0 && world.Worn(spec.Mount)!=key;
        bool container=spec.Columns>0;
        string description=key==1001?"林岚的互助口粮，前往餐桌交接":container?$"内部 {spec.Columns} × {spec.Rows} 格    ·    直接存放 {world.Children(key).Count()} 件":world.Label(world.Places[key].Parent)+"   /   "+(turned?"已旋转":"原始方向");
        T(1064,583,description,18,Gold);
        bool med=world.Items[key].Kind==Goods.Bandage;
        bool supply=world.Items[key].Kind is Goods.Stew or Goods.Water or Goods.Meal && key!=1001 && world.Raid.Active;
        Chip(1064,617,223,equip?"穿戴":container?"打开容器":med?"选择伤处":"取用",()=>{
            if(equip)MoveTo(new(spec.Mount));
            else if(container)opened=key;
            else if(med)fieldTab=1;
            else if(!world.QueueUse(key))note="正在取用另一件物品";
        },true,equip||container||med||supply,58);
        Chip(1299,617,223,$"旋转  {Keys[Act.Reload]}",()=>turned=!turned,false,spec.W!=spec.H,58);
        Chip(1064,691,223,"放到地上",()=>{world.Drop(key);note="已放下，靠近后可取回";},h:58);
        Chip(1299,691,223,"存入储物柜",()=>{world.Store(key);note="已存入避难所储物柜";},false,!world.Raid.Active,58);
    }
}
