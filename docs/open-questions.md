# Open questions (decision queue)

Owner: game-director · Last updated: 2026-11-06

Decisions that need the user. Agents add entries here instead of deciding big things themselves. **Bold** items block the most work.

## Open
| ID | Question | Blocks | Recommendation | Status |
|---|---|---|---|---|
| **Q-073** | **Generated model textures vs. palette swatches.** `docs/art/pipeline.md` §2 says to discard generated textures and UV faces to palette swatches; the user now wants AI textures for models. Options: (a) keep generated textures (snapped to the master palette, at class-sized resolution); (b) palette swatches only (AI textures only for concept/reference); (c) per class: generated textures for big organic hero pieces (characters, bosses, backgrounds), swatches for crowds, weapons and kit | art-director's style guide; assetgen recipes | **(c)**: crowds and kit stay cheap and consistent, hero pieces get detail. Needs the golden set to judge | Open (added 2026-11-03) |
| **Q-091** | **Soft limit: does XP shrink with currency?** (M3 specs digest `docs/reviews/2026-11-06-m3-specs-digest.md`; floor 50% and spawns +10%/10 s cap +30% are agreed and built.) Why: stalling vs. death spirals; one HUD chip or two. (a) currency only (`m3-wave-types.md`, built `shrinkXp: false`): levels stay a catch-up valve, but XP per second rises with the spawn ramp, so stalling farms XP; (b) currency and XP (`interactions.md` §11.9): one rule, one chip; the ramp offsets it (XP/s ≥ ~91% inside the soft→hard window) | Issue 4 data flag; ui-ux §11.3 chip wording; interactions §11.9 | **(b)** | Open (added 2026-11-06) |
| Q-092 | **What a failed wave (hard limit) costs.** Why: Q-063 says "no wave rewards" without saying which. (a) the branch reward and a Hunt target's reward only; earned XP/currency, the floor pull-in and Lockbox kept (both authors); (b) also no floor pull-in; (c) also a currency penalty: deeper hole for a team already behind | Issues 4, 9 (fail path) | **(a)** | Open (added 2026-11-06) |
| Q-093 | **Does a failed wave close the Exchange?** Why: the one reward that adds no power. (a) yes, fail = lose the prize with no exceptions; one true sentence on the card, but the team that failed loses the chance to rebalance; (b) no, trading still opens (`branch-rewards.md` OQ-1): kinder to a struggling team, but makes the Exchange branch fail-proof | M5 Exchange only (M3 hides it in solo) | **(a)** (systems recommends (b)) | Open (added 2026-11-06) |
| **Q-094** | **Boss time limits.** Why: stall guard for bots, and whether the climax can be skipped or lost to a timer. (a) Warden: hard limit ~150 s, it withdraws, wave failed, run continues; Lockdown AI: no hard limit, its soft limit (~180 s) only ramps adds (no enrage); (b) no limits on either; (c) both Q-063-style (a failed biome boss is skipped) | Issues 13, 15; ui-ux §13.3 | **(a)** (both authors agree) | Open (added 2026-11-06) |
| Q-095 | **Two boss knobs.** (i) Lockdown AI anti-stall: after 3 failed syncs in a row the next needs one terminal fewer (min 1), vs window widening only; needed if Q-094 (a), since a stacked all-auto 4P team can otherwise stall forever. (ii) Warden Overheat: +25% damage taken for 60 f after each sweep, a whole-body window (Q-027 says weak points aren't a focus), vs drop it | Issues 13, 15 | **(i) yes, (ii) keep** (pillar 2) | Open (added 2026-11-06) |
| Q-096 | **Containment's shape.** (i) One run plays 5 of 6 wave types (all six are in pools; the PRD says the slice uses all six): accept / make W5 a fixed Escape (Choice 2 votes on the reward only) / add a 7th normal wave (breaks Q-037). (ii) Arena pool: 5 (3 wave arenas with named layouts + 1 per boss) / 1 per wave type (8, ~1.6× art and test matrix) | Issue 17; M3 playtest guide | **(i) accept** (playtest uses force-branch or two runs), **(ii) 5** | Open (added 2026-11-06) |
| Q-097 | **3–4P objective scaling: more things or spongier things?** (a) +1 Hunt target / +1 Lockdown vent at 3P+, total HP = player multiplier split across them; (b) same count, HP × player multiplier | Issues 5, 7 | **(a)**: gives a split team two jobs | Open (added 2026-11-06) |
| **Q-098** | **Hold with part of the team, and with two zones.** Single zone: (a) `0.5 + 0.5 × k/A`; (b) 2 inside = full rate; (c) all-or-nothing. Two zones (Biome 1 W4): (x) one meter per Hold zone, all must fill, each half the charge (`containment.md`); (y) one shared meter whose rate depends on zones occupied (`m3-wave-types.md`): solo can camp one zone | Issue 6; interactions §11.4; ui-ux §11.2 | **(a) + (x)**: visible per-zone bars, "fill both", solo must move | Open (added 2026-11-06) |
| Q-099 | **Farming before the soft limit** (leave the last vent/target/zone to farm spawns). (a) accept for M3, watch the farming metric (`m3-wave-types.md` §3); (b) start the currency shrink at the target time; (c) the objective escalates (last vent overclocks, target calls escorts) | balance watch only | **(a)** now, **(c)** if the metric trips | Open (added 2026-11-06) |
| **Q-100** | **M3 UI proposals UQ-1–UQ-5 (`ui-ux.md` §17) as a block.** UQ-1 vote inside each break panel while shopping; UQ-2 limit warnings only; UQ-3 edge pointers for off-view objectives; UQ-4 every player confirms to leave results; UQ-5 first A on READY jumps to VOTE, second A readies. Game-director change to UQ-1: **no ~10 s non-voter grace**; the vote resolves when the break ends and no votes = the `default` branch (matches `core-loop.md`, `branch-rewards.md` §3) | Issues 3, 9, 16 (UI) | **Accept all, with the UQ-1 change** | Open (added 2026-11-06) |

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
| Q-009 | Run length and structure | **~35 min** (updated by Q-050): 3 biomes, each with a mini-boss and a biome boss; biome 3's boss is the final boss | 2026-11-03 |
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
| Q-038 | Revive charges | **Run-wide team pool**, no refill: 1 / 2 / 3 / **4** at the start for 1 / 2 / 3 / 4 players (4P raised by Q-061). Extras are expensive buys, mainly at special shops. Not dropped by enemies. | 2026-11-03 |
| Q-039 | Dash feel | Short dodge with brief invulnerability (~3 units, ~8 frames, ~1.5 s cooldown to start; tune in prototype). *Tuned: 4 u over 8 frames (M1 playtest C2, user-approved 2026-11-05).* | 2026-11-03 |
| Q-040 | Elements | **4 elements**: Thermal, Cryo, Shock, Toxic. One element per weapon, except Evolved weapons whose recipe keeps both parents' elements | 2026-11-03 |
| Q-041 | Story | Light: intro text, character bios, environmental storytelling, boss intros; no cutscenes | 2026-11-03 |
| Q-042 | Friendly fire | Off; one ascension level turns it on | 2026-11-03 |
| Q-043 | Per-player settings | Mixed: input settings (aim assist, remapping, hold/toggle, deadzones) per player; visual settings (shake, flashes, colorblind, text size) global | 2026-11-03 |
| Q-044 | Trading | Only at the **Exchange** branch (a normal shop plus trading); every trade is taxed (gift cut, weapon-pass fee) | 2026-11-03 |
| Q-045 | Bridge synergies | A few rare mutations (aimed ↔ auto); not a core reward | 2026-11-03 |
| Q-046 | Starter characters | 4, one per role; the rest unlock through challenges and research data | 2026-11-03 |
| Q-047 | Extra modes | Endless (later, not launch) | 2026-11-03 |
| Q-048 | Ambition | Passion / learning project; release maybe later | 2026-11-03 |
| Q-049 | Base weapons at launch | **About 30** (≈35–45 Evolved weapons from 2–3 recipes each); more in updates | 2026-11-03 |
| Q-050 | Run length | **Accept ~35 min**; keep 6 waves per biome; waves average ~50 s, breaks ~30–45 s (whole-design review) | 2026-11-03 |
| Q-051 | Between-wave pacing | Level-up picks sit inside each player's shop panel. Once all but one player are ready (2P+), a countdown **nudges** the last one but never forces. An optional hard cap in settings, off by default | 2026-11-03 |
| Q-052 | Co-op XP and currency | **Scale XP and currency per kill by player count**, so every player gets the full XP of a kill and still ends around ~20 levels; per-player income stays flat | 2026-11-03 |
| Q-053 | Player count during a run | **Locked at run start.** An unplug pauses until the pad reconnects. Scaling uses the run's player count, never the alive count | 2026-11-03 |
| Q-054 | Solo revive and who pays | Solo: the charge triggers an **automatic second wind** (back up at partial HP after a short delay). Bought charges: **everyone chips in** (cost split across wallets) | 2026-11-03 |
| Q-055 | Revive input and implant actives | **Stand on the marker to channel** a revive (no button). **Implants are passive** (Q-007 stays dash-only). Layout: LT dash · RT focus/fire · LB interact · RB reserved | 2026-11-03 |
| Q-056 | Mouse and keyboard aiming | Aimed weapons fire at the cursor **only while fire is held**; otherwise the same auto fallback as a pad | 2026-11-03 |
| Q-057 | Implant and Evolved art | Implants: **one kit piece per strain per body slot** (~32). Evolved weapons: **unique models** (~35–45) | 2026-11-03 |
| Q-058 | Asset source | **AI-generated heavy** (e.g. the Blender AI 3D tools), with a style guide for consistency, a license/provenance ledger, and Steam AI-content disclosure if released | 2026-11-03 |
| Q-059 | Shared-camera limits | **Hard wall at max zoom-out**: nobody leaves the frame; arenas and objectives fit it; team-splitting wave types (Lockdown AI rooms, Escape sealing) get redesigned to fit one frame | 2026-11-03 |
| Q-060 | Mechanics vs. alive players | Mechanic requirements adapt to players still up (min(required, players up)); HP and spawns keep the run's player count | 2026-11-03 |
| Q-061 | 4-player revive pool | **4** (pool is now 1 / 2 / 3 / 4) | 2026-11-03 |
| Q-062 | Friendly fire placement | Top ascension level (A10: 25% damage, capped per hit) | 2026-11-03 |
| Q-063 | Wave hard limit | The wave ends as failed (no wave rewards); the run continues | 2026-11-03 |
| Q-064 | A player leaves for good | "Continue without Pn": their character stays out for the rest of the run; scaling keeps the run count; wallet frozen | 2026-11-03 |
| Q-065 | Revive-charge buy when someone is short | Split by who can pay: a short player pays what they can, the others cover the rest | 2026-11-03 |
| Q-066 | Camera zoom limit | **48 px** minimum player height at 1280×800 → max frame ≈ 46 × 33 units | 2026-11-03 |
| Q-067 | Weapon display | **Mixed**: auto weapons orbit the character; aimed and hybrid weapons are held and point where you aim | 2026-11-03 |
| Q-068 | AI 3D tool licensing | **Only tools licensed for worldwide commercial use**, even for blockouts (no Hunyuan3D) | 2026-11-03 |
| Q-069 | Slice weapons (12) | **The 12 parents of the slice's 6 recipes**: Security SMG, Railgun, Flare Pistol, Cryo Grenade, Cattle Prod, Bone Saw (firearm + melee); Spore Pod, Acid Sprayer, Incinerator, Attack Drone, Tesla Coil, Cryo Mine Layer (bio + tech). Recipes: the 5 drafted in `progression.md` + new **Flare Pistol + Cryo Mine Layer**. Accepted gap for the slice: no auto Thermal, no aimed Shock weapon | 2026-11-03 |
| Q-070 | Slice characters (4) | **Baseline** and **Bulwark** at the start; **Overclocked** (heat gauge) and **Cryo Failure** (element fill) unlockable (M4) | 2026-11-03 |
| Q-071 | Slice elite traits (3) | **Armored, hasted, explosive** (shielded later; the Shield projector covers shields in the slice) | 2026-11-03 |
| Q-072 | Image model license | **FLUX 3 Image Klein** (FLUX Kommunity License: outputs commercial while revenue < US$5M/yr) counts as OK under Q-068 for this project. Fallback if that ever changes: FLUX.2 [klein] 4B (Apache-2.0), one config line | 2026-11-03 |
| Q-074 | Disk for generation | Resolved: space was freed; all three assetgen stages are installed (~60 GB) with ~180 GB still free on C: | 2026-11-03 |
| Q-075 | Model style vs. the toon shader (M1 playtest F05/C3) | "make the models more minimal, less polygons (can redo the already created ones when we do a larger batch)". New briefs and the assetgen pipeline target **fewer polygons and fewer shapes**; Bulwark, Brute and Railgun are redone in the **next larger asset batch**, not now. Follow-up: art-director (style guide, `tools/assetgen` prompts and class budgets) | 2026-11-05 |
| Q-076 | Early-shop guarantee (M1 playtest F12/C10) | "The early shop should always have at least one weapon." Replaces the balance pass's build-set card. In data: `shop.json` `guaranteeWeaponThroughWave: 2` (shops after waves 1–2); systems-designer confirms which shops count as "early" in `docs/design/content/economy-m2.md` | 2026-11-05 |
| Q-077 | Slice strains (4) (M2 specs digest) | "those strains make sense." **Cryo, Myo, Volt, Neural**. Accepted gap: Thermal and Toxic weapons get no strain support in the slice | 2026-11-05 |
| Q-078 | Baseline exclusive mutation | "Yes". **Adaptive Cortex Serum** (Neural serum, Baseline only): +3% damage per strain held | 2026-11-05 |
| Q-079 | Can items be sold? | "No only weapons". **Items are permanent**; only weapons can be sold | 2026-11-05 |
| Q-080 | Napalm Lance guard | "follow proposal". Must reach **≥ 1.3× the pair's pack eDPS per slot**, measured against **T4 parents**; balance-analyst confirms | 2026-11-05 |
| Q-081 | M2 economy | `docs/design/content/economy-m2.md` **kept as proposed**. User asked for an **economy simulator** (part of an expanded balance simulator) to balance drop rate vs. growth rate: M2 Issue 18 in `docs/plan/issues/m2-build-craft.md` | 2026-11-05 |
| Q-082 | M2 QA plan calls (G01, G02) | **Nudge:** the 2P+ countdown never forces a ready (Q-051 stands; the build is fixed). **Twin buy:** with a full loadout, buying a weapon you hold at the same tier **combines into it** (free, like combine); with no twin it still says sell first | 2026-11-06 |
| Q-083 | Break button map and Ready input | "Break buttons seem fine." **(a)**: A/B/X/Y = Confirm/Back/Alt/Detail, LB/RB switch sections, READY is the last section | 2026-11-06 |
| Q-084 | Break structure | "Lets use modals to show more of the info for shop instead of scrolling text." **Tabbed sections PICKS · SHOP · LOADOUT · READY stay**; extra shop-card info (and the full stat sheet) opens in a **detail modal inside the player's panel**, not scrolling text lines | 2026-11-06 |
| Q-085 | Fusion result before discovery | "Yeah show the name, doesn't need to be that secret." **(a)**: owning both parents reveals the Evolved weapon's name, mode, parts and preview. Supersedes the "→ ???" rule in progression §4 / older ui-ux text | 2026-11-06 |
| Q-086 | In-wave build info (recap part) | "Wave intro recap should be very minimal." **Wave-intro recap stays, very minimal.** Build peek not answered: split to Q-087 | 2026-11-06 |
| Q-087 | In-wave build peek | "B for peek". **(b)**: **no in-wave build peek in M2**; build info lives in **Pause › Builds** only, no new in-wave input (Q-055 layout unchanged). Revisit only if playtests ask for it | 2026-11-06 |
| Q-088 | M2 UI direction (mockup review) | "Lets use icon instead of HATL." Implant slots show as **body-slot icons**, not letters. "Weapon ready status should just be visual on the character." **No HUD aimed arc / cooldown segments**; readiness shows on the character/weapon model. "Character should get a health bar as well." **In-world HP bar on each character.** "Lets also do a UI design work for the character select/player add." **Character select / player add UI pass** (ui-ux-designer, in progress) | 2026-11-06 |
| Q-089 | Character select layout | "yeah shared roster better". **(a)**: **one shared roster grid + 4 fixed player columns**; each player's cursor is a **corner bracket in their color + shape** on the roster tile. Slice: one row of 4 + Random; the two-row grid waits for M4 | 2026-11-06 |
| Q-090 | Who starts the run and sets difficulty | "A option for start run". **(a)**: the run **launches by itself once every joined player is ready**, after a **cancelable ~3 s countdown** (B cancels; a new join cancels); **any player edits the shared run setup** (difficulty; ascension once it exists) via Start, each change announced on screen. *game-director note (follows from (a), not the user's words):* the countdown names the difficulty ("Starting on HARD in 3 · Ⓑ cancels") so a late change can't slip through | 2026-11-06 |
