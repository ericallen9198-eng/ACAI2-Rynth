namespace RynthIntelligence;

internal sealed record Prize(uint Id,uint Template,string Name,bool New,int Distance);
internal sealed record EventEvidence(string Character,string Run,string Site,string Phase,long At,int Peak,string[] Enemies,
    Prize[] Candidates,uint Selected,long SelectedAt,uint Opened,long OpenAt,long DoneAt,int Crates,long CrateAt,long Xp,long Lum,string Giver="");
internal static class EventReceipt {
    public const uint WeaveCache=1002635;
    public static string Giver(string text){
        const string tail=" gives you Event Crate.";
        if(!text.EndsWith(tail,StringComparison.Ordinal)||text.Length>tail.Length+64)return "";
        var name=text[..^tail.Length];
        return name.Length>0&&char.IsLetter(name[0])&&name.All(c=>char.IsLetterOrDigit(c)||" '-’".Contains(c))?name:"";
    }
    public static bool Known(string name,uint type)=>type==WeaveCache&&name=="Weave Cache";
}
