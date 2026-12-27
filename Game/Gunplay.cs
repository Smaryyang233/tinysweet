using Godot;
using TinySweet.Sim;
namespace TinySweet;

public partial class Shelter
{
    bool aimHeld;
    float zoomAim;
    public bool Aiming=>aimHeld;
    public float SightZoom=>zoomAim;
    public void Aim(bool active)=>aimHeld=active;
    void UpdateAim(World w,bool controlled,float dt)
    {
        if(!w.Armed || Vaulting || !controlled || w.Incident!=Outcome.None)aimHeld=false;
        zoomAim=Mathf.MoveToward(zoomAim,Aiming?1:0,dt*6.5f);
        camera.Fov=58-22*zoomAim;
        foreach(var beam in traces)beam.Tick(dt);
    }

    // Short-lived geometry is attached to the world so a kick or camera turn cannot drag a shot.
    sealed class Trace
    {
        public readonly Node3D Root;
        readonly MeshInstance3D tail,core,impact;
        float age,length;
        const float Life=.18f;
        public Trace(Shelter scene,bool hostile)
        {
            Root=scene.Group(scene.factory,0,0,0);
            string tint=hostile?"!ff5532":"!ffb928";
            tail=scene.Part(Root,"box",tint,new(),Vector3.One);
            core=scene.Part(Root,"box","!fff3bf",new(),Vector3.One);
            impact=scene.Part(Root,"oval",tint,new(),Vector3.One);
            Root.Visible=false;
        }
        public void Start(Vector3 origin,Vector3 end)
        {
            length=origin.DistanceTo(end);
            if(length<.01f)return;
            age=0;
            Root.Visible=true;
            Root.Position=origin;
            var dir=(end-origin).Normalized();
            Root.LookAt(end,Math.Abs(dir.Y)>.99f?Vector3.Right:Vector3.Up);
            Tick(0);
        }
        public void Tick(float dt)
        {
            if(!Root.Visible)return;
            age+=dt;
            if(age>=Life){Root.Visible=false;return;}
            float progress=age/Life;
            float lead=Math.Min(1,.32f+progress*3.8f);
            float back=Math.Max(0,(progress-.34f)*1.49f);
            float span=length*(lead-back);
            float width=.026f*(1-progress*.85f);
            tail.Position=new(0,0,-length*(back+lead)/2);
            tail.Scale=new(width,width,span);
            core.Position=new(0,0,-length*lead+span*.16f);
            core.Scale=new(width*1.4f,width*1.4f,span*.32f);
            impact.Visible=lead>=1;
            impact.Position=new(0,0,-length);
            impact.Scale=Vector3.One*(.19f*(1-progress));
        }
    }
    Trace[] traces=[];
    void ResetTraces()
    {
        foreach(var beam in traces)beam.Root.Visible=false;
        Flash=Hit=0;
    }
    public bool ShotVisible=>traces.Length>0 && traces[0].Root.Visible;
    public Vector3 LastImpact {get;private set;}
    private static bool Blocked(Vector3 p)=>p.Y<=.02f || p.Y>=7.9f || Obstacle(p);
    public static Vector3 TraceEnd(Vector3 start,Vector3 end)
    {
        int steps=Math.Max(1,Mathf.CeilToInt(start.DistanceTo(end)/.035f));
        for(int i=1;i<=steps;i++)
        {
            var point=start.Lerp(end,(float)i/steps);
            if(Blocked(point))return start.Lerp(end,(float)(i-1)/steps);
        }
        return end;
    }
    (Vector3 From,Vector3 To,bool Hit) Shot()
    {
        // The crosshair chooses the destination. A second ray from the weapon prevents shooting around corners.
        Vector3 origin=camera.Position,dir=-camera.Basis.Z;
        var end=origin+dir*40;
        bool hit=false;
        if(guardSeen)
        {
            float range=(Target-origin).Dot(dir);
            var offset=origin+dir*range-Target;
            if(range>0 && Math.Abs(offset.Y)<.96f && new Vector2(offset.X,offset.Z).Length()<.65f)
            {
                end=origin+dir*range;
                hit=true;
            }
        }
        var contact=TraceEnd(origin,end);
        var muzzle=spark.GlobalPosition;
        var clear=TraceEnd(Eyes,muzzle);
        if(!clear.IsEqualApprox(muzzle))return (Eyes,clear,false);
        var impact=TraceEnd(muzzle,contact);
        return (muzzle,impact,hit && impact.IsEqualApprox(end));
    }
    public bool Aimed=>outside && gun.Visible && guardSeen && Shot().Hit;
    public void Fire(Expedition raid)
    {
        if(!gun.Visible || Vaulting || !raid.Fire())return;
        var shot=Shot();
        LastImpact=shot.To;
        traces[0].Start(shot.From,shot.To);
        Flash=.085f;
        if(!shot.Hit)return;
        raid.GuardHealth=Math.Max(0,raid.GuardHealth-1);
        Hit=.23f;
    }
}
