using Godot;
using TinySweet.Sim;
namespace TinySweet;

public partial class Shelter
{
    public BindingMap Keys {get;}=new();
    public bool NearGate {get;private set;}
    public bool AtExit {get;private set;}
    public bool Danger {get;private set;}
    public int Nearby {get;private set;}=-1;
    public float Flash {get;private set;}
    public float Hit {get;private set;}
    private bool winded;
    private float bend, cameraLift, hurt;
    private const float LowTop=.72f, Beam=1.58f;
    private readonly Rect2 factoryBarrier=new(-2,4.6f,4,.8f);
    private readonly Rect2 factoryPassage=new(-11.8f,-2.48f,5.2f,1.06f);
    private readonly Rect2[] factoryRows=[
        new(-6.8f,-6,2.3f,8),new(4.5f,-6,2.3f,8),new(-2.4f,-2.4f,4.8f,1.1f),
        new(-10.9f,5,3,1.8f),new(7.9f,5,3,1.8f),new(-3,-12.2f,6,1)];
    private readonly Vector2[] factoryCaches=[
        new(-4,7.4f),new(6.45f,3.65f),new(-9.4f,.35f),new(9.35f,-4.4f),new(-7.95f,-9.8f),new(2,-10)];
    Rect2 barrier=>glass?new(50,50,1,1):factoryBarrier;
    Rect2 passage=>glass?new(50,50,1,1):factoryPassage;
    Rect2[] shelves=>glass?beds:factoryRows;
    Vector2[] caches=>glass?baskets:factoryCaches;
    static Rect2 Chest(Vector2 p)=>new(p.X-.6f,p.Y-.44f,1.2f,.88f);
    bool LowRoof(World w,Vector2 p)=>w.Raid.Active && passage.Grow(.34f).HasPoint(p);
    float Ground(World w,Vector2 p)
    {
        if(!w.Raid.Active)return 0;
        if(barrier.Grow(.34f).HasPoint(p))return LowTop;
        foreach(var c in caches)if(Chest(c).Grow(.34f).HasPoint(p))return 1.04f;
        return 0;
    }
    bool Solid(Vector2 point,float pad)
    {
        if(Math.Abs(point.X)>12-pad || Math.Abs(point.Y)>14-pad) return true;
        foreach(var rect in shelves) if(rect.Grow(pad).HasPoint(point)) return true;
        return false;
    }
    bool CanMove(World w,Vector2 p)
    {
        if(w.Town.Room)return RoomClear(p);
        if(!w.Raid.Active) return Clear(p) && p.DistanceSquaredTo(new(-1.92f,.12f))>.67f;
        if(Solid(p,.34f) || Ground(w,p)>w.Height+.001f) return false;
        if(LowRoof(w,p) && (!w.Crouched || w.Height>.01f || bend<.92f)) return false;
        return w.Raid.GuardHealth==0 || p.DistanceSquaredTo(new(w.Raid.GuardX,-8))>.74f;
    }
    public bool Jump(World w)
    {
        if(!w.Grounded || w.Crouched || LowRoof(w,new(w.PlayerX,w.PlayerZ))) return false;
        w.Grounded=false;
        w.VerticalSpeed=6.5f;
        return true;
    }
    private void Move(World w,float dt,bool controlled,Vector2? direction,bool? testCrouch)
    {
        var player=new Vector2(w.PlayerX,w.PlayerZ);
        if(!w.Raid.Active && !(w.Town.Room?RoomClear(player):Clear(player))) player=new(0,2);
        var old=player;
        if(dt>0 && controlled && w.Grounded)
            w.Crouched=(testCrouch??Keys.Held(Act.Crouch)) || LowRoof(w,player);
        bend=dt<=0?(w.Crouched?1:0):Mathf.MoveToward(bend,w.Crouched?1:0,dt*7.6f);
        float Held(Act act)=>Keys.Held(act)?1:0;
        var walk=controlled && dt>0 ? (direction??new Vector2(Held(Act.Right)-Held(Act.Left),Held(Act.Back)-Held(Act.Forward)))
            .Normalized().Rotated(-yaw):Vector2.Zero;
        if(w.Breath<=3)winded=true;
        if(w.Breath>=25)winded=false;
        UpdateAim(w,controlled,dt);
        AdvanceTraversal(w,dt,controlled,ref player);
        bool sprint=!Vaulting && !Aiming && !winded && w.CanRun && controlled && !w.Crouched && Keys.Held(Act.Run);
        float speed=w.Crouched?1.56f:Aiming?1.9f:sprint?5.8f:3.35f;
        if(w.Raid.Active && (w.Raid.Energy<=0 || w.Raid.Water<=0)) speed*=.58f;
        // Short substeps avoid tunnelling into a barrier at low frame rates.
        for(float left=Vaulting?0:Math.Min(dt,.15f);left>0;)
        {
            float h=Math.Min(left,1f/100);
            left-=h;
            Vector2 d=walk*(speed*h);
            if(CanMove(w,player+new Vector2(d.X,0))) player.X+=d.X;
            if(CanMove(w,player+new Vector2(0,d.Y))) player.Y+=d.Y;
            float floor=Ground(w,player);
            w.VerticalSpeed-=18*h;
            w.Height+=w.VerticalSpeed*h;
            w.Grounded=w.Height<=floor;
            if(w.Grounded){w.Height=floor;w.VerticalSpeed=0;}
        }
        w.PlayerX=player.X;w.PlayerZ=player.Y;
        IsMoving=old!=player;
        w.Exert(dt,IsMoving && sprint);
        hero.Root.Position=new(player.X,w.Height,player.Y);
        float goal=w.Raid.Active?yaw+Mathf.Pi:Mathf.Atan2(walk.X,walk.Y);
        if(w.Raid.Active || walk!=Vector2.Zero)
            hero.Root.Rotation=new(0,Mathf.LerpAngle(hero.Root.Rotation.Y,goal,Math.Min(1,dt*18)),0);
        step+=old.DistanceTo(player)*3.4f;
        Animate(hero,step,IsMoving && w.Grounded?1-bend*.62f:0);
        float tuck=(!w.Grounded?.56f:0)+bend*1.25f;
        float drop=.68f*(1-MathF.Cos(1.25f*bend));
        hero.Torso.Position-=Vector3.Up*drop;
        float reach=MathF.Sin(Mathf.Pi*VaultProgress);
        hero.Torso.Rotation=new(bend*.45f+reach*.64f,0,reach*.22f);
        VaultAvailable=FindCrossing(w)!=null;
        for(int i=0;i<2;i++)
        {
            var thigh=hero.Legs[i];
            thigh.Position=new((i*2-1)*.161f,.755f-drop,0);
            thigh.Rotation-=new Vector3(tuck,0,0);
            hero.Knees[i].Rotation=new(2*tuck,0,0);
            hero.Boots[i].Rotation=new(-tuck,0,0);
            if(Vaulting)hero.Arms[i].Rotation=new(-.85f+reach*.68f,0,(i*2-1)*.4f);
            else if(!w.Grounded) hero.Arms[i].Rotation=new((i*2-1)*.6f,0,(i*2-1)*.8f);
        }
        cameraLift=dt==0?w.Height*.7f:Mathf.Lerp(cameraLift,w.Height*.7f,1-MathF.Exp(-12*dt));
        NearGate=!w.Town.Room && !w.Raid.Active && Math.Abs(player.X)<2.65f && player.Y< -5.55f;
        AtExit=w.Raid.Active && Math.Abs(player.X)<2.6f && player.Y>10.5f;
        if(gun!=null)gun.Visible=w.Armed && !Vaulting;
        if(w.Raid.Active) UpdateRaid(w,dt,sprint && IsMoving);
    }
}
