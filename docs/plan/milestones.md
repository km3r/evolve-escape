# First playable: milestones

Parent PRD: `docs/plan/first-playable-prd.md` · Last updated: 2026-11-06

Each milestone ends with a build you play (HITL), `/playtest-debrief`, and `/balance-pass`. **Expandability** (PRD: Extensibility) applies to every milestone: new content is data, new kinds of things go into registries, new mechanics are plug-ins, and each milestone keeps the add-on fixture test green. Each milestone starts with `/qa-plan`. When a milestone starts, its outline below is broken into full issues (`/prd-to-issues`) in `docs/plan/issues/`.

| Milestone | Players | Status | Issues |
|---|---|---|---|
| M0 Foundation | bots 1–4 | **Done** 2026-11-03 (all 14 issues; playtest + `/playtest-debrief` pending) | `issues/m0-foundation.md` (14 issues) |
| M1 Combat feel | solo | **In progress** (Issues 2–24 done; 25 playtest played 2026-11-04, debrief in `docs/playtests/2026-11-04-m1-debrief.md`; Issue 1 specs Proposed) | `issues/m1-combat-feel.md` (25 issues) |
| M2 Build-craft | solo | **Done** 2026-11-06 (Issues 1–16, 18, 19; the Issue 17 playtest is folded into the M3 playtest, user 2026-11-06) | `issues/m2-build-craft.md` (19 issues) |
| M3 Run structure | solo | **In progress** (issues written 2026-11-06) | `issues/m3-run-structure.md` (18 issues) |
| M4 Meta + difficulty | solo | **In progress** (issues written 2026-11-13) | `issues/m4-meta-difficulty.md` (11 issues) |
| M5 Co-op | 1–4 | Outline | — |
| M6 Art + polish | 1–4 | Outline | — |

## M1 Combat feel (solo): outline
1. Aiming states: auto, aimed, −55% fallback, RT focus, KBM rule (stories 2–6)
2. Universal dash with i-frames; zones vs. hits (story 1)
3. Telegraph system: decals, wind-up frames, 24-frame floor (story 7)
4. Elements + statuses: Thermal, Cryo, Shock, Toxic (story 9)
5. All 6 reactions with per-type cooldowns (story 9)
6. Weapons, part 1: firearms + strike (6 of 12)
7. Weapons, part 2: bio + tech (summons, deployables, cap) (6 of 12)
8. Enemies, part 1: Crawler, Lunger, Bloater, Brute
9. Enemies, part 2: Guard, Sniper drone, Shield projector, Sentry
10. Elite traits (3)
11. Character base kits for all 4 (incl. Overclocked-style heat mechanic)
12. Survive wave with spawn budget and alive cap
13. Hit feedback + placeholder SFX for key events (stories 11–12)
14. **AI art pipeline proof** (HITL: Rodin terms + style sign-off): 1 character, 1 enemy, 1 weapon (story 52)
15. **M1 playtest** (HITL)

## M2 Build-craft (solo): outline
1. XP curve + levels with per-kill scaling (story 13)
2. Stat picks on odd levels + reroll (stories 13–14)
3. Mutation offers + serums (stories 13, 15)
4. Implants + 4 slots + replace confirm (stories 15–16)
5. 4 strains + set bonuses (story 17)
6. Shop: buy, sell, reroll, lock (story 18)
7. Combine (same weapon → tier up) (story 21)
8. Fusion: 6 recipes, fee, tier-2 gate, Evolved results (story 20)
9. Recipe hints + discovery (story 19)
10. ~10 shop items (story 23)
11. Stat preview + detail toggle (story 22)
12. Character restrictions in shop/offers (story 24)
13. **M2 playtest** (HITL)

## M3 Run structure (solo): outline
1. Wave objectives HUD + Purge (story 25)
2. Hunt
3. Hold
4. Lockdown (vents)
5. Escape (closing gas)
6. Soft and hard limits (story 26)
7. Choice points + branch rewards (Exchange hidden in solo) (stories 27, 61)
8. Special shop branch
9. Wave-end order + partial heal (story 29)
10. Solo second wind (story 30)
11. Warden Unit mini-boss (story 28)
12. Lockdown AI biome boss (story 28)
13. Results screen (story 32)
14. **M3 playtest** (HITL); also covers the deferred M2 playtest checklist (`docs/qa/test-plans/m2-build-craft.md`, last section)

## M4 Meta + difficulty (solo): outline
1. Profile save/load + versioning + corruption recovery (stories 35–36)
2. Research data earned per run (story 34)
3. Unlocks: 2 locked characters + locked weapons/mutations/items (stories 33–34)
4. One challenge (story 34)
5. Easy / Normal / Hard (story 31)
6. Settings + accessibility subset (per PRD open question)
7. **M4 playtest** (HITL)

## M5 Co-op (1–4): outline
1. Join at character select for 1–4 (story 37)
2. Per-kill XP/currency scaling verified at 4P (story 39)
3. Revives: stand on marker, team charges 1/2/3/4 (story 38)
4. Simultaneous break panels + nudge timer (stories 40–41)
5. Choice-point vote (story 42)
6. Exchange: gift, pool, pass weapon, handshake, tax (story 43)
7. Split revive-charge purchase (story 44)
8. Cross-player reactions + kill credit (story 45)
9. Adaptive boss mechanics (story 46)
10. Continue without Pn + unplug pause (stories 47–48)
11. Player identity: color, shape, trails, panels (story 49)
12. **M5 couch playtest** (HITL)

## M6 Art + polish (1–4): outline
1. Art batch: 4 characters + 16 implant kit pieces
2. Art batch: 12 weapons + 6 Evolved
3. Art batch: 8 enemies + elite variants + 2 bosses
4. Art batch: Biome 1 arena kit
5. VFX pass: elements, reactions, friendly/hostile edges, telegraphs
6. Placeholder SFX pass
7. Performance pass to 60 fps on the integrated GPU at 800p with 4 players (story 60)
8. **Done-criteria playtest** (HITL): couch group, 3+ winning builds, bars met, agents can test alone (stories 50–51)
