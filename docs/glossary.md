# Glossary

Owner: game-director · Last updated: 2026-11-03

Use these terms in every doc. If a term is missing, add it here instead of inventing a synonym.

| Term | Meaning | Avoid saying |
|---|---|---|
| Run | One attempt from character select to victory or wipe | game, session |
| Wave | One combat segment with one objective (wave type) | round, level |
| Wave type | The objective of a wave: Survive, Purge, Hunt, Hold, Lockdown, Escape | mode (that word is for weapons) |
| Exits | Escape waves: a player who reaches the exit has exited; the wave ends when **everyone exits** | out, everyone out, escaped |
| Wave modifier | A twist rolled on top of a wave (fog, alarm, power cut, double currency) | mutator |
| Choice point | A fixed point in a biome where players vote between 2–3 branches | node, fork |
| Branch | One option at a choice point: a wave type plus a reward | path |
| Special shop | A rare-stock shop earned as a branch reward | |
| Exchange | A branch reward: a normal shop plus taxed trading between players | trade shop |
| Exchange handshake | The two-step trade at an Exchange: one player offers, the other accepts; both see the tax before it goes through (flow: `design/ui-ux.md`, rules: `design/coop.md`) | trade request |
| Mini-boss | The mid-biome boss, in a fixed slot right after W3 (never a branch) | |
| Biome boss | The end-of-biome boss; biome 3's is the final boss | |
| Test subject | A playable character | hero, class |
| Out | A player at **0 HP only**. Revived mid-wave with a revive charge, or returns at wave end | dead, downed; never for leaving an arena (say "exits") |
| Revive charge | A run-wide team resource spent to revive an out player mid-wave (stand on the marker to channel). Bought charges are split across all wallets | life |
| Second wind | Solo only: spending a revive charge automatically puts you back up at partial HP after a short delay (Q-054) | self-revive, extra life |
| Wipe | All players out at once; the run ends | game over |
| Dash | The universal dodge every character has | roll, dodge (the stat "Dodge" is something else) |
| Element | Thermal, Cryo, Shock or Toxic (tag `element:`) | damage type, elemental |
| Reaction | A combo from applying a second element (e.g. Shatter); consumes both statuses | combo |
| Cascade | Any follow-up effect (proc, reaction, chain, on-death spread, set-bonus spread). Goes through the deferred event queue, with a depth limit and a per-tick budget (`design/interactions.md`) | chain reaction (loosely) |
| Kill credit | The player whose hit or reaction trigger dealt the killing damage; DoT and lingering patches credit whoever applied them | last hit |
| Ascension | A stackable difficulty level unlocked after a win | heat, danger |
| Research data | The between-runs unlock currency (name TBD) | meta currency |
| Biome | A themed group of waves sharing arenas and an enemy roster, ending in a boss (3 per run) | world, act |
| Mutation | A trait chosen at even level-ups that changes the character and all weapons with a matching tag; a serum or an implant (tag `mutation:`) | perk, trait |
| Serum | An unlimited kind of mutation: stats, tag modifiers, element fills | |
| Implant | A big, **passive** mutation that takes a body slot (Head, Arms, Torso, Legs; tag `slot:`); shown on the character as a kit piece | augment, active |
| Kit piece | The visible model of an implant: one per strain per body slot (~32, Q-057) | implant skin |
| Strain | A group of related mutations with set bonuses at 2 and 3 (tag `strain:`, e.g. `strain:cryo`) | mutation family, family (that word is for weapons), set, class |
| Stat pick | The odd-level reward: 1 of 3 stat boosts | |
| Fusion | Fusing a specific recipe pair of weapons (both tier 2+) into an Evolved weapon, for a fee | merge, craft |
| Recipe | A pair of weapons that can fuse, and its result | |
| Evolved weapon | The result of a fusion; a top tier above tier 4 that never fuses again (tag `tier:evolved`); unique model | fused weapon, `fused` tag |
| Combine | Two copies of the same weapon becoming one tier higher | merge |
| Weapon family | Firearm, Melee, Bio or Tech (tag `family:`); sets which family damage stat applies. Evolved weapons with two use the higher one | weapon type, mutation family |
| Delivery | How a weapon hits (tag `delivery:`): `projectile`, `beam`, `area`, `strike` (close-range hit), `summon`, `deployable` | melee (as a delivery; "melee" is only a weapon family) |
| Mode | Whether a weapon aims itself (tag `mode:`): `auto`, `aimed` or `hybrid` | fire type |
| Auto weapon | A weapon that picks targets and fires by itself (`mode:auto`) | passive weapon |
| Aimed weapon | A weapon fired toward the right-stick direction or, on mouse and keyboard, the cursor while fire is held (`mode:aimed`); falls back to auto-fire at a reduced rate when idle | manual weapon |
| Hybrid weapon | An Evolved weapon from an auto and an aimed parent (`mode:hybrid`); counts as both modes for mutations at half strength each (proposal) | |
| Sim core | The engine-independent C# library holding the game rules (ADR-0002) | backend |
| Arena | The playable space for a wave | map, level |
| Hard camera wall | The shared camera stops at max zoom-out and players can't leave the frame; arenas and objectives fit inside it (Q-059) | leash, screen edge |
| Shop | The between-wave buying phase; level-up picks sit inside each player's shop panel | store |
| Nudge timer | The countdown (2P+) that starts once all but one player are ready; it prompts the last player but never forces them (Q-051). An optional hard cap is a setting, off by default | ready timer, kick timer |
| Currency | What enemies drop and the shop accepts (name TBD) | materials, gold |
| Loadout | All weapons a player currently has equipped | inventory, kit (alone; "kit piece" is implant art) |
| Slot | One weapon position in a loadout (implants use body slots) | |
| Tag | A `namespace:value` label used by rules to refer to groups of things (see `design/interactions.md`) | type, keyword |
| Tag namespaces | The closed list of tag prefixes: `mode:`, `family:`, `delivery:`, `element:`, `trigger:`, `effect:`, `mutation:`, `slot:`, `strain:`, `tier:`, `enemy:`. Anything else is invalid until registered in `design/interactions.md` | categories |
| Proc | An effect triggered by an event such as on-hit or on-kill (tag `trigger:`) | |
| Proc coefficient | A multiplier on the chance that a hit triggers procs; prevents runaway chains | |
| Threat cost | How much of a wave's spawn budget an enemy uses | |
| Spawn budget | The total threat a wave can spawn over time | |
| Telegraph | The visual and audio warning before an enemy or boss attack; never shorter than the absolute frame floor | tell, warning |
| Elite | A stronger enemy variant with a modifier (tag `enemy:elite`) | champion |
| eDPS | Effective damage per second after accuracy and uptime | |
| TTK | Time to kill | |
