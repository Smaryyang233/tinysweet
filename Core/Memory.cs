using System.Text.Json.Serialization;
namespace TinySweet.Sim;

public enum Topic { Lost, Market, Distant }
public enum Evidence { Witnessed, Reported }
public sealed record JournalEntry(Topic Topic,long ItemId,int Happened,int Learned,Evidence Evidence,int SourceId,string Source,string Text);
internal sealed record Memory(Topic Topic,long ItemId,int Happened,int Learned,int From,string Text);

public sealed partial class World
{
    [JsonInclude,JsonPropertyName("Journal")] internal List<JournalEntry> Notes {get;set;}=null!;
    [JsonIgnore] public IReadOnlyList<JournalEntry> Journal=>Notes.AsReadOnly();

    // Keep the last report on each object separate from ordinary market and work chatter.
    static int Capacity(Topic topic)=>topic switch {Topic.Lost=>16,Topic.Market=>1,_=>3};
    void Remember(Resident p,Topic topic,string text)=>Learn(p,new(topic,0,Minutes,Minutes,0,text));

    static void Learn(Resident p,Memory news)
    {
        var list=p.Memories;
        int count=0,oldest=-1;
        for(int i=0;i<list.Count;i++)
        {
            var m=list[i];
            if(m.Topic!=news.Topic)continue;
            if(news.Topic==Topic.Distant?m.Text==news.Text:m.ItemId==news.ItemId)
            {
                if(news.Happened>m.Happened || news.Happened==m.Happened && news.From==0)list[i]=news;
                return;
            }
            count++;
            if(oldest<0 || m.Happened<list[oldest].Happened)oldest=i;
        }
        if(count>=Capacity(news.Topic))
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
        string text=(sale?"旧货商收购 ":"拾荒者带走 ")+$"{Label(id)} #{id}";
        int when=Math.Clamp(Places[id].Since,Start,Minutes);
        var fact=new Memory(Topic.Lost,id,when,when,0,text);
        Learn(Scavenger,fact);
        if(sale)Learn(Person(3),fact);
        if(witnessed)Witness(Topic.Lost,text,id);
    }

    JournalEntry WriteNote(JournalEntry entry)
    {
        var known=Notes.FirstOrDefault(n=>n.Topic==entry.Topic && n.ItemId==entry.ItemId &&
            n.Happened==entry.Happened && n.SourceId==entry.SourceId && n.Text==entry.Text);
        if(known!=null)return known;
        Notes.Insert(0,entry);
        return entry;
    }

    void Witness(Topic topic,string text,long item=0)=>
        WriteNote(new(topic,item,Minutes,Minutes,Evidence.Witnessed,0,"亲眼目击",text));

    // A conversation reads the speaker's memory only. Never resolve old reports through Places.
    public JournalEntry? Ask(int id,Topic topic,long itemId=0)
    {
        var p=Person(id);
        var m=p.Memories.Where(m=>m.Topic==topic && (itemId==0 || m.ItemId==itemId))
            .OrderByDescending(m=>m.Happened).ThenBy(m=>m.From!=0).ThenByDescending(m=>m.Learned).FirstOrDefault();
        if(m==null)return null;
        return WriteNote(new(topic,m.ItemId,m.Happened,Minutes,Evidence.Reported,id,p.Name,m.Text));
    }

    public JournalEntry SyncBulletin()
    {
        var m=Person(1).Memories.First(m=>m.Topic==Topic.Market);
        return WriteNote(new(Topic.Market,0,m.Happened,Minutes,Evidence.Reported,0,"市集公告",m.Text));
    }

    void ValidateNews()
    {
        bool Valid(Topic t,long item,int happened,int learned,string text)=>Enum.IsDefined(t) &&
            (t==Topic.Lost?Places.ContainsKey(item):item==0) && happened>=Start && happened<=learned &&
            learned<=Minutes && !string.IsNullOrWhiteSpace(text);
        foreach(var p in People)
            if(p.Memories==null || p.Memories.Any(m=>m==null || m.From is <0 or >Population || m.From==p.Id ||
                !Valid(m.Topic,m.ItemId,m.Happened,m.Learned,m.Text)) ||
                p.Memories.GroupBy(m=>m.Topic).Any(g=>g.Count()>Capacity(g.Key)) ||
                p.Id<=Neighbors.Length && !p.Memories.Any(m=>m.Topic==Topic.Market))
                throw new InvalidDataException("Invalid memory");
        if(Notes==null || Notes.Any(n=>n==null || !Valid(n.Topic,n.ItemId,n.Happened,n.Learned,n.Text) ||
            !Enum.IsDefined(n.Evidence) || n.SourceId is <0 or >Population || string.IsNullOrWhiteSpace(n.Source) ||
            n.Evidence==Evidence.Witnessed && (n.SourceId!=0 || n.Happened!=n.Learned) ||
            n.Evidence==Evidence.Reported && (n.SourceId==0?n.Topic!=Topic.Market:n.Source!=Person(n.SourceId).Name)))
            throw new InvalidDataException("Invalid journal");
    }
}
