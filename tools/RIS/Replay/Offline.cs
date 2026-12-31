using System.Text.RegularExpressions;
using RynthIntelligence;

static class Offline {
    public static string Normalize(string raw){
        var s=Regex.Replace(raw.Trim().Trim('*',' ','\\'),@"^(?:\d+\.|[-*])\s+","").Trim('*',' ');
        return s.StartsWith("World Event] ")||s.StartsWith("Allegiance Event] ")?"["+s:s;
    }
    public static void Tests(Action<bool,string> check, DateTime t){
        const string copy="1. World Event] Word is spreading of strange lights over Bluespire (39.2N, 75.3W). Roughly a minute out.";
        check(Announcements.Parse(copy,t)==null&&Announcements.Parse(Normalize(copy),t)?.Phase==Phase.Warning,"export only");
        check(Announcements.Parse(Normalize("### Event HookAPP [World Event] Gather at 1N, 2E"),t)==null,"no wrapper");
        Notice World(string s)=>Announcements.Parse("[World Event] "+s,t)!;
        check(World("Rescue the Courier at Lin (54.0S, 74.1E) - the Rats pour in!").Objective=="Rescue the Courier","new objective");
        check(World("Both warlords have fallen near Lin (54.0S, 74.1E)!").Terminal,"battle");
        check(World("Asheron's envoys at Yanshi (12.4S, 42.1E) held the field! 1 of 3 rifts survived.").Terminal,"envoys");
        var npc=World("The Drift portals over Patriarch's Valley collapse. Captain Tulmada stands victorious - speak with him for your reward.");
        check(Plan.Next(npc,new(AtSite:true,RewardVerified:true))==Step.SpeakToCaptain,"captain");
        check(Plan.Next(npc,new(ClickSent:true))==Step.VerifyClaim,"single talk");
    }
}
