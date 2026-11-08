# Known issues

Owner: qa-lead · Last updated: 2026-11-07

Open bugs that playtesters should know about. Link each bug file in `bugs/`.

## Open bugs
| Bug | Severity | What you'll see |
|---|---|---|
| [BUG-0001](bugs/BUG-0001-held-weapons-overlap.md) | S4 | two or more aimed weapons draw on top of each other |
| — | — | +max HP stat cards add max HP but not current HP (M2 plan G04 still open; Riot Vest fixed, BUG-0004) |

Fixed 2026-11-06: BUG-0006 (second wind charge on a winning tick), BUG-0003 (nudge forced ready), BUG-0004 (Riot Vest current HP), BUG-0005 (console help).

## Balance watch (report it if it feels unfair, not as a bug)
- Hardened Lockdown (Choice 2, Special shop) at 1P: god-mode bots hit the 110 s hard limit 10/25 times (`docs/balance/2026-11-07-biome1-bot-sweep.md`).
- Lockdown AI at 1P runs long (bot median 147 s vs ~125 s target). Non-god solo bots still die in W1.

## Not built yet in M3 (don't report as bugs)
From `docs/plan/issues/m3-run-structure.md` ("Left" / "Not built") and the playtest guide §5.
| Area | Missing |
|---|---|
| Look and sound | greybox everything; no attack audio or VFX beyond telegraphs; world dims instead of desaturating on a solo down |
| Arenas | Warden yard pillars and Escape crates don't break |
| Hunt | targets pay no extra reward |
| Hold | no extra enemies at an unfilled zone (vents ×2) |
| Lockdown | no spawn bursts every ~2.5 s |
| Escape | alive cap isn't scaled by the open-area share |
| Warden Unit | no clear reward (QA G04 undecided); bots don't dash its beam |
| Lockdown AI | adds come from all four vents, not only occupied sectors; the live floor doesn't hurt adds |
| Special shop | item rarity weighting (needs an item `rarity` field) |
| Branches | Exchange is a stub (M5); the Hunt + Exchange branch only shows at 2P+ |
| UI | no first-time "how to" line in the wave intro; no build-details modal on results; no tie-sweep animation |
| Co-op | 2P+ marker revives and revive-across-doors arrive in M5 (out players return at wave end) |
| Tooling | runner has no `--bot-vote` policies or `--force-branch` (bots rotate branches by seed); no stall detector beyond the tick cap |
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
