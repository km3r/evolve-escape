# Enemies: the ladder's variants

Status: Proposed · Owner: combat-designer · Last updated: 2026-12-30

Enemies that take another one's place from a step of the ladder on (Q-239). Values live in `enemies/<name>.json`; 1 u = 1 m, frames at 60 fps.

## Rules
- **Data:** `variant: { of, share: { step: 0-1 }, biomes }`. When a wave buys the base enemy, the variant comes instead with the share of the highest step reached. No wave lists a variant.
- **They never add pressure by number:** they share the base enemy's alive cap and attack tokens (some have a lower cap of their own).
- **One new thing each**, with an answer every build has. Every warning is at least 24 frames, also on Ascension 5.
- **A sign on the body** and, where the attack differs, a different warning. Looks: `presentation/enemies/<name>.json` (`like` + `parts`).
- 1 to 4 players: the share is the same for every team size.

| Variant | In place of | Share from step | New | Your answer | Sign |
|---|---|---|---|---|---|
| **Double Lunger** | Lunger | Normal 35% · Hard 50% · A2 75% | a second rush 30 f after the first, on a new line; then 60 f of rest | walk the first, dash the second, hit it while it rests | two pairs of red back spines |
| **Tracker Guard** | Guard | Hard 50% · A2 75% · A4 all | aims at where you will be if you keep walking (a dash doesn't fool it); bullets 9 → 11 u/s | turn or stop once the full-length line shows | aerial, one big lens |
| **Twin Spitter** | Spitter | A1 50% · A3 75% | two lobs 30 f apart, each at where you are then; only the second leaves a pool | keep walking | two full sacs |
| **Cut-off Stalker** | Stalker | A2 50% | runs to the spot 1.5 s ahead of you and rushes from there | change direction, or kill the front one | three swept fins |
| **Suppressing Gunner** | Rail Gunner | A2 50% | 7 shots of 5 down one lane (was 3 of 8); one at a time per player, cap 2 / 3 / 4 / 4 | go round the lane, or push it off the rail | drum magazine |
| **Riot Guard** | Brute (Biomes 1, 3) | A3 35% | stands between you and the enemy behind it; the shield stops 85% of shots from the front; short bash (36 f, 2.2 u). HP 110, cap 2 / 3 / 3 / 4 | its shield turns 90° a second: run round it; piercing shots, beams, blasts, blades, floors and stuns all ignore it; or shove it | our Riot Shield on a Guard |
| **Braced Brute** | Brute | A3 50% | a push under 1.5 u no longer cancels its swing (1.1 on a Brute); stun and freeze do | step back, or a big hit | steel shoulders and chest |
| **Mortar Sentry** | Snare Vine (Biome 2) | A4 35% | planted; lobs a 2 u circle (60 f) up to 16 u away, never inside 5 u. HP 90, cap 1 / 2 / 2 / 3 | walk in and kill it | a fat tube pointing up |
| **Sapper** | Cutter (Biome 3) | A4 30% | hits don't turn it from the engine; twice the health. Cap 2 / 3 / 4 / 5 | kill it or shove it over the rail | plated, one lamp |
| **Crowd Slammer** | Slammer | A5 all | lands between two players within 4 u of each other; on one alone, half a second ahead | spread out; alone, stop or turn | red horns on both shoulders |

Also from Hard: Guards come back in Biome 3's Purge and Escape, Bloaters in Biome 2's Purge (`spawns.fromDifficulty`). No wave mixes more than seven kinds.

## Worst cases
- **Riot Guard alone against one gun:** the shield still lets 15% through and turns slower than you run. Test: `A_Riot_Guards_shield_stops_shots_from_the_front_only`.
- **Tracker and plain Guards together (Hard to A3):** neither standing nor running straight is safe; turning is. Three may aim at one player at once, as before.
- **Double Lunger at the token limit:** two per player, each now holding its token for both rushes, so fewer start at once.

## Open
- The looks are parts on the base models and not reviewed by the user yet.
- Bots don't turn from a Tracker's line or walk round a shield on purpose; people should do a little better than measured.
