using System.Diagnostics;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using RynthIntelligence;

// Each key is a five-minute UTC interval. No chat, positions, API answers or player lists.
internal sealed class Briefing(string root) {
    internal sealed class Bin {
        public long Start,End,Xp;
        public double Seconds,XpSeconds,Measured,Low,Rear,Travel,Defense,AvatarTime;
        public int Gaps,Deaths,Arrows,Misses,Hits,Evaded,Spells,Resists,RearHits,RearEvades,Trials,Participation,Payouts,Returns,ReturnFailures,Avatar,Crates;
        public Dictionary<string,int>? Sources;
        public void Source(string key,int count,int max=8){
            Sources??=new();
            if(Sources.Count<max||Sources.ContainsKey(key))Sources[key]=Sources.GetValueOrDefault(key)+count;
        }
        public void Add(Bin b){
            if(Start==0||Start>b.Start)Start=b.Start;
            End=Math.Max(End,b.End);Xp+=b.Xp;Seconds+=b.Seconds;XpSeconds+=b.XpSeconds;Measured+=b.Measured;
            Low+=b.Low;Rear+=b.Rear;Travel+=b.Travel;Defense+=b.Defense;AvatarTime+=b.AvatarTime;
            Deaths+=b.Deaths;Gaps+=b.Gaps;Arrows+=b.Arrows;Misses+=b.Misses;Hits+=b.Hits;Evaded+=b.Evaded;
            Spells+=b.Spells;Resists+=b.Resists;RearHits+=b.RearHits;RearEvades+=b.RearEvades;
            Trials+=b.Trials;Participation+=b.Participation;Payouts+=b.Payouts;Returns+=b.Returns;ReturnFailures+=b.ReturnFailures;Avatar+=b.Avatar;Crates+=b.Crates;
            if(b.Sources!=null)foreach(var pair in b.Sources)Source(pair.Key,pair.Value,256);
        }
    }
    static readonly JsonSerializerOptions json=new(){IncludeFields=true,DefaultIgnoreCondition=JsonIgnoreCondition.WhenWritingDefault};
    string FileFor(uint id,long day)=>Path.Combine(root,Frame.Name(id)+"-"+(day%7)+".json");
    readonly object gate=new();
    readonly Dictionary<(uint,long),Bin> changes=new();
    public volatile string Warning="";
    public void Record(Frame a,Frame b,Totals? old,Totals? next,World? world,long utc){
        if(b.Player is not (Frame.Samm or Frame.Toe))return;
        double dt=(b.At-a.At)/(double)Stopwatch.Frequency;
        lock(gate){
            var key=(b.Player,utc/300);
            if(!changes.TryGetValue(key,out var bin)){
                if(changes.Count>=16){Warning="History backlog full";return;}
                changes[key]=bin=new(){Start=utc};
            }
            bin.End=utc;
            if(a.Player!=b.Player||a.Login!=b.Login||dt<=0||dt>2){bin.Gaps++;return;}
            bin.Seconds+=dt;
            if(a.Hp>0&&a.Hp*2L<a.MaxHp)bin.Low+=dt;
            if((a.Flags&IncomingFire.Rear)!=0)bin.Rear+=dt;
            if((a.Flags&8)!=0)bin.Travel+=dt;
            if((a.Flags&16)!=0)bin.Defense+=dt;
            if((a.Flags&32)!=0)bin.AvatarTime+=dt;
            if(old is not {} x||next is not {} y){
                if(a.Hp>0&&b.Hp==0)bin.Deaths++;
                return;
            }
            bin.Measured+=dt;
            if(x.Xp>0&&y.Xp>=x.Xp){bin.Xp+=y.Xp-x.Xp;bin.XpSeconds+=dt;}
            static int D(int n,int m)=>n>=m&&m>=0&&n-m<1000?n-m:0;
            bin.Deaths+=D(y.Deaths,x.Deaths);
            bin.Arrows+=D(y.Arrows,x.Arrows);bin.Misses+=D(y.Misses,x.Misses);
            int hits=D(y.Hits,x.Hits);
            bin.Hits+=hits;bin.Evaded+=D(y.Evaded,x.Evaded);bin.Spells+=D(y.Spells,x.Spells);bin.Resists+=D(y.Resists,x.Resists);
            bin.RearHits+=D(y.RearHits,x.RearHits);bin.RearEvades+=D(y.RearEvades,x.RearEvades);
            bin.Trials+=D(y.Trials,x.Trials);bin.Participation+=D(y.Participation,x.Participation);
            bin.Payouts+=D(y.Payouts,x.Payouts);bin.Returns+=D(y.Returns,x.Returns);bin.ReturnFailures+=D(y.ReturnFailures,x.ReturnFailures);
            bin.Avatar+=D(y.Avatar,x.Avatar);bin.Crates+=D(y.Crates,x.Crates);
            if(hits==1&&y.LastMob!=0&&world!=null){
                var mob=world.Items.FirstOrDefault(o=>o.Type==Kind.Mob&&o.Template==y.LastMob);
                if(mob.Label is {Length:>0 and <=64} name&&!name.Any(char.IsControl))bin.Source(name,1);
            }
        }
    }
    Dictionary<long,Bin> Load(uint id,long day){
        string file=FileFor(id,day);
        if(!File.Exists(file))return new();
        using var stream=File.Open(file,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete);
        if(stream.Length>1048576)throw new InvalidDataException("Oversize history");
        var data=JsonSerializer.Deserialize<Dictionary<long,Bin>>(stream,json)??throw new InvalidDataException();
        return data.Where(p=>p.Key/288==day).ToDictionary();
    }
    public void Flush(){
        Dictionary<(uint,long),Bin> pending;
        lock(gate){if(changes.Count==0)return;pending=new(changes);changes.Clear();}
        foreach(var group in pending.GroupBy(k=>(id:k.Key.Item1,day:k.Key.Item2/288))){
            try{
                var (id,day)=group.Key;
                Directory.CreateDirectory(root);
                var rows=Load(id,day);
                foreach(var pair in group){
                    if(!rows.TryGetValue(pair.Key.Item2,out var row))rows[pair.Key.Item2]=row=new();
                    row.Add(pair.Value);
                    if(row.Sources?.Count>8)row.Sources=row.Sources.OrderByDescending(p=>p.Value).Take(8).ToDictionary();
                }
                var file=FileFor(id,day);
                File.WriteAllBytes(file+".tmp",JsonSerializer.SerializeToUtf8Bytes(rows,json));
                File.Move(file+".tmp",file,true);
            }catch(Exception ex){
                Warning="Incomplete history | "+ex.GetType().Name;
                lock(gate)foreach(var p in group){
                    if(changes.TryGetValue(p.Key,out var r))r.Add(p.Value);
                    else if(changes.Count<16)changes[p.Key]=p.Value;
                }
            }
        }
    }
    public async Task Writer(CancellationToken ct){
        try{while(true){await Task.Delay(60000,ct);Flush();}}
        finally{Flush();}
    }
    public Bin Window(uint id,long until,int hours){
        var total=new Bin();
        long start=until-hours*3600;
        for(long day=start/86400;day<=(until-1)/86400;day++)
            foreach(var pair in Load(id,day))
                if(pair.Key*300>=start&&pair.Key*300<until)total.Add(pair.Value);
        return total;
    }
    static string Duration(double seconds)=>($"{(int)(seconds/3600):00}:"+TimeSpan.FromSeconds(seconds).ToString(@"mm\:ss"));
    static string Rate(Bin s)=>s.XpSeconds>=300?$"{s.Xp*3600.0/s.XpSeconds:N0} XP/h":"rate pending 5 min of XP coverage";
    public string Report(uint id,long utc,int hours){
        long end=(utc/300+1)*300;
        var b=Window(id,end,hours);
        var old=Window(id,end-hours*3600,hours);
        string who=Frame.Name(id);
        if(b.Seconds<=0)return who+" | no recorded coverage in this window.";
        var sb=new StringBuilder();
        sb.AppendLine($"{who} | through {DateTimeOffset.FromUnixTimeSeconds(b.End).ToLocalTime():MMM dd HH:mm:ss} local | observed {Duration(b.Seconds)} | {b.Gaps} starts/gaps");
        sb.AppendLine($"  Deaths {b.Deaths} | below half HP {Duration(b.Low)} | rear hit alert time {Duration(b.Rear)}");
        if(b.XpSeconds>0){
            sb.AppendLine($"  Total XP change +{b.Xp:N0} | {Rate(b)} | XP coverage {Duration(b.XpSeconds)}");
            if(old.XpSeconds>=1800&&b.XpSeconds>=1800&&old.Xp>0)
                sb.AppendLine($"  Previous {hours}h window {Rate(old)} | change {(b.Xp/b.XpSeconds/(old.Xp/old.XpSeconds)-1):+0.0%;-0.0%;0%} | mixed activities");
        }else sb.AppendLine("  XP unavailable");
        if(b.Measured<=0)return sb.Append("  Extended counters unavailable. Check plugin version.").ToString();
        sb.AppendLine($"  Counters {Duration(b.Measured)} | incoming physical {b.Hits} hits, {b.Evaded} evades | likely rear {b.RearHits} hits, {b.RearEvades} evades");
        sb.AppendLine($"  Spell damage/drain messages {b.Spells} | resists {b.Resists}");
        if(id==Frame.Toe&&b.Arrows>0)sb.AppendLine($"  Bow outcomes {b.Arrows} | evaded by enemies {b.Misses} ({(double)b.Misses/b.Arrows:P1})");
        if(b.Sources?.Count>0)sb.AppendLine("  Matched physical hits (partial) | "+string.Join(", ",b.Sources.OrderByDescending(x=>x.Value).Take(3).Select(x=>$"{x.Key} {x.Value}")));
        sb.AppendLine($"  World defense starts {b.Trials} | first damage matches {b.Participation} | Tulmada payouts {b.Payouts} | return arrivals {b.Returns}, failures {b.ReturnFailures}");
        sb.AppendLine($"  Avatar observations {b.Avatar} | crate cues {b.Crates} | observed travel {Duration(b.Travel)}, defense {Duration(b.Defense)}, Avatar {Duration(b.AvatarTime)}");
        if(b.ReturnFailures>0)sb.AppendLine("  Review failed return routes before another unattended run.");
        if(b.Trials>b.Participation)sb.AppendLine("  Check participation evidence. A trial may cross the reporting window.");
        if(b.Deaths>0)sb.AppendLine("  Review deaths before optimizing speed. A death here does not identify its cause.");
        if(b.RearHits>=3&&b.RearHits*4>=b.Hits)
            sb.AppendLine("  Repeated rear hits. Review sight lines and cover along the route.");
        if(id==Frame.Toe&&b.Arrows>=40&&b.Misses*4>=b.Arrows)
            sb.AppendLine("  Frequent evades. Verify on one enemy before trying +5 accuracy points.");
        if(id==Frame.Samm&&b.Low>=60)sb.AppendLine("  Review healing and drain timing before the next sacrifice cycle.");
        foreach(var note in ReadNotes(id).Where(r=>r.At>=end-hours*3600&&r.At<=utc).TakeLast(4))
            sb.AppendLine($"  AI test idea ({note.Problem}, prior 12h evidence) | {note.Text}");
        return sb.ToString().TrimEnd();
    }
    internal record Review(string Problem,long At,string Text);
    internal record Case(string Problem,int Minutes,int Deaths,int Shots,int Misses,int PhysicalHits,int RearHits,int SecondsLow,int Trips,int FirstHits,int ReturnFailures,Situation.Problem? Terrain=null){
        public object Request(bool bow)=>new{model=Advisor.Model,store=false,max_completion_tokens=170,reasoning_effort="none",
            messages=new[]{new{role="system",content="Review anonymous game observations. Propose one test for the stated problem with a concrete measured success criterion. Use at most 60 words. State uncertainty. No commands, invented causes or actions. Time includes idle. FirstHits means trials with a damage match, not server credit. Rear hits are inferred. Terrain probes are static map estimates, -1 means unavailable. A pause may be intentional. For travel stalls check unwanted combat and doors before rerouting. Deaths have no known cause. "+(bow?"Archer. Quiver handles fletching, abilities automatic. Prioritize cover and facing against physical attackers. Accuracy usually 50%, raise by 5 percentage points only after repeated same-target evades.":"Possible Blood Mage. Healthy close packs help Raven Fury. Check healing and drains before sacrifices. Never suggest Harm.")},
            new{role="user",content=JsonSerializer.Serialize(this)}}};
    }
    string Notes(uint id)=>Path.Combine(root,Frame.Name(id)+"-reviews.json");
    List<Review> ReadNotes(uint id){
        var path=Notes(id);
        if(!File.Exists(path))return [];
        if(new FileInfo(path).Length>131072)throw new InvalidDataException();
        using var file=File.Open(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete);
        return JsonSerializer.Deserialize<List<Review>>(file)??[];
    }
    internal Case? Next(uint id,long now,Situation.Problem? incident=null){
        var b=Window(id,now,12);
        if(b.Measured<600||now-b.End>900)return null;
        var prior=ReadNotes(id);
        string? issue=new[]{
            incident!=null&&now-incident.At is >=0 and <=600?incident.Label:null,
            b.ReturnFailures>0?"Return route failed":null,
            b.Deaths>=2?"Repeated deaths":null,
            b.Trials>=2&&b.Trials>b.Participation&&b.Defense>120?"Missing event damage evidence":null,
            b.RearHits>=3&&b.RearHits*4>=b.Hits?"Repeated rear exposure":null,
            id==Frame.Toe&&b.Arrows>=40&&b.Misses*4>=b.Arrows?"High observed bow evade share":null,
            id==Frame.Samm&&b.Low>=60?"Time below half health":null
        }.FirstOrDefault(p=>p!=null&&!prior.Any(r=>r.Problem==p&&now-r.At<43200));
        return issue==null?null:new(issue,(int)(b.Seconds/60),b.Deaths,b.Arrows,b.Misses,b.Hits,b.RearHits,(int)b.Low,b.Trials,b.Participation,b.ReturnFailures,issue==incident?.Label?incident with{At=0}:null);
    }
    public void Save(uint id,Case c,string answer,long now){
        var path=Notes(id);
        var notes=ReadNotes(id).Where(x=>now-x.At<604800).TakeLast(23).ToList();
        notes.Add(new(c.Problem,now,answer));
        File.WriteAllBytes(path+".tmp",JsonSerializer.SerializeToUtf8Bytes(notes));
        File.Move(path+".tmp",path,true);
    }
    public void Show(string[] args){
        int hours=12;
        if(args.Length>3||args.Length>=2&&(!int.TryParse(args[1],out hours)||hours<1||hours>24)||
           args.Length==3&&args[2].ToLowerInvariant() is not ("toe" or "samm")){
            Console.Error.WriteLine("--brief [1-24 hours] [Samm|Toe]");Environment.ExitCode=2;return;
        }
        var now=DateTimeOffset.UtcNow;
        Console.WriteLine($"ROOK | Last {hours} hours | local {now.ToLocalTime():yyyy-MM-dd HH:mm} | five-minute buckets, saved each minute");
        foreach(var id in new[]{Frame.Samm,Frame.Toe}){
            if(args.Length==3&&!Frame.Name(id).Equals(args[2],StringComparison.OrdinalIgnoreCase))continue;
            try{Console.WriteLine(Report(id,now.ToUnixTimeSeconds(),hours));}
            catch(Exception ex){Console.Error.WriteLine(Frame.Name(id)+" | history unreadable: "+ex.GetType().Name);Environment.ExitCode=1;}
        }
        Console.WriteLine("Observed time includes idle time. XP includes all sources. Damage, returns and crate cues do not prove personal credit or resumed hunting.");
    }
}
