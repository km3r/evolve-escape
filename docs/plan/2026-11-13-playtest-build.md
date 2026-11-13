# Build tracker: 2026-11-13 playtest changes (C1–C13, Q-108..Q-110)

Status: Draft · Owner: main session · Last updated: 2026-11-13

User decision 2026-11-13: "all of them. c1 retuning might need to apply to all." Specs come from the owners; this file tracks the build. The details live in the spec sections linked here, not in this file.

| # | Change | Spec | Build status |
|---|---|---|---|
| — | BUG-0007 select ignores menu devices · BUG-0008 countdown cut | qa bugs | **Done** f01fce2 |
| — | levelXpBase 86 → 60 | economy-m2.md review note | **Done** f01fce2 (C1 group C may move it again) |
| BUG-0009 | Select mouse | ui-ux §6.6, §19.6 | **Done** 8ec9308; §19.6 extras open: join only on an Empty-column click, wheel pages, click-outside = Back, run-bar clicks, two-line prompt |
| C1 | Human-strength retune of the **whole biome** | difficulty.md "Human-strength baseline" | **WIP**: bot profiles (perfect · skilled · human-normal · novice; kiting, bullet sidestep, telegraph dodge) + runner flags built; data groups A, B, C, D, E (no E4), F, G1 applied. Sweep (human-normal, Baseline, 1P): W1 survived ~90%, W1 currency 24, but every run still ends by W2–W3: keep tuning. **6 tests pin old numbers** (BossTests scaling, LockdownAi windows x2, Hunt total HP, golden hash): update after tuning settles. G2 (objective HP by N) not done. level-boss-designer structure changes (doors, Meltdown, Jammed, checkpoint layout) not built |
| C2 | Objective HP bars (vents, Hunt targets) | ui-ux §19.1 | open |
| C3 | BALANCED role · Melee/Ranged + family line · serum vs implant cards | ui-ux §19.2; systems-designer words (pending) | open |
| C4 | Results: Retry · Character select · Main menu, no hold; "fun stats" later | ui-ux §19.3 | open |
| C5 | READY chip as a button · vote highlight · smaller detail modal | ui-ux §19.4 | open |
| C6 / BUG-0010 | Disconnect pause overlay | ui-ux §19.5 | open (router: DroppedSlots, TakeOver, continue-without) |
| C7 / Q-108 | Heal pickups (rare, shared) + stats for rate/amount | systems-designer (pending); look: art asset-list.md §3, ui-ux §19.9 | open |
| C8 / Q-109 | Fuse from the shop + Evolved tiers | systems-designer (pending); ui-ux §19.8 | open |
| C9 / Q-110 | Starting implant pick, then serum, before W1; implants clearly stronger | systems-designer (pending); ui-ux §19.7 | open |
| C10 | Aimed vs fallback distinct (volley, AimState event, aim line/brackets/ring, by-hand-only hit-stop) | combat-and-controls.md "Fallback read, second pass" | open |
| C11 | Telegraph vs attack visual language; vent damage stages; core sealed/open stand-in | docs/art/vfx-language.md, asset-list.md; enemies.md "Telegraph vs hit" | open. **One sim event**: combat's `TelegraphEnd` (landed / cancelled) covers art's `Strike`; art's looks |
| C12 | Vent/pillar placement · varied door raising | levels-and-bosses.md (level-boss-designer, pending) | open |
| C13 | Elements: one verb each, layered status look, reaction VFX + names; numbers on hold for systems-designer + balance | weapons.md "Element identity" | open (presentation part buildable) |
