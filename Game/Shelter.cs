using Godot;
using TinySweet.Sim;
namespace TinySweet;

// Room coordinates are in metres, with the vault on the negative Z wall.
public partial class Shelter : Node3D
{
    const string Iron="29383f", Edge="53636b", Slate="354950", Dark="13252d", Cream="e4e0c9",
        Orange="e77a35", Aqua="51fbe2", Warm="ffcc78", Steel="849394", Rubber="162127";
    readonly Dictionary<string,StandardMaterial3D> materials=new();
    readonly Dictionary<string,Mesh> meshes=new();
    readonly List<Rect2> blocks=[];
    readonly Camera3D camera=new(){Fov=58,Near=.05f,Far=80};
    readonly List<Walker> walkers=[];
    readonly Font lettering=new SystemFont{FontNames=["Microsoft YaHei UI","Microsoft YaHei","Arial"],FontWeight=800};
    Walker hero=null!;
    float yaw, pitch=.32f, distance=5.5f, step;
    public string Location {get;private set;}="中央大厅";
    public bool NearLan {get;private set;}
    public bool IsMoving {get;private set;}
    public void Orbit(Vector2 d)
    {
        yaw-=d.X*.005f;
        pitch=Math.Clamp(pitch+d.Y*.004f,outside?-.56f:.08f,1.25f);
    }
    public void Zoom(float amount)=>distance=Math.Clamp(distance+amount,2.8f,10);
    public void CenterView() { yaw=0; pitch=outside?.16f:.32f; distance=5.5f; }
    public void TitleView(double time)
    {
        SetFactory(false);
        foreach(var parcel in parcels.Values)parcel.Visible=false;
        rucksack.Visible=hardHat.Visible=true;
        hero.Root.Visible=true; hero.Torso.Rotation=Vector3.Zero;
        float drift=.075f*MathF.Sin((float)time*.31f);
        camera.Fov=42;
        camera.Position=new(-.76f+drift,1.58f,5.15f);
        camera.LookAt(new Vector3(-1.53f,1.32f,0));
        hero.Root.Position=new(.07f,0,2);
        hero.Root.Rotation=new(0,-2.12f,0);
        Animate(hero,0,0);
        hero.Torso.Position=new(0,.75f+.009f*MathF.Sin((float)time*2),0);
        foreach(var walker in walkers) walker.Root.Visible=false;
    }
    public void EnterWorld()
    {
        ResetAction();
        camera.Fov=58;
        hero.Root.Rotation=new(0,Mathf.Pi,0);
        foreach(var walker in walkers) walker.Root.Visible=!outside && !inRoom;
        CenterView();
    }

    Node3D Group(Node3D parent,float x,float y,float z,float angle=0)
    {
        var g=new Node3D{Position=new(x,y,z),Rotation=new(0,angle,0)};
        parent.AddChild(g);return g;
    }
    StandardMaterial3D Mat(string color)
    {
        if(materials.TryGetValue(color,out var existing)) return existing;
        bool glow=color[0]=='!';
        var c=new Color(color.TrimStart('!'));
        var mat=new StandardMaterial3D{AlbedoColor=c,Roughness=.79f};
        if(glow) {mat.EmissionEnabled=true;mat.Emission=c;mat.EmissionEnergyMultiplier=1.15f;}
        materials[color]=mat;
        return mat;
    }
    MeshInstance3D Part(Node3D parent,string kind,string color,Vector3 pos,Vector3 size,Vector3 rot=default)
    {
        if(!meshes.TryGetValue(kind,out var mesh))
        {
            mesh=kind switch
            {
                "tube"=>new CylinderMesh{Height=1,TopRadius=.5f,BottomRadius=.5f,RadialSegments=24,Rings=1},
                "oval"=>new SphereMesh{Radius=.5f,Height=1,RadialSegments=12,Rings=6},
                "cone"=>new CylinderMesh{Height=1,TopRadius=.33f,BottomRadius=.5f,RadialSegments=10,Rings=1},
                "ring"=>new TorusMesh{OuterRadius=.5f,InnerRadius=.477f,Rings=48,RingSegments=6},
                _=>new BoxMesh{Size=Vector3.One}
            };
            meshes.Add(kind,mesh);
        }
        var m=new MeshInstance3D{Mesh=mesh,MaterialOverride=Mat(color),Position=pos,Rotation=rot,Scale=size};
        // The directional key represents the ceiling lights. Keep the roof out of their shadow pass.
        if(color.StartsWith('!') || size.Y<.025f || pos.Y>7.4f)
            m.CastShadow=GeometryInstance3D.ShadowCastingSetting.Off;
        parent.AddChild(m);
        return m;
    }
    MeshInstance3D B(Node3D p,string c,float x,float y,float z,float w,float h,float d,float angle=0)
        =>Part(p,"box",c,new(x,y,z),new(w,h,d),new(0,angle,0));
    void Tube(Node3D p,string c,float x,float y,float z,float d,float h,int axis=0)
        =>Part(p,"tube",c,new(x,y,z),new(d,h,d),axis switch {1=>new(0,0,Mathf.Pi/2),2=>new(Mathf.Pi/2,0,0),_=>default});
    void Sign(Node3D p,string s,float x,float y,float z,float size,string color)
    {
        p.AddChild(new Label3D{Text=s,Position=new(x,y,z),Font=lettering,FontSize=100,PixelSize=size/100,
            Modulate=new Color(color),OutlineSize=0,DoubleSided=false,Shaded=false});
    }
    void Lamp(Node3D p,string c,float x,float y,float z,float range,float energy)
    {
        p.AddChild(new OmniLight3D{Position=new(x,y,z),LightColor=new Color(c),OmniRange=range,
            LightEnergy=energy*.44f,OmniAttenuation=.85f,LightSpecular=.3f});
    }
    void Block(float x,float z,float w,float d)=>blocks.Add(new Rect2(x-w/2,z-d/2,w,d).Grow(.34f));
    void Crate(Node3D p,float x,float y,float z,float size=1)
    {
        var g=Group(p,x,y,z);
        g.Scale=Vector3.One*size;
        B(g,"776044",0,.45f,0,1,.9f,1);
        B(g,"b48d58",0,.91f,0,1.04f,.06f,1.04f);
        for(int i=-1;i<=1;i+=2)
        {
            B(g,"493f32",.33f*i,.48f,0,.1f,.96f,1.055f);
            B(g,"b58c61",0,.46f+i*.34f,0,1.03f,.105f,1.03f);
        }
        B(g,Cream,0,.58f,.525f,.37f,.19f,.015f);
        for(int i=0;i<6;i++) B(g,Iron,-.116f+i*.046f,.58f,.536f,.02f,.115f,.01f);
    }
    void Floor()
    {
        B(this,Dark,0,-.26f,0,21,.4f,22);
        var rnd=new Random(71);
        for(int x=-5;x<5;x++) for(int z=-5;z<5;z++)
        {
            string c=new[]{"48575b","506064","4c5b5f","495c61"}[rnd.Next(4)];
            B(this,c,2*x+1,-.061f,2*z+1,1.984f,.12f,1.984f);
            for(int i=0;i<2;i++) B(this,"293b40",2*x+.1f+1.8f*i,.002f,2*z+.1f,.072f,.006f,.072f);
        }
        for(int k=-1;k<=1;k+=2)
        {
            B(this,"dbaa52",k*2.46f,.004f,0,.075f,.01f,19.5f);
            B(this,Iron,k*2.9f,.003f,0,.46f,.009f,19.5f);
            for(int j=0;j<86;j++) B(this,Dark,k*2.9f,.01f,j*.225f-9.57f,.37f,.01f,.086f);
            for(int j=-9;j<=9;j++) B(this,"dbaa52",k*2.23f,.004f,j,.09f,.01f,.5f);
            for(int j=-1;j<=1;j++) B(this,"d9d7ba",k*.28f,.007f,j*.42f-4.65f,.68f,.01f,.116f,-k*.51f);
        }
        Part(this,"ring","d9d7ba",new(0,.01f,0),new(4,.17f,4));
        Part(this,"ring",Orange,new(0,.01f,0),new(3.65f,.15f,3.65f));
    }
    void Wall(float x,float z,float a,bool vault)
    {
        var p=Group(this,x,0,z,a);
        B(p,Iron,0,4.1f,-.25f,20.4f,8.6f,.5f);
        B(p,"182930",0,1.2f,.02f,20,2.4f,.16f);
        for(int j=-4;j<=4;j++){
            float u=j*2.2f;
            B(p,Slate,u,3.55f,.04f,2.16f,2.6f,.11f);
            B(p,Edge,u,2.24f,.13f,2.18f,.13f,.11f);
            for(int k=0;k<6;k++) B(p,Dark,u,3.24f+k*.11f,.11f,1.25f,.057f,.04f);
        }
        for(int j=0;j<4;j++)
        {
            float u=-9+j*6;
            B(p,Edge,u,3.5f,.28f,.55f,7,.58f);
            B(p,Iron,u,2,.59f,.36f,4,.08f);
            B(p,Orange,u,1.5f,.65f,.36f,.7f,.08f);
            B(p,"!"+Aqua,u,3.75f,.64f,.13f,1.68f,.08f);
            B(p,Dark,u,5.22f,.31f,.9f,.47f,.83f);
        }
        for(int j=0;j<3;j++) {
            Tube(p,j==1?"ad5731":Steel,0,5.1f+j*.42f,.51f,.3f,20,1);
            for(int k=-4;k<=4;k++) Tube(p,Dark,k*2.4f,5.1f+j*.42f,.51f,.37f,.14f,1);
        }
        for(int j=-1;j<=1;j+=2)
        {
            float u=j*6.15f;
            B(p,Dark,u,4.52f,.6f,4.35f,.45f,.9f);
            B(p,"!fff0cb",u,4.42f,1.07f,3.5f,.13f,.1f);
            B(p,"!fff0cb",u,4.28f,.77f,3.5f,.12f,.45f);
        }
        if(!vault) return;
        Tube(p,Dark,0,2.73f,.63f,5.85f,.7f,2);
        Tube(p,Edge,0,2.73f,1,5.52f,.24f,2);
        Tube(p,Dark,0,2.73f,1.13f,4.96f,.13f,2);
        Tube(p,"253a40",0,2.73f,1.22f,4.58f,.15f,2);
        Part(p,"ring","!"+Aqua,new(0,2.73f,1.21f),new(4.86f,1,4.86f),new(Mathf.Pi/2,0,0));
        for(int j=0;j<20;j++)
        {
            float b=Mathf.Tau*j/20;
            float X=MathF.Sin(b)*2.67f,Y=2.73f+MathF.Cos(b)*2.67f;
            Part(p,"box",j%5==0?Orange:Steel,new(X,Y,1.17f),new(.48f,.33f,.31f),new(0,0,-b));
            Tube(p,Iron,X,Y,1.33f,.12f,.05f,2);
        }
        B(p,Iron,0,2.7f,1.32f,.075f,4.5f,.03f);
        Sign(p,"07",0,3.04f,1.37f,1.72f,"d7eee1");
        Sign(p,"S H E L T E R",0,1.94f,1.37f,.29f,Aqua);
        B(p,Dark,0,.12f,1.63f,5,.24f,1);
        for(int i=0;i<16;i++) B(p,"dc9943",-2.27f+i*.30f,.14f,2.14f,.15f,.18f,.03f);
        Lamp(p,"57dfef",0,3.2f,2.35f,5,.45f);
    }
    void Bay(int index)
    {
        int side=index%2==0?-1:1;
        int z=index<2?-5:5;
        var g=Group(this,6.6f*side,0,z,-side*.21f);
        string accent=new[]{"72d6ed","ffab55","ef7954","8cec9f"}[index];
        string title=new[]{"01   医疗站","02   公共厨房","03   维修间","04   种植室"}[index];
        B(g,Dark,0,.08f,0,5.45f,.16f,3.8f);
        B(g,"49534f",0,.17f,0,5.28f,.07f,3.68f);
        B(g,Slate,0,1.96f,-1.8f,5.3f,3.82f,.22f);
        for(int j=-1;j<=1;j+=2)
        {
            B(g,Edge,2.55f*j,1.99f,1.75f,.18f,3.94f,.18f);
            B(g,Iron,2.55f*j,.56f,1.75f,.29f,1.12f,.29f);
            B(g,accent,2.55f*j,1.13f,1.75f,.26f,.2f,.26f);
            B(g,Dark,0,3.9f,j*1.73f,5.55f,.19f,.37f);
            B(g,"!"+accent,j*2.09f,3.47f,1.88f,.53f,.12f,.13f);
        }
        B(g,Iron,0,3.5f,1.74f,5.29f,.68f,.23f);
        B(g,accent,0,3.15f,1.85f,5.25f,.045f,.06f);
        Sign(g,title,0,3.48f,1.88f,.42f,accent);
        B(g,"!fff4cf",0,3.75f,.18f,3.5f,.08f,.31f);
        Lamp(g,index==1?"ffd38c":accent,0,2.57f,.39f,5.7f,2.15f);
        if(index==0)
        {
            B(g,Cream,0,2.3f,-1.61f,1.34f,1.34f,.12f);
            B(g,"c34536",0,2.3f,-1.53f,.32f,1.06f,.08f);B(g,"c34536",0,2.3f,-1.53f,1.06f,.32f,.08f);
            foreach(float x in new[]{-1.29f,1.29f})
            {
                B(g,Iron,x,.57f,.12f,1.6f,.64f,2.64f);
                B(g,Cream,x,.95f,.12f,1.65f,.23f,2.67f);
                B(g,"437c8a",x,1.11f,.55f,1.69f,.15f,1.85f);
                Part(g,"oval","eadaba",new(x,1.16f,-.78f),new(1.22f,.28f,.72f));
            }
        }
        else if(index==3)
        {
            var rand=new Random(53);
            for(int j=0;j<3;j++) {
                float x=(j-1)*1.5f;
                B(g,"876044",x,.65f,.05f,1.22f,.87f,2.95f);
                B(g,Iron,x,1.11f,.05f,1.29f,.13f,3.02f);
                for(int k=0;k<24;k++)
                    Part(g,"oval",k%3==0?"b2ce59":"4e9854",new(x+rand.NextSingle()-.5f,1.4f,rand.NextSingle()*2.6f-1.25f),
                        new(.26f,.97f,.23f),new(rand.NextSingle(),0,rand.NextSingle()-0.5f));
            }
        }
        else
        {
            B(g,Edge,0,.66f,.84f,4.55f,1,1.42f);
            B(g,"b17d53",0,1.24f,.84f,4.77f,.17f,1.61f);
            for(int i=0;i<4;i++){
                float x=i*1.13f-1.7f;
                B(g,Iron,x,.73f,1.56f,1.01f,.7f,.04f);
                B(g,Steel,x,.94f,1.6f,.33f,.054f,.062f);
                B(g,Edge,x,2.18f,-1.35f,1.06f,1.29f,.55f);
                B(g,Iron,x+.35f,2.11f,-1.04f,.065f,.28f,.083f);
                if(index==1) {
                    Tube(g,Iron,x,1.55f,.84f,.73f,.4f);
                    Tube(g,Steel,x,1.76f,.84f,.78f,.083f);
                    Tube(g,"d8823b",x,1.81f,.84f,.65f,.04f);
                }
                else {
                    B(g,Dark,x,1.69f,.59f,.91f,.7f,.18f);
                    for(int n=0;n<5;n++) B(g,"!"+Aqua,x-.13f,1.51f+n*.09f,.69f,.33f+n*.05f,.029f,.025f);
                }
            }
        }
        Block(side*6.6f,z,5.95f,4.64f);
    }
    public override void _Ready()
    {
        var env=new Godot.Environment {
            BackgroundMode=Godot.Environment.BGMode.Color,BackgroundColor=new Color("192b36"),
            AmbientLightSource=Godot.Environment.AmbientSource.Color,AmbientLightColor=new Color("b5d0e2"),
            AmbientLightEnergy=.34f,TonemapMode=Godot.Environment.ToneMapper.Filmic,TonemapExposure=.94f };
        AddChild(new WorldEnvironment{Environment=env});
        AddChild(new DirectionalLight3D{RotationDegrees=new(-55,-34,0),LightColor=new Color("e4ecff"),
            LightEnergy=.51f,ShadowEnabled=true,DirectionalShadowMaxDistance=40,ShadowBias=.045f});
        Floor();
        B(this,Iron,0,8.26f,0,20.5f,.22f,20.5f);
        for(int i=-2;i<=2;i++)
        {
            B(this,Slate,0,7.95f,4*i,20,.51f,.42f);
            B(this,Dark,0,7.64f,4*i,6.23f,.21f,.65f);
            B(this,"!fff4da",0,7.51f,4*i,5.87f,.08f,.48f);
        }
        Wall(0,-10,0,true);Wall(0,10,Mathf.Pi,false);
        Wall(-10,0,Mathf.Pi/2,false);Wall(10,0,-Mathf.Pi/2,false);
        Block(0,-9,6,2.4f);
        for(int i=0;i<4;i++) Bay(i);
        for(int side=-1;side<=1;side+=2)
        {
            for(int i=0;i<3;i++) {
                float x=side*(7.35f+i%2*1.16f);
                Crate(this,x,i/2*.973f,.21f);
            }
            Block(side*7.93f,.21f,2.26f,1.07f);
            for(int j=0;j<3;j++) {
                float x=side*(4.2f+1.09f*j);
                Tube(this,Iron,x,.66f,8.26f,.96f,1.3f);
                Tube(this,Orange,x,.76f,8.26f,.97f,.47f);
                Tube(this,Edge,x,1.32f,8.26f,.99f,.07f);
            }
            Block(side*5.29f,8.26f,3.18f,1.03f);
            Lamp(this,"ffad56",side*3.7f,2.5f,-1.19f,4.5f,1.23f);
        }
        Lamp(this,"ffd397",0,4.64f,2.6f,5.3f,.86f);
        BuildStall();
        foreach(var n in GetChildren()) if(n is Node3D obj && n is not DirectionalLight3D) homeNodes.Add(obj);
        hero=Person(Orange,0,2,true);
        string[] coats=["53958c","9c5541","55748d","8870a1","ae883e","658250"];
        for(int i=0;i<coats.Length;i++)
        {
            var person=Person(coats[i],0,0,false);
            walkers.Add(person);
            var label=new Label3D{Text=World.Neighbors[i].Name,Font=lettering,FontSize=50,PixelSize=.0037f,Modulate=new Color("a2ffdf"),
                OutlineSize=12,Position=new(0,2.19f,0),Billboard=BaseMaterial3D.BillboardModeEnum.Enabled};
            person.Root.AddChild(label);
        }
        AddChild(camera); camera.Current=true;
    }
}
