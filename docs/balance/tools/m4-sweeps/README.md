# M4 Issue 10 sweeps (2026-11-14)

Owner: balance-analyst. Git Bash + Python 3 (stdlib only). Build the runner first: `dotnet build game/tools/Evolve.Runner -c Release`.
Report: `docs/balance/2026-11-14-m4-balance-pass.md`.

| Script | What |
|---|---|
| `variant.py <name> '<json>'` | copy of `game/content` with difficulty fields (`{"hard": {...}}`; `budgetMultiplier` also sets xp/currency per kill = 1/x) or any file field (`{"files": {"characters/triage.json": {"modifiers.0.value": 0}}}`) patched. Written to `$VARIANTS_ROOT` (default: temp dir) |
| `sweep.sh <content> <out> <seeds> difficulty:profile[:character] ...` | `economy` on `run/biome-1`, 1P, god off, in parallel; one CSV + MD per combo |
| `boss.sh <content> <out> <seeds> difficulty:profile ...` | the Warden and Lockdown AI playtest scenarios (their console lines) per combo |
| `csweep.sh <content> <out> <seeds> <players> <difficulty> <profile> <characters...>` | characters at 1P/2P |
| `an.py <csv...>` | pass rate, slots ended, reach per slot, deaths per slot, per-slot clear median/p90 and HP lost vs the `difficulty.md` bands (`D=0` = summary only) |
| `bo.py <csv...>` · `ch.py <csv...>` | boss scenario kill/withdraw/death and kill time · character table (W1 wipe, income, level) |
| `rs.py <csv...>` | research per run (meta.json formula, ‰ half up, flat floor), time model, Monte Carlo runs-to-unlock (seed 20261114) |
| `sl.cfg` | pack-harness config for Sightline / Spotter Lens (`docs/balance/tools/pack-harness`) |
