using Godot;
using TinySweet.Sim;
namespace TinySweet;

public partial class Shelter
{
    const float HoldTime=.23f, VaultTime=.69f;
    float heldJump=-1, vaultElapsed;
    record Crossing(Vector2 From,Vector2 To,float Top);
    Crossing? crossing;
    public bool Vaulting=>crossing!=null;
    public float VaultProgress=>Vaulting?vaultElapsed/VaultTime:0;
    public bool VaultAvailable {get;private set;}
    public void ClearHeld()
    {
        heldJump=-1;
        Aim(false);
    }
    void ResetAction()
    {
        ClearHeld();
        crossing=null;
        zoomAim=0;
        ResetTraces();
    }

    // Probe the actual front face, not the wider collision margin around the character.
    Crossing? FindCrossing(World w)
    {
        if(!w.Raid.Active || Vaulting || !w.Grounded || w.Crouched || w.Height>.01f || w.Incident!=Outcome.None)return null;
        var start=new Vector2(w.PlayerX,w.PlayerZ);
        var forward=Vector2.Up.Rotated(-yaw);
        var facing=hero.Root.Basis.Z;
        if(forward.Dot(new Vector2(facing.X,facing.Z))<.85f)return null;
        Rect2 obstacle=default;
        float top=0,entry=0;
        for(int i=1;i<=24;i++)
        {
            var p=start+forward*(i*.05f);
            if(barrier.HasPoint(p)){obstacle=barrier;top=LowTop;}
            else foreach(var c in caches)
            {
                var box=Chest(c);
                if(box.HasPoint(p)){obstacle=box;top=1.04f;break;}
            }
            if(top>0){entry=i*.05f;break;}
            if(Solid(p,0) || passage.HasPoint(p))return null;
        }
        if(top==0)return null;
        // Require a real crossing, enough clearance for the whole body, and a clear landing.
        var footprint=obstacle.Grow(.36f);
        float through=0;
        for(int i=1;i<=62;i++)
        {
            float distance=i*.05f;
            var p=start+forward*distance;
            if(Solid(p,.34f) || LowRoof(w,p) || (Ground(w,p)>0 && !footprint.HasPoint(p)) ||
                (w.Raid.GuardHealth>0 && p.DistanceSquaredTo(new(w.Raid.GuardX,-8))<1.45f*1.45f))return null;
            if(obstacle.HasPoint(p))through+=.05f;
            if(distance<entry || footprint.HasPoint(p))continue;
            if(through<.35f || Ground(w,p)>0 || !CanMove(w,p))return null;
            return new(start,p,top);
        }
        return null;
    }
    public void StartJump(World w)
    {
        if(heldJump>=0 || Vaulting)return;
        if(FindCrossing(w)==null)Jump(w);
        else heldJump=0;
    }
    public void EndJump(World w,bool enabled)
    {
        if(heldJump>=0 && enabled)Jump(w);
        heldJump=-1;
    }
    void AdvanceTraversal(World w,float dt,bool controlled,ref Vector2 pos)
    {
        if(heldJump>=0 && controlled && (heldJump+=dt)>=HoldTime)
        {
            heldJump=-1;
            // Turning away during the hold must not reuse a stale target.
            crossing=FindCrossing(w);
            if(crossing==null)return;
            vaultElapsed=0;
            Aim(false);
            w.Breath=Math.Max(0,w.Breath-10);
        }
        if(crossing is not Crossing path)return;
        vaultElapsed=Math.Min(VaultTime,vaultElapsed+dt);
        float t=vaultElapsed/VaultTime;
        float x=Math.Clamp((t-.22f)/.56f,0,1);
        x=x*x*(3-2*x);
        pos=path.From.Lerp(path.To,x);
        float lift=Math.Clamp(Math.Min(t,1-t)/.22f,0,1);
        w.Height=path.Top*lift*(2-lift)+.19f*MathF.Sin(Mathf.Pi*t);
        w.Grounded=false;
        w.VerticalSpeed=0;
        if(t>=1 || w.Incident!=Outcome.None)
        {
            w.Height=Ground(w,pos);
            w.Grounded=true;
            crossing=null;
        }
    }
}
