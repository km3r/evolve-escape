# Glossary

Owner: game-director · Last updated: 2026-11-02

Use these terms in every doc. If a term is missing, add it here instead of inventing a synonym.

| Term | Meaning | Avoid saying |
|---|---|---|
| Run | One attempt from character select to victory or wipe | game, session |
| Wave | One timed combat segment | round, level |
| Biome | A themed group of waves sharing arenas and an enemy roster, ending in a boss (3 per run) | world, act |
| Mutation | A trait chosen at level-up that changes the character and all weapons with a matching tag | perk, trait |
| Mutation family | A group of related mutations with set bonuses (draft) | set, class |
| Fusion | Combining two weapons into a new one in the shop; the result keeps both parents' tags | merge, craft |
| Hybrid weapon | A fusion of an auto and an aimed weapon | |
| Out | A player at 0 HP, sitting out until the wave ends (replaces "downed": there is no mid-wave revive) | dead, downed |
| Sim core | The engine-independent C# library holding the game rules (ADR-0002) | backend |
| Arena | The playable space for a wave | map, level |
| Shop | The between-wave buying phase | store |
| Currency | What enemies drop and the shop accepts (name TBD) | materials, gold |
| Loadout | All weapons a player currently has equipped | kit, inventory |
| Slot | One weapon position in a loadout | |
| Auto weapon | A weapon that picks targets and fires by itself (tag `auto`) | passive weapon |
| Aimed weapon | A weapon fired toward the right-stick direction (tag `aimed`) | manual weapon |
| Tag | A label used by rules to refer to groups of things (see `design/interactions.md`) | type, keyword |
| Proc | An effect triggered by an event such as on-hit or on-kill | |
| Proc coefficient | A multiplier on the chance that a hit triggers procs; prevents runaway chains | |
| Threat cost | How much of a wave's spawn budget an enemy uses | |
| Spawn budget | The total threat a wave can spawn over time | |
| Telegraph | The visual and audio warning before an enemy or boss attack | tell, warning |
| Elite | A stronger enemy variant with a modifier | champion |
| Wipe | All players out at once; the run ends | game over |
| eDPS | Effective damage per second after accuracy and uptime | |
| TTK | Time to kill | |
