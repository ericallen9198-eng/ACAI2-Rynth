# RIS 0.17.1 | Independent world event observation

Installed for Samm and Toe on DreamWeave. A reload or logout clears the travel request. The plugin starts as an observer.

- /ris shows the HUD. The plus button exposes Arm next event.
- /ris defend arms travel and defense for one new supported world event. Use this for the trial.
- /ris join requests defense for a recent supported event. Joining late can miss the initial enemy list and pre-event baseline.
- /ris arm waits for one new supported world warning, rally or start on this character. Travel starts without another prompt. Do this before the announcement.
- /ris go requests the current supported notice up to three minutes old, including progress. An unsupported or completed notice cannot dispatch.
- /ris cancel disarms or ends the trip and requests a stop for RIS walking. /rnav stop can stop a walk directly. A recall or portal already accepted by the server may still complete.
- /ris hide only hides the HUD.

The listener requires an anchored event tag and matching known town and coordinates, or the special Captain Tulmada announcement. Multiple destinations, allegiance formats and ambiguous invitations stay advisory. Live chat type and receipt of the server tag still need confirmation. RIS never uses raw message text as a command.

## Local read-only telemetry

Expand /ris to see the Director connection. See [RIS Director](../RISDirector/README.md) for --world, classification, memory, setup, privacy, limits and benchmarks.

## Allegiance Avatar observer

Automatic listening begins on reload. A recognized Gones allegiance call or Avatar allegiance event starts up to 45 minutes of observation. Use /ris avatar to start directly, /ris avatar off to stop and mute for this login, and /ris avatar auto to enable listening again. Expand the Avatar header to see counts. A crate receipt cue shortens the remaining window to 90 seconds.

A pending world arm clears on start. An active world trip takes precedence, so cancel that trip first if needed. Re-arm world travel yourself afterward. The observer cannot stop separate macros from recovering after death. Manage those separately during the trial.

Look for [RIS Avatar] in the normal Rynth log. Counts reflect observed casts, fellowship changes, death and transit evidence, and candidate objects, including pre-existing crates. Same-block returns can be ambiguous. No inventory interaction, commands, outgoing chat, or API calls. Per observation the observer keeps up to 32 queued cues, 256 object IDs, 100 unique cast labels and 160 detail lines plus a closing summary. Object queries run every two seconds while active and alive.

## Operation

RIS records a descriptive macro label, pauses a running RynthAi macro, uses /tn when outside the local area, enables RynthNav portal routing with /rnav portals on in Town Network and dispatches /rnav go with formatted coordinates. This setting can remain enabled. RynthNav handles pathfinding and local avoidance using your settings. The embedded Town Network walks and portal scan are advisory. For Tulmada the destination is the Valley landing at 58.5N, 10.3W. Travel-only ends there. In /ris defend or /ris join, RIS approaches the recorded rim, tries a forward running jump at 354 degrees (1000 ms estimated, two attempts maximum), verifies the lower landblock and elevation, and moves to the observed hold beside Tulmada. The 8-yard guard is independent of enemy spell or bow range. Only nearby Drifted enemies qualify. Outdoor Hunt stays suspended. A matching victory starts up to 90 seconds of interaction with Captain Tulmada on the floor, including his battle template. Only a Fiber handoff or his personal thanks counts as payout. Crates stay closed. A previously running outdoor macro gets a return trip to its captured position and a restart on arrival. Hunt restart requires positive Outdoor Hunt status. No arbitrary dungeon reentry or meta checkpoint reconstruction.

Routes/Tulmada.csv contains only relative time and unique sampled positions from Samm's supervised descent. The manual trip and payout were observed. The automated jump and Toe's route still need a live trial.

Position within eight yards counts as arrival. A trip has a three-minute limit, one recall retry and one short-walk retry. A death during travel resets routing after respawn. Travel-only mode hands off at arrival. Defense can route back after death or drift, up to four returns during a 20-minute trial. An existing RynthNav walk blocks departure. RIS stops Outdoor Hunt before starting the local macro. It temporarily disables navigation, meta execution and looting, then restores tracked settings on exit where possible. Check settings after a disconnect. Restart the previous activity yourself. RynthNav portal routing may stay enabled.

## Reading the C# during an event

The game sends chat through OnChatWindowText. The plugin queues notices for the next update. Observe recognizes the event site and starts a Trial, which holds the state for this event. A matching end announcement stops defense even when enemies remain.

Every four seconds Field.Boundary sorts nonattackable wisp positions by angle around the announcement. It looks for at least four markers at similar distances without a large angular gap. It estimates a safe circle inside their connecting chords and subtracts three yards, with a two-yard minimum and an 18-yard maximum. A missing ring gives a 12-yard fallback or retains a smaller prior limit. This is an estimate around the announced point. A displaced or irregular ring can fool it. Outside the limit RIS suspends attacks and waits half a second before correcting position.

    var picked=t.Field.Pick(enemies,t.Locked,who.Name=="Toe"?28:22);

The conditional expression chooses Toe's 28-yard range or Samm's 22 yards. Pick also checks how far the mob is from the event center. It skips mobs seen during the warning, prefers the announced families and higher levels, and gives the current target a bonus to reduce switching. No candidate means combat stays off. The native target lock is a preference. Other plugins and area spells may still affect unrelated mobs.

A positive damage line matching the chosen name is evidence. Only the server knows participation. RewardWatch compares nearby objects against earlier sightings for 90 seconds after the end. Newly seen can also mean newly in radar. Armed defense can request a unique matching shared object after victory. The verified Weave Cache uses WCID 1002635. Crates stay sealed.

A useful later API project would compare sanitized event summaries for missed families, boundary detection and recurring reward template IDs. All current decisions run locally.

## Validation

Run dotnet run --project Replay -c Release from tools/RIS, optionally adding -- and a local Discord text or JSON export path. Export normalization runs offline only. Build with dotnet publish RIS.csproj -c Release using the repository SDK and installed PluginShared. The session-local notice history holds 64 items. RIS writes travel transitions to RynthCore's ordinary log. No private chat export, external model, background capture or Keyfer dependency.

The supplied sample yielded 12 warnings, 14 starts, two rallies and 13 completions. Offline tests exercise routing decisions and do not send commands to a game client. See the included RynthCore and RynthSuite licenses.

## Official mark

Brand/Rook.png is the original transparent Rook logo. Rook24.rgba is its 24 x 24 straight-alpha HUD rendition, embedded in the DLL. The teal shades and chess battlements identify Rook across the suite.

## Automatic facet sync
On a verified DreamWeave login, enter /facet and /abilities within two minutes, in either order. Wait for each reply. Repeat after changing builds. RIS reads matching reports for up to 15 seconds after each typed command. It never sends commands or switches facets. A numbered active slot is required. Facet reports update the skill list and can reuse the previous slot snapshot. A complete ability report with its Points footer replaces ranks after catalog validation. The PK slot is excluded. The expanded HUD shows queue status. RISDirector.exe --status shows the last import result for this connection. Use --codex Samm or --codex Toe to inspect saved data. Queued data is transient and delivery is best effort, so repeat both commands after a disconnected import. Deploy Director first. No report-specific API calls.

## Situational advice
Read only. With Toe in missile stance the existing frame carries quantized facing plus counts for up to 12 recognized attack results within 30 seconds. A different target name or leaving missile mode resets the sample. These are chat observations, not guaranteed individual arrow counts. No combat text or target name is sent by this feature. Rear candidates use a 120-degree rear sector to 40 yards. They do not identify confirmed shooters. Protect the rear before tuning speed. Start around 50% and consider one 5 percentage point increase after at least 3 evades among 8–12 outcomes. Wait for a fresh sample before repeating. Lower only on known low missile defense. Quiver owns fletching. No slider writes or combat control.
Use --advice for live bow hints and --codex preview Toe or --codex preview Samm for illustrative situations. Samm's selected facts depend on recovery, allies, pets, ring and ranged conditions. No changes to request limits.

## Incoming physical hits
Every DreamWeave character. RIS uses 0x01B2 for physical hits with positive damage and 0x01B4 for incoming evades. Names remain local. A complete recent scan without mob overflow must show a unique matching hostile. RIS checks the current position against the poses bracketing the hit, within the 120 degree rear sector and at least 10 horizontal yards away, within 40 yards overall. The HUD and --advice show likely rear fire for up to four seconds, clearing earlier after turning or losing the source. Direction and missile use are estimates. The protocol supplies neither projectile identity nor source bearing. Unknown attackers never establish bearing. Existing arrow accuracy logic stays independent. No new API call path or movement controls.

## Threat HUD
Yellow indicates a rear candidate named Hurler, Archer or Thrower by suffix. Orange indicates an evaded rear physical attack. Red indicates a damaging rear physical hit and takes priority. Hit and evade attribution requires a unique name match, so multiple identical mobs can leave direction unknown. Spell damage, drains and resists use separate four-second indicators based on incoming combat text regardless of orientation. Beneficial casts and general enchantment messages are excluded.
Samm and Toe retain their regular profiles. Other DreamWeave characters have a local threat HUD and an alert-only pipe (up to eight simultaneous extra sessions, identified by PID). They send no world list, vitals, character names or chat and do not enter the API advisor or event controller. Use /ris show or /ris hide.

The optional cumulative counter extension supports [Director briefings](../RISDirector/ROADMAP.md). Update the Director first. The previous plugin continues to supply basic frames to the new Director.

## Independent observation

World event announcements start observation for Samm or Toe regardless of arming. Cancelling automation releases control and preserves the observation until logout, plugin reload, a new site, the 25-minute limit or two minutes after a terminal message. A direct crate receipt shortens the remaining window to 20 seconds. The observer issues no use, movement, targeting or combat commands. Normal armed defense keeps its separate claim logic.

Near the announced site, sample attackable names and peak count and compare world objects before and after completion. Selection and container opening are separate signals. A successful UseDone lacks an object ID. Treat selection plus completion plus an inventory increase within eight seconds as likely only. A unique matching name from a direct Event Crate receipt is stronger. Last XP and luminance lines are contextual. Avoid inferring server participation or attribution from them alone.

Use events Toe or events Samm in a new Rook.cmd console. Each character has a replaceable observation and up to 16 recent summaries in the Director orders folder. No raw chat. Recognized here compares nearby candidates with the verified example and that character's earlier direct receipt associations. New associations do not authorize clicks. This learning path is for supported world events, separate from the allegiance avatar observer.

## Hosting Books on site

Use /ris defend before the announcement. At the first travel decision, a player on the recorded valley floor within 20 yards of the hold or beside a verified Captain in the valley skips the entire approach. RIS anchors defense at the player's position, suppresses route retries and skips returning to an earlier hunt. It still uses the normal Captain-safe targeting and victory checks. Look for “Tulmada on site” in the log. A player who leaves the area or dies during stationary defense is released. Ordinary travel from elsewhere still uses the valley route.

The client logs telemetry state transitions and retries sender failures. Verify the loaded version on login, then check the live Director status. A fresh order heartbeat alone does not prove telemetry reception.
