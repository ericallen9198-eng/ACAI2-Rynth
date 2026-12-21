# Marae Guide for RynthLua

This preview covers DreamWeave's 27 hunter tasks from the repository's MaraeLassel mission. The Drift walkthrough and its completion flags are still needed. No flags are preassigned.

Copy MaraeGuide into RynthLua/Scripts, enable RynthAi and load MaraeGuide in RynthLua. Type `/mguide` to toggle the panel.

1. Select the hunter with Back or Next. Check each step as you go. Checking a later step includes earlier steps. Uncheck the first step to start a new run.
2. Refresh Oracle with `/ro quests`. Wait for the server reply. Find the exact completion flag in Oracle's Quests details. Avoid acceptance flags and kill counters.
3. With that hunter displayed, type `/mguide link FLAG` using the actual flag ID. Use `/mguide link -` to unlink it. Links and manual steps save per character.
4. After each Oracle refresh, press **Recheck linked flags**. The guide reads RynthAi's testquestflag result. If the cache is empty or stale, verify in Oracle. No match does not prove that you haven't completed a task.
5. **Next unfinished** skips manual turn-ins and seen flags, including historical stamps. Use Next for repeat runs. The counters overlap.

The panel never moves your character or starts a macro. Tested with simulated Lua bindings only. Verify a known completed and an uncompleted flag in your client before relying on the matches.
