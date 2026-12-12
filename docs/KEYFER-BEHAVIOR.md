# Keyfer behavior reference — plugin v0.3.8 / Bridge v0.20.7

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
| General | Existing pacing, handoffs and timeout ladder remain. Moderation notices stay in General, never allegiance. |
| Incoming Tell | Reply privately to its sender. General timeouts do not block these replies. Private history never becomes guild chat. |
| Local | Existing owner dialogue and sparse ambient reactions remain. No new timeout penalties. |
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
“Head to Eastham and take the Patriarch's Valley portal in town. Tulmada's borrowing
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
