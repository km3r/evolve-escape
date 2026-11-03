# Open questions (decision queue)

Owner: game-director · Last updated: 2026-11-03

Decisions that need the user. Agents add entries here instead of deciding big things themselves. **Bold** items block the most work.

## Open
| ID | Question | Blocks | Recommendation | Status |
|---|---|---|---|---|
| Q-020 | Should the sim core stay on `netstandard2.1` / C# 9 now that Godot is chosen? | sim core, data format (ADR-0003) | Stay for now (keeps a Unity fallback cheap); revisit when real game code starts, since moving to `net8.0` would allow newer C# features | Open |
| Q-014 | How do mutations work in detail (choices per level, character pools, families or sets, limits)? | progression, characters | See `design/progression.md` §2 | Open |
| Q-015 | Fusion rules: which pairs fuse, required tiers, how auto + aimed fusions fire, does fusing identical weapons = tier up? | progression, weapons | See `design/progression.md` §3 | Open |
| Q-016 | Does the shop still sell stat items besides weapons? | economy, shop UX | Yes, but fewer and more build-defining than Brotato's | Open |
| Q-017 | What can a player do while out until the wave ends? | combat, UI | Light spectator role (see below) | Open |

### Q-017: Spectating while out
Waves last up to ~90 s, so sitting out is short but dull, especially with 4 players. Options: (a) pure spectate, (b) a "ghost" that can nudge pickups toward allies, (c) bet on a teammate surviving for a small bonus. Recommendation: start with (a), add (b) if playtests show boredom.

---

## Decided
| ID | Question | Answer | Date |
|---|---|---|---|
| Q-001 | Engine | **Godot 4.7.x .NET (C#)**: ADR-0001 accepted after the spike. Unity half not run. | 2026-11-03 |
| Q-002 | Target platforms | PC (Steam) + Steam Deck. Consoles maybe later, through a porter. | 2026-11-03 |
| Q-003 | Max local players | 4 | 2026-11-03 |
| Q-004 | Art direction | Low-poly 3D, top-down camera | 2026-11-03 |
| Q-005 | Aiming model | Weapon-defined: each weapon is `auto` or `aimed`, mixed freely. Aimed weapons auto-fire at reduced rate when the right stick is idle. | 2026-11-03 |
| Q-006 | Upgrade-mix direction | **Mutations** (from level-ups, change the character and every weapon sharing a tag) + **weapon fusion** (two weapons fuse into a new one). Recipes are hinted in-game. | 2026-11-03 |
| Q-007 | Active abilities | Prototype both "no active" and "one character-specific active", then decide | 2026-11-03 |
| Q-008 | Co-op economy | Per-player currency, plus some shared team pickups (heals, rerolls, etc.) | 2026-11-03 |
| Q-009 | Run length and structure | ~30 min: 3 biomes, each ending in a boss | 2026-11-03 |
| Q-010 | Online play | Remote Play Together at launch. Code built so real netcode can be added later. | 2026-11-03 |
| Q-011 | 0 HP rule | Out until the wave ends, back at the next shop. Whole team out = run over. | 2026-11-03 |
| Q-012 | User's coding background | Comfortable with C# | 2026-11-03 |
| Q-013 | Engine-independent C# sim core? | Yes: ADR-0002 accepted | 2026-11-03 |
| Q-018 | Steam Deck for testing? | No Deck. Use an Windows handheld (Windows handheld) in low-power mode as the handheld test device. | 2026-11-03 |
| Q-019 | Controllers for testing? | Xbox controllers with the Xbox Wireless Adapter | 2026-11-03 |
