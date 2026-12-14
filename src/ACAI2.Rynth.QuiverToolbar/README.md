# Quiver Tender 2.0.0

A single Windows x86 RynthCore plugin. The included Field Leather HUD appears on characters with trained or specialized Missile Weapons. Drag it to move it. Each drawn arrow represents a full 1,000, up to five. The number shows the exact total of bow arrows in your packs and equipped quiver.

## Install

1. Close Rynth. Extract the ZIP and keep the files inside its **QuiverTender** folder together.
2. If upgrading from 1.x, move the old `QuiverTender` script folder out of `RynthLua/Scripts`. Replace the old plugin files in their existing location to keep the current plugin entry. Keep a backup outside the scripts folder if you want to roll back.
3. On a new install, launch Rynth, open **RynthCore → Plugins → Add Plugin** and select **ACAI2.Rynth.QuiverToolbar.dll**. It provides the HUD and automation in the same plugin. Requires RynthCore engine API 92 or newer and current RynthAi with action pacing enabled.

## In game

- Carry wrapped arrowheads and wrapped arrowshafts. Quiver Tender selects a supported pairing that your current Fletching skill can make reliably. Equip a bow and it can fill an empty ammo slot and merge matching stacks, including into the equipped stack when it has room.
- Below 1,000 arrows, it queues a refill until you reach at least 5,000. A final wrapped batch can bring the total slightly above the target. For a running macro it can request a brief crafting window after a kill. It waits for no active fight or recent damage and no attackable monster within 10 yards. It rechecks before each action and yields control back when danger returns.
- The toolbar panel has a plain-language status if you want to see what it is waiting for. Routine operation requires no buttons.
- If RynthAi's own **Make ammo when low** is already enabled, turn it off if Quiver Tender should own routine top-offs. Quiver Tender waits whenever RynthAi is actively crafting and leaves your existing RynthAi settings as configured.

The wrapped bow recipe data is derived from the RynthSuite ammo table. Its MIT license is included.
