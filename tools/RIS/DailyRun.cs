namespace RynthIntelligence;
public sealed partial class RisPlugin {
    DailyRun? daily;
    sealed class DailyRun(RisPlugin p,Session actor){
        readonly string token=Guid.NewGuid().ToString("N");
        readonly string id=actor.Id.ToString();
        const string suite=@"C:\Games\RynthSuite";
        long tick,beat,scan,started,changed,baseline;
        string phase="",job="",state="";
        bool society;
        readonly Dictionary<string,long> longest=new();
        volatile string focus="";
        long lastHit;
        int hits,reported;
        internal void Hit(string line){
            var target=focus;
            if(target.Length==0||line.Length>350||!line.Contains(target,StringComparison.OrdinalIgnoreCase))return;
            if(Participation.Damage(line,target)){
                Interlocked.Exchange(ref lastHit,DateTimeOffset.UtcNow.ToUnixTimeSeconds());
                Interlocked.Increment(ref hits);
            }
        }
        void Track(string current){
            focus="";
            hits=reported=0;
            focus=current switch {
                "FightMasterWait"=>"Apostate Nexus Master",
                "FightDriftWait" when job=="Nexus Crawl Solo"=>"Drifted Apostate Nexus Master",
                "FightDriftWait"=>"Drifted Dravann",
                "FightDravannWait"=>"Dravann",
                "FightKeeperWait"=>"Virindi Keeper",
                "FightJailorOneWait" or "FightJailorTwoWait" or "FightJailorThreeWait"=>"Virindi Jailor",
                "Fight" when job=="Lugian Assault Drift"=>"Captain Keeson",
                "DriftFight" when job=="Lugian Assault Drift"=>"Drifted Captain Keeson",
                "DriftFight" when job=="Bloodstone Factory Drift"=>"Drift Master Bloodstone",
                "Base" or "Sweep" when job=="Bloodstone Factory Drift"=>"Master Bloodstone",
                _=>""
            };
        }
        void Learn(bool confirmed){
            if(!confirmed)return;
            string file=PathFor("pace");
            var pace=Orders.Get(file).Split('\n').Select(l=>l.Split('|')).Where(x=>x.Length==2&&long.TryParse(x[1],out _)).GroupBy(x=>x[0]).ToDictionary(g=>g.Key,g=>long.Parse(g.Last()[1]));
            foreach(var entry in longest){
                if(entry.Value is <5 or >1800)continue;
                var key=job+"/"+entry.Key;
                pace[key]=(pace.GetValueOrDefault(key,entry.Value)*3+entry.Value)/4;
            }
            Orders.Put(file,string.Join("\n",pace.TakeLast(256).Select(x=>x.Key+"|"+x.Value)));
        }
        readonly HashSet<string> tried=new();
        string PathFor(string key)=>Orders.FileFor(actor.Name,key);
        string Eval(string key)=>ActivityReader.Eval(p.Host,key);
        string Meta()=>Path.GetFileNameWithoutExtension(Eval("vtgetmeta[]"));
        static bool Yes(string text)=>text.ToLowerInvariant() is "true" or "1";
        void Status(string text,bool log=false){
            var line=DateTime.Now.ToString("MM-dd HH:mm:ss")+" | "+text;
            Orders.Put(PathFor("status"),line);
            p.Host.Log("[RIS] "+line);
            if(log){
                var file=PathFor("history");
                var rows=Orders.Get(file).Split('\n',StringSplitOptions.RemoveEmptyEntries).TakeLast(39);
                Orders.Put(file,string.Join("\n",rows.Append(line)));
            }
        }
        void End(string text){ReleaseCamp();phase="";Track("");Status(text,true);}
        void Scan(long now){
            phase="scan";scan=now;
            Status("Checking server timers "+job);
            p.LocalCommand("/lua start DailyTimers");
        }
        bool campWalk,campOverride,campHeld;
        int recalls,plans;
        long retryAt,renewAt,lastMotion;
        Spot anchor;
        internal void ManualNav(){if(state=="AwaitCamp"){campOverride=true;campWalk=false;ReleaseCamp();}}
        internal void ReleaseCamp(){
            if(p.Host.GetPlayerId()==actor.Id){
                if(campWalk&&p.Walking()==true)p.LocalCommand("/rnav stop");
                if(campHeld&&Eval("getpvar[LGA_CastHold]")=="1"){
                    Eval("vtsetsetting[PeaceModeWhenIdle,getpvar[LGA_CastPeace]]");
                    Eval("vtsetsetting[EnableCombat,getpvar[LGA_CastCombat]]");
                    Eval("setpvar[LGA_CastHold,0]");
                }
            }
            campWalk=campHeld=false;recalls=plans=0;retryAt=renewAt=lastMotion=0;anchor=default;
        }
        void ToCamp(long now,string request){
            if(campOverride||p.Host.GetPlayerId()!=actor.Id||Eval("getisspellknown[6150]")!="0"||
               !p.Host.TryGetPlayerPose(out uint cell,out float x,out float y,out float z,out _,out _,out _,out _))return;
            Spot here=new(cell,x,y,z);
            if(!here.Valid)return;
            var net=cell>>16==7&&(cell&65535)>=256;
            var walking=p.Walking();
            if(walking==null||walking==true&&!campWalk)return;
            if(!anchor.Valid||anchor.Range(here)>=6){
                anchor=here;lastMotion=now;
                if(campWalk&&walking==true&&now>=renewAt){
                    Eval("setpvar[LGA_At,getunixtime[]]");renewAt=now+30;
                }
            }
            if(net&&plans==0&&recalls>0)retryAt=0;
            if(now<retryAt)return;
            if(request=="camp-tn"){
                if(net||here.Outside||campWalk||recalls>=2)return;
                recalls++;retryAt=now+18;
                p.Host.Log("[RIS] Raksaa | Town Network request "+p.LocalCommand("/tn"));return;
            }
            if(request!="camp-go"||!net&&!here.Outside)return;
            if(walking==true){
                if(now-lastMotion<45)return;
                if(plans>=3){ReleaseCamp();campOverride=true;return;}
                p.LocalCommand("/rnav stop");campWalk=false;retryAt=now+2;return;
            }
            if(plans>=3){if(campHeld){ReleaseCamp();campOverride=true;}return;}
            if(!campHeld){
                if(Eval("getpvar[LGA_CastHold]")!="1"){
                    Eval("setpvar[LGA_CastPeace,vtgetsetting[PeaceModeWhenIdle]]");
                    Eval("setpvar[LGA_CastCombat,vtgetsetting[EnableCombat]]");
                    Eval("setpvar[LGA_CastHold,1]");
                }
                campHeld=true;
                Eval("vtsetsetting[PeaceModeWhenIdle,false]");
                Eval("vtsetsetting[EnableCombat,false]");
            }
            plans++;retryAt=now+14;lastMotion=now;
            p.LocalCommand("/rnav portals on");
            campWalk=p.LocalCommand("/rnav go 61.578S, 63.203W");
            p.Host.Log($"[RIS] Raksaa | route attempt {plans} from {cell:X8} accepted={campWalk}");
        }
        long nextAssist;
        void Assist(long now){
            if(now<nextAssist||p.travel.Live||p.trial!=null||p.watch!=null)return;
            bool pit=job=="Nexus Crawl Solo"&&state=="UseGatewayWait";
            bool gear=job=="Lugian Assault Drift"&&state=="RecallGear"&&actor.Id==1342178333;
            bool camp=job=="Lugian Assault Drift"&&state=="AwaitCamp";
            if(!pit&&!gear&&!camp)return;
            var parts=Orders.Get(PathFor("assist")).Split('|');
            if(parts.Length!=4||parts[0]!=token||parts[1]!=job+" / "+state||
               !long.TryParse(parts[2],out long at)||at<changed||at>now||now-at>2||
               Eval("wobjectgetid[wobjectgetplayer[]]")!=id||Eval("getbusystate[]")!="0"||Eval("isportaling[]")!="0")return;
            if(camp){ToCamp(now,parts[3]);return;}
            if(gear&&parts[3]=="gear"&&now-changed is >=11 and <21&&Eval("getpvar[DailyGear]")=="-1"){
                nextAssist=now+12;
                p.Host.Log("[RIS] Retry gear check "+Eval("setpvar[DailyGear,0]"));
            }
            if(pit&&parts[3]=="kit"&&Eval("getpvar[NXC_PitActive]")=="1"&&
               int.TryParse(Eval("getcharvital_current[1]"),out int hp)&&hp>0&&
               int.TryParse(Eval("getcharvital_buffedmax[1]"),out int max)&&hp*100L<=max*75L){
                nextAssist=now+6;
                const string kits="listfilter[wobjectfindallinventorybynamerx[`(^| )Healing Kit$`],`wobjectgetintprop[$1,92]>0`]";
                if(Yes(Eval("listcount["+kits+"]>0"))&&Eval("getmetastate[]")==state)
                    p.Host.Log("[RIS] Gateway self-kit request "+Eval("actiontryapplyitem[listgetitem["+kits+",0],wobjectgetplayer[]]"));
            }
        }
        public void Tick(long ms){
            if(ms<tick)return;
            tick=ms+1000;
            long now=DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            if(ms>=beat){Orders.Put(PathFor("bridge"),token+" "+now);beat=ms+4000;
                if(focus!=""&&hits!=reported){
                    int count=Volatile.Read(ref hits);
                    Orders.Put(PathFor("hits"),$"{token}|{job} / {state}|{Interlocked.Read(ref lastHit)}|{count}");
                    reported=count;
                }}
            string file=PathFor("request");
            if(File.Exists(file)){
                var text=Orders.Get(file);
                if(Orders.Valid(text,token,now,out string action)){
                    File.Delete(file);
                    if(action=="cancel"){End("Queue cancelled. Active meta remains under Rynth control.");return;}
                    if(phase!=""){Status("Already supervising "+job);return;}
                    if(p.travel.Live||p.trial!=null||p.watch!=null){End("Event active. Reissue after event.");return;}
                    if(ActivityReader.Running(p.Host)==null||Yes(Eval("vtgetsetting[EnableMeta]"))&&Meta() is not ("" or "[None]" or "None")){
                        End("Check active meta before starting a queue.");return;
                    }
                    tried.Clear();job="";society=action=="society";Scan(now);return;
                }
            }
            if(phase=="")return;
            if(p.travel.Live||p.trial!=null||p.watch!=null){
                if(campHeld){campWalk=false;ReleaseCamp();}
                changed=now;longest.Clear();return;}
            if(!p.Host.HasIsPortaling||p.Host.IsPortaling()||!p.Host.TryGetPlayerVitals(out var hp,out _,out _,out _,out _,out _)||hp<=0)return;
            if(phase=="scan"){
                var path=Path.Combine(suite,"RynthLua","Data","DailyTimers",id+".txt");
                var rows=Orders.Get(path).Split('\n',StringSplitOptions.RemoveEmptyEntries|StringSplitOptions.TrimEntries);
                if(rows.Length<2||rows[0].Split(' ') is not [var player,var at]||player!=id||!long.TryParse(at,out var t)||t<scan||t>now||now-t>30){
                    if(now-scan>18)End("review timer scan unavailable | "+job);
                    return;
                }
                if(job!=""){
                    var stamp=Orders.Receipt(rows,job);
                    if(society){End("Society handoff | review individual task timers");return;}
                    bool confirmed=stamp>baseline&&stamp>=started-5&&stamp<=now+5;
                    Learn(confirmed);
                    Status(confirmed?job+" Drift receipt confirmed in "+(now-started)+"s":"review unconfirmed Drift receipt "+job+" at "+state,true);
                }
                var next=Orders.Ready(rows,id,now,society).FirstOrDefault(n=>!tried.Contains(n));
                if(next==null){End(society?"Society skipped | membership unconfirmed":"Queue checked | no remaining verified ready dailies. See timers.");return;}
                if(!File.Exists(Path.Combine(suite,"RynthAi","MetaFiles",next+".af"))){End("Missing "+next);return;}
                if(Yes(Eval("vtgetsetting[EnableMeta]"))&&Meta() is not ("" or "[None]" or "None")){End("Another meta is active");return;}
                if(Yes(Eval("getpvar[DailyChainOnce]"))){End("Existing one-shot chain active");return;}
                job=next;baseline=Orders.Receipt(rows,job);tried.Add(job);
                longest.Clear();started=changed=now;state="";Track("");
                if(Eval("vtsetsetting[EnableMeta,false]")!="1"){End("Cannot prepare meta");return;}
                p.LocalCommand("/ra meta load "+job);
                phase="load";Status("Loading "+job);return;
            }
            if(phase=="load"){
                if(now-started>12){End("review load interrupted "+job);return;}
                if(Meta()!=job){if(now-started>6)End("review load failed "+job);return;}
                p.LocalCommand("/vt nav load [None]");
                if(Eval("vtsetsetting[EnableMeta,true]")!="1"||!ActivityReader.StartDaily(p.Host)){End("review start failed "+job);return;}
                phase="running";Status("Starting "+job);return;
            }
            if(Meta()!=job){End("Control changed. Released "+job);return;}
            var current=Eval("getmetastate[]");
            var enabled=Eval("vtgetsetting[EnableMeta]").ToLowerInvariant();
            if(enabled is "false" or "0"&&current is "Handoff" or "Exit" or "Success" or "Finish"){
                ReleaseCamp();Scan(now);return;
            }
            if(ActivityReader.Running(p.Host)!=true||!Yes(enabled)){
                End("review stopped "+job+" at "+current);return;
            }
            if(current!="AwaitCamp"&&campHeld)ReleaseCamp();
            if(current!=state){
                if(state=="AwaitCamp"||current=="AwaitCamp"){ReleaseCamp();campOverride=false;}
                if(state.Length>0)longest[state]=Math.Max(longest.GetValueOrDefault(state),now-changed);
                Track(current);changed=now;state=current;Status(job+" / "+current);}
            Assist(now);

        }
    }
}
