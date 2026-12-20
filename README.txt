NAV RECORDER 1.2  |  RynthCore managed x86 plugin, API 92+
Requires Windows and the .NET 10 SDK for installation. No Lua needed.
Internet access is needed on first build for ImGui.NET from NuGet.
Extract all files, close the game and RynthCore, then double-click Install.cmd.
Start RynthCore again. The launcher adds NavRecorder from its pending plugin
list automatically. Open the path icon on the toolbar. If you previously
disabled NavRecorder, re-enable it in Plugins. Stop the old Lua recorder
if installed. The installer keeps a backup of previous plugin files.
It uses the current user's Software\Rynth PendingPluginRegistration value.

Enter an optional name, press Start Nav, walk, then press Stop Nav.
Leave the name blank for a timestamp. Existing files get numbered copies.
Closing the panel leaves recording active. Hover the point count for the path.
For a dungeon lever or door, stand beside it, select it in game and click
+ Use once. Check the name, operate it yourself and continue walking.
RynthAi uses a type 7 named interaction, so the editor shows [NPC] Lever
or [NPC] Iron Door. Playback looks for a nearby name match and does not
verify a puzzle result or check whether a door is already open. Avoid
recording a second toggle if automatic door opening is enabled.

During recording select a friendly NPC in the game and click + NPC once.
Select a portal and click + Portal once. Check the displayed name. Enter
the portal yourself to resume walking points on arrival, or use Stop Nav
to end there. While waiting, walking points pause. If the game reports no
transition for two minutes the route saves ending at that portal.
The recorder never activates a portal or talks to an NPC. The saved actions
are for route playback. Button counts show additions for the current route.

Output defaults to C:\Games\RynthSuite\RynthAi\NavProfiles.
For another location edit %LOCALAPPDATA%\RynthNavRecorder\folder.txt
to the absolute NavProfiles path with the game closed, then restart.

Walking routes with portal, world object and NPC actions, uTank2 NAV 1.2, Once. Samples every 150 ms after
3 world units of movement and captures the final point on Stop.
An unmarked portal, session change, lost position, jump over 80 units or 10,000
points ends recording. Stop before logout to ensure saving. A stationary
recording writes nothing. If saving fails, fix the name or permissions
and press Retry Save before unloading. Review routes before playback.
Remove the plugin through RynthCore to uninstall. Routes are separate.

Built against tombohar/RynthCore cf7e0f21cefa9733060bacc7a5d3b73055cd82c1
and ImGui.NET 1.91.6.1. Licenses included. Linux compilation cannot embed
the Windows plugin manifest. Windows publishing, toolbar and live game
loading have not been tested here.
