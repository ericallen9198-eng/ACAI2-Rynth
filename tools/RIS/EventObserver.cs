using System.Text.Json;
using System.Text.RegularExpressions;
using RynthCoordLinks;
namespace RynthIntelligence;
public sealed partial class RisPlugin {
    long nextSurvey;
    Task? saving;
    public override void OnSelectedTargetChange(uint currentTargetId,uint previousTargetId){
        observation?.Choose(currentTargetId,Environment.TickCount64);
    }
    public override void OnViewObjectContents(uint objectId){
        if(observation is {Near:true,Stage:"Completed",Gain:0} o&&objectId!=0){
            o.Opened=objectId;o.OpenAt=Environment.TickCount64;o.Dirty=true;o.Scan=0;
        }
    }
    void ObserveField(Session who,long now){
        var o=observation;
        if(o==null)return;
        if(now>=o.Until){observation=null;return;}
        if(!ReferenceEquals(owner,who)||Host.GetPlayerId()!=who.Id)return;
        bool done=o.Stage=="Completed";
        if(now>=o.Scan&&now>=nextSurvey){
            nextSurvey=now+500;
            o.Scan=now+(done?1000:4000);
            o.Near=Host.TryGetPlayerPose(out var cell,out var x,out var y,out _,out _,out _,out _,out _)&&o.Center.Distance(new(cell,x,y))<=65;
            if(o.Near){
                EventHost api=new(Host);
                if(!done&&o.Stage!="Failed"){
                    var enemies=api.Enemies(o.Center,new(cell,x,y));
                    if(enemies.Count>o.Peak){o.Peak=enemies.Count;o.Dirty=true;}
                    foreach(var e in enemies)if(o.Enemies.Count<8&&e.Name.Length<=64&&o.Enemies.Add(e.Name))o.Dirty=true;
                }
                if(o.Stage!="Failed"){
                    api.Survey(o);
                    int count=api.Crates();
                    if(count>=0){
                        if(done&&o.Base>=0&&count>o.Base&&o.Gain==0){o.Gain=count-o.Base;o.CrateAt=now;o.Dirty=true;}
                        if(!done||o.Base<0||count<o.Base)o.Base=count;
                    }
                }
            }
        }
        if(done&&o.Near&&(o.Gain==0||now-o.CrateAt<=500)&&Host.HasGetLastUseDone&&Host.TryGetLastUseDone(out int seq,out uint error)){
            if(o.Initialized&&seq!=o.Seq&&o.Selected!=0&&now-o.At<=8000){
                o.DoneAt=error==0?now:0;o.Dirty=true;
            }
            o.Seq=seq;o.Initialized=true;
        }
        if(!o.Dirty||now<o.Save||saving is {IsCompleted:false})return;
        var row=new EventEvidence(who.Name,o.Run,o.Site,o.Stage,DateTimeOffset.UtcNow.ToUnixTimeSeconds(),o.Peak,o.Enemies.ToArray(),
            o.Items.Values.ToArray(),o.Selected,o.At,o.Opened,o.OpenAt,o.DoneAt,o.Gain,o.CrateAt,o.Xp,o.Lum,o.Giver);
        o.Dirty=false;o.Save=now+1000;
        saving=Task.Run(()=>{try{Orders.Put(Orders.FileFor(row.Character,"observation"),JsonSerializer.Serialize(row));}catch(IOException){}catch(UnauthorizedAccessException){}});
    }
}


