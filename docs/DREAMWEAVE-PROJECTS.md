# DreamWeave workbench for Soot

## What to try first

* [Dark Isle flagging](../metas/dark-isle/README.md) covers Vissidal preparation, the guardians and Dark Isle entry. [Native meta](../metas/dark-isle/MetaFiles/Dark%20Isle%20Flagging.af) · [Quest loot profile](../metas/dark-isle/LootProfiles/Dark%20Isle%20Quest.utl) · [Recorded Marketplace shortcuts and Jewel circuit](../metas/dark-isle/routes) · [Route sequence](../metas/dark-isle/routes.csv)
* Samm confirmed the Swamp Stone pickup. The expanded Yellow Jewel loop covers 52 points. The next live checks are distant corpse pickup, downtime between Virindi spawns, the guardian transitions and permanent island access. Record the checkpoint, location and last successful interaction if a leg fails.
* [Radiant Blood investigation](../metas/society) → [Initiation](../metas/society/initiation). The local run completed. The published snapshot predates some local recovery edits.
* [Nexus Crawl Solo](https://github.com/ericallen9198-eng/ACAI2-Rynth/tree/metas/nexus-crawl-solo/metas/dailies/nexus-crawl) is on a separate branch. It includes base and Drift routes.
* Virindi Rescue has local changes for stone use, hallway positioning and corpse pickup. No shared build is included here.

## Blood Mage and mule scripts

These are working character-specific sources. Review character IDs, the Duo Summon Essence ID and recharge target, profile names and local paths before porting. Dark Isle checks both character name and ID. Do not copy an entire scripts tree into a live installation.

| Project | What to review |
| --- | --- |
| [SammBloodMage](../lua/SammBloodMage) | Solo combat, drains, debuff controls, Raven Fury and Duo summoning. Its installed manifest uses global autostart. |
| [SammBloodMageSupport](../lua/SammBloodMageSupport) | Alternative combat script with fellowship drains, mule mode and allegiance Avatar support. Start manually. Use `/bm ui` and `/bm support status`. |
| [SammVitals](../tools/SammVitals) | Fellowship event reader for Support. Review the character guard and exchange directory in VitalsPlugin.cs. Build from the repo root with `dotnet build tools/SammVitals -c Release` after initializing the RynthCore submodule. |
| [SammMuleV2](../lua/SammMuleV2) | Dedicated mule leveling, healing, buff tracking, debuffs, XP and kill statistics. |

Run only one Blood Mage combat script at a time. Both register the same commands and combat hooks. Stop the global copy before starting Support. Test on one character at a time with other combat controllers disabled.

## Rynth apps and guides

[MapHunt](MAPHUNT-APP-SETUP.md) · [Marae Lassel](MARAE-FULL-GUIDE.md) · [Plateau Treasure](../metas/plateau-treasure-verified-v3) · [Combat HUD](COMBAT-UI-USAGE.md) · [Threads](THREADS-SETUP.md) · [Scrolls](SCROLLS-SETUP.md) · [Terrain Survey](../metas/terrain-survey)

Please use a topic branch for changes. Keep player data, credentials and runtime logs out of commits. Include the script version, expected behavior, observed behavior and whether checks were offline or live.
