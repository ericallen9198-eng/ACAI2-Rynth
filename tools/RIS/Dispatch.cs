namespace RynthIntelligence;

public sealed partial class RisPlugin {
    Travel travel=new();
    sealed record Intent(Session Owner,string Op,DateTime When);
    Intent? pending;
    bool dispatching;
    volatile string message="";
    volatile bool engaged;
    void Request(Session who,string op){
        Interlocked.Exchange(ref pending,new(who,op,DateTime.UtcNow));
    }
    void Report(){
        engaged=travel.Live||travel.Armed||trial!=null;
        var display=trial!=null&&!travel.Live?(trialHud.Length>0?trialHud:"Setting up local defense"):defend&&travel.Armed?"Armed | travel + defense":travel.Status;
        if(message==display)return;
        message=display;
        if(trial!=null&&!travel.Live)return;
        Host.Log("[RIS] "+message);
    }
    bool? Walking(){
        if(!Host.HasGetPluginExportJson)return null;
        var json=Host.GetPluginExportJson("RynthNav","RynthPluginGetWalkJson");
        return json?.Contains("\"walking\":true",StringComparison.Ordinal)==true?true:
               json?.Contains("\"walking\":false",StringComparison.Ordinal)==true?false:null;
    }
    void Dispatch(Session who,Move move){
        if(move==Move.None||!ReferenceEquals(owner,who)||Host.GetPlayerId()!=who.Id)return;
        string command=move switch{
            Move.Recall=>"/tn",
            Move.Portals=>"/rnav portals on",
            Move.Go when travel.Target!=null=>"/rnav go "+travel.Target.Coords,
            Move.Stop=>"/rnav stop",
            _=>""
        };
        dispatching=true;
        try{
            bool ok=move==Move.Pause?ActivityReader.Pause(Host):command.Length!=0&&Host.InvokeChatParser(command);
            Host.Log($"[RIS] {who.Name} | {move} | {command} | accepted={ok}");
            if(!ok)travel.Finish(move+" rejected | take control");
        }finally{dispatching=false;}
    }
    void Control(Session who,long now){
        var request=Interlocked.Exchange(ref pending,null);
        if(request==null||!ReferenceEquals(who,request.Owner))return;
        show=true;
        if(watch!=null){
            if(request.Op=="cancel")EndWatch(who,"Cancelled");
            else Host.Log("[RIS] Avatar observation active | /ris avatar off before world travel");
            return;
        }
        if(request.Op=="cancel"||request.Op=="override"){
            EndTrial(who,"Cancelled | manual control",request.Op=="override");
        }else if(!travel.Live&&trial==null){
            if(request.Op=="dismiss")travel.Finish("");
            if(request.Op is "arm" or "defend"){defend=request.Op=="defend";travel.Arm(request.When);}
            if(request.Op is "go" or "join"){
                defend=request.Op=="join";
                var utc=DateTime.UtcNow;
                var n=director.Current(utc);
                if(n!=null)Observe(n,"",utc,now,true);
                if(!travel.Live)travel.Finish("No recent supported event");
            }
        }
        Report();
    }
    void Drive(Session who,long now,bool haveVitals){
        if(travel.Live){
            Pose pose=default;float elevation=0;
            bool portal=!haveVitals||!Host.HasIsPortaling||Host.IsPortaling();
            if(!portal&&Host.TryGetPlayerPose(out uint cell,out float x,out float y,out elevation,out _,out _,out _,out _))
                pose=new(cell,x,y);
            if(!portal&&!dead&&pose.Outdoor&&travel.Target is {Valley:true,Name:"Patriarch's Valley"}&&
               !travel.OwnsWalk&&trial?.Returning!=true&&trial?.Trips is null or 0){
                bool beside=false;
                if(pose.Cell>>16 is 0x72C8 or 0x72C9){
                    var api=new EventHost(Host);
                    var local=new Destination("Captain Tulmada",pose.North,pose.East,true);
                    foreach(var id in api.Objects("wobjectfindallbynamerx[`^Captain Tulmada$`]").Take(4)){
                        if(Host.TryGetObjectWcid(id,out var kind)&&kind is 39387 or 1008758&&
                           Host.TryGetObjectPosition(id,out var block,out var cx,out var cy,out var cz)&&
                           Math.Abs(cz-elevation)<=6&&local.Distance(new(block,cx,cy))<=20){beside=true;break;}
                    }
                }
                if(travel.StayAtCaptain(pose,elevation,beside)){
                    if(trial is {} t){
                        t.Stationary=true;t.WasRunning=false;t.Origin=null;t.Hunt=false;
                        t.Center=new Destination("Captain Tulmada",pose.North,pose.East,true);t.Field.GuardCaptain();
                    }
                    Host.Log("[RIS] Tulmada on site | no travel or return");Report();return;
                }
            }
            var move=travel.Tick(now,pose,portal,dead,portal?null:ActivityReader.Running(Host),portal?null:Walking());
            Dispatch(who,move);
        }
        Report();
    }
}
