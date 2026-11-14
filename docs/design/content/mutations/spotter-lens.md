# Mutation: Spotter Lens

Status: Approved (user, 2026-11-14) · Owner: systems-designer · Last updated: 2026-11-14

| Field | Value |
|---|---|
| Kind / strain / slot | implant · `strain:neural` · `slot:head` |
| Tags | `mutation:implant` `strain:neural` `slot:head` `trigger:on-hit` `effect:status` |
| Exclusive | **Sightline only** (`exclusiveTo: character/sightline`); available when Sightline is unlocked |
| Card text | Hand-aimed hits: +15% crit chance and +35% crit damage. Hand-aimed crits mark the target: it takes more damage from everyone. One mark at a time. |

## Why
Turns Sightline's crits into a team call-out ("hit that one"): a co-op verb from the most selfish character, and a solo payoff on bosses.

## Rules
- Modifiers (filter `mode:aimed`, `when: aimed`): `stat/crit-chance` **+15%**, `stat/crit-multiplier` **+0.35** (additive to the 1.5 base).
- Effect: `trigger:on-hit`, `if: { aimed: true, crit: true }` → `verb/apply-status` **`status/mark`** (the registered mark: same value and duration as Flare Pistol's, `statuses.json`). No new status.
- **Hand-aimed (G16):** the modifiers and the mark read the **same** flag, the hit's origin flag (`interactions.md` §13.2), so they never disagree on one hit.
- **Hybrids (G17):** every hand-aimed crit of a `mode:hybrid` weapon marks (this spec's hybrid value; no alternation). The modifiers are numeric, so half strength (§5.3).
- Only the weapon's **own** hand-aimed hits qualify: Hydra Gland extra shots, Ricochet bounces, chain jumps and reactions never mark (follow-ups or "no unique effects").
- Recursion: applying a status deals no damage and fires no `on-hit`, so it can't chain (§3).

**One Lens mark at a time (G18).** Param name: **`maxActiveTargets`** 1 (Flare Pistol's name; used for Cryoflare Beacon too), keyed per owner + mutation.
| Case | Rule |
|---|---|
| Target already has a **stronger** mark | the Lens mark doesn't land; it doesn't count, and your previous Lens mark stays |
| Target has an **equal** mark (any owner) | refresh its duration; it becomes your Lens mark (the previous one ends) |
| Re-crit on your current Lens target | refresh |
| Several qualifying crits in one tick (Railgun pierce) | the **last** in hit order holds the mark; earlier ones from that tick end |
| Non-enemy targets (vents, terminals, other `target-kinds`), anything in `state/immune` (§11.8) | never marked. Hunt targets (normal elites) and bosses are |
| Implant replaced, holder out or downed | the current mark runs to expiry; no new ones |

| Value | Range → balance |
|---|---|
| Crit | +15% (balance lever (a)) |
| Crit multiplier | +0.25–0.5 (proposal +0.35) |
| Mark | registry `status/mark` (unchanged) |

Watch (balance): lever (a) reaches ≈ +14% at median skill, still under the +25–40% implant bar. The hand-aim gate is the identity, so the sim decides; if it stays under, next lever is (b) "any hand-aimed hit marks, 30–60 f cooldown" (overlaps Flare Pistol's verb, so only if needed).

## Interactions
| With | How | Guard |
|---|---|---|
| Flare Pistol mark (any player) | same status: strongest only per enemy | §5.5 |
| Cryo-line 3 Brittle | different instance types sum in the vulnerability pool | +60% cap |
| Railgun pierce | each pierced enemy is a root hit and may crit | one Lens mark at a time |
| Targeting Eye | both Head implants: can't hold both | slot |
| Bosses | marks apply (no resist flag) | pool cap, strongest only |

## Worst combo
Sightline at high crit marking every boss window while allies stack Brittle: bounded by strongest-only marks and the +60% pool cap; the mark gives no extra damage of its own.

## Co-op
| Players | Notes |
|---|---|
| 1 | +15% crit, +0.35 crit damage, and a mark that helps your own autos and later shots |
| 2–4 | The mark buffs everyone on that target; one marked enemy per Sightline |

## Review notes

**Revision 2026-11-14 (balance + QA notes), systems-designer:** balance lever (a) adopted: crit +15% and crit multiplier +0.35 (0.25–0.5); lever (b) kept as the fallback. **G16 answered** (one origin flag for modifier and mark). **G17 answered** (every hand-aimed hybrid crit marks). **G18 answered** (edge table; param `maxActiveTargets`).

### 2026-11-14 balance-analyst (`/new-content` step 4, desk check): **Below the implant bar**
Model: crit gain on the hand-aimed share + mark (+20%, 4 s) uptime = 1 − e^(−hand crits/s × 4); Railgun 1/s; skill as in the Sightline note. Seed 20261114.
| Values | Novice | Median | High |
|---|---|---|---|
| Proposed (+10%, L0) | +2% | **+7%** | +16% |
| Late (crit 45% before Lens) | +4% | +11% | +21% |
| +15% crit and +0.25 `stat/crit-multiplier` (hand-aimed) | +5% | +14% | +28% |
Bar: +25–40% (§3.1a). The co-op mark adds about +5% to the team on one target at median, and it's redundant with a Flare Pistol ally (strongest only). This is the hand-aim gate again (2026-11-13 F5). Levers: (a) number: crit **+15%** and crit multiplier **+0.25–0.5** hand-aimed (existing stat, same filter); (b) design (systems-designer): **any** hand-aimed hit marks, with a 30–60 f cooldown, the way Cryo-Lattice was fixed. That gives median ≈ +15% and, with (a), ≈ +21%, but it overlaps Flare Pistol's verb. Bounds hold either way: strongest only, one Lens mark, +60% pool.
Confirm: Head-slot pick share vs Targeting Eye on Sightline (expect 30–60%); mark uptime on bosses.

### 2026-11-14 qa-lead (new-content QA check; cases TP-m4-55 to 89 in `docs/qa/test-plans/m4-meta-difficulty.md`)
- **G18** `maxActive` edges undefined: a Lens crit on a target that already holds an equal or stronger mark (does it count as the active Lens mark and end the previous one? refresh?); a re-crit on the same target; several crits in one Railgun pierce; marks on vents, terminals, Hunt targets, the Lockdown core and immune bosses (§11.8); the mark after a replace or the holder going out. Proposal: counts only if it lands (equal refreshes); same target = refresh; pierce = last qualifying hit in hit order; enemies only, none while immune; existing mark runs to expiry. Field name: `maxActive` here, `maxActiveTargets` in Flare Pistol; pick one.
- **G16** The crit bonus (`when: aimed`, owner state as built) and the mark (`if: aimed`, hit flag) can disagree on one hit; they must read the same thing.
- **G17** Hybrids: §5.3 makes a non-numeric effect fire on every other eligible event unless this spec gives a hybrid value. Proposal: every hand-aimed crit.
- Cases 72, 76–79, E26–E28.

### 2026-11-14 main session (M4 Issue 12 built)
Interpretations (no spec text changed):
- `verb/apply-status` takes `maxActiveTargets` (0 = no limit). Key = owner + the effect; a landed application moves the instance (the oldest target past N loses the status at once). An equal mark refreshed by this key **becomes this key's** and leaves any other key's list, so another player's later move never ends it. Not landing (vent, terminal, `state/immune`, gone) changes nothing.
- Only the weapon's own hit applies: events with depth > 0 (bounces, chain jumps, follow-ups) and extra shot copies are skipped; none while the holder is out. Pierce: hits resolve in order, so the last qualifying one holds the mark.
- Flare Pistol and Cryoflare Beacon don't use the field yet (adding it would change their behaviour and the hashes); TBD with combat-designer.
