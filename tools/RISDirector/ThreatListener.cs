using System.Diagnostics;
using System.IO.Pipes;
using System.Runtime.InteropServices;
using RynthIntelligence;

// Observation-only sessions are identified by process and never enter Advisor or Codex.
internal sealed class ThreatListener(string? testPipe=null) {
    readonly Frame[] snapshots=new Frame[8];
    public string Describe(){
        lock(snapshots)return string.Concat(snapshots.Where(f=>f.Pid>0&&Stopwatch.GetElapsedTime(f.At).TotalSeconds<2)
            .Select(f=>$"PID {f.Pid} | threats only | {IncomingFire.Describe(f.Flags)}\n"));
    }
    public Task Run(CancellationToken stop)=>Task.WhenAll(Enumerable.Range(0,snapshots.Length).Select(i=>Listen(i,stop)));
    async Task Listen(int slot,CancellationToken stop){
        byte[] buffer=new byte[Marshal.SizeOf<Frame>()];
        while(!stop.IsCancellationRequested){
            try{
                using var server=new NamedPipeServerStream(testPipe??Frame.Passive,PipeDirection.In,snapshots.Length,
                    PipeTransmissionMode.Byte,PipeOptions.Asynchronous|PipeOptions.CurrentUserOnly,512,512);
                await server.WaitForConnectionAsync(stop);
                using var idle=CancellationTokenSource.CreateLinkedTokenSource(stop);
                Frame previous=default;
                while(true){
                    idle.CancelAfter(5000);
                    await server.ReadExactlyAsync(buffer,idle.Token);
                    var f=MemoryMarshal.Read<Frame>(buffer);
                    if(f.Tag!=Frame.Magic||f.Player!=0||f.Pid<=0||f.Login==Guid.Empty||f.Sequence<=previous.Sequence||
                       (f.Flags&0xffffff)!=0||Stopwatch.GetElapsedTime(f.At).TotalMilliseconds is <0 or >2000||
                       previous.Pid!=0&&(previous.Pid!=f.Pid||previous.Login!=f.Login))break;
                    lock(snapshots)snapshots[slot]=previous=f;
                }
            }catch(Exception ex)when(ex is IOException or UnauthorizedAccessException or OperationCanceledException){}
            finally{lock(snapshots)snapshots[slot]=default;}
            if(!stop.IsCancellationRequested)await Task.Delay(300,stop);
        }
    }
}
