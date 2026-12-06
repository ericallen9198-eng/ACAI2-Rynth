# Quiver Tender

Quiver Tender is a standalone RynthLua app for Asheron's Call. It checks Missile Weapons training on login and periodically afterward. Only trained or specialized characters scan their packs or craft. RynthAi stays in charge of combat. Running the Lua script starts automation automatically. Use `/lua stop QuiverTender` to turn it off.

## Install

1. Copy this whole `QuiverTender` folder into `C:\Games\RynthSuite\RynthLua\Scripts\` (or your active RynthLua Scripts folder).
2. In game, type `/lua start QuiverTender` and `/quiver`. The app defaults to global autostart. To apply that choice to an existing installation, type `/lua autostart QuiverTender global` once.
3. Standard wrapped arrowhead and arrowshaft bundles work automatically. For a different arrow type, select your wrapped arrowhead bundle in the pack and click **Use selected heads**. The app saves the recipe per server and character and finds fresh stacks by name on subsequent logins. Wrapped Bundle of Arrowshafts is the fixed shaft ingredient.
4. On stock RynthAi, click **Open RynthAi Combat settings**, turn off **Enable Missile Crafting**, then click **I turned off RynthAi crafting**. This acknowledgment is saved per character. If you switch RynthAi profiles, keep the setting off in the profile Quiver Tender runs with.
5. In the panel, click **Show arrow HUD**. Click the small arrow icon to reopen settings. Both windows are also available from the Rynth toolbar's **Scripts** menu.

### Dedicated toolbar icon on Windows

1. Extract `QuiverTender-v1.0.5-Windows.zip`. Copy its **QuiverTender** folder over the existing folder in RynthLua Scripts. This preserves saved settings in RynthLua's separate data folder.
2. Move the entire **Plugin** folder to a permanent location, such as `C:\Games\RynthSuite\QuiverTender\Plugin`. In **RynthCore → Plugins → Add Plugin**, select `ACAI2.Rynth.QuiverToolbar.dll` in that folder and enable it. This requires RynthCore engine API 92 or later with the ImGui toolbar.
3. In game, run `/lua start QuiverTender` after replacing the script. Click the **Quiver Tender** arrow icon on the Rynth toolbar and choose **Toggle quiver HUD**. Drag the quiver or count to move it. The native HUD displays the exact arrow count and one illustrated arrow per full 1,000, up to five.

## Stacking and equipping

In a quiet window, Quiver Tender consolidates matching carried arrow stacks when it can identify one compatible destination with room. It then equips the largest compatible stack when a bow is wielded and the ammo slot is empty. Existing equipped ammo stays in place.

## Crafting

The app counts your configured arrows across packs and the equipped stack. It estimates consumption from recent inventory decreases in Missile mode and forecasts 60 seconds ahead. A forecast below 1,000 queues restocking. In peace mode it waits for a three-second quiet window, with the character free. At or above the emergency reserve, crafting waits for known mobs to clear within 8 yards. It then applies one wrapped head bundle to a wrapped shaft bundle. If your macro stays in Missile mode between fights, enable RynthAi's **Peace Mode When Idle** option or enter peace mode yourself. Each additional batch requires confirmation of the prior craft and a new quiet window.

When a running macro gets a kill and the reserve is low, Quiver Tender can pause that macro, switch to Peace mode, and craft one batch. Below 250 arrows, it can take the break after a kill even with nearby mobs. Taking damage interrupts the break. After inventory confirms the batch and the empty ammo slot is filled if needed, Quiver Tender resumes only the macro it paused. If the break loses confirmation or is interrupted, check the game before resuming the macro.

On RynthAi builds that expose the missile crafting setting to Lua, the app can turn it off in the active RynthAi profile and verify the change. That setting stays off when you stop or remove Quiver Tender.

If a craft fails or loses confirmation, Quiver Tender pauses and saves the pending attempt. Check inventory and clear any open game prompt, then click **Acknowledge last craft** to continue. After an interrupted restock break with no pending craft, check RynthAi and restart Quiver Tender. A pending attempt from a disconnected session is never replayed.

Requires RynthCore with RynthLua script windows and RynthAi loaded. See the [RynthLua reference](https://rynth.aelrynth.com/lua.html).
