# RIS Director 1.2 and RIS 0.9.0

This companion takes read-only DreamWeave telemetry from the existing RIS plugin. Reload the plugin and expand /ris to see the pipe connection. Existing RIS event features remain separate. Neither the Director nor this bridge sends game commands, chat, API requests or writes telemetry logs.

## Run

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

A sweep starts at most every two seconds when connected. The scanner checks its 750 microsecond target every 16 IDs, up to 384 IDs per tick and eight ticks per sweep. This is a soft budget. Check examined versus total for partial coverage. Unscanned IDs might be missed repeatedly. Shown versus matches reflects category caps. Scan and peak slice are elapsed microseconds on the plugin pump, excluding transport. Scans span multiple ticks and rows may be older than the displayed time since publication. The Director hides the world after five seconds or on transition. No world history is written to disk. Received counts begin with the first frame of each connection.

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
