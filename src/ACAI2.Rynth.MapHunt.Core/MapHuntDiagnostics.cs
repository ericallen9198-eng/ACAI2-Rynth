namespace ACAI2.Rynth.MapHunt.Core;

public sealed class MapHuntDiagnostics
{
    private const int Capacity=200;
    private const int MaxMessage=512;
    private readonly Queue<string> entries=new(Capacity);

    public void Add(string message)
    {
        if(entries.Count==Capacity)entries.Dequeue();
        if(message.Length>MaxMessage)message=message[..MaxMessage];
        entries.Enqueue($"{DateTimeOffset.UtcNow:O}  {message.Replace('\r',' ').Replace('\n',' ')}");
    }

    public string Export(string directory,string version)
    {
        Directory.CreateDirectory(directory);
        string path=Path.Combine(directory,"MapHunt-diagnostics.txt");
        string temp=path+".tmp";
        File.WriteAllLines(temp,new[]{ $"MapHunt {version} diagnostics (UTC)", $"Exported {DateTimeOffset.UtcNow:O}", "" }.Concat(entries));
        File.Move(temp,path,true);
        return path;
    }
}
