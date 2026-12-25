# 0005: Binary asset storage (Git LFS with a history rewrite)

Status: Accepted (user approved the write-up 2026-12-11) · Owner: tech-architect · Date: 2026-11-20 · Last updated: 2026-12-11 · Decided: 2026-11-21 (user, option C) · Supersedes: — · Superseded by: —

> Revised 2026-11-24 to match the user's choice (Q-173 (c)). The migration is done and pushed. The status stayed Proposed until the user approves this write-up.

## Context
- The next phase multiplies the art and adds audio: ~20 characters (6 today), ~60 weapons (22), ~30–40 enemies (12), 6 bosses (2) and 3 arena kits (1), plus music and SFX.
- AI generation (`tools/assetgen`) regenerates assets often, so each asset gets several committed versions.
- Whatever is committed stays in history for good, so the storage choice is effectively irreversible.
- Agents work in many local worktrees. The remote is a private GitHub repo.

## Decision
**C: Git LFS, with the existing binaries migrated by a history rewrite.** On 2026-11-21 the user chose C over the recommended D (plain Git with a size tripwire). The reasons: new art goes straight into LFS, and history never mixes plain and LFS versions of the same file.

### What goes where
| Where | What | Rule |
|---|---|---|
| **Git LFS** | `*.glb`, `*.png`, `*.jpg`, `*.jpeg`, `*.psd`, `*.fbx`, `*.ogg`, `*.wav`, `*.mp3` | Matched by the `filter=lfs diff=lfs merge=lfs -text` lines in `.gitattributes`. A new binary type gets its line there first, in the same commit as the first file of that type |
| **Plain Git** | Fonts (`*.ttf`, `*.otf`: few, small and rarely changed) and all text: JSON, `.tscn`, `.tres`, `.gdshader`, `.cs`, Markdown, `.import` | Text must diff and merge, so it never goes to LFS |
| **Outside the repo** | Masters: `.blend` files, music and SFX masters (WAV/FLAC sessions), raw generations | Raw generations stay in the gitignored `gen/`. Masters live in a backed-up folder outside the repo (TBD: art-director and audio-designer name it). Only shipping assets are committed (`.glb`, `.ogg`, textures) |

### Tripwires and watch
- **File-size lint:** any tracked file over **10 MB** fails `game/tools/check.ps1` (N1 Issue 3). It catches a master or a video committed by mistake. LFS doesn't make big files free: they still count against the quota and every clone downloads them.
- **GitHub LFS quota** (Free plan: 10 GiB storage + 10 GiB bandwidth per month). Storage counts **every version ever pushed**, not just the files at the branch tip.
  - Baseline: the first push (2026-11-22) uploaded **212 objects, ~66 MB**. A checkout of the tip downloads ~27 MB.
  - At each milestone, log the storage used and the month's bandwidth in `docs/tech/performance-baselines.md` (from GitHub › Settings › Billing › Usage).
  - Act at **50%** of either quota (5 GiB). First prune regeneration churn (commit only accepted versions). If that isn't enough, a paid plan or budget becomes an open question for the user.
  - If a quota runs out with no payment method on file: bandwidth overage stops LFS downloads until next month, and storage overage blocks new LFS pushes. With a $0 budget, LFS is blocked for the rest of the month.
- **Re-check at the end of N3** (once the Biome 2 art is in): LFS storage used, the `.git` pack size and the clone time.

### Agents and worktrees
- Once per machine: `git lfs install` (documented in `game/README.md`). The repo's hooks then push LFS objects automatically.
- All worktrees share one LFS store, `<repo>/.git/lfs/objects` (checked with `git lfs env`). `git worktree add` therefore downloads nothing new and needs no extra step.
- **A 130-byte `.glb` (or a PNG that won't open) is an LFS pointer file**, which means LFS wasn't installed when it was checked out. Run `git lfs install`, then `git lfs pull`.
- Godot imports the real files. A pointer file fails the import with a parse error; it doesn't silently show a grey model.
- Don't `git add` a new binary type before its `.gitattributes` line exists. After the commit, `git lfs ls-files` should list the file.

## Migration record (N1 Issue 28)
| Step | Fact |
|---|---|
| Backup | A mirror of the pre-rewrite repo at `~\Documents\code\evolve-backups\2026-11-21-pre-lfs\evolve-mirror.git`, with the old branch tips in `refs-before.txt` and the untracked `gen/` copied alongside |
| Rewrite (2026-11-21) | `git lfs migrate import --everything --include="*.glb,*.png,*.jpg,*.jpeg,*.psd,*.fbx,*.ogg,*.wav,*.mp3"`, run in a separate clone. Every branch kept its commit count, authors, dates and messages. The only text change was `.gitattributes`. Each tip has 167 LFS files, `git lfs fsck` passed, and every binary is byte-identical to its original blob |
| Fresh-clone check | 907/907 sim tests, `validate`, golden hash unchanged (`92369EAB9068D758`), client build, Godot import, `--selftest`, Windows export, and a 4P screenshot that matches one from the old history |
| Force-push (2026-11-22) | With the user's go-ahead, `main` was replaced on `origin`. The pre-push hook uploaded 212 LFS objects (~66 MB) |
| Worktrees | The 18 merged worktrees and branches were removed first. The kept worktrees were moved onto the rewritten branches with `reset --mixed` |

**Reversal path:** `git lfs migrate export --everything --include=...` turns LFS files back into plain blobs. That is another history rewrite and another force-push. Restoring the backup mirror instead would lose everything committed after 2026-11-21.

## Options considered (2026-11-20)
| Option | Weighted score (max 50) | Note |
|---|---|---|
| A. Plain Git | 42 | No tripwire |
| B. LFS from now on, no rewrite | 40 | History mixes plain and LFS versions |
| **C. LFS + history rewrite** (chosen) | 31 | Scored low on rewrite risk and effort. Both were a one-time cost, now paid and verified |
| D. Plain Git + 10 MB tripwire, switch later | 45 | tech-architect's recommendation, medium confidence |

Weights: agent-friendliness ×3, scale ×2, cost ×2, risk ×2, effort ×1. The user's reason for C is a judgment, not a measurement: asset volume will grow, so pay the one-time rewrite cost now while the repo is small (49 MiB pack, largest file 1.7 MB), not later with more branches in flight.

## Facts (with sources, checked 2026-11-24)
- **Repo:** 67 `.glb`, 58 `.jpg` and 42 `.png` files tracked. The largest file is 1.76 MB (`chr_sightline.glb`). The local LFS store holds 212 objects, 63 MiB (`git ls-files`, `du`). `git-lfs` version 3.6.1.
- **GitHub LFS quotas:** Free and Pro include 10 GiB storage + 10 GiB bandwidth per month. Team and Enterprise Cloud include 250 GiB each. What happens on overage depends on the payment method and budget, as summarised above ([Git LFS billing](https://docs.github.com/en/billing/concepts/product-billing/git-lfs)).
- **GitHub repo limits:** files over 100 MB are blocked, and a push is limited to 2 GB ([repository limits](https://docs.github.com/en/repositories/creating-and-managing-repositories/repository-limits)).

## Consequences
- Every clone needs `git-lfs`. CI, once it exists, needs `lfs: true` on checkout, and those checkouts count against the bandwidth quota (assumption: a few CI clones a day at ~27 MB each is ~1 GiB/month).
- The asset pipeline must not commit rejected generations. Every committed version costs LFS storage for good, unless the history is rewritten again.
- For binaries, `git log -p` shows pointer changes, not content. Art review uses the review tool's contact sheets (N1 Issue 17), not diffs.

## Review notes
- **2026-11-20 game-director:** queued for the user as **Q-173** (not blocking). art-director's next-phase notes leaned towards LFS "before ~300 assets". The size lint goes into N1's `check.ps1`, with a re-check at the end of N3. Music masters stay outside the repo whatever Q-171 decides about the music source.
- **2026-11-21 user:** Q-173 decided **(c)**, over the recommended (a)/D. The migration runs first in N1, and the force-push waits for the user (Issue 28).
