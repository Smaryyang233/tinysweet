using TinySweet.Sim;

void Check(bool ok,string name)
{
    if(!ok) throw new Exception(name);
    Console.WriteLine("PASS  "+name);
}
var dir=Directory.CreateTempSubdirectory("TinySweet-test-");
try
{
    string slot=Path.Combine(dir.FullName,"world.json");
    var world=World.Create();
    int initial=world.Items.Count;
    var clock=new Clock{Paused=true};
    clock.Tick(world,1000);
    Check(world.Minutes==420,"pause");
    clock.Paused=false;
    clock.Speed=60;
    for(int i=0;i<8;i++) clock.Tick(world,0.125);
    Check(world.Minutes==480,"60x fractional clock");
    var id=world.Issue(Goods.Water,0);
    Check(world.Transfer(id,0,1000) && !world.Transfer(id,0,2) &&
          !world.Transfer(id,1000,1001) && world.Items[id].Owner==1000,"unique ownership");
    Saves.Save(world,slot);
    world=Saves.Load(slot,out var backup);
    Check(!backup && world.Issue(Goods.Meal,0)==id+1,"monotonic id after load");
    var complete=World.Create();
    complete.Advance(World.Week);
    var resumed=World.Create();
    resumed.Advance(4057);
    Saves.Save(resumed,slot);
    resumed=Saves.Load(slot,out _);
    for(int m=4057;m<World.Week;m++) resumed.Advance(1);
    Check(complete.Day==8 && complete.Time==420 && complete.Shifts==994*14+6*7-3 && complete.Transfers>0 &&
          complete.People.Length==1000 && complete.Items.Count==initial,"seven days, 1000 residents");
    Check(Saves.Digest(complete)==Saves.Digest(resumed),"continuous vs reloaded, different step sizes");
    Saves.Save(complete,slot);
    File.WriteAllText(slot,"{");
    var recovered=Saves.Load(slot,out backup);
    Check(backup && recovered.Minutes==4477,"recover corrupt primary");
    Saves.Save(recovered,slot);
    Check(Saves.Digest(recovered)==Saves.Digest(Saves.Load(slot,out backup)) && !backup,"restore primary");
    var bad=World.Create();
    bad.Items[2]=bad.Items[1];
    try { Saves.Save(bad,slot); throw new Exception("Accepted invalid world"); }
    catch(InvalidDataException) { Check(true,"refuse duplicate IDs"); }
    var test=World.Create();
    Check(test.EnterFactory() && !test.EnterFactory() && test.Raid.Number==1,"single active outing");
    var raid=test.Raid;
    Check(test.Pickup(0) && !test.Pickup(0) && !test.Pickup(-1),"loot once");
    for(int n=1;n<6;n++) test.Pickup(n);
    raid.Tick(5,true,false);
    Check(raid.Water<100 && raid.Energy<100 && test.QueueUse(raid.Loot[Array.IndexOf(raid.Contents,Goods.Water)]) && test.AdvanceUse(6)!="" && test.Gathered==5,"survival and supplies");
    Check(raid.Fire() && !raid.Fire() && raid.Magazine==7,"shot cooldown");
    raid.BeginReload();
    raid.Tick(.6f,false,false);
    Check(!raid.Fire() && raid.Magazine==7,"cannot shoot during reload");
    raid.Tick(.7f,false,false);
    Check(raid.Magazine==8 && raid.Reserve==23,"reload conserves rounds");
    raid.GuardHealth=2;
    test.Height=.8f; test.VerticalSpeed=1.2f; test.Grounded=false;
    Saves.Save(test,slot);
    var restored=Saves.Load(slot,out _);
    Check(Saves.Digest(restored)==Saves.Digest(test) && restored.Raid.Active && restored.Raid.GuardHealth==2 &&
          restored.Gathered==5 && !restored.Grounded,"site, movement and guard persist");
    Check(restored.ReturnHome() && !restored.ReturnHome() && restored.Items.Count==initial+6 &&
          restored.Items.Values.Count(item=>item.Owner==0)==initial-1000+5,"extract exactly once");
    Check(restored.EnterFactory() && restored.Raid.Number==2 && restored.Raid.GuardHealth==3 &&
          restored.Gathered==0 && restored.Pickup(0),"refresh only on new outing");
    for(int n=0;n<10 && restored.Incident==Outcome.None;n++)
        if(restored.Raid.Tick(2,false,true))restored.ReceiveHit(n%6);
    int beforeRescue=restored.Minutes;
    int wait=restored.RescueMinutes(RescueChoice.Wait);
    Check(restored.Raid.Health==0 && restored.Resolve(RescueChoice.Wait) && restored.Minutes==beforeRescue+wait &&
          restored.Items.Count==initial+7,"rescue keeps identities");
    var w=World.Create();
    long bag=w.Worn(Gear.Back),belt=w.Worn(Gear.Waist);
    long Find(Goods k)=>w.Places.Keys.First(n=>w.Items[n].Kind==k);
    long kit=Find(Goods.Medkit),wrench=Find(Goods.Wrench),box=Find(Goods.Tools),bandage=Find(Goods.Bandage);
    Check(w.Store(kit) && w.Store(wrench) && w.Store(Find(Goods.Driver)) && w.Grams(bag)==2000,"empty tool case in pack");
    Check(w.Recover(wrench) && w.MoveGear(wrench,new(box))=="" && w.Recover(Find(Goods.Driver)) &&
        w.MoveGear(Find(Goods.Driver),new(box,1))=="" && w.Grams(bag)==2800,"nested mass counted once");
    int weight=w.LoadGrams;
    Check(w.MoveGear(wrench,new(belt))!="" && w.MoveGear(wrench,new(belt,Turned:true))=="" &&
        w.Grams(bag)==2300 && w.LoadGrams==weight,"rotate to belt without changing total");
    Check(w.MoveGear(bag,new(box))!="" && w.MoveGear(box,new(Gear.Head))!="" &&
        w.MoveGear(wrench,new(bag,0,0))!="" && w.MoveGear(wrench,new(Gear.Pocket,Turned:true))!="","cycle, mount, overlap, pocket restrictions");
    Check(w.Drop(bag) && w.LoadGrams==weight-2300 && w.Carried(wrench) && w.Recover(bag) && w.Recover(kit),"drop intact pack and retrieve");
    w.EnterFactory();
    w.ReceiveHit(3);
    Check(w.QueueUse(bandage,3) && w.AdvanceUse(0)=="" && w.Pending!.Seconds>2 && w.AdvanceUse(.4f)=="","nested item access and pause");
    Saves.Save(w,slot);
    w=Saves.Load(slot,out _);
    Check(w.Pending!=null && w.Drop(bag) && w.Pending==null && w.AdvanceUse(20)=="" &&
        w.Places[bandage].Parent==kit && w.Wounds[3]>0,"drop interrupts access after reload");
    w.ReturnHome(); w.EnterFactory();
    Check(w.NearDrop(bag) && w.Places[kit].Parent==bag,"new caches preserve dropped gear");
    w.ReturnHome(); w.Advance(360);
    Check(w.Root(bandage)==Gear.Scavenger && w.Root(box)==Gear.Factory,"scavenger only takes medkit");
    w.Advance(720);
    Saves.Save(w,slot);
    w=Saves.Load(slot,out _);
    Check(w.Root(bag)==Gear.Shop && w.Root(bandage)==Gear.Shop && w.OddJob() && w.OddJob() && w.Recover(bag) &&
        w.Recover(kit) && !w.Recover(kit) && w.Items.Count==initial,"resale, repurchase once and original IDs");
    Check(w.QueueUse(bandage,3) && w.AdvanceUse(20)!="" && !w.Injured && !w.QueueUse(bandage,3),"targeted treatment");
    w.EnterFactory();w.Credits=0;w.Wounds[2]=w.Wounds[3]=100;w.BeginRescue();w.Incident=Outcome.Captured;
    Saves.Save(w,slot);
    w=Saves.Load(slot,out _);
    Check(!w.Contact && !w.Resolve(RescueChoice.Labor) && !w.Resolve(RescueChoice.Pay) && !w.Resolve(RescueChoice.Parts)
        && w.Resolve(RescueChoice.Wait) && !w.Resolve(RescueChoice.Wait) && w.Rest(false) && w.Rest(false) &&
        w.Rest(false) && !w.Injured && w.OddJob() && w.Rest(true),"no money, both arms injured, free escape and recovery");
    w=World.Create(); w.EnterFactory();
    int ix=Array.IndexOf(w.Raid.Contents,Goods.Parts);
    w.Pickup(ix);
    long part=w.Raid.Loot[ix];
    w.MoveGear(part,new(Gear.Pocket,1));w.BeginRescue();w.Incident=Outcome.Captured;
    Check(w.Resolve(RescueChoice.Parts) && w.Root(part)==Gear.Captor && !w.Resolve(RescueChoice.Parts),"pay with physical parts only once");
    w=World.Create();w.Transfer(1001,0,1);w.EnterFactory();
    w.ReceiveHit(0);w.ReceiveHit(1);w.ReceiveHit(4);w.ReceiveHit(5);w.Exert(1,true);
    Check(w.StaminaCap<100 && w.Breath<w.StaminaCap && w.Wounds[0]<w.Wounds[5],"armor, breath and limbs");
    w.BeginRescue();
    Check(w.Incident==Outcome.Friend && w.Worn(Gear.Back)==bag && w.Resolve(RescueChoice.Wait),"friend recovers the original bag");
    var controls=World.Create();
    controls.EnterFactory();
    long weapon=controls.Worn(Gear.Holster);
    controls.Raid.Fire();controls.Raid.BeginReload();
    controls.SwitchWeapon();
    Saves.Save(controls,slot);
    controls=Saves.Load(slot,out _);
    Check(!controls.Armed && controls.Raid.Reload==0 && controls.Raid.Magazine==7,"holster stops reload and persists");
    Check(controls.MoveGear(weapon,new(controls.Worn(Gear.Back),0,3))=="","store pistol in pack");
    controls.SwitchWeapon();
    Check(controls.Armed && controls.Worn(Gear.Holster)==weapon && controls.Raid.Magazine==7,"draw original pistol without free ammo");
    controls.Wounds[2]=31;controls.Wounds[5]=69;
    controls.FirstAid();
    Check(controls.Pending?.Part==5 && controls.Places[controls.Pending.Item].Parent==controls.Worn(Gear.Chest),"quick bandage fastest access and worst injury");
    controls.CancelUse();
    Check(controls.Wounds[5]==69 && controls.Places.Keys.Count(n=>controls.Carried(n) && controls.Items[n].Kind==Goods.Bandage)==3,"cancel preserves bandage");
    var light=World.Create();
    var heavy=World.Create();
    light.Store(light.Worn(Gear.Back));
    light.Exert(1,true);heavy.Exert(1,true);
    Check(light.Breath>heavy.Breath && heavy.CanRun,"load changes running cost");
    var invalid=World.Create();
    invalid.Places[bag]=new(box);
    try{Saves.Save(invalid,slot);throw new Exception("cyclic item accepted");}
    catch(InvalidDataException){Check(true,"reject corrupt container cycle");}
    var outcomes=new HashSet<Outcome>();
    for(int seed=0;seed<50;seed++)
    {
        var site=World.Create(seed);
        site.EnterFactory();site.PlayerZ=-8;
        for(int n=0;n<12 && site.Incident==Outcome.None;n++)
            if(site.Raid.Tick(2,false,true))site.ReceiveHit(n%6);
        outcomes.Add(site.Incident);
        site.Validate();
        if(site.Incident==Outcome.Captured && seed%2==0)
        {
            if(!site.Resolve(RescueChoice.Pay) || site.Credits!=10)throw new Exception("cash");
        }
        else if(!site.Resolve(RescueChoice.Wait))throw new Exception("escape");
        site.Validate();
    }
    Check(outcomes.SetEquals([Outcome.Captured,Outcome.Alone,Outcome.Stranger]),"50 encounter seeds and nonlethal recovery");
    // Branch two three-day lives from identical bytes. No emergency assistance or free starter sales.
    Saves.Save(World.Create(),slot);
    var local=Saves.Load(slot,out _);
    var scout=Saves.Load(slot,out _);
    void Do(World actor,Deal deal,Goods good=Goods.Meal)
    {
        string reason=actor.Trade(deal,good);
        if(reason!="")throw new Exception($"{deal} at {actor.Time}: {reason}");
    }
    void Morning(World actor)
    {
        if(!actor.ToggleRoom())throw new Exception("enter room");
        Do(actor,Deal.Sleep);
        if(!actor.ToggleRoom())throw new Exception("leave room");
        actor.Validate();
    }
    for(int day=1;day<=3;day++)
    {
        int startLocal=local.Credits,startScout=scout.Credits;
        if(day==1){Do(local,Deal.Parts);Do(local,Deal.Repair);Do(local,Deal.Help);}
        if(local.Time<480)local.Advance(480-local.Time);
        if(day==2)
        {
            scout.Advance(60);
            Check(local.People[1].State==Activity.Resting && local.Substitute && local.VegOpen && !scout.VegOpen && scout.Wanted==Goods.Greens &&
                local.Wanted==Goods.Parts && local.Routine(3)=="代守菜摊","absence changes opening and orders");
            Do(local,Deal.Parts);
            Check(local.Trade(Deal.Supply)!="" && local.Have(Goods.Parts)==1,"substitute delays procurement");
        }
        for(int i=0;i<2;i++){Do(local,Deal.Greens);Do(local,Deal.Water);Do(local,Deal.Cook);}
        Do(local,Deal.Wait);
        Do(local,Deal.Dinner);Do(local,Deal.Dinner);
        if(day==2)Do(local,Deal.Supply);
        if(local.Trade(Deal.Dinner)=="")throw new Exception("duplicate dinner");
        scout.EnterFactory(day!=3);
        for(int i=0;i<6;i++)if(!scout.Pickup(i))throw new Exception("loot");
        scout.Advance(90);
        scout.ReturnHome();
        if(day==2)for(int i=0;i<3;i++)Do(scout,Deal.Supply);
        foreach(var kind in World.SaleGoods)
            while(scout.Have(kind)>0)Do(scout,Deal.Sell,kind);
        Morning(local);Morning(scout);
        Console.WriteLine($"Day {day} | town {local.Credits-startLocal:+0;-0;0} ({local.Credits}) | field {scout.Credits-startScout:+0;-0;0} ({scout.Credits})");
    }
    Check(local.Minutes==World.Start+4320 && scout.Minutes==local.Minutes && local.Credits>=35 && scout.Credits>=35 &&
        local.Town.Relief+scout.Town.Relief==0 && local.Raid.Number==0,"both routes cover 72 hours without aid");
    Check(local.EnterFactory(true) && local.Pickup(0) && local.ReturnHome() && local.Trade(Deal.Sell,Goods.Greens)=="" &&
        scout.Trade(Deal.Parts)=="" && scout.Trade(Deal.Repair)=="","swap professions without lock-in");
    var garden=World.Create();
    garden.EnterFactory(true);
    garden.Pickup(0);
    long veg=garden.Raid.Loot[0];
    garden.Drop(veg);
    garden.ReturnHome();garden.EnterFactory();
    Check(!garden.NearDrop(veg) && !garden.Recover(veg),"different site cannot retrieve greenhouse drop");
    garden.ReturnHome();garden.EnterFactory(true);
    Saves.Save(garden,slot);
    garden=Saves.Load(slot,out _);
    Check(garden.Raid.Greenhouse && garden.Recover(veg) && !garden.Recover(veg),"persistent greenhouse ground identity");
    garden.ReturnHome();
    garden.ToggleRoom();garden.Store(veg);
    Saves.Save(garden,slot);
    garden=Saves.Load(slot,out _);
    Check(garden.Town.Room && garden.Recover(veg) && !garden.EnterFactory(),"private room and locker roundtrip");
    var stall=World.Create();
    for(int i=0;i<3;i++)Do(stall,Deal.Parts);
    int balance=stall.Credits;
    Check(stall.Trade(Deal.Parts)!="" && stall.Credits==balance && stall.Have(Goods.Parts)==3,"finite stock and rejected transactions");
    Do(stall,Deal.Repair);
    Check(stall.Trade(Deal.Repair)!="" && stall.Have(Goods.Parts)==2,"repair cannot pay twice");
    var old03=System.Text.Json.Nodes.JsonNode.Parse(Saves.Encode(stall))!.AsObject();
    old03["Version"]=2;old03.Remove("Town");
    File.WriteAllText(slot,old03.ToJsonString());
    var imported=Saves.Load(slot,out backup);
    Check(!backup && imported.Version==3 && imported.TodayNet==0 && imported.Have(Goods.Parts)==2,"v0.3 migration retains money and items");
    // Exercise pre-expedition JSON without ever writing into the source slot.
    var legacy=System.Text.Json.Nodes.JsonNode.Parse(Saves.Encode(complete))!.AsObject();
    foreach(var key in new[]{"Raid","Height","Crouched","Grounded","VerticalSpeed"}) legacy.Remove(key);
    legacy["Version"]=1;legacy["NextId"]=1002;
    legacy.Remove("Places");
    for(int n=1002;n<=initial;n++)legacy["Items"]!.AsObject().Remove(n.ToString());
    File.WriteAllText(slot,legacy.ToJsonString());
    Check(Saves.Digest(Saves.Load(slot,out backup))==Saves.Digest(complete) && !backup,"v0.1 field defaults");
    if(args is ["--legacy" or "--site",var source])
    {
        var prior=Saves.Load(source,out backup);
        if(args[0]=="--site")
            Check(!backup && prior.Raid.Active && prior.Gathered==1 && prior.Items.Count==initial+1,"import v0.2 loaded cache");
        else Check(!backup && !prior.Raid.Active && prior.Grounded && prior.Items.Count>=initial,"import archived world");
        Saves.Save(prior,slot);
        Check(Saves.Digest(prior)==Saves.Digest(Saves.Load(slot,out _)),"upgrade archived save in isolated slot");
    }
    Console.WriteLine($"Digest {Saves.Digest(complete)} | {Saves.Encode(complete).Length} bytes | {complete.Transfers} transfers");
}
catch(Exception ex){Console.Error.WriteLine(ex);Environment.ExitCode=1;}
finally { dir.Delete(true); }
