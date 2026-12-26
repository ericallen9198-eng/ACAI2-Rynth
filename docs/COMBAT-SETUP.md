# ACAI2 Combat v0.1.13 — standalone Rynth plugin

A separate read-only combat meter and floating text app. Requires managed CoreCLR
RynthCore API 92+ and the engine's matching ImGui bindings. It does not need
Keyfer, Bridge, RynthAi, Threads, Decal, VTank, UtilityBelt or an AI service.
It never casts, attacks, moves your character, changes power/height, operates a
vendor/bank or renders debuff icons. Settings and data are separate from Threads.

## Install

1. Close the game and RynthCore. Extract the entire Windows ZIP into its own
   folder, such as `C:\Games\ACAI2-Combat`. Keep its dependency DLLs together.
2. Reopen RynthCore. In Plugins, add `ACAI2.Rynth.Combat.Plugin.dll` and enable
   it. Do not register the dependency DLLs as plugins. Launch the game.
3. Click the **sword icon** in the Rynth toolbar for Combat Setup. `/acai2combat`
   shows the meter and `/acai2combat setup` opens Setup. Its Preview button shows
   synthetic effects for 30 seconds without changing real statistics.
4. To avoid duplicate floating numbers, enter `/rv plates numbers off`.
   Keep floating XP/Luminance with `/rv plates gains on`. These commands
   leave Rynth's nameplates and debuff icons enabled. The app does not change
   Rynth settings automatically. Restore either with the command ending in `on`.

## v0.1.12 — Empyrean Gold and theme scrolling

Open Combat Setup with the **sword icon**, then select **Floating theme →
Empyrean Gold**. Classic remains the default for existing profiles. All DLLs in
this full ZIP belong together; close the game before replacing program files and
keep your existing `%LOCALAPPDATA%/ACAI2-Combat` settings/history.

The supplied SCT theme contributes its gold/elemental palette, hot-core gradients,
outlines, letter spacing, larger criticals, elemental trails, shards, nether wisps,
lightning arcs, flashes and shockwave rings. **Theme scrolling** selects Fountain,
Vertical, Sideways, Pop and hold, Spiral, or the theme's default. Healing stays
centered above the existing anchor; incoming and outgoing numbers keep their lanes.
The native parser, damage accounting, class/skill notices and toolbar remain in use.

- **Critical overlay shake** is optional and defaults off. It moves the text layer.
- **Subdued effects** removes decorative particles/flash/shake. Floating text can
  still be disabled with its existing toggle.
- Existing font-size, quiet-hit, critical-emphasis, duration and anchor controls
  continue to scale the theme. Classic lettering/color controls apply to Classic
  and notices that are not mapped by the theme.
- Theme JSON can disable an event's presentation; combat totals still count it.
- The `mana` style is retained as theme data; no unverified mana/stamina parser is
  imported. Resist and sneak labels remain accurate even when sharing an imported style.

The checked SDK exposes the engine's font atlas, not safe custom font registration.
**Cinzel is not bundled or loaded**: family/weight/font-override requests use the
larger Rynth font. Italic, letter spacing, palette and gradients are applied to its
geometry. Shadows/glows use bounded overlay approximations rather than a postprocess
blur. Decorative impact markers are screen effects, not world-target tracking.

### Add or edit a theme

1. Open `%LOCALAPPDATA%/ACAI2-Combat` in Explorer and create a `Themes` folder.
2. Copy `Themes/EmpyreanGold.json` from this ZIP into that folder. Edit its colors,
   supported motion or effects, or save a new copy such as `Ocean.json` with a new
   JSON `name`. Filenames use letters, numbers, underscores or hyphens.
3. Click **Reload themes** in Setup, then select the theme. An invalid edit keeps
   the previous loaded version and shows an error summary. Missing themes use Classic.

Files are limited to 64 KiB, 16 custom files and bounded effect settings. There is
no per-frame disk polling. A selection is saved per character; the theme files are
shared by this app. To restore the bundled Gold, remove its custom override and reload.

Local commands: `/acai2combat theme EmpyreanGold`, `/acai2combat theme Classic`,
and `/acai2combat reload-themes`.

`SCT-THEMES-PREVIEW.html` is an offline synthetic reference for scrolling/palette.
In game, use **Preview effects** for 30 seconds; preview never changes real totals.
See `COMBAT-SCT-REVIEW.md` for the original ZIP's compatibility findings and port details.

## v0.1.7 open notices and grouped scaling

Floating vuln/Imperil and Kinetic Ready notices no longer have solid backings.
They keep their block lettering, thin dark glyph outlines and individual colors.
Debuffs arrive with a short colored slash and a quickly fading underline;
Kinetic Ready uses electric edge accents, then settles to a smaller **READY** cue.
The meter's own background is unchanged.

Setup has just three notification sliders: **Buffs scale**, **Debuffs scale** and
**Skills scale**, each 0.5–2.0 (1.0 = original size). Each scales its lettering,
number/caption and graphics together. Beneficial Ward/class status cues use Buffs;
vuln/Imperil use Debuffs; Kinetic ready/release/fade, Second Wind, Dirty Fighting
and other class/weapon-skill cues use Skills. Shield-block notices are Skills.
Regular damage, crits, acid/poison damage and healing retain their existing controls.
A Kinetic-associated hit number follows Skills because it is part of that cue.
Large group notices are fitted to the available lane to avoid clipping.

The three values save per character, including alongside existing colors, mode,
position and lock settings. Older profiles default to neutral 1.0 group scales;
Apply impact layout does not reset these values. Preview includes the group
classification. COMBAT-PREVIEW.html includes the same three size controls for
review; browser transforms demonstrate size, not the live collision layout.
`notice-scales.svg` compares actual shared glyph/accent geometry at 65%, 100% and
135%. No new font installation, rendering context, combat action or parser totals
are involved. ParserVersion remains 0.1.6 for this appearance-only update.

Build on Windows from the repository root with `scripts/Publish-Combat.ps1`.
The compiled standalone files and HTML/SVG reviews are in `artifacts/combat-managed`.
Close the game/Core before replacing installed plugin files. The live-game
background, antialiasing and overlapping events still need the client's check.

## v0.1.6 meter modes, pack DPS and combat cues

Setup → **Display mode** selects **Normal**, **Compact** or **Ultra-compact**.
Normal keeps the statistics and Details in a tighter 310px layout, with a smaller
header and less row spacing. Compact shows just the styled DPS digits in a small
HUD. Ultra-compact draws transparent digits on the existing floating-text layer.
Locked ultra digits create no input window/widget and do not capture clicks.
Unlocking reuses the existing meter's window ID as a transparent drag target;
there is no second window system, renderer or ImGui context.

Commands: `/acai2combat normal`, `compact`, `ultra`, `lock`, `unlock`, `setup`.
`lock`/`unlock` control ultra digits. Normal/Compact use the existing meter lock.
Each character keeps mode, digit position/size, lock, colors, layout and the pack
idle cutoff. Existing profiles default to Normal with ultra click-through locked;
no saved appearance is reset. Ultra position is saved separately from the meter.

All three modes display the **same per-pack outgoing DPS**, not the old rolling
60-second outgoing rate. A pack starts on observed attacks/damage/evades/resists/
blocks and ends after **4 seconds without combat activity** by default (Setup:
Pack idle cutoff, 2–12 seconds). DPS is outgoing damage divided by the observed
first-to-last combat-event span, minimum 1 second. It changes with combat events,
then holds the final value through the idle tail and until the next pack resets
it. Damage includes direct attacks, procs, summons and reflection once each.
Healing/status messages cannot start or prolong a pack. Pausing/portaling ends a
pack. This is an observation heuristic: packs connected by continuous damage or
attacks remain one pack. Pack state is session-only, not a new persistent log.
Normal's detailed totals still use the selected Session/Thread scope; incoming
in/s remains the 60-second rolling rate. Run average DPS remains in Details.

The live **Reckless ON/OFF** indicator only responds to your outgoing tagged
physical hits. A tag sets ON; four seconds without a tag shows OFF. OFF describes
recent evidence, not a server skill-toggle query. Incoming Reckless is no longer
counted/displayed as a class module, including incoming big-hit markers. Legacy
fields are readable but not reinterpreted or displayed. Outgoing tagged percent,
average/high/low remain in Details. The stated skill range is 10–90% power.
A guarded read-only retail x86 sampler reports the **requested power setting**
from the latest pre-hit sample no more than 500ms old. It does not report the
instantaneous charging animation, change power, call combat methods or depend on
UtilityBelt. Missing/stale/unsupported reads show **power unavailable**.

Kinetic readiness, release and expiry are separate lifecycle notices. The main
readout counts **releases**, not all three messages as procs. Details shows the
separate counts. Repeated ready states and identical release/expiry callbacks
within 250ms are suppressed; a new ready transition permits the next release.
The **KINETIC READY** cue has matching block lettering and electric accents.
A release decorates the first following observed direct weapon hit within 1.5s
with its real damage, replacing that hit's ordinary number. Poison, pets and
spell hits cannot claim it; cleave hits are not summed or counted again. This is
a next-hit correlation, not a server attack-ID guarantee. An unmatched release
shows one amount-free cue. Original damage and critical statistics stay intact.

All supported floating labels now use uppercase block lettering. Healing gets
brighter halos/motes, poison stronger wisps, and acid a local mist/drip effect
behind its numbers. Colors and Subdued controls remain per-character. Preview
includes the Kinetic ready/release styles without changing real statistics.

The parser retains one mutually exclusive route for each recognized line. It
never globally drops equal damage/evade/healing text: separate real events can
have identical wording in the same batch. Quest-completion announcements are not
combat kills. Periodic nether damage is tracked separately from physical and
direct spell attempts. A repeated upstream combat callback without a unique ID
cannot always be distinguished from a genuine equal hit; no broad rate limit
silently deletes real damage. New run records carry ParserVersion 0.1.6; old run
aggregates cannot be retroactively corrected.

## v0.1.5 custom combat lettering

Custom combat lettering is enabled by default, including for older profiles.
Original vector digits and uppercase display labels avoid enlarging a small font
atlas. Critical hits in both directions use larger numbers, short captions, a
brief size punch and longer visible angular brackets/shards. Landed vuln/imperil
notices use matching lettering over dark, cut-corner backings in their elemental
colors. The meter gains matching DPS digits and an accented header; detailed
statistics keep the engine font for readability. Healing halos/motes and quiet
acid/poison accents remain. No external font installation or engine patch needed.

For the intended spacing, open `/acai2combat setup`, click **Apply impact layout**,
then **Preview effects**. This explicit preset sets Font size 23, Lane gap 185,
Arc inward 45, Overlap 0, Duration 2.2, Critical emphasis 1.5, Quiet hit size .8
and Quiet hit opacity .8. It keeps colors, anchor and meter position. Existing
settings are otherwise preserved. **Custom combat lettering** can be turned off.
The fixed screen anchor still needs manual positioning for your camera.

Measured text boxes stay out of the center lane and avoid each other. Criticals,
heals and landed debuffs receive priority when busy; a crowded screen may omit
lower-priority visual events. The actual statistics still include every parsed
hit. Decorative particles may extend beyond the text boxes. Repetitions use ×N
on the caption; the displayed hit amount is never summed or altered.

The ZIP includes **COMBAT-PREVIEW.html**: double-click it for a 1156 × 754 review
with arrival/hold/drift states. Use 100% browser zoom. Its digits, display labels,
backplates and crit bursts come from the same C# geometry used by the plugin;
it is a synthetic layout illustration, not an in-game screenshot. Engine
antialiasing, camera placement, overlapping events and the meter's native detail
font still need live-game review. `combat-design.svg` is the static vector sample.
The exporter source is `tools/ACAI2.Combat.DesignPreview`.

## v0.1.4 floating text redesign

Incoming stays left, outgoing right, and healing rises above the center anchor.
Regular hits are quiet; crits use a large number with a smaller CRIT caption,
angular impact brackets and brief shards outside the lettering. Incoming crits
use coral danger accents; acid/poison crits keep their elemental colors. Healing
uses a thin halo and rising side motes. Vuln/imperil labels retain elemental colors.
Subdued effects disables decoration; existing size, color and emphasis controls
and saved settings remain available.

Text uses engine-supplied fonts, rounded pixel positions, integer outline offsets
and one fill pass, removing the previous fractional duplicate bold fill. This
reduces a source of blur; the engine's baked font resolution and selected font
size still affect sharpness. No engine font atlas is modified. The concept images
are style references, not a pixel-exact promise or screenshots of this build.
Use Setup → Preview effects to check both directions and healing without changing
statistics. Live rendering still needs verification in your game.

## v0.1.2 big hits and Reckless module

Details → Thread runs → select a run → Big hits opens saved snapshots. Its
outgoing Reckless summary is shown with that run. Version 0.1.6 no longer displays
or accumulates incoming Reckless. Older aggregates remain labeled.

Details → Big hits keeps the **24 largest incoming hit snapshots** for the session
and each tracked Thread. Default minimum is 100 reported damage; adjust Big hit
minimum in Setup. Killing-blow notices always qualify for ranking and remain in
the separate bounded death history even if they fall outside the top 24.

Each snapshot records time, attacker, damage, physical/spell/unknown delivery,
element, named spell when present, critical markers and effect
context. A matched preceding hit is upgraded to lethal by name/damage within one
second; the evidence explicitly describes that correlation. Unmatched killing
blows stay unclassified rather than entering the physical or magic denominator.
The overall peak includes server death-blow numbers, including legacy records,
without blindly adding a killing blow to already-counted damage.

The context comes from native player-enchantment samples about every 100ms and
confirmed enchantment changes. Only samples/events at or before the hit may be
used. Samples older than 500ms, missing/truncated registry data, observation gaps,
layer-ambiguous changes and unconfirmed cast changes are labeled unknown/uncertain.
Snapshot age, unclassified custom spell IDs and uncertainty are visible. A recent
sample describes last observed client state, not a guarantee of exact server-tick
state. Retail Imperil/vuln IDs come from embedded reference metadata, requiring no
RynthAi plugin or identification actions. Native expiration is used; no duration
is invented from a spell's nominal base duration. Rynth still owns debuff icons.

The current Reckless indicator and outgoing detail summary are described above.
Old summaries cannot recover missing low values or at-hit effects; legacy totals
remain labeled. Incoming Reckless is no longer a class readout.

Big-hit context persists with tracked Thread records, with the existing five-second
save and logout flush. Session-only hits outside a tracked Thread remain in memory
unless exported, as before. No ordinary combat transcript or full enchantment
history is written. Old death names can be interpreted from the preserved text;
historical debuff states remain unknown. Damage is the server-reported hit amount,
not an invented pre-armor/pre-Ward value; ward absorption stays separate.

## v0.1.1 display and defense changes

Incoming damage/effects scroll left; outgoing attacks/procs scroll right. Healing
rises above the center anchor, with a Healing height slider to position it over
your character's head. This remains a fixed screen anchor, not world tracking.
Quiet hit size/opacity soften normal hits. Critical emphasis enlarges every
recognized critical kind, including procs, summons and healing when the server
explicitly marks it critical. Crits get a bright pulse/starburst/ring; heals use
spiraling green-gold motes and a halo. Turn Subdued effects off to see this art.

Incoming landed vulns use short names: LIGHT VULN (purple), FROST VULN (blue),
ACID VULN (green), FIRE VULN (orange), NETHER VULN (violet), physical vuln labels,
and IMPERIL (warm amber). Colors are editable. These are event notifications,
not a second debuff-icon/duration tracker. Expirations, resisted/surpassed casts
and quoted player chat do not create landed-effect notifications. Refreshes may
appear and count as an application notice. Effects are not invented damage hits.

Explicit spell evidence is classified before physical-looking body-hit text.
Unknown incoming delivery remains in total damage taken but is excluded from
physical and spell defense denominators. Physical still combines melee/missile;
weapon attacks with elemental damage are not automatically assumed to be spells.
Incoming generic spell resists cannot always identify whether a damage or debuff
spell was resisted, so rates describe the supported observed outcomes. Ambiguous
incoming damage has its own detail counter rather than biasing either rate.

Old saved run aggregates cannot be re-parsed because ordinary chat is not retained.
They are preserved and labeled as earlier-parser totals. Use New session for a
clean session sample; the next new Thread starts a clean run under the new parser.

## Automatic meter modules

Acid, poison, sneak, summons, thorns, Runic Ward, Second Wind, shield blocks and
kinetic events appear as their supported messages are observed. No class setup
is needed. Setup offers per-module overrides and an Auto button to undo an override.
Discovery indicates evidence from this observation period, not inspection of your
character's trained skills. Sneak percentage is sneak hits / landed direct physical
hits, including zero-damage landed hits; magic, pets, poison, acid and reflections
are excluded. A module can be enabled manually before its first observed event.

The meter now shows per-pack outgoing DPS (see above); incoming damage/second uses the last 60 seconds,
with a denominator ramping from the first damage event to 60 seconds. Totals and
Thread summaries persist independently of that moving rate. Physical defense
combines melee and missile because chat does not consistently identify them.
Evade = evades / (landed physical hits + evades). Resist = resists / (landed magic
hits + resists). Blocks are separate. Average hits include zero-damage landed hits.

Second Wind is counted as a proc, without guessing its unstated heal amount.
Periodic healing has an unspecified source; it is not relabeled Bloodlust or
Aetheria without source evidence. Ward absorption is not healing. Unsupported
messages are ignored rather than assigned invented damage or class mechanics.

## Floating text and art

Colored numbers have adjustable black outlines, bold weight, size, intensity and
alpha. Acid scatters droplets; poison trails wisps; heals produce rising crosses
and rings; crits burst with rays. Identical same-kind hits within 0.6 seconds coalesce visually as `380 ×3`,
including across targets. Their individual value is not replaced by a summed
number; different amounts, directions, delivery types and critical status stay
separate. Actual damage totals retain every hit. The event queue is bounded to keep busy
fights readable. Subdued mode removes decorative art; floating text can be disabled
without hiding the meter. No debuff icons duplicate RynthVision.

Advanced controls include inward arc, lane gap, overlap, rise, lifetime, screen
anchor and per-kind hue-wheel/alpha controls. The first build uses the engine's
font with size/bold controls, not an external font loader or a second font atlas.
Position/lock, palette and module overrides save per server and character.

**Anchor limitation:** this release uses an adjustable fixed screen anchor.
Reliable camera-follow needs a supported frame-cell/projection API; the plugin
does not guess world coordinates. Place the anchor above your usual character
position. Preview mode is labeled and never enters real totals or saved runs.

## Thread runs, mobs and deaths

A native Thread opening creates a pending record. Realm/instance confirmation
starts it; re-entry resumes that same run. If realm information is unavailable,
Details → Thread runs provides Mark entered / Mark outside controls. Install before
opening a gem for automatic capture. On restore, unfinished records are marked
as gapped and await entry confirmation; no time is invented across reconnects.

The meter defaults to the current Thread when available. New session resets only
session counters and switches the meter to Session; it does not erase Thread data.
Re-enable Use current Thread on meter to switch back. Entry-to-clear wall time
includes time away; Observed inside counts sampled time in the dungeon. Clear
freezes completion statistics; crumble records the later end. Run average DPS is
total attributed damage / observed time. Death and posthumous proc messages are
kept distinct. A killing-blow number is not added again as a damage hit, avoiding
double counting when an attack line already reported it.

Mob breakdown shows names, attributed damage/kills, physical and magic averages,
highest hits, evade and resist rates. Seen is a sample of attackable dynamic IDs
in your current landblock; it can miss short-lived/off-screen/not-yet-cached mobs.
Server kill progress is stored separately from attributed kill notices. Neither
is falsely described as an exact, complete mob census. Detail caps are labeled.

The supplied server line `Sepulchral Archon's attack stops you cold! (Killing
blow: 151 damage. You had 111/462 health.)` records killer, blow, pre-hit health,
maximum and **40 overkill**. The original short death notice is retained. Other
unrecognized killing prose keeps its notice and numeric fields with an unspecified
killer rather than guessing. No ordinary chat or combat-event transcript is saved.

Details → Thread runs contains the Combat app's own compact run history. Automatic
summary transfer into the separate Threads app is not wired in this first build;
neither plugin requires the other. No duplicate gem-research data is created.

## Storage and commands

`%LOCALAPPDATA%\ACAI2-Combat\<hashed server-character>\` contains `ui.json`, an
ownership lock and one compact `run-<id>.json` per observed run. Files hold aggregate
counters and at most 256 named mob rows plus an overflow row and 64 death notices.
UI loads the latest 50 records; files are not automatically deleted. Session-only
totals live in memory unless explicitly exported. No CSV recorder runs. Explicit
exports create compact aggregate JSON in the same folder. Back up this folder
before manually managing records; old ACAI2 histories are not automatically imported.

- `/acai2combat` or `/acai2combat show`: show meter.
- `/acai2combat setup`: settings.
- `/acai2combat hide`: hide meter (floating text has its own toggle).
- `/acai2combat preview`: toggle the 30-second synthetic preview.
- `/acai2combat new`: new in-memory session; preserve runs.
- `/acai2combat entered` / `outside`: explicit run entry controls.
- `/acai2combat export`: export compact summary.
- `/acai2combat status`: version, storage status and dropped-message count.

This build has real-SDK, parser, aggregation, lifecycle, persistence and package
checks. It has not been exercised in a live AC ImGui frame here. First verify
preview, one fight, run entry/clear and reload settings in-game. A display error
hides the panel with a local message; observation and records remain independent.

## v0.1.8 weapon cleanse bubbles

The exact native message `Your weapon cleanses <spell> from you.` triggers a
central `CLEANSED` cue with a short removed-effect subtitle, such as `IMPERIL
REMOVED` or `ACID VULN REMOVED`. Unknown spell names use `EFFECT REMOVED`.
Smaller, lighter block lettering is surrounded by translucent iridescent soap-film
rings that drift up and pop. No filled backing, texture assets or new window.

Use **Buffs scale** to resize the whole cue and **Healing height** to position the
shared central lane. Subdued mode / color intensity can reduce decorative effects;
the Cleanse color is editable alongside the other float colors. Your existing
character preferences and saved runs are preserved.

Details / damage sources shows a Cleanse proc count for the session/active Thread.
These are proc notices, not healing amounts or damage, and do not change DPS,
healing, melee evade or spell resist rates. Chat quotations cannot trigger them.
Cleanse chat marks a pre-hit effect snapshot uncertain until native enchantment
removal or a fresh sample confirms the state; it does not assume every debuff was
removed. No ordinary chat transcript is stored.

Try `/acai2combat preview` to see a synthetic cleanse among the other effects;
it never changes real totals. `COMBAT-PREVIEW.html` and `cleanse-preview.svg` in the
ZIP use the actual shared bubble geometry, rather than an artistic mockup.
Close the game and replace all Combat package files together when updating.
Keyfer and Threads are separate plugins and do not need another update.

## Echo and personal Aetheria surges (v0.1.9)

Your own named Echo hits count once toward damage and pack DPS, with separate Echo
hit/crit counts. They do not enter personal weapon crit/sneak or defense rates.
Echo renewal shows open archer afterimages; hits leave a pale lettering echo.
Skills scale controls these cues. Other players’ Echo damage is ignored.

Your own Protection surge shows a small shield growing and quickly fading;
Destruction splits an ember rune into three shards. Both use Buffs scale, with
no solid backing. Surges on monsters/other players and expiration lines do not
trigger these effects. These are observed activations, not inferred durations.

Normal mode now fits visible contents automatically, including expanded details.
Compact and Ultra keep their existing position/lock settings. Existing character
preferences and records are retained.

## Missile hit percentage (v0.1.10)

Normal mode automatically shows **Missile hit % · landed / attempts** after
observing a qualifying shot or enemy evade. Attempts = outgoing direct physical
hits (including zero damage and crits) + enemy evades, observed in fresh, stable
missile stance. The module can be hidden/forced under Meter modules. The counters
also persist in compact Thread run records. No full combat log is added.

Melee and missile share the same chat wording, so classification uses read-only
Rynth combat-mode samples captured when the message arrives. Samples over 0.5s
old and the first 0.5s after a mode change/gap are excluded. Delayed projectile
results crossing stance changes cannot be reliably attributed; this is observed
accuracy, not a count of every fired arrow. Spells, procs, Echo, pets, incoming
hits/evades and quoted player chat never enter this denominator. Old records are
not backfilled. Existing physical evade, spell resist and sneak rates are unchanged.

## v0.1.13 Bloodmage

Classic includes crimson Raven Fury numbers, hooked blood arcs and falling droplets.
The effect grows with observed damage and confirmed critical hits. Setup includes
Raven Fury blood effects and a big-hit threshold, initially 5,000 damage. Large
unmarked hits retain their actual critical status. Subdued effects suppress the spray.
The spell is recognized only from native Curse of Raven Fury damage messages.
Repeated hits keep their individual accounting and existing xN display.

Blood charge meter is enabled by default, appears after an observed charge message,
and uses only the server-reported count and Life Magic bonus. After Exsanguinate it
shows the reported remaining count. It is click-through when locked. Unlock it in
Setup, drag the droplets, then lock again. Position saves per character. Preview
shows a synthetic full meter. After 30 seconds without a charge message, the meter
says last seen and stops its ready pulse. Death, session interruption and a new
session clear its observation. No charge values are restored from disk.

Small Classic sneak accents now scale with the text and snap to pixels. This
addresses a graphics inconsistency found in the audit. Live archer testing remains
necessary to determine whether it accounts for the reported intermittent glitch.
