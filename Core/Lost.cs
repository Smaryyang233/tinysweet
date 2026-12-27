using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
namespace TinySweet.Sim;

public enum LostEvent { None, Taken, Sale, Recovered, Legacy }

// Last is a player observation. A positive parent is the last known container,
// zero means missing. Each item keeps its own generation even after recovery.
public sealed record Loss(long Id,int Round,int ClosedThrough,Place Last,int Weight,LostEvent Event,
    [property: JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] bool Rough=false)
{
    [JsonIgnore] public bool Open=>Round>ClosedThrough;
}

public sealed partial class World
{
    [JsonInclude] internal List<Loss> Losses {get;set;}=[];
    Loss? Trace(long id)=>Losses.Find(l=>l.Id==id);
    public Loss? KnownLoss(long id)=>Trace(id) is {Open:true} l?l:null;

    void SetLoss(Loss loss)
    {
        int i=Losses.FindIndex(l=>l.Id==loss.Id);
        if(i<0)Losses.Add(loss);
        else Losses[i]=loss;
    }

    void BeginLoss(long id,Place seen)
    {
        int prior=Trace(id)?.Round??0;
        SetLoss(new(id,checked(prior+1),prior,seen,seen.Parent==0?0:Grams(id),LostEvent.None));
        foreach(long child in Children(id))BeginLoss(child,Places[child]);
    }

    void CloseLoss(long id)
    {
        if(KnownLoss(id) is not Loss l)return;
        SetLoss(l with{ClosedThrough=l.Round,Last=new(0,Since:Minutes),Weight=0,Event=LostEvent.Recovered,Rough=false});
        foreach(long child in Children(id))CloseLoss(child);
        DetachMissing(id);
    }

    // A kit may have gone missing before the pack itself was inspected.
    void DetachMissing(long parent)
    {
        foreach(var l in Losses.Where(l=>l.Open && l.Last.Parent==parent && Places[l.Id].Parent!=parent).ToArray())
            SetLoss(l with{Last=new(0,Since:Minutes),Weight=0,Rough=false});
    }

    void RefreshObserved(long id)
    {
        if(KnownLoss(id) is not Loss l)return;
        SetLoss(l with{Last=Places[id] with{Since=Minutes},Weight=Grams(id),Event=LostEvent.None,Rough=false});
        foreach(long child in Children(id))RefreshObserved(child);
    }

    public void InspectNearby()
    {
        if(Incident!=Outcome.None)return;
        for(int i=0;i<Losses.Count;i++)
        {
            var l=Losses[i];
            if(!l.Open)continue;
            if(l.Rough)
            {
                if(NearDrop(l.Id))RefreshObserved(l.Id);
                continue;
            }
            if(l.Last.Parent!=Site)continue;
            float x=PlayerX-l.Last.FloorX,z=PlayerZ-l.Last.FloorZ;
            if(x*x+z*z>4)continue;
            if(!NearDrop(l.Id))
                Losses[i]=l with{Last=new(0,Since:Minutes),Weight=0};
            else if(l.Weight!=Grams(l.Id))
            {
                Losses[i]=l with{Weight=Grams(l.Id)};
                DetachMissing(l.Id);
            }
        }
    }

    // Lists and location labels follow the remembered tree, never unseen custody.
    public long[] LostRoots()=>Children(Gear.Stash)
        .Concat(Losses.Where(l=>l.Open && l.Last.Parent<=0).Select(l=>l.Id))
        .OrderByDescending(NearDrop).ToArray();
    public bool CanInquire(long id)=>id>0 && KnownLoss(id) is Loss l && (l.Last.Parent<=0 || Items[l.Id].Kind==Goods.Medkit);
    public long[] InquiryIds()=>Losses.Where(l=>CanInquire(l.Id)).Select(l=>l.Id).ToArray();
    public long KnownRoot(long id)
    {
        if(KnownLoss(id)==null)return Root(id);
        for(int left=Losses.Count;id>0;left--)
        {
            if(left<=0 || KnownLoss(id) is not Loss l)throw new InvalidDataException("Invalid remembered container");
            id=l.Last.Parent;
        }
        return id;
    }

    void ApplyReport(JournalEntry n)
    {
        if(n.Event is not (LostEvent.Taken or LostEvent.Sale) || KnownLoss(n.ItemId) is not Loss l ||
           l.Round!=n.Round || l.Event>=n.Event)return;
        var last=new Place(n.Event==LostEvent.Sale?Gear.Shop:Gear.Scavenger,Since:n.Happened);
        // A report describes the item, not its unseen contents.
        SetLoss(l with{Last=last,Event=n.Event,Weight=0,Rough=false});
    }

    public bool KnowsSale(long id)=>KnownLoss(id) is {Event:LostEvent.Sale} l &&
        Places.TryGetValue(id,out var p) && p.Parent==Gear.Shop &&
        p.Since>=Start && p.Since<=Minutes && l.Last.Since==p.Since;
    public int? RedemptionPrice(long id)=>!Raid.Active && Pending==null && KnowsSale(id)?10+Grams(id)/100:null;

    static int NextTen(int minutes)=>minutes%10==0?minutes:minutes+(10-minutes%10);

    Dictionary<long,(long Site,int Since)> ParseDrops()
    {
        var drops=new Dictionary<long,(long Site,int Since,int Index)>();
        var recovered=new Dictionary<long,(int When,int Index)>();
        bool ParseTime(Match m,out int when)
        {
            when=0;
            if(!long.TryParse(m.Groups[1].Value,out long day) || day<1 ||
               !int.TryParse(m.Groups[2].Value,out int hour) || hour is <0 or >=24 ||
               !int.TryParse(m.Groups[3].Value,out int min) || min is <0 or >=60)return false;
            if(day>(Minutes/1440L)+2)return false;
            long total=(day-1L)*1440L+hour*60L+min;
            if(total<Start || total>Minutes)return false;
            when=(int)total;
            return true;
        }
        for(int i=0;i<History.Count;i++)
        {
            string line=History[i];
            var drop=Regex.Match(line,@"^第([0-9]+)天 ([0-9]{2}):([0-9]{2})  放下 .+ #([0-9]+) · (.+)$");
            if(drop.Success && ParseTime(drop,out int dWhen) && long.TryParse(drop.Groups[4].Value,out long dId))
            {
                long site=drop.Groups[5].Value switch {
                    "旧工厂"=>Gear.Factory,"废弃温室"=>Gear.Greenhouse,"避难所"=>Gear.Home,"我的房间"=>Gear.Room,_=>0};
                if(site!=0 && (!drops.TryGetValue(dId,out var prev) || dWhen>prev.Since))
                    drops[dId]=(site,dWhen,i);
                continue;
            }
            var rec=Regex.Match(line,@"^第([0-9]+)天 ([0-9]{2}):([0-9]{2})  取回 .+ #([0-9]+)$");
            if(rec.Success && ParseTime(rec,out int rWhen) && long.TryParse(rec.Groups[4].Value,out long rId))
            {
                if(!recovered.TryGetValue(rId,out var prev) || rWhen>prev.When)
                    recovered[rId]=(rWhen,i);
            }
        }
        var result=new Dictionary<long,(long Site,int Since)>();
        foreach(var (id,info) in drops)
        {
            if(recovered.TryGetValue(id,out var r) && (r.When>info.Since || r.When==info.Since && r.Index<info.Index))
                continue;
            result[id]=(info.Site,info.Since);
        }
        return result;
    }

    // v4 stored prose only. Reconstruct observations conservatively from reliable
    // drop records and already-learned reports without leaking unseen transfers.
    void UpgradeLost()
    {
        foreach(var (id,p) in Places.ToArray())
            if(p.Parent is Gear.Scavenger or Gear.Shop && p.Since==0)
                Places[id]=p with{Since=Start};
        Losses=[];
        var drops=ParseDrops();
        foreach(long id in Places.Keys.OrderBy(id=>id))
        {
            long root=Root(id);
            if(!Gear.OnFloor(root) && root is not (Gear.Shop or Gear.Scavenger))continue;
            Place seen=drops.TryGetValue(id,out var drop)?new(drop.Site,Since:drop.Since):new(0);
            SetLoss(new(id,1,0,seen,0,LostEvent.None,Rough:true));
        }
        (LostEvent Kind,int Round) Decode(long id,int when,string text)
        {
            var p=Places[id];
            if(p.Parent==Gear.Shop && when==p.Since && text==TransferText(id,LostEvent.Sale))
                return (LostEvent.Sale,1);
            if((p.Parent==Gear.Scavenger && when==p.Since || p.Parent==Gear.Shop && NextTen(when+360)==p.Since) &&
                text==TransferText(id,LostEvent.Taken))return (LostEvent.Taken,1);
            return (LostEvent.Legacy,0);
        }
        foreach(var person in People)
        {
            for(int i=0;i<person.Memories.Count;i++)
            {
                var m=person.Memories[i];
                if(m.Topic!=Topic.Lost)continue;
                var (kind,round)=Decode(m.ItemId,m.Happened,m.Text);
                person.Memories[i]=m with{Event=kind,Round=round};
            }
        }
        // Replay before trimming, so a known sale survives even if its note ages out.
        var counts=new int[3];
        var retained=new List<JournalEntry>();
        foreach(var entry in Notes)
        {
            var n=entry;
            if(n.Topic==Topic.Lost)
            {
                var (kind,round)=Decode(n.ItemId,n.Happened,n.Text);
                n=n with{Event=kind,Round=round};
                ApplyReport(n);
            }
            if(counts[(int)n.Topic]++<JournalLimit(n.Topic))retained.Add(n);
        }
        Notes=retained;
        foreach(var (id,p) in Places.OrderBy(pair=>pair.Value.Since))
            if(p.Parent is Gear.Scavenger or Gear.Shop)LostTransfer(id,p.Parent==Gear.Shop);
    }

    void ValidateLosses()
    {
        if(Losses==null || Losses.Count>Places.Count || Losses.Any(l=>l==null || !Places.ContainsKey(l.Id) ||
           l.Last==null || l.Round<1 || l.ClosedThrough!=(l.Event==LostEvent.Recovered?l.Round:l.Round-1)) ||
           Losses.Select(l=>l.Id).Distinct().Count()!=Losses.Count)
            throw new InvalidDataException("Invalid loss records");
        foreach(var l in Losses)
        {
            long parent=l.Last.Parent;
            if(l.Weight<0 || l.Last.Since<0 || l.Last.Since>Minutes ||
               (l.Rough && (l.Event!=LostEvent.None || l.Weight!=0 || parent>0)) ||
               parent>0 && (!Places.ContainsKey(parent) || Describe(parent).Columns==0) ||
               (l.Event switch {
                   LostEvent.None=>parent<0 && !Gear.OnFloor(parent),
                   LostEvent.Taken=>parent!=Gear.Scavenger,
                   LostEvent.Sale=>parent!=Gear.Shop || !KnowsSale(l.Id),
                   LostEvent.Recovered=>parent!=0,
                   _=>true }))
                throw new InvalidDataException("Invalid observation");
            if(l.Open)KnownRoot(l.Id);
        }
        foreach(long id in Places.Keys)
        {
            long root=Root(id);
            if((Gear.OnFloor(root) || root is Gear.Shop or Gear.Scavenger)!=(KnownLoss(id)!=null))
                throw new InvalidDataException("Missing loss or recovery");
        }
    }
}
