# Art review app

Look at every asset of the `assetgen review` rounds on a phone, mark accept / revise / reject and add notes. Standard-library Python on `127.0.0.1`, put on the tailnet by `tailscale serve`.

```powershell
uv run --frozen --project tools/assetgen python tools/art-review/render_large.py   # pictures from the game engine; after each new `review sheet` (~2 min)
tools/art-review/start.ps1                                                         # detached; http://127.0.0.1:8768
tailscale serve --bg --https=8448 http://127.0.0.1:8768                            # once: https://<machine>.<tailnet>.ts.net:8448, tailnet only
tools/art-review/stop.ps1                                                          # stop the server
tailscale serve --https=8448 off                                                   # remove the tailnet address
```

It doesn't come back after a reboot: run `start.ps1` again (the `serve` entry does persist).

- **Rounds** are found in `art-src/review/gen/*/manifest.json`. An asset needs a verdict if it has a pending waiver or a failing lint; the others are optional.
- **Suggestions** come from `data/suggestions.json`, per round folder. A round with no entry gets none, and no "accept the rest". `"askAll": true` asks for a verdict on every asset, also those with nothing to sign (reworked models). `data/lints.json` puts lint messages in plain words.
- **Saved** in `art-src/review/feedback/` (not gitignored): `verdicts.json` (latest) and `log.jsonl` (every change). A change that fails to save stays on the phone and is retried.
- **Finishing** a round writes `reply-<round folder>.txt` there; reopening deletes it. The app never records anything itself. To record, from `tools/assetgen`:

```powershell
uv run assetgen review record <round folder> --reply-file ../../art-src/review/feedback/reply-<round folder>.txt --dry-run
```

  Add `--partial` if the file's header says so. A note becomes one line (new lines turn into ` / `, `;` into `,`); the original is in `verdicts.json`.
- **Shared waivers** (`imp_*/value` covers 16 assets) are accepted or rejected only if every asset they cover got that verdict; otherwise the reply says `revise`, so they stay pending.

Tests (a temp folder, never the real verdicts): `uv run --frozen --project tools/assetgen python -m pytest tools/art-review/tests`
