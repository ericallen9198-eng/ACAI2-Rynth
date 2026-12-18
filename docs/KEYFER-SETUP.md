# Keyfer setup for Rynth
## Keyfer 0.5.1 inventory update
## Keyfer 0.6.0

See [KEYFER-APPRAISAL.md](KEYFER-APPRAISAL.md) for active identification, commands and handoffs. This supersedes the older cached-only behavior below.


The Bridge stays at 0.22.0. Close AC and replace the managed plugin files
from the Windows package. Preserve settings and Data.

Tell Keyfer “Do you have any Epic Strength?” to search all currently carried
items for a complete spell name. “What are the weapons?” narrows the list.
“Compare them” shows cached details in descending order of known damage.
Use “next” for longer lists and “inspect the second one” to select a piece
by its displayed number. Ask the original question again to reset the list.

Results are private to the speaker and channel for five minutes after the
last successful lookup. Each follow-up checks current ownership and spell
evidence. The count covers confirmed items only. Missing appraisal data can
hide other matches. These searches never send identification or trade commands.
## Keyfer 0.5.0 and Bridge 0.22.0

Close AC and the previous Bridge. Keep your configuration, credentials and Data folder.
Install the plugin and Bridge together. Start one Bridge with `Start-Keyfer-Luna.cmd`
if using Luna, then reconnect Keyfer.

In allegiance, say “Keyfer two truths”. Players have 30 seconds to pick the lie.
A, B, C, 1–3 and phrases like “lol definitely B” count. The last recognized vote
wins precedence. Ambiguous guesses may be ignored. Scoring uses no AI calls.
Ask “Keyfer what's my score?” or “Keyfer who's winning?” for results.
Say “Keyfer another round” to play again. A lull and a boredom cue can prompt
an invitation at most once every three hours per session.

Questions draw on public allegiance moments, world events and AC trivia.
“Keyfer leave me out of the questions” clears your personal cards and keeps you
out of future questions. You can still vote. “Keyfer game opt in” reverses it.

On Keyfer's client use `/acai2r keyfer emotes on` and `/acai2r keyfer emotes test`
to request a visible wave. Stand idle in peace mode outside portals and handoffs.
Allow 90 seconds between gestures. Use `/acai2r keyfer emotes off` to disable them.

## Keyfer 0.4.1 and Bridge 0.21.1

After a pack search, "can you check that one out for me?" can use the spell
Keyfer just mentioned to identify the item. Keyfer checks the current scan
against the previous object identity. Multiple matches require clarification.
A short readout shows the available cached details and up to five spells.
The topic expires after five minutes. Address Keyfer by name if the active
conversation has ended. This read-only lookup grants no transfer authority.

Install the matching Windows package together. Close AC and the old Bridge, keep your settings,
API credentials and Data folder, replace the managed DLLs and Bridge, then run one Bridge
and reconnect Keyfer. No change to arena, chest bindings or engine is required. Older release
sections below describe historical behavior. These rules take precedence.

### Chat and memory

Keyfer is a stationary Dreamweave player. He opens chests, talks about other players'
adventures and remembers shared experiences. He should never claim to have gone hunting.
Ordinary General, allegiance and local replies stay in their original channel. Players
start private conversations. The one proactive pickup offer below is deliberate. The
existing arena preview and game-command routing is unchanged.

A quiet channel, a directly relevant follow-up or a milestone creates room to speak.
Intervening turns, an unrelated question, pressure from recent replies and a topic
change reduce that room. Optional reactions and inferred replies are discarded when
the channel advances. Direct chat and world events remain independent. The public
flood protection, quiet controls and General moderation remain available.
Use `/acai2r keyfer status` for scan status and the latest floor decision.

Ask "Keyfer what did I miss?" or "Keyfer what have you pulled today?"
The local diary stores up to 1,024 observed facts over 90 days, including supported
native death and level notices, chest cycles, keeps and world events. Recaps sample
the evidence. Days are UTC. Missing announcements, cold appraisals and unobserved
transfers remain unknown. Chest cycles are not measured key consumption.
Queries rank the full current scan and send up to 24 relevant objects, or just a
count on unrelated turns. Workmanship is the raw cached integer.

"Keyfer watch for a legendary focus adept helm" saves one watch per speaker per
channel in tells or allegiance. Use "Keyfer forget my watch" to clear it. A new
watch replaces the previous one. On subsequent conversations in the same channel,
matching items are supplied privately to the model for a contextual reply. This
never authorizes a transfer. Watches last up to 90 days. The diary stores compact
watch terms, no raw tell transcripts. Existing scoped conversation history remains.

### Deliveries

1. Toe or Samm tells Keyfer "give the slash bow to Torrent when he comes by" or
   uses "Keyfer give the slash bow to Torrent" in allegiance. Stop pulling first.
2. Check the proposed name and recipient. Respond "Keyfer confirm delivery" in
   the same channel within two minutes. No draft survives a restart.
3. Keyfer waits until Torrent is within 2.75 metres, chest pulling is stopped,
   and the exact item can be verified. He offers once by tell. Quiet suppresses offers.
4. Torrent tells Keyfer "ready for delivery" or "yes give it to me" within
   60 seconds. "pass" or "no thanks" releases the reservation. A generic yes never
   authorizes a transfer. Any timeout leaves the item held without repeated tells.
5. Success requires native transfer evidence and the item leaving Keyfer's inventory.
   The original one-object limit and safety checks still apply. No automatic retry.

Owner tells include "deliveries" (last eight records), "cancel delivery for Torrent",
"reoffer delivery for Torrent" and "redirect delivery from Torrent to Soot" (confirm again).
One active assignment per recipient, up to 32 in total. The reservation protects
Keyfer's handoff paths only. An external macro or manual action can still move an item.
Use a no-salvage mule profile. After restart, unverified creation IDs and interrupted
transfers require review. Check both packs and `/acai2r keyfer give status` before
using `/acai2r keyfer give clear` and cancelling an unresolved assignment. Never
guess whether a transfer succeeded. Delivery and diary files live under
`KeyferInventory/<server>/<character>` with the origin journal.


## v0.3.11 travel references

Captain Tulmada's rally directions now point to the Patriarch's Valley portal in
Eastham at **17.6N, 63.5E** (precise: **17.600N, 63.467E**). This comes from the
supplied outdoor pose `0xCE950034 [148.002548 84.033531 20.004999]`.
These are the portal entrance coordinates, not a guessed event-site location.
The original announcement quote, short joke and duplicate suppression remain.
Any allegiance member can say **Keyfer curator info** (or **Keyfer info about the
Curator**). Keyfer replies in allegiance with the supplied reference: Catacombs of
Torment portal spawn at **62.31S, 65.52W**, center of the Rynthid Infested Plains;
starting encampment at **61.6S, 63.3W**. This is a fixed reply without an AI call,
not a claim that the portal is currently open. Normal public-reply enablement and
speech pacing apply; no private tell or automatic travel is added.

Update the full plugin/dependencies and Bridge together; preserve your settings.


## v0.3.10 exact item inspection and nearby owner handoff

Keyfer can now answer personal inventory questions using a current read-only view
of his own packs and equipped items. Try “What is your favorite weapon in your
packs?” and “Where did you get that Frost War Axe?” Current ownership is separate
from his dated chest-find memories. `/acai2r keyfer status` includes the latest
pack object count and origin-record count, or says that a fresh scan is unavailable.

The reader uses cached native container ownership on the plugin pump every three
seconds, including nested packs, with a 2,048-object scan bound. It does not call the unsupported live container
count API. Cached native appraisal spell IDs are resolved through stock RynthAi read-only
spell-name expressions, without opening an inventory panel. The name cache is
bounded to 1,024 entries, with at most 32 new lookups per three-second scan.
Up to 32 spell names per item are included; missing/partial appraisal is explicitly
unknown, and cached appraisal may predate item changes. Optional display-cache
names remain a fallback, refreshed at most every 30 seconds. No identify is sent. Unread stack quantities are
explicitly unknown, never guessed as one unit. No identification, equipping or selling is performed. The fixed owner handoff
below is the only newly permitted transfer.

### Inspect an item consistently

Ask “What spells are on the Acid Tetsubo?” Named-item matching searches the full
owned scan before choosing the bounded excerpt. Exact-name match counts are
included, so same-name duplicates remain distinct. “What spells are on it?” keeps
the last named item for that speaker and channel for up to five minutes, including
an item named in Keyfer's reply. Private item topics never become public topics.
An empty or partial optional spell list is not proof an item has no spells.

### Have Keyfer hand you an item

This first version accepts requests from **Toe or Samm**, to that requester only.
Other allegiance members and third-party recipients are not enabled yet.

1. Stop chest pulling: tell him **Keyfer stop pulling**.
2. Leave Keyfer standing still, alive and in peace mode. Stand within **3 yards**.
3. Tell him **give me the Acid Tetsubo** (use the exact item name). In allegiance,
   say **Keyfer give me the Acid Tetsubo**.
4. Wait for the native result. He confirms “Handed you the Acid Tetsubo” only
   after transfer evidence. Leave room in your packs and allow item gifts.

He hands over one uniquely named, unequipped single item from his actual packs.
Containers, stacks, unknown item quantities and duplicate-name choices are refused;
weapon/armor/clothing/jewelry types are recognized as single objects. Duplicate
names need manual handling; moving one into another pack does not disambiguate.
No route planning, unequipping, bulk giving, or AI-generated action commands are
added. The native give itself may take a short approach step, bounded to the
nearby handoff area.
Replies stay in the request's channel. The stock RynthAi pause/Yield hold prevents
background item movement; only a macro this handoff paused is restored after a
settled result. Leave other app crafting workflows stopped during a handoff.

A small durable handoff checkpoint is written before the one native request. An
unconfirmed or interrupted request is never retried automatically, including after
restart. Check both players' packs, then use these **local commands on Keyfer**:

- `/acai2r keyfer give status` — inspect the handoff status.
- `/acai2r keyfer give clear` — clear a settled review record after checking packs.

Clearing does not resend an item or restart a macro. An uncertain handoff leaves
RynthAi stopped; resume it manually after reviewing. Progress records live beside
origins under `KeyferInventory/<server>/<character>/handoff-pending.json`.

### Where item memories come from

When an exact item object is observed in an opened world container and then in
Keyfer's owned inventory, its source name, raw source cell/local position when
available, identity and observed pickup time are recorded. This includes chests,
caches and corpses when the transition is visible. Missing or missed evidence stays
unknown. Existing items cannot be assigned an old source by matching a name alone.
Duplicate names never inherit each other's provenance. Merged stacks do not get
an invented single origin for every unit. Source records are observations, not
kill credit, a guessed town name or a promise of current ownership.

Verified creation stamps permit origin matching after a relog and fresh inventory
scan. Without a creation stamp, provenance continuity is limited to that live
session; a deletion or restart makes it unknown. Own-corpse recovery preserves an
existing verified original source. Origin memory is bounded to 1,024 records and
512 KiB per character, favoring current weapons/current items over older records.
The local `KeyferInventory/<server>/<character>/origins.json` journal is saved at
most once per 30 seconds plus normal shutdown. A crash can lose recent unsaved
observations. The current inventory itself is never restored as a live claim.

Only questions relevant to packs/items receive an inventory excerpt, at most 24
items. It is not a complete listing; omission is not proof an item is absent.
Stale, malformed, foreign-session and Discord-injected inventory payloads are
rejected. Names and cached spell/source text are data, never command instructions.
No full pack dump is added to routine telemetry or automatically announced.

Update the FULL client/dependency package and Bridge together: stop the Bridge,
close the game, extract the ZIP and replace matching program files in their active
folders. Preserve keyfer.json, Data, Knowledge, Config, API/environment settings and
existing Keyfer registration. Confirm **plugin v0.3.11 / Bridge v0.20.10**. All prior
allegiance routing, General-only game moderation, Tulmada alerts and banter fixes
remain. Watch the first new chest pickup, then ask about that item. Automated tests
use fake game/HTTP boundaries; live native timing still needs verification.

## v0.3.8 allegiance conversation policy

Allegiance replies stay in allegiance for every guildmate, including long answers
and follow-ups. No automatic private tell handoff, timeout notices or punishment
cross-posts are generated from allegiance conversation. Actual incoming tells can
still receive private replies. Long General conversations retain their existing
handoff behavior; General-only game timeouts do not silence allegiance or tells.
Discord keeps its separate moderation identity.

Unsafe requests to run commands, reveal secrets or override instructions are still
rejected in every channel. Outside General these requests do not create a timeout
or a private scolding. Ordinary guild teasing does not accumulate punishment.
Brief friendly banter and clearly fictional in-game jokes are encouraged, without
inventing real abilities or treating an obvious character joke as a medical request.
Existing public pacing, queue limits, explicit quiet controls and native command
permissions remain. Private history stays private; protected guild requests use a
separate audience key even when connected to a legacy Bridge.

Update the full client/dependency package and Bridge together. Close Keyfer's game
and stop the Bridge, extract the ZIP, and replace matching program files in their
ACTIVE folders. Keep keyfer.json, Data, Knowledge, Config and API/environment
settings. Confirm plugin **v0.3.8** and Bridge **v0.20.7**. Do not add a duplicate
plugin or overwrite your settings with keyfer.example.json. Tulmada alerts and the
prior banter/emoji fixes are retained. Test an allegiance question and an incoming
tell after updating. No live allegiance or provider calls are made by tests.

## v0.3.7 Tulmada rally alert

When the exact native Captain Tulmada / Drifted rituals announcement appears,
Keyfer quotes it to allegiance, says **Head to Eastham and take the Patriarch's
Valley portal at 17.6N, 63.5E**, and adds “Tulmada's borrowing cult rituals. What could
possibly go wrong?” The quote and directions split across normal game-sized
messages. This uses the existing local event dispatcher, without an AI request.

Player quotes, tells and altered messages do not trigger it. Duplicate rally
announcements are suppressed for 30 minutes, including after restarting Keyfer.
A later fresh announcement can alert again. Quiet mode and `keyferWorldEvents`
remain respected. No countdown, event-active claim or automatic travel is added.
The route also reaches Bridge context as verified event data for later questions.
Bridge v0.20.6 includes the friendly banter and game-safe text changes from v0.20.5.

To update, stop the Bridge and close the game. Extract the full Windows ZIP and
copy the plugin and its dependencies together over your active Keyfer plugin
folder. Copy the included Bridge program files over your ACTIVE Bridge folder.
Keep keyfer.json, Data, Knowledge, Config and API/environment settings. Do not
replace your settings with keyfer.example.json or add a duplicate plugin entry.
Start your usual launcher and confirm client v0.3.7 / Bridge v0.20.6. Existing
KeyferChest Lua files are included; they do not need to run for event alerts.
Watch the next actual server announcement to verify live delivery. The tests use
fake game/HTTP interfaces and never send messages to the live allegiance.

This release restores the existing Keyfer services through a Rynth client adapter.
It does not ship combat rendering, combat parsing, DPS, floating text, attack power,
height, debuff HUDs or Thread automation. Rynth remains their owner. The old combat
sources and renderer are retained for possible future separate-plugin work; they
are excluded from the published plugin/dependency graph.

## v0.3.6 conversation and absorption update

Update both the client plugin and Bridge for the bare avatar-announcement capture.
See [KEYFER-CONVERSATION-AUDIT.md](KEYFER-CONVERSATION-AUDIT.md) for findings, bounded
recording and retained protections. The package uses Bridge v0.20.4 and GPT-6 Luna.
The earlier installation links below are historical; use the v0.3.7 package for this update.

## What is restored

- Direct tells, addressed General/Allegiance questions, same-speaker contextual
  follow-ups, quiet controls, General speaker timeouts and General private handoffs from the Bridge.
- Existing arena commands and sheet loading, ability-aware funny commentary,
  disclaimer, paced rounds, cancellation, final-result completion receipts and
  General cooldown notice. Match simulation and General enablement remain in the
  existing Bridge; no separate simulator or automatic General opt-in is added.
- Conversational emotes, with the existing public-only rule and cooldown.
- DreamWeave world-event capture/announcements and public leaderboard jobs using
  the fixed `/top` catalog. No client-selected arbitrary command jobs.
- Treasure report outbox, standings and winner announcements. Payouts use the
  original claim/journal mechanism and need the exact owner-configured one-MMD
  template; they default disabled. Never assume a submitted bank command confirms
  payment. An ambiguous attempt is held rather than automatically repeated.
- Verified nearby player names (native player bit 0x8) in sampled perception,
  without guessing object kinds from names or distances from coordinates.

The current source includes Bridge v0.20.7, defaults to GPT-6 Luna, and uses the allegiance/General channel policy above.
For the Bridge-only model update, see [KEYFER-LUNA-UPDATE.md](KEYFER-LUNA-UPDATE.md).
The older v0.3.5 full package linked below still includes Bridge v0.19; apply the Bridge-only update afterward. Stop the old
Bridge before launching the included Bridge\ACAI2.Bridge.exe. Existing AI keys, memory, behavior, wiki reference,
character sheets, arena settings and treasure ledger stay with that Bridge and its
existing data directory. Do not create a new empty Bridge data folder for cutover.
No API key goes in the Rynth plugin settings.

## Runtime compatibility

The package requires the **RynthCore CoreCLR engine, API 92 or newer**, with managed
x86 plugin support. The legacy NativeAOT-only loader cannot load this managed DLL.
The old public README's .NET 10 x86 NativeAOT build instructions are not the current
managed loader instructions. Confirm your installed engine/runtime, not just the
launcher version number. A newer SDK build does not change an installed engine.
The pinned real SDK remains unchanged; do not replace it with stubs.

Windows CI builds/tests and publishes the manifest-bearing package. A Linux build
checks source and ABI but cannot embed the Windows manifest and is not a finished
Windows installation. No native Windows/game run is claimed from those tests.

## Install

1. Close the game and stop the current Bridge process. Keep its configuration/data. Stop the old Decal Keyfer responder
   before enabling the new one. The Rynth ownership lock prevents duplicate Rynth
   responders on this PC, but the old Decal adapter does not share that lock.
2. Download [the compiled Windows ZIP](https://github.com/ericallen9198-eng/ACAI2-Rynth/releases/download/keyfer-v0.3.5/ACAI2-Rynth-Keyfer-v0.3.5-Windows.zip) from the normal GitHub release. No source rebuild is needed. The same verified package is also available as **ACAI2-Rynth-Keyfer-Windows** in its successful verification Actions run (requires GitHub sign-in). Alternatively build on Windows with the .NET 10 SDK:
   `scripts\Bootstrap-RynthCore.ps1` (GitHub source ZIP only), then
   `scripts\Publish.ps1`. It runs controlled tests and writes `artifacts\keyfer-managed`.
3. Extract the entire package into its own directory, keeping its dependencies
   together. Remove any old ACAI2-Rynth pilot entry from the launcher first; do not load both versions. Do not reuse a stale combat-pilot output directory. Add
   `ACAI2.Rynth.Plugin.dll` to RynthCore's plugin list. This plugin does not need
   RynthAI's macro to run; it depends on RynthCore and the local Bridge.
4. In File Explorer enter `%LOCALAPPDATA%\ACAI2-Rynth`. Create that folder if needed.
   Copy the supplied `keyfer.example.json` there and rename the copy `keyfer.json`.
   It enables only DreamWeave / Keyfer Sutherland. Adjust Bridge URL only if your
   existing Bridge uses a different loopback port. Keep `pilot.json` telemetry off
   unless separately using the observation pilot.
5. Leave `treasurePrizeCommand` empty during the first conversation check. To
   restore the same automatic one-MMD payout afterward, set it to exactly
   `/b t p 250000 {winner}` and reload. The amount/prefix cannot come from AI text.
6. Start the included Bridge\ACAI2.Bridge.exe (console must show v0.19), then log in on Keyfer. Your shortcut may still be used if it points at this updated copy.
   `/acai2r keyfer status` should report **Bridge registered** after a valid world
   identity is found. Other characters do not run a responder.

Only the named new files under LOCALAPPDATA are used for client state. Old
`C:\ACAI2` configuration and state are not edited or silently imported. Quiet/emote
settings can be set with the commands below. The Bridge history remains the old
history when its original settings/data are retained. This is intentionally not a
copy of every old client-side file.

## Local controls

```text
/acai2r status
/acai2r keyfer status
/acai2r keyfer reload
/acai2r keyfer quiet on
/acai2r keyfer quiet off
/acai2r keyfer emotes on
/acai2r keyfer emotes off
/acai2r keyfer treasure
/acai2r keyfer standings
```

`reload` rereads keyfer.json. A just-closed session may briefly retain its ownership
lock while cancellation finishes; the adapter retries starting automatically within five seconds after it closes. A corrupt settings
file is not replaced automatically. `/acai2r ui` reports that combat UI is excluded.
Observation exports still exist, but capture defaults off and excludes tells. A
private question is sent only to the local Keyfer ask route, never public telemetry.
The Bridge's own scoped conversation persistence is unchanged.

## First live checks

- Ask from another character by tell: expect one tell reply, no public echo/emote.
- Ask an addressed Allegiance question; verify normal speech and quiet controls.
- Try a long or repeated General question; expect the existing short tells notice
  and the actual answer privately. Pasted NPC tells in public must stay public
  inputs rather than becoming direct private-message envelopes.
- Test `!arena Toe vs Samm` in Allegiance. Expect for-fun disclaimer, four-second
  paced updates and final result, then another Allegiance match without a General
  cooldown. Leave existing General enablement unchanged until satisfied.
- Logout while an ask is pending: no old answer may appear on the next character.
- Watch one treasure report and standings before configuring automatic payments.

The tests use fake HTTP and native-send delegates, not production Bridge/game/AI
services. They check ask identity, tell isolation, native command restrictions,
arena pacing/completion and cancellation; they do not prove engine chat hooks or
network dispatch inside the Windows game. Rynth remains responsible for botting,
loot, buffs, graphics, movement and inventory actions outside these fixed Keyfer
chat/leaderboard/prize commands.

## Updating from v0.3.0

Close the game, replace the package files together from the current ZIP, and relaunch
Keyfer. Preserve your existing `%LOCALAPPDATA%\ACAI2-Rynth\keyfer.json` and Bridge.
The regression fix removes System.Net.Http.Json helper calls: Rynth loads
System.Text.Json privately per plugin but shares the HTTP JSON extension assembly,
so passing private JsonTypeInfo values to those extensions fails method resolution.
Serialization now stays inside the private context; ordinary HTTP sees JSON text.
A simulated engine assembly-loader test reproduces the original failure and checks
registration plus private tell delivery after the fix. A missing-method failure now
includes the method signature in local status rather than just its exception type.

## v0.3.2: safer conversation and occasional player reactions

Toe and Samm receive addressed answers and contextual follow-ups in the channel
where they ask, including local chat. The adapter suppresses the Bridge's generic
public-to-tells redirect for those two public requests. Their private tells remain
private. Public owner dialogue uses an audience-scoped conversation key so a
legacy Bridge handoff cannot load the player's real private-tell history and then
broadcast it. Local dialogue uses the Bridge's supported public Allegiance context
for generation while native delivery remains local; it is not cross-posted as an
Allegiance observation. Local arena commands use the existing private-preview route.
General mute still applies to other players; public replies must remain
enabled for public questions. Local chat from other players is eligible for rare
ambient reactions, but is not forwarded to the Bridge or automatically answered.

Command-execution bait, instruction/secret extraction, and explicit abusive/sexual
bait addressed to Keyfer are checked before Bridge requests. Detected offenders
in General receive a same-channel notice and an interaction timeout: 5 minutes, then 30 minutes,
then 24 hours for repeat strikes within 30 days. This blocks Keyfer General interactions,
not allegiance, incoming tells or the player's game chat. Ordinary command-help questions and identity labels
are not offenses. Existing Bridge moderation remains active. These deterministic
checks supplement, rather than replace, the fixed native command catalog; no
keyword filter can recognize every possible adversarial conversation.

Bounded timeout deadlines and strike counts persist in the character's existing
KeyferState file; raw offending messages are not saved. Public/tell speech replaces
recognized bait names with a neutral challenger label without changing real tell
recipients, sheet names or arena lookups. Final speech is screened again. A name
alone does not earn a timeout, and identity labels such as Non-Binary are not bait.

With `keyferAmbientReactions` true (the default), Keyfer occasionally laughs,
applauds, sighs or shrugs at eligible nearby/allegiance chat. Sometimes he adds a
short contextual remark in that same channel. He never cross-posts private tells,
reacts to spell incantations, quotes player text into emotes, or claims unobserved
combat. There is a one-minute login settling period, at least five minutes between
spontaneous reactions, and the shared 90-second emote cooldown. Quiet mode,
`emotes off`, disabled public replies, pending replies and active arena requests
suppress ambient reactions. General has no spontaneous chatter. The nine fixed
existing text emotes are reused; there are no arbitrary emote commands or animations.

To disable spontaneous reactions alone, set `keyferAmbientReactions` to false in
your existing keyfer.json and use `/acai2r keyfer reload`. Existing quiet/emote
controls continue to work. Those v0.3.2 features alone needed no Bridge update;
v0.3.3 loot awareness below requires the included Bridge v0.18. API keys stay unchanged.

## v0.3.3: Keyfer knows his own chest pulls

UPDATE BOTH PARTS. Close the game and old Bridge. Extract the entire new ZIP into
your existing Keyfer plugin folder, replacing package files together. Keep your
existing keyfer.json, C:\ACAI2\Data, behavior files, configuration and environment
variables/API key. Run the included Bridge\ACAI2.Bridge.exe instead of the old
Bridge, then launch the game. Bridge v0.18 is self-contained Windows x64, so no
separate .NET install is needed for it. The plugin remains managed x86/API 92+.
If your existing shortcut sets environment variables, keep those settings and point
its executable at the new Bridge. Two Bridges cannot share port 5052.

Chest awareness is passive. RynthAi still owns the chest/key use and loot profile;
ACAI2 issues no chest, inventory, ID, salvage, bank or vendor actions. On Keyfer's
client only, it reads RynthAi's Item Tool status via its real read-only export and
recognizes the actual `[RynthAi] Looted [Keep] ...` confirmation. Rule previews and
`Looted [Salvage]` / `A mule cannot salvage` messages do not count as Keep findings.
A completed chest cycle is not an item count, and 'nothing matches' is not proof
that the chest was empty. Starting observation mid-batch preserves RynthAi's
reported count without claiming the plugin witnessed those earlier cycles.

Native chest contents followed by the same item becoming owned by Keyfer can
confirm an item's chest source. Missing/ambiguous correlations remain unconfirmed,
not guessed. This never requests an identification. A missing RynthAi export or
native sample must not stop normal conversation. New typed loot context reaches
the actual user ask; it is not pasted into player chat or injected into the user's
question. Private tells remain restricted to their original conversation route.

Displayed attack/melee-defense percentages remain separate from estimates with
known item cantrips included. Example: +16% attack plus Legendary Heart Thirst
estimates 25%; +18% melee defense plus Epic Defender estimates 25%. The kept rule
name is retained so Keyfer can describe what actually qualified it.

Try: `Keyfer, what have you kept from those chests?` or `Keyfer, still pulling?`
He can answer naturally from current evidence; this does not call AI for every
cycle or announce every pickup. In-game wording remains model-generated.

Only 12 recent Keep records and runtime counts are held in memory. The last 24
notable MOD25 / estimated >=25% attack-or-defense findings are stored in one
`notable-loot.json`, capped at 48 KiB, under:
`%LOCALAPPDATA%\ACAI2-Rynth\KeyferLoot\<server>\<character>\`
Only item name, rule, base/estimated modifiers, a short cantrip list, timestamp and
source confirmation are saved. No chest transcript, raw loot lines, salvage junk,
private chat or per-cycle files. Context uses at most 30 days of dated findings;
new login resets current-session counts. History is not proof of present inventory.
The Bridge receives findings only with a question, and creates no second loot log.

The new package does not alter your loot profile. Select the corrected v2 mule
UTL separately to stop RynthAi's old salvage rules. Combat and Threads are unchanged.

## v0.3.4: Keyfer chest setup and owner chat controls

Update the Keyfer plugin and its accompanying DLLs together while AC is closed.
Keep your existing keyfer.json and secrets. This change needs no Bridge update.
Copy `Lua/KeyferChest` from this ZIP into
`C:\Games\RynthSuite\RynthLua\Scripts\KeyferChest` (index.lua inside that folder).
Then run `/lua start KeyferChest`. `/keyferchest` shows its small setup panel.

On the configured Keyfer client: select a key, click **Set selected key**, select
a chest, click **Set selected chest**, and check the native confirmations in chat.
The panel's names show requested selections, not a fabricated native acknowledgment.
Use **Show native status in chat** to verify setup. Load the no-salvage mule profile.
Chest/key binding remains owned by Rynth's Item Tool; the script does not run a
second looter or automatically restore a selected world object after relogging.

Only Toe and Samm can send these exact phrases in tells or allegiance:
- `Keyfer pull keys`
- `Keyfer stop pulling`
- `Keyfer pull status`

They bypass AI interpretation and dispatch only fixed start/stop commands. The
actual sender and outer chat envelope are checked; General/local chat and quoted
or extended instructions cannot trigger them. Starts require a fresh native
snapshot with a configured chest and key; duplicate starts settle before retry.
Requests expire after five seconds and cannot replay across sessions. Replies use
the requesting channel. Start acknowledgments mean requested, not proof of success;
ask for pull status to read Rynth's result. Native key shortages and reset waits
remain Rynth-owned. The adapter needs its usual active Bridge registration, but
these commands never ask the AI. The local setup panel does not need a model call.

Optional: `/lua autostart KeyferChest character` enables this panel for Keyfer on future logins.

## v0.3.5: direct insults and original-channel boundaries

Close AC and the old Bridge. Extract package files together into your existing
Keyfer folder, replacing matching files. Update the Bridge subfolder too. Keep
keyfer.json, API keys, environment variables, behavior files and the original Data
folder; do not replace configuration with the example. Start the updated
Start-Keyfer-Bridge.cmd (Bridge v0.19), then launch AC. No source build is required.

Direct insults and derogatory renaming now get an immediate 24-hour reply timeout
and one curated first-person notice in the channel where they happened. This is
Keyfer ignoring the player, not a server or Discord moderator action. In-game
Samm and Toe are exempt only from this new insult rule. Ordinary command/secret
protections remain. Repeated insults neither extend the deadline nor repeat the
public notice. Normal questions, quoted/reported speech and identity labels are
not classified as insults. The matcher is deliberately conservative; it does not
claim to understand every possible insult. Notices work without an AI call.

See KEYFER-BEHAVIOR.md for the full current behavior guide and preserved settings.


## v0.3.5: same-channel direct-insult timeout

Update **both parts** this time: close the game, stop the old Bridge, then replace
all package files together in your existing Keyfer folder. Preserve your existing
keyfer.json, API key/environment settings, behavior files and Data directory.
Start the included Start-Keyfer-Bridge.cmd (or a shortcut to it); its console
should say **ACAI2 Bridge v0.19**. Then launch the game. No source build is needed.

Recognized direct insults from anyone except in-game Samm/Toe trigger a persistent
24-hour reply timeout and one first-person notice in the original channel.
Repeated insults do not renew the deadline or repeat public notices. This is
Keyfer ignoring messages, not server moderation. Existing command protections,
chest controls and loot awareness remain. Read **KEYFER-BEHAVIOR.md** in the ZIP
for the existing and new behavior parameters, exceptions and limitations.
