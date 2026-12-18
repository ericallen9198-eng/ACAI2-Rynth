using ACAI2.Protocol;
using System.Text.Json;
using System.Text.RegularExpressions;
namespace ACAI2.Rynth.Core.Keyfer;

public sealed partial class ItemHandoff
{
    // Only local, pump-verified inputs reach this catalog. Model text is never parsed here.
    private sealed record Job(string Owner,string To,uint Id,uint Template,long Created,string Session,string Name,string State,DateTime At)
    {
        public bool Same(CarriedItem x,string current)=>x.Id==Id&&x.Template==Template&&x.Name==Name&&x.Created==Created&&(Created>0||current==Session);
        public bool Reserved=>State is "waiting" or "offered" or "held" or "review" or "sending";
    }
    private readonly List<Job> jobs=[];
    private readonly Dictionary<string,Job> proposed=new(StringComparer.OrdinalIgnoreCase);
    private string JobFile=>Path.Combine(Path.GetDirectoryName(path)!,"deliveries.json");
    private Job? sending;
    private DateTime nextOffer;
    private static bool SafeItem(string name)=>CarriedInventoryLedger.Text(name,120)&&name.IndexOfAny([';','/','\\','"'])<0;
    public string ReceiptFor(ChatObservation c, DateTime now)
    {
        if(unavailable||c.Channel!="Tell"||!Owner(c.Speaker))return "";
        var recent=jobs.Where(j=>j.Owner.Equals(c.Speaker,StringComparison.OrdinalIgnoreCase)&&j.At<=now&&now-j.At<TimeSpan.FromDays(14))
            .Where(j=>j.State=="delivered"||c.Message.Contains(j.To,StringComparison.OrdinalIgnoreCase))
            .TakeLast(4).Select(j=>$"{j.At:u} {j.Name} for {j.To}: {j.State}");
        return string.Join(" | ",recent);
    }
    private (Job Job,uint Player)? offer;
    private DateTime poll;
    private bool unavailable;
    public string DeliveryStatus=>unavailable?"delivery file needs review":$"{jobs.Count(j=>j.Reserved)} reserved, {jobs.Count(j=>j.State=="review")} for review";
    private void LoadJobs()
    {
        try
        {
            if(!File.Exists(JobFile))return;
            if(new FileInfo(JobFile).Length>262144)throw new InvalidDataException();
            foreach(var job in JsonSerializer.Deserialize<Job[]>(File.ReadAllText(JobFile))!)
            {
                if(job.Id==0||!SafeName(job.To)||!Owner(job.Owner)||!CarriedInventoryLedger.Text(job.Name,160))throw new InvalidDataException();
                // No automatic retry after a restart. A weak ID cannot be rebound across sessions.
                jobs.Add(job.State=="sending"||job.Reserved&&job.Created==0&&job.Session!=instance
                    ? job with{State="review"}:job.State=="offered"?job with{State="held"}:job);
            }
        }
        catch{unavailable=true;}
    }
    private Job Save(Job job,string state,DateTime now)
    {
        if(unavailable)throw new IOException();
        var changed=job with{State=state,At=now};
        var next=jobs.Where(x=>x!=job).Append(changed).Reverse().OrderByDescending(x=>x.Reserved).Take(128).Reverse().ToList();
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            using(var file=new FileStream(JobFile+".tmp",FileMode.Create,FileAccess.Write,FileShare.None))
            {JsonSerializer.Serialize(file,next);file.Flush(true);}
            File.Move(JobFile+".tmp",JobFile,true);
            jobs.Clear();jobs.AddRange(next);
            if(offer?.Job==job)offer=null;
            return changed;
        }
        catch{unavailable=true;throw;}
    }
    private static bool Owner(string who)=>who.Equals("Toe",StringComparison.OrdinalIgnoreCase)||who.Equals("Samm",StringComparison.OrdinalIgnoreCase);
    private static bool SafeName(string name)=>Regex.IsMatch(name,@"^[A-Za-z][A-Za-z '’-]{0,39}$")&&!ConversationSafety.BaitName(name);
    private static bool Eligible(CarriedItem x)=>SafeItem(x.Name)&&CarriedInventoryLedger.Valid(x)&&!x.Equipped&&(x.ItemType&512)==0&&x.Count==1&&x.Stackable!=true&&
        ((x.ItemType&(1u|2u|4u|8u|256u|32768u))!=0||x.QuantityKnown&&x.Stackable==false);
    private static HandoffPlayer? Nearby(HandoffFrame f,Job j,string session)
    {
        if(f.Blocker.Length!=0||!f.Items.Any(x=>j.Same(x,session)&&Eligible(x)))return null;
        var p=f.Players.Where(x=>x.Id!=0&&x.Name.Equals(j.To,StringComparison.OrdinalIgnoreCase)).ToArray();
        return p.Length==1&&HandoffPosition.Distance(f.Position,p[0].Position)<=2.75?p[0]:null;
    }
    public void OfferNearby(DateTime now,Action<string> send)
    {
        if(unavailable||Active||blocked||now<poll||jobs.Count==0)return;
        poll=now.AddSeconds(5);
        if(offer is {} o)
        {
            if(now-o.Job.At<TimeSpan.FromSeconds(60))return;
            Save(o.Job,"held",now);
        }
        if(now<nextOffer||!jobs.Any(j=>j.State=="waiting"&&j.To!=character))return;
        var frame=native.Read();
        foreach(var job in jobs.Where(j=>j.State=="waiting"&&j.To!=character))
        {
            var player=Nearby(frame,job,instance);
            if(player==null)continue;
            var offered=Save(job,"offered",now);
            nextOffer=now.AddSeconds(30);
            string text=$"hey, I've got the {job.Name} for you. ready? tell me 'ready for delivery' or 'pass'.";
            foreach(string cmd in GameChat.ReplyCommands("Tell",player.Name,text))send(cmd);
            offer=(offered,player.Id);
            return;
        }
    }
    public string? DeliveryChat(ChatObservation c,DateTime received,DateTime now,string? topic=null)
    {
        if(c.Channel is not ("Tell" or "Allegiance")||c.Message.Length>400||now<received||now-received>TimeSpan.FromSeconds(5))return null;
        string text=c.Message.Trim().TrimEnd('.','?','!');
        if(text.IndexOfAny([';','/','\\','"','\r','\n'])>=0)return null;
        bool Is(string pattern)=>Regex.IsMatch(text,pattern,RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
        if(c.Channel=="Tell"&&offer is {} o&&o.Job.To.Equals(c.Speaker,StringComparison.OrdinalIgnoreCase)
            &&received>=o.Job.At&&now-o.Job.At<=TimeSpan.FromSeconds(60)&&Is(@"^(?:ready for delivery|yes give it to me|pass|no thanks)$"))
        {
            if(Is("^(pass|no thanks)$")){Save(o.Job,"declined",now);return "ok, I'll let it go.";}
            if(Active||blocked||unavailable||now<nextRequest)return "give me a moment, then tell me ready for delivery again.";
            if(Nearby(native.Read(),o.Job,instance)?.Id!=o.Player)return "I can't verify you and the item here. Come close and ask again.";
            var job=Save(o.Job,"sending",now);
            var reply=BeginCore(new("Tell",c.Speaker,job.Name),now,job,o.Player);
            if(Active)sending=job;else Save(job,"held",now);
            return reply;
        }
        if(!Owner(c.Speaker)||c.Channel=="Allegiance"&&!GameChat.IsAddressed(text))return null;
        text=Regex.Replace(text,@"^(?:(?:hey|yo|hi) )?keyfer[ ,]+","",RegexOptions.IgnoreCase);
        string key=c.Channel+"|"+c.Speaker;
        if(Is(@"^(?:deliveries|delivery status|what are you holding for people)$"))
            return c.Channel!="Tell"?"ask me in a tell for the delivery list.":unavailable?"My delivery book needs review.":jobs.Count==0?"No deliveries.":string.Join(" | ",jobs.TakeLast(8).Select(j=>$"{j.To}: {j.Name} ({j.State})"));
        var lookup=Regex.Match(text,@"^did (.+?) (?:ever )?(?:pick up|get|collect) (?:his|her|their|the|that) .+$",RegexOptions.IgnoreCase);
        if(lookup.Success&&c.Channel=="Tell")
        {
            var entry=jobs.LastOrDefault(j=>j.To.Equals(lookup.Groups[1].Value,StringComparison.OrdinalIgnoreCase));
            return entry==null?"I don't have a delivery recorded for that name.":$"Last record for {entry.To}: {entry.Name}, {entry.State}.";
        }
        var redirect=Regex.Match(text,@"^(?:redirect|change) delivery (?:for |from )?(.+?) to (.+)$",RegexOptions.IgnoreCase);
        if(redirect.Success)
        {
            var old=jobs.SingleOrDefault(j=>j.Reserved&&j.To.Equals(redirect.Groups[1].Value,StringComparison.OrdinalIgnoreCase));
            string recipientName=redirect.Groups[2].Value.Trim();
            if(old==null||old.State is "sending" or "review"||blocked||Active||!SafeName(recipientName)||recipientName.Equals(character,StringComparison.OrdinalIgnoreCase))
                return "Can't redirect that delivery right now.";
            proposed[key]=old with{Owner=c.Speaker,To=recipientName,At=now,State="redirect:"+old.At.Ticks};
            return $"Move {old.Name} from {old.To} to {recipientName}? Say 'Keyfer confirm delivery'.";
        }
        var change=Regex.Match(text,@"^(cancel|reoffer) delivery (?:for |to )?(.+)$",RegexOptions.IgnoreCase);
        if(change.Success)
        {
            var found=jobs.Where(j=>j.Reserved&&j.To.Equals(change.Groups[2].Value,StringComparison.OrdinalIgnoreCase)).ToArray();
            if(found.Length!=1||found[0].State=="sending"||blocked)return "No single changeable reservation for that name.";
            bool cancel=Is("^cancel");
            if(!cancel&&found[0].State!="held")return "Only a held offer can be reopened.";
            Save(found[0],cancel?"cancelled":"waiting",now);
            return cancel?"cancelled.":"ok, I'll offer it when they're close.";
        }
        if(Is(@"^confirm delivery$"))
        {
            if(!proposed.Remove(key,out var j)||received<j.At||now-j.At>TimeSpan.FromMinutes(2))return "Ask me for the delivery again first.";
            var old=jobs.FirstOrDefault(x=>x.Reserved&&x.Id==j.Id);
            if(j.State.StartsWith("redirect:")?(old==null||j.State!="redirect:"+old.At.Ticks||old.State is "sending" or "review"):old!=null)
                return "That reservation changed. Ask again.";
            if(unavailable||blocked||Active||old==null&&jobs.Count(x=>x.Reserved)>=32||jobs.Any(x=>x.Reserved&&x!=old&&x.To.Equals(j.To,StringComparison.OrdinalIgnoreCase)))
                return "Can't reserve that right now. Check deliveries.";
            if(!native.Read().Items.Any(x=>j.Same(x,instance)&&Eligible(x)))return "I can't confirm that same item now.";
            if(old!=null){jobs.Remove(old);if(offer?.Job==old)offer=null;}
            Save(j,"waiting",now);
            return $"holding the {j.Name} for {j.To}.";
        }
        var m=Regex.Match(text,@"\b(?:give|hand|deliver|hold|reserve) (.+?) (?:to|for) (.+?)(?: when (?:he|she|they|you) (?:comes?|stops?|gets?|come|stop|get) (?:by|here|close))?(?: please)?$",RegexOptions.IgnoreCase);
        if(!m.Success)return null;
        proposed.Remove(key);
        if(unavailable||blocked||Active)return "Check my handoff status first.";
        string to=m.Groups[2].Value.Trim();
        if(to.Equals("me",StringComparison.OrdinalIgnoreCase))to=c.Speaker;
        if(Regex.IsMatch(to,@"\b(?:when|if|after|until|before|tomorrow|instead)\b",RegexOptions.IgnoreCase))return "Please use the player name alone.";
        if(!SafeName(to)||to.Equals(character,StringComparison.OrdinalIgnoreCase))return "I need the exact player name.";
        string query=m.Groups[1].Value;
        if(Regex.IsMatch(query,@"^(?:it|that|that one)$",RegexOptions.IgnoreCase))
        {
            var prior=Regex.Match(text[..m.Index],@"(?:that|the|a) (?:nice )?([\w' -]{1,60}\b(?:bow|wand|sword|axe|helm|shirt|pants|tetsubo))\b",RegexOptions.IgnoreCase|RegexOptions.RightToLeft);
            query=prior.Success?prior.Groups[1].Value:topic??"";
        }
        var terms=PackSearch.Terms(query);
        if(terms.Length==0)return "which item do you mean?";
        var frame=native.Read();
        if(frame.Blocker.Length>0)return frame.Blocker;
        var eligible=frame.Items.Where(Eligible).ToArray();
        var matches=eligible.Where(x=>x.Name.Equals(query,StringComparison.OrdinalIgnoreCase)).ToArray();
        if(matches.Length==0)matches=eligible.Where(x=>terms.All(t=>PackSearch.Matches(PackSearch.Index(x),t))).ToArray();
        if(matches.Length!=1)return matches.Length==0?"I couldn't match that to an eligible item. What's its exact name?":"More than one matches. Include the distinguishing spell or item name.";
        var item=matches[0];
        proposed[key]=new(c.Speaker,to,item.Id,item.Template,item.Created,instance,item.Name,"draft",now);
        return $"Reserve {item.Name} for {to}? Say 'Keyfer confirm delivery' within two minutes.";
    }
}
