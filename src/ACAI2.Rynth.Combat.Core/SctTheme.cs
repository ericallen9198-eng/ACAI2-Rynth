using System.Globalization;
using System.Numerics;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
namespace ACAI2.Rynth.Combat.Core;

// Presentation data only. Never supplies event parsing, commands, fonts or executable code.
public sealed class SctTheme
{
    public string Schema {get;set;}="rynth.sct.theme";
    public int Version {get;set;}=1;
    public string Name {get;set;}="Custom theme";
    public string Description {get;set;}="";
    public SctFont Font {get;set;}=new();
    public SctMotion Motion {get;set;}=new();
    public SctEffects Particles {get;set;}=new();
    public Dictionary<string,SctStyle> Events {get;set;}=[];
    public const int MaximumBytes=65536;
    public static readonly string[] Patterns=["fountain","vertical","sideways","pop_hold","spiral"];
    private static bool Text(string? s,int max)=>s!=null&&s.Length<=max&&!s.Any(char.IsControl);
    public static bool Key(string? s)=>s is {Length:>0 and <=64}&&Regex.IsMatch(s,@"^[A-Za-z0-9_-]+$",RegexOptions.CultureInvariant);
    private static void Range(float value,float min,float max,string name){if(!float.IsFinite(value)||value<min||value>max)throw new InvalidDataException("Theme "+name+" is outside "+min+"–"+max);}
    public static Vector4 Color(string hex)
    {
        string s=hex?.TrimStart('#')??"";
        if(s.Length==3)s=string.Concat(s.Select(c=>new string(c,2)));
        if(s.Length!=6||!uint.TryParse(s,NumberStyles.HexNumber,CultureInfo.InvariantCulture,out uint value))throw new InvalidDataException("Theme color must be #RRGGBB or #RGB");
        return new((value>>16)/255f,((value>>8)&255)/255f,(value&255)/255f,1);
    }
    public static SctTheme Load(string json)
    {
        if(Encoding.UTF8.GetByteCount(json)>MaximumBytes)throw new InvalidDataException("Theme exceeds 64 KiB");
        var theme=JsonSerializer.Deserialize<SctTheme>(json,new JsonSerializerOptions{PropertyNameCaseInsensitive=true,MaxDepth=12})??throw new InvalidDataException("Empty theme");
        theme.Validate();return theme;
    }
    public static SctTheme LoadFile(string path)
    {
        using var file=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete);
        byte[] data=new byte[MaximumBytes+1];int n=file.ReadAtLeast(data,data.Length,false);
        if(n>MaximumBytes)throw new InvalidDataException("Theme exceeds 64 KiB");
        return Load(new UTF8Encoding(false,true).GetString(data,0,n).TrimStart('\uFEFF'));
    }
    public static SctTheme Builtin()
    {
        using var stream=typeof(SctTheme).Assembly.GetManifestResourceStream("ACAI2.Rynth.Combat.Core.Themes.EmpyreanGold.json")??throw new InvalidDataException("Bundled theme missing");
        using var reader=new StreamReader(stream);return Load(reader.ReadToEnd());
    }
    private void Validate()
    {
        if(Schema!="rynth.sct.theme"||Version!=1||!Text(Name,64)||string.IsNullOrWhiteSpace(Name)||!Text(Description,500)||Font==null||Motion==null||Particles==null||Events==null||Events.Count is <1 or >32)
            throw new InvalidDataException("Unsupported or incomplete SCT theme");
        if(!Text(Font.Family,64)||!Text(Font.Id,64)||!Text(Font.GradientMode,24)||Font.Weight is <100 or >900)throw new InvalidDataException("Invalid theme font");
        if(Font.GradientMode is not ("solid" or "horizontal" or "vertical" or "hot_core"))throw new InvalidDataException("Unsupported theme gradient");
        Range(Font.Size,12,72,"font size");Range(Font.CritScale,1,2.5f,"critical scale");Range(Font.LetterSpacing,0,6,"letter spacing");Range(Font.StrokeWidth,0,4.5f,"outline");Range(Font.GlowStrength,0,1,"glow");Range(Font.ShadowBlur,0,24,"shadow blur");Range(Font.ShadowOffsetY,0,12,"shadow offset");Color(Font.StrokeColor);
        if(!Patterns.Contains(Motion.Pattern)||Motion.Entry is not ("pop_elastic" or "impact_slam" or "none"))throw new InvalidDataException("Unsupported theme motion");
        Range(Motion.Duration,.5f,4,"duration");Range(Motion.Speed,.2f,2,"speed");Range(Motion.Spread,0,2,"spread");Range(Motion.FadeStart,.1f,.95f,"fade start");
        if(Particles.Style is not ("off" or "elemental" or "shockwave" or "supernova" or "glow" or "embers"))throw new InvalidDataException("Unsupported particle style");
        Range(Particles.Density,0,2,"particle density");Range(Particles.Size,.25f,2,"particle size");Range(Particles.Velocity,0,2,"particle velocity");Range(Particles.Gravity,0,2,"gravity");Range(Particles.TrailLength,0,1,"trail length");Range(Particles.GlowBloom,0,1,"bloom");Range(Particles.ScreenShake,0,1,"shake");
        var known=new HashSet<string>("melee crit cleave fire frost acid lightning nether incoming incoming_crit heal mana evade".Split(' '));
        foreach(var (key,s) in Events)
        {
            if(!known.Contains(key)||s==null||!Text(s.Prefix,12)||!Text(s.Suffix,12)||!Text(s.Sublabel,48)||(s.FixedText!=null&&!Text(s.FixedText,32)))throw new InvalidDataException("Invalid theme event: "+key);
            Range(s.Scale,.4f,2.5f,"event scale");s.Primary=Color(s.PrimaryColor);s.Secondary=Color(s.SecondaryColor);s.Accent=Color(s.ParticleColor);
        }
    }
    public string? KeyFor(FloatEvent e)
    {
        if(e.Kind=="RavenFury")return null;
        if(NoticeStyle.Group(e)!=NoticeGroup.None||e.Kind is "Kill" or "Death")return null;
        if(e.Kind=="Healing")return "heal";
        if(e.Kind=="Taken")return e.Critical?"incoming_crit":"incoming";
        if(e.Kind is "Evade" or "Resist")return "evade";
        if(e.Critical||e.Kind=="Critical")return "crit";
        return e.Kind switch{"Sneak"=>"cleave","Fire"=>"fire","Cold"=>"frost","Electrical"=>"lightning","Acid"=>"acid","Nether"=>"nether","Direct" or "Slashing" or "Piercing" or "Bludgeoning" or "Physical"=>"melee",_=>null};
    }
}
public sealed class SctFont
{
    public string Id {get;set;}="cinzel";public string Family {get;set;}="Cinzel";public int Weight {get;set;}=800;
    public float Size {get;set;}=38;public float CritScale {get;set;}=1.48f;public float LetterSpacing {get;set;}=1.5f;
    public bool Italic {get;set;} public bool Uppercase {get;set;}=true;public string GradientMode {get;set;}="hot_core";
    public float StrokeWidth {get;set;}=4.5f;public string StrokeColor {get;set;}="#0A0806";public float ShadowBlur {get;set;}=12;public float ShadowOffsetY {get;set;}=3;public float GlowStrength {get;set;}=.82f;
}
public sealed class SctMotion
{
    public string Pattern {get;set;}="fountain";public string Entry {get;set;}="pop_elastic";public float Duration {get;set;}=1.45f;
    public float Speed {get;set;}=1;public float Spread {get;set;}=1;public bool AntiOverlap {get;set;}=true;public bool LaneSeparation {get;set;}=true;public float FadeStart {get;set;}=.62f;public bool ShowIcons {get;set;}=true;
}
public sealed class SctEffects
{
    public string Style {get;set;}="elemental";public float Density {get;set;}=1.15f;public float Size {get;set;}=1.05f;public float Velocity {get;set;}=1.08f;public float TrailLength {get;set;}=.65f;public float GlowBloom {get;set;}=.9f;public float Gravity {get;set;}=.45f;
    public bool CritShockwave {get;set;}=true;public bool ImpactFlash {get;set;}=true;public float ScreenShake {get;set;}=.45f;public bool ShowTargetReticle {get;set;}=true;
}
public sealed class SctStyle
{
    public bool Enabled {get;set;}=true;public string PrimaryColor {get;set;}="#FFFFFF";public string SecondaryColor {get;set;}="#C9D3E6";public string ParticleColor {get;set;}="#E2E8F5";
    public string Prefix {get;set;}="";public string Suffix {get;set;}="";public float Scale {get;set;}=1;public bool ShowSublabel {get;set;} public string Sublabel {get;set;}="";public string? FixedText {get;set;}
    [System.Text.Json.Serialization.JsonIgnore]public Vector4 Primary {get;set;}
    [System.Text.Json.Serialization.JsonIgnore]public Vector4 Secondary {get;set;}
    [System.Text.Json.Serialization.JsonIgnore]public Vector4 Accent {get;set;}
}

// Reloaded on the pump. Readers get a bounded catalog; a bad file retains its previous good theme.
public sealed class SctThemeCatalog
{
    public IReadOnlyDictionary<string,SctTheme> Themes {get;private set;}=new Dictionary<string,SctTheme>();
    public string Status {get;private set;}="";
    public void Reload(string folder)
    {
        var next=new Dictionary<string,SctTheme>(StringComparer.OrdinalIgnoreCase){["EmpyreanGold"]=SctTheme.Builtin()};int rejected=0;
        try
        {
            if(Directory.Exists(folder))foreach(string path in Directory.EnumerateFiles(folder,"*.json").Take(16))
            {
                string key=Path.GetFileNameWithoutExtension(path);
                if(!SctTheme.Key(key)||key.Equals("Classic",StringComparison.OrdinalIgnoreCase)){rejected++;continue;}
                try{if(new FileInfo(path).Length>SctTheme.MaximumBytes)throw new InvalidDataException();next[key]=SctTheme.LoadFile(path);}
                catch{rejected++;if(Themes.TryGetValue(key,out var previous))next[key]=previous;}
            }
            Status=rejected==0?"Themes ready; Cinzel requests use Rynth's existing fonts.":rejected+" invalid/reserved theme file(s); previous valid versions retained.";
        }
        catch{Status="Custom themes unavailable; using bundled themes.";}
        Themes=next;
    }
}
