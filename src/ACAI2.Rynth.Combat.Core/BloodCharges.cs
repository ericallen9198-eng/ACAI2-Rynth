using System.Text.RegularExpressions;
namespace ACAI2.Rynth.Combat.Core;

public sealed record BloodChargeView(int? Charges,int? Bonus,double ObservedAt)
{
    public static BloodChargeView Unknown=new(null,null,0);
}
public sealed class BloodCharges
{
    private static readonly Regex Gain=new(@"^(?:You gain a blood charge\.|Your blood charge reaches its peak!) \((?<n>[0-5])/5 charges, \+(?<bonus>\d{1,3})% Life Magic damage\)(?: Your next Martyr's Hecatomb or Curse of Raven Fury will EXSANGUINATE\.)?$",RegexOptions.CultureInvariant);
    private static readonly Regex Release=new(@"^You EXSANGUINATE, spending your full pool of 5 blood charges for \+\d{1,3}% damage on this cast\. Your pool settles at (?<n>[0-5])/5 charges; an exsanguinating cast gains no charge\.$",RegexOptions.CultureInvariant);
    public BloodChargeView View {get;private set;}=BloodChargeView.Unknown;
    public bool Observe(string text,double now)
    {
        var m=Gain.Match(text);if(m.Success){View=new(int.Parse(m.Groups["n"].Value),int.Parse(m.Groups["bonus"].Value),now);return true;}
        m=Release.Match(text);if(!m.Success)return false;
        View=new(int.Parse(m.Groups["n"].Value),null,now);return true;
    }
    public void Reset()=>View=BloodChargeView.Unknown;
}
