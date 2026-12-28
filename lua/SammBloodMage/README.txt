SammBloodMage for RynthLua and RynthAi with combat hooks
Stop BloodMage and SammLife if running. Move the old BloodMage folder outside
Scripts to avoid global autostart conflicts. Keep a backup of any custom settings.
Extract the SammBloodMage folder under RynthLua's Scripts folder.
Log in as Samm on DreamWeave. If needed use /lua start SammBloodMage.
Use /bm status to check both hooks. Use your normal RynthAi hunting profile.
Remove Hecatomb from native attack choices if available. RynthAi can still use
its own actions when Lua declines. Do not apply the Discord settings list.

/bm set hecatombFinisher false     disables the script's Hecatomb choice
/bm set hecatombFinisher true      restores it
/bm set hecatombTargetPct 5        tightens the target threshold to 5%
/bm ui                             opens settings

Fresh defaults assume passive Weakened Blood. Harm or Drain opens, then Bolt
with Harm fallback. Raven is off. Hecatomb costs 25% of current HP and is
offered once per tracked enemy at 8% or lower with Samm at 85% or higher.
The threshold does not guarantee a kill. No Archmage talent required.
RynthAi controls healing timing, movement, targets and casting.
