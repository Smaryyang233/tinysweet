using System.Text.Json.Nodes;
using TinySweet.Sim;

static class SocietyTests
{
    static World Reload(World w,string path)
    {
        Saves.Save(w,path);
        var result=Saves.Load(path,out bool backup);
        if(backup || Saves.Digest(w)!=Saves.Digest(result))throw new Exception("Changed across reload");
        return result;
    }

    // Remove all post-v4 fields. Old residents remembered at most sixteen losses.
    static JsonObject V4(World w)
    {
        var json=JsonNode.Parse(Saves.Encode(w))!.AsObject();
        json["Version"]=4;
        json.Remove("Losses");
        void Strip(JsonNode? entry)
        {
            entry!.AsObject().Remove("Event");
            entry.AsObject().Remove("Round");
        }
        foreach(var n in json["Journal"]!.AsArray())Strip(n);
        foreach(var person in json["People"]!.AsArray())
        {
            person!.AsObject().Remove("FormerName");
            var memories=person["Memories"]!.AsArray();
            int kept=0;
            for(int i=memories.Count-1;i>=0;i--)
            {
                Strip(memories[i]);
                if((int)memories[i]!["Topic"]! == 0 && ++kept>16)memories.RemoveAt(i);
            }
        }
        return json;
    }

    public static void Run(Action<bool,string> check,string slot)
    {
        void Reject(World w,long id,string reason)
        {
            var before=Saves.Digest(w);
            check(!w.Recover(id) && Saves.Digest(w)==before,reason+" leaves state unchanged");
        }
        foreach(bool garden in new[]{false,true})
        {
            var w=World.Create();
            long bag=w.Worn(Gear.Back),kit=w.Children(bag).Single(i=>w.Items[i].Kind==Goods.Medkit);
            w.EnterFactory(garden);
            w.MoveGear(1001,new(bag,0,3));
            w.Drop(bag);
            w.ReturnHome();
            var snapshot=w.KnownLoss(bag);
            var roots=w.LostRoots();
            var targets=w.InquiryIds();
            var site=garden?Gear.Greenhouse:Gear.Factory;
            bool Stable()=>w.KnownRoot(1001)==site && w.KnownRoot(kit)==site && w.KnownLoss(bag)==snapshot &&
                roots.SequenceEqual(w.LostRoots()) && targets.SequenceEqual(w.InquiryIds()) && w.RedemptionPrice(bag)==null;
            w.Advance(315);
            check(w.Root(kit)==Gear.Scavenger && w.Grams(bag)<snapshot!.Weight && Stable(),"unseen kit removal preserves list, time, weight and nested ration");
            w=Reload(w,slot);
            w.Advance(360);
            check(w.Root(1001)==Gear.Scavenger && w.Root(kit)==Gear.Shop && Stable(),"unseen pack transfer preserves both observations");
            w.Advance(360);
            check(w.Root(1001)==Gear.Shop && Stable(),"unseen resale preserves both observations");
            w.EnterFactory(!garden);
            w.InspectNearby();
            check(Stable() && !w.Recover(bag),"other map cannot inspect or recover");
            w.ReturnHome();w.EnterFactory(garden);w.InspectNearby();
            check(w.KnownRoot(1001)==0 && w.KnownLoss(bag)?.Weight==0 && !w.Recover(bag),"local inspection confirms absence only");
            w.ReturnHome();
            w.Record("test",200);
            check(targets.Contains(kit) && w.Ask(3,Topic.Lost,bag)?.Event==LostEvent.Sale &&
                w.Recover(bag) && w.Carried(1001) && !w.Carried(kit) && w.KnownRoot(kit)==0 &&
                w.InquiryIds().Contains(kit) && w.Ask(3,Topic.Lost,kit)?.Event==LostEvent.Sale &&
                w.Recover(kit) && w.Children(kit).All(w.Carried),"separate pack and kit sale, recover one then ask for the other");
            Reload(w,slot);
        }

        var ration=World.Create();
        ration.EnterFactory(true);ration.Drop(1001);ration.ReturnHome();
        var last=ration.KnownLoss(1001);
        ration.Advance(675);
        check(last==ration.KnownLoss(1001) && ration.KnownRoot(1001)==Gear.Greenhouse && !ration.Contact &&
            ration.Root(1001)==Gear.Shop && !ration.Recover(1001),"standalone ration has no remote transfer hint");
        check(ration.Ask(3,Topic.Lost,1001)?.Event==LostEvent.Sale && ration.Recover(1001) &&
            ration.Transfer(1001,0,1) && ration.Contact,"redeemed ration retains rescue identity");

        var pair=World.Create();
        long gun=pair.Worn(Gear.Holster),hat=pair.Worn(Gear.Head);
        pair.EnterFactory();pair.Drop(gun);pair.Drop(hat);pair.ReturnHome();
        pair.Advance(375);
        var rumor=pair.Ask(6,Topic.Lost,gun);
        pair.Advance(300);
        check(rumor?.Event==LostEvent.Taken && !pair.KnowsSale(gun) && pair.RedemptionPrice(gun)==null,"taken report cannot quote a sale");
        Reject(pair,gun,"taken report");
        Reject(pair,hat,"unreported sale");
        var sale=pair.Ask(3,Topic.Lost,gun);
        var delayed=pair.Ask(1,Topic.Lost,gun);
        check(delayed?.Event==LostEvent.Taken && pair.Journal.Contains(delayed) && pair.KnowsSale(gun),
            "late taken account cannot demote sale knowledge");
        check(sale?.Happened==pair.Minutes && pair.KnowsSale(gun) && pair.RedemptionPrice(hat)==null,"same-minute quote bound to one ID");
        Reject(pair,hat,"wrong ID");
        pair.EnterFactory();
        check(pair.RedemptionPrice(gun)==null,"no quote during outing");
        Reject(pair,gun,"away");
        pair.ReturnHome();
        pair.Credits=0;
        Reject(pair,gun,"no funds");
        pair.Credits=200;
        pair=Reload(pair,slot);
        int cash=pair.Credits,book=pair.Town.Book.Count;
        check(pair.Recover(gun) && !pair.Recover(gun) && pair.Credits==cash-19 && pair.Town.Book.Count==book+1 &&
            pair.Worn(Gear.Holster)==gun && pair.Ask(3,Topic.Lost,hat)?.Event==LostEvent.Sale && pair.Recover(hat),
            "gun and helmet sold together, charge once each after individual questions");

        var second=World.Create();
        second.EnterFactory();second.Drop(gun);second.ReturnHome();second.Advance(675);
        var first=second.Ask(3,Topic.Lost,gun)!;
        int finder=second.People.First(p=>p.Id>6 && p.Job==3).Id;
        check(second.Recover(gun) && second.Journal[0].Happened==first.Happened &&
            second.Journal[0].Event==LostEvent.Recovered && second.Ask(finder,Topic.Lost,gun)?.Event==LostEvent.Sale &&
            second.KnownLoss(gun)==null && !second.KnowsSale(gun),"same-minute recovery beats late sale from different source");
        second=Reload(second,slot);
        second.EnterFactory(true);second.Drop(gun);second.ReturnHome();
        check(second.Ask(3,Topic.Lost,gun)==first && second.KnownLoss(gun) is {Round:2,ClosedThrough:1,Event:LostEvent.None},
            "prior report remains history on second loss");
        second.Advance(675);
        second=Reload(second,slot);
        Reject(second,gun,"expired sale");
        second.Record("test",100);
        check(second.Ask(3,Topic.Lost,gun) is {Round:2,Event:LostEvent.Sale} && second.Recover(gun) &&
            second.Journal.Contains(first),"new sale requires new knowledge across reload");

        var crowded=World.Create();
        crowded.EnterFactory();crowded.Drop(gun);crowded.ReturnHome();crowded.Advance(675);
        crowded.Ask(3,Topic.Lost,gun);
        crowded.Store(crowded.Worn(Gear.Back));
        long replacement=crowded.Issue(Goods.Pistol,0);
        crowded.Places[replacement]=new(Gear.Holster);
        Reject(crowded,gun,"no free space");

        var batch=World.Create();
        batch.Record("test",1000);
        var ids=new List<long>();
        batch.EnterFactory();
        for(int i=0;i<17;i++)
        {
            long id=batch.Issue(Goods.Bandage,0);
            batch.Places[id]=new(Gear.Pocket,1);
            if(!batch.Drop(id))throw new Exception("batch setup");
            ids.Add(id);
        }
        batch.ReturnHome();
        var questions=batch.InquiryIds();
        batch.Advance(675);
        var old=V4(batch);
        File.WriteAllText(slot,old.ToJsonString());
        var migrated=Saves.Load(slot,out var backup);
        check(!backup && batch.InquiryIds().SequenceEqual(questions) && ids.SequenceEqual(questions) &&
            ids.All(id=>batch.Ask(3,Topic.Lost,id)?.Event==LostEvent.Sale && migrated.Ask(3,Topic.Lost,id)?.Event==LostEvent.Sale),
            "17 individually addressable sales including evicted v4 witness memory");
        migrated=Reload(migrated,slot);
        check(ids.All(id=>migrated.Recover(id) && migrated.Store(id)),"17 distinct IDs redeemable after migration and reload");

        CheckJournal(check,slot);
        CheckHistory(check,slot);
        CheckNames(check,slot);
    }

    static void CheckJournal(Action<bool,string> check,string slot)
    {
        var w=World.Create();
        long gun=w.Worn(Gear.Holster),hat=w.Worn(Gear.Head);
        w.EnterFactory();w.Drop(gun);w.ReturnHome();w.Advance(675);
        var sale=w.Ask(3,Topic.Lost,gun, out bool added)!;
        var old=V4(w);
        check(added && w.Ask(3,Topic.Lost,gun,out added)==sale && !added,"explicit duplicate result");
        for(int i=1;i<World.JournalLimit(Topic.Lost);i++){w.Drop(hat);w.Recover(hat);}
        check(w.Journal.Count==64 && w.Journal.Last()==sale,"capacity includes oldest entry at exact limit");
        w.Drop(hat);w.Recover(hat);
        check(!w.Journal.Contains(sale) && w.KnowsSale(gun) && w.Journal.Count==64,"one past limit removes oldest note only");
        check(w.Ask(3,Topic.Lost,gun,out added)==sale && added && w.Journal.Count==64,"new report at capacity is not a duplicate");
        w.Advance(World.Week);
        for(int i=0;i<10000;i++)
        {
            int speaker=i%World.Population+1;
            switch(i%4)
            {
                case 0: w.Drop(hat);w.Recover(hat);break;
                case 1: w.Ask(speaker,Topic.Market);break;
                case 2: w.Ask(speaker,Topic.Distant);break;
                default:w.SyncBulletin();break;
            }
        }
        check(w.Journal.Count==128 && Enum.GetValues<Topic>().All(t=>w.Journal.Count(n=>n.Topic==t)==World.JournalLimit(t)) &&
            !w.Journal.Contains(sale),"10000 mixed operations saturate independent journal limits");
        w.SyncBulletin(out added);
        check(!added,"repeated bulletin at capacity");
        w.Record("test",100);
        w=Reload(w,slot);
        check(w.KnowsSale(gun) && w.Recover(gun),"active sale survives eviction, seven days and reload");

        var notes=old["Journal"]!.AsArray();
        for(int i=0;i<75;i++)
        {
            var n=notes.Last()!.DeepClone();
            n["SourceId"]=i+7;
            n["Source"]=old["People"]![i+6]!["Name"]!.GetValue<string>();
            notes.Insert(0,n);
        }
        File.WriteAllText(slot,old.ToJsonString());
        w=Saves.Load(slot,out var backup);
        check(!backup && w.Journal.Count==64 && w.Journal[0].SourceId==81 && !w.Journal.Contains(sale) &&
            w.Journal.All(n=>n.Text==sale.Text) && w.KnowsSale(gun),"oversized valid v4 trimmed newest first without changing reports");
        w=Reload(w,slot);
        var good=Saves.Encode(w);
        var legacy=JsonNode.Parse(good)!.AsObject();
        legacy["Journal"]![0]!["Text"]="在旧货商听说的消息，原文不决定类型";
        File.WriteAllText(slot,legacy.ToJsonString());
        var reworded=Saves.Load(slot,out bool ignored);
        check(!ignored && reworded.KnowsSale(gun) && reworded.Journal[0].Event==LostEvent.Sale &&
            reworded.Journal[0].Text.StartsWith("在旧货商"),"structured event independent of display wording");
        File.WriteAllBytes(slot+".bak",good);
        void Corrupt(Action<JsonObject> change,string name)
        {
            var json=JsonNode.Parse(good)!.AsObject();
            change(json);
            File.WriteAllText(slot,json.ToJsonString());
            var fallback=Saves.Load(slot,out var recovered);
            check(recovered && fallback.KnowsSale(gun) && Saves.Encode(fallback).SequenceEqual(good),name);
        }
        Corrupt(j=>j["Journal"]![0]!["Happened"]=w.Minutes-1,"reject mismatched active sale timestamp");
        Corrupt(j=>j["Journal"]![0]!["Text"]=new string('文',257),"reject overlong text");
        Corrupt(j=>j["Journal"]![0]!["Source"]=new string('人',49),"reject overlong source");
        Corrupt(j=>j["Journal"]![0]=j["Journal"]![1]!.DeepClone(),"reject duplicate key");
        Corrupt(j=>{
            var extra=j["Journal"]![0]!.DeepClone();
            extra["SourceId"]=3;extra["Source"]="周衡";
            j["Journal"]!.AsArray().Add(extra);
        },"reject excess v5 topic count");
        Corrupt(j=>j["Losses"]!.AsArray().Add(j["Losses"]![0]!.DeepClone()),"reject duplicate active knowledge");
        Corrupt(j=>j["Losses"]![0]!["ClosedThrough"]=1,"reject reopened closed loss");
        Corrupt(j=>j["People"]![2]!["Memories"]![0]!["Text"]=new string('文',257),"reject oversized resident memory");
    }

    static void CheckHistory(Action<bool,string> check,string slot)
    {
        var w=World.Create();
        long id=w.Worn(Gear.Holster);
        w.EnterFactory();w.Drop(id);w.ReturnHome();w.Advance(675);
        string[] keep=["第1天 07:00  放下 手枪 #1005 · 旧工厂","第1天 08:00  取回 手枪 #1005",
            "第1天 09:00  交出零件 #1015 · 换取放行","第1天 10:00  已脱险 · 经过 90 分钟"];
        foreach(int version in new[]{2,3,4})
        {
            var old=V4(w);
            old["Version"]=version;
            if(version<4)
            {
                old.Remove("Journal");
                foreach(var person in old["People"]!.AsArray())
                {
                    var p=person!.AsObject();
                    foreach(var key in p.Select(k=>k.Key).Except(["Id","Home","Job","Hunger","State"]).ToArray())p.Remove(key);
                }
            }
            if(version==2)old.Remove("Town");
            old["History"]=new JsonArray(keep[0],"第1天 13:00  拾荒者带走 手枪 #1005",keep[1],
                "第1天 19:00  旧货商收购 手枪 #1005",keep[2],"第10天 01:02  路人带走 手枪 #1005",keep[3]);
            foreach(bool useBackup in new[]{false,true})
            {
                File.WriteAllText(slot+".bak",old.ToJsonString());
                File.WriteAllText(slot,useBackup?"{":old.ToJsonString());
                var loaded=Saves.Load(slot,out var backup);
                check(backup==useBackup && loaded.History.SequenceEqual(keep) && loaded.Journal.Count==0 &&
                    !loaded.Recover(id) && loaded.KnownRoot(id)==0,$"v{version} mixed log scrub, backup={backup}");
                loaded=Reload(loaded,slot);
                check(loaded.History.SequenceEqual(keep) && loaded.Journal.Count==0 &&
                    loaded.Ask(3,Topic.Lost,id)?.Event==LostEvent.Sale && Reload(loaded,slot).Recover(id),
                    $"v{version} resave and explicit inquiry, backup={backup}");
            }
        }
    }

    static void CheckNames(Action<bool,string> check,string slot)
    {
        string[] towns=["第七避难所","白桦港","锈铁镇","河谷农场","冻土站","风车坡","红砂驿","海盐岬","星漠绿洲","青铜市","松岭堡","金合欢营"];
        string[] districts=["市集街 维修巷 旧仓区","潮汐通 驿前町 干船坞","熔炉区 轨道坊 钟楼街","谷仓路 水泵站 橡树坪",
            "锅炉区 铁道口 雪松街","拱廊街 磨坊巷 喷泉坪","太阳广场 陶瓦巷 商队门","渔网阶 石桥街 盐仓岸",
            "坎儿井 香料棚 驼铃门","铜匠坊 梯井街 织布棚","松坡路 暖炕坊 哨塔街","鼓楼坪 蓄水池 集市口"];
        foreach(int seed in new[]{0,-37,7301,123456,int.MaxValue})
        {
            var w=World.Create(seed);
            var ids=Enumerable.Range(1,World.Population).ToArray();
            var names=ids.Select(i=>w.Profile(i).Name).ToArray();
            var same=World.Create(seed);
            check(names.Distinct().Count()==1000 && names.Take(6).SequenceEqual(["林岚","许禾","周衡","程露","沈青","陈叔"]) &&
                names.SequenceEqual(ids.Select(i=>same.Profile(i).Name)) && w.People.All(p=>
                    w.Profile(p.Id).Settlement==towns[p.Home] && names[p.Id-1].Contains('·')==(p.Home is not (0 or 1 or 10))) &&
                Enumerable.Range(0,12).All(t=>w.People.Where(p=>p.Home==t).Select(p=>w.Profile(p.Id).District)
                    .ToHashSet().SetEquals(districts[t].Split(' '))),$"unique seeded names and 36 districts, seed {seed}");
            w.Advance(800);
            check(w.People.Any(p=>p.Home!=same.People[p.Id-1].Home) && names.SequenceEqual(ids.Select(i=>w.Profile(i).Name)),
                $"cross-town moves preserve birth names, seed {seed}");
            if(seed!=7301)continue;
            var speaker=ids.Skip(6).First(i=>w.Ask(i,Topic.Distant)!=null);
            var old=V4(w);
            old["People"]![speaker-1]!["Name"]="原姓名";
            old["Journal"]![0]!["Source"]="原姓名";
            string message=w.Journal[0].Text;
            File.WriteAllText(slot,old.ToJsonString());
            var migrated=Saves.Load(slot,out bool backup);
            migrated=Reload(migrated,slot);
            check(!backup && migrated.Journal[0].Source=="原姓名" && migrated.Journal[0].Text==message &&
                names.SequenceEqual(ids.Select(i=>migrated.Profile(i).Name)) &&
                ids.All(i=>migrated.Profile(i).Settlement==w.Profile(i).Settlement),"v4 migration restores birth cultures and preserves original speaker snapshot");
        }
    }
}
