using System.Text.RegularExpressions;
using ACAI2.Protocol;
namespace ACAI2.Rynth.Core.Keyfer;

// Owner-supplied travel reference. No model call, event detection or game action.
public static class GuildTravelInfo
{
    public const string Curator="Curator info: Catacombs of Torment portal spawns at 62.31S, 65.52W in the center of the Rynthid Infested Plains. Starting encampment: 61.6S, 63.3W.";
    public static string? Answer(ChatObservation chat)
    {
        if(chat.Channel!="Allegiance"||chat.Message.Length>4000||GameChat.Parse(chat.Message)!=null||
            !Regex.IsMatch(chat.Message,@"^\s*Keyfer\b",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant)||
            !Regex.IsMatch(chat.Message,@"\bcurator\b",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant)||
            !Regex.IsMatch(chat.Message,@"\binfo\b",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant))return null;
        return Curator;
    }
}
