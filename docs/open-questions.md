# Open questions (decision queue)

Owner: game-director · Last updated: 2026-11-03

Decisions that need the user. Agents add entries here instead of deciding big things themselves. **Bold** items block the most work.

## Open
| ID | Question | Blocks | Recommendation | Status |
|---|---|---|---|---|
| Q-050 | **Run length.** The plan adds up to ~35–41 min: 18 waves, 6 boss fights, ~20 breaks and votes. Q-009 says ~30. Which one gives? *(whole-design review: difficulty, balance, ui-ux)* | difficulty, level-boss, ui-ux, balance | Options: **A** keep 6 waves/biome, cut waves to ~45 s average and breaks to ~30 s (~30–33 min, but cramped shops); **B** 5 waves/biome (~30 min; reopens Q-037); **C** accept ~35 min and update Q-009. **Recommend C**, with waves averaging ~50 s and breaks ~30–45 s. That keeps Q-037 and real shop choices (pillar 3), and is still one sitting (Brotato runs are about this long). | Open |
| Q-051 | **Between-wave pacing.** Up to 4 players each do a stat pick, mutation pick(s), shop, fusion, trades, then a vote, and the slowest player sets the pace. Should there be a timer? | ui-ux, difficulty, qa | Options: **A** ready-up only, no timer; **B** soft nudge: a countdown starts once all but one player is ready (2P+), and it never forces anyone; **C** hard timer every break; **D** B plus an optional hard cap in settings. **Recommend D**: queue the level-up picks inside each player's own shop panel, nudge but never force by default, and leave the hard cap off by default. | Open |
| Q-052 | **Co-op XP and currency scaling.** Full XP to everyone (Q-029) × the 4P spawn budget (~2.6×) gives ~28 levels / ~14 mutations at 4P against ~20 / 10 solo. Per-player currency drops to ~0.65×. | balance, difficulty, systems | Options: **A** scale XP per kill by 1/playerMult(n), so everyone still gets the same full amount (Q-029's intent holds), and scale currency per kill so per-player income stays flat; **B** accept faster leveling in co-op (more power, harder to read); **C** cap level or mutation count. **Recommend A.** | Open |
| Q-053 | **Player count during a run.** Can players join or leave mid-run? What happens on a controller unplug? Does scaling use the players still alive or the count at the start? | qa, difficulty, ui-ux, tech | Options: **A** locked at run start; an unplug pauses the game until the pad reconnects or the player is dropped; **B** join/leave between waves only, with playerMult and the revive pool recalculated at the next wave (a joiner arrives at the team's average level); **C** drop-in at any time. In every option, spawns and boss HP use the player count at wave start, never the alive count, so going out never makes a wave easier. **Recommend A for the prototype and B for launch** (pillar 5). | Open |
| Q-054 | **Team revive charges: solo use, and who pays.** Solo starts with 1 charge (Q-038) but has nobody to channel it. Bought charges have no defined payer. | difficulty, coop, ui-ux, balance | Solo options: **A** automatic second wind (the charge is spent and you get up at partial HP after a short delay); **B** solo starts with 0 and gets something else; **C** self-revive channel. Payment options: **A** buyer's own wallet, charge goes to the team pool; **B** everyone chips in. **Recommend solo A + payment A** (simple, wallets stay per-player). Shared reroll pickups also go to a team pool. | Open |
| Q-055 | **Controls: revive input and implant actives.** Revive on A pulls the right thumb off the aim stick. Can implants have active abilities (which would bend Q-007, dash only)? | combat, ui-ux, qa | Revive options: **A** hold LB near the marker; **B** stand on the marker to channel (no button). Implant options: **A** passive only; **B** a few implants get an RB active. **Recommend revive B + implants A.** Layout: LT dash · RT focus/fire · LB interact · RB reserved. | Open |
| Q-056 | **Mouse and keyboard aiming.** A mouse cursor is never "idle", so on KBM aimed weapons would always fire at full rate. Is KBM a supported aiming input, and how does the fallback work? | combat, balance (aimed eDPS check), ui-ux | Options: **A** KBM aims at the cursor only while fire is held; otherwise the weapons use the auto fallback (same as a pad); **B** KBM always aims (accept the mouse advantage); **C** controller only at launch. **Recommend A.** | Open |
| Q-057 | **Art scope for implants and Evolved weapons.** "Visible implants" (Q-014) and ~35–45 Evolved weapons multiply the model count. | art, combat, scope | Implant options: **A** a unique mesh per implant; **B** one kit piece per family per slot (~32); **C** emissive markers + UI only. Evolved options: **A** unique models; **B** VFX-led (kitbash the parents + a signature effect). **Recommend implants B + Evolved B.** | Open |
| Q-058 | **Asset source and licenses.** Where do models, textures and sounds come from? This has to be settled before any production modeling. | art, audio | Options: **A** all hand-made in Blender; **B** bought / CC0 packs, kitbashed; **C** AI-generated; **D** a mix. **Recommend D**: packs for environments and enemy bases, hand-made player characters and implants, and a license ledger from day one. Use AI-generated assets only if you're comfortable with Steam's AI-content disclosure. | Open |
| Q-059 | **Shared-camera limits.** What happens when players spread out, and can a wave type split the team (Lockdown AI rooms, Hold, lone-wolf, Escape sealing)? Max zoom-out also sets character size and poly budgets. | art, level-boss, combat, ui-ux | Options: **A** hard wall at max zoom (nobody leaves the frame), with arenas and objectives built to fit that frame; **B** a leash that pulls or teleports stragglers; **C** an off-screen indicator plus damage over time. **Recommend A.** Art proposes the max zoom from a minimum on-screen player height at 1280×800. Wave types that split the team get redesigned to work inside one frame. | Open |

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
| Q-049 | Base weapons at launch | **About 30** (≈35–45 Evolved weapons from 2–3 recipes each); more in updates | 2026-11-03 |
