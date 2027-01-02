# Content review page

Rate and decide on every weapon, fusion, item, serum, implant and character, from a phone or the PC (0.2 Issues 11 to 14). Each card shows the picture, the job, the numbers, pieces that might do the same job, and the scenario that plays it. Standard-library Python on `127.0.0.1`.

```powershell
python tools/content-review/render_pictures.py                     # once, and after new models: pictures from the game engine (without them the page shows glyphs)
tools/content-review/start.ps1                                     # detached; http://127.0.0.1:8769
tailscale serve --bg --https=8450 http://127.0.0.1:8769            # once, to open it on a phone: https://<machine>.<tailnet>.ts.net:8450, tailnet only
tools/content-review/stop.ps1
```

After a reboot run `start.ps1` again.

## How a review goes
1. In the game: **SCENARIOS**, then LB / RB to *Weapons*, *Fusions*, *Items*, *Serums and implants*, *Characters* or *Play styles*. One wave per station; after each, a card asks for a feel rating from 1 to 5 (`?` = couldn't tell).
2. The ratings show on the page the next time you open it or return to it. You can also rate there.
3. Give the verdict (keep, fix, replace, cut) and a reason on the page.

## What is stored
In `docs/playtests/content-review/` (tracked): `ratings.json` is the current state, `log.jsonl` every change.

- **Every rating and verdict keeps** the game version, the content fingerprint, and a fingerprint of the piece itself (its numbers and effects, not its notes). If the piece changes later, the page says the rating was given before that.
- **Ratings from the game** are copied from the playtest sessions in the game's user folder (`--sessions` for another place), so they outlive those folders. Ratings given while numbers were tuned are marked.
- A second tap on the page corrects the page's own rating for the same version and piece. Ratings from the game stay.

## Where things come from
| On the card | Source |
|---|---|
| Numbers, text | the content files, read again when they change |
| Job of a weapon or fusion | `data/jobs.json` |
| Styles | `data/play-styles.json`, also the source of `docs/design/play-style-map.md` (`play_map.py`) |
| Might do the same job | shared tags, stats, triggers and effects (60% or more). A hint, not a measurement |
| Measured value, measured duplicates | `docs/balance/piece-measures.json`, rewritten with `docs/balance/tools/bots-v2/piece_measures.py`. Percent tougher enemies with one more copy; for a character, percent of bot runs won alone. Melee and team pieces carry a warning: bots undersell them |

`piece-measures.json`: `{"version", "content", "report", "pieces": {"<id>": {"value": {"hard": n, "a1": n, "a3": n}, "duplicates": ["<id>"], "note": "…"}}}`. Every field of a piece is optional.

**A new piece needs** a station in `game/content/base/presentation/playtest-review.json`, a place in `data/play-styles.json` and, for a weapon, a line in `data/jobs.json`. Tests fail without them.

Tests (temp folders, never the real ratings): `uv run --frozen --project tools/assetgen python -m pytest tools/content-review/tests`
