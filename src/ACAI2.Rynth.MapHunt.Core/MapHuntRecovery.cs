namespace ACAI2.Rynth.MapHunt.Core;

// One observed death in the current, owned session. Native Rynth owns the trip and the loot.
internal sealed class MapHuntRecovery
{
    private enum Stage { Waiting, Status, Request, Travelling, Looting, Done, Failed }
    private Stage stage;
    private double afterRespawn, deadline, replyUntil, settledAt;
    public bool StoppedOnDeath { get; private set; }
    public bool RestartIssued { get; private set; }
    public string? Failure { get; private set; }

    public void Observe(string line, double now)
    {
        if(line=="[RynthAi] You died — macro stopped (Stop Macro On Death is on).")
            StoppedOnDeath=true;
        else if(line.Contains("You do not need to recover your corpse",StringComparison.OrdinalIgnoreCase)||
            line.StartsWith("[RynthAi] Own corpse: recovered everything",StringComparison.Ordinal)||
            line.StartsWith("[RynthAi] Own corpse: there was nothing",StringComparison.Ordinal)||
            line.StartsWith("[RynthAi] Own corpse: already recovered",StringComparison.Ordinal)||
            line.StartsWith("[RynthAi] Own corpse: nothing dropped",StringComparison.Ordinal)||
            (stage is Stage.Status or Stage.Request && line.StartsWith("[RynthAi] Your corpse is at ",StringComparison.Ordinal)&&
                (line.EndsWith(", nothing dropped.",StringComparison.Ordinal)||line.EndsWith(", recovered.",StringComparison.Ordinal))))
        {
            stage=Stage.Done;
            settledAt=now+2;
        }
        else if(line.StartsWith("[RynthAi] Own corpse: travelling back to ",StringComparison.Ordinal))
            stage=Stage.Travelling;
        else if(line.StartsWith("[RynthAi] Own corpse: recovering ",StringComparison.Ordinal)||
            (line.StartsWith("[RynthAi] Own corpse: travel back ended:",StringComparison.Ordinal)&&line.Contains("in loot range; recovering it",StringComparison.Ordinal)))
            stage=Stage.Looting;
        else if(stage==Stage.Status&&line.StartsWith("[RynthAi] Recover My Corpse:",StringComparison.Ordinal))
        {
            if(line.Contains("; travel: off.",StringComparison.Ordinal))stage=Stage.Request;
            else if(line.Contains("; travel: ",StringComparison.Ordinal))stage=Stage.Travelling;
        }
        else if(line.StartsWith("[RynthAi] Own corpse: travel back ended:",StringComparison.Ordinal)||
            line.StartsWith("[RynthAi] Own corpse: you died indoors",StringComparison.Ordinal)||
            line.StartsWith("[RynthAi] Own corpse: no death remembered",StringComparison.Ordinal)||
            line.StartsWith("[RynthAi] Own corpse: this engine can't",StringComparison.Ordinal)||
            line.EndsWith("Take them by hand.",StringComparison.Ordinal))
        {
            if(line.Contains("you died again",StringComparison.Ordinal))return;
            Fail(line);
        }
    }

    public bool Advance(IMapHuntBot bot,double now,bool nativeTravelBusy)
    {
        if(Failure!=null)return false;
        if(afterRespawn==0){afterRespawn=now+8;deadline=now+930;}
        if(now>=deadline){Fail("Corpse recovery was not confirmed. Check your corpse, then press Start / Resume.");return false;}
        if(stage==Stage.Status&&now>=replyUntil){Fail("RynthAi did not confirm its corpse travel status.");return false;}
        if(now<afterRespawn)return false;
        if(!bot.Running)
        {
            if(!StoppedOnDeath){Fail("RynthAi stopped during recovery. Check your corpse, then press Start / Resume.");return false;}
            if(!RestartIssued)
            {
                RestartIssued=true;
                bot.Command("/ra start");
                afterRespawn=now+2;
                return false;
            }
            Fail("RynthAi did not restart. Check your corpse, then press Start / Resume.");
            return false;
        }
        if(nativeTravelBusy)return false;
        if(stage==Stage.Done)return now>=settledAt;
        if(stage==Stage.Waiting)
        {
            stage=Stage.Status;
            replyUntil=now+8;
            bot.Command("/ra owncorpse status");
        }
        else if(stage==Stage.Request)
        {
            stage=Stage.Travelling;
            bot.Command("/ra owncorpse go");
        }
        return false;
    }

    private void Fail(string reason)
    {
        stage=Stage.Failed;
        Failure=reason;
    }
}
