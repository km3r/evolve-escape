# Balance and design review, 2026-12-29: verdict

Status: Proposed · Owner: main session · Last updated: 2026-12-29

Six reviews, merged: [characters](characters.md) · [builds](builds.md) · [difficulty](difficulty.md) · [systems](systems.md) · [enemies](enemies.md) · [bosses](bosses.md). The task and the user's decisions are in [brief.md](brief.md).

**How far to trust it:** the numbers come from bots, which can't judge feel. They compare cases well and predict people's exact win rates badly. Bots that buy at random win more on Normal (50 to 53%) than the ones the steps were tuned on.

## Verdict
1. **Variety is good.** Odd builds aren't punished: random choices win 22% where damage-first bots win 28%, almost never with the same loadout twice. Tech and bio weapons can't carry a run by themselves.
2. **Difficulty was the main problem.** On Normal, average bots won 0, 4, 10 and 16% of full runs with 1 to 4 players, every loss in Biomes 1 and 2. For skilled players and teams Biome 3 was a rest.
3. **The ladder fixes both, on paper.** With each step's own length, tools and enemy numbers: Easy 55 to 62% for beginners, Normal 43 / 30 / 41 / 38% for average bots with 1 to 4 players.
4. **Hard to Ascension 5 have numbers but don't feel different yet.** Without new enemies and boss moves, skilled bots win about 61, 54, 62 and 57% from Hard to A3. The new threats have to make the steps.
5. **Four characters are too passive** (Bulwark, Triage, Swarm Host, Twin), Breaker is too strong, Cryo Failure too weak.
6. **Teams that fight up close are far too safe.** Four Bulwarks win 94% on Normal, before and after the new numbers.

## The ladder
| Step | Biomes | New tools | New threats (★ designed, not built) |
|---|---|---|---|
| Easy | 1 | weapons, items, stat picks | - |
| Normal | 2 | - | Biome 2 |
| Hard | 3 | - | Biome 3 · guards that lead their shots ★ · one changed move per boss ★ |
| A1 | 3 | serums | elites that rally the pack ★ · Spitters that lob twice ★ |
| A2 | 3 | implants | Lungers that strike twice ★ · Stalkers that cut you off ★ |
| A3 | 3 | fusion | Riot Guard ★ · Brutes that shrug off small pushes ★ · Mortar Sentry ★ |
| A4 | 3 | - | one big change per boss ★ · Sapper ★ · elites with two traits |
| A5 | 3 | - | warnings 15% shorter · Slammers that pick pairs ★ |

Fusion takes a typical group 13 to 14 runs, about 5¼ hours (estimate).

## Changed in the game with this review
The user allowed obvious number fixes. All tests, content validation and goldens pass.

| Change | Before → after |
|---|---|
| Weak weapons: Tesla Coil (range, damage), Attack Drone, Spore Pod, Auto-Shotgun, Incinerator, Cryo Mine Layer | bottom five closer to the middle |
| Gunship Drone 17 → 22, Leech Nest 6.5 → 9 damage | no longer weaker than a parent |
| Swarm Host starts with 2 drones, all 6 by level 8 (was 12) | skilled solo wins 16% → 26% (300 and 200 runs) |
| Lockdown at both choices: one vent fewer alone, team totals unchanged; Sniper and Brute in the hardened one only from Hard | average solo wins 31 → 43 of 67, hardened 5 of 20 → 11 of 27 |
| Biome 2's no-prize Survive: threat 525 → 320 | average pairs lose 0.90 → 0.45 bars; now about the same as the Hunt |
| Shield Projector covers 4, not 6 (its spec) · Regenerating elites also in Biome 3, never on Cutters · Triage leans to Cardio (its spec) · a duplicate line in `meta.json` | data errors |

Whole-run win rates on today's Normal didn't move beyond the error (average 0 → 1% alone, 4 → 3% with two; skilled 28 → 26%). The rest of the difficulty numbers only work together with the ladder.

## Build order
**Piece 1 is built (2026-12-30).** Results per step: `docs/design/difficulty.md` "The ladder". Two things came out differently: solo is levelled by enemies hitting 15% softer alone, not by a second revive, and A4 has no row until its threats exist.

The values for piece 1 are saved here: [difficulty-values.txt](difficulty-values.txt) (every wave and boss value, old and new) and [difficulty-steps.json](difficulty-steps.json) (the step rows, Easy to A4; proposed, not loaded by the game).

**Pieces 2, 3 and 6 are built together (2026-12-30).** The user asked for the new moves and enemies to be spread from Normal to Ascension 5, not saved for Hard (Q-239), and ruled out friendly fire (Q-240). What each step got, and the win rates: `docs/design/difficulty.md`. Left from them: bots that know the new moves; a look at the new enemies' signs by the user.

**Piece 4 is built (2026-12-30).** Before and after per character: `docs/balance/2026-12-30-character-abilities.md`.

**Piece 5 is built (2026-12-30)**, except the answer for tech, which waits for the user (Q-243): `docs/balance/2026-12-30-more-to-build-with.md`.

| # | Piece | Contains | Size |
|---|---|---|---|
| 1 | **Ladder core** | step rows with run length, tools and per-player values; the shared wave and boss values of `difficulty.md` 5; free items in place of mutation picks; "beat a step, open the next"; the setting that opens all; the step screen; three challenges that need serums | L |
| 2 | **Hard feels different** | a switch that turns moves and enemies on per step; the six Hard boss moves; Tracker Guard; "a boss shows its main move before a phase can end"; livelier Foreman and Retriever | M–L |
| 3 | **A1 to A3 threats** | six enemy behaviours and variants, then each step measured again | L |
| 4 | **Characters** | the four passive ones, and the numbers of Breaker, Cryo Failure and Overclocked, measured on the ladder's steps | M |
| 5 | **More to build with** | items for drones, automatic guns, elements and healing others; two starting weapons to choose from; a real answer for tech | M |
| 6 | **A4 and A5** | big boss changes, Sapper, two-trait elites | L |
| - | Alongside | bots that shop properly (the fusion-seeking bot sells its fusions) and bots that know the new moves | M |

## Choices for the user
**Answered 2026-12-29:** yes to all, with four changes: Q-232 only the healing, no second revive · Q-233 only slightly · Q-235 slightly less · Q-238 at most three. See `docs/open-questions.md`.

| ID | Question | Recommendation |
|---|---|---|
| Q-231 | Free item (1 of 3) on every second level of Easy to Hard, where a serum or implant would be? | **Yes.** With stat picks instead, Normal falls from 43 to 14% alone |
| Q-232 | Alone, a second revive that brings you back at 75% health, and healing between waves 25 → 35%? | **Yes.** Alone, nobody can stand you up |
| Q-233 | Do big enemies ignore small pushes, on every step? | **Yes**, then measure four Bulwarks again. Halving melee armor didn't help |
| Q-234 | Strain set bonuses arrive with serums on A1? | **Yes**, so the unlock is more than small boosts |
| Q-235 | Less money on Easy to Hard? | **Yes, after a playtest.** Players run out of things to buy in Biome 3 |
| Q-236 | New abilities for Bulwark (dash as a shield charge), Swarm Host (right stick points the drones), Triage (one visible heal, faster revives), Twin (a payoff when the link breaks, a drone when alone)? | **Yes**, with total strength kept level |
| Q-237 | Breaker weaker (melee +40 → +25%, half the armor per kill); Cryo Failure without its damage penalty and with longer freezes; Overclocked with more health? | **Yes**, checked on the ladder's steps first: they were measured with every tool unlocked |
| Q-238 | Blast Casing: at most 2 per player? | **Yes.** Five make the strongest build found |

Smaller choices are in the change table of each report.

## Not covered
People playing, any new enemy or boss move, characters on Easy and Hard, builds in teams, and the character changes together with the ladder's numbers. (Two players on Normal and A1 were behind; levelled in piece 1.)
