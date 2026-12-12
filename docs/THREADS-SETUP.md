# Threads v0.1.10 beta

The sparkle icon in Rynth’s toolbar opens/closes Threads. `/acai2threads` still opens
it, and `/acai2threads hide` closes it. Rynth owns the frame, placement, resizing,
text size and pop-out. Closing the window does not stop gem preparation; use STOP
BATCH or `/acai2threads stop` to stop a batch.

Close the game, extract the full Windows ZIP and run **INSTALL-THREADS.cmd**.
Its default DLL path is `%LOCALAPPDATA%\ACAI2\Threads\App\ACAI2.Rynth.Threads.Plugin.dll`.
The installer copies that path to your clipboard. In RynthCore Plugins, disable an
old Threads entry at a different path, then add/enable this one. Do not run two copies.
If your previous entry already uses this path, keep it. Existing recipes, progress,
local records and appearance files under `%LOCALAPPDATA%\ACAI2-Threads` are retained.
The new hosted frame uses Rynth’s own saved window layout. No RynthAi DLL is replaced.

# ACAI2 Threads v0.1.6 — standalone gem maker and journal

This is an independent managed x86 Rynth plugin, not a replacement for RynthCore,
RynthAi, Soot's installation, or Keyfer. Requires CoreCLR RynthCore API 92+ and
matching engine ImGui support. Native gem preparation also requires stock
RynthAi.Script v1 and RynthAi.Activity v1 interfaces. The optional RynthAi.Yield v1
interface holds background item moves without changing saved settings. Missing interfaces disable
preparation rather than guessing. No Bridge or AI subscription is needed.

## Install

1. Close the game. Extract the complete Windows package into its own folder,
   for example `C:\Games\ACAI2-Threads`. Keep the DLLs together.
2. In RynthCore's Plugins panel, add/select `ACAI2.Rynth.Threads.Plugin.dll`
   from that folder and enable it. Do not select its Core/SDK dependency DLLs.
3. Launch DreamWeave and log in. Use `/acai2threads` to show the panel;
   `/acai2threads status`, `/acai2threads export`, and `/acai2threads stop`
   are also supported. Leave the existing Keyfer installation alone.

## Random recipe mode

In **Gem Maker**, enable **Random recipe per gem**, choose **Blank level**
(300/325/350/375/400/450/500) and **Scarab (fixed)**, then set the gem count and start normally.
The level is the starting blank, not a promised final dungeon level. Every new gem
gets an independent random herb, powder, reagent and talisman. Four taper doses
can use up to two colors, for nine known doses total. Repeats are possible;
this is varied sampling, not a guarantee of unique recipes or desired modifiers.

With **Buy missing supplies** on, the app first reads the bound reagent vendor's
live catalogue and combines it with carried spell components. With buying off,
only carried supplies are eligible. Finite quantities are reserved across the
whole batch; a batch requiring unavailable ingredients stops before dosing.
Only native spell-component item types with recognized families are eligible;
quest items, ambiguous vendor rows and unclassified families are excluded.
Known role hints are extended by confirmed component-loading messages already in
the journal, so newly learned herbs/reagents can join future batches. This is not
an exhaustive, guessed retail-component list or a claim about their effects.

The full batch of recipes is frozen and checkpointed before any purchases/doses.
Shopping sums all remaining recipes, respecting the existing quoted-currency
budgets and the saved optional note-withdrawal toggle. A stop, refusal, timeout or
restart never silently rerolls, redoses or represses. **Frozen batch recipes**
shows the plan; the active recipe is visible while crafting. Every result is kept.

The journal stores the actual recipe and resulting modifiers as before, plus a
small recipe-selection/batch marker and the sampling-pool basis. **Randomized**
selection is separate from **server-random slots**: nine recognized doses remain
fully controlled research inputs unless the server reports otherwise. Selection
alone is not a new observation or invented outcome. Existing forecasts continue
to use confirmed observations, not promises of XP, luminance or salvage results.
Native recipe evidence is queued before issuing the press; if the journal cannot
accept it, the app stops without pressing. There is no raw chat transcript or
separate growing experiment log.

Manual mode and saved component choices remain available. Turning random mode
on does not overwrite the manual recipe. Existing profiles default to manual.

## First test

v0.1.4 adds **Auto-withdraw notes when needed**, saved per character and off by
default. Off: a shortage stops with a clear error. On: before a fragment purchase,
the builder counts carried notes matching the vendor's currency and sends only
`/b w n <shortage>` for the confirmed 250,000-pyreal note currency. It waits for
the matching native BANK confirmation and inventory increase before continuing.
Insufficient funds, refusal or timeout stops without retry; a restarted batch
never replays a possibly issued withdrawal. No automatic deposits or exchanges.
This covers the quoted purchase shortage, not a guessed extra pressing fee.

v0.1.3 supersedes the strict center-distance check from v0.1.2. The client/server
handle reach and any normal short approach to the intended vendor or press.
The three exact-name stations must be unique within 12m of the batch's original
position; this is a local workspace boundary, not a claim about use radius.
Turning does not count as travel. Position/cell changes during a pending vendor
or press use are allowed within that workspace, and the stationary anchor is
updated after acknowledgment. No general navigation or route runner is added.

Vendor quotes are sent unchanged through Rynth's native purchasing API. DreamWeave
handles bank funding. The native purchase helper still checks carried currency;
the optional withdrawal toggle supplies that shortage. No denomination conversion
or note exchange is performed. The purchase cap applies separately to each vendor's quoted
currency units (pyreals remain pyreals); unlike denominations are never added
together. Native purchase refusals are reported with their reason rather than
silently waiting for a timeout.

v0.1.1 added exact Start diagnostics, automatic macro pause/resume and selectable
300/325/350/375/400/450/500 blanks. Start reports refusals directly in game chat and the Gem
Maker tab; `/acai2threads status` includes the latest diagnostic.

Start with tracking only: Current Run records native Thread opening, realm,
progress, clear and crumble messages. Opening and actually entering are separate.
If realm information is unavailable, manually mark entry/outside. Time counts
observed intervals; reconnect gaps are labeled. Linking a crafted gem to a run is
explicit, never an assumption that the latest press opened the dungeon.

For one attended gem-making test, stop other inventory and crafting tools. START
BATCH pauses RynthAi automatically and waits up to 15 seconds for idle. Stand still in peace mode immediately beside one
Fragment Press. Choose blank level 300, 325, 350, 375, 400, 450 or 500. Supply an untouched
Raw Fragment of that level and the exact selected
components. In Gem Maker select one new gem, leave buying OFF, review the recipe,
and click START BATCH. Do not use other inventory tools during the batch.

The builder identifies the fragment, applies each selected dose once, requires
native acknowledgment plus inventory consumption, presses once, and freshly
identifies the resulting gem. The client can walk into interaction range of a
bound station within the 12 m batch area. Optional buying opens the required
nearby vendor and buys shortages within the selected
per-currency purchase cap; this excludes any server-imposed pressing fee. Funds,
space and vendor availability must permit the transaction.

Use the **Lure** menu to select **Lure of the Wayward Path** for a trial of any
kind, **Lure of the Wayfarer's Shrine** for the shrine trial, or **None**. The
recipe uses one chosen lure per raw fragment after the ordinary components and
before pressing. Existing Shrine selections stay selected until you change them. This works with manual and
randomized recipes. With **Buy missing supplies** enabled, the app buys the
shortage from **Lure-Steward Teodric Vane** using his live quote. **Auto-withdraw
notes when needed** can withdraw missing Promissory Notes with `/b w pn` and
requires the bank reply and inventory increase before buying. Start by the
Fragment Press with all needed vendors nearby. Try one gem while watching the
first time and keep the native lure response if the app stops waiting for it.

STOP prevents further actions; an already issued request can still finish.
After normal completion or a user Stop between acknowledged actions, RynthAi resumes only if this
batch paused a previously running macro. A macro already paused stays paused.
If Yield is unavailable, AutoCram must be disabled manually when reported as a
blocker. No saved RynthAi settings are changed. Timeouts, uncertain actions and
restarts leave the macro paused and require manual review. Stopping while a
request is outstanding also leaves it paused. No interrupted
batch resumes automatically. Do not restart a batch blindly on a partially
loaded fragment. All resulting gems, including Stalwart, are retained. Automatic
rejection/destruction and replacement from Soot's meta are intentionally absent.

## Research and saved data

Native imprint and modifier messages feed compact recipe observations. Verified
native preparation links its starting level and confirmed doses; manually
selected fragments are labeled unverified associations. Prediction is empirical,
not a promise or proof that a component caused an effect. Unknown and partial
recipes remain labeled; collect repeated controlled recipes for useful rankings.

Per-server/character data lives under `%LOCALAPPDATA%\ACAI2-Threads`, in a hashed
identity folder: compact press/run records, capture state, `prep.json` checkpoint,
`ui.json` appearance and explicit exports. No raw chat transcript or combat-event
CSV is retained. No old ACAI2 history is automatically imported. Position, opacity,
lock and recipe selections persist independently for each character. History is
not automatically deleted; back up this folder before manually managing records.

This first release has automated fake-world checks and a genuine SDK build;
these cannot establish live server message behavior. Test one gem attended before
larger batches. No combat meter or Keyfer binaries are included.

## Mixed manual tapers

Set the first taper and its count, then optionally a second taper and its count.
The combined count is at most four (2+2, 3+1, or four of one type). Reduce the
first count to make room for the second. Zero second doses preserves old recipes.
Shopping reserves the quantities across the entire batch before dosing. Exact
mixed recipes are retained in research records. New blank levels are 400/450/500;
the native vendor must actually stock the selected Raw Fragment (Level N).
