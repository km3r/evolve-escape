# Frozen fixture packs

`m6/` is a frozen copy of the Biome 1 content as of the `playtest-m6` build (N1 Issue 3, 2026-11-24): `manifest.json` + `base/`.
The golden suite (`evolve-runner goldens`, `game/fixtures/m6/goldens.json`) runs on it, so tuning the live `game/content/` never changes a golden.

- **Don't edit it for balance or content.** Edit `game/content/` instead.
- **Pure refactors keep every golden.** If a refactor breaks one, it isn't pure.
- **A deliberate sim change** re-records them: `evolve-runner goldens --update --note "why"`, plus a note in the issue.
- **A content format change** (a new required field or registry) has to be applied to this copy too, in the same change, so it still loads. Then re-run `goldens` (not `--update`): the hashes should stay the same.
