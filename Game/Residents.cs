using Godot;
using TinySweet.Sim;
namespace TinySweet;

public partial class Shelter
{
    Node3D hardHat=null!,rucksack=null!;
    readonly Dictionary<long,Node3D> parcels=new();
    void Equipment(World w)
    {
        if(gun!=null)gun.Visible=w.Raid.Active && w.Worn(Gear.Holster)!=0;
        rucksack.Visible=w.Worn(Gear.Back)!=0;
        hardHat.Visible=w.Worn(Gear.Head)!=0;
        foreach(var id in parcels.Keys.Where(n=>!w.Places.TryGetValue(n,out var p)||p.Parent!=w.Site).ToArray())
        {
            parcels[id].QueueFree();
            parcels.Remove(id);
        }
        foreach(var id in w.Children(w.Site))
        {
            var p=w.Places[id];
            if(!parcels.TryGetValue(id,out var parcel))
            {
                parcel=parcels[id]=Group(this,0,0,0);
                B(parcel,"726947",0,.18f,0,.59f,.36f,.44f);
                B(parcel,Dark,0,.19f,0,.14f,.39f,.46f);
                B(parcel,"!"+Warm,0,.41f,0,.27f,.043f,.09f);
            }
            parcel.Visible=true;
            parcel.Position=new(p.FloorX,Ground(w,new(p.FloorX,p.FloorZ)),p.FloorZ);
        }
    }
    sealed record Walker(Node3D Root,Node3D Torso,Node3D[] Legs,Node3D[] Arms,Node3D[] Knees,Node3D[] Boots);
    Walker Person(string coat,float x,float z,bool player)
    {
        var root=Group(this,x,0,z,player?Mathf.Pi:0);
        var torso=Group(root,0,.75f,0);
        Node3D[] legs=new Node3D[2], arms=new Node3D[2], knees=new Node3D[2], boots=new Node3D[2];
        string pants=player?"273940":"364349";
        // Jacket, collar and utility belt
        Part(torso,"cone",coat,new(0,.29f,0),new(.74f,.61f,.52f));
        B(torso,coat,0,.41f,0,.58f,.33f,.42f);
        B(torso,Rubber,0,.045f,0,.64f,.115f,.49f);
        B(torso,Steel,0,.045f,.25f,.17f,.088f,.035f);
        Tube(torso,player?"b64b22":Dark,0,.61f,0,.53f,.154f);
        B(torso,Dark,0,.32f,.246f,.027f,.38f,.03f);
        B(torso,Cream,-.15f,.405f,.218f,.148f,.066f,.039f);
        // Rounded head with fitted cap, ears, goggles and chin strap.
        Part(torso,"oval","bd825d",new(0,.9f,.039f),new(.53f,.53f,.49f));
        Part(torso,"oval","392d28",new(0,.98f,-.031f),new(.55f,.5f,.5f));
        B(torso,"482f27",0,.8f,.25f,.082f,.012f,.019f);
        for(int i=0;i<2;i++)
        {
            int s=i*2-1;
            B(torso,Dark,s*.1f,.93f,.264f,.045f,.068f,.032f);
            B(torso,player?Iron:"ba8058",s*.255f,.891f,.01f,.084f,.168f,.148f);
            var leg=legs[i]=Group(root,.161f*s,.755f,0);
            B(leg,pants,0,-.16f,0,.262f,.349f,.298f);
            var knee=knees[i]=Group(leg,0,-.34f,0);
            B(knee,pants,0,-.10f,0,.253f,.297f,.29f);
            B(knee,"415057",0,-.026f,.089f,.264f,.17f,.162f);
            var foot=boots[i]=Group(knee,0,-.34f,0);
            B(foot,Rubber,0,.08f,.04f,.285f,.254f,.405f);
            B(foot,"332c29",0,-.04f,.04f,.297f,.061f,.424f);
            var arm=arms[i]=Group(torso,s*.38f,.47f,0);
            arm.Rotation=new(0,0,s*.105f);
            Part(arm,"oval",coat,new(0,-.16f,0),new(.24f,.568f,.296f));
            Tube(arm,Cream,0,-.194f,0,.255f,.06f);
            Tube(arm,Dark,0,-.4f,0,.222f,.18f);
            Part(arm,"oval",player?Rubber:"b58564",new(0,-.527f,.032f),new(.21f,.226f,.21f));
        }
        if(player)
        {
            hardHat=Group(torso,0,0,0);
            rucksack=Group(torso,0,0,0);
            Part(hardHat,"oval","e7902c",new(0,1.071f,0),new(.65f,.389f,.611f));
            Tube(hardHat,"f2a333",0,1.02f,.033f,.696f,.081f);
            Tube(hardHat,Iron,0,1.09f,0,.629f,.077f);
            B(hardHat,Iron,0,1.105f,.323f,.224f,.129f,.081f);
            B(hardHat,"!fffbe0",0,1.105f,.367f,.154f,.079f,.018f);
            B(hardHat,"!"+Aqua,0,1.1f,-.31f,.194f,.05f,.033f);
            B(rucksack,"393e31",0,.289f,-.298f,.6f,.724f,.306f);
            B(rucksack,"72724e",0,.326f,-.443f,.548f,.576f,.137f);
            B(rucksack,"949163",0,.528f,-.472f,.57f,.179f,.135f);
            for(int s=-1;s<=1;s+=2){
                B(rucksack,"383931",.18f*s,.309f,-.534f,.066f,.601f,.033f);
                B(rucksack,Steel,.18f*s,.371f,-.566f,.082f,.086f,.025f);
            }
            B(rucksack,"bd543c",0,.189f,-.535f,.22f,.181f,.041f);
            B(rucksack,Cream,0,.193f,-.56f,.139f,.046f,.014f);
            B(rucksack,Cream,0,.193f,-.56f,.045f,.139f,.014f);
            Tube(rucksack,Steel,.328f,.24f,-.31f,.155f,.411f);
            Tube(rucksack,Dark,.328f,.479f,-.31f,.088f,.081f);
            Tube(rucksack,Iron,-.305f,.661f,-.31f,.019f,.64f);
            Tube(rucksack,Orange,-.305f,.99f,-.31f,.031f,.058f);
        }
        else {
            Part(torso,"oval",coat,new(0,1.116f,0),new(.58f,.268f,.59f));
            Tube(torso,coat,0,1.061f,0,.59f,.142f);
            B(torso,coat,0,1.02f,.219f,.476f,.046f,.269f);
        }
        return new(root,torso,legs,arms,knees,boots);
    }
    void Animate(Walker w,float cycle,float intensity)
    {
        float swing=MathF.Sin(cycle)*intensity;
        for(int i=0;i<2;i++)
        {
            float side=i*2-1;
            w.Legs[i].Rotation=new(side*swing*.57f,0,0);
            w.Arms[i].Rotation=new(-side*swing*.51f,0,side*.11f);
        }
        w.Torso.Position=new(0,.75f+Math.Abs(swing)*.041f,0);
    }
    bool Clear(Vector2 p)=>Math.Abs(p.X)<9.04f && Math.Abs(p.Y)<9.04f && !blocks.Any(r=>r.HasPoint(p));
    public void UpdateScene(World world,float dt,double phase,bool controlled,Vector2? testDirection=null,bool? testCrouch=null)
    {
        SetFactory(world.Raid.Active);
        Equipment(world);
        Move(world,dt,controlled,testDirection,testCrouch);
        if(world.Raid.Active)
        {
            Location=AtExit?"南门撤离区":"装配车间";
            NearLan=false;
            FactoryCamera();
            return;
        }
        var player=new Vector2(world.PlayerX,world.PlayerZ);
        hero.Root.Visible=true;
        Location=Math.Abs(player.X)>3 ? (player.Y<0 ? (player.X<0?"医疗站":"公共厨房") : (player.X<0?"维修间":"种植室")) :
            player.Y < -5?"七号闸门":"中央大厅";
        for(int i=0;i<walkers.Count;i++)
        {
            var w=walkers[i];
            float t=(float)phase*.5f+i*2.34f;
            int s=i%2==0?-1:1;
            float z=i switch {0=>.12f,1=>-1.18f,2 or 3=>-4.63f,4 or 5=>5.65f,_=>7.62f};
            float x=i==0?-1.92f:s*(i>=6?1.98f:3f);
            if(i>0) z+=1.42f*MathF.Sin(t);
            if(i>0 && Math.Abs(z-player.Y)<1.25f && Math.Abs(x-player.X)<.96f)
                x-=s*(1.25f-Math.Abs(z-player.Y))*.8f;
            w.Root.Position=new(x,0,z);
            w.Root.Rotation=new(0,i==0?.97f:MathF.Cos(t)>0?0:Mathf.Pi,0);
            Animate(w,t*10, i==0?0:MathF.Abs(MathF.Cos(t)));
        }
        NearLan=hero.Root.Position.DistanceTo(walkers[0].Root.Position)<3.25f;
        UpdateCamera();
    }

    void UpdateCamera()
    {
        Vector3 focus=new Vector3(hero.Root.Position.X,1.51f+cameraLift-.58f*bend,hero.Root.Position.Z);
        var beam=new Vector3(MathF.Sin(yaw)*MathF.Cos(pitch),MathF.Sin(pitch),MathF.Cos(yaw)*MathF.Cos(pitch));
        // Shorten the camera boom against the building and lift it in tight corners.
        float length=Math.Min(distance,5.85f/beam.Y);
        for(float t=.45f;t<=length;t+=.15f)
        {
            var at=focus+beam*t;
            if(Math.Abs(at.X)>9.1f || Math.Abs(at.Z)>9.1f ||
               (at.Z< -7.4f && Math.Abs(at.X)<3.3f) ||
               (at.Y<4.16f && blocks.Take(5).Skip(1).Any(b=>b.HasPoint(new(at.X,at.Z)))))
            {length=Math.Max(.85f,t-.16f);break;}
        }
        float rise=Math.Max(0,2.85f-length);
        camera.Position=focus+beam*length+Vector3.Up*rise;
        camera.LookAt(focus);
    }
}
