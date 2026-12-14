# Rynth Update Hold for Windows

Rynth Update Hold watches for the retail Rynth game client (`acclient.exe`)
and the headless client (`rynth-headless.exe`). The two-second check keeps
the hold active until the last matching process closes. A regular Asheron's
Call session using the same executable name will also match.

## Run the app

Sign in to GitHub, open a successful [Rynth Update Hold for Windows run](https://github.com/ericallen9198-eng/ACAI2-Rynth/actions/workflows/update-hold.yml),
and download **RynthUpdateHold-Windows-x64** from **Artifacts**.

1. Extract the Windows x64 ZIP and launch `RynthUpdateHold.exe`. Accept the
   administrator prompt so the app can change the machine's update policy.
2. Leave it running in the notification area. Closing the window hides it.
   Double-click the tray icon to reopen it.
3. If your client uses another executable, find its name in Task Manager's
   **Details** tab, add it to the comma-separated list and click **Apply and monitor**.
4. Use **Stop and restore** to turn off monitoring or **Exit** in the tray menu
   to restore the original update setting and quit.

The app sets the Windows **Configure Automatic Updates** policy
(`NoAutoUpdate=1`) while a matching client is active. The policy applies to
the entire PC. Windows may take time to honor a policy change. An installation
or restart already pending can still proceed, and Settings can still be used
to manually check for updates. On managed PCs, organizational policies can
override the setting.

After a forced termination or power loss, reopen the app to recover the prior
setting, or run `.\RynthUpdateHold.exe --restore` in PowerShell to recover
without starting monitoring. Until recovery runs, the automatic update hold
can persist. The app starts when you launch it and does not register itself
to run at sign-in.

## Build from source

From the repository root with .NET 10:

```powershell
dotnet publish src/ACAI2.Rynth.UpdateHold -c Release -r win-x64 --self-contained -p:PublishSingleFile=true -p:DebugType=None
```
