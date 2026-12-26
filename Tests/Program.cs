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
    Console.WriteLine($"Digest {Saves.Digest(complete)} | {Saves.Encode(complete).Length} bytes | {complete.Transfers} transfers");
}
finally { dir.Delete(true); }
