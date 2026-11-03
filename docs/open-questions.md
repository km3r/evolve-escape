# Open questions (decision queue)

Owner: game-director · Last updated: 2026-11-03

Decisions that need the user. Agents add entries here instead of deciding big things themselves. **Bold** items block the most work.

## Open
| ID | Question | Blocks | Recommendation | Status |
|---|---|---|---|---|
| **Q-014** | How do mutations work in detail (choices per level, character pools, families or sets, limits; do levels also give stat points)? | progression, characters | See `design/progression.md` §2 | Open (next up) |
| **Q-015** | Fusion rules: which pairs fuse, required tiers, how auto + aimed fusions fire, does fusing identical weapons = tier up? | progression, weapons | See `design/progression.md` §3 | Open (next up) |
| Q-016 | Does the shop still sell stat items besides weapons? | economy, shop UX | Yes, but fewer and more build-defining than Brotato's | Open |
| Q-017 | What does a player do while out (if not revived)? | combat, UI | Pure spectate first; add a light "ghost" role if playtests show boredom | Open |
| Q-020 | Should the sim core stay on `netstandard2.1` / C# 9 now that Godot is chosen? | sim core, ADR-0003 | Stay for now; revisit when real game code starts | Open |
| Q-037 | How many waves and choice points per biome? | run pacing, levels | ~5–6 waves, 2 choice points, mini-boss mid-biome | Open |
| Q-038 | Revive charge details: how many, refill, channel time, price? | co-op, difficulty | 2 per biome (scaled by player count), refill each biome, ~2 s channel, buyable | Open |
| Q-039 | Dash details: distance, invulnerability, cooldown, button | combat, enemies | ~3 units, ~8 frames invulnerable, ~1.5 s cooldown, RB; tune in prototype | Open |
| Q-040 | Element list: are the 4 core elements right, and is a 5th (Mutagen) in? Can one weapon carry two elements? | weapons, co-op combos | 4 core + decide Mutagen after a paper test; two elements only via fusion | Open |
| Q-041 | How much story? | art, audio, UI, scope | Light: intro text, character bios, environmental storytelling; no cutscenes | Open |
| Q-042 | Friendly fire? | combat, co-op | Off; maybe as an ascension twist | Open |
| Q-043 | Difficulty is team-wide. Are non-difficulty settings like aim-assist strength, shake reduction and colorblind modes still per player? | UI, accessibility | Yes: per-player comfort and accessibility settings, team-wide difficulty | Open |
| Q-044 | Sharing and trading limits (gifting, pooling, passing weapons) | co-op, economy | Free gifting and pooling; passing weapons only in the shop | Open |
| Q-045 | "Bridge" synergies (aimed hits buff autos): keep as optional mutation flavor, or drop? | progression | Keep a few as rare mutations | Open |
| Q-046 | Unlock split: how many starters, which unlock by challenges vs. research data? | characters, meta | 4 starters (one per role); the rest split about evenly | Open |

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
| Q-007 | Active abilities | **Universal dash** for everyone (no signature abilities). *Updated from "prototype both".* | 2026-11-03 |
| Q-008 | Co-op economy | Per-player currency, plus some shared team pickups (heals, revive charges, rerolls) | 2026-11-03 |
| Q-009 | Run length and structure | ~30 min: 3 biomes, each with a mini-boss and a biome boss; biome 3's boss is the final boss | 2026-11-03 |
| Q-010 | Online play | Remote Play Together at launch. Code built so real netcode can be added later. | 2026-11-03 |
| Q-011 | 0 HP rule | Out; a teammate can revive mid-wave by spending a **team revive charge**; otherwise back at wave end. Everyone out at once = run over. *Updated from "out until wave end".* | 2026-11-03 |
| Q-012 | User's coding background | Comfortable with C# | 2026-11-03 |
| Q-013 | Engine-independent C# sim core? | Yes: ADR-0002 accepted | 2026-11-03 |
| Q-018 | Steam Deck for testing? | No Deck. Windows handheld as the handheld test device (run deferred). | 2026-11-03 |
| Q-019 | Controllers for testing? | Xbox controllers with the Xbox Wireless Adapter | 2026-11-03 |
| Q-021 | Setting and tone | **Sci-fi lab escape**: escaped test subjects; mutations are serums and implants; action with dark humor | 2026-11-03 |
| Q-022 | Wave pacing | Variable length by wave type | 2026-11-03 |
| Q-023 | Wave goals | Mixed objectives (Survive, Purge, Hunt, Hold, Lockdown, Escape) plus modifiers | 2026-11-03 |
| Q-024 | Branching | Fixed choice points per biome; branches show wave type + reward (special shop for a tougher fight, bonus item, extra money, extra XP, normal) | 2026-11-03 |
| Q-025 | Who picks the branch | Vote on a timer; ties random | 2026-11-03 |
| Q-026 | Shop | After every wave, plus special shops as branch rewards | 2026-11-03 |
| Q-027 | Bosses | Mini-boss + biome boss per biome. Styles: arena changers, co-op mechanics, pattern dancing (weak points not a focus) | 2026-11-03 |
| Q-028 | Healing | All four: regen/lifesteal stats, heal pickups, partial heal between waves, support builds heal allies | 2026-11-03 |
| Q-029 | Drops and XP | XP on kill, full amount to every player; currency drops as pickups | 2026-11-03 |
| Q-030 | Enemy roster | All four families (swarmers & chargers, telegraphed melee, ranged, support & special); **medium** bullet density | 2026-11-03 |
| Q-031 | Characters | Stat modifiers + rules; simple unique mechanics for some; team roles (tank/support/damage/control); ~20 at launch | 2026-11-03 |
| Q-032 | Stats | Brotato-like, ~15+ | 2026-11-03 |
| Q-033 | Unlocks and meta power | Unlocks by a mix of challenges and between-runs currency; **no permanent power** | 2026-11-03 |
| Q-034 | Co-op interaction | Medium depth: proximity bonuses, support & healing, cross-player combos, sharing & trading | 2026-11-03 |
| Q-035 | Weapons | Four families (firearms, melee & tools, bio & chem, tech & drones); 4–5 elements with reactions; aimed weapons get burst damage + unique effects; 4 base slots, varies by character | 2026-11-03 |
| Q-036 | Difficulty | Easy/Normal/Hard + ascension levels after a win; one team difficulty | 2026-11-03 |
| Q-047 | Extra modes | Endless (later, not launch) | 2026-11-03 |
| Q-048 | Ambition | Passion / learning project; release maybe later | 2026-11-03 |
