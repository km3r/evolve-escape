# Co-op

Status: Draft (direction decided 2026-11-03) · Owner: systems-designer · Last updated: 2026-11-03

## Direction (decided)
- **Medium depth.** Each player mostly plays their own build, plus a solid set of ally-affecting effects for players who want them. The game works fully solo.
- **All four interaction types:** proximity bonuses, support and healing, cross-player combos, sharing and trading.
- 1–4 local players on one shared screen; a team difficulty (`difficulty.md`).

## Shared systems (decided)
| System | Rule |
|---|---|
| XP | Every kill gives full XP to every player |
| Currency | Per player; whoever picks it up |
| Shared pickups | Heals (nearby players), revive charges, rerolls |
| Revives | A team pool of revive charges; channel next to a downed ally; return at wave end otherwise |
| Choice points | Vote on a timer; ties random |
| Shop | Everyone shops at the same time in their own panel |

## Interaction types
### 1. Proximity
Being close or far apart should be a real choice, not a constant "stack up".
| Effect idea | Rewards |
|---|---|
| **Link beam** between two players damages enemies crossing it | spreading out at the right distance |
| **Shared shield** when within range of an ally | staying close |
| **Pack bonus:** +X% stat per ally within range | grouping |
| **Lone wolf:** +X% when no ally is near | splitting up (Hold/Lockdown waves) |

### 2. Support and healing
- Heals, shields and buffs on allies scale with **Support power** (`characters.md`).
- Sources: support weapons (healing beam, buff drones), mutations, character rules.
- **Solo fallback:** every support effect has a self-version or a reduced solo effect, so support builds are viable alone.

### 3. Cross-player combos
- Built on **elements and reactions** (`weapons.md`). One player applies an element, and another player's hit triggers the reaction (e.g. P1 applies cryo, P2's shock hit **shatters** for bonus damage).
- **Reactions also work within one player's build**, so it's solo-safe, but some mutations or items reward **cross-player** triggers specifically (e.g. "+50% reaction damage when an ally applied the first element").
- Kill credit and on-kill effects go to the player whose hit triggered the reaction (TBD).

### 4. Sharing and trading
| Action | Proposal |
|---|---|
| **Gift currency** | Give any amount to a teammate in the shop |
| **Pool for a buy** | Several players chip in for one expensive offer (who receives it is chosen) |
| **Pass a weapon** | Give an owned weapon to a teammate (lets a support feed a damage player) |
| **Team upgrades** | Rare shop offers that buff everyone (bought by one player) |

Shop UI has to make these fast with 4 players at once (with `ui-ux-designer`).

## Balance rules
- No effect may make co-op **strictly better per player** than solo without a reason; co-op scaling (`difficulty.md`) compensates.
- Watch "one player carries": support and tank roles must feel impactful, not like passengers.
- Stacking guards: an ally buff from the same source type does not stack across players (`interactions.md`).

## Open / TBD
- Friendly fire (Q-042): proposal off, maybe an ascension twist.
- Camera rules when players split up (with combat-designer).
- What a player does while out (Q-017).
- Trading limits (Q-044), to avoid one player funneling everything.

## Review notes
