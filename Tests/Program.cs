using TinySweet.Sim;
using System.Text.Json.Nodes;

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
    CheckSociety(complete);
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
    var beforeRemoval=w.Journal.ToArray();
    w.ReturnHome(); w.Advance(360);
    Check(w.Root(bandage)==Gear.Scavenger && w.Root(box)==Gear.Factory,"scavenger only takes medkit");
    int finder=w.People.First(p=>p.Id>6 && w.Profile(p.Id).Occupation=="拾荒者").Id;
    Check(w.Journal.SequenceEqual(beforeRemoval) && w.Ask(finder,Topic.Lost,bag)==null &&
        w.Ask(finder,Topic.Lost,kit)?.ItemId==kit,"removal of nested kit does not imply removal of pack");
    w.Advance(720);
    Saves.Save(w,slot);
    w=Saves.Load(slot,out _);
    Check(w.Root(bag)==Gear.Shop && w.Root(bandage)==Gear.Shop && w.OddJob() && w.OddJob() &&
        !w.Recover(bag) && !w.Recover(kit) && w.Ask(3,Topic.Lost,bag)?.Event==LostEvent.Sale && w.Recover(bag) &&
        w.Ask(3,Topic.Lost,kit)?.Event==LostEvent.Sale &&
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
        if(site.Incident==Outcome.Stranger && (site.Journal.Count!=0 || site.History.Any(s=>s.Contains("带走"))))
            throw new Exception("Unconscious player witnessed a stranger taking gear");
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
    CheckNews(slot);
    var old03=Legacy(stall,2);
    File.WriteAllText(slot,old03.ToJsonString());
    var imported=Saves.Load(slot,out backup);
    Check(!backup && imported.Version==5 && imported.TodayNet==0 && imported.Credits==stall.Credits &&
        imported.Have(Goods.Parts)==2 && imported.Journal.Count==0 && imported.Relations(1000).Length>0,"v0.3 migration retains money and items");
    // Exercise pre-expedition JSON without ever writing into the source slot.
    var fresh=World.Create();
    var legacy=Legacy(fresh,1);
    foreach(var key in new[]{"Raid","Height","Crouched","Grounded","VerticalSpeed"}) legacy.Remove(key);
    legacy["NextId"]=1002;
    legacy.Remove("Places");
    for(int n=1002;n<=initial;n++)legacy["Items"]!.AsObject().Remove(n.ToString());
    File.WriteAllText(slot,legacy.ToJsonString());
    Check(Saves.Digest(Saves.Load(slot,out backup))==Saves.Digest(fresh) && !backup,"v0.1 field defaults and seeded society");
    CheckUpgrade(slot);
    SocietyTests.Run(Check,slot);
    if(args is ["--legacy" or "--site",var source])
    {
        var prior=Saves.Load(source,out backup);
        Check(prior.Version==5 && prior.Profile(1).Name=="林岚" && prior.Relations(1000).Length>0,"archived society migration");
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

void CheckSociety(World fast)
{
    var minute=World.Create();
    var ten=World.Create();
    var other=World.Create(113);
    var ids=Enumerable.Range(1,1000).ToArray();
    var start=ids.Select(minute.Profile).ToArray();
    Check(World.Population==1000 && start.Take(6).Select(p=>(p.Name,p.Occupation))
        .SequenceEqual(World.Neighbors.Select(n=>(n.Name,n.Job))) &&
        start.Select(p=>p.Name).Distinct().Count()==1000 && start.All(p=>p.Cash>0 &&
        new[]{p.Name,p.Occupation,p.Settlement,p.District,p.Personality,p.Goal}.All(s=>s.Length>0) &&
        minute.Relations(p.Id).Length>0 && minute.Relations(p.Id).All(b=>b.Id!=p.Id && b.Name==minute.Profile(b.Id).Name)),
        "1000 complete profiles, street contacts and original six neighbors");
    Check(start.SequenceEqual(ids.Select(ten.Profile)) && Saves.Digest(minute)==Saves.Digest(ten) &&
        ids.Skip(6).Any(i=>minute.Profile(i).Name!=other.Profile(i).Name && !minute.Relations(i).SequenceEqual(other.Relations(i))),
        "seeded profiles and relationships");
    Check(start.Skip(6).Any(p=>fast.Profile(p.Id).Moves>0 && fast.Profile(p.Id).Settlement!=p.Settlement) &&
        ids.Take(6).All(i=>fast.Profile(i).Moves==0),"distant moves change home while local neighbors stay");
    Check(ids.Skip(6).All(i=>fast.Profile(i).Workdays==7) &&
        ids.Sum(i=>fast.Profile(i).Cash)==start.Sum(p=>p.Cash)+7*minute.People.Skip(6).Sum(p=>12+p.Job),
        "daily wages and conserved trade payments");
    Check(ids.Skip(6).Sum(i=>fast.Profile(i).Trades)==2*fast.Transfers &&
        ids.Skip(6).Any(i=>fast.Items[i].Owner!=i && fast.Profile(i).Trades>0 &&
            !fast.Relations(i).SequenceEqual(minute.Relations(i))),"trade changes ownership and relationships");
    for(int i=0;i<World.Week;i++)minute.Advance(1);
    for(int i=0;i<World.Week;i+=10)ten.Advance(10);
    Check(Saves.Encode(minute).SequenceEqual(Saves.Encode(ten)) && Saves.Encode(ten).SequenceEqual(Saves.Encode(fast)) &&
        Saves.Digest(minute)==Saves.Digest(fast) && Saves.Digest(ten)==Saves.Digest(fast),
        "seven days byte-identical and digest-identical at 1, 10 and 10080 minute steps");
    Check(minute.Journal.Count==0 && minute.Ask(6,Topic.Distant) is {Evidence:Evidence.Reported,SourceId:6},
        "distant news reaches the market but requires a conversation");
}

void CheckNews(string slot)
{
    var w=World.Create();
    long gun=w.Worn(Gear.Holster);
    w.EnterFactory();
    w.Drop(gun);
    w.ReturnHome();
    w.Advance(315);
    Check(w.Root(gun)==Gear.Scavenger && w.Ask(6,Topic.Lost,gun)==null && w.Journal.Count==0 &&
        !w.History.Any(s=>s.Contains("带走")),"unseen removal stays private, no instant rumor");
    w.Advance(59);
    Check(w.Ask(6,Topic.Lost,gun)==null && w.Journal.Count==0,"no rumor before contact");
    w.Advance(1);
    Check(w.Ask(1,Topic.Lost,gun)==null && w.Ask(6,Topic.Lost,gun+1)==null && w.Journal.Count==0,
        "no same-tick gossip chain or unrelated item hint");
    var first=w.Ask(6,Topic.Lost,gun)!;
    Check(first is {Evidence:Evidence.Reported,SourceId:6,Source:"陈叔",Happened:780,Learned:840} &&
        first.ItemId==gun && first.Text.Contains("拾荒者") && w.Ask(6,Topic.Lost,gun)==first && w.Journal.Count==1,
        "informed resident gives a dated, deduplicated report");
    Saves.Save(w,slot);
    var branch=Saves.Load(slot,out _);
    for(int i=0;i<300;i++)branch.Advance(1);
    w.Advance(300);
    Check(w.Root(gun)==Gear.Shop && w.Journal.Single()==first && !first.Text.Contains("旧货商") &&
        !w.History.Any(s=>s.Contains("收购")) && Saves.Digest(branch)==Saves.Digest(w),
        "resale cannot rewrite a report, even across reload");
    Check(w.Ask(1,Topic.Lost,gun)?.Text==first.Text && w.Ask(3,Topic.Lost,gun)?.Text.Contains("旧货商")==true &&
        w.Journal.Last()==first,"neighbor still recalls earlier news while the shop witness knows the sale");
    var bulletin=w.SyncBulletin();
    Check(w.SyncBulletin()==bulletin && bulletin.Evidence==Evidence.Reported && bulletin.Source=="市集公告" &&
        bulletin.Text==w.Bulletin && w.Ask(2,Topic.Market)?.Text==w.Bulletin &&
        w.Journal.Count(n=>n.Topic==Topic.Market)==2,"explicit bulletin sync and market conversation");
    Check(w.Recover(gun) && w.Journal[0] is {Evidence:Evidence.Witnessed,SourceId:0} &&
        w.Journal[0].ItemId==gun && w.Journal.Last()==first,"repurchase records direct experience separately");
    Saves.Save(w,slot);
    Check(Saves.Load(slot,out _).Journal.SequenceEqual(w.Journal),"journal snapshots survive save and load");

    var unseen=World.Create();
    unseen.EnterFactory(true);unseen.Drop(gun);unseen.ReturnHome();
    unseen.Advance(720);
    Check(unseen.Root(gun)==Gear.Shop && unseen.Journal.Count==0 && !unseen.Recover(gun) && unseen.SyncBulletin().Topic==Topic.Market &&
        unseen.Journal.All(n=>n.ItemId==0 && !n.Text.Contains("旧货商")) && unseen.Ask(3,Topic.Lost,gun)?.ItemId==gun,
        "unseen resale remains private even after reading the bulletin");
    var seen=World.Create();
    seen.EnterFactory();seen.Drop(gun);seen.PlayerX+=3;
    seen.Advance(360);
    Check(seen.Journal.Single() is {Evidence:Evidence.Witnessed,Happened:780,Learned:780} &&
        seen.Journal[0].ItemId==gun,"nearby conscious player witnesses removal");
    var market=World.Create();
    var early=market.SyncBulletin();
    market.Advance(60);
    var prior=market.Relations(2);
    Check(market.Trade(Deal.Help)=="" && !prior.SequenceEqual(market.Relations(2)) &&
        market.Journal.Single()==early && market.Ask(4,Topic.Market)?.Text==market.Bulletin &&
        market.SyncBulletin().Text!=early.Text,"local help strengthens contacts, bulletin changes require explicit refresh");
}

JsonObject Legacy(World w,int version)
{
    var json=JsonNode.Parse(Saves.Encode(w))!.AsObject();
    json["Version"]=version;
    json.Remove("Journal");
    json.Remove("Losses");
    if(version<3)json.Remove("Town");
    foreach(var person in json["People"]!.AsArray())
    {
        var p=person!.AsObject();
        foreach(var key in p.Select(pair=>pair.Key).Except(["Id","Home","Job","Hunger","State"]).ToArray())p.Remove(key);
    }
    return json;
}

void CheckUpgrade(string slot)
{
    var old=World.Create(19);
    old.Advance(60);
    old.Trade(Deal.Help);
    old.Trade(Deal.Parts);
    old.EnterFactory(true);
    old.Pickup(0);
    long gun=old.Worn(Gear.Holster);
    old.Drop(gun);
    old.PlayerX+=10;
    old.Advance(725); // The 08:45 drop is first processed at 14:50 and resold at 20:50.
    File.WriteAllText(slot,Legacy(old,3).ToJsonString());
    var loaded=Saves.Load(slot,out bool backup);
    Check(!backup && loaded.Version==5 && loaded.Minutes==old.Minutes && loaded.Town.Book.SequenceEqual(old.Town.Book) &&
        loaded.Relations(2).SequenceEqual(old.Relations(2)) && loaded.Town.Trusted &&
        loaded.Town.Parts==old.Town.Parts && loaded.Credits==old.Credits && loaded.Raid.Greenhouse && loaded.Raid.Active &&
        loaded.Gathered==1 && loaded.Root(gun)==Gear.Shop && loaded.Journal.Count==0 &&
        Saves.Digest(loaded)==Saves.Digest(Saves.Load(slot,out _)),"v3 migration retains market, outing and items without invented journal");
    Check(loaded.Ask(3,Topic.Lost,gun)?.Text.Contains("旧货商")==true,"old shop inventory can be learned by asking");
    Saves.Save(loaded,slot);
    Check(Saves.Digest(loaded)==Saves.Digest(Saves.Load(slot,out _)),"v3 to v5 roundtrip");
    var corrupt=JsonNode.Parse(Saves.Encode(loaded))!;
    corrupt["Journal"]![0]!["Learned"]=loaded.Minutes+1;
    File.WriteAllText(slot,corrupt.ToJsonString());
    Check(Saves.Load(slot,out backup).Version==5 && backup,"reject future journal time and migrate v3 backup");
}
