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
        DisplayServer.WindowSetTitle("TinySweet   /   第七避难所     v0.1");
        Engine.MaxFps=60;
        slot=ProjectSettings.GlobalizePath("user://saves/world-v1.json");
        AddChild(scene);
        scene.UpdateScene(world,0,0,false);
        if(OS.GetCmdlineUserArgs().Contains("test-controls"))
        {
            slot=Path.Combine(Path.GetTempPath(),"TinySweet-"+Guid.NewGuid()+".json");
            try
            {
                void Press(Key key)=>_Input(new InputEventKey {Pressed=true,Keycode=key});
                Press(Key.Space);
                if(!clock.Paused) throw new InvalidOperationException("pause");
                Press(Key.Key3);
                if(clock.Paused || clock.Speed!=60) throw new InvalidOperationException("speed");
                for(int i=0;i<100;i++) scene.UpdateScene(world,.05f,0,true,Vector2.Up);
                if(world.PlayerZ is < -7.47f or > -7.15f) throw new InvalidOperationException("vault collision");
                Press(Key.E);
                if(world.Items[1001].Owner!=0) throw new InvalidOperationException("interaction distance");
                scene.Orbit(new Vector2(314.16f,100));
                scene.Zoom(-2);
                scene.UpdateScene(world,.05f,0,true,Vector2.Up);
                if(world.PlayerX<=0) throw new InvalidOperationException("camera-relative movement");
                Press(Key.R);
                world.PlayerX=.15f;
                world.PlayerZ=1.8f;
                scene.UpdateScene(world,0,0,false);
                Press(Key.E);
                if(world.Items[1001].Owner!=1) throw new InvalidOperationException("handoff");
                Press(Key.F5);
                world.PlayerZ=2.15f;
                Press(Key.E);
                if(world.Items[1001].Owner!=0) throw new InvalidOperationException("return");
                Press(Key.F7);
                if(weekLeft!=World.Week) throw new InvalidOperationException("advance");
                Press(Key.F9);
                if(!clock.Paused || weekLeft!=0 || world.Items[1001].Owner!=1 || world.PlayerZ!=1.8f) throw new InvalidOperationException("load");
                GD.Print("PASS controls and save slot");
                GetTree().Quit();
            }
            catch(Exception e) { GD.PrintErr(e.ToString()); GetTree().Quit(1); }
            finally { File.Delete(slot); }
            return;
        }

        foreach(string arg in OS.GetCmdlineUserArgs())
            if(arg is "week-test=off" or "week-test=on") bench=arg.Split('=')[1];
        GD.Print("TinySweet ready: "+(bench??"interactive"));
        if(bench!=null)
        {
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
        if(index==0)
        {
            if(weekLeft>0) { weekLeft=0; clock.Paused=true; note="已停止快进。"; }
            else clock.Paused=!clock.Paused;
        }
        else if(index is >=1 and <=3)
        {
            weekLeft=0; clock.Speed=index==1 ? 1 : index==2 ? 10 : 60; clock.Paused=false;
        }
        else if(index==4)
        {
            if(weekLeft==0) { weekLeft=World.Week; note="正在模拟七天，按空格可中止。"; }
        }
        else if(index==5 || index==6)
        {
            try
            {
                if(index==5) { Saves.Save(world,slot); note="已保存当前进度。"; }
                else
                {
                    world=Saves.Load(slot,out bool backup);
                    weekLeft=0; clock=new Clock{Paused=true}; phase=0;
                    note=backup?"主存档损坏，已恢复上一份备份。":"已读取进度，按空格继续。";
                }
            }
            catch(Exception e) when(e is IOException or InvalidDataException or UnauthorizedAccessException)
            { note=index==5?"保存失败，请检查磁盘空间和权限。":"找不到可用存档，当前进度已保留。"; }
        }
        else if(index==7)
        {
            if(!scene.NearLan){ note="靠近中央圆环西侧的林岚，再按 E。";return; }
            int owner=world.Items[1001].Owner;
            if(world.Transfer(1001,owner,owner==0?1:0)) note=owner==0?"林岚收下了你的口粮。":"林岚把口粮还给了你。";
        }
    }

    public override void _Input(InputEvent evt)
    {
        if(bench!=null) return;
        if(evt is InputEventMouseMotion drag && drag.ButtonMask.HasFlag(MouseButtonMask.Right))
            scene.Orbit(drag.Relative);
        if(evt is InputEventMouseButton {Pressed:true} wheel)
        {
            if(wheel.ButtonIndex==MouseButton.WheelUp) scene.Zoom(-.54f);
            if(wheel.ButtonIndex==MouseButton.WheelDown) scene.Zoom(.54f);
        }
        if(evt is InputEventKey {Pressed:true,Echo:false} k)
        {
            if(k.Keycode==Key.Tab) details=!details;
            if(k.Keycode==Key.Escape) details=false;
            if(k.Keycode==Key.R) scene.CenterView();
            int index=k.Keycode switch { Key.Space=>0,Key.Key1=>1,Key.Key2=>2,Key.Key3=>3,Key.F7=>4,Key.F5=>5,Key.F9=>6,Key.E=>7,_=>-1 };
            if(index>=0) ActionAt(index);
        }
        if(evt is InputEventMouseButton {Pressed:true,ButtonIndex:MouseButton.Left})
            foreach(var btn in buttons) if(btn.Box.HasPoint(GetLocalMousePosition())) { btn.Click(); break; }
    }

    public override void _Process(double delta)
    {
        if(finished) return;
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
            if(weekLeft==0) {clock.Paused=true;note="已推进七天。当前进度已暂停，可按 F5 保存。";}
        }
        else
        {
            clock.Tick(world,delta);
            if(!clock.Paused) phase+=delta*Math.Min(3,clock.Speed);
        }
        noticeTime-=delta;
        scene.UpdateScene(world,(float)delta,phase,bench==null && !clock.Paused && weekLeft==0);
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
        var report=new { bench, resolution=GetWindow().Size.ToString(),gpu=RenderingServer.GetVideoAdapterName(),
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
        bool hover=box.HasPoint(GetLocalMousePosition());
        R(x,y,w,h,active ? (hover?"b5f7dd":Mint) : hover?"365057":"20343b");
        T(x,y+h/2+7,label,20,active?"10252a":TextColor,true,w,HorizontalAlignment.Center);
        buttons.Add((box,()=>ActionAt(action)));
    }
    public override void _Draw()
    {
        buttons.Clear();
        bool fast=weekLeft>0;
        string status=fast?$"快进  {100-weekLeft*100/World.Week}%":clock.Paused?"已暂停":$"×{clock.Speed}";
        R(30,27,314,82,"0b171eea");
        R(30,27,5,82,Mint);
        T(55,65,"第七避难所",27,TextColor,true);
        T(55,93,"B2  /  "+scene.Location,18,Mint,true);
        T(254,65,"v0.1",18,Dim);
        R(1257,27,313,82,"0b171eea");
        T(1280,64,$"第 {world.Day:00} 天",21,TextColor,true);
        T(1280,91,status,18,Mint,true);
        T(1387,84,$"{world.Time/60:00}:{world.Time%60:00}",43,Gold,true,154,HorizontalAlignment.Right);
        T(233,93,$"{Engine.GetFramesPerSecond()} FPS",15,Dim);
        buttons.Add((new Rect2(30,27,314,82),()=>details=!details));
        if(details) DrawPanel();
        if(noticeTime>0 || scene.NearLan)
        {
            bool held=world.Items[1001].Owner==0;
            string msg=noticeTime>0?note:held?"[ E ]   把应急口粮交给林岚":"[ E ]   向林岚取回口粮";
            float x=details?540:800;
            float w=bold.GetStringSize(msg,HorizontalAlignment.Left,-1,20).X+52;
            R(x-w/2,749,w,47,"0b171ee5");
            T(x-w/2,780,msg,20,Gold,true,w,HorizontalAlignment.Center);
            if(noticeTime<=0) buttons.Add((new Rect2(x-w/2,749,w,47),()=>ActionAt(7)));
        }
        R(0,820,1600,80,"09161ded");
        T(32,853,"W A S D  移动     Shift  快跑     右键拖动  环视     滚轮  缩放     R  视角复位",18,TextColor,true);
        T(32,879,"1 / 2 / 3   时间倍率        E   交互        Tab   居民与物品",17,Dim);
        Button(868,836,166,48,fast?"中止  空格":clock.Paused?"继续  空格":"暂停  空格",0,clock.Paused&&!fast);
        Button(1044,836,185,48,"推进七天  F7",4,fast);
        Button(1239,836,154,48,"保存  F5",5);
        Button(1403,836,165,48,"读档  F9",6);
    }

    private void DrawPanel()
    {
        R(1110,172,446,357,Panel);T(1138,217,"居民动态",25,TextColor,true);
        T(1428,217,"1,000 人",22,Mint,true);
        var counts=new int[5];
        foreach(var p in world.People) counts[(int)p.State]++;
        float left=1139;
        for(int i=0;i<5;i++)
        {
            float w=388f*counts[i]/World.Population;
            if(w>0) R(left,243,w,12,Colors[i]);
            left+=w;
            int y=296+i*37; R(1140,y-14,12,12,Colors[i]);T(1170,y,Names[i],20,Dim);
            T(1400,y,$"{counts[i]:N0}",20,TextColor,true,126,HorizontalAlignment.Right);
        }
        R(1138,466,389,1,"30464c");T(1138,503,$"累计开工  {world.Shifts:N0} 次",18,Dim);
        T(1350,503,$"物品转手  {world.Transfers:N0} 次",18,Dim);
        R(1110,550,446,262,Panel);T(1138,596,"个人物品",25,TextColor,true);
        T(1412,595,"# 001001",19,Dim);
        R(1140,619,66,66,"243b3e"); R(1159,630,28,43,"c99258"); R(1156,629,34,6,"f7d39e");
        R(1156,667,34,5,"edcea0"); R(1159,641,28,20,"914a37");R(1167,647,12,7,"f3d69a");
        bool held=world.Items[1001].Owner==0;
        T(1227,644,"应急口粮",22,TextColor,true);T(1227,677,held?"持有人    你":"持有人    林岚",19,Dim);
        Button(1138,708,388,53,held?"交给林岚    [ E ]":"取回口粮    [ E ]",7,true);
        T(1138,794,$"世界物品总数    {world.Items.Count:N0} 件",18,Dim);
    }
}
