# Known issues

Owner: qa-lead · Last updated: 2026-12-22

Open bugs that playtesters should know about. Link each bug file in `bugs/`.

## Open bugs
| Bug | Severity | What you'll see |
|---|---|---|
| [BUG-0001](bugs/BUG-0001-held-weapons-overlap.md) | S4 | two or more aimed weapons draw on top of each other |
| [BUG-0009](bugs/BUG-0009-select-no-mouse-input.md) | S3 | the mouse does nothing in character select; join with Enter or a pad |
| [BUG-0010](bugs/BUG-0010-no-disconnect-pause-overlay.md) | S3 | an unplugged controller pauses the run with only a small text line; plug it back in to continue |
| [BUG-0012](bugs/BUG-0012-first-use-stutter.md) | S2 | short freezes the first time an effect or boss attack appears, mostly on the first run on a machine |
| [BUG-0013](bugs/BUG-0013-shop-price-struck-through.md) | S4 | a line runs through the prices on shop cards |
| — | — | +max HP stat cards add max HP but not current HP (M2 plan G04 still open; Riot Vest fixed, BUG-0004) |

Fixed 2026-11-13: BUG-0011 (Spore Pod clouds ignored the weapon tier). Not reproduced: Hydra Gland / Cryo-Lattice with Cryo Grenade (both fire).
Fixed 2026-11-13 (f01fce2): BUG-0007 (select ignored devices that pressed A / Enter in the menu), BUG-0008 (countdown cut off).

Fixed 2026-11-06: BUG-0006 (second wind charge on a winning tick), BUG-0003 (nudge forced ready), BUG-0004 (Riot Vest current HP), BUG-0005 (console help).

## Balance watch (report it if it feels unfair, not as a bug)
- Hardened Lockdown (Choice 2, Special shop) at 1P: god-mode bots hit the 110 s hard limit 10/25 times (`docs/balance/2026-11-07-biome1-bot-sweep.md`).
- Lockdown AI at 1P runs long (bot median 147 s vs ~125 s target). Non-god solo bots still die in W1.

## Not built yet in M3 (don't report as bugs)
From `docs/plan/issues/m3-run-structure.md`. Updated 2026-11-08 after the M3 finishing pass (main session).
| Area | Missing |
|---|---|
| Look and sound | greybox everything; no attack audio or VFX beyond telegraphs |
| Branches | Exchange is a stub (M5); the Hunt + Exchange branch only shows at 2P+ |
| Items | rarity comes from price bands (≤ 25 common, ≤ 55 uncommon, rare above): an assumption for the balance pass |
| UI | no tie-sweep animation (the intro says "tie · random"); 5-card Special shop names are 18 px at 3–4P (a layout is proposed in ui-ux review notes) |
| Co-op | 2P+ marker revives and revive-across-doors arrive in M5 (out players return at wave end) |
| Tooling | runner has no `--force-branch` (bots rotate branches by seed); no stall detector beyond the tick cap |
| Out of M3 | wave modifiers, Easy/Hard, research data (results show a placeholder), Biomes 2–3 |

## Not built yet in M2 (don't report as bugs)
From `interactions.md` Review note 2026-11-06 and the M2 issues; plan `test-plans/m2-build-craft.md`.
- No before → after preview for weapons, combine or fusion (stat offers only).
- Hybrid hand hits don't count at half for Neural 3; Hydra Gland ignores hybrids (Cryoflare flares get no extra shots).
- Napalm Lance fallback isn't limited to the first enemy.
- Cryoflare Beacon: mines still arming when a flare marks don't detonate; the mark has no active-target limit.
- Rot Grinder drops a cloud per 60 f cooldown, not per revolution that hits.
- Effect cooldowns are per weapon type: two copies of one weapon share them (Cryo-Lattice).
- `give mutation` replaces a filled implant slot without the confirm (use level-up offers to see it).
