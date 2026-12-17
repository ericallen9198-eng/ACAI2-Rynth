using ACAI2.Protocol;
using System.Text.RegularExpressions;

namespace ACAI2.Rynth.Core.Keyfer;

// Pump-owned. Direct questions and service messages never compete for the ambient floor.
public sealed class ConversationFloor
{
    private sealed record Turn(string Speaker,string Text,DateTime At,int Revision);
    private readonly Dictionary<string,Turn> last = [];
    private readonly Dictionary<string,Turn> ours = [];
    private readonly Dictionary<string,double> pressure = [];

    public string Decision {get;private set;}="listening";
    public int Hear(ChatObservation chat, DateTime now)
    {
        if(chat.Channel=="Tell")return 0;
        var prior=last.GetValueOrDefault(chat.Channel);
        double decay=prior==null?0:Math.Exp(-Math.Max(0,(now-prior.At).TotalSeconds)/10);
        pressure[chat.Channel]=pressure.GetValueOrDefault(chat.Channel)*decay+1;
        int revision=(prior?.Revision??0)+1;
        last[chat.Channel]=new(chat.Speaker,chat.Message,now,revision);
        return revision;
    }
    public void Spoke(string channel,string speaker,string text,DateTime now)
    {
        if(channel!="Tell")ours[channel]=new(speaker,text,now,last.GetValueOrDefault(channel)?.Revision??0);
    }
    public bool Current(string channel,int id)=>id==0||last.GetValueOrDefault(channel)?.Revision==id;
    public bool MentionOnly(ChatObservation c)
    {
        bool mention=Regex.IsMatch(c.Message,@"^(?:keyfer(?: sutherland)? (?:said|says|told|has been|was|pulled|keeps|gave|found|thinks|is (?:a|the|so|really))\b|(?:ask|tell|thanks to|i (?:saw|asked|told)|go see|who is|where is)\b.+?\bkeyfer[.!? ]*$)",RegexOptions.IgnoreCase);
        if(mention)Decision="mentioned in passing";
        return mention;
    }
    public bool Join(ChatObservation c,DateTime now,bool ambient)
    {
        bool Has(string p)=>Regex.IsMatch(c.Message,p,RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
        bool Decide(bool yes,string why){Decision=why;return yes;}
        if(c.Message.Length>350||Has(@"^(?:hey\s+)?[\w'-]+,\s|\b(?:anyone|anybody|guys|yall|everyone)\b|^@|https?://|/|"""))
            return Decide(false,"other audience");
        double noise=pressure.GetValueOrDefault(c.Channel);
        var prev=ours.GetValueOrDefault(c.Channel);
        double age=prev==null?9999:(now-prev.At).TotalSeconds;
        if(ambient)
        {
            double interest=Has(@"^(?:i |just )?(?:ding\b|(?:finally |just )?(?:leveled up|levelled up|got my first|beat ))")?4:
                Has(@"^(?:i just died|i died|another bad gem|terrible roll)\b")?2.6:0;
            double score=interest-noise*.65-3*Math.Exp(-Math.Max(0,age)/45);
            return Decide(score>1.5,score>1.5?"shared moment":"leaving space");
        }
        if(prev==null||prev.Speaker!=c.Speaker||age<0||age>45)return Decide(false,"thread ended");
        bool explicitMore=Has(@"^(?:please )?(?:continue|go on|tell me more|more details)\b");
        bool pointer=Has(@"\b(?:it|its|that|those|this|them|one|you|your|yours)\b");
        bool answer=prev.Text.Contains('?')&&Has(@"^(?:yes|yeah|yep|no|nah|go ahead|please)\b");
        bool overlap=Regex.Matches(c.Message,@"[\p{L}]{4,}").Any(m=>
            !Regex.IsMatch(m.Value,@"^(?:what|when|where|which|does|have|with|from|there|that|this|your|they|about|would|could|will|some|more|just|like)$",RegexOptions.IgnoreCase)
            &&Regex.IsMatch(prev.Text,@"\b"+Regex.Escape(m.Value)+@"\b",RegexOptions.IgnoreCase));
        bool adjacent=last[c.Channel].Revision==prev.Revision+1;
        double relevance=(explicitMore?6:0)+(overlap?4:0)+(pointer?2:0)+(answer?3:0)+(adjacent?1:-1)-age/25-Math.Max(0,noise-2)*.5;
        bool join=relevance>=2;
        return Decide(join,join?"related follow-up":"topic moved on");
    }
}
