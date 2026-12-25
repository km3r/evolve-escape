# Brief: item design and balance simulator

Status: Draft · Owner: systems-designer (simulator: balance-analyst, tech-architect) · Last updated: 2026-12-22

**Runs in the `n1` planning session** (user, 2026-12-22: "Just do it here, start with the simulator plan"). Plan: `docs/balance/item-simulator-plan.md`. First written as a brief for a session of its own. Goal, in the user's words: "make a new session to do design work, I want to expand the simulator to get the balance right".

## Read first
- `docs/design/content/item-expansion.md`: gaps in today's 10 shop items, 18 candidates, risks. **A draft: the user has not approved the list or the 12-item first batch** (Q-185 is open).
- Q-183 and Q-185 in `docs/open-questions.md`; `docs/design/content/economy-m2.md`; `docs/playtests/2026-12-22-debrief.md`; the balance commands in `game/README.md`.

## Part 1: expand the simulator
Find out what it can and can't measure about items, then propose the expansion to the user **before** building it.

- **Exists:** `evolve-runner` `run` (bot sweeps: `--policy`, `--profile`, `--set`, `--jsonl`), `economy` and `odds` in `game/tools/Evolve.Runner/Program.cs`; `game/sim/Evolve.Core/Balance/ShopOddsModel.cs`; bots in `game/sim/Evolve.Core/Bots`; reports in `docs/balance`.
- **Known gaps:** `ShopOddsModel` doesn't model shop steering (`game/sim/Evolve.Core/Simulation/OfferSteer.cs`). The probe that measured useful cards per shop and money left isn't in the repo; a copy is in `(a local folder)`. Consider making it a runner command.
- **Likely needs (confirm against the code):**
  - the value of one item on a given build: same seeds, with and without it
  - pick rate and win rate per item; stacking and pair outliers
  - money left per wave
  - whether bots buy items sensibly, and dash and aim by hand enough to value the items that depend on it
  - trying candidate items without adding them to the shipped pack
- Cover 1, 2, 3 and 4 players.

## Part 2: design the items with the user
Settle the direction and the list, and set the numbers from measurements. Kept items get specs (`docs/templates/spec-item.md`) in `docs/design/content/items/` and rows in `docs/design/interactions.md`. Nothing goes into the live content pack until the user approves it.

## Done when
- The expansion is built, tested and documented in `game/README.md`.
- A dated report in `docs/balance` gives measured values for the candidates.
- The user has chosen the list, and kept items have specs at Proposed.

## Constraints
- No paid weapon tier-ups (Q-183). Items are permanent (Q-079).
- Simulator work must not change `game/tools/golden-hash.txt`; if it does, find out why.
- Checks: `pwsh game/tools/check.ps1 -Skip export,export-linux`.
- Commit only your own files. Don't push or merge unless the user says so.
- The user is often on a phone: keep messages short, with questions in the message text. Next free question ID: Q-186.
