# Glossary

Owner: game-director · Last updated: 2027-01-01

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
| Step, ladder | The difficulties in order, Easy to Ascension 5; beating one opens the next (Q-230) | tier, level |
| Ascension | A step after Hard. A1 to A3 each open a way to build, A4 and A5 only add threats | heat, danger |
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
| Money | What enemies drop and the shop accepts. The game always says money; design docs and data fields may say currency | coins, materials, gold |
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
| Run player count (N) | The number of players locked at run start; every **number** (HP, spawns, quotas) uses it (Q-053) | alive count, n (in new docs) |
| Active players (A) | Players who aren't out (or down); every **mechanic requirement** uses min(A, needed) (Q-060) | players up, alive players |
| Soft limit | The time on an untimed wave after which currency per kill shrinks and spawns ramp gently | enrage (bosses have no enrage) |
| Hard limit | The time at which an untimed wave **fails**; the run continues (Q-063) | timeout |
| Failed wave | A wave that reached its hard limit: it ends, its branch reward is lost, the break opens | lost wave |
| Down | Solo only: the short second-wind state at 0 HP while a charge is left; not "out" | downed (for co-op), out |
| Objective target | A thing a wave or boss needs broken that isn't an enemy (Lockdown vents, Lockdown AI terminals): no statuses, no on-hit, no kill | objective enemy |
| Hold zone | The floor area a Hold wave charges | zone (alone) |
| Sector | One door-bounded region of the Lockdown AI arena (1, 2 or 4 by phase) | zone (alias in `lockdown-ai.md`), quadrant (only in phase 3) |
| `zone` (damage kind) | Lingering damage that ticks while you stand in it (patches, gas, live floor) | — |
| Layout | A named overlay on an arena (vent sockets, Hold zones, Hunt sockets, gas steps, pad) that a wave type picks | variant, map version |
| Breather | The ~2 s shielded pause between boss phases; no new adds | phase transition (loosely) |
| Sync | Lockdown AI: arming terminals in min(A, sectors) different sectors inside one window to open the core | |
| Wind-up | A telegraph's length in frames (floor 24) | cast time |
| Arena feature | A generic sim entity in an arena (kind ID, shape, flags such as `blocksBodies` / `hurts`, warning ticks, presentation key) that replaces bespoke hazards like gas, doors and live floor (ADR-0004) | hazard object, prop (for sim entities) |
| Boss pattern | A boss's phases and weighted attacks written as data (telegraph shape, wind-up, verbs) (ADR-0004) | boss script |
| Enemy variant | A biome re-skin of an existing enemy (a palette row plus one kitbash part), with the same behaviour; it doesn't count as a new enemy | new enemy, biome enemy |
| Anchor / volume asset | Art review tiers (Q-164): an *anchor* (the first asset of a class per biome, every character, every boss) gets a full review round; *volume* assets are reviewed on contact sheets and accepted by exception | — |
| 0.2–1.0 | Release phases, named after the version they ship (`plan/release-roadmap.md`) | N7, "beta phase" for anything but 0.9 |
| Verdict | The roster review's result for one piece of content: keep, fix, replace or cut | rating (that is the user's feel score) |
| Broken build | A build far stronger than its step needs; the exact bar is in `plan/release-roadmap.md` §4 | overpowered item |
| N0–N6 | Finished or replaced milestones (`plan/next-phase-roadmap.md`). M0–M6 are first-playable milestones; B0–B5 are M6 art batches | "B1 Biome 2" (content batches in planning notes; say N3) |
| eDPS | Effective damage per second after accuracy and uptime | |
| TTK | Time to kill | |
