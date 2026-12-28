# Dark Isle Flagging — DreamWeave supervised trial

## Running the package

Install only MetaFiles/Dark Isle Flagging.af and LootProfiles/Dark Isle Quest.utl in the matching RynthAi folders. Start one character at a time, Samm or Toe, with ordinary combat enabled, Outdoor Hunt off and a working combat setup. Start SammBloodMageSupport separately if needed. Select Dark Isle Flagging, enable Meta, then Start. Town Network is recommended. The meta can use /tn to reposition. No portal ties, lifestone changes, vendoring, public chat commands, character switching or MapHunt chaining.

Have a Stamped Marketplace Gem available in your main pack for each trip. The requirement is checked again at Town Network for both shortcuts. When missing, the local prompt remains active and the meta continues when the gem is detected. Inventory checks use Rynth's direct inventory view. Move an item to the main pack if a check cannot see it. Carry supplies for combat, buffing and Town Network recall. The reference walkthrough lists level 130 for Gateway and 150 for Dark Isle. DreamWeave requirements and prior flags have not been confirmed.

## Sequence

1. Vissidal preparation. Checks Pyreal Bar, Swamp Stone, Yellow Jewel and Sezzherei's Lair. Existing materials count. Mote farming is skipped by default. Bring one Pyreal Bar in your main pack. If absent after the other three materials, the meta waits in Town Network and continues automatically when the bar appears. Only an explicit /vt setmetastate FarmMotes while this meta is running at BarSupply opts into the original hazardous Metos route. Samm encountered an acid pit there and that route remains uncorrected. The automatic paths cover Freehold for Mosswarts, the Ayan area for Virindi and the Caul for Fallen. Mote combinations need two separate item handles per combine. Supply a completed Pyreal Bar if stacks prevent combining. The quest loot profile is deliberately narrow.
2. Gateway to the Deep. Shuthoth in Ayan, Watcher Token, Aerlinthe, Devastated Watcher, the temple and four Gatekeepers. Collect Radiant, Dazzling and Brilliant shards in sequence. The Flame and Water Guardians are revisited after patrols. Their portal destinations confirm progression. Bur Lizk is between the two islands. The Watery Token goes to the Watcher of the Deep.
3. Dark Isle. Speak to Lanaith, travel to Vissidal, enter Deep Mukkir Nest, loot the guardian key, open the Locked Gate, defeat the Dark Crystal Spire and use Gateway. The final check records landing in the expected geographic area. Confirm permanent access in game. A local completion marker is not a server flag.

## DreamWeave links

- Nav-20261228-144514.nav starts in Marketplace, takes Abandoned Mine and Singularity Caul, and ends 7.5 yards from the first hunt point.
- Nav-20261228-144755.nav starts in Marketplace, takes Abandoned Mine and Aerlinthe Island Portal, and ends 3.6 yards from the first beach point.

The recorded landblocks are 01F5, 01C9 and respectively 0904 or BAE8. Portal steps are separate one-way navigation segments. Each shortcut checks position and landblock. Neither route uses Caul Recall, the Bore, a D note or Candeth. See routes.csv for route order and approach coordinates in EW, NS, Z format. The recorded nav files are embedded in the meta as segments and do not need to be loaded separately.

## Scope and recovery

The default run is for first-time flagging. Checkpoints use per-character DIF_ variables. The script can resume selected confirmed milestones including Gatekeepers, Watery Token, Vissidal and Lanaith. It does not read every prior server flag or reconstruct arbitrary progress. Retries rearm via same-state transitions and persistent timers. One recovery pass is available. Supply prompts intentionally wait. Repeated patrols while searching for drops can take time.

Transit disables RynthAi combat and looting without issuing a Peace command. The five-yard travel cap remains as a fallback for shorter-range travel. Farm patrols and required fights enable combat. Freehold enables combat and loot at waypoint 145 and patrols points 150–196 in both directions until Swamp Stone enters inventory. Mixed spawns may include other enemies. Independent Lua actions and pets are outside this control. Verify on the next live run. Hunt and exit restore the saved value if still capped. A manual interruption can leave the cap and quest loot profile active. Normal exit clears quest navigation, turns Meta off, leaves combat available and looting off, and requests DWv_4_Mod25_Clean.utl. Confirm settings before returning to ordinary hunting.

## Verification

Offline tests on the installed RynthAi plugin checked actor binding, rule parsing, all 101 navigation segments, 33 portal nodes, both custom routes, gem wait and resume, old item filtering, landing checks, retry structure, range restoration, standalone exit and the one-rule loot profile. Observed user travel verifies the two shortcut destinations only. Both characters still need supervised trials. Watch especially for terrain and jump timing, NPC interactions, inventory recognition, kills credited to summons, gate timing, recovery after death and final portal access. Ensure named monsters and crystals are attackable in the active profile.

Adapted locally from [Almar's Dark Isle Flagging](https://almarsguides.com/Computer/Games/AsheronsCall/Decal/Metas/DarkIsleFlag/). Original DarkIsleFlagging.met SHA-256 2426DFBFC546B84AF947C0DEC6A27FFA015F54B692BDA64286CB421BE69C8F26. Reference walkthroughs [Gateway to the Deep](https://acportalstorm.com/wiki/Gateway_to_the_Deep) and [Dark Isle Flagging](https://acportalstorm.com/wiki/Dark_Isle_Flagging) describe another server.

To rebuild locally with the reference .met, run Check.ps1 on it to create a .met.af beside it. Run node build.cjs with the path to that .met.af, then run Check.ps1 against the generated .af using PowerShell 7. The source .met is not installed.



Swamp Stone and Yellow Jewel patrols cap attack distance at 30 yards and raise maximum corpse approach to at least 60 yards. The Jewel route supports local restart within 50 yards of its 26 anchors. Check both routes live for distant corpse approaches and pickup. Test normal pickup, recovery and restart with custom ranges. Manual interruption can leave temporary settings until Default runs again. Independent scripts and pets can engage beyond the cap.


Yellow Jewel uses a continuous four-leg circuit with 52 points. ACE World 0.9.296 places three Profatrix and eleven mixed forest generators within 30 horizontal yards of the waypoints. Live spawns vary. Terrain sampled from local client_cell_1.dat at one meter intervals. Check for scenery obstructions, respawns and corpse approaches live. Verify a restart on the old path joins locally and each leg proceeds forward until pickup.
