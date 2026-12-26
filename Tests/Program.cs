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
    Check(complete.Day==8 && complete.Time==420 && complete.Shifts==14000 && complete.Transfers>0 &&
          complete.People.Length==1000 && complete.Items.Count==1001,"seven days, 1000 residents");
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
    Check(raid.Collect(0) && !raid.Collect(0) && !raid.Collect(-1),"loot once");
    for(int n=1;n<6;n++) raid.Collect(n);
    raid.Tick(5,true,false);
    Check(raid.Water<100 && raid.Energy<100 && raid.Consume()!=null && raid.Count==5,"survival and supplies");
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
          restored.Raid.Count==5 && !restored.Grounded,"site, movement and guard persist");
    Check(restored.ReturnHome() && !restored.ReturnHome() && restored.Items.Count==1006 &&
          restored.Items.Values.Count(item=>item.Owner==0)==6,"extract exactly once");
    Check(restored.EnterFactory() && restored.Raid.Number==2 && restored.Raid.GuardHealth==3 &&
          restored.Raid.Count==0 && restored.Raid.Collect(0),"refresh only on new outing");
    for(int n=0;n<7;n++) restored.Raid.Tick(2,false,true);
    Check(restored.Raid.Health==0 && restored.ReturnHome(true) && restored.Minutes==World.Start+180 &&
          restored.Items.Count==1006,"rescue keeps prior inventory");
    // Exercise pre-expedition JSON without ever writing into the source slot.
    var legacy=System.Text.Json.Nodes.JsonNode.Parse(Saves.Encode(complete))!.AsObject();
    foreach(var key in new[]{"Raid","Height","Crouched","Grounded","VerticalSpeed"}) legacy.Remove(key);
    File.WriteAllText(slot,legacy.ToJsonString());
    Check(Saves.Digest(Saves.Load(slot,out backup))==Saves.Digest(complete) && !backup,"v0.1 field defaults");
    if(args is ["--legacy",var source])
    {
        var prior=Saves.Load(source,out backup);
        Check(!backup && !prior.Raid.Active && prior.Grounded && prior.Items.Count>=1001,"import archived v0.1 save");
        Saves.Save(prior,slot);
        Check(Saves.Digest(prior)==Saves.Digest(Saves.Load(slot,out _)),"upgrade archived save in isolated slot");
    }
    Console.WriteLine($"Digest {Saves.Digest(complete)} | {Saves.Encode(complete).Length} bytes | {complete.Transfers} transfers");
}
finally { dir.Delete(true); }
