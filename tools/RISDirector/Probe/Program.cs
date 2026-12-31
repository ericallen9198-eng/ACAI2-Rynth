using System.Diagnostics;
using RynthIntelligence;
if(Environment.Is64BitProcess||args.Length!=1||!Guid.TryParseExact(args[0],"N",out _))return 1;
Console.WriteLine("Synthetic sender x86 "+Environment.Version);
using var p=Process.GetCurrentProcess();
foreach(var id in new[]{Frame.Samm,Frame.Toe}){
    using var tx=new Telemetry(id,"RIS.test."+args[0]+id);
    var start=Stopwatch.GetTimestamp();
    while(!tx.Connected&&Stopwatch.GetElapsedTime(start).TotalSeconds<10)await Task.Delay(10);
    if(!tx.Connected)return 2;
    Frame row=new(){Player=id,Hp=400,MaxHp=500,Cell=0x12340001,Stamina=200,MaxStamina=400,Mana=500,MaxMana=500};
    var cpu=p.TotalProcessorTime;
    start=Stopwatch.GetTimestamp();
    int count=id==Frame.Samm?1200:64;
    double[] times=new double[count];
    for(int i=0;i<count;i++){
        long at=Stopwatch.GetTimestamp();
        tx.Publish(row);
        times[i]=Stopwatch.GetElapsedTime(at).TotalMicroseconds;
        Thread.Sleep(id==Frame.Samm?1:250);
    }
    p.Refresh();
    Array.Sort(times);
    Console.WriteLine($"{Frame.Name(id)} | sent {count} | publish us p50 {times[count/2]:F2} p95 {times[(int)(.95*count)]:F2} | sender CPU {(p.TotalProcessorTime-cpu).TotalMilliseconds:F1}ms / {Stopwatch.GetElapsedTime(start).TotalSeconds:F2}s | private {p.PrivateMemorySize64/1048576.0:F1} MiB");
    tx.Dispose();await tx.Completion;
}
return 0;
