# RynthCoordLinks 0.1.0

This experimental Windows plugin turns coordinates in the original Asheron’s Call chat windows into links. A click requests a RynthNav arrow. It never issues a travel command or replaces the RynthCore engine.

## Try it

1. Enable RynthNav and add the built DLL with **Add Plugin DLL** in RynthCore.
2. Keep the original AC chat visible. Leave RynthCore chat hold enabled so the plugin can replace a line without showing it twice.
3. When safe to reload all plugins, use `/rc rl`. Type `/coordlinks` to check whether the listener is ready.
4. Type `/coordlinks test`. Click `62.3s, 65.2w` in the local test line. Check the arrow shows that destination and that your character stays put.
5. Test an incoming line with coordinates in Fellowship and Allegiance. Verify the original line appears once and player names still open tells.

Use `/coordlinks off` to stop creating links and clear the current click list. Use `/coordlinks on` to resume. To uninstall, remove the DLL entry in the launcher and restart the client.

## Build and check

Use .NET 10 on Windows with the repo’s RynthCore submodule initialized. The project imports the pinned manifest targets and references the genuine installed SDK and PluginCore assemblies. Override `SharedDir` if the runtime is elsewhere. A Linux build cannot embed the Win32 manifest or establish in-game compatibility.

From the repo root in PowerShell, run

```powershell
git submodule update --init external/RynthCore
dotnet run --project tools/RynthCoordLinks/Tests -c Release
dotnet publish tools/RynthCoordLinks/RynthCoordLinks.csproj -c Release -p:SharedDir="C:\Games\RynthCore\Runtime\PluginShared"
```

Install `RynthCore.Plugin.RynthCoordLinks.dll` from `bin/Release/net10.0-windows/win-x86/publish` in its own RynthSuite folder with the included RynthCore license. Keep the existing shared runtime libraries.

## Compatibility and limits

The build was checked against RynthCore 2026.12.29.1. Tests simulate chat, clicks and command dispatch. They do not verify live client behavior, link color, or reload safety. AC controls the native link color. The listener checks the AC executable hash, handler bytes and loader API before enabling. Changes to AC or the loader can disable it. Review compatibility before supporting a different client.

The plugin tracks up to 1,024 recent coordinate links in memory. Older links and links from previous sessions can revert to normal AC tell behavior. Only parsed numeric coordinates are sent to `/rnav arrow`. No chat history is written by the plugin.

The coordinate parser is adapted from [RynthCore ChatCoords](https://github.com/tombohar/RynthCore/blob/6965cabe3703e639f736a5859e67ea3300aea9cb/src/RynthCore.Engine/UI/Data/ChatCoords.cs) under the [MIT license](RynthCore-LICENSE.txt). The native link approach was informed by [GoArrow](https://github.com/Xanius/GoArrow-VVSEdition/blob/fb7e49f0f9f4d7bd1401c5310dfcfa9fd05ed84d/GoArrow/PluginCore.cs#L535-L628) and [ACBindings](https://github.com/Chorizite/ACBindings/blob/68016d2bf505e1ed744f6101d9d25ddd7cfd9fe4/Generated/Game/Chat/gmMainChatUI.cs).
