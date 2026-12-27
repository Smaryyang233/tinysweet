using Godot;
using TinySweet.Sim;

public partial class Main
{
    private enum Screen { Title, Game, Pause, Options, Controls, NewGame, Return }
    private enum Command { Bindings, Start, Continue, New, Settings, Exit, Resume, Save, Title, ConfirmReturn, Cancel, Sensitivity, Invert, Back }
    private record Choice(Command Command,string Label);
    private Screen screen=Screen.Title;
    private Screen optionsParent=Screen.Title;
    private Choice[] choices=[];
    private int selected;
    private double titleTime;
    private string menuMessage="",slotSummary="";
    private bool hasSave, testing, focused=true;
    private bool invert;
    private int sensitivity=100;
    private const string SettingsFile="user://camera.cfg";
    private bool TitleScene=>screen is Screen.Title or Screen.NewGame ||
        ((screen==Screen.Options || screen==Screen.Controls) && optionsParent==Screen.Title);
    private bool LookEnabled=>screen==Screen.Game && !details && world.Incident==Outcome.None && focused && bench==null;

    private void SyncPointer()
    {
        if(!LookEnabled)scene.ClearHeld();
        if(testing || bench!=null || DisplayServer.GetName()=="headless") return;
        var mode=LookEnabled ? Input.MouseModeEnum.Captured :
            focused && screen==Screen.Game ? Input.MouseModeEnum.Confined : Input.MouseModeEnum.Visible;
        if(Input.MouseMode!=mode) Input.MouseMode=mode;
    }
    private void FocusLost()
    {
        focused=false;
        if(screen==Screen.Game && bench==null) SwitchTo(Screen.Pause);
        SyncPointer();
    }
    private void FocusGained()
    {
        focused=true;
        SyncPointer();
    }

    public override void _ExitTree()
    {
        if(!testing && bench==null) Input.MouseMode=Input.MouseModeEnum.Visible;
    }

    private void ReadOptions()
    {
        var settings=new ConfigFile();
        if(settings.Load(SettingsFile)!=Error.Ok) return;
        sensitivity=Math.Clamp(settings.GetValue("look","sensitivity",100).AsInt32(),20,200);
        invert=settings.GetValue("look","invert_y",false).AsBool();
    }
    private void ChangeOption(int step)
    {
        switch(choices[selected].Command)
        {
            case Command.Sensitivity: sensitivity=Math.Clamp(sensitivity+step*10,20,200); break;
            case Command.Invert: invert=!invert; break;
            default: return;
        }
        if(testing) return;
        var settings=new ConfigFile();
        settings.SetValue("look","sensitivity",sensitivity);
        settings.SetValue("look","invert_y",invert);
        menuMessage=settings.Save(SettingsFile)==Error.Ok?"":"本次修改仅在当前运行期间生效。";
    }

    private static bool SaveError(Exception e)=>e is IOException or InvalidDataException or UnauthorizedAccessException;
    private void InspectSlot()
    {
        hasSave=false;
        slotSummary="";
        if(!File.Exists(slot) && !File.Exists(slot+".bak")) return;
        try
        {
            var save=Saves.Load(slot,out bool backup);
            hasSave=true;
            slotSummary=$"{(backup?"备份  ":"")}第 {save.Day} 天   {save.Time/60:00}:{save.Time%60:00}";
        }
        catch(Exception e) when(SaveError(e)) { menuMessage="存档无法读取，可以开始新游戏。"; }
    }
    private void SwitchTo(Screen page)
    {
        if(page==Screen.Options) optionsParent=screen;
        screen=page;
        menuMessage="";
        selected=0;
        details=false;
        buttons.Clear();
        if(page==Screen.Title)
        {
            InspectSlot();
            scene.TitleView(titleTime);
        }
        choices=page switch {
            Screen.Title when hasSave=>[new(Command.Continue,"继续游戏"),new(Command.New,"新游戏"),
                new(Command.Settings,"游戏设置"),new(Command.Exit,"退出游戏")],
            Screen.Title=>[new(Command.Start,"开始游戏"),new(Command.Settings,"游戏设置"),new(Command.Exit,"退出游戏")],
            Screen.Pause=>[new(Command.Resume,"返回游戏"),new(Command.Save,"保存进度"),
                new(Command.Settings,"游戏设置"),new(Command.Title,"返回主菜单")],
            Screen.Options=>[new(Command.Sensitivity,"鼠标灵敏度"),new(Command.Invert,"反转垂直视角"),new(Command.Bindings,"键位设置"),new(Command.Back,"返回")],
            Screen.NewGame=>[new(Command.Cancel,"取消"),new(Command.Start,"开始新游戏")],
            Screen.Return=>[new(Command.Cancel,"取消"),new(Command.ConfirmReturn,"离开并返回主菜单")],
            _=>[]
        };
        SyncPointer();
        QueueRedraw();
    }

    private void StartSession(bool load)
    {
        bool backup=false;
        try { world=load?Saves.Load(slot,out backup):World.Create(); }
        catch(Exception e) when(SaveError(e))
        {
            SwitchTo(Screen.Title);
            menuMessage="无法读取存档，请检查存档文件。";
            return;
        }
        phase=0; weekLeft=0; noticeTime=0;
        clock=new Clock();
        ResetSocietyUi(true);
        if(backup) note="已从备份恢复进度。";
        scene.EnterWorld();
        scene.UpdateScene(world,0,0,false);
        SwitchTo(Screen.Game);
    }
    private void Execute(Command command,int step=1)
    {
        switch(command)
        {
            case Command.Start: StartSession(false); break;
            case Command.Continue: StartSession(true); break;
            case Command.New: SwitchTo(Screen.NewGame); break;
            case Command.Resume: SwitchTo(Screen.Game); break;
            case Command.Settings: SwitchTo(Screen.Options); break;
            case Command.Title: SwitchTo(Screen.Return); break;
            case Command.ConfirmReturn: SwitchTo(Screen.Title); break;
            case Command.Save:
                ActionAt(5);
                menuMessage=note;
                break;
            case Command.Cancel: SwitchTo(screen==Screen.Return?Screen.Pause:Screen.Title); break;
            case Command.Bindings:
                screen=Screen.Controls;keyRow=0;recording=false;menuMessage="";
                break;
            case Command.Back: SwitchTo(optionsParent); break;
            case Command.Sensitivity:
            case Command.Invert: ChangeOption(step); break;
            case Command.Exit: GetTree().Quit(); break;
        }
    }
    private static Rect2 MenuRow(int i)=>new(104,376+i*78,434,64);
    private void MenuInput(InputEvent evt)
    {
        if(screen==Screen.Controls){ BindInput(evt);return; }
        if(evt is InputEventKey {Pressed:true,Echo:false} key)
        {
            switch(key.Keycode)
            {
                case Key.Up: case Key.W: selected=(selected+choices.Length-1)%choices.Length; break;
                case Key.Down: case Key.S: selected=(selected+1)%choices.Length; break;
                case Key.Left: ChangeOption(-1); break;
                case Key.Right: ChangeOption(1); break;
                case Key.Enter: case Key.KpEnter: case Key.Space: Execute(choices[selected].Command); break;
                case Key.Escape:
                    if(screen==Screen.Pause) SwitchTo(Screen.Game);
                    else if(screen==Screen.Options) SwitchTo(optionsParent);
                    else if(screen!=Screen.Title) Execute(Command.Cancel);
                    break;
            }
        }
        // A release from the previous page must not move selection on the new page.
        if(evt is not InputEventMouse mouse || mouse is InputEventMouseButton {Pressed:false}) return;
        for(int i=0;i<choices.Length;i++)
        {
            var box=MenuRow(i);
            if(!box.HasPoint(mouse.Position)) continue;
            selected=i;
            if(evt is InputEventMouseButton {Pressed:true,ButtonIndex:MouseButton.Left})
                Execute(choices[i].Command,mouse.Position.X<box.End.X-100?-1:1);
            break;
        }
    }

    private void DrawMenu()
    {
        if(screen==Screen.Controls){DrawBindings();return;}
        var edge=new Color("06131b");
        var clear=new Color(edge,0);
        R(0,0,1600,900,TitleScene?"07162128":"04121ba0");
        // Soft shade across the left of the live 3D scene keeps the text readable.
        DrawPolygon([new(0,0),new(1020,0),new(1020,900),new(0,900)],[edge,clear,clear,edge]);
        DrawPolygon([new(0,0),new(450,0),new(821,0),new(821,900),new(450,900),new(0,900)],
            [edge,new Color(edge,.80f),clear,clear,new Color(edge,.80f),edge]);
        DrawPolygon([new(0,650),new(1600,650),new(1600,900),new(0,900)],[clear,clear,edge,edge]);
        Vector2 p=new(105,85);
        for(int i=0;i<3;i++)
        {
            Vector2 a=p+new Vector2(i*13,0);
            DrawColoredPolygon([a+new Vector2(9,0),a+new Vector2(18,0),a+new Vector2(9,25),a+new Vector2(0,25)],new Color(Mint));
        }
        T(169,107,"T I N Y S W E E T",21,Mint,true);
        string title=screen switch {
            Screen.Title=>"第七避难所",Screen.Pause=>"游戏暂停",Screen.Options=>"游戏设置",
            Screen.NewGame=>"开始新游戏？",_=>"返回主菜单？"};
        T(97,259,title,screen==Screen.Title?82:65,TextColor,true);
        string subtitle=screen switch {
            Screen.NewGame=>"现有存档会保留，直到你再次手动保存。",
            Screen.Return=>"未保存的进度将会丢失。",
            Screen.Pause=>$"第 {world.Day} 天     {world.Time/60:00}:{world.Time%60:00}      /      {scene.Location}",
            Screen.Options=>"按左右方向键，或点击选项两侧调整。",
            _=>"S H E L T E R    /    0 7"};
        T(106,314,subtitle,21,screen==Screen.Title?Gold:Dim,true);
        for(int i=0;i<choices.Length;i++)
        {
            var row=MenuRow(i);
            int y=(int)row.Position.Y;
            var item=choices[i];
            bool hot=selected==i;
            var ink=hot?"0a2425":TextColor;
            R(104,y,434,64,hot?Mint:"132730e6");
            if(!hot) R(104,y,3,64,"527074");
            T(131,y+41,item.Label,24,ink,true);
            if(item.Command is Command.Sensitivity or Command.Invert)
            {
                string value=item.Command==Command.Sensitivity?$"{sensitivity}%":invert?"开":"关";
                T(336,y+40,"‹",28,ink,true);
                T(360,y+40,value,21,ink,true,110,HorizontalAlignment.Center);
                T(489,y+40,"›",28,ink,true);
            }
            else
            {
                if(item.Command==Command.Continue)
                    T(276,y+39,slotSummary,17,hot?ink:Dim,false,182,HorizontalAlignment.Right);
                if(hot)
                {
                    DrawLine(new(479,y+32),new(506,y+32),new Color(ink),2.5f,true);
                    DrawPolyline([new(496,y+22),new(506,y+32),new(496,y+42)],new Color(ink),2.5f,true);
                }
            }
        }
        if(menuMessage!="") T(105,728,menuMessage,20,Gold);
        T(105,836,"↑ ↓   选择      Enter   确认"+(screen==Screen.Title?"":"      Esc   返回"),18,Dim);
        T(1320,836,"v0.5.0    /    Windows",17,Dim,false,199,HorizontalAlignment.Right);
    }
}
