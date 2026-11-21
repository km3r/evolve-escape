# 0005: Binary asset storage (Git vs Git LFS)

Status: Proposed · Owner: tech-architect · Date: 2026-11-20 · Last updated: 2026-11-20 · Decided: — · Supersedes: — · Superseded by: —

## Context
- The next phase multiplies the art and adds audio. Targets:
  - ~20 characters (6 today) and ~60 weapons (22 today);
  - ~30–40 enemies (12 today) and 6 bosses (2 today);
  - 3 arena kits (1 today), plus music and SFX (greybox tones today).
- AI generation (`tools/assetgen`) re-generates assets often, so each asset gets several committed versions.
- Whatever is committed stays in history for good, so the storage choice is effectively irreversible.
- `.gitattributes` already says "consider Git LFS once real art and audio arrive".
- Agents work in many local worktrees, and the remote is a private GitHub repo.

## Options
1. **A. Plain Git** for everything (status quo).
2. **B. Git LFS now** for `*.glb`, `*.png`, `*.jpg`, `*.ogg` and `*.wav` under `game/client/` and `art-src/`, from this point on. No history rewrite.
3. **C. Git LFS with a history rewrite** (`git lfs migrate import`) of the existing binaries.
4. **D. Plain Git with tripwires:**
   - Never commit masters: no WAV/FLAC music, no `.blend` files, and raw generations stay in the gitignored `gen/`.
   - A size lint in the check script: fail on any file over 10 MB.
   - Switch to B, still without a rewrite, when the `.git` pack passes 1 GiB or the first file over 10 MB is needed.

## Criteria and scores (1–5)
| Criterion | Weight | A | B | C | D |
|---|---|---|---|---|---|
| Agent-friendliness (worktrees, clean clones, tools just work) | 3 | 5 | 4: needs `git lfs`; the hooks must be installed | 3: every worktree and branch must be rebased | 5 |
| Scales to full scope | 2 | 2 | 5 | 5 | 4: with a planned exit |
| Cost | 2 | 5 | 4: free tier | 4 | 5 |
| Risk and reversibility | 2 | 3 | 4 | 2: rewrites shared history | 4 |
| Effort | 1 | 5 | 4 | 2 | 4 |
| **Weighted total (max 50)** | | **42** | **40** | **31** | **45** |

## Facts (with sources, checked 2026-11-20)
**This repo:**
- 67 `.glb`, 58 `.jpg` and 42 `.png` files are tracked. The largest file is 1.7 MB (`chr_sightline.glb`).
- Art history is 239 blob versions, 51 MiB uncompressed. All blobs together are 129 MiB, and the pack is 49 MiB (`git cat-file`, `git count-objects`).
- `git-lfs` 3.6.1 is installed.
- Projection (assumption): 5–7× the assets, plus audio and the same regeneration churn, gives roughly 0.5–1 GiB of history.

**GitHub:**
- Files over 100 MB are blocked, pushes are limited to 2 GB, and the `.git` folder should stay under about 10 GB ([repository limits](https://docs.github.com/en/repositories/creating-and-managing-repositories/repository-limits)).
- Git LFS on Free and Pro plans includes 10 GiB of storage and 10 GiB of bandwidth per month; Team includes 250 GiB of each. Overage is metered ([Git LFS billing](https://docs.github.com/en/billing/concepts/product-billing/git-lfs)).

## Recommendation
**D**, confidence **medium**. Plain Git stays comfortable at the projected size, and LFS adds friction for agents (hooks, smudge, bandwidth) before it pays off. The tripwire turns the switch into a planned step instead of an emergency.

What would change it:
- music masters or video have to live in the repo;
- the projection proves wrong (after Biome 2 art, the pack is over 400 MiB); or
- a second human collaborator clones from scratch often.

Any of these means switching to B.

## Validation spike
None needed. Add the size lint to the local check script, and log the pack size in `performance-baselines.md` at each milestone.

## Consequences
- Audio masters live outside the repo, and only shipping `.ogg` files are committed.
- If B happens later, the files committed before it stay in plain history. That is acceptable at under 1 GiB.

## Decision
**2026-11-21, user: C** (Git LFS with a history rewrite), over the recommended D. tech-architect revises this ADR to C (Status stays Proposed until the user approves the revision). It runs first in N1, rewriting every local branch at once; the force-push waits for the user (N1 Issue 28).

## Review notes
- **2026-11-20 game-director:** queued for the user as **Q-173** (not blocking). art-director's next-phase notes lean towards LFS "before ~300 assets", so the disagreement is kept visible in the question. `docs/plan/next-phase-roadmap.md` puts the size lint in N1's `check.ps1` and a re-check at the end of **N3 Biome 2**. That is this ADR's own "> 400 MiB after Biome 2" trigger, and it lands at about art's ~300-asset mark. Music masters stay outside the repo whatever Q-171 decides about the music source.
