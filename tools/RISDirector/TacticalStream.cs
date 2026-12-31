using RynthIntelligence;
using System.Diagnostics;

sealed partial class StreamState {
    readonly Queue<(long At,int Hp,int Close)> samples=new();
    long epoch,answered;
    Reading? adviceFor;
    string note="";
    void ResetTactics(){
        samples.Clear();epoch++;adviceFor=null;note="";
    }
    void Sample(Frame frame,World snapshot){
        if((frame.Flags&11)!=0||frame.Hp<=0||frame.Cell==0){ResetTactics();return;}
        while(samples.Count>0&&(samples.Count>=16||Stopwatch.GetElapsedTime(samples.Peek().At,frame.At).TotalSeconds>30))
            samples.Dequeue();
        samples.Enqueue((frame.At,Tactics.Pct(frame.Hp,frame.MaxHp),snapshot.Items.Count(o=>o.Type==Kind.Mob&&o.Template is not (39387 or 1008758)&&o.Range<=5)));
    }
    public Reading? ReadTactics(){
        lock(times){
            if(!online||samples.Count<2||world==null||last.Hp<=0||last.Cell==0||(last.Flags&11)!=0||
               Stopwatch.GetElapsedTime(last.At).TotalSeconds>=2||Stopwatch.GetElapsedTime(observed).TotalSeconds>=5)return null;
            var first=samples.Peek();
            return new(last.Login,epoch,Tactics.From(last,world,first.Hp,samples.Max(s=>s.Close),
                (int)Stopwatch.GetElapsedTime(first.At,last.At).TotalSeconds));
        }
    }
    static bool Related(Reading a,Reading? b)=>b!=null&&a.Login==b.Login&&a.Epoch==b.Epoch&&
        a.Data.Signal==b.Data.Signal&&a.Data.AvatarWatch==b.Data.AvatarWatch&&a.Data.WorldTrial==b.Data.WorldTrial&&
        (a.Data.Style!="archer"||(a.Data.BowPlan==b.Data.BowPlan&&a.Data.FrequentEvades==b.Data.FrequentEvades&&
            (a.Data.RearDistant>0)==(b.Data.RearDistant>0)&&(a.Data.RearClose>0)==(b.Data.RearClose>0)))&&
        (a.Data.Style!="caster"||((a.Data.HpPct<90)==(b.Data.HpPct<90)&&(a.Data.InRing>=2)==(b.Data.InRing>=2)&&(a.Data.HpPct>=92)==(b.Data.HpPct>=92)))&&
        Math.Abs(a.Data.HpPct-b.Data.HpPct)<=15;
    public bool Accept(Reading r,string text){
        lock(times){
            if(!Related(r,ReadTactics()))return false;
            adviceFor=r;answered=Stopwatch.GetTimestamp();note=text;return true;
        }
    }
    string IncomingStatus=>(last.Flags&IncomingFire.Enabled)==0?"stream unavailable":
        (last.Flags&IncomingFire.Rear)!=0?"physical hit | likely ranged from rear":
        (last.Flags&IncomingFire.Physical)!=0?"physical hit | rear fire unverified":"listening";
    public string Advice(){
        lock(times){
            if(!online)return Frame.Name(id)+" | offline";
            string bow=id==Frame.Toe&&ReadTactics() is {} current&&current.Data.FacingKnown?
                $"\n  Bow | rear candidates {current.Data.RearClose} close, {current.Data.RearDistant} farther | evades {current.Data.Evades}/{current.Data.Outcomes} | "+Knowledge.BowTip(current.Data):"";
            if(id==Frame.Toe)bow+="\n  Incoming | "+IncomingStatus;
            if(adviceFor==null)return Frame.Name(id)+" | no current advice"+bow;
            var seconds=(int)Stopwatch.GetElapsedTime(answered).TotalSeconds;
            var label=seconds<=30&&Related(adviceFor,ReadTactics())?"snapshot":"past snapshot";
            return $"{Frame.Name(id)} | {label} | {adviceFor.Data.Signal} | {seconds}s since reply\n{note}"+bow;
        }
    }
}
