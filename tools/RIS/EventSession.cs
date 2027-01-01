using System.Text.RegularExpressions;
using RynthCoordLinks;
namespace RynthIntelligence;
public sealed partial class RisPlugin {
    Observation? observation;
    internal sealed class Observation(string site,Destination center,long now){
        internal readonly string Run=Guid.NewGuid().ToString("N"),Site=site;
        internal readonly Destination Center=center;
        internal readonly Dictionary<uint,Prize> Items=new();
        internal readonly HashSet<uint> Before=new();
        internal readonly HashSet<string> Enemies=new();
        internal long Until=now+25*60000,Scan,Save,At,OpenAt,DoneAt,CrateAt,Xp,Lum;
        internal int Peak,Seq,Base=-1,Gain;
        internal uint Selected,Opened;
        internal bool Dirty=true,Ready,Initialized,Near;
        internal string Stage="",Giver="";
        internal long Payment;
        internal void Choose(uint id,long time){
            if(Giver.Length!=0||!Near||Stage!="Completed"||Gain>0||id==0)return;
            Selected=id;At=time;DoneAt=0;Dirty=true;Scan=0;
        }
    }
    void RecordSignal(Notice n,long now){
        if(n.Channel!="World"||n.Phase==Phase.Review)return;
        if(observation?.Site!=n.Site||observation.Until<now||n.Phase==Phase.Warning&&observation.Stage is ("Completed" or "Failed")){
            if(n.Terminal)return;
            var coords=ChatCoords.Find(n.Coordinates);
            var dest=n.Place=="Patriarch's Valley"?ValleyRoute.Hold:coords.Count==1?new Destination(n.Place,coords[0].Ns,coords[0].Ew):null;
            if(dest==null)return;
            observation=new(n.Site,dest,now);
        }
        var o=observation;
        if(o.Stage is "Completed" or "Failed")return;
        o.Stage=n.Phase.ToString();o.Dirty=true;o.Scan=0;
        if(n.Terminal){o.Until=now+120000;o.Initialized=false;}
    }
    static readonly Regex earned=new(@"^You've earned ([0-9,]+) (experience|Luminance)\.$",RegexOptions.CultureInvariant);
    void Receipt(string text){
        if(observation is not {Near:true} o||text.Length>95||o.Stage=="Failed")return;
        long now=Environment.TickCount64;
        var giver=EventReceipt.Giver(text.Trim());
        if(giver.Length>0&&o.Giver.Length==0){
            o.Stage="Completed";o.Giver=giver;o.Payment=now;o.Until=now+20000;
            o.Scan=0;o.Dirty=true;return;
        }
        if(o.Stage!="Completed"||o.Payment!=0&&now-o.Payment>5000)return;
        var m=earned.Match(text.Trim());
        if(!m.Success||!long.TryParse(m.Groups[1].Value.Replace(",",""),out var amount))return;
        if(m.Groups[2].Value=="experience")o.Xp=o.Xp==0?amount:o.Xp;else if(o.Lum==0)o.Lum=amount;
        o.Dirty=true;
    }
#if REPLAY
    internal static void TestObserver(Action<bool,string> check, Notice start, Notice win){
        var p=new RisPlugin();
        p.RecordSignal(start,1000);
        var o=p.observation!;
        o.Near=true;o.Choose(40,1100);
        check(o.Selected==0,"ignore combat selections");
        var travel=new Travel();travel.Arm(start.At);travel.Finish("cancelled");
        p.RecordSignal(win,2000);
        o.Choose(42,2500);
        check(o==p.observation&&o.Stage=="Completed"&&o.Selected==42&&!travel.Armed,"manual post-cancel observation");
        p.Receipt("Weave Cache gives you Event Crate.");
        p.Receipt("You've earned 10,402,019 Luminance.");
        p.Receipt("You've earned 52,010,094,592 experience.");
        check(o.Giver=="Weave Cache"&&o.Lum==10402019&&o.Xp==52010094592,"real Redspire payout");
        o.Gain=1;o.Choose(50,2900);
        check(o.Selected==42&&o.Until>0,"preserve receipt and expire observation");
        p.RecordSignal(start,o.Until+1);
        check(p.observation!=o&&p.observation!.Selected==0,"fresh event identity");
    }
#endif
}
