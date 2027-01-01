# Balance tools

- `shop_odds_model.py` is retired (N1 Issue 14). The Q-140 offer-odds model is now C# in `game/sim/Evolve.Core/Balance/ShopOddsModel.cs`: `evolve-runner odds` (the slice pool under today's content rules; `--pool`, `--seed`, `--trials`) and `evolve-runner odds --report 1117` (the 2026-11-17 report tables, identical to the Python output). The last Python version is in git history at `52dfc6f`.
- `bots-v2/ladder.sh` plays every ladder step for 1 to 4 players and three player levels in one process (`evolve-runner sweep`); `bots-v2/table.py <dir> --matrix` turns the folder into the ladder table. `taken.py` shows damage by source from `--telemetry` folders.
