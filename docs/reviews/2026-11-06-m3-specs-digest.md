# M3 content specs: review digest

Status: Draft · Owner: game-director (digest only; each spec's owner is in the spec) · Last updated: 2026-11-06

A one-page summary of the M3 Issue 1 specs for the creative director. Every spec is **Proposed**. "Built" = already in the game on placeholder content (M3 Issues 2, 3, 4, 11, 12). Treat built values as defaults; they're data, so changing them is cheap.

## Overall verdict: **Revise (light)**
The direction holds and every pillar is served. Nothing needs a rethink. Most of the fixes are cross-doc alignment, because the specs were written in parallel. Two owners also still disagree on the soft limit.

| Spec | Owner | Verdict | What has to change before Approved |
|---|---|---|---|
| `content/bosses/warden-unit.md` | level-boss | **Approve** | Nothing blocking. Q-094/Q-095 confirm its two open questions |
| `content/bosses/lockdown-ai.md` | level-boss | **Approve** | Non-blocking: call its door regions **sectors** (glossary); revive-across-doors is M5 work (co-op revives), so build it in M5, not Issue 15 |
| `content/biomes/containment.md` | level-boss | **Revise** | Vent counts follow `m3-wave-types.md` (C3), Hunt targets stagger instead of spawning "at once", Hunt spawn distance 10 u, pad radius by N (C9) |
| `content/waves/m3-wave-types.md` | difficulty | **Revise** | §7 pacing follows `containment.md`'s slots (C4); boss soft limits = add ramp, **no enrage** (C7); gas kills (C6); vent spawn distance (C9); Hold multi-zone per Q-098 |
| `difficulty.md` (summary) | difficulty | **Revise** | "Solo second wind" still says 40% / 1.5 s + pulse (C1) |
| `content/branch-rewards.md` | systems | **Approve** | Nothing blocking. Watch item: Extra XP sits at Choice 2, the last point before the boss, which is the spot its own §4 lever says to avoid. Balance sim decides |
| `interactions.md` §11 | systems | **Revise** | Bookkeeping: §11.9 follows Q-091 (its spawn-ramp recommendation is stale); §11.4 drops the Hold TBD (C3b); §11.1 "boss waves have no limits" follows Q-094; §11.5 gas drops (C6); §11.7 summons (C8); §11.10 numbers (C1) |
| `core-loop.md` (M3 changes) | systems | **Approve** | Step 2b and the vote-resolves-at-break-end rule are right. The soft-limit line follows Q-091 |
| `ui-ux.md` §11–§17 | ui-ux | **Revise** | Drop the ~10 s vote grace, and no votes = the default branch, not random (C5); add the §11.3 chips to the Warden fight if Q-094 (a) passes; the reward chip reads "◎ currency ▼" if Q-091 (a) wins |
| M3 QA plan | qa-lead | **Missing** | Issue 1 can't close until `/qa-plan` M3 lands (with the deferred M2 checklist) |

## Pillar check (short)
| Pillar | Served by | Strain to watch |
|---|---|---|
| 1 Chaos you can read | 24 f wind-up floor, one boss attack in flight at a time, fixed arena-fit boss camera, objective line, everything inside F | **Lockdown AI phase 3 at 4P:** doors move every ~10 s, plus live floor, Purge ring, Sentries and adds. The scheduler guards it; the squint test must pass before Issue 15 ships |
| 2 Your hands, your build | Vents, terminals and the far vent V4 reward aimed range; Hunt and the Overheat window reward burst; Purge rewards wide autos | Pure auto teams vs the Lockdown AI's sync, guarded by anti-stall (Q-095) |
| 3 Every shop is a real choice | Branch rewards cost about the same; strong rewards ride harder waves | Special shop and Extra XP both sit at Choice 2 right before the boss: "always pick X" risk. Balance's `--bot-vote` sim checks it |
| 4 Arenas and bosses fight back | Breakable pillars, doors, gas fronts, Hold zones, the dash lessons the Warden teaches and the AI tests | — |
| 5 Easy to start, quick to restart | Failed waves don't end the run; votes never delay a wave; "Same team again" | The vote grace in the UI spec (C5) would add up to 10 s per choice break |

**Scope:** the Lockdown AI is the big item (**XL** code: doors with flow-field rebuilds, terminals, sync, three phases; L testing). Smallest version first, as its spec says: doors, terminals and the core with Crawlers only, then attacks one at a time. Moving revive-across-doors to M5 removes one co-op path that M3 can't test anyway.

## Conflicts
| # | Conflict | Resolution |
|---|---|---|
| C1 | **Second wind:** `core-loop` / Issue 12 (built) give 50% HP after 2 s with 2 s invulnerability; `difficulty.md` gives 40% after 1.5 s, 1.5 s invulnerability and a 4 u bullet-clearing pulse | **Resolved, no question needed (numbers are data):** keep the built 50% / 2 s / 2 s. **No pulse in M3**: add it only if the M3 playtest trips difficulty's own check (≥ 25% of second winds die within 10 s). The pulse rules in `interactions.md` §11.10 stay on file. difficulty-designer updates its section; ui-ux §14 drops the push-out VFX until then |
| C2 | **Soft-limit floor and XP:** floor 50% vs 30%; does XP shrink? | The floor is settled: **50%** (both docs now agree, built). The spawn ramp is settled: **+10% per 10 s, cap +30%** (difficulty moved to it, built; `interactions.md` §11.9's "+5%" is stale). **XP shrink is a direction call → Q-091** |
| C3 | **Hold charge, A or N** | **Resolved: A** (active players). Both docs now use `0.5 + 0.5 × min(k, A)/A` (Q-060). `interactions.md` §11.4 drops its TBD |
| C3b | **Hold multi-zone (found here):** `containment.md` has one meter per zone, all must fill, each half the charge; `m3-wave-types.md` has one shared meter whose rate depends on how many zones are occupied | **→ Q-098** (it decides how W4 plays) |
| C3c | **Lockdown vent counts (found here):** `containment.md` W3 = 4 vents, W5 hardened = 5; `m3-wave-types.md` W3 = 3, W5 = 4, +1 at 3P+ | **Resolved:** wave-types sets the count (it carries the 3P+ rule), the arena layout sets the sockets. W3 = 3 vents (4 at 3P+) on `lockdown-4`; W5 hardened = 4 (5 at 3P+) on `lockdown-5`. "Hardened" means the tougher mix and elite chance, not extra vents. Never more vents than the layout has sockets (lint) |
| C4 | **Biome 1 slot types:** `containment.md` (W3 Hunt/Lockdown/Survive · W4 Hold · W5 Escape/Lockdown/Hunt) vs `m3-wave-types.md` §7 (W3 Hunt/Survive/Purge · W4 Lockdown · W5 Hold/Escape/Survive), written before `containment.md` existed | **Resolved: `containment.md` wins** (wave-types §7 says it decides). The pacing is about the same: W3 ~50 s, W4 55 s, W5 ~49 s, so the biome stays near 11.7 min. difficulty-designer rewrites §7 |
| C5 | **Vote (found here):** ui-ux §12 has a ~10 s grace for non-voters, and no votes means random; `core-loop` and `branch-rewards` §3 have no grace (resolves the tick the break ends), and no votes means the `default` branch | **Resolved: systems' rule.** UQ-5's "first A on READY jumps to VOTE" already stops accidental skips, so the grace only adds wait (pillar 5). No votes means the default (normally the safe branch): predictable, and already built (Issue 2). Folded into Q-100 |
| C6 | **Gas kills (found here):** wave-types says gas kills drop nothing; `interactions.md` §11.5 says drops as usual and the pull-in collects them | **Resolved: drop nothing.** Otherwise luring pursuers into gas is free income that the income model (~90 threat) doesn't count. The Lockdown AI's live floor follows the same rule: environment kills credit nobody and drop nothing |
| C7 | **Boss soft limits (found here):** wave-types says "enrage per boss spec"; neither boss spec has an enrage (Lockdown AI: "no enrage") | **Resolved:** a boss soft limit is the shared one (add ramp, plus currency shrink on add kills); no enrage. Q-094 covers hard limits |
| C8 | **Summons vs doors (found here):** `lockdown-ai.md` says doors block summons; `interactions.md` §11.7 recommends summons ignore doors | Non-blocking, for combat-designer. Recommend **ignore** (summons are leashed; a stranded drone reads as a bug) |
| C9 | **Small numbers (found here):** Hunt spawn distance 8 u (containment) vs 10 u (wave-types); pad r 3.5 fixed vs 2.0–3.5 by N; terminals take "DoT" but objective targets can't hold statuses (§11.2); wave-types says vents keep a 4 u spawn rule but also that the 8 u G23 rule applies | Owners align in data: **10 u**, **pad radius by N**, terminals take zone/area ticks but no DoT, vents use **4 u** (the vent itself is the telegraph). Not user questions |
| C10 | **Exchange on a failed wave** | **→ Q-093.** Only matters from M5 (M3 is solo; Exchange is hidden) |

**Naming (glossary updated):** "zone" meant three things: Hold zones, the Lockdown AI's door regions, and `zone` damage. Now: **Hold zone**, **sector** (Lockdown AI), `zone` (damage kind only). Also added: active players (A), run player count (N), soft/hard limit, failed wave, down, objective target, layout, breather, sync, wind-up.

## Decisions for you (10, grouped; Q-IDs in `docs/open-questions.md`)
"Rec" = my recommendation. Answering "all recs" is a valid reply.

**A. Limits and failing**
| # | Question | Options | Rec |
|---|---|---|---|
| 1 · Q-091 | **Past the soft limit, does XP shrink along with currency?** (floor 50% and the +30% spawn ramp are agreed) | (a) currency only (difficulty, built) · (b) currency **and** XP (systems) | **(b)**: one rule, one chip ("rewards ▼ 80%"). Because spawns rise as much as 30%, XP per second inside the soft-to-hard window stays at ≥ ~91% (0.7 × 1.3), so weak teams don't fall behind on levels, but stalling never pays |
| 2 · Q-092 | **What does a failed wave cost?** | (a) the branch reward (and a Hunt target's reward) only; keep earned XP and currency, the floor pull-in and Lockbox (both authors) · (b) also no pull-in · (c) also a currency penalty | **(a)** |
| 3 · Q-093 | **Does a failed wave close the Exchange?** (M5 only) | (a) yes: fail = lose the prize, no exceptions · (b) no: trading still opens (systems) | **(a)**, against systems: "clear the wave to get the prize" stays one true sentence, and otherwise the Exchange branch is fail-proof. Weak spot: a team that just failed loses its chance to rebalance |
| 4 · Q-094 | **Boss time limits** | (a) Warden: hard limit ~150 s, it withdraws, wave failed, run continues; Lockdown AI: no hard limit, the soft limit (~180 s) only ramps adds · (b) no limits on either · (c) both fail Q-063-style (skips the biome boss) | **(a)** (both authors). The climax can't be skipped or lost to a timer |

**B. Bosses**
| # | Question | Options | Rec |
|---|---|---|---|
| 5 · Q-095 | **Two boss knobs:** (i) Lockdown AI anti-stall: after 3 failed syncs in a row, one fewer terminal needed · (ii) Warden Overheat: +25% damage taken for 60 f after each sweep (a whole-body window, not a weak point) | (i) yes / widening only · (ii) keep / drop | **(i) yes** (needed if Q-094 (a): no limit needs a guaranteed end) · **(ii) keep** (pillar 2: a moment for burst and charged aimed shots) |

**C. Biome 1 and waves**
| # | Question | Options | Rec |
|---|---|---|---|
| 6 · Q-096 | **Containment's shape:** (i) one run plays 5 of the 6 wave types (each is in a pool) · (ii) 5 arenas (3 wave arenas with layouts + 1 per boss) | (i) accept / fixed W5 Escape / add a 7th wave · (ii) 5 with layouts / 1 per type (8) | **(i) accept** (the M3 playtest uses force-branch or two runs) · **(ii) 5** (8 is ~1.6× art and testing) |
| 7 · Q-097 | **At 3–4P: more targets or spongier ones?** | (a) +1 Hunt target / +1 vent at 3P+, same total HP split across them · (b) same count, HP × player count | **(a)**: more things, not spongier things; a split team gets two jobs |
| 8 · Q-098 | **Hold with part of the team, and with two zones** | single zone: (a) `0.5 + 0.5 × k/A` · (b) 2 inside = full · (c) all or nothing. Two zones: (x) one meter per zone, all must fill (containment) · (y) one shared meter, rate by zones occupied (wave-types) | **(a) + (x)**: two bars you can see on the floor, "fill both" in one sentence; solo has to move between zones (arenas fight back); in (y) solo camps one zone and the second zone is decoration |
| 9 · Q-099 | **Farming before the soft limit** (leave the last vent or target alive to farm spawns) | (a) accept for M3, watch the farming metric · (b) start the shrink at the target time · (c) the objective escalates | **(a)** now, **(c)** if the metric trips |

**D. UI**
| # | Question | Options | Rec |
|---|---|---|---|
| 10 · Q-100 | **Accept the UI proposals UQ-1 to UQ-5 as a block?** UQ-1 vote in each panel while shopping · UQ-2 limit warnings only (chip 10 s before, live %, 20 s fail countdown) · UQ-3 edge pointers for off-view objectives · UQ-4 every player confirms to leave results · UQ-5 first A on READY jumps to VOTE, second A readies anyway | accept all / pick per item | **Accept all, with one change to UQ-1: no ~10 s grace**, the vote resolves when the break ends and no votes = the default branch (C5) |

## What approval unlocks
Issues 5–10 swap placeholder numbers for spec data. Issue 13 (boss framework + Warden) can start. Issue 17's content pass has a full table. Issue 4's `shrinkXp` flag follows Q-091. The M3 QA plan is the last open piece of Issue 1.
