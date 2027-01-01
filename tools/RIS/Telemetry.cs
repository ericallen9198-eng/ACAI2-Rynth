using System.Diagnostics;
using System.IO.Pipes;
using System.Runtime.InteropServices;
using System.Threading.Channels;

namespace RynthIntelligence;

[StructLayout(LayoutKind.Sequential,Pack=1)]
internal struct Totals {
    public const uint Tag=0x32534952;
    public long Xp;
    public int Deaths,Arrows,Misses,Hits,Evaded,Spells,Resists,RearHits,RearEvades,Trials,Participation,Payouts,Returns,ReturnFailures,Avatar,Crates;
    public uint LastMob;
}
// Same little-endian packed layout on Windows x86 and x64. No strings or references.
[StructLayout(LayoutKind.Sequential, Pack=1)]
internal struct Frame {
    public const uint Magic=0x31534952, Samm=1342177480, Toe=1342178333;
    public uint Tag,Player,Cell;
    public int Pid,Sequence,Hp,MaxHp,Stamina,MaxStamina,Mana,MaxMana,Flags;
    public float X,Y,Z;
    public long At;
    public Guid Login;
    public static readonly int Session=SessionNumber();
    static int SessionNumber(){using var p=Process.GetCurrentProcess();return p.SessionId;}
    public static string Passive=>"Rynth.RIS.1."+Session+".threats";
    public static string Pipe(uint id)=>"Rynth.RIS.1."+Session+"."+Name(id);
    public static string Name(uint id)=>id switch{Samm=>"Samm",Toe=>"Toe",_=>"unknown"};
    public readonly bool Valid(uint expected,double age)=>Tag==Magic&&Player==expected&&
        Player is Samm or Toe&&Pid>0&&Login!=Guid.Empty&&Sequence>0&&age is >=0 and <2000&&
        MaxHp>0&&MaxMana>=0&&MaxStamina>=0&&float.IsFinite(X)&&float.IsFinite(Y)&&float.IsFinite(Z);
}

internal sealed class Telemetry:IDisposable {
    readonly Channel<(Frame Data,World? Map,Totals? Stats)> queue=Channel.CreateBounded<(Frame,World?,Totals?)>(new BoundedChannelOptions(1){
        SingleReader=true,SingleWriter=true,FullMode=BoundedChannelFullMode.DropOldest,
        AllowSynchronousContinuations=false});
    readonly CancellationTokenSource stop=new();
    readonly Guid login=Guid.NewGuid();
    readonly string pipe;
    int sequence;
    public readonly BowEvidence Bow=new();
    public readonly FacetSync Sync=new();
    string? pendingReport;
    public void Listen(string text,long now){
        if(Sync.Feed(text,now) is string report)Interlocked.Exchange(ref pendingReport,report);
    }
    public volatile bool Connected;
    public volatile string Transport="connecting";
    long lastSent;
    public bool Sending=>Connected&&Interlocked.Read(ref lastSent)>0&&Stopwatch.GetElapsedTime(Interlocked.Read(ref lastSent)).TotalSeconds<5;
    public Task Completion {get;}
    public Telemetry(uint id,string? testPipe=null){
        pipe=testPipe??Frame.Pipe(id);
        Completion=Task.Run(Send);
    }
    public void Publish(Frame value,World? world=null,Totals? stats=null){
        value.Tag=stats.HasValue?Totals.Tag:Frame.Magic;value.Pid=Environment.ProcessId;value.Login=login;
        value.Sequence=++sequence;value.At=Stopwatch.GetTimestamp();
        if(world!=null)value.Flags|=World.Flag;
        queue.Writer.TryWrite((value,world,stats));
    }
    async Task Send(){
        var ct=stop.Token;
        byte[] bytes=new byte[Marshal.SizeOf<Frame>()+World.Limit+Marshal.SizeOf<Totals>()];
        try{
            while(!ct.IsCancellationRequested){
                try{
                    using var client=new NamedPipeClientStream(".",pipe,PipeDirection.Out,
                        PipeOptions.Asynchronous|PipeOptions.CurrentUserOnly,System.Security.Principal.TokenImpersonationLevel.Identification);
                    await client.ConnectAsync(150,ct).ConfigureAwait(false);
                    Connected=true;Transport="connected";
                    using var writeTimeout=CancellationTokenSource.CreateLinkedTokenSource(ct);
                    while(await queue.Reader.WaitToReadAsync(ct).ConfigureAwait(false)){
                        if(!queue.Reader.TryRead(out var row)||Stopwatch.GetElapsedTime(row.Data.At).TotalMilliseconds>1000)continue;
                        var report=Interlocked.Exchange(ref pendingReport,null);
                        var data=row.Data;
                        if(report!=null)data.Flags|=FacetSync.Flag;
                        MemoryMarshal.Write(bytes,in data);
                        int length=Marshal.SizeOf<Frame>();
                        if(row.Stats is {} stats){MemoryMarshal.Write(bytes.AsSpan(length),in stats);length+=Marshal.SizeOf<Totals>();}
                        if(row.Map!=null)length+=row.Map.Encode(bytes.AsSpan(length));
                        writeTimeout.CancelAfter(4000);
                        if(report==null)await client.WriteAsync(bytes.AsMemory(0,length),writeTimeout.Token).ConfigureAwait(false);
                        else{
                            int count=System.Text.Encoding.UTF8.GetByteCount(report);
                            var packet=new byte[length+4+count];
                            bytes.AsSpan(0,length).CopyTo(packet);
                            BitConverter.TryWriteBytes(packet.AsSpan(length),count);
                            System.Text.Encoding.UTF8.GetBytes(report,packet.AsSpan(length+4));
                            try{await client.WriteAsync(packet,writeTimeout.Token).ConfigureAwait(false);}
                            catch(IOException){Interlocked.CompareExchange(ref pendingReport,report,null);throw;}
                        }
                        writeTimeout.CancelAfter(Timeout.Infinite);
                        Interlocked.Exchange(ref lastSent,Stopwatch.GetTimestamp());
                    }
                    break;
                }catch(Exception e) when(!ct.IsCancellationRequested&&e is not OutOfMemoryException){
                    Transport="retry "+e.GetType().Name;
                }
                finally{Connected=false;}
                await Task.Delay(3000,ct).ConfigureAwait(false);
            }
        }catch(OperationCanceledException){}
        catch(Exception){Connected=false;} // Transport failure must never interrupt the game.
    }
    public void Dispose(){stop.Cancel();queue.Writer.TryComplete();}
}
