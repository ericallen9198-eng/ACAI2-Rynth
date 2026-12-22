# Nexus Crawl Solo for DreamWeave

**Supervised playtest.** This native RynthAi meta includes the base quest and an optional Drift fight. Run only one character on the account at a time.

## Install

1. Stop the macro. Copy [Nexus Crawl Solo.af](MetaFiles/Nexus%20Crawl%20Solo.af) into RynthAi's MetaFiles folder and [Nexus Crawl Quest Items.utl](LootProfiles/Nexus%20Crawl%20Quest%20Items.utl) into LootProfiles.
2. Use a working combat and healing profile. Cleanup loads `DWv_4_Mod25_Clean.utl`. If you use a different everyday filter, change both references in the meta before loading. Personal profiles are excluded.
3. Reload the meta from disk. Start in `Default` with working Town Network travel via `/tn`. Check the primary tie before running on Samm.

## Character behavior

| Character | After Ned gives the resonator | After the Drift summon |
| --- | --- | --- |
| Samm, matching the configured character ID | Primary Portal Recall with a Nexus arrival check | Retreat down the corridor, then return after mask pickup |
| Toe | Original outdoor route | Fight in the room |
| Other characters | Original outdoor route | Corridor retreat |

## Supervised test

At InspectionHold choose RunDrift or ContinueBase. RunDrift checks the pickup cooldown, key, resonator, health (95%), no mobs within 8, idle and no buffs due within 300 seconds. It checks again in Peace. Expect a hold if Rynth cannot verify readiness. One matching stone at the recorded position is required. Template 1008750 is checked when available. A delayed response does not trigger another use.

Toe fights in the room after summon confirmation and skips both hall routes. Watch his first attempt closely. His melee defense has not been tested against these minions here.

For Samm, watch the pull. On confirmation the meta reverses seven approach points to the corridor with combat, looting and buffing off. It checks the endpoint and looks for both Hollow Minions at least 20 m away. This tests distance, not visibility. DriftGuard warns and limits defense to range 8 if spacing or arrival cannot be verified. Intervene immediately if needed. The standard fight resumes at range 40 with buffing paused. An upgraded mask in inventory triggers the return toward the vault. Verify the vault, deposit and Ned sequence. The ordinary mask exchange remains manual.

This revision has passed offline structural checks only. Manual play confirmed the route concept, not automation. No automatic restart after death.

## Credits

Adapted from Soot's supervised Nexus Crawl Solo package. The embedded route derives from FlyingRagnar's Nexus route. See the [MIT notice](LICENSE-route.txt).
