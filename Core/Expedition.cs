namespace TinySweet.Sim;

// Cache slots remember the unique objects created by this outing.
public sealed class Expedition
{
    public int Number { get; set; }
    public bool Greenhouse {get;set;}
    public bool Active { get; set; }
    public Goods[] Contents { get; set; }=[];
    public long[] Loot {get;set;}=new long[6];
    public int Collected { get; set; }
    public int Used { get; set; }
    public int Health { get; set; }=100;
    public float Water { get; set; }=100;
    public float Energy { get; set; }=100;
    public float GuardX { get; set; }
    public int GuardDirection { get; set; }=1;
    public int GuardHealth { get; set; }=3;
    public float EnemyDelay {get;set;}=1.6f;
    public int Magazine { get; set; }=8;
    public int Reserve { get; set; }=24;
    public float Reload { get; set; }
    public float Cooldown { get; set; }
    public int Extracted { get; set; }
    public bool Has(int i)=>(Collected & (1<<i))!=0;
    public bool Packed(int i)=>Has(i) && (Used & (1<<i))==0;
    public bool Fire()
    {
        if(!Active || Cooldown>0 || Reload>0 || Magazine==0) return false;
        Magazine--;
        Cooldown=.22f;
        return true;
    }
    public void BeginReload()
    {
        if(Active && Reserve>0 && Magazine<8 && Reload<=0) Reload=1.2f;
    }
    public bool Tick(float dt,bool sprint,bool danger)
    {
        if(!Active) return false;
        Water=Math.Max(0,Water-dt*.16f);
        Energy=Math.Max(0,Energy-dt*(sprint?.76f:.09f));
        Cooldown=Math.Max(0,Cooldown-dt);
        if(Reload>0 && (Reload=Math.Max(0,Reload-dt))==0)
        {
            int n=Math.Min(Reserve,8-Magazine);
            Magazine+=n;
            Reserve-=n;
        }
        if(GuardHealth<=0) return false;
        if(!danger)
        {
            GuardX=Math.Clamp(GuardX+dt*GuardDirection*1.4f,-3,3);
            if(Math.Abs(GuardX)>=3) GuardDirection=-GuardDirection;
            EnemyDelay=1.6f;
        }
        else if((EnemyDelay-=dt)<=0)
        {
            EnemyDelay=1.45f;
            return true;
        }
        return false;
    }

    public void Validate()
    {
        if(Number<0 || Contents==null || Contents.Length!=(Number==0?0:6) || Loot==null || Loot.Length!=6 || (Active && Number==0) ||
           Contents.Any(x=>!Enum.IsDefined(typeof(Goods),x)) || Collected is <0 or >63 || (Used & ~Collected)!=0 ||
           Health is <0 or >100 || Energy is <0 or >100 || Water is <0 or >100 ||
           GuardDirection is not (1 or -1) || GuardX is < -3 or >3 || GuardHealth is <0 or >3 ||
           Magazine is <0 or >8 || Reserve is <0 or >24 || Reload is <0 or >3.1f || Cooldown is <0 or >.3f)
            throw new InvalidDataException("Invalid expedition");
    }
}

public sealed partial class World
{
    public Expedition Raid { get; set; }=new();
    public float Height {get;set;}
    public float VerticalSpeed {get;set;}
    public bool Crouched {get;set;}
    public bool Grounded {get;set;}=true;
    public bool EnterFactory(bool greenhouse=false)
    {
        if(Raid.Active || Town.Room) return false;
        int n=checked(Raid.Number+1);
        var rand=new Random(Seed^(n*7919));
        Goods[] goods=[Goods.Water,Goods.Meal,Goods.Parts,Goods.Tools,(Goods)rand.Next(4),(Goods)rand.Next(4)];
        if(greenhouse)goods=[Goods.Greens,Goods.Greens,Goods.Water,Goods.Greens,Goods.Water,Goods.Meal];
        for(int i=greenhouse?1:0;i<goods.Length-1;i++)
        {
            int j=rand.Next(i,goods.Length);
            (goods[i],goods[j])=(goods[j],goods[i]);
        }
        Pending=null;
        Raid=new Expedition{Greenhouse=greenhouse,GuardHealth=greenhouse?0:3,Health=Math.Max(1,Raid.Health),Active=true,Number=n,Contents=goods,GuardX=rand.Next(-2,3)};
        Relocate(9);
        return true;
    }

    public bool ReturnHome()
    {
        if(!Raid.Active || Incident!=Outcome.None)return false;
        Pending=null;
        Raid.Extracted=Gathered;
        Raid.Active=false;
        Record((Raid.Greenhouse?"温室":"工厂")+$"撤离 · {Raid.Extracted} 件 · 返程",-Math.Min(Credits,4),45);
        Advance(45);
        Relocate(2);
        return true;
    }
    private void Relocate(float z)
    {
        PlayerX=0; PlayerZ=z; Height=VerticalSpeed=0; Grounded=true; Crouched=false;
    }
}
