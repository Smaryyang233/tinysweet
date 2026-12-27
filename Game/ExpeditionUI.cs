using Godot;
using TinySweet;
using TinySweet.Sim;

public partial class Main
{
    float settle;
    long NearbyItem=>world.Children(world.Site).FirstOrDefault(world.NearDrop);
    private string Interaction()
    {
        var r=world.Raid;
        if(NearbyItem!=0)return $"取回 {world.Label(NearbyItem)}  ·  #{NearbyItem}";
        if(!r.Active)
        {
            if(world.Town.Room)return world.PlayerZ>2.6f?"返回大厅":"查看住处、休息与账本";
            if(scene.AtMarket)return "逛市集";
            if(scene.AtRoomDoor)return "进入个人宿舍";
            if(scene.NearGate)return scene.AtGardenGate?"前往废弃温室":"前往旧工厂   ·   闸门右侧去温室";
            if(scene.NearLan && (world.CanGift(1)||world.CanGift(0))) return world.Items[1001].Owner==0?"把应急口粮交给林岚":"向林岚取回口粮";
            return "";
        }
        if(scene.AtExit) return $"从南门撤离，带回 {world.Gathered} 件物资";
        if(scene.Nearby>=0) return $"搜取物资箱   {scene.Nearby+1:00}";
        return "";
    }
    private void Use()
    {
        if(weekLeft>0) return;
        if(clock.Paused && (scene.NearGate || scene.AtExit || scene.AtRoomDoor || world.Town.Room)){note=$"按 {Keys[Act.Pause]} 继续时间后再移动到其他区域。";return;}
        var r=world.Raid;
        if(NearbyItem!=0)
        {
            long item=NearbyItem;
            note=world.Recover(item)?$"取回 {world.Label(item)}":"没有足够的收纳空间";
        }
        else if(!r.Active && world.Town.Room)
        {
            if(world.PlayerZ>2.6f)RoomChange();else OpenTown(5);
        }
        else if(!r.Active && scene.AtRoomDoor)RoomChange();
        else if(!r.Active && scene.AtMarket)OpenTown(4);
        else if(scene.NearGate && !r.Active)
        {
            if(!world.Grounded){note="落地后才能出发。";return;}
            Travel(scene.AtGardenGate);
        }
        else if(r.Active)
        {
            if(scene.AtExit && world.Grounded) Extract();
            else if(scene.Nearby>=0 && world.Pickup(scene.Nearby))
            {
                note=$"已拾取   {Gear.Info(r.Contents[scene.Nearby]).Name}    ·    共 {world.Gathered} 件";
                scene.UpdateScene(world,0,phase,false);
            }
            else if(scene.Nearby>=0)note="空间不足，请先整理背包。";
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
    private void Extract()
    {
        if(!world.ReturnHome()) return;
        ChangeMap($"撤离成功    ·    带回 {world.Raid.Extracted} 件物资");
    }
    private void RaidAction(Act a)
    {
        var r=world.Raid;
        if(details || weekLeft>0)return;
        if(a==Act.CancelUse){note=world.Pending==null?"没有进行中的取用":"已中止取用";world.CancelUse();return;}
        if(a==Act.Heal){note=world.FirstAid();return;}
        if(!r.Active || clock.Paused || scene.Vaulting)return;
        if(a==Act.Weapon){scene.Aim(false);note=world.SwitchWeapon();return;}
        if(a is Act.Fire or Act.Reload or Act.Aim && !world.Armed){note=$"按 {Keys[Act.Weapon]} 拔枪，或从背包装备手枪";return;}
        if(a==Act.Aim)scene.Aim(true);
        if(a==Act.Fire && settle>0){note="头部受伤，稳住视线再开火。";return;}
        if(a==Act.Fire)
        {
            if(r.Magazine==0) note=r.Reserve>0?$"弹匣已空，按 {Keys[Act.Reload]} 装填。":"弹药耗尽，绕过巡逻区撤离。";
            else scene.Fire(r);
        }
        if(a==Act.Reload && r.Reload<=0){r.BeginReload();r.Reload*=world.HandFactor;}
        if(a==Act.Consume)
        {
            long id=world.Places.Keys.Where(n=>n!=1001 && world.Carried(n) && world.Items[n].Kind is Goods.Stew or Goods.Water or Goods.Meal)
                .OrderBy(n=>world.Items[n].Kind==Goods.Water?r.Water:r.Energy).ThenBy(world.Delay).FirstOrDefault();
            if(!world.QueueUse(id))note=world.Pending==null?"没有可用水或口粮。":"正在取用物品。";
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
        T(1281,163,$"本次搜获    {world.Gathered} 件",22,Mint,true);
        T(1281,204,"南门撤离    /    常开",19,Dim);
        if(details) return;
        if(scene.Danger)
        {
            R(673,66,254,45,"641f15ef");
            T(673,97,"巡逻员发现了你",22,"ffdbb2",true,254,HorizontalAlignment.Center);
        }
        int gap=scene.Aiming?3:8;
        var cross=new Color(scene.Hit>0?"ff673f":scene.Aimed?"ffcb7c":"ffffff");
        for(int i=0;world.Armed && !scene.Vaulting && i<4;i++)
        {
            var axis=Vector2.Right.Rotated(i*Mathf.Pi/2);
            DrawLine(new Vector2(800,450)+axis*gap,new Vector2(800,450)+axis*(gap+11),ColorsBlack,5);
            DrawLine(new Vector2(800,450)+axis*gap,new Vector2(800,450)+axis*(gap+10),cross,2.5f);
        }
        if(world.Armed && !scene.Vaulting)DrawCircle(new(800,450),2,cross);
        if(scene.Aiming)
        {
            R(1293,672,246,32,"0b171ee5");
            T(1293,694,"精确瞄准",16,Mint,true,246,HorizontalAlignment.Center);
        }
        R(1260,706,310,94,"0b171ee5");
        T(1284,748,world.Worn(Gear.Holster)==0?"未装备":!world.Armed?"已收枪":settle>0?"稳枪中…":r.Reload>0?"装填中…":$"{r.Magazine:00}   /   {r.Reserve:00}",32,Gold,true);
        T(1285,781,$"{Keys[Act.Fire]} 射击    {Keys[Act.Aim]} 瞄准    {Keys[Act.Reload]} 装填",17,Dim,true,274);
        if(scene.VaultAvailable || scene.Vaulting)
        {
            R(651,594,298,50,"0b171ef0");
            R(651,594,4,50,Mint);
            T(651,626,scene.Vaulting?"翻越中":$"按住 {Keys[Act.Jump]}    翻越障碍",20,TextColor,true,298,HorizontalAlignment.Center);
        }
        if(world.PlayerX< -7 && Math.Abs(world.PlayerZ+2)<3)
            T(560,637,$"按住 {Keys[Act.Crouch]}    低姿通过",20,TextColor,true,480,HorizontalAlignment.Center);
    }
    static readonly Color ColorsBlack=new("091018b5");
}
