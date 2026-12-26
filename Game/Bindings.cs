using Godot;

namespace TinySweet
{
    public enum Act
    {
        Forward,Back,Left,Right,Run,Jump,Crouch,Use,Fire,Reload,
        Panel,ResetView,Pause,Normal,Fast,Faster,Week,Save,Load,Consume
    }

    // Positive codes are physical keyboard positions. Negative codes are mouse buttons.
    public sealed class BindingMap
    {
        public const string Path="user://controls.cfg";
        static readonly long[] defaults=[
            (long)Key.W,(long)Key.S,(long)Key.A,(long)Key.D,(long)Key.Shift,(long)Key.Space,(long)Key.Ctrl,
            (long)Key.E,-1,(long)Key.R,(long)Key.Tab,(long)Key.V,(long)Key.P,(long)Key.Key1,(long)Key.Key2,
            (long)Key.Key3,(long)Key.F7,(long)Key.F5,(long)Key.F9,(long)Key.Q];
        public static readonly string[] Names=["前进","后退","向左","向右","快跑（按住）","跳跃","下蹲（按住）","交互 / 拾取","射击","装填",
            "居民与物品","视角复位","暂停 / 中止快进","正常时间","十倍时间","六十倍时间","推进七天","保存进度","读取进度","使用补给"];
        long[] codes=(long[])defaults.Clone();
        public void Reset()=>codes=(long[])defaults.Clone();
        public static long Code(InputEvent evt)=>evt switch
        {
            InputEventKey {Pressed:true,Echo:false} k=>(long)(k.PhysicalKeycode==Key.None?k.Keycode:k.PhysicalKeycode),
            InputEventMouseButton {Pressed:true} m when (int)m.ButtonIndex is 1 or 2 or 3 or 8 or 9 =>-(long)m.ButtonIndex,
            _=>0
        };
        public static bool Allowed(long key)=>key is -1 or -2 or -3 or -8 or -9 ||
            (key>0 && (Key)key is not (Key.Escape or Key.Meta or Key.Unknown) && Enum.IsDefined((Key)key));
        public string this[Act act]=>codes[(int)act] switch
        {
            -1=>"左键",-2=>"右键",-3=>"中键",-8=>"侧键 1",-9=>"侧键 2",
            (long)Key.Space=>"空格",(long)Key.Ctrl=>"Ctrl",(long)Key.Shift=>"Shift",
            var k=>OS.GetKeycodeString((Key)k)
        };
        public Act? Find(long code)=>Array.IndexOf(codes,code) is int i && i>=0?(Act)i:null;
        public bool Held(Act act)
        {
            long code=codes[(int)act];
            return code<0?Input.IsMouseButtonPressed((MouseButton)(-code)):Input.IsPhysicalKeyPressed((Key)code);
        }
        public bool Set(Act act,long code)
        {
            if(!Allowed(code) || (Find(code) is Act other && other!=act)) return false;
            codes[(int)act]=code;
            return true;
        }
        public bool Save(string path=Path)
        {
            var cfg=new ConfigFile();
            foreach(var action in Enum.GetValues<Act>()) cfg.SetValue("keys",action.ToString(),codes[(int)action]);
            return cfg.Save(path)==Error.Ok;
        }
        public void Read(string path=Path)
        {
            var cfg=new ConfigFile();
            if(cfg.Load(path)!=Error.Ok) return;
            long[] next=Enum.GetValues<Act>().Select(a=>cfg.GetValue("keys",a.ToString(),defaults[(int)a]).AsInt64()).ToArray();
            if(next.All(Allowed) && next.Distinct().Count()==next.Length) codes=next;
        }
    }
}

public partial class Main
{
    private TinySweet.BindingMap Keys=>scene.Keys;
    private int keyRow;
    private bool recording;

    private Rect2 BindBox(int i)=>i<20 ? new(189+620*(i/10),179+50*(i%10),600,44)
                                     : new(189+620*(i-20),707,600,55);

    private void BindInput(InputEvent evt)
    {
        if(evt is InputEventKey {Keycode:Key.Escape,Pressed:true,Echo:false})
        {
            if(recording) { recording=false; menuMessage="已取消修改"; }
            else { screen=Screen.Options; menuMessage=""; }
            return;
        }
        if(recording)
        {
            long code=TinySweet.BindingMap.Code(evt);
            if(code==0) return;
            if(!Keys.Set((TinySweet.Act)keyRow,code))
            {
                menuMessage=Keys.Find(code) is TinySweet.Act other?
                    $"这个键已用于「{TinySweet.BindingMap.Names[(int)other]}」。请换一个键，或按 Esc 取消。":"此按键不可绑定，请换一个键。";
                return;
            }
            recording=false;
            menuMessage=testing || Keys.Save()?"已更新键位":"无法写入本地设置，本次运行仍有效。";
            return;
        }
        if(evt is InputEventMouse m)
        {
            for(int i=0;i<22;i++) if(BindBox(i).HasPoint(m.Position))
            {
                if(evt is InputEventMouseMotion) keyRow=i;
                if(evt is InputEventMouseButton {Pressed:true,ButtonIndex:MouseButton.Left}){keyRow=i; SelectBinding();}
                break;
            }
        }
        if(evt is InputEventKey {Pressed:true,Echo:false} k)
        {
            keyRow=k.Keycode switch {
                Key.Up=>keyRow>=20?9+10*(keyRow-20):keyRow%10==0?20+keyRow/10:keyRow-1,
                Key.Down=>keyRow>=20?10*(keyRow-20):keyRow%10==9?20+keyRow/10:keyRow+1,
                Key.Left or Key.Right=>keyRow>=20?41-keyRow:(keyRow+10)%20,
                _=>keyRow };
            if(k.Keycode is Key.Enter or Key.KpEnter) SelectBinding();
        }
    }
    private void SelectBinding()
    {
        menuMessage="";
        if(keyRow==21) {screen=Screen.Options;return;}
        if(keyRow==20)
        {
            Keys.Reset();
            menuMessage=testing || Keys.Save()?"已恢复默认键位":"恢复成功，但无法写入本地设置。";
            return;
        }
        recording=true;
    }
    private void DrawBindings()
    {
        R(0,0,1600,900,"08151beF");
        T(188,102,"键位设置",43,TextColor,true);
        T(191,145,"选择动作后按下新键，也可以绑定鼠标按键。",20,Dim);
        for(int i=0;i<22;i++)
        {
            var box=BindBox(i);
            var x=box.Position.X;var y=box.Position.Y;
            bool active=i==keyRow;
            string c=active?"0a2425":TextColor;
            R(x,y,box.Size.X,box.Size.Y,active?(recording?Gold:Mint):i>=20?"30515a":"192d36");
            if(i>=20) T(x,y+36,i==20?"恢复默认":"返回设置",22,c,true,600,HorizontalAlignment.Center);
            else
            {
                T(x+23,y+30,TinySweet.BindingMap.Names[i],20,c,true);
                T(x+260,y+30,active && recording?"等待按键…":Keys[(TinySweet.Act)i],20,active?c:Mint,true,312,HorizontalAlignment.Right);
            }
        }
        T(191,812,menuMessage!=""?menuMessage:recording?"按 Esc 取消修改":"方向键选择     Enter 修改     Esc 返回",21,Gold);
    }
}
