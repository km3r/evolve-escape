# Implant expansion (design session)

Status: Proposed · Owner: systems-designer · Last updated: 2026-12-25

Why implants feel limited, and what to do about it. Decision: Q-193. From the 2026-12-24 playtest: "Implants seem a little limited now, maybe design work there next?"

## What the numbers say
144 bot runs of `run/two-biomes` (24 per character, every unlock on, god mode so every run is full length). "Useless" = no weapon you hold can use it (Synapse Relay without a Shock weapon).

| Finding | Number |
|---|---|
| Implants in the game | 11, of which 4 belong to one character: a player can only ever see **7 or 8** |
| Per slot, for everyone | Head 2 · Arms 2 · Legs 2 · **Torso 1** |
| Implant cards after the start of a run | 9.2 per run: 4.6 for an empty slot, 1.4 to swap, **2.1 already installed**, **1.1 useless** |
| Level-up mutation picks with no usable implant on them | **3.2 of 9.2 (35%)**; Baseline 44% |
| Starting pick (3 cards) | 1.1 useless; for Baseline half of them |

Bots end with about 2 implants, but they pick by strain only, so that number says little about a player.

Picking an implant you already have replaced it with itself: a wasted pick. **Fixed 2026-12-25** (it is no longer offered).

## Proposal
### 1. Cards that fit you
An implant your weapons can't use stays possible but rare (weight x0.25, the shop's steering rule), so you can still build toward it. The three starting cards all work with your starting weapon when there are enough that do.

### 2. Nine new implants: one for everyone in every strain and slot
The art exists for all 16 strain and slot pairs, so these need no models. Most work with any weapon; that is what today's set lacks.

| Slot · strain | Implant | Card text | To build |
|---|---|---|---|
| Head · Myo | **Killer Instinct** | Your first hit on each enemy deals double damage. | small new condition |
| Head · Cryo | **Frost Halo** | Every 3 seconds, chill the enemies nearest you. You deal +20% damage to chilled enemies. | timer + condition |
| Arms · Myo | **Piston Grips** | Every 6th attack of each weapon deals triple damage. | attack counter |
| Arms · Volt | **Arc Gauntlets** | Once a second, a hit you land also arcs to 3 enemies nearby. | data only |
| Torso · Neural | **Backup Cortex** | While you aim by hand, you take 25% less damage. | data only |
| Torso · Volt | **Dynamo Heart** | A kill releases a shock pulse around you (once every 4 s). | data only |
| Torso · Cryo | **Cold Core** | When you're hit, freeze everything within 4 m (once every 10 s). | data only |
| Legs · Neural | **Ghost Step** | For 2 seconds after a dash, your hand-aimed hits always crit. | data only (assumption) |
| Legs · Volt | **Static Soles** | While you move, zap the nearest enemy every second. | the same timer |

- Slots keep a job: Head = what you hit, Arms = how you hit, Torso = staying alive, Legs = moving.
- Power: the existing implant band, about +25-40% on a build that meets the condition (`progression.md` §3.1a). All numbers are first guesses; the lab measures each one before it ships, as with the items.
- Melee: Killer Instinct and Piston Grips help every weapon equally. Melee's own numbers stay frozen until the user has judged it.
- Co-op: all nine work solo. Chills and shocks set up teammates' reactions.

### 3. What a second copy does
Four slots fill early in a two-biome run. Options:

| | (a) Never offered | (b) Upgrade it once: **Mk II** |
|---|---|---|
| Late run | implant cards only offer swaps | a full body can still grow |
| Choice | swap or serum | deepen, swap or serum |
| Cost | none (built now) | an upgrade number per implant, a mark on the card and in My build |
| Risk | implants stop mattering after 4 | more power late; Mk II should add about half the implant's value |

**Recommendation: (b)**, after the nine are in.

**Decided 2026-12-25: (b), and all of 1 and 2.** Everything here is built. Final numbers and card texts are in the data and each implant's spec; the table above keeps the first draft.

Also new: pulses, shockwaves and zaps from implants, items and set bonuses are now drawn (a ring in the element's colour) and heard. Before this they showed only damage numbers.

## Order
1. Cards that fit you.
2. The five data-only implants, then the four that need the timer, counter and condition. Lab each; drop what measures weak or broken.
3. Mk II.

## Worst combos to test
Piston Grips with slow heavy weapons; Killer Instinct with area weapons on fresh crowds; Ghost Step with Slipstream Coil and dash cooldown items; Cold Core with the Cryo 3-set (everything Brittle); Dynamo Heart with Volt 3 (every pulse can trigger reactions).
