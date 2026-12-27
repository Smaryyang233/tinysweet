using TinySweet;
using Godot;
using TinySweet.Sim;
using System.Diagnostics;
using System.Text.Json;

public partial class Main : Node2D
{
    private World world=World.Create();
    private Clock clock=new();
    private readonly Font font=new SystemFont{FontNames=["Microsoft YaHei UI","Microsoft YaHei","SimHei"]};
    private readonly Font bold=new SystemFont{FontNames=["Microsoft YaHei UI","Microsoft YaHei","SimHei"],FontWeight=700};
    private const string TextColor="f0f3e9", Dim="a3b9b9", Mint="84edc7", Gold="ffca80", Panel="14242a";
    private static readonly string[] Names=["睡眠","工作","交易","用餐","休息"];
    private static readonly string[] Colors=["87aeef",Mint,Gold,"f18b6f","ab9ee6"];
    private readonly Shelter scene=new();
    private bool details;
    private double noticeTime;
    private string locationNote="";
    private string note {get=>locationNote;set {locationNote=value;noticeTime=4;}}
    private string slot="";
    private readonly List<(Rect2 Box,Action Click)> buttons=[];
    private int weekLeft;
    private double phase;
    private string? bench;
    private int warmup=180;
    private readonly List<double> intervals=[];
    private readonly Stopwatch timer=new();
    private double previous;
    private string output="";
    private bool finished;

    public override void _Ready()
    {
        DisplayServer.WindowSetTitle("TinySweet   /   第七避难所     v0.5.0");
        Engine.MaxFps=60;
        slot=ProjectSettings.GlobalizePath("user://saves/world-v1.json");
        AddChild(scene);
        scene.UpdateScene(world,0,0,false);
        if(OS.GetCmdlineUserArgs().Contains("test-controls"))
        {
            RunControlTests();
            return;
        }

        foreach(string arg in OS.GetCmdlineUserArgs())
            if(arg is "week-test=off" or "week-test=on") bench=arg.Split('=')[1];
        GD.Print("TinySweet ready: "+(bench??"interactive"));
        if(bench==null)
        {
            ReadOptions();
            Keys.Read();
            GetWindow().FocusExited+=FocusLost;
            GetWindow().FocusEntered+=FocusGained;
            SwitchTo(Screen.Title);
        }
        else
        {
            screen=Screen.Game;
            output=Path.Combine(AppContext.BaseDirectory,"benchmarks");
            output=System.Environment.GetEnvironmentVariable("TINYSWEET_RESULTS")??output;
            Directory.CreateDirectory(output);
            File.WriteAllText(Path.Combine(output,bench+"-start.txt"),DateTime.UtcNow.ToString("O"));
            GetWindow().Size=new Vector2I(1920,1080);
            timer.Start();
        }
    }

    private void ActionAt(int index)
    {
        if(bench!=null) return;
        if(world.Raid.Active && index is 2 or 3 or 4) {note="外出期间按正常时间探索。";return;}
        if(index==0)
        {
            if(weekLeft>0) { weekLeft=0; clock.Paused=true; note="已停止快进。"; }
            else clock.Paused=!clock.Paused;
            if(clock.Paused)scene.ClearHeld();
        }
        else if(index is >=1 and <=3)
        {
            weekLeft=0; clock.Speed=index==1 ? 1 : index==2 ? 10 : 60; clock.Paused=false;
        }
        else if(index==4)
        {
            if(weekLeft==0) { weekLeft=World.Week; note=$"正在模拟七天，按 {Keys[Act.Pause]}可中止。"; }
        }
        else if(index==5 || index==6)
        {
            try
            {
                if(index==5) { Saves.Save(world,slot); note="已保存当前进度。"; }
                else
                {
                    world=Saves.Load(slot,out bool backup);
                    ResetGear();ResetSocietyUi(true);details=false;buttons.Clear();SyncPointer();
                    scene.EnterWorld();scene.UpdateScene(world,0,phase,false);
                    weekLeft=0; clock=new Clock{Paused=true}; phase=0;
                    note=backup?"主存档损坏，已恢复上一份备份。" :$"已读取进度，按 {Keys[Act.Pause]}继续。";
                }
            }
            catch(Exception e) when(SaveError(e))
            { note=index==5?"保存失败，请检查磁盘空间和权限。":"找不到可用存档，当前进度已保留。"; }
        }
        else if(index==7) Use();
    }

    public override void _Input(InputEvent evt)
    {
        if(bench!=null || !focused) return;
        if(screen!=Screen.Game) { MenuInput(evt);return; }
        if(Keys.Find(BindingMap.Released(evt)) is Act ended)
        {
            if(ended==Act.Aim)scene.Aim(false);
            if(ended==Act.Jump)scene.EndJump(world,LookEnabled && !clock.Paused && weekLeft==0);
        }
        if(FieldInput(evt))return;
        if(LookEnabled && evt is InputEventMouseMotion motion)
        {
            var movement=motion.ScreenRelative*(sensitivity*.01f)*(scene.Aiming?.48f:1f);
            if(invert) movement.Y=-movement.Y;
            scene.Orbit(movement);
            if(world.Raid.Active && movement.LengthSquared()>0)settle=world.Wounds[0]*.007f;
        }
        if(LookEnabled && evt is InputEventMouseButton {Pressed:true} wheel)
        {
            if(wheel.ButtonIndex==MouseButton.WheelUp) scene.Zoom(-.54f);
            if(wheel.ButtonIndex==MouseButton.WheelDown) scene.Zoom(.54f);
        }
        if(evt is InputEventKey {Pressed:true,Echo:false,Keycode:Key.Escape})
        {
            if(details){details=false;buttons.Clear();SyncPointer();}
            else SwitchTo(Screen.Pause);
            return;
        }
        if((!details || evt is InputEventKey) && Keys.Find(BindingMap.Code(evt)) is Act a)
        {
            if(a==Act.Panel) {ResetGear();details=!details;buttons.Clear();SyncPointer();return;}
            if(!details && a==Act.ResetView) scene.CenterView();
            if(!details && !clock.Paused && weekLeft==0 && a==Act.Jump) scene.StartJump(world);
            RaidAction(a);
            int index=a switch { Act.Pause=>0,Act.Normal=>1,Act.Fast=>2,Act.Faster=>3,Act.Week=>4,Act.Save=>5,Act.Load=>6,Act.Use=>7,_=>-1 };
            if(index>=0) ActionAt(index);
        }
    }

    public override void _Process(double delta)
    {
        if(finished) return;
        if(screen!=Screen.Game)
        {
            if(TitleScene) { titleTime+=delta; scene.TitleView(titleTime); }
            QueueRedraw();
            return;
        }
        if(world.Incident!=Outcome.None){QueueRedraw();return;}
        if(bench!=null)
        {
            if(warmup>0)
            {
                if(--warmup==15 && DisplayServer.GetName()!="headless")
                    GetViewport().GetTexture().GetImage()?.SavePng(Path.Combine(output,bench+".png"));
                previous=timer.Elapsed.TotalMilliseconds;
            }
            else
            {
                double now=timer.Elapsed.TotalMilliseconds;
                if(weekLeft>0 || world.Minutes>World.Start) intervals.Add(now-previous);
                else weekLeft=World.Week;
                previous=now;
                if(intervals.Count==World.Week/10) { Finish();return; }
                world.Advance(10); weekLeft-=10;
                phase+=delta;
            }
        }
        else if(weekLeft>0)
        {
            world.Advance(10); weekLeft-=10; phase+=delta;
            if(weekLeft==0) {clock.Paused=true;note=$"已推进七天。当前进度已暂停，可按 {Keys[Act.Save]} 保存。";}
        }
        else
        {
            if(!clock.Paused)
            {
                settle=Math.Max(0,settle-(float)delta);
                string used=world.AdvanceUse((float)delta*clock.Speed);
                if(used!="")note=used;
            }
            clock.Tick(world,delta);
            if(!clock.Paused) phase+=delta*Math.Min(3,clock.Speed);
        }
        world.InspectNearby();
        noticeTime-=delta;
        scene.UpdateScene(world,clock.Paused || weekLeft>0?0:(float)delta,phase,LookEnabled && !clock.Paused && weekLeft==0);
        if(world.Incident!=Outcome.None){details=false;buttons.Clear();SyncPointer();}
        QueueRedraw();
    }

    private void Finish()
    {
        finished=true;
        var path=Path.Combine(output,bench+".json");
        Saves.Save(world,path);
        var check=Saves.Load(path,out bool backup);
        if(backup || Saves.Digest(check)!=Saves.Digest(world) || world.Minutes!=World.Start+World.Week)
            throw new InvalidDataException();
        intervals.Sort();
        double P(double q)=>Math.Round(intervals[(int)Math.Ceiling(q*intervals.Count)-1],3);
        var report=new { bench, executable=System.Environment.ProcessPath,
            buildVersion=ProjectSettings.GetSetting("application/config/version").AsString(),
            resolution=GetWindow().Size.ToString(),gpu=RenderingServer.GetVideoAdapterName(),
            frames=intervals.Count, avg=Math.Round(intervals.Average(),3),p50=P(.50),p95=P(.95),max=P(1),
            bytes=new FileInfo(path).Length,digest=Saves.Digest(world),world.Minutes,world.Shifts,world.Transfers };
        File.WriteAllText(Path.Combine(output,bench+"-result.json"),JsonSerializer.Serialize(report));
        GetTree().Quit();
    }

    void R(float x,float y,float w,float h,string c)=>DrawRect(new Rect2(x,y,w,h),new Color(c));
    void T(float x,float y,string s,int size=21,string color=TextColor,bool strong=false,float width=-1,HorizontalAlignment align=HorizontalAlignment.Left)
        =>DrawString(strong?bold:font,new(x,y),s,align,width,size,new Color(color));
    void Button(int x,int y,int w,int h,string label,int action,bool active=false)
    {
        var box=new Rect2(x,y,w,h);
        bool hover=details && box.HasPoint(GetLocalMousePosition());
        R(x,y,w,h,active ? (hover?"b5f7dd":Mint) : hover?"365057":"20343b");
        T(x,y+h/2+7,label,20,active?"10252a":TextColor,true,w,HorizontalAlignment.Center);
        buttons.Add((box,()=>ActionAt(action)));
    }
    public override void _Draw()
    {
        buttons.Clear();
        if(screen!=Screen.Game) {DrawMenu();return;}
        if(world.Incident!=Outcome.None){DrawIncident();return;}
        if(details){DrawField();return;}
        bool fast=weekLeft>0;
        string status=fast?$"快进  {100-weekLeft*100/World.Week}%":clock.Paused?"已暂停":$"×{clock.Speed}";
        R(30,27,314,82,"0b171eea");
        R(30,27,5,82,Mint);
        T(55,65,world.Raid.Active?world.Label(world.Site):world.Town.Room?"个人宿舍":"第七避难所",27,TextColor,true);
        T(55,93,(world.Raid.Active?(world.Raid.Greenhouse?"05  /  ":"04  /  "):"B2  /  ")+scene.Location,18,Mint,true);
        T(254,65,"v0.5.0",18,Dim);
        R(1257,27,313,82,"0b171eea");
        T(1280,64,$"第 {world.Day:00} 天",21,TextColor,true);
        T(1280,91,status,18,Mint,true);
        T(1387,84,$"{world.Time/60:00}:{world.Time%60:00}",43,Gold,true,154,HorizontalAlignment.Right);
        T(233,93,$"{Engine.GetFramesPerSecond()} FPS",15,Dim);
        buttons.Add((new Rect2(30,27,314,82),()=>{details=false;SyncPointer();}));
        if(world.Raid.Active) DrawRaid();
        else if(!details)
        {
            R(30,123,314,43,"0b171ecb");
            T(48,152,world.Crouched?"下蹲中":!world.Grounded?"腾空中":world.Town.Room?$"{Keys[Act.Panel]}  生活 · 休息和储物":$"{Keys[Act.Panel]}  市集 / 居民 · 手记与生活",18,Gold,true);
        }
        int top=world.Raid.Active?269:173;
        R(30,top,314,68,"0b171edd");
        T(48,top+27,$"负重  {world.LoadGrams/1000f:0.00} kg     伤处  {world.Wounds.Count(n=>n>0)}",17,world.Injured?Gold:Dim,true);
        T(48,top+54,"耐力",17,Dim);
        R(104,top+43,216,8,"37484c");R(104,top+43,2.16f*world.Breath,8,Mint);
        if(world.Pending is Access use) T(485,700,$"取用 {world.Label(use.Item)}   {use.Seconds:0.0} 秒",22,Gold,true,630,HorizontalAlignment.Center);
        int meds=world.Places.Keys.Count(n=>world.Items[n].Kind==Goods.Bandage && world.Carried(n));
        R(30,706,358,94,"0b171ee5");
        T(49,743,$"{Keys[Act.Heal]}  包扎 ×{meds}      {Keys[Act.CancelUse]}  中止取用",18,world.Injured?Gold:Dim,true,320);
        T(49,780,world.Raid.Active?$"{Keys[Act.Weapon]}  {(world.Armed?"收枪":"拔枪")}          {Keys[Act.Consume]}  快速补给":$"{Keys[Act.Panel]}  查看装备与伤病",18,Mint,true,320);
        string prompt=Interaction();
        if(noticeTime>0 || prompt!="")
        {
            string msg=noticeTime>0?note:$"[ {Keys[Act.Use]} ]   {prompt}";
            float x=details?540:800;
            float w=bold.GetStringSize(msg,HorizontalAlignment.Left,-1,20).X+52;
            R(x-w/2,749,w,47,"0b171ee5");
            T(x-w/2,780,msg,20,Gold,true,w,HorizontalAlignment.Center);
            if(noticeTime<=0) buttons.Add((new Rect2(x-w/2,749,w,47),()=>ActionAt(7)));
        }
        R(0,820,1600,80,"09161ded");
        string k(Act act)=>Keys[act];
        T(32,853,$"{k(Act.Forward)} {k(Act.Left)} {k(Act.Back)} {k(Act.Right)}   移动     {k(Act.Run)}   快跑     {k(Act.Jump)}   跳跃 / 翻越     {k(Act.Crouch)}   下蹲     {k(Act.ResetView)}   视角复位",18,TextColor,true,817);
        T(32,879,$"{k(Act.Normal)} / {k(Act.Fast)} / {k(Act.Faster)}   时间倍率     {k(Act.Use)}   交互     {k(Act.Panel)}   装备与伤病     Esc   菜单",17,Dim,false,817);
        string time=fast?"中止":clock.Paused?"继续":"暂停";
        void Hint(int x,int w,Act act,string label,int action)
        {
            if(details) Button(x,836,w,48,$"{label}  {k(act)}",action,action==0 && clock.Paused&&!fast);
            else T(x,866,$"{k(act)}   {label}",18,Dim,true,w,HorizontalAlignment.Center);
        }
        Hint(868,166,Act.Pause,time,0);
        if(world.Raid.Active) T(1044,866,"外出中",18,Dim,true,185,HorizontalAlignment.Center);
        else Hint(1044,185,Act.Week,"推进七天",4);
        Hint(1239,154,Act.Save,"保存",5);
        Hint(1403,165,Act.Load,"读档",6);
    }

    private void DrawPanel()
    {
        R(1166,119,388,344,Panel);T(1190,162,"居民动态",23,TextColor,true);
        T(1400,161,"1,000 人",20,Mint,true,130,HorizontalAlignment.Right);
        var counts=new int[5];
        foreach(var p in world.People) counts[(int)p.State]++;
        float left=1190;
        for(int i=0;i<5;i++)
        {
            float w=340f*counts[i]/World.Population;
            if(w>0) R(left,186,w,12,Colors[i]);
            left+=w;
            int y=234+i*35; R(1190,y-13,12,12,Colors[i]);T(1214,y,Names[i],18,Dim);
            T(1404,y,$"{counts[i]:N0}",18,TextColor,true,126,HorizontalAlignment.Right);
        }
        R(1190,400,340,1,"30464c");T(1190,435,$"累计开工  {world.Shifts:N0}",16,Dim);
        T(1372,435,$"转手  {world.Transfers:N0}",16,Dim,false,158,HorizontalAlignment.Right);
        R(1166,481,388,319,Panel);T(1190,524,"林岚互助  ·  #001001",21,TextColor,true);
        R(1192,546,62,62,"243b3e"); R(1210,556,26,41,"c99258"); R(1207,555,32,6,"f7d39e");
        R(1207,591,32,5,"edcea0"); R(1210,567,26,19,"914a37");R(1217,573,12,6,"f3d69a");
        bool held=world.CanGift(1);
        T(1270,570,"应急口粮",20,TextColor,true);T(1270,599,held?"随身携带":KnownLocation(1001),17,Dim);
        T(1190,640,world.Contact?"已建立救援联系：遇险时可能":"靠近大厅餐桌旁的林岚，送出",16,Dim);
        T(1190,666,world.Contact?"带你与随身装备返回避难所。":"编号 1001 口粮建立救援联系。",16,Dim);
        if(world.Raid.Active) T(1190,722,"返回避难所后可与林岚交接",16,Dim);
        else if(!scene.NearLan) T(1190,722,"在林岚当班时靠近她交接口粮",16,Dim);
        else if(held || world.Contact) Chip(1190,694,340,held?"交给林岚":"取回口粮",()=>ActionAt(7),true,!clock.Paused && weekLeft==0,48);
        T(1190,776,$"世界物品总数    {world.Items.Count:N0} 件",16,Dim);
    }
}
