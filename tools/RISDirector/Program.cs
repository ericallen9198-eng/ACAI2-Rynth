using System.Diagnostics;
using System.IO.Pipes;
using System.Runtime.InteropServices;
using System.Text;
using RynthIntelligence;

if(!Environment.Is64BitProcess)throw new PlatformNotSupportedException("Use x64");
var status="Rynth.RIS.1."+Frame.Session+".status";
if(args is ["--test"]){await Checks.Run();return;}
if(args is ["--status"]){
    using var c=new NamedPipeClientStream(".",status,PipeDirection.In,PipeOptions.Asynchronous|PipeOptions.CurrentUserOnly,System.Security.Principal.TokenImpersonationLevel.Identification);
    using var limit=new CancellationTokenSource(2000);
    try{
        await c.ConnectAsync(1000,limit.Token);
        var data=new byte[2048];
        int len=await c.ReadAsync(data,limit.Token);
        Console.Write(Encoding.UTF8.GetString(data,0,len));
    }catch(Exception){Console.WriteLine("Director unavailable");Environment.ExitCode=1;}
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
if(args.Length!=0){Console.WriteLine("RISDirector [--status]");return;}
using var singleton=new EventWaitHandle(false,EventResetMode.ManualReset,@"Local\RISDirector.v1",out bool first);
if(!first)return;
using var shutdown=new CancellationTokenSource();
Console.CancelKeyPress+=(_,e)=>{e.Cancel=true;shutdown.Cancel();};
var sessions=new[]{new StreamState(Frame.Samm),new StreamState(Frame.Toe)};
async Task Loop(StreamState? stream,CancellationToken ct){
    while(!ct.IsCancellationRequested){
        try{
            if(stream!=null){await stream.Receive(Frame.Pipe(stream.Id),ct);continue;}
            using var server=StreamState.Server(status,PipeDirection.Out);
            await server.WaitForConnectionAsync(ct);
            using var p=Process.GetCurrentProcess();
            var text=$"RIS Director x64 PID {Environment.ProcessId} | private {p.PrivateMemorySize64/1048576.0:F1} MiB\n"+
                string.Join("\n",sessions.Select(s=>s.Describe(false)))+"\n";
            await server.WriteAsync(Encoding.UTF8.GetBytes(text),ct);
        }catch(OperationCanceledException)when(ct.IsCancellationRequested){return;}
        catch(IOException){await Task.Delay(100);}
    }
}
await Task.WhenAll(Loop(sessions[0],shutdown.Token),Loop(sessions[1],shutdown.Token),Loop(null,shutdown.Token));

sealed class StreamState(uint id){
    public uint Id=>id;
    public int Count;
    readonly double[] times=new double[4096];
    Frame last;
    bool online;
    public static NamedPipeServerStream Server(string name,PipeDirection direction)=>new(name,direction,1,
        PipeTransmissionMode.Byte,PipeOptions.Asynchronous|PipeOptions.CurrentUserOnly,4096,4096);
    public async Task Receive(string name,CancellationToken ct){
        using var pipe=Server(name,PipeDirection.In);
        await pipe.WaitForConnectionAsync(ct);
        var bytes=new byte[Marshal.SizeOf<Frame>()];
        using var idle=CancellationTokenSource.CreateLinkedTokenSource(ct);
        lock(times){last=default;Count=0;online=false;}
        try{
            while(true){
                idle.CancelAfter(5000);
                await pipe.ReadExactlyAsync(bytes,idle.Token);
                var frame=MemoryMarshal.Read<Frame>(bytes);
                double age=Stopwatch.GetElapsedTime(frame.At).TotalMilliseconds;
                if(!frame.Valid(id,age)||frame.Sequence<=last.Sequence||
                   (Count>0&&(frame.Login!=last.Login||frame.Pid!=last.Pid)))break;
                lock(times){times[Count++%times.Length]=age;last=frame;online=true;}
            }
        }catch(EndOfStreamException){}
        catch(OperationCanceledException)when(!ct.IsCancellationRequested){}
        finally{lock(times)online=false;}
    }
    public string Describe(bool test){
        lock(times){
            var label=Frame.Name(id);
            double age=Stopwatch.GetElapsedTime(last.At).TotalMilliseconds;
            if(!test&&(!online||age>2000))return label+" | "+(online?"stale":"waiting");
            if(Count==0)return label+" | no samples";
            var samples=times[..Math.Min(Count,times.Length)];
            Array.Sort(samples);
            double Q(double q)=>samples[(int)Math.Ceiling(samples.Length*q)-1];
            string stats=$"{label} | received {Count}/{last.Sequence} | sample to receive ms p50 {Q(.5):F3} p95 {Q(.95):F3} p99 {Q(.99):F3} max {samples[^1]:F3}";
            if(test)return stats;
            return stats+$"\n  PID {last.Pid} age {age:F0}ms | HP {last.Hp}/{last.MaxHp} ST {last.Stamina}/{last.MaxStamina} MP {last.Mana}/{last.MaxMana} | cell {last.Cell:X8} [{last.X:F1} {last.Y:F1} {last.Z:F1}] | {(State)last.Flags}";
        }
    }
}
[Flags]enum State{Idle=0,Dead=1,Portaling=2,WorldArmed=4,Travel=8,DefenseTrial=16,AvatarWatch=32}
