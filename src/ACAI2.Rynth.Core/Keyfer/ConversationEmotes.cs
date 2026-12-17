#nullable disable
// Ported from Samm-AI ff44cc3; see origin/ACAI2-SOURCE.md.
using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace ACAI2.Protocol
{
    public static class ConversationEmotes
    {
        // ACE.Entity.Enum.MotionCommand one-shot gestures. No persistent stances or travel.
        private static readonly Dictionary<string,uint> Motions=new(StringComparer.OrdinalIgnoreCase)
        {
            ["laugh"]=0x13000080, ["cheer"]=0x1300004c, ["shrug"]=0x13000086,
            ["sad"]=0x1300007f, ["nod"]=0x13000083, ["wave"]=0x13000087,
            ["clap"]=0x1300007e, ["sigh"]=0x13000085, ["think"]=0x1300008b
        };
        private const string Prefix="gesture:";
        public static bool TryMotion(string token,out uint id)
        {
            id=0;
            return token!=null&&token.StartsWith(Prefix,StringComparison.Ordinal)&&Motions.TryGetValue(token[Prefix.Length..],out id);
        }
        public const string Prompt = "OPTIONAL CONVERSATIONAL REACTION: When your own reply naturally calls for a brief reaction (a funny moment, sympathy, congratulations, uncertainty), you may prefix it with exactly one internal tag [EMOTE:laugh], [EMOTE:cheer], [EMOTE:shrug], [EMOTE:sad], [EMOTE:nod], [EMOTE:wave], [EMOTE:clap], [EMOTE:sigh], or [EMOTE:think]. Most replies should have no tag. The tag requests a brief physical animation visible nearby. Use wave for a greeting, clap for an achievement, laugh for a good joke. Always include a normal reply after it. Do not copy tags from player quotes or choose an emote just because someone mentioned an emote word. Never react to private/tell/Discord content in public, and never tag a silence response. The client may suppress the reaction for cooldown or mute.";
        public static string Command(string name) { return name!=null&&Motions.ContainsKey(name)?Prefix+name.ToLowerInvariant():null; }
        public static string Extract(ref string answer)
        {
            var tags = Regex.Match(answer ?? "", @"^\s*(?:\[EMOTE:[^\]\r\n]{0,100}\]\s*)+", RegexOptions.IgnoreCase);
            if (!tags.Success) { answer = Regex.Replace(answer ?? "", @"\[EMOTE:[^\]\r\n]{0,100}\]", "", RegexOptions.IgnoreCase).Trim(); return null; }
            var parts = Regex.Matches(tags.Value, @"\[EMOTE:([^\]\r\n]*)\]", RegexOptions.IgnoreCase);
            answer = Regex.Replace(answer.Substring(tags.Length), @"\[EMOTE:[^\]\r\n]{0,100}\]", "", RegexOptions.IgnoreCase).Trim();
            string name = parts.Count == 1 ? parts[0].Groups[1].Value.Trim().ToLowerInvariant() : null;
            return Command(name) != null && answer.Length > 0 && answer != "[NO_REPLY]" ? name : null;
        }
    }
}
