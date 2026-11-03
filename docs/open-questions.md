# Open questions (decision queue)

Owner: game-director · Last updated: 2026-11-03

Decisions that need the user. Agents add entries here instead of deciding big things themselves. **Bold** items block the most work.

## Open
| ID | Question | Blocks | Recommendation | Status |
|---|---|---|---|---|
| Q-049 | How many base weapons at launch? Each has 2–3 fusion partners, so this also sets the number of Evolved weapons (~1.25× the base count) | content scope, art | ~30 base weapons (≈35–45 Evolved); grow in updates | Open |

Smaller numbers (tax rates, channel times, dash distances, prices) are not user questions. The owning agent proposes them and the balance-analyst tunes them.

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
| Q-008 | Co-op economy | Per-player currency, plus some shared team pickups (heals, rerolls) | 2026-11-03 |
| Q-009 | Run length and structure | ~30 min: 3 biomes, each with a mini-boss and a biome boss; biome 3's boss is the final boss | 2026-11-03 |
| Q-010 | Online play | Remote Play Together at launch. Code built so real netcode can be added later. | 2026-11-03 |
| Q-011 | 0 HP rule | Out; a teammate can revive mid-wave by spending a **team revive charge**; otherwise back at wave end. Everyone out at once = run over. *Updated from "out until wave end".* | 2026-11-03 |
| Q-012 | User's coding background | Comfortable with C# | 2026-11-03 |
| Q-013 | Engine-independent C# sim core? | Yes: ADR-0002 accepted | 2026-11-03 |
| Q-014 | Mutations | Levels alternate stat pick / mutation pick (~10 mutations per run, each big). 3 offers + paid reroll. **Serums** (unlimited) and **implants** (one per body slot: Head, Arms, Torso, Legs; visible). Some trade-offs. Families with set bonuses at 2 and 3. Element mutations only fill weapons without an element. Offers from a shared pool weighted to the character, plus a few exclusives. | 2026-11-03 |
| Q-015 | Fusion | **Specific recipes only**, 2–3 partners per weapon; both tier 2+ plus a fee; two copies of a weapon combine to tier up; no re-fusion; each recipe decides tags; auto + aimed → hybrid; result is a top **Evolved** tier that grows through mutations | 2026-11-03 |
| Q-016 | Shop stock besides weapons | A moderate number of items: some plain stat items, some build-defining rule items (between Brotato's many small items and a few big ones) | 2026-11-03 |
| Q-017 | What a player does while out | Spectates | 2026-11-03 |
| Q-018 | Steam Deck for testing? | No Deck. Windows handheld as the handheld test device (run deferred). | 2026-11-03 |
| Q-019 | Controllers for testing? | Xbox controllers with the Xbox Wireless Adapter | 2026-11-03 |
| Q-020 | Sim core C# version | **Modern C#** on the Godot project's .NET version; no longer Unity-compatible (ADR-0002 amendment; check `net10.0` at project start) | 2026-11-03 |
| Q-021 | Setting and tone | **Sci-fi lab escape**: escaped test subjects; mutations are serums and implants; action with dark humor | 2026-11-03 |
| Q-022 | Wave pacing | Variable length by wave type | 2026-11-03 |
| Q-023 | Wave goals | Mixed objectives (Survive, Purge, Hunt, Hold, Lockdown, Escape) plus modifiers | 2026-11-03 |
| Q-024 | Branching | Fixed choice points; branches show wave type + reward (special shop for a tougher fight, bonus item, extra money, extra XP, normal, **Exchange**) | 2026-11-03 |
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
| Q-035 | Weapons | Four families (firearms, melee & tools, bio & chem, tech & drones); aimed weapons get burst damage + unique effects; 4 base slots, varies by character | 2026-11-03 |
| Q-036 | Difficulty | Easy/Normal/Hard + ascension levels after a win; one team difficulty | 2026-11-03 |
| Q-037 | Biome size | **6 waves and 2 choice points per biome**: W1 W2 [choice] W3 mini-boss wave W4 [choice] W5, then the biome boss | 2026-11-03 |
| Q-038 | Revive charges | **Run-wide team pool**, no refill: 1 / 2 / 3 / 3 at the start for 1 / 2 / 3 / 4 players. Extras are expensive buys, mainly at special shops. Not dropped by enemies. | 2026-11-03 |
| Q-039 | Dash feel | Short dodge with brief invulnerability (~3 units, ~8 frames, ~1.5 s cooldown to start; tune in prototype) | 2026-11-03 |
| Q-040 | Elements | **4 elements**: Thermal, Cryo, Shock, Toxic. One element per weapon, except fused weapons, which can carry both parents' elements | 2026-11-03 |
| Q-041 | Story | Light: intro text, character bios, environmental storytelling, boss intros; no cutscenes | 2026-11-03 |
| Q-042 | Friendly fire | Off; one ascension level turns it on | 2026-11-03 |
| Q-043 | Per-player settings | Mixed: input settings (aim assist, remapping, hold/toggle, deadzones) per player; visual settings (shake, flashes, colorblind, text size) global | 2026-11-03 |
| Q-044 | Trading | Only at the **Exchange** branch (a normal shop plus trading); every trade is taxed (gift cut, weapon-pass fee) | 2026-11-03 |
| Q-045 | Bridge synergies | A few rare mutations (aimed ↔ auto); not a core reward | 2026-11-03 |
| Q-046 | Starter characters | 4, one per role; the rest unlock through challenges and research data | 2026-11-03 |
| Q-047 | Extra modes | Endless (later, not launch) | 2026-11-03 |
| Q-048 | Ambition | Passion / learning project; release maybe later | 2026-11-03 |
