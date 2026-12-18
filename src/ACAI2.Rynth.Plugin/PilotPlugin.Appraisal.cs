using ACAI2.Rynth.Core.Keyfer;
using System.Globalization;
namespace ACAI2.Rynth.Plugin;

public sealed partial class PilotPlugin
{
    private DateTime nextAppraisal;
    private void TickAppraisal(KeyferSession session,uint player,DateTime now)
    {
        if(now<nextAppraisal)return;
        nextAppraisal=now.AddMilliseconds(500);
        bool idle=handoff?.Active!=true&&Host.HasRequestId&&Host.HasHasAppraisalData&&Host.HasGetBusyState&&Host.GetBusyState()==0&&
            Host.HasIsPortaling&&!Host.IsPortaling()&&Host.HasGetCurrentCombatMode&&Host.GetCurrentCombatMode()==1&&
            Host.HasGetPlayerVitals&&Host.TryGetPlayerVitals(out uint health,out _,out _,out _,out _,out _)&&health>0;
        session.Appraise(now,idle,item=>{
            if(!AcceptCallbacks||observations?.Current is not {} current||current.Token.IsCancellationRequested||
                current.Identity.PlayerId!=player||Host.GetPlayerId()!=player||!ObjectBelongsToPlayer(item.Id,player)||
                Host.HasAppraisalData(item.Id))return false;
            var live=ReadCarriedItem(item.Id,out _,out _,out _);
            return live.Template==item.Template&&live.Created==item.Created&&live.Name==item.Name&&Host.RequestId(item.Id);
        });
    }

    // Raw AC property numbers verified against RynthSuite MagItemDescriber and MagItemInfoSettings.
    private void ExtraStats(uint id,List<string> fields)
    {
        int I(uint p)=>Host.TryGetObjectIntProperty(id,p,out int v)?v:0;
        double D(uint p)=>Host.TryGetObjectDoubleProperty(id,p,out double v)&&double.IsFinite(v)?v:0;
        string Skill(int n)=>n switch{6=>"Melee Defense",7=>"Missile Defense",15=>"Magic Defense",34=>"War Magic",
            41=>"Two Handed Combat",43=>"Void Magic",44=>"Heavy Weapons",45=>"Light Weapons",46=>"Finesse Weapons",
            47=>"Missile Weapons",48=>"Shield",_=>"Skill #"+n};
        void Add(string s){if(fields.Sum(f=>f.Length+2)+s.Length<=310)fields.Add(s);}
        foreach(uint p in new uint[]{158,270})
        {
            int req=I(p),v=I(p+2);
            if(v>0&&req>0&&req!=13)Add("Wield "+(req==7?"Lvl":Skill(I(p+1)))+" "+v);
        }
        if(I(115)>0)Add("Activate "+Skill(I(176))+" "+I(115));
        if(I(109)>0)Add("Diff "+I(109));
        int type=I(47),mastery=I(353);
        if((type==4&&mastery==11)||(type==1&&mastery!=11&&mastery!=0))Add("Cleaving");
        if(type is 160 or 166)Add("Multi-Strike");
        double variance=D(22);
        if(I(44)>0&&variance is >0 and <=1)Add("Range "+Math.Round(I(44)*(1-variance),MidpointRounding.AwayFromZero)+"-"+I(44));
        foreach(var (p,label) in new (uint,string)[]{(62,"attack"),(29,"melee def"),(63,"damage")})
            if(D(p)>0&&D(p)!=1)Add(label+" "+((D(p)-1)*100).ToString("+0.#;-0.#;0",CultureInfo.InvariantCulture)+"%");
        foreach(var (p,label) in new (uint,string)[]{(370,"D"),(371,"DR"),(372,"C"),(374,"CD"),(373,"CR"),(375,"CDR")})
            if(I(p) is >0 and <=200)Add(label+" "+I(p));
        if(I(28)>0&&Enumerable.Range(13,7).All(p=>D((uint)p)>0))
            Add("["+string.Join("/",Enumerable.Range(13,7).Select(p=>D((uint)p).ToString("0.0",CultureInfo.InvariantCulture)))+"]");
    }
}
