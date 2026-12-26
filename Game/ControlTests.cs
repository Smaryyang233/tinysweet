using Godot;
using TinySweet.Sim;

public partial class Main
{
    private void RunControlTests()
    {
        testing=true;
        slot=Path.Combine(Path.GetTempPath(),"TinySweet-"+Guid.NewGuid()+".json");
        try
        {
            void Press(Key key)=>_Input(new InputEventKey {Pressed=true,Keycode=key});
            SwitchTo(Screen.Title);
            if(hasSave || LookEnabled) throw new InvalidOperationException("empty slot");
            Press(Key.F5);
            if(File.Exists(slot)) throw new InvalidOperationException("menu hotkeys");
            Press(Key.Down);
            Press(Key.Enter);
            Press(Key.Left);
            if(screen!=Screen.Options || sensitivity!=90) throw new InvalidOperationException("sensitivity");
            Press(Key.Right);
            Press(Key.Down);
            Press(Key.Right);
            if(!invert) throw new InvalidOperationException("invert");
            Press(Key.Left);
            Press(Key.Escape);
            Press(Key.Enter);
            if(!LookEnabled || screen!=Screen.Game) throw new InvalidOperationException("start session");
            Press(Key.Tab);
            _Input(new InputEventMouseMotion {ScreenRelative=new Vector2(314.16f,100)});
            if(!details || LookEnabled) throw new InvalidOperationException("inventory mouse");
            Press(Key.Escape);
            if(details || !LookEnabled) throw new InvalidOperationException("recapture");
            Press(Key.Escape);
            _Process(6);
            if(screen!=Screen.Pause || world.Minutes!=World.Start || LookEnabled) throw new InvalidOperationException("menu pause");
            Press(Key.Escape);
            FocusLost();
            FocusGained();
            if(screen!=Screen.Pause || LookEnabled) throw new InvalidOperationException("focus loss");
            Press(Key.Enter);
            Press(Key.Space);
            if(!clock.Paused) throw new InvalidOperationException("pause");
            Press(Key.Key3);
            if(clock.Paused || clock.Speed!=60) throw new InvalidOperationException("speed");
            for(int i=0;i<100;i++) scene.UpdateScene(world,.05f,0,true,Vector2.Up);
            if(world.PlayerX!=0 || world.PlayerZ is < -7.47f or > -7.15f) throw new InvalidOperationException("vault collision");
            Press(Key.E);
            if(world.Items[1001].Owner!=0) throw new InvalidOperationException("interaction distance");
            _Input(new InputEventMouseMotion {ScreenRelative=new Vector2(314.16f,100)});
            scene.Zoom(-2);
            scene.UpdateScene(world,.05f,0,true,Vector2.Up);
            if(world.PlayerX<=0) throw new InvalidOperationException("camera-relative movement");
            Press(Key.R);
            world.PlayerX=.15f;
            world.PlayerZ=1.8f;
            scene.UpdateScene(world,0,0,false);
            Press(Key.E);
            if(world.Items[1001].Owner!=1) throw new InvalidOperationException("handoff");
            Press(Key.F5);
            world.PlayerZ=2.15f;
            Press(Key.E);
            if(world.Items[1001].Owner!=0) throw new InvalidOperationException("return");
            Press(Key.F7);
            if(weekLeft!=World.Week) throw new InvalidOperationException("advance");
            Press(Key.F9);
            if(!clock.Paused || weekLeft!=0 || world.Items[1001].Owner!=1 || world.PlayerZ!=1.8f) throw new InvalidOperationException("load");
            Press(Key.Escape);
            Press(Key.Up); Press(Key.Enter);
            Press(Key.Down); Press(Key.Enter);
            if(screen!=Screen.Title || !hasSave) throw new InvalidOperationException("title save detection");
            Press(Key.Down); Press(Key.Enter);
            if(screen!=Screen.NewGame) throw new InvalidOperationException("new game confirmation");
            Press(Key.Escape);
            Press(Key.Enter);
            if(!LookEnabled || clock.Paused || world.PlayerZ!=1.8f || world.Items[1001].Owner!=1)
                throw new InvalidOperationException("continue");
            GD.Print("PASS menu, free look, focus pause, movement, interaction and saves");
            GetTree().Quit();
        }
        catch(Exception e) { GD.PrintErr(e.ToString()); GetTree().Quit(1); }
        finally { File.Delete(slot); }
    }
}
