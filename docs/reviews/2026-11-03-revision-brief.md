# Revision brief: after the 2026-11-03 whole-design review

Each owner revises **only their own docs** (ownership table in `CLAUDE.md`) to apply:
1. The user's decisions **Q-050 to Q-059** (`docs/open-questions.md`, Decided table).
2. The **type-a fixes**, **quick doc fixes** and **owner calls** in `docs/reviews/2026-11-03-whole-design.md`.
3. The items under the 2026-11-03 block in your docs' `## Review notes`.

## Rules
- Don't reopen decided items. If something needs a user decision, don't decide it: list it in your final report.
- Propose concrete rules and numbers where the review found gaps; mark numbers `(proposal)` or `(tune)`.
- Problems in another owner's doc: list them in your report; don't edit their file.
- Under each doc's 2026-11-03 review block, add one line: `**Revision 2026-11-03:** resolved …; still open: …`.
- Keep docs short (tables, bullets). Update `Last updated`. Status stays `Draft`.

## Shared vocabulary (use exactly these)
**Tag namespaces** (closed list; anything else is invalid and gets registered in `interactions.md` first):

| Namespace | Values | Notes |
|---|---|---|
| `mode:` | `auto`, `aimed`, `hybrid` | A `hybrid` weapon counts as **both** `mode:auto` and `mode:aimed` for mutations, at **half strength** for each (proposal; balance to confirm) |
| `family:` | `firearm`, `melee`, `bio`, `tech` | **Weapon family** (sets the family damage stat). An Evolved weapon with two families uses the **higher** family stat, never both (no double-dip) |
| `delivery:` | `projectile`, `beam`, `area`, `strike`, `summon`, `deployable` | How it hits. `strike` = close-range hit (replaces the old delivery meaning of `melee`) |
| `element:` | `thermal`, `cryo`, `shock`, `toxic` | Max one per weapon; two only on Evolved weapons whose recipe keeps both |
| `trigger:` | `on-hit`, `on-kill`, `on-death`, `on-wave-start`, `on-wave-end`, `on-dash`, `on-reaction` | |
| `effect:` | `status`, `aura`, `support`, `proximity`, `reaction`, `economy`, `bridge`, `pierce` | `pierce` replaces the unregistered tag |
| `mutation:` | `serum`, `implant` | |
| `slot:` | `head`, `arms`, `torso`, `legs` | implant body slot |
| `strain:` | `cryo`, `pyro`, `neural`, `myo`, `hive`, `cardio`, `toxin`, `volt` | **Mutation families are renamed "strains"** to stop clashing with weapon families |
| `tier:` | `1`–`4`, `evolved` | `evolved` is canonical; drop the `fused` alias |
| `enemy:` | `elite`, `boss` | |

## Terms
- **Out** = 0 HP only. Escape waves end when "everyone **exits**".
- **Strain** = a mutation family (set bonuses at 2 and 3).
- **Evolved weapon** = a fusion result (not "fused weapon").

## Cross-cutting rules everyone writes against
- **Cascade safety** (systems owns the rule): every follow-up effect (procs, reactions, chains, on-death spreads, set-bonus spreads) goes through a **deferred event queue**, counts toward a **depth limit of 3**, and the sim processes at most a fixed **budget of follow-up events per tick** (proposal: 2,000), carrying the rest over.
- **Status rules** (systems owns): one status slot per element per enemy; reapplying refreshes duration and adds a stack up to a cap; a reaction **consumes** both statuses; per-target **reaction cooldown per reaction type** (proposal: 0.5 s), shared across all players so cross-player combos still work.
- **Kill credit:** the player whose hit (or reaction trigger) dealt the killing damage; DoT and lingering patches credit the player who applied them, even if that player is out.
- **Summon cap:** max 6 drones/summons per player (proposal); extra spawns refresh the oldest.
- **Bosses:** resist flags for freeze, stun, Shatter and Overload (reduced duration or damage instead of full effect).
- **Telegraphs:** Normal ≈ 30 frames; **absolute floor 24 frames** that no difficulty or ascension can break.
- **Aim math:** aimed fallback penalty becomes **≈ −55%** (proposal) so aiming beats idling even at low skill; balance confirms.
- **Controls (Q-055):** LT dash · RT focus/fire · LB interact · RB reserved; revive = stand on the marker.
