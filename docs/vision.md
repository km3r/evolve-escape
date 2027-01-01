# Vision

Status: Draft · Owner: game-director · Last updated: 2027-01-01

## Pitch
A couch co-op arena roguelite for 1–4 players. **You're escaped test subjects fighting out of a research facility**, injecting stolen serums and bolting on implants as you go. You survive short, frantic waves, then spend what you earned building a character that's half stats and half skill: some weapons fire on their own, and others you aim yourself with the right stick. Each run moves through arenas that fight back and ends at bosses that need the whole team.

## Starting point: Brotato
What we keep from it:
- Short waves (mostly under a minute and a half) with a shop after every one. Runs are quick, and "one more run" pull is strong.
- Auto-firing weapons that let you focus on positioning.
- Many weapons at once, with stats and items stacking into builds that have a clear identity.
- Many characters, each with rules that change how a run plays.

Note: Brotato already has local co-op (added in 2024), so co-op alone is **not** a differentiator. What sets us apart is the three points below.

## What makes us different
1. **Second-stick aiming.** Some weapons are aimed by hand (right stick, or the cursor on mouse and keyboard). The split between auto and aimed is a build decision *and* a decision about where each player spends attention. One player can run a full-auto "chill" build next to a friend playing a precision aimed build.
2. **Mutations + weapon fusion.** Level-ups inject serums and install passive implants (up to four, each a visible kit piece of its strain), and each mutation changes every weapon sharing its tag. In the shop, specific weapon pairs fuse into an Evolved weapon that usually keeps both parents' tags, so it catches more of your mutations. Character growth and weapon growth feed each other. See `design/progression.md`.
3. **Levels and bosses with more depth.** Waves have mixed objectives (survive, purge, hunt, hold, lockdown, escape), players vote at branching choice points, and each biome has a mini-boss and a biome boss that change the arena, use co-op mechanics and have learnable patterns.

## Pillars (priority order, used to break ties)
*Proposed. The user should confirm, reword or reorder them.*

1. **Chaos you can read.** Four players, hundreds of enemies, and it's always clear what's about to hurt you and where you are.
2. **Your hands, your build.** Builds express both strategy (what you buy) and skill (what you aim). Neither is a trap.
3. **Every shop is a real choice.** No obvious picks; synergies you can see coming; builds you'd give a name.
4. **Arenas and bosses fight back.** Levels and bosses are part of the challenge, not just background, yet still readable at a glance.
5. **Easy to start, quick to restart.** Pick up a controller and join in seconds. Runs are short, and losing feels like "again!".

## Non-goals (proposed)
- ~~Online netcode at launch~~ Open: a netcode test in 0.3 decides whether online play is in 1.0 (Q-256). No Steam Remote Play Together, because there is no Steam release.
- PvP.
- Narrative-heavy campaigns.
- Large procedural level generation: arenas are hand-made, and variety comes from wave and modifier combinations.
- Split-screen: one shared camera with a hard wall at max zoom-out; nobody leaves the frame (Q-059).

## Target audience (assumption)
Friends and couples who play couch co-op, fans of Brotato and Vampire Survivors who want more skill expression, and twin-stick shooter fans who want deeper builds.

## Setting and tone (decided 2026-11-03)
Sci-fi lab escape. Three biomes from the cells to the core (Containment, Overgrown Labs, Core: placeholder names). Enemies are security forces and failed experiments; weapons are stolen guns, lab tools, bio-weapons and tech. Tone: action with dark humor. **Story is light** (Q-041): intro text, character bios, environmental storytelling (logs, posters, signage) and boss intros; no cutscenes.

## Ambition (decided 2026-11-03)
A **passion / learning project**: make the game we want to play. It gets a **free full release on itch.io and GitHub** after an open beta (Q-247). Scope can grow, but the build order should still deliver a playable core early.

## Platforms and look (decided 2026-11-03)
- Windows and Linux PCs and handhelds (Steam Deck included), free on itch.io and GitHub (Q-247). Consoles maybe later (Q-002).
- 1–4 local players on one shared screen; the player count is locked at run start (Q-003, Q-053).
- Low-poly 3D with a top-down camera (Q-004).
- Runs of about 35 minutes: 3 biomes of 6 waves, each with a mini-boss and a biome boss (Q-009, Q-050).
- **Endless** in 1.0: keep going after the final boss (Q-257).

## Production note (decided 2026-11-03)
Assets are **mostly AI-generated** (Q-058), held together by a style guide, with a license/provenance ledger and an AI-content disclosure on the itch page. Art scope: one implant kit piece per strain per body slot (~32) and unique Evolved weapon models (~35–45) (Q-057).

## Review notes

### 2026-11-03 whole-design review: **Revise** (full report: `docs/reviews/2026-11-03-whole-design.md`)
- Direction holds. Run length may change from ~30 to ~35 min (Q-050).
- **Revision 2026-11-03:** resolved run length ~35 min (Q-050), run-start player lock (Q-053), mouse/keyboard aiming (Q-056), passive implants as strain kit pieces (Q-055, Q-057), AI-heavy asset sourcing (Q-058), hard camera wall (Q-059); pillars unchanged; still open: pillars await user confirmation.
- **2026-11-17 (build-legibility session, Q-141 decided (a)):** each base weapon gets **2 fusion partners** at launch, so recipes ≈ base weapons: **~30 Evolved** with Q-049's ~30 base weapons (up to ~40 if the base pool grows; TBD in `progression.md` Content math), not ~35–45. The art-scope line's Evolved count changes. Owner to update the body.
