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
            second.Journal[0].Event==LostEvent.Recovered && second.Ask(finder,Topic.Lost,gun)==null &&
            second.HearLostReport(finder,gun)?.Event==LostEvent.Sale &&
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
        CheckLegacyLostMigration(check,slot);
        CheckCorruptV1Saves(check,slot);
        CheckPhysicalTimestamps(check,slot);
        CheckExplicitInquiry(check,slot);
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
                    w.Profile(p.Id).Settlement==towns[p.Home] && names[p.Id-1].Contains('·')==(p.Home is not (0 or 1 or 10)) &&
                    (p.Id<=6 || World.MatchesCulture(p.Home,names[p.Id-1]))) &&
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

    static void CheckLegacyLostMigration(Action<bool,string> check,string slot)
    {
        World Upgrade(JsonObject legacy)
        {
            File.WriteAllText(slot,legacy.ToJsonString());
            var loaded=Saves.Load(slot,out bool backup);
            if(backup)throw new Exception("Unexpected backup during legacy upgrade");
            return Reload(loaded,slot);
        }
        (long[] Roots,long[] Inquiry,long RationRoot,Loss? RationLoss,
            (long Id,long Parent,int Since,int Weight,bool Rough,bool Shop,int? Price,bool Can,bool Ask)[] Rows)
            View(World w)
        {
            var roots=w.LostRoots();
            var rows=roots.Select(id=>{
                var loss=w.KnownLoss(id);
                bool shop=w.KnowsSale(id);
                int? price=w.RedemptionPrice(id);
                bool can=w.NearDrop(id) || loss==null && !w.Raid.Active || price!=null;
                bool ask=loss!=null && !shop && !can;
                return (id,loss?.Last.Parent??0,loss?.Last.Since??0,loss?.Weight??0,loss?.Rough??false,shop,price,can,ask);
            }).ToArray();
            return (roots,w.InquiryIds(),w.KnownRoot(1001),w.KnownLoss(1001),rows);
        }
        bool SameView(World a,World b)
        {
            var va=View(a); var vb=View(b);
            return va.Roots.SequenceEqual(vb.Roots) && va.Inquiry.SequenceEqual(vb.Inquiry) &&
                va.RationRoot==vb.RationRoot && va.RationLoss==vb.RationLoss &&
                va.Rows.SequenceEqual(vb.Rows);
        }
        foreach(bool garden in new[]{false,true})
        {
            string tag=garden?"greenhouse":"factory";
            long site=garden?Gear.Greenhouse:Gear.Factory;
            var w=World.Create();
            long bag=w.Worn(Gear.Back),kit=w.Children(bag).Single(i=>w.Items[i].Kind==Goods.Medkit);
            w.EnterFactory(garden);
            w.MoveGear(1001,new(bag,0,3));
            w.Drop(bag);
            w.ReturnHome();
            var oldBeforeKit=V4(w);
            w.Advance(315); // 13:00: medkit taken, pack still on ground with mutated Since=780
            var oldAfterKit=V4(w);
            w.Advance(360); // 19:00: whole pack taken, medkit sold
            var oldAfterPack=V4(w);
            w.Advance(360); // 01:00 day 2: whole pack sold
            var oldAfterSale=V4(w);

            var u1=Upgrade(oldBeforeKit);
            var u2=Upgrade(oldAfterKit);
            var u3=Upgrade(oldAfterPack);
            var u4=Upgrade(oldAfterSale);
            check(u1.Journal.Count==0 && u1.KnownLoss(bag) is {Rough:true,Weight:0,Last.Parent:var p,Last.Since:420} && p==site &&
                SameView(u1,u2) && SameView(u1,u3) && SameView(u1,u4),
                $"M2c legacy pack upgrade hides covert transfers on {tag}");

            // On-site check and active inquiry reveal reality for all four states.
            int finder=u2.People.First(person=>person.Id>6 && person.Job==3).Id;
            u1.EnterFactory(garden); u1.InspectNearby();
            check(u1.KnownLoss(bag) is {Rough:false} && u1.KnownLoss(bag)!.Weight==u1.Grams(bag) &&
                u1.KnownRoot(1001)==site && u1.KnownRoot(kit)==site && u1.LostRoots().SequenceEqual([bag]) &&
                u1.Recover(bag) && u1.Carried(1001) && u1.Carried(kit),
                $"M2c legacy before-kit on-site check recovers intact pack on {tag}");

            u2.EnterFactory(garden); u2.InspectNearby();
            check(u2.KnownLoss(bag) is {Rough:false} && u2.KnownLoss(bag)!.Weight==u2.Grams(bag) &&
                u2.KnownRoot(1001)==site && u2.KnownRoot(kit)==0 &&
                u2.Ask(finder,Topic.Lost,kit)?.Event==LostEvent.Taken && u2.Recover(bag) && u2.Carried(1001) && !u2.Carried(kit),
                $"M2c legacy after-kit on-site check reveals lighter pack and missing kit on {tag}");

            u3.EnterFactory(garden); u3.InspectNearby();
            check(!u3.NearDrop(bag) && !u3.Recover(bag),$"M2c legacy after-pack cannot recover missing pack on {tag}");
            u3.ReturnHome(); u3.Record("test",200);
            check(u3.Ask(finder,Topic.Lost,bag)?.Event==LostEvent.Taken &&
                u3.Ask(3,Topic.Lost,kit)?.Event==LostEvent.Sale && u3.Recover(kit),
                $"M2c legacy after-pack active inquiry reveals taken pack and sold kit on {tag}");

            u4.EnterFactory(garden); u4.InspectNearby();
            check(!u4.NearDrop(bag) && !u4.Recover(bag),$"M2c legacy after-sale cannot recover sold pack on {tag}");
            u4.ReturnHome(); u4.Record("test",200);
            check(u4.Ask(3,Topic.Lost,bag)?.Event==LostEvent.Sale && u4.Recover(bag) && u4.Carried(1001) &&
                u4.Ask(3,Topic.Lost,kit)?.Event==LostEvent.Sale && u4.Recover(kit) && u4.Children(kit).All(u4.Carried),
                $"M2c legacy after-sale active inquiry redeems pack and kit on {tag}");

            // Lone #1001 across ground, scavenger, and shop states.
            var lone=World.Create();
            lone.EnterFactory(garden); lone.Drop(1001); lone.ReturnHome();
            var l1=Upgrade(V4(lone));
            lone.Advance(315);
            var l2=Upgrade(V4(lone));
            lone.Advance(360);
            var l3=Upgrade(V4(lone));
            check(l1.KnownRoot(1001)==site && l1.KnownLoss(1001) is {Rough:true,Weight:0,Last.Since:420} &&
                SameView(l1,l2) && SameView(l1,l3),
                $"M2c legacy lone #1001 upgrade hides covert transfers on {tag}");
            l1.EnterFactory(garden); l1.InspectNearby();
            check(l1.KnownLoss(1001) is {Rough:false} && l1.Recover(1001),$"M2c legacy lone #1001 on-site check on {tag}");
            check(l2.Ask(finder,Topic.Lost,1001)?.Event==LostEvent.Taken &&
                l3.Ask(3,Topic.Lost,1001)?.Event==LostEvent.Sale && l3.Recover(1001),
                $"M2c legacy lone #1001 active inquiry on {tag}");
        }
    }

    static void CheckCorruptV1Saves(Action<bool,string> check,string slot)
    {
        var fresh=World.Create();
        int initial=fresh.Items.Count;
        var goodWorld=World.Create();
        goodWorld.Advance(120);
        var goodBytes=Saves.Encode(goodWorld);
        JsonObject BaseV1()
        {
            var json=JsonNode.Parse(Saves.Encode(fresh))!.AsObject();
            json["Version"]=1;
            json.Remove("Journal");
            json.Remove("Losses");
            json.Remove("Town");
            json.Remove("Places");
            foreach(var key in new[]{"Raid","Height","Crouched","Grounded","VerticalSpeed"})json.Remove(key);
            foreach(var person in json["People"]!.AsArray())
            {
                var p=person!.AsObject();
                foreach(var key in p.Select(pair=>pair.Key).Except(["Id","Home","Job","Hunger","State"]).ToArray())p.Remove(key);
            }
            for(int n=1002;n<=initial;n++)json["Items"]!.AsObject().Remove(n.ToString());
            json["NextId"]=1002;
            return json;
        }
        File.WriteAllText(slot,BaseV1().ToJsonString());
        var validV1=Saves.Load(slot,out bool backup);
        check(!backup && Saves.Digest(validV1)==Saves.Digest(fresh),"v1 valid NextId=1002 upgrades cleanly");

        void ExpectFallbackAndResave(Action<JsonObject> mutate,string name)
        {
            var bad=BaseV1();
            mutate(bad);
            File.WriteAllBytes(slot+".bak",goodBytes);
            File.WriteAllText(slot,bad.ToJsonString());
            var recovered=Saves.Load(slot,out bool usedBackup);
            check(usedBackup && Saves.Encode(recovered).SequenceEqual(goodBytes),name+" falls back to backup");
            // Re-saving over the corrupt primary must succeed without clobbering the good backup.
            var updated=Saves.Load(slot,out _);
            updated.Advance(30);
            Saves.Save(updated,slot);
            var bakAfter=File.ReadAllBytes(slot+".bak");
            var primaryAfter=Saves.Load(slot,out bool afterBackup);
            check(!afterBackup && Saves.Digest(primaryAfter)==Saves.Digest(updated) && bakAfter.SequenceEqual(goodBytes),
                name+" re-save preserves good backup");
        }
        ExpectFallbackAndResave(j=>j.Remove("NextId"),"v1 missing NextId");
        ExpectFallbackAndResave(j=>j["NextId"]=1001,"v1 NextId=1001");
        ExpectFallbackAndResave(j=>j["Items"]!["2"]!["Id"]=1,"v1 duplicate item Id");
        ExpectFallbackAndResave(j=>{
            var items=j["Items"]!.AsObject();
            items.Remove("500");
            items["1002"]=new JsonObject{["Id"]=1002,["Kind"]=0,["Owner"]=0};
        },"v1 hole in item IDs");
        ExpectFallbackAndResave(j=>j["NextId"]=long.MaxValue,"v1 NextId=long.MaxValue");
        ExpectFallbackAndResave(j=>j["NextId"]=long.MaxValue-5,"v1 near-max NextId");
        ExpectFallbackAndResave(j=>{
            j["Raid"]=new JsonObject{
                ["Number"]=1,["Active"]=true,["Contents"]=new JsonArray(0,1,2,3,0,1),
                ["Collected"]=1,["Used"]=0,["Loot"]=null
            };
        },"v1 corrupt Raid with null Loot");
        ExpectFallbackAndResave(j=>{
            j["Raid"]=new JsonObject{
                ["Number"]=1,["Active"]=true,["Contents"]=new JsonArray(0,1,2,3,0,1),
                ["Collected"]=1,["Used"]=0,["Loot"]=new JsonArray()
            };
        },"v1 corrupt Raid with wrong-length Loot");
    }

    static void CheckPhysicalTimestamps(Action<bool,string> check,string slot)
    {
        var w=World.Create();
        long gun=w.Worn(Gear.Holster);
        w.EnterFactory(); w.Drop(gun); w.ReturnHome();
        w.Advance(675);
        var sale=w.Ask(3,Topic.Lost,gun);
        check(sale is {Event:LostEvent.Sale} && sale.Happened==w.Minutes && w.KnowsSale(gun),"same-minute sale baseline");
        var goodBytes=Saves.Encode(w);
        void ExpectReject(Action<JsonObject> mutate,string name)
        {
            var bad=JsonNode.Parse(goodBytes)!.AsObject();
            mutate(bad);
            File.WriteAllBytes(slot+".bak",goodBytes);
            File.WriteAllText(slot,bad.ToJsonString());
            var recovered=Saves.Load(slot,out bool usedBackup);
            check(usedBackup && Saves.Encode(recovered).SequenceEqual(goodBytes),name+" rejected with backup fallback");
            recovered.Advance(1);
            Saves.Save(recovered,slot);
            var reloaded=Saves.Load(slot,out bool afterBackup);
            check(!afterBackup && Saves.Digest(reloaded)==Saves.Digest(recovered) && reloaded.KnowsSale(gun),
                name+" backup advances and re-saves cleanly");
        }
        ExpectReject(j=>j["Places"]![gun.ToString()]!["Since"]=w.Minutes+1,"v5 future physical Since (Minutes+1)");
        ExpectReject(j=>j["Places"]![gun.ToString()]!["Since"]=World.Start-1,"v5 out-of-range physical Since (Start-1)");
        ExpectReject(j=>j["Places"]![gun.ToString()]!["Since"]=0,"v5 zero physical Since");
        ExpectReject(j=>j["Places"]![gun.ToString()]!["Since"]=w.Minutes-10,"v5 valid-but-mismatched physical Since");
        ExpectReject(j=>{
            j["Losses"]![0]!["Event"]=0;
            j["Losses"]![0]!["Last"]!["Parent"]=0;
        },"v5 contradictory journal sale vs unknown observation");

        // In-memory mismatched or future physical timestamp rejects quote and charge.
        var mem=Saves.Load(slot,out _);
        int cashBefore=mem.Credits;
        mem.Places[gun]=mem.Places[gun] with{Since=mem.Minutes+1};
        check(!mem.KnowsSale(gun) && mem.RedemptionPrice(gun)==null && !mem.Recover(gun) && mem.Credits==cashBefore,
            "future physical Since rejects quote and charge");
        mem.Places[gun]=mem.Places[gun] with{Since=World.Start};
        check(!mem.KnowsSale(gun) && mem.RedemptionPrice(gun)==null && !mem.Recover(gun) && mem.Credits==cashBefore,
            "valid-but-mismatched physical Since rejects quote and charge");

        // Verified legacy v4 sentinel Since==0 normalizes once to Start during migration.
        var v4=V4(w);
        v4["Journal"]!.AsArray().Clear();
        foreach(var person in v4["People"]!.AsArray())
            person!["Memories"]!.AsArray().Clear();
        for(int i=0;i<World.Neighbors.Length;i++)
            v4["People"]![i]!["Memories"]!.AsArray().Add(new JsonObject{
                ["Topic"]=1,["ItemId"]=0,["Happened"]=World.Start,["Learned"]=World.Start,["From"]=0,["Text"]=w.Bulletin});
        v4["Places"]![gun.ToString()]!["Since"]=0;
        File.WriteAllText(slot,v4.ToJsonString());
        var normalized=Saves.Load(slot,out bool normBak);
        check(!normBak && normalized.Places[gun].Since==World.Start &&
            normalized.Ask(3,Topic.Lost,gun)?.Event==LostEvent.Sale && normalized.KnowsSale(gun),
            "legacy v4 sentinel Since=0 normalizes once to Start");

        // Non-multiple-of-10 Taken time (e.g. Outcome.Stranger) decodes properly after resale at NextTen(when+360).
        var offTick=World.Create();
        offTick.Advance(3); // 07:03 (423)
        offTick.EnterFactory(); offTick.Drop(gun); offTick.ReturnHome();
        offTick.Places[gun]=new(Gear.Scavenger,Since:423);
        offTick.Advance(370); // advances past 783 -> 790 (NextTen(423+360)=790) -> resold at 790
        var offV4=V4(offTick);
        offV4["Journal"]!.AsArray().Add(new JsonObject{
            ["Topic"]=0,["ItemId"]=gun,["Happened"]=423,["Learned"]=430,["Evidence"]=1,
            ["SourceId"]=6,["Source"]="陈叔",["Text"]=$"拾荒者带走 手枪 #{gun}"});
        File.WriteAllText(slot,offV4.ToJsonString());
        var offMigrated=Saves.Load(slot,out bool offBak);
        check(!offBak && offMigrated.KnownLoss(gun) is {Event:LostEvent.Taken,Last.Since:423},
            "v4 off-tick Taken time decodes against NextTen(when+360) resale");
    }

    static void CheckExplicitInquiry(Action<bool,string> check,string slot)
    {
        var w=World.Create();
        long gun=w.Worn(Gear.Holster),hat=w.Worn(Gear.Head),armor=w.Worn(Gear.Torso);
        w.EnterFactory(); w.Drop(gun); w.Drop(hat); w.ReturnHome();
        w.Advance(675);
        string before=Saves.Digest(w);
        check(w.Ask(3,Topic.Lost)==null && w.Ask(3,Topic.Lost,0)==null && w.Ask(3,Topic.Lost,-1)==null &&
            w.Ask(3,Topic.Lost,armor)==null && w.Ask(3,Topic.Lost,999999)==null &&
            w.Ask(3,Topic.Market,gun)==null && w.Journal.Count==0 &&
            !w.KnowsSale(gun) && !w.KnowsSale(hat) && Saves.Digest(w)==before,
            "M3 rejects wildcard 0, negative, carried and unknown IDs without side effects");
        var first=w.Ask(3,Topic.Lost,gun,out bool added);
        check(first is {Event:LostEvent.Sale} && first.ItemId==gun && added &&
            w.KnowsSale(gun) && !w.KnowsSale(hat) && w.RedemptionPrice(gun)!=null && w.RedemptionPrice(hat)==null,
            "M3 explicit gun inquiry authorizes gun only");
        var dup=w.Ask(3,Topic.Lost,gun,out added);
        check(dup==first && !added && !w.KnowsSale(hat) && w.Journal.Count==1,
            "M3 duplicate inquiry does not leak or authorize second item");
        var second=w.Ask(3,Topic.Lost,hat,out added);
        check(second is {Event:LostEvent.Sale} && second.ItemId==hat && added &&
            w.KnowsSale(gun) && w.KnowsSale(hat) && w.Journal.Count==2,
            "M3 explicit second inquiry authorizes hat separately");
        Reload(w,slot);
    }
}
