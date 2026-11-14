# Build tracker: 2026-11-13 playtest changes (C1–C13, Q-108..Q-111)

Status: Draft · Owner: main session · Last updated: 2026-11-13

User decision 2026-11-13: "all of them. c1 retuning might need to apply to all." Specs come from the owners; this file tracks the build. Details live in the linked spec sections.

| # | Change | Spec | Build status |
|---|---|---|---|
| — | BUG-0007 select ignores menu devices · BUG-0008 countdown cut | qa bugs | **Done** |
| BUG-0009 | Select mouse | ui-ux §6.6, §19.6 | **Done** (click joins, hover, click readies, right-click Controls). Not built: wheel pages, click-outside = Back, run-bar clicks, join only on an Empty column |
| C1 | Human-strength retune of the whole biome | difficulty.md "Human-strength baseline" | **First pass done**: bot profiles (perfect, skilled, human-normal, novice) + runner flags; groups A–G1 applied; guard burst 6 → 4; balance-analyst economy (0.6 / 1.2 / levelXpBase 45). Human-normal bots are a pessimistic proxy (they die more than the playtester did). Not done: G2 (objective HP by player count), H group, a second sweep-driven pass after the next human playtest |
| C2 | Objective HP bars | ui-ux §19.1 | **Done** (fixed bar + glyph cap). Not built: the lost-HP chunk, hit flash, destroyed ⊗ |
| C3 | BALANCED · MELEE/RANGED + family line · serum vs implant cards | ui-ux §19.2, interactions.md | **Done** (roles.json registry; tag display/blurb/reach) |
| C4 | Results: Retry · Character select · Main menu | ui-ux §19.3 | **Done**. Not built: mouse on the buttons; "fun stats" (TBD, later) |
| C5 | READY from any tab · vote highlight · smaller modal | ui-ux §19.4 | **Done**. Not built: the votes band and the 1P vote beat |
| C6 / BUG-0010 | Disconnect overlay | ui-ux §19.5 | **Done** (overlay, take-over, 3 s resume). Not built: "continue without Pn" (needs a sim action) |
| C7 / Q-108 | Heal pickups | progression.md / coop.md | **Done** (sim, visuals, bots, console `drop heal`; chance 0.025) |
| C8 / Q-109, Q-111 | Fuse from the shop + Evolved levels | progression.md §4.1–4.2 | **Done** (sim + UI). Q-111 still Open (built as option a) |
| C9 / Q-110 | Starting implant then serum; implants stronger | progression.md §2.1, §3.1a | **Done** (prep break, UI, implant numbers). Not built: free starting reroll token |
| C10 | Aimed vs fallback distinct | combat-and-controls.md | **Done** (volleys, AimState, AUTO ring, lock brackets, by-hand-only hit-stop, dimmer fallback shots). Not built: the aim cues (audio-designer) |
| C11 | Telegraph vs attack | docs/art/vfx-language.md | **Done** client-side (outline warning, hot active lines, strike/fizzle). Not built: Strike/TelegraphEnd sim event, ring bands, vent damage stages, core stand-in, wind-up eyes |
| C12 | Vents/pillars · door variety · fight length | levels-and-bosses.md, lockdown-ai.md, warden-unit.md | **Done** (checkpoint cover, Warden Jammed + phase 3 at 35%, Lockdown alternating lines, door pattern deck, Meltdown). Not built: the line-of-sight property test |
| C13 | Elements | weapons.md "Element identity" | **Partly**: reaction names + reaction damage numbers. Not built: layered status look on enemies, per-reaction VFX/cues, element verbs; the number changes wait for systems-designer + balance |
| Balance | Implants, Evolved weapons, heals, economy | docs/balance/2026-11-13-playtest-numbers.md | **Applied**. Routed: Focus Serum is a trap, Discharge Coil as a starting pick, co-op W1 currency spread, Spore Pod tier bug, Hydra/Cryo-Lattice with Cryo Grenade |
