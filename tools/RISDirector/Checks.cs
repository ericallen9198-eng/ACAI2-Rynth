using System.Diagnostics;
using System.IO.Pipes;
using System.Runtime.InteropServices;
using RynthIntelligence;

static class Checks {
    public static async Task Run(){
        using var limit=new CancellationTokenSource(20000);
        var ct=limit.Token;
        void Verify(bool ok,string name){
            if(!ok)throw new InvalidOperationException(name);
            Console.WriteLine("PASS "+name);
        }
        var frame=new Frame{Tag=Frame.Magic,Player=Frame.Samm,Pid=Environment.ProcessId,Login=Guid.NewGuid(),Sequence=1,MaxHp=500};
        Verify(Marshal.SizeOf<Frame>()==84&&frame.Valid(Frame.Samm,1),"wire layout");
        Verify(!frame.Valid(Frame.Toe,1)&&!frame.Valid(Frame.Samm,2000)&&!frame.Valid(Frame.Samm,-1),"identity and age");
        var name="RIS.check."+Guid.NewGuid().ToString("N");
        var server=new StreamState(Frame.Samm);
        var read=server.Receive(name,ct);
        using(var raw=new NamedPipeClientStream(".",name,PipeDirection.Out,PipeOptions.Asynchronous)){
            await raw.ConnectAsync(ct);
            byte[] data=new byte[84];
            frame.At=Stopwatch.GetTimestamp();
            MemoryMarshal.Write(data,in frame);
            await raw.WriteAsync(data.AsMemory(0,20),ct);
            await raw.WriteAsync(data.AsMemory(20),ct);
            await raw.WriteAsync(data,ct);
            await read.WaitAsync(ct);
            Verify(server.Count==1,"fragmented delivery and duplicate rejection");
        }
        using var tx=new Telemetry(Frame.Samm,name);
        for(int i=0;i<10000;i++)tx.Publish(frame);
        for(int round=0;round<2;round++){
            using var session=CancellationTokenSource.CreateLinkedTokenSource(ct);
            var stream=new StreamState(Frame.Samm);
            read=stream.Receive(name,session.Token);
            while(!tx.Connected)await Task.Delay(20,ct);
            frame.Hp=410+round;
            tx.Publish(frame);
            while(!stream.Describe(false).Contains("HP "+frame.Hp+"/500"))await Task.Delay(20,ct);
            Verify(stream.Count<=2,round==0?"bounded backlog while offline":"reconnect after server loss");
            await Task.Delay(2100,ct);
            Verify(stream.Describe(false).Contains("stale"),"mark silent sender stale");
            session.Cancel();
            try{await read;}catch(OperationCanceledException){}
            Verify(stream.Describe(false).Contains("waiting"),"clear live status");
            tx.Publish(frame);
            while(tx.Connected)await Task.Delay(20,ct);
        }
        tx.Dispose();await tx.Completion.WaitAsync(ct);
        Verify(!tx.Connected,"stop reconnect worker");
    }
}
