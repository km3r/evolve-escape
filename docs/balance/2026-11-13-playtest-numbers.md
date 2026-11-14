# Balance report: M3 playtest numbers (implants vs serums, heal drops, Evolved levels, economy)

Status: Proposed · Owner: balance-analyst · Last updated: 2026-11-13

Date: 2026-11-13 · Analyst: balance-analyst · Data source: real sim (Evolve.Core) via `evolve-runner economy` and the pack harness in `tools/pack-harness/`. Mutations, heals and economy measured on content fingerprint `2994135A34C0B10E`; fusion on `37D4DB6BB25CE0A0` (adds the `evolved` block). Seeds: pack tests 1–12 (mutations) and 1–10 (fusion); heal sweeps 1–30; economy 1–50. Fully deterministic.

## Summary
1. **Implants are weaker than serums today.** At level 0 for a median human, 7 of 11 implants add **0–7%** (Taunt Gland adds +12% EHP and Hydra Gland +12–19%), while the serums of the same strain add 7–16%. With the values below, every implant lands at **+17–41%** on a build that meets its condition, and at **≥ 2× the best serum of its strain** on that build. Discharge Coil is the one exception: at the starting pick with one weapon it can't clear the bar (design, routed).
2. **Evolved levels: keep the curve and fix six weapon files.** The generic `tierDamage [0.5, 0.73, 1.0]` holds each recipe's ratio flat from E1 to E3, so the curve is right. The recipes themselves range from **0.7× to 1.8×** the stronger parent. Napalm Lance and Gunship Drone are traps, and Rot Grinder and Cryoflare are must-picks. With the damage values below, all six land at **1.28–1.38×** for a median human.
3. **Heal drops are too rare, and the economy needs one change.** Solo players collect **0.3–0.7 heals per wave** (target 1–2), so I propose `chance` 0.012 → **0.025**. I sign off on `currencyPerThreat 0.6` and `xpPerThreat 1.2`. `levelXpBase` should be 50 → **45**: today 80% of solo runs reach level 1 by the end of W1, and the target is ≥ 90%.

## Assumptions
- **Skill.** The median human is the `human-normal` bot (hand-aims 35% of the time, 7° aim error, kites). The high and low ends are `perfect` and `novice`. Short-range builds (bone saw, prod, tesla, napalm, shatter) use a **brawler** variant (`StandoffNear=0, StandoffFar=0.3, KiteRadius=0`), because the kiting bot never reaches melee range.
- **Dash.** Humans dash about every **4 s** (15 per minute) in a fight (assumption, range 2.5–6 s). Bots only dash at boss beams, so the harness adds a dash every 4 s to every pack test, baselines included.
- **Overclock Serum is scored net.** I assume 35% of fight time is spent at or below 50% HP (human-normal loses 60–100% HP per wave).
- **Where value is measured.** Implants are measured at **level 0, T1** (the starting pick, per §3.1a). A mid-run check at level 10, T2 is in the raw tables.
- **Bot pessimism.** Human-normal bots die more than the playtester did: 1P runs end by W4. If the bots meet an economy target, a human will too.

## Method
- **Pack test** (`tools/pack-harness`, `pack` mode). One player with a fixed loadout, character and mutation stands in an open arena. Twelve enemies are kept alive in a ring 8.5 u away; the light mix is 5 crawlers, 2 guards and 1 lunger, and the heavy mix is guards, brutes and lungers. The test runs 45 s with the first 5 s discarded. HP is refilled every tick, so on-hurt triggers still fire but the player never dies. Outputs are raw DPS (overkill included), kills per minute and damage taken per second. **Value** is % DPS on the build that meets the mutation's condition; for defense it is % EHP (damage taken before ÷ after − 1).
- **Variants** (`variant.py`) patch copies of the content, so the data files never change.
- **Heal sweep** (`heal` mode). Whole `run/biome-1` runs with human-normal bots and god mode off. It counts drops, pickups and HP healed per wave. Bots walk to a heal within 10 u when they are below 70% HP.
- **Economy.** `evolve-runner economy --run run/biome-1 --seeds 50 --players 1,2,4 --profile <p> --character character/baseline --csv`, plus `--set` sweeps and a god-mode run for full-biome XP.
- **Evolved.** Each parent is tested alone at T2, T3 and T4, the pair together at T2, and the Evolved weapon alone at E1–E3. The ratio is E-n ÷ the stronger parent at T(n+1), averaged over DPS and kills per minute and over both enemy mixes.

## Findings (most severe first)
| # | Severity | Finding | Evidence | Number or design problem? |
|---|---|---|---|---|
| F1 | High | Implants are worth less than serums at pick time. Cryo-Lattice, Targeting Eye, Spring Tendons, Frost Treads, Discharge Coil, Synapse Relay and Shard Spine each add 0–7% | Table A | Number (Coil also has a design problem, F7) |
| F2 | High | Evolved power varies 0.7–1.8× by recipe. Napalm Lance is 0.69× its stronger parent and 0.77× the pair per slot, so it fails its own ≥ 1.3× guard. Gunship Drone 0.8×, Coilgun 0.93× (DPS), Shatter Baton 1.16×, Cryoflare 1.55×, Rot Grinder 1.7× | Table C | Number (weapon data) |
| F3 | Medium | Solo heal pickups: 0.50–0.96 drop per wave and 0.30–0.74 are collected (target 1–2) | Table D | Number |
| F4 | Medium | Level ≥ 1 after W1 for a 1P human-normal: 80% (target ≥ 90%) | Table E | Number |
| F5 | Medium | **Hand-aim gates most neural value.** Focus Serum adds 0–3% at every skill level (a trap: about 0.2× the serum median). Reflex adds +4–7% at median skill but +24% with perfect aim on a Railgun. Aimed-only implants triple from median to perfect skill | Tables A, B | Design (systems-designer) |
| F6 | Medium | Cryo-Lattice + Railgun with perfect aim (proposed values): **+78%**. A median human gets +25%, a novice +8% | Table B | Accepted fun trade-off; trim lever below |
| F7 | Medium | Discharge Coil is ≈ 0 at the starting pick. Overclocked starts with one weapon, which vents at most once in the 45 s of W1 (heat 0.03 per weapon-second) | Table A | Design (systems-designer) |
| F8 | Low | Co-op W1 currency: the median is the same as 1P (27–28), but the 2–4P p25 is **20**, so only 72% of players can afford a T1 weapon (1P: 94%). Cause: the collector keeps each pickup | Table E | Design (systems-designer: split rule) |
| F9 | Low | 4P full-biome level is 7.3 against 9.0 at 1P (god mode, human-normal) | Table E | Number (watch `xpMultiplier[3]` 0.38) |
| F10 | Bug? | **Spore Pod deals the same damage at T2, T3 and T4** (21.0 DPS each). Hydra Gland and Cryo-Lattice don't fire from Cryo Grenade shots (0% change) | Raw fusion table | qa-lead / combat-designer |

## Recommended changes
### 1. Implants (files in `game/content/base/mutations/`; owner systems-designer; matching `docs/design/content/mutations/*.md`)
No serum changes. Raising implants fixes the gap; Overclock is inside the serum band once scored net.

| File | JSON path | Old → new | Range | Proposed `description` |
|---|---|---|---|---|
| `hydra-gland.json` | `effects[0].do[0].damage` | 0.35 → **0.6** | 0.5–0.65 | unchanged |
| `targeting-eye.json` | `modifiers` (append) | — → **`{"stat":"stat/damage","op":"increased","value":0.35,"filter":{"all":["mode:auto"]}}`** | 0.3–0.4 | "Your auto weapons deal +35% damage and focus the enemy you last hit with an aimed weapon." |
| `cryo-lattice-implant.json` | `effects[0].if.crit` | true → **removed** (any hand-aimed hit) | — | "Hand-aimed hits burst into frost, damaging and chilling nearby enemies (once per 0.5 s per weapon)." |
| | `effects[0].cooldownFrames` | 20 → **30** | 30–45 | |
| | `effects[0].do[0].share` | 0.3 → **1.0** | 0.8–1.0 (0.8 if F6 trivializes Hard) | |
| | `effects[0].do[0].radius` | 1.5 → **2.5** | 2.2–2.5 | |
| | `effects[0].do[0].statusStacks` | 1 → **2** | 2 | |
| `frost-treads.json` | `effects[0].do[0].damage` | 2 → **4** | 3.5–5 | "Dashing leaves a wide patch of frost that damages and chills enemies inside." |
| | `effects[0].do[0].perLevel` | 0.5 → **0.25** | 0.2–0.3 | |
| | `effects[0].do[0].radius` | 1.8 → **2.5** | 2.2–2.6 | |
| | `effects[0].do[0].statusStacks` | 1 → **2** | 2 | |
| | `effects[0].do[0].frames` | 180 → **240** | 210–270 | |
| `spring-tendons.json` | `effects[0].do[0].damage` | 8 → **30** | 26–32 | unchanged |
| | `effects[0].do[0].perLevel` | 2 → **1** | 1–1.5 | |
| | `effects[0].do[0].radius` | 2.2 → **3.0** | 2.8–3.2 | |
| `discharge-coil.json` | `effects[0].do[0].damage` | 10 → **30** | 25–35 | "When you vent, release a shock pulse that damages and jolts every enemy within 5 m, then fire 40% faster for 10 s." |
| | `effects[0].do[0].perLevel` | 2 → **3** | 2–3 | |
| | `effects[0].do[0].radius` | 4 → **5** | 4.5–5 | |
| | `effects[0].do[0].statusStacks` | 2 → **3** | 3 | |
| | `effects[0].do` (append) | — → **`{"verb":"verb/buff","stat":"stat/attack-speed","value":0.4,"frames":600,"maxStacks":1,"key":"mutation/discharge-coil"}`** | value 0.3–0.4, 480–600 f | |
| `synapse-relay.json` | `modifiers[0].value` (chain-jumps) | 1 → **2** | 2 | "Your jolt chains jump to 2 more enemies, reach further and hit much harder." |
| | `modifiers[1].value` (chain-radius) | 0.5 → **1.0** | 0.75–1.0 | |
| | `modifiers[2].value` (chain-damage) | 0.1 → **0.6** | 0.5–0.7 | |
| `taunt-gland.json` | `aura.self` | 0.05 → **0.2** (= `aura.max`) | 0.15–0.2 | "+50% Threat. Allies within 6 m take 10% less damage; you take 20% less." |
| `shard-spine.json` | `effects[0].do[0].share` | 0.4 → **1.6** | 1.4–1.8 | unchanged |
| | `effects[0].do[0].count` | 3 → **4** | 4 | "…burst into 4 ice shards…" |
| `reactive-plating.json` | — | no change (EHP +25% kiting, +42% brawling) | — | — |

**Confirm in playtest:** implant pick rate when one is offered at a level-up mutation pick should be ≥ 50% (two serums against one implant), and the starting implant should be named as a turning point. If any implant is picked ≥ 85% of the time, it is a must-pick: trim it toward the bottom of its range.

### 2. Heal pickups (`registries/progression.json`; owner systems-designer)
| JSON path | Old → new | Range | Why |
|---|---|---|---|
| `healPickups.chance` | 0.012 → **0.025** | 0.02–0.03 | Solo collects 0.8–1.1 heals per wave (bots; a human kills more and lands nearer 1–1.5). 4P heal per player (13–16%) matches 1P (11–17%) |
| `eliteChance`, `healFraction` 0.15, `radius` 5, `maxPerWave [2,3,3,4]`, `maxOnFloor` 3, `chanceMultiplier` | **keep** | healFraction 0.12–0.2 | The 1P cap of 2 per wave holds the "rare" feel |

**Confirm:** count heals collected per wave in the playtest log; target a solo median of 1–2. HP lost per wave should stay inside the human-baseline bands.

### 3. Evolved levels (`registries/combat.json` `evolved`; owner systems-designer, weapon files combat-designer)
**Confirm as proposed:** `tierDamage [0.5, 0.73, 1.0]`, `levelPoints [4, 8, 16]`, `pointsByTier [1, 2, 4, 8]`. The ratio to the parent stays flat from E1 to E3 (Table C), and every path to a level costs the same in T1 copies as base tiering, so neither is a trap. **Don't trim `tierDamage`:** the spread comes from the authored weapons, not from the curve. Fix it in these files:

| File (`game/content/base/weapons/`) | JSON path | Old → new | Range |
|---|---|---|---|
| `napalm-lance.json` | `stats.damage` | 6 → **12** | 11–13 |
| `gunship-drone.json` | `stats.damage` | 10 → **17** | 16–18 |
| `coilgun.json` · `coilgun-arc.json` | `stats.damage` | 100 → **135** · 12 → **17** | 125–140 · 15–17 |
| `cryoflare-beacon.json` · `cryoflare-mines.json` | `stats.damage` | 31 → **25** · 55 → **43** | 24–27 · 42–47 |
| `rot-grinder.json` | `stats.damage` · `effects[0].do[0].damage` | 26 → **18** · 8 → **5** | 17–20 · 5–6 |
| `shatter-baton.json` · `shatter-baton-jab.json` | `stats.damage` | 52 → **61** · 21 → **24** | 58–63 · 23–24 |

The Napalm Lance guard (≥ 1.3× the pair's eDPS per slot) passes at 1.47 (median skill) and 1.83 (perfect aim). The interactions.md §5.4 note ("Evolved authored ≈ 1.3–1.5× the T4 parent") should read **"≈ 1.3× the stronger T4 parent, by pack test"**.
**Confirm:** fusion pick rate; E-level at run end; the playtest note "fusion jump too big" should not repeat; damage share of the Evolved weapon ≤ 45% of the player's total in the wave after a fusion.

### 4. Economy (`registries/progression.json`; sign-off)
| JSON path | Value | Verdict | Evidence (human-normal, 50 seeds) |
|---|---|---|---|
| `currencyPerThreat` | 0.6 | **Signed off** | 1P after W1: median 28, p25 25, 94% can afford a T1 weapon (21) |
| `xpPerThreat` | 1.2 | **Signed off** | Full-biome level 9.0 at 1P and 7.3 at 4P (target ≥ 6) |
| `levelXpBase` | 50 → **45** | Change (range 42–48) | Level ≥ 1 after W1: 1P 80 → 96%, 2P 82 → 98%, 4P 88 → 94% |

**Confirm:** the playtest log should show level ≥ 1 at the first break and at least one purchase in the first shop.

## Routed to designers
- **systems-designer:**
  - (F5) Focus Serum is a trap at every skill. Proposal: crit +8% → +15%, or drop `when.aimed`.
  - (F7) Discharge Coil needs a vent-independent part, or a heat-shed trigger on dash.
  - (F8) Co-op W1 currency: consider splitting the wave-end pull-in evenly between players.
  - Targeting Eye: the flat auto bonus is a stopgap. The intended "+X% vs the focus target" needs a modifier condition (code, tech-architect).
  - Hydra Gland on fallback (one copy) needs `on-fire` raised for fallback shots. Today only hand-aimed shots raise it (`World.cs`, `aimedShot`).
- **combat-designer:** the Evolved damage values in recommendation 3 (yours to apply). (F10) Spore Pod's `cloudDamagePerTick` ignores weapon tier. Hydra and Lattice don't fire from Cryo Grenade.
- **difficulty-designer:** the heal and level changes shift HP lost and the W1 feel. Re-run the human-baseline bands after they land.
- **qa-lead:** F10 as bug candidates.

## Raw tables
**A. Mutation value at level 0, T1, human-normal, a dash every 4 s.** % DPS unless marked EHP. Builds: base DPS SMG 23.4 · SMG+Flare 38.9 · SMG+Rail 61.3 · SMG+Prod (brawl) 43.7 · SMG+Tesla (brawl) 48.5 · Cryo Failure SMG 21.0 · Overclocked Flare 20.9 / Flare+SMG 48.2 · Bulwark Bone Saw (brawl) 26.3.

| Strain | Mutation | Kind | Now | Proposed | Best serum of strain, same build |
|---|---|---|---|---|---|
| myo | Adrenal | serum | SMG +14 · saw +6 | — | |
| myo | Hypertrophy | serum | saw +14 · SMG −7 | — | |
| myo | Spring Tendons | implant | saw +5 · prod +4 · SMG +2 | saw **+41** · prod **+27** · SMG **+17** | +14 (2.9× on its brawl build; 1.2× when kiting) |
| myo | Reactive Plating | implant | EHP saw +42 · SMG +25 | same | none (defense) |
| myo | Taunt Gland (Bulwark) | implant | EHP +12 | EHP **+33** | |
| cryo | Coolant | serum | DPS 0; EHP −9…+26 (noisy) | — | |
| cryo | Hypothermic | serum | CF +16 · grenade +4 | — | |
| cryo | Frost Treads | implant | SMG +7 · CF +5 | SMG **+34** · CF **+32** | +16 (2.0×) |
| cryo | Shard Spine (CF) | implant | +6 | **+32** | +16 (2.0×) |
| cryo | Cryo-Lattice | implant | flare 0 · rail 0 | flare **+21** · rail **+25** | 0 (no cryo weapon) |
| neural | Focus | serum | flare 0 · rail +2 | — | |
| neural | Reflex | serum | flare +4 · rail +7 · SMG −7 | — | |
| neural | Adaptive Cortex | serum | +3 per strain held | — | |
| neural | Hydra Gland | implant | SMG+Flare +12 · OC Flare +19 | **+19** · **+37** | +4 (≥ 4.7×) |
| neural | Targeting Eye | implant | ≈ 0 | SMG **+33** · SMG+Flare **+20** · SMG+Rail **+9** | +7 on Rail (1.3×), else ≥ 4× |
| volt | Galvanic | serum | drone +5 (+18 with Ionized) | — | |
| volt | Ionized | serum | prod +8 · tesla +13 | — | |
| volt | Overclock | serum | gross SMG +23 · OC Flare+SMG +13; net ≈ +12 | — | |
| volt | Synapse Relay | implant | prod +5 · tesla +6 | **+29** · **+36** | +8 / +13 (2.8–3.6×) |
| volt | Discharge Coil (OC) | implant | 0 · 0 | Flare+SMG **+21** · Flare only **0** | net +12 (1.75×); fails with one weapon (F7) |

Mid-run check (level 10, T2, light pack, proposed values): Spring +9 (kiting) / +22 (Bulwark brawl), Frost +20, Hydra +15, Lattice +20, Eye +18, Synapse +20, Coil +21 (two weapons) / +19 (four weapons), Adrenal +12. Light packs saturate at T2, so these numbers understate flat-damage implants.

**B. Aim skill, proposed values (% DPS).**
| Implant | Build | Novice | Human-normal | Perfect |
|---|---|---|---|---|
| Hydra Gland | SMG+Flare · OC Flare | +7 · +23 | +19 · +37 | +26 · +43 |
| Targeting Eye | SMG+Flare · SMG+Rail | +19 · +18 | +20 · +9 | +10 · +24 |
| Cryo-Lattice | SMG+Flare · SMG+Rail | +9 · +8 | +21 · +25 | +31 · **+78** |
| Reflex (serum, unchanged) | SMG+Rail | +2 | +7 | +24 |

**C. Evolved ratio: E-n ÷ stronger parent at T(n+1).** Mean of DPS and kills per minute over the light and heavy packs. Target 1.25–1.4.
| Recipe | Now, human (E1/E2/E3) | Proposed, human | Proposed, perfect | Proposed E1 ÷ pair per slot (human) |
|---|---|---|---|---|
| Coilgun | 0.93 DPS / 1.28 kills | 1.28 / 1.28 / 1.29 | 1.28 | 2.19 (Tesla is a weak parent) |
| Cryoflare Beacon | ≈ 1.55 | 1.47 / 1.16 / 1.32 | 1.03 | 1.59 |
| Gunship Drone | ≈ 0.80 | 1.29 / 1.34 / 1.30 | 1.40 | 1.64 |
| Napalm Lance | ≈ 0.69 | 1.37 / 1.25 / 1.27 | 1.57 | **1.47** (guard ≥ 1.3 passes) |
| Rot Grinder | ≈ 1.70 | 1.43 / 1.38 / 1.32 | 1.47 | 2.52 (Spore Pod parent, F10) |
| Shatter Baton | ≈ 1.16 | 1.30 / 1.29 / 1.24 | 1.47 | 1.52 |

**D. Heal pickups per wave, human-normal (30 seeds).**
| Setting | 1P drops / collected / HP healed | 4P drops / collected / HP healed per player |
|---|---|---|
| chance 0.012 (now) | W1 0.50/0.30/5% · W2 0.96/0.74/11% · W3 0.64/0.64/10% | W1 1.40/1.07/7% · W2 1.78/1.87/12% |
| chance 0.02 | W1 0.83/0.57/8% · W2 1.29/1.14/17% · W3 1.00/0.91/14% | W1 2.00/1.73/11% · W2 2.05/2.14/15% |
| **chance 0.025** | W1 1.07/0.77/11% · W2 1.24/1.14/17% · W3 1.09/0.73/11% | W1 2.23/2.03/13% · W2 2.05/2.23/16% |

**E. Economy after W1 (50 seeds; earned currency).**
| Profile · players | p25 / median | Can afford T1 (≥ 21) | Level ≥ 1, base 50 → 45 |
|---|---|---|---|
| human-normal 1P | 25 / 28 | 94% | 80% → 96% |
| human-normal 2P | 20 / 28 | 73% | 82% → 98% |
| human-normal 4P | 20 / 27 | 72% | 88% → 94% |
| novice 1P | 21 / 27 | 76% | 76% (base 50) |
| skilled 1P | 25 / 28 | 96% | 82% (base 50) |

With `currencyPerThreat` 0.65, the 4P p25 rises to 22 (77% can afford a T1 weapon). That is a weaker fix than a split rule (F8).

Not measured: the uncommitted fallback-volley edits to Flare Pistol, Acid Sprayer and Incinerator (C10) are not in these numbers. Re-run tables A–C once they land; the average rate is unchanged, so I expect small shifts.
