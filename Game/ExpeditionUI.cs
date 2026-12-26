using Godot;
using TinySweet;
using TinySweet.Sim;

public partial class Main
{
    static readonly string[] GoodsNames=["应急口粮","机械零件","饮用水","维修工具"];
    private string Interaction()
    {
        var r=world.Raid;
        if(!r.Active)
        {
            if(scene.NearGate) return "前往旧工厂";
            if(scene.NearLan) return world.Items[1001].Owner==0?"把应急口粮交给林岚":"向林岚取回口粮";
            return "";
        }
        if(scene.AtExit) return $"从南门撤离，带回 {r.Count} 件物资";
        if(scene.Nearby>=0) return $"搜取物资箱   {scene.Nearby+1:00}";
        return "";
    }
    private void Use()
    {
        if(weekLeft>0) return;
        var r=world.Raid;
        if(scene.NearGate && !r.Active)
        {
            if(!world.Grounded){note="落地后才能出发。";return;}
            world.EnterFactory();
            ChangeMap("已到旧工厂。搜集黄色物资箱，返回身后的南门撤离。");
        }
        else if(r.Active)
        {
            if(scene.AtExit && world.Grounded) Extract(false);
            else if(scene.Nearby>=0 && r.Collect(scene.Nearby))
            {
                note=$"已拾取   {GoodsNames[(int)r.Contents[scene.Nearby]]}    ·    共 {r.Count} 件";
                scene.UpdateScene(world,0,phase,false);
            }
            else note="靠近黄色物资箱搜取，或返回南门的绿色区域撤离。";
        }
        else if(scene.NearLan)
        {
            int owner=world.Items[1001].Owner;
            if(world.Transfer(1001,owner,owner==0?1:0)) note=owner==0?"林岚收下了你的口粮。":"林岚把口粮还给了你。";
        }
        else note="靠近七号闸门可前往旧工厂。林岚在中央圆环旁。";
    }
    private void ChangeMap(string message)
    {
        clock=new Clock();weekLeft=0;details=false;buttons.Clear();SyncPointer();
        scene.EnterWorld();
        scene.UpdateScene(world,0,phase,false);
        note=message;
    }
    private void Extract(bool rescue)
    {
        if(!world.ReturnHome(rescue)) return;
        ChangeMap(rescue?"三小时后被救回避难所。本次搜获已遗失。":$"撤离成功    ·    {world.Raid.Extracted} 件物资已收入个人库存");
    }
    private void RaidAction(Act a)
    {
        var r=world.Raid;
        if(!r.Active || clock.Paused || details) return;
        if(a==Act.Fire)
        {
            if(r.Magazine==0) note=r.Reserve>0?$"弹匣已空，按 {Keys[Act.Reload]} 装填。":"弹药耗尽，绕过巡逻区撤离。";
            else scene.Fire(r);
        }
        if(a==Act.Reload) r.BeginReload();
        if(a==Act.Consume)
        {
            var used=r.Consume();
            note=used.HasValue?$"使用了{GoodsNames[(int)used.Value]}，恢复生命和补给。":"背包里没有水或口粮。";
        }
    }
    private void DrawRaid()
    {
        var r=world.Raid;
        if(scene.Hurt>0) R(0,0,1600,900,"dc41262e");
        R(30,125,314,137,"0b171ede");
        void Meter(int y,string name,float value,string color)
        {
            T(50,y,name,18,Dim,true);
            R(105,y-12,152,9,"32444b");
            R(105,y-12,1.52f*value,9,color);
            T(263,y,$"{Math.Ceiling(value):0}",18,TextColor,true,56,HorizontalAlignment.Right);
        }
        Meter(159,"生命",r.Health,"f49275");
        Meter(199,"水分",r.Water,"78c8f3");
        Meter(239,"体力",r.Energy,Mint);
        R(1257,126,313,104,"0b171edf");
        T(1281,163,$"本次搜获    {r.Count} 件",22,Mint,true);
        T(1281,204,"南门撤离    /    常开",19,Dim);
        if(details) return;
        if(scene.Danger)
        {
            R(673,66,254,45,"641f15ef");
            T(673,97,"巡逻员发现了你",22,"ffdbb2",true,254,HorizontalAlignment.Center);
        }
        var cross=new Color(scene.Hit>0?"ff673f":scene.Aimed?"ffcb7c":"ffffff");
        for(int i=0;i<4;i++)
        {
            var axis=Vector2.Right.Rotated(i*Mathf.Pi/2);
            DrawLine(new Vector2(800,450)+axis*6,new Vector2(800,450)+axis*17,ColorsBlack,5);
            DrawLine(new Vector2(800,450)+axis*6,new Vector2(800,450)+axis*16,cross,2.5f);
        }
        DrawCircle(new(800,450),2,cross);
        R(1260,706,310,94,"0b171ee5");
        T(1284,748,r.Reload>0?"装填中…":$"{r.Magazine:00}   /   {r.Reserve:00}",32,Gold,true);
        T(1285,781,$"{Keys[Act.Fire]} 射击    {Keys[Act.Reload]} 装填    {Keys[Act.Consume]} 补给",17,Dim,true,274);
        if(world.PlayerZ>5.6f && world.PlayerZ<8.9f && Math.Abs(world.PlayerX)<2.6f)
            T(585,637,$"{Keys[Act.Jump]}    跳过路障",20,TextColor,true,430,HorizontalAlignment.Center);
        if(world.PlayerX< -7 && Math.Abs(world.PlayerZ+2)<3)
            T(560,637,$"按住 {Keys[Act.Crouch]}    低姿通过",20,TextColor,true,480,HorizontalAlignment.Center);
    }
    static readonly Color ColorsBlack=new("091018b5");
    private void DrawInventory()
    {
        bool factory=world.Raid.Active;
        R(34,337,355,389,"0b171ef7");
        T(61,382,factory?"本次背包":"带回的物资",25,Mint,true);
        for(int i=0;i<4;i++)
        {
            int count=factory?Enumerable.Range(0,world.Raid.Contents.Length).Count(n=>world.Raid.Packed(n) && (int)world.Raid.Contents[n]==i):
                world.Items.Values.Count(it=>it.Id>1001 && it.Owner==0 && (int)it.Kind==i);
            T(61,441+50*i,GoodsNames[i],20,Dim);
            T(257,441+50*i,$"× {count}",21,TextColor,true,101,HorizontalAlignment.Right);
        }
        T(60,650,factory?"撤离后转入个人库存。":"靠近 07 号闸门进入旧工厂。",18,Gold);
        T(60,689,factory?$"{Keys[Act.Consume]}   使用水或口粮":"南门是常开的撤离点。",18,Dim);
    }
}
