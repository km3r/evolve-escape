# Open questions (decision queue)

Owner: game-director · Last updated: 2026-11-13

Decisions that need the user. Agents add entries here instead of deciding big things themselves. **Bold** items block the most work.

## Open
| ID | Question | Blocks | Recommendation | Status |
|---|---|---|---|---|
| **Q-073** | **Generated model textures vs. palette swatches.** `docs/art/pipeline.md` §2 says to discard generated textures and UV faces to palette swatches; the user now wants AI textures for models. Options: (a) keep generated textures (snapped to the master palette, at class-sized resolution); (b) palette swatches only (AI textures only for concept/reference); (c) per class: generated textures for big organic hero pieces (characters, bosses, backgrounds), swatches for crowds, weapons and kit | art-director's style guide; assetgen recipes | **(c)**: crowds and kit stay cheap and consistent, hero pieces get detail. Needs the golden set to judge | Open (added 2026-11-03) |
| **Q-107** | **Do playtest scenario runs change the profile?** (ui-ux §18.10) Scenarios can skip to a boss or hand you fusable weapons. (a) no: the replay still saves, but no recipe discoveries, seen wave types, unlock progress or (M4) research; (b) yes, like any run; (c) discoveries count, unlocks and research don't | A fusion-bench scenario (it reveals recipes); M4 research | **(a)**: a scenario isn't a real run, and the tester's profile should keep reflecting normal play (built as (a) on `claude/main-menu-4e79dd`) | Open (added 2026-11-08) |
| **Q-111** | **How an Evolved weapon levels up** (detail of Q-109; systems-designer, progression.md §4.1). (a) **feed points**: points count in T1 copies (T1 1 · T2 2 · T3 4 · T4 8), any parent copy at any tier counts, E1/E2/E3 at 4/8/16 points; fusing two parents gives the sum, so every path to a level costs the same and no copy is wasted; (b) one parent copy at T2+ per level: simplest, but E3 = 8 T1-equivalents, so fusing high tiers becomes a trap; (c) one copy at the matching tier per level (T3 for E2, T4 for E3): consistent, but a specific T3/T4 card shows in ~4% of shops, bringing the slot juggling back | fusion build (C8) | **(a)** (the specs assume it) | Open (added 2026-11-13) |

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
| Q-091 | Soft limit and rewards | **XP and currency never shrink** past the soft limit (user: "Xp/ money shouldn't shrink"). The soft limit only ramps spawns | 2026-11-06 |
| Q-092 | What a failed wave costs | **Only the branch reward** (and a Hunt target's reward). User: "Only survival is needed to move on, but reward based on success of wave type." Earned XP and currency, the pull-in and Lockbox are kept | 2026-11-06 |
| Q-093 | Failed wave and the Exchange | **Failing doesn't close the shop**: the Exchange (trading) still opens after a failed wave (user: "No failing doesn't close the shop.") | 2026-11-06 |
| Q-094 | Boss time limits | **A hard limit for both** bosses (user: "Hard limit for both"): the Warden (~150 s, withdraws, wave failed, run continues) and the Lockdown AI (level-boss-designer proposes its limit and what a failed biome boss means) | 2026-11-06 |
| Q-095 | Two boss knobs | **Yes to both** (user): Lockdown AI anti-stall (after 3 failed syncs in a row, one terminal fewer, min 1) and the Warden's Overheat window (+25% damage taken for 60 f after each sweep) | 2026-11-06 |
| Q-096 | Containment's shape | **Accept** 5 of 6 wave types per run and a 5-arena pool; run length and frequency are tuned later (user: "we can tweak exact run length and frequency later") | 2026-11-06 |
| Q-097 | 3–4P objective scaling | **Scale mechanics to the number of players intelligently** (user): more things to do (+1 Hunt target / +1 vent at 3P+), not only spongier ones | 2026-11-06 |
| Q-098 | Hold with part of the team | **`0.5 + 0.5 × k/A`**, one meter per Hold zone, all must fill (user: "that makes sense for hold") | 2026-11-06 |
| Q-099 | Farming before the soft limit | **Farming is fine**, but add a **small time bonus** for clearing an untimed wave quickly to discourage it (user: "farming is fine, but maybe have small time bonus to discourage"). Numbers: difficulty-designer | 2026-11-06 |
| Q-100 | M3 UI (ui-ux.md §11–§17, UQ-1–UQ-5) | User 2026-11-06. **UQ-1:** one **shared** vote screen, each player selects with their own colour ("One shared screen, can use a unique color per player to allow each to select"). **UQ-2:** an always-on **timer track**, but clearly marked as a limit warning, distinct from a Survive timer ("Timer track, but make sure it's clear it's a warn vs survival one"). **UQ-3:** edge pointers + combat-designer frames Hunt targets and the Escape pad ("follow proposal"). **UQ-4:** **one player** confirms to leave results. **UQ-5:** you can ready without voting. **Vote grace: keep the ~10 s grace for now** ("Keep the grace for now") | 2026-11-06 |
| Q-101 | When to pay the architecture debt (`docs/tech/2026-11-07-architecture-review-m3.md`) | User 2026-11-07 ("yeah that makes sense"): **(b)** each refactor becomes a prerequisite issue of the milestone that needs it: R2 (spawning/budget out of World) and the remaining quick wins at the start of M4; R3 (generic arena features + named layouts) and R4 (run controller, break actions at tick boundaries) before the M5 co-op and boss work. Revisit if Biome 2 content starts before M5. R1 is done | 2026-11-07 |
| Q-102 | Profile IDs whose content isn't installed | User 2026-11-07 ("yeah keep them dormant"): **(a)** keep them dormant and write them back on save, so reinstalling an add-on restores its unlocks and discoveries | 2026-11-07 |
| Q-103 | What clearing a boss pays (QA G04) | User 2026-11-08 ("Free item pick"): **(b)** a boss clear pays a **free item pick** (the Bonus item pick: 3 cards, at least one uncommon), for the mini-boss and the biome boss alike; a withdraw at the hard limit loses it. Data: a fixed slot's `reward` (`biomes/*.json`). The biome boss's pick matters once later biomes follow it | 2026-11-08 |
| Q-104 | Title screen and who becomes P1 (ui-ux §18.1) | User 2026-11-08 ("Press any button screen is right"): **(b)** a "Press any button" title comes first, as approved in §6.1; the device that pressed it joins select as ● P1. Combined with Q-105, that device does **not** own the menu. If a different device confirms PLAY, it joins next | 2026-11-08 |
| Q-105 | Who drives the shared main menu (ui-ux §18.2) | User 2026-11-08 ("Any player can control"): **(a)** any connected device moves the one focus and confirms; fixed device order breaks same-frame ties | 2026-11-08 |
| Q-106 | Settings the HUD doesn't support yet (ui-ux §18.5) | User 2026-11-08 ("Coming later sounds good"): **(a)** no rows; one grey "Coming later: …" line until each one's HUD support lands | 2026-11-08 |
| Q-108 | Heal pickups in waves (M3 playtest F11) | User 2026-11-13 ("heals are rare drops, note down for items or stats to impact rate/heal amount"): heal pickups are **rare drops** (shared: heals players nearby, per Q-028/coop.md); the drop chance and heal amount are stats (`stat/heal-drop-chance`, `stat/heal-pickup-power`) that items and stat picks can raise later. systems-designer specs and registers them | 2026-11-13 |
| Q-109 | Fusion rework (M3 playtest F12, F13) | User 2026-11-13 ("both fusion ideas sound good"): **(d)** fuse from the shop (buying a recipe partner of a held weapon can fuse straight in, no free slot needed) **and** Evolved tiers (an Evolved weapon starts lower and tiers up when a parent part is fed back in). Supersedes Q-015's "Evolved is the top tier, never re-fused" for tiering (recipe-to-recipe re-fusion stays banned). Evolved power gets a balance-analyst pass (the jump was too big) | 2026-11-13 |
| Q-110 | Serums and implants (M3 playtest F14) | User 2026-11-13 ("lets do a starting implant then serum before wave one, make sure the implants are clearly better then serums, keep the mixed"): before wave 1 each player picks **an implant, then a serum** (two pre-run picks); level-up mutation picks **keep the mixed offer** (2 serums + 1 implant); **implants are clearly stronger than serums** (balance-analyst sets the gap; cards show the kind clearly, C3) | 2026-11-13 |
