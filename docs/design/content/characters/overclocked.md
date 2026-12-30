# Character: Overclocked

Status: Proposed · Owner: systems-designer · Last updated: 2026-12-30

## Pitch
A subject whose nervous system was pushed past spec: the longer you fire, the faster you fire, until your body forces a short vent.

## Identity
| Field | Value |
|---|---|
| Archetype | damage |
| Playstyle push | hybrid; rewards sustained fire and timing dashes to manage heat |
| Tags favored | attack-speed stat picks; offers weighted toward `strain:volt` and `strain:neural` (proposal) |
| Difficulty to play | medium |
| Unlock condition | available at start (Q-114, 2026-11-14; `content/meta/meta-unlocks.md` §2) |
| Mechanic plug-in | `mechanic/heat-gauge` (`ICharacterMechanic`, M1 Issue 19) |

## Starting kit
| Item | Value (ranges for balance-analyst) |
|---|---|
| Starting weapon | **Flare Pistol** (aimed, firearm, Thermal) `(proposal)`: the heat theme, and an aimed weapon shows the heat bonus most clearly |
| Max HP | **−6% to −10%** (−8% since 2026-12-30, Q-237; −12% before; the glass-cannon cost besides the vent) |
| Other stats | base |
| Weapon slots | 4 (base) |

## Unique rules: the heat gauge
1. **Firing builds heat (0–100%).** Each weapon adds heat **per attack cycle** (one cycle = one beat of its `attacksPerSecond`: a shot, a swing or spin, a lob, a mine placed, an aura pulse, a drone shot). Heat per cycle = `heatPerWeaponSecond ÷ base attacksPerSecond`, so **every weapon adds the same heat per second at its base rate**.
   - Range: `heatPerWeaponSecond` **2.5–4% per second**; 4 weapons firing ≈ 10–16%/s before bonuses.
   - **Fired cycles heat whatever they hit** (G06, `interactions.md` §5.11): shots (an aimed shot at nothing included: the player's choice), lobs, swings at a target, drone shots, mine placements.
   - **Continuous cycles heat only if they hit ≥ 1 enemy** (G06): a Bone Saw revolution or an aura pulse that hits nothing is not a cycle. So an idle saw ring or a coil with no one in range doesn't block the 60 f cool-down (rule 3).
   - **No heat from ticks or follow-ups:** DoT ticks, cloud/pool ticks, mine detonations, chain jumps, reactions and multi-target hits add nothing.
2. **Heat gives fire rate.** +attack speed, linear from **+0% at 0 heat** to **+40–60% at 90% heat**, flat from 90 to 100%. It goes into the additive attack-speed pool (not a "more" multiplier, `interactions.md` §2).
3. **Cooling.** After **60 frames** without a heat-adding cycle, heat decays at **15–25%/s**. **Each dash sheds 5–8% heat** `(proposal; was 10–20%, which allowed a permanent hover: balance batch check)`: the skill lever, paid for with your dash. Metric: time at ≥ 85% heat ≤ 50% of a wave. The shed never cancels a vent that is already latched (rule 4, G05).
4. **Vent at 100%** (self-disable rules, `combat-and-controls.md`):
   | Rule | Value |
   |---|---|
   | Warning | from **80% heat**: gauge flash + audio tick. The vent can't start until the warning has run **≥30 frames**; if heat hits 100% sooner, it holds at 100% until then |
   | Length | **36–45 frames** (proposal 42). **Capped at 45**: this replaces the "~0.8 s" (48 frames) in `characters.md` and Issue 19 |
   | Effect | all of this player's weapon cycles stop (incl. drone shots and aura pulses); −50% move speed. **Dash still works at full distance** (G07): the dash ignores the move-speed pool (`combat-and-controls.md` Dash), so the −50% never shortens it. Already-placed mines, clouds, pools and DoTs keep working |
   | Dash | the vent **latches** on the first tick heat reaches 100% (G05, `interactions.md` §5.11). Nothing cancels it after that: not the dash's heat shed, not decay, not heat dropping below 100% while it waits. It can't start during a dash; it starts on the first tick both the 30 f warning and any dash are over. So dashing at 100% delays a vent by at most one dash (10 f), never dodges it |
   | After | heat drops to **20–35%**; then heat **can't pass 90% for 300 frames** (the global self-disable lockout). This replaces "6 s" in `characters.md`: one number, owned by the lockout |
5. Heat resets to 0 at wave end; the gauge is hidden in the break.

## Growth
- Attack-speed picks feed the loop: more rate → more heat → more frequent vents (self-limiting).
- Fills and recipes as normal. The Flare Pistol + Cryo Mine Layer recipe (`progression.md` §4) is the natural Evolved target.
- **M2:** exclusive mutation **Discharge Coil** (Torso; the vent releases a 4 u shock pulse, new `trigger:on-self-disable`). Offers lean ×2 to `strain:volt` and `strain:neural`. No M2 mutation adds a dash charge or more dash heat shed (the hover watch item stays closed).

## Co-op role
| Players | Notes |
|---|---|
| 1 | Same rules; the vent is the solo risk window, so the 30-frame warning must read at solo zoom |
| 2–4 | The vent is when allies cover; pairs well with Bulwark. No ally effects |
| 2+ Overclocked | Each gauge is per player. Audio ask: the warning tick differs per player slot (pitch/pan), so 4 ticks at once stay attributable (audio-designer, ui-ux) |

## Visual / audio identity
- Exposed cooling fins on the back that glow from cold blue to white with heat; at vent they blast steam (a readable silhouette change).
- Rising hum with heat; sharp warning tick from 80%; hiss on vent.

## Worst combo
- **Tick weapons** (Tesla Coil aura, Spore Pod cloud): heat comes **per cycle, not per tick or per target**, so a coil arcing 6 enemies heats like one hitting 1. No runaway.
- **Dash-hovering at 85–95%** for permanent max bonus: shed per dash (5–8%) must stay below the heat built over one 90 f dash cooldown (balance: 1 weapon 5.6–9%, 2 weapons 11–18% at +50% rate), so with 2+ heat weapons dashing delays a vent by a few seconds, never forever. With 1 heat weapon the shed roughly matches the gain, but then the bonus feeds one weapon only (accepted; watch the ≥ 85% metric). Watch: a 2nd dash charge from M2 mutations (balance-analyst). Edges closed: the vent latch (G05) means dashing at 100% never dodges a vent; idle saw/aura cycles add no heat (G06), so they can't pin heat by blocking decay.
- **4 fast autos + attack-speed stacking:** self-limiting (vents more often), but check uptime math: target ≥70% weapon uptime at max stacking (proposal).

## Open / TBD
- Settled (Q-114): starts unlocked; no unlock challenge.
- Settled (`interactions.md` §5.11): G05 vent latch (rule 4 Dash row), G06 continuous cycles heat only on a hit (rule 1), G07 dash keeps full distance in a vent (rule 4 Effect row).
- Settled (`interactions.md` §5.6): the fire-rate bonus applies to summons' own fire rate (they use the owner's live attack speed), and drone shots, aura pulses, pod lobs and mine placements build heat and stop during a vent.

## Review notes

### 2026-11-03 balance-analyst (M1 batch check)
- **Plausible trade:** 4 weapons at max stacking ≈89% weapon uptime and ≈+25–35% effective DPS. That meets the ≥70% target for −10–15% HP.
- **Adjust dash shed 10–20% → 5–8%.** At +50% rate, 1–2 heat weapons build only 6–18% per 90 f dash cooldown, so the current shed allows a permanent hover at max bonus.
- **Conflict with `attack-drone.md`:** rule 1 counts drone shots as heat; keep it. Bonus without heat would be an exploit. Cones: rate × targets is ×1.3 on whatever the Incinerator lands at, so fix the Incinerator first. (report: `docs/balance/2026-11-03-m1-slice-sanity.md`)

### 2026-11-03 qa-lead (M1 QA plan, `docs/qa/test-plans/m1-combat-feel.md`)
- **G05 (decision):** a vent at 100% waits for a dash to end, but the dash sheds heat. If heat is then < 100%, does the vent still happen? If not, dashing at 100% dodges every vent.
- **G06 (decision):** the Bone Saw spins with no target. Is a spin that hits nothing a heat cycle? If yes, an Overclocked with a saw never reaches the 60 f "no cycle" cooldown, so heat never decays.
- **G07:** does the vent's −50% move speed shorten the dash distance?
- Tests use this spec's ≤ 45 f vent and 300 f lockout; Issue 19's text (~0.8 s, 6 s) is stale (flagged to the plan owner).

### 2026-11-03 qa-lead (M1 batch check)
- Edge: vent vs dash (TP-m1-69, 90; G05–G07).
- Co-op: 4 gauges, per-slot tick.
- Tools: `heat`, `vent`.

**Revision 2026-11-04:** dash shed 10–20% → **5–8%** confirmed in the body with the ≥ 85% heat metric and the hover math; drones keep building heat (balance agrees). Vent ≤ 45 f and 300 f lockout unchanged. G05, G06, G07 left open for the m1-qa-gaps session as TBD lines. Incinerator cone fix is combat-designer's. Then applied QA gap decisions G05–G07 / DR clamp: vent latch (rule 4), continuous cycles heat only on a hit (rule 1), full dash distance in a vent (rule 4); TBD lines removed.

### 2026-12-30 ladder check (Q-237)
- The old review found it last in a team. On the ladder it was already in the middle (56% alone and 52% in a team on Hard, 48% on Ascension 3), so it got a third of the planned boost.
