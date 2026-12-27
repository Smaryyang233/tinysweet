namespace TinySweet.Sim;

public enum Outcome { None, Friend, Stranger, Captured, Alone }
public enum RescueChoice { Wait, Pay, Parts, Labor }

public sealed partial class World
{
    public int[] Wounds {get;set;}=new int[6];
    public int Credits {get;set;}=35;
    public Outcome Incident {get;set;}
    public int Hits {get;set;}
    public float Breath {get;set;}=100;
    public int CaptureVariant {get;set;}
    public static readonly string[] Parts=["头部","躯干","左臂","右臂","左腿","右腿"];
    public float HandFactor=>1+(Wounds[2]+Wounds[3])*.0075f;
    public float StaminaCap=>Math.Max(35,100-Wounds[1]*.65f);
    public bool CanRun=>Breath>3 && Wounds[4]+Wounds[5]<150 && LoadGrams<24000;
    public bool Contact=>Places.TryGetValue(1001,out var q)&&q.Parent==Gear.Lan;
    public bool Injured=>Wounds.Any(n=>n>0);
    public void Exert(float dt,bool running)
    {
        if(dt<=0)return;
        var cost=10+LoadGrams/1000f*.96f+(Wounds[4]+Wounds[5])*.18f;
        Breath=Math.Clamp(Breath+(running?-cost:9)*dt,0,StaminaCap);
    }
    public int ReceiveHit(int part)
    {
        if(!Raid.Active || Incident!=Outcome.None || part is <0 or >5)return 0;
        bool armor=(part==0 && Worn(Gear.Head)>0)||(part==1 && Worn(Gear.Torso)>0);
        int injury=armor?14:29;
        Wounds[part]=Math.Min(100,Wounds[part]+injury);
        Breath=Math.Min(Breath,StaminaCap);
        int damage=armor?10:18;
        Raid.Health=Math.Max(0,Raid.Health-damage);
        Hits++;
        if(Raid.Health==0) BeginRescue();
        return damage;
    }
    public void BeginRescue()
    {
        if(!Raid.Active || Incident!=Outcome.None)return;
        Pending=null;
        Raid.Health=0;
        var random=new Random(Seed+Raid.Number*563+Minutes+Hits);
        bool nearSouth=PlayerZ>1;
        float distance=MathF.Sqrt(MathF.Pow(PlayerX-Raid.GuardX,2)+MathF.Pow(PlayerZ+8,2));
        bool exposed=Raid.GuardHealth>0 && distance<11;
        int severity=Wounds.Sum()/12;
        int friendChance=Math.Clamp(68-severity-(exposed?20:0),15,80);
        CaptureVariant=random.Next(2);
        Incident=Contact && (nearSouth || random.Next(100)<friendChance)?Outcome.Friend:
            exposed && random.Next(100)<Math.Min(95,62+severity)?Outcome.Captured:random.Next(2)==0?Outcome.Stranger:Outcome.Alone;
        foreach(long mount in new[]{Gear.Back,Gear.Holster})
        {
            long id=Worn(mount);
            if(id>0)Drop(id);
        }
        foreach(long id in Raid.Loot.Where(Carried).ToArray())
            if(Items[id].Kind!=Goods.Parts)Drop(id);
        if(Incident==Outcome.Friend)
        {
            foreach(long id in Children(Site).Where(NearDrop).ToArray())
                if(!Recover(id)){RelocateItem(id,new(Gear.Stash));CloseLoss(id);}
        }
        else if(Incident==Outcome.Stranger)
        {
            long id=Children(Site).FirstOrDefault(n=>NearDrop(n)&&Items[n].Kind==Goods.Pistol);
            if(id!=0)
            {
                RelocateItem(id,new(Gear.Scavenger,Since:Minutes));
                LostTransfer(id,false);
            }
        }
    }
    public long PaymentPart=>Places.Keys.FirstOrDefault(n=>Carried(n) && Items[n].Kind==Goods.Parts);
    public bool Allowed(RescueChoice choice)
    {
        if(Incident==Outcome.None || !Raid.Active)return false;
        if(choice==RescueChoice.Wait)return true;
        if(Incident!=Outcome.Captured)return false;
        return choice switch {
            RescueChoice.Pay=>Credits>=25,
            RescueChoice.Parts=>PaymentPart!=0,
            RescueChoice.Labor=>Wounds[2]<65 && Wounds[3]<65,
            _=>false};
    }
    public int RescueMinutes(RescueChoice choice)=>choice switch {
        RescueChoice.Pay or RescueChoice.Parts=>90,RescueChoice.Labor=>720,
        _=>Incident switch { Outcome.Friend=>90,Outcome.Stranger=>180,Outcome.Alone=>300,_=>1080 }};
    public bool Resolve(RescueChoice choice)
    {
        if(!Allowed(choice))return false;
        if(choice==RescueChoice.Pay)Record("脱险支出",-25);
        if(choice==RescueChoice.Parts)
        {
            long part=PaymentPart;
            RelocateItem(part,new(Gear.Captor));
            Log($"交出零件 #{part} · 换取放行");
        }
        int wait=RescueMinutes(choice);
        Raid.Active=false;
        Advance(wait);
        Incident=Outcome.None;
        Raid.Health=35;
        Relocate(2);
        Log($"已脱险 · 经过 {wait} 分钟");
        return true;
    }
    public bool Rest(bool hospital)
    {
        if(Raid.Active || (hospital && Credits<20))return false;
        Pending=null;
        Record(hospital?"诊疗":"休养",hospital?-20:0);
        Advance(hospital?180:480);
        RecoverRest(hospital);
        return true;
    }
    void RecoverRest(bool hospital)
    {
        for(int i=0;i<6;i++) Wounds[i]=hospital?0:Math.Max(0,Wounds[i]-35);
        Raid.Health=hospital?100:Math.Min(100,Raid.Health+40);
        Breath=StaminaCap;
    }
    public bool OddJob()
    {
        if(Raid.Active)return false;
        Pending=null;
        Advance((int)Math.Ceiling(90*HandFactor));
        Record("维修零工",20,(int)Math.Ceiling(90*HandFactor));
        return true;
    }
    public bool BuyBandage()
    {
        if(Raid.Active || Credits<5)return false;
        long id=Issue(Goods.Bandage,0);
        if(!AutoPlace(id))RelocateItem(id,new(Gear.Stash));
        Record("购买绷带",-5);
        return true;
    }
}
