using TinySweet;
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
            Press(Key.Down);
            Press(Key.Enter);
            if(screen!=Screen.Controls) throw new InvalidOperationException("bindings menu");
            Press(Key.Enter);Press(Key.S);
            if(!recording || Keys.Find((long)Key.S)!=Act.Back) throw new InvalidOperationException("key conflict");
            Press(Key.Escape);
            Press(Key.Enter);Press(Key.K);
            if(recording || Keys.Find((long)Key.K)!=Act.Forward) throw new InvalidOperationException("key capture");
            var bindings=new BindingMap();
            if(!Keys.Save(slot+".cfg")) throw new InvalidOperationException("persist key");
            bindings.Read(slot+".cfg");
            if(bindings.Find((long)Key.K)!=Act.Forward) throw new InvalidOperationException("reload key");
            Press(Key.Up);Press(Key.Enter);
            if(Keys.Find((long)Key.W)!=Act.Forward) throw new InvalidOperationException("restore defaults");
            Press(Key.Escape);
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
            Press(Key.P);
            if(!clock.Paused) throw new InvalidOperationException("pause");
            Press(Key.Key3);
            if(clock.Paused || clock.Speed!=60) throw new InvalidOperationException("speed");
            for(int i=0;i<100;i++) scene.UpdateScene(world,.05f,0,true,Vector2.Up);
            if(world.PlayerX!=0 || world.PlayerZ is < -7.47f or > -7.15f) throw new InvalidOperationException("vault collision");
            Press(Key.E);
            if(!world.Raid.Active || world.PlayerZ!=9) throw new InvalidOperationException("factory gate");
            Press(Key.Space);
            if(world.Grounded || scene.Jump(world)) throw new InvalidOperationException("jump");
            float peak=0;
            for(int i=0;i<50;i++)
            {
                scene.UpdateScene(world,.02f,0,true,Vector2.Zero);
                peak=Math.Max(peak,world.Height);
            }
            if(peak<1 || !world.Grounded || world.Height!=0) throw new InvalidOperationException("landing");
            for(int i=0;i<75;i++) scene.UpdateScene(world,.02f,0,true,Vector2.Up);
            if(world.PlayerZ<5.73f || world.PlayerZ>5.87f) throw new InvalidOperationException("barrier collision");
            if(!scene.VaultAvailable)throw new InvalidOperationException("front barrier not found");
            Press(Key.Space);
            for(int i=0;i<8;i++)scene.UpdateScene(world,.02f,0,true,Vector2.Zero);
            if(!world.Grounded || scene.Vaulting)throw new InvalidOperationException("early vault");
            _Input(new InputEventKey{Keycode=Key.Space,Pressed=false});
            if(world.Grounded || scene.Vaulting)throw new InvalidOperationException("tap must jump");
            for(int i=0;i<54;i++) scene.UpdateScene(world,.02f,0,true,Vector2.Up);
            if(world.PlayerZ>=4 || !world.Grounded) throw new InvalidOperationException("jump over barrier");
            scene.UpdateScene(world,.02f,0,true,Vector2.Zero);
            if(scene.Danger || scene.Aimed) throw new InvalidOperationException("hidden guard");
            void Stand(float x,float z)
            {
                world.PlayerX=x;world.PlayerZ=z;
                for(int i=0;i<8;i++)scene.UpdateScene(world,.02f,0,true,Vector2.Zero);
            }
            Stand(0,4.12f);
            if(scene.VaultAvailable)throw new InvalidOperationException("barrier behind");
            Stand(2.45f,5);
            if(scene.VaultAvailable)throw new InvalidOperationException("barrier to side");
            Stand(0,-.86f);
            if(scene.VaultAvailable)throw new InvalidOperationException("high shelf");
            Stand(0,5.83f);
            Press(Key.Space);
            scene.Orbit(new Vector2(628.32f,0));
            Stand(0,5.83f);
            Stand(0,5.83f);
            if(scene.Vaulting || !world.Grounded)throw new InvalidOperationException("turned during hold");
            world.Raid.GuardX=2;
            Stand(2,-10.87f);
            if(scene.VaultAvailable)throw new InvalidOperationException("guard in landing area");
            scene.CenterView();
            Stand(-4,8.29f);
            if(!scene.VaultAvailable)throw new InvalidOperationException("low crate");
            Press(Key.Space);
            for(int i=0;i<25;i++)scene.UpdateScene(world,.02f,0,true,Vector2.Zero);
            if(!scene.Vaulting || world.Height<1.04f)throw new InvalidOperationException("vault clearance");
            for(int i=0;i<35;i++)scene.UpdateScene(world,.02f,0,true,Vector2.Zero);
            if(scene.Vaulting || !world.Grounded || world.PlayerZ>6.62f)throw new InvalidOperationException("vault landing");
            Stand(0,5.82f);
            Press(Key.Space);
            for(int i=0;i<54;i++)scene.UpdateScene(world,.02f,0,true,Vector2.Zero);
            if(!world.Grounded || world.PlayerZ>4.25f)throw new InvalidOperationException("auto vault");
            if(scene.TraceEnd(new(0,1.4f,1),new(0,1.4f,-8)).Z< -1.4f)throw new InvalidOperationException("trace through cover");
            Press(Key.Key4);
            _Input(new InputEventMouseButton{Pressed=true,ButtonIndex=MouseButton.Left});
            if(world.Armed || world.Raid.Magazine!=8)throw new InvalidOperationException("holster fire");
            Press(Key.Key4);
            _Input(new InputEventMouseButton{Pressed=true,ButtonIndex=MouseButton.Right});
            for(int i=0;i<10;i++)scene.UpdateScene(world,.02f,0,true,Vector2.Zero);
            if(!scene.Aiming || scene.SightZoom<.99f)throw new InvalidOperationException("hold aim");
            _Input(new InputEventMouseButton{Pressed=false,ButtonIndex=MouseButton.Right});
            for(int i=0;i<10;i++)scene.UpdateScene(world,.02f,0,true,Vector2.Zero);
            if(scene.Aiming || scene.SightZoom>0)throw new InvalidOperationException("release aim");
            world.PlayerX=3.5f;world.PlayerZ=-3.5f;world.Raid.GuardX=2.8f;
            scene.UpdateScene(world,.02f,0,true,Vector2.Zero);
            if(!scene.Danger) throw new InvalidOperationException("guard did not detect player");
            scene.Orbit(new Vector2(-28,14));
            scene.UpdateScene(world,.02f,0,true,Vector2.Zero);
            if(!scene.Aimed) throw new InvalidOperationException("aim");
            for(int i=0;i<3;i++)
            {
                _Input(new InputEventMouseButton{Pressed=true,ButtonIndex=MouseButton.Left});
                if(!scene.ShotVisible)throw new InvalidOperationException("missing tracer");
                scene.UpdateScene(world,.25f,0,true,Vector2.Zero);
                if(scene.ShotVisible)throw new InvalidOperationException("stale tracer");
            }
            if(world.Raid.GuardHealth!=0 || world.Raid.Magazine!=5) throw new InvalidOperationException("defeat guard");
            scene.CenterView();
            world.PlayerX=-9;world.PlayerZ=-1;
            for(int i=0;i<15;i++)scene.UpdateScene(world,.02f,0,true,Vector2.Up,false);
            if(world.PlayerZ< -1.15f) throw new InvalidOperationException("standing under beam");
            for(int i=0;i<39;i++)scene.UpdateScene(world,.02f,0,true,Vector2.Up,true);
            scene.UpdateScene(world,.02f,0,true,Vector2.Zero,false);
            if(!world.Crouched || world.PlayerZ> -1.75f) throw new InvalidOperationException("crouch clearance");
            if(scene.ClearSight(new(0,1.65f,1),new(0,1.4f,-8))) throw new InvalidOperationException("shelf occlusion");
            world.PlayerX=-4;world.PlayerZ=8.6f;
            scene.UpdateScene(world,.04f,0,true,Vector2.Zero,false);
            Press(Key.E);
            if(world.Gathered!=1) throw new InvalidOperationException("pickup");
            Press(Key.F5);
            world.Pickup(2);
            Press(Key.F9);
            if(!world.Raid.Active || world.Gathered!=1 || scene.Nearby!=-1) throw new InvalidOperationException("persist site");
            Press(Key.P);
            world.PlayerX=0; world.PlayerZ=11;
            scene.UpdateScene(world,0,0,false);
            Press(Key.E);
            if(world.Raid.Active || world.Items.Count!=World.Create().Items.Count+1) throw new InvalidOperationException("extract");
            world.PlayerZ=-4;
            scene.UpdateScene(world,0,0,false);
            Press(Key.E);
            if(world.Items[1001].Owner!=0) throw new InvalidOperationException("interaction distance");
            _Input(new InputEventMouseMotion {ScreenRelative=new Vector2(314.16f,100)});
            scene.Zoom(-2);
            scene.UpdateScene(world,.05f,0,true,Vector2.Up);
            if(world.PlayerX<=0) throw new InvalidOperationException("camera-relative movement");
            Press(Key.V);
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
            world.Wounds[4]=80;
            Press(Key.Key5);
            if(world.Pending?.Part!=4)throw new InvalidOperationException("quick bandage");
            Press(Key.Key6);
            if(world.Pending!=null)throw new InvalidOperationException("cancel healing");
            var legacy=new ConfigFile();
            legacy.SetValue("keys","Jump",(long)Key.Key4);
            legacy.SetValue("keys","Fire",-2L);
            legacy.Save(slot+".cfg");
            bindings.Read(slot+".cfg");
            if(bindings.Find(-2)!=Act.Fire || bindings.Find((long)Key.Key4)!=Act.Jump ||
                bindings[Act.Aim]==bindings[Act.Fire])throw new InvalidOperationException("legacy conflicting binds");
            world=World.Create();clock=new Clock();
            Stand(3.4f,0);
            Press(Key.E);
            if(!details || fieldTab!=4)throw new InvalidOperationException("walk to stall");
            Press(Key.P);
            Exchange(Deal.Parts);
            if(world.Credits!=35 || world.Have(Goods.Parts)>0)throw new InvalidOperationException("paused trade");
            Press(Key.P);Press(Key.Escape);
            Stand(1.9f,-6.6f);
            Press(Key.E);
            if(world.Site!=Gear.Greenhouse || scene.Location!="水培走廊")throw new InvalidOperationException("east gate");
            Stand(0,11);
            Press(Key.E);
            Stand(0,6.8f);
            Press(Key.E);
            if(!world.Town.Room)throw new InvalidOperationException("dorm entry");
            Press(Key.F5);Press(Key.F9);Press(Key.P);
            Stand(0,3.7f);
            Press(Key.E);
            if(world.Site!=Gear.Home)throw new InvalidOperationException("dorm exit");
            // v0.5 society, resident directory, quick inquiry, journal and information isolation
            world=World.Create();clock=new Clock();ResetSocietyUi(true);
            OpenTown(3);
            if(!details || LookEnabled || fieldTab!=3)throw new InvalidOperationException("residents tab mouse");
            residentFilter=0;
            if(FilteredResidents().Length!=6)throw new InvalidOperationException("neighbor filter");
            residentFilter=1;
            if(FilteredResidents().Length!=World.Population)throw new InvalidOperationException("all residents filter");
            int settlementSum=0;
            for(int f=2;f<2+World.SettlementNames.Count;f++){residentFilter=f;settlementSum+=FilteredResidents().Length;}
            if(settlementSum!=World.Population)throw new InvalidOperationException("settlement partition");
            var sampleProfile=world.Profile(100);
            if(sampleProfile.Cash<=0 || string.IsNullOrWhiteSpace(sampleProfile.Personality) ||
                string.IsNullOrWhiteSpace(sampleProfile.Goal) || world.Relations(100).Length==0)
                throw new InvalidOperationException("resident profile");
            Press(Key.Escape);
            if(details || !LookEnabled)throw new InvalidOperationException("close residents tab");
            long pistol=world.Worn(Gear.Holster);
            world.EnterFactory();
            world.Drop(pistol);
            world.ReturnHome();
            world.Advance(360);
            if(world.Root(pistol)!=Gear.Scavenger || world.Journal.Count!=0 || !world.LostRoots().Contains(pistol) ||
                KnownLocation(pistol)!="旧工厂（上次）" || world.Recover(pistol))
                throw new InvalidOperationException("lost item spoiler before inquiry");
            world.Advance(60);
            Press(Key.P);
            inquiryItem=pistol;
            AskResident(6,Topic.Lost);
            SyncJournalBulletin();
            if(world.Journal.Count!=0)throw new InvalidOperationException("paused inquiry or sync");
            Press(Key.P);
            AskResident(6,Topic.Lost);
            if(world.Journal.Count!=1 || world.Journal[0].Evidence!=Evidence.Reported ||
                world.Journal[0].Source!="陈叔" || world.KnownLoss(pistol)?.Event!=LostEvent.Taken || !world.LostRoots().Contains(pistol) ||
                world.KnowsSale(pistol))
                throw new InvalidOperationException("scavenger inquiry");
            world.Advance(360);
            if(world.Root(pistol)!=Gear.Shop || world.KnowsSale(pistol) || world.Recover(pistol))
                throw new InvalidOperationException("resale spoiler before inquiry");
            AskResident(3,Topic.Lost);
            if(world.Journal.Count!=2 || world.Journal[0].Source!="周衡" ||
                !world.KnowsSale(pistol))
                throw new InvalidOperationException("shop inquiry");
            SyncJournalBulletin();
            if(world.Journal[0].Topic!=Topic.Market || world.Journal[0].Source!="市集公告" ||
                world.Journal[0].Evidence!=Evidence.Reported)
                throw new InvalidOperationException("sync bulletin");
            AskResident(2,Topic.Market);
            if(world.Journal[0].Source!="许禾")throw new InvalidOperationException("market inquiry");
            world.Advance(1440);
            AskResident(6,Topic.Distant);
            if(world.Journal[0].Topic!=Topic.Distant || world.Journal[0].Source!="陈叔")
                throw new InvalidOperationException("distant inquiry");
            clock.Paused=true;
            Retrieve(pistol,true);
            clock.Paused=false;
            weekLeft=10;
            Retrieve(pistol,true);
            weekLeft=0;
            if(world.Carried(pistol))throw new InvalidOperationException("stale paused or fast-forward shop click");
            Retrieve(pistol,true);
            if(!world.Carried(pistol) || world.Recover(pistol) || world.Journal[0].Evidence!=Evidence.Witnessed || world.Journal[0].SourceId!=0)
                throw new InvalidOperationException("witnessed recovery");
            journalFilter=0;int allNotes=FilteredJournal().Length;
            journalFilter=1;int lostNotes=FilteredJournal().Length;
            journalFilter=2;int marketNotes=FilteredJournal().Length;
            journalFilter=3;int distantNotes=FilteredJournal().Length;
            if(allNotes!=world.Journal.Count || lostNotes+marketNotes+distantNotes!=allNotes ||
                lostNotes<3 || marketNotes<2 || distantNotes<1)
                throw new InvalidOperationException("journal filters");
            int beforeRaidNotes=world.Journal.Count;
            world.EnterFactory();
            AskResident(1,Topic.Market);
            SyncJournalBulletin();
            if(world.Journal.Count!=beforeRaidNotes)throw new InvalidOperationException("raid inquiry restriction");
            OpenTown(6);
            if(!details || LookEnabled || fieldTab!=6)throw new InvalidOperationException("journal tab mouse");
            Press(Key.Escape);
            if(details || !LookEnabled)throw new InvalidOperationException("close journal tab");
            world=World.Create();clock=new Clock();ResetSocietyUi(true);
            long packId=world.Worn(Gear.Back);
            long kitId=world.Children(packId).Single(i=>world.Items[i].Kind==Goods.Medkit);
            world.EnterFactory(true);
            world.MoveGear(1001,new(packId,0,3));
            world.Drop(packId);world.ReturnHome();
            string mass=Kg(packId),ration=KnownLocation(1001);
            var questions=world.InquiryIds();
            world.Advance(1080);
            if(world.Root(1001)!=Gear.Shop || KnownLocation(1001)!=ration || Kg(packId)!=mass ||
                !world.InquiryIds().SequenceEqual(questions) || !questions.Contains(kitId))
                throw new InvalidOperationException("unseen transfer changed remote item view");
            inquiryItem=kitId;
            AskResident(3,Topic.Lost);
            if(!world.KnowsSale(kitId) || world.KnowsSale(packId))throw new InvalidOperationException("wrong inquiry target");
            inquiryItem=packId;
            AskResident(3,Topic.Lost);
            if(!world.KnowsSale(packId))throw new InvalidOperationException("second inquiry target");
            GD.Print("PASS society, journal, inquiry, isolation, stall, pause, garden gate, dorm, ADS, tracer, front-only vault, landing clearance, shortcuts, bindings, menu, free look, jump, crouch, occlusion, factory, loot, extraction and saves");
            GetTree().Quit();
        }
        catch(Exception e) { GD.PrintErr(e.ToString()); GetTree().Quit(1); }
        finally { File.Delete(slot); File.Delete(slot+".bak"); File.Delete(slot+".cfg"); }
    }
}
