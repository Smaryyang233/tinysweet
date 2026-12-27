using Godot;
using TinySweet.Sim;
namespace TinySweet;

public partial class Shelter
{
    readonly Rect2[] beds=[
        new(-7.7f,-10,2.6f,6.6f),new(-7.7f,-1.2f,2.6f,6.8f),
        new(5.1f,-10,2.6f,6.6f),new(5.1f,-1.2f,2.6f,6.8f),
        new(-1.42f,-7.9f,2.84f,6.2f),new(-1.42f,1.5f,2.84f,4.2f)];
    readonly Vector2[] baskets=[new(-2.6f,7.6f),new(3.4f,3),new(-9.5f,1),new(9.6f,-6),new(-3.1f,-6.2f),new(2,-10.8f)];
    public bool AtMarket=>!outside && !inRoom && hero.Root.Position.X>2.25f && Math.Abs(hero.Root.Position.Z)<1.85f;
    public bool AtRoomDoor=>!outside && !inRoom && hero.Root.Position.Z>6 && Math.Abs(hero.Root.Position.X)<2;
    public bool AtGardenGate=>NearGate && hero.Root.Position.X>1.22f;
    static bool RoomClear(Vector2 p)=>Math.Abs(p.X)<4.4f && Math.Abs(p.Y)<4.3f &&
        !(p.X< -1.48f && p.Y<1.85f) && !(p.X>1.5f && p.Y< -1.7f) && !(p.X>3 && p.Y<1.65f);

    Node3D BuildGarden()
    {
        var g=Group(factory,0,0,0);
        const string frame="234e49",soil="573f2d",green="427951";
        B(g,"776d52",0,-.12f,0,25,.22f,29);
        var rng=new Random(93);
        for(int i=-5;i<=5;i++)
        for(int j=-6;j<=6;j++)
        {
            float x=i*2.18f,z=j*2.18f;
            B(g,rng.Next(3)==0?"817f68":"8e8d77",x,-.04f,z,2.15f,.076f,2.15f);
            if(i%3==0)B(g,"a3b461",x-.93f,.008f,z,.06f,.014f,2.18f);
        }
        for(int side=-1;side<=1;side+=2)
        {
            var end=Group(g,0,0,13.75f*side,side==1?Mathf.Pi:0);
            B(end,frame,0,2.7f,0,24.4f,5.6f,.23f);
            B(end,"!a7dcd1",0,4.1f,.15f,24,2.65f,.1f);
            for(int i=-6;i<=6;i++)B(end,frame,i*1.95f,4.1f,.24f,.14f,2.85f,.18f);
            B(end,"32564b",0,2.46f,.33f,6.6f,1.04f,.16f);
            Sign(end,side==1?"南门   /   撤离":"05    废弃温室",0,2.49f,.43f,.54f,"fff6cd");
            B(g,frame,side*12,1.02f,0,.32f,2.1f,28);
            B(g,"!b7dfcb",side*12,3.91f,0,.12f,3.9f,28);
            B(g,green,side*11.79f,2.15f,0,.26f,.23f,28);
            for(int j=-7;j<=7;j++)
            {
                B(g,frame,side*11.85f,3,j*2,.2f,6,.16f);
                var roof=Group(g,side*6,7.27f,j*2);
                roof.Rotation=new(0,0,-side*.24f);
                B(roof,"!94c8c4",0,.12f,0,12.42f,.12f,2.02f);
                B(roof,frame,0,-.04f,0,12.5f,.22f,.18f);
                B(roof,frame,0,-.04f,0,.14f,.21f,2.03f);
            }
            B(g,"!"+Aqua,2.54f*side,.04f,12,.09f,.04f,3.2f);
            Tube(g,"427168",side*3.6f,4.7f,0,.13f,26,2);
        }
        B(g,"!"+Aqua,0,.04f,10.47f,5.2f,.04f,.11f);
        for(int k=0;k<beds.Length;k++)
        {
            var rect=beds[k];var p=rect.GetCenter();var d=rect.Size;
            B(g,"81553a",p.X,.48f,p.Y,d.X,.96f,d.Y);
            B(g,soil,p.X,.97f,p.Y,d.X-.16f,.1f,d.Y-.12f);
            foreach(int side in new[]{-1,1})
            {
                B(g,frame,p.X+d.X*.45f*side,1.14f,p.Y,.15f,2.28f,.13f);
                B(g,"a5865b",p.X+d.X*.48f*side,.84f,p.Y,.1f,.14f,d.Y);
            }
            B(g,frame,p.X,2.3f,p.Y,d.X,.11f,d.Y*.17f);
            for(int j=0;j<36;j++)
            {
                var x=p.X+(rng.NextSingle()-.5f)*(d.X-.43f);
                var z=p.Y+(rng.NextSingle()-.5f)*(d.Y-.48f);
                float h=.6f+rng.NextSingle()*.89f;
                Part(g,"oval",j%3==0?"8fb947":j%3==1?"437944":"638f39",new(x,1+h*.4f,z),
                    new(.45f,h,.47f),new(.33f,rng.NextSingle()*3,.46f));
                if(j%3==0)Part(g,"oval",j%2==0?"f08730":"c64a2d",new(x,1.34f,z+.23f),new(.23f,.24f,.24f));
            }
            var marker=Group(g,p.X,2.54f,p.Y+d.Y/2);
            B(marker,frame,0,0,0,1.71f,.57f,.1f);
            Sign(marker,$"G  /  {k+1:00}",0,0,.06f,.31f,"f7f2ce");
        }
        Lamp(g,"fff0ba",0,4,6,12,3.4f);
        Lamp(g,"d7ffc7",0,4,-6,12,3.1f);
        return g;
    }

    Node3D BuildRoom()
    {
        var g=Group(this,0,0,0);
        for(int i=-7;i<=7;i++)B(g,i%2==0?"825a43":"906b52",i*.67f,-.06f,0,.66f,.12f,10);
        foreach(int side in new[]{-1,1})
        {
            B(g,"465859",0,2.5f,4.96f*side,10,5,.21f);
            B(g,"536766",4.96f*side,2.5f,0,.21f,5,10);
            B(g,Iron,0,.43f,4.78f*side,10,.84f,.17f);
        }
        B(g,Dark,0,4.97f,0,10,.13f,10);
        B(g,"!ffe5b8",0,4.82f,0,2.4f,.1f,.48f);
        B(g,Iron,0,2.5f,-4.78f,4.7f,2.25f,.22f);
        for(int i=-1;i<=1;i++)B(g,"!8ecabe",i*1.47f,2.55f,-4.63f,1.35f,1.94f,.1f);
        B(g,"1e3f41",0,1.02f,-4.6f,3.41f,.54f,.09f);
        Sign(g,"07-B    /    个人宿舍",0,1.02f,-4.53f,.3f,Cream);
        B(g,"335559",0,.017f,.4f,3.16f,.03f,4.45f);
        for(int i=-1;i<=1;i+=2)B(g,"cc975c",0,.04f,.4f+1.96f*i,3.09f,.03f,.074f);
        B(g,Iron,-3.33f,.36f,-.86f,2.45f,.72f,4.14f);
        B(g,Cream,-3.33f,.86f,-.86f,2.44f,.29f,4.11f);
        B(g,"648e91",-3.33f,1.06f,-.29f,2.42f,.16f,2.88f);
        B(g,"cf8a4c",-3.33f,1.15f,.67f,2.44f,.04f,.39f);
        Part(g,"oval","fff0c8",new(-3.33f,1.09f,-2.35f),new(1.95f,.39f,.85f));
        B(g,"734831",3.27f,.64f,-3.45f,2.7f,1.28f,1.55f);
        B(g,"bf8d5a",3.27f,1.32f,-3.45f,2.87f,.13f,1.72f);
        Tube(g,"!ffbb68",2.5f,1.71f,-3.42f,.36f,.63f);
        for(int i=0;i<2;i++)
        {
            B(g,"40505c",4.04f,1.4f,i*1.28f-.72f,1.25f,2.8f,1.24f);
            B(g,"e1bd7a",3.38f,1.56f,i*1.28f-.72f,.06f,.33f,.12f);
        }
        Lamp(g,"ffb570",2.35f,2.1f,-3.19f,5,4.2f);
        Lamp(g,"ffe2c8",0,3.8f,0,9,3.3f);
        return g;
    }
    void BuildStall()
    {
        var stall=Group(this,5.25f,0,0,-Mathf.Pi/2);
        B(stall,"774837",0,.57f,0,3.36f,1.14f,1.12f);
        B(stall,"c28850",0,1.17f,0,3.51f,.13f,1.27f);
        for(int i=0;i<9;i++)
        {
            string c=i%2==0?"b54e37":"e4cf9c";
            B(stall,c,i*.41f-1.64f,2.84f,0,.41f,.12f,1.97f);
            B(stall,c,i*.41f-1.64f,2.7f,.94f,.41f,.34f,.11f);
            Part(stall,"oval",i%2==0?"b5c458":"d85d35",new(i*.33f-1.35f,1.43f,.25f),new(.39f,.41f,.4f));
        }
        foreach(int i in new[]{-1,1})B(stall,Iron,1.55f*i,1.43f,0,.15f,2.86f,.14f);
        B(stall,Dark,0,2.17f,.51f,2.93f,.62f,.1f);
        Sign(stall,"市 集   /   MARKET",0,2.17f,.575f,.27f,GoldText);
        Block(5.25f,0,1.4f,3.62f);
        var dorm=Group(this,0,0,9.31f,Mathf.Pi);
        B(dorm,"38555b",0,1.74f,0,3.71f,3.48f,.22f);
        Sign(dorm,"07-B   /   宿舍",0,2.55f,.14f,.35f,Cream);
        B(dorm,"!"+Aqua,0,3.2f,.13f,3.5f,.067f,.05f);
        B(this,Dark,2.18f,1.25f,-8.03f,2.21f,.52f,.15f);
        Sign(this,"05   温室  →",2.18f,1.25f,-7.94f,.246f,"a9f8ae");
    }

    void PositionNeighbors(World world,Vector2 player,double phase)
    {
        for(int i=0;i<walkers.Count;i++)
        {
            var w=walkers[i];
            w.Root.Visible=world.Working(i) || (i==1 && world.Absent && world.Working(4));
            if(!w.Root.Visible)continue;
            Vector2 p=i switch {
                0=>new(-1.92f,.12f),
                1=>world.Absent?new(-2.32f,-5.45f):new(3.55f,-.92f),
                2=>new(-2.54f,4.75f),
                3=>world.Substitute && world.Time<900?new(3.55f,-.92f):new(2.5f,4.17f),
                4=>new(-2.75f,-3.88f),
                _=>new(3.47f,.99f)};
            float t=(float)phase*.48f+i;
            if(i>0)p.Y+=.35f*MathF.Sin(t);
            if(i>0 && p.DistanceTo(player)<.8f)p.X-=Math.Sign(p.X)*.85f;
            w.Root.Position=new(p.X,0,p.Y);
            w.Root.Rotation=new(0,i==0?.97f:p.X>0?-1.48f:1.48f,0);
            Animate(w,t*10,i==0?0:.31f);
        }
    }
}
