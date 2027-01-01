using System.Diagnostics;
using System.IO.Pipes;
using System.Runtime.InteropServices;
using System.Text;
using RynthIntelligence;

if(!Environment.Is64BitProcess)throw new PlatformNotSupportedException("Use x64");
if(args.Length>0&&args[0] is "--codex" or "--import-facet"){Codex.Command(args);return;}
var book=new Briefing(Path.Combine(Advisor.Folder,"briefings"));
if(args.Length>0&&args[0]=="--brief"){book.Show(args);return;}
var status="Rynth.RIS.1."+Frame.Session+".status";
    async Task<string> Query(string status){
    using var c=new NamedPipeClientStream(".",status,PipeDirection.In,PipeOptions.Asynchronous|PipeOptions.CurrentUserOnly,System.Security.Principal.TokenImpersonationLevel.Identification);
    using var limit=new CancellationTokenSource(2000);
    try{
        await c.ConnectAsync(1000,limit.Token);
        var data=new byte[32768];
        int len=0,n;
        while(len<data.Length&&(n=await c.ReadAsync(data.AsMemory(len),limit.Token))>0)len+=n;
        return Encoding.UTF8.GetString(data,0,len);
    }catch(Exception){return "Director unavailable";}
    }
if(args is ["--rook"]){await new RookDesk(Advisor.Folder,@"C:\Games\RynthSuite\RynthAi").Open(book,()=>Query(status));return;}
if(args is ["--map-test"]){Ground.Probe();return;}
if(args is ["--test"]){EventLessons.Test();LocalSignals.Test();RookDesk.Test();}
if(args is ["--knowledge"]){Console.WriteLine(Knowledge.Local());return;}
if(args is ["--test"]){await Checks.Run();return;}
if(args is ["--pause-ai"] or ["--resume-ai"]){
    Advisor.Pause(args[0]=="--pause-ai");Console.WriteLine(args[0]=="--pause-ai"?"AI paused":"Pause cleared");return;
}
if(args is ["--status"] or ["--world"] or ["--advice"] or ["--watch-advice"]){
    bool watch=args[0]=="--watch-advice"&&!Console.IsOutputRedirected;
    if(args[0] is "--advice" or "--watch-advice")status+=".advice";
    if(args[0]=="--world")status+=".world";
    if(watch){
        Console.Title="ROOK | Tactical advisor";
        string previous="";
        while(true){
            var line=await Query(status);
            if(line!=previous){
                Console.Clear();
                Console.ForegroundColor=ConsoleColor.Cyan;
                Console.WriteLine("ROOK    /    TACTICAL ADVISOR                               READ ONLY");
                Console.ResetColor();
                Console.WriteLine("\n"+line+"\n");
                Console.ForegroundColor=ConsoleColor.DarkGray;
                Console.WriteLine("Ctrl+C closes this viewer. Use --pause-ai to suspend consultations.");
                Console.ResetColor();
                previous=line;
            }
            await Task.Delay(3000);
        }
    }
    var reply=await Query(status);
    if(reply=="Director unavailable")Environment.ExitCode=1;
    Console.WriteLine(reply.TrimEnd());
    return;
}
if(args is ["--bench",var token]&&Guid.TryParseExact(token,"N",out _)){
    using var timeout=new CancellationTokenSource(TimeSpan.FromSeconds(80));
    using var p=Process.GetCurrentProcess();
    Console.WriteLine($"Director x64 | {Marshal.SizeOf<Frame>()} bytes");
    foreach(var id in new[]{Frame.Samm,Frame.Toe}){
        var stream=new StreamState(id);
        var cpu=p.TotalProcessorTime;long start=Stopwatch.GetTimestamp();
        await stream.Receive("RIS.test."+token+id,timeout.Token);
        p.Refresh();
        Console.WriteLine(stream.Describe(true)+$" | director CPU {(p.TotalProcessorTime-cpu).TotalMilliseconds:F1}ms / {Stopwatch.GetElapsedTime(start).TotalSeconds:F2}s | private {p.PrivateMemorySize64/1048576.0:F1} MiB");
        if(stream.Count<10)Environment.ExitCode=1;
    }
    return;
}
if(args.Length!=0&&args is not ["--advisor"]){Console.WriteLine("RISDirector [--brief [hours] [character] | --codex [query] | --import-facet character file | --knowledge | --advisor | --advice | --watch-advice | --pause-ai | --resume-ai | --status | --world]");return;}
using var singleton=new EventWaitHandle(false,EventResetMode.ManualReset,@"Local\RISDirector.v1",out bool first);
if(!first)return;
using var shutdown=new CancellationTokenSource();
Console.CancelKeyPress+=(_,e)=>{e.Cancel=true;shutdown.Cancel();};
var passive=new ThreatListener();
var sessions=new[]{new StreamState(Frame.Samm){Book=book},new StreamState(Frame.Toe){Book=book}};
Advisor? advisor=args.Length==1?new Advisor():null;
async Task Loop(StreamState? stream,CancellationToken ct,bool detail=false,bool advice=false){
    while(!ct.IsCancellationRequested){
        try{
            if(stream!=null){await stream.Receive(Frame.Pipe(stream.Id),ct);continue;}
            using var server=StreamState.Server(advice?status+".advice":detail?status+".world":status,PipeDirection.Out);
            await server.WaitForConnectionAsync(ct);
            using var p=Process.GetCurrentProcess();
            var text=$"RIS Director x64 PID {Environment.ProcessId} | private {p.PrivateMemorySize64/1048576.0:F1} MiB\n"+
                string.Join("\n",sessions.Select(s=>s.Describe(false,detail)))+"\n";
            if(advice)text=(advisor?.Summary??"AI disabled | start with --advisor")+"\n"+string.Join("\n",sessions.Select(s=>s.Advice()))+"\n";
            text+=passive.Describe();
            if(book.Warning.Length>0)text+=book.Warning+"\n";
            using var deadline=CancellationTokenSource.CreateLinkedTokenSource(ct);deadline.CancelAfter(1500);
            try{await server.WriteAsync(Encoding.UTF8.GetBytes(text),deadline.Token);}catch(OperationCanceledException){}
        }catch(OperationCanceledException)when(ct.IsCancellationRequested){return;}
        catch(IOException){await Task.Delay(100);}
    }
}
await Task.WhenAll(EventLessons.Run(shutdown.Token),Task.Run(()=>Situation.Run(sessions,shutdown.Token)),book.Writer(shutdown.Token),passive.Run(shutdown.Token),Loop(sessions[0],shutdown.Token),Loop(sessions[1],shutdown.Token),Loop(null,shutdown.Token),Loop(null,shutdown.Token,true),Loop(null,shutdown.Token,false,true),advisor?.Run(sessions,shutdown.Token,book)??Task.CompletedTask);

sealed partial class StreamState(uint id){
    internal Briefing? Book;
    internal Func<uint,string,string> Import=Codex.Live;
    volatile string sync="";
    public uint Id=>id;
    public int Count;
    readonly double[] times=new double[4096];
    Frame last;
    World? world;
    readonly WorldMemory memory=new();
    long observed;
    int scans,firstSequence;
    long totalScanUs;
    long extraBytes;
    int worstSlice;
    string View(bool test,bool detail){
        if(test)return $" | scans {scans} extra bytes {extraBytes}";
        if(world==null)return " | awaiting world";
        var age=Stopwatch.GetElapsedTime(observed).TotalSeconds;
        if(age>5)return " | world stale";
        long now=Stopwatch.GetTimestamp();
        memory.Expire(now);
        var rows=world.Items;
        var sb=new StringBuilder();
        sb.Append($"\n  World {age:F1}s | scans {scans} | examined {world.Inspected}/{world.Total} | shown {rows.Count}/{world.Matches} | scan {world.ScanUs}us avg {totalScanUs/scans}us peak slice {world.PeakUs}us session peak {worstSlice}us | extra {extraBytes}B");
        foreach(var kind in Enum.GetValues<Kind>()){
            var group=rows.Where(o=>o.Type==kind).OrderBy(o=>o.Range).ToArray();
            if(group.Length==0&&!detail)continue;
            string title=kind switch{
                Kind.Mob=>"Attackable candidate",Kind.Player=>"Player flag",Kind.Event=>"Event candidate",
                Kind.Npc=>"NPC candidate",Kind.OwnMule=>Frame.Name(id)+"'s Mule",_=>kind.ToString()
            };
            sb.Append($"\n  {title} {group.Length}");
            foreach(var o in group.Take(detail?World.Max:1)){
                sb.Append(detail?"\n    ":" | nearest ");
                sb.Append($"{o.Label} {o.Range:F1}yd");
                if(detail)sb.Append($" #{o.Id:X8} template={o.Template} lvl={memory.Level(o,now)} cell={o.Point.Cell:X8} [{o.Point.X:F1} {o.Point.Y:F1} {o.Point.Z:F1}]{memory.Movement(o,now)}");
            }
        }
        return sb.Append(memory.Describe(detail,now)).ToString();
    }
    bool online;
    public static NamedPipeServerStream Server(string name,PipeDirection direction)=>new(name,direction,1,
        PipeTransmissionMode.Byte,PipeOptions.Asynchronous|PipeOptions.CurrentUserOnly,4096,4096);
    public async Task Receive(string name,CancellationToken ct){
        using var pipe=Server(name,PipeDirection.In);
        await pipe.WaitForConnectionAsync(ct);
        var bytes=new byte[Marshal.SizeOf<Frame>()];
        var extension=new byte[World.Limit];
        Totals? previous=null;
        using var idle=CancellationTokenSource.CreateLinkedTokenSource(ct);
        lock(times){last=default;Count=scans=worstSlice=0;extraBytes=totalScanUs=0;world=null;memory.Clear();ResetTactics();online=false;}
        try{
            while(true){
                idle.CancelAfter(5000);
                await pipe.ReadExactlyAsync(bytes,idle.Token);
                var frame=MemoryMarshal.Read<Frame>(bytes);
                Totals? counters=null;
                if(frame.Tag==Totals.Tag){
                    await pipe.ReadExactlyAsync(extension.AsMemory(0,Marshal.SizeOf<Totals>()),idle.Token);
                    counters=MemoryMarshal.Read<Totals>(extension);frame.Tag=Frame.Magic;
                }
                World? incoming=null;
                int size=0;
                if((frame.Flags&World.Flag)!=0){
                    await pipe.ReadExactlyAsync(extension.AsMemory(0,World.Header),idle.Token);
                    int body=World.Size(extension);
                    if(body<0)break;
                    size=World.Header+body;
                    await pipe.ReadExactlyAsync(extension.AsMemory(World.Header,body),idle.Token);
                    incoming=World.Decode(extension.AsSpan(0,size));
                    if(incoming==null)break;
                }
                string? report=null;
                if((frame.Flags&FacetSync.Flag)!=0){
                    await pipe.ReadExactlyAsync(extension.AsMemory(0,4),idle.Token);
                    int length=BitConverter.ToInt32(extension,0);
                    if(length is <=0 or >FacetSync.Max)break;
                    var payload=new byte[length];
                    await pipe.ReadExactlyAsync(payload,idle.Token);
                    report=Encoding.UTF8.GetString(payload);
                }
                frame.Flags&=~(World.Flag|FacetSync.Flag);
                double age=Stopwatch.GetElapsedTime(frame.At).TotalMilliseconds;
                if(!frame.Valid(id,age)||frame.Sequence<=last.Sequence||
                   (Count>0&&(frame.Login!=last.Login||frame.Pid!=last.Pid)))break;
                Book?.Record(last,frame,previous,counters,incoming??world,DateTimeOffset.UtcNow.ToUnixTimeSeconds());
                previous=counters;
                if(Count==0)sync="";
                if(report!=null){
                    try{sync=Import(id,report);}
                    catch(Exception ex){sync="Report rejected | "+ex.GetType().Name;}
                }
                lock(times){
                    if(report!=null)ResetTactics();
                    if(Count==0)firstSequence=frame.Sequence;
                    if((frame.Flags&11)!=0||frame.Hp<=0)ResetTactics();
                    if(frame.Cell==0||(frame.Flags&2)!=0||new Spot(last.Cell,last.X,last.Y,last.Z).Range(new(frame.Cell,frame.X,frame.Y,frame.Z))>48){world=null;memory.Clear();ResetTactics();}
                    if(incoming!=null&&frame.Cell!=0){
                        Sample(frame,incoming);memory.Observe(incoming,frame.At);world=incoming;observed=frame.At;scans++;totalScanUs+=incoming.ScanUs;extraBytes+=size;worstSlice=Math.Max(worstSlice,world.PeakUs);
                    }
                    times[Count++%times.Length]=age;last=frame;online=true;
                }
            }
        }catch(EndOfStreamException){}
        catch(OperationCanceledException)when(!ct.IsCancellationRequested){}
        finally{lock(times){online=false;context="";Issue=null;world=null;memory.Clear();ResetTactics();}}
    }
    public string Describe(bool test,bool detail=false){
        lock(times){
            var label=Frame.Name(id);
            double age=Stopwatch.GetElapsedTime(last.At).TotalMilliseconds;
            if(!test&&(!online||age>2000))return label+" | "+(online?"stale":"waiting");
            if(Count==0)return label+" | no samples";
            var samples=times[..Math.Min(Count,times.Length)];
            Array.Sort(samples);
            double Q(double q)=>samples[(int)Math.Ceiling(samples.Length*q)-1];
            string stats=$"{label} | received {Count}/{last.Sequence-firstSequence+1} | sample to receive ms p50 {Q(.5):F3} p95 {Q(.95):F3} p99 {Q(.99):F3} max {samples[^1]:F3}";
            if(test)return stats+View(true,false);
            return stats+(sync.Length>0?"\n  Codex | "+sync:"")+$"\n  PID {last.Pid} age {age:F0}ms | HP {last.Hp}/{last.MaxHp} ST {last.Stamina}/{last.MaxStamina} MP {last.Mana}/{last.MaxMana} | cell {last.Cell:X8} [{last.X:F1} {last.Y:F1} {last.Z:F1}] | {(State)(last.Flags&63)}"+(context.Length>0?"\n  Terrain | "+context:"")+View(false,detail);
        }
    }
}
[Flags]enum State{Idle=0,Dead=1,Portaling=2,WorldArmed=4,Travel=8,DefenseTrial=16,AvatarWatch=32}
