# Weapons

Status: Draft (direction decided 2026-11-03) · Owner: combat-designer · Last updated: 2026-11-03

## Direction (decided)
- **Four families**, all in the lab-escape setting: firearms, melee and tools, bio and chem, tech and drones.
- Every weapon is **`auto` or `aimed`** (Q-005). Aimed weapons fire weakly on their own when the right stick is idle.
- **Aimed weapons are rewarded with higher burst damage and unique effects** (piercing, charge, ricochet, knockback lanes). They don't rely on weak points or precision zones.
- **4 elements with reactions:** Thermal, Cryo, Shock, Toxic (decided, Q-040).
- **4 base weapon slots**; some characters have more or fewer. Fusion frees a slot (`progression.md`), which matters a lot with only 4 slots.
- **Launch target: about 30 base weapons** (decided, Q-049), which gives ≈35–45 Evolved weapons. Proposed spread: 7–8 per family, roughly half auto and half aimed, with about 12 carrying an element (3 per element).

## Families (draft examples; each family has auto and aimed members)
| Family | Damage stat | Auto examples | Aimed examples |
|---|---|---|---|
| **Firearms** | Firearm damage | Security SMG (nearest target), auto-shotgun | Railgun (pierces a line), revolver (big crit), grenade launcher (lob) |
| **Melee & tools** | Melee damage | Bone saw (spins around you), cattle prod (zaps nearest) | Sledge (aimed slam cone), harpoon (pull enemies in) |
| **Bio & chem** | Bio damage | Spore pod (cloud on nearest), leech swarm | Acid sprayer (aimed stream), tendril lash (aimed sweep) |
| **Tech & drones** | Tech damage | Attack drone, turret (deploys), tesla coil aura | Gravity gun (aimed pull/throw), laser designator (marks a target for drones) |

## Aimed vs. auto: the trade-off
| | Auto | Aimed |
|---|---|---|
| Attention | none | the right stick |
| Damage profile | steady, spread across targets | **higher burst** per shot |
| Effects | standard | **unique effects** autos can't have |
| Safety | covers you while you dodge | weak fallback when you're busy dodging |

Aimed weapons get 1–2 unique effects each from this menu: pierce · charge shot · ricochet · knockback lane · pull · lob over cover · marks a target for allies. Balance target: an aimed weapon used well beats an auto of the same tier by a clear margin (proposal: +30–50% eDPS at median aim skill), and matches it on fallback alone at the low end.

## Elements and reactions (draft for systems-designer)
Four elements (decided). No fifth element; Mutagen-style randomness could return later as a mutation family instead.
| Element | Status on hit | Lab flavor |
|---|---|---|
| **Thermal** | burn (damage over time) | incinerators, plasma |
| **Cryo** | chill → freeze at stacks | coolant, liquid nitrogen |
| **Shock** | jolt (chains to nearby) | tesla, stun tech |
| **Toxic** | corrode (armor down, DoT) | acids, pathogens |

Reactions (applying a second element to an affected enemy):
| Combo | Reaction | Effect (draft) |
|---|---|---|
| Cryo + Shock | **Shatter** | big burst damage on frozen targets |
| Thermal + Toxic | **Combust** | explosion that spreads burn |
| Shock + Toxic | **Conduct** | corrosion jumps along shock chains |
| Thermal + Cryo | **Thermal shock** | armor break |
| Thermal + Shock | **Overload** (proposal) | EMP burst: brief stun, strips shields |
| Cryo + Toxic | **Frostbite** (proposal) | lingering acid-ice patch that slows and corrodes |

Reactions are the backbone of **cross-player combos** (`coop.md`) and also work within one player's build. Every element and reaction needs its own readable visual and sound (`art-director`, `audio-designer`).

## Weapon progression
- Tiers 1–4 (common → legendary), from the shop. Two copies of the same weapon combine into one tier higher.
- **Fusion** (decided, Q-015): only **specific recipe pairs** fuse (2–3 partners per weapon), both at tier 2+, for a fee. The result is a hand-made **Evolved** weapon (a top tier of its own that doesn't fuse again). Each recipe decides which tags and elements it keeps. Auto + aimed parents make a hybrid. Details: `progression.md` §4.
- **Mutations** change weapons by tag (`progression.md`).

## Open / TBD
- *Decided:* a weapon carries at most one element, **except Evolved weapons whose recipe keeps both parents' elements**; those can trigger reactions alone (Q-040, Q-015).
- *Decided:* a few rare "bridge" mutations (aimed hits buff autos, or vice versa) make mixed builds viable (Q-045).
- How the universal dash interacts with weapons (dash-attacks? reload on dash?).
- Overload and Frostbite are proposals filling the last two element pairs; confirm in a paper test.

## Review notes

### 2026-11-03 whole-design review: **Revise** (full report: `docs/reviews/2026-11-03-whole-design.md`)
- Aimed-vs-auto eDPS target contradicts the −40% fallback at low skill (see combat notes).
- Element coverage: 12 elemental weapons can't fill 4 families × 2 modes × 4 elements; rule proposed: each element gets ≥1 auto and ≥1 aimed across ≥3 families.
- `melee` tag says "no projectile" (harpoon, gravity gun). Projectile color rule: element core color + owner trail (art) vs per-player tint (combat).
- Evolved weapons: VFX-led instead of unique models (Q-057). Dual-family Evolved weapons double-dip family stats (e.g. Coilgun).
