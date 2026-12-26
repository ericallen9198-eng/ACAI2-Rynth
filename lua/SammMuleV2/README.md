# SammMuleV2

Copy only [SammMuleV2.lua](SammMuleV2.lua) to RynthLua/Scripts. Run it on Samm in Magic mode with normal combat off. This standalone support script does not replace SammBloodMageMule.

- Pause and Resume preserve the running session. Rebuff explicitly clears buff timers. The default duration is 60 minutes. Verified countdowns take precedence. The script caches verified expirations when character storage and wall time are available. The first upgrade cannot import unsaved timers from a running older script.
- Use − and + on the main HUD to set enemy targeting from 1 to 70 yards. The default is 30. Skill-based spell reach and clear path are checked separately. If skill data is unavailable the search is capped at 30 yards. The game has final authority over range.
- Healing below 85% and buffing have separate 30-yard limits. A visible mule remains present even without distance data. After five seconds of absence the script requests the active mule and backs off between attempts. Confirmed death delays requests for 60 seconds.
- Focus keeps one enemy and favors the name in recent mule hit messages when acquiring a new one. Identically named monsters cannot be distinguished by name. All prioritizes the Imperil pass. Magic Yield VII (Futility) is optional, off initially, and follows melee Vulnerability. The range and toggle use character storage.
- XP and kill rates use matching active intervals between complete /mule status samples. XP already includes server bonuses. Level crossings contribute to session kills but are excluded from both rates because XP remaining does not reveal the full level cost. Gaps across pauses are excluded. Use Save summary before restarting to retain a snapshot and /sammmule last to read it. A restart starts new live counters.
- Type /sammmule help for commands. Test-SammMuleV2.ps1 runs offline simulations using the installed MoonSharp interpreter. It does not operate the client.
