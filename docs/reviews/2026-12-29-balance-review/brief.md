# Balance and design review: brief for every reviewer

Status: Draft · Owner: main session · Last updated: 2026-12-29

## What the user asked
- A wide design and balance review of the added characters, mutations, items, weapons, fusions and difficulty.
- Balanced enough for interesting play without being too broken. It should encourage experimentation, with different, unique playstyles built on different weapons, items, fusions and implants.
- An acceptable level of hard. Biome flow should feel like fair increases in difficulty.
- Gate some complications (such as fusions) behind progress, later difficulties or ascensions.
- Boss and enemy changes beyond health and damage: new moves, smarter AI, new enemies.
- Character abilities should feel unique, useful and coherent. Several may force a build, as long as it is meaningful and pays off.

## Decided by the user, 2026-12-29 (don't reopen)
| Topic | Decision |
|---|---|
| Normal | An average group that knows the controls wins about **1 in 3**. Easy may be easier than the earlier 2 in 3 now that it is one biome (user, 2026-12-29); working target, main session: beginners about 2 in 3, average groups about 9 in 10. Hard is for players who already win Normal |
| Higher difficulties | New boss moves, smarter enemies, new enemies and new rules are all allowed |
| Tuning | Obvious number fixes may be applied by the main session. Anything else goes to the user as a proposal |

### The ladder (user, 2026-12-29, later the same evening; replaces "fusion unlocks by the Biome 1 boss")
| Topic | Decision |
|---|---|
| Steps | Easy, Normal, Hard, Ascension 1 to 5. Only Easy is open at first; beating a step unlocks the next |
| Tools | **One system at a time.** Easy has only weapons, items and stat picks. Serums, implants and fusion each arrive as a whole on their own step |
| Where tools work | **Only on that step and above.** A step always has the same tools, so its difficulty is exact and everyone on a couch is equal |
| Feel | New enemy types, behaviours, boss moves and rules are balanced against the new tools, so every step feels like a fair and logical step up |
| Players | Win rates are roughly the same for 1, 2, 3 and 4 players |

**Final step table** (user, 2026-12-29, second round: "Lets do easy 1, medium 2, hard 3, then shift ascensions to begin new content unlock"; order serums, implants, fusion; no new tools after that):

| Step | Biomes | Tools |
|---|---|---|
| Easy | 1 | weapons, items, stat picks |
| Normal | 2 | the same |
| Hard | 3 (the full run, with the ending) | the same |
| Ascension 1 | 3 | + serums, all of them |
| Ascension 2 | 3 | + implants, all of them |
| Ascension 3 | 3 | + fusion, all recipes and levels |
| Ascension 4 and 5 | 3 | no new tools: new threats and rules only |

Confirmed by the user, 2026-12-29: serums, implants and fusion stay locked until Ascension 1, 2 and 3 ("Yes, keep them locked"). A setting, off by default, opens every step for experienced groups (user: yes).

## Rules for this review
- **Write only your own report** in `docs/reviews/2026-12-29-balance-review/<area>.md`. Don't edit game content, code, other docs or `docs/open-questions.md`, and don't commit. The main session merges and applies.
- Read the data in `game/content/base`. Where docs and data disagree, the data is what players get; say so.
- Keep it short: at most about 150 lines, tables and bullets, plain language. Lead with the verdict.
- Say how you know each thing: measured (command, runs, error), read in the data, or judgment. Bots can't judge feel.
- Known already, so build on it: the reports of 2026-12-29 in `docs/balance/` (weapon batches 1–3, character feel, the three character batches), `docs/balance/2026-12-25-implants.md`, and the review notes in `docs/design/content/biomes/long-lift.md` and `bosses/retriever.md`.

## End your report with a table of changes
`# | Change (exact file, field, old → new, or the design) | Why (evidence) | Kind: obvious number / needs the user's choice / new build work | Size S, M, L | Risk`

Order by value to players. "Obvious number" means the evidence is clear, no design intent changes, and it is easy to undo.

## Running bots
From the repo root (already built; don't rebuild):
`dotnet game/tools/Evolve.Runner/bin/Release/net10.0/evolve-runner.dll run --run run/three-biomes --seeds 200 --players 1 --profile human-normal --policy greedy-dps --jobs 4 --by-wave`

- Use **at most 4 jobs**; others are running too. Options are explained in `game/README.md`.
- `--set <file.json>:<path>=<value>` overrides data for one sweep without editing files. For larger what-ifs, copy `game/content` to `game/build/balance/<your area>/` and pass `--content`.
- Put all output in `game/build/balance/<your area>/` (not in git).
- `lab score`, `lab weapons`, `lab hunt`, `lab trial` and `lab pairs` measure builds. `odds` and `economy` measure offers and money.
- `--god-until biome/<id>` measures a later biome with the builds bots really bring there. Read those numbers with care: weak builds survive into it too.

## Baseline (shipped content, 200 full runs per cell)
Raw output: `game/build/balance/review/base-<difficulty>-<players>-<profile>.txt` (per wave) and `.jsonl` (per run), plus `god-*`. Summarise with `python -X utf8 game/build/balance/review/summary.py [base-|god-]`. It is still filling in as this is written; if a cell is missing, wait or run it yourself.

First findings, to explain and fix:
- **Biome 3 stops nobody.** On Easy, every run that clears Biome 2 wins (solo and two players, all three skill levels).
- **The gap between skill levels is very wide**: Easy solo wins are 2% novice, 24% average, 91% skilled.
- **Players make a large difference**: Easy average wins are 24% alone and 48% with two.
- **Lockdown at choice 1 is a spike**: Easy solo novice wins it 31 of 67 times, while the other two branches are won every time.
- **Money piles up unspent** in long runs (hundreds to thousands left).
