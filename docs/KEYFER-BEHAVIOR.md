# Keyfer behavior for Rynth
## Keyfer 0.5.1 inventory update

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

## Current channel behavior

| Channel | Replies and moderation |
| --- | --- |
| Allegiance | Friendly guild conversation. Replies remain here, including long answers and continuations. No automatic tells or timeout penalties. |
| General | Replies stay here. The timeout ladder remains. Moderation notices stay in General, never allegiance. |
| Incoming Tell | Reply privately to its sender. General timeouts do not block these replies. Private history never becomes guild chat. |
| Local | Direct local questions stay local. Ambient reactions are sparse. No new timeout penalties. |
| Discord | Existing separate moderation and private-history identity remain. |

Keyfer should be a warm, concise guildmate. Friendly jokes, self-deprecation and
raid hype are welcome. He must not invent real events, mechanics, drops or player
traits. Actual reference questions retain wiki lookup; clearly playful prospective
fight odds use the banter route. Game replies normalize punctuation and remove
unsupported emoji. An empty/silence reply is not spoken or saved as conversation.

## Boundaries and pacing

Only the configured server/character runs the responder. Native actions remain
limited to the existing fixed chat, read-only leaderboard, owner chest and separately
configured prize catalogs. The model cannot execute arbitrary commands. Requests
for commands or secrets remain rejected before dispatch without punishing guild chat.

General direct insults receive a bounded same-channel 24-hour notice. General
command/override bait retains the 5-minute, 30-minute, 24-hour escalation. Repeated
insults do not extend the deadline. These game penalties apply to General only;
ordinary guild teasing and incoming tells do not inherit them. Existing saved
penalties need not be deleted to allow allegiance conversation.

Public pacing and bounded queues remain to avoid floods and runaway API usage.
Explicit quiet, exclusions, General mute and emote settings retain their effect.
Arena, treasure, chest awareness and typed native absorption observations remain.
Private tells, memory and public history stay audience scoped. An older Bridge's
private handoff cannot make the client broadcast the player's real private history.

## Tulmada alert

The exact native Captain Tulmada rally is quoted to allegiance, followed by:
“Head to Eastham and take the Patriarch's Valley portal at 17.6N, 63.5E. Tulmada's borrowing
cult rituals. What could possibly go wrong?” Duplicate rallies are suppressed for
30 minutes, including after a restart. Player quotations do not trigger it. Quiet
mode and the world-event toggle still apply. There is no AI call or automatic travel.

## Local controls

```text
/acai2r keyfer status
/acai2r keyfer reload
/acai2r keyfer quiet on
/acai2r keyfer quiet off
/acai2r keyfer emotes on
/acai2r keyfer emotes off
/acai2r keyfer treasure
/acai2r keyfer standings
```

Existing external behavior/server files and configuration are preserved. They may
also affect tone. Automated tests use fake game/HTTP boundaries; live personality
and the first full event announcement still require an in-game check.
