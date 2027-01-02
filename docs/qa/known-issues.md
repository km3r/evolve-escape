# Known issues

Owner: qa-lead · Last updated: 2027-01-01

Re-checked on 0.1.1 (main @ 6e5f24b0). Open bugs that playtesters should know about.

## Open
| Bug | Severity | What you'll see | Checked | Suggested fix |
|---|---|---|---|---|
| — | S4 | Cryoflare Beacon: mines still arming when a flare marks a target don't go off once armed; the mark has no one-target limit | confirmed: data notes and `PendingPieceTests` | `maxActiveTargets: 1` in its data; detonate on arming near the mark. Decide with its 0.2 verdict |
| — | S4 | Napalm Lance on fallback hits 2 enemies, the spec says only the first | confirmed in data | set `fallbackTargets` to 1, or change the spec, with its verdict |
| — | S4 | Hybrid weapons by hand get the full Neural bonuses (spec: half), and Hydra Gland ignores them | confirmed in data notes | settle with the mutation verdicts |
| — | S4 | Two copies of a weapon share one effect cooldown, for example with Cryo-Lattice | confirmed in code: the cooldown's key is player + effect + weapon type | key it by loadout slot, as BUG-0002 did for clouds. Changes balance a little, so with the verdicts |
| — | S4 | Console only: `give mutation` replaces a filled implant slot without asking | confirmed in code | leave |

## Works as written (not bugs)
- "+max HP" level-up cards don't raise current HP: `interactions.md` says current HP never rises with max HP. Items do raise it (BUG-0004).

## Closed in this pass
| Line | Why |
|---|---|
| BUG-0001, BUG-0009, BUG-0010 | fixed earlier; see each file for how it was checked |
| BUG-0017 (new) | about 1 in 7 launches without a window crashed (test tools only, not players); found and fixed 2027-01-01 |
| BUG-0016 (new) | crash when a player left after an Exchange vote; found and fixed 2027-01-01 |
| BUG-0008, BUG-0013 | still fixed: screenshots of the 1P countdown and the 1P shop |
| Hardened Lockdown at 1P hits its limit | no: 25 of 25 god-mode solo runs won it, median 19 s |
| Lockdown AI at 1P runs long | no: median 36 s. It is now short; that belongs to the ladder targets (Q-262) |
| "Not built yet" M3 table | built since: models and sound, Exchange, item rarity in data, 2P+ revives, `--force-branch`, stall detector (`StuckWatchdog`), difficulty ladder, Biomes 2 and 3, research |
| Rot Grinder drops a cloud per cooldown, not per revolution | the cooldown is one revolution long, and since 2026-12-23 it also lobs clouds on its own |
| 5-card shop names hard to read at 4P | no: screenshot, all five read at 1280×800 |
| No tie animation | by now a line in the wave intro: "Tied vote: picked at random" |
| No preview for weapons, combine or fusion | built (`World.UiPreview.cs`) |

## Bots, not the game
- Fixed 2027-01-01 (`c8fcef17`): hurt bots (under 40% HP) left a Hold zone, nest or terminal and never went back. Solo results measured before that look worse than a person's would.
- Lockdown AI, 4P novice bots: all four can end up on one side of the doors. The fight's own anti-stall rule freed them after about a minute. Watch for it with real teams.
