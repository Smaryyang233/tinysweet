using Godot;
using TinySweet.Sim;
namespace TinySweet;

public partial class Shelter
{
    private static bool Obstacle(Vector3 pos)
    {
        var ground=new Vector2(pos.X,pos.Z);
        if(Math.Abs(pos.X)>11.6f || Math.Abs(pos.Z)>13.12f) return true;
        foreach(var r in shelves) if(pos.Y<3.31f && r.Grow(.08f).HasPoint(ground)) return true;
        foreach(var c in caches) if(pos.Y<1.04f && Chest(c).HasPoint(ground)) return true;
        return (barrier.HasPoint(ground) && pos.Y<LowTop) ||
            (passage.HasPoint(ground) && pos.Y>=Beam && pos.Y<3.5f);
    }
    public static bool ClearSight(Vector3 start,Vector3 end)
    {
        int steps=Mathf.CeilToInt(start.DistanceTo(end)/.09f);
        for(int i=1;i<steps;i++) if(Obstacle(start.Lerp(end,(float)i/steps))) return false;
        return true;
    }
    private Vector3 Eyes=>hero.Root.Position+Vector3.Up*(1.64f-.55f*bend);
    private Vector3 Target=>guard.Root.Position+Vector3.Up*1.36f;
    private bool guardSeen;
    public bool Aimed
    {
        get
        {
            if(!outside || !guardSeen) return false;
            Vector3 line=Target-camera.Position;
            float t=line.Dot(-camera.Basis.Z);
            if(t<0 || !ClearSight(camera.Position,Target)) return false;
            Vector3 offset=camera.Position-camera.Basis.Z*t-Target;
            return Math.Abs(offset.Y)<.96f && new Vector2(offset.X,offset.Z).Length()<.65f;
        }
    }
    public void Fire(Expedition raid)
    {
        if(!raid.Fire()) return;
        Flash=.085f;
        if(Aimed)
        {
            raid.GuardHealth=Math.Max(0,raid.GuardHealth-1);
            Hit=.23f;
        }
    }
    void UpdateRaid(World w,float dt,bool sprint)
    {
        var raid=w.Raid;
        Vector2 p=new(w.PlayerX,w.PlayerZ);
        Nearby=-1;
        for(int i=0;i<caches.Length;i++)
        {
            var c=caches[i];
            bool visible=ClearSight(Eyes,new Vector3(c.X,1.12f,c.Y));
            indicators[i].Visible=!raid.Has(i) && visible;
            if(indicators[i].Visible && p.DistanceTo(c)<2.05f) Nearby=i;
        }
        guard.Root.Position=new(raid.GuardX,0,-8);
        guardSeen=raid.GuardHealth>0 && ClearSight(Eyes,Target);
        Danger=guardSeen && Eyes.DistanceTo(Target)<(w.Crouched?5.8f:10.8f);
        int oldHealth=raid.Health;
        if(dt>0 && raid.Tick(dt,sprint,Danger))w.ReceiveHit((w.Hits*5+raid.Number)%6);
        hurt=oldHealth!=raid.Health?.34f:Math.Max(0,hurt-dt);
        Hit=Math.Max(0,Hit-dt);Flash=Math.Max(0,Flash-dt);
        spark.Visible=Flash>0;
        guard.Root.Position=new(raid.GuardX,0,-8);
        guardSeen=raid.GuardHealth>0 && ClearSight(Eyes,Target);
        guard.Root.Visible=guardSeen;
        if(guardSeen)
        {
            guard.Root.Rotation=new(0,Danger?Mathf.Atan2(w.PlayerX-raid.GuardX,w.PlayerZ+8):raid.GuardDirection*1.23f,0);
            Animate(guard,raid.GuardX*3,Danger?0:1);
            guard.Arms[0].Rotation=new(-1.29f,0,0);
        }
        if(!gun.Visible)return;
        hero.Arms[0].Rotation=new(-1.32f,0,0);
        hero.Arms[1].Rotation=new(-1.18f,-.8f,-.48f);
        gun.Rotation=new(pitch-.12f-(Flash>0?.17f:0),0,0);
    }
    void FactoryCamera()
    {
        var focus=new Vector3(hero.Root.Position.X,1.54f-.57f*bend+cameraLift,hero.Root.Position.Z);
        var back=new Vector3(MathF.Sin(yaw)*MathF.Cos(pitch),MathF.Sin(pitch),MathF.Cos(yaw)*MathF.Cos(pitch));
        var right=new Vector3(MathF.Cos(yaw),0,-MathF.Sin(yaw));
        var goal=focus+back*(distance*.71f)+right*.84f;
        var previous=focus;
        for(int i=1;i<=90;i++)
        {
            var point=focus.Lerp(goal,i/90f);
            if(Obstacle(point) || point.Y>7.05f) break;
            previous=point;
        }
        if(previous.DistanceTo(focus)<.9f) previous=focus+Vector3.Up*.06f;
        hero.Root.Visible=previous.DistanceTo(focus)>.7f;
        camera.Position=previous;
        camera.LookAt(previous-back*12+Vector3.Up*1.17f-right*.8f);
    }
}
