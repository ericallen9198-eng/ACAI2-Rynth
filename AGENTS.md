# ACAI2-Rynth working rules

This is the separate Rynth migration project. Do not modify the old Samm-AI checkout,
installed C:\ACAI2 tree, player data, or configuration as part of this project.

Current rollout scope is Keyfer chat migration. The user explicitly authorized restoring
normal Keyfer functionality, including conversational tells, public replies, arena,
emotes and existing event/treasure/leaderboard services through the local Bridge.
Only the configured server/character may enable this adapter. Session cancellation,
bounded queues and pump-only native dispatch are required. Private tells may reach
only the existing local Keyfer ask route for that conversation; they must not be
exported as telemetry or public observations. Prize transfers require a separately
configured exact supported one-MMD template; they default disabled.
No combat UI or combat parsing is included in the normal plugin package. Preserve
its source for a possible separate future plugin. No attacks, casts, movement,
item use/identification, equipment changes or competing Rynth automation.

Use the genuine pinned RynthCore SDK/PluginCore dependency; never substitute a
mock SDK assembly and claim native compatibility. Pure observation/HTTP interfaces
may be faked for controlled tests. Preserve session cancellation, bounded queues,
callback/pump separation and server/character/instance identities.

Use .NET 10. The default plugin build is managed x86 for the CoreCLR engine at API
92 or later. A Linux build cannot embed its Win32 plugin manifest and cannot prove
in-game loading. Document that warning. Windows publish is required for a deployable
package. NativeAOT is a separate future build mode, not a Linux-tested deliverable.

Run scripts/test.sh (Linux) or scripts/Test.ps1 (Windows). Tests must not contact a
production Bridge, game client, AI provider or Discord. Do not broaden testing after
checks pass unless another change/failure justifies it. Keep credentials, runtime
histories, player exports, binaries and local configuration out of Git.

The user has authorized an ImGui combat display and local appearance/profile
controls. `/acai2r ui` and opening the engine's Settings panel are permitted local
UI actions. Rynth remains the owner of melee/missile power and attack height;
do not introduce a competing controller or make attacks to restore a slider.
Combat parsing may consume incoming combat messages for local aggregate counters
without retaining raw lines. New combat rendering must use the engine-owned
ImGui context and the matching ImGui.NET version; never create a second context.

The user additionally authorized a separate standalone Thread-handling plugin,
including an explicitly started native gem-preparation workflow adapted from the
provided ThreadPrep meta. This does not broaden Keyfer's action surface. The Thread
plugin may request identification, buy shortages within an explicit batch budget,
and apply components/press only for its bound batch, on the pump, with durable
pre-action checkpoints and inventory/server acknowledgments. It must stop on
uncertainty, logout, combat, movement or a competing macro, and never redose/repress
a possibly issued action. No automatic gem destruction, movement or broad dialog
acceptance is authorized in this first standalone implementation. Keep it separate
from Keyfer and preserve private source archives out of Git.

The user additionally authorized automatic RynthAi pause/resume for an explicit
Thread gem batch. Use its versioned Script API on the pump, remember runtime
ownership, wait for idle, and restore only a macro this batch paused after a
normal completion or settled user stop. Use an acknowledged expiring Yield hold
to prevent background item moves without editing saved AutoCram settings. Never
resume on uncertainty, death, identity change, logout, restart or stale ownership.

The user has now authorized short client-controlled approach movement between the
three named nearby Thread stations. Do not gate native use on a center-distance
comparison with UseRadius. Bind stations to the original local batch area (12m),
allow positional/cell changes only while the intended vendor/press use is pending,
then re-anchor after acknowledgment. No route runner or general navigation. The
user clarified DreamWeave bank funding is automatic: do not manage, exchange,
require, or denomination-convert physical trade notes. Submit native vendor quotes
unchanged and report native refusal reasons. Keep budget accounting separate for
each quoted currency rather than combining incompatible denominations.

The user explicitly authorized a per-character Auto-withdraw notes toggle. Default
off: a physical vendor-currency shortage stops with an error. When enabled, only
for the confirmed Trade Notes (250,000) currency, the Thread batch may issue the
fixed `/b w n <positive integer shortage>` command on the pump after its durable
checkpoint. Require matching native BANK withdrawal acknowledgment and a counted
currency inventory increase before purchasing. No automatic retry, bank-balance
guessing, exchanges, deposits, unrelated bank commands or replay after restart.

The user has now authorized the separate ACAI2 Combat plugin: adaptive DPS/defense
meter, artistic floating text, automatic observed class modules, bounded mob/run
statistics, and the explicitly supplied server death notice with numeric overkill.
No Keyfer/Threads dependency or shared live parser state. No combat actions,
settings changes to other plugins, debuff renderer or full chat/CSV recording.
Only bounded explicit death notices may be persisted with aggregate run records.
Use engine-owned ImGui, real pinned SDK and matching bindings. Do not guess camera
projection without frame-cell data; disclose fixed-anchor limitations. Preview
must be labeled synthetic and isolated from real statistics and saved records.

Combat display refinement authorized by the user: incoming effects left, outgoing
right, heals centered above the head/screen anchor. Short landed vuln/imperil text
is permitted while icons remain Rynth-owned. Keep physical hits/evades separate
from magic hits/resists; unknown delivery must not enter either denominator.
Repeated identical float values may use xN without changing true damage totals;
criticals remain separate and visually stronger than regular hits of every kind.

The user authorized compact big-hit records with attacker, delivery/spell,
crit/Reckless markers and at-hit imperil/vuln context, plus an automatic Reckless
percentage/average/high/low module. Keep at most 24 structured big hits per run and
bounded death records; do not retain an ordinary combat transcript. Native player
enchantment reads and confirmed change events are allowed, without identification
or game actions. Use pre-hit samples/deltas; missing/stale/partial data is unknown,
not proof of no debuffs. Preserve Reckless as hit metadata, not part of a mob name
or an inferred damage multiplier/skill owner. Never retroactively invent context
for old aggregates, or double-count a correlated hit and its killing-blow notice.

The user now authorizes Normal/Compact/Ultra-compact modes with one shared per-pack
DPS lifecycle and per-character appearance persistence. Locked ultra digits use
only the existing foreground floating-text renderer; unlocking may reuse the
existing meter's transparent drag target, not a new window system. Reckless is now
an outgoing-only recent-tag ON/OFF indicator; stop accumulating/displaying incoming
Reckless while preserving its actual physical damage and legacy files. A validated
read-only retail ClientCombatSystem power sample is authorized; no writes, combat
method calls, hooks or fabricated percentages. Kinetic ready/release/expiry are
separate states. A release may decorate the next observed direct weapon hit, but
never add that damage twice or invent an amount when correlation is unavailable.
Do not suppress ordinary equal chat lines globally: genuine hits, ticks and evades
can be identical. Preserve the separate physical/spell/periodic classification.

Floating notice backings are now removed: vuln/Imperil use open line accents and
Kinetic Ready uses electric edges, settling to a smaller READY cue. The user
authorized only three grouped notification scales (Buffs/Debuffs/Skills), saving
per character and scaling text plus graphics together. Keep ordinary damage,
crits and healing on their existing controls. Preserve explicit status/skill
origins; a generic Utility label must not guess classification or alter totals.

The user authorized random recipes in the standalone Thread gem maker: fixed
blank level/scarab, fresh remaining components per gem. Bind choices to recognized
native spell-component inventory/vendor stock and learned roles; freeze the
bounded batch before buying/dosing and retain exact recipe/outcome provenance.
Keep randomized selection distinct from server-random slots in research. Preserve
manual settings, budgets, owned pause/holds, checkpoint-before-action and no replay
on uncertainty. A press requires its recipe to be accepted by the journal first.

The user authorized Keyfer chest control: a local Lua setup panel may choose the
selected key/chest via Rynth Item Tool. Only actual Toe/Samm tell or allegiance
messages matching the fixed start/stop/status catalog may control the configured
Keyfer client, on its pump and verified session. Do not add arbitrary AI-generated
commands, remote selection, world search or another looter. Native snapshot checks
and expiring requests are required. Thread prep additionally supports 400/450/500
blanks and up to two taper types sharing a maximum of four total taper doses.


The user authorized a separately distributable MapHunt meta and Lua helper for any
allegiance character: load only maphunt.nav, use measured 30/130-yard clue steps,
optional persistent meshnav, existing explicit serial cache currency collection,
55-yard digsite boundary and native corpse recovery. Keep the Marae mission and
other plugins unchanged. A default installer must not replace the RynthAi DLL;
optional support installation may reuse the unchanged reviewed mission API 6 DLL
with a checksum/version guard and backup before any replacement. No arbitrary
portal/recall destination or unknown engine downgrade. Keep per-character recovery
context bounded and do not replay an unconfirmed item move after reconnect.


The user now authorized a standalone ACAI2.MapHunt plugin with an engine-owned ImGui
panel replacing its Lua helper, retaining the tested AF as a bundled resource and
RynthAi as combat/loot owner. Optional strict mesh clue travel remains. All native
Script interface calls must run on OnTick; render/chat callbacks enqueue bounded,
identity-bound requests. Normal startup may install only MapHunt App.af under the
discovered/configured RynthAi MetaFiles folder with a bounded backup. DLL support
installation is an explicit separate version-guarded backup-first operation.
Native Hunt mode must remain unavailable until its original area can be paused and
restored with acknowledgment; /ra hunt start re-anchors from the current position.
Preserve per-character settings/checkpoints and never replay uncertain currency moves.

The user authorized a separate level VIII Scrollwork plugin: read learned spells,
show missing craftable scrolls and inventory-adjusted component totals, then craft
an explicitly selected batch from owned supplies. Use verified spell/template IDs
and serial item-on-item actions on OnTick, with a durable checkpoint before each
native use and inventory acknowledgment before the next. Unconfirmed uses must
survive restart for review, never replay automatically. Use the stock Script /
Activity / expiring Yield interfaces; restore only the macro this live batch
paused after normal completion or settled stop. Stop on movement, combat, death,
logout, identity change or competing automation. No buying, automatic learning,
provider calls or changes to RynthAi DLLs. Keep unresolved/retired recipes outside
craft dispatch and preserve per-character preferences with bounded history.

The user authorized native Rynth toolbar windows for Scrollwork, Threads and Marae.
Use the existing GetSectionsJson / RenderEmbed window schema and bundled Phosphor
icons, with engine-owned frame/layout/pop-out and the same body controls. Embedded
rendering must never begin another top-level window or change ImGui context. Keep
UI actions queued for the current character/session; close/show are presentation
only and must not stop/start workflows. Do not modify Combat, Keyfer or the engine.

The user subsequently authorized migrating Keyfer's Bridge from retiring GPT-5 mini
to GPT-6 Luna for a live trial. Preserve behavior, memory paths, moderation and all
native action boundaries. Update provider compatibility across chat/wiki, memory
and arena requests. Controlled tests use fake HTTP only; do not send real player
conversations or use provider credentials in tests. A Bridge-only Windows package
may be released; no client plugin, Combat or Rynth engine changes are needed.

The user authorized auditing/restoring Keyfer's playful conversational voice and
awareness, including the supplied bare native avatar-absorption announcement.
Typed passive capture may use the existing bounded observation queue/route; no AI
request or automatic game echo per announcement. Keep native evidence separate
from quoted player reports, preserve private/guild audiences and session identity,
and bound in-memory retention. No new game actions or relaxed command safeguards.

The user authorized the TerrainSurvey exploration pilot and a separate stock-SDK
ACAI2.Terrain companion for strict runtime RynthNav paths. Keep RynthAi as the sole
movement/combat/buff/loot/corpse owner; no movement-key controller or engine DLL
patch. Bind planner requests to live identity, state, heartbeat and generation;
require complete paths, expected elevations, mesh raycasts and camp portal
clearance before loading a bounded temporary nav. Only Lua enables acknowledged
walking. Preserve durable survey progress, native recovery and explicit Stop.
Windows publish/load/installer checks are required before distributing its DLL.

The user authorized Keyfer's read-only carried-inventory awareness and bounded local
item-origin memory. Sample only his configured native session on OnTick, verify
ownership through cached container chains, and expose bounded question-relevant
context. No identification, moving, equipping, selling or giving is added. Origins
require native exact-object container-to-owned observations; names alone never
prove provenance. User-described future gifting may name any recipient, but no
transfer execution is authorized in this inventory-awareness implementation.


The user now explicitly authorizes Keyfer handing an exact requested item to the
requesting Toe or Samm when nearby. This supersedes the earlier inventory-only
restriction only for this fixed owner catalog. Require verified native player
identity, unique exact owned item, not equipped/container/stack, within 2.75 metres,
peace/alive/session checks, acknowledged stock Yield hold and idle before sending.
Use native GiveObjectTo with amount=1 on OnTick, never model-generated commands.
The native primitive may approach locally; do not add movement commands or routes.
Bound any post-dispatch approach to three metres from the handoff start.
Checkpoint durably before dispatch; confirm exact native ownership or the ACE
server give result plus loss from own packs. No repeated send or replay after an
uncertain result, reconnect or crash. A local review clear never sends/resumes.
Keep source provenance, scoped item follow-ups, all audience/privacy safeguards
and the original General-only game moderation unchanged. No general third-party
recipient selection or arbitrary item movement is enabled by this first handoff.

The user subsequently authorized conversational mule life and deferred deliveries
for Keyfer. Toe and Samm may assign a named third party via a confirmed native
proposal. Preserve exact object binding, nearby player verification, an explicit
private acceptance, durable one-shot dispatch and manual uncertainty review.
Ordinary chat never initiates tells. The pickup offer is a narrow exception.
Keep arena behavior separate. See docs/KEYFER-SETUP.md for the current commands.

Keyfer 0.6.0 adds owner-approved native identification for verified carried
gear. Keep requests serial and outside chest pulling and transfers. This adds
no authority to move items or approve deliveries. The two owner identities,
recipient acceptance and all existing settlement checks remain mandatory.
