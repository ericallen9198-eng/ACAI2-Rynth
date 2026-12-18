# Keyfer 0.6.0 | DreamWeave pack guide

## Install

Exit AC. Back up the existing plugin folder and overlay the managed Keyfer
files. Preserve keyfer.json, credentials, Data, chest bindings and pending
deliveries. Keep the existing Bridge 0.22.0 running or start one copy with
Start-Keyfer-Luna.cmd. Leave RynthAi loaded. Sign back in as Keyfer.

## Identify gear

On Keyfer's client, run `/acai2r keyfer appraise status`. Auto is the
login default. It works through carried equipment in peace mode while
alive and idle, chest pulling stopped, no handoff active and Bridge ready.
A missing chest status also pauses requests. RynthAi supplies spell names.
One ID is pending at a time. Requests are spaced by at least two seconds.
A refusal or timeout backs off that object for two minutes.

| Local command | Effect |
|---|---|
| `/acai2r keyfer appraise status` | Check coverage, requests and activity |
| `/acai2r keyfer appraise manual` | Only prioritize requests and searches |
| `/acai2r keyfer appraise auto` | Resume background learning |
| `/acai2r keyfer appraise off` | Stop new IDs for this session |
| `/acai2r keyfer give status` | Check pending transfers |

## Try these private tells

1. Ask “Do you have any Epic Strength?” for confirmed matches. This prioritizes
   missing gear data. Repeat the search after coverage increases.
2. Ask “What are the weapons?” then “Inspect the second one”.
3. Ask “Show me the full ID on that one”. For a direct test use “Appraise Silver
   Tetsubo” with a unique name from the packs. If ID is missing, wait up to
   about 20 seconds for a reply in the original channel.
4. Say “next ID” for each additional page. “What's the wield?” and “What's the
   attack bonus?” also bring up the appraisal. A full ID shows available native
   fields and spells. It cannot reproduce RynthAi's private loot-rule evaluation.
   Unknown fields may be absent. Duplicate names need a narrower search.

The session keeps page context for five minutes. Confirmed records are stored
under KeyferInventory, separated by server and character. Cross-login reuse
requires matching ID, template, creation stamp and name. Last-known records
are labelled. Live pack scans determine ownership.

## Owner-authorized transfers

Stop pulling first. Toe or Samm can tell Keyfer “give me the Silver Tetsubo”
when nearby. This direct request authorizes the immediate handoff. Use a
unique, unequipped single item and leave pack room.

For a third party, Toe or Samm can tell Keyfer “give the slash bow to Torrent
when he comes by”. Check the proposed item and player, then say “Keyfer confirm
delivery” in the same channel within two minutes. Either owner can initiate
their own proposal. No second owner is required. Keyfer offers when Torrent
comes within 2.75 metres. Torrent must tell him “ready for delivery” within
60 seconds. A plain “yes” does not approve it. Quiet mode suppresses offers.
Check status before doing anything after an uncertain transfer. Never repeat
a request until the actual inventory and delivery result are verified.

## First live check

Start with a known weapon. Compare the tell with RynthAi's local
`/ra iteminfo Silver Tetsubo` readout, substituting the real name.
Then try a breastplate and a spell search. If coverage stalls, check peace
mode, RynthAi, chest status and Bridge registration. No mouse clicks or
green-text capture are required.
