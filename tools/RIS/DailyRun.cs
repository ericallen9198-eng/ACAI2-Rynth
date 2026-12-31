namespace RynthIntelligence;
public sealed partial class RisPlugin {
    DailyRun? daily;
    sealed class DailyRun(RisPlugin p,Session actor){
        readonly string token=Guid.NewGuid().ToString("N");
        readonly string id=actor.Id.ToString();
        const string suite=@"C:\Games\RynthSuite";
        long tick,beat,scan,started,changed,baseline;
        string phase="",job="",state="";
        bool society,stalled;
        readonly Dictionary<string,long> longest=new();
        long threshold=300;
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
        long Limit(string current){
            var row=Orders.Get(PathFor("pace")).Split('\n').FirstOrDefault(l=>l.StartsWith(job+"/"+current+"|",StringComparison.Ordinal));
            return row!=null&&long.TryParse(row.Split('|').Last(),out long usual)?Math.Clamp(usual*3,90,900):300;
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
        void End(string text){phase="";Status(text,true);}
        void Scan(long now){
            phase="scan";scan=now;
            Status("Checking server timers "+job);
            p.LocalCommand("/lua start DailyTimers");
        }
        public void Tick(long ms){
            if(ms<tick)return;
            tick=ms+1000;
            long now=DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            if(ms>=beat){Orders.Put(PathFor("bridge"),token+" "+now);beat=ms+4000;}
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
            if(p.travel.Live||p.trial!=null||p.watch!=null){changed=now;longest.Clear();return;}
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
                longest.Clear();started=changed=now;state="";stalled=false;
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
                Scan(now);return;
            }
            if(ActivityReader.Running(p.Host)!=true||!Yes(enabled)){
                End("review stopped "+job+" at "+current);return;
            }
            if(current!=state){
                if(state.Length>0)longest[state]=Math.Max(longest.GetValueOrDefault(state),now-changed);
                threshold=Limit(current);changed=now;stalled=false;state=current;Status(job+" / "+current);}
            if(now-changed>=threshold&&!stalled){stalled=true;Status("review prolonged state "+job+" / "+current,true);}
        }
    }
}
