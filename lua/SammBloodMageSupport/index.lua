-- SammBloodMageSupport for Samm on DreamWeave. Based on BloodMage 2.8.0.
-- /lua start SammBloodMageSupport. Stop other /bm scripts first.
-- Hecatomb only as a single-target finishing attempt. No Spell AOE.
-- Original implementation notes below describe shared tracking and recovery.
-- Chat commands: /bm on|off|status|show|set <key> <value>|reset|ui.
--
-- Spell choice:
--   HEAL handler   (asked when RynthAi decides to heal, before its kits)
--                  RynthAi decides WHEN to heal (its HealAt); this script decides HOW. Below selfHealBelowPct own
--                  HP (default 50; unknown HP counts as below) no drain: Stamina to Health Self (highest known) when
--                  stamina >= stamToHealthMinStamPct, else the highest Heal Self; a rung RynthAi refused is skipped
--                  for 10 minutes. Otherwise (drainLowest, default on: the LOWEST known drain level - it casts
--                  faster and still heals up to ~120 per cast)
--                  Example profile HealAt 75 / StaminaToHealthAt 30 / EmergencyHealAt 30: 75-50% drain I,
--                  50-30% the floor (StH if stamina qualifies, else Heal Self), under 30% RynthAi's own emergency
--                  heal. With HealAt <= selfHealBelowPct a drain is never used (/bm status says so).
--                  Drain Health Other at RynthAi's fight target (ctx.targetId; with no fight target, the best of
--                  ctx.monsters with cached health) if it would heal enough and a known rung reaches it, else the
--                  highest known Heal Self at yourself. Idle top-off with no monsters is a plain Heal Self.
--   ATTACK handler (asked when RynthAi is about to cast at ctx.targetId)
--   ATTACK: Hecatomb finisher, optional Raven, passive mark opener, Bolt or Harm.
--
-- Weakened Blood (2.6.0; Blood Mage class ability, DreamWeave server). A LANDED Harm Other or Drain Health Other of any
-- level marks the target for 20 s (a refresh moves the expiry to now + 20 s); while marked it takes more life damage from
-- Harm, Martyr's Hecatomb, Curse of Raven Fury and Bloodstone Bolt (a Drain only applies the mark). Strategy: open with a
-- level-I Harm / Drain, follow with Bloodstone Bolts and/or Hecatomb, and re-open when the mark is about to run out.
--   * The character "has" the ability once the server's takes-hold line ("Weakened Blood takes hold on <name>. (<spell>
--     lands, life damage x<mod> for <n>s)") has been seen on it (saved per character), or when weakenedBloodAssume is on.
--     Until then nothing changes: the opener never fires. The line is sent only when a mark FIRST takes hold, so a refresh is
--     tracked from our own landed casts (see below). The line's seconds replace weakenedBloodDurationS.
--   * The opener (weakenedBlood on): when the target is unmarked or its mark has less than weakenedBloodRefreshLeadMs left,
--     the attack handler answers the LOWEST reaching rung of Drain Health Other when I am missing HP and that drain would
--     heal something (any benefit; drainMinHeal is not applied), else of Harm Other (full health, unknown own HP, a drain
--     that would heal nothing); a family with no reaching rung hands over to the other. It comes after Raven's Fury and before
--     Hecatomb, and it steps aside for the finisher when the target is nearly dead. It is tagged "opener": it registers no
--     bolt-miss check, feeds no damage learning and never counts toward the Harm fallback. A resisted opener gives no mark,
--     so the next attack request opens again (no cast caps or rests, by design).
--   * Mark tracking, per target id: set by the takes-hold line (attributed to our newest Harm / Drain at that name, else our
--     newest unresolved answer, else the fight target) and extended by each of OUR Harm / Drain casts (opener, harm
--     fallback, finisher, heal-handler drain) that resolved with err 0 (old contract: a used decision) and drew no
--     "<name> resists your spell" within 4 s of its send time (ctx.last.at; the server resolves after turn and windup):
--     markUntil = cast time + duration. Cleared when the target dies, pruned like the other per-target caches, bounded to
--     64 targets. The takes-hold line must START the chat text (a player saying it teaches nothing); /bm reset forgets a
--     learned flag.
--   * Crimson Harvest (2.7.0). A landed drain also strikes up to 4 more monsters near its target, and every strike marks the
--     monster it hits; the server announces each strike with "You gain N points of <vital> due to casting <Drain Health
--     Other> on <name>". Those lines are the only evidence used: the first line of a cast (anchored on the target of our own
--     newest Drain answer, opener or heal handler) marks the target, every later line of the same cast (lines closer than 1 s)
--     is a secondary, placed by name on a living monster of ctx.monsters / the fight target: within crimsonRadius of the
--     primary nearest first, with no position data the nearest to me, one known to be outside the radius not at all. Each is
--     marked 20 s from the line's arrival, so a monster struck as a secondary is not opened on when it becomes the fight
--     target. One answer anchors at most one record (a drain line with no fresh answer of ours marks nothing), and a
--     secondary is placed nearest-first from the primary (the server's own order); only with no position data, where the
--     nearest to me is a guess, must the same-name monsters not outnumber the strikes left (4 less those seen). No lines, no secondary marks (geometry alone is never
--     believed). A second line in one cast also teaches
--     Crimson Harvest to the character (saved; /bm reset forgets it), shown by /bm status without touching the crimsonHarvest
--     setting; the learned flag drives this tracking only (heal sizing still follows the setting). The opener's spell is
--     unchanged: when the character is missing HP and a drain would heal, it is already the Drain.
--   * RynthAi hands each request only its OWN kind's last cast, so an attack request never sees a heal-handler drain in
--     ctx.last: a drain answered by the heal handler stands in for a mark (answer time + duration) for up to 3 s, until a
--     heal request reports it (err 0 credits the real mark, anything else drops the stand-in). While an opener is still in
--     flight (ctx.pending, a Harm / Drain at the target) it is not asked for again.
--
-- Why the logic looks the way it does (server mechanics, recalled from ACE source):
--   * Drain: src = min(targetCurHP * proportion, transferCap * capMult); heal = min(src * (1 - lossPercent),
--     myMissingHP). Draining a full-health caster heals nothing, so the expected heal is computed before casting.
--   * Crimson Harvest (class ability) also drains up to 4 more monsters within 8 m of the drained one.
--   * Hecatomb costs 25% of current HP, Raven's Fury 50%, and neither refuses at low HP: hence the HP gates
--     (ctx.healthPct).
--   * The server has NO line-of-sight refusal for a Bloodstone Bolt: an obstructed bolt launches and dies on
--     the wall silently. Harm Other is instant (no projectile) so it lands through obstructions.
--
-- Monster health is the weak spot of the whole API: there is no property for it. Sources are the "health"
-- push event (the server pushes live updates only for the ONE selected target), ctx.targetHealth (a 0..1 ratio
-- of RynthAi's target), and one rate-limited appraisal of a target whose absolute HP is unknown.
--
-- Behaviours worth knowing:
--   * STALE_MS (120 s): a monster's cached health older than this is not used as a drain candidate.
--   * Bookkeeping comes from ctx.last: a Bloodstone Bolt there is registered as a pending bolt-miss check; a drain
--     there is judged by whether own HP rose within ~1.5 s (else that target is put on drainFailCooldownMs).
--     Two RynthAi contracts are understood. NEW (RynthAi 2026-10-10): ctx.last is the most recent RESOLVED cast and
--     is final (err always present once a cast resolved), ctx.pending is the cast in flight, and a decline or reject
--     never appears; the script latches this on the first pending table or numeric err. OLD: ctx.last is the last
--     decision used (spell 0 = declined or rejected, which cools a rejected drain target for 500 ms, takes back an AoE
--     stamp and keeps a refused heal rung off the picks for 600 s), no err, no pending. On the new contract a reject
--     is invisible (RynthAi casts its own spell under the seq and parks a refused level itself), so only the AoE
--     stamp is taken back.
--   * Bolt-miss detection (boltMissFallback): a bolt counts as a miss when the target's HP has not dropped
--     boltMissMs after that bolt landed; boltMissCount consecutive misses switch the target to Harm Other for
--     harmFallbackMs. Drops within boltMissMs of a Hecatomb or Raven's Fury cast are ignored. A "<name> resists
--     your spell" chat line proves the bolt reached the target, so it settles the newest pending bolt on that
--     name as a hit (a resisted bolt leaves HP unchanged but was not obstructed). A resist that beats ctx.last is
--     held up to boltMissMs and credits the next bolt of that name registered (one line, one bolt). Ignored while
--     an AoE cast or a script drain on that name is recent. RynthAi's own debuff/drain casts also resist with
--     this same line and cannot be told apart, so one of those can still mask a blocked bolt.
--   * Martyr's Hecatomb is judged the same way (2.7.3). A Hecatomb that went off registers a pending check on its target (the
--     fight target; extra monsters it hit count neither way), settled as a hit by that target's HP drop, a resist line for
--     it, or its death, and as a miss when boltMissMs passes with no drop. Hecatomb and bolt misses share the per-target
--     counter, so boltMissCount misses in a row (mixed) switch the target to Harm Other for harmFallbackMs, and while that
--     lasts neither Hecatomb nor Raven's Fury is chosen at it. The AoE guard (a drop near a Hecatomb / Raven cast is ignored)
--     protects BOLT checks only: the Hecatomb's own landing is what settles its check. Misses are now settled at the start of
--     plan_attack, not only in the bolt path, which a Hecatomb answer never reached. /bm status shows the fight target's
--     count, pending checks and fallback left.
--   * 2.7.4: a Hecatomb check is judged by the server's per-hit line ("You <verb> <name> for N points with Martyr's
--     Hecatomb ...", crit / overpower / sneak prefixes allowed, anchored): that line is the hit, a pet's or fellow's damage never
--     is. Same-name swarms: the line names only the monster, so it settles the check only if that target's own HP also fell
--     (or it is the only monster of that name about). Until the line has been seen once this session (not saved) the HP drop
--     still counts, so a server that does not send it keeps working. A resist counts as a hit only when no later bolt, AoE
--     or drain of ours could have produced it. Misses must be consecutive in time (30 s), and each one is logged in debug.
--   * 2.7.5: chat lines are taken apart with plain find / sub (MoonSharp raises "pattern too complex" on a backtracking pattern fed a
--     long non-matching line, which used to stop the rest of that line's handling), and each chat step runs in its own pcall. A hit
--     line may end in a ward note (" (Ward: N remaining)" / " (Ward shattered)"). In a swarm, a hit line also settles a check whose
--     target has had no health push event since the cast (ctx.targetHealth does not count; nothing else to wait for).
--   * 2.7.7: a 0x400 refusal (YouDontHaveAllTheComponents) benches the refused spell, whatever its tag, for SPELL_FAIL_MS (600 s,
--     RynthAi's own park). RynthAi rejects a parked script spell silently, so that err report is the only signal; before this the
--     script answered Raven's Fury again and again while RynthAi's own picker found no bolt. Every attack pick (Raven's Fury,
--     Hecatomb, bolt / Harm ladders, the Weakened Blood opener, the finisher) now skips a benched id: a laddered family falls to
--     the next lower known rung, Raven's Fury / Hecatomb are simply not chosen (M.bench_env).
--   * 2.8.0: runs only on the characters listed in BLOOD_MAGE_CHARACTERS. Any other character registers no handler, takes no
--     settings action, says so once at login and stays idle, whatever its saved 'enabled' (an old enabled=true does not count).
--     /bm on there sets a per-character override (storage key forceEnabled); /bm off clears it. On a listed character /bm on|off
--     is the plain enable switch as before. The check is redone on every character change; with no readable name nothing registers.
--   * Refused casts are not misses: ctx.last.err is the cast's UseDone error (0 = done, nil = no answer could be read).
--     A negative value (-1) is read as nil (no UseDone could be read): neither a refusal nor a confirmation.
--     A non-zero code (0x1D "too busy" while the server stalls, 0x401 not enough mana, 0x402 fizzled) means the cast did
--     not go off, so it registers no bolt check, arms no finisher and starts no drain check.
--     0x401 on a heal rung also steps the next ask down a rung for 10 s. ctx.last is final on first
--     sight, so there is nothing to take back later. ctx.pending replaces two guesses: an armed cast is stamped with
--     the real send time, and a drain watch whose cast was never sent (neither pending nor resolved by the
--     next request) is dropped at once instead of aging out after 5 s.
--   * Spell range (2.5.1). The server refuses a cast at a monster farther than the spell's range with UseDone 0x550
--     (MissileOutOfRange) and the cast never goes off. The range is min(BaseRangeConstant + skill * BaseRangeMod, 75 m)
--     with skill = Life Magic InitLevel + Ranks (ACE Player_Magic.VerifySpellRange); the two numbers per spell come from
--     client_portal.dat (M.RANGE). Drain Health Other I and Harm Other I reach 10 m at any skill (the client shows
--     that as 10.9 yards); Bloodstone Bolt reaches 30 m + 0.2 per skill point. Every spell the script answers, the fight
--     target included, must reach the target's distance less a margin (rangeMargin, 0.5 m, but at most 5% of the
--     range): a drain steps up to the lowest known
--     rung that reaches, a bolt falls back to Harm Other (and back), Raven's Fury and Hecatomb are skipped, and with
--     nothing in reach the request is declined. An unknown distance is not gated. A 0x550 refusal (new contract) keeps
--     that spell off that target for 5 s; on a skill-scaled spell (bolt, Harm) a refused distance beyond the
--     constant part (30 m) also caps the range of every spell with that formula for 30 s, because the skill estimate
--     (Skill.Base less the attribute part) can run high. After that an answer beyond the cap is allowed again: a
--     confirmed cast drops the cap, another refusal renews it.
--   * Drain target choice. With a fight target (ctx.targetId) and drainFightTargetOnly (default on) a drain goes only
--     to the fight target: anything else would turn the caster away from the target RynthAi is fighting. When the fight
--     target cannot be drained (out of reach, too little heal, cooling) the heal is a Heal Self. With no fight target,
--     or drainFightTargetOnly off, drainPreferFightTarget (default on) orders the candidates: RynthAi's fight target first, then monsters
--     within drainCloseRange (8 m) or inside a drainFacingConeDeg (45 deg) cone of my facing, then the rest; only
--     monsters a known drain rung reaches are considered (the old drainRange / drainMaxRange keys are ignored). Facing comes
--     from game.Character.Weenie.ServerPosition (my orientation quaternion) and each monster's ServerPosition
--     origin, both made global with the cell id (X/Y are local to a 192 m landblock: gx = landblockX * 192 + X); when
--     anything is unreadable the choice falls back to distance only (drainCloseRange). A far monster off
--     to the side makes the server turn the caster, which is slow and was implicated in a server stall.
--   * Numeric settings are clamped to their slider range when set or loaded; NaN/Infinity are refused.
--     Settings keys from v1 that no longer exist are ignored.
--   * On leaving the game (OnStateChanged to anything but InGame) the handlers are cleared and every cache is
--     dropped, so recycled object ids never inherit a dead monster's state.
--   * A v1 run that died holding EnableCombat off left aiPrevEnableCombat in storage; it is restored once
--     (when RynthAi is available and accepts the write) and then deleted.

local storage = require("storage")

local M = {}            -- pure logic, exported to the offline test harness when BM_TEST is set

local LOOP_MS = 250
local SPELL_REFRESH_MS = 3000
local STALE_MS = 120000         -- cached health older than this is not trusted for drain planning
local CRIMSON_MAX_EXTRA = 4     -- Crimson Harvest drains up to 4 more monsters
local DRAIN_CHECK_MS = 1500     -- own HP must rise within this long after a consumed drain
local DRAIN_REJECT_MS = 500     -- cooldown for a drain RynthAi rejected
local DRAIN_SAMPLE_SLACK_MS = 250  -- one loop pass of grace when judging a drain
-- Characters this script runs on (exact character name). Everyone else stays idle unless /bm on set the override.
local BLOOD_MAGE_CHARACTERS = { ["Samm"] = true }

local APPRAISE_GAP_MS = 2000    -- appraisals bypass RynthAi's action pacer: at most one per this long
local SYNC_RETRY_MS = 5000
local CLAIM_WARN_MS = 10000     -- a registered handler RynthAi has not claimed this long is worth a warning

---------------------------------------------------------------------------------------------------
-- Spell ladders, lowest -> highest. Ids verified against ace_world.spell.
---------------------------------------------------------------------------------------------------
M.LADDERS = {
  bolt     = { 5525, 5526, 5527, 5528, 5529, 5530, 5531 },
  harm     = { 7, 1172, 1173, 1174, 1175, 1176, 2070, 4308 },
  drain    = { 1237, 1238, 1239, 1240, 1241, 1242, 2328, 4643 },
  heal     = { 6, 1157, 1158, 1159, 1160, 1161, 2073, 4311 },
  stam     = { 1664, 1665, 1666, 1667, 1668, 1669, 2343, 4658 },   -- Stamina to Health Self I-VI, Rushed Recovery, Incantation
  hecatomb = { 2760, 2761, 2762, 2763, 2764, 2765, 2766, 4428 },
  raven    = { 3818 },
}

-- spell id -> ladder name
local LADDER_OF = {}
for name, ladder in pairs(M.LADDERS) do
  for _, id in ipairs(ladder) do LADDER_OF[id] = name end
end
M.LADDER_OF = LADDER_OF
-- Keep the IDs for rejecting Harm answers, never offer them for selection.
M.LADDERS.harm = {}

-- Drain parameters per spell id: { transferCap, proportion, lossPercent }.
M.DRAIN = {
  [1237] = { 60, 0.25, -1 },
  [1238] = { 80, 0.25, -0.6 },
  [1239] = { 100, 0.25, -0.33 },
  [1240] = { 100, 0.25, 0 },
  [1241] = { 120, 0.3, 0 },
  [1242] = { 150, 0.4, 0.25 },
  [2328] = { 180, 0.5, 0.5 },
  [4643] = { 200, 0.6, 0.65 },
}

---------------------------------------------------------------------------------------------------
-- Settings schema (ordered). type comes from the default; float=true uses a float slider.
---------------------------------------------------------------------------------------------------
M.SCHEMA = {
  {k="muleOnly",d=false,g="Companion"},
  {k="muleMode",d=false,g="Companion"},
  {k="muleSummon",d=true,g="Companion"},
  {k="muleBuff",d=true,g="Companion"},
  {k="muleHeal",d=false,g="Companion"},
  {k="muleYield",d=false,g="Companion"},
  {k="muleVuln",d=false,g="Companion"},
  {k="avatarBuff",d=false,g="Party"},
  { k="fellowSupport", d=false, g="Party" },
  { k="fellowHealth", d=85, lo=1, hi=100, g="Party" },
  { k="fellowStamina", d=70, lo=1, hi=100, g="Party" },
  { k = "enabled",              d = true,   g = "General" },
  { k = "imperil",              d = false,  g = "General" },
  { k = "wardenBludge",         d = false,  g = "General" },
  { k = "debug",                d = false,  g = "General" },
  { k = "rangeMargin",          d = 0.5,    g = "General", lo = 0, hi = 5, float = true },

  { k = "drainMinHeal",         d = 1,      g = "Healing", lo = 0, hi = 500 },
  { k = "drainMinTargetPct",    d = 1,      g = "Healing", lo = 0, hi = 100 },
  { k = "drainFightTargetOnly", d = false,  g = "Healing" },
  { k = "drainFailCooldownMs",  d = 0,      g = "Healing", lo = 0, hi = 30000 },
  { k = "capMult",              d = 1.0,    g = "Healing", lo = 0.5, hi = 3, float = true },
  { k = "crimsonHarvest",       d = true,   g = "Healing" },
  { k = "crimsonRadius",        d = 8,      g = "Healing", lo = 1, hi = 20, float = true },
  { k = "appraiseTargets",      d = true,   g = "Healing" },
  { k = "drainLowest",          d = true,   g = "Healing" },
  { k = "selfHealBelowPct",     d = 0,      g = "Healing", lo = 0, hi = 100 },
  { k = "stamToHealthMinStamPct", d = 40,   g = "Healing", lo = 0, hi = 100 },
  { k = "drainPreferFightTarget", d = true, g = "Healing" },
  { k = "drainCloseRange",      d = 8,      g = "Healing", lo = 1, hi = 30 },
  { k = "drainFacingConeDeg",   d = 45,     g = "Healing", lo = 5, hi = 180 },

  { k = "ravenEnabled",         d = false,   g = "Raven's Fury" },
  { k = "ravenMinHpPct",        d = 90,      g = "Raven's Fury", lo = 1, hi = 100 },
  { k = "ravenMinMobs",         d = 3,      g = "Raven's Fury", lo = 1, hi = 10 },
  { k = "ravenRadius",          d = 2.0,    g = "Raven's Fury", lo = 1, hi = 10, float = true },

  { k = "hecatombFinisher", d = true, g = "Hecatomb" },
  { k = "hecatombMinHpPct", d = 85, g = "Hecatomb", lo = 85, hi = 100 },
  { k = "hecatombTargetPct", d = 8, g = "Hecatomb", lo = 1, hi = 8 },

  { k = "useLosCheck",          d = true,   g = "Single target" },
  { k = "boltMissFallback",     d = true,   g = "Single target" },
  { k = "boltMissMs",           d = 3000,   g = "Single target", lo = 500, hi = 10000 },
  { k = "boltMissCount",        d = 3,      g = "Single target", lo = 1, hi = 10 },
  { k = "harmFallbackMs",       d = 10000,  g = "Single target", lo = 1000, hi = 60000 },
  { k = "finisherEnabled",      d = false,  g = "Single target" },
  { k = "finisherPct",          d = 8,      g = "Single target", lo = 0, hi = 50 },
  { k = "finisherMargin",       d = 0.9,    g = "Single target", lo = 0.5, hi = 1.0, float = true },

  { k = "weakenedBlood",        d = true,  g = "Weakened Blood" },
  { k = "weakenedBloodAssume",  d = true,  g = "Weakened Blood" },
  { k = "weakenedBloodRefreshLeadMs", d = 2000, g = "Weakened Blood", lo = 0, hi = 10000 },
  { k = "weakenedBloodDurationS", d = 20,   g = "Weakened Blood", lo = 1, hi = 60 },
}
M.GROUPS = { "General", "Healing", "Raven's Fury", "Hecatomb", "Single target", "Weakened Blood" }

local SPEC = {}
for _, sp in ipairs(M.SCHEMA) do SPEC[sp.k] = sp end
M.SPEC = SPEC

---------------------------------------------------------------------------------------------------
-- Small helpers
---------------------------------------------------------------------------------------------------
local function round(x) return math.floor(x + 0.5) end

local function fmt(x)
  if type(x) == "number" then
    if x == math.floor(x) then return tostring(x) end
    return tostring(round(x * 100) / 100)
  end
  return tostring(x)
end

local function keyList()
  local t = {}
  for _, sp in ipairs(M.SCHEMA) do t[#t + 1] = sp.k end
  return table.concat(t, ", ")
end
M.keyList = keyList

function M.defaults()
  local S = {}
  for _, sp in ipairs(M.SCHEMA) do S[sp.k] = sp.d end
  return S
end

-- NaN fails n == n, +-Infinity fails n - n == 0. (math.huge is not trusted: in MoonSharp it did not
-- compare equal to the Infinity that tonumber("1e999") returns.)
local function finite(n) return n == n and n - n == 0 end

-- Plain string helpers for the chat parsers. MoonSharp raises "pattern too complex" on a backtracking pattern like
-- "^(.+) resists your spell" fed a long line that does not match (about 105+ characters: a long monster name), so chat lines
-- are taken apart with plain find / sub and only trivially anchored patterns ("^%d+$").
local function starts_with(s, p) return s:sub(1, #p) == p end
local function ends_with(s, p) return #s >= #p and s:sub(-#p) == p end
local function rfind(s, p)                    -- start of the LAST plain occurrence of p in s, or nil
  local last, i = nil, 1
  while true do
    local a = s:find(p, i, true)
    if not a then return last end
    last = a
    i = a + 1
  end
end
local function rtrim(s)
  local e = #s
  while e > 0 do
    local c = s:sub(e, e)
    if c == " " or c == "\t" or c == "\r" or c == "\n" then e = e - 1 else break end
  end
  return s:sub(1, e)
end

-- Clamp a number to the setting's slider range. Returns value, wasClamped.
function M.clamp(sp, n)
  local c = n
  if sp.lo and c < sp.lo then c = sp.lo end
  if sp.hi and c > sp.hi then c = sp.hi end
  return c, c ~= n
end

-- Merge stored values over defaults, keeping only values of the right type (numbers must be finite and
-- are clamped to their range). Keys that are not in the schema (v1 leftovers) are ignored.
function M.load_settings(stored)
  local S = {}
  for _, sp in ipairs(M.SCHEMA) do
    local v = nil
    if type(stored) == "table" then v = stored[sp.k] end
    if type(v) == type(sp.d) then
      if type(v) == "number" then
        if finite(v) then v = M.clamp(sp, v) else v = sp.d end
      end
      S[sp.k] = v
    else
      S[sp.k] = sp.d
    end
  end
  return S
end

-- Parse the text of "/bm set key value" for one setting. Returns value, or nil + error message.
function M.coerce(sp, text)
  text = tostring(text or "")
  if type(sp.d) == "boolean" then
    local l = string.lower(text)
    if l == "true" or l == "on" or l == "yes" or l == "1" then return true end
    if l == "false" or l == "off" or l == "no" or l == "0" then return false end
    return nil, sp.k .. " is a bool: use true/false (or on/off)"
  end
  local n = tonumber(text)
  if n == nil or not finite(n) then return nil, sp.k .. " is a finite number, got '" .. text .. "'" end
  return n
end

-- Apply "/bm set". Returns ok, message.
function M.apply_set(S, key, text)
  local sp = SPEC[key]
  if not sp then return false, "unknown setting '" .. tostring(key) .. "'. Keys: " .. keyList() end
  local v, err = M.coerce(sp, text)
  if v == nil then return false, err end
  local note = ""
  if type(v) == "number" then
    local c, was = M.clamp(sp, v)
    if was then note = " (clamped from " .. fmt(v) .. " to the range " .. fmt(sp.lo) .. ".." .. fmt(sp.hi) .. ")" end
    v = c
  end
  S[key] = v
  return true, key .. " = " .. fmt(v) .. note
end

---------------------------------------------------------------------------------------------------
-- Spell choice
---------------------------------------------------------------------------------------------------
-- Highest rung of a ladder for which knows(id) is true, or nil.
function M.pick_highest(ladder, knows)
  for i = #ladder, 1, -1 do
    if knows(ladder[i]) then return ladder[i] end
  end
  return nil
end

-- Lowest rung of a ladder for which knows(id) is true, or nil (the finisher spell).
function M.pick_lowest(ladder, knows)
  for i = 1, #ladder do
    if knows(ladder[i]) then return ladder[i] end
  end
  return nil
end

-- Lowest known rung of the bolt, harm and drain ladders: { bolt, harm, drain } (nil when none known).
function M.pick_lows(knows)
  return { bolt = M.pick_lowest(M.LADDERS.bolt, knows), harm = M.pick_lowest(M.LADDERS.harm, knows),
           drain = M.pick_lowest(M.LADDERS.drain, knows) }
end

local SPELL_LABEL = { bolt = "Bloodstone Bolt", harm = "Harm Other", drain = "Drain Health Other", heal = "Heal Self",
                     stam = "Stamina to Health Self", hecatomb = "Martyr's Hecatomb" }
local SPECIAL_LABEL = { [2343] = "Rushed Recovery", [4658] = "Incantation of Stamina to Health Self",
                        [4428] = "Incantation of Martyr's Hecatomb", [3818] = "Curse of Raven Fury",
                        [2070] = "Heart Rend", [4308] = "Incantation of Harm Other",
                        [2328] = "Vitality Siphon", [4643] = "Incantation of Drain Health Other",
                        [2073] = "Adja's Intervention", [4311] = "Incantation of Heal Self" }
local ROMAN = { "I", "II", "III", "IV", "V", "VI", "VII", "VIII" }

-- "Bloodstone Bolt I" for a bolt/harm id (the plain id for anything else).
function M.spell_label(id)
  if SPECIAL_LABEL[id] then return SPECIAL_LABEL[id] end
  local name = LADDER_OF[id]
  local base = name and SPELL_LABEL[name]
  if not base then return tostring(id) end
  for i, v in ipairs(M.LADDERS[name]) do
    if v == id then return base .. " " .. ROMAN[i] end
  end
  return base
end

function M.pick_all(knows)
  local sp = {}
  for name, ladder in pairs(M.LADDERS) do sp[name] = M.pick_highest(ladder, knows) end
  return sp
end

-- A Blood Mage knows ANY Bloodstone Bolt or ANY Martyr's Hecatomb.
function M.is_blood_mage(knows)
  for _, id in ipairs(M.LADDERS.bolt) do if knows(id) then return true end end
  for _, id in ipairs(M.LADDERS.hecatomb) do if knows(id) then return true end end
  return false
end

-- Heal from draining ONE monster with current HP `cur` (before the caster's missing-HP cap).
local function drain_one(cur, spellId, capMult)
  local p = M.DRAIN[spellId]
  if not p then return nil end
  local src = math.min(cur * p[2], p[1] * capMult)
  return src * (1 - p[3])
end

-- Expected heal of a drain at a monster with `cur` HP. extraCurs are the HP of other monsters Crimson
-- Harvest would also drain (up to 4 are used). The whole sum is capped by the caster's missing HP.
function M.expected_heal(cur, spellId, capMult, extraCurs, missing)
  local h = drain_one(cur, spellId, capMult)
  if h == nil then return nil end
  if extraCurs then
    for i = 1, math.min(CRIMSON_MAX_EXTRA, #extraCurs) do
      h = h + (drain_one(extraCurs[i], spellId, capMult) or 0)
    end
  end
  return math.min(h, missing)
end

---------------------------------------------------------------------------------------------------
-- Spell range. ACE Player_Magic.VerifySpellRange refuses a cast at another object (UseDone 0x550, MissileOutOfRange)
-- when the 2D distance is greater than min(BaseRangeConstant + skill * BaseRangeMod, 75), skill being the caster's
-- Life Magic InitLevel + Ranks (no attribute part, no augmentations, no buffs). Neither number is in ace_world nor
-- exposed by RynthLua. { BaseRangeConstant, BaseRangeMod } below were read from client_portal.dat's SpellTable with
-- ACE.DatLoader (SpellBase.BaseRangeConstant / BaseRangeMod), 2026-10-10, with a scratch console:
--   DatManager.Initialize(<dats>); DatManager.PortalDat.SpellTable.Spells[id].BaseRangeConstant / .BaseRangeMod
-- Heal Self and Stamina to Health Self are cast at yourself, which the server never range-checks: no entry.
---------------------------------------------------------------------------------------------------
M.RANGE = {
  [1249]={10,0},
  -- Bloodstone Bolt I-VII: 30 m + 0.2 per skill point
  [5525] = { 30, 0.2 }, [5526] = { 30, 0.2 }, [5527] = { 30, 0.2 }, [5528] = { 30, 0.2 }, [5529] = { 30, 0.2 },
  [5530] = { 30, 0.2 }, [5531] = { 30, 0.2 },
  -- Harm Other I-VI, Heart Rend, Incantation of Harm Other: flat
  [7] = { 10, 0 }, [1172] = { 15, 0 }, [1173] = { 20, 0 }, [1174] = { 25, 0 }, [1175] = { 30, 0 }, [1176] = { 33, 0 },
  [2070] = { 35, 0 }, [4308] = { 35, 0 },
  -- Drain Health Other I-VI, Vitality Siphon, Incantation of Drain Health Other: flat
  [1237] = { 10, 0 }, [1238] = { 15, 0 }, [1239] = { 20, 0 }, [1240] = { 25, 0 }, [1241] = { 30, 0 }, [1242] = { 33, 0 },
  [2328] = { 35, 0 }, [4643] = { 35, 0 },
  -- Martyr's Hecatomb I-VII, Incantation: 30 m + a per-level share of the skill
  [2760] = { 30, 0.7 }, [2761] = { 30, 0.6 }, [2762] = { 30, 0.5 }, [2763] = { 30, 0.4 }, [2764] = { 30, 0.3 },
  [2765] = { 30, 0.2 }, [2766] = { 30, 0.2 }, [4428] = { 30, 0.2 },
  -- Curse of Raven Fury: cast at the fight target like any other answer, so it is range-checked against it
  [3818] = { 4.5, 0 },
}
M.MAX_RANGE = 75              -- Player.MaxRadarRange_Outdoors caps every range
M.ERR_NO_COMPONENTS = 0x400    -- WeenieError.YouDontHaveAllTheComponents (same file)
M.ERR_OUT_OF_RANGE = 0x550    -- WeenieError.MissileOutOfRange (ACE Source/ACE.Entity/Enum/WeenieError.cs)
local OOR_BENCH_MS = 5000     -- a (spell, target) pair refused as out of range is not answered again for this long
local RANGE_CAP_MS = 600000   -- a learned range cap is forgotten after this long (full expiry)
local CAP_HOLD_MS = 30000     -- ...but gates answers only this long: afterwards an answer beyond it is let through, so a
                              -- success can drop it (M.note_in_range) or a refusal re-learn it with a fresh time

-- Range of `spell` in metres for range-skill `skill`, or nil when the spell is never range-checked (no entry).
function M.spell_range(spell, skill)
  local r = M.RANGE[spell]
  if not r then return nil end
  local s = (type(skill) == "number" and finite(skill) and skill > 0) and skill or 0
  return math.min(r[1] + s * r[2], M.MAX_RANGE)
end

-- The skill the server uses for range (Life Magic InitLevel + Ranks), estimated from what RynthLua exposes. Skill.Base is
-- the client's unbuffed skill, taken here to be the server's CreatureSkill.Base: the attribute part + InitLevel + Ranks
-- (+ augmentations and class-ability bonuses). Life Magic's attribute part is (Focus + Self) / 4 (client_portal.dat
-- SkillTable, skill 33), rounded up here so the estimate errs low; augmentations and bonuses still make it err high,
-- which a 0x550 refusal then caps (M.note_out_of_range). Anything unreadable -> 0 (only the constant part of the range).
-- RynthLua answers 0 (not nil) for a skill or attribute it cannot read, so a Focus or Self of 0 is unreadable too.
function M.range_skill(base, focus, self)
  if type(base) ~= "number" or type(focus) ~= "number" or type(self) ~= "number" then return 0 end
  if not (finite(base) and finite(focus) and finite(self)) then return 0 end
  if focus <= 0 or self <= 0 then return 0 end
  local s = base - math.ceil((focus + self) / 4)
  if s < 0 then return 0 end
  return s
end

-- Learned caps are kept per range formula, not per spell id: every spell with the same { constant, mod } has the same
-- range at the same skill (all Bloodstone Bolts, and Hecatomb VI / VII / Incantation), so one refusal or success speaks
-- for all of them.
local function cap_key(r) return tostring(r[1]) .. ":" .. tostring(r[2]) end

-- The range answers are held to: the spell's range, lowered to a learned cap (skill-scaled spells only), less the
-- margin, which is rangeMargin but at most 5% of that range (Raven's Fury's 4.5 m keeps 4.275 m). nil when the spell
-- is never range-checked.
function M.usable_range(st, S, spell, skill, now)
  local r = M.spell_range(spell, skill)
  if r == nil then return nil end
  local cap = st and st.rangeCap and st.rangeCap[cap_key(M.RANGE[spell])]
  -- A cap holds for CAP_HOLD_MS only. The gate never answers beyond a holding cap, so no success could ever disprove it;
  -- after the hold, answers beyond it go out again and the server's answer drops or renews it.
  if cap and now and now - cap.t < CAP_HOLD_MS and now - cap.t < RANGE_CAP_MS and cap.d < r then r = cap.d end
  return r - math.min((S and S.rangeMargin) or 0, 0.05 * r)
end

-- Can `spell` reach `target`, `dist` metres away, now? False while the pair is benched after a 0x550 refusal. An
-- unknown distance (nil) is NOT gated: the server's answer settles it.
function M.in_range(st, S, spell, target, dist, skill, now)
  local u = st and st.oor and st.oor[tostring(spell) .. ":" .. tostring(target)]
  if u and now and u > now then return false end
  if type(dist) ~= "number" or not finite(dist) then return true end
  local r = M.usable_range(st, S, spell, skill, now)
  if r == nil then return true end
  return dist <= r
end

-- The server refused `spell` at `target` as out of range (0x550). Bench the pair for OOR_BENCH_MS. When the spell's range
-- scales with skill and the distance at answer time is known and beyond the constant part (r[1], reached at any skill),
-- cap that formula's range at it: only there does a refusal say the skill estimate ran high. A refusal inside the
-- constant part means the target moved after the answer, and the bench alone covers that.
function M.note_out_of_range(st, spell, target, dist, now)
  st.oor = st.oor or {}
  local old = {}
  for k, u in pairs(st.oor) do if u <= now then old[#old + 1] = k end end
  for _, k in ipairs(old) do st.oor[k] = nil end
  st.oor[tostring(spell) .. ":" .. tostring(target)] = now + OOR_BENCH_MS
  local r = M.RANGE[spell]
  if r and r[2] > 0 and type(dist) == "number" and finite(dist) and dist > r[1] then
    st.rangeCap = st.rangeCap or {}
    local key = cap_key(r)
    local cap = st.rangeCap[key]
    -- a cap past its hold is replaced outright (a refusal beyond it re-learns it with a fresh time); a holding one
    -- only ever lowers
    if not cap or now - cap.t >= CAP_HOLD_MS or dist < cap.d then st.rangeCap[key] = { d = dist, t = now } end
  end
end

-- A cast of `spell` answered at `dist` metres went off (err 0): the range is at least that, so a learned cap below it
-- was wrong (the target had moved, or the skill rose) and is dropped.
function M.note_in_range(st, spell, dist, now)
  local r = M.RANGE[spell]
  if not (r and r[2] > 0 and st.rangeCap and type(dist) == "number" and finite(dist)) then return end
  local key = cap_key(r)
  local cap = st.rangeCap[key]
  if cap and dist > cap.d then st.rangeCap[key] = nil end
end

-- Does `spell` reach the target (id, dist) under env.inRange? No env.inRange (the pure planner tests) = no gate.
local function reaches(env, spell, id, dist)
  if not spell then return false end
  if not env.inRange then return true end
  return env.inRange(spell, id, dist) ~= false
end

-- The lowest rung of `ladder` at or above `from` that is known (env.knows) and reaches (id, dist); `from` itself when it
-- reaches. nil when none does (or env.knows is missing and `from` does not reach).
local function rung_reaching(env, ladder, from, id, dist)
  if not from then return nil end
  local fails = env.spellFail or {}
  local function ok(sid) return (fails[sid] or 0) <= (env.now or 0) end
  if ok(from) and reaches(env, from, id, dist) then return from end
  if not env.knows then return nil end
  local above = false
  for _, sid in ipairs(ladder) do
    if sid == from then above = true
    elseif above and ok(sid) and env.knows(sid) and reaches(env, sid, id, dist) then return sid end
  end
  return nil
end
M.rung_reaching = rung_reaching

local function dist_text(d)
  if type(d) ~= "number" or not finite(d) then return "?" end
  return fmt(round(d * 10) / 10) .. " m"
end

-- Facing. The server turns the caster to face a spell target, and a far target that is off to the side or behind
-- needs a long turn. forward() is the horizontal heading of a ServerPosition orientation quaternion { W, X, Y, Z }
-- (AC's local forward is +Y); in_cone() asks whether `target` lies within `deg` degrees of it from `me`. Both
-- return nil when the data is unusable (the caller then falls back to distance only).
function M.forward(q)
  if type(q) ~= "table" then return nil end
  local w, x, y, z = q.W, q.X, q.Y, q.Z
  if type(w) ~= "number" or type(x) ~= "number" or type(y) ~= "number" or type(z) ~= "number" then return nil end
  local fx, fy = 2 * (x * y - w * z), 1 - 2 * (x * x + z * z)
  local len = math.sqrt(fx * fx + fy * fy)
  if len < 0.000001 then return nil end
  return fx / len, fy / len
end

function M.in_cone(me, q, target, deg)
  if type(me) ~= "table" or type(target) ~= "table" then return nil end
  local fx, fy = M.forward(q)
  if not fx then return nil end
  local dx, dy = target.x - me.x, target.y - me.y
  local len = math.sqrt(dx * dx + dy * dy)
  if len < 0.000001 then return true end
  local c = (fx * dx + fy * dy) / len
  if c > 1 then c = 1 elseif c < -1 then c = -1 end
  return math.deg(math.acos(c)) <= deg + 0.000001      -- (45 degrees exactly must not fall to float noise)
end

-- Preference tier of a drain candidate (lower is better), or nil when drainPreferFightTarget is off:
-- 1 = RynthAi's fight target, 2 = within drainCloseRange or inside the facing cone (inCone nil = no facing data,
-- distance only), 3 = anything else in range.
function M.drain_tier(S, selected, distance, inCone)
  if not S.drainPreferFightTarget then return nil end
  if selected then return 1 end
  if (distance or math.huge) <= S.drainCloseRange or inCone == true then return 2 end
  return 3
end

-- Choose the drain target. cands: { {id,name,ratio,cur(nil if unknown),extra={..},tier=nil|1..3,spell=nil|id} ... },
-- selected first. c.spell is the drain rung that reaches c (plan_heal sets it); without it drainSpell is used.
-- A candidate qualifies with a known expected heal >= drainMinHeal, or (no known HP) a ratio >= drainMinTargetPct.
-- Order: lower tier first (see drain_tier), then known before ratio-only, then the bigger heal, then list order.
-- Returns best (or nil), expectedHeal (nil for ratio-only), note (why/why not).
function M.choose_drain(S, drainSpell, cands, missing, now, failUntil)
  local best, bestHeal, bestTier, bestIsKnown = nil, nil, nil, false
  local bestAny = -1
  for _, c in ipairs(cands) do
    if (failUntil[c.id] or 0) <= now then
      local tier = c.tier or 0
      local known, h = false, nil
      local ok = false
      if c.cur and c.cur > 0 then
        h = M.expected_heal(c.cur, c.spell or drainSpell, S.capMult, S.crimsonHarvest and c.extra or nil, missing)
        c.exp = h
        if h and h > bestAny then bestAny = h end
        if h and h >= S.drainMinHeal then ok, known = true, true end
      elseif (c.ratio or 0) * 100 >= S.drainMinTargetPct then
        ok = true
      end
      if ok then
        local better
        if best == nil then better = true
        elseif tier ~= bestTier then better = tier < bestTier
        elseif known ~= bestIsKnown then better = known
        else better = known and h > bestHeal end
        if better then best, bestHeal, bestTier, bestIsKnown = c, h, tier, known end
      end
    end
  end
  if best then
    if bestIsKnown then return best, bestHeal, "exp heal " .. fmt(round(bestHeal)) end
    return best, nil, "ratio-only target at " .. fmt(round(best.ratio * 100)) .. "%"
  end
  if bestAny >= 0 then return nil, nil, "best drain " .. fmt(round(bestAny)) .. " < " .. fmt(S.drainMinHeal) end
  return nil, nil, "no drain candidate"
end
---------------------------------------------------------------------------------------------------
-- Health cache and bolt-miss tracking
---------------------------------------------------------------------------------------------------
-- Record a "health" event. ratio is 0-1 always; cur/max are 0 unless an appraisal supplied them.
-- When only the ratio arrives we derive cur from a previously known max. Returns true if HP dropped.
function M.note_health(cache, id, ratio, cur, max, now)
  local old = cache[id]
  local e = { ratio = ratio, cur = cur or 0, max = max or 0, t = now }
  if e.max <= 0 and old and old.max > 0 then e.max = old.max end
  if e.cur <= 0 and e.max > 0 and ratio > 0 then e.cur = round(ratio * e.max) end
  if ratio <= 0 then e.cur = 0 end
  cache[id] = e
  return (old ~= nil) and (ratio < old.ratio - 0.000001)
end

function M.new_miss() return { n = 0, harmUntil = 0, pending = {}, lastBoltAt = nil, name = nil } end

local MISS_AGE_MS = 30000     -- consecutive misses are consecutive in time: a miss older than this no longer counts toward boltMissCount
M.miss_log = nil              -- optional hook(kind, m, p, now), called when a check resolves as a miss (the glue prints it in debug)

-- Record one landed bolt as its own pending check. ratio is the target's HP ratio sampled BEFORE the cast.
function M.register_bolt(m, now, ratio, name, kind)
  m.pending = m.pending or {}
  if name then m.name = name end
  local p = { t = now, ratio = ratio, kind = kind }       -- kind: nil = Bloodstone Bolt, "hecatomb" = Martyr's Hecatomb at this target
  m.pending[#m.pending + 1] = p
  if #m.pending > 10 then table.remove(m.pending, 1) end
  if kind == "hecatomb" then m.lastHecAt = now else m.lastBoltAt = now end
  return p
end

-- An HP drop was observed on this target. It only counts as a bolt hit when a bolt was cast recently and no
-- Hecatomb / Raven's Fury cast (lastAoeAt) is within boltMissMs, because those (or another player) also
-- drop HP: that guard protects BOLT checks only. A counted drop resets the miss counter and settles every pending bolt as a
-- hit; a pending Hecatomb check at this target is settled by any drop after it (its own landing).
function M.note_drop(m, S, now, lastAoeAt, strict)
  local settled = false
  m.lastDropAt = now
  -- A Hecatomb's own landing on this target is exactly what settles its check, so the AoE guard below does not apply to it.
  -- (Once the server's spell-named hit line has been seen (strict) an HP drop is no evidence: a pet or fellow hurts it too.)
  if not strict and m.lastHecAt and now - m.lastHecAt <= 2 * S.boltMissMs and m.pending then
    local keep = {}
    for _, p in ipairs(m.pending) do if p.kind ~= "hecatomb" then keep[#keep + 1] = p end end
    if #keep ~= #m.pending then m.pending = keep; m.n = 0; settled = true end
  end
  if not m.lastBoltAt or now - m.lastBoltAt > 2 * S.boltMissMs then return settled end
  if lastAoeAt and now - lastAoeAt <= S.boltMissMs then return settled end
  m.n = 0
  local keep = {}
  for _, p in ipairs(m.pending or {}) do if p.kind == "hecatomb" then keep[#keep + 1] = p end end
  m.pending = keep
  return true
end

-- The target died: its pending checks (bolt or Hecatomb) are settled as hits, and its Weakened Blood mark is gone.
function M.note_dead(st, id)
  local m = st.miss[id]
  if m then m.pending = {}; m.n = 0; m.finishTried = nil end
  st.marks[id] = nil
end
-- "[Critical hit! ][Overpower! ][Sneak Attack! ]You <verb> <name> for N points with <spell>.[ Your critical hit was avoided with
-- their augmentation!]": the caster's per-hit line for every damaging spell projectile (SpellProjectile.cs). Anchored, so a
-- player saying it in chat cannot spoof it. Returns { name, spell, amount, hecatomb } or nil.
function M.parse_spell_hit(text)
  if type(text) ~= "string" then return nil end
  local s = rtrim(text)
  for _, pre in ipairs({ "Critical hit! ", "Overpower! ", "Sneak Attack! " }) do
    if starts_with(s, pre) then s = s:sub(#pre + 1) end
  end
  -- a warded target adds " (Ward: 1,234 remaining)" or " (Ward shattered)" AFTER the crit-protection note (WardEffect.FormatHitSuffix)
  local w = rfind(s, " (Ward")
  if w then
    local tail = s:sub(w)
    if tail == " (Ward shattered)" or (starts_with(tail, " (Ward: ") and ends_with(tail, " remaining)")) then s = s:sub(1, w - 1) end
  end
  local suffix = " Your critical hit was avoided with their augmentation!"
  if #s > #suffix and ends_with(s, suffix) then s = s:sub(1, #s - #suffix) end
  if not starts_with(s, "You ") then return nil end
  local pw = rfind(s, " points with ")
  if not pw then return nil end
  local spell = s:sub(pw + #" points with ")
  if not ends_with(spell, ".") then return nil end
  spell = spell:sub(1, #spell - 1)
  if spell == "" then return nil end
  local before = s:sub(1, pw - 1)
  local fi = rfind(before, " for ")
  if not fi then return nil end
  local amount = before:sub(fi + 5)
  if not amount:find("^%d+$") then return nil end
  local head = before:sub(5, fi - 1)                  -- "<verb> <name>"
  local sp = head:find(" ", 1, true)
  if not sp then return nil end
  if not head:sub(1, sp - 1):find("^%a+$") then return nil end
  local name = head:sub(sp + 1)
  if name == "" then return nil end
  return { name = name, spell = spell, amount = tonumber(amount), hecatomb = string.lower(spell):find("martyr's hecatomb", 1, true) ~= nil }
end

-- A Hecatomb hit line is a hit for the oldest pending Hecatomb check at a target of that name (cast sent no later than the
-- line, no more than twice boltMissMs before). Names are all the line carries: with other same-name monsters about (not
-- rec.unique) the line may be the AoE copy on one of THEM, so it settles the check only if the check's own target also lost
-- HP since the cast (m.lastDropAt). A pet's damage alone is never a line, so it never settles anything.
-- May a hit line naming a swarm's common name settle this check? Yes when the monster is alone, when its own HP fell since the
-- cast, or when no health sample of it has arrived since the cast (then there is nothing to wait for and the line is all there is).
local function own_hp_evidence(m, rec, castAt)
  if rec.unique then return true end
  if m.lastDropAt ~= nil and m.lastDropAt >= castAt - 200 then return true end
  return m.lastSampleAt == nil or m.lastSampleAt < castAt - 200
end

function M.settle_hec_hit(st, S, rec)
  local bestM, bestI, bestT
  for _, m in pairs(st.miss) do
    if m.name == rec.name and m.pending then
      for i, p in ipairs(m.pending) do
        if p.kind == "hecatomb" and rec.t >= p.t - 200 and rec.t - p.t <= 2 * S.boltMissMs
           and own_hp_evidence(m, rec, p.t)
           and (bestT == nil or p.t < bestT) then
          bestM, bestI, bestT = m, i, p.t
        end
      end
    end
  end
  if not bestM then return false end
  table.remove(bestM.pending, bestI)
  bestM.n = 0
  return true
end

-- A chat line. sameFn(name) = how many living monsters of that name stand about (nil = 1). Returns true when it settled a check.
function M.note_spell_hit(st, S, text, now, sameFn)
  local h = M.parse_spell_hit(text)
  if not h or not h.hecatomb then return false end
  st.hitLineSeen = true
  local rec = { name = h.name, t = now, unique = ((sameFn and sameFn(h.name)) or 1) <= 1 }
  if M.settle_hec_hit(st, S, rec) then return true end
  -- the line can beat ctx.last: hold it for the Hecatomb that registers next
  local keep = {}
  for _, r in ipairs(st.hecHits) do if now - r.t < 2 * S.boltMissMs then keep[#keep + 1] = r end end
  keep[#keep + 1] = rec
  while #keep > 10 do table.remove(keep, 1) end
  st.hecHits = keep
  return false
end

-- A Hecatomb just registered (sent at castAt): settle it with a held hit line sent no earlier than the cast.
function M.consume_hec_hit(st, S, m, castAt, now)
  local keep, used = {}, false
  for _, r in ipairs(st.hecHits) do
    if now - r.t >= 2 * S.boltMissMs then
      -- expired
    elseif not used and r.name == m.name and r.t >= castAt - 200 and own_hp_evidence(m, r, castAt) then
      used = true
    else
      keep[#keep + 1] = r
    end
  end
  st.hecHits = keep
  if used and m.pending and #m.pending > 0 and m.pending[#m.pending].kind == "hecatomb" then
    table.remove(m.pending)
    m.n = 0
  end
  return used
end

-- The server sends "<name> resists your spell" (chat type Magic) when a spell's resist roll succeeds, and for a
-- projectile that roll happens on arrival, so the bolt was NOT obstructed. Settle the newest pending bolt of the
-- target with that name as reached: drop it from pending and reset that target's miss counter, like note_drop.
-- Several same-name targets: the one whose newest pending bolt is most recent and still inside boltMissMs.
-- A line with no matching pending bolt is ignored. Returns true when a bolt was settled.
function M.note_resist(st, S, name, now)
  if type(name) ~= "string" or name == "" then return false end
  -- A pending Hecatomb check at a target of that name: the resist proves the Hecatomb reached it (settled as a hit). Before
  -- the AoE guard below, which exists for bolts: a Hecatomb is itself the AoE. A resist that beat ctx.last is held for it.
  for _, m in pairs(st.miss) do
    if m.name == name and m.pending then
      for i = #m.pending, 1, -1 do
        local p = m.pending[i]
        -- only when nothing else of ours could have produced the line: no bolt / Harm after the Hecatomb on this target, no
        -- later AoE (Raven's Fury), no script drain in flight at that name
        local clean = (m.lastBoltAt or -math.huge) <= (m.lastHecAt or -math.huge)
          and (st.lastAoeAt == nil or st.lastAoeAt <= (m.lastHecAt or -math.huge) + 500)
          and not (st.watch and st.watch.name == name) and not (st.drain and st.drain.name == name)
        if p.kind == "hecatomb" and now - p.t < S.boltMissMs and clean then
          table.remove(m.pending, i); m.n = 0
          return true
        end
      end
    end
  end
  local lastSeq0 = (st.lastSeq and st.lastSeq.attack) or 0
  for seq, d in pairs(st.decisions and st.decisions.attack or {}) do
    if seq > lastSeq0 and d.tag == "hecatomb" and d.name == name then
      st.earlyResists = st.earlyResists or {}
      st.earlyResists[#st.earlyResists + 1] = { name = name, t = now }
      while #st.earlyResists > 10 do table.remove(st.earlyResists, 1) end
      return false
    end
  end
  -- The server sends this line for ANY resisted spell, so refuse it while another of our spells could have
  -- produced it: an AoE cast within boltMissMs, or a script drain on a same-name target in flight.
  if st.lastAoeAt and now - st.lastAoeAt <= S.boltMissMs then return false end
  if (st.watch and st.watch.name == name) or (st.drain and st.drain.name == name) then return false end
  local best, bestT
  for _, m in pairs(st.miss) do
    local n = m.pending and #m.pending or 0
    if m.name == name and n > 0 then
      local t = m.pending[n].t
      if now - t < S.boltMissMs and (bestT == nil or t > bestT) then best, bestT = m, t end
    end
  end
  if best then
    table.remove(best.pending)
    best.n = 0
    return true
  end
  -- No registered bolt yet: the resist may have beaten ctx.last. Hold it when a bolt answered for this name is
  -- still unprocessed (an armed decision newer than the last processed seq); it is applied on registration.
  local armed = false
  local lastSeq = (st.lastSeq and st.lastSeq.attack) or 0
  for seq, d in pairs(st.decisions and st.decisions.attack or {}) do
    if seq > lastSeq and d.tag == "bolt" and d.name == name then armed = true; break end
  end
  if not armed then return false end
  st.earlyResists = st.earlyResists or {}
  local keep = {}
  for _, r in ipairs(st.earlyResists) do
    if now - r.t < S.boltMissMs then keep[#keep + 1] = r end
  end
  keep[#keep + 1] = { name = name, t = now }
  while #keep > 10 do table.remove(keep, 1) end
  st.earlyResists = keep
  return false
end

-- A bolt on `m` was just registered from ctx.last. Consume the oldest held early resist for its name that is
-- still inside boltMissMs and NOT older than the bolt's cast time (a resist that predates the cast cannot be
-- its resist), and settle the bolt as reached. One resist line credits at most one bolt.
function M.apply_early_resist(st, S, m, now, castAt)
  local list = st.earlyResists
  if not list or not m.name then return false end
  local keep, used = {}, false
  for _, r in ipairs(list) do
    if now - r.t >= S.boltMissMs then
      -- expired: dropped
    elseif not used and r.name == m.name and (castAt == nil or r.t >= castAt) then
      used = true
    else
      keep[#keep + 1] = r
    end
  end
  st.earlyResists = keep
  if not used then return false end
  table.remove(m.pending)
  m.n = 0
  return true
end

-- Parse a chat line; returns the resisting monster's name or nil.
function M.resist_name(text, chatType)
  if type(text) ~= "string" then return nil end
  if chatType ~= nil and chatType ~= 7 then return nil end     -- ChatType.Magic
  local s = rtrim(text)
  if ends_with(s, ".") then s = s:sub(1, #s - 1) end
  local suf = " resists your spell"
  if #s <= #suf or not ends_with(s, suf) then return nil end
  return s:sub(1, #s - #suf)
end

-- m = { n = consecutive misses, harmUntil, pending = { {t, ratio}, ... } }. Each pending bolt that is
-- boltMissMs old without an HP drop is a miss (a drop compared at resolve time is ignored when an AoE cast
-- touched the window). boltMissCount misses in a row switch the target to Harm for harmFallbackMs.
function M.resolve_miss(m, S, now, ratio, lastAoeAt, strict)
  if not S.boltMissFallback or not m.pending then return end
  local keep = {}
  for i, p in ipairs(m.pending) do
    if now - p.t >= S.boltMissMs then
      local contaminated = p.kind ~= "hecatomb" and lastAoeAt ~= nil and (lastAoeAt + S.boltMissMs >= p.t)
      if (not contaminated) and ratio < p.ratio - 0.000001 and not (strict and p.kind == "hecatomb") then
        m.n = 0
      else
        if m.lastMissAt and now - m.lastMissAt > MISS_AGE_MS then m.n = 0 end
        m.n = m.n + 1
        m.lastMissAt = now
        if M.miss_log then M.miss_log(p.kind or "bolt", m, p, now) end
      end
      if m.n >= S.boltMissCount then
        m.harmUntil = now + S.harmFallbackMs
        m.n = 0
        keep = {}
        break
      end
    else
      keep[#keep + 1] = p
    end
  end
  m.pending = keep
end

---------------------------------------------------------------------------------------------------
-- Decision bookkeeping from ctx.last. st = M.new_state(): everything the handlers remember.
---------------------------------------------------------------------------------------------------
function M.new_state()
  return {
    hc = {},            -- health cache: id -> {ratio, cur, max, t}
    miss = {},          -- per-target bolt-miss state
    failUntil = {},     -- drain candidate id -> clock() until which it is skipped
    decisions = { attack = {}, heal = {} },   -- kind -> request seq -> what we answered { tag, spell, target, ratio0 }
    lastSeq = {},       -- kind -> highest ctx.last.seq already processed
    maxCtxSeq = nil,    -- highest ctx.seq seen (RynthAi's seq is ONE counter across both kinds)
    watch = nil,        -- provisional drain watch armed at decision time { seq, target, hp0, maxHp }
    drain = nil,        -- confirmed drain check { target, at, hp0, maxHp }
    lastAoeAt = nil,    -- clock() of the last Raven's Fury / Hecatomb RynthAi used
    spellFail = {},     -- spell id (heal / Stamina to Health refusals on the old contract, any 0x400 refusal) -> clock() until which RynthAi's refusal keeps it off our picks
    cast = {},          -- target id -> last single-target cast of ours { spell, at } awaiting its HP drop
    aoePrev = {},       -- seq -> { prev, at }: lastAoeAt before an AoE answer, to restore it if the cast is refused
    newContract = false,-- latched when RynthAi's final-ctx.last / ctx.pending contract is seen (M.note_contract)
    dmg = {},           -- spell id -> last DMG_SAMPLES observed damages (absolute HP)
    oor = {},           -- "spell:target" -> clock() until which a 0x550 (out of range) refusal benches the pair
    rangeCap = {},      -- range formula "const:mod" -> { d, t }: a refused distance caps that range (M.note_out_of_range)
    marks = {},         -- Weakened Blood: target id -> { name, untilAt }: when our mark on it runs out (bounded, M.wb_set)
    wbCasts = {},       -- Weakened Blood: our recent Harm / Drain casts that resolved { id, name, at, credited, prev, newUntil }
    hitLineSeen = false,-- the server's "You <verb> <name> for N points with Martyr's Hecatomb ..." line has been seen this session (not persisted)
    hecHits = {},       -- Hecatomb hit lines that beat ctx.last { name, t, unique }
    chKnown = false,    -- Crimson Harvest learned (a drain cast struck a second monster); persisted by the glue, cleared by /bm reset
    wbStrikeSeq = 0,    -- highest answer seq that has anchored a gain-line record (one answer, one record)
    wbStrike = nil,     -- the drain cast whose per-strike gain lines are arriving { primary, pname, seen, names, order, n, last, primarySeen }
    mons = {},          -- ctx.monsters of the last request { id, distance }, for placing a strike by name
    wbProv = {},        -- Weakened Blood: target id -> { name, at }: a heal-handler drain answered but not yet reported back
    wbResists = {},     -- Weakened Blood: recent "<name> resists your spell" lines { name, t }
    wbKnown = false,    -- this character has the ability (its takes-hold line was seen; persisted by the glue)
    wbSeconds = nil,    -- mark length in seconds as the takes-hold line reported it (else weakenedBloodDurationS)
    fight = nil,        -- RynthAi's fight target as last seen { id, name }
  }
end

local SPELL_FAIL_MS = 600000   -- RynthAi remembers a component-less spell for 600 s; so do we
local DMG_WINDOW_MS = 4000   -- a drop this soon after our single-target cast is credited to it
local DMG_SAMPLES = 10       -- samples kept per set
local DMG_MIN_SAMPLES = 3    -- samples needed before the learned damage is trusted
local DMG_MAX_AGE_MS = 600000   -- samples older than this are ignored (10 minutes)
local DMG_OUTLIER = 0.5      -- a new sample below this fraction of the median is ignored

-- Samples live in st.dmg[key] = { {d, t}, ... }. Key = spell id (all targets) and spell .. ":" .. target name.
local function fresh(list, now)
  local out = {}
  for _, s in ipairs(list or {}) do
    if not (now and s.t and now - s.t > DMG_MAX_AGE_MS) then out[#out + 1] = s end
  end
  return out
end

local function median_of(list)
  local v = {}
  for i, s in ipairs(list) do v[i] = s.d end
  table.sort(v)
  local n = #v
  if n % 2 == 1 then return v[(n + 1) / 2] end
  return (v[n / 2] + v[n / 2 + 1]) / 2
end

local function add_sample(st, key, dmg, now)
  local list = fresh(st.dmg[key], now)
  if #list >= DMG_MIN_SAMPLES and dmg < DMG_OUTLIER * median_of(list) then
    st.dmg[key] = list
    return
  end
  list[#list + 1] = { d = dmg, t = now }
  while #list > DMG_SAMPLES do table.remove(list, 1) end
  st.dmg[key] = list
end

-- Record one observed damage of `spell` (on a target called `name`, if known) at clock `now`.
function M.record_damage(st, spell, dmg, name, now)
  add_sample(st, spell, dmg, now)
  if name and name ~= "" then add_sample(st, spell .. ":" .. name, dmg, now) end
end

-- Median recorded damage of `spell` for a target called `name`, or nil with fewer than DMG_MIN_SAMPLES fresh
-- samples. A known name uses only that name's samples (another monster's resistances say nothing about this
-- one); with no name the all-targets set is used. The median plus the outlier rule and the ageing keep one
-- stray sample (a DoT tick, another player's hit, a resisted roll) from locking the finisher out.
function M.learned_damage(st, spell, name, now)
  local key = spell
  if name and name ~= "" then key = spell .. ":" .. name end
  local list = fresh(st.dmg[key], now)
  if #list < DMG_MIN_SAMPLES then return nil end
  return median_of(list)
end

-- Arm (or note) what was just ANSWERED, so attribution does not depend on when the host reports it back:
-- a single-target answer arms a pending cast on its target; an AoE answer muddies the damage window now.
function M.arm_cast(st, act, seq, name, now)
  if not act then return end
  if act.tag == "raven" or act.tag == "hecatomb" then
    st.aoePrev[seq or 0] = { prev = st.lastAoeAt, at = now }
    for s in pairs(st.aoePrev) do if seq and s < seq - 16 then st.aoePrev[s] = nil end end
    st.lastAoeAt = now
  elseif act.tag == "bolt" or act.tag == "harm" then
    st.cast[act.target] = { spell = act.spell, at = now, seq = seq, name = name }
  elseif act.tag == "opener" then
    -- the opener's own HP drop must not be recorded as the damage of a bolt / Harm armed just before it
    local c = st.cast[act.target]
    if c then
      if c.seq then c.used = true else st.cast[act.target] = nil end
    end
  end
end

-- A health sample on `id` went oldRatio -> newRatio with absolute max `max` (0 = unknown). When our own
-- single-target cast on that target is recent and no AoE cast muddies the window, the drop is that cast's
-- damage. The pending cast is consumed once a drop is seen (an answer-armed one stays, marked used, until
-- ctx.last reports its seq). Returns the damage recorded, or nil.
function M.note_damage(st, id, oldRatio, newRatio, max, now)
  local c = st.cast[id]
  if not c or c.used then return nil end
  if newRatio >= oldRatio - 0.000001 then return nil end       -- not a drop: keep waiting
  if c.seq then c.used = true else st.cast[id] = nil end
  if now - c.at > DMG_WINDOW_MS then return nil end
  if st.lastAoeAt and now - st.lastAoeAt <= DMG_WINDOW_MS then return nil end
  if newRatio <= 0 or not max or max <= 0 then return nil end    -- a kill is truncated damage
  local dmg = (oldRatio - newRatio) * max
  if dmg < 1 then return nil end
  M.record_damage(st, c.spell, dmg, c.name, now)
  return dmg
end

-- Remember what was answered for request `seq` of `kind` so ctx.last can be interpreted when it comes back.
-- Kept per kind: the seq counter is shared, so one kind's progress must never purge the other's records.
-- Session-only accounting. Reuse the hook's decision/acknowledgement and the
-- immutable snapshots that support already reads. No extra actions or polling.
function M.newMeter()
  return {epoch={},h=0,s=0,helpH=0,helpS=0,avatar=0,heals=0,normal=0,help=0,
          paired=0,gainH=0,gainS=0,history={},refresh=0}
end
M.meter=M.newMeter()

function M.meterTime(z,now,support)
  -- Attribute only gaps between successive decisions in a continuous fight.
  local gap=now-(z.at or now)
  if gap>0 and gap<=5000 then
    local k=z.support and "help" or "normal"
    z[k]=z[k]+gap
  end
  z.at=now;z.support=support
end

function M.meterRequest(z,d,rows,now)
  M.meterTime(z,now,d.support)
  local v=d.spell==1249 and "s" or LADDER_OF[d.spell]=="drain" and "h"
  if not v then return end
  -- Never attribute one vitals change to two consecutive drains.
  z.open=nil
  local w={epoch=z.epoch,v=v,start=now,support=d.support}
  d.window=w
  if rows then
    for _,m in ipairs(rows) do
      if m.near then
        w.before=w.before or {}
        w.before[m.id]=m
      end
    end
    if w.before then z.open=w end
  end
end

function M.meterSample(z,rows,at)
  local w=z.open
  if not w then return end
  local dt=at-w.start
  if dt>3000 then z.open=nil;return end
  if dt<500 then return end
  for _,m in ipairs(rows) do
    local b=w.before[m.id]
    if b and m.near and b.stamp~=m.stamp then
      -- Keep the most recent changed reading for each fellow, not every tick.
      w.after=w.after or {}
      w.after[m.id]=m
    end
  end
end

function M.meterResult(z,d,last)
  local w=d and d.window
  if not w or w.epoch~=z.epoch then return end
  d.window=nil
  if z.open==w then z.open=nil end
  if last.err~=0 or d.spell~=last.spell or d.target~=last.target then return end
  local v=w.v
  z[v]=z[v]+1
  if w.support then
    local k=v=="h" and "helpH" or "helpS"
    z[k]=z[k]+1
  end
  local changes={}
  if w.after then
    z.paired=z.paired+1
    for id,m in pairs(w.after) do
      local b=w.before[id]
      local delta=m[v]-b[v]
      local k=v=="h" and "gainH" or "gainS"
      z[k]=z[k]+math.max(0,delta)
      changes[#changes+1]={name=b.name,h=b.h,s=b.s,h2=m.h,s2=m.s,delta=delta}
    end
    table.sort(changes,function(a,b)return a.delta>b.delta end)
  end
  table.insert(z.history,1,{v=v,changes=changes,at=w.start})
  z.history[9]=nil
  z.page=1;z.refresh=0
end

function M.meterChat(z,text)
  local amount
  if text:sub(1,8)=="You heal" then
    amount=text:match("^You heal Allegiance Avatar for ([%d,]+) health points?%.?$")
  elseif text:sub(1,9)=="With Adja" then
    amount=text:match("^With Adja's Gift you restore ([%d,]+) points? of health to Allegiance Avatar%.?$")
  end
  if amount then
    local n=tonumber((amount:gsub(",","")))
    if n and n>0 then z.avatar=z.avatar+n;z.heals=z.heals+1 end
  end
end

function M.renderMeter(z,ui,now)
  if not ui.CollapsingHeader("Support statistics",0) then return end
  if not z.lines or now>=z.refresh then
    z.refresh=now+1000
    local function duration(ms)
      return string.format("%d:%02d",math.floor(ms/60000),math.floor(ms/1000)%60)
    end
    z.lines={
      "Confirmed drains   Health "..z.h.."   Stamina "..z.s,
      "For support   Health "..z.helpH.."   Stamina "..z.helpS,
      "Avatar   "..z.avatar.." HP confirmed ("..z.heals.." heals)",
      "Est. active time   Support "..duration(z.help).."   Normal "..duration(z.normal),
      "Party gains after "..z.paired.." paired drains",
      "HP +"..z.gainH.."   Stam +"..z.gainS.." percentage points",
      "Other healing and regen can contribute."
    }
  end
  for _,line in ipairs(z.lines) do ui.Text(line) end
  if #z.history>0 then
    if ui.Button("Newer") then z.page=math.max(1,z.page-1) end
    ui.SameLine()
    if ui.Button("Older") then z.page=math.min(#z.history,z.page+1) end
    local entry=z.history[z.page]
    ui.SameLine();ui.Text((entry.v=="h" and "Health" or "Stamina").." "..z.page.."/"..#z.history)
    if #entry.changes==0 then ui.Text("No fresh paired reading") end
    for _,m in ipairs(entry.changes) do
      if not m.line then m.line=m.name.."   HP "..m.h.." -> "..m.h2.."%   Stam "..m.s.." -> "..m.s2.."%" end
      ui.Text(m.line)
    end
  end
  if ui.Button("Reset support stats") then M.meter=M.newMeter() end
end

function M.record_decision(st, kind, seq, d)
  if not seq then return end
  local dk = st.decisions[kind]
  if not dk then dk = {}; st.decisions[kind] = dk end
  dk[seq] = d
  local old = {}
  for k in pairs(dk) do if k < seq - 64 then old[#old + 1] = k end end
  for _, k in ipairs(old) do dk[k] = nil end
end

-- Arm the provisional drain watch when a drain is ANSWERED (not yet known to be cast). Own HP seen from now on
-- is tracked, so a heal that lands and is followed by damage before the next request still counts.
function M.arm_watch(st, seq, target, hp0, name)
  if not seq or not target or hp0 == nil then st.watch = nil; return end
  st.watch = { seq = seq, target = target, hp0 = hp0, maxHp = hp0, name = name }
end

-- RynthAi restarted its counter (a reload): every seq-keyed record refers to a dead numbering. Called with
-- each ctx.seq. Returns true when state was reset.
function M.note_ctx_seq(st, seq)
  if type(seq) ~= "number" then return false end
  local reset = st.maxCtxSeq ~= nil and seq < st.maxCtxSeq
  if reset then
    st.lastSeq = {}
    st.decisions = { attack = {}, heal = {} }
    st.watch, st.drain = nil, nil
    st.aoePrev = {}
    st.cast = {}
    st.earlyResists = nil
    st.wbProv = {}
    st.wbStrike, st.wbStrikeSeq = nil, 0
    for _, m in pairs(st.miss) do m.pending = {}; m.n = 0; m.lastBoltAt = nil end
    st.maxCtxSeq = seq
  elseif st.maxCtxSeq == nil or seq > st.maxCtxSeq then
    st.maxCtxSeq = seq
  end
  return reset
end

-- Put an AoE answer's lastAoeAt back to what it was before the (refused) cast stamped it.
local function restore_aoe(st, seq)
  local rec = st.aoePrev[seq]
  if rec and st.lastAoeAt == rec.at then st.lastAoeAt = rec.prev end
  st.aoePrev[seq] = nil
end

-- Which RynthAi combat-hook contract is in force. Since 2026-10-10 ctx.last is the most recent RESOLVED cast and is
-- final (err is always present once a cast resolved, nil only on a timeout), ctx.pending is the cast in flight, and a
-- decline or reject is never reported. Older RynthAi: ctx.last is the last decision used (spell 0 = declined or
-- rejected), with no err and no ctx.pending. The new contract is latched on its first sign (a pending table or a numeric
-- err); until then the old paths stay in force.
function M.note_contract(st, ctx)
  if st.newContract then return true end
  if type(ctx) ~= "table" then return false end
  local last = ctx.last
  if type(ctx.pending) == "table" or (type(last) == "table" and type(last.err) == "number") then st.newContract = true end
  return st.newContract == true
end

local ERR_NO_MANA = 0x401     -- UseDone: not enough mana
local NO_MANA_MS = 10000      -- a heal rung that could not be afforded is skipped (next lower rung) for this long

-- OLD contract only: ctx.last.spell == 0 means RynthAi declined or rejected our answer. What each answer needed:
--   * a drain target that was rejected (not in ctx.monsters, not attackable) cools for DRAIN_REJECT_MS;
--   * a Raven's Fury / Hecatomb stamp is taken back;
--   * a heal / Stamina to Health rung RynthAi refused (no components) is kept off our picks for SPELL_FAIL_MS.
-- The new contract never reports a decline or reject, so none of this can be told apart there: only the stamp we set
-- ourselves is taken back (see the seq mismatch in process_last). A rejected target or a component-less rung is then
-- RynthAi's to handle: it casts its own choice for the request and parks a refused level for 600 s itself.
local function answer_declined(st, d, seq, now)
  if not d then return end
  if d.tag == "drain" and d.target then st.failUntil[d.target] = now + DRAIN_REJECT_MS end
  if d.tag == "raven" or d.tag == "hecatomb" then restore_aoe(st, seq) end
  if (d.tag == "heal" or d.tag == "stam") and d.spell and d.spell ~= 0 then st.spellFail[d.spell] = now + SPELL_FAIL_MS end
end

-- New contract only. A request's watch or armed cast whose seq W is neither in flight (ctx.pending.seq) nor resolved
-- (ctx.last.seq >= W) by the time a LATER request arrives was never cast (declined or rejected, RynthAi cast
-- nothing under that seq): drop it now rather than age it out. A cast we armed at answer time gets the real send
-- time from ctx.pending.
function M.settle_inflight(st, kind, ctx)
  local pend = ctx.pending
  local pseq = type(pend) == "table" and pend.seq or nil
  local last = ctx.last
  local lseq = (type(last) == "table" and last.seq) or 0
  local cseq = ctx.seq
  local function gone(w) return type(w) == "number" and type(cseq) == "number" and w < cseq and pseq ~= w and lseq < w end
  -- a never-sent answer is no cast of ours: flagged, so it cannot anchor a Weakened Blood record or take its attribution
  -- (kept, not deleted: should its cast resolve after all, process_last still needs the decision)
  for w, d in pairs(st.decisions[kind] or {}) do if gone(w) then d.orphan = true end end
  if kind == "attack" then
    for id, c in pairs(st.cast) do
      if c.seq and gone(c.seq) then st.cast[id] = nil end
    end
    if pseq and type(pend.target) == "number" then
      local c = st.cast[pend.target]
      if c and c.seq == pseq and type(pend.at) == "number" then c.at = pend.at end
    end
  elseif kind == "heal" then
    if st.watch and gone(st.watch.seq) then st.watch = nil end
  end
end

-- Interpret ctx.last once per new seq. Returns the ladder name of the spell RynthAi used (or "declined"),
-- "refused" when the cast never went off, or nil when there is nothing new.
function M.process_last(st, S, kind, ctx, now)
  M.note_ctx_seq(st, ctx and ctx.seq)
  if M.note_contract(st, ctx) then M.settle_inflight(st, kind, ctx) end
  local last = ctx and ctx.last
  if type(last) ~= "table" then return nil end
  local seq = last.seq or 0
  if seq == 0 then return nil end
  if seq <= (st.lastSeq[kind] or 0) then return nil end
  st.lastSeq[kind] = seq
  local dk = st.decisions[kind] or {}
  st.decisions[kind] = dk
  local d = dk[seq]
  if d and d.window then pcall(M.meterResult,M.meter,d,last) end
  local stale = {}
  for k in pairs(dk) do if k <= seq then stale[#stale + 1] = k end end
  for _, k in ipairs(stale) do dk[k] = nil end
  -- the heal slot has reported this drain back: the provisional mark gives way to the real answer (credited below on err 0)
  if d and d.tag == "drain" and st.wbProv then st.wbProv[d.target] = nil end

  local w = st.watch
  if w and kind == "heal" and w.seq <= seq then st.watch = nil end   -- settled below, or dropped
  -- ctx.last.err is the cast's UseDone error (0 = done, nil = no answer could be read). A non-zero code means the cast
  -- did NOT go off (0x1D too busy while the server stalls is the live case; 0x401 not enough mana; 0x402 fizzled): no
  -- bolt check, no finisher input, no drain watch, no AoE stamp. Mostly nothing is benched: the spell and target were
  -- fine. The exceptions: not enough mana steps a heal rung down for a moment, out of range benches the spell at that
  -- target, and 0x400 (no components) benches the spell itself, of any tag, for SPELL_FAIL_MS. RynthAi parks a
  -- component-less script spell for 600 s and rejects it silently, so this error is the only signal we ever get.
  local err = last.err
  -- a negative value (-1) means no UseDone could be read, exactly like nil: never a refusal, never a confirmation
  local errNum = (type(err) == "number" and err == err and err >= 0) and err or nil
  if errNum and errNum ~= 0 then
    for id, c in pairs(st.cast) do if c.seq == seq then st.cast[id] = nil end end
    if d and (d.tag == "raven" or d.tag == "hecatomb") then restore_aoe(st, seq) end
    if errNum == ERR_NO_MANA and d and (d.tag == "heal" or d.tag == "stam") and d.spell and d.spell ~= 0 then
      st.spellFail[d.spell] = now + NO_MANA_MS
    end
    -- no components: the spell cannot be cast at all until the player restocks, whatever it was and whoever chose it
    if errNum == M.ERR_NO_COMPONENTS then
      local bs = (type(last.spell) == "number" and last.spell ~= 0) and last.spell or (d and d.spell)
      if type(bs) == "number" and bs ~= 0 then st.spellFail[bs] = now + SPELL_FAIL_MS end
    end
    -- out of range: that spell at that target is benched (and a skill-scaled spell's range capped at the distance we
    -- answered at, when this is exactly the cast we answered); the next request picks something that reaches
    if errNum == M.ERR_OUT_OF_RANGE then
      local sp, tg = last.spell, last.target
      if type(sp) == "number" and sp ~= 0 and type(tg) == "number" and tg ~= 0 then
        local dist = (d and d.spell == sp and d.target == tg) and d.dist or nil
        M.note_out_of_range(st, sp, tg, dist, now)
      end
    end
    return "refused"
  end
  -- a confirmed cast (err 0) of exactly what we answered proves its range reached the answer-time distance
  if errNum == 0 and d and d.dist and d.spell == last.spell and d.target == last.target then
    M.note_in_range(st, last.spell, d.dist, now)
  end
  local spell = last.spell or 0
  if spell == 0 then
    -- old contract: declined or rejected. An answered cast that never happened: disarm it.
    for id, c in pairs(st.cast) do if c.seq == seq then st.cast[id] = nil end end
    answer_declined(st, d, seq, now)
    return "declined"
  end
  -- new contract: RynthAi cast something else under the seq we answered (it rejected or replaced our answer): the AoE
  -- stamp set at answer time is not a cast of ours
  if d and d.spell and d.spell ~= 0 and spell ~= d.spell and (d.tag == "raven" or d.tag == "hecatomb") then restore_aoe(st, seq) end
  local name = LADDER_OF[spell]
  local target = last.target or 0
  -- Weakened Blood: exactly the Harm / Drain we answered went off. New contract: err 0 says so (nil = no answer, not
  -- credited); old contract has no err, and a used decision is taken as landed.
  -- (RynthAi's ctx.last is per kind: a request only ever carries its OWN kind's last cast, so the decision looked up
  -- above is the right one. A heal-handler drain is therefore credited only when a HEAL request brings it back; until
  -- then the provisional entry st.wbProv stands in for it, see M.wb_left_eff.)
  if d and d.spell == spell and d.target == target and target ~= 0
     and (d.tag == "opener" or d.tag == "harm" or d.tag == "drain")
     and (errNum == 0 or (errNum == nil and not st.newContract)) then
    M.wb_note_cast(st, S, target, d.name, last.at or now, now, spell, seq)
  end
  -- the answer-armed cast for this seq: a different spell/target than answered disarms it
  for id, c in pairs(st.cast) do
    if c.seq == seq and (spell ~= c.spell or target ~= id) then st.cast[id] = nil end
  end
  -- an opener's Harm is not a bolt-family sample: no damage learning from it (it is not armed either, see arm_cast)
  local isOpener = d ~= nil and d.tag == "opener" and d.spell == spell
  if (name == "bolt" or name == "harm") and target ~= 0 and not isOpener then
    local c = st.cast[target]
    if c and c.seq and c.seq >= seq then
      -- armed at answer time: confirm (and retire it when its drop was already credited); a newer answer keeps it
      if c.seq == seq then
        c.at = last.at or c.at
        if c.used then st.cast[target] = nil end
      end
    else
      st.cast[target] = { spell = spell, at = last.at or now, name = d and d.name }
    end
  end
  if name == "bolt" then
    local m = st.miss[target]
    if not m then m = M.new_miss(); st.miss[target] = m end
    local ratio0 = d and d.ratio0
    if ratio0 == nil then
      local e = st.hc[target]
      ratio0 = e and e.ratio or 1
    end
    M.register_bolt(m, last.at or now, ratio0, d and d.name)
    M.apply_early_resist(st, S, m, now, last.at)
  elseif name == "raven" or name == "hecatomb" then
    if name=="raven" then st.lastRaven=now end
    st.lastAoeAt = last.at or now
    if name == "hecatomb" and target ~= 0 then
      -- judge the Hecatomb at ITS target only (other monsters it hit count neither way): a pending check like a bolt's
      local m = st.miss[target]
      if not m then m = M.new_miss(); st.miss[target] = m end
      local ratio0 = d and d.ratio0
      if ratio0 == nil then
        local e = st.hc[target]
        ratio0 = e and e.ratio or 1
      end
      M.register_bolt(m, last.at or now, ratio0, d and d.name, "hecatomb")
      M.apply_early_resist(st, S, m, now, last.at)
      M.consume_hec_hit(st, S, m, last.at or now, now)
    end
  elseif name == "drain" then
    st.lastDrain=now
    if w and w.seq == seq then   -- the watch armed for exactly this request: it was consumed
      st.drain = { target = target, at = last.at or now, hp0 = w.hp0, maxHp = w.maxHp, name = w.name }
    end
  end
  return name
end

-- Feed an own-HP sample (any consistent unit). The provisional watch collects without a window; a confirmed
-- drain only counts samples up to DRAIN_CHECK_MS (+ one loop pass) after it was cast.
function M.drain_sample(st, hp, now)
  if hp == nil then return end
  local w = st.watch
  if w and hp > w.maxHp then w.maxHp = hp end
  local p = st.drain
  if p and hp > p.maxHp and (now == nil or now <= p.at + DRAIN_CHECK_MS + DRAIN_SAMPLE_SLACK_MS) then p.maxHp = hp end
end

-- Settle the pending drain check once DRAIN_CHECK_MS has passed. Returns "ok", "failed" or nil (not due).
-- A drain that consumed but did not raise own HP puts its target on drainFailCooldownMs.
function M.drain_check(st, S, now)
  local p = st.drain
  if not p then return nil end
  if now - p.at < DRAIN_CHECK_MS then return nil end
  st.drain = nil
  if p.maxHp > p.hp0 then return "ok" end
  st.failUntil[p.target] = now + S.drainFailCooldownMs
  return "failed"
end

---------------------------------------------------------------------------------------------------
-- Weakened Blood. A landed Harm Other / Drain Health Other (any level) marks the target for 20 s, and while it is marked
-- the target takes more life damage (Harm, Hecatomb, Raven Fury and Bloodstone Bolt benefit; a Drain only applies). The
-- server tells the caster only when the mark FIRST takes hold, so a refresh is tracked from our own casts.
---------------------------------------------------------------------------------------------------
local WB_RESIST_MS = 4000       -- a resist line up to this long after a cast's SEND time (ctx.last.at) is that cast's: the server resolves
                              -- only after the turn and the windup
local WB_RESIST_PRE_MS = 200    -- ...and one this much before the stamp still is (clock slack)
local WB_TAKEBACK_MS = 600       -- a resist line this soon after ctx.last credited a cast (seenAt) takes the credit back; later ones are
                              -- some other spell's (a bolt's resist must not cancel a landed opener)
local WB_STRIKE_MS = 1000        -- the gain lines of one drain cast arrive together (one server tick, plus delivery jitter); a longer gap starts a new
                              -- cast record. Casts are always further apart than this (a drain takes well over a second).
local WB_CH_MAX_TARGETS = 4      -- class_ability_crimsonharvest_max_targets: secondaries per landed drain
local WB_MAX_STRIKES = 8        -- 1 primary + class_ability_crimsonharvest_max_targets (4) + headroom; more lines are ignored
local WB_PROV_MS = 3000         -- a heal-handler drain stands in for a mark this long while its heal-slot ctx.last is outstanding
local WB_ATTR_MS = 5000         -- a takes-hold line is attributed to a cast / answer of ours no older than this
local WB_MAX_MARKS = 64
local WB_MAX_CASTS = 8
local WB_MAX_SECS = 600

-- Parse the takes-hold line; returns { name, spell, mod, secs } or nil. Matched on text only (the chat type is unknown), anchored at the start so a player saying it in chat teaches nothing.
function M.takes_hold(text)
  if type(text) ~= "string" then return nil end
  local pre = "Weakened Blood takes hold on "
  if not starts_with(text, pre) then return nil end
  local rest = rtrim(text:sub(#pre + 1))
  local di = rfind(rest, ". (")
  if not di then return nil end
  local name = rest:sub(1, di - 1)
  if name == "" then return nil end
  local tail = rest:sub(di + 3)                       -- "<spell> lands, life damage x<mod> for <n>s)"
  if not ends_with(tail, "s)") then return nil end
  tail = tail:sub(1, #tail - 2)
  local lw = " lands, life damage x"
  local li = tail:find(lw, 1, true)
  if not li then return nil end
  local spell = tail:sub(1, li - 1)
  local nums = tail:sub(li + #lw)                     -- "<mod> for <n>"
  local fi = nums:find(" for ", 1, true)
  if not fi then return nil end
  local mod, secs = nums:sub(1, fi - 1), nums:sub(fi + 5)
  if not mod:find("^[%d%.]+$") or not secs:find("^[%d%.]+$") then return nil end
  local s = tonumber(secs)
  if not s or not finite(s) or s <= 0 or s > WB_MAX_SECS then return nil end
  return { name = name, spell = spell, mod = tonumber(mod), secs = s }
end
-- Has (or is assumed to have) the ability.
function M.wb_known(S, st)
  return (st and st.wbKnown == true) or (S ~= nil and S.weakenedBloodAssume == true)
end

function M.wb_duration_ms(S, st)
  return ((st and st.wbSeconds) or S.weakenedBloodDurationS) * 1000
end

-- Milliseconds left on the mark on `id`, or nil when not marked (or expired).
function M.wb_left(st, id, now)
  local e = st.marks[id]
  if not e then return nil end
  local left = e.untilAt - now
  if left <= 0 then return nil end
  return left
end

function M.wb_clear(st, id) st.marks[id] = nil end

-- Set or extend (never shorten) the mark on `id`. The table stays bounded: past WB_MAX_MARKS the expired ones go, then
-- the one that runs out first.
function M.wb_set(st, id, name, untilAt, now)
  local e = st.marks[id]
  if e then
    if untilAt > e.untilAt then e.untilAt = untilAt end
    if name then e.name = name end
  else
    st.marks[id] = { name = name, untilAt = untilAt }
  end
  local n = 0
  for _ in pairs(st.marks) do n = n + 1 end
  if n > WB_MAX_MARKS then
    for k, v in pairs(st.marks) do if v.untilAt <= now and k ~= id then st.marks[k] = nil; n = n - 1 end end
    while n > WB_MAX_MARKS do
      local oldK, oldU
      for k, v in pairs(st.marks) do if k ~= id and (oldU == nil or v.untilAt < oldU) then oldK, oldU = k, v.untilAt end end
      if oldK == nil then break end
      st.marks[oldK] = nil
      n = n - 1
    end
  end
end

-- Drop marks that have run out (called from the periodic prune).
function M.wb_sweep(st, now)
  for k, v in pairs(st.marks) do if v.untilAt <= now then st.marks[k] = nil end end
end

-- Which target does a takes-hold line for a monster called `name` belong to? The line arrives when the spell LANDS, before
-- ctx.last reports that cast, so the newest unresolved answer of ours at that name comes first; then our newest resolved
-- Harm / Drain cast at that name; then the fight target when it has that name; then a tracked mark of that name.
function M.wb_attribute(st, name, now)
  local best, bestSeq
  for _, kind in ipairs({ "attack", "heal" }) do
    local lastSeq = st.lastSeq[kind] or 0
    for seq, d in pairs(st.decisions[kind] or {}) do
      if seq > lastSeq and not d.orphan and d.name == name and (d.tag == "opener" or d.tag == "harm" or d.tag == "drain")
         and type(d.target) == "number" and d.target ~= 0 and (d.at == nil or now - d.at <= WB_ATTR_MS)
         and (bestSeq == nil or seq > bestSeq) then
        best, bestSeq = d.target, seq
      end
    end
  end
  if best then return best end
  -- a monster of that name a drain cast just struck (its gain line may already have named it)
  local rec = st.wbStrike
  if rec and now - rec.last <= WB_STRIKE_MS then
    local first
    for i = #rec.order, 1, -1 do
      local id = rec.order[i]
      if rec.names[id] == name then
        first = first or id
        if not M.wb_left(st, id, now) then return id end
      end
    end
    if first then return first end
  end
  for i = #st.wbCasts, 1, -1 do
    local c = st.wbCasts[i]
    if c.name == name and now - c.at <= WB_ATTR_MS then return c.id end
  end
  if st.fight and st.fight.name == name then return st.fight.id end
  local mid, mu
  for k, v in pairs(st.marks) do
    if v.name == name and (mu == nil or v.untilAt > mu) then mid, mu = k, v.untilAt end
  end
  return mid
end
-- A chat line. Returns true when it taught us the character has the ability (the glue persists that).
function M.wb_note_chat(st, S, text, now)
  local h = M.takes_hold(text)
  if not h then return false end
  local learned = st.wbKnown ~= true
  st.wbKnown = true
  st.wbSeconds = h.secs
  local id = M.wb_attribute(st, h.name, now)
  if id then M.wb_set(st, id, h.name, now + h.secs * 1000, now) end
  return learned
end

-- "<name> resists your spell": a Harm / Drain of ours at that name just before it did not land, so it gives no mark.
function M.wb_note_resist(st, S, name, now)
  if type(name) ~= "string" or name == "" then return end
  local keep = {}
  for _, r in ipairs(st.wbResists) do
    if now - r.t < 2 * WB_RESIST_MS then keep[#keep + 1] = r end
  end
  keep[#keep + 1] = { name = name, t = now }
  while #keep > 10 do table.remove(keep, 1) end
  st.wbResists = keep
  -- a cast already credited (ctx.last came first) loses its credit, unless a takes-hold line extended the mark since
  for i = #st.wbCasts, 1, -1 do
    local c = st.wbCasts[i]
    if c.name == name and c.credited and now - c.seenAt <= WB_TAKEBACK_MS then
      c.credited = false
      local e = st.marks[c.id]
      if e and e.untilAt == c.newUntil then
        if c.prev then e.untilAt = c.prev else st.marks[c.id] = nil end
      end
      break
    end
  end
end

-- One Harm / Drain of ours resolved (it went off, as far as the contract can say). Log it for attribution and, when the
-- ability is known, credit the mark: castAt + duration, unless a resist line for that name came with it.
function M.wb_note_cast(st, S, id, name, castAt, now, spell, seq)
  -- struck: this answer already anchored a gain-line record, so its resolved entry must not anchor a second one
  local entry = { id = id, name = name, at = castAt, seenAt = now, credited = false, spell = spell, seq = seq,
                  struck = seq ~= nil and (st.wbStrikeSeq or 0) >= seq }
  if M.wb_known(S, st) then
    local resisted = false
    if name then
      for _, r in ipairs(st.wbResists) do
        if r.name == name and r.t >= castAt - WB_RESIST_PRE_MS and r.t <= math.min(now, castAt + WB_RESIST_MS) then resisted = true end
      end
    end
    if not resisted then
      local e = st.marks[id]
      entry.prev = e and e.untilAt or nil
      M.wb_set(st, id, name, castAt + M.wb_duration_ms(S, st), now)
      entry.credited = true
      entry.newUntil = st.marks[id] and st.marks[id].untilAt
    end
  end
  st.wbCasts[#st.wbCasts + 1] = entry
  while #st.wbCasts > WB_MAX_CASTS do table.remove(st.wbCasts, 1) end
  return entry.credited
end

-- A heal-handler drain was just ANSWERED at `id`. RynthAi reports a cast back only on a request of the same kind, so an
-- attack request that follows cannot see it in ctx.last: until the heal slot reports it (M.process_last drops this) the
-- drain stands in for a mark, for WB_PROV_MS at most.
function M.wb_prov_set(st, id, name, now)
  for k, v in pairs(st.wbProv) do if now - v.at > WB_PROV_MS then st.wbProv[k] = nil end end
  st.wbProv[id] = { name = name, at = now }
end

-- Mark time left on `id` for the opener decision: the real mark, or the provisional one of an outstanding drain
-- (answer time + duration) when that is longer. nil = unmarked.
function M.wb_left_eff(st, S, id, now)
  local real = M.wb_left(st, id, now)
  local pv = st.wbProv[id]
  if pv and now - pv.at <= WB_PROV_MS then
    local pl = M.wb_duration_ms(S, st) - (now - pv.at)
    if pl > (real or 0) then return pl end
  end
  return real
end

-- Is a Harm / Drain of ours at `id` still in flight (ctx.pending)? Then the opener is not asked for again.
function M.wb_pending_blocks(ctx, id)
  local pend = ctx and ctx.pending
  if type(pend) ~= "table" or pend.target ~= id then return false end
  local fam = LADDER_OF[pend.spell]
  return fam == "harm" or fam == "drain"
end
-- "You gain N points of <vital> due to casting <spell> on <name>": one line per monster a Drain Health Other struck (the
-- primary and, with Crimson Harvest, each secondary). Returns { name, spell, n } or nil.
function M.parse_gain(text)
  if type(text) ~= "string" then return nil end
  local pre = "You gain "
  if not starts_with(text, pre) then return nil end
  local rest = text:sub(#pre + 1)
  local pi = rest:find(" points of ", 1, true)
  if not pi then return nil end
  if not rest:sub(1, pi - 1):find("^%d+$") then return nil end
  local n = tonumber(rest:sub(1, pi - 1))
  rest = rest:sub(pi + #" points of ")
  local di = rest:find(" due to casting ", 1, true)
  if not di then return nil end
  if not rest:sub(1, di - 1):find("^%a+$") then return nil end
  rest = rest:sub(di + #" due to casting ")
  local oi = rest:find(" on ", 1, true)
  if not oi then return nil end
  local spell = rest:sub(1, oi - 1)
  local name = rtrim(rest:sub(oi + #" on "))
  local l = string.lower(spell)
  if not (l:find("drain health other", 1, true) or l:find("vitality siphon", 1, true)) then return nil end
  if name == "" then return nil end
  return { name = name, spell = spell, n = n }
end

-- The drain cast whose lines are arriving: our newest UNCONSUMED Drain answer (opener or heal handler; seq above
-- st.wbStrikeSeq, no older than WB_ATTR_MS), else our newest resolved drain cast not yet struck. One answer anchors at most
-- one record. { id, name, seq } or { id, name, entry }, nil when no fresh answer exists (a drain line with no answer of ours,
-- e.g. a RynthAi-native drain, marks nothing).
function M.wb_drain_context(st, now)
  local best, bestSeq
  local floor = st.wbStrikeSeq or 0
  for _, kind in ipairs({ "attack", "heal" }) do
    local lastSeq = st.lastSeq[kind] or 0
    for seq, d in pairs(st.decisions[kind] or {}) do
      if seq > lastSeq and seq > floor and not d.orphan and (d.tag == "opener" or d.tag == "drain") and LADDER_OF[d.spell] == "drain" and d.name
         and type(d.target) == "number" and d.target ~= 0 and (d.at == nil or now - d.at <= WB_ATTR_MS)
         and (bestSeq == nil or seq > bestSeq) then
        best, bestSeq = { id = d.target, name = d.name, seq = seq }, seq
      end
    end
  end
  if best then return best end
  for i = #st.wbCasts, 1, -1 do
    local c = st.wbCasts[i]
    if c.name and not c.struck and LADDER_OF[c.spell] == "drain" and now - c.at <= WB_ATTR_MS then
      return { id = c.id, name = c.name, entry = c }
    end
  end
  return nil
end
-- Which monster did a secondary strike's line mean? cands = { {id, d = metres from the PRIMARY (nil = no position), me =
-- metres from me}, ... }, all alive and called the line's name. Within crimsonRadius of the primary, nearest first; with no
-- position data at all, the nearest to me; a monster known to stand outside the radius is not a candidate (nil).
function M.wb_pick_strike(S, cands, seen, remaining)
  remaining = remaining or WB_CH_MAX_TARGETS
  -- positions known: the server picks nearest-first from the primary, exactly as this does, so the nearest unstruck
  -- candidate within the radius IS the struck one, however many stand near
  local best
  for _, c in ipairs(cands or {}) do
    if not seen[c.id] and c.d and c.d <= S.crimsonRadius and (best == nil or c.d < best.d) then best = c end
  end
  if best then return best.id end
  -- no position data: the one nearest to me is a guess, made only when same-name monsters do not outnumber the strikes left
  local fb, unknown = nil, 0
  for _, c in ipairs(cands or {}) do
    if not seen[c.id] and c.d == nil then
      unknown = unknown + 1
      if fb == nil or (c.me or math.huge) < (fb.me or math.huge) then fb = c end
    end
  end
  if unknown > remaining then return nil end
  return fb and fb.id or nil
end
-- A gain line arrived. The first line of a cast opens a record anchored on the primary (the cast's target, from our own
-- answer); the primary's line marks it, and every later line of the record is a secondary strike: it is placed by name
-- (cands(primaryId, name), see M.wb_pick_strike) and marked 20 s from the line's arrival. Only lines are believed: with
-- none, nothing but the primary's cast credit marks. Marks need the ability; learning Crimson Harvest does not.
-- Returns true when this line taught us Crimson Harvest (the glue persists that).
function M.wb_note_gain(st, S, text, now, cands)
  local g = M.parse_gain(text)
  if not g then return false end
  local rec = st.wbStrike
  -- A line starts a new record when the gap since the last line is long, OR when an answer of ours newer than the record's
  -- is outstanding (cast 2 answered while cast 1's record is still warm). Each answer anchors one record.
  local c = M.wb_drain_context(st, now)
  local split = (not rec) or now - rec.last > WB_STRIKE_MS or (c ~= nil and c.seq ~= nil and rec.seq ~= nil and c.seq > rec.seq)
  if split then
    if not c then st.wbStrike = nil; return false end
    if c.seq then st.wbStrikeSeq = math.max(st.wbStrikeSeq or 0, c.seq) end
    if c.entry then c.entry.struck = true end
    rec = { primary = c.id, pname = c.name, seq = c.seq, seen = {}, names = {}, order = {}, n = 0, primarySeen = false, last = now }
    st.wbStrike = rec
  end
  rec.last = now
  if rec.n >= WB_MAX_STRIKES then return false end
  local known = M.wb_known(S, st)
  local until_ = now + M.wb_duration_ms(S, st)
  local function strike(id)
    rec.seen[id] = true; rec.names[id] = g.name; rec.order[#rec.order + 1] = id; rec.n = rec.n + 1
    if known then M.wb_set(st, id, g.name, until_, now) end
  end
  if not rec.primarySeen and g.name == rec.pname then
    rec.primarySeen = true
    strike(rec.primary)
    return false
  end
  if not rec.primarySeen then return false end        -- before the primary's own line: not believed
  -- a second (third ...) line of one cast: the drain struck more than its target, which only Crimson Harvest does
  local learned = st.chKnown ~= true
  st.chKnown = true
  local id = M.wb_pick_strike(S, cands and cands(rec.primary, g.name) or {}, rec.seen, WB_CH_MAX_TARGETS - (rec.n - 1))
  if id then strike(id) end
  return learned
end
-- One status line for /bm status.
function M.wb_status(S, st, now)
  local ab = st.wbKnown and "known" or (S.weakenedBloodAssume and "assumed" or "unknown")
  local f = st.fight
  local tail = "no fight target"
  if f then
    local left = M.wb_left(st, f.id, now)
    tail = tostring(f.name) .. " mark: " .. (left and (fmt(round(left / 100) / 10) .. " s left") or "none")
  end
  local nm = 0
  for _, e in pairs(st.marks) do if e.untilAt > now then nm = nm + 1 end end
  return "weakened blood: ability " .. ab .. ", opener " .. (S.weakenedBlood and "on" or "off")
         .. ((S.weakenedBlood and ab == "unknown") and " (inactive until the ability is seen)" or "") .. ", " .. tail
         .. ", marked: " .. nm .. (nm == 1 and " monster" or " monsters")
end

-- The fight target's miss checks: consecutive misses (bolt or Hecatomb) of boltMissCount, checks pending, Harm fallback left.
function M.miss_status(S, st, now)
  local f = st.fight
  if not f then return "miss checks: no fight target" end
  local m = st.miss[f.id]
  if not m then return "miss checks: " .. tostring(f.name) .. " 0/" .. S.boltMissCount .. ", none pending" end
  local fb = (m.harmUntil or 0) > now and (fmt(round((m.harmUntil - now) / 100) / 10) .. " s of Harm fallback left") or "no Harm fallback"
  return "miss checks: " .. tostring(f.name) .. " " .. (m.n or 0) .. "/" .. S.boltMissCount .. ", " .. #(m.pending or {}) .. " pending, " .. fb
end

-- Crimson Harvest as the script sees it: the setting, or learned from a drain that struck a second monster.
function M.ch_status(S, st)
  local how = (S.crimsonHarvest and "on (setting)") or (st.chKnown and "on (learned from a drain that struck a second monster; /bm reset forgets it)") or "off"
  return "crimson harvest: " .. how
end
---------------------------------------------------------------------------------------------------
-- The two planners. env is everything they need, so they can be driven by stubs.
-- Both return an action { tag, spell, target, mobId, name, area, why } or nil, reason.
---------------------------------------------------------------------------------------------------
-- Own HP % from ctx, or nil when unknown (-1). Unknown is NEVER treated as full: the HP gates decline instead.
local function hp_of(ctx)
  local h = ctx and ctx.healthPct
  if type(h) ~= "number" or h < 0 then return nil end
  return h
end
M.hp_of = hp_of

-- env: S, spells, now, ctx, missing, failUntil, drainCandidates()
-- Warning text when RynthAi heals at or below the script's floor (so drains would never be used), else nil.
function M.healline_warning(S, healLine)
  if type(healLine) == "number" and healLine > 0 and healLine <= S.selfHealBelowPct then
    return "RynthAi HealAt (" .. fmt(healLine) .. "%) is at or below the floor (" .. fmt(S.selfHealBelowPct) .. "%): drains will not be used"
  end
  return nil
end

-- A heal-family rung RynthAi refused recently (env.spellFail) is skipped: the next lower KNOWN rung is used.
local function pick_rung(env, name, hi)
  if not hi then return nil end
  local fails = env.spellFail or {}
  local function ok(id) return (fails[id] or 0) <= env.now end
  if ok(hi) then return hi end
  if not env.knows then return nil end
  return M.pick_highest(M.LADDERS[name], function(id) return env.knows(id) and ok(id) end)
end

-- env with every benched spell (env.spellFail, a refusal that has not expired) taken off its pick: each family's highest
-- pick falls to the next lower KNOWN, unbenched rung, and its lowest pick (finisher / opener / drain) to the next higher
-- one. A family with nothing left has no pick, so Raven's Fury or Hecatomb benched is simply not chosen and the
-- rotation goes on to the bolt. Returns env itself when nothing is benched.
local BENCH_NOTE = " (benched: no components)"
function M.bench_env(env)
  local fails = env.spellFail
  if not fails or not env.spells then return env end
  local any = false
  for _, t in pairs(fails) do if t > env.now then any = true; break end end
  if not any then return env end
  local function ok(id) return (fails[id] or 0) <= env.now end
  local function usable(id) return ok(id) and (not env.knows or env.knows(id)) end
  local sp, low, changed = {}, nil, false
  for k, v in pairs(env.spells) do sp[k] = v end
  for name, ladder in pairs(M.LADDERS) do
    local hi = env.spells[name]
    if hi and not ok(hi) then sp[name] = env.knows and M.pick_highest(ladder, usable) or nil; changed = true end
  end
  if env.lowSpells then
    low = {}
    for k, v in pairs(env.lowSpells) do low[k] = v end
    for name, ladder in pairs(M.LADDERS) do
      local lo = env.lowSpells[name]
      if lo and not ok(lo) then low[name] = env.knows and M.pick_lowest(ladder, usable) or nil; changed = true end
    end
  end
  local e = {}
  for k, v in pairs(env) do e[k] = v end
  e.spells, e.lowSpells = sp, low
  e.benched = changed   -- some pick was taken off by a refusal: a decline's reason says so (BENCH_NOTE)
  return e
end

function M.plan_heal(env)
  env = M.bench_env(env)
  local S, sp = env.S, env.spells
  local stamSp, healSp = pick_rung(env, "stam", sp.stam), pick_rung(env, "heal", sp.heal)
  -- Own HP below the floor: no drain. Stamina to Health Self when there is stamina to spend, else Heal Self.
  -- Unknown own HP counts as below (the request itself proves HP is under RynthAi's heal line; never drain blind).
  -- (Neither spell usable: fall through to the drain logic rather than do nothing.)
  local hp = env.hpPct or hp_of(env.ctx)
  local below
  if hp then below = hp < S.selfHealBelowPct else below = S.selfHealBelowPct > 0 end
  if below then
    local stam = env.stamPct
    local lead = hp and ("below " .. fmt(S.selfHealBelowPct) .. "%: ") or "HP unknown: "
    if stamSp and stam and stam >= S.stamToHealthMinStamPct then
      return { tag = "heal", spell = stamSp, target = 0, name = "self",
               why = lead .. M.spell_label(stamSp) .. " (stam " .. fmt(round(stam)) .. "%)" }
    end
    if healSp then
      local sw = "no Stamina to Health Self known" .. (env.benched and BENCH_NOTE or "")
      if sp.stam then sw = stam and ("stam " .. fmt(round(stam)) .. "% < " .. fmt(S.stamToHealthMinStamPct)) or "stamina unknown" end
      return { tag = "heal", spell = healSp, target = 0, name = "self", why = lead .. "Heal Self (" .. sw .. ")" }
    end
  end
  local why = "no drain spell known"
  local drainSpell = sp.drain
  if drainSpell and env.lowSpells and env.lowSpells.drain then drainSpell = env.lowSpells.drain end
  if drainSpell then
    -- With a fight target and drainFightTargetOnly, only the fight target is drained (anything else turns the caster
    -- away from it). Each candidate gets the drain rung that reaches it: drainSpell, else (it is the lowest) the lowest
    -- known rung above it that does; a candidate nothing known reaches is dropped.
    local fightId = env.ctx and env.ctx.targetId
    if type(fightId) ~= "number" then fightId = 0 end
    local pool, far, others = {}, nil, false
    for _, c in ipairs(env.drainCandidates()) do
      if S.drainFightTargetOnly and fightId > 0 and c.id ~= fightId then
        others = true
      else
        local rung = rung_reaching(env, M.LADDERS.drain, drainSpell, c.id, c.dist)
        if rung then c.spell = rung; pool[#pool + 1] = c else far = far or c end
      end
    end
    local best, _, note = M.choose_drain(S, drainSpell, pool, env.missing, env.now, env.failUntil)
    if best then
      local spell = best.spell or drainSpell
      local rung = SPECIAL_LABEL[spell] or (M.spell_label(spell):match("(%S+)$") or "")
      return { tag = "drain", spell = spell, target = best.id, mobId = best.id, name = best.name, dist = best.dist,
               why = "drain " .. rung .. " -> " .. tostring(best.name) .. " (" .. note .. ")" }
    end
    if #pool == 0 and far then
      note = "out of drain range: " .. tostring(far.name) .. " at " .. dist_text(far.dist)
    elseif #pool == 0 and others then
      note = "the fight target is not a drain candidate (drainFightTargetOnly)"
    end
    why = note
  end
  if healSp then
    return { tag = "heal", spell = healSp, target = 0, name = "self", why = "self-heal: " .. why }
  end
  return nil, "no Heal Self known (" .. why .. ")"
end

-- env: S, spells, now, ctx, target = {id,name,ratio}, miss, lastAoeAt, countAroundMe(r), countAroundTarget(r),
--      losClear(id)
function M.adaptive(env,hp)
  if not hp then return nil,false end
  local s,t=env.S,env.target
  local last=env.lastRaven
  local owed=last and env.now-last<12000 and (env.lastDrain or -1)<last and hp<100
  local help=env.lichRatio and env.lichRatio>0 and env.lichRatio<0.9
      and env.now-(env.lastDrain or -30000)>=6000
  local crowded=env.countAroundMe(s.ravenRadius)>=s.ravenMinMobs
  local recover=hp<90 or (crowded and hp<95 and not last)
  local block=hp<90 or owed
  if not (recover or owed or help) or (env.failUntil[t.id] or 0)>env.now
      or (t.ratio and t.ratio<=0) or not env.losClear(t.id) then return nil,block end
  local spell=rung_reaching(env,M.LADDERS.drain,(env.lowSpells and env.lowSpells.drain) or env.spells.drain,t.id,t.dist)
  if not spell then return nil,block end
  return {tag="drain",spell=spell,target=t.id,mobId=t.id,name=t.name,dist=t.dist,
          why=owed and "recover after Raven" or recover and "recover Samm" or "early Lich support"},block
end


-- Fellowship support is an attack-hook choice, never a second cast queue.
function M.isAvatar(o)
  return o and type(o.Name)=="string" and o.Name:lower()=="allegiance avatar"
end
function M.avatarLow(a,S,now)
  return S.fellowSupport and a and a.id and a.near and a.hp and a.hp>0 and a.hp<S.fellowHealth/100
    and a.at and now>=a.at and now-a.at<=4500
end
function M.avatarDirect(a,S,now)
  return M.avatarLow(a,S,now) and a.at~=a.used and now>=(a.nextHeal or 0)
    and (a.hp<0.5 or now>=(a.drainUntil or 0))
end

function M.supportRows(text,token)
  local rows={}
  local lease,seq=text:match("^(%d+) (%d+)")
  if not token or lease~=token then return rows,nil end
  for id,h,s,stamp in text:gmatch("\n(%d+) (%d+) (%d+) (%d+)") do
    id,h,s=tonumber(id),tonumber(h),tonumber(s)
    if id>0 and id~=1342177480 and h>0 and h<=100 and s>=0 and s<=100 then
      rows[#rows+1]={id=id,h=h,s=s,stamp=stamp}
    end
  end
  return rows,seq
end

function M.supportPlan(e)
  local p=e.party
  if not p or not e.S.fellowSupport or not e.adaptive then return end
  local now=e.now
  local function candidate(spell,limit)
    if not e.knows(spell) or (e.spellFail[spell] or 0)>now then return end
    for _,t in ipairs(e.supportTargets()) do
      if not M.isAvatar({Name=t.name}) and t.dist and t.dist>=0 and t.dist<=limit and (e.failUntil[t.id] or 0)<=now
        and (spell~=2074 or (t.miss.impDue or 0)<=now)
        and reaches(e,spell,t.id,t.dist) and e.losClear(t.id) then return t end
    end
  end
  local function action(t,spell,why)
    p.last=why;p.at=now
    return {support=true,tag=spell==2074 and "imperil" or spell==1237 and "drain" or "restam",
      spell=spell,target=t.id,mobId=t.id,name=t.name,dist=t.dist,why=why}
  end
  local a=e.avatar
  if M.avatarLow(a,e.S,now) and now>=(a.nextHeal or 0) and now>=(a.drainUntil or 0) then
    local t=candidate(1237,10)
    if t then
      a.drainUntil=now+3200
      a.last="Drain I on "..t.name
      return action(t,1237,"Drain for Allegiance Avatar")
    end
  end
  if not p.fresh or #p.rows==0 then return end
  if not p.native and now>=(p.nextDrain or 0) then
    for _,v in ipairs({"h","s"}) do
      local goal=v=="h" and e.S.fellowHealth or e.S.fellowStamina
      local low=nil
      for _,m in ipairs(p.rows) do
        if m.near and m[v]<goal and m[v]<(low and low[v] or 101) then low=m end
      end
      if low and p.used[v]~=low.stamp..":"..low.id then
        local spell=v=="h" and 1237 or 1249
        local t=candidate(spell,10)
        if t then
          p.used[v]=low.stamp..":"..low.id
          p.nextDrain=now+1500
          return action(t,spell,(v=="h" and "Health I" or "Stamina I").." for "..low.name)
        end
      end
    end
  end
  if not e.S.imperil then return end
  local t=candidate(2074,27.432)
  if t then
    t.miss.impDue=now+300000
    return action(t,2074,"Malediction via Imperil on "..t.name)
  end
end

function M.plan_attack(env)
  env = M.bench_env(env)
  local S, sp, t, now = env.S, env.spells, env.target, env.now
  if not t or not t.id or t.id == 0 then return nil, "no target" end
  local hp = env.hpPct or hp_of(env.ctx)     -- nil = unknown: the HP-gated AoE spells decline, never assume full
  if env.miss then M.resolve_miss(env.miss, S, now, t.ratio or 1, env.lastAoeAt, env.hitLineSeen) end
  local block=false
  if env.adaptive then
    local drain
    drain,block=M.adaptive(env,hp)
    if drain then return drain end
  end
  if not block and hp and hp>=90 and S.fellowSupport then
    local ok,act=pcall(M.supportPlan,env)
    if ok and act then return act end
    if not ok and env.party then env.party.note="Support unavailable: "..tostring(act) end
  end
  -- Require the current hook's health reading, never just the cached ratio.
  local r = env.ctx and env.ctx.targetHealth
  if S.hecatombFinisher and sp.hecatomb and env.miss and not env.miss.finishTried
      and hp and hp >= S.hecatombMinHpPct and hp <= 100
      and type(r) == "number" and r > 0 and r <= S.hecatombTargetPct / 100
      and (env.miss.harmUntil or 0) <= now and t.dist and t.dist >= 0
      and reaches(env, sp.hecatomb, t.id, t.dist) and env.losClear(t.id) then
    env.miss.finishTried = true
    return {tag="hecatomb", spell=sp.hecatomb, target=t.id, name=t.name,
            finisher=true, why="Hecatomb finisher at " .. fmt(r*100) .. "%"}
  end
  -- Throttle attempts per monster, including resists and unknown outcomes.
  if S.imperil and env.adaptive and not block and hp and hp>=90 and env.miss
      and now>=(env.miss.impDue or 0) and (type(r)~="number" or r<0 or r>0.08)
      and (not env.spellFail or now>=(env.spellFail[2074] or 0))
      and env.knows and env.knows(2074) and t.dist and t.dist>=0 and t.dist<=27.432
      and reaches(env,2074,t.id,t.dist) and env.losClear(t.id) then
    env.miss.impDue=now+300000
    return {tag="imperil",spell=2074,target=t.id,name=t.name,why="Imperil opener"}
  end
  if S.muleMode and S.muleYield and env.adaptive and not block and hp and hp>=90 and env.miss
      and now>=(env.miss.yieldDue or 0) and (type(r)~="number" or r<0 or r>.08)
      and (not env.spellFail or now>=(env.spellFail[2282] or 0)) and env.knows and env.knows(2282)
      and t.dist and t.dist>=0 and t.dist<=27.432 and reaches(env,2282,t.id,t.dist) and env.losClear(t.id) then
    env.miss.yieldDue=now+300000
    return {tag="yield",spell=2282,target=t.id,name=t.name,why="Mule Magic Yield VII"}
  end
  local bl=env.bludge
  if ((S.muleMode and S.muleVuln) or (not (S.muleMode and S.muleOnly) and S.wardenBludge)) and bl and env.adaptive and not block and hp and hp>=90 and env.miss
      and ((S.muleMode and S.muleVuln) or (env.wardenName==t.name and env.wardenAt and now-env.wardenAt<=4000))
      and now>=(env.miss.bludgeDue or 0) and (type(r)~="number" or r<0 or r>0.08)
      and (not env.spellFail or now>=(env.spellFail[bl] or 0))
      and env.knows(bl) and t.dist and t.dist>=0 and t.dist<=27.432
      and reaches(env,bl,t.id,t.dist) and env.losClear(t.id) then
    env.miss.bludgeDue=now+(bl==4477 and 300000 or 240000)
    return {tag="bludge",spell=bl,target=t.id,name=t.name,why="Bludgeoning Vulnerability"}
  end
  if not block and S.ravenEnabled and sp.raven and hp and hp >= S.ravenMinHpPct then
    local n = env.countAroundMe(S.ravenRadius)
    if n >= S.ravenMinMobs then
      return { tag = "raven", spell = sp.raven, target = 0, name = "self", area = true,
               why = "raven: " .. n .. " mobs within " .. fmt(S.ravenRadius) }
    end
  end

  -- 1b. WEAKENED BLOOD opener: a landed Harm / Drain marks the target, and the follow-ups (bolt, Harm) then hit harder.
  local opener = M.wb_opener(env)
  if opener then return opener end


  -- 3. SINGLE TARGET
  return M.single_target(env, false)
end

-- The Weakened Blood opener, or nil. Needs the ability (learned or assumed) and the weakenedBlood switch, an unmarked
-- target or one whose mark has less than weakenedBloodRefreshLeadMs left (env.wbLeft, ms, nil = unmarked), and a target
-- that is not about to die (then the finisher / normal path wins). The spell is the LOWEST rung that reaches the target of:
--   Drain Health Other when I am missing HP and the drain would actually heal something (any benefit counts, drainMinHeal
--   is not applied; unknown target HP counts as a benefit), else Harm Other (full health, unknown own HP, or a drain that
--   would heal nothing). A family with no reaching rung hands over to the other one; neither -> nil.
-- env.missing: own missing HP (nil = unknown). The action is tagged "opener": it registers no bolt check, arms no damage
-- sample and never counts toward the bolt-miss fallback.
function M.wb_opener(env)
  local S, t, now, low = env.S, env.target, env.now, env.lowSpells
  if not S.weakenedBlood or not low then return nil end
  if not (env.wbKnown or S.weakenedBloodAssume) then return nil end
  local left = env.wbLeft
  if left and left >= S.weakenedBloodRefreshLeadMs then return nil end
  if S.finisherEnabled then
    for _, tag in ipairs({ "bolt", "harm" }) do
      if low[tag] and M.nearly_dead(S, t, low[tag], env.minDamage, now) then return nil end
    end
  end
  local drain = rung_reaching(env, M.LADDERS.drain, low.drain, t.id, t.dist)
  if not drain then return nil end
  local spell,tag,reason=drain,"drain","lowest reachable drain"
  local why
  if left then
    why = "weakened blood: refresh (" .. fmt(round(left / 100) / 10) .. " s left; " .. M.spell_label(spell) .. ", " .. reason .. ")"
  else
    why = "weakened blood: open (" .. M.spell_label(spell) .. ", " .. reason .. ")"
  end
  return { tag = "opener", family = tag, spell = spell, target = t.id, mobId = t.id, name = t.name, dist = t.dist, why = why }
end

-- Is the target close enough to dead for the level-I spell `fin` to finish it? Returns bool, text.
-- Learned damage (remaining absolute HP against the smallest observed damage of `fin`) decides when it is
-- known; otherwise the target's health ratio against finisherPct.
function M.nearly_dead(S, t, fin, minDamage, now)
  local md = minDamage and minDamage(fin, t.name, now)
  if t.remaining and md then
    if t.remaining <= S.finisherMargin * md then
      return true, "remaining ~" .. fmt(round(t.remaining)) .. " <= " .. fmt(S.finisherMargin) .. "*" .. fmt(round(md))
    end
    return false
  end
  local pct = (t.ratio or 1) * 100
  if pct <= S.finisherPct then return true, "target " .. fmt(round(pct)) .. "%" end
  return false
end

-- Cheap, side-effect-free pre-check before a single-target Hecatomb pays for the miss resolution and the
-- line-of-sight query: could the finisher fire with either of the two lowest spells?
function M.finisher_possible(env)
  local S, low, t = env.S, env.lowSpells, env.target
  if not S.finisherEnabled or not low then return false end
  for _, tag in ipairs({ "bolt", "harm" }) do
    local fin = low[tag]
    if fin and fin ~= (env.spells or {})[tag] and M.nearly_dead(S, t, fin, env.minDamage, env.now) then return true end
  end
  return false
end

-- Step 3 of plan_attack: Bloodstone Bolt (Harm Other when blocked), at its lowest known level instead when the
-- target is nearly dead. finisherOnly: return the action only if the finisher applies, else nil (and do no
-- bookkeeping beyond the miss resolution the plain path would also do).
function M.single_target(env, finisherOnly)
  local S, sp, t, now = env.S, env.spells, env.target, env.now
  local m = env.miss
  M.resolve_miss(m, S, now, t.ratio or 1, env.lastAoeAt, env.hitLineSeen)
  local obstructed, reason = false, "clear"
  if S.boltMissFallback and m.harmUntil > now then
    obstructed, reason = true, "bolt-miss fallback"
  elseif S.useLosCheck and sp.bolt and not env.losClear(t.id) then
    obstructed, reason = true, "line of sight blocked"
  end
  local spell,tag=sp.bolt,"bolt"
  if obstructed or not spell or not reaches(env,spell,t.id,t.dist) then
    if finisherOnly then return nil end
    local drain=rung_reaching(env,M.LADDERS.drain,(env.lowSpells and env.lowSpells.drain) or sp.drain,t.id,t.dist)
    if not drain or not env.losClear(t.id) then return nil,"no clear reachable attack" end
    return {tag="drain",spell=drain,target=t.id,mobId=t.id,name=t.name,dist=t.dist,why="bolt unavailable, drain"}
  end
  if S.finisherEnabled then
    -- the lowest known bolt that reaches
    local fin = rung_reaching(env, M.LADDERS[tag], env.lowSpells and env.lowSpells[tag], t.id, t.dist)
    if fin and fin ~= spell then
      local dead, text = M.nearly_dead(S, t, fin, env.minDamage, now)
      if dead then
        return { tag = tag, spell = fin, target = t.id, mobId = t.id, name = t.name, finisher = true,
                 why = "finisher -> " .. M.spell_label(fin) .. " (" .. text .. ")" }
      end
    end
  end
  if finisherOnly then return nil end
  return { tag = tag, spell = spell, target = t.id, mobId = t.id, name = t.name,
           why = tag .. " (" .. reason .. ")" }
end

-- Handler return values for an action: spellId, targetId [, "area"]. nil declines.
function M.answer(act)
  if not act then return nil end
  if LADDER_OF[act.spell]=="harm" then return nil end
  if act.area then return act.spell, act.target, "area" end
  return act.spell, act.target
end

-- Offline test harness hook: stop here so only the pure logic is loaded.
-- Landblock-local to global metres (see the facing section).
function M.global_xy(cell, x, y)
  if type(cell) ~= "number" or type(x) ~= "number" or type(y) ~= "number" then return nil end
  if cell ~= cell or cell < 0 then return nil end
  local bx = math.floor(cell / 16777216) % 256
  local by = math.floor(cell / 65536) % 256
  return bx * 192 + x, by * 192 + y
end

function M.earlyLich(st,now)
  if not st.duoAt or now-st.duoAt>=30000 or not st.lich then return nil end
  local e=st.hc[st.lich]
  if e and e.t>=st.duoAt and now-e.t<=4000 then return e.ratio end
end
function M.angleValue(v)
  local n=tonumber(v)
  if n==0 then return 0 end
  if v=="11" then return 11.25 end
  if v=="22" then return 22.5 end
  if n and n>=0 and n<=90 then return n end
end
function M.bearing(dx,dy)
  if dx*dx+dy*dy<0.0001 then return nil end
  local a=math.deg(math.acos(math.max(-1,math.min(1,dy/math.sqrt(dx*dx+dy*dy)))))
  return (dx<0 and 360-a or a)%360
end
function M.ringAngle(me,x,y,offset)
  if not me or not x or not y or not M.angleValue(offset) or offset==0 then return nil end
  local a=M.bearing(x-me.x,y-me.y)
  if a then return (a+offset)%360 end
end
function M.aligned(me,goal)
  if not me or not goal then return false end
  local x,y=M.forward(me.q)
  local a=x and M.bearing(x,y)
  return a and math.abs((a-goal+540)%360-180)<=3
end
function M.ringHit(r,text,now)
  if not r or now-r.at>4000 then return end
  local h=M.parse_spell_hit(text)
  if not h then return end
  local spell=h.spell:lower():gsub("'","")
  if spell~="curse of raven fury" and spell~="curse of ravens fury" then return end
  if r.waiting then r.waiting=false;r.tooLate=true end
  r.row.hits=r.row.hits+1
  r.row.damage=r.row.damage+h.amount
end
function M.wardenLine(st,text,now)
  if type(text)~="string" then return end
  local name=text:gsub("^Critical hit! ",""):match("^Samm's Revenant Warden %(Bludgeoning%) hits (.-) for [%d,]+ damage!")
  if name then st.wardenName,st.wardenAt=name,now end
end
function M.bludgeSpell(knows)
  if knows(4477) then return 4477 end -- Incantation, Other VIII
  if knows(2166) then return 2166 end -- Tusker's Gift, Other VII
end
if BM_TEST then return M end

---------------------------------------------------------------------------------------------------
-- Runtime state
---------------------------------------------------------------------------------------------------
local S                      -- live settings
local ST = M.new_state()     -- handler memory (health cache, miss state, ...)
local APPRAISED = {}         -- ids appraised once
local appraiseWant = nil     -- id the next loop pass may appraise
local lastAppraiseAt = -1000000
local SPELLS = {}            -- highest known spell per ladder
local SPELLS_LOW = {}        -- lowest known bolt / harm (the finisher spells)
local RANGE_SKILL = 0        -- Life Magic for spell range (M.range_skill), refreshed with the spellbook
local spellsAt = -1000000
local lastNoteAt, lastNote = 0, ""
local status = "idle"
local lastDecision, lastReason = "none yet", ""
local lastHealLine = nil         -- RynthAi's heal line (percent) from the last heal request
local hud, ImGui             -- script window (nil without engine API v71)
local reg = { attack = false, heal = false }     -- handlers this script currently holds
local lost = { attack = false, heal = false }    -- handlers RynthLua removed (3 errors); /bm on re-registers
local printed = {}                               -- once-per-login notices already shown
local nextSync = 0
local nextMigrate = 0
local migrated = false

local function dbg(msg)
  if S and S.debug then print("[BM] " .. msg) end
end

M.miss_log = function(kind, m, p, now)
  dbg("miss: " .. tostring(kind) .. " check at " .. tostring(m.name) .. " resolved as a miss " .. tostring(math.floor(now - p.t)) .. " ms after send (" .. tostring(m.n) .. " in a row)")
end

-- Chat-window feedback for commands (the Lua console only shows print()).
local function say(msg)
  local ok = pcall(chat, "[BloodMage] " .. msg)
  if not ok then print("[BloodMage] " .. msg) end
end

-- A full-text notice (it already says "BloodMage:"), shown once per key until the next login.
local function notice(key, msg)
  if printed[key] then return end
  printed[key] = true
  local ok = pcall(chat, msg)
  if not ok then print(msg) end
end

-- Per-character storage; falls back to the script-wide store before login.
local function sget(key, default)
  local ok, v = pcall(function() return storage.Character.Get(key, default) end)
  if ok then return v end
  local ok2, v2 = pcall(function() return storage.Get(key, default) end)
  if ok2 then return v2 end
  return default
end

local setWarned = false
local function sset(key, value)
  local ok = pcall(function() storage.Character.Set(key, value) end)
  if not ok then ok = pcall(function() storage.Set(key, value) end) end
  if not ok and not setWarned then
    setWarned = true
    say("could not save '" .. tostring(key) .. "' to storage; changes will not survive a restart")
  end
end

-- Rate-limited chat warning (max one per 30 s) for errors that would otherwise only reach debug output.
local lastWarnAt = -1000000
local function warn(msg)
  local ok, now = pcall(clock)
  if not ok then return end
  if now - lastWarnAt >= 30000 then
    lastWarnAt = now
    say(msg)
  end
end

local function save() sset("settings", S) end

local function note_decision(msg, now)
  status = msg
  if msg ~= lastNote or now - lastNoteAt > 2000 then
    lastNote, lastNoteAt = msg, now
    dbg(msg)
  end
end

-- note_decision plus a rate-limited chat warning, for failures the player should hear about.
local function errnote(msg, now)
  note_decision(msg, now)
  warn(msg)
end

---------------------------------------------------------------------------------------------------
-- RynthAi access
---------------------------------------------------------------------------------------------------
local function ai_module()
  local ok, mod = pcall(require, "rynth.ai")
  if ok and mod then return mod end
  return nil
end

-- GetSetting/stored bool values may arrive as a number or text.
local function truthy(v)
  return v == true or v == 1 or v == "1" or v == "true" or v == "True"
end

-- Weakened Blood is learned per character: its takes-hold line was seen once (see the chat handler).
local function load_wb()
  ST.wbKnown = truthy(sget("weakenedBloodKnown", false))
  ST.chKnown = truthy(sget("crimsonHarvestKnown", false))
end

local function hook_info(ai)
  if not ai then return nil end
  local ok, h = pcall(function() return ai.CombatHook end)
  if ok and type(h) == "table" then return h end
  return nil
end

local function my_name()
  local ok, n = pcall(function() return game.ScriptName end)
  if ok and type(n) == "string" and n ~= "" then return n end
  return "BloodMage"
end

local function in_game()
  local ok, st = pcall(function() return game.State end)
  return ok and st == "InGame"
end

-- The character's real name, or nil while it cannot be read (before login).
local function raw_name()
  local ok, n = pcall(function() return game.Character.Weenie.Name end)
  if ok and n and tostring(n) ~= "" then return tostring(n) end
  return nil
end

local forced = false          -- per-character override (storage key forceEnabled): run although not listed

local function is_listed()
  local n = raw_name()
  return n ~= nil and BLOOD_MAGE_CHARACTERS[n] == true and tostring(game.ServerName):lower() == "dreamweave"
end

-- Whether the script may act now: enabled, the name is known, and the character is listed or overridden.
local function is_on()
  if not S or not S.enabled or not raw_name() then return false end
  return is_listed() or forced
end

-- Feedback suffix when the script is enabled in settings but idle because the character is not listed (nil otherwise).
local function idle_note()
  if S and S.enabled and raw_name() and not is_listed() and not forced then
    return "(idle: not a Blood Mage character; Samm on DreamWeave only)"
  end
  return nil
end

local angle={value=0,rows={},note="Direct"}
local function reload_character()
  angle.during=sget("ravenDuring",false)==true
  angle.request=angle.during and sget("ravenRequest",false)==true
  angle.delay=math.floor(math.min(2000,math.max(0,tonumber(sget("ravenDelay",500)) or 500)))
  angle.value=M.angleValue(sget("ravenAngle",0)) or 0
  angle.rows,angle.last,angle.note={},nil,"Ready"
  S = M.load_settings(sget("settings", nil))
  forced = false
end

local function char_name()
  local ok, n = pcall(function() return game.Character.Weenie.Name end)
  if ok and n then return tostring(n) end
  return "this character"
end

---------------------------------------------------------------------------------------------------
-- Migration: v1 saved RynthAi's EnableCombat in storage before taking it over. If a v1 run died holding it
-- off, put it back once, then forget it.
---------------------------------------------------------------------------------------------------
local PREV_KEY = "aiPrevEnableCombat"

local function read_prev()
  local ok, v = pcall(function() return storage.Character.Get(PREV_KEY, nil) end)
  if ok and v ~= nil then return v end
  local ok2, v2 = pcall(function() return storage.Get(PREV_KEY, nil) end)
  if ok2 and v2 ~= nil then return v2 end
  return nil
end

-- Deliberately NOT gated on the allowlist: it repairs EnableCombat left off by a dead v1 run on THIS character, which
-- is wrong whether or not the character is a Blood Mage. It runs once, then forgets the saved value.
local function migrate()
  local prev = read_prev()
  if prev == nil then migrated = true; return end
  local ai = ai_module()
  if not ai then return end
  local okA, avail = pcall(function() return ai.Available end)
  if not (okA and avail) then return end
  local okS, res = pcall(ai.SetSetting, "EnableCombat", truthy(prev))
  if not (okS and res) then return end
  pcall(function() storage.Character.Set(PREV_KEY, nil) end)
  pcall(function() storage.Set(PREV_KEY, nil) end)
  pcall(function() storage.Character.Save() end)
  pcall(function() storage.Save() end)
  migrated = true
  say("restored RynthAi EnableCombat to " .. tostring(truthy(prev)) .. " (left behind by an older BloodMage)")
end

---------------------------------------------------------------------------------------------------
-- World access
---------------------------------------------------------------------------------------------------
-- Memoised per handler invocation (WG is emptied at the start of each): Crimson Harvest planning would
-- otherwise cross the CLR boundary O(N^2) times for the same ids.
local WG = {}
local function world_get(id)
  local w = WG[id]
  if w == nil then
    local ok, wo = pcall(game.World.Get, id)
    w = (ok and wo) or false
    WG[id] = w
  end
  return w or nil
end

local avatar={scan=0}
function avatar.update(now)
  if not S.fellowSupport or not reg.attack or not is_on() or game.CharacterId~=1342177480
    or game.State~="InGame" or game.Character.InPortalSpace then
    avatar.id=nil;avatar.near=false;return
  end
  local ai=ai_module()
  if not ai or not ai.Available or not ai.MacroRunning or (not avatar.buffHold and not truthy(ai.GetSetting("EnableCombat"))) then
    avatar.near=false;return
  end
  if now>=avatar.scan then
    avatar.scan=now+1200
    local id,best=nil,27.432
    for _,o in ipairs(game.World.GetLandscape()) do
      if M.isAvatar(o) then
        local d=ai.DistanceTo(o.Id)
        if d and d>=0 and d<=best and ai.IsPathClear(o.Id) then id,best=o.Id,d end
      end
    end
    if avatar.id~=id then
      avatar.id=id;avatar.hp=nil;avatar.at=nil;avatar.used=nil;avatar.drainUntil=nil
      avatar.poll=0;avatar.nextHeal=0;avatar.last=nil;avatar.lowSince=nil
    end
  end
  local id=avatar.id
  avatar.near=false
  if not id or not M.isAvatar(game.World.Get(id)) then return end
  local d=ai.DistanceTo(id)
  if not d or d<0 or d>27.432 or not ai.IsPathClear(id) then return end
  avatar.near=true
  local ch=game.Character
  if ch.Busy or ch.CombatModeName~="Magic" or ch.MaxHealth<=0 or ch.Health<ch.MaxHealth*.9 then return end
  if M.avatarLow(avatar,S,now) then avatar.lowSince=avatar.lowSince or avatar.at else avatar.lowSince=nil end
  if S.avatarBuff and game.ActionQueue.Count>0 then return end
  if M.avatarDirect(avatar,S,now) and ch.KnowsSpell(2072) then
    -- Allow a combat request to use an enemy drain first.
    if avatar.hp>=0.5 and now-avatar.lowSince<1400 then return end
    M.meterTime(M.meter,now,true)
    avatar.lowSince=nil;avatar.used=avatar.at;avatar.nextHeal=now+5000;avatar.poll=now+3200
    avatar.last="Adja's Gift requested"
    local r=await(game.Actions.CastSpell(2072,id,{TimeoutMilliseconds=6500,MaxRetryCount=0}))
    if avatar.id==id and not r.Success and avatar.last=="Adja's Gift requested" then
      avatar.last="Heal unconfirmed: "..tostring(r.Error)
      avatar.nextHeal=clock()+15000
    end
  elseif now>=avatar.poll and now-lastAppraiseAt>=APPRAISE_GAP_MS and
      (not avatar.at or now-avatar.at>=3000) then
    lastAppraiseAt=now;avatar.poll=now+4500
    game.Actions.ObjectAppraise(id,{TimeoutMilliseconds=2500,MaxRetryCount=0})
  end
end

-- ctx.monsters minus the ones the health cache says are dead (ratio 0).
local function live_monsters(ctx)
  local out = {}
  for _, m in ipairs(ctx.monsters or {}) do
    local e = ST.hc[m.id]
    if not M.isAvatar(world_get(m.id)) and not (e and e.ratio <= 0) then out[#out + 1] = m end
  end
  return out
end

local function refresh_spells(now)
  if now - spellsAt < SPELL_REFRESH_MS then return end
  spellsAt = now
  local function knows(id)
    local ok, k = pcall(game.Character.KnowsSpell, id)
    return ok and k
  end
  SPELLS = M.pick_all(knows)
  SPELLS_LOW = M.pick_lows(knows)
  ST.bludge=M.bludgeSpell(knows)
  -- the skill the server's range uses, estimated (M.range_skill); unreadable -> 0 (constant part of the range only)
  local ok, b, f, s = pcall(function()
    local ch = game.Character
    return ch.Skill("LifeMagic").Base, ch.Attribute("Focus").Base, ch.Attribute("Self").Base
  end)
  RANGE_SKILL = ok and M.range_skill(b, f, s) or 0
end

-- Metres from me to `id`: ctx.monsters (RynthAi's scan), else RynthAi's DistanceTo, else the world objects (2D when
-- offered). nil when unknown (the range gate then lets the answer through).
local function target_distance(ctx, id)
  if type(id) ~= "number" or id == 0 then return nil end
  for _, m in ipairs(ctx.monsters or {}) do
    if m.id == id and type(m.distance) == "number" and finite(m.distance) and m.distance >= 0 then return m.distance end
  end
  local ai = ai_module()
  if ai then
    local ok, d = pcall(ai.DistanceTo, id)
    if ok and type(d) == "number" and finite(d) and d >= 0 then return d end
  end
  local wo = world_get(id)
  if wo then
    local ok, d = pcall(function()
      local me = game.Character.Weenie
      if type(me.DistanceTo2D) == "function" then return me:DistanceTo2D(wo) end
      return me:DistanceTo(wo)
    end)
    if ok and type(d) == "number" and finite(d) and d >= 0 then return d end
  end
  return nil
end

-- env.inRange for the planners: M.in_range with this character's range skill and the live state.
local function in_range_fn(now)
  return function(spell, id, dist) return M.in_range(ST, S, spell, id, dist, RANGE_SKILL, now) end
end

local function knows_spell(id)
  local ok, k = pcall(game.Character.KnowsSpell, id)
  return ok and k == true
end

-- Line of sight from RynthAi's raycaster. It FAILS OPEN: before RynthAi's raycaster has loaded it answers
-- true, and with RynthAi not loaded at all it raises. Both mean "assume clear" here.
local function los_clear(id)
  local ai = ai_module()
  if not ai then return true end
  local ok, res = pcall(ai.IsPathClear, id)
  if not ok then return true end
  return res ~= false
end

-- Own HP in absolute points when known (a small heal moves it, a whole-percent ctx value would not).
-- nil when neither the game nor ctx knows.
local function cur_hp(ctx)
  local ok, hp, mx = pcall(function() return game.Character.Health, game.Character.MaxHealth end)
  if ok and type(hp) == "number" and type(mx) == "number" and mx > 0 then return hp end
  return M.hp_of(ctx)
end

-- Own missing HP in points (0 at full health), or nil when the game's numbers are unreadable.
local function own_missing_hp()
  local ok, hp, mx = pcall(function() return game.Character.Health, game.Character.MaxHealth end)
  if ok and type(hp) == "number" and type(mx) == "number" and mx > 0 then return math.max(0, mx - hp) end
  return nil
end

-- Own HP percent: ctx.healthPct, else the game's own numbers, else nil (unknown is never "full").
local function own_hp_pct(ctx)
  local h = M.hp_of(ctx)
  if h then return h end
  local ok, hp, mx = pcall(function() return game.Character.Health, game.Character.MaxHealth end)
  if ok and type(hp) == "number" and type(mx) == "number" and mx > 0 then return hp * 100 / mx end
  return nil
end

-- Own stamina percent: ctx.staminaPct, else the game's own numbers, else nil (unknown: Stamina to Health is skipped).
local function own_stam_pct(ctx)
  local s = ctx and ctx.staminaPct
  if type(s) == "number" and s >= 0 then return s end
  local ok, st, mx = pcall(function() return game.Character.Stamina, game.Character.MaxStamina end)
  if ok and type(st) == "number" and type(mx) == "number" and mx > 0 then return st * 100 / mx end
  return nil
end

-- A health sample (event or ctx.targetHealth). An HP drop is fed to the bolt-miss check.
-- fromPush: the sample is a server "health" push event. ctx.targetHealth is re-read on every request (stale or not), so it keeps
-- the cached ratio fresh but is no evidence that the target's health was sampled since a cast (m.lastSampleAt).
local function see_health(id, ratio, cur, max, now, fromPush)
  local old = ST.hc[id]
  local oldRatio = old and old.ratio
  local dropped = M.note_health(ST.hc, id, ratio, cur, max, now)
  local mSeen = ST.miss[id]
  if mSeen and fromPush then mSeen.lastSampleAt = now end         -- a health push of this target arrived (M.settle_hec_hit)
  if ratio <= 0 then M.note_dead(ST, id) end         -- dead: its pending checks are hits, its mark (and a recycled id's) is gone
  if dropped then
    M.note_damage(ST, id, oldRatio, ratio, ST.hc[id].max, now)
    local m = ST.miss[id]
    if m and S then M.note_drop(m, S, now, ST.lastAoeAt, ST.hitLineSeen) end
  end
end

-- Facing data: my ServerPosition (cell, origin + orientation quaternion) and a monster's cell + origin are readable
-- (WorldObject.ServerPosition; the player's orientation is the full pose, a monster's is its heading). Origin X/Y are
-- LOCAL to the landblock (0..192 m), so positions are made global with the cell id:
-- gx = landblockX * 192 + X, gy = landblockY * 192 + Y. A neighbour across a landblock edge is otherwise ~190 m away
-- on the wrong side. Unreadable cell -> nil -> the tier falls back to distance only.

local function my_pose()
  local ok, cell, x, y, q = pcall(function()
    local sp = game.Character.Weenie.ServerPosition
    local fr = sp.Frame
    return sp.Landcell, fr.Origin.X, fr.Origin.Y, fr.Orientation
  end)
  if not ok or type(q) ~= "table" then return nil end
  local gx, gy = M.global_xy(cell, x, y)
  if not gx then return nil end
  return { x = gx, y = gy, q = q }
end

local function monster_xy(wo)
  if not wo then return nil end
  local ok, cell, x, y = pcall(function()
    local sp = wo.ServerPosition
    local o = sp.Frame.Origin
    return sp.Landcell, o.X, o.Y
  end)
  if not ok then return nil end
  local gx, gy = M.global_xy(cell, x, y)
  if not gx then return nil end
  return { x = gx, y = gy }
end
-- Preference tier of one monster (see M.drain_tier). Facing is used only when both positions are readable;
-- otherwise the tier falls back to distance only.
local function tier_of(selected, distance, wo)
  if not S.drainPreferFightTarget then return nil end
  local inCone = nil
  if not selected and (distance or math.huge) > S.drainCloseRange then
    local me, mob = my_pose(), monster_xy(wo)
    if me and mob then inCone = M.in_cone(me, me.q, mob, S.drainFacingConeDeg) end
  end
  return M.drain_tier(S, selected, distance, inCone)
end

-- Drain candidates: ctx.targetId first (if any), then the living ctx.monsters within the longest possible range that
-- have a cached health entry no older than STALE_MS (the server stops updating a monster once it is no longer
-- selected). Each carries its real distance (the fight target too); plan_heal drops the ones no known drain reaches.
-- Crimson Harvest extras are the nearest other cached monsters within crimsonRadius.
local function drain_candidates(ctx, now)
  local mons = live_monsters(ctx)
  local tid = ctx.targetId or 0
  local pool = {}
  if tid > 0 and not M.isAvatar(world_get(tid)) then pool[1] = { id = tid, distance = target_distance(ctx, tid), selected = true } end
  for _, m in ipairs(mons) do
    if m.id ~= tid then pool[#pool + 1] = m end
  end

  local function build(m)
    local e = ST.hc[m.id]
    local wo = world_get(m.id)
    local c = { id = m.id, name = wo and wo.Name or tostring(m.id), ratio = e.ratio, dist = m.distance,
                cur = (e.cur > 0) and e.cur or nil, tier = tier_of(m.selected, m.distance, wo) }
    if S.crimsonHarvest and wo then
      local near = {}
      for _, o in ipairs(pool) do
        local oe = ST.hc[o.id]
        if o.id ~= m.id and oe and oe.cur > 0 and now - oe.t <= STALE_MS then
          local owo = world_get(o.id)
          local d = owo and wo:DistanceTo(owo) or math.huge
          if d <= S.crimsonRadius then near[#near + 1] = { d = d, cur = oe.cur } end
        end
      end
      table.sort(near, function(a, b) return a.d < b.d end)   -- nearest first: which 4 the server picks is unknown
      c.extra = {}
      for i = 1, math.min(CRIMSON_MAX_EXTRA, #near) do c.extra[i] = near[i].cur end
    end
    return c
  end

  local cands = {}
  for _, m in ipairs(pool) do
    local e = ST.hc[m.id]
    if e and (m.selected or (now - e.t <= STALE_MS and (m.distance or math.huge) <= M.MAX_RANGE)) then
      cands[#cands + 1] = build(m)
    end
  end
  return cands
end

-- The monsters of the last request (id, metres from me): a strike chat line names a monster, and this is where its id is found.
local function remember_monsters(ctx)
  local l = {}
  for _, m in ipairs(ctx.monsters or {}) do
    if type(m) == "table" and type(m.id) == "number" then l[#l + 1] = { id = m.id, distance = m.distance } end
  end
  ST.mons = l
end

-- Living monsters called `name` (the primary and the fight target included) with their distance from the PRIMARY target
-- (nil when a position is unreadable) and from me, for M.wb_pick_strike.
local function strike_cands(primary, name)
  WG = {}
  local pwo = world_get(primary)
  local pool, seenId = {}, {}
  local function add(id, me)
    if type(id) ~= "number" or id == 0 or seenId[id] then return end
    seenId[id] = true
    pool[#pool + 1] = { id = id, me = me }
  end
  for _, m in ipairs(ST.mons or {}) do add(m.id, m.distance) end
  if ST.fight then add(ST.fight.id, nil) end
  add(primary, nil)
  local out = {}
  for _, c in ipairs(pool) do
    local e = ST.hc[c.id]
    local wo = (not (e and e.ratio <= 0)) and world_get(c.id) or nil
    if wo and wo.Name == name then
      local d
      if pwo then
        local ok, dd = pcall(function() return pwo:DistanceTo(wo) end)
        if ok and type(dd) == "number" and finite(dd) then d = dd end
      end
      out[#out + 1] = { id = c.id, d = d, me = c.me or math.huge }
    end
  end
  return out
end

-- Monsters of ctx within r metres of me (ctx.monsters carries distances from me).
local function count_around_me(ctx, r)
  local n = 0
  for _, m in ipairs(live_monsters(ctx)) do
    if (m.distance or math.huge) <= r then n = n + 1 end
  end
  return n
end

-- Monsters of ctx within r metres of the target (positions via game.World), the target excluded.
local function count_around_target(ctx, tid, r)
  local two = world_get(tid)
  if not two then return 0 end
  local n = 0
  for _, m in ipairs(live_monsters(ctx)) do
    if m.id ~= tid then
      local wo = world_get(m.id)
      if wo and two:DistanceTo(wo) <= r then n = n + 1 end
    end
  end
  return n
end

---------------------------------------------------------------------------------------------------
-- The handlers. They never cast and never yield; a bug in here declines the request (RynthAi acts natively)
-- instead of raising, so three errors cannot unregister us.
---------------------------------------------------------------------------------------------------
-- Ask for a one-time appraisal when the target's absolute HP is unknown (the loop does it, rate-limited).
local function want_appraise(id)
  if not S.appraiseTargets or APPRAISED[id] then return end
  local e = ST.hc[id]
  if e and e.max > 0 and e.cur > 0 then return end
  appraiseWant = id
end

local function common_prelude(kind, ctx, now)
  if angle.last and kind=="attack" then pcall(angle.observe,ctx,now) end
  refresh_spells(now)
  M.process_last(ST, S, kind, ctx, now)
  M.drain_sample(ST, cur_hp(ctx), now)
  M.drain_check(ST, S, now)
end

function angle.set(v)
  if not is_listed() or game.CharacterId~=1342177480 then return end
  local value=M.angleValue(v)
  if not value then say("Use /bm angle 0-90 or stats");return end
  angle.value,angle.note=value,"Ready"
  angle.cancel("Angle changed")
  sset("ravenAngle",value)
  say("Raven Fury "..(value==0 and "Direct" or tostring(value).." degrees"))
end
function angle.cancel(reason)
  local r=angle.last
  if r and r.waiting then
    r.waiting=false
    r.row.skips=(r.row.skips or 0)+1
    angle.note=reason
  end
end
function angle.timing(during,ms,request)
  if not is_listed() or game.CharacterId~=1342177480 then return end
  if not ms or ms<0 or ms>2000 or ms~=math.floor(ms) then say("Delay must be 0-2000 ms");return end
  angle.cancel("Timing changed")
  angle.during,angle.delay=during,ms
  angle.request=during and request==true
  sset("ravenRequest",angle.request)
  sset("ravenDuring",during)
  sset("ravenDelay",ms)
end
function angle.label()
  return (angle.request and "Request" or angle.during and "During" or "Before").." | delay "..angle.delay.." ms"
end
function angle.observe(ctx,now)
  local r=angle.last
  if not r or not r.seq then return end
  local last,p=ctx.last,ctx.pending
  if type(last)=="table" and last.seq==r.seq then
    if not r.resolved and type(last.err)=="number" and last.err>0 then r.row.errors=(r.row.errors or 0)+1 end
    r.resolved=true
    angle.cancel("Cast finished before turn")
    return
  end
  if not r.waiting then return end
  if type(p)=="table" then
    if p.seq~=r.seq or p.spell~=r.spell then angle.cancel("Different cast");return end
    if not r.start then r.start=type(p.at)=="number" and p.at>=r.at and p.at<=now and p.at or now end
  end
  if ctx.targetId and ctx.targetId~=r.id then angle.cancel("Target changed") end
end
function angle.prepare(wo,now,id,seq,spell)
  local v=angle.value
  local row=angle.rows[v] or {requests=0,hits=0,damage=0,aligned=0}
  angle.rows[v]=row
  row.requests=row.requests+1
  local r={at=now,row=row,id=id,seq=seq,spell=spell}
  angle.last=r
  angle.note="Direct"
  if v==0 then return end
  if angle.during then
    r.waiting=true
    r.idle=not game.Character.Busy
    r.request=angle.request
    angle.note=r.request and "Waiting from request" or "Waiting for cast"
    return
  end
  angle.turn(r,wo,now)
end
function angle.turn(r,wo,now)
  local row,v=r.row,angle.value
  angle.note="Direct fallback"
  local me=my_pose()
  local mob=monster_xy(wo)
  if not mob then angle.note="Direct fallback (target position)";return end
  local goal=M.ringAngle(me,mob.x,mob.y,v)
  if not goal or not M.forward(me.q) then return end
  r.requested=goal
  if M.aligned(me,goal) then
    row.aligned=row.aligned+1
    angle.note="Aligned"
    return
  end
  local heading=string.format("%.2f",math.floor(goal*100+0.5)%36000/100):gsub(",",".")
  local ok,result=pcall(command,"/ub face "..heading)
  if not ok or result==false then angle.note="Direct fallback (turn rejected)";return end
  r.goal=goal
  r.turnAt=now
  row.sent=(row.sent or 0)+1
  angle.note="Turn "..heading.." at +"..math.floor(now-r.at).." ms"
end
function angle.poll(now)
  local r=angle.last
  if not r or not r.waiting then return end
  local ai=ai_module()
  if game.CharacterId~=1342177480 or not is_on() or not ai or not ai.MacroRunning
    or game.State~="InGame" or game.Character.InPortalSpace or game.Character.CombatModeName~="Magic"
    or not game.World.Exists(r.id) then angle.cancel("Inactive or target gone");return end
  if r.request then
    if game.Character.Busy then r.sawBusy=true
    elseif r.sawBusy then angle.cancel("Busy ended before turn");return end
  else
    if not r.start and now-r.at>750 then angle.cancel("Cast start unverified");return end
    if not game.Character.Busy then
      if r.start then angle.cancel("Busy ended before turn") end
      return
    end
    if not r.start and r.idle then r.start=now end
    if not r.start then return end
  end
  local late=now-(r.request and r.at or r.start)-angle.delay
  if late<0 then return end
  if late>(r.request and 50 or 125) then angle.cancel("Turn window missed");return end
  r.waiting=false
  angle.turn(r,game.World.Get(r.id),now)
end
function angle.check(now)
  local r=angle.last
  if not r or not r.goal then return end
  if now-r.turnAt>1200 then angle.note="Turn unverified";r.goal=nil
  elseif M.aligned(my_pose(),r.goal) then
    r.row.aligned=r.row.aligned+1
    angle.note="Aligned"
    r.goal=nil
  end
end
function angle.hit(text,now)
  local r=angle.last
  local before=r.row.hits
  M.ringHit(r,text,now)
  if r.sampled or before==r.row.hits then return end
  r.sampled=true
  if r.tooLate then
    angle.note="Hit before turn"
    r.row.skips=(r.row.skips or 0)+1
    return
  end
  if not r.requested then return end
  local me=my_pose()
  if not me then return end
  local x,y=M.forward(me.q)
  if not x then return end
  local errorDeg=math.abs((M.bearing(x,y)-r.requested+540)%360-180)
  if r.goal and errorDeg<=3 then r.row.aligned=r.row.aligned+1 end
  r.goal=nil
  r.row.samples=(r.row.samples or 0)+1
  if errorDeg<=3 then r.row.held=(r.row.held or 0)+1 end
  angle.note=string.format("At hit: %.1f deg off",errorDeg)
end
local party={rows={},used={},note="Off"}
function party.update(now)
  if now<(party.readAt or 0) then return end
  party.readAt=now+500
  party.fresh=false
  if not reg.attack or not is_on() or game.CharacterId~=1342177480 or not S.fellowSupport or game.State~="InGame" then
    if party.token then
      party.fs.DeleteFile("support.request")
      party.token=nil;party.rows={};party.used={}
    end
    party.note="Off"
    return
  end
  local ai=ai_module()
  if not ai or not ai.Available then party.note="Waiting for RynthAi";return end
  local other=ai.GetSetting("HealOthersOn")
  party.native=not (other==false or other==0 or other=="0" or other=="false")
  party.fs=party.fs or require("filesystem").GetData()
  if not party.token or now>=party.renew then
    party.token=party.token or string.format("%.0f",now)..tostring(math.random(10000,99999))
    party.renew=now+10000
    if not party.fs.WriteText("support.request",party.token) then party.note="Cannot request vitals";return end
  end
  local text=party.fs.ReadText("support.vitals") or ""
  local rows,seq=M.supportRows(text,party.token)
  if seq~=party.seq then party.seq=seq;party.changed=now end
  if not seq or math.abs(now-tonumber(seq))>3000 or now-party.changed>3000 then party.rows={};party.note="Waiting for SammVitals";return end
  local count=0
  for _,m in ipairs(rows) do
    local o=game.World.Get(m.id)
    m.name=o and o.Name or "Out of sight"
    local d=o and ai.DistanceTo(m.id)
    m.near=d and d>=0 and d<=27.432 and ai.IsPathClear(m.id)
    if m.near then count=count+1 end
  end
  party.rows=rows;party.fresh=count>0
  if M.meter.open and M.meter.open.sampleSeq~=seq then M.meter.open.sampleSeq=seq; pcall(M.meterSample,M.meter,rows,tonumber(seq)) end
  party.note=party.native and "Drains paused: check Heal Others" or
    count==0 and "No fresh nearby fellows" or "Watching "..count.." nearby"
end
function party.targets(ctx,t)
  local out,seen={},{}
  local function add(id,d)
    if not id or seen[id] or not d or d<0 or d>27.432 or id==game.CharacterId then return end
    seen[id]=true
    local o=world_get(id)
    local e=ST.hc[id]
    if not o or M.isAvatar(o) or o.ObjectClassName~="Monster" or (e and e.ratio<=0) or not o.Name
       or o.Name:lower():find("mule",1,true) or (o:Value(InstanceId.PetOwner,0) or 0)~=0
       or (o:Value(InstanceId.Owner,0) or 0)~=0 then return end
    ST.miss[id]=ST.miss[id] or M.new_miss()
    out[#out+1]={id=id,name=o.Name,dist=d,miss=ST.miss[id]}
  end
  add(t.id,t.dist)
  for _,m in ipairs(ctx.monsters or {}) do add(m.id,m.distance) end
  return out
end

-- Hunting companion. Never select, move, change stance, or wait in the combat handler.
local mule={note="Waiting for hunt",nextCast=0,scan=0,poll=0}
mule.options={{"muleOnly","Mule Only (skip Duo)"},{"muleSummon","Auto summon"},{"muleBuff","Auto buff"},{"muleHeal","Heal below 85%"},{"muleYield","Magic Yield VII"},{"muleVuln","Bludgeoning Vulnerability"}}
do
  local C=game.Character
  local function say(t) print("[Mule] "..t) end
local buffs={
 {2052,"Armor"},{2184,"Regeneration"},{2244,"Invulnerability"},
 {2280,"Magic Resistance"},{2242,"Impregnability"},
 {2148,"Acid Protection"},{2150,"Blade Protection"},{2152,"Bludgeoning Protection"},
 {2154,"Cold Protection"},{2156,"Fire Protection"},{2158,"Lightning Protection"},
 {2160,"Piercing Protection"},
 {2058,"Coordination"},{2080,"Quickness"},{2060,"Endurance"},
 {2086,"Strength"},{2066,"Focus"},{2090,"Willpower"},
 {2308,"Heavy Weapons"},{2202,"Light Weapons"},{2222,"Finesse Weapons"},
 {2206,"Missile Weapons"},{2266,"Life Magic"},{2182,"Mana Renewal"},
 {2186,"Rejuvenation"},{2322,"War Magic"},{2214,"Creature Enchantment"},
 {5409,"Void Magic"},{6030,"Swift Killer"},{6013,"Heart Seeker"},{5996,"Blood Drinker"}
}
-- Server chat can confirm a spell before the client's action queue sees UseDone.
local names={
 [2052]="Executor's Boon",[2184]="Hydra's Head",[2244]="Web of Defense",
 [2280]="Web of Resistance",[2242]="Web of Deflection",[2148]="Caustic Boon",
 [2150]="Boon of the Blade Turner",[2152]="Boon of the Mace Turner",
 [2154]="Icy Boon",[2156]="Fiery Boon",[2158]="Storm's Boon",
 [2160]="Boon of the Arrow Turner",[2058]="Boon of Refinement",[2080]="Ogfoot",
 [2060]="Temeritous Touch",[2086]="Might of the 5 Mules",[2066]="Calming Gaze",
 [2090]="Bolstered Will",[2206]="Missile Weapon Mastery Other VII",
 [2308]="Heavy Weapon Mastery Other VII",[2202]="Light Weapon Mastery Other VII",
 [2315]="Light Weapon Mastery Other VII",[2222]="Finesse Weapon Mastery Other VII",
 [2266]="Harlune's Boon",[2182]="Battlemage's Boon",[2186]="Tenaciousness",
 [2322]="Hieromancer's Boon",[2214]="Adja's Boon",[5409]="Void Magic Mastery Other VII",
 [6030]="Aura of Swift Killer Other VII",[6013]="Aura of Heart Seeker Other VII",
 [5996]="Aura of Blood Drinker Other VII",[2074]="Gossamer Flesh",
 [2282]="Futility",[2318]="Gravity Well",[2228]="Broadside of a Barn",[2056]="Ataxia",[2084]="Belly of Lead"
}
-- Optional item buffs. Discover exact learned names once, after login.
local extraReady=false
local function addItemBuffs()
  if extraReady then return end
  local sb=C.SpellBook
  if not sb then return end
  local ok,ids=pcall(function() return sb.KnownSpellIds() end)
  if not ok or not ids then ok,ids=pcall(function() return sb:KnownSpellIds() end) end
  if not ok or not ids then return end
  local known={}
  for k,v in pairs(ids) do
    local id=type(v)=="number" and v or (v==true and k)
    if type(id)=="number" and id>0 then
      local good,n=pcall(function() return sb.Name(id) end)
      if good and n and n~="" then known[string.lower(n)]=id end
    end
  end
  if not next(known) then return end
  extraReady=true
  local function add(label,...)
    local choices,seenIds={},{}
    for _,n in ipairs({...}) do
      local id=known[string.lower(n)]
      if id and not seenIds[id] and C.KnowsSpell(id) then
        names[id]=n
        choices[#choices+1]=id
        seenIds[id]=true
      end
    end
    if choices[1] then
      buffs[#buffs+1]={choices[1],label,choices=choices,rank=1}
    else say("Not learned: "..label) end
  end
  add("Impenetrability","Incantation of Impenetrability","Brogard's Defiance","Impenetrability VII")
  add("Acid Bane","Incantation of Acid Bane","Olthoi's Bane","Acid Bane VII")
  add("Blade Bane","Incantation of Blade Bane","Swordsman's Bane","Blade Bane VII")
  add("Bludgeon Bane","Incantation of Bludgeon Bane","Incantation of Bludgeoning Bane","Tusker's Bane","Bludgeoning Bane VII","Bludgeon Bane VII")
  add("Flame Bane","Incantation of Flame Bane","Inferno's Bane","Flame Bane VII")
  add("Frost Bane","Incantation of Frost Bane","Gelidite's Bane","Frost Bane VII")
  add("Lightning Bane","Incantation of Lightning Bane","Astyrrian's Bane","Lightning Bane VII")
  add("Piercing Bane","Incantation of Piercing Bane","Archer's Bane","Piercing Bane VII")
  add("Defender","Aura of Defender Other VII","Defender VII")
end

  -- Share learned spell names only. Avatar timers and refusals belong to its own ID.
  local plan={}
  local ab={next=0,active={},discover=0}
  local function syncAvatarPlan(now)
    if not extraReady and now>=ab.discover then
      ab.discover=now+30000
      pcall(addItemBuffs)
    end
    for i=#plan+1,#buffs do
      local b=buffs[i]
      plan[i]={spell=b.choices and b.choices[1] or b[1],label=b[2],item=i>28}
    end
  end
  function mule.avatarChat(text,now)
    local spell,who=text:match("^You cast (.-) on (.+)$")
    if not who or who:gsub(", refreshing .*$",""):gsub("[.!]$","")~="Allegiance Avatar" then return end
    for _,b in ipairs(plan) do
      if b.sent and now-b.sent<=18000 and b.owner==ab.id and (spell==names[b.id] or spell==b.live) then
        ab.active[b.id]=math.huge
        b.fail,b.retry=nil,nil
        b.sent=nil
        break
      end
    end
  end
  function mule.resumeCombat()
    local ai=ab.control
    if not ai then return end
    if game.CharacterId~=1342177480 then return end
    if not truthy(ai.GetSetting("EnableCombat")) then ai.SetSetting("EnableCombat",1) end
    if truthy(ai.GetSetting("EnableCombat")) then
      ab.control=nil;avatar.buffHold=nil
      sset(PREV_KEY,nil)
    end
  end
  local function hold(ai,now)
    if not ab.control then
      if not truthy(ai.GetSetting("EnableCombat")) then return false end
      sset(PREV_KEY,true)
      ab.control=ai
      ai.SetSetting("EnableCombat",0)
      if truthy(ai.GetSetting("EnableCombat")) then mule.resumeCombat();return false end
    end
    avatar.buffHold=avatar.buffHold or now+8000
    return true
  end
  function mule.guardCycle(now)
    if ab.control and (not S or not S.avatarBuff or not S.fellowSupport or not is_on()
        or not reg.attack or not avatar.near or not ab.control.MacroRunning or C.InPortalSpace
        or now>=(avatar.buffHold or 0) or C.Health<C.MaxHealth*.90
        or M.avatarLow(avatar,S,now) or avatar.hp==0 or C.CombatModeName~="Magic") then
      mule.resumeCombat()
    end
  end
  function mule.avatarTick(ai,now)
    local p=ab.pending
    if p then
      if not p.action.IsFinished then return true end
      ab.pending=nil
      if p.action.Success then
        ab.active[p.id]=math.huge
      elseif p.buff.sent then
        local err=tostring(p.action.Error)
        if err=="TooBusy" then
          p.buff.retry=now+5000
        elseif err:find("InvalidTarget",1,true) or err=="UnknownSpellId" then
          p.buff.retry=math.huge
        else
          p.buff.fail=(p.buff.fail or 0)+1
          p.buff.retry=p.buff.fail>=2 and math.huge or now+18000
        end
      end
    end
    if not S.avatarBuff or not S.fellowSupport or not avatar.near or not avatar.id or avatar.hp==0
      or game.State~="InGame" or C.InPortalSpace or not ai.MacroRunning or (not ab.control and not truthy(ai.GetSetting("EnableCombat")))
      or C.MaxHealth<=0 or C.Health<C.MaxHealth*.90 or M.avatarLow(avatar,S,now) or C.CombatModeName~="Magic" then
      mule.resumeCombat();return
    end
    if party and party.fresh then
      for _,m in ipairs(party.rows) do
        if m.near and m.h>0 and m.h<S.fellowHealth and ab.healStamp~=m.stamp then
          ab.healStamp=m.stamp;ab.healAt=now;break
        end
      end
    end
    if ab.healAt and now-ab.healAt<1500 then mule.resumeCombat();return end
    local id=avatar.id
    if id~=ab.id then
      ab.id,ab.active,ab.next,ab.complete=id,{},0,false
      for _,b in ipairs(plan) do b.retry=nil;b.sent=nil;b.fail=nil end
      avatar.buffNote="Watching"
    end
    if ab.complete then mule.resumeCombat();return end
    if now<ab.next or now<(mule.commandUntil or 0)
      or (mule.pending and not mule.pending.action.IsFinished) or game.ActionQueue.Count>0 then return ab.control~=nil end
    local d=ai.DistanceTo(id)
    if not d or d<0 or d>27.432 or not ai.IsPathClear(id) or not M.isAvatar(game.World.Get(id)) then mule.resumeCombat();return end
    syncAvatarPlan(now)
    local n,due,skipped=0,nil,0
    for _,b in ipairs(plan) do
      if not b.id then
        b.id=b.spell
        if b.id==2202 and not C.KnowsSpell(2202) and C.KnowsSpell(2315) then b.id=2315 end
      end
      if (ab.active[b.id] or 0)>now then n=n+1
      elseif b.retry==math.huge then skipped=skipped+1
      elseif not due and now>=(b.retry or 0) then
        if C.KnowsSpell(b.id) then due=b else b.retry=math.huge;skipped=skipped+1 end
      end
    end
    avatar.buffNote=n.." active / "..#plan..(skipped>0 and " | "..skipped.." skipped" or "")..(due and " | "..due.label or "")
    if not due then
      ab.complete=extraReady and n+skipped==#plan
      ab.next=now+5000;mule.resumeCombat();return
    end
    if not hold(ai,now) then return end
    if C.Busy then return true end
    avatar.buffHold=now+8000
    due.retry=now+60000
    due.sent,due.owner,due.live=now,id,C.SpellBook and C.SpellBook.Name(due.id)
    ab.next=now+750
    ab.pending={buff=due,id=due.id,at=now,action=game.Actions.CastSpell(due.id,id,{MaxRetryCount=0,TimeoutMilliseconds=6000})}
    return true
  end
  function mule.avatarPending() return ab.pending~=nil end
  function mule.ours(o)
    if not o or not o.Name or o.Name:gsub("’","'")~="Samm's Mule" then return false end
    local owner=o:Value(InstanceId.PetOwner,0)
    return not owner or owner==0 or owner==1342177480
  end
  function mule.health(id,h,now)
    if not id or id~=mule.id or not h or h<0 or h>1 then return end
    mule.hp,mule.at=h,now
    if h==0 and mule.dead~=id then
      mule.dead,mule.due=id,now+60000
      mule.wait=nil
      sset("muleDeathUntil",os.time()+60)
    elseif h>0 and mule.dead==id then
      mule.dead,mule.due=nil,nil
      sset("muleDeathUntil",0)
    end
  end
  local function confirm(b)
    if b.ok then return end
    b.ok=true
    b.refresh=b.sent+3600000
    sset("huntBuff"..b[1],os.time()+math.floor((b.refresh-clock())/1000))
  end
  function mule.chat(text,now)
    if mule.wait and now<=mule.wait and text=="Your mule returns to your vault." then
      mule.wait=nil;mule.due=now+5000;mule.recalled=true
      mule.id=nil;mule.hp=nil;mule.scan=0
      mule.note="Dismissed, waiting 5s"
    elseif text:sub(1,9)=="You cast " then
      local spell,target=text:gsub("’","'"):match("^You cast (.-) on (.+)$")
      if target and target:gsub(", refreshing .*$",""):gsub("[.!]$","")=="Samm's Mule" then
        for _,b in ipairs(buffs) do
          if b.sent and now-b.sent<=18000 and (spell==b.live or spell==names[b[1]]) then confirm(b);break end
        end
      end
    end
  end
  local function init(now)
    if mule.loaded then return end
    pcall(addItemBuffs)
    for _,b in ipairs(buffs) do
      if b[1]==2202 and not C.KnowsSpell(2202) and C.KnowsSpell(2315) then b[1]=2315 end
      local left=(tonumber(sget("huntBuff"..b[1],0)) or 0)-os.time()
      if left>0 and left<=3600 then b.refresh=now+left*1000 end
    end
    mule.loaded=true
  end
  function mule.rebuff()
    if mule.pending then return end
    for _,b in ipairs(buffs) do
      b.refresh,b.retry,b.sent,b.ok=nil,nil,nil,nil
      sset("huntBuff"..b[1],0)
    end
    mule.nextCast=0;mule.check=0
  end
  local function find()
    local W=game.World
    if mule.id and mule.id~=mule.dead and mule.ours(W.Get(mule.id)) then return mule.id end
    for _,o in ipairs(W.GetAll("Mule")) do
      if o.Id~=mule.dead and mule.ours(o) then return o.Id end
    end
    for _,o in ipairs(W.GetLandscape()) do
      if o.Id~=mule.dead and mule.ours(o) then return o.Id end
    end
  end
  local function settle(now)
    local p=mule.pending
    if not p then return end
    if not p.action.IsFinished then return true end
    mule.pending=nil
    local b=p.buff
    if not b then return end
    if not b.ok and p.action.Success then
      -- UseDone without matching chat is provisional, never persisted.
      b.refresh=b.sent+3600000
    elseif not b.ok then
      local busy=tostring(p.action.Error)=="TooBusy"
      b.retry=now+(busy and 4000 or 60000)
      if not busy and tostring(p.action.Error)~="TimedOut" and b.choices and b.choices[b.rank+1] then
        b.rank=b.rank+1;b[1]=b.choices[b.rank];b.sent=nil
      end
    end
  end
  local function cast(spell,id,b,now)
    mule.nextCast=now+2500
    if b then
      b.live=C.SpellBook and C.SpellBook.Name(spell)
      b.sent,b.ok=now,false
    end
    mule.note=b and b[2] or "Healing"
    mule.pending={buff=b,action=game.Actions.CastSpell(spell,id,{MaxRetryCount=0,TimeoutMilliseconds=6000})}
  end
  function mule.tick(ai,now)
    if settle(now) then return end
    if mule.reset then mule.reset=nil;mule.rebuff() end
    if not mule.started then
      local left=(tonumber(sget("muleDeathUntil",0)) or 0)-os.time()
      if left>0 and left<=60 then mule.due=now+left*1000 end
      mule.started=true
    end
    if game.State~="InGame" or C.InPortalSpace or not ai.MacroRunning or not truthy(ai.GetSetting("EnableCombat"))
       or C.MaxHealth<=0 or C.Health<C.MaxHealth*.7 then
      mule.pose=nil;mule.scan=0;mule.recall=nil;mule.note="Waiting for hunt";return
    end
    local pos=my_pose()
    local prev=mule.pose;mule.pose=pos
    local still=prev and pos and math.abs(pos.x-prev.x)+math.abs(pos.y-prev.y)<0.08
    local free=not C.Busy and game.ActionQueue.Count==0
    if mule.wait then
      if now<mule.wait then return end
      mule.wait=nil;mule.scan=0;mule.due=now+15000;mule.note="Dismissal unconfirmed"
    end
    if mule.recalled and mule.due and now<mule.due then return end
    if now>=mule.scan then
      local id=find()
      mule.scan=now+(id and 1000 or 2000)
      if id~=mule.id then mule.hp,mule.at=nil,nil end
      mule.id=id
      if id then
        if mule.dead then sset("muleDeathUntil",0) end
        mule.dead,mule.due,mule.recalled,mule.retry=nil,nil,nil,nil
      end
    end
    if not mule.id or mule.id==mule.dead then
      mule.recall=nil
      mule.due=mule.due or now+15000
      mule.note=(mule.dead and "Death cooldown " or "Summon in ")..math.max(0,math.ceil((mule.due-now)/1000)).."s"
      if now>=mule.due and free and S.muleSummon then
        mule.recalled=nil
        if find() then mule.scan=0;return end
        mule.retry=math.min(60000,(mule.retry or 7500)*2)
        mule.due=now+mule.retry
        if mule.dead and not game.World.Get(mule.dead) then mule.dead=nil end
        mule.commandUntil=now+1500
        command("/mule")
      end
      return
    end
    local id=mule.id
    if not mule.ours(game.World.Get(id)) then mule.scan=0;return end
    if mule.recall then
      if now>mule.recall then mule.recall=nil
      elseif free and S.muleSummon then
        mule.recall=nil;mule.wait=now+8000;mule.note="Confirming dismiss"
        mule.commandUntil=now+1500
        command("/mule dismiss");return
      end
    end
    mule.note="Present"
    if not free or not still or now<mule.nextCast or C.CombatModeName~="Magic" or C.Health<C.MaxHealth*.90
       or now-(ST.duoAttackAt or -10000)<2400 or now-(mule.hook or -10000)<1800 then return end
    if not S.muleHeal and not S.muleBuff then return end
    if now<(mule.check or 0) then return end
    mule.check=now+1000
    local dist=ai.DistanceTo(id)
    if not dist or dist<0 or dist>27.432 or not ai.IsPathClear(id) then mule.note="Outside cast reach";return end
    if S.muleHeal and mule.hp and mule.hp>0 and mule.hp<.85 and now-mule.at<=5000 and C.KnowsSpell(2072) then
      mule.hp=nil;cast(2072,id,nil,now);return
    end
    if S.muleHeal and now>=mule.poll and now-lastAppraiseAt>=APPRAISE_GAP_MS and now-(mule.at or -10000)>5000 then
      lastAppraiseAt=now;mule.poll=now+8000
      game.Actions.ObjectAppraise(id,{TimeoutMilliseconds=2200,MaxRetryCount=0});return
    end
    if not S.muleBuff then return end
    init(now)
    local due,n=nil,0
    for _,b in ipairs(buffs) do
      if now<(b.refresh or 0) then n=n+1
      elseif not due and now>=(b.retry or 0) then
        if C.KnowsSpell(b[1]) then due=b else b.retry=now+300000 end
      end
    end
    mule.count=n.."/"..#buffs
    if due then cast(due[1],id,due,now) else mule.nextCast=now+5000 end
  end
end

local function handle_attack(ctx, now)
  if not is_on() then return nil end
  common_prelude("attack", ctx, now)
  if (ctx.targetId or 0)~=0 and M.isAvatar(world_get(ctx.targetId)) then
    lastDecision,lastReason="Friendly Avatar","No offensive target"
    return nil
  end
  if (ctx.targetId or 0)~=0 then ST.duoAttackAt=now end
  local id = ctx.targetId or 0
  if id == 0 then lastDecision, lastReason = "attack: declined", "no target"; return nil end
  if type(ctx.targetHealth) == "number" and ctx.targetHealth >= 0 then see_health(id, ctx.targetHealth, 0, 0, now) end
  want_appraise(id)
  local e = ST.hc[id]
  local wo = world_get(id)
  local target = { id = id, name = wo and wo.Name or tostring(id), ratio = e and e.ratio or 1,
                   remaining = (e and e.max > 0) and e.ratio * e.max or nil, dist = target_distance(ctx, id) }
  ST.miss[id] = ST.miss[id] or M.new_miss()
  ST.fight = { id = id, name = target.name }
  remember_monsters(ctx)
  local env = {
    avatar=avatar,party=party,supportTargets=function() return party.targets(ctx,target) end,
    adaptive=game.CharacterId==1342177480, lastRaven=ST.lastRaven, lastDrain=ST.lastDrain,
    bludge=ST.bludge,wardenName=ST.wardenName,wardenAt=ST.wardenAt,
    failUntil=ST.failUntil, lichRatio=M.earlyLich(ST,now),
    wbKnown = ST.wbKnown, missing = own_missing_hp(), hitLineSeen = ST.hitLineSeen,
    wbLeft = M.wb_pending_blocks(ctx, id) and math.huge or M.wb_left_eff(ST, S, id, now),
    S = S, spells = SPELLS, lowSpells = SPELLS_LOW, minDamage = function(sid, nm, n) return M.learned_damage(ST, sid, nm, n) end,
    now = now, ctx = ctx, target = target, miss = ST.miss[id], lastAoeAt = ST.lastAoeAt,
    hpPct = own_hp_pct(ctx), knows = knows_spell, inRange = in_range_fn(now),
    countAroundMe = function(r) return count_around_me(ctx, r) end,
    countAroundTarget = function(r) return count_around_target(ctx, id, r) end,
    losClear = los_clear, spellFail = ST.spellFail,
  }
  local act, reason = M.plan_attack(env)
  if not act then
    lastDecision, lastReason = "attack: declined", tostring(reason)
    note_decision(lastReason, now)
    return nil
  end
  M.record_decision(ST, "attack", ctx.seq, { support=act.support, tag = act.tag, spell = act.spell, target = act.mobId or act.target,
                                             ratio0 = target.ratio, name = act.name or target.name, dist = act.dist or target.dist, at = now })
  M.arm_cast(ST, act, ctx.seq, act.name or target.name, now)
  lastDecision, lastReason = "attack: " .. act.tag .. " " .. tostring(act.spell) .. " -> " .. tostring(act.name), act.why
  note_decision(act.why, now)
  angle.cancel("New attack")
  if act.tag=="raven" and game.CharacterId==1342177480 then
    if not pcall(angle.prepare,wo,now,id,ctx.seq,act.spell) then angle.note="Direct fallback (angle error)" end
  end
  return M.answer(act)
end

local function handle_heal(ctx, now)
  if not is_on() then return nil end
  common_prelude("heal", ctx, now)
  if type(ctx.healLine) == "number" and ctx.healLine > 0 then lastHealLine = ctx.healLine end
  -- RynthAi's fight target rides along on heal requests too: its health feeds the cache and it is the first
  -- (always-considered) drain candidate.
  local tid = ctx.targetId or 0
  if tid > 0 and type(ctx.targetHealth) == "number" and ctx.targetHealth >= 0 then
    see_health(tid, ctx.targetHealth, 0, 0, now)
  end
  remember_monsters(ctx)
  if tid > 0 then
    local two = world_get(tid)
    ST.fight = { id = tid, name = two and two.Name or tostring(tid) }
  end
  local ch = game.Character
  local missing = 0
  if type(ch.MaxHealth) == "number" and ch.MaxHealth > 0 then missing = math.max(0, ch.MaxHealth - ch.Health) end
  local env = {
    S = S, spells = SPELLS, lowSpells = SPELLS_LOW, now = now, ctx = ctx, missing = missing, failUntil = ST.failUntil,
    hpPct = own_hp_pct(ctx), stamPct = own_stam_pct(ctx), knows = knows_spell, spellFail = ST.spellFail,
    inRange = in_range_fn(now),
    drainCandidates = function() return drain_candidates(ctx, now) end,
  }
  local act, reason = M.plan_heal(env)
  if not act then
    lastDecision, lastReason = "heal: declined", tostring(reason)
    note_decision(lastReason, now)
    return nil
  end
  if act.tag == "drain" and act.mobId and M.wb_known(S, ST) then M.wb_prov_set(ST, act.mobId, act.name, now) end
  M.record_decision(ST, "heal", ctx.seq, { tag = act.tag, spell = act.spell, target = act.mobId or 0, dist = act.dist,
                                           name = act.name, at = now })
  if act.tag == "drain" then M.arm_watch(ST, ctx.seq, act.mobId, cur_hp(ctx), act.name) end
  lastDecision, lastReason = "heal: " .. act.tag .. " " .. tostring(act.spell) .. " -> " .. tostring(act.name), act.why
  note_decision(act.why, now)
  angle.cancel("Healing")
  return M.answer(act)
end

local function guarded(fn, label)
  return function(ctx)
    local now = clock()
    WG = {}
    local ok, a, b, c = pcall(fn, ctx, now)
    if not ok then
      errnote(label .. " handler error: " .. tostring(a), now)
      return nil
    end
    if a and b and b~=0 then
      local recipient=game.World.Get(b)
      if b==avatar.id or not recipient or M.isAvatar(recipient) or (recipient.Name and recipient.Name:lower():find("mule",1,true)) then return nil end
    end
    if a and (S.muleMode or S.avatarBuff) then mule.hook=now end
    if a and ctx.seq then
      local d=ST.decisions[label][ctx.seq]
      if d then pcall(M.meterRequest,M.meter,d,party.fresh and party.rows or nil,now) end
    end
    return a, b, c
  end
end

local on_attack = guarded(handle_attack, "attack")
local on_heal = guarded(handle_heal, "heal")

---------------------------------------------------------------------------------------------------
-- Registration lifecycle
---------------------------------------------------------------------------------------------------
local function unregister()
  local ai = ai_module()
  if ai then pcall(ai.ClearCombatHandlers) end
  reg.attack, reg.heal = false, false
end

-- Register whatever is still unregistered. Passive (and quiet after the first notice) when this is not a
-- Blood Mage, when RynthAi has no combat hook, or when the other script holds a kind.
local function try_register()
  if not is_on() then return end
  if not M.is_blood_mage(knows_spell) then
    notice("noblood", "BloodMage: no blood magic known on " .. char_name() .. ", leaving combat to RynthAi")
    return
  end
  local ai = ai_module()
  local info = hook_info(ai)
  if not (info and info.Supported == true) then
    notice("nohook", "BloodMage: this RynthAi has no combat hook (update RynthSuite); leaving combat to RynthAi")
    return
  end
  local kinds = {
    { "attack", "SetAttackHandler", on_attack },
    { "heal", "SetHealHandler", on_heal },
  }
  for _, k in ipairs(kinds) do
    local kind, fname, fn = k[1], k[2], k[3]
    if not reg[kind] and not lost[kind] then
      local okc, ok, why = pcall(ai[fname], fn)
      if okc and ok == true then
        reg[kind] = true
        dbg("registered the " .. kind .. " handler")
      else
        local reason = okc and tostring(why) or tostring(ok)
        if reason:find("no combat hook", 1, true) then
          notice("nohook", "BloodMage: this RynthAi has no combat hook (update RynthSuite); leaving combat to RynthAi")
          return
        end
        notice("refused_" .. kind, "BloodMage: " .. reason .. "; leaving " .. kind .. " decisions to RynthAi")
      end
    end
  end
  if reg.attack or reg.heal then
    notice("registered", "BloodMage: combat hook active (RynthAi decides when and at whom, BloodMage picks the spell)")
  end
end

-- Handlers RynthLua dropped behind our back (three errors in a row) must not be re-registered in a loop.
local function check_lost()
  local info = hook_info(ai_module())
  if not info then return end
  local me = string.lower(my_name())
  for _, k in ipairs({ { "attack", "AttackOwner" }, { "heal", "HealOwner" } }) do
    local kind, field = k[1], k[2]
    if reg[kind] then
      local owner = info[field]
      if type(owner) ~= "string" or string.lower(owner) ~= me then
        reg[kind] = false
        lost[kind] = true
        say("the " .. kind .. " handler was removed by RynthLua; RynthAi chooses the " .. kind .. " spell again. /bm on re-registers")
      end
    end
  end
end

-- Registration wanted right now: enabled and logged in.
local function sync(now, force, assumeInGame)
  local ingame = assumeInGame or in_game()
  if ingame and raw_name() and not is_listed() and not forced then
    notice("unlisted", "[BloodMage] not a Blood Mage character (" .. char_name() .. "); idle. Samm on DreamWeave only.")
  end
  if not is_on() or not ingame then
    if reg.attack or reg.heal then unregister() end
    return
  end
  check_lost()
  if (reg.attack and reg.heal) then return end
  if not force and now < nextSync then return end
  nextSync = now + SYNC_RETRY_MS
  try_register()
end

---------------------------------------------------------------------------------------------------
-- Loop pieces
---------------------------------------------------------------------------------------------------
local function appraise_pass(now)
  local id = appraiseWant
  if not id or now - lastAppraiseAt < APPRAISE_GAP_MS then return end
  appraiseWant = nil
  WG = {}
  if APPRAISED[id] or not (reg.attack or reg.heal) then return end
  if not world_get(id) then return end
  APPRAISED[id] = true          -- once per object, whatever the outcome
  lastAppraiseAt = now
  await(game.Actions.ObjectAppraise(id, { TimeoutMilliseconds = 5000, MaxRetryCount = 0 }))
end

local function prune(now)
  local n = 0
  for _ in pairs(ST.hc) do n = n + 1 end
  if n > 400 then
    for id, e in pairs(ST.hc) do
      if now - e.t > 300000 then ST.hc[id] = nil; ST.miss[id] = nil; ST.failUntil[id] = nil; ST.cast[id] = nil; ST.marks[id] = nil end
    end
  end
  M.wb_sweep(ST, now)
  local a = 0
  for _ in pairs(APPRAISED) do a = a + 1 end
  if a > 400 then APPRAISED = {} end
end

-- Silent failure modes made audible: RynthAi never granting our claim, or a spellbook that reads empty.
local claimSince, warnedClaim, warnedSpells = nil, false, false
local function visibility_pass(now)
  local info = hook_info(ai_module())
  if info then
    if info.Claimed == true then
      claimSince, warnedClaim = nil, false
    else
      claimSince = claimSince or now
      if not warnedClaim and now - claimSince >= CLAIM_WARN_MS then
        warnedClaim = true
        warn("a handler is registered but RynthAi has not granted the claim for " .. fmt(round((now - claimSince) / 1000))
             .. " s (another combat-hook owner?); RynthAi is choosing its own spells")
      end
    end
  end
  refresh_spells(now)
  if not warnedSpells and spellsAt > -1000000 and next(SPELLS) == nil then
    warnedSpells = true
    warn("the spell ladders read empty although handlers are registered; every request will be declined")
  end
end

local function loop_tick()
  local now = clock()
  local good=pcall(party.update,now)
  if not good then party.fresh=false;party.note="Vitals unavailable" end
  if angle.last and angle.last.goal then pcall(angle.check,now) end
  if not migrated and now >= nextMigrate then
    nextMigrate = now + SYNC_RETRY_MS
    migrate()
  end
  sync(now, false)
  if reg.attack or reg.heal then
    local ok, hp = pcall(function() return game.Character.Health end)
    if ok then M.drain_sample(ST, hp, now) end
    M.drain_check(ST, S, now)
    if not avatar.buffHold then appraise_pass(now) end
    prune(now)
    visibility_pass(now)
  end
end

---------------------------------------------------------------------------------------------------
-- Health events: the only live source of monster HP.
---------------------------------------------------------------------------------------------------
on("health", function(targetId, ratio, current, max)
  if S and S.muleMode and targetId==mule.id then
    local h=ratio
    if max and max>0 and current and (current>0 or ratio==0 or ratio==nil) then h=current/max end
    mule.health(targetId,h,clock());return
  end
  if targetId==avatar.id and type(ratio)=="number" and ratio>=0 and ratio<=1 then
    avatar.hp,avatar.at=ratio,clock()
    return
  end
  see_health(targetId, ratio, current, max, clock(), true)
end)

-- Resisted bolts: "<name> resists your spell" settles the newest pending bolt on that name as a hit.
local chatFn
local function unsubscribe_chat()
  if chatFn then pcall(off, "chat", chatFn); chatFn = nil end
end
local function subscribe_chat()
  unsubscribe_chat()
  chatFn = function(text, chatType)
    if type(text) ~= "string" or not S then return end
    if not (is_listed() or forced) then return end       -- idle on a character that is not a Blood Mage
    -- Every step runs on its own: a parser that raises (or a pattern MoonSharp finds too complex) must not stop the others.
    local function step(label, fn)
      local ok, err = pcall(fn)
      if not ok then warn("chat line handler error (" .. label .. "): " .. tostring(err)) end
    end
    if S.avatarBuff and text:sub(1,9)=="You cast " then pcall(mule.avatarChat,text,clock()) end
    if S.muleMode and text:sub(1,1)=="Y" then pcall(mule.chat,text,clock()) end
    if text:sub(1,1)=="Y" or text:sub(1,1)=="W" then pcall(M.meterChat,M.meter,text) end
    if avatar.id and (text:find("You heal Allegiance Avatar for ",1,true)==1 or
        (text:find("With Adja's Gift you restore ",1,true)==1 and text:find("to Allegiance Avatar",1,true))) then
      avatar.last="Healing confirmed";avatar.used=avatar.at
    end
    step("resist", function()
      local name = M.resist_name(text, chatType)
      if name then
        M.note_resist(ST, S, name, clock())
        M.wb_note_resist(ST, S, name, clock())
      end
    end)
    -- the per-hit line of a Hecatomb: the evidence a Hecatomb check is judged by (pets and fellows hurt the target too)
    step("hit", function() M.note_spell_hit(ST, S, text, clock(), function(nm) return #strike_cands(0, nm) end) end)
    if angle.last then step("ring",function() angle.hit(text,clock()) end) end
    step("warden",function() M.wardenLine(ST,text,clock()) end)
    -- one "You gain N points of ... due to casting Drain Health Other on <name>" per monster a drain struck
    step("gain", function()
      if M.wb_note_gain(ST, S, text, clock(), strike_cands) then
        sset("crimsonHarvestKnown", true)
        say("Crimson Harvest detected on " .. char_name() .. ": drains are tracked per struck monster")
      end
    end)
    -- Weakened Blood takes hold: matched on the text alone (the chat type the server uses for it is not known)
    step("takes-hold", function()
      if M.wb_note_chat(ST, S, text, clock()) then
        sset("weakenedBloodKnown", true)
        say("Weakened Blood detected on " .. char_name() .. ": the opener is active (weakenedBlood setting)")
      end
    end)
  end
  pcall(on, "chat", chatFn)
end
subscribe_chat()

-- Leaving the game (character select, logging out): every cache describes objects that no longer exist, and
-- object ids can be reused, so a "dead" or blacklisted id must not carry over.
local function reset_caches()
  ST = M.new_state()
  APPRAISED, appraiseWant = {}, nil
  SPELLS, SPELLS_LOW, spellsAt = {}, {}, -1000000
  RANGE_SKILL = 0
end
M.reset_caches = reset_caches

pcall(function()
  game.OnStateChanged.Add(function(e)
    if not e then return end
    if e.NewState == "InGame" then
      -- A GLOBAL autostart script outlives character switches: this is a different character's storage.
      subscribe_chat()
      printed, lost = {}, { attack = false, heal = false }
      reload_character()
      migrated, nextMigrate = false, 0
      load_wb()
      pcall(function() sync(clock(), true, true) end)
    else
      pcall(unregister)
      unsubscribe_chat()
      reset_caches()
      printed = {}
      claimSince, warnedClaim, warnedSpells = nil, false, false
    end
  end)
end)

---------------------------------------------------------------------------------------------------
-- Window (needs RynthCore engine API v71 with ImGui; the script works without it)
---------------------------------------------------------------------------------------------------
local function build_ui()
  local okV, views = pcall(require, "views")
  if not okV or not views then return end
  local okA, avail = pcall(function() return views.Available end)
  if not (okA and avail) then return end
  local okI, im = pcall(require, "imgui")
  if not okI or not im then return end
  local okH, h = pcall(function() return views.Huds.CreateHud("Blood Mage Support") end)
  if not okH or not h then return end
  ImGui, hud = im, h

  hud.OnRender.Add(function()
    if ImGui.Button(S.muleMode and (S.muleOnly and "Mule Only" or "Mule + Duo") or "Mule Mode OFF") then
      S.muleMode=not S.muleMode;mule.recall=nil;mule.pose=nil;mule.scan=0;save()
    end
    if S.muleMode then
      ImGui.SameLine();ImGui.Text(mule.note.."  "..(mule.count or ""))
      for _,pair in ipairs(mule.options) do
        local change,value=ImGui.Checkbox(pair[2],S[pair[1]])
        if change then S[pair[1]]=value;save() end
      end
      if S.muleSummon and ImGui.Button("Recall Mule") and mule.id and not mule.wait then mule.recall=clock()+10000 end
      if ImGui.Button("Rebuff Mule") then mule.reset=true end
    end
    if ImGui.Button(S.fellowSupport and "Support ON" or "Support OFF") then
      S.fellowSupport=not S.fellowSupport;party.fresh=false;save()
    end
    ImGui.SameLine();ImGui.Text(S.fellowSupport and party.note or "Normal combat")
    if S.fellowSupport then
      local changed,value=ImGui.Checkbox("Buff Allegiance Avatar",S.avatarBuff)
      if changed then S.avatarBuff=value;save() end
      if S.avatarBuff then ImGui.Text(avatar.near and (avatar.buffNote or "Preparing buffs") or "Waiting for nearby Avatar") end
    end
    if avatar.id and S.fellowSupport then
      local pct=avatar.at and clock()-avatar.at<=4500 and math.floor(avatar.hp*100+0.5).."%" or "waiting for HP"
      ImGui.Text("Avatar: "..pct.." | "..(avatar.last or "Watching"))
    end
    if ImGui.CollapsingHeader("Fellowship details",0) then
      local changed,h=ImGui.SliderInt("Health %",S.fellowHealth,1,100)
      if changed then S.fellowHealth=h;save() end
      local moved,s=ImGui.SliderInt("Stamina %",S.fellowStamina,1,100)
      if moved then S.fellowStamina=s;save() end
      if S.fellowSupport then
        for _,m in ipairs(party.rows) do
          ImGui.Text(m.name.."  HP "..m.h.."%  Stam "..m.s.."%"..(m.near and "" or " (away)"))
        end
        ImGui.Text(party.at and clock()-party.at<7000 and party.last or "Normal rotation")
      end
    end
    M.renderMeter(M.meter,ImGui,clock())
    ImGui.Text("Handlers: attack=" .. tostring(reg.attack) .. " heal=" .. tostring(reg.heal))
    ImGui.Text("Last: " .. tostring(lastDecision))
    ImGui.Text("Status: " .. tostring(status))
    ImGui.Text("Health cache: " .. (function() local n = 0 for _ in pairs(ST.hc) do n = n + 1 end return n end)() .. " monsters")
    if ImGui.CollapsingHeader("Experimental turning",0) then
    ImGui.Text("Raven Fury "..angle.value.." deg | "..angle.note)
    if ImGui.Button("Direct") then angle.set(0) end
    ImGui.SameLine()
    if ImGui.Button("11.25 deg") then angle.set(11.25) end
    ImGui.SameLine()
    if ImGui.Button("22.5 deg") then angle.set(22.5) end
    ImGui.SameLine()
    if ImGui.Button("90 deg") then angle.set(90) end
    local changed,deg=ImGui.SliderFloat("Offset",angle.value,0,90,"%.2f deg")
    if changed then angle.set(math.floor(deg*4+0.5)/4) end
    if ImGui.Button(angle.request and "Timing: Request" or angle.during and "Timing: During" or "Timing: Before") then
      angle.timing(not angle.request,angle.delay,angle.during and not angle.request)
    end
    local moved,ms=ImGui.SliderInt("Delay ms",angle.delay,0,2000)
    if moved then angle.timing(angle.during,ms,angle.request) end
    end
    if ImGui.Button(S.imperil and "Imperil ON" or "Imperil OFF") then
      S.imperil=not S.imperil;save()
    end
    ImGui.SameLine()
    if not (S.muleMode and S.muleOnly) and ImGui.Button(S.wardenBludge and "Warden Bludge ON" or "Warden Bludge OFF") then
      S.wardenBludge=not S.wardenBludge;save()
    end
    if ImGui.Button("Reset defaults") then S = M.defaults(); save();angle.set(0);angle.timing(false,500) end
    for _, group in ipairs(M.GROUPS) do
      if ImGui.CollapsingHeader(group, 32) then      -- 32 = ImGuiTreeNodeFlags.DefaultOpen
        for _, sp in ipairs(M.SCHEMA) do
          if sp.g == group then
            local ch, v
            if type(sp.d) == "boolean" then
              ch, v = ImGui.Checkbox(sp.k, S[sp.k])
            elseif sp.float then
              ch, v = ImGui.SliderFloat(sp.k, S[sp.k], sp.lo, sp.hi, "%.2f")
            else
              ch, v = ImGui.SliderInt(sp.k, math.floor(S[sp.k]), sp.lo, sp.hi)
            end
            if ch then S[sp.k] = v; save() end
            if sp.k == "enabled" and idle_note() then ImGui.Text(idle_note()) end
          end
        end
      end
    end
  end)
end

---------------------------------------------------------------------------------------------------
-- Chat commands
---------------------------------------------------------------------------------------------------
local function show_settings()
  for _, sp in ipairs(M.SCHEMA) do say(sp.k .. " = " .. fmt(S[sp.k])) end
end

local function show_status()
  local ai = ai_module()
  local info = hook_info(ai)
  say("enabled=" .. tostring(S.enabled) .. " inGame=" .. tostring(in_game()) .. " active=" .. tostring(is_on()))
  say("character: " .. char_name() .. (is_listed() and " (listed Blood Mage)" or (forced and " (not listed; /bm on override set)" or " (not listed; idle, Samm on DreamWeave only)")))
  if info then
    say("hook: supported=" .. tostring(info.Supported) .. " attackOwner=" .. tostring(info.AttackOwner)
        .. " healOwner=" .. tostring(info.HealOwner) .. " claimed=" .. tostring(info.Claimed))
  else
    say("hook: RynthAi module unavailable")
  end
  say("registered: attack=" .. tostring(reg.attack) .. " heal=" .. tostring(reg.heal)
      .. " removedByRynthLua: attack=" .. tostring(lost.attack) .. " heal=" .. tostring(lost.heal))
  say("blood mage: " .. tostring(M.is_blood_mage(knows_spell)))
  say("last decision: " .. tostring(lastDecision) .. " | " .. tostring(lastReason))
  local parts = {}
  for _, k in ipairs({ "drain", "bolt", "harm", "hecatomb", "raven" }) do
    local sid = (k == "drain" and S.drainLowest and SPELLS_LOW.drain) or SPELLS[k]
    local r = sid and M.usable_range(ST, S, sid, RANGE_SKILL, clock())
    if r then
      local until_ = ST.spellFail[sid]
      local bench = (until_ and until_ > clock()) and (" (benched " .. fmt(round((until_ - clock()) / 1000)) .. "s)") or ""
      parts[#parts + 1] = M.spell_label(sid) .. " " .. fmt(round(r * 10) / 10) .. " m" .. bench
    end
  end
  say("range (Life Magic for range ~" .. fmt(RANGE_SKILL) .. ", margin " .. fmt(S.rangeMargin) .. " m): "
      .. (#parts > 0 and table.concat(parts, ", ") or "no ranged spell known"))
  say(M.wb_status(S, ST, clock()))
  say(M.ch_status(S, ST))
  say(M.miss_status(S, ST, clock()))
  local w = M.healline_warning(S, lastHealLine)
  if w then say(w) end
end

local function on_command(args)
  args = tostring(args or ""):match("^%s*(.-)%s*$")
  local sub, rest = args:match("^(%S*)%s*(.*)$")
  sub = string.lower(sub or "")
  if sub == "on" then
    if not is_listed() then say("Only Samm on DreamWeave can enable this script.") return end
    S.enabled = true; save()

    lost = { attack = false, heal = false }
    printed = {}
    sync(clock(), true, false)
    say("enabled")
  elseif sub == "off" then
    S.enabled = false; save(); forced = false; sset("forceEnabled", false); unregister(); say("disabled (RynthAi chooses its own spells)")
  elseif sub=="mule" then
    rest=rest:lower()
    if rest=="on" or rest=="both" or rest=="only" or rest=="off" then
      S.muleOnly=rest=="only"
      S.muleMode=rest~="off";mule.recall=nil;mule.pose=nil;mule.scan=0;save()
    end
    say(S.muleMode and ((S.muleOnly and "Mule Only | " or "Mule + Duo | ")..mule.note) or "Mule Mode OFF | Duo")
  elseif sub=="bludge" then
    rest=rest:lower()
    if rest=="" or rest=="toggle" then S.wardenBludge=not S.wardenBludge
    elseif rest=="on" or rest=="off" then S.wardenBludge=rest=="on"
    elseif rest~="status" then say("Use /bm bludge [on | off | status]");return end
    if rest~="status" then save() end
    local id=M.bludgeSpell(knows_spell)
    ST.bludge=id
    say("Warden Bludge "..(S.wardenBludge and "ON" or "OFF").." | "..(id==4477 and "VIII (4477)" or id==2166 and "VII Tusker's Gift (2166)" or "No VII or VIII detected"))
  elseif sub=="support" then
    if not is_listed() then return end
    if rest=="" or rest=="toggle" then S.fellowSupport=not S.fellowSupport
    elseif rest=="on" or rest=="off" then S.fellowSupport=rest=="on"
    elseif rest~="status" then say("/bm support on | off | status");return end
    if rest~="status" then party.fresh=false;save() end
    say(S.fellowSupport and ("Support ON | "..party.note) or "Support OFF")
  elseif sub=="imp" or sub=="imperil" then
    rest=rest:lower()
    if rest=="" or rest=="toggle" then S.imperil=not S.imperil
    elseif rest=="on" or rest=="off" then S.imperil=rest=="on"
    elseif rest~="status" then say("Use /bm imp [on | off | status]");return end
    if rest~="status" then save() end
    say("BloodMage Imperil "..(S.imperil and "ON" or "OFF"))
  elseif sub=="delay" then
    angle.timing(angle.during,tonumber(rest),angle.request)
    say(angle.label())
  elseif sub=="timing" then
    if rest=="before" or rest=="during" or rest=="request" then angle.timing(rest~="before",angle.delay,rest=="request")
    else say("Use /bm timing before, during or request");return end
    say(angle.label())
  elseif sub=="angle" then
    if rest=="stats" then
      say("Raven Fury session totals by requested angle")
      for v in pairs(angle.rows) do
        local row=angle.rows[v]
        if row then say(v.." deg | requests "..row.requests.." | turns "..(row.sent or 0).." | aligned "..row.aligned.." | aligned at hit "..(row.held or 0).."/"..(row.samples or 0).." | skipped "..(row.skips or 0).." | cast errors "..(row.errors or 0).." | hits "..row.hits.." | damage "..row.damage) end
      end
    elseif rest=="" then say("Raven Fury "..angle.value.." deg | "..angle.label().." | "..angle.note)
    else angle.set(rest) end
  elseif sub == "status" then
    say("BloodMage Imperil "..(S.imperil and "ON" or "OFF").." | /bm imp")
    say("Raven Fury "..angle.value.." deg | "..angle.note)
    show_status()
  elseif sub == "show" then
    show_settings()
  elseif sub == "set" then
    local key, value = rest:match("^(%S+)%s+(.+)$")
    if not key then say("usage: /bm set <key> <value>. Keys: " .. keyList()); return end
    local ok, msg = M.apply_set(S, key, value)
    if ok then save() end
    if ok and key == "enabled" and idle_note() then msg = tostring(msg) .. " " .. idle_note() end
    say(msg)
  elseif sub == "reset" then
    S = M.defaults(); save()
    angle.set(0)
    angle.timing(false,500)
    ST.wbKnown = false; sset("weakenedBloodKnown", false)       -- the learned Weakened Blood / Crimson Harvest flags go too
    ST.chKnown = false; sset("crimsonHarvestKnown", false)
    say("settings reset to defaults (and the learned Weakened Blood / Crimson Harvest flags cleared)")
  elseif sub == "ui" then
    if hud then hud.Visible = not hud.Visible
    else say("window unavailable (needs RynthCore engine API v71 with ImGui)") end
  else
    say("/bm on | off | status | show | set <key> <value> | reset (also forgets learned Weakened Blood / Crimson Harvest) | ui")
    say("RynthAi decides WHEN to heal (its HealAt); BloodMage decides HOW. Above selfHealBelowPct: Drain Health Other"
        .. " (lowest level). Below it: Stamina to Health Self (stamina >= stamToHealthMinStamPct) else Heal Self."
        .. " If HealAt <= selfHealBelowPct, drains are never used.")
  end
end

---------------------------------------------------------------------------------------------------
-- Start
---------------------------------------------------------------------------------------------------
reload_character()
load_wb()
game.RegisterCommand("/bm", on_command)
pcall(build_ui)
game.OnScriptEnd.Add(function() pcall(unregister) end)    -- called directly, cannot sleep
if is_on() or not raw_name() then       -- an idle unlisted character gets only the one notice from sync
  say("loaded. /bm status, /bm show, /bm set <key> <value>, /bm ui, /bm off. enabled=" .. tostring(S.enabled))
end
pcall(migrate)
nextMigrate = clock() + SYNC_RETRY_MS
pcall(function() sync(clock(), true) end)

-- Samm's exact Duo. Native selection conflates two same-name devices.
local duo = { id=2147677538, owner=1342177480, due=0, poll=0 }
function duo.release()
  if duo.restore and game.CharacterId==duo.owner then
    local ai=ai_module()
    if not ai then return end
    ai.SetSetting("SummonPets",1)
    if truthy(ai.GetSetting("SummonPets")) then duo.restore=nil end
  end
end
-- During Rescue the stone helper owns preparation. Keep the exact device,
-- recharge and Lich tracking here. Never summon during the click or retreat.
function duo.rescue(ai)
  if not ai.MacroRunning or tonumber(ai.Evaluate("getplayerlandblock[]"))~=0x56550000 then return "normal" end
  local state=ai.Evaluate("getmetastate[]")
  if state=="DriftUseAttempt" then
    local t=tonumber(ai.Evaluate("getunixtime[]"))
    if not t then return "hold" end
    ai.Evaluate("setvar[VRS_BMReady,getunixtime[]]")
    local request=tonumber(ai.Evaluate("getvar[VRS_DuoRequest]")) or 0
    if request<=t and t-request<=1 and not game.Character.Busy and tonumber(ai.Evaluate("getpvar[VRS_Gate]"))==1 then
      return "requested"
    end
    return "hold"
  end
  if state=="FightDravann" or state=="FightDravannWait" or state=="FightDriftWait" then return "fight" end
  if state=="InspectDrift" or state=="RunDrift" or state=="StoneApproach" or state=="StoneWalk"
    or state=="StoneStance" or state=="DriftUseWait" or state=="DriftPull"
    or state=="DriftHall" or state=="HallPause" or state=="HallStep" or state=="FightDrift" then
    return "hold"
  end
  return "normal"
end
function duo.tick()
  if game.CharacterId~=duo.owner then duo.restore=nil; return end
  local now=clock()
  if now<duo.poll then return end
  duo.poll=now+500
  local ai=ai_module()
  if not ai or not ai.Available then return end
  if not is_on() or not reg.attack then duo.release(); return end
  local native=ai.GetSetting("SummonPets")
  if truthy(native) then
    duo.restore=true
    ai.SetSetting("SummonPets",0)
    native=ai.GetSetting("SummonPets")
  end
  if native~=false and native~=0 and native~="0" then
    if not duo.warn then print("Duo paused, native setting "..tostring(native)); duo.warn=true end
    return
  end
  local rescue=duo.rescue(ai)
  if rescue=="hold" then return end
  if rescue=="normal" and (S.avatarBuff or (mule.avatarPending and mule.avatarPending())) and now>=(mule.avatarRetry or 0) then
    local ok,busy=pcall(mule.avatarTick,ai,now)
    if not ok then
      pcall(mule.resumeCombat)
      mule.avatarRetry=now+5000
      errnote("Avatar buff: "..tostring(busy),now)
    elseif busy then return end
  end
  if S.muleMode then
    if rescue=="normal" and now>=(mule.retryTick or 0) then
      local ok,err=pcall(mule.tick,ai,now)
      if not ok then
        mule.retryTick=now+5000
        errnote("Mule: "..tostring(err),now)
      end
    end
    if S.muleOnly then
      ST.duoAt,ST.lich=nil,nil
      return
    end
    if (mule.pending and not mule.pending.action.IsFinished) or now<(mule.commandUntil or 0) or game.ActionQueue.Count>0 then return end
  end
  if not duo.ready then print("Samm Duo 0x8002F562 active, native summons off"); duo.ready=true end
  if ST.duoAt and now-ST.duoAt<30000 then
    if not ST.lich or not game.World.Get(ST.lich) then
      ST.lich=nil
      for _,o in ipairs(game.World.GetLandscape()) do
        if o.Name=="Samm's Revenant Lich" then ST.lich=o.Id; break end
      end
    end
  end
  if not ai.MacroRunning or now<duo.due or not truthy(ai.GetSetting("EnableCombat")) then return end
  local ch=game.Character
  if ch.InPortalSpace or ch.Health<=0 or ch.Health<ch.MaxHealth*0.7 then return end
  local me=game.World.Get(duo.owner)
  if not me then return end
  local near=rescue=="requested" or ST.duoAttackAt and now-ST.duoAttackAt<3000
  local range=tonumber(ai.GetSetting("CustomPetRange")) or 6
  for _,o in ipairs(near and {} or game.World.GetLandscape()) do
    if o.ObjectClassName=="Monster" and not o.Name:find("'s ",1,true) and me:DistanceTo(o)<=range then
      near=true; break
    end
  end
  if not near then return end
  local d=ch.GetFirstInventory(function(o) return o.Id==duo.id end)
  if not d or d.Name~="Duo Summon Essence" or d.WeenieClassId~=1007741 then duo.due=now+5000; return end
  local n=d:IntValue(92)
  if n==0 and d:IntValue(91)==50 then
    duo.due=now+12000
    duo.before=nil
    local spirit=ch.GetFirstInventory("Encapsulated Spirit")
    if spirit and spirit.Name=="Encapsulated Spirit" and spirit.WeenieClassId==49485 then
      ai.Evaluate("actiontryapplyitem[wobjectfindbyid["..string.format("%.0f",spirit.Id).."],wobjectfindbyid[2147677538]]")
    end
    return
  end
  if not n or n<1 then duo.due=now+5000; return end
  if duo.before and n<duo.before then
    ST.duoAt,ST.lich=duo.sent,nil
    duo.before=nil
    duo.due=duo.sent+45500
    if now<duo.due then return end
  end
  local skill=tonumber(ai.Evaluate("getcharskill_buffed[54]"))
  if skill and skill<600 then duo.due=now+5000; return end
  if rescue=="requested" then
    if duo.rescue(ai)~="requested" then return end
    ai.Evaluate("setvar[VRS_DuoRequest,0]")
  end
  duo.sent,duo.before,duo.due=now,n,now+6000
  await(d:Use({MaxRetryCount=0,TimeoutMilliseconds=2500}))
  if d:IntValue(92)<n then
    ST.duoAt,ST.lich=duo.sent,nil
    duo.before=nil
    duo.due=clock()+45500
  end
end
game.OnScriptEnd.Add(function() pcall(mule.resumeCombat);pcall(duo.release) end)

while true do
  local ok, err = pcall(loop_tick)
  if not ok then errnote("loop error: " .. tostring(err), clock()); sleep(500) end
  local aok,aerr=pcall(avatar.update,clock())
  if not aok then avatar.near=false;warn("Avatar: "..tostring(aerr)) end
  if not pcall(mule.guardCycle,clock()) then pcall(mule.resumeCombat) end
  local dok,derr=pcall(duo.tick)
  if not dok then errnote("Duo: "..tostring(derr),clock()); duo.poll=clock()+5000 end
  local wake=clock()+LOOP_MS
  repeat
    if angle.last and angle.last.waiting then
      if not pcall(angle.poll,clock()) then angle.cancel("Turn check failed") end
    end
    sleep(angle.during and angle.value>0 and (angle.last and angle.last.waiting and 5 or 15) or LOOP_MS)
  until clock()>=wake
end
