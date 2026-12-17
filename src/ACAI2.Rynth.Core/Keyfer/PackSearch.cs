using System.Text.RegularExpressions;

namespace ACAI2.Rynth.Core.Keyfer;

public static class PackSearch
{
    public static string[] Terms(string text)=>Regex.Matches(text.ToLowerInvariant(),@"[\p{L}\p{N}]{2,}")
        .Select(m=>m.Value switch {
            "bows"=>"bow","wands"=>"wand","keys"=>"key","shirts"=>"shirt","helms"=>"helm",
            "axes"=>"axe","swords"=>"sword","defenders"=>"defender","adepts"=>"adept",
            "slashing"=>"slash","frost"=>"cold","electric"=>"lightning","xbow"=>"crossbow",
            "leg"=>"legendary","bt"=>"blood","str"=>"strength","coord"=>"coordination",
            "quick"=>"quickness","end"=>"endurance","wk"=>"workmanship",_=>m.Value})
        .Where(t=>!Ignore.Contains(t)).Distinct().Take(16).ToArray();
    private static readonly HashSet<string> Ignore=new(("hey hi yo what which where when how your you yours have has from got get been carry carrying carries pack packs inventory item items weapon weapons equipment favorite favourite like liked that this them the and are was were did does would could please keyfer is do any me my in on for to with nice good find an of tell about can still there show give hand it its some looking for keep eye out remember if pull pulled hold reserve").Split(' '));
    public static string Index(CarriedItem x)=>string.Join(' ',x.Name,x.Details,string.Join(' ',x.CachedSpells),x.Equipped?"equipped wearing":"").ToLowerInvariant().Replace("frost","cold").Replace("slashing","slash");
    public static bool Matches(string index,string term)=>index.Split([' ',',',';','/','-','\'',':'],StringSplitOptions.RemoveEmptyEntries).Any(w=>w==term||w==term+"s"||term=="bow"&&w=="crossbow");
}
