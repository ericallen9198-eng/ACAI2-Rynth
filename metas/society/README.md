# Investigating the Societies — Radiant Blood

Samm completed this investigation on DreamWeave. Toe has passed offline checks only. Use one character at a time. It investigates Radiant Blood and returns the book to Jondor. It never joins a society, switches allegiance or speaks to Ayesha. [Radiant Blood Initiation](initiation/README.md) is the next quest.

## Walkthrough and route order

The [Investigating the Societies walkthrough](https://acportalstorm.com/wiki/Investigating_the_Societies) supplies the objective order, dialogue and rounded NPC locations. Coordinates below use north/south first. The [route index](route-index.csv) records source filenames, measured endpoints, walkthrough comparisons, point counts and portal chains. The [numbered fragments](routes) are references. Only the six Radiant Blood legs are embedded in the executable meta.

| Leg | Destination | Recorded end | What advances the run |
| --- | --- | --- | --- |
| 01 | Town Network → Zaikhal → Jondor Torgren | 13.644N 0.671E | Jondor's quest dialogue |
| 02 | Graveyard bunker → Jawaq ibn Janath | 65.269S 42.344W | Jawaq's assignment |
| 03 | Blight Revenant Pit | 65.550S 42.193W | A new Blight Lictor's Head in inventory |
| 04 | Pit → Jawaq | 65.269S 42.342W | A new Radiant Blood Letter of Introduction |
| 05 | Town Network → Ayan Baqur → Vierana du Canamorra | 60.013S 87.781W | A new Tenets of the Radiant Blood |
| 06 | Town Network → Zaikhal → Jondor | 13.644N 0.671E | Jondor returns the book or acknowledges copying it |

The bunker arrival check between 01 and 02 is at 65.379S 43.968W. The pit is measured from the source path. The walkthrough places it south of Jawaq without an exact coordinate. Leg 05 retains the recorded travel chain through Zaikhal, Sharvale, Halls of Metos and the Surface Portal. The last leg intentionally reuses 01. A second book submission can cost the character the book, so the script marks the offer before sending it. Only an explicit busy refusal permits a second offer. Review an ambiguous book exchange in chat before another run.

The other branches have numbered reference paths only. These are alternatives, not a continuous walk after 06.

* 07–11 cover Eldrytch Web. Start at Jawaq, visit Kousu, reach the rat, open the chest with the key and return the scepter to Kousu. Start 11 in Town Network for Qurakh. Return the Canon via 01.
* 12–15 cover Celestial Hand. Start at Kousu, reach Candrus, hunt eight spirits and report back. Start 15 in Town Network for Joku. Return the Principles via 01.

## Installation

Copy the investigation .af from MetaFiles and .utl from LootProfiles into their matching RynthAi folders. Start from Town Network. For the separate one-time society choice, see [Initiation](initiation/README.md). It passed offline tests only. Both metas are bound to the original character IDs. Keep any combat Lua independent.

## Rynth compatibility

* FlyingRagnar provided 14 navigation fragments in this quest folder. All used the same nav0 label. The builder assigns separate numbers and supplies a new state machine. No compiled Decal meta or Decal plugin is used.
* The archived RecallGraveyard.nav ends with spell 4128. The local RynthAi source maps the friendly name in an rcl node to 4213, which conflicts with its own spell database. Compare [ACE SpellId](https://github.com/ACEmulator/ACE/blob/master/Source/ACE.Entity/Enum/SpellId.cs) and the supplied .nav. The meta targets the player with 4128, checks the landing and never changes a portal tie.
* Navigation points are EW NS Z. Rynth expression distances expect NS|EW|Z. The builder converts them separately. The source portal rows repeat the final destination as the first position. The adapted rows use the preceding approach point and preserve the portal target coordinates, class and name.
* Samm enters Magic stance without testing his equipment, selecting a weapon or starting DailyGearCheck. Toe alone uses the local DailyGearCheck.lua for Mirrorglass Orb and Blunt Bow. Rynth combat and looting still depend on the active character profile.
* Start with ordinary combat settings, Outdoor Hunt disabled and the regular loot profile DWv_4_Mod25_Clean.utl available. The meta uses the local /tn command, Town Network landing cell 00070145, RynthAi and the installed /mt commands. It requests a full rebuff below 15 minutes. It loads a head-only loot profile. Completion and exhausted recovery restore the usual loot profile, load the character's named settings and hand off to MapHunt App. This is not an exact restoration of arbitrary custom settings.
* Inventory comparisons use object handles recorded at entry. Keep quest items in direct inventory. Recovery keeps the baseline and prioritizes the new book, letter or head. A single recovery pass is allowed. The character never automatically resubmits a book with uncertain status.
* The walkthrough lists a 13-day repeat. No DreamWeave timer flag has been established. This draft is a standalone trial, with cooldown dialogue handling and no scheduler registration. Do not assume an old book proves eligibility or readiness.

## Files and validation

The unchanged user-supplied archive (kept locally) is the project reference for [FlyingRagnar's collection](https://github.com/FlyingRagnar/asherons-call-metas). Its SHA-256 is 2AEA0C5B95BB86786DF703393F268386024817AB490C19C29A7912F3D7291ED1. The extracted files come from quests/InvestigatingTheSocieties/navs and utilities/navs. See [MIT license](source/LICENSE). Do not install the entire reference collection.

Run these commands from this directory with Node and PowerShell 7 on the toolkit computer.

```powershell
node build.cjs
$meta = (Get-ChildItem .\MetaFiles\*.af).FullName
& .\Check.ps1 $meta
```

The project also passed the workspace Test-Meta.ps1 parser check. Offline checks cover the graph, numeric endpoints, route joins, portal names, old versus new inventory handles, Samm's weapon bypass and the book guard. The local plugin parsed 52 states, 168 rules, 152 transitions and 310 nav nodes across 12 segments. They do not simulate server responses or movement.

For a supervised run, the two payload files are under MetaFiles and LootProfiles. The existing Toe helper is not bundled. Record the first unverified step and IRB_Error if a run fails. Do not add this draft to an unattended chain yet.

| Live test | Regression checks |
| --- | --- |
| Eligibility and startup | Confirm DreamWeave dialogue, quest flag and rebuff behavior with old items present. |
| Travel | Check /tn, forge casting and landing, each portal exit, NPC reach, interruptions and displaced endpoints. |
| Hunt | Confirm the profile targets Blight Lictor and opens the correct corpse. Check respawn, missing loot and death before and after pickup. |
| Exchange | Verify the letter, book and final acknowledgement. Test busy replies and interrupted gives. |
| Recovery | Verify the correct remaining objective after death, profile restoration and a single MapHunt handoff. |

Installed on December 28. Samm's single-spell lookup returned 0 while the full spellbook listed 4128 among 937 entries. The revised preflight passed. Samm reached Zaikhal at 13.482N 0.720E while navigation still targeted the Town Network approach. The shared meta now starts a separate route after each of six portal landings within 35 yards of the recorded exit. This change passed offline checks. Samm crossed into Zaikhal, received Jondor's acknowledgement and recalled successfully. Combat delayed leg 02 until the old 190-second timeout, eight seconds after progress at waypoint 22. Legs 02 and 04 now allow 600 seconds. Travel caps Monster Range at five yards, preserving shorter settings. Route 03, recovery, exit and restart restore a saved larger range if the cap remains in effect. Manual stops can leave the cap active until restart. Offline checks cover those transitions with simulated settings. Samm subsequently completed the investigation. The log confirmed head pickup, letter exchange, return of the Tenets by Jondor and MapHunt handoff. Exact range restoration and interrupted recovery remain unverified.
Before acquiring the book, Jondor’s original offer OR his manifesto reminder advances to Graveyard Recall. The reminder alone never verifies a book exchange. Check.cs tests both alternatives and rejects a different speaker and cooldown dialogue.
