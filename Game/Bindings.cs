using Godot;

namespace TinySweet
{
    public enum Act
    {
        Forward,Back,Left,Right,Run,Jump,Crouch,Use,Fire,Reload,
        Panel,ResetView,Pause,Normal,Fast,Faster,Week,Save,Load,Consume,Aim,Weapon,Heal,CancelUse
    }

    // Positive codes are physical keyboard positions. Negative codes are mouse buttons.
    public sealed class BindingMap
    {
        public const string Path="user://controls.cfg";
        static readonly long[] defaults=[
            (long)Key.W,(long)Key.S,(long)Key.A,(long)Key.D,(long)Key.Shift,(long)Key.Space,(long)Key.Ctrl,
            (long)Key.E,-1,(long)Key.R,(long)Key.Tab,(long)Key.V,(long)Key.P,(long)Key.Key1,(long)Key.Key2,
            (long)Key.Key3,(long)Key.F7,(long)Key.F5,(long)Key.F9,(long)Key.Q,-2,(long)Key.Key4,(long)Key.Key5,(long)Key.Key6];
        public static readonly string[] Names=["前进","后退","向左","向右","快跑（按住）","跳跃 / 按住翻越","下蹲（按住）","交互 / 拾取","射击","装填",
            "装备与伤病","视角复位","暂停 / 中止快进","正常时间","十倍时间","六十倍时间","推进七天","保存进度","读取进度","使用补给","瞄准（按住）","拔枪 / 收枪","快速包扎","中止取用"];
        long[] codes=(long[])defaults.Clone();
        public void Reset()=>codes=(long[])defaults.Clone();
        public static long Code(InputEvent evt)=>evt switch
        {
            InputEventKey {Pressed:true,Echo:false} k=>(long)(k.PhysicalKeycode==Key.None?k.Keycode:k.PhysicalKeycode),
            InputEventMouseButton {Pressed:true} m when (int)m.ButtonIndex is 1 or 2 or 3 or 8 or 9 =>-(long)m.ButtonIndex,
            _=>0
        };
        public static long Released(InputEvent evt)=>evt switch
        {
            InputEventKey {Pressed:false,Echo:false} k=>(long)(k.PhysicalKeycode==Key.None?k.Keycode:k.PhysicalKeycode),
            InputEventMouseButton {Pressed:false} m=>-(long)m.ButtonIndex,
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
            // Keep existing custom bindings even if an old action occupies a new default.
            var occupied=new HashSet<long>();
            for(int i=0;i<next.Length;i++)
            {
                if(!cfg.HasSectionKey("keys",((Act)i).ToString())){next[i]=0;continue;}
                if(!Allowed(next[i]) || !occupied.Add(next[i]))return;
            }
            for(int i=0;i<next.Length;i++)
                if(next[i]==0 && occupied.Add(defaults[i]))next[i]=defaults[i];
            for(int i=0;i<next.Length;i++)
                if(next[i]==0)next[i]=Enumerable.Range((int)Key.A,26).Select(n=>(long)n).First(occupied.Add);
            codes=next;
        }
    }
}

public partial class Main
{
    private TinySweet.BindingMap Keys=>scene.Keys;
    private int keyRow;
    private bool recording;

    private static int ActionCount=>TinySweet.BindingMap.Names.Length;
    private static int Rows=>ActionCount/2;
    private static Rect2 BindBox(int i)=>i<ActionCount ? new(189+620*(i/Rows),164+44*(i%Rows),600,39)
                                     : new(189+620*(i-ActionCount),707,600,55);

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
            for(int i=0;i<ActionCount+2;i++) if(BindBox(i).HasPoint(m.Position))
            {
                if(evt is InputEventMouseMotion) keyRow=i;
                if(evt is InputEventMouseButton {Pressed:true,ButtonIndex:MouseButton.Left}){keyRow=i; SelectBinding();}
                break;
            }
        }
        if(evt is InputEventKey {Pressed:true,Echo:false} k)
        {
            keyRow=k.Keycode switch {
                Key.Up=>keyRow>=ActionCount?(keyRow-ActionCount+1)*Rows-1:keyRow%Rows==0?ActionCount+keyRow/Rows:keyRow-1,
                Key.Down=>keyRow>=ActionCount?Rows*(keyRow-ActionCount):keyRow%Rows==Rows-1?ActionCount+keyRow/Rows:keyRow+1,
                Key.Left or Key.Right=>keyRow>=ActionCount?2*ActionCount+1-keyRow:(keyRow+Rows)%ActionCount,
                _=>keyRow };
            if(k.Keycode is Key.Enter or Key.KpEnter) SelectBinding();
        }
    }
    private void SelectBinding()
    {
        menuMessage="";
        if(keyRow==ActionCount+1) {screen=Screen.Options;return;}
        if(keyRow==ActionCount)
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
        for(int i=0;i<ActionCount+2;i++)
        {
            var box=BindBox(i);
            var x=box.Position.X;var y=box.Position.Y;
            bool active=i==keyRow;
            string c=active?"0a2425":TextColor;
            R(x,y,box.Size.X,box.Size.Y,active?(recording?Gold:Mint):i>=ActionCount?"30515a":"192d36");
            if(i>=ActionCount) T(x,y+36,i==ActionCount?"恢复默认":"返回设置",22,c,true,600,HorizontalAlignment.Center);
            else
            {
                T(x+23,y+27,TinySweet.BindingMap.Names[i],20,c,true);
                T(x+260,y+27,active && recording?"等待按键…":Keys[(TinySweet.Act)i],20,active?c:Mint,true,312,HorizontalAlignment.Right);
            }
        }
        T(191,812,menuMessage!=""?menuMessage:recording?"按 Esc 取消修改":"方向键选择     Enter 修改     Esc 返回",21,Gold);
    }
}
