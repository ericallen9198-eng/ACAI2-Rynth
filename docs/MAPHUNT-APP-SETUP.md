# MapHunt app setup

A standalone RynthCore plugin for DreamWeave treasure maps. RynthAi continues to
own combat, buffing, healing, looting and corpse recovery. This app replaces the
MapHunt Lua helper; it does not replace RynthAi. No Keyfer, Bridge, Threads or
Combat plugin is required. Any DreamWeave character can use it.

## Fresh installation

1. Have RynthCore with RynthAi and RynthNav enabled. MapHunt v0.3.10 targets the
   stock **2026.12.11.1** release. Keep the RynthAi DLL installed by the launcher.
2. Close all AC windows. Download the **MapHunt App Windows ZIP** and right-click
   it in Downloads, choose **Extract All**, then Extract.
3. Move the extracted folder somewhere permanent, for example
   `C:\Games\ACAI2-MapHunt`. Keep all its files together. Do not run from inside the ZIP.
4. In the RynthCore launcher's plugin list, use its Add/Browse control and select
   **ACAI2.Rynth.MapHunt.Plugin.dll** from that folder. Enable the entry. Avoid adding
   the same plugin twice.
5. Configure Outdoor Hunt in RynthAi. Set your preferred search range, hunt
   radius or fixed fence, combat and loot profile. Include Treasure Maps and
   the desired corpse rewards in the loot profile.
6. Start AC, log in, and click the **treasure chest** icon in the Rynth toolbar.
   Click it again to close the panel. **/acai2maphunt** opens it and
   **/acai2maphunt hide** closes it. Choose **Maps before switching**
   (default 3) and optionally **Mesh clue travel**. Stand where you want to start,
   then press **Start / Resume**.
   There is no `/lua start` command and no manual meta installation step.

The app discovers the RynthAi data folder from the current meta/nav path when
available. Otherwise it defaults to `C:\Games\RynthSuite\RynthAi`. If your folder
is different, enter its full path under **Advanced**, then Start. It must already
exist. The app prepares only **MetaFiles\MapHunt App.af** from its bundled resource;
if replacing an older copy, it keeps one `.previous` backup. For mesh clue travel,
the app writes a single reusable `NavProfiles\ACAI2-MapHunt-Step.nav` file.
Player routes and loot profiles stay in place.

## Updating an existing install

Close the game and extract the ZIP into your existing MapHunt app folder,
replacing the app files. Keep the existing Rynth Plugins entry and RynthAi DLL.
After relaunching, check the version in the panel or with `/acai2maphunt status`.

If MapHunt reports an unreadable profile, use **Back up and rebuild profile**.
MapHunt saves the original alongside the new profile, imports available settings
from RynthAi, and waits for you to review them and press **Start / Resume**.
If the folder cannot be written, fix access to it before retrying the recovery.

## What is available

* **Rynth Outdoor Hunt** collects maps until the configured count of eligible
  maps is reached. MapHunt waits for RynthAi to confirm the handoff before reading
  any maps. It resumes native Hunt from the current position after the batch.
* **Clue batching** reads each eligible map in sequence, favors close clues, and
  prefers the last heading when clues have the same distance class. Otherwise it
  favors the direction with the most maps. It ranks the
  inventory again from the new position after each completion. If reading a
  map starts a dig, the app handles that dig immediately.
* **Loot ordinary corpses during map combat** is off by default. Turn it on
  to let your RynthAi loot profile collect supplies during dig fights and
  local mob clears. Clue travel and returns to the digsite yield looting.
  MapHunt handles its cache separately and restores RynthAi's nearby-chest
  setting when Outdoor Hunt resumes.
* **Beta reward recovery** gives normal event looting one minute. If the reward
  stalls, MapHunt enables native combat and **Loot Nearby Chests** for at most
  30 seconds, then restores the nearby-chest setting and scans the remaining
  maps. Add doubloons and the desired MMDs to the active Rynth loot profile for
  native recovery. A doubloon increase starts the usual five-second settle
  window. A missing or locked chest can time out without stopping the run.
* **Obstacle recovery** tries 12-yard detours on both sides. Mesh mode requires
  a complete path for each detour. Two failed detours skip the map ID for the
  current run and log the snag and final coordinates to the RynthCore log.
* **Dense packs** trigger a short local clear using native combat with navigation
  and looting off. Combat range shrinks as the character moves away from the
  fallback position. The app resumes the same map after clearing or reaching
  the time or displacement limit.
* **Close/far distance:** 30 / 130 yards by default, adjustable over 10–60 / 60–180.
  Changes apply to the next clue. Direct mode uses measured displacement, not a
  guessed running time. Cache approach and digsite return use RynthAi's native GoTo;
  the mesh checkbox controls clue travel rather than replacing native GoTo behavior.
* The toolbar and chat visibility commands only open or close the panel. Use
  **Start / Resume** and **Stop** to control the run.
* Per-character saved panel position, preferences and bounded run checkpoint.
  The app also uses Rynth pvars `meshnav`, `maphunt_close`, and `maphunt_far`; existing
  values are imported. No growing chat history is recorded.

## Export beta diagnostics

Click **Export beta diagnostics** in the MapHunt panel, or type
`/acai2maphunt export`. MapHunt shows the path to `MapHunt-diagnostics.txt`.
The export contains the latest 200 MapHunt entries for this login, including
cache open requests and retries, exact-ID open confirmation, empty or unavailable
cache contents, and currency pickup requests and outcomes. Export before
logging out. The engine's per-client log also receives these entries.

## Expected behavior and recovery

During map travel, the personal cache reward message can briefly pause the route
to try a fresh cache already within three yards. Locked or vanished side caches
are skipped and MapHunt rereads the same map. A currency move that stays
unconfirmed is logged and skipped.

For the map's own event, MapHunt checks new caches closest to the character
before returning to the digsite. Cache IDs already visible before the dig are
excluded from that event's reward selection.

The existing tested meta handles map IDs/clues, dig confirmation, the absolute
30-minute encounter budget, returning between fights, and the 55-yard outer digsite
boundary. Only real reward completion/currency growth starts cache handling; ordinary
XP does not. On confirmed completion the character stops moving and fighting for two seconds
while the cache spawns. It then rotates exact cache object IDs and settles at a standstill before opening,
waits for an actual open acknowledgment (with one retry for a cache still in reach) and moves currency serially. Notes are
optional; doubloon-only/notes-only caches can finish. The Aun corpse reward path
uses the native loot profile and confirmed doubloon growth. After a doubloon
increase from either reward path, MapHunt waits at least five seconds before
handing off. Any pending cache pickup finishes first.

Set up normal Rynth combat/buff/healing/loot profiles first. Keep Treasure Maps and
the desired corpse rewards in the loot profile. Watch the first few maps in game.

The workflow enables native own-corpse recovery and disables Stop Macro On Death.
If you die while maps have paused Outdoor Hunt, MapHunt waits for respawn and
asks RynthAi to recover your corpse if its native trip did not start. It waits for
confirmed recovery or a no-drop death before restarting Outdoor Hunt from your
current position. If native corpse recovery fails, the panel shows what needs attention. Set your lifestone and native recovery options for
the area where you hunt.

An active app run has a small checkpoint and can resume after login. A still-live
event near its anchor can resume without extending its deadline. An automatic
resume will not interrupt a different running macro. **Stop** clears the saved
active intent. A native macro Stop also clears it.

Trade notes are best-effort and do not require a balance increase. Doubloons
still require inventory growth and a change at the source. MapHunt lets each
move settle while stationary, then skips and records an unconfirmed pickup
without resending it. Timeout and interrupted pickup details go to the
per-client `RynthCore.<pid>.log` under `C:\Games\RynthCore\Logs`. Search for
`Pickup skipped without resend`.

## Updating from the older MapHunt Lua beta

Stop the old MapHunt run and its Lua script, and disable that script's autostart in
RynthLua before starting the app. Do not run both controllers. The app uses its own
meta name and preserves the old files. This step is unnecessary for a fresh install.

## Verification

Controller tests use a fake RynthAi boundary, including strict mesh refusal,
serial dispatch tokens, cache stand-off, reconnect and uncertain-item behavior.
The bundled AF reuses the existing dig and cache workflow. Genuine Rynth AF
parsing and offline scenarios exercise the native handoff, clue batch, detours
and local combat clear. Windows publish uses the real pinned SDK and embeds the native plugin
manifest. No automated checks issue live game actions. Actual reach, collision,
chat timing and the first full map/death/reconnect run still need beta verification.
