using System.Diagnostics;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using RynthIntelligence;

// Only this fixed numeric summary leaves the machine. Never serialize the source world or frame.
internal record Tactics(string Style,int HpPct,int StaminaPct,int ManaPct,int HpChange,
    int Within5yd,int Within20yd,int PeakWithin5yd,int NearestYd,bool MuleSeen,int OwnPets,
    bool AvatarVisible,bool AvatarWatch,bool WorldTrial,bool Partial,int Seconds,int InRing,bool CaptainNearby,int RearClose=0,int RearDistant=0,int Outcomes=0,int Evades=0,bool FacingKnown=false,bool HitStream=false,bool RecentPhysicalHit=false,bool LikelyRearFire=false,int PhysicalThreat=0,bool EvadedIncoming=false,bool SpellHit=false,bool SpellResisted=false){
    public bool FrequentEvades=>Outcomes>=8&&Evades>=3&&Evades*4>=Outcomes;
    public bool Pressure=>HpChange<=-15||HpPct<70;
    public string BowPlan=>PhysicalThreat>0||LikelyRearFire||Pressure||RearClose+RearDistant>0?"guard":FrequentEvades?"accuracy":Within20yd>=2?"group":"lane";
    public static int Pct(int n,int d)=>d<=0?-1:(int)Math.Clamp(100L*n/d,0,100);
    public static Tactics From(Frame f,World w,int initial,int peak,int seconds){
        int yaw=f.Player==Frame.Toe?((f.Flags>>8)&255)-1:-1;
        int outcomes=(f.Flags>>16)&15,misses=(f.Flags>>20)&15;
        if(f.Player!=Frame.Toe||outcomes>12||misses>outcomes)outcomes=misses=0;
        int rear=0,far=0;
        var origin=new Spot(f.Cell,f.X,f.Y,f.Z);
        double angle=yaw*Math.PI/64;
        int ring=0,near=0,mid=0,pets=0,closest=97;
        bool captain=false,mule=false,avatar=false;
        foreach(var o in w.Items){
            if(o.Template is 39387 or 1008758&&o.Label=="Captain Tulmada"){captain=true;continue;}
            if(o.Type==Kind.Mob){
                if(yaw is >=0 and <128&&origin.Range(o.Point)<=40){
                    double dx=o.Point.X-f.X+192*((int)(o.Point.Cell>>24)-(int)(f.Cell>>24));
                    double dy=o.Point.Y-f.Y+192*((int)((o.Point.Cell>>16)&255)-(int)((f.Cell>>16)&255));
                    if(-Math.Sin(angle)*dx+Math.Cos(angle)*dy < -0.5*Math.Sqrt(dx*dx+dy*dy)){
                        if(dx*dx+dy*dy<=25)rear++;else far++;
                    }
                }
                if(o.Range<=4.5f)ring++;
                if(o.Range<=5)near++;
                if(o.Range<=20)mid++;
                closest=Math.Min(closest,(int)Math.Ceiling(o.Range));
            }
            if(o.Type==Kind.OwnMule)mule=true;
            if(o.Type==Kind.OwnPet)pets++;
            if(o.Type==Kind.Avatar)avatar=true;
        }
        int hp=Pct(f.Hp,f.MaxHp);
        return new(f.Player==Frame.Samm?"caster":"archer",hp,Pct(f.Stamina,f.MaxStamina),Pct(f.Mana,f.MaxMana),
            hp-initial,near,mid,Math.Max(peak,near),closest==97?-1:closest,mule,pets,avatar,(f.Flags&32)!=0,
            (f.Flags&16)!=0,w.Inspected<w.Total||w.Matches>w.Items.Count,seconds,ring,captain,rear,far,outcomes,misses,yaw is >=0 and <128,
            (f.Flags&IncomingFire.Enabled)!=0,
            (f.Flags&IncomingFire.Physical)!=0,
            (f.Flags&IncomingFire.Rear)!=0,IncomingFire.Level(f.Flags),(f.Flags&IncomingFire.Evade)!=0,
            (f.Flags&IncomingFire.Spell)!=0,(f.Flags&IncomingFire.Resist)!=0);
    }
    public string Signal=>LikelyRearFire?"likely rear fire":PhysicalThreat==2?"rear evade":PhysicalThreat==1?"rear watch":CaptainNearby?"Captain defense":AvatarWatch&&AvatarVisible?"avatar":WorldTrial?"event":HpPct<=55?"low health":
        HpChange<=-20?"health drop":Style=="archer"&&RearClose+RearDistant>0?"rear exposure":Style=="archer"&&FrequentEvades?"evades":(Style=="caster"?InRing>=2:Within5yd>=3)?"close group":ManaPct is >=0 and <25||StaminaPct is >=0 and <20?"resource low":
        Within20yd>0?"contact":"";
}
internal sealed record Reading(Guid Login,long Epoch,Tactics Data);
internal sealed record Meter(string Date,int Calls=0,int Input=0,int Output=0,long Last=0){
    public decimal Dollars=>Input*0.0000002m+Output*0.0000012m;
}
internal sealed class Budget(string folder){
    public const int Cap=720,Spacing=60;
    public const decimal Guard=1.50m;
    string FileName=>Path.Combine(folder,"usage.json");
    public Meter Read(){
        var today=DateTime.UtcNow.ToString("yyyy-MM-dd");
        if(!File.Exists(FileName))return new(today);
        var m=JsonSerializer.Deserialize<Meter>(File.ReadAllBytes(FileName))??throw new InvalidDataException();
        if(m.Calls<0||m.Input<0||m.Output<0||string.CompareOrdinal(m.Date,today)>0)throw new InvalidDataException();
        return m.Date==today?m:new(today,Last:m.Last);
    }
    public Meter? Update(bool reserve,int input=0,int output=0){
        Directory.CreateDirectory(folder);
        using var guard=File.Open(Path.Combine(folder,"meter.lock"),FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None);
        var m=Read();
        long now=DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        if(reserve&&(m.Calls>=Cap||now-m.Last<Spacing||m.Dollars>=Guard))return null;
        var next=reserve?m with{Calls=m.Calls+1,Last=now}:m with{Input=m.Input+input,Output=m.Output+output};
        File.WriteAllBytes(FileName+".tmp",JsonSerializer.SerializeToUtf8Bytes(next));
        File.Move(FileName+".tmp",FileName,true);
        return next;
    }
}

internal sealed class Advisor {
    public const string Model="gpt-5.6-luna";
    public static readonly string Folder=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"RISDirector");
    static string PauseFile=>Path.Combine(Folder,"paused");
    public static void Pause(bool on){
        Directory.CreateDirectory(Folder);
        if(on)File.WriteAllText(PauseFile,"paused");
        else if(File.Exists(PauseFile))File.Delete(PauseFile);
    }
    readonly Budget budget=new(Folder);
    readonly Dictionary<(uint,string),long> prior=new();
    readonly Dictionary<uint,string> active=new();
    readonly Dictionary<uint,long> checkedAt=new();
    internal static bool ShouldAsk(Tactics t,string prior)=>t.HpPct>0&&t.Seconds>=8&&t.Signal!=""&&prior!=t.Signal&&
        (t.HpPct<=55||t.HpChange<=-20||t.FrequentEvades||
         ((t.AvatarWatch||t.WorldTrial)&&t.Within20yd>0&&(t.HpPct<80||t.ManaPct is >=0 and <25||t.StaminaPct is >=0 and <20)));
    const string Instructions="You are Rook, a read-only tactical advisor for a DreamWeave game. Give a short direct observation grounded in two exact numbers from this snapshot and one conditional suggestion for the next few seconds. At most 45 words, plain English. No commands, chat, roleplay or claims of acting. Style is a preference, not current gear. Range counts are possibly attackable creatures, not confirmed hostiles. Within20 includes Within5. -1 means unknown. HP change is percentage points. Never infer targeting, cooldowns, kills, buffs, pet health, or rewards. If stable say so. Favor vitals and positioning. For an event hold inside its boundary without chasing. In Avatar watch, never recommend death recovery movement. No extra mechanics.";
    internal static object Body(Tactics data)=>new{model=Model,store=false,max_completion_tokens=140,
        reasoning_effort="none",messages=new[]{new{role="system",content=Instructions+" "+Knowledge.Context(data)},new{role="user",content=JsonSerializer.Serialize(data)}}};
    internal static (string Text,int Input,int Output) Parse(JsonElement root){
        var usage=root.GetProperty("usage");
        var input=usage.GetProperty("prompt_tokens").GetInt32();
        var output=usage.GetProperty("completion_tokens").GetInt32();
        var item=root.GetProperty("choices")[0];
        if(item.GetProperty("finish_reason").GetString()=="stop"){
            var raw=item.GetProperty("message").GetProperty("content").GetString()??"";
            var text=string.Join(' ',raw.Split((char[]?)null,StringSplitOptions.RemoveEmptyEntries));
            if(text.Length is >0 and <=700&&!text.Any(char.IsControl)&&!text.StartsWith('/'))return(text,input,output);
        }
        return("",input,output);
    }
    volatile string status="Listening for fresh encounters";
    volatile Meter meter=new("");
    public string Summary=>$"Rook | {Model} | {(File.Exists(PauseFile)?"paused":status)} | {meter.Calls}/{Budget.Cap} attempts UTC day | tokens {meter.Input} in / {meter.Output} out | est. USD {meter.Dollars:F6}";
    public async Task Run(StreamState[] sessions,CancellationToken stop,Briefing book){
        using var client=new HttpClient(new HttpClientHandler{AllowAutoRedirect=false,UseCookies=false}){
            Timeout=TimeSpan.FromSeconds(12),MaxResponseContentBufferSize=65536};
        string? key=Environment.GetEnvironmentVariable("OPENAI_API_KEY");
        if(string.IsNullOrWhiteSpace(key)){status="No API key";return;}
        try{
            client.DefaultRequestHeaders.Authorization=new AuthenticationHeaderValue("Bearer",key);
            meter=budget.Read();
            while(!stop.IsCancellationRequested){
                await Task.Delay(3000,stop);
                if(File.Exists(PauseFile))continue;
                if(meter.Date!=DateTime.UtcNow.ToString("yyyy-MM-dd"))meter=budget.Read();
                if(status=="Cooldown"&&DateTimeOffset.UtcNow.ToUnixTimeSeconds()-meter.Last>=Budget.Spacing)status="Monitoring";
                if(meter.Calls>=Budget.Cap||meter.Dollars>=Budget.Guard){status="Daily limit";continue;}
                foreach(var s in sessions){
                    long now=DateTimeOffset.UtcNow.ToUnixTimeSeconds();
                    if(now-meter.Last<Budget.Spacing){status="Cooldown";continue;}
                    var r=s.ReadTactics();
                    string signal=r?.Data.Signal??"";
                    if(r!=null&&!ShouldAsk(r.Data,""))active.Remove(s.Id);
                    bool live=r!=null&&ShouldAsk(r.Data,active.GetValueOrDefault(s.Id,""))&&now-prior.GetValueOrDefault((s.Id,signal))>=1800;
                    Briefing.Case? review=null;
                    if(!live&&now-checkedAt.GetValueOrDefault(s.Id)>=300){
                        checkedAt[s.Id]=now;
                        try{review=book.Next(s.Id,now,s.Issue);}catch(Exception ex){book.Warning="Review unavailable | "+ex.GetType().Name;}
                    }
                    if(!live&&review==null)continue;
                    var reserved=budget.Update(true);
                    if(reserved==null){status="Cooldown";break;}
                    meter=reserved;
                    if(live){prior[(s.Id,signal)]=now;active[s.Id]=signal;}
                    status="Reviewing "+Frame.Name(s.Id);
                    using var response=await client.PostAsJsonAsync("https://api.openai.com/v1/chat/completions",review?.Request(s.Id==Frame.Toe)??Body(r!.Data),stop);
                    if(!response.IsSuccessStatusCode){
                        status="Suspended after HTTP "+(int)response.StatusCode;
                        try{
                            using var error=JsonDocument.Parse(await response.Content.ReadAsByteArrayAsync(stop));
                            var obj=error.RootElement.GetProperty("error");
                            foreach(var field in new[]{"type","code","param"}){
                                if(obj.TryGetProperty(field,out var v)&&v.ValueKind==JsonValueKind.String&&v.GetString() is string val&&
                                   val.Length<48&&val.All(c=>char.IsAsciiLetterOrDigit(c)||c=='_'))status+=" "+val;
                            }
                        }catch(JsonException){}catch(KeyNotFoundException){}
                        return;
                    }
                    using var json=JsonDocument.Parse(await response.Content.ReadAsByteArrayAsync(stop));
                    var answer=Parse(json.RootElement);
                    meter=budget.Update(false,answer.Input,answer.Output)!;
                    if(answer.Text==""){status="Suspended after unusable reply";return;}
                    if(review!=null){
                        if(review.Terrain!=null&&s.Issue?.Label!=review.Problem){status="Progress resumed | discarded stale review";break;}
                        if(!File.Exists(PauseFile))book.Save(s.Id,review,answer.Text,now);
                        status="Monitoring";break;
                    }
                    status=!File.Exists(PauseFile)&&s.Accept(r!,answer.Text)?"Monitoring":"Discarded outdated review";
                    break;
                }
            }
        }catch(OperationCanceledException){status="Stopped or timed out";}
        catch(Exception e){status="Suspended | "+e.GetType().Name;}
    }
}
