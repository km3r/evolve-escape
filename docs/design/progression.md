# Progression: mutations + weapon fusion

Status: Draft (direction approved by the user 2026-11-03; details open) · Owner: systems-designer · Last updated: 2026-11-03

## 1. Direction (decided, Q-006)
- **Character side: mutations.** Level-ups offer a choice of mutations. A mutation changes your character *and* every weapon that shares its tag. Example: *Venom Glands*: your `projectile` weapons poison.
- **Weapon side: fusion.** Two weapons fuse into a new weapon. Fusion is the only way weapons evolve. Mutations do not trigger fusions.
- **Recipes are hinted.** The UI shows what a weapon can fuse with ("fuses with a `blade` weapon"); the exact result is revealed once discovered and then remembered.
- **Setting (decided 2026-11-03):** mutations are **serums and implants** that the escaped test subjects inject or install. Example names: *Venom Glands* → *Neurotoxin Serum*, *Crystal Bones* → *Cryo-Lattice Implant*.
- **XP:** every kill gives full XP to every player, so all players level at the same pace (`core-loop.md`).
- **Slots:** 4 base weapon slots (varies by character), so a fusion freeing a slot is a big deal.

### How the two halves connect (proposal)
**A fused weapon keeps the tags of both parents.** So fusion widens a weapon's tag coverage, and mutations deepen what each tag does. Fusing a `projectile` gun with a `fire` weapon gives you a weapon that benefits from *both* your venom mutations and your fire mutations. That is the core of the build-craft:

```
level-ups ──► mutations ──► change all weapons with tag X
                                   ▲
shop ──► weapons ──► fusion ──► new weapon carries tags of BOTH parents
```

A fusion also frees a slot. With only 4 base slots, every fusion means: a new weapon, wider tag coverage, and room to buy another weapon.

Elements (`weapons.md`) are tags too: `elemental:thermal`, `elemental:cryo` and so on. A fused weapon can therefore carry two elements and trigger reactions by itself. Fusion is the only way a weapon gets two elements (decided, Q-040): a strong (and risky) payoff to watch.

## 2. Mutations: details to settle (Q-014)
| Question | Options | Recommendation (draft) |
|---|---|---|
| Choices per level-up | 3 / 4, plus a paid reroll? | 3, with a reroll that costs currency |
| Source pool | general only / general + character affinity pool | General + affinity pool (weighted toward the character's theme) |
| Families or sets | none / lineage families with set bonuses (e.g. 3 `crystal` mutations unlock a bonus) | Families with 2/4/6 thresholds. Gives builds a direction and a name. |
| Repeat picks | unique / stackable tiers | Some stack (I → II → III), most are unique |
| Limit | unlimited / "genome" slot cap | Unlimited at first; add a cap only if balance needs one |
| What a mutation can do | stats only / tag modifiers / new behaviors | All three, labelled clearly. Behavior changes are rare and exciting. |

Mutation examples (for flavor, not designed):
| Mutation | Family | Effect |
|---|---|---|
| Venom Glands | `venom` | `projectile` weapons apply poison |
| Twin Hearts | `blood` | `aimed` weapons fire a second, weaker shot |
| Chitin Plates | `chitin` | +armor; `melee` weapons knock back |
| Spore Sacs | `spore` | `on-kill`: a spore cloud damages nearby enemies |
| Crystal Bones | `crystal` | `aimed` crits split into shards |

## 3. Fusion: details to settle (Q-015)
| Question | Options | Recommendation (draft) |
|---|---|---|
| Which pairs fuse | any two / tag-based rules / specific recipes | **Tag-family rules with named results.** For example, `projectile` + `area` → a cluster-type weapon. A specific pair gets a hand-made result where it matters. Fewer recipes to author, and players can reason about it. |
| Tier requirement | none / both ≥ tier 2 / both max tier | Both at least tier 2 (assumption; tune). Early fusions are allowed but cost a tier. |
| Same weapon twice | not allowed / = tier up (as in Brotato) | **= tier up.** One "combine" action covers both cases. |
| Auto + aimed fusion | becomes aimed / becomes auto / hybrid | **Hybrid:** fires automatically and gets an aimed bonus (e.g. a charge shot) when you aim. Has to be weaker than two full weapons; it frees a slot. |
| Where it happens | shop only / any time | Shop only (avoids menu fiddling mid-wave) |
| Can fused weapons fuse again | no / yes, once / unlimited | Yes, once (two-step fusions as the late-run payoff); revisit after prototype |
| Reversible | no / sell to split | No (a commitment is part of the choice) |

## 4. Aimed vs. auto in progression
- Aimed weapons are rewarded with **burst damage and unique effects** (`weapons.md`), so some mutations should deepen exactly that (bigger charge shots, more pierce, ricochet).
- Other mutations reward going wide with `auto` (count, coverage, procs).
- "Bridge" mutations (aimed hits buff autos, or vice versa): **a few rare ones** make mixed builds viable; not a core reward (decided, Q-045).

## 5. Other systems this touches
- **Experience:** mutations need XP and level-ups, separate from currency (core-loop).
- **Shop:** sells weapons and maybe stat items (Q-016); fusion happens in the shop.
- **UI:** fusion preview in the shop, mutation choice screen per player (all 4 at once), recipe hints.
- **Interactions:** new tags `mutation` and `fused`, mutation families, matrix rows (see `interactions.md`).

## 6. Risks
- **Tag explosion:** fused weapons with 4+ tags catching every mutation = too strong. Possible limits: a tag cap per weapon (e.g. max 3), or mutation effects scaled by tag "weight".
- **Too many choices at once:** level-up + shop + fusion in one break between waves, times 4 players. Keep the break fast (see `ui-ux.md`).
- **Content cost:** every fusion result is a new weapon (model, VFX, sound). Tag-family rules with shared visuals keep this manageable.

## Review notes
