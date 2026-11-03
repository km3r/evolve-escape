---
name: design-review
description: Run a multi-discipline review of a design doc, content spec or proposal. Sends it to the relevant specialist agents in parallel, then has the game-director merge their feedback into one verdict. Use when a doc is ready for review, before moving a doc to Proposed, or when the user asks "review this", "is this design good", "poke holes in this".
---

# Design review

Input: the path to a doc (or pasted text). If none is given, ask which doc.

## 1. Pick reviewers
Read the doc and its `Owner:`. Always include `game-director` (for synthesis) and `qa-lead` (testability). Add others based on what the doc touches:

| Doc touches | Add |
|---|---|
| stats, upgrades, items, economy, tags | `systems-designer`, `balance-analyst` |
| weapons, enemies, aiming, controls | `combat-designer` |
| arenas, hazards, bosses, run structure | `level-boss-designer` |
| wave pacing, scaling, tiers, co-op counts | `difficulty-designer` |
| any screen, HUD, shop, menus | `ui-ux-designer` |
| visuals, VFX, readability | `art-director` |
| sound cues, music | `audio-designer` |
| feasibility, performance, data format | `tech-architect` |

Skip the doc's own owner as a reviewer, unless the user asks for a self-check. Usually 3–5 reviewers plus the director is right; more adds noise.

## 2. Fan out in parallel
Launch each reviewer with the Agent tool in a single message. The prompt for each:

> Review `<path>` from your discipline's point of view. Read CLAUDE.md, docs/vision.md and any docs you need. Do not edit the doc. Return: (1) blocking issues, (2) non-blocking suggestions, (3) questions for the user, (4) any interaction or edge case the doc misses. Max ~300 words. Cite sections.

## 3. Synthesize
Give all reviewer outputs to `game-director` and ask for: a verdict (**Approve to Proposed / Revise / Rethink**), deduplicated blocking issues with owners, suggestions, disagreements between reviewers (shown, not hidden), and questions for the user.

## 4. Record
- Append a dated summary under the doc's `## Review notes` section (create the section if missing). Do not change the doc body; that is the owner's job.
- Turn each question for the user into a proposed entry in `docs/open-questions.md`, via `game-director`, using the next free Q-### ID.
- Show the user the verdict, the blocking issues, and the questions. Keep it short. Offer to have the owner revise the doc.
