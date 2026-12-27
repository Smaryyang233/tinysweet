using System.Text.Json.Serialization;
namespace TinySweet.Sim;

public enum Topic { Lost, Market, Distant }
public enum Evidence { Witnessed, Reported }
public sealed record JournalEntry(Topic Topic,long ItemId,int Happened,int Learned,Evidence Evidence,int SourceId,string Source,string Text,LostEvent Event=LostEvent.None,int Round=0);
internal sealed record Memory(Topic Topic,long ItemId,int Happened,int Learned,int From,string Text,LostEvent Event=LostEvent.None,int Round=0);

public sealed partial class World
{
    [JsonInclude,JsonPropertyName("Journal")] internal List<JournalEntry> Notes {get;set;}=null!;
    [JsonIgnore] public IReadOnlyList<JournalEntry> Journal=>Notes.AsReadOnly();

    // Keep the last report on each object separate from ordinary market and work chatter.
    int Capacity(Resident p,Topic topic)=>topic switch {
        Topic.Lost when p.Id==3 || p==Scavenger=>Places.Count,
        Topic.Lost=>16,Topic.Market=>1,_=>3};
    public static int JournalLimit(Topic topic)=>topic switch {Topic.Lost=>64,Topic.Market=>32,_=>32};
    const int MaxText=256,MaxSource=48;
    void Remember(Resident p,Topic topic,string text)=>Learn(p,new(topic,0,Minutes,Minutes,0,text));

    void Learn(Resident p,Memory news)
    {
        var list=p.Memories;
        int count=0,oldest=-1;
        for(int i=0;i<list.Count;i++)
        {
            var m=list[i];
            if(m.Topic!=news.Topic)continue;
            if(news.Topic==Topic.Distant?m.Text==news.Text:m.ItemId==news.ItemId)
            {
                if(news.Round>m.Round || news.Round==m.Round &&
                    (news.Happened>m.Happened || news.Happened==m.Happened && news.From==0))list[i]=news;
                return;
            }
            count++;
            if(oldest<0 || m.Happened<list[oldest].Happened)oldest=i;
        }
        if(count>=Capacity(p,news.Topic))
        {
            if(list[oldest].Happened>news.Happened || list[oldest].Happened==news.Happened && news.From!=0)return;
            list.RemoveAt(oldest);
        }
        list.Add(news);
    }

    void Exchange(Resident a,Resident b)
    {
        // A new report cannot travel another hop in the same tick.
        void Tell(Resident from,Resident to)
        {
            foreach(var m in from.Memories)
                if(m.Learned<Minutes && m.From!=to.Id)
                    Learn(to,m with{Learned=Minutes,From=from.Id});
        }
        Tell(a,b);
        Tell(b,a);
    }

    void PostMarket()
    {
        for(int id=1;id<=Neighbors.Length;id++)Remember(Person(id),Topic.Market,Bulletin);
    }

    // Gear.Owner(Scavenger) is a legacy custody code, not the witness's resident ID.
    Resident Scavenger=>People.FirstOrDefault(p=>p.Id>Neighbors.Length && p.Job==3)??Person(7);

    void SpreadNews()
    {
        if(Time is <360 or >=1320)return;
        if(Working(5))Exchange(Scavenger,Person(6));
        int count=Time%180==0?Population:Neighbors.Length;
        for(int i=0;i<count;i++)
        {
            var p=People[i];
            bool local=p.Id<=Neighbors.Length;
            var b=p.Links[(Minutes/(local?60:180)+p.Id)%p.Links.Count];
            var q=Person(b.Id);
            if(local || q.Id>Neighbors.Length && q.Home==p.Home)Exchange(p,q);
        }
    }

    void LostTransfer(long id,bool sale,bool witnessed=false)
    {
        var kind=sale?LostEvent.Sale:LostEvent.Taken;
        int when=Places[id].Since;
        int round=KnownLoss(id)!.Round;
        var fact=new Memory(Topic.Lost,id,when,when,0,TransferText(id,kind),kind,round);
        Learn(Scavenger,fact);
        if(sale)Learn(Person(3),fact);
        if(witnessed)Witness(Topic.Lost,fact.Text,id,kind,round);
    }

    string TransferText(long id,LostEvent kind)=>
        (kind==LostEvent.Sale?"旧货商收购 ":"拾荒者带走 ")+$"{Label(id)} #{id}";

    static (Topic,long,int,int,LostEvent,int,string) NoteKey(JournalEntry n)=>
        (n.Topic,n.ItemId,n.Happened,n.SourceId,n.Event,n.Round,n.Topic==Topic.Lost && n.Round!=0?"":n.Text);

    JournalEntry WriteNote(JournalEntry entry,out bool added)
    {
        ValidateNote(entry);
        var known=Notes.FirstOrDefault(n=>NoteKey(n)==NoteKey(entry));
        added=known==null;
        if(known!=null)return known;
        ApplyReport(entry);
        if(Notes.Count(n=>n.Topic==entry.Topic)>=JournalLimit(entry.Topic))
            Notes.RemoveAt(Notes.FindLastIndex(n=>n.Topic==entry.Topic));
        Notes.Insert(0,entry);
        return entry;
    }

    void Witness(Topic topic,string text,long item=0,LostEvent kind=LostEvent.None,int round=0)=>
        WriteNote(new(topic,item,Minutes,Minutes,Evidence.Witnessed,0,"亲眼目击",text,kind,round),out _);

    public JournalEntry? Ask(int id,Topic topic,long itemId=0)=>Ask(id,topic,itemId,out _);

    public JournalEntry? Ask(int id,Topic topic,long itemId,out bool added)
    {
        added=false;
        var p=Person(id);
        if(topic==Topic.Lost?!CanInquire(itemId):itemId!=0)return null;
        return AskCore(p,topic,itemId,out added);
    }

    internal JournalEntry? HearLostReport(int id,long itemId)=>HearLostReport(id,itemId,out _);

    internal JournalEntry? HearLostReport(int id,long itemId,out bool added)
    {
        added=false;
        var p=Person(id);
        if(itemId<=0)return null;
        return AskCore(p,Topic.Lost,itemId,out added);
    }

    JournalEntry? AskCore(Resident p,Topic topic,long itemId,out bool added)
    {
        added=false;
        var m=p.Memories.Where(m=>m.Topic==topic && (topic!=Topic.Lost || m.ItemId==itemId))
            .OrderByDescending(m=>m.Happened).ThenBy(m=>m.From!=0).ThenByDescending(m=>m.Learned).FirstOrDefault();
        if(m==null)return null;
        return WriteNote(new(topic,m.ItemId,m.Happened,Minutes,Evidence.Reported,p.Id,p.Name,m.Text,m.Event,m.Round),out added);
    }

    public JournalEntry SyncBulletin()=>SyncBulletin(out _);
    public JournalEntry SyncBulletin(out bool added)
    {
        var m=Person(1).Memories.First(m=>m.Topic==Topic.Market);
        return WriteNote(new(Topic.Market,0,m.Happened,Minutes,Evidence.Reported,0,"市集公告",m.Text),out added);
    }

    bool ValidNews(Topic t,long item,int happened,int learned,string text,LostEvent kind,int round)
    {
        if(!Enum.IsDefined(typeof(Topic),t) || happened<Start || happened>learned || learned>Minutes ||
           string.IsNullOrWhiteSpace(text) || text.Length>MaxText)return false;
        if(t!=Topic.Lost)return item==0 && kind==LostEvent.None && round==0;
        if(!Places.ContainsKey(item))return false;
        if(Version==4)return kind==LostEvent.None && round==0;
        if(kind==LostEvent.Legacy)return round==0;
        if(round<=0 || Trace(item) is not Loss l || round>l.Round)return false;
        if(round<=l.ClosedThrough)return kind is LostEvent.Sale or LostEvent.Taken or LostEvent.Recovered;
        var place=Places[item];
        return kind switch {
            LostEvent.Sale=>place.Parent==Gear.Shop && place.Since>=Start && place.Since<=Minutes && happened==place.Since,
            LostEvent.Taken=>place.Parent is Gear.Scavenger or Gear.Shop && place.Since>=Start && place.Since<=Minutes && happened<=place.Since,
            _=>false};
    }

    void ValidateNote(JournalEntry n)
    {
        if(n==null || !ValidNews(n.Topic,n.ItemId,n.Happened,n.Learned,n.Text,n.Event,n.Round) ||
            !Enum.IsDefined(typeof(Evidence),n.Evidence) || n.SourceId is <0 or >Population ||
            string.IsNullOrWhiteSpace(n.Source) || n.Source.Length>MaxSource ||
            n.Evidence==Evidence.Witnessed && (n.SourceId!=0 || n.Happened!=n.Learned || n.Event==LostEvent.Sale) ||
            n.Evidence==Evidence.Reported && (n.Event==LostEvent.Recovered ||
                (n.SourceId==0?n.Topic!=Topic.Market || n.Source!="市集公告":
                    n.Source!=Person(n.SourceId).Name && n.Source!=Person(n.SourceId).FormerName)))
            throw new InvalidDataException("Invalid journal");
    }

    void ValidateNews()
    {
        if(Version>=5)ValidateLosses();
        foreach(var p in People)
            if(p.Memories==null || p.Memories.Any(m=>m==null || m.From is <0 or >Population || m.From==p.Id ||
                m.Event==LostEvent.Recovered || !ValidNews(m.Topic,m.ItemId,m.Happened,m.Learned,m.Text,m.Event,m.Round)) ||
                p.Memories.GroupBy(m=>m.Topic).Any(g=>g.Count()>Capacity(p,g.Key)) ||
                p.Memories.GroupBy(m=>(m.Topic,m.ItemId,m.Topic==Topic.Distant?m.Text:"")).Any(g=>g.Count()>1) ||
                p.Id<=Neighbors.Length && !p.Memories.Any(m=>m.Topic==Topic.Market))
                throw new InvalidDataException("Invalid memory");
        if(Notes==null || Version>=5 && Notes.Count>JournalLimit(Topic.Lost)+JournalLimit(Topic.Market)+JournalLimit(Topic.Distant))throw new InvalidDataException("Invalid journal size");
        foreach(var n in Notes)
        {
            ValidateNote(n);
            if(Version>=5 && n.Topic==Topic.Lost && n.Round>0 &&
               n.Event is LostEvent.Taken or LostEvent.Sale &&
               KnownLoss(n.ItemId) is Loss l && l.Round==n.Round && l.Event<n.Event)
                throw new InvalidDataException("Inconsistent loss knowledge");
        }
        if(Notes.GroupBy(NoteKey).Any(g=>g.Count()>1) ||
           Version>=5 && Notes.GroupBy(n=>n.Topic).Any(g=>g.Count()>JournalLimit(g.Key)))
            throw new InvalidDataException("Duplicate or excess journal entries");
    }
}
