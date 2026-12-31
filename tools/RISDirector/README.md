# RIS Director 1.0 and RIS 0.7.0

This companion takes read-only DreamWeave telemetry from the existing RIS plugin. Reload the plugin and expand /ris to see the pipe connection. Existing RIS event features remain separate. Neither the Director nor this bridge sends game commands, chat, API requests or writes telemetry logs.

## Run

From PowerShell, start once per Windows session under the same account as the client. There is no startup task or service. Starting twice leaves the first instance running.

    Start-Process -WindowStyle Hidden C:\Games\RISDirector\RISDirector.exe
    C:\Games\RISDirector\RISDirector.exe --status

End RISDirector.exe in Task Manager to stop. The sender automatically retries. To roll back the game plugin restore the saved 0.6.1 DLL and reload. Director status only shows a live session while the plugin is connected and recent. An offline character shows waiting. Idle refers to RIS activity flags only.

## Scope and resource limits

The game thread samples valid vitals and local pose every 250 ms at most. The latest 84-byte frame replaces an unsent one. A background writer connects to the local, same-user, session- and character-specific named pipe. The client only writes. Status is a separate local output pipe. This is local diagnostic data available to other programs under the same Windows account, not an authenticated control channel.

Each login has a random ID, process ID, and increasing sequence. A stale, malformed, wrong-character, or out-of-order frame ends that connection. Status marks silence stale after two seconds. Five seconds without a complete frame disconnects the reader. Unloading or logging out cancels the writer. The Director holds only the latest frame and a rolling 4096 timing samples per character. No chat, names of other players, inventory, credentials or permanent history.

## Reproduce

On Windows use the pinned repository SDK and installed RynthCore shared assemblies. Publish RIS with .NET 10 x86 from tools/RIS. Run the following from tools/RISDirector with x64 .NET 10 and the optional x86 .NET 9 test runtime and .NET 9 SDK installed. Keep Probe separate from the deployed folder.

    dotnet publish -c Release
    $app = '.\bin\Release\net10.0-windows\win-x64\publish\RISDirector.exe'
    & $app --test
    Push-Location Probe
    dotnet build -c Release
    Pop-Location
    $key = [guid]::NewGuid().ToString('N')
    $p = Start-Process $app -ArgumentList '--bench',$key -NoNewWindow -PassThru
    & "${env:ProgramFiles(x86)}\dotnet\dotnet.exe" '.\Probe\bin\Release\net9.0-windows\Probe.dll' $key
    $p.WaitForExit()

The probe uses separate random pipes and synthetic vitals. The same sender source runs under x86 .NET 9 in the test and under the game's x86 .NET 10 runtime in production. Stopwatch timestamps measure one-way handoff from publication through frame read, including scheduling. They exclude time waiting for a game tick and connection startup.

| Synthetic run | Received | Median ms | p95 ms | p99 ms | Max ms |
|---|---:|---:|---:|---:|---:|
| Samm, 18.82 s burst | 1200/1200 | 0.051 | 0.076 | 0.129 | 2.264 |
| Toe, 250 ms requested spacing | 64/64 | 0.089 | 0.102 | 0.106 | 0.106 |

At normal cadence the Director used 31.2 ms of CPU time over 16.52 s and reported 9.5 MiB private memory. The probe used 15.6 ms over 16.45 s. Its process memory includes a standalone runtime and does not measure incremental in-game RAM. Short tests are indicative only. Verify live after reload with --status on each character separately.
