using Godot;
using TinySweet.Sim;
namespace TinySweet;

public partial class Shelter
{
    readonly List<Node3D> homeNodes=[];
    Node3D factory=null!,gun=null!,spark=null!;
    Walker guard=null!;
    readonly List<Node3D> indicators=[];
    bool outside;
    public float Hurt=>hurt;

    bool glass,inRoom;
    Node3D workshop=null!,garden=null!,bunk=null!;
    void SetFactory(bool active,bool greenhouse=false,bool room=false)
    {
        if(active==outside && glass==greenhouse && room==inRoom)return;
        if(factory==null && active) BuildFactory();
        outside=active;glass=greenhouse;inRoom=room;
        if(room && bunk==null)bunk=BuildRoom();
        if(bunk!=null)bunk.Visible=room;
        if(factory!=null)
        {
            factory.Visible=active;
            workshop.Visible=!glass;
            if(glass && garden==null)garden=BuildGarden();
            if(garden!=null)garden.Visible=glass;
            for(int i=0;i<indicators.Count;i++)
            {
                var c=caches[i];
                indicators[i].GetParent<Node3D>().Position=new(c.X,0,c.Y);
            }
            guard.Root.Visible=active && !glass;
            gun.Visible=active;
        }
        foreach(var n in homeNodes)n.Visible=!active && !room;
        foreach(var w in walkers)w.Root.Visible=!active && !room;
        Nearby=-1;
        Danger=false;
        Hit=Flash=hurt=0;
        CenterView();
    }
    private void BuildFactory()
    {
        factory=Group(this,0,0,0);
        var g=workshop=Group(factory,0,0,0);
        var rng=new Random(418);
        const string rust="b6542c", ochre="df9c38", blue="283e4b";
        B(g,Dark,0,-.24f,0,25,.35f,29);
        for(int i=-6;i<6;i++) for(int j=-7;j<7;j++)
        {
            string c=new[]{"606361","585e5c","666a65","535d5d"}[rng.Next(4)];
            B(g,c,i*2+1,-.061f,j*2+1,1.989f,.12f,1.989f);
            if(rng.Next(4)==0) B(g,"414947",i*2+1,.001f,j*2+1,.46f,.003f,.78f,rng.NextSingle()*3);
        }
        for(int s=-1;s<=1;s+=2)
        {
            var back=Group(g,0,0,14*s,s==1?Mathf.Pi:0);
            B(back,blue,0,4,-.26f,24.4f,8.5f,.52f);
            B(back,Iron,0,2,.01f,24,4,.09f);
            for(int j=-5;j<=5;j++){
                float x=j*2.13f;
                B(back,Slate,x,6,.08f,2.08f,2.76f,.14f);
                for(int k=0;k<4;k++) B(back,"!82b3b6",x-.473f+k%2*.935f,5.54f+k/2*1.17f,.17f,.855f,1.03f,.035f);
            }
            for(int i=-3;i<=3;i++) B(back,Edge,3.6f*i,2.1f,.18f,.16f,4.2f,.3f);
            B(back,Dark,0,2.3f,.35f,6.64f,4.6f,.38f);
            for(int j=0;j<21;j++) B(back,j%3==1?"475660":"43525b",0,.11f+j*.19f,.57f,5.88f,.171f,.14f);
            string accent=s==1?Aqua:"ff9f47";
            for(int a=-1;a<=1;a+=2)
            {
                B(back,rust,a*3.18f,2.2f,.49f,.37f,4.43f,.34f);
                B(back,"!"+accent,a*3.05f,2.2f,.7f,.078f,3.92f,.07f);
            }
            B(back,Dark,0,4.35f,.68f,5.5f,.98f,.25f);
            Sign(back,s==1?"撤 离    /    EXIT":"装 配 车 间    /    04",0,4.34f,.84f,.51f,accent);
            Sign(back,s==1?"07":"04",0,2.14f,.68f,1.85f,"c6d2c9");
            Lamp(back,accent,0,3.12f,1.38f,6,1.8f);
            var wall=Group(g,s*12,0,0,-s*Mathf.Pi/2);
            B(wall,Slate,0,4.1f,-.3f,28,8.5f,.6f);
            B(wall,"374b51",0,1.28f,.01f,28,2.55f,.08f);
            B(wall,rust,0,2.6f,.06f,28,.26f,.06f);
            for(int j=-3;j<=3;j++)
            {
                float x=j*4.2f;
                B(wall,Iron,x,4,.2f,.43f,8,.58f);
                B(wall,Edge,x,4,.51f,.55f,8,.1f);
                B(wall,ochre,x,.82f,.54f,.58f,1.41f,.2f);
                for(int k=0;k<3;k++) B(wall,Dark,x,.4f+k*.43f,.65f,.59f,.16f,.05f);
            }
            for(int j=0;j<3;j++) Tube(wall,j==0?rust:Steel,0,4.23f+j*.46f,.67f,.34f,28,1);
            for(int j=0;j<23;j++) B(g,"dfb458",3.24f*s,.006f,-12+j*1.07f,.09f,.012f,.79f);
            B(g,Dark,s*1.48f,.007f,0,.13f,.012f,27);
            B(g,"808b8b",s*1.48f,.019f,0,.068f,.018f,27);
        }
        B(g,Iron,0,8.37f,0,25,.24f,29);
        for(int j=-2;j<=2;j++)
        {
            float z=j*5.42f;
            B(g,Dark,0,7.63f,z,24.2f,.42f,.48f);
            B(g,rust,0,7.45f,z,24,.1f,.64f);
            for(int i=-1;i<=1;i++) {
                float x=i*7;
                Tube(g,Dark,x,6.86f,z,.042f,1.1f);
                Part(g,"cone",Dark,new(x,6.31f,z),new(1.4f,.4f,1.4f));
                Tube(g,"!fff1cb",x,6.12f,z,1.19f,.08f);
            }
        }
        B(g,ochre,0,5.39f,-3.7f,23.3f,.57f,.73f);
        B(g,Dark,0,5.05f,-3.7f,23.3f,.1f,.79f);
        B(g,Iron,4,5.28f,-3.7f,1.76f,.96f,1.15f);
        for(int s=-1;s<=1;s+=2) Tube(g,Dark,4+s*.23f,4.25f,-3.7f,.06f,1.7f);
        B(g,ochre,4,3.51f,-3.7f,.76f,.47f,.47f);
        foreach(var rect in shelves)
        {
            Vector2 p=rect.GetCenter();
            float x=p.X,z=p.Y,w=rect.Size.X,d=rect.Size.Y;
            B(g,blue,x,1.6f,z,w,3.2f,d);
            for(int j=0;j<=3;j++) B(g,rust,x,.16f+j*.97f,z,w+.05f,.104f,d+.05f);
            for(int a=-1;a<=1;a+=2) for(int b=-1;b<=1;b+=2)
                B(g,ochre,x+a*(w/2-.066f),1.63f,z+b*(d/2-.06f),.17f,3.26f,.17f);
            for(int j=0;j<3;j++)
            {
                B(g,"405867",x, .64f+j*.97f,z,w*.76f,.71f,d+.08f);
                B(g,Steel,x,.68f+j*.97f,z,w+.08f,.46f,d*.85f);
            }
            B(g,Dark,x,2.47f,z+d/2+.07f,1.48f,.48f,.065f);
            Sign(g,"F  /  "+(Array.IndexOf(shelves,rect)+1).ToString("00"),x,2.47f,z+d/2+.12f,.26f,"e8d9a2");
        }
        B(g,rust,-9.2f,2.54f,-1.95f,5.2f,1.92f,1.06f);
        B(g,Dark,-9.2f,2.32f,-1.95f,4.6f,.82f,1.11f);
        Sign(g,"维修通道    /    1.6 m",-9.2f,2.32f,-1.38f,.33f,GoldText);
        B(g,"!"+Warm,-9.2f,1.61f,-1.93f,4.5f,.048f,1.08f);
        Lamp(g,"ffc780",-9.12f,1,-1.95f,4,1.12f);
        B(g,Iron,0,.36f,5,4,.72f,.8f);
        B(g,ochre,0,.67f,5,4,.12f,.84f);
        for(int j=0;j<12;j++)
            Part(g,"box","ffb943",new(-1.77f+j*.32f,.34f,5),new(.163f,.49f,.82f),new(0,0,-.38f));
        for(int i=0;i<caches.Length;i++)
        {
            var c=caches[i];
            var bin=Group(factory,c.X,0,c.Y);
            B(bin,Dark,0,.44f,0,1.2f,.88f,.88f);
            B(bin,"5d7358",0,.46f,0,1.23f,.68f,.91f);
            foreach(float a in new[]{-.4f,.4f}) B(bin,Iron,a,.49f,0,.135f,.93f,.955f);
            var top=Group(bin,0,.92f,0);
            B(top,ochre,0,0,0,1.265f,.17f,.96f);
            B(top,"!"+Warm,0,.014f,0,.43f,.089f,1.016f);
            B(top,"!"+Warm,0,.086f,0,.48f,.025f,.19f);
            indicators.Add(top);
        }
        for(int s=-1;s<=1;s+=2) B(g,"!"+Aqua,2.55f*s,.029f,12,.083f,.02f,3.1f);
        B(g,"!"+Aqua,0,.029f,10.47f,5.15f,.02f,.083f);
        guard=Person("a43932",0,-8,false);
        B(guard.Torso,Dark,0,.89f,.276f,.49f,.17f,.088f);
        B(guard.Torso,"!ff5726",0,.93f,.327f,.32f,.042f,.02f);
        guard.Arms[0].Rotation=new(-1.29f,0,0);
        B(guard.Torso,Dark,-.32f,.34f,.58f,.17f,.19f,.79f);
        gun=Group(hero.Torso,-.36f,.347f,.53f);
        B(gun,Dark,0,0,0,.157f,.192f,.79f);
        B(gun,"a16543",0,-.068f,-.4f,.135f,.15f,.31f);
        Tube(gun,Rubber,0,0,.57f,.074f,.49f,2);
        B(gun,Iron,0,-.18f,.11f,.103f,.31f,.18f);
        traces=[new Trace(this,false),new Trace(this,true)];
        spark=Group(gun,0,0,.91f);
        Part(spark,"oval","!ffbe45",new(),new(.15f,.14f,.36f));
    }
    const string GoldText="ffe4a0";
}
