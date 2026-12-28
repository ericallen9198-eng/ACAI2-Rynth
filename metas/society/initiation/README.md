# Radiant Blood Initiation

Start Radiant Blood Initiation from Town Network after completing the Radiant Blood investigation on that character. This is a one-time society choice. Starting it authorizes automated shard submission to Ayesha. Run Samm or Toe individually. Use the character's working combat profile and start any chosen combat Lua independently. Keep Outdoor Hunt off. No gear checks, portal ties or Lua startup are included.

The [walkthrough](https://acportalstorm.com/wiki/Radiant_Blood_Initiation) describes level 180, a one-hour shard lifetime and a one-time initiation on Levistras. DreamWeave behavior remains unverified. The one-hour cache of Ayesha's protection is a local retry heuristic, not a measured duration.

| Segment | Approach | Expected evidence |
| --- | --- | --- |
| 01 | Town Network to Zaikhal | Arrival near recorded drop |
| 02 | Ayesha around 12.8N 0.7E | Exact NPC name and protection message. South approach is estimated. |
| 03 | Town Network to Sawato | Arrival near recorded drop |
| 04 | Corrupted Catacombs around 23.9S 54.1E | Arrival inside dungeon |
| 05 | Slimy Key | New inventory handle or previously confirmed key |
| 06 | Locked Door | Key applied to nearby named door, open physics state required |
| 07 | Pedestal | New Corrupted Mana Shard handle |
| 01–02 | Return via Town Network | Give tracked shard. Welcome or initiation writ confirms completion. |

FlyingRagnar MIT source is in source/. The Zaikhal approach comes from Investigating the Societies. The Sawato and dungeon routes come from Eldrytch Web Initiation. Only MetaFiles/Radiant Blood Initiation.af belongs in RynthAi. Never install the archived alternative society scripts with this meta.

## Verification and recovery

Node build.cjs regenerates the file. Check.ps1 takes its path. The native parser and structural tests passed offline for both actor IDs, rejection of mismatched identities, dialogue patterns, submission guards, route counts, portals and recovery branches. Live testing is outstanding on both characters. Test low buffs, travel cap and restoration, crowded approaches, missed protection chat, absent key, already-open door, delayed unlock, death before and after each pickup, busy replies, interrupted submission and MapHunt handoff. No boss or corpse step is expected.

One recovery is allowed. If the tracked shard remains, prioritize return. A previously submitted missing shard without proof is unresolved, never a successful completion. Exit restores the saved travel range when still capped and loads MapHunt App. Manual stops can leave a five-yard cap. Check the RBI_ variables for the current character. The meta does not join a different society or initiate the other character.
