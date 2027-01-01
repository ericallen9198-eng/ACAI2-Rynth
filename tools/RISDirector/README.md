# RIS Director 1.12 and RIS 0.16.0

This companion takes read-only DreamWeave telemetry from the existing RIS plugin. Reload the plugin and expand /ris to see the pipe connection. Existing RIS event features remain separate. The bridge never sends commands to the game. The Director makes external requests only when launched with --advisor. See [overnight review and roadmap](ROADMAP.md) for local summaries and review criteria.

## Rook tactical advisor

The optional x64 advisor reads the same local snapshots as --world. It cannot steer the client, use items, cast, send chat or change an in-game setting. With the advisor running, double-click Rook-Advisor.cmd in C:\Games\RISDirector for a live console. The viewer polls locally every three seconds. Closing it does not pause requests.

    C:\Games\RISDirector\RISDirector.exe --advice
    C:\Games\RISDirector\RISDirector.exe --pause-ai
    C:\Games\RISDirector\RISDirector.exe --resume-ai

Start the companion with the following command after a reboot. Only one instance runs per Windows session. If a local-only instance is already running, close just that Director first. No client reload is needed.

    Start-Process -WindowStyle Hidden C:\Games\RISDirector\RISDirector.exe -ArgumentList '--advisor'

Provide OPENAI_API_KEY through the Windows user environment. Never put a key in this repository. The pause flag survives restarts and prevents new requests. An already submitted request may still incur usage. A timeout, HTTP failure or unusable reply suspends automatic calls until the process restarts. --resume-ai only clears the pause flag.

### What goes to OpenAI

The Director requests a short assessment via GPT-5.6 Luna Chat Completions with store=false and no tools. Snapshot input is built from a fixed set of numbers, booleans and a local style hint. It includes percentages for health, stamina and mana, HP change, a peak and current count of nearby attackable candidates, nearest distance, pet count, presence of own mule and Avatar, event flags, sample duration and whether coverage was partial. Character and object names, IDs, exact coordinates, inventory, chat and raw logs stay out. The caster and archer style hints reflect normal Samm and Toe builds and do not verify gear or facet. No model text enters the game. The advisor cannot verify account credit eligibility. Review provider usage separately.

### When it runs

A snapshot requires fresh vitals and world data and at least eight seconds of local observation. The lookback covers at most 30 seconds. Live review requires low or falling health, frequent bow evades or pressured event resources. Stable groups alone are routine. The last reviewed signal is suppressed while unchanged, with a 30-minute minimum between reviews of that signal per character in the running Director. Travel, death and portal transitions block review. A reply is discarded when the session, zone epoch, signal or event flags no longer match, HP changes by more than 15 points, or the data is stale. Replies shown after 30 seconds or on context change are labeled past snapshots. The latest accepted reply is held only in RAM and cleared on disconnect or reset.

### Local usage safeguards

Both characters share 720 attempts per UTC day and one minute between attempts. Reserve before sending, including unsuccessful requests. Limit each reply to 140 completion tokens. A USD 1.50 estimated daily threshold blocks subsequent requests, not a guaranteed billing ceiling. The launch estimate uses $0.20 per million input tokens and $1.20 per million completion tokens. Rates and account terms may change. See [model documentation](https://developers.openai.com/api/docs/models/gpt-5.6-luna). Cached rates are not deducted. Only usage returned in a parsed response is counted. Other applications such as Keyfer and their spending limits remain independent.

%LOCALAPPDATA%\RISDirector contains a single rolling usage.json with day, counts, token totals, estimate and last reservation time, an empty lock file and the optional paused flag. The briefings subdirectory stores local aggregates and short retrospective suggestions. Live responses stay in memory. Keep runtime files outside Git. Use --test for synthetic checks without contacting OpenAI. Copy Rook-Advisor.cmd beside published files for the viewer.

## Run without AI

From PowerShell, start once per Windows session under the same account as the client. There is no startup task or service. Starting twice leaves the first instance running.

    Start-Process -WindowStyle Hidden C:\Games\RISDirector\RISDirector.exe
    C:\Games\RISDirector\RISDirector.exe --status

End RISDirector.exe in Task Manager to stop. The sender automatically retries. To roll back the game plugin restore the saved 0.8.0 DLL and reload. Director status only shows a live session while the plugin is connected and recent. An offline character shows waiting. Idle refers to RIS activity flags only.

## Scope and resource limits

The game thread samples valid vitals and local pose every 250 ms at most. The latest 84-byte frame replaces an unsent one. A background writer connects to the local, same-user, session- and character-specific named pipe. The client only writes. Status is a separate local output pipe. This is local diagnostic data available to other programs under the same Windows account, not an authenticated control channel.

Each login has a random ID, process ID, and increasing sequence. A stale, malformed, wrong-character, or out-of-order frame ends that connection. Status marks silence stale after two seconds. Five seconds without a complete frame disconnects the reader. Unloading or logging out cancels the writer. The Director holds the latest world snapshot, latest frame and a rolling 4096 timing samples per character. No chat, player labels, inventory contents, credentials or permanent history.

## World observation

    C:\Games\RISDirector\RISDirector.exe --world

Use --status for counts and the closest kept example of each type. The optional extension on the existing stream follows an 84-byte frame with bit 64 set. It contains a 24-byte header and up to 72 rows of 76 bytes. When rolling back, revert the plugin first. An older plugin works with this Director.

The scanner uses cached RynthCore IDs and properties. No selection, appraisal, movement or targeting. It skips self, inventory, equipped objects and corpses. Range is an approximate 3D distance at inspection time, up to 96 game yards. Outdoor coordinates cross landblocks. Interior positions must share the block. No line of sight check. The nearest retained rows per completed sweep are capped at 20 attackable mob candidates, 10 players, 8 portals and 10 possible event objects. Players have object ID and position without names. Attackable includes some pets. Event names are hints and need verification. Levels may be unknown (zero). Labels are 40 ASCII bytes.

A sweep starts at most every two seconds when connected. The scanner checks its 750 microsecond target every 16 IDs, up to 384 IDs per tick and eight ticks per sweep. This is a soft budget. Check examined versus total for partial coverage. Unscanned IDs might be missed repeatedly. Shown versus matches reflects category caps. Scan and peak slice are elapsed microseconds on the plugin pump, excluding transport. Scans span multiple ticks and rows may be older than the displayed time since publication. The Director hides the world after five seconds or on transition. Local summaries include partial monster hit counts. Received counts begin with the first frame of each connection.

## Creature classification and memory

Reload the plugin after installing the Director. Until reload the previous sender supplies only four categories. All new classification applies exclusively to read-only observations. No change to combat priorities. A reload clears event arming.

RIS checks the exact character-specific mule name before trusting the player flag. The label distinguishes a name match from a name plus cached PetOwner (instance ID property 44). Conflicts are uncertain. Pet IDs separate our other pets from other owners' pets. Remaining player flags are anonymous and may include server-specific companions. A player flag alone cannot establish that a human is present. NPCs and attackable creatures are candidates. An unknown owner is never proof of hostility. The additional slots are one own mule, three other mules, four own and four other pets, eight NPC candidates, one Avatar and three uncertain objects.

Director memory keeps up to 256 tracks and 64 changes per connection in RAM. Entries expire after 60 seconds without sightings. The detailed view shows the latest 12 changes and movement since the preceding close-in-time sighting. Two complete uncapped misses mark an object out of view. That does not prove a kill. Reconnection, zone jumps over 48 yards and portal transitions reset tracking. Known levels for an object expire after 60 seconds. Same-name WCID matches give labeled estimates when recent levels agree. No appraisal or model calls.

## Reproduce

On Windows use the pinned repository SDK and installed RynthCore shared assemblies. Publish RIS with .NET 10 x86 from tools/RIS. Run the following from tools/RISDirector with x64 .NET 10 and the optional x86 .NET 9 test runtime and .NET 9 SDK installed. Keep Probe separate from the deployed folder.

    dotnet publish -c Release
    $app = '.\bin\Release\net10.0-windows\win-x64\publish\RISDirector.exe'
    & $app --test
    Push-Location Probe
    dotnet build -c Release -p:NuGetAudit=false --source .
    Pop-Location
    $key = [guid]::NewGuid().ToString('N')
    $p = Start-Process $app -ArgumentList '--bench',$key -NoNewWindow -PassThru
    & "${env:ProgramFiles(x86)}\dotnet\dotnet.exe" '.\Probe\bin\Release\net9.0-windows\Probe.dll' $key
    $p.WaitForExit()

The probe uses separate random pipes and synthetic vitals. The same sender source runs under x86 .NET 9 in the test and under the game's x86 .NET 10 runtime in production. Stopwatch timestamps measure one-way handoff from publication through frame read, including scheduling. They exclude time waiting for a game tick and connection startup.

The 1.2 probe runs 200 messages at 75 ms requested spacing per synthetic character. The second pass includes a full 72-object extension every eighth message. No host property queries run in the probe.

| Synthetic pass | Received | Median ms | p95 ms | p99 ms | Max ms |
|---|---:|---:|---:|---:|---:|
| Vitals | 200/200 | 0.092 | 0.182 | 0.365 | 2.274 |
| Vitals and 25 full sweeps | 200/200 | 0.073 | 0.181 | 0.317 | 5.130 |

These short tests include startup effects. Measure live scan cost separately.

## DreamWeave tactics
Run RISDirector.exe --knowledge locally. The optional advisor adds curated tactical instructions and bounded Blood Mage preferences to anonymous counts. No chat, raw profile, names of players or route samples are submitted. No extra API calls. Saved settings are preferences. Live facet, charges, damage credit and reward timers are unknown. To override conditional defaults, set RIS_SAMM_FACET to blood or war, or RIS_TOE_FACET to bow or rogue in the Director process environment at launch. Rogue uses generic survival guidance until its skills are verified.

## Shared DreamWeave Codex
Run ./Refresh-Codex.ps1 -Python <python3 executable> before publishing. Python 3.10+ standard library compiles public planner JSON and wiki tables into DreamWeave.sqlite. Refresh explicitly after balance patches, then republish. No web access in Director lookups. Local reports and the generated database are excluded from Git. Tests expect the compiled catalog. Windows supplies winsqlite3. Read queries only. This schema is available to other local readers, with no automatic Keyfer integration.

From C:\Games\RISDirector run these PowerShell commands.

    .\RISDirector.exe --codex
    .\RISDirector.exe --codex facets
    .\RISDirector.exe --codex sources
    .\RISDirector.exe --codex Blood Mage
    .\RISDirector.exe --codex Exsanguinate
    .\RISDirector.exe --codex Samm 4
    .\RISDirector.exe --codex preview Samm
    .\RISDirector.exe --import-facet Toe C:\path\paired.txt

Supply a clean /facet report and the /abilities report for its active slot through the Points line in one UTF-8 file. One character per file. Reports do not switch builds or read chat. Each import updates that slot plus the last reported slot. Import again when switching back. Slot-specific stats are observations that can change with gear or buffs. Limits lines are transient. Advisor prompts contain selected rank and numeric facts only. No live facet or ownership inference. Missing catalog or report falls back to conditional advice. A reported cap takes precedence over a generic planner example. No API request is made by the CLI lookups.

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

## Rook console and live orders

Launch Rook.cmd next to ConsoleOrders/ containing the published x64 exe, dll, deps.json and runtimeconfig.json. Install the matching RIS plugin and DailyTimers.lua. Reload plugins before sending orders. The background telemetry pipe remains read only. The console writes a separate local per-character request with a 15-second lifetime and a per-login token. RIS accepts only daily, society and cancel. Local files are trusted like other Rynth settings.

* Toe do dailies or Samm do dailies checks a fixed four-job list. Nexus and Rescue Solo contain Drift. Lugian Assault Drift and Bloodstone Factory Drift contain the full base and Drift routes. The order checks once and rescans at handoff, attempts each eligible job at most once, and replaces the current nav. It does not restore patrol or wait for future cooldowns.
* Toe do society or Samm do society requests the RB batch separately after a fresh radiantbloodmember flag. The batch checks individual tasks. Its handoff does not establish task completion.
* runs Toe shows latest status, recent outcomes and repeated issues. cancel Toe releases supervision and prevents further launches. Use Rynth controls for the active meta.
* Exact do commands without a name use the preview character. Draft edits, skips, event and fallback preferences are preview-only. Other phrasing like Toe run all dailies only previews.
* timers Toe reads the last local snapshot. The order requests /myquests via DailyTimers on its own. Only fresh matching receipts count toward Drift wins. Confirmed runs update bounded local timing estimates. Damage and route progress inform supervision. See FIELD-NOTES.md for the two scoped recovery actions. Reload or disconnect clears the active queue.

First live validation should check macro enable, route replacement, handoff, server receipt and the next launch. Do not assume a successful offline replay proves game control.

## 64-bit location evaluator

Use status in Rook or --status on the resident Director. Terrain is sampled once per second on a separate worker. During movement it can be one cell behind the latest frame. No new client messages. The x64 build references the locally installed RynthCore.Geometry.dll in the RynthCore Headless directory. Do not commit game data, executables or assemblies. RIS_GAME_DIR can override the game data directory. Run --map-test on this PC to replay actual Nexus and Rescue coordinates.

An indoor sample checks floor height, raised sides and 12 possible directions with the local walker. A match is evidence about the static map, never a guarantee a door is open or the server will accept movement. Outdoors and unmatched or airborne positions do not use the indoor pit classifier. Only the current map geometry is kept in the evaluator, with transient motion history. The separate base telemetry memory is unchanged.

The evaluator reads the local order state and a bounded tail of this client's RynthAi diagnostics for active quest stages. It discards raw lines. Normal movement, advancing waypoints, a new cell or objective cancel the current stall hypothesis. Allow active recovery, hazard avoidance, normal combat, door retries and planned jumps to resolve. The evaluator cannot send game commands. An unresolved travel pause after 90 seconds may be considered during a budgeted review. Only the generic issue, durations, health percentage, count of candidate lanes and existing anonymous statistics are included. No cell identifiers, coordinates, chat, names or log lines. Responses are hypotheses and never executable. See [field observations](FIELD-NOTES.md).
