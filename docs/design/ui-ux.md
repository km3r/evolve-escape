# UI / UX

Status: Approved (user, 2026-11-06) · Owner: ui-ux-designer · Last updated: 2026-12-30

> **M3 addition: §11–§17 Approved (user, 2026-11-07)**, including the ~20 s vote-board timer and the 2 s results countdown (M3 Issue 1: objective line, choice-point vote, boss UI, solo second wind, results screen). §1–§10 stay Approved as they are; where §11–§17 would change an approved line, they say so and the approved text stands until the user signs off.
>
> **M3 playtest changes: §19 Proposed (2026-11-13)** from the debrief's approved C2–C6, BUG-0009/0010 and Q-108–Q-110. Approved lines that §19 changes carry a "**→ §19.x (Proposed)**" pointer; the only in-place edit is the role word ANY → BALANCED (the user's own word, C3).
>
> **M4: §20 Proposed (2026-11-13)**: difficulty pick and display, locked content in select, results research/challenge/NEW UNLOCK, the Lab, challenge completion, the accessibility subset (flash reduction, reduced motion, text size, colour-blind check). Approved lines it changes carry "**→ §20.x (Proposed)**" pointers. User questions Q-116 to Q-118.
>
> **Build legibility (playtest F14): §21 Proposed (2026-11-16)**: icon language (strain chips, family tags, pairing marks), the build lint, and the HELP "Icons at a glance" legend.
>
> **M5 co-op: §22 Proposed (2026-11-17, M5 Issue 1)**: revive marker and charge counter, team charge buys, the Exchange TRADE section and request banner, continue without Pn (+ `ui/pause-menu.md` §9), the proc-chain debug overlay. Draft questions Q-157 to Q-159.
>
> **N1: §23 Approved (user, 2026-12-04; N1 Issue 1 → Issue 29)**: new-game load order (picks before any stage frame). **§24 Approved (user, 2026-12-11)**: the UI design system (tokens, type, components, router, `ui-matrix`, icon atlas, font, gallery) lives in [`ui/design-system.md`](ui/design-system.md) (N1 Issues 19–22).
>
> **Codex: §25 Proposed (2026-12-28)**: the main menu's CODEX page. Locked entries show "???" (Q-200, decided).

Covers the in-wave HUD, the between-wave **break** (picks, shop, loadout crafting, ready; trades and vote later), **title, join and character select**, devices and accessibility for 1–4 players on one shared screen. Per-screen specs split out into `docs/design/ui/` once a screen is Approved. Numbers here are intent and ranges; tunable values live in data (`registries/`, run definitions).

## 1. Global rules
| Rule | Value |
|---|---|
| **Safe zone** | in-wave HUD inside a **5%** inset (TV overscan). Break and menu screens: backgrounds may bleed to the edge, text and focusable content stay inside a **3%** inset (38 × 24 px at 1280×800) (proposal). Setting *Screen margin* 0–5% moves both |
| **Text sizes** (% of screen height; px at 800p · 1080p) | min **2.8%** (22 · 30) · body 3.0–3.3% (24–26 · 32–36) · card name 3.3% (26 · 36) · numbers/headings 3.75% (30 · 40) · titles 4.5% (36 · 49). Nothing below min, at any player count |
| **Icon sizes** | in-wave 4.5% (36 px @800p) · break card details 3.3% (26 px) |
| **Test targets** | 1280×800 (Deck, binding case), 1280×720, 1920×1080, at 2.5 m from a 50" TV; text scale 100/125/150% |
| **No color alone** | every color-coded thing also has a shape, glyph or text |
| **Input hints** | glyphs match each player's own device (Xbox, PlayStation, Deck, KBM) in that player's panel |
| **Sim is the source** | every preview (stat deltas, DPS estimate, fuse result, fee/refund, "can buy?") is a sim-core query, never UI math (§9) |
| **Losses are never hidden** | a ▼ change or "you lose" line is always on the card or its summary line, never only inside a modal |
| **No scrolling text** (Q-084) | panels show cards + a 1–2 line summary; everything else opens in a **modal with pages**. Nothing in break or menus scrolls with RS |
| **Modals stay home** | a player's modal sits inside that player's panel or column; it never covers another player's panel or the shared strip/roster |

## 2. Identity and palette (art-director's style guide owns final hex values)
Shape families never overlap: **players = solid geometric shapes**, **elements = pictograms**, **reactions = pictograms with a frame**, **body slots = human-silhouette pictograms**, **weapon mode = badge**.

### Players (color + shape, always both)
| Slot | Shape | Color (style guide §5 = build `WorldView.PlayerColors`) | Where it shows |
|---|---|---|---|
| P1 | ● circle | blue `#4A90FF` | ground ring + shape marker, in-world HP bar outline, corner panel frame, break panel frame, select column frame + roster bracket, cursor/reticle, vote marker, damage-number outline, owned pickups, revive marker, thin projectile trail |
| P2 | ▲ triangle | amber `#FFB020` | same |
| P3 | ■ square | mint `#3FE0A0` | same |
| P4 | ◆ diamond | violet `#B070FF` | same |
- **2026-11-06:** adopted the art/build set (one set in docs and build). **TBD (art + ui):** protan/deutan/tritan + greyscale check. Watch: amber P2 vs pickup gold `#FFC83D` (so currency in panels is a **white number + coin glyph**, never gold text), mint P3 vs Toxic/Cryo cores. Shapes carry identity if hues collide.
- Player color only appears as **thin lines, outlines and frames**, never large fills. Panel text is white/grey, not player-tinted.
- Duplicate characters are allowed; slot color + shape carries identity.
- Colorblind modes swap hues but **never the shapes**.

### Body-slot icons (implant slots; never the letters H/A/T/L)
One pictogram set, drawn on a 24 × 32 grid: a plain front-facing human silhouette in outline with **one region filled**.
| Icon | Filled region | Used for |
|---|---|---|
| **Head** | the head circle | Targeting Eye, Taunt Gland, Synapse Relay |
| **Arms** | both arms | Hydra Gland, Cryo Lattice |
| **Torso** | the chest block | Reactive Plating, Shard Spine, Discharge Coil |
| **Legs** | both legs | Spring Tendons, Frost Treads |
| **Body map** | every occupied slot filled at once | where space is tight: 1P in-wave strip, 4P header minis |
- States: occupied = region solid white · empty = region dashed outline · about to be replaced (§5.6) = region hatched + ⚠.
- Sizes: ≥ 26 px tall in the break, 36 px in waves. Icon only on tiles, build column and header minis; icon + word ("{arms} ARMS") on pick-card badges at 1P/2P and in every modal.
- White/grey only (no strain color; strain shows as a chip next to it). In this doc's wireframes: `{head}` `{arms}` `{torso}` `{legs}` `{body}`.

### Elements, statuses and reactions
Element glyphs and core colors: style guide §5 (Thermal flame · Cryo hex shard · Shock zigzag · Toxic droplets). Reactions use a glyph in a hex frame (Shatter cracked shard, Combust burst, Conduct chain link, Thermal shock split shield, Overload pulse rings, Frostbite jagged droplet).
- **Fill vs native element** (break only): native = solid glyph; filled (from a mutation or character, `progression.md` §3.3) = glyph in a **dashed circle**; the detail modal names the source ("Cryo · from Coolant Serum"). A replace that removes a fill is visible before it happens (§5.6).
- **Status icons over enemies:** regular enemies none (shader states, art §10); elites/bosses/Hunt targets a pip row (max 4 + non-element statuses such as Brittle, §10). Setting *Status icons*: Elites only (default) / All / Off.

### Weapon mode badge (top-left of every weapon card and tile)
| Mode | Badge | Card corners |
|---|---|---|
| `mode:auto` | ⟳ "AUTO" | rounded |
| `mode:aimed` | ⌖ "AIMED" | notched |
| `mode:hybrid` | ⟳│⌖ "HYBRID" | rounded top, notched bottom |
| `tier:evolved` | adds a double frame + "EVOLVED" (**→ §19.8 (Proposed):** tier label E1–E3) | — |

Hybrid help line: "Fires on its own; aim it for its hand part. Counts as auto and aimed for mutations, at half strength."

### Team-role icons (character select)
Tank shield · Damage crosshair · Support cross in a circle · Control spiral · **Balanced** (Baseline; role ID `any`, word changed from "ANY" by the user 2026-11-13, §19.2) four small dots (assumption; art draws them). Never solid geometric (those are players), never an element pictogram. Always with the role word, which comes from the role registry's `displayName`, never the upper-cased ID.

## 3. Controls in waves
| Action | Pad (Q-055) | KBM (Q-056) |
|---|---|---|
| Move | left stick | WASD |
| Aim aimed weapons | right stick | mouse cursor |
| Focus / fire | **RT** | **LMB held** (released = auto fallback) |
| Dash | **LT** | Space |
| Interact | **LB** | E |
| Reserved | **RB** | RMB |
| Pause | Start / Menu (any player) | Esc |
| View | **unused in waves** (no build peek in M2, Q-087 decided) | Tab unused |
| Revive | stand on the marker, no button | same |
- Hints never show RB or A in combat. Interactables show "LB"/"E" in the player's color only while in range.
- Per-player options (Q-043): remap everything, hold/toggle for RT and LMB, deadzones, aim assist. One KBM player max (assumption).

## 4. In-wave HUD
**Priority:** (1) own HP, (2) what's about to hurt you (art), (3) weapon readiness, on the model, (4) wave objective + timer, (5) currency, (6) team revive charges, (7) level-up pending badge.

```
+--------------------------------- 5% safe zone ----------------------------------+
| [● P1 Baseline]                [ WAVE 7 · HUNT · 0:42 ]               [P2 ▲ ...]|
| [HP ▓▓▓▓▓░░ 84  ◎120  ⇧2]      [ elite 0/1   ⚕ ×2   ]                           |
| (★ Neural 2) ← wave-intro chip: 2 s, only if a set or Evolved changed            |
|                           ▕▓▓▓▓▓▓░░▏ ← in-world HP bar (Auto: hidden at full HP) |
|                           ▕▓▓▓░░░░▏  ← character gauge (Overclocked heat only)   |
|                            (character · held weapon glows when ready)            |
|                          ◯● ← identity ring = dash ring                          |
|                 [⚕▲]  ← revive marker of out player P2                          |
| [■ P3 ...]                                                          [◆ P4 ...] |
+---------------------------------------------------------------------------------+
```
- **Corner panel** (≤ 18% width × 9% height): shape + character, HP bar + **number**, currency, `⇧n` queued picks. Nothing else in waves at 2–4P. 1P uses only the top-left. Corner text 22 px minimum (today 20 px).
- **Top center:** wave number, type, timer/progress, team revive charges `⚕ ×n`; boss bar below it.

### Near-character widget budget: max 3
| # | Widget | Shows | Rule |
|---|---|---|---|
| 1 | **Identity + dash ring** | player color ring, shape marker in front; fills while dash cools | always |
| 2 | **In-world HP bar** | current HP of this character | per setting (below); always while low |
| 3 | **Character gauge** | one character mechanic (Overclocked heat + 80% notch), stacked right under the HP bar | only if the character has one, only when > 0 |
- **No HUD for weapon readiness** (user, 2026-11-06). Aimed charge, cooldowns and hybrid hand-part readiness show **on the character/weapon model** (below). The combat-owned owner-color aim line stays as the aim-state cue (`combat-and-controls.md`): bright while aiming, dimmed in fallback.
- Player statuses and buffs (Reactive Plating, Taunt aura) read from VFX (§10), not new widgets.

### In-world HP bar
| Property | Spec (800p, at the 48 px minimum player height, Q-066) |
|---|---|
| Position | centered above the head: anchored to the rig's head socket at base silhouette + 6 px (head implants that grow the silhouette never move it). Flips under the feet ring when it would leave the screen top |
| Size | 42 × 8 px outer: 1.5 px outline in the **player color**, 1 px dark gap, 4 px fill. Scales with zoom: width = 0.85–0.9 × player height, clamped 42–64 px |
| Fill | white `#F2F2F2` on 50% black; quarter ticks (1 px dark). Damage: the lost chunk stays light grey 0.4 s then drains. Heal: grows, no flash. Never red/green (color alone; hostile red reserved) |
| Low HP (≤ data `lowHpFraction`, ~25–30%) | always visible; fill pulses 70↔100% opacity at 1 Hz (no flash, flash-reduction safe); the corner panel bar pulses the same |
| Visibility setting *Character HP bars* (global) | **Auto** (default): shown while HP < max and for 2 s after any change, always when low · Always · Off. At 4P with everyone healthy, no bars show (pillar 1) |
| vs corner panel | **both**: the in-world bar is the glance; the corner keeps the exact number, currency and picks |
| Out | bar hidden; the revive marker replaces it. On revive it shows the return HP for 2 s |
| Solo second wind | bar hidden while the countdown ring runs; then shows the partial HP |
| Overlap | bars draw above world and player VFX, under the HUD; stacked players sort by screen y (nearer on top); damage numbers spawn above the bar |
| Shields (later) | TBD: a hollow segment after the fill |

### Weapon readiness on the model (asks to art, §10)
| Weapon state | On the model | Rule |
|---|---|---|
| Aimed, **charging** (Railgun) | the held weapon's emissive strip fills along the barrel in 3 steps; a 6-frame **ready glint** at the muzzle when full | brightness and motion, not hue (colorblind-safe); element = the glow's core color as usual |
| Aimed, **cooling down** (Cryo Grenade, Flare Pistol) | emissive dim while cooling; brightens + ready glint when ready | — |
| Aimed, **fallback** (stick idle) | held weapon at low emissive; no owner aim line | matches the combat fallback (charges don't build) |
| Hybrid **hand part** (Coilgun charge, Shatter Baton slam, Cryoflare flare) | the hand-part emitter on the held model glows as it readies (coils light up, baton head glows, flare chamber lights) + ready glint | the auto part shows nothing |
| Auto (orbiting) | nothing: they fire on their own | — |
| Dash | identity ring (widget 1) | not a weapon |
- Must read at 48 px player height; the glint is the motion cue that carries it. Option *Ready glint*: Normal / Strong (bigger glint + outline pulse; flash-reduction aware) (proposal). Audio: a soft "charged" tick (audio-designer).

### Build-craft info during waves (M2)
Builds only change in the break, so waves show build state **once, at the wave intro**, then get out of the way.
| What | 1P | 2–4P | Where else |
|---|---|---|---|
| **Wave-intro recap** (very minimal, user) | during the 3-s "WAVE n" intro, **at most one chip per player** by their corner panel, 2 s, 24 px text, 36 px tall: icon + ≤ 12 characters. Only for: a set bonus **ON** "★ Myo 2", a set bonus **OFF** "☆̸ Myo 2", a **new Evolved weapon** held "▣ Coilgun" (double-frame icon). No stat text, no set descriptions. Priority: OFF > Evolved > ON. Nothing changed = no chip | same, in each corner | Pause › Builds |
| Implant slots, strain counts + ★ | **build strip** under the corner panel: `{body}` map (36 px) + strain chips "Neural 2★ Myo 1" at 60% opacity (1P corner budget 18% × 14%) | none | Pause › Builds |
| Hybrids | readiness on the model (above) | same | art cues §10 |
| Element fills | none (projectile cores show elements, art §6) | none | break tiles (§2) |
| Set-bonus triggers (Myo 3 shockwave, Cryo 3 Brittle) | world VFX only (§10) | same | — |
| **Pause › Builds** (the only full build view in waves; no build peek, Q-087 decided) | the Build sheet (§5.4) at full size | each player's sheet in their half/quadrant; each pages their own with LB/RB | — |
- Settings: *Build strip* **Off** / On (off by default since the simplify pass, `ui/mockups.md` S) · *Wave-intro recap* On / Off (global).

### Revive (M5; Q-055, Q-038, Q-054)
**→ §22.1 (Proposed 2026-11-17, M5 Issue 1):** full marker, channel, locked, layer-order, counter and corner-panel spec.
| State | Shows |
|---|---|
| Player out (2P+) | corner panel grey "OUT · spectating"; in-world HP bar hidden; **revive marker** (shape, color, ⚕) with a dashed ring = revive radius |
| Teammate in the ring | channel ring fills (~2 s), reviver shape ticks; one segment per reviver |
| Revive done | `⚕` flies from the counter to the marker; HP bar shows the return HP |
| 0 charges | marker ⚕ crossed out, "Back at wave end" |
| Solo second wind | `⚕` icon by the corner HP bar; at 0 HP a countdown ring at the character + slow desaturate (no flash), "SECOND WIND" |

### Damage numbers
Off / **Own only** (own near zone, radius ≈ 25% of screen height) / All / Merged (one total per enemy per 0.5 s). Defaults 1–2P All, 3–4P Own only. DoT ticks merge; cap ~40 on screen; crits and reactions first.
- Objective target HP bars **→ §19.1**, heal pickups and their HUD cue **→ §19.9** (both Proposed).

## 5. The break (M2 build-craft screens)
### 5.1 Flow
```
wave ends ─► "WAVE CLEAR" ~1.5 s ─► panels slide in (0.3 s); arena frozen behind, dimmed
          ─► each player, at their own pace, in their own panel: PICKS · SHOP · LOADOUT · READY
          ─► all ready ─► (choice-point vote, M3) ─► "WAVE n" intro 3 s (+ recap chips) ─► wave
```
- **Arena behind:** frozen by the sim; rendered at ~30% brightness, desaturated (no blur: iGPU). Corner HUD hidden (panel headers replace it). Panels are 92% opaque.
- Picks come first so the shop's previews include them. Picks can be left: they carry over (core-loop).
- Ready players **can keep acting** (G05): they stay ready; the header keeps "✔ READY".

### 5.2 Layouts by player count (1280×800; 1080p scales by height, extra 16:9 width widens cards, never adds cards)
| Players | Panels | Shared info | Panel content box |
|---|---|---|---|
| 1 | one full-screen panel: section body left (800 px), **build column** right (380 px: implants, strains, key stats as a summary) | in the header | 1204 × 752 |
| 2 | left / right **tall halves** | top strip, 36 px | 596 × 708 each |
| 3 | three quadrants (P1 TL, P2 TR, P3 BL); BR quadrant = shared: next wave, big ready list, nudge, team glance (each player's ★ sets + Evolved) (assumption) | BR quadrant | 596 × 352 |
| 4 | four quadrants | **center strip**, 36 px | 596 × 352 each |

Shared info: next wave + type, who is ready (shapes with ✔ / …), nudge countdown, hard-cap timer if on, revive charges (M5), "choice point next" (M3).

**One section model at every player count** (a player learns it once); bigger panels show more of it at once, not a different structure. Extra info is always a **detail modal** (§5.4). Prices and values are illustrative (data decides).

**1P** (SHOP focused on Attack Drone)
```
+-- ● P1 Baseline · Lv 6 ▓▓░ · ◎ 86 ---------------- next: WAVE 3/3 SURVIVE · ☐ READY --+
| LB  PICKS ✓ · [SHOP] · LOADOUT ⛓1 · READY  RB    | BUILD                               |
| ┌⟳ AUTO   ┐┌⟳ AUTO  ⛓┐┌ ITEM     ┐┌ ITEM   🔒┐   | {head}  Targeting Eye   Neural      |
| │Security ││Attack   ││Recipe    ││Ballistics│   | {arms}  Hydra Gland     Neural      |
| │SMG   T1 ││Drone  T1││Scanner   ││Chip      │   | {torso} —                           |
| │$23 twin ││$31 FUSES││$42 perm. ││$24       │   | {legs}  Spring Tendons  Myo         |
| └─────────┘└─────────┘└──────────┘└──────────┘   | Neural 2★ · Myo 1                   |
| [ ↻ Reroll $4 · then $6 ]                        | Max HP 100 · Armor 0 · Damage 0%    |
| Attack Drone T1 · auto summon · ≈ 21 DPS (est.)  | Attack speed 0% · Tech dmg 10%      |
| ⛓ + your Security SMG → Gunship Drone            | Weapons 3/4 → 4/4 ▲                 |
| [⌖Railgun T2][⟳Tesla Coil T2 ϟ][⟳SMG T1][ — ]    |                                     |
| Ⓐ Buy   Ⓧ Lock   Ⓨ Details   ⧉ Build   LB/RB Section   hold Ⓧ on a weapon: Sell       |
+----------------------------------------------------------------------------------------+
```
- **1P build column** = summary only: 4 implant rows (slot icon, name, strain), strain chips, **key stats** (Max HP, Armor, Damage, Attack speed, Crit, Move speed) plus **every stat the focused thing changes** (before → after; losses first). No "+n more", no scrolling: the full sheet is the Build sheet modal (§5.4).

**2P** (P1 ready and still crafting, G05; P2 in the implant confirm with the nudge at 0)
```
+== next WAVE 3/3 SURVIVE ·  ● ✔  ▲ …  · waiting on ▲ P2 =================================+
+-- ● P1 Baseline ◎86 Lv6 ✔ READY ------+ +-- ▲ P2 Bulwark ◎54 Lv6 ☐ ------------------+
| PICKS · SHOP · [LOADOUT ⛓1] · READY ✔ | | everyone else is ready and waiting on you  |
| FUSE Railgun T2 + Tesla Coil T2       | | ╔ REPLACE {head} HEAD IMPLANT? ═══════════╗ |
|  → ⟳│⌖ HYBRID · COILGUN · EVOLVED     | | ║ Taunt Gland → Synapse Relay (Volt)      ║ |
|  hand: charged beam, pierce 6         | | ║ You lose: Taunt Gland · Myo 2 → 1       ║ |
|  idle: arc to nearest (≤ 7 m)         | | ║  Myo 2-set OFF: +4 armor.               ║ |
|  ≈ 1.4× Railgun T2 by hand (est.)     | | ║ You gain: Volt 0 → 1                    ║ |
|  Weapons 3/4 → 2/4                    | | ║ Armor 6 → 2 ▼−4 · Chain jumps 0 → 1 ▲+1 ║ |
|  Fee $46 · refund $0 · ◎86 → ◎40      | | ╚═════════════════════════════════════════╝ |
| [⌖Rail T2][⟳Tesla T2ϟ][⟳SMG T1][ — ]  | | [⟳Bone Saw T2][⟳Prod T1ϟ][ — ][ — ]        |
| {head}Eye {arms}Hydra {legs}Spring    | | {head}Taunt {torso}Plating · Myo 2★        |
| hold Ⓐ Fuse   Ⓑ Back                  | | hold Ⓐ Replace   Ⓑ Keep Taunt Gland        |
+---------------------------------------+ +--------------------------------------------+
```
**4P** (two of four quadrants + the center strip)
```
+- ● P1 Baseline ◎86 Lv6 ⌖2⟳2⟳1· {body} ✔ -+ +- ◆ P4 Overclocked ◎25 Lv5 ⟳1⌖2⟳1⟳2 {body} ☐ -+
| PICKS · [SHOP] · LOADOUT⛓ · READY ✔       | | everyone else is ready and waiting on you     |
| [⟳SMG   ][⟳Drone ⛓][ITEM   ][ITEM 🔒]     | | PICKS · [SHOP] · LOADOUT · READY              |
| [T1 $23 ][T1 $31   ][Scanner][Ballist]    | | [⟳Tesla ][⌖Flare ][ITEM    ][⟳SMG   ]        |
| [twin   ][FUSES    ][$42    ][$24    ]    | | [T1 ⊘FULL][T1 ⊘FULL][Lockbox⊘$23][→T2]      |
| [↻ $4]  Drone T1 · ⛓ + SMG → Gunship      | | [↻ $4]  Loadout full · sell first             |
| Ⓐ Buy  Ⓧ Lock  Ⓨ Details  ⧉ Build         | | Ⓐ Buy  Ⓧ Lock  Ⓨ Details  ⧉ Build             |
+== next WAVE 3/3 SURVIVE · ● ✔  ▲ ✔  ■ ✔  ◆ … · waiting on ◆ P4 ==============================+
```

### 5.3 Panel anatomy and focus
| Part | Content | Rule |
|---|---|---|
| **Header** (fixed) | shape + "P1" + character · `◎ 86` (◎ = coin glyph, white; written `$` in this doc) · Lv + XP bar · **ready chip** (☐ / ✔ READY; **→ §19.4 (Proposed):** a focusable button, ↑ from any section) · at 4P: mini loadout (4 mode icons + tier digit) + `{body}` map | never covered; the 2P+ nudge banner sits under it |
| **Section strip** | `LB  PICKS ⇧1 · SHOP · LOADOUT ⛓1 · READY  RB` | badges: ⇧n picks waiting (✓ none), ⛓n crafts possible now, ✔ ready |
| **Section body** | the section's cards and rows | d-pad grid |
| **Summary lines** | focused thing: name + behaviour, then the one most important preview (ribbon/compare or the top delta; a loss always wins) | 1P 2 lines · 2P 2 · 3P/4P 1 |
| **Build strip** (1P column, 2P bottom) | weapon tiles, implant slot icons + short names, strain chips | 4P: header minis only; ⧉ shows all |
| **Hint bar** | device glyphs for the focused thing | ≤ 4 actions at 4P |

**Focus rules**
- **LB/RB** = previous/next section, **no wrap**: RB always ends on READY, so "RB RB RB A" readies from anywhere. Inside a modal LB/RB page instead.
- **D-pad / LS** moves inside a section on a grid of rows (cards row → button row → tiles row); no wrap; LS repeats after 0.35 s hold (≈ 8/s).
- **Opening focus:** PICKS card 1 if a pick waits, else SHOP card 1. After the last pick resolves, focus moves to SHOP card 1 (0.3 s slide).
- **Focus memory** per section per player, for the break; reset at the next break. Modal page memory too (clamped to the new content).
- **Bought / gone:** the card leaves a non-focusable "SOLD" ghost (positions stay stable); focus moves right, else left, else to the Reroll button.
- **Empty sections stay** (stable tab positions): PICKS "No picks waiting", LOADOUT "No combines or fusions yet" + hints.
- **KBM:** cursor confined to the player's panel; hover = focus, click = confirm, right-click = Alt, wheel = page in a modal; keys as in §7.

### 5.4 Detail modals (Q-084: "modals … instead of scrolling text")
**Y (Detail)** on any focused card, tile or craft entry opens its detail modal. **View / C** opens the **Build sheet** from anywhere in the break (Y in READY does too).

| Layout | Modal box at 800p | Covers | Stays visible | Pages (weapon / Build sheet) |
|---|---|---|---|---|
| 1P | **784 × 592** at x 46, y 120 | section body | header, section strip, **build column** (rows the focused thing changes highlighted, before → after), hint bar | 1 / 2 |
| 2P | **580 × 608** at panel x + 8, y 116 (−32 under a nudge banner) | section strip + body + build strip of that half | header, nudge banner, hint bar | 1–2 / 2 |
| 3P / 4P | **580 × 272** at quadrant x + 8, quadrant y + 42 | strip + body of that quadrant | header, hint bar; other quadrants and the shared strip untouched | 2–3 / 3–4 |
| any, 125–150% text | same boxes | | | +1–2 pages (auto-paginated, never scrolled) |

**→ §19.4 (Proposed):** the 1P and 2P boxes shrink to a content-fit height (playtest F23 "weapon detail popup a little too big").

- **Look:** 96% opaque dark panel, 2 px frame in the player color, title row (mode badge, name, tier, element, price right, page dots "● ○"), section labels 22 px grey caps, body 22–24 px white. Open/close 0.12 s fade (instant with reduced motion). The section behind dims to 40%.
- **Pagination rule:** page 1 always holds what decides the purchase: behaviour, DPS estimate, every **loss**, the twin/combine/fuse line. Later pages: mutations that apply in full, recipes and hints, tags.

| Input in a detail modal | Pad | KBM | Does |
|---|---|---|---|
| Confirm | A | Enter / click | the card's own action: **Buy** (shop), **Pick** (picks; an implant replace swaps to the replace confirm §5.6), **open craft preview** (loadout entry). Then the modal closes; focus follows §5.3. A disabled action shows its reason in the hint bar ("need $7", "Loadout full · sell first") |
| Alt / hold Alt | X / hold X | L, right-click / hold L | same as on the card: Lock (modal stays, 🔒 updates) · Sell on an owned tile (hold) |
| Back | B | Backspace / click outside the modal | close, focus stays on the card |
| Detail | Y | Tab | close (toggle) |
| Page | LB / RB | Q / E, wheel | previous / next page, no wrap |
| Neighbour | d-pad ← → / LS | ← → / A D | previous / next card or tile in the same row; the modal stays open and swaps content (compare offers without closing) |
| Build sheet | View | C | opens the Build sheet over this modal; B returns |

**Contents by type** (sim queries §9)
| Modal | Contents (in page order) |
|---|---|
| **Weapon offer** | mode badge, name, tier, element (native/filled + source), price · what it does (one sentence + delivery, rate, range, family) · **≈ DPS with your stats (est.)** vs your best same-mode weapon · twin/combine line ("you own Security SMG T1 → combines to T2, free") · slots "Weapons 3/4 → 4/4" · **with your build**: each owned mutation/item that touches it, ✓ full / ½ (hybrid) / ✗ with the reason · **fuses with**: partners you own (Evolved name, mode, parts, "needs both T2+", fee) (Q-085), other partners as hints · tags |
| **Item offer** | full effect text · every stat before → after · unique/permanent/stack · ★ "applies to your 2 tech weapons" |
| **Stat card** | full before → after for the stat, tier pips, and any derived value (e.g. Armor % from `a/(a+15)`) |
| **Serum / implant card** | card text · `{slot}` + slot word (implant) · strain count before → after, the set text gained (and lost) · fills it adds or removes · trade-off ▼ · all stat deltas · "replaces Hydra Gland" with what that loses |
| **Owned weapon tile** | tier, mode, element (native/filled + source) · DPS (est.) · tags · sell value "+$9" (hold X sells here) · crafts possible now and blocked ones with reasons · recipe hints |
| **Craft entry** | opens the craft preview (§5.8) directly: it already is a modal |
| **Build sheet** (View / C) | page 1 BUILD: weapon tiles, 4 implant rows (`{slot}` icon, name, strain, one-line effect), strains with count, ★ active set text and next set text, items × n · pages 2+ STATS: the stat registry in four groups (Survival · Offense · Utility · Team), two columns at 1P/2P, one group per page at 3P/4P. With a card focused, rows it changes show before → after, header "with: Riot Vest" |

**Example, 1P weapon modal** (Attack Drone T1; P1 owns Railgun T2, Tesla Coil T2, Security SMG T1, Power Cell)
```
╔ ⟳ AUTO · ATTACK DRONE · T1 · tech · no element ═══════════ ◎ 31 ╗
║ ◀  A drone flies with you and shoots the nearest enemy.         ▶ ║
║    summon · 2 shots/s · range 8 m                                 ║
║ ≈ 21 DPS with your stats (est.) · your best auto: Tesla Coil T2 ≈ 41
║ Weapons 3/4 → 4/4                                                 ║
║ WITH YOUR BUILD                                                   ║
║  ✓ Power Cell · tech +10%       ✓ Targeting Eye {head} · focus    ║
║  ✗ Hydra Gland {arms} · aimed projectiles only                    ║
║  ✗ Neural 2★ · aimed weapons only                                 ║
║ FUSES WITH                                                        ║
║  ⛓ your Security SMG T1 → GUNSHIP DRONE · ⟳ AUTO · EVOLVED        ║
║    a drone with an SMG; takes firearm mutations · needs both T2+  ║
║ TAGS  family:tech · delivery:summon · mode:auto                   ║
╚═══════════════════════════════════════════════════════════════════╝
 Ⓐ Buy ◎31   Ⓧ Lock   ◀▶ Other offers   ⧉ Build   Ⓑ Close
```

### 5.5 PICKS
3 cards + a **Reroll** button below them (separate stat / mutation counters: "↻ Reroll $2 · then $3").
| Card | Shows (priority order) |
|---|---|
| **Stat** | value + stat ("+8% Attack speed") · tier as roman + pips (I ▮, II ▮▮, III ▮▮▮; not color) · before → after ("0% → 8%") |
| **Serum** | badge "SERUM" (flask) · name · strain chip · **set progress** "Myo 1→2 ★" (★ = completes a set; set text in the modal) · card text (modal at 4P) · **trade-off line** ▼ ("▼ Firearms −8% damage") · "Baseline only" chip for exclusives |
| **Implant** | badge "IMPLANT · {arms} ARMS" (icon only at 4P) · same as serum · free slot: "→ empty {arms}" · full slot: **"⚠ replaces Hydra Gland"** |
- Section header: "LEVEL 6 · MUTATION · 1 of 2 waiting". Implant slot icons + strain chips under the cards (1P/2P; 4P on ⧉).
- **→ §19.2 (Proposed):** serum and implant cards get distinct frames (pill vs square + header band), the kind word at every layout. **→ §19.7 (Proposed):** the starting implant and serum picks before W1.

### 5.6 Implant replace confirm (modal inside the panel)
A on a "replaces" card (or in its detail modal) opens it; same boxes as §5.4.
```
REPLACE {head} HEAD IMPLANT?
  Taunt Gland (Myo)  →  Synapse Relay (Volt)
  You lose:  Taunt Gland: Allies within 6 m take 10% less damage; you take 5% less.
             Myo 2 → 1 · Myo 2-set OFF: +4 armor.
  You gain:  Volt 0 → 1   (Volt 2-set at 2: your jolt chains jump to 1 more enemy.)
  Armor 6 → 2 ▼ −4 · Damage reduction 5% → 0% ▼ · Chain jumps 0 → 1 ▲ +1
  hold Ⓐ Replace          Ⓑ Keep Taunt Gland
```
- Lines appear only when they apply, in this order: implant lost (its card text), strain count + each set bonus lost, **fills removed**, **max HP** clamp ("Max HP 120 → 100 · HP 112 → 100"), summons lost, then gains, then stat deltas (losses first). At 4P, **all losses on page 1**; gains may go to page 2.
- Hold Ⓐ 0.5 s (ring fills; release cancels). B returns with nothing changed.

### 5.7 SHOP
Row 1: **4 offer cards**. Row 2: **↻ Reroll $4 · then $6**. Row 3 (1P/2P): your weapon tiles (same tiles as LOADOUT; hold Ⓧ sells here too).
| Card part | Weapon | Item |
|---|---|---|
| Badge | mode badge (⟳ / ⌖ / ⟳│⌖) + element glyph right | "ITEM" + "permanent" (+ "unique") |
| Name | weapon name + tier "T1" | item name |
| Price | `$23` (30 px) | `$42` |
| Ribbon (one, by priority) | **→ combines to T2** (twin, full loadout, Q-082) · **twin ×2** (twin, free slot) · **⛓ FUSES** (completes a recipe with a weapon you own) · ★n (n of your mutations/items apply) | ★n |
| Corner | 🔒 when locked ("locked at $24": keeps its price) | same |

| State | Card | A does |
|---|---|---|
| Can't afford | price struck + ⊘ "need $7" | rejected with the reason (toast in panel, 2 s) |
| Loadout full, no twin | ⊘ "FULL" chip | rejected: "Loadout full · sell first (hold Ⓧ on a weapon)" |
| Full + twin | ribbon "→ combines to T2" | buys and combines in one action (Q-082) |
| Free slot + twin | ribbon "twin ×2"; LOADOUT ⛓ +1 | buys into the free slot |
| Banned family / owned unique | never rolled | — |
- **Reroll button:** disabled with "all cards locked" when all 4 are locked, no charge (G06); "need $N" when short.
- **Lock:** Ⓧ toggles, free, instant (no hold).
- **Compare without leaving the offer:** focusing a weapon card outlines the owned tile it combines with, fuses with or duplicates; the summary says "vs your Security SMG T1"; the modal's ◀▶ walks all 4 offers.
- **Sell is weapons only** (Q-079).
- **→ §19.2 (Proposed):** weapon cards add MELEE / RANGED and a family line. **→ §19.8 (Proposed):** "⛓ FUSE IN" and "▲ FEEDS E1→E2" ribbons (Q-109).

### 5.8 LOADOUT (combine, fuse, sell)
Row 1: **weapon tiles** (mode badge, short name, tier, element glyph native/filled, Evolved double frame; empty = "—"). Row 2+: **craft list** (one line each), sorted: possible now → blocked → hints.
| Entry | Text (example) | A |
|---|---|---|
| Combine | "COMBINE 2× Security SMG T1 → T2 · free" | opens preview |
| Fuse | "FUSE Railgun T2 + Tesla Coil T2 → Coilgun · fee $46 · refund $0" | opens preview |
| Blocked fuse | "… → Shatter Baton · needs T2+: Cattle Prod T1" | detail modal only |
| Short of fee | "fee $46 · you have $32 · the refund comes after the fee" (G07) | detail modal only |
| Hint (one parent owned) | "Security SMG: fuses with an auto tech weapon" | detail modal only |
| Discovered / Recipe Scanner | "Security SMG + Attack Drone → Gunship Drone" (+ "Scanner" chip when exact only this run) | detail modal only |
- Focusing an entry outlines both parent tiles. **Hold Ⓧ on a tile = sell** "+$9" (Evolved "as T3"); disabled on the last weapon ("you need at least one weapon").
- **Craft preview** (modal, §5.4 boxes), then **hold Ⓐ**, Ⓑ back:
```
FUSE · Railgun T2 + Tesla Coil T2
  → ⟳│⌖ HYBRID · COILGUN · EVOLVED        Shock · firearm+tech (higher) · beam · pierce
  By hand: charged beam, pierce 6, chains jolt     Idle: arc to the nearest enemy (≤ 7 m)
  ≈ 1.4× your Railgun T2 by hand · idle ≈ 0.45× (est.)
  Your build: Neural 2-set at half (hybrid) · Hydra Gland ✗ (beam) · drops effect:aura
  Weapons 3/4 → 2/4 · Fee $46 · refund $0 · $86 → $40
  Irreversible · Evolved weapons never fuse or combine again      hold Ⓐ Fuse  Ⓑ Back
```
- Combine preview: "Security SMG T1 → T2 · damage ×1.5 · frees 1 slot · sell value $9 → $20".
- **→ §19.8 (Proposed, Q-109):** a FEED entry type (parent copy → Evolved tier up); the preview's last line becomes "Irreversible · Evolved weapons never fuse again; feed a parent to tier up".
- **Result visibility (Q-085, decided):** owning both parents shows the Evolved name, mode, parts and preview, discovered or not. A shop offer that would complete a pair you own the other half of shows the same (ui reading of Q-085; game-director to confirm). Unowned pairs stay hints.

### 5.9 Previews (before → after)
| Offer | Summary line(s) (1P/2P 2, 3P/4P 1) | Modal | Status |
|---|---|---|---|
| Stat card, serum, implant, item | top changed stat "Attack speed 10% → 25% ▲ +15%" or the loss; set/fill line on the card | all deltas, set, fill lines | built (Issue 14) as text; move to cards + modal |
| Implant replace | "⚠ replaces Hydra Gland" | §5.6 | built (text list) |
| Weapon offer | behaviour + "≈ 33 DPS (est.)"; ribbon line (twin / fuses / ★) | §5.4 | **not built** |
| Combine | "T1 → T2 · ×1.5 · frees 1 slot" | §5.8 | **not built** |
| Fusion | result name + mode | §5.8 | **not built** |
- Format: name, before → after, ▲/▼ + signed delta (never color alone); sorted by relative size; **losses always on the card or summary**.

### 5.10 READY, nudge and hard cap
- READY section = one big button + summary: "$86 unspent · 1 pick waiting (carries over) · 1 card locked". A readies (the warning is on the button). Y here opens the Build sheet.
- Ready: header chip "✔ READY", button "✔ READY · Ⓑ not ready". The player may keep shopping; actions don't un-ready (G05).

| Players | Rule |
|---|---|
| 1 | Ready only. No countdown, no nudge |
| 2–4 | When all but one are ready: the **last player's** header shows "Everyone else is ready · 0:15" with a draining bar; the shared strip shows "waiting on ▲ P2 · 0:15". Duration: run data `breakNudgeSeconds` (20 s today; ui wants 20 s at 2P, 15 s at 3–4P, tune) |
| 2–4, at 0 | **Never forced** (Q-051, Q-082). Banner: "everyone else is ready and waiting on you"; the panel frame pulses gently (opacity 60↔100%, 1 Hz, no flash); soft chime every 10 s (audio) with the pulse as its visual cue |
| any, hard cap on | Settings › Gameplay › Break time limit: Off (default) / 45 / 60 / 90 s. Timer in the strip from break start. At 0: queued picks auto-resolve (never an implant replace), pending trades cancel, everyone is readied |
- Later (not M2): a ready player's A on their READY button sends one "ping" pulse to the last player, once per break.

### 5.11 Readability per layout (800p)
| | 1P | 2P | 3P / 4P |
|---|---|---|---|
| Shop card | 170 × 230 | 137 × 200 | 137 × 128 |
| Pick card | 230 × 260 | 185 × 200 | 185 × 128 |
| Card text | name 26, body 24 | name 24, body 22 | name 22–24 (2 lines), no body (→ modal) |
| Summary lines | 2 | 2 | 1 |
| Tags | modal | modal | modal |
| Loadout / implants / strains | bottom row + build column | build strip (icons + short names) | header minis; full in ⧉ |
| Hint bar | all actions | all actions | ≤ 4 actions |
| **150% text** | 3 cards visible, ◀▶ | 2 cards visible, ◀▶ | **focus layout**: one focused card at full width, "◀ 2/4 ▶" and 24 px neighbor stubs; summary 1 line; character name → "P1"; modals add pages |
- At 125% names truncate to 2 lines with "…"; the full name is always in the modal.

### 5.12 Edge cases
| Case | Behaviour |
|---|---|
| 4 players at once | independent cursors, sections and modals; nothing waits on another panel |
| Modal open when the panel shrinks or grows | can't happen mid-break (count locked); text scale changes apply at the next open |
| Disconnect mid-break | pause overlay over everything (layout **→ §19.5 (Proposed)**); panels, nudge and hard cap freeze; **a running hold is cancelled, the modal stays open**, nothing auto-confirms (R13); on reconnect focus is where it was |
| Hotplug a new pad | no new panel (count locked); toast "Run in progress · join next run" (R18) |
| "Continue without Pn" | that panel shows "left", counts as ready (**→ §22.4 (Proposed 2026-11-17)**) |
| Player was out at wave end | back at 50% (+25%); break is normal |
| Ready player in a modal when the last player readies | the wave starts on that tick (G05): the modal closes without acting. TBD (systems): a ~2-s "launching" beat in the strip where Ⓑ un-ready cancels |
| Debug console open (R19) | Enter/keys never reach panels: built (`KeyboardSuppressed`). Residual: keys held when the console closes must not count as a fresh press |
| Only 1 weapon | sell disabled with the reason |
| All 4 shop cards sold | "Sold out · ↻ Reroll $n" |

### 5.13 Later breaks (out of M2 scope; unchanged in intent)
- **Exchange trades (Q-044):** a TRADE section appears between LOADOUT and READY only at an Exchange. Handshake: initiator picks action → target → amount/weapon → preview (tax/fee) → Send; receiver accepts in their own panel (inbox ✉n on their TRADE tab); atomic. Max 3 incoming / 1 outgoing per player; pending requests expire at break end.
- **Team buys (Q-054, Q-065):** "TEAM BUY · $X split n ways" card; every other player accepts in their own panel; short players pay what they have, the rest split. 1P: a normal buy.
- **→ §22.2 / §22.3 / §22.5 (Proposed 2026-11-17, M5 Issue 1):** the charge-buy button and split modal, the TRADE section, composers and request banner replace the two bullets above.
- **Choice-point vote (Q-024, Q-025):** full shared screen after everyone is ready; each player's shape marker moves between branch cards; A confirms, B un-confirms; ~10 s (2P+); majority of confirmed votes, ties random (1 s flicker), nobody voted → random among all, labelled.

## 6. Title, join, character select and devices
Joining happens **on the character select screen** (PRD story 37, M5); locked characters arrive in M4 (Q-070). This replaces today's separate join screen (`Main.cs` `Mode.Joining`).

### 6.1 Flow
```
boot ─► TITLE "Press any button"  (any device; that device becomes P1)
     ─► MAIN MENU  PLAY · RESEARCH · SETTINGS · QUIT   (P1 drives; other devices may press Ⓐ to
                   join early: chips "▲ P2 joined" along the bottom)
     ─► CHARACTER SELECT  joined players have columns; free devices press Ⓐ / Enter to join
                          each player browses ─► Ⓐ ready      shared: run bar (difficulty) via Start
     ─► every joined player ready ─► "Starting on NORMAL in 3 · Ⓑ cancels" ─► player count locks (Q-053) ─► run
results ─► Ⓐ "Same team again" ─► select with everyone still joined, last characters hovered, not ready
```
- **Superseded in part:** §18.1 removed joining at the main menu, and the build joins nobody there (BUG-0007 fix). **If early join at the menu is ever built, it must join through select's own state** (`SelectState.Join` + the column's device map), never only the router: a device joined only in the router is ignored by select, which was BUG-0007. Results' exits **→ §19.3 (Proposed)**.
- **Nobody presses "start"** (Q-090, decided). The run launches when every joined player (≥ 1) is ready, after a countdown (data `selectLaunchSeconds`, 2–4 s; proposal 3) that **names the difficulty**: "Starting on HARD in 3 · Ⓑ cancels" (+ "A2" when ascension > 0), so a last-second change can't slip past anyone. Any un-ready, join, leave, disconnect or run-setup change cancels it. **1P:** A again during the countdown starts at once. 2P+: no skip (so a friend can still grab a pad).
- **"All ready"** = every joined slot is ✔ (a held, disconnected slot counts as not ready).
- **Steam Deck:** the built-in controls are one pad with Deck glyphs; whoever presses first at the title is P1 (on a Deck, usually the built-in controls). External pads join as P2–P4. Touch screen unused (assumption).

### 6.2 Layout (1280×800; identical at every player count, because the count changes live)
Example: P1 (Deck built-in) ready as Baseline · P2 (pad) browsing Bulwark · P3 (keyboard) hovering locked Overclocked · P4 empty.
```
+ SELECT SUBJECTS        ● ✔  ▲ …  ■ …  · waiting on ▲ P2 ■ P3     ◈ NORMAL · ≡ Run setup +  y 24–72
|                                                                                         |  y 72–104 help line (setup open)
|                    ●✔─────┐┌─────▲┐┌──────┐┌──────┐┌──────┐                             |
|                    │(01)  ││(Bulw)││▓▓🔒▓▓││▓▓🔒▓▓││  ?   │  120 px tiles; each player's |  y 132–252
|                    │      ││      ││(Over)││(Cryo)││random│  bracket at its own corner   |
|                    └··BAL─┘└🛡────┘■⌖────┘└@─────┘└──────┘  (role icon bottom-left)     |
+-- ● P1 Deck  ✔ READY -+-- ▲ P2 pad -----------+-- ■ P3 keyboard ------+- - ◆ P4 - - - - - - +  y 320
| (model, ready pose)   | (model, turntable)    | (dark silhouette, 🔒) |                      |
|                       |                       |                       |          ◆           |
| BASELINE  ·· BALANCED | BULWARK      🛡 TANK  | OVERCLOCKED  ⌖ DAMAGE |   Press Ⓐ to join    |
| No modifiers: the     | Armor +6 ▲            | 🔒 LOCKED · Unlock:   |                      |
|  reference subject    | Threat +150% ▲        |  clear biome 1 with   |                      |
|                       | Move speed −6% ▼      |  4 weapons · best 3/4 |                      |
| No rule.              | Enemies target you    | Firing builds heat for|                      |
|                       |  first; you take less.|  fire rate; vents.    |                      |
| ⟳ Security SMG        | ⟳ Bone Saw            | ⌖ Flare Pistol (flame)|                      |
| Leans: none (broad)   | Leans: Myo            | Leans: Volt · Neural  |                      |
| Ⓑ Not ready Ⓨ Details | Ⓐ Ready Ⓨ Info Ⓧ Ctrl | Tab Details  L Ctrl   |                      |
+-----------------------+-----------------------+-----------------------+- - - - - - - - - - - +  y 776
```
(Keyboard joined, so P4's prompt drops the "keyboard: Enter or click" line.)
| Region | Box at 800p | Shared? | Content |
|---|---|---|---|
| **Top strip** | x 38–1242, y 24–72 | shared | title 36 px left · ready list (shapes ✔/…) + "waiting on …" or "Starting on NORMAL in 3 · Ⓑ cancels" 26–30 px center · **run bar** "◈ NORMAL · ≡ Run setup" 26 px right |
| Run setup | the title row down to 8 px above the roster | shared | only while it is open, in place of the top strip, so nothing else moves: its fields, the ladder, one line about the focused option (2026-12-30) |
| **Roster** | centered, y 112–312 | shared | ≤ 9 characters: one row of 120 px tiles, 12 px gaps (slice: 4 + random = 648 px wide, y 132–252) · 10–20 (launch): two rows of 96 px tiles, 8 px gaps (≤ 1032 px) |
| **Player columns** | 4 × 295 × 456, x 38 / 341 / 644 / 947, y 320–776 | one per slot, **fixed positions** | §6.4 |
- Geometry never moves when someone joins or leaves (columns are slots), so nobody's reading jumps. 1P sees three join columns: that's the invitation (pillar 5). Shared roster + 4 fixed columns (Q-089, decided; not per-player carousels).

### 6.3 Roster and cursors
- Tile: portrait (or live model render), role icon 26 px bottom-left, no name (the column shows it). Locked: dark silhouette + 🔒, role icon still shown. **Random** tile "?" last.
- Each player has a **corner bracket** on the tile they hover, at a **fixed corner per slot** (P1 top-left, P2 top-right, P3 bottom-left, P4 bottom-right): 3 px L-bracket 22 × 22 in their color with their shape (18 px) inside. Four players on one tile never overlap. Ready: the bracket becomes a solid dark chip with shape + ✔.
- Moving: d-pad / LS on the grid, wraps left/right (the roster is a ring; nothing depends on an end), LS repeat as §5.3. Ready players' cursors are locked.
- **Duplicates allowed** (characters.md); no warning.
- **Random:** A readies with a random **unlocked** character, revealed at once (0.5 s roll) so the team sees it; the column then shows "? → Bulwark" (proposal).

### 6.4 Player column (priority order)
| # | Part | Box / font | Content |
|---|---|---|---|
| 1 | **Header** | 40 px · 26 px | shape + "P1" · device glyph (pad type / Deck / keyboard) · ready chip (☐ / ✔ READY). Frame: 2 px player color (3 px when ready) |
| 2 | **Model** | 128 px | the character on a turntable with the player's ground ring (same identity as in game); plays a ready pose on ✔. Static 3/4 view with reduced motion |
| 3 | **Name + role** | 34 px · name 30, role 22 | "BULWARK" · role icon + "TANK" |
| 4 | **Stat modifiers** | ≤ 3 lines · 24 px | data `statMods`, signed with ▲/▼ ("Armor +6 ▲", "Move speed −6% ▼"); none: "No modifiers: the reference subject" |
| 5 | **Rule** | ≤ 2 lines · 22 px | data `ruleShort` (≤ 60 characters): "Enemies target you first; you take less from them." Full text in the Y modal |
| 6 | **Starting weapon + lean** | 2 × 30 px · 22 px | weapon with mode badge (⟳ / ⌖) and element glyph (Cryo Failure's SMG shows Cryo in a dashed circle = filled) · "Leans: Myo" strain chips (Baseline "none (broad)"). **2026-12-30:** a character with a choice of start shows it in its own row under the portrait: LB · weapon, "2/23" · RB (Q / E, or click either half); it wraps, is kept per character while browsing, and locks with Ready. Random rolls one |
| 7 | **Hint bar** | 36 px · 22 px | ≤ 3 actions: Ⓐ Ready · Ⓨ Details · Ⓧ Controls (ready: Ⓑ Not ready · Ⓨ Details) |
- **Locked** (M4): rows 4–5 become the unlock box: "🔒 LOCKED · Unlock: <condition>" + progress ("best: 3/4 weapons", or "Research ◇120 · you have 80"); the rule and weapon show dimmed at 60% (goals between runs, PRD story 34). A does nothing but bump the tile + "Locked · Ⓨ for how to unlock" (2 s). Unlocks are profile-wide (one profile per install), so locked is locked for everyone. TBD: unlock by research right here (hold Ⓐ) or only in RESEARCH (proposal: RESEARCH only in M4). **→ §20.3 (Proposed); buying in select is Q-118.**
- **Empty slot:** dashed frame in that slot's color at 40%, the slot shape 48 px, "Press Ⓐ to join" 26 px, "keyboard: Enter or click" 22 px (hidden when a KBM player has joined). **→ §19.6 (Proposed):** two lines "Keyboard: Enter" / "Mouse: click here".
- At 2+ players, the last not-ready player's header shows "everyone else is ready" (no timer: the couch talks).

### 6.5 Modals in select (inside the player's own column, below its header: 279 × 404; never over the roster or another column)
| Modal | Opened by | Pages (LB/RB) |
|---|---|---|
| **Details** | Y | 1 Overview: name, role, bio line, full rule, "difficulty to play" · 2 Stats: every modifier as base → this character ("Armor 0 → 6 ▲") + weapon slots · 3 Starting kit: weapon (behaviour, mode, element, tags), exclusive mutation (`{slot}` icon + card text), offer leans · 4 (locked only) Unlock: condition, progress, how |
| **Controls** (per player, Q-043) | X | 1 Aim & fire: aim assist Off/Low/Default/High, Pad fire mode (stick fires / trigger fires), deadzone · 2 Holds: RT focus hold/toggle, hold-to-confirm hold/press twice, vibration · 3 Remap: action list, A then press the new input. Values change with ←/→, apply live |
| **Run setup** (shared) | Start / Esc, any joined player | not a column modal: the run bar in the top strip opens inline in that player's color + shape: [Main menu (hold Ⓐ)] [Difficulty ◀ NORMAL ▶], then the ladder: one mark per step, locks on closed ones, and the biomes the step plays (Q-230; the columns move down while it's open). → on the last open step: toast "Beat Easy to open Normal". LB/RB move between fields, ←/→ change, B / Start close; help line under the strip. One editor at a time (others: toast "● P1 is editing"). Each change: toast "▲ P2 set HARD" 3 s, cancels a countdown; ready players stay ready. Defaults to last used. Any joined player may edit (Q-090, decided) |
- Ready players may open Details and Controls (they stay ready). If the countdown ends with a modal open, it closes; Controls changes are already saved.
- Per-player settings persistence: saved per controller (device GUID) in the profile; KBM has one set; a new pad starts from defaults (assumption; tech-architect confirms).

### 6.6 Input map (select)
| Role | Pad | KBM | Does |
|---|---|---|---|
| Join (free device) | A | Enter / left click | takes the lowest free slot; the press is swallowed (doesn't also ready) |
| Move | d-pad / LS | arrows / WASD / mouse hover | roster cursor |
| Confirm | A | Enter / click a tile | ready on an unlocked character (or Random) |
| Back | B | Backspace | close modal → else un-ready |
| **Leave** | **hold B 0.6 s** while not ready | hold Backspace | ring on the header shape; release cancels. Per-player option: press twice |
| Alt | X | L / right-click | Controls modal |
| Detail | Y | Tab | Details modal |
| Page | LB / RB | Q / E, wheel | modal pages |
| Run setup | Start / Menu | Esc | shared run bar |
| View | — | — | unused (assumption) |
- **KBM mouse** is confined to the roster band ∪ its own column; hover moves its bracket; clicks elsewhere do nothing. Buildable as written (BUG-0009); precisions for unjoined clicks, modals and run setup **→ §19.6 (Proposed)**.
- One KBM max (one keyboard device). An unjoined device's B, X, Y or Start does nothing.

### 6.7 States and transitions
| Column state | Shows | Enter | Exit |
|---|---|---|---|
| Empty | join prompt | start; leave; disconnect timeout | A / Enter → Browsing |
| Browsing | hovered character (or locked card) | join; un-ready; reconnect | A → Ready · hold B → Empty · Y/X → modal |
| Ready | ✔ chip, pose, locked bracket | A on an unlocked tile | B → Browsing |
| Modal | Details / Controls over the column body | Y / X | B, or Y/X again |
| Disconnected | greyed card, "controller disconnected · reconnect to keep your spot · 0:10" | unplug | reconnect → Browsing (not ready, pick kept) · 10 s → Empty |

| Screen state | Strip | Enter | Exit |
|---|---|---|---|
| Waiting | ready list + "waiting on …" | any not-ready slot | all ready → Launching |
| Launching | "Starting on NORMAL in 3 · Ⓑ cancels" (30 px; names the current difficulty), tick per second (audio) with the number as its visual | all joined ready | un-ready / join / leave / disconnect / setup change → Waiting · 0 → run (count locks) |

### 6.8 By player count
| Players | Notes |
|---|---|
| 1 | P1 column + 3 join columns. Countdown skippable with A |
| 2 | two columns; the strip names who is waited on |
| 3 | three columns + one join column |
| 4 | four columns, no join prompt; a 5th device's A shows a strip toast "4 players max" with that device's glyph (2 s) |

### 6.9 Edge cases
| Case | Behaviour |
|---|---|
| A player leaves with others to their right (P2 leaves; P3 joined) | slots **compact live**: P3's column slides left and becomes ▲ P2 with a 1 s "you are now ▲ P2" flash, pick and ready kept. So the color seen in select is the color played (today the router compacts silently at start) |
| Last joined player leaves | back to the main menu ("press any button") |
| Disconnect during select | slot held 10 s (greyed); launch blocked; reconnect → back, not ready; timeout → Empty and compact |
| Pad presses A during the countdown | joins, countdown cancels ("■ P3 joined"). After the count locks: "Run starting · join next run" (R18) |
| Joined pad idle (no input 20 s) while all others are ready | its column: "Still playing? press any button · leaving in 10"; any input keeps it; then it leaves (proposal; stops a dropped pad from blocking) |
| Two players press Start | first wins; the other gets "● P1 is editing" |
| Enter that joined KBM | swallowed (today's `SwallowMenuPresses`); a held Enter never readies |
| Debug console open | keyboard suppressed (R19), as in the break |
| Only unlocked characters: 2 (M4 start) | roster still shows all 4 + Random; Random picks among unlocked |

### 6.10 Accessibility (select)
- Shapes on brackets, columns and chips; colorblind modes swap hues only. Text ≥ 22 px everywhere; at 150% the model shrinks to 96 px, the rule moves to Details (hint "Ⓨ Rule"), the weapon line shows icon + name only.
- Hold-to-leave can be press-twice (per player). Join, ready and countdown sounds are per-slot pitched (audio) and always have a visual twin (column animation, ✔ chip, countdown number).
- Reduced motion: no turntable, no slide (columns snap).

### 6.11 Devices and disconnect in a run (Q-053, Q-064)
- **Join** only at the title/main menu and character select; count locks at run start.
- **Disconnect (any time):** pause; "▲ P2's controller disconnected · reconnect it, or press A on any free controller to take over ▲ P2". All timers freeze. Resume: 3-s countdown in waves; vote +3 s. Option "continue without Pn" (Q-064). Buildable layout, inputs and where it shows (waves, break, vote; not results) **→ §19.5 (Proposed)**; "continue without" is hidden in solo.
- **Continue without from the pause menu, and what the left slot shows everywhere: → §22.4 (Proposed 2026-11-17, M5 Issue 1).**
- **Reassign mid-run:** Pause › Controllers. KBM counts as one device.
- **KBM cursor:** in waves the aim reticle; in break and select confined to that player's panel/column (+ the roster in select).

### 6.12 What the build must change (select)
`Main.cs` (`Mode.Joining`, `Mode.Select`, `UpdateHud` text), `GodotInput.cs` (join/leave/start edges), `CharacterSelect.cs`, `SlotRouter.cs`:
1. One screen: unjoined devices join from inside select with A/Enter; no separate join step and no Start/"Enter again" to begin.
2. `CharacterSelect` with live join/leave, all characters incl. locked (+ unlock text/progress from the profile), Random, a 2D roster cursor, rejected confirm with reason, layered Back, hold-B leave.
3. Launch countdown and run setup (difficulty, ascension) as select state in the sim (testable).
4. Router: compact slots on leave during select; hold a disconnected slot 10 s instead of freeing it at once.
5. Character data fields for the column: `role`, `statMods` (structured), `ruleShort`, `startingWeapon`, `strainLean`, `unlock` (type, text, progress query), `bio`.

## 7. Input map per state (break)
**Break model (Q-083, decided): Confirm · Back · Alt · Detail · Section**, the same in every section.
| Role | Pad | KBM | Picks | Shop | Loadout | Ready |
|---|---|---|---|---|---|---|
| **Confirm** | A | Enter / click | pick (replace → modal) | buy · Reroll button | open craft preview | ready |
| **Hold Confirm** | hold A 0.5 s | hold Enter / LMB | in replace modal | — | in craft preview (combine, fuse) | — |
| **Back** | B | Backspace | close modal → else un-ready | same | same | un-ready |
| **Alt** | X (tap) | L / right-click | — | lock / unlock card | — | — |
| **Hold Alt** | hold X 0.5 s | hold L | — | sell focused weapon tile | sell focused weapon tile | — |
| **Detail** | Y | Tab | detail modal | detail modal | detail modal | Build sheet |
| **Build sheet** | View | C | Build sheet | same | same | same |
| **Section / Page** | LB / RB | Q / E (wheel in a modal) | ← / → section, no wrap; pages inside a modal | | | |
| Move | d-pad / LS | arrows / WASD / mouse | grid; ← → = neighbour card inside a modal | | | — |
| Pause | Start | Esc | shared pause | | | |
- No RS scrolling anywhere (Q-084). Hold-to-confirm guards everything that destroys something you own: implant replace, combine, fuse, sell. Per player it can switch to **press twice**. A held RT/LMB from the wave is ignored until released.

| Other states | Pad | KBM |
|---|---|---|
| Wave | §3 | §3 |
| Out (spectating) | none | none |
| Vote | d-pad/LS marker · A confirm · B un-confirm | mouse/arrows · Enter · Backspace |
| Character select | §6.6 | §6.6 |
| Disconnect pause | A on a free pad = take over the slot | Enter = take over |

**What the build must change (break)** (`BreakPanels.cs`, `BreakSections.cs`, `GodotInput.MenuNav`, `PlayerPanels.cs`, `WorldView`):
1. Panel geometry per player count (§5.2) instead of four fixed 560×300 boxes.
2. Sections as tabs with LB/RB (Q/E); a 2D grid inside sections; cards instead of text lines; Reroll as a button row; summary lines instead of detail text.
3. **Detail modals** (§5.4) with pages, ◀▶ neighbours and A/X acting from inside; the Build sheet on View/C; remove every scrolling list.
4. Sell moves to hold-X on weapon tiles; combine/fuse/replace need hold-A in a preview modal.
5. Back is layered (modal → un-ready).
6. Fuse entries show "fee $X · refund $Y" and blocked reasons inline (G07); reroll disabled "all cards locked" (G06, sim side too).
7. Header ready chip that persists while acting (G05); the nudge countdown only on the last player's panel + strip.
8. Weapon, combine and fusion previews (Issue 14 remainder; needs §9 queries).
9. Waves: in-world HP bar per character; drop any aimed-arc/cooldown HUD; recap chips; body-slot icons replace H/A/T/L text everywhere; corner text 20 → 22 px; prime menu edges when the console closes (R19).

## 8. Accessibility
- Colorblind modes (global): deuteranopia, protanopia, tritanopia; shapes, glyphs and ▲▼ never change. Greyscale check on every screen.
- Per player (Q-043): remapping, hold/toggle for any held input (RT, LMB, hold-to-confirm → press twice, hold-to-leave), deadzones, aim assist. Set in select (§6.5) or Pause › Controls.
- Global: screen shake, flash reduction (nudge pulse, low-HP pulse, second wind, ready glint, reaction pops), reduced motion, text scale 100/125/150% (§5.11) (**→ §20.7.2–§20.7.4 (Proposed):** exact effects; steps 100/115/130 per Q-117), damage numbers, status icons, character HP bars, build strip, wave-intro recap, ready glint strength, player VFX opacity.
- Visual cues for audio: nudge chime → frame pulse; recap chips carry their own text; teammate out → corner panel flash + marker pulse; charge-ready tick → ready glint; countdown tick → number; boss stingers → art telegraphs. Subtitles for boss intros.
- Weapon readiness is model-only by direction: playtest with a low-vision check at 48 px; if it fails, the Strong glint is the first fix, not a HUD widget.

## 9. Sim-core needs (tech-architect)
Built: `PreviewStats`, `OfferModifiers`, `ReplaceLosses`, `BuyCombinesInto`, `RecipeFor`, `FusionFee`, `SellValue`, `RecipeHints`, `CharacterSelect` (fixed count, unlocked only).
Needed: `PreviewWeapon(player, offer)` → behaviour summary, **DPS estimate** (single target, sustained, by hand vs idle; model owned by balance-analyst, labelled "est."), owned mutations/items that apply (full/half/none + reason) · `PreviewCombine(player, slot)` → tier multiplier, sell change · `PreviewFuse(player, a, b)` → result, tags kept/dropped, fills dropped, fee, **refund**, net currency, applying mutations, requirement failures · `CanReroll` → "all cards locked" (G06) · replace losses as structured lines · `BuildSheet(player, focusedOffer?)` → grouped stats with optional before → after · select: live join/leave, locked roster with unlock progress (profile), random, run setup, launch countdown (§6.12).

## 10. Visual cues (asks to art-director)
Filed as 2026-11-06 Review notes in `docs/art/style-guide.md`: (first note) Taunt Gland aura, Targeting Eye focus, Brittle, Frost Treads and Rot Grinder patches, Shard Spine shards, which part of a two-part hybrid is firing; (second note, user direction) **body-slot icons** (§2), **weapon readiness on the model** incl. hybrid hand parts (§4), the **in-world HP bar** look, and select assets (roster tiles, locked silhouette, turntable, role icons). UI side: Brittle gets a pip on elites/bosses; nothing else adds HUD.

---
# M3 additions (Approved by the user 2026-11-07; revised to Q-091–Q-094 and Q-100 on 2026-11-06)
Sources: `core-loop.md` (wave types, choice points, wave-end order), `levels-and-bosses.md` (frame, layouts), `difficulty.md` (second wind), `content/waves/m3-wave-types.md` (limits, quick-clear bonus), `content/bosses/warden-unit.md` and `lockdown-ai.md` (hard limits, withdraw), `content/branch-rewards.md` (rewards, fail rules), and the user's Q-091–Q-100. Text and numbers in examples are placeholders that come from data. **The UI shows sim values and never restates numbers.**

**Wave-type glyphs** (placeholders; art draws them, never a player shape, element pictogram or weapon badge): Survive ⧗ hourglass · Purge ✕ tally · Hunt ⊛ target chevron · Hold ⬡ zone · Lockdown ▦ vent grille · Escape ⇥ exit · Mini-boss / Boss ♜ (crown on the mini-boss). Branch-reward glyphs: Normal — · Extra money ◎+ · Extra XP ⇧+ · Bonus item ▣ · Special shop ★◎ · Exchange ⇄. All come from the wave-type and branch-reward registries (`icon`, `displayName`, `hudGoal`, `howTo`, `cardText`), so a new type or reward needs no UI code (rule 9).

## 11. Objective line (all wave types)
**Purpose:** one team-wide line that says what ends this wave, how close you are, how long until the limit, and what a quick clear pays. Objectives are team-wide, so there's **one line at every player count**; it doesn't change with 1–4P.

**Priority:** (1) type + progress, (2) the fail countdown when it runs, (3) the limit track (wave clock vs target, soft and hard marks), (4) the quick-clear bonus, (5) the branch reward at stake, (6) where you are in the biome.

### 11.1 Layout
Top center, inside the 5% safe zone, between the top corner panels: box ≤ **40% width** (512 px at 1280) × ≤ 14% height. Row 0: location, 22 px grey · row 1: glyph + type + progress, type 26 px, numbers **30 px** · row 2: the **limit track** + one chip on its right (bonus or fail countdown, §11.3), 24 px; Survive has no row 2 · row 3 (2 s only): transient chips (requirement change, OVERTIME), 22 px. Text has a 2 px shadow, as built. Boss waves swap rows 1–2 for the boss block (§13).
```
+------------------------------------- 5% safe zone -------------------------------------+
| [● P1 Baseline]            W3 · CONTAINMENT · ▣ Bonus item                [▲ P2 ...]  |
| [HP ▓▓▓▓░ 84 ⚕ ◎120 ⇧1]    ⊛ HUNT · TARGETS 1 / 2   ⊛̶ ⊛                               |
|                            LIMIT ├▬▬▬▬▬▬◆·│·│·┊╱╱╱╱╱╱╱╱┤✗   ◎ +6 · 0:04               |
|                                                                                        |
|            ⊛ ← target chevron + elite pip row                        ⊛▶ edge pointer  |
| [■ P3 ...]                                                                [◆ P4 ...]  |
+----------------------------------------------------------------------------------------+
track legend: ▬ wave clock so far · ◆ target time (full bonus up to here) · │ bonus fade steps
              ┊ soft limit · ╱ overtime (hatched) · ✗ hard limit (fail)
```
- **Row 0** "W3 · CONTAINMENT" (+ the branch reward glyph and name if this wave came from a choice). In the break strip the same line becomes "W3 of Containment · next: MINI-BOSS · Warden Unit" (Issue 2).
- **Wave intro** (the existing 3-s "WAVE n" beat): type + `hudGoal` big at top center, 36 px ("HUNT · Kill the marked targets"); the **first time a type appears in a profile**, plus one `howTo` line, 26 px, 4 s ("Shoot vents until they shut"). Then it shrinks into the line (0.3 s; instant with reduced motion).

### 11.2 Per type
| Type | Row 1 | In the world | Edge pointer (§11.4) | Done / failed |
|---|---|---|---|---|
| **Survive** ⧗ | "SURVIVE · 0:42" counting down; last 10 s: the number grows 30→36 px + tick sound | — | — | timer 0 = clear (no limits, no limit track) |
| **Purge** ✕ | "PURGE · 37 / 60" + 4 px bar under it (quota from the run's player count) | — | — | quota met |
| **Hunt** ⊛ | "HUNT · TARGETS 1 / 2" + one pip per target (alive ⊛, dead ⊛̶) | hostile target chevron over each target + its elite pip row/HP bar; spawn telegraph as for any elite | each living target | last one dies · at the hard limit "TARGET ESCAPED" |
| **Hold** ⬡ | "HOLD · 64%" + bar; 2–3 zones: one mini bar per zone labelled A/B/C (same letter on the floor decal) + the shapes of players in it ("A ▓▓▓░ ●▲") | zone decal fills as a ring; ▶ moving stripes when charging, ‖ still when paused (motion, not color) | each zone not full | all full |
| **Lockdown** ▦ | "LOCKDOWN · VENTS 2 / 5 SHUT" + one pip per vent (open ▦, shut ⊗) | open vent: hostile grille glow + HP ring (**→ §19.1 (Proposed):** an objective HP bar instead, + an HP sliver under each pip); shut: ⊗ glyph, dims, stops spawning | each open vent | last vent shut |
| **Escape** ⇥ | before the pad opens: "ESCAPE · SEAL 2 / 4 · next 0:08" · after: "PAD OPEN · ON PAD ● ▲ · ■ ◆" (exited ✔ solid, still out on the floor hollow, out players greyed "comes along") | seal stripes 90 f ahead (level rule); pad ring with **one shape slot per player who isn't out**, filling as each exits; exited players get a steady outline | the pad, once it's open | every player who isn't out is on the pad |

- **Exited** (Escape) also shows in the player's corner panel as "✔ EXITED". Out players never block, never show as "waiting".
- Requirement changes are announced: when A changes (someone out/revived), the line updates at once and a 2 s chip says why ("■ P3 out · ..."). Same rule as bosses (§13).

### 11.3 Limit track, quick-clear bonus and fail countdown (Q-100 UQ-2, Q-091, Q-092, Q-099)
An **always-on limit track** on every wave with a hard limit: Purge, Hunt, Hold, Lockdown, Escape, and both bosses (§13, Q-094). It is a **warning about failing**, never a timer to wait out, so it shares nothing with the Survive countdown:

| | Survive countdown (the goal) | Limit track (a warning) |
|---|---|---|
| Where | row 1: it *is* the objective | row 2, under the objective |
| Label | ⧗ "SURVIVE" | the word **"LIMIT"** + a **✗ end cap** |
| Shape | big digits (30 px) counting **down** to a win | a thin rail filling **left → right** toward a fail; **no digits** until the fail countdown |
| Colour / texture | white digits, no bar | grey rail; the overtime part (soft → hard) **hatched** with the hostile warning stripes; ✗ cap and fail chip in the limit token `ui.limit` (art; never a player colour, pickup gold or plain white) |
| End | 0 = WAVE CLEAR | ✗ = WAVE FAILED |
| Waves | Survive only | every other type; never Survive |
- Survive never gets a rail; the limit never shows big digits outside the "✗ FAILS IN" chip. The words differ too (SURVIVE vs LIMIT / FAILS IN), so it reads apart in greyscale and at a glance.

**Track anatomy** (800p; positions come from data: `targetSeconds`, `softLimitSeconds`, `hardLimitSeconds`)
| Part | Spec |
|---|---|
| Rail | 288 × 6 px (≈ 60% of the box), 1.5 px frame; spans wave start → hard limit. "LIMIT" 22 px grey to its left |
| Fill | the sim's wave clock, 4 px light grey; hatched once it passes the soft mark |
| ◆ target mark | 14 px, at the target time; only on waves with a quick-clear bonus (Purge, Hunt, Hold, Lockdown). Full bonus while the fill is left of it |
| │ fade steps | small ticks between ◆ and the soft mark, one per bonus step (`fadeStepSeconds`) |
| ┊ soft mark | dashed 14 px tick; past it spawns ramp (Q-091: XP and currency never shrink) |
| ✗ end cap | 18 px ✗ in a frame at the hard limit |
| Escape | no ◆; ▮ ticks at each seal step; ┊ = the last step reaching the pad ring (HUD marker only, no ramp); ✗ = the pad seals |

**States** (one chip at the right of the track; the bonus chip and the fail chip never show together: if data ever overlaps them, the fail chip wins)
| Wave clock | Chip | Audio / visual twin |
|---|---|---|
| start → 10 s before the target | bonus chip **"◎ +6 · 0:22"** at 60% opacity: what each player gets, time left to the target. Coin glyph + white number (§2) | — |
| last 10 s before the target | the same chip at full opacity | none (a bonus never makes noise; pillar 1) |
| target → soft (fade) | **"◎ +4 ▼ · 0:03"**: amount now + time to the next step; each step the number drops with a small ▼ pop (reduced motion: no pop) | — |
| soft limit | bonus chip shows "◎ +0" struck for 1 s, then leaves; row 3 chip **"OVERTIME · more enemies"** 2 s | one soft cue; the chip is its twin |
| last `hardWarnSeconds` (~20 s) | fail chip **"✗ FAILS IN 0:18"** (30 px digits, 2 px frame, the frame and ✗ cap pulse 60↔100% at 1 Hz, no flash) + "· lose ▣ Bonus item" if a branch reward is at stake; Hunt adds "· target escapes". Wording per type from `hudFailText` (Escape "✗ PAD SEALS IN 0:12"; bosses §13) | tick each second for the last 5 s; the digits are the visual |
| objective done | track freezes 0.3 s at the clear point → banner | — |

**Wave-end banners** (1.5 s, in place of the plain banner; then the break opens as usual)
| Result | Banner |
|---|---|
| Clear | "WAVE CLEAR" + sub-lines from the sim: "QUICK CLEAR · ◎ +6" (2P+: "◎ +6 each") if earned, the branch reward ("▣ Bonus item ✔") |
| Failed (Q-063, Q-092) | **"✗ WAVE FAILED · time"** (Hunt: "· target escaped") + "▣ Bonus item lost · XP and ◎ kept" (the sim's lost list; nothing at stake: "XP and ◎ kept"). At an Exchange branch: "⇄ Exchange still opens" (Q-093) |
- The break strip states a failure once: "W4 failed · ▣ Bonus item lost" (or "· ⇄ Exchange still open"); losses are never hidden (§1). A quick clear is listed once the same way.
- Never color alone: ◆ ┊ ✗ are shapes, overtime is a texture, every number has a word or glyph. Row 2 is always there on limited waves, so the objective row never moves when a chip changes.
- The retired "◎ REWARDS DROP IN" / "◎ REWARDS ▼ %" chips are gone (Q-091).

### 11.4 Edge pointers (waves only; never in boss fights)
The camera can zoom in (closest zoom at 1P, ≥ 60% of the arena at 2P+, combat), so an objective can sit outside the **current** view even though it's inside F.
- When an objective entity is outside the view: a 36 px pointer at the view edge, inside the 5% safe zone, on the line from the screen center: objective glyph + a ▶ notch pointing at it. Hostile things (targets, open vents) use the hostile frame, places (zones, pad) the objective frame (art sets both; never a player color).
- Max 4 at once, nearest first; none for anything on screen; they fade out (0.2 s) as the thing enters view. Off in boss waves (fixed arena-fit framing; §13) and in Survive/Purge (nothing to point at).
- Decided (Q-100 UQ-3): pointers now, **and** the camera frames Hunt targets and the open Escape pad (ask to combat-designer, who owns the camera). Pointers stay for everything else and as the fallback.

### 11.5 Input, edge cases, accessibility
- **No input** on the line; Pause › Wave shows the full objective text, the limits in words ("◆ by 0:50 for ◎ +6 each · more enemies after 1:10 · ✗ fails at 1:40 · failing loses ▣ Bonus item; XP and ◎ are kept") and the branch reward.
- **Edge cases:** objective met on the same tick everyone went out → "WAVE CLEAR" (objective first, `core-loop.md` G19); objective met on the target tick → full bonus (sim decides); disconnect → pause, the track and chips freeze, 3-s resume; 4P Hold with all four in one zone → "A ▓▓░ ●▲■◆" fits (4 shapes × 22 px); an unknown objective type from an add-on → the generic renderer (row 1 = `displayName` + its progress kind: timer, counter, bar, pip list, player roster; row 2 = the track if it has limits), never a crash.
- **Accessibility:** glyph + word for every type; every sound (soft cue, fail ticks) has a visual twin; the track reads by shape and texture (◆ ┊ ✗, hatch), so colorblind modes need no change; text scale 150% drops row 0 first, then the "LIMIT" word (rail, ✗ cap and hatch stay), then the reward name (glyph stays); subtitles for the fail sting ("[alarm: wave failed]").

## 12. Choice-point vote (break before W3 and W5)
**Purpose:** the team picks the next wave (type + reward) together on **one shared vote board**, each player with a cursor and vote pip in their own colour + shape (Q-100 UQ-1), then shops knowing where it's going (pillar 3). When approved, this replaces the §5.13 vote bullet and the §7 "Vote" row.

**Priority:** (1) the 2–3 branch cards (wave type, reward), (2) your cursor and vote, (3) the others' votes, (4) who is still deciding + time left, (5) the tougher-wave warning and what failing costs.

### 12.1 When it shows
```
choice break:  wave ends ─► "WAVE CLEAR" / "✗ WAVE FAILED" banner 1.5 s
  ─► VOTE BOARD: full screen, shared. Each player votes (Ⓐ) or picks "later" (Ⓑ).
       Closes when every player has voted or chosen later (2P+: or after voteBoardSeconds)
  ─► panels slide in (0.3 s): PICKS · SHOP · LOADOUT · READY as §5; the strip shows the tally
  ─► everyone ready ─┬─ everyone voted ─────────────────────────────────────► resolve
                     └─ someone hasn't (2P+) ─► VOTE BOARD again: LAST CALL ~10 s ─► resolve
  ─► "WAVE n" intro names the winner
```
- **Why at the start:** you shop knowing the next wave (a Hunt wants single-target damage, an Escape wants speed); the vote becomes one short team beat the couch talks through; and the board never shares the screen with anyone's panel, so "modals stay home" (§1) holds: the board is a phase, not an overlay. Cost: a few seconds at 2 of the 6 breaks in a biome.
- Normal breaks never show the board.
- **Board timer (2P+ only):** `voteBoardSeconds` (~20 s, data, proposal) from the board opening, so one undecided player can't hold everyone's shopping. At 0, undecided players become "later": nothing is forced or lost, they get the last call.

### 12.2 Layout (800p; the same at 1–4P)
3P example: P1 and P3 voted Hunt, P2 is choosing (bracket on Hunt), timer running.
```
+ CHOOSE THE NEXT WAVE · W3 of Containment            ● ✔   ▲ …   ■ ✔         ▓▓▓▓▓▓░░ 0:14 +  y 24–80
|                                                                                               |
|  ●┌─────────────────────┐▲  ┌─────────────────────┐  ┌─────────────────────┐                 |  y 104–600
|   │ ⊛ HUNT              │   │ ✕ PURGE             │  │ ⧗ SURVIVE           │                 |
|   │ Kill 2 marked elites│   │ Kill the quota      │  │ Last 45 s           │                 |
|   │ ☠ ELITE escorts     │   │                     │  │                     │                 |
|   │ ◆ goal 0:50 · ✗ 1:40│   │ ◆ goal 0:50 · ✗ 1:40│  │ no limit            │                 |
|   │─────────────────────│   │─────────────────────│  │─────────────────────│                 |
|   │ ★◎ SPECIAL SHOP     │   │ ◎+ EXTRA MONEY      │  │ — NORMAL            │                 |
|   │ after this wave:    │   │ more currency at    │  │ no extra prize      │                 |
|   │ rare stock, cheaper │   │ wave end            │  │                     │                 |
|   │ fusions             │   │                     │  │                     │                 |
|   │ clear it to earn it │   │ clear it to earn it │  │ plays if nobody votes│                |
|   │ Arena: Cell Block   │   │ Arena: Intake       │  │ Arena: Yard         │                 |
|   │ ●  ■                │   │                     │  │                     │  ← voter row    |
|  ■└─────────────────────┘   └─────────────────────┘  └─────────────────────┘                 |
+-- ● P1 ------------------+-- ▲ P2 -----------------+-- ■ P3 keyboard --------+               +  y 640
| ✔ ⊛ HUNT                 | choosing…               | ✔ ⊛ HUNT                |               |
| Ⓐ move vote  Ⓑ clear     | Ⓐ Vote  Ⓑ Later         | Enter move  Bksp clear  |               |
+--------------------------+-------------------------+-------------------------+---------------+  y 776
```
| Region | Box (800p) | Content |
|---|---|---|
| **Top strip** | x 38–1242, y 24–80 | title 36 px "CHOOSE THE NEXT WAVE · W3 of Containment" · each player's shape + state (✔ voted · … choosing · ⏭ later) 26 px · board timer 2P+: draining bar + digits 30 px. Last call: "LAST CALL · 0:08 · waiting on ▲ P2" |
| **Branch cards** | 3 × 360 × 496 (2 cards: 2 × 420), 24 px gaps, centered, y 104–600 | table below |
| **Player row** | 4 × 295 × 136 at the select column positions (x 38 / 341 / 644 / 947, §6.2), y 640–776 | shape + "P1" + device, state line 26 px ("✔ ⊛ HUNT" / "choosing…" / "⏭ later"), ≤ 2 hints in that player's glyphs 22 px. 2 px player-colour frame. Unused slots stay empty (count locked, no join prompt) |

**Branch card** (all text from data: wave type `icon`, `displayName`, `hudGoal`, `howTo`, limits; branch reward `icon`, `displayName`, `cardText`; arena name)
| # | Part | Size | Example |
|---|---|---|---|
| 1 | wave glyph + type | 36 px | ⊛ HUNT |
| 2 | `hudGoal` (+ `howTo` the first time a type appears in the profile) | 26 px, ≤ 2 lines | Kill 2 marked elites |
| 3 | modifier / tougher chip | 24 px | ☠ ELITE escorts |
| 4 | limits, with the track's glyphs (§11.3) | 22 px | "◆ goal 0:50 · ✗ 1:40" · Survive "no limit" |
| 5 | reward glyph + name | 30 px | ★◎ SPECIAL SHOP |
| 6 | reward `cardText` | 24 px, ≤ 3 lines | after this wave: rare stock, cheaper fusions |
| 7 | prize rule | 22 px grey | "clear it to earn it" (Q-092) · Exchange: "opens even if you fail" (Q-093) · the `default` branch adds "plays if nobody votes" |
| 8 | arena | 22 px grey | Arena: Cell Block |
| 9 | **voter row** | 36 px | one solid pip per voter (their shape, 28 px, in their colour, dark outline), slot order |
- **Cursor** = the select corner bracket (§6.3): a 3 px L-bracket 22 × 22 in the player's colour with their shape inside, at a **fixed corner per slot** (P1 top-left, P2 top-right, P3 bottom-left, P4 bottom-right), so four cursors on one card never overlap. A cursor shows where you're looking; a pip shows your vote. **→ §19.4 (Proposed):** bigger brackets, a lifted looked-at card, a votes band and the 1P confirm beat (F16 "vote highlight a little non obvious").
- **Leader:** the card with most votes gets a 3 px frame; a tie frames all tied cards + "TIE" on each.
- **No detail modal on the board:** the cards carry everything, and a modal on a shared board would cover someone. Only valid branches appear (the sim's list; Exchange is hidden at 1 active player); the UI never greys out a hidden card.
- Player colour only as brackets, pips and thin frames (§2).

### 12.3 Input (board; every player at once; Q-083 roles)
| Role | Pad | KBM | Does |
|---|---|---|---|
| Move | d-pad / LS ← → (no wrap) | arrows / A D / mouse hover | moves your bracket |
| Confirm | A | Enter / click | vote for the focused card; on another card it moves your vote |
| Back | B | Backspace | voted → clear your vote · choosing → "later" · later → choosing |
| Alt, Detail, LB / RB, View | — | — | unused on the board (no sections, no modals) |
| Pause | Start | Esc | shared pause; board timers freeze |
- 0.5 s input guard when the board opens (mashing through the wave-end banner can't vote); a held button from the wave needs a release.
- KBM mouse is confined to the card band; hovering moves that player's bracket only. Pads are independent (mixed input works as in select).
- Voting counts as done for the opening board; while it's open you can still move or clear your vote.

### 12.4 Rules and timing
| Situation | What happens |
|---|---|
| Voting | only on the board (opening and last call); a vote never readies or un-readies you |
| During the shop | **shared strip** (2P, 4P) / **3P shared quadrant** (three mini cards: wave glyph, reward glyph, voter pips): each branch + its voters, the leader marked ▸ ("▸ ⊛ HUNT ● ■ · ✕ PURGE — · no vote: ▲"), "TIE" when tied. Votes are open: the couch talks |
| Changing your mind mid-shop (2P+) | the board can't reopen during shopping (it would take everyone's screen). The READY section shows "Vote: ⊛ HUNT · Ⓧ clear my vote" (Alt is unused in READY, §7): clearing makes you a non-voter, so the last call opens for you |
| **Ready without a vote** (UQ-5, Q-100) | allowed. **2P+:** the READY button says "Ready · no vote yet · you'll get a last call"; one press, no prompt (the last call is the safety net, so the old "first A jumps to VOTE" isn't needed). **1P:** §12.5 |
| Everyone ready, everyone voted | resolves at once; no board |
| **2P+: everyone ready, someone hasn't voted** | **LAST CALL** (`voteGraceSeconds`, ~10 s; Q-100 "keep the grace for now"): the board reopens for everyone with "LAST CALL · 0:10 · waiting on ▲ P2" + draining bar; non-voters' player rows pulse 60↔100% (1 Hz, no flash). Voted players may move their votes. A non-voter's B = "no vote" (done). Ends when every non-voter has voted or said no vote, or at 0 → resolves with the votes cast |
| Winner (`branch-rewards.md` §3) | most votes cast. **Tie** → random among the tied (sim): a 1 s sweep between the tied cards, then it lands, label "TIE · random". **No votes** → the `default` branch, label "NO VOTES · default" (not random) |
| Then | the "WAVE n" intro names it: "W3 · ⊛ HUNT · ★◎ Special shop · chosen by ● ■" (or "tie · random" / "no votes · default"). With no last call, a tie's sweep plays in the intro line instead (between the tied glyphs) |
| Hard cap on (§5.10) ends the break | no last call: unvoted players are skipped; resolves |
| "Continue without Pn" | no vote, player row "left", never waited on |
| Disconnect | pause over the board or the panels; board and last-call timers freeze; +3 s on resume (§6.11) |

### 12.5 Solo (1P): simpler
- The board opens at the start of the choice break with only P1's row; **no timer, no last call** (your choice is the only vote; Q-100).
- A votes and closes the board at once (0.5 s confirm on the card). B = "later" closes it without a vote.
- The whole screen is yours, so the READY section's row is "Vote: ⊛ HUNT · Ⓧ change" (or "No vote · Ⓧ vote"): X reopens the board, which closes again on A or B.
- **Ready without a vote:** the READY button says "Ready · no vote · plays ⧗ SURVIVE (default)". The first A opens the board in ready mode, once per break: "Ⓐ vote and ready · Ⓧ ready without voting · Ⓑ back". One extra press, never a block, and "RB RB A" can't skip the vote by accident.

### 12.6 States
| Player state | Player row | Exit |
|---|---|---|
| Choosing | "choosing…" | A → Voted · B → Later (opening) / No vote (last call) · board timer 0 → Later |
| Voted | "✔ ⊛ HUNT" + pip | A on another card → Voted (moved) · B → Choosing |
| Later | "⏭ later" | B → Choosing · A on a card → Voted |
| No vote (last call) | "— no vote" | A on a card → Voted |

| Screen state | Shows | Enter | Exit |
|---|---|---|---|
| Board | the board, timer 2P+ | choice break opens | all Voted/Later, or timer 0 → Shop |
| Shop | panels + tally in the strip / 3P quadrant | board closes | all ready → Resolve (all voted) or Last call (2P+, a vote missing) |
| Last call (2P+) | the board, "LAST CALL" + timer | all ready, a vote missing | every non-voter Voted / No vote, or 0 → Resolve |
| Resolve | winner frame (+ 1 s tie sweep) on the board, or in the wave intro | — | → wave intro |

### 12.7 Edge cases and accessibility
| Case | Behaviour |
|---|---|
| 4 players on one card | 4 brackets at 4 corners; 4 pips fit the voter row (4 × 28 + gaps < 360) |
| Only 2 branches | 2 × 420 px cards, same rules |
| A player was out at wave end | back for the break; votes like anyone |
| Text 150% | rows 8 and the `howTo` line drop first, then `cardText` to 2 lines; the board never scrolls (Q-084) |
| Unknown wave type or reward from an add-on | the card renders from registry fields (`icon`, `displayName`, `hudGoal`, `cardText`); never a crash |
- Shapes on every bracket and pip; states are words (✔, choosing…, later, no vote), never colour; the tie sweep is a moving highlight, no flicker; with flash/motion reduction the result shows directly with its label; board and last-call timers are a draining bar + digits, the twin of the tick sounds.

## 13. Boss UI (mini-boss and biome boss)
**Purpose:** how far the fight is, what phase you're in, when damage counts, and what the co-op mechanic needs right now.

**Priority:** (1) the telegraphs (art, not HUD), (2) whether the boss can be damaged now (shielded / sealed / open), (3) the sync requirement and its window, (4) HP and phase, (5) name.

### 13.1 Boss block (replaces objective rows 1–2 in boss waves)
Top center, ≤ **46% width** (590 px at 1280), ≤ 15% height, inside the safe zone and between the corner panels.
```
Warden Unit (phase 2, breather)
┌ ♜ MINI-BOSS · WARDEN UNIT ────────────────────────────────┐
│ ▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓│▓▓▓▓▓▓▓▓▓▓░░░░░░░░│░░░░░░░░░░░░░░░░░ │  ← ticks at phase thresholds
│ PHASE 2 / 3                                  ⛨ SHIELDED   │
│ LIMIT ├▬▬▬▬▬▬▬▬▬▬▬▬┊╱╱╱╱╱╱╱╱┤✗                              │  ← limit track (§11.3), no ◆
└───────────────────────────────────────────────────────────┘
Lockdown AI (phase 2, a sync running, A = 2, past the soft limit)
┌ ♜ BOSS · LOCKDOWN AI ─────────────────────────────────────┐
│ ▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒│▒▒▒▒▒▒▒▒▒▒▒▒░░░░░░░│░░░░░░░░░░░░░░░ │  ← dimmed + ⊘ while the core is sealed
│ PHASE 2 / 3 · SYNC 1 / 2 · 0:02 ▓▓▓░  [✔│◉]  needs 2      │  ← zone map: one cell per zone
│ LIMIT ├▬▬▬▬▬▬▬▬▬▬▬▬▬▬▬▬▬┊╱╱╱┤✗                              │
└───────────────────────────────────────────────────────────┘
```
| Part | Spec |
|---|---|
| Name row | glyph + "MINI-BOSS"/"BOSS" + name, 26 px |
| **HP bar** | full block width × 18 px fill (2.2%), white on 50% black, 1.5 px frame; lag chunk light grey 0.4 s (as §4); **phase ticks** = 3 px dark notches standing 4 px out of the bar, at the data thresholds (`phases[].hpThreshold`); the next threshold's tick is white and taller. No HP number by default (setting *Boss HP %*: Off / On) |
| Phase row | "PHASE 2 / 3" + the damage state on the right |
| Damage state | **open** (normal) · **⛨ SHIELDED** (breather: hatched overlay over the fill) · **⊘ CORE SEALED · hit a lit terminal** (Lockdown AI: fill dimmed 40%) · **CORE OPEN 0:04** (window: draining 4 px bar under the HP bar) · **▲ OVERHEATED** (Warden, its 60 f window after each sweep, Q-095; the word only, the vents' glow is art) (proposal). Hits that do nothing show a ⛨ spark, no damage numbers |
| **Limit track** | the §11.3 track as the block's last row, 6 px rail: no ◆ and no bonus (none on boss waves); ┊ = the soft limit (shared add ramp, no enrage); ✗ = the hard limit (Q-094). Fail chip in the last `hardWarnSeconds` at the row's right: **"✗ WITHDRAWS IN 0:18 · lose the boss reward"** (`hudFailText`). Past the soft limit: row-3-style chip under the block "OVERTIME · more adds" 2 s |
| **Sync** (Lockdown AI ph. 2–3) | "SYNC 1 / 2 · 0:02" + window bar + **zone map**: a 24 px tall glyph shaped like the current door layout (1 cell in ph. 1, 2 halves, then 2×2): ◉ lit terminal, ✔ hit in this window, ○ not lit; + "needs n" = min(A, zones). Ph. 1 shows "TERMINAL LIT" + the map |
- **Breather** (~2 s, data): "PHASE 2" 36 px under the block for 1.5 s with the sting's subtitle ("[klaxon]"), ⛨ SHIELDED on, the new segment brightens. Never over the arena center.
- **Boss intro:** during the 3-s wave intro, name 49 px + epithet 26 px ("WARDEN UNIT · security mech"); the boss is already visible in the arena (art). Subtitles for any intro line (§8).
- **Requirement changes (A changes):** "needs 2 → needs 1" updates at once with a 2 s chip "▲ P2 out · sync needs 1"; a missed sync shows "SYNC MISSED · next window 4 s" (2 s); the anti-stall drop (Q-095) shows "3 syncs missed · one terminal fewer · needs 1" (2 s) and the zone map loses the cell. The game never hides a rule change (pillar 1).
- **In the world (asks to art):** lit terminal = beacon + ring in the objective frame; hit in a window = ✔ over it + the window ring draining + the hitter's shape (small; useful for the couch call-out); door segments about to drop/seal use the hostile stripes. Revive-across-doors uses the door warning only, no HUD.

### 13.2 Off-screen markers: none
Boss waves use **fixed arena-fit framing** and every terminal, the core, adds' spawns and every telegraph must sit inside F (`levels-and-bosses.md` frame rule). So **no edge pointers** in boss fights (§11.4 is off). A boss body overlapping the arena edge for drama isn't hittable there by rule, so it needs no pointer. QA: a test that every boss objective entity and telegraph decal is inside the view (ask to qa-lead).

### 13.3 Players and edge cases
| Case | Behaviour |
|---|---|
| 1–4P | one shared block; only "needs n" and the sync window vary (with A). Corner panels unchanged |
| Solo Lockdown AI | "needs 1"; ph. 1 text "Hit any lit terminal" |
| Everyone but one out mid-sync | the sync converts at once (rule); the chip says so |
| Boss dies during a breather / window | normal kill → "♜ WARDEN UNIT DOWN" 1.5 s (replaces WAVE CLEAR), then the break |
| Disconnect | pause; window and sync timers freeze (sim) |
| Boss hard limit (Q-094; both bosses, times from data: Warden ~150 s, Lockdown AI 240 s) | on the limit tick the boss withdraws (untargetable at once; the animation plays under the banner, never adds time). Banner 1.5 s in place of "WAVE FAILED": **"✗ WARDEN UNIT WITHDREW · mini-boss reward lost · XP and ◎ kept"** → the break as usual. Lockdown AI: **"✗ LOCKDOWN AI WITHDREW · boss reward lost"** → in M3 (Biome 1 is the run) the results screen as **survived, boss not defeated** (§15), not a loss |
- **Accessibility:** states are words + glyph + texture (hatch, dim), never hue; sync timer = bar + digits; all boss audio cues already have art telegraphs (§8); flash reduction tones down the phase-change light change (art) but keeps the "PHASE 2" text.

## 14. Solo second wind (1P only)
**Purpose:** show the one safety net solo has, that it fired, and that it's gone.
| State | Corner panel | At the character | Duration |
|---|---|---|---|
| **Ready** | ⚕ pip (26 px, solid white) right of the HP bar | — | — |
| **Down** (0 HP, charge left) | HP "0", the pip flies to the character (0.3 s) | collapse (art) · the identity ring becomes a **countdown ring** filling clockwise · "SECOND WIND" 36 px above · world desaturates to 40% over 0.3 s (no flash, no white-out) · in-world HP bar hidden | data down time (settled: 2 s → 50% HP, 2 s i-frames; digest C1) |
| **Back up** | HP fills to the return HP | no push-out pulse in M3 (digest C1; the ring VFX waits for it) · color returns 0.3 s · HP bar shows the return HP for 2 s · i-frames: steady bright outline (instead of a blink when flash reduction is on) | i-frames from data |
| **Spent** | pip hollow + crossed ⚕̸; for 3 s a chip "LAST LIFE" under the panel | low-HP rules as usual (§4) | rest of the run |
| **Lost** (0 HP, no charge) | — | slow desaturate (0.8 s) + "SUBJECT LOST" 49 px → results (§15) | ~2 s |
- 2P+: no pip, no second wind (team charges `⚕ ×n` arrive with revives in M5).
- **Edge cases:** 0 HP on the tick the objective is met → the wave succeeds first (G19) and the charge isn't spent (confirmed, `interactions.md` §11.10; build: BUG-0006); second wind during a boss breather or window → timers keep running (sim); pause during Down → frozen, resumes the ring; disconnect → pause as always.
- **Input:** none during Down (inputs ignored, a held RT is ignored until released when back up, as after the break).
- **Accessibility:** a "second wind" sound always has the text and ring as its twin; no flash, no shake beyond the setting; reduced motion = no pip flight.

## 15. Results screen (win or loss, 1–4P)
**Purpose:** close the run, show what each player built, start again fast (pillar 5).

**→ §19.3 (Proposed):** the exit becomes three plain options, Retry · Character select · Menu, with no hold (F15). The Start menu and "Same team again" below are replaced once that's signed off.

**Priority:** (1) outcome + where it ended, (2) "Same team again", (3) each player's build, (4) time and waves cleared, (5) research data (placeholder until M4).

### 15.1 Flow
```
win:      boss dies ─► "♜ LOCKDOWN AI DOWN" 1.5 s ─► "CONTAINMENT CLEARED" 2 s ───────────┐
survived: boss hard limit ─► "✗ LOCKDOWN AI WITHDREW" 1.5 s ─► "CONTAINMENT SURVIVED" 2 s ┤
loss:     wipe (or solo, no charge) ─► "SUBJECT(S) LOST" 2 s ──────────────────────────────┴─► RESULTS (1.0 s input guard)
RESULTS ─► any one player Ⓐ "Same team again" ─► "▲ P2: back to select in 2 · Ⓑ cancels" (1P: at once)
        ─► CHARACTER SELECT, same team, last characters hovered, not ready (§6.1)
        ─► Start › Main menu (hold Ⓐ) ─► main menu, team unjoined
```
- In M3 the run is Biome 1, so clearing its boss is the win; a Lockdown AI withdraw (Q-094, `lockdown-ai.md`) ends the run as **survived, boss not defeated**, which is not a loss. Later a biome clear or withdraw continues the run; results only follow the final boss or a loss.
- **One player's confirm leaves** (Q-100 UQ-4). The 2 s named countdown (`resultsLaunchSeconds`) is the same pattern as the select launch: it lets someone still reading say "wait" with B, without anyone having to confirm. (proposal)
- **Input guard:** 1.0 s where presses do nothing (mashing from the fight can't skip the screen); held buttons need a release.

### 15.2 Layout (800p)
Shared header strip (y 24–112) + body: **1P** one wide panel; **2–4P** the four fixed select columns (§6.2 geometry, same slot positions), so each player looks where they looked in select.
```
1P
+ CONTAINMENT CLEARED · 11:42 · Normal ------------------------------------------------+
| W1 ⧗✔  W2 ✕✔  ◇★◎  W3 ⊛✔  ♜✔  W4 ⬡✗  ◇◎+  W5 ▦✔  ♜✔        waves 6 / 7 · 1 failed   |
+------------------------------------------------------+-------------------------------+
| ● P1 BASELINE · Lv 14                                | ◇ RESEARCH DATA               |
| [⟳│⌖ Coilgun EVO][⟳ SMG T3][⌖ Railgun T2][⟳ Drone T2] |   — arrives in M4             |
| {head} Targeting Eye    {arms} Hydra Gland           |                               |
| {torso} Discharge Coil  {legs} Spring Tendons        |                               |
| Neural 3★ · Volt 2★ · Myo 1                         |                               |
| Serums: Focus ×2 · Galvanic · Adrenal                |                               |
| Items:  Power Cell ×2 · Riot Vest · Lockbox          |                               |
+------------------------------------------------------+-------------------------------+
| Ⓐ Same team again        Ⓨ Build details        ≡ Main menu                           |
+--------------------------------------------------------------------------------------+

4P (header as above; loss)
+ RUN OVER · lost in W4 of Containment · 7:12 · waves 3 / 7 -------------------------------+
| W1 ⧗✔  W2 ✕✔  ◇◎+  W3 ✕✔  ♜✔  W4 ⬡☠  ·  ·  ·                ◇ RESEARCH DATA · M4     |
+-- ● P1 Baseline Lv9 ---+-- ▲ P2 Bulwark Lv9 --+-- ■ P3 Overclk Lv9 -+-- ◆ P4 Cryo F. Lv9 -+
| [⟳SMG T2][⌖Rail T2]    | [⟳Saw T2][⟳Prod T1]  | [⌖Flare T2][— ]     | [⟳SMG T2][⟳Mine T1] |
| [⟳Tesla T1][ — ]       | [ — ][ — ]           | [ — ][ — ]          | [ — ][ — ]          |
| {body} Eye·Hydra·Spring| {body} Taunt·Plating | {body} Relay        | {body} Lattice·Treads|
| Neural 2★ · Myo 1     | Myo 2★              | Volt 1              | Cryo 2★            |
| 4 serums · 2 items     | 3 serums · 1 item    | 4 serums · 3 items  | 3 serums · 2 items  |
| Ⓐ Again  Ⓨ Build       | Ⓐ Again  Ⓨ Build     | Ⓐ Again  Ⓨ Build    | Enter Again Tab Build|
+------------------------+----------------------+---------------------+---------------------+
```
| Part | Content |
|---|---|
| **Outcome** (header, 36 px) | win "CONTAINMENT CLEARED" · survived "CONTAINMENT SURVIVED · Lockdown AI withdrew" · loss "RUN OVER · lost in W4 of Containment" · + run time (sim ticks incl. breaks, excl. pause) + difficulty |
| **Run track** (26 px glyphs) | one entry per slot: wave glyph + ✔ cleared / ✗ failed (hard limit; a boss withdraw is ♜✗) / ☠ lost here / · not reached; choice points ◇ + the won reward's glyph; "waves 6 / 7 · 1 failed" = fights cleared / fights in the biome. A failed wave only lost its prize (Q-092), so nothing else on the screen changes for it |
| **Build** (per player) | weapon tiles (mode badge, short name, tier, Evolved double frame, element glyph), 4 implant rows (`{slot}` + name) or the `{body}` map + short names at 4P, strain chips with ★, serums and items (names at 1P, counts at 3–4P; full list in the Build details modal), level |
| **Research data** | a fixed row "◇ RESEARCH DATA · — arrives in M4", grey: the space is final so M4 only fills it (team total; the profile is per install). **→ §20.4 (Proposed):** filled, glyph `{rd}` (◇ stays the choice-point glyph); 2P+ band grows to two rows |
- Duplicate characters: slot color + shape tell them apart, as everywhere.

### 15.3 Input
| Role | Pad | KBM | Does |
|---|---|---|---|
| Confirm | A | Enter | "Same team again" for everyone: starts the 2 s countdown, named after who pressed (1P: goes to select at once; 2P+: A during the countdown does nothing) |
| Back | B | Backspace | modal → else cancel the countdown (any player) |
| Detail | Y | Tab | **Build details** modal in your own column: the §5.4 Build sheet, final state, paged with LB/RB (Q/E) |
| Menu | Start / Menu | Esc | shared inline menu in the header (like run setup §6.5): [Main menu (hold Ⓐ)] [Quit to desktop (hold Ⓐ)]; one editor at a time |
| Move | — | — | nothing to move between outside a modal |

### 15.4 States and edge cases
| Case | Behaviour |
|---|---|
| Nobody presses | the screen waits; no timer, no nudge (nothing is running; the couch talks) |
| One player presses A | header "▲ P2: back to select in 2 · Ⓑ cancels" (30 px, tick per second with the number as its twin); any B cancels ("● P1 cancelled", 2 s); at 0 every open modal closes and select opens with the same team |
| A "continued without" player | column shows their frozen build + "left at W3"; can't start the countdown; not joined in select |
| Disconnect at results | column greyed "controller disconnected"; blocks nothing and cancels a running countdown; select then holds that slot 10 s (§6.9). 1P: the usual disconnect pause |
| New pad presses A | toast "Join at character select" (Same team again opens it) |
| Long item lists, 150% text | counts on the card; the full list only in the modal (no scrolling, Q-084) |
| Solo loss after second wind | normal loss; the run track shows ☠ on that wave |
- **Accessibility:** no timers to beat (the countdown only follows a press and any player can cancel it); ✔/✗/☠ are glyphs, not colors; reduced motion = no count-up or slide; all text ≥ 22 px; the outcome sting has the header text as its twin.

## 16. M3 build and sim needs
**Client** (`WaveHud.cs`, `BreakScreen.cs`, `Ui.cs`, new `ResultsScreen.cs`):
1. `WaveHud.Objective` (one string today) → a structured objective block (§11) rendered generically from the plug-in's HUD data; wave intro with `hudGoal` / first-time `howTo`; the **limit track** with ◆ / fade steps / ┊ / ✗ and the bonus or fail chip; clear and fail banners with sub-lines; edge pointers.
2. Boss block (§13) with phase ticks, damage states, sync row, zone map and the limit track; "DOWN" and "WITHDREW" banners.
3. Second wind pip and the Down/Back up states (§14).
4. **Vote board** (§12): a full-screen break phase before the panels and again as the last call, per-player brackets and pips, player row, board timer; READY-section vote row (clear / 1P change); strip and 3P-quadrant tally; tie sweep; winner in the wave intro.
5. Results screen (§15) with the three outcomes and the one-press, cancelable "back to select" countdown; self-test reaches it (Issue 16).

**Sim queries** (tech-architect; UI does no math, §1):
- `ObjectiveHud(world)` → type id, progress kind (timer / counter / bar / pip list / roster) and values, sub-items (targets, zones with occupant slots, vents, pad slots), the wave clock, target / soft / hard times, step ticks (Escape), the quick-clear bonus now + time to its next step (or 0), the branch reward at stake, world-marker entities. Part of the objective plug-in contract, so a new type gets a HUD for free. `WaveResult` → cleared / failed + reason, the lost list (Q-092), bonus paid, Exchange open.
- `VoteState` → valid branches (display data, `default` flag), board phase (board / shop / last call / resolved), per-player state (choosing / voted + branch / later / no vote) and ready, board or last-call time left, leader(s), result + reason (majority / tie / no votes → default).
- `BossHud` → name, phase index/count, thresholds, HP fraction, damage state (incl. Overheated), sync need (min(A, zones)), zone layout + per-zone terminal state, window left, last-miss widening, anti-stall drops, the limit times.
- `SecondWind(player)` → charges, state, time left. `RunResult` → outcome (cleared / survived / lost), end slot, slot outcomes (incl. withdraw), time, per-player build snapshot, research (null until M4).
- Data fields: wave types `displayName`, `icon`, `hudGoal`, `howTo`, `hudFailText`; branch rewards `displayName`, `icon`, `cardText`; run `voteBoardSeconds`, `voteGraceSeconds`, `hardWarnSeconds`, `resultsLaunchSeconds`; `progression.json` `timeBonus` (read for the chip, never recomputed).

**Doc conflicts the UI doesn't settle:** `branch-rewards.md` §3 still has vote cards in each player's panel and no grace (resolve when the break ends); Q-100 changed both (shared board, ~10 s last call). Owner: systems-designer. Settled since the first draft: the soft-limit floor (Q-091: nothing shrinks) and second wind (2 s → 50% HP, 2 s i-frames).

## 17. M3 UI decisions (Q-100, user 2026-11-06) and what's still open
| # | Question | Decided | Where |
|---|---|---|---|
| **UQ-1** | Where the vote happens | **One shared vote board**, each player selecting in their own colour (changed from the in-panel proposal). Board opens first at a choice break, then again as the last call | §12 |
| **UQ-2** | How visible limits are | **Always-on limit track**, clearly a fail warning, not a Survive timer (changed from warnings only); carries the quick-clear bonus (Q-099) | §11.3, §13.1 |
| **UQ-3** | Objectives outside a zoomed-in view | **As proposed:** edge pointers + combat frames Hunt targets and the open Escape pad | §11.4 |
| **UQ-4** | Who leaves results | **One player's confirm** (changed from everyone ✔) | §15 |
| **UQ-5** | Ready without a vote | **Allowed.** 2P+: no prompt (the last call catches it); 1P: the first A opens the board in ready mode | §12.4, §12.5 |
| Grace | ~10 s for non-voters once all are ready | **Kept for now** (2P+ only; solo has none) | §12.4 |

Still open (not user questions unless a playtest says so):
- `voteBoardSeconds` (~20 s): whether the opening board needs a timer at all, and its length (playtest). New with the shared board.
- The results countdown (2 s, any B cancels) sits on top of "one player's confirm"; drop it if the user wants an instant exit (game-director to check).
- Mid-shop vote changes at 2P+ only by clearing your vote (READY section) and voting in the last call; a "reopen the board" input waits for playtests.
- "▲ OVERHEATED" damage-state word for the Warden (§13.1): keep only if the vents' glow doesn't read (art + playtest).

## 18. Main menu
**Status: Proposed** (ui-ux-designer, 2026-11-08, revised the same day after Q-104 to Q-106; §1–§17 keep their status). Where this changes approved §6.1 / §6.9 / §6.11 lines, it says so; the approved text stands until the user signs off.

**Purpose:** the first screen and the way home: start a run in one press, learn the controls and the rules, set global options, run guided playtests (temporary), quit. **Priority:** (1) PLAY, (2) which device the screen hears (hint glyphs, device chips), (3) Help, (4) Playtest, (5) Settings, (6) Quit, (7) version.

### 18.1 Flow (M3/M4-now)
```
launch ─► TITLE "Press any button" (any device; its press is swallowed; it becomes the TITLE DEVICE)  Q-104 (b)
       ─► MAIN MENU  PLAY · PLAYTEST · HELP · SETTINGS · QUIT     (any device drives: Q-105 (a))
            PLAY     ─► CHARACTER SELECT: the title device joins as ● P1; if another device confirmed PLAY, it joins next
            PLAYTEST ─► scenario list (§18.10) ─Ⓐ─► CHARACTER SELECT with a PLAYTEST banner (join rule as PLAY)
            HELP     ─► topics (§18.4) ─Ⓑ─► menu (focus HELP)     SETTINGS ─► Settings ─Ⓑ─► menu (focus SETTINGS, saved)
            QUIT     ─► hold Ⓐ 0.5 s ─► save if dirty ─► exit
back to the MENU, never the title (focus PLAY, team unjoined, router EndRun, replay saved first):
  results  Start › "Main menu (hold Ⓐ)" (→ §19.3: MAIN MENU button, no hold)  ·  select run setup "Main menu (hold Ⓐ)"  ·  the last joined player leaves (§6.9)  ·  select, Ⓑ with nobody joined or for a player alone who isn't ready (2026-12-30)
  TBD: Pause › "Quit to menu (hold Ⓐ)" once pause exists (TBD systems, M4: does an abandoned run grant research?)
```
- **Title device:** remembered from the title press until the first PLAY / Launch, then cleared; returning to the menu never re-arms it, so later PLAYs join only the confirming device as ● P1. If the title device is unplugged before PLAY, it isn't joined and the PLAY device becomes ● P1.
- **Changes to §6.1:** the menu has no owner (Q-105) and **no joining at the menu** (join stays in select, §6.11 "title/main menu" → "select" only); HELP and PLAYTEST added. **RESEARCH is hidden until M4**, then inserted after PLAY (geometry in §18.3).
- Entering the title or the menu calls `MenuEdges.Reset()` on every device: a button held at boot (e.g. Steam's launch press) or a hold-Ⓐ that brought you here must be released before it counts.
- Dev args that jump into a run, select, self-test or screenshots skip the title and the menu (`--skip-menu`). `--menu-keys`: the first scripted key dismisses the title (proposal).

### 18.2 Who controls it
- **Shared menu, one focus, no owner.** Every connected device (each pad + the keyboard/mouse) gets its own `MenuEdges` (as select's `_free` map) and **any of them** moves the focus and confirms (Q-105 (a), decided). Nobody is a player here; no player colours or shapes on these screens.
- **Joining on PLAY / Launch** (Q-104 (b), decided): the title device joins as ● P1; a different confirming device joins as ▲ P2 (both presses swallowed). Everyone else presses Ⓐ / Enter in select (§6.6). A keyboard that pressed the title by accident: it holds Backspace in select to leave and the pads compact (§6.9).
- **Same frame, two devices:** devices are read in a fixed order (keyboard, then pads by index); the first one with a press or step this frame acts, the rest of that frame's menu input is dropped (on the title, that first device is the title device). A hold belongs to the device that started it; any focus move (from any device) cancels it.
- **Hint glyphs** follow the **last device that sent input** (pad type / Deck / keyboard). Mouse movement counts as keyboard.
- **Timings** are `MenuEdges`: holds 0.5 s (`HoldSeconds`), d-pad/LS repeat after 0.35 s at 8/s, LS threshold 0.6.

| Role | Pad | Keyboard | Mouse | Home | Help | Playtest | Settings |
|---|---|---|---|---|---|---|---|
| Move | d-pad / LS ↑↓ | W/S, ↑/↓ | hover (only after it moves ≥ 8 px) | item; no wrap | topic; skips headings, no wrap; page resets to 1 | entry; no wrap | row; no wrap, skips disabled rows |
| Change / page | d-pad / LS ←→, LB/RB | A/D, ←/→, Q/E | wheel, or click the page count | — | page (no wrap) | page (no wrap) | value, live (no wrap; ends dim) |
| Confirm | A | Enter | click | open item; QUIT needs hold | next page (stops at the last) | **Launch** (not on the guide or an unavailable entry) | Reset row needs hold |
| Hold confirm | hold A 0.5 s | hold Enter | hold LMB | QUIT | — | — | Reset to defaults |
| Back | B | Backspace / Esc | right-click | focus jumps to QUIT (never quits) | → home | → home (focus PLAYTEST) | → home (saves) |
| Start / View / X / Y | — | — | — | nothing | nothing | nothing | nothing |
- **Title:** every pad button (d-pad and LT/RT past 0.6 included; stick tilt doesn't count, so drift can't skip it), every key, and any mouse click dismisses. **B and Esc dismiss too and never quit** (the title has no quit; Alt+F4 / window close work). Exceptions: F11 / Alt+Enter toggle fullscreen and the `` ` `` console key opens the console; neither dismisses.
- Mouse cursor shows on mouse movement and hides on any pad or key input (proposal). A resting cursor over an item never steals focus from a pad.
- Debug console open: keyboard suppressed (R19), as everywhere.

### 18.3 Layout (1280×800 design space; `UiCanvas { Center = true }`)
Background `#0d1117` + select's soft vignette, bled to the window edge (16:9 shows ~71 px more background each side; the 1280 layout stays centred, never widens). Text and focusables inside the **§1 3% menu inset** (x 38–1242, y 24–776), like select and results, so screens don't jump between each other. Only white/grey tokens: no player colours. Same background on every §18 page.

**Title** (build target):
```
+--------------------------------------------------------------------------------------------+
|                                                                                            |
|                                       EVOLVE                 Bold 96, centred, top y 236   |
|                                                                                            |
|                                                                                            |
|                                  Press any button            Bold 36 Txt, centred, y 520   |
|                            controller, keyboard or mouse     22 px Txt2, centred, y 572    |
|                                                                                            |
|                                                                   v0.3.0 · M3 · 1a2b3c4   |  22 px Off, right edge 1242, y 752
+--------------------------------------------------------------------------------------------+
```
- "Press any button" opacity pulses 60 ↔ 100% at 1 Hz (sine, no flash; static 100% once reduced motion exists). No hint bar, no chips; toasts as home. No timeout, no attract mode.

**Home:**
```
+---------------------------------------------------------------------- v0.3.0 · M3 · 1a2b3c4 +  y 24 (22 px Off, right-aligned 1242)
|                                                   [⊕ Xbox pad] [⊕ Xbox pad] [⌨ Keyboard]   |  y 56, h 32 (chips)
|                                      (toast y 96–136)                                      |
|  EVOLVE                                    x 80, y 136, Bold 96 px, Txt                    |
|                                                                                            |
| ┏━━━━━━━━━━━━━━━━━━━━━━━━━━┓                                                               |
| ┃▸ PLAY                    ┃  y 360      item box x 64–424 (360 × 56), pitch 64             |
| ┗━━━━━━━━━━━━━━━━━━━━━━━━━━┛             text Bold 36 px at x 104; ▸ 30 px at x 76         |
|    PLAYTEST                   y 424                                    (right area x 560–  |
|    HELP                       y 488                                     1242: background   |
|    SETTINGS                   y 552                                     only; notice card, |
|    QUIT                 ◔     y 616  (hold ring at x 392)               §18.7)             |
|  Join and pick your subjects · 1–4 players, one screen     y 696, 24 px Txt2 (24 px below  |
|                                                            the last item box)              |
| Ⓐ Select   ✥ Move                                                         y 744–776       |
+--------------------------------------------------------------------------------------------+
```
| Part | Spec |
|---|---|
| **Wordmark** | "EVOLVE ESCAPE" Bold 80 px (10%; 64 px at 130% text), Txt (Q-245). No tag chip: the user asked for "working title" to go from every screen (2026-11-16, again 2026-12-27) |
| **Items** | at y 360 + 64·i · unfocused: text Txt2, no box · **focused: `Card` fill, 2 px `Txt` frame, radius 6, ▸ marker, text Txt** (white frame = focus, as in the break) · PLAYTEST shows only while its data exists (§18.10); without it the others close up (QUIT y 552, help y 632) · M4 RESEARCH after PLAY: with PLAYTEST still there (6 items) items start at y 328 at a 60 px pitch (QUIT y 628, help y 708) |
| **Item help** | one line, 24 px Txt2: PLAY "Join and pick your subjects · 1–4 players, one screen" · PLAYTEST "Guided test scenarios · test builds only" · HELP "Controls and how the game works" · SETTINGS "Display, sound, screen shake and HUD" · QUIT "Hold Ⓐ to quit to desktop" (glyph of the last device) |
| **Hold ring** | 24 px, 3 px stroke, `Txt` over a `Rule` track, at the focused row's right end; fills clockwise over 0.5 s; release drains it at once (§15.3 pattern) |
| **Device chips** | home only, right-aligned at x 1242, **y 56** (under the version line), h 32, 22 px Txt2 on `Card`, 1 px `CardLine`, 8 px gaps: one per connected device (pad type glyph + "Xbox pad" / "PS pad" / "Steam Deck", "Keyboard"); the newest chip gets a 2 px Txt frame for 2 s. 5 chips ≈ 700 px, so they stay right of x 540 |
| **Version** | home: top-right y 24 · title: bottom-right y 752 · 22 px Off: `application/config/version` + "· M3 ·" + build ID (git hash once stamped at export; content fingerprint today) |
| **Hint bar** | x 38, y 744, h 32, 24 px, glyph + word, ≤ 3 actions (home: Select · Move, + "hold Ⓐ Quit" on QUIT; Help §18.4; Playtest §18.10; Settings: Move · ◀▶ Change · Back, + "hold Ⓐ Reset" on that row) |
| **Toast** | centred at x 640, **y 96–136** (moved down from 80–120: the chips now end at y 88), 24 px on the select toast box (opaque), 2 s ("Controller connected", "Settings reset"). On Help/Playtest/Settings it may briefly cover the pane title; that's accepted for 2 s |

### 18.4 Help (topic list + pane, no scrolling: Q-084)
Expanded on the user's ask (2026-11-08: "detail some of the game mechanics"). **All text is data:** `content/base/presentation/help.json` (groups → topics → pages; schema in its `notes` and the file itself). `generate` topics are built from the registries (wave types, elements, reactions, strains, branch rewards), so new content shows up in Help with no text edit (rule 9). Fusion pairs are never listed: recipes are hinted and discovered.
```
+ HELP                                                                                       +  y 24, Bold 36
+--------------------------------------------------------------------------------------------+  rule y 88
| CONTROLS            | Choices & rewards                                            1 / 3   |  title Bold 30 y 104 · count 24 Txt2
|┏━━━━━━━━━━━━━━━━━━┓ |                                                                      |
|┃ Controller       ┃ | [✓] The vote board                                                   |  blocks from y 152, pitch 112:
|┗━━━━━━━━━━━━━━━━━━┛ |     At a choice break a board opens first. Move your bracket to a    |   icon 36 at x 350
|  Keyboard & mouse   |     branch and press A to vote. B votes later.                       |   heading Bold 30 at x 408
| THE RUN             | [⛓] Branches                                                         |   ≤ 2 lines 26 px Txt2, w 834
|  The run            |     …                                                                |
|  Wave types         |  (≤ 5 blocks)                                                        |
|  …                  |                                                                      |
| Ⓑ Back  ↑↓ Topic  ◀▶ Page                                                                  |  y 744
+--------------------------------------------------------------------------------------------+
```
| Part | Spec |
|---|---|
| **Header** | "HELP" Bold 36 at (38, 24) · 1 px `Rule` at y 88 |
| **Topic list** | x 38–318, from y 104. Group headings 22 px Off caps, 30 px tall, not focusable · topics 24 px Txt2 in 34 px rows (text x 50) · **focused topic: `Card` fill + 2 px `Txt` frame, text Txt** · 4 groups + ≤ 14 topics = 596 px, ends at y 700 |
| **Pane** | x 350–1242. Topic title Bold 30 Txt at y 104 · page count "1 / 2" 24 px Txt2 right-aligned at 1242 (hidden on one-page topics) · body from y 152 |
| **Controls pages** (`device` pad / keyboard) | page heading ("IN A WAVE") 22 px Off caps at y 152 · ≤ 9 rows from y 192 at a 44 px pitch: glyph drawn at x 350 (36 px, never a font glyph; keycaps for key names) + word 26 px Txt at x 540 · footer 24 px Txt2 at y 604, ≤ 2 lines. **Glyph + word always** |
| **Block pages** | ≤ 5 blocks at y 152 + 112·i: icon 36 at x 350 · heading Bold 30 Txt at x 408 · ≤ 2 lines 26 px Txt2 under it, width 834 (≈ 130 characters). Generated topics: static `pages` first, then 5 generated blocks per page |
| **Hint bar** | "Ⓑ Back · ↑↓ Topic · ◀▶ Page" (Page in Off on one-page topics, so the bar never shifts) |
- Opens on **Controller**, or **Keyboard & mouse** when the keyboard was used last; changing topic resets to page 1. A on a topic = next page (convenience; stops at the last).
- Topics (help.json): **CONTROLS** Controller · Keyboard & mouse (2 pages each: in a wave / in menus) · **THE RUN** The run (2: run shape, limits) · Wave types (generated) · Choices & rewards (vote page + generated rewards) · Bosses · **YOUR BUILD** Weapons · Combine & fusion · Elements (intro + generated) · Reactions (generated) · Mutations & strains (intro + generated strains) · Level-ups & shop (2) · **SURVIVAL & CO-OP** Staying alive · Playing together. 14 topics; a 15th needs a second column or a merge (layout limit).
- **Text follows the build** (M3): revives, trading and cross-player reactions are named as "later"; edit help.json when they land. Binds are static text until remapping exists (TBD: read them from the input map then).

### 18.5 Settings (global; profile `Settings` dictionary, string values)
Header "SETTINGS" Bold 36 at (38, 24). Rows: box x 160–1120 (960 × 48), pitch 56; label 26 px Txt at x 184; value area x 760–1096: ◀ at x 768 and ▶ at x 1072 (24 px, Txt on the focused row, Off elsewhere and at a range end), value Bold 26 px centred; percentages add a 10-pip bar (136 px) left of the number. Group headings 22 px Off caps. Focus as the menu items. Help line for the focused row y 664, 24 px Txt2. Rows are built from a list of definitions (key, label, kind, values, default, help, apply), so a new setting is one entry (rule 9).

| y | Group · row | Key | Values (default **bold**) | Applies to (today's build) | Help line |
|---|---|---|---|---|---|
| 104 | DISPLAY | | | | |
| 136 | Display mode | `video.fullscreen` | **true** (Fullscreen) / false (Windowed) | `DisplayServer.WindowSetMode(Fullscreen ↔ Windowed)` (borderless) | "Fullscreen uses your screen's own resolution." |
| 192 | Window size | `video.windowSize` | 1280x720 / **1280x800** / 1600x900 / 1920x1080 / 2560x1440, only sizes that fit the screen's usable area | `WindowSetSize` + centre on the current screen. Disabled (Off text "native", skipped by focus) in fullscreen | "Size of the window when not fullscreen." |
| 248 | SOUND | | | | |
| 280 | Master volume | `audio.master` | 0–100 step 10, **100** | master bus `SetBusVolumeDb(0, LinearToDb(v/100))`; plays a tick at the new level | "Everything you hear." |
| 336 | Mute | `audio.mute` | **false** / true | master bus mute (+ `Feedback.Muted`); volume value dims with "muted" | "Silence all sound." |
| 392 | SCREEN & HUD | | | | |
| 424 | Screen shake | `fx.shake` | 0–100 step 10, **100** | `Feedback.ShakeSetting = v/100` (Q-043); a change previews a 0.3 s shake of the page at the new strength | "0% turns screen shake off." |
| 480 | Build strip (in waves) | `hud.buildStrip` | **off** / on | `WaveHud.BuildStrip` = false / true | "Your weapons and implants under your corner panel." |
| 536 | Boss HP % | `hud.bossHpPercent` | **false** / true | new: "64%" 26 px at the right of the boss block's name row (§13.1) | "Show the boss's health as a number." |
| 600 | Reset to defaults | — | hold Ⓐ 0.5 s (ring) | every row above, live; toast "Settings reset" | "Hold Ⓐ to put every setting back." |
- **Not built in the HUD yet** (`fx.flashReduction`, `fx.reducedMotion`, `ui.textScale` 100/125/150, `ui.colorblind` off/deutan/protan/tritan, `ui.screenMargin` 0–5%): **hidden as rows**; one footer line at y 704, 22 px Off: "Coming later: flash reduction · reduced motion · text size · colorblind modes · screen margin" (Q-106 (a), decided). Each becomes a row when its HUD support lands. **→ §20.7.1 (Proposed):** an ACCESSIBILITY page with screen shake, flash reduction, reduced motion and text size; the line keeps "colorblind modes · screen margin".
- **Live apply** on every ←/→. **Saved** on leaving Settings and on the window close request (`NotificationWMCloseRequest`), only if something changed (atomic `ProfileStore.Save`). Missing or unparsable values → the default, rewritten on the next save.
- **At boot** settings apply before the first frame. Command-line `--mute`, `--shake`, `--screenshot`, `--selftest` override for that session and are never saved; screenshot/self-test runs force windowed 1280×800 (assumption).
- **Resolution safety: no revert countdown** (proposal): fullscreen is borderless at the native size and the window list only offers sizes that fit, so no option can leave the screen unreadable; the same row undoes it. **F11 / Alt+Enter** toggles fullscreen anywhere and writes `video.fullscreen` (proposal; cheap).
- **Per-player settings are not here** (remap, aim assist, deadzones, fire mode, hold/toggle, vibration): select's Controls modal (§6.5) and Pause › Controls (§8), saved per device.

### 18.6 Quit
- QUIT focused: hint "hold Ⓐ Quit". **Hold A / Enter / LMB 0.5 s** with the ring; release cancels. **Press-twice also works**, since on this screen there is no player whose hold/press-twice option could apply (§8): a tap half-fills the ring and the item help becomes "Press Ⓐ again to quit"; a second A **0.3–1.5 s** later quits (sooner is ignored as a mash; later, or any focus move, resets).
- B / Backspace / Esc on home only moves focus to QUIT; nothing ever quits on a tap. Complete → save if dirty → `GetTree().Quit()`.

### 18.7 States, edge cases and devices
| State | Enter | Exit |
|---|---|---|
| Title | launch only | any press (§18.2) → home, focus PLAY; that device = title device |
| Home | the title; back from Help/Playtest/Settings; results / select / (pause) return | PLAY → select · PLAYTEST · HELP · SETTINGS · QUIT hold → exit |
| Help (topic t, page n) | HELP | B → home (focus HELP) |
| Playtest (entry e, page n) | PLAYTEST | A → select (scenario attached) · B → home (focus PLAYTEST) |
| Settings (row n) | SETTINGS | B → home (focus SETTINGS), save if dirty |
| Notice | profile load notices (restored backup, skipped add-on IDs) on the first home visit (after the title) | card at x 760–1242, y 360–520 (`ModalBg`, 1 px `CardLine`, 24 px text, ≤ 4 lines); A / click dismisses; the menu works under it (focus stays on the list) (proposal) |

| Case | Behaviour |
|---|---|
| Title: pad plugged in / unplugged | toast only; plugging in never dismisses (primed edges); the title stays until a press |
| Title: the title device is unplugged at home | nothing visible; PLAY joins the confirming device as ● P1 (§18.1) |
| Title pressed by the mouse | the keyboard/mouse device is the title device (● P1 at select) |
| No controller | keyboard + mouse do everything; keyboard glyphs; select's "keyboard: Enter or click" prompt as usual |
| Pad unplugged (any page, e.g. Settings) | nothing pauses (nobody owns the menu); its chip goes; its hold cancels; toast "Controller disconnected" 2 s; unsaved changes stay in memory |
| Pad plugged in | chip appears (2 s frame) + toast "Controller connected"; its `MenuEdges` primed, so a button held while plugging doesn't fire; it can drive at once |
| Alt+F4 / window close / Steam "Exit" | close request → save if dirty → quit. Settings are also safe if the process is killed outside Settings (already saved on leave) |
| Steam Deck | built-in controls are one pad (Deck glyphs); 1280×800 = design space 1:1; fullscreen default; Window size disabled; QUIT hold works with the Deck's A |
| 1280×720 / 1080p / 16:9 | scales by height (`UiCanvas`); layout centred; background bleeds |
| Two devices press at once | §18.2 order rule; the second device's press is dropped that frame (no double confirm) |
| Mouse moving while a pad navigates | the mouse takes focus only after moving ≥ 8 px over an item; pad input hides the cursor and keeps its focus |
| Mashing from results | the entry reset needs a release; focus starts on PLAY, so two quick A's go to select, never quit |
| 5+ devices | the menu doesn't care; select caps at 4 (§6.8) |

### 18.8 By player count (connected pads; rule 5)
| Pads | What differs |
|---|---|
| 0 (KBM) | keyboard glyphs; one "Keyboard" chip |
| 1 | the usual solo couch / Deck case: the title press comes from that pad, it drives and joins as ● P1 |
| 2–4 | same menu; one chip per pad; any pad drives (Q-105); at PLAY the title device (● P1) and the confirming device (▲ P2, if different) are joined, the rest press Ⓐ in select, whose empty columns invite them (pillar 5) |
No camera, no split, no per-player panels: every §18 screen is identical at every count.

### 18.9 Accessibility (these screens)
- Text ≥ 22 px (version, chips, headings, footers), body 24–26, items 36, wordmark 96. Help and Playtest have no scrolling; long content pages. Layout holds 150% text later on home and Settings (48 px rows fit 39 px text; item boxes grow to 64); Help/Playtest at 150% need fewer blocks per page (TBD: 3 blocks, lists in two pages).
- Focus = fill + white frame + ▸, never colour alone; disabled/unavailable = Off text (+ the reason in words); greyscale-safe (white/grey only, no player hues; element glyphs carry shapes, §2).
- Holds have press-twice; ring + label as the twin of any hold sound. Focus/confirm sounds always pair with the frame change; volume and shake changes preview themselves (tick, shake).
- No timers. Motion: the title's 1 Hz opacity pulse (no flash, never below 60%) and the 0.3 s shake preview; reduced motion (later) drops both.

### 18.10 Playtest (temporary: remove before anything public)
User ask (2026-11-08): "add a temporary 'play test' section where we can guide through a play test / launch premade scenarios". **Purpose:** a tester reads how to playtest, then starts a premade situation (a boss, a choice, a build) without console commands. **Priority:** (1) the scenario and what to try, (2) Launch / not available, (3) what to watch for, (4) the guide.
```
+ PLAYTEST  [TEMPORARY · test builds]                                                       +  y 24 Bold 36 · chip 22 px Txt2, 1 px Rule
+--------------------------------------------------------------------------------------------+  rule y 88
|┏━━━━━━━━━━━━━━━━━━━━━━━━┓ | Lockdown AI (biome boss)                                1 / 1   |  title Bold 30 y 104
|┃ How to playtest        ┃ | 2–4 players · ~6 min                                            |  meta 24 Txt2 y 148
|┃ Read first             ┃ | Start at the biome boss with a mid-run build. Learn the         |  summary ≤ 2 lines 24 px, y 184
|┗━━━━━━━━━━━━━━━━━━━━━━━━┛ | terminal sync and the core windows.                             |
|  Full run                  | TRY                                                             |  22 Off caps, y 272
|  1–4 players · ~12 min     | · Break two lit terminals in different sectors together          |  ≤ 5 lines 24 px from y 304, pitch 34
|  Lockdown AI (biome boss)  | · …                                                             |
|  2–4 players · ~6 min      | WATCH FOR                                                       |  y 498
|  …  (≤ 8 scenarios)        | · Do you know where the next lit terminal is?                   |  ≤ 4 lines from y 530
|                            | Not available: missing weapon/coilgun      (only when it is)    |  24 px Txt y 696
| Ⓐ Launch  ✥ Move  Ⓑ Back                                                                   |  y 744
+--------------------------------------------------------------------------------------------+
```
| Part | Spec |
|---|---|
| **List** | x 38–398, 64 px rows from y 104 (entry 1 + ≤ 8 scenarios = 9 rows, ends y 680): title 24 px Bold (Txt2; Txt when focused; ≤ 24 characters, then …) + meta 22 px Txt2 ("1–2 players · ~15 min"). Focus as Help. Unavailable: meta becomes "not available" in Off |
| **Entry 1: How to playtest** | the guide (from the qa-lead playtest guide: what to do, console shortcuts, known gaps, where the replay is, `/playtest-debrief`). Same pane parts, meta "Read first"; paged; **no Launch** (the hint bar drops it) |
| **Pane** | x 430–1242 (812 px): title Bold 30 at y 104 · "1 / 2" right-aligned (multi-page only) · meta 24 px Txt2 · summary ≤ 2 lines 24 px Txt · "TRY" 22 px Off caps + ≤ 5 bullet lines 24 px · "WATCH FOR" + ≤ 4 bullet lines · status line at y 696 · more text = more pages (LB/RB, ←/→) |
| **Hint bar** | "Ⓐ Launch · ✥ Move · Ⓑ Back"; on paged entries "Ⓐ Launch · ◀▶ Page · Ⓑ Back"; no Launch on entry 1 or an unavailable scenario |
- **Data:** `content/base/presentation/playtests.json` (`PlaytestDoc` in `Evolve.Core/Menus/MenuDocs.cs`): a guide (title, players, minutes, summary, pages) + ≤ 8 scenarios (id, title, players "1–2", minutes, summary, try, watch, launch = a run, or a wave + arena, plus console lines run once at start: `run goto 7`, `give weapon …`; recorded sim commands, so replays stay valid). Meta line = "<players> players · ~<minutes> min". Text: qa-lead. **PLAYTEST shows on the menu only while this file exists** (proposal); a public build drops the file, and the item goes with it.
- **Launch:** A → character select exactly as PLAY (§18.1 join rule). The select top strip's title becomes **"PLAYTEST · <title>"** (Bold 30, fits to the room left, then …); everyone joins and picks as usual (a scenario never overrides picks; its summary may suggest one). Ready-up → the run starts with the scenario setup. The in-wave dev line shows "PLAYTEST · <title>". Results → Main menu as usual (focus PLAY); results "Same team again" keeps the scenario (banner stays). Leaving select (last player leaves, run setup › Main menu) drops the scenario.
- **Not available:** a scenario whose run, wave or arena ID is missing from the loaded content shows "Not available: <reason>" (e.g. "no run run/biome-2") at y 696 and can't launch; it stays focusable so the reason is readable.

| Case | Behaviour |
|---|---|
| Fewer or more players than the meta says (a 2P scenario launched solo) | allowed; the meta line is advice, never a gate (select caps at 4) |
| 4 players | as PLAY; everyone joins in select; one confirms in the list |
| No scenarios in the file | the list shows the guide only |
| More than 8 scenarios | the first 8 show; the validator warns |
| Pad unplugged in the list | as home (toast; nothing pauses) |
| A scenario's start command fails at run start (e.g. `run goto` past the run's end) | the run starts plainly at wave 1; toast "Playtest setup failed: <command>" in select's toast style; logged |
- **Profile:** playtest runs save replays as usual; whether they count for recipe discoveries and (M4) research is Q-107 (proposal: they don't).
- Suggested starter scenarios (qa-lead's call): Full run · Warden Unit (mini-boss) · Lockdown AI (biome boss, 2–4P) · Hardened Lockdown at Choice 2 · Elements and reactions (an element kit, god mode) · Fusion bench (two fusable tier-2 parents and the fee: it reveals a recipe, so Q-107 matters) · Overclocked heat · 4-player stress.

## 19. M3 playtest changes (2026-11-13)
**Status: Proposed** (ui-ux-designer, 2026-11-13). Sources: `docs/playtests/2026-11-13-m3-debrief.md` (C2–C6 approved by the user, findings F06, F08–F10, F14–F17, F23, F25), [BUG-0009](../qa/bugs/BUG-0009-select-no-mouse-input.md), [BUG-0010](../qa/bugs/BUG-0010-no-disconnect-pause-overlay.md), and Q-108 / Q-109 / Q-110 (decided). Positions are in the 1280×800 design space (`UiCanvas`), like the rest of this doc. Text in examples is placeholder; values come from data and sim queries (§1 "sim is the source").

### 19.1 Objective target HP bars (C2, F06)
**Purpose:** show how much damage a destructible objective still needs ("vents seem a little too spongey and need a health bar"). **Generalized:** any enemy whose def sets `objectiveTarget` (Lockdown vents today) and every Hunt-marked target gets the same bar. Bosses keep the boss block (§13); regular enemies and elites get nothing new.

| Part | Spec (800p) |
|---|---|
| Anchor | screen point above the entity's top (data `hudAnchorHeight`, default = model height) − 10 px. Vents are static, so their bars never move. A Hunt target's chevron moves up 14 px to sit above the bar |
| Box | **100 × 24 px**: a 24 × 24 glyph cap on the left (wave glyph ▦ / ⊛, 18 px, white on 70% black, 2 px hostile frame) + a **72 × 10 px bar** centred vertically to its right (4 px gap) |
| Bar | 2 px frame in the hostile token (the §11.4 edge-pointer hostile frame, never a player colour), 1 px dark gap, **6 px fill white `#F2F2F2` on 60% black**, quarter ticks (1 px dark). Lag chunk light grey 0.4 s then drains (as §4). Fixed size at every zoom (it must read at max zoom-out) |
| Visible | **always** while the target is alive and on screen, full HP included (it says "this can be broken"). Not drawn where it would fall under the top HUD band or a corner panel (the edge pointer covers that case, §11.4) |
| Hit | the frame brightens to white for 0.1 s per hit (no flash; off with flash reduction). Damage numbers follow the normal setting (§4) |
| Invulnerable (data, if any) | fill hatched + ⛨ 14 px on the cap |
| Destroyed / shut | fill drains to 0, the cap becomes ⊗ for 1 s, then fades 0.3 s |
| Objective line | each pip in row 1 (§11.2: vents ▦, Hunt ⊛) gets a **22 × 4 px HP sliver** 2 px under it (white on 60% black). Shut / dead pips have none. So off-screen targets' HP reads too |
| Edge pointer | unchanged (no HP on the 36 px pointer) |
- **1–4P:** identical; at 3P+ there's one more vent (Q-097), so up to 5 bars; they never overlap because vents are placed apart (level rule).
- **Later (art, F06/C11):** damage stages on the vent model (e.g. at 66% and 33%). The bar stays when they land.
- **Accessibility:** white fill and a shaped glyph cap, no red/green; reads in greyscale; colorblind modes change nothing; no text.

### 19.2 Readable labels (C3: F09, F10, F14)
**(a) Role word.** The role word comes from the role registry's `displayName` (systems-designer), never `Role.ToUpperInvariant()`. Role `any` displays **BALANCED**.
| Where | Spec |
|---|---|
| Roster tile (120 px) | role word 22 px Bold, centred, tile bottom − 28 px ("BALANCED" ≈ 108 px at 22 px Bold: fits). On the 96 px two-row roster (launch) the icon only |
| Column row 3 (§6.4) | role icon + word 22 px right of the name; the name steps 30 → 24 px when it doesn't fit (as built) |
| Details modal page 1 | "Role: Balanced · good at everything, best at nothing" (role `hint`, data) |

**(b) Melee / Ranged + family line (F10).** "Melee" today is a *family* (`family:melee`, "not a range rule"), so the card needs a separate reach word.
- **Reach** comes from the sim (`PreviewWeapon.Reach`: melee / ranged / both). Data: a `reach` field on the delivery tag values (proposal: `strike` → melee; `projectile`, `beam`, `area`, `summon`, `deployable` → ranged), overridable per weapon. systems-designer + combat-designer confirm the mapping.
- **Reach glyphs** (art; placeholders): `{melee}` a swing arc over a short blade · `{ranged}` an arrow with two trailing dashes. Never a player shape, element pictogram or mode badge. Always with the word where there's room.
- **Family line**: "{family displayName}: {family hint}", e.g. "Tech: drones and devices". The words are **systems-designer's** (being written for the family registry: `displayName`, `hint`); until they exist the client shows the tags.json `description`.

| Layout | Shop weapon card | Summary line | Detail modal |
|---|---|---|---|
| 1P (191 × 230) | new line under the name (card y + 100, or + 70 when the name is 1 line): `{ranged}` 20 px + "RANGED · Tech" 22 px Txt2 | "Attack Drone T1 · RANGED · auto summon · ≈ 21 DPS (est.)" | page 1, line 2: "RANGED · summon · 2/s · range 8 m"; line 3: the family line |
| 2P (137 × 200) | same line, glyph + "RANGED" 22 px Bold Txt2 (no family) | same | same |
| 3P / 4P (137 × 128; 110 with 5 cards) | glyph only, 20 px, on the tier row at card x + 44 (right of "T1") | same (the word lives here) | same |
- Both reaches (some Evolved hybrids): "MELEE + RANGED", and the behaviour line says which part is which. Owned weapon tiles show no reach (no room); their modal does.
- **Card reach line never truncates** (2026-11-16, F5: 2P drew "RANGED · B…"; replaces the 2P row's wording). 1P/2P, one line, width = card − 20 px, measured at the live text scale; first that fits wins: (1) "RANGED · Bio" 20 px Bold Txt2 · (2) "RANGED" + the §21.2 family tag glyph 22 px (6 px gap) · (3) "RANGED" alone · (4) no line. The summary line and modal keep the words. Expected: 1P = (1) at 100/130%; 2P = (2) at 100%, (3) at 130%; hybrids "MELEE + RANGED" fall to (4) at 2P. Self-test fails on any "…" here.

**(c) Serum vs implant cards (F14).** Distinct by frame shape, a band and the word, never by hue:
| | **Serum** | **Implant** |
|---|---|---|
| Corners | **pill**, radius 16 | **square**, radius 2 |
| Top | no band; flask glyph 22 px + "SERUM" 22 px Bold Txt2 at card (10, 8) | a **32 px solid header band** (`CardBand` ≈ `#2a313c`, art token) across the card top: slot icon 26 px + "IMPLANT · ARMS" 22 px Bold Txt (3P/4P: "IMPLANT" + icon) |
| Frame | 1 px `CardLine` (focus: 3 px white, as all cards) | 2 px `CardLine` (focus: 3 px white) |
| Bottom | "stacks" 22 px Txt2 above the ribbon (when no ribbon) | ribbon "→ empty {arms}" / "⚠ replaces Hydra Gland" (as built) |
| Detail modal title | flask + "SERUM · FOCUS SERUM" | slot icon + "IMPLANT · ARMS · HYDRA GLAND" |
- The kind word shows at **every** layout (the build hides "IMPLANT" at 3P/4P today). The summary line starts with the kind: "IMPLANT {arms} · Neural 1 → 2 ★ · …" / "SERUM · Myo 1 → 2 · …".
- Level-up offers stay mixed (2 serums + 1 implant, Q-110), so the implant must stand out in the row: band + square corners do it at 2.5 m and in greyscale. Pick cards never show weapons, and "square" is not the weapon "notched" corner, so the shape languages don't collide.

### 19.3 Results exit: Retry · Character select · Menu (C4, F15)
Replaces §15.1's "Same team again" + Start › "Main menu (hold Ⓐ)" and §15.3's Confirm/Menu rows. Header, run track, columns and Build details stay as built.
```
+-- results bar x 38–1242, y 676–776 (as built) ---------------------------------------------+
|  ┏━━━━━━━━━━━━━━━━━━━━━━━━━┓   ┌─────────────────────────┐   ┌─────────────────────────┐     |
|  ┃▸      RETRY             ┃   │    CHARACTER SELECT     │   │       MAIN MENU         │     |  y 688–744
|  ┗━━━━━━━━━━━━━━━━━━━━━━━━━┛   └─────────────────────────┘   └─────────────────────────┘     |
|  x 76–436                      x 460–820                     x 844–1204                      |
|              ◀▶ Choose   Ⓐ Confirm   Ⓨ Build details                                         |  y 750, 22 px Txt2, centred
+---------------------------------------------------------------------------------------------+
```
| Part | Spec |
|---|---|
| Buttons | 3 × 360 × 56, 24 px gaps, y 688. Label Bold 30, centred. Unfocused: `Card` fill, 1 px `CardLine`, text Txt2. **Focused:** `Card` fill + 2 px Txt frame + ▸ 30 px at x + 16, text Txt, and the 18 px shape of the player who last moved the focus at the button's top-left (−9, −11) in their colour |
| Hint line | y 750, 22 px Txt2, centred, glyphs of the last device that sent input. 2P+: the per-column hint rows go; each column keeps one line "Ⓨ Build" (that player's glyph) at its bottom, column y 628 |
| Countdown (2P+) | header outcome text is replaced (as built) by "▲ P2: Retry in 2 · Ⓑ cancels" / "… Character select in 2 …" / "… Main menu in 2 …" (30 px, data `resultsLaunchSeconds`) |

| Input | Pad | KBM | Does |
|---|---|---|---|
| Move | d-pad / LS ← → (no wrap) | ← → / A D, mouse hover | one **shared** focus, any joined connected player moves it (the §18.2 pattern); starts on RETRY. Locked during a countdown |
| Confirm | A | Enter / click | 1P: at once. 2P+: starts the named 2 s countdown (any B cancels, as built) |
| Back | B | Backspace | modal → else cancel the countdown → else nothing |
| Detail | Y | Tab | Build details in your own column (as built) |
| Start | — | Esc | nothing (the inline menu is gone; Quit to desktop lives in the main menu) |
- **No holds anywhere** on this screen. The 1.0 s input guard stays.

| Option | Does |
|---|---|
| **RETRY** | same slots, devices, characters, difficulty and playtest scenario, **new seed**, straight into the run (no select): load → starting picks (§19.7) → W1 |
| **CHARACTER SELECT** | today's "Same team again": select with the team joined, last characters hovered, nobody ready |
| **MAIN MENU** | main menu, team unjoined, focus PLAY (§18.1) |
- **Retry unavailable** when a slot "left" (continue without) or is disconnected: label in Off + 22 px sub-line "▲ P2 left"; A shows the toast "▲ P2 left the run · use Character select" (2 s). Still focusable, so the reason reads. (Retrying with fewer players would re-colour slots without asking.)
- **TBD (user request): "more fun stats" on this page later** (per player: damage dealt, kills, best weapon, HP healed, revives, money spent, …). Space: the 1P right column (x 830–1242, y 124–664, shared with Research data) and, at 2P+, a page 2 of Build details. The same numbers serve the debrief's human-vs-bot metric. Needs a sim `RunStats` query.

### 19.4 Break: READY from any tab, vote highlight, smaller detail modal (C5)
**(a) READY from any tab (F17: "make the top right ready selectable so any page can ready as well").** The header ready chip (§5.3) becomes a focusable button.
| Layout | Chip box | Font |
|---|---|---|
| 1P | x 1110–1242, y 30–66 (132 × 36) | 22 px Bold |
| 2P | 132 × 34, right edge = panel right − 12, y 79–113 (P1 x 490–622 · P2 x 1098–1230) | 22 px Bold |
| 3P / 4P | 120 × 30, right edge = quadrant right − 12, y quadrant + 8 (TL x 502–622, y 32–62 · BL y 432–462) | 22 px Bold |
- Content: 16 px hollow box ☐ (not ready) or ✔ (ready) + "READY". States: not ready = 2 px `#4a5260` frame, text Txt2 · ready = 2 px player-colour frame, Txt · **focused** = 3 px white frame + the player's 18 px shape at its top-left (−9, −11), exactly like a focused card · ready + focused = white frame + ✔.
- **Reach it:** d-pad / LS **↑ on the top row of any section** (or any ↑ / ↓ in a section with nothing focusable) moves focus to the chip. ↓ returns to that section's remembered focus. LB / RB from the chip change section as usual and leave the chip. KBM: hover = focus, click = A. Not focusable while a modal is open.
- **A on the chip = A on the READY button** (§5.10): not ready → ready (1P choice break without a vote: the §12.5 ready-mode board, once per break); ready → not ready. B un-readies anywhere, as now.
- While the chip is focused, the **summary line shows the READY summary** ("◎86 unspent · 1 pick waiting (carries over) · 1 card locked"), so the warnings are seen before A. Hint bar: "Ⓐ Ready · ↓ Back" (ready: "Ⓐ Not ready · ↓ Back").
- The READY tab stays (RB RB RB A still works).

**(b) Clearer vote highlight (F16).** Changes to §12.2 (board and last call):
| # | Element | Spec |
|---|---|---|
| 1 | Cursor bracket | **56 px arms, 5 px thick**, inside the card corner, shape **26 px** (built: 36 / 4 / 20) |
| 2 | Looked-at card | any card under ≥ 1 cursor: fill `CardHi` (≈ +10% lightness, art token) and **lifted 8 px** (y 96–592). **1P only:** plus the 3 px white focus frame, and the other cards dim to 70%. 2P+: no white frame (it couldn't say whose) and no dimming |
| 3 | Votes band | replaces the bare voter row: a band at card bottom (x card + 12 → end − 12, y end − 72 → end − 12, 60 px tall), `Strip` fill, radius 4. "VOTES" 22 px Off at left · pips **32 px** (solid shape, player colour, dark outline) · "▸ LEADING" / "TIE" 22 px Bold right-aligned. No votes: "no votes" 22 px Off |
| 4 | Your vote (1P) | the band also shows "✔ YOUR VOTE" 26 px Bold after the pip |
| 5 | 1P confirm beat | §12.5's "0.5 s confirm on the card" (not built: the board closes on the press): on A the pip drops in (scale 1.3 → 1 over 0.15 s), "✔ YOUR VOTE" shows, the other cards dim to 50%, then the board closes at 0.5 s. Input ignored during the beat. Reduced motion: no scale |
- Branch card text above the band moves up by 20 px (the band is taller than the old voter row): arena line at card y + 396 at most (it must end above the band at y + 424).

**(c) Smaller detail modal (F23).**
| Layout | Built | Proposed |
|---|---|---|
| 1P | 784 × 592 at (46, 120) | **600 wide, content-fit height (min 240, max 456)**, x 138–738 (centred on the 800 px section body), top y 132. The weapon tiles row (y ≥ 616) and the build column stay visible |
| 2P | 580 × 608 (566 under a nudge) | **548 wide, content-fit height (min 220, max 456)**, x panel + 24, top = panel y + 48 (+ 42 under a nudge). The tiles row (panel y + 514) stays visible |
| 3P / 4P | 580 × 272 | unchanged |
- **Height** = title row 40 + lines × 30 + 24 padding (+ 26 with a hold bar), clamped. Computed for the opened item; on ◀▶ to a neighbour it **only grows, never shrinks** while the modal is open (no jumping).
- **Type** in 1P/2P modals: title 26 px Bold (1P was 28), body 22 px at a 30 px pitch, section labels 22 px Bold caps (built: 20, below the §1 minimum).
- **Weapon page order:** page 1: behaviour sentence · reach line (§19.2) · family line · DPS line · slots / combine / FUSE IN / FEEDS line · every loss. Page 2: WITH YOUR BUILD · FUSES WITH. Last page: TAGS (22 px). Fewer lines per page means more pages, never scrolling.

### 19.5 Disconnect pause overlay (C6, F08, BUG-0010)
**Where:** waves (incl. intro, banners, second wind, boss phases), break panels and modals, vote board and last call. **Not:** title / main menu (toast only, §18.7), select (the column's Disconnected state, §6.7), results (below).
```
                      full screen: 60% black dim over everything (bleeds to the window edge)
+------------------------------- card x 290–990, y 232–568 -------------------------------+
|  ▲  P2'S CONTROLLER DISCONNECTED                                                         |  shape 44 px at (322, 256) · title Bold 36 at (382, 258)
|     Plug it back in, or press Ⓐ / Enter on any free controller                           |  26 px Txt at x 322, y 320, width 636, ≤ 2 lines, pitch 34
|     to take over ▲ P2.                                                                   |
|  ─────────────────────────────────────────────────────────────────────────────────────  |  1 px Rule, y 404
|  PAUSED · all timers stopped                                                             |  22 px Txt2, y 420
|  ┌───────────────────────────────────────────────────────────────────────────────────┐  |  2P+ only: button x 322–958, y 464–520
|  │ hold Ⓧ   Continue without ▲ P2                                               ◔    │  |  26 px Bold; 24 px hold ring at x 926
|  └───────────────────────────────────────────────────────────────────────────────────┘  |
|  ▲ P2 sits out the rest of this run. Their money is frozen; enemy numbers stay the same. |  22 px Off, y 532
+------------------------------------------------------------------------------------------+
```
| Part | Spec |
|---|---|
| Card | `ModalBg` 96%, radius 8, **3 px frame in the dropped player's colour** (2+ dropped: Txt2) |
| Solo | the same rows without the button and its help line: card **y 300–534**, rows shifted +68 (shape y 324, body y 388, rule y 472, PAUSED y 488) |
| 2+ dropped | title "2 CONTROLLERS DISCONNECTED", one row per dropped player under it (shape 32 px + "▲ P2 · Xbox pad", 26 px, pitch 40); every row below and the card bottom move down 40 px per extra player; the button reads "Continue without ▲ P2 ■ P3" |
| No free device | (every connected device is already in a slot) the body becomes "Plug it back in to continue." |
| Glyphs | "Ⓐ / Enter" lists the glyph of every *free* device kind (pad A; Enter only if the keyboard isn't in a slot); the button uses the glyph of the last joined device that sent input |

| Who | Input | Does |
|---|---|---|
| the dropped pad | reconnects | slot restored → Resuming |
| any **free** device (a pad in no slot; the keyboard if KBM isn't joined) | A / Enter / left click | **takes over** the lowest dropped slot (the slot keeps character, build and wallet; the controls profile is that device's, §6.5). Toast "▲ P2 is now on Xbox pad" 2 s. → Resuming when no slot is still dropped |
| any **joined, connected** player (2P+) | **hold X 0.5 s** (KBM hold L; press-twice option, §8) | **continue without** every dropped slot (Q-064: out for the run, the run keeps its player count, wallet frozen) → Resuming |
| anyone | anything else | nothing: Start / Esc don't open pause, B does nothing |
- **"Continue without" is hidden in solo** (answer to qa, BUG-0010: it would end the run), and also whenever every active player is dropped (it would leave no one). Hold X, not A, so a joined player's A can never be confused with a take-over.

| Resume | Spec |
|---|---|
| Waves | the card becomes "RESUMING IN 3" Bold 49 centred at y 360 + "▲ P2 is back" (or "… is now on Xbox pad" / "… sat out") 26 px at y 424; the dim fades 60% → 0 over the 3 s; one tick per second (audio) with the digit as its twin; the sim stays paused until 0. A new disconnect during the count returns to the card |
| Break, vote, last call | the overlay closes at once (no count). Vote board / last-call timer +3 s (§12.4). Holds running at the pause were cancelled; modals stayed open (§5.12) |
| After "continue without" | wave: their character leaves the arena (and revive markers go); break: their panel frame greys, "LEFT", counts as ready (§5.12); vote: "left", never waited on; results: "left at W3" (§15.4). Full table and the pause-menu entry **→ §22.4 (Proposed 2026-11-17)** |
- **Results** (no timers run there): no overlay at any player count. The column shows "controller disconnected" (as built), a running countdown cancels, and any free device's A takes over the slot (toast). The results screen must ignore the router pause (today `Main` feeds it no buttons while paused, so nothing works until the pad returns). 1P: the header line reads "P1's controller disconnected · press Ⓐ on any controller".
- **Edge cases:** debug console open → the overlay still draws, keyboard stays suppressed (R19); a free pad's A during "RESUMING" → nothing; two dropped and one taken over → the card updates to the one left; KBM can't disconnect.
- **Accessibility:** shape + "P2" + words, never colour alone; the hold has press-twice; any disconnect sound has the card as its twin; no flash; text ≥ 22 px.

### 19.6 Select: mouse rules, prompt, ready marks (BUG-0009, qa-lead)
**§6.6 mouse rules are buildable as written** (most is in `SelectScreen.MouseInput` now). Precisions:
| Mouse case | Does |
|---|---|
| KBM not joined | a left click on **any Empty column** joins (the lowest free slot, as Enter). Clicks on the roster or the strip do nothing (the build joins on any click: tighten). A click still held from the menu needs a release (built) |
| Browsing | hover a roster tile (after ≥ 8 px of movement) moves the bracket; left click a tile = move there + ready (as Enter); right-click a tile or your own column = Controls (as L); clicks on other columns do nothing |
| Ready | hover doesn't move the locked bracket; clicks on tiles do nothing; un-ready is Backspace |
| Modal open (own column) | wheel = page; left click outside the modal but inside your column = Back; tiles ignore clicks |
| Run setup | left click on the run bar = open (as Esc); click a field to focus it, click its ◀ / ▶ to change; "Main menu" still needs hold LMB 0.5 s (it unjoins everyone) |
| Cursor | shows on mouse movement, hides on key or pad input (§18.2 rule) |

**Empty-slot prompt (fix):** in the first free column only (as built): line 1 "Press Ⓐ to join" 26 px Bold at the column's centre y; **line 2 "Keyboard: Enter"** and **line 3 "Mouse: click here"**, 22 px Txt2, centred, at centre y + 40 and + 68 (≤ 200 px each, fits the 295 px column). Lines 2–3 hide once a KBM player has joined. Other empty columns show only their faint shape but still take the click.

**Ready marks: "…" → a hollow box.** The "…" read as truncated text. In every ready list (select top strip, break shared strip, 3P shared quadrant, vote board strip) "not ready" / "still choosing" is a **hollow square 18 px with a 2 px Txt2 stroke** (the header chip's ☐); ready / voted = ✔. Vote board: choosing ☐ · later ⏭ · no vote — · voted ✔. Player rows drop the trailing ellipsis ("choosing", not "choosing…"). Example strip: "● ✔  ▲ ☐  ■ ☐ · waiting on ▲ P2 ■ P3" (the build's "waiting on P2" adds the shape).

### 19.7 Starting picks before wave 1 (Q-110)
Each player picks **an implant, then a serum**, before W1, in the break screen's PICKS section (one screen model, §5.2).
```
select launch / Retry ─► W1 arena loads (frozen, players at spawn; no WAVE CLEAR banner)   **→ §23 (Proposed): the arena stays hidden under an opaque backdrop until everyone is ready**
  ─► PRE-RUN BREAK: panels slide in (0.3 s); shared strip / 1P header: "BEFORE WAVE 1 · pick a starting implant, then a serum"
       PICKS  "START · IMPLANT · 1 of 2"  ─Ⓐ─►  "START · SERUM · 2 of 2"  ─Ⓐ─►  focus moves to READY (0.3 s)
  ─► everyone ready ─► "WAVE 1" intro 3 s (+ a recap chip if the two picks complete a set, §4) ─► W1
```
| Part | Spec |
|---|---|
| Tabs | PICKS · SHOP · LOADOUT · READY stay (stable positions). SHOP and LOADOUT are dimmed (Off) and skipped by LB / RB; a mouse click on them shows "Shop opens after wave 1" in the body (assumption: no starting shop; systems-designer confirms) |
| Opening focus | PICKS card 1 |
| Summary line 1 | "START · IMPLANT · 1 of 2", then "START · SERUM · 2 of 2" (replaces "LEVEL n · MUTATION") |
| Implant offer | implant cards (§19.2c; count from data, 3 assumed); every slot is empty, so the ribbon reads "→ empty {slot}". Exclusive implants carry their chip |
| Serum offer | serum cards (§19.2c), same count rule |
| Explainer (first time per profile) | one line under the cards, 22 px Txt2 (1P / 2P; at 3P / 4P on modal page 1): implants "Implants take a body slot · strong, passive · 4 slots" · serums "Serums stack without limit · smaller effects" (data: a mutation-kind `hint`, systems-designer words) |
| Reroll | the normal button and rules (cost from data; "need N" when short) |
| Ready with picks left | allowed; they carry into the W1 break like any pick (core-loop). READY button: "Ready · 2 starting picks waiting (carry over)" |
| Header | Lv 0, no XP bar change; the 1P build column / 2P build strip shows the implant as soon as it's picked |
- **1–4P:** the same flow, everyone at their own pace; 2P+ nudge as §5.10 (never forced); the hard cap, if on, auto-resolves the picks (never an implant replace: none can happen here).
- No vote; a disconnect uses §19.5. Retry and Character select → a new run, so the pre-run break happens again.
- TBD (qa-lead + systems): playtest scenarios that start past W1 (`run goto`) skip the pre-run break unless the scenario asks for it (proposal).

### 19.8 Fuse from the shop and Evolved tiers (Q-109)
**Shop card states** (added to §5.7; ribbon priority: → combines to T2 · **⛓ FUSE IN** · **▲ FEEDS** · twin ×2 · ★n):
| State | Ribbon | Summary line | A |
|---|---|---|---|
| Offer is a recipe partner of a held weapon, both at the minimum tier | **⛓ FUSE IN** | "⛓ Fuse in: + your Security SMG T2 → GUNSHIP DRONE · ◎31 + fee 46" | opens the **fuse-in preview** |
| Partner, but a tier is too low | "⛓ T2+" (Txt2) | "Fuses with your Security SMG once both are T2+" | buys normally |
| Offer is a parent of a held Evolved below E3 | **▲ FEEDS E1→E2** | "Feeds your Gunship Drone E1 → E2 · ≈ ×1.3 DPS (est.)" | loadout full: buys and feeds in one press (as buy-and-combine, Q-082) · free slot: buys into the slot; LOADOUT then lists a FEED entry |
| Held Evolved at E3 | (none for feeding) | "Gunship Drone is at E3 (max)" | normal buy |
- **Fuse-in preview** = the craft preview modal (§5.8; boxes per §19.4c), title "FUSE IN · Attack Drone (shop) + your Security SMG T2": result name, mode, "E1", ≈ DPS (est.) vs the stronger parent, build links, "Weapons 4/4 → 4/4 · no free slot needed", "◎ 31 + fee 46 = 77 · ◎86 → ◎9", "Irreversible". Several held partners: a row "Fuse with ◀ Security SMG T2 ▶" (← → change it; ◀▶ neighbour offers are off inside this preview).
- Inputs in it: **hold A 0.5 s** = buy + fuse · **X** = what plain A would have done, labelled ("Ⓧ Buy only" / "Ⓧ Buy and combine"; hidden when that isn't possible, e.g. loadout full with no twin) · B = back. Short of money: hold A disabled, reason "need ◎12 (price + fee)".
- **Evolved tier label E1 / E2 / E3** wherever a tier shows: weapon tiles (replaces "EVOLVED"), shop cards, the 3P/4P header minis ("E1"), results tiles (replaces "EVO"), modal titles ("· EVOLVED E2"). The double frame stays the Evolved marker. Owned Evolved modal: "E2 of 3 · feed a Security SMG or an Attack Drone (T2+) to reach E3" (parents and rule from the sim).
- **LOADOUT entry FEED:** "FEED Security SMG T2 → Gunship Drone E1 → E2 · free" → preview (hold A). Blocked: "… · Gunship Drone is at E3 (max)".
- Wave-intro recap chip (§4) also on a tier-up: "▣ Gunship E2".

### 19.9 Heal pickups (Q-108)
Rare drops; one heal is shared with players nearby (coop.md). Asks to art-director; the UI rule is what must hold:
| | Currency | **Heal** |
|---|---|---|
| Shape | coin disc, flat on the floor | **white cross ✚ in a rounded capsule**, upright, hovering 0.4 m with a 1 Hz bob |
| Colour | pickup gold `#FFC83D` | white core `#F2F2F2` + dark outline; soft white ground ring at 30% |
| Size | small, many | ≥ 1.5 × a coin (≥ 22 px tall at the 48 px player height) |
| Motion | magnets to players | no magnet (assumption; systems-designer) |
- Never a player colour (mint P3, amber P2), never an element pictogram; cross vs disc reads in greyscale and every colorblind mode.
- **Spawn:** rare, so a 1 s soft light column above it + a sound (audio); the column is the sound's twin. No edge pointer.
- **Pickup:** an expanding white ring to the share radius (0.4 s; reduced motion: a static ring for 0.3 s). Each healed player's in-world HP bar shows the growth (Auto shows it 2 s, §4) and their corner panel shows "+12" 22 px white with a 14 px ✚ right of the HP number for 0.8 s. No new widget, no heal numbers in the damage-number layer.
- **1–4P:** identical; with 4 players, only those inside the radius show "+n".
- `stat/heal-drop-chance` and `stat/heal-pickup-power` show in the Build sheet's Utility group once registered (no UI code: the stat registry).

### 19.10 Sim and data needs
- **Objective targets:** `ObjectiveHud` sub-items add per target: id, glyph, HP fraction, invulnerable flag; data `hudAnchorHeight` on enemy defs (optional).
- **Labels:** role registry `displayName`, `hint`, `icon`; family registry `displayName`, `hint` (systems-designer words); delivery tag `reach` + per-weapon override; `PreviewWeapon.Reach`; mutation-kind `hint`.
- **Results:** `Retry` = the last `RunSetup` with a new seed (playtest scenario kept); `CanRetry` → reason; later `RunStats(player)`.
- **Disconnect:** router `DroppedSlots`, `TakeOver(slot, device)`; sim command `action/continue-without` (Q-064) for replays; the resume count is client-side.
- **Starting picks:** `PickOffer.Source` (level / start / bonus item) + its index "1 of 2"; the start-pick queue at run start; run data flag for a starting shop (default off).
- **Fusion (Q-109):** `PreviewFuseIn(player, offer, ownedIndex)`, `action/fuse-in`, `EvolvedTier(player, slot)` + max, `PreviewFeed`, `action/feed`, buy-and-feed on a full loadout.
- **Heal pickups:** a pickup kind in data with its visuals (art) and the share radius from coop data.

### 19.11 Still open
- Reach mapping per delivery and per weapon (systems + combat); family `hint` words (systems).
- Whether the pre-run break has a shop (systems; assumption: no).
- Results countdown at 2P+ kept at 2 s (as approved for Same team again); drop it if the user wants instant exits.
- Feed rules (which parent tier feeds, the E-tier multiplier) and the Evolved power pass (systems + balance; Q-109).
- Heal pickup magnet and full-HP behaviour (systems).

## 20. M4: meta, unlocks, difficulty, accessibility
**Status: Proposed** (ui-ux-designer, 2026-11-13, M4 Issue 1). Built by Issues 4–9. Aligned with `content/meta/meta-unlocks.md` (Proposed: research formula, Cold Storage, locks, profile v2) and `difficulty.md` Base modes (Proposed: `display`, `description`, `order`, `default`). Where those wait on Q-112 to Q-115, the UI here works for every answer. Positions are in the 1280×800 design space (`UiCanvas`). Example text is placeholder: all words and numbers come from data and sim queries (§1 "sim is the source").

**Assumptions:** (A1) Q-114 (a): Baseline and Bulwark start, Overclocked costs research 100, Cryo Failure is unlocked by the Cold Storage challenge. (A2) Q-115 (a): only Auto-Shotgun is a locked weapon, so the slice Lab has 1 + 4 serums + 2 items + 1 subject = 8 entries for 310 research. (A3) No ascension in M4, so the run setup's Ascension field stays hidden. (A4) No pause menu in M4 (§18.1 TBD), so "abandoned run" has no UI yet. (A5) Challenges are evaluated once, at run end (meta §3), so in M4 a completion only ever shows at results.

### 20.1 Shared tokens
| Token | Glyph (art draws; placeholder in wireframes) | Rule |
|---|---|---|
| **Research data** | `{rd}`: a microchip pictogram (a square with 3 pins per side), white/grey | Never gold (currency) and never ◇: ◇ already means a choice point on the results run track (§15.2). The M3 "◇ RESEARCH DATA" row becomes `{rd}` |
| **Difficulty** | `◈` + the difficulty's `display` in caps ("◈ HARD") | Words, not colour: Hard is never hostile red, Easy never green. Add-on difficulties need no art |
| **Locked** | 🔒 closed shackle · 🔓 open-shackle outline = "you can afford this in the Lab" | Txt2 at 26 px on tiles |
| **Challenge** | ⚑ flag | — |
| **NEW** | chip "NEW", 22 px Bold Txt on `Card`, 1 px Txt frame | shown while the ID is in the profile's `newUnlocks`; cleared when the item gets focus in the Lab or a select bracket hovers it |

### 20.2 Difficulty pick and where it shows
**Purpose:** the team picks one difficulty before the run, and nobody can miss which one it is. **Picked in** the existing run setup (§6.5). Nothing new to learn.
```
+ SELECT SUBJECTS     ● ✔  ▲ ☐  · waiting on ▲ P2                        ◈ NORMAL · ≡ Run setup +  y 24–72 (closed)
+ ▲ [Main menu (hold Ⓐ)]   [Difficulty  ◀  ◈ HARD  ▶]                                            +  y 24–72 (open, editor's colour + shape)
|  Hard · More and faster threats. For teams that have beaten Normal.  · research ×1.4           |  y 72–104 help line, 22 px Txt2
```
| Part | Spec |
|---|---|
| Values | the `difficulties` registry, sorted by `order` (ties by `id`); add-on entries appear with no code (Issue 4 AC). ←/→ don't wrap; the ends dim the arrow |
| Help line | `display` · `description` (≤ 70 characters, data) · "research ×{researchMultiplier}" (from data, never typed in). Normal: "research ×1" is hidden |
| Default | the last difficulty used (profile `settings` key `run.difficulty`); a fresh profile gets the entry with `default: true`. If the saved ID isn't loaded (add-on removed): the default + toast "Last difficulty not installed · Normal" (3 s) |
| Change | as built: toast "▲ P2 set HARD" (3 s), cancels a launch countdown, ready players stay ready, one editor at a time |
| Launch | "Starting on HARD in 3 · Ⓑ cancels" (built, Q-090). The countdown is the safeguard, so there's no extra confirm |

**Where the difficulty shows** (subtle: never in a wave, pillar 1. It changes no decision mid-fight):
| Screen | Shows |
|---|---|
| Select | run bar "◈ NORMAL" 26 px (built) + launch countdown |
| Wave intro (3 s) | one line under "WAVE n · TYPE": "◈ HARD" 22 px Txt2. Every wave intro, so a glance after a break confirms it |
| In waves | **nothing** |
| Break | 1P header and the 2P+ shared strip, right end before the ready list: "◈ HARD" 22 px Txt2. 3P shared quadrant: its title row |
| Pause (when it exists) | the header |
| Results | outcome line "CONTAINMENT CLEARED · 11:42 · ◈ HARD" (the "+ difficulty" of §15.2) + the research multiplier line (§20.4) |
| Retry | keeps the difficulty (§19.3) |
- **1–4P:** one team difficulty; any joined player edits it; every change is named. **Edge cases:** a player changes it during another's countdown → cancelled with the toast; two pads press Start → the first one edits (built); a playtest scenario never sets the difficulty (it may suggest one in its summary).
- **Accessibility:** words only; the toast and countdown carry the change, so no sound is needed to notice it.

### 20.3 Locked content in select (replaces the §6.3/§6.4 "Locked" lines)
**Purpose:** show goals between runs (PRD story 34) without letting anyone ready on something they can't play.

**Roster tile (120 px):**
```
┌───────────🔒┐   🔒 26 px top-right (🔓 outline when the profile can afford it now)
│ ▓▓▓▓▓▓▓▓▓▓ │   silhouette: model in near-black (`#0b0e13`) with a 2 px Txt2 rim light
│ ▓▓▓(sil)▓▓ │   NEW chip top-left once it's unlocked and not yet seen
│   DAMAGE    │   role word 22 px Bold (§19.2a)
└⌖────────{rd}┘   role icon bottom-left · unlock kind 22 px bottom-right: {rd} research or ⚑ challenge
```
**Player column, locked character hovered** (rows 4–5 of §6.4 become the unlock box; the model row shows the silhouette on the turntable):
```
+-- ■ P3 keyboard -----------------+     +-- ● P1 Deck ---------------------+
| (silhouette turntable, 🔒)       |     | (silhouette turntable, 🔒)       |
| OVERCLOCKED        ⌖ DAMAGE      |     | CRYO FAILURE        @ CONTROL    |  name + role stay visible (it's a goal)
| 🔒 LOCKED · RESEARCH             |     | 🔒 LOCKED · CHALLENGE            |  26 px Bold
| {rd} 100 · you have 64           |     | ⚑ Cold Storage                   |  24 px
| ▓▓▓▓▓▓▓▓▓▓▓▓░░░░░░░  36 more    |     | Defeat the Warden Unit while you |  bar 180 × 8 + 22 px Txt2 / condition ≤ 2 lines 22 px
| Unlock in the LAB (main menu)    |     |  have the Cryo 2-set bonus.      |
| (rule, 60% opacity)              |     | ▓▓▓▓▓▓▓▓▓▓░░░░░░░░  Best: Cryo 1/2|  progress from the plug-in's Progress()
| ⌖ Flare Pistol (60%)             |     | ⟳ Security SMG (Cryo) (60%)      |
| Ⓨ How to unlock  ✥ Move          |     | Ⓨ How to unlock  ✥ Move          |
+----------------------------------+     +----------------------------------+
```
| Case | Shows |
|---|---|
| Research, short | `{rd} 100 · you have 64` + bar + "36 more" + "Unlock in the LAB (main menu)" |
| Research, affordable | bar full, "you have 166 · ready to unlock in the LAB", tile 🔓 |
| Challenge | ⚑ name, condition (data text, ≤ 2 lines at 22 px; longer → "Ⓨ How to unlock"), progress bar + the plug-in's progress text |
| Challenge with no progress yet | "Not attempted yet" in place of the bar |
| Unlock data broken (unknown challenge; the lint should stop it) | "🔒 LOCKED · not available in this build" |
| **A on a locked tile** | nothing is readied: the tile does a 6 px side bump (0.2 s) and the hint bar shows "Locked · Ⓨ how to unlock" for 2 s (built behaviour, kept) |
| **Y on a locked tile** | Details opens **on the Unlock page** (§6.5 page 4 moves first for locked characters: Unlock · Overview · Stats · Kit) |
| Character just unlocked | full model, NEW chip on the tile and "NEW" next to the name in the column until a bracket hovers it |
- **Unlock in select?** Not in M4: buying stays in the Lab (Q-118). Select only points there.
- **Random:** the "?" tile gets a 22 px sub-line "of 2" (the unlocked count). The column for Random reads "Random: one of your 2 unlocked subjects. Locked ones are skipped." So nobody wonders why Overclocked never comes up. All unlocked: no sub-line.
- **1–4P:** locks and progress are per profile (one per install), so every column shows the same lock. Four players on a locked tile each see their own copy. Duplicates are allowed, so each slot always has ≥ 2 choices. Challenge credit goes to the team.
- **Locked weapons, mutations and items get no UI in a run.** The `WorldSetup.Available` snapshot means shops, picks, starting picks, item picks, the special shop, recipe hints and Help never show them (meta §2). There is no "N locked" in a run (pillar 1, pillar 3: a teaser in the shop isn't a choice). The counts appear only where a player can act on them: the main menu LAB item (§20.5), the Lab tabs, and the results "Next" line (§20.4).
- **Accessibility:** the lock is a glyph + words, never only a dark tile; the progress bar has its numbers; reduced motion = no bump and no turntable.

### 20.4 Results: research, challenges, NEW UNLOCK (fills §15.2's reserved row)
**Priority (added after §15's list):** (5) research earned + new total, (6) a challenge completed / its progress, (7) the next goal.

**1P** (the right panel x 830–1242, y 124–664, built empty):
```
+-- x 830–1242, y 124–664 ---------------------+
| {rd} RESEARCH DATA                           |  26 Bold Txt2, y 138
|   +91                                        |  Bold 49, y 172 (count-up 0.8 s)
| Every run                     +4             |  24 px, pitch 28, from y 244: the sim's breakdown lines
| Fights cleared · 7            +35            |   (label + amount; ≤ 5 lines, the rest merge into
| Bosses down · 2               +16            |   "Other +n")
| Containment cleared           +10            |
| Hard ×1.4                     +26            |  multiplier line only when ≠ ×1
| ──────────────────────────────────           |  rule y 388
| Total  64 → 155                              |  26 Bold, y 400
| Next: Overclocked · ready in the LAB 🔓      |  22 Txt2, y 436, ≤ 2 lines
|                                              |
| ⚑ CHALLENGE                                  |  22 Off caps, y 500
| Cold Storage · Best: Cryo 2/2  ✔ COMPLETE    |  24 Bold, y 530
| ▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓ by ■ P3                 |  bar 220 × 8, y 566 (+ who, 2P+)
| ★ NEW UNLOCK: Cryo Failure (subject)         |  24 Bold, y 596, after the reveal docks
+----------------------------------------------+
```
**2P–4P** (the M3 line at y 128 becomes a two-row band; columns move from y 160 to **y 204–664**, 460 px tall, still enough for the 4P build, §15.2):
```
+ RUN OVER · lost in W4 of Containment · 7:12 · ◈ NORMAL ---------------------------------+  header y 24–112
| {rd} +32 research data · total 64 → 96 · next: Overclocked, 4 more                        |  y 124–156, 24 px Txt
| ⚑ Cold Storage · Best: Cryo 1/2 (this run 1/2)                                            |  y 160–192, 24 px Txt2
+-- ● P1 Baseline Lv9 ---+-- ▲ P2 Bulwark Lv9 --+-- …                                       +  columns y 204–664
```
- 2P+: the breakdown opens in your own column with **X "Research"** (a modal, the same lines as 1P; "modals stay home"). Column hint: "Ⓨ Build · Ⓧ Research". 1P: X does nothing (it's already on screen).
- **Breakdown lines** come from a sim query (`ResearchBreakdown(RunResult)` → label key + amount), never UI math. Labels are data (meta formula terms).
- **Next goal** (sim `NextGoal(profile)`): if anything is affordable, "Next: <cheapest affordable> · ready in the LAB 🔓" (+ "and n more"). Otherwise the cheapest research unlock: "next: Overclocked, 17 more". Everything unlocked: hidden.
- **Challenge line:** a completed challenge first; else the one whose progress changed this run; else the nearest to completion. 1P ≤ 2 challenges, 2P+ 1 (+ "· 1 more in the LAB"). It never says "failed".

| Case | Research line |
|---|---|
| Normal run | as above |
| Lost early (floor applies) | "Minimum for a lost run → 10" as the breakdown's last line (the floor is a formula term, so it's in the breakdown) |
| Wipe before any slot ended | "+4" (the base still pays); never a 0 for a real run under the meta formula |
| Scenario or debug-tainted run | "{rd} Scenario run · no research data" / "Debug run · no research data" 24 px Off; no challenge line (meta rule 5, Q-107 (a)) |
| Profile read-only (a save from a newer version, Issue 3) | "+65 · **not saved**: this profile is from a newer version" 24 px Txt; the Next line hides |
| Save failed | "+65 · couldn't save · will retry at the main menu" (the profile stays dirty; tech-architect confirms) |

**NEW UNLOCK moment** (a challenge just completed; the only unlock that can happen at results in M4):
```
                 dim 60% over the screen (the header stays readable)
+------------------------ x 340–940, y 250–550 ------------------------+
|                          NEW UNLOCK                                  |  Bold 36, centred, y 270
|                 [ model / portrait 128 px: silhouette               |  y 324–452: the silhouette fills with colour
|                   fills with colour over 0.6 s ]                     |   from the feet up (art: a "thaw" or "boot" wipe)
|                 CRYO FAILURE  ·  @ CONTROL                           |  Bold 30, y 462
|                 Playable now in character select                     |  24 Txt2, y 500 (weapons/serums/items: "In shops and
|                 ⚑ Cold Storage · completed by ■ P3                   |  22 Txt2, y 526    level-ups from your next run")
|                                                   Ⓐ OK               |  22 px, bottom-right
+----------------------------------------------------------------------+
```
- **When:** after the 1.0 s input guard and the research count-up (0.8 s). While the card shows, the exit buttons are inert. The **first A or B from any joined player only closes the card** (that press is swallowed, so mashing can't Retry past it). The card then shrinks into the panel line (1P) or band row 2 (2P+): "★ NEW UNLOCK: Cryo Failure (subject)".
- **Several unlocks:** one card with up to 3 tiles of 96 px in a row, names under them, "+n more in the LAB".
- **Focus after a subject unlock:** the exit focus starts on **CHARACTER SELECT** instead of RETRY (Retry would replay the same characters; select is where the new one is).
- Unlocks apply **from the next run** (the snapshot never changes mid-run), and Retry is a new run, so it includes them.
- Sound: an unlock sting (audio-designer). Its twin is the card. Reduced motion: no fill wipe or scale-in, a 0.15 s fade, and the portrait is in colour from the start.
- **1–4P:** the same card at every count, centred (it covers the columns only while nobody can act). It names who completed the challenge when the plug-in reports a slot (meta §5).

### 20.5 The Lab (main menu › LAB)
**Purpose:** spend research data on unlocks, see what's locked and how to get it. **Priority:** (1) what's focused and whether you can afford it, (2) the research total, (3) what's locked by kind, (4) challenges and progress.

**Main menu:** LAB goes right after PLAY: PLAY · LAB · PLAYTEST · HELP · SETTINGS · QUIT, using the 6-item geometry from §18.3 (y 328, pitch 60; the item was called RESEARCH there). The LAB item box shows, right-aligned inside it, "🔓 2" (22 px Txt2) when 2 entries are affordable, and a NEW chip when `newUnlocks` has entries. Item help: "Spend research data on new subjects and gear · {rd} 129".
```
+ THE LAB                                                              {rd} 129 research data +  y 24: title Bold 36 · total Bold 30 right-aligned 1242
+--------------------------------------------------------------------------------------------+  rule y 88
| [▸SUBJECTS 1] [WEAPONS 1] [MUTATIONS 4] [ITEMS 2] [CHALLENGES 1]  |                         |  tabs y 100–144, x 38–758
| ┏━━━━━━━━━━━━━━━━━━━━━┓ ┌─────────────────────┐ ┌──────────────┐ |  OVERCLOCKED            |  pane x 782–1242, y 100–700
| ┃⌖            🔓 NEW ┃ │@                  ⚑ │ │              │ |  SUBJECT · ⌖ DAMAGE     |  title Bold 30 · kind 22 Txt2
| ┃   (silhouette 96)   ┃ │   (silhouette 96)   │ │              │ |  (model 128, turntable)  |
| ┃ OVERCLOCKED         ┃ │ CRYO FAILURE        │ │              │ |  Firing builds heat for |  body ≤ 6 lines 24 px
| ┃ {rd} 100        🔓  ┃ │ ⚑ Challenge         │ │              │ |  fire rate; vents.      |   (more → Ⓨ More pages)
| ┗━━━━━━━━━━━━━━━━━━━━━┛ └─────────────────────┘ └──────────────┘ |  Starts with ⌖ Flare P. |
|  cards 232 × 236 at x 38 / 282 / 526, y 160 / 408 (6 per page)   |  Cost   {rd} 100        |  26 Bold, y 540
|                                                                   |  You have 129 → 29      |  24 px, y 576
|                          ◀ 1 / 1 ▶                                |  ┌──────────────────┐   |
|                                                                   |  │ UNLOCK  hold Ⓐ ◔ │   |  button 412 × 56, y 620
|                                                                   |  └──────────────────┘   |
| Every run earns research data, win or lose. Unlocks add options, never power.                 |  y 708, 22 px Txt2
| hold Ⓐ Unlock   ✥ Move   LB/RB Tab   Ⓨ More   Ⓑ Back                                         |  y 744
+--------------------------------------------------------------------------------------------+
```
| Part | Spec |
|---|---|
| **Tabs** | one per unlockable kind in fixed order (SUBJECTS · WEAPONS · MUTATIONS · ITEMS) + CHALLENGES; label + count of locked ("MUTATIONS 4"), or ✔ when everything in it is unlocked (the tab stays, so positions never move). Add-on kinds append (≤ 6 tabs; layout limit). 22 px Bold caps, focused tab = `Card` fill + 2 px Txt frame |
| **Card** (232 × 236) | top-left: the kind's own badge (subjects: role icon · weapons: §2 mode badge ⟳/⌖ + element glyph · mutations: the serum pill / implant band frame of §19.2c · items: rarity pips) · top-right: state glyph · centre: icon 96 px (subjects as silhouettes until unlocked) · name Bold 26, ≤ 2 lines · bottom row: price `{rd} 100` Bold 26 + state |
| **Card states** | **affordable**: price Txt + 🔓 · **short**: price Txt2 + "need 36" 22 px Off · **challenge**: "⚑ Challenge" (no price) · **unlocked**: "✔ UNLOCKED" Txt2, the card at 70% (+ NEW chip if new). Never colour alone |
| **Order** | affordable (cheapest first) → short (cheapest first) → challenge → unlocked. Sorted on entry only: a purchase never moves cards while you're on the screen |
| **Paging** (Q-084) | 6 cards a page; ✥ past the right edge of a row goes to the next page, past the left edge to the previous one (no wrap at the ends); "◀ 1 / 2 ▶" at y 652 (22 px; the arrows are clickable). One page: "1 / 1" in Off |
| **Detail pane** | title, kind line, picture 128 px, body from data (subject: role, stat mods, rule, starting weapon · weapon: behaviour, mode, reach + family line (§19.2b), element · mutation: the card text, strain chip, kind · item: card text). **Never shows fusion partners**: recipes stay discovered, not listed. More than 6 lines → pages on Y ("1 / 2" at the pane's top right) |
| **Cost block** | affordable: "Cost {rd} 100" · "You have 129 → 29" · the UNLOCK button · short: button in Off "Need 36 more research data" · challenge: "⚑ Unlocked by a challenge: Cold Storage" + condition + progress (as in select) · unlocked: "✔ Unlocked" + where it now appears ("Pick it in character select" / "In shops and level-ups from your next run") |
| **CHALLENGES tab** | cards: ⚑ icon, name, progress bar + text, reward thumbnail. Pane: condition, "Checked at the end of each run", progress (best), reward (its pane line), completed: "✔ Completed" |
| **Fresh profile** | total "{rd} 0"; every card "need n"; the footer line (y 708) says how research is earned |

**Buying:** hold Ⓐ 0.5 s on a focused affordable card (the ring sits on the UNLOCK button). As on QUIT (§18.6), **press-twice also works**: a tap half-fills the ring and the button reads "Press Ⓐ again to unlock"; a second A 0.3–1.5 s later buys. Research is never refunded, so it needs the same guard as other irreversible actions (§7).
| Beat | Spec |
|---|---|
| Purchase (atomic: deduct + unlock + save, sim `ProfileRules.Unlock`) | the shackle opens (0.4 s), the card becomes "✔ UNLOCKED" + NEW, the total counts down 129 → 29 (0.5 s), toast "Unlocked: Overclocked · saved" (2 s, §18.3 toast spot). Input ignored for 0.5 s. Focus stays on the card |
| Too short | A: toast "Need 36 more research data" (2 s); the ring never starts |
| Challenge-locked | A: toast "Unlocked by a challenge · see CHALLENGES" |
| Already unlocked | A does nothing |
| Profile read-only (newer save) | the total shows "(read-only)"; every UNLOCK button is Off with "Read-only profile: from a newer version". Holds don't start |
| Save fails | the purchase is rolled back in memory (nothing spent); toast "Couldn't save · nothing was spent" |

| Role | Pad | Keyboard | Mouse | Does |
|---|---|---|---|---|
| Move | d-pad / LS | arrows / WASD | hover (after ≥ 8 px of movement) | card grid; past an edge = page |
| Tab | LB / RB | Q / E | click a tab | kind tabs, no wrap; focus → that tab's first card |
| Confirm | A (tap = press-twice step) | Enter | click UNLOCK | as above |
| Hold confirm | hold A 0.5 s | hold Enter | hold LMB on UNLOCK | buy |
| More | Y | Tab | click the pane's page count | pane page |
| Back | B | Backspace / Esc | right-click | menu, focus LAB (an empty purchase never needs saving: each one saved at once) |
| X / Start / View | — | — | — | nothing |
- **1–4 pads (Q-105):** a shared screen with one focus and no owner, like the menu. Any connected device moves, tabs and buys; no player colours. A hold belongs to the device that started it, and any focus move from another device cancels it (§18.2). The balance is one per profile (meta §5), so nobody "owns" a purchase. If the couch disagrees, it talks (nothing is per-player here). A pad unplugged mid-hold: the hold cancels, toast as on home.
- **Edge cases:** add-on content appears in its kind's tab (rule 9); a removed add-on's unlocks stay dormant and invisible (Q-102); content that became `start` in an update shows as "✔ UNLOCKED" with no NEW; more than 6 tabs → validator warning, extra kinds share a "MORE" tab (later). Debug `research add` updates the total live.
- **Accessibility:** price + state in words and glyphs; the hold has press-twice and its ring; reduced motion = no shackle animation or count-down (values jump); text sizes per §20.7.4.

### 20.6 Challenge completion: when and where it shows (pillar 1: never mid-wave)
| When the condition is met | What shows |
|---|---|
| **At run end** (all of M4: Cold Storage is evaluated in `Apply`, meta §3) | results only: the challenge line + the NEW UNLOCK card (§20.4) |
| **Mid-run** (a later plug-in that declares `midRunCheck` and reports at a slot's end) | nothing in the wave, vote or second wind. At the **next break** (panels in, after "WAVE CLEAR"): a chip in the 1P header / the 2P+ shared strip / the 3P quadrant's message row: "⚑ CHALLENGE MET · Cold Storage · unlocks after this run" 24 px Bold, `Card` with 1 px Txt frame, for 5 s, then a ⚑ glyph in the strip for the rest of the break. Results confirm it. Several at once: "⚑ 2 CHALLENGES MET" |
| Never | "challenge failed", progress bars in a run, or a toast at the main menu |
- The unlock never applies mid-run (snapshot). If a mid-run completion is followed by a quit, systems decides whether it is kept (TBD with `abandoned`, meta §1 rule 4; proposal: kept, saved at detection).
- **Accessibility:** the chip is the twin of the sting (audio); no flash; it never takes focus or input.

### 20.7 Accessibility subset (Issue 9; replaces the §18.5 "Coming later" line for these rows)
#### 20.7.1 Settings: two pages
Settings gets two tabs on LB/RB (Q-084 paging): **GENERAL** (§18.5 rows minus Screen shake) and **ACCESSIBILITY**. Tabs at x 300–700, y 28–68 (22 px Bold caps, focus as Help topics) next to the "SETTINGS" title. Screen shake moves to Accessibility, so the comfort settings sit together (§18 is Proposed, so this changes no approved text). "Reset to defaults" stays on GENERAL and resets both pages ("Reset all settings").
```
+ SETTINGS     [ GENERAL ]  [▸ACCESSIBILITY ]                                                +  y 24
+--------------------------------------------------------------------------------------------+  rule y 88
| COMFORT                                       |  PREVIEW                                    |  rows x 38–718 (680 × 48), pitch 56
| ┏━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━┓ |  (live sample of the focused row)           |  label 26 px at x 62 · ◀ value ▶ x 470–694
| ┃ Screen shake        ◀ ▮▮▮▮▮▮▮▮▮▮ 100% ▶   ┃ |                                             |  y 136
| ┗━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━┛ |                                             |
|   Flash reduction              ◀  OFF  ▶      |  pane x 750–1242, y 104–700, `Panel`,       |  y 192
|   Reduced motion               ◀  OFF  ▶      |  1 px Rule                                  |  y 248
| TEXT                                          |                                             |  y 304
|   Text size                    ◀ 100% ▶       |                                             |  y 336
| Coming later: colorblind modes · screen margin                                              |  y 704, 22 px Off
| <help line for the focused row>                                                             |  y 664, 24 px Txt2
| Ⓑ Back   ✥ Move   ◀▶ Change   LB/RB Page                                                     |  y 744
+--------------------------------------------------------------------------------------------+
```
| Row | Key (profile `settings`) | Values (default **bold**) | Help line | Preview pane |
|---|---|---|---|---|
| Screen shake | `fx.shake` | 0–100 step 10, **100** | "0% turns screen shake off." | the pane shakes 0.3 s (built) |
| Flash reduction | `fx.flashReduction` | **off** / on | "Softens hit flashes, strobes and bright bursts." | a 2 s loop: an enemy hit, a slam strike, a Shock status, at the current setting (the loop itself obeys the flash rule below) |
| Reduced motion | `fx.reducedMotion` | **off** / on | "Removes decorative motion. Gameplay motion stays." | a damage number + a panel slide-in at the current setting |
| Text size | `ui.textScale` | **100** / 115 / 130 (Q-117); 130 shows as 115 at 3–4P (Q-182) | "Bigger text in menus, HUD and damage numbers. 3–4 players: 115% max." (short, so it holds one line at 130%) | a 1P corner panel, a 2P shop card and a modal line at the chosen size; the Settings page itself re-lays out live. With 3–4 players joined (Settings from pause), the page renders at 115% and the pane's caption reads "Shows as 115% with 3–4 players" under the 130% sample |
- Global, not per player (Q-043). Live apply, saved as §18.5. A setting that lands later becomes one more row definition (rule 9).

#### 20.7.2 Flash reduction: exactly what changes
**Always (any setting):** no full-screen flash, ever (Issue 9 AC); nothing larger than 10% of the screen alternates brightness faster than 3 times a second.
**With flash reduction on:** no area larger than 10% of the screen gets more than 20% brighter within 0.25 s, and nothing anywhere alternates brightness faster than 3 times a second.
| Effect (where built / specced) | Default | Flash reduction on |
|---|---|---|
| Enemy hit flash (crowd shader, ~2 frames white; `WorldView`) | full white | 35% white tint; at most once per 0.33 s per enemy |
| Telegraph strike (2 white frames; `vfx-language.md`) | white | light hostile `#FF8FA6` (vfx-language's own rule) |
| Player hurt flash overlay (`Feedback.HurtUntil`) | bright overlay, 0.2 s | no overlay: the direction arc, the HP-lost number and the HP bar's lag chunk carry it |
| Hurt direction (`HurtHud`, playtest 2026-12-22 H3): red arc at the character toward the source, HP lost as one number per run of hits; 1P also a glow at that screen edge (~4% of the screen) | full | same (one swell per direction, it never blinks); reduced motion: the number doesn't rise |
| Burst rings (`WorldView.AddFlash`: hits, reactions, heals) | peak opacity 100% | peak 50%, no white core |
| Shock status strobe (~8 Hz, style guide §5) | brightness strobe | steady colour; vertex jitter only (the shape cue stays) |
| Overclocked heat gauge warning/vent blink (8 Hz; `WorldView`, `WaveHud`) | blink | steady: warning = orange fill with 2 px diagonal hatching; vent = steady white + "VENT" on the corner gauge. **Also proposed for the default:** slow the blink to ≤ 3 Hz (8 Hz is above the flash guideline even when small) |
| Mine arming blink | blink | steady glow + an arming ring that fills |
| Objective target bar hit (§19.1, 0.1 s white frame) | on | off |
| Ready glint (§4) | 6-frame glint | 50% brightness; "Strong" = steady outline instead of a pulse |
| Muzzle flashes, crit pops, reaction-name pops (C13) | full bloom | bloom 60%; reaction names and crits appear without a white pop (scale and text stay) |
| Big explosions, boss deaths (art) | bloom | bloom capped by the area rule above |
| UI opacity pulses (low HP, nudge, title, vote last call) | 1 Hz, swing ≤ 40% | swing ≤ 20% |
| Second wind | desaturate (already flash-free) | unchanged |

#### 20.7.3 Reduced motion: exactly what changes
**Rule:** it removes or replaces **decorative and UI motion**. It never touches motion that carries gameplay information: telegraph progress fronts, projectiles, enemy and player animation, knockback, dash, the ready glint, the camera follow and zoom. Screen shake is its own slider; turning reduced motion on shows the help line "Screen shake is set separately (above)".
| Thing | Default | Reduced motion |
|---|---|---|
| Break panel slide-in, wave intro, banners, recap chips | slide / scale 0.3 s | cut + 0.15 s fade |
| Select turntable, ready pose, column compaction slide | animated | static 3/4 view, no pose (✔ chip carries it), snap |
| Locked-tile bump (§20.3), Lab shackle and count-down, results count-up | animated | none: final values at once |
| NEW UNLOCK reveal | fill wipe + scale-in | 0.15 s fade, portrait in colour |
| Vote pip drop (§19.4), second-wind pip flight (§14) | animated | none |
| Damage numbers | rise + scale pop | appear in place, fade 0.4 s |
| Pickups (heal bob 1 Hz, coin spin) | moving | static (the heal's light column stays) |
| Low-HP pulse (HP bar + corner) | opacity pulse 1 Hz | static: fill with 2 px diagonal hatching + the HP number in Bold (the warning stays visible without motion) |
| Nudge frame pulse, title "Press any button" pulse, last-call pulse | pulse | static: a 3 px frame / 100% opacity |
| Ambient decorative motion (background fans, particles, idle sways; art) | on | stopped or halved |
| Shake preview on the Settings page | on | still on (it previews the shake slider, which is separate) |

#### 20.7.4 Text size: steps and what reflows
Steps **100 / 115 / 130%** (Q-117, recommended; §1 and §8 say 100/125/150). Everything with text scales, including damage numbers and toasts. Boxes don't grow unless listed: content reflows in this order, per screen: (1) wrap onto a line the box has budget for, (2) secondary text moves into the modal or a new page (never scrolling, Q-084), (3) names truncate with "…" (the full name is always in a modal). **Numbers, prices, costs, button verbs and warnings (▼, "you lose") are never truncated or moved** (§1 "losses are never hidden").

**3–4P cap (Q-182, user 2026-12-21):** with 3 or 4 players joined, text renders at min(setting, 115%). Four quadrants on one TV don't need 130%, and it can't fit them.
- **Which count:** at character select, the joined count, live: a 3rd player joining re-lays out at 115%; dropping back to 2 restores 130% (select re-lays out on join and leave anyway). In a run, the run's count (locked at run start): a player who leaves or disconnects keeps their quadrant, so the cap holds until results end (assumption: LEFT quadrants stay, as `ui/mockups.md` §7 BUILDS and §8 results show them). Screens with no players joined (title, main menu, Lab, Settings and Help from the menu) use the setting as chosen.
- **The setting is never rewritten:** 130% stays selected and saved; only the drawn size changes. Nothing changes mid-wave, since the count can't change in a run.
- **No toast** when the cap kicks in (assumption): the Text size help line and preview caption explain it (§20.7.1).
- The 130% column below therefore applies at 1–2P and on no-player screens; at 3–4P use the 115% column. The self-test and `ui-matrix` skip 3–4P × 130% (design-system §11).

| Screen | 115% | 130% (1–2P and no-player screens) |
|---|---|---|
| In-wave corner panel | grows to 20% × 10% | grows to 22% × 11% (still inside the 5% safe zone and clear of the top-centre block); the character name drops first (shape + "P1" stay), then the currency glyph shrinks to icon-only |
| Objective line, boss block | scale | row 3 (sub-line) drops to the wave intro |
| In-world HP bar, rings, edge pointers | unchanged (not text) | unchanged |
| Damage numbers | scale | scale; the on-screen cap drops from ~40 to ~30 (crits and reactions first) |
| Break 1P / 2P | names 2 lines | 1P: 3 cards visible with ◀▶ · 2P: 2 cards with ◀▶ (§5.11's 150% rows, now at 130%) |
| Break 3P / 4P | names 2 lines + "…" | n/a: capped at 115% (Q-182) |
| Select | — | model 96 px, rule → Details ("Ⓨ Rule"), weapon line icon + name (§6.10, now at 130%) |
| Results | names → short names | the research breakdown stays in the X modal (3–4P: capped at 115%, Q-182) |
| Main menu, Settings | fits (48 px rows hold 34 px text) | item boxes grow to 64 px; 6 items still fit (§18.9) |
| Help, Playtest | 4 blocks per page | 3 blocks per page (more pages) |
| Lab | names 2 lines | card names 2 lines + "…"; pane body pages after 4 lines |
| Disconnect overlay, toasts | fit | card grows downward (it has room to y 640) |
- Applies live from Settings; screens built during a run pick it up at their next open (§5.12). The self-test builds every screen at each step and fails on overflow (Issue 9 AC).
- Steam Deck: same defaults. 22 px at 800p on the Deck's 7" screen at ~40 cm subtends about the same angle as on a 50" TV at 2.5 m.

#### 20.7.5 Colour-blind check of the default palette
**Method:** Machado et al. 2009 simulation at full severity (deuteranopia, protanopia, tritanopia), applied in linear sRGB; greyscale = Rec. 709 relative luminance Y. Hand-computed (±3 per channel); a build lint must confirm (below).
| Colour | Normal | Deutan | Protan | Tritan | Y (grey) |
|---|---|---|---|---|---|
| P1 ● blue `#4A90FF` | blue | `#368AFD` blue | `#599BFF` blue | `#00AABB` teal | 0.29 |
| P2 ▲ amber `#FFB020` | amber | `#DFC728` yellow | `#CCB400` yellow | `#FF9B97` salmon | 0.52 |
| P3 ■ mint `#3FE0A0` | mint | `#C8C1A4` grey-khaki | `#DDCF9C` khaki | `#00DFCF` cyan | 0.57 |
| P4 ◆ violet `#B070FF` | violet | `#4B90FC` **blue** | `#3290FF` **blue** | `#A08CAD` mauve | 0.28 |
| Hostile `#FF2D55` | red-magenta | `#A3954F` olive | `#706A55` dark olive | `#FF003F` red | 0.24 |
| Currency gold `#FFC83D` | gold | `#EED644` | `#E1C724` | `#FFB6AD` | 0.63 |
| Toxic `#9BE03A` | acid green | `#E1CA4B` yellow | yellow-khaki | — | — |

| Pair | Deutan | Protan | Tritan | Greyscale | Verdict |
|---|---|---|---|---|---|
| **P1 ● – P4 ◆** | same blue | same blue | ok | Y 0.29 vs 0.28 | **FAIL**: only the shapes tell them apart |
| **P2 ▲ – P3 ■** | yellow vs grey-khaki, same lightness | same | ok | 0.52 vs 0.57 | **WEAK**: on thin outlines, saturation alone doesn't read |
| P1 ● – P3 ■ | ok | ok | teal vs cyan (lightness differs) | ok | weak in tritan only |
| P2 ▲ – gold | same | same | close | close | known; already handled (currency = white number + coin glyph, §2) |
| P2 ▲ – Toxic | same yellow | close | ok | — | handled by the element glyph; player colour is only thin lines |
| Hostile vs friendly ground effects | hostile turns olive, the same family as Thermal and amber | the hostile fill (≤ 0.28 alpha) nearly vanishes on dark floors | ok | — | **passes by shape** (hard bright edge, dark rim, stripes vs soft edges and glyphs; style guide §4), but the fill carries little |
| P2/P4, P1/P2, P3/P4 | ok | ok | ok | ok | pass |

**Proposed fixes:**
1. **Player colours: a lightness ladder** (Q-116). Spread the four player colours over clearly different lightness, so they separate in greyscale and therefore in every simulation (all three mostly keep lightness). Target Y steps ≥ 0.10 apart, all ≥ 0.18 (they must read as thin lines on dark floors). Starting points for the art-director (hand-computed, to verify with the lint): P1 `#3F7FFF` (Y ≈ 0.23) · P4 `#B98AFF` (≈ 0.36) · P2 `#FFB020` (0.52, unchanged) · P3 `#6CF5B8` (≈ 0.72). Shapes stay the primary identity, as they are today.
2. **Hostile telegraph edge** (ask to art-director): keep a 1 px white-hot inner line on telegraph edges for their whole duration (not only in the final beat), so the hostile shape reads in protanopia where the red fill vanishes.
3. **Palette lint** (tech-architect / qa-lead): move `WorldView.PlayerColors` to data (`presentation/palette.json`) and add a test that simulates the three deficiencies + greyscale and fails if any pair of player colours is closer than ΔE2000 15 in any view, or their Y steps are < 0.10. Run it on the hostile vs player colours too.
4. Colour-blind **modes** (`ui.colorblind`) stay "coming later" (Q-106); if Q-116 (a) passes, they mainly have to handle element colours.

### 20.8 Sim, data and build needs
- **Data:** `difficulties.json` `display`, `description`, `order`, `default`, `researchMultiplier` (difficulty.md) · unlock blocks + `challenges/*.json` with `displayName`, condition text, progress format (meta §3) · `registries/meta.json` breakdown label keys · `presentation/palette.json` (player colours, hostile) · settings keys `run.difficulty`, `fx.flashReduction`, `fx.reducedMotion`, `ui.textScale`.
- **Sim / profile queries:** `ResearchBreakdown(runResult)` → lines + total · `NextGoal(profile)` · `LabCatalog(profile, content)` → entries by kind with state (affordable / short n / challenge / unlocked / new) and cost · `ProfileRules.Unlock(profile, id)` → ok or reason (short, challenge-only, read-only) · `ChallengeProgress(profile, id)` → current, target, text · `RunResult` challenge completions + slot credited · `Profile.ReadOnly` · `newUnlocks` mark-seen.
- **Client:** select locked tiles/columns + Random sub-line + Details page order (`SelectScreen`); results research panel/band, X modal, NEW UNLOCK card (`ResultsScreen`); `LabScreen` (new) + menu item; Settings tabs + 3 rows + preview pane (`MainMenu`); `fx.flashReduction` and `fx.reducedMotion` read by `Feedback`, `WorldView`, `WaveHud`, `BreakScreen`, `ObjectiveHud`; `ui.textScale` through `Ui.Text` + the reflow rules above; self-test at 100/115/130.

### 20.9 Still open
- Q-116 (palette fix), Q-117 (text size steps), Q-118 (unlock from select).
- Art: the `{rd}` chip pictogram, the silhouette shader and the colour-fill reveal, the NEW chip, the 🔓 state, the telegraph inner line, the final player hexes after Q-116.
- Audio: the unlock sting and the Lab purchase sound (both with visual twins here).
- Systems: whether a mid-run challenge completion survives a quit (§20.6); breakdown label words.

## 21. Build legibility: icon language and pairing marks (F14)
Status: **Proposed (2026-11-16)**, from playtest F14 (P1): "Item, serum and weapon interactions need icons and colour so they feel intuitive. Add an at-a-glance guide to HELP." Approved lines it changes carry "**→ §21.x (Proposed)**" in this section only (§5.5, §5.7 ★n, §18.4 topic list).

### 21.1 One resolver, data only (rule 9)
- Any tag → icon through one client resolver. Sources: `elements.json` (colour + glyph, existing) · `strains/*.json` gain `color` + `glyph` · `tags.json` values gain `glyph` (mode, family, mutation kind). No strain, family or element is named in code.
- Glyph IDs map to drawn pictograms (never font glyphs). **Unknown glyph:** the display word's first letter, drawn in the same frame, so new content always shows something; `validate` **warns** on every fallback so it never ships silently.

### 21.2 Shape families (extends §2; they never overlap)
| Family | Look | Notes |
|---|---|---|
| Element | bare pictogram in the element colour (existing) | filled = dashed circle (§2) |
| Reaction | pictogram in a hex frame (existing) | |
| **Strain** | **solid colour-filled pill chip** (26 px tall) with a dark pictogram (`#10141A`, art token) | cryo shard · volt coil · myo fibre · neural neuron; later pyro ember, hive comb, cardio heart, toxin drop. Always filled: the serum *card* pill (§19.2c) is an outline at card scale |
| **Family** | white pictogram in a 1.5 px white **tag outline** (price-tag pentagon, point right) | firearm bullet · melee blade · bio leaf · tech gear. Framed so it never reads as a serum/item icon, a reach glyph (§19.2b) or a keycap |
| Mode | badge + word (existing) | |
| Serum / implant / item | white icons (existing) | |
| **Pairing mark** | **link: two hollow rings joined by a bar ○–○**, 2 px stroke | never solid circles (● is P1); distinct from ⛓ fuse, ★ set, ⊘ blocked |
- **★ means a strain set, only.** The §5.7 "★n" ribbon (n of your mutations/items apply) retires: the link mark replaces it (**→ §21.4**).
- **Set progress pips are bars** ▮▮▯ (as tier pips, §5.5), not circles.

### 21.3 Strain colours and the build lint
| Strain | Hex (art-director confirms) | Shares a hue with |
|---|---|---|
| Cryo | `#9FE8FF` | element Cryo (on purpose: "cryo strain likes cryo weapons"; chip vs bare glyph tells them apart) |
| Volt | `#FFF05A` | element Shock (same reason) |
| Myo | `#FF8FA3` | — |
| Neural | `#C49BFF` | close to P4 violet (thin frame vs filled chip; see TBD) |
- **Lint** (`palette.json` `buildLint`, run by `validate`), §20.7.5 method: within elements and within strains, ΔE2000 ≥ 12 normal and ≥ 5 under deutan/protan/tritan · strain fill ≥ 4.5:1 contrast with the dark glyph (Y ≥ 0.3 does it) · glyph IDs unique within a group. Cross-group pairs (strain vs element, strain vs player) are **reported, not failed**.
- Today: strains min ΔE 13.8 (deutan) pass; elements min 5.7 (protan Shock/Toxic) pass, the glyph carries it.

### 21.4 Pairing marks (sim-computed, per player)
`World.ShopPairings(player)` / `PickPairings(player)` return the marks; the UI only draws them (§1 "sim is the source"; testable headless). Each panel shows its own player's build at 1–4P; teammates' builds don't count yet (TBD).
| Card | Marks |
|---|---|
| Weapon | ⛓ fuses with a held weapon · twin (combines with a held twin) · ▲ feeds an Evolved · **boosted by** an owned mutation (strain chip) / item (item icon) / active set (★ in the strain colour) whose filter matches · **reaction** with an element already in your loadout (the **reaction's hex glyph**, not two element glyphs: that reads as a dual-element weapon) |
| Item / mutation / stat with a weapon filter | ○–○ + N "fits N of your weapons" · filtered and fits none: ○–○ 0 in Txt2 + "fits none of your weapons" (a warning, never hidden, never ⊘: buying is still allowed) |
| Mutation | strain chip + bar pips toward the next set · ★ when it completes one · element fill → the reaction hex if it reacts with your loadout |
- **Placement:** one mark row directly above the tier/price row. The action ribbon (§5.7/§19.8: combines, FUSE IN, FEEDS, twin) stays as is; at 3P/4P its icon is the row's first mark.
| | 1P (191 × 230) | 2P (137 × 200) | 3P / 4P (137 × 128; 110 with 5 cards) |
|---|---|---|---|
| Mark size | 26 px | 22 px | 22 px |
| Max marks | 5, then "+n" | 3, then "+n" | 3, then "+n" (all text sizes; "+n" is 22 px text, scales) |
- **Words:** the focused card's summary line spells them out: "Pairs: boosted by Focus Serum · Frostbite with your Cryo Mines". Priority stays a loss first (§1), then the action line, then pairs; at 3P/4P (1 line) pairs fall to the modal when they don't fit.
- **Detail modal:** the §5.4 "WITH YOUR BUILD" rows use the same marks (✓/½/✗ + strain chip / item icon / ★), so card and modal speak one language.

### 21.5 Build view
- Build column (1P), build strip (2P) and Build sheet page 1: each strain as chip + count + bar pips + next-set text ("Neural 2 ▮▮▯ · 3-set: …").
- 3P/4P: **no new header item** (the header is full at 130%); chips with counts live in the Build sheet and, at 3P, the BR team glance.
- Weapon tiles (1P/2P) add the family tag glyph; header minis don't.

### 21.6 HELP: "Icons at a glance" (**→ §18.4**)
- First topic in **YOUR BUILD**. To stay at 14 topics (§18.4 layout limit), **Elements and Reactions merge** into "Elements & reactions" (generated pages concatenate).
- New **legend page** type: two columns (x 350 and 796, 430 px each); section heading 22 px Off caps (30 px row) · rows 36 px: icon 26 px + word 24 px Txt + optional 22 px Txt2 hint.
- Sections: Weapon modes · Families · Elements · Strains · Card marks (⛓ fuse, twin, ▲ feed, ★ set, ○–○ fits/boosted, reaction hex, ⊘ blocked) · Main interactions (element + element → reaction; strain sets at 2/3; recipe pairs are hinted, never listed).
- Generated from the registries (`help.json` names the generator), so new strains and elements appear with no text edit. One page at 100%; when a page overflows (115/130% text, more strains) whole sections move to the next page, never split, never scrolled (Q-084).

### 21.7 Accessibility and checks
- Colour never alone: every mark has a glyph and the summary line has the words; strain chips also differ by pictogram; the lint covers the three deficiencies.
- Screenshot pass at 1P–4P, 100% and 130% text, 1280×800 and 1280×720; the self-test fails on mark-row overflow.

## 22. M5 co-op: revives, team charge buys, the Exchange, continue without
Status: **Proposed (2026-11-17, M5 Issue 1)**. Serves Issues 2–8 of `docs/plan/issues/m5-coop.md`. Fills §4 "Revive", §5.13 (Exchange, team buys) and the "continue without" rows of §5.12/§6.11/§19.5; those carry "**→ §22.x**" pointers. Rules come from `coop.md` (being revised: tax, fee, price, expiry), `combat-and-controls.md` "Revive" and "Shared camera", `levels-and-bosses.md` layer order. **Every amount, share, tax, fee, time and limit on these screens is a sim query or data value; the UI never computes or restates one** (§1). Numbers below are placeholders.

### 22.1 Revive marker (Issue 2; 2P+ only, solo stays §14)
| Part | Spec (800p, at the 48 px minimum player height) |
|---|---|
| **Ring** (ground decal) | radius = the sim's revive radius (data; 1.5 u ≈ 40 px at max zoom). Dashed 3 px ring in the **player colour** + 1 px dark outline both sides (reads on any floor), inner disc 15% black. No colour fill (§2) |
| **Beacon** (upright billboard at the body) | the player's **solid shape 28 px** with a white ⚕ cross 14 px inside its lower edge, on a 4 px player-colour light column 0.8 m tall. Bobs 2 px at 1 Hz (static with reduced motion). Visible through floods, fog and power cuts (`levels-and-bosses.md`) |
| **Channel progress** | a **white 5 px arc on the ring**, filling clockwise from 12 o'clock at the sim's rate (single or multi-reviver speed; the UI only draws `progress 0–1`). Each reviver's shape (16 px, their colour, dark outline) sits on the ring at 12 o'clock, side by side in slot order: one shape = one reviver, two shapes = the faster rate |
| **Paused** (a reviver was hit; sim `paused`) | arc at 50% opacity + hatched, a "⏸" 16 px at the arc head; resumes in place. No flash |
| **Reset** (nobody on it) | arc drains to 0 over 0.2 s (presentation only; instant with reduced motion) |
| **Done** | ⚕ flies from the top-center counter to the marker (0.3 s; none with reduced motion), ring and beacon vanish, the push-out ring and i-frame outline are combat/art; HP bar shows the return HP 2 s (§4). Chip under the counter 2 s: "▲ P2 back · ⚕ ×1" |
| **Locked: 0 charges** | ring turns **solid grey** (Txt2, no player colour), beacon cross becomes ⚕̸ (crossed), shape stays in colour (identity). Label "BACK AT WAVE END" 22 px under the beacon for 2 s when it locks and whenever a teammate enters 2 × the radius; no channel starts |
| **Layer order** | ring decal: above hazard floors (gas, floods, live floor), **below telegraph decals** (`levels-and-bosses.md` hard rule), below units. Beacon: above enemies, gas/fog volumes and player VFX; below in-world HP bars, damage numbers and the HUD. A telegraph over a marker covers the ring, never the beacon |
| **Two markers overlapping** | both rings draw; beacons closer than 40 px nudge apart sideways (±20 px, screen space) so both shapes read; each ring has its own arc. Which marker a reviver standing in both channels is a sim rule: TBD (combat-designer; proposal: nearest centre only, so one charge at a time) |
| **Marker moved** (a hazard covers it) | slides with the sim (progress kept); 0.2 s ease, no pop |
| **On screen** | the camera frames every marker (`combat-and-controls.md`), so revivable markers are always on screen: **no edge pointers**. A locked marker (team at 0 charges) is **not** framed (Q-157 decided (b)): it may leave the screen, with no edge pointer |

| Top-center counter `⚕ ×n` (2P+; 26 px, right of the wave line, §4) | Shows |
|---|---|
| n ≥ 1 | white "⚕ ×2" |
| spent | number ticks down with a 0.2 s scale pulse (1.0 → 1.2 → 1.0; none with reduced motion) as the ⚕ flies to the marker |
| 0 | "⚕ ×0" in Txt2 with the cross struck through; a 2 s chip "no revives left · back at wave end" the moment it hits 0 |
| bought (break) | the break strip shows the same counter; +1 ticks up when a buy completes (§22.2) |

| Corner panel (2P+) | Shows |
|---|---|
| Out, charges left | frame and HP bar in Txt2, HP "0", line "OUT · revive on your marker" 22 px; currency kept (out players still share the wave-end pull-in) |
| Being revived | line "REVIVING" + a 40 × 6 px white bar mirroring the arc (the downed player's own glance) |
| Out, 0 charges | "OUT · back at wave end" |
| Back | normal panel; low-HP rules as usual |
| Left (§22.4) | "LEFT" + frozen ◎ (Txt2) |
- **Input while out:** none, except pause (§7 "Out (spectating)").
- **Everyone out** → "SUBJECTS LOST" → results (§15). **Wave ends mid-channel** → arc drains, nothing spent, back at wave end.
- **Audio hooks** (audio-designer; each with its visual twin): player down (team-audible, per-slot pitch; twin = corner flash + beacon appears) · channel start/loop/stop (twin = arc) · channel paused (twin = ⏸) · revive done (twin = ⚕ flight + chip) · charge spent (twin = counter tick) · last charge gone (twin = ⚕ ×0 chip).
- **Adaptive requirements (Issue 5):** the §13.1 "needs n" chip already shows each change; no new HUD.

### 22.2 Buying a revive charge (Issue 3)
**Where:** SHOP section, row 2, a second button right of Reroll, **only when the sim offers a charge this break** (`ChargeOffer`; hidden otherwise, never greyed with no reason): `[↻ Reroll ◎4] [⚕ +1 CHARGE · ◎20 each]` (2P+: the even share; 1P: "⚕ +1 SECOND WIND · ◎80"). Disabled with the sim's reason: "team can't afford", "a buy is already waiting".

| Step | Initiator's panel | Every other active player's panel |
|---|---|---|
| A on the button | preview modal (§5.4 boxes): "TEAM REVIVE CHARGE · ⚕ ×2 → ×3 · price ◎80" + **one row per player**: shape + "pays ◎20" (or "has ◎12 · pays ◎12" and the others' "pays ◎23 (+3 cover)") + their ◎ before → after. Ⓐ Ask the team · Ⓑ Back | — |
| Sent | button becomes "⚕ waiting ● ✔ ▲ ☐ ■ ☐ · Ⓧ Cancel" with a draining bar (expiry from data) | **request banner** (§22.5): "⚕ ● P1: +1 revive charge · you pay ◎20 · Ⓐ Yes Ⓧ No" |
| Others answer | marks turn ✔ / ✕ live | Y on the banner = the same split modal, read-only |
| All yes | toast 2 s "⚕ ×3 · you paid ◎23" in **every** payer's panel; strip counter +1 | same toast with their amount |
| Anyone says no | toast "■ P3 said no · nothing paid" in every involved panel | same |
| Cancel / expire / break ends | toast "revive charge cancelled · nothing paid" | banner closes, same toast |
- **Shares are live** while waiting: if a wallet changes, every row and banner updates to the sim's new split; a player who already said yes and whose share **rises** goes back to ☐ and is asked again ("share changed: ◎23"). If the team can no longer pay, the buy cancels with "team can't afford". TBD (systems-designer, `coop.md`): whether a yes **holds** the money instead (then the header shows "◎86 · ◎20 held" and shares never move). The UI draws either.
- **Ready:** **readying never cancels** (`coop.md` §4; Q-158 dropped); the UI proposal: readying never cancels, the READY button warns "Ready · 1 request waiting on you (cancels if the wave starts)". **Disconnect:** frozen with everything. **A player continued without:** they're dropped from the split; if they were the only one not yet answered, the sim re-asks nobody and completes or cancels by its rule.
- **1P:** one press on the button opens the same modal with one row; Ⓐ buys at once (a normal purchase, no request).

### 22.3 The Exchange: TRADE section (Issues 6–7)
Only at an Exchange break and only with ≥ 2 active players (the sim's `ExchangeOpen`; solo never sees it). A **TRADE** tab sits between LOADOUT and READY: `PICKS · SHOP · LOADOUT · TRADE ✉1 · READY` (✉n = requests waiting for you). RB RB RB RB A still readies.
```
4P quadrant (596 × 352), TRADE focused, one incoming request, one outgoing gift
+- ● P1 Baseline ◎46 Lv6 ⌖2⟳2⟳1· {body} ☐ ---------------------+
| ✉ ■ P3 passes you ⌖ Railgun T2 · Ⓐ Take Ⓧ No       ▓▓▓▓░░ |  request banner, 32 px (§22.5)
| PICKS · SHOP · LOADOUT · [TRADE ✉1] · READY                    |
| ┌ GIFT ◎ ─────────┐┌ POOL A BUY ─────┐┌ PASS A WEAPON ───┐   |  3 action cards 185 × 96
| │ to a teammate   ││ the team chips  ││ to a teammate    │   |
| │ tax ◎ per gift  ││ in for your buy ││ you pay a fee    │   |
| └─────────────────┘└─────────────────┘└──────────────────┘   |
| OUT  gift ◎40 → ▲ P2 · waiting ▓▓▓░ · Ⓧ Cancel              |  outgoing row (focusable)
| Gifts are taxed; nothing moves until they say yes.            |  summary line
| Ⓐ Open  Ⓨ Details  ⧉ Build                                     |
+---------------------------------------------------------------+
```
**Composer modals** (§5.4 boxes; rows move with ↑↓, values change with ←→; Ⓐ Send, Ⓑ Back). All preview lines are sim queries, recomputed on every change:
| Action | Rows | Preview line(s) |
|---|---|---|
| **Gift** | To ◀ ▲ P2 ▶ · Amount ◀ ◎40 ▶ | "You pay ◎40 · tax ◎8 · ▲ P2 gets ◎32" · "◎86 → ◎46" |
| **Pool a buy** | Offer ◀ your shop card ▶ (unaffordable cards first) · You pay ◀ ◎30 ▶ (default: all you have, up to the price) | "Railgun T2 ◎62 · you ◎30 · need ◎32 from the team" · "each teammate is asked for ◎11 + tax" |
| **Pass a weapon** | Weapon ◀ your tile ▶ · To ◀ ■ P3 ▶ | "Fee ◎9 (you pay) · ◎86 → ◎77" · receiver line from the sim: "■ P3: Weapons 2/4 → 3/4" / "combines with their Railgun T2 → T3" |
- **Amount picker:** ←→ = ± the sim's step; held: repeat after 0.35 s (≈ 8/s), ×5 step after 1.5 s; Ⓧ toggles all ↔ minimum; clamped to the sim's min/max. KBM: ← → / A D, wheel ± step, L = all/min. No text entry.
- **Receiver picker:** shapes of teammates in slot order; a teammate who can't take it stays in the row **greyed with the reason** in the preview line (stable positions): "■ P3 loadout full", "◆ P4 can't use melee" (character restriction), "▲ P2 has 3 requests waiting", "◆ P4 left". Ⓐ Send is disabled while the selection is blocked; its reason is in the hint bar.
- **Blocked actions** (card greyed, reason as the card's last line): already 1 outgoing ("one trade at a time"; limit from data), "you need at least one weapon" (pass), "no shop cards" (pool), "◎0" (gift).
- **Outgoing row:** one per pending request: kind, receiver, amount, expiry bar, Ⓧ Cancel (Alt, matching Lock). Pool row: "POOL Railgun T2 · ◎30 + ▲ ◎11 ✔ + ■ ☐ + ◆ ✕ = ◎41 / 62". When pledges cover the price the row becomes "FUNDED · Ⓐ Buy now" (the initiator's A commits; everything moves at once). While a pool waits, its shop card is auto-locked with a "POOL" ribbon; a passed weapon's tile shows "→ ■ P3" and can't be sold, fused or passed again.
- **Receiver side:** every request arrives as a **request banner** (§22.5). Gift: "✉ ● P1 gifts you ◎32 (after tax)". Pass: "✉ ● P1 passes you ⌖ Railgun T2"; Ⓨ opens the **weapon detail modal for the receiver's build** (DPS with their stats, their links, slots, combine line), so they compare without leaving. Pool: "✉ ▲ P2 asks ◎11 for Railgun T2 · you pay ◎14"; Ⓐ pledges the asked amount, Ⓨ opens a modal with an Amount row (◀ ▶) and "you pay ◎11 + tax ◎3 = ◎14".
- **Outcomes** (2 s toast in both panels, sim reason): accepted "▲ P2 took ◎32" · refused "▲ P2 said no · nothing sent" · expired "no answer · nothing sent" · cancelled · "break ended · nothing sent" (hard cap) · "can't any more: ◎ too low / slots full" (state changed before accept; the receiver's Ⓐ is disabled with that reason, Ⓧ still refuses).
- **When the other player readies or the break ends:** **readying never cancels** (`coop.md` §4; Q-158 dropped) (same proposal as §22.2; a ready receiver still sees the banner and can answer, G05). Hard cap (§5.10): every pending request cancels, toasts as above.

### 22.4 Continue without Pn (Issue 8)
**Entry points:** the disconnect overlay (§19.5, hold Ⓧ, unchanged) and **Pause › PLAYERS** (`docs/design/ui/pause-menu.md` §9, Proposed): a row per slot, A → confirm card, hold Ⓐ, 2P+ 2 s countdown any B cancels. Who may remove whom: **anyone** (Q-159 decided (b)), behind the countdown any B cancels. Hidden in solo and when it would leave no active player.

| Where | What the left player's slot shows |
|---|---|
| Wave | character, marker and summons leave the arena (fade 0.3 s); corner panel stays in place (no reflow): shape + "P2 · LEFT" + frozen ◎ in Txt2, no HP bar; camera ignores them |
| Break | panel frame Txt2, header "▲ P2 · LEFT · ◎54 frozen", body dimmed 40% with the Build summary (read-only), no tabs, never nudged; strip ready list "▲ left" (counts as ready) |
| Team buy / Exchange | not in splits or receiver pickers (greyed "left"); their pending requests cancel with "▲ P2 left · nothing sent" |
| Vote board | player row "left", no bracket, never waited on (§12.4) |
| Pause › BUILDS | greyed sheet "LEFT" (pause §3) |
| Results | frozen build + "left at W3" (§15.4) |
- **Down to one active player:** the confirm card warns "You'll play on alone: nobody can revive you" (no second wind: the run keeps its player count); the TRADE tab and charge splits disappear (sim).

### 22.5 Request banner (shared by §22.2 and §22.3)
| Rule | Spec |
|---|---|
| Place | under the panel header, the nudge banner's slot, full panel width − 16. 2P: 36 px, text 24 px; 3P/4P: 32 px, text 22 px. Never a modal, never steals focus |
| Content | glyph (⚕ / ✉) + sender shape + one line + inline "Ⓐ Yes/Take · Ⓧ No" (player's own glyphs) + expiry bar (draining, 4 px, along the bottom). More than one: the oldest shows + "1 of 3" |
| Focus | **↑ from the top row of any section** lands on the banner, ↑ again on the ready chip (§19.4); ↓ returns. On the banner: Ⓐ accept · Ⓧ refuse · Ⓨ details modal · B back to the section. KBM: click the inline Yes/No; hover = focus |
| With the nudge | the banner takes the slot; the nudge keeps the frame pulse and the strip line, and its banner returns once no request waits |
| Text fit | the sim's numbers + names must fit 22 px in 580 px. Fallback order (no "…", self-test rule): drop "(after tax)" → character name → item tier; the full text is always in the Ⓨ modal. Fit probe states to add: banner × each request kind × 2P/3P/4P × 100/115/130% |

### 22.6 Debug overlay: proc-chain log (Issue 4; dev only)
- Toggle: console `overlay procs` (and `overlay procs P2` to filter by player). Never in release menus; not in the fit probe.
- **Log panel:** right edge, 420 px wide, last 12 events, 20 px mono, newest on top, 70% black: `t 4312 · ⬡Shatter · Guard#41 · applied ●(Cryo ×2) · trigger ▲ · credit ▲ · 38 dmg`. Kill rows: `kill · Crawler#7 · ■ DoT(Thermal) · applier out`. On-reaction triggers fired: `→ trigger:on-reaction ▲`.
- **World tag:** 1 s over the target: reaction glyph + "● → ▲ ✔▲" (applier → trigger, credit), 18 px.
- Reads a sim event stream (below); the overlay does no attribution itself, so it doubles as the test oracle's view.

### 22.7 Sim must report (for Issues 2–8)
- **Revive:** per out player: marker position, radius, `progress` 0–1, revivers (slots), `paused`, `locked` (0 charges), marker moved; team `ReviveCharges`; events: down, channel start/stop/pause, revive done (who, by whom, return HP), charge spent, last charge gone.
- **Charge buy:** `ChargeOffer` (available this break, total price, reason if disabled); `PreviewChargeSplit` (per player: share, has, pays, cover); live `ChargeBuyState` (initiator, answers, shares, held amounts if any, expiry left); result + reason.
- **Exchange:** `ExchangeOpen`; limits (max in/out, expiry) from data; `PreviewGift(from, to, amount)` → tax, received, min/max/step, blocked reason; `PreviewPool(p, offer, own)` → need, asked per teammate; `PreviewPledge(p, pool, amount)` → tax, total; `PreviewPass(p, slot, to)` → fee, receiver result (slot / combine / blocked + reason); `TradeRequests(p)` in/out with kind, parties, amounts, state, expiry left; outcome events with reasons.
- **Continue without:** per slot `Left` + frozen wallet; `CanContinueWithout(slot)` + reason; active-player count; "leaves one active" flag.
- **Proc log:** `ReactionEvent` (tick, target, reaction, consumed stacks with owners, trigger, credit, damage, on-reaction fired) and `KillEvent` (target, credit, cause: hit / reaction / DoT / summon, applier out).

### 22.8 By player count, edge cases, accessibility
| Players | Differences |
|---|---|
| 1 | no marker (second wind §14), no top-center counter, charge buy = a normal purchase, no TRADE, no PLAYERS item |
| 2 | one possible reviver; banners 36 px; the sole teammate is the only receiver (picker shows one shape) |
| 3 | 3P shared quadrant shows ⚕ ×n and "✉ 2 pending" under the ready list |
| 4 | three markers possible at once; banner text at the 22 px fit limit (fit probe) |
- **Edge cases:** pause or disconnect freezes channels, expiries and countdowns (sim ticks); a running hold cancels, banners and modals stay (§5.12) · a request answered on the tick it expires → the sim's order wins, the toast says what happened · the receiver continued-without mid-request → cancelled, toast · two requests to one receiver from the same sender aren't possible (1 outgoing).
- **Accessibility:** ring states are shape + texture (dashed colour / solid grey / hatched pause), never hue alone; ⚕̸ and words for locked; every toast and banner carries words; the expiry bar has the digits in the Ⓨ modal; amount pickers accept press-and-hold or repeated presses (no fast input needed); no flash; reduced motion removes the flight, pulse, bob and drain animations.

### 22.9 Questions for the user (drafts; not yet in `open-questions.md`)
- **Q-157** *Decided (b):* a locked marker no longer pins the camera. Does a locked marker (team at 0 charges) still pin the camera? (combat-designer owns the camera; §22.1)
- **Q-158** *Dropped (coop.md settles it: readying never cancels).* What does readying do to a pending charge buy or Exchange request? (systems-designer, `coop.md`; §22.2, §22.3)
- **Q-159** *Decided (b):* anyone, with the cancelable countdown. From Pause › PLAYERS, who may "continue without" a connected player? (ui-ux + systems; pause-menu §9)

### 21.8 Still open
- TBD (art): final strain hexes, all pictograms (strain, family tag, link mark), Neural vs P4 violet once Q-116 settles.
- TBD (art + ui): the ▲ "feeds" glyph collides with P2's ▲ (pre-existing, §19.8); proposal: a stemmed up-arrow.
- TBD (systems): teammate pairings (cross-player reactions, support items) once cross-player reactions land; whether stat cards ever carry weapon filters.
- TBD: a legend reachable from the break (last Build sheet page?) if playtests show players leave the shop to check Help.

## 23. New-game load order (N1 Issue 29; M4 debrief F7)
**Status: Approved** (user, 2026-12-04; written by ui-ux-designer 2026-11-24). Changes §19.7's first step. Not built yet: the backdrop's top line and the grid motif (they wait on the Issue 20 tokens). Target build: `playtest-m6` if ready (Q-174 (b)).

**Finding (user, 2026-11-16):** "it loads the stage, and then loads the menu for selected initial picks. The picks should load first." The partial fix in `BreakScreen.Update` (the prep break opens on its first frame, with no banner delay) still leaves three ways to see the stage first (read from the code; Issue 29 confirms them with a frame capture):
1. **The arena shows behind the picks.** The break scrim is 70% black, so the stage is visible (dimmed) for the whole pre-run break. It reads as "the stage loaded, then a menu landed on it".
2. **A gap frame at launch.** On the launch frame, `UpdateSelect` frees the select layer and calls `StartRun`, then returns before `_view.Render` and `UpdateBreak`. That frame shows neither the select nor the picks, only whatever the 3D view still holds: the select lineup, or the **last run's arena** after Retry, Restart or Same team again (`EnsureArena` keeps the old layout until a new one renders).
3. **The first-render hitch.** `EnsureArena` builds the arena and compiles its materials on the first rendered frame. A long frame there is a visible stall with the stage on screen.

### 23.1 Fixed flow
```
select: everyone ready ─► "Starting on NORMAL in 3 · Ⓑ cancels" ─► 0
  launch frame   select is still drawn, OR the PREP screen is already up (never neither)
  PREP           opaque backdrop + break panels (PICKS focused, §19.7); no arena pixels, no HUD, no objective line
                 the arena is built and rendered once UNDER the opaque backdrop (warm-up, so the hitch happens out of sight)
                 each player: implant ─A─► serum ─A─► READY (their own panel/column, own pace)
  all ready ─► REVEAL: backdrop and panels fade out 0.4 s (reduced motion: 0.15 s fade), the arena shows with players at spawn,
               under the "WAVE 1" intro (§19.7) ─► W1
```
| Part | Spec |
|---|---|
| Backdrop | `color.surface.0` at 100% opacity, full window at any aspect (token, `ui/design-system.md` §2), with the lab-terminal grid motif (§24). Top centre, inside the 3% inset: "BIOME 1 · CELLBLOCK A · ◈ NORMAL" (biome and arena `displayName` from data, the difficulty word as §20.1), 26 px Txt2. Only the prep break uses it; later breaks keep the 70% scrim over the frozen arena (players need the post-wave context there) |
| Panels | exactly §19.7 and the §5.2 layout for the player count: each player's own panel (1P full panel, 2P halves, 3P three quadrants + the shared quadrant, 4P quadrants), focus on PICKS card 1, SHOP and LOADOUT dimmed |
| What never shows before the reveal | the 3D world, corner HUD panels, the objective line or banner, edge pointers, the in-world HP bars, wave timers, arena audio |
| Reveal | starts on the tick the sim leaves the prep break (not on a client timer), so replays and the client agree. Panels and backdrop fade together over the start of the WAVE 1 intro. Presentation only: the fade never delays the sim, so goldens don't change |
| Hitch budget | no frame over 33 ms (assumption: 2 frames at 60 fps) from the reveal through the WAVE 1 intro. If the arena warm-up alone is long, the prep screen absorbs it (the backdrop is already up, so a stall there looks like a menu load, not a stage glitch) |
| Audio (ask: audio-designer) | break ambience during PREP; arena ambience starts with the reveal |

### 23.2 Input map
Unchanged from §19.7 and §7 (break). The only new state is the reveal (0.4 s): movement works as soon as the wave does; any held action carried in from the break counts only after it's released (as pause-menu §4).

### 23.3 States and transitions
| From | To | Trigger |
|---|---|---|
| Select countdown | PREP | countdown ends (the launch frame draws select or PREP, never neither) |
| Results › Retry · Pause › Restart | PREP | the new session exists (same rule: the old arena is never drawn) |
| Results › Same team again | Select | as today; then the row above |
| PREP | REVEAL | the sim leaves the prep break (everyone ready, or the hard cap if on) |
| REVEAL | W1 intro | fade done |
| PREP | Disconnect overlay (§19.5) or Pause | as in any break; both draw over the backdrop, and the backdrop stays |
| Scenario that skips the prep break (`run goto`, §19.7 TBD) | REVEAL straight away | the launch frame shows the backdrop and nothing else; then the fade |

### 23.4 By player count and edge cases
| Players | Notes |
|---|---|
| 1 | full panel; READY ends PREP at once (no nudge) |
| 2 | two halves; the shared strip says "BEFORE WAVE 1"; nudge as §5.10 |
| 3 | three quadrants + the shared quadrant (prep line + ready list) |
| 4 | four quadrants; the backdrop's top line sits in the strip, not over a panel |
- A player who joined with no offer (data gives a character no starting picks): focus opens on READY.
- A pad that drops during PREP: §19.5 over the backdrop; the reveal waits until the overlay closes.
- Text size 130%: the panels reflow as any break; the backdrop line steps down to 22 px, then drops the arena name.

### 23.5 How the build proves it (self-test and screenshots)
| Check | How | Fails when |
|---|---|---|
| **Frame-order probe** (self-test, new) | launch 1P and 4P runs from select (`--fake-pads 3 --select-keys …`) and Retry once. From the launch frame to the first wave tick, log per frame: select visible, PREP backdrop alpha, break layer visible, 3D world visible, HUD visible | any frame before the reveal with no full-window opaque cover (select or backdrop) over the world; any frame with the HUD or objective line visible before the reveal; a gap frame with neither the select nor PREP drawn |
| **Old-arena check** | Retry after a run that ended in another arena (e.g. W2 Hold): same probe | any pre-reveal frame where the world draws |
| **Screenshot series** | `--screenshot-series` on the launch frame, +1, +2, +30 and the first frame after all ready, at 1P and 4P, 1280×800 | for eyeballing (agents attach the shots to the issue) |
| **Pixel check** | sample a region the panels don't cover (1P: right of the build column; 4P: the centre cross) on frames +1 and +30 | its colour differs from `color.surface.0` by more than 2 per channel (that is, stage pixels show through) |
| **Hitch log** | the existing long-frame measurement, from the reveal through the intro | any frame over the budget above |

## 24. UI design system (N1 Issues 19–22)
**Status: Approved** (user, 2026-12-11; written by ui-ux-designer 2026-11-24). Spec: [`ui/design-system.md`](ui/design-system.md). It covers the tokens and their data home (`game/content/base/presentation/ui-theme.json`), the type scale with the 22 px floor, the lab-terminal look (Q-167 (a)), string keys, the components for Issue 21, the screen router and break section registry (rule 9), the `ui-matrix`, the icon atlas (Q-169 (d)), font candidates and the gallery. It changes no approved section; the 22 px floor replaces the 18 px floor that the 2026-11-16 text-fit pass proposed (Review notes).

## 25. Codex (main menu › CODEX)
**Status: Proposed** (2026-12-28; user: "create a codex menu page, showing all the unlocked weapons, items, implants, serums, biomes, etc"). Built; written by the implementing session, for `ui-ux-designer` to fold in.

**Purpose:** look up anything you have, and see how much is left to find. **Priority:** (1) the entry in focus, (2) what's in this category, (3) the counts, (4) how to get a locked one. It only reads: buying stays in the LAB (§20.5), rules stay in HELP (§18.4).

**Main menu:** CODEX sits after LAB. Seven rows share the room above the help line, so each is a little lower.

### 25.1 Layout (1280×800)
| Part | Where | What |
|---|---|---|
| Header | y 24 | CODEX · right: "117 / 135 found" |
| Categories | x 38–292 | One row each with its count ("Weapons 15 / 15"). A white bar marks the current one; the white focus frame stays on the grid, so there is only ever one focus |
| Grid | x 306–766 | 3 × 4 tiles, paged with dots, never scrolled (Q-084). Picture, name (≤ 2 lines), and the marks its card carries elsewhere: weapon mode and element, mutation strain, item rarity |
| Detail pane | x 782–1242 | The Lab's pane: name, kind, picture (a model up to 240 px, an icon 128), text; Ⓨ turns its pages |

**Input:** ✥ entry (past the edge = next page) · LB/RB category · Ⓨ More · Ⓑ back to CODEX. Mouse: hover focuses an entry, click a category, arrows page. One shared focus for every connected device (Q-105), the same at 1–4 pads.

### 25.2 What counts as found
| Category | Found when | Locked entry says |
|---|---|---|
| Subjects, weapons, items, implants, serums | usable in a run (starts unlocked, or unlocked) | its research cost or challenge; an exclusive says it comes with a subject |
| Evolved | its recipe is discovered (fused once) | its two parents **by their tags** ("a Shock tech weapon"), never by name or result (progression §4); if a parent is locked, only that one is |
| Strains | always (HELP lists them too) | – |
| Biomes, enemies, bosses | met in a run | "You haven't met this one yet." |

- **Locked look (Q-200, decided 2026-12-28):** a dimmed "???" tile, with a lock when something unlocks it. `codex.json` `locked: "hidden"` leaves them out instead; the counts stay.
- **Met** is a list of IDs in the profile (`met`), kept when content is missing (Q-102). Playtest scenarios, demos and debug runs don't count (Q-107). It's saved between fights.
- **Old saves** have no list, so they get what they prove: a finished run = Containment and its first fight; a cleared run = every fixed fight there, both bosses included. The rest shows once it's met again.
- **Listed** biomes are those of the runs players can pick (`menu.json`), and enemies are what those biomes' waves can bring, children included. Vents, nests and terminals aren't enemies here. The Long Lift appears when its run goes on the menu.
- Elements and reactions stay in HELP, which already builds them from the registries.

### 25.3 Data (rule 9)
`presentation/codex.json`: categories (order, label, source plug-in, locked line) and one line of text per enemy, boss and biome, which have no player-facing text of their own. New weapons, items, mutations, strains, characters, enemies and biomes show with no edit; `validate` warns when a listed enemy, boss or biome has no line. The 27 lines are drafts by the implementing session.

### 25.4 Missing art
Biomes (a flag), items and serums (one shared icon each). Implants show their strain's kit piece for that body slot, so two implants of the same strain and slot look alike.

## Open / TBD
- Colorblind check of the adopted player colors (art + ui); amber vs pickup gold. **→ done in §20.7.5 (Proposed); fix is Q-116.**
- DPS-estimate model for weapon/fusion previews (balance-analyst).
- Launch beat after the last ready in the break (systems; §5.12).
- Nudge duration per player count (data has one value).
- Validate sizes on a TV at 2.5 m and on the Deck; real slot range per character (systems).
- Per-weapon readiness states (which weapons charge vs cool down) and whether model-only readiness reads at 48 px (combat + art, playtest).
- HP bar default (Auto vs Always) at 1P (playtest).
- Live model renders vs pre-rendered portraits in select (tech, Deck perf).
- Unlock-by-research inside select or only in RESEARCH (§6.4). **→ Q-118.**
- Build peek in waves (hold View / Tab): later, if playtests ask (Q-087).
- **M3 playtest:** the §19.11 items.
- **Build legibility (F14):** the §21.8 items.
- **M5 (§22):** Q-157/Q-159 decided, Q-158 dropped; held money vs live shares for charge buys (systems); two overlapping markers (combat); Exchange glyphs for GIFT / POOL / PASS (art; words carry them until then); audio hooks (audio-designer).
- **M3:** the §17 open items; wave-type and branch-reward glyphs and the `ui.limit` token (art); `branch-rewards.md` §3 to follow Q-100 (systems); "killed by" line on the results screen (needs a sim death cause; later); the final boss's withdraw rule (Biome 3, not M3).

## Review notes
- **2026-11-16 build-legibility session (implementing §21; for the owner to fold in):** built as specced, with these changes from review: (1) art-director: the "fits" mark is a bridge |—| (two posts and a span), not ○–○ (two rings read as ⛓ fuse and ran into the count); the neural neuron is a forked cell, not an X; the reaction mark is a 2 px hex whose halves take the two element colours around a white spark (one pictogram per reaction stays a TBD). (2) 3P/4P cards with a state ribbon (can't afford): the ribbon uses the short form "⊘ 20" and the strongest mark sits after it, so pairings still show on cards you can't buy yet. (3) Legend rows are 30 px (headings 28) so the whole legend is one page at 100% text; 130% takes two pages. (4) The 1P build column drops the next-set text when key stats would not fit (130% text); the Build sheet always has it. (5) Pairings count the player's own loadout only (help says cross-player reactions come later).

### 2026-11-03 whole-design review: **Revise** (full report: `docs/reviews/2026-11-03-whole-design.md`)
- Between-wave flow (Q-051), Exchange handshake, palette overload, 15+ stats in a quadrant, previews via sim, hybrid badge, recipe highlight, implant-replace losses, widget cap, cursor confinement, vote without votes, disconnects.
- **Revision 2026-11-03:** resolved all of the above in draft; still open then: final palette (art), slot range and short-share team buys (systems), revive channel details (combat), on-device size tests.

### 2026-11-06 qa-lead (M2 QA plan, `docs/qa/test-plans/m2-build-craft.md`)
- Weapon, combine and fusion offers still have no preview (Issue 14 "not yet"); the fuse entry should show fee and refund (G07).
- If actions after ready stay allowed (G05), the panel should show "ready" while the player keeps shopping.
- Check: with the debug console open, Enter must not also confirm the highlighted break entry (matrix R19).

### 2026-11-06 ui-ux-designer (M2 build-craft UI pass) → Proposed
- **Break rewritten (§5):** one section model at every player count, layouts per count, card anatomy, implant replace confirm, shop states, LOADOUT craft list, previews, nudge never forces, ready players keep acting, 150% focus layout, edge cases.
- **Button map (§7)**, player colors (§2), waves (§4: recap, 1P build strip, build peek proposal, Pause › Builds), art asks (§10). Major choices sent to game-director (became Q-083 to Q-086).

### 2026-11-06 user direction on the mockups (recorded as Q-083 to Q-088) → revised, still Proposed
| User's words | What changed |
|---|---|
| "Break buttons seem fine." | Q-083 decided: §7 marked decided (A/B/X/Y = Confirm/Back/Alt/Detail, LB/RB sections, READY last) |
| "Lets use modals to show more of the info for shop instead of scrolling text." | Q-084: new §5.4 detail modals (sizes per layout, pages, ◀▶ neighbours, A/X act inside, B closes, never over another panel); Build sheet on View/C; summary lines replace detail lines; RS scrolling and "+n more" removed; 1P build column is a summary |
| "Yeah show the name, doesn't need to be that secret." | Q-085: §5.8 shows the Evolved name/mode/parts/preview when both parents are owned; extended to an offer completing a pair (to confirm) |
| "Wave intro recap should be very minimal." | §4: at most one chip per player, set ON/OFF or new Evolved only, no stat text |
| "Lets use icon instead of HATL." | §2 body-slot icons (silhouette with the slot filled; body map); every H/A/T/L removed |
| "Weapon ready status should just be visual on the character." | §4: aimed arc removed; readiness on the model (charge fill, ready glint, hybrid hand parts); widget budget = ring, HP bar, character gauge |
| "Character should get a health bar as well." | §4 in-world HP bar (42 × 8 px at 48 px height, player-color outline, Auto visibility, low/out/revive states); corner keeps the number |
| (Build peek: not answered) | kept as a proposal, open as Q-087 |
| "Lets also do a UI design work for the character select/player add." | new §6.1–6.10 (+ §6.12 build list); select layout and launch/difficulty authority sent to game-director |
- **User, 2026-11-06:** "yeah shared roster better, A option for start run, B for peek". Q-089 (a): §6.2 shared roster + 4 fixed columns, decided. Q-090 (a): §6.1/§6.5/§6.7 auto-launch after all ready with a cancelable ~3 s countdown that names the difficulty ("Starting on HARD in 3 · Ⓑ cancels", game-director's addition, adopted); any player edits run setup via Start. Q-087 (b): no build peek in M2, Pause › Builds only; spec removed from §4, View/Tab unused in waves (§3), parked in Open/TBD.

### 2026-11-06 main session (implementation, branch `claude/m2-ui-design-7f1adf`)
- **Built** in `game/client/src/Ui/` (code-drawn, 1280×800 design space): §5 break at 1–4P (tabs, cards, d-pad grid, detail modals with pages and ◀▶ neighbours, build sheet, replace and craft previews with hold-A, hold-X sell, nudge banner + strip, 3P shared quadrant, ready-while-acting); §4 in-wave (corner panels at 22 px, in-world HP bar with lag chunk and low-HP pulse, heat gauge under it replacing the feet arc, one recap chip per player, 1P build strip, readiness glow on held weapons as a placeholder for art); §6 select (shared roster, corner brackets, columns, live join/leave with compaction, countdown naming the difficulty, run setup with NORMAL only, details and controls modals).
- **Sim:** `PreviewWeapon` (DPS estimate labelled est.: base × tier × damage pool × rate × expected crit; no area, pierce or statuses), `PreviewCombine`, `PreviewFuse` (fee, refund, net, blocked reason), `BuildLinks`, reroll refused when every card is locked (G06), `SelectState`, `SlotRouter.CompactOnLeave`. Data: `elements.json` `glyph`; the tag registry keeps value order (body slots).
- **Not built yet:** mouse in menus (keys and pads only), 150% text focus layout and text scale, the HUD settings (build strip, HP bars, recap), select disconnect hold (a pad unplugged in select leaves at once), idle-pad prompt, title and main menu, unlock conditions (M4), model turntables (drawn stand-ins), chimes, the launching beat, the hard cap. Client constants to move to data: low HP 30%, holds 0.5 s / 0.6 s, launch 3 s.
- **Playtest fixes (user, 2026-11-06: "text overflow issues (top bar and button control guide)", "corner info … too far right (for 1P)", "Text is not wrapping for item description"):** HUD screens now scale by height and anchor to the window's own 5% safe zone (16:9 included); the wave label moved into the scaled HUD; hint bars tighten and then drop View, LB/RB, then trailing hints instead of overflowing (keyboard keycaps are wider); headers fit the name to the room left; summary lines wrap (3 lines at 1–2P, 2 at 3–4P); modal paragraphs wrap up to 8 lines.

### 2026-11-06 ui-ux-designer (M3 Issue 1) → §11–§17 Proposed
- Added the objective line for all six types with soft/hard limit chips and edge pointers (§11), the in-panel VOTE section with grace, ties and the winner in the wave intro (§12; would replace the §5.13 vote bullet), the boss block with phase ticks, damage states, sync row and zone map, no off-screen markers (§13), solo second wind (§14), the results screen for win/loss at 1–4P (§15), build and sim needs (§16), open questions UQ-1 to UQ-5 (§17). §1–§10 unchanged.
- Written before the M3 content specs existed; re-check against `content/bosses/`, `biomes/`, `waves/` and `branch-rewards.md` when they land.

### 2026-11-06 game-director (M3 specs digest: `docs/reviews/2026-11-06-m3-specs-digest.md`): §11–§17 **Revise** (light)
- UQ-1–UQ-5 → Q-100 (rec: accept all). §12.2: **drop the ~10 s non-voter grace** (the vote resolves when the break ends) and **no votes = the `default` branch**, not random (1P too), per `core-loop.md` / `branch-rewards.md` §3 (digest C5).
- §13.3: if Q-094 (a) passes, the Warden gets the §11.3 limit chips; the Lockdown AI has none.
- §11.3 chip: "◎ REWARDS ▼" holds if Q-091 (b) wins; it becomes currency-only wording if (a) wins. §11.2 Hold mini bars per zone fit Q-098's recommendation.
- §14: second wind numbers settled at 50% / 2 s / 2 s with no pulse in M3, so the push-out ring VFX waits (C1). The objective-tick case is confirmed: no charge spent (`interactions.md` §11.10).


### 2026-11-06 qa-lead (M3 QA plan, `docs/qa/test-plans/m3-run-structure.md`)
- **G10:** §11.3 leaves Escape out of the reward chip, but Escape has a 48 s soft limit (currency shrink); its "PAD SEALS IN 0:15" example doesn't match 60 − 48 = 12 s. Read both from data.
- §14 "no charge spent on the objective tick" is right by the spec but not the build yet ([BUG-0006](../qa/bugs/BUG-0006-second-wind-charge-spent-on-winning-tick.md)).
- The §13.2 ask is taken: lint that every boss objective entity and telegraph decal is inside the fixed view (plan A13).

### 2026-11-06 ui-ux-designer (revised to Q-100 and Q-091–Q-094) → §11–§17 still Proposed; §1–§10 unchanged
- §12 rewritten: **one shared vote board**, a full-screen phase that opens first at a choice break (vote or "later"; 2P+ board timer ~20 s, proposal), then panels, then a **~10 s last call** for non-voters once all are ready (2P+); per-player colour brackets and pips; ready without a vote allowed; no votes → `default`; solo simpler (no timer, no last call, X reopens the board).
- §11.3: **always-on limit track** (LIMIT + ✗ cap, fills toward a fail, hatched overtime) distinct from the Survive countdown; quick-clear bonus on the track (◆, fade steps, chip) replaces the "rewards ▼" chips; fail banners say only the prize is lost, XP and ◎ kept, Exchange still opens. §11.4 UQ-3 decided.
- §13: both bosses get the track and withdraw banners; anti-stall chip. §14: second wind numbers settled. §15: one player's A + 2 s cancelable countdown; "survived" outcome. §16–§17 updated.

### 2026-11-07 ui-ux-designer (M3 build review, 16 screenshots at 1280×800): spec items that didn't survive the build (proposals; Approved text stands until the user signs off)
- **§11.1 / §13.1 backing plate:** text shadow alone isn't enough. Adds and the Lockdown AI body pass under the line (shots 09, 10). Proposal: a 55% dark plate behind rows 1–2 and the boss block.
- **§11.3 row geometry:** the build centres the whole row, so the rail jumps when a chip appears. With "· lose ▣ Bonus item" the row is about 850 px wide, against a 512 px box. Proposal: the rail stays at a fixed x and the chip grows to the right. If the fail chip would exceed the box, its consequence moves to row 3. Bosses: the LIMIT row aligns with the block's left edge.
- **§13.1 fail chip on fixed boss slots:** the consequence ("· lose the mini-boss reward") comes from the slot role, not from a branch reward (the build only names branch rewards).
- **§12.2 cursor and leader:** a 22 px bracket with a 14 px shape, drawn outside the card corner, doesn't read at 2.5 m, and the white 3 px leader frame reads as "focus". Proposal: a 36 px bracket inside the corner with a 22–26 px shape. Mark the leader with a "▸ LEADING" tag (or "TIE") next to the voter row, not with a white frame (white frame = focus, as in the break).
- **§5.7 / §5.11 Special shop (5 offers) at 3P/4P:** the cards are about 110 px wide. The build steps names down to 18 px and cuts "need…". Proposal: name ≥ 22 px over 2 lines, then "…" · the can't-afford chip becomes "⊘ 11" · the element glyph moves to the tier row so the AUTO/AIMED word stays (≥ 22 px) · the strip and the SHOP tab say "★◎ SPECIAL SHOP".
- **§11.4 + frame rule:** objective entities (Hold zones) and boss bodies sit under the HUD bands (shots 07, 10). Proposal: the arena frame F excludes the top HUD band (~15%) and the corner panels, and pointers treat "under the HUD" as off-screen (the build already does). Ask to level-boss-designer and combat-designer.
- **§11.3 banner wording:** change "✗ WAVE FAILED · time" to "· out of time".
- **§15.2:** results weapon tiles use the weapon's short name (the build cuts names to "Sec…" at 4P).

### 2026-11-08 ui-ux-designer (main menu) → §18 Proposed
- New §18: main menu (PLAY · HELP · SETTINGS · QUIT; RESEARCH hidden until M4) with flow and return paths (results, select run setup, last player leaves, Pause TBD), shared any-device control, 4 help pages, 7 global settings with profile keys and live apply, hold-Ⓐ quit, layout at 1280×800, edge cases, player counts and accessibility. §1–§17 unchanged.
- Proposals that change approved §6.1/§6.11 text are sent to game-director as Q-104 (no title screen; the PLAY device joins as P1), Q-105 (any device drives the menu) and Q-106 (hide not-yet-built settings behind one "coming later" line).

### 2026-11-08 main session (implementation, branch `claude/main-menu-4e79dd`)
- §18 is built as proposed (Q-104 (a), Q-105 (a), Q-106 (a)): `client/src/Ui/MainMenu.cs`, settings model `sim/Evolve.Core/Profile/GameSettings.cs` (keys as §18.5), boss HP % on the boss name row (§13.1). Results › Main menu, select › run setup › Main menu (hold A) and the last select player leaving all return to the menu.
- Differences from the text: no volume tick yet (no UI sound cue exists; audio-designer); help text is in code, not `content/ui/help.json` (TBD with remapping); the version line is `config/version` + "M3" + the content fingerprint (no git hash stamped at export yet); settings also save on F11 / Alt+Enter; right-click is back. Agents: `--skip-menu`, `--menu-keys`, `--profile <file>`.

### 2026-11-08 ui-ux-designer (revised after Q-104 (b), Q-105 (a), Q-106 (a) and two user asks) → §18 still Proposed
- **Title** "Press any button" before the menu (§18.1, §18.3): the title device joins select as ● P1 but doesn't own the menu; a different PLAY device joins next. B / Esc dismiss the title too (they're "any button"); they never quit. Return paths still go to the menu, never the title.
- **Menu:** PLAY · PLAYTEST · HELP · SETTINGS · QUIT (y 360 + 64·i, help line y 696); device chips moved top-right (y 56), toast to y 96–136 so the two don't touch; 6-item geometry for M4 RESEARCH.
- **Help (§18.4) rewritten** ("detail some of the game mechanics"): topic list + pane, 14 topics in 4 groups, text in `content/base/presentation/help.json`, generated topics from the registries; recipes stay undisclosed.
- **New §18.10 Playtest** (temporary): guide entry + ≤ 8 scenarios, Launch through select with a PLAYTEST banner, not-available state, player-count cases. Profile effect of playtest runs → Q-107 (to game-director).

### 2026-11-13 ui-ux-designer (M3 playtest debrief C2–C6, BUG-0009/0010, Q-108–Q-110) → §19 Proposed
- New §19: objective target HP bars (vents, Hunt targets) + pip slivers; role word BALANCED (edited in place in §2/§6.2, the user's word); MELEE / RANGED + family line on weapon cards; serum (pill) vs implant (square + band) cards; results Retry · Character select · Menu, no hold, "fun stats" TBD; READY chip focusable from any tab; bigger vote brackets, votes band, 1P confirm beat; content-fit 1P/2P detail modal; buildable disconnect overlay (hidden "continue without" in solo; hold X); select mouse precisions + two-line join prompt; hollow-box not-ready mark replacing "…"; pre-W1 starting implant + serum picks; fuse-in from the shop and E1–E3 tiers; heal pickup look and HUD cue; sim/data needs.
- Pointers "→ §19.x (Proposed)" added to §2, §4, §5.3–§5.8, §5.12, §6.1, §6.4, §6.6, §6.11, §11.2, §12.2 and §15; approved text otherwise unchanged. §6.1 notes that any future early join at the menu must go through select's state (BUG-0007).

### 2026-11-08 main session (implementation, round 2)
- Built the revised §18: title (Q-104 (b) with Q-105 (a)), PLAYTEST between PLAY and HELP (hidden when playtest.json has no scenarios), Help as topics + pages from `presentation/help.json` and the registries (`Evolve.Core.Menus.HelpBook`), scenarios from `presentation/playtest.json` (qa-lead). Same team again keeps the scenario; a failed setup line starts the run plainly and the HUD line says so; scenario runs don't write the profile (Q-107 (a), open).
- Not built: the hint bar's "◀▶ Page" stays hidden (not dimmed) on one-page topics; the 6-item geometry for RESEARCH waits for M4.

### 2026-11-13 ui-ux-designer (M4 Issue 1) → §20 Proposed
- New §20: shared tokens (`{rd}` research chip instead of ◇, `◈` difficulty word, 🔒/🔓, ⚑, NEW); difficulty in run setup with the data `description` + research multiplier, shown in wave intros, break strip, pause and results, never in waves; locked tiles and columns in select (research vs challenge, progress, Random "of 2", Details opens on Unlock); results research panel (1P) / two-row band + X modal (2P+), NEW UNLOCK card that swallows the first press; the Lab (tabs by kind with counts, 6-card pages, detail pane, hold-or-press-twice to buy, atomic save, read-only and save-fail states, any device drives); challenge completion at results only in M4 (break chip for later mid-run plug-ins); Settings ACCESSIBILITY page with exact flash-reduction, reduced-motion and text-size rules; colour-blind check of the default palette.
- Aligned with `content/meta/meta-unlocks.md` and `difficulty.md` Base modes (both Proposed the same day): Cold Storage, Overclocked 100, research formula terms, `display`/`description`/`order`.
- Findings: P1 blue and P4 violet are the same colour under deuteranopia and protanopia and in greyscale; P2 amber vs P3 mint is weak in deuteranopia. The Overclocked heat gauge blinks at 8 Hz today (above the 3 Hz flash guideline). User questions Q-116 (palette lightness ladder), Q-117 (text steps 100/115/130), Q-118 (buy only in the Lab).
- Pointers added to §6.4, §8, §15.2, §18.5 and Open/TBD; no approved text otherwise changed.

### 2026-11-14 qa-lead (M4 QA plan, `docs/qa/test-plans/m4-meta-difficulty.md`)
- **G01** §20.4/§20.5 show the player's own total on a read-only (newer) profile, but Issue 3 and the in-build loader give a fresh default profile. Align once systems/tech settle it; also say what happens to settings changed in a read-only session (proposal: apply live, not saved, one notice).
- **G10** The Lab has no "save failed" state (results has one). Proposal: nothing is spent, toast "Couldn't save · nothing spent"; plus an "already unlocked" refusal for two devices confirming the same card.
- **G14** Issue 9 ACs need an oracle: route every flash through one call the self-test logs (area, peak, Hz), and a `Ui.Text` fit probe that reports overflow per screen × 1–4P × text step.

### 2026-11-14 main session (M4 Issue 7 built: the Lab)
Interpretations (no spec text changed):
- Sim: `LabRules` (`Catalog`, `Entry`, `Next`, `MarkSeen`, `Purchase`) and `ProfileRules.Buy(profile, id, content, readOnly)` → `BuyResult` with the G10 reasons (short, challenge-only, already unlocked, starts unlocked, unknown/dormant, read-only) plus `SaveFailed`. `LabRules.Purchase` is the atomic step: buy → save → only then the client swaps the profile in; a save that returns false or throws spends nothing ("Couldn't save · nothing was spent"). §20.8's `ProfileRules.Unlock` is this `Buy`.
- Lab entries are content whose `unlock` rule doesn't start unlocked (exclusives follow their character, so Stim Injectors / Spotter Lens get no card), plus `start` content still in `unlocks` (shown unlocked, no NEW). Tabs are the content kinds in §20.5's order + CHALLENGES; the order is fixed on entry, a purchase never moves cards.
- Main menu LAB item (M4 Issue 7 asks for the locked count): "🔓 n" (open-shackle glyph) when n unlocks are affordable, else "🔒 n" locked, plus the NEW chip. 6-item geometry y 328 + 60·i with 54 px boxes, help line y 708.
- NEW: cleared in the profile (and saved) when a Lab card gets focus by navigation, or a select bracket hovers the subject; the chip stays on the focused card until focus leaves. A just-bought card is NEW for select and is not cleared by the purchase itself.
- Press-twice / hold reuse the menu's §18.6 mechanism (a hold belongs to its device; any focus move cancels). Input is ignored 0.5 s after a purchase. The total counts down over 0.5 s (jumps with reduced motion); no shackle animation yet (art). Toast: "<UnlockLine> · saved" (names exclusives, G21).
- The hint row shows the connected devices as small chips right of the hints (any device drives the Lab, Q-105). `{rd}` is drawn as a chip pictogram (a square with 3 pins per side); the old "▣" text glyph stays in results.
- Results: "Next:" line under the total (1P, ≤ 2 lines; the challenge block moves down when needed) and appended to the 2P+ band ("· next: …"); hidden on a read-only profile. 2P+ X opens the research breakdown as a modal in the player's own column (B or X closes; hint "Ⓨ Build · Ⓧ Research"). The 0.8 s count-up isn't built.
- Client hooks: scripted menu runs without `--profile` keep purchases in memory (never the player's file); `--profile-save-fails` is the save fault hook (TP-m4-39); `--fake-pads n` with `--menu-keys` shows n virtual pads in the menu and Lab.
- Not built: Y pages in the pane only cycle (no ◀▶ on them); the "MORE" tab for > 6 kinds; the 0.4 s shackle animation.

### 2026-11-14 main session (M4 Issue 9 built: accessibility settings)
Interpretations (no spec text changed):
- Settings has two pages on LB/RB (tabs clickable): GENERAL (§18.5 rows minus Screen shake, plus "Reset to defaults", which resets both pages) and ACCESSIBILITY (Screen shake, Flash reduction, Reduced motion · Text size 100/115/130), keys `fx.flashReduction`, `fx.reducedMotion`, `ui.textScale` as §20.7.1. "Coming later" now lists colorblind modes · screen margin. The preview pane draws the focused row live (shake: the pane shakes; flash: hit / slam strike / Shock samples in a 2 s loop; motion: a damage number and a panel slide-in; text: a corner panel, a shop card and a modal line). Everything applies live; text size re-lays out the page at once.
- One client gate, `A11y` (`client/src/Accessibility.cs`): `Blink` (2.5 on/off cycles a second: the Overclocked gauge in the HUD and at the feet, mine arming, at any setting), `Pulse` (UI opacity pulses: swing ≤ 40%, ≤ 20% with flash reduction, held still with reduced motion) and `Flash(kind, area, peak, hz)`, which every flash goes through and the self-test logs (G14). With flash reduction: enemy hit flash 35% and at most once per 0.33 s per enemy, no player hurt overlay, burst rings 50%, muzzle/beam streaks dimmer, telegraph strikes in light hostile (the shader's existing `reduce_flash`) and capped by the area rule, the status glow steady (no Shock strobe), reaction names without the white outline, the heat gauge steady (warning = orange + hatching, vent = white + "VENT"), mines steady.
- Reduced motion: damage numbers and reaction names appear in place (numbers fade over 0.4 s), pickups stop bobbing/spinning, the low-HP pulse becomes a static hatched fill, the nudge frame a static 3 px frame, the title and last-call pulses hold, wave-intro fades take 0.15 s, the Lab total jumps. Select has no turntable or tile bump yet, and the break panels and NEW UNLOCK card have no slide or wipe, so there is nothing to remove there.
- Text size: `Ui.TextScale` scales every size passed to the UI kit (and damage-number labels). A text with a box width first steps back toward its 100% size, then trims with "…" (§20.7.4 rules 1 and 3); `Ui.Pitch`/`Ui.LinesIn` scale line pitches and give names only the lines their box has (break card names: 2 lines at 100%, 1 line + "…" on small 4P cards at 130%). The corner panel grows to 20%/22% × 10%/11%. Not built from the §20.7.4 table: 1P/2P break "3 / 2 cards with ◀▶", the 3P/4P "card body → modal only", the damage-number cap drop, Help "3 blocks a page" (Help still fits by the probe).
- Fit probe (Issue 9 AC): the self-test now runs frame checks after its synchronous part. It draws 114 screen states (menu pages, every Help page, Playtest, both Settings pages per row, every Lab tab, select 1–4P on a locked subject, the break 1–4P × 2 seeds × 4 sections + build sheet, results 1–4P with the NEW UNLOCK card / docked / research modal / details, the wave HUD 1–4P) at 100/115/130% and fails on text or icons that run off the screen, overlap other visible text or icons (text under a later opaque box or a modal dim doesn't count), or a trimmed number. 0 issues at every size.
- Q-116 palette: player and hostile colours moved to `presentation/palette.json`; the lint (`PaletteLint`, a unit test + `validate`) is §20.7.5 fix 3 read as: ΔE2000 ≥ 15 for every player pair and every player vs hostile in normal vision and the three Machado 2009 simulations; greyscale = the Y ladder (steps ≥ 0.10, all ≥ 0.18). A greyscale ΔE2000 ≥ 15 for all four pairs can't be met (L* runs out above Y 0.6), so greyscale uses the Y rule. The §20.7.5 starting points fail (protanopia P1–P4 ΔE 6.4); a search with P2 kept found none with a mid-ladder violet ≥ 15, so P4 moved to the top half as a pale lavender: P1 `#4D88FF` (Y 0.26) · P2 `#FFB020` (0.52) · P4 `#E7C2FF` (0.63) · P3 `#80FFD4` (0.81); worst pair ΔE 18.2 (tritanopia P2–P4), hostile ≥ 17.3 (deuteranopia, P2). **Art-director to confirm** (P4 and P3 read paler than before).
- Telegraph inner line (§20.7.5 fix 2): a light inner line just inside the dark rim for the telegraph's whole life, also in the active and strike modes, and at ≥ 80% opacity while a tracking telegraph is still faint.
- The flash-rule self-test runs the crowd scene with flash reduction off and on and asserts the logged flashes (enemy hits, status glows there); every other flash site logs when it fires.

### 2026-11-16 text-fit pass (playtest 2026-11-16 F5: no "…" on labels or descriptions)
Built, and **proposes changes to §20.7.4** (body unchanged; the owner decides):
- **Rule 3 ("names truncate with …") is not used any more.** The reflow order the build follows is now: (1) wrap onto the lines the box has, (1b) step the size down, through the 100% size, to an **18 px floor** (`Ui.MinPx`; the §5.11 narrow-card size), (1c) a short name (`Ui.ShortName`) for card titles, (2) move to a modal or a new page. Proposal: replace rule 3 with (1b)/(1c) and record the 18 px floor in §20.7.4. Trade-off: at 130% a long label can render smaller than its neighbours (down to 18 px), never cut.
- **The self-test fails on any visible text that ends in "…"** (fit probe, every screen × 1–4P × 100/115/130%). No allow-list; when player-typed text appears, it gets one with a reason.
- Select (§6): the column's role word moves to the header row (left of the ready box), so the name gets the full width ("CRYO FAILURE", "OVERCLOCKED" at 130%). Role words share one size per row (tiles and headers), stepped down until the longest fits; tile words sit between the P3/P4 bracket shapes. A rule or unlock goal that doesn't fit the room above the weapon line shows **"Rule → Info"** / "How to unlock → Info" (§20.7.4's 130% row "rule → Details", now at any size when it doesn't fit). The header "waiting on P1 P2 P3" shortens to "waiting on 3" / "3 not ready" (the ready boxes name who).
- Break: 3P/4P shop and pick cards grow by what the price row grows at 115/130% (+8/+16 px) so names keep 2 lines; names fall back to the short name. The C3 mode line ("RANGED · Bio") shows only when it fits whole (Details has it). Pick and mutation descriptions that don't fit show "more → Details". Weapon tiles (2P strip, loadout): the element glyph moves next to the tier; a name too long for row 1 wraps into row 2 and the tier moves right. Header: the character name drops before anything is cut ("P1"). 3P shared quadrant: not-ready is the hollow box (§19.6), not "…".
- Help and the Playtest guide re-page by measured height at each text size (more pages, never "…"; §20.7.4 "Help, Playtest" row). Playtest scenario lists wrap and step down together to fit above Launch.
- Results: research labels wrap beside their amount (2P+ modal: "Minimum for a lost run"), and the total moves down with them; challenge/unlock lines get 3 lines; build details end in "+N more", not "…"; results weapon tiles wrap or step down. Lab: card and challenge names 2 lines stepping down; "Unlocks …" wraps into the card's free room.
- **2026-11-20 (build-legibility session, playtest 2026-11-17 G5/G8):** set bonuses in words wherever players decide or check: the pick summary's set line ("★ Neural 3-set turns on: …", "Cryo 1 → 2 · 2-set at 2, 1 more: …", "⚠ … turns off", shorter forms as space runs out); "★ SET" on a card that turns a set on; Details and the build sheet list every set as "active", "turns on with this pick" or "N more"; BUILD shows each set's text when it fits, else "3-set in 1" by the pips. HELP "Mutations & strains" grew to picks / serums / implants / tags, then strains / set bonuses / before you pick / losing a set / checking your build. Owner to fold into §21.

### 2026-11-17 ui-ux-designer (M5 Issue 1 specs check) → §22 Proposed
- **Revision 2026-11-17:** checked §4 Revive, §5.12, §5.13, §6.11 and §19.5 against M5 Issues 2–8; gaps filled in new §22: marker ring/beacon/arc/paused/locked states, layer order vs telegraphs and hazards, overlapping markers, the `⚕ ×n` counter states, the out corner panel, audio hooks (22.1); charge buy button, split modal, live shares, outcomes, solo (22.2); TRADE tab, gift/pool/pass composers, amount and receiver pickers, blocked reasons, outgoing row, receiver views, outcomes (22.3); continue-without everywhere (22.4); one request banner for all incoming asks (22.5); proc-chain dev overlay (22.6); a sim-report list (22.7). Pointers added in §4, §5.12, §5.13, §6.11, §19.5. Pause menu: new §9 PLAYERS page (Proposed). Draft questions Q-157 (locked marker and camera), Q-158 (readying vs pending requests), Q-159 (who may continue without whom). All numbers are sim/data values; `coop.md` is being revised in parallel.

### 2026-11-24 ui-ux-designer (N1 Issue 1) → §23 and §24 Proposed
- **§23 new-game load order** (Issue 29, F7): an opaque PREP backdrop over the world until everyone is ready, the arena built and warmed under it, no gap frame at launch (select or PREP is always drawn, which also stops the last run's arena flashing on Retry), a sim-timed reveal, and a frame-order probe plus a pixel check for the self-test. §19.7 gets a pointer; nothing else changes.
- **§24 → `ui/design-system.md`**: tokens in `presentation/ui-theme.json`, the 22 px floor (replacing the build's 18 px `Ui.MinPx`, which the 2026-11-16 text-fit pass proposed for §20.7.4: that proposal is withdrawn), the lab-terminal look, string keys, Issue 21 components, the router and break section registry, `ui-matrix`, the glyph atlas and model-render icons, font candidates and the gallery.

### 2026-12-12 build legibility round 3 (built; proposes changes to §5, §6, §19; body unchanged, the owner decides)
Feedback: implants, implant element, weapon element and overall stats were hard to read; the break was busy; strains looked like elements; at 4P the shop hid your weapons; fusing felt hidden. Mockups (3 rounds, user-reviewed) are in the "Build UI mockups" canvas artifact. Built in the client:
- **Colour means element.** An element is a coloured hexagon with an ink glyph: solid = the weapon's own, diagonal stripes = filled by a mutation or character (the source is named where there's room: "Cryo ← Coolant Serum"). A strain is a white ring with a white glyph and white pips, always written "X strain". (Strain data colours stay in data, unused by the UI.)
- **BUILD tab** (was LOADOUT): weapons on top; a bracket joins the tiles of a ready craft ("⛓ FUSE READY · Coilgun", "COMBINE READY → T3", "FEED READY"); the craft list is grouped READY NOW / ONE STEP AWAY / HINTS (1–2P headers); a "▸ Breakdown" row (1–2P) and the tab chip counts ready crafts.
- **BUILD › Breakdown** replaces the paged build sheet (A on the row, or tap View from any tab; Pause › BUILDS shows it too). Page 1: a body figure with one callout per slot: implant, its strain ring, and its own hit ("own Cryo hit" with the hex, or "no hit of its own"); 1P adds strains with every set in words (✓ on / n more) and serums. Later pages: weapons with mode and element source, items, then every stat with each source ("Stat pick · Lv 2 +8%", "Ionized Serum +15% (Shock weapons)", "Volt strain 2-set +1", "other effects" for what isn't listed). Sim queries: `World.StatSources`, `PlayerStatBare`, `FillSourceOf`, `StatPicks` (not hashed: listed in StateCoverageTests NotState).
- **The build rail is always on.** 1P: a right column in every tab: body and implants, weapons with element hexes (not on BUILD: the tiles are the weapons), the ready-craft line, strains (ring, pips, state in words), CHANGES (green gain / red loss) for the focused card or KEY STATS, items, "View Breakdown". The focused card outlines the weapons it touches with a label (+ Cryo, ▲/▼, → T3, ⛓ fuses). 3–4P: a strip above the hints on PICKS, SHOP and READY: mini figure, the four weapons (short names, tier, hex, change labels), strain rings with counts. The 1P shop's own weapon-tile row is gone (the rail has it); the 3–4P header mini-loadout is gone (the strip has it).
- **Help never guesses who is new.** Tips: a per-player option on character select (a Tips ON/OFF row; View toggles it), saved per device in the profile settings (`tips.<device>`); a device with no saved choice starts ON, so a guest pad gets tips. With Tips on, one line about the focused thing sits above the hints (3–4P: above the strip; the row gap tightens and the strip thins so cards keep their size; hidden while the nudge banner is up). Text is data: help.json `tips` (keys in `HelpDoc.TipKeys`, ≤ 72 chars, tested). **Hold View = Explain:** that player's panel dims and numbered badges label tabs, cards, hints, rail and coins, with a legend; release to go back. Other panels are untouched. Hints now read "View Breakdown".
- Pause card (pause-menu.md): View toggles Tips for the player who pressed it (same button as select, saved the same way); the hints gain "View Tips" and the help line confirms for 3 s ("P2 tips off. View again to turn them on"). No new row: the card already packs 8 items at 2P+ in a wave.
- Checks: fit probe 0/0/0 issues at 100/115/130% (select columns now fit stat lines above the weapon line, "+n more → Info"); sim 913 pass; golden and smoke unchanged.
- **Review fixes (2026-12-14; `docs/reviews/2026-12-13-build-legibility-ux-review.md` U1–U8).** 3–4P BUILD gets the strip as a body row (slot figure + implant name or "empty" + strain rings), and it is the 3–4P way into the Breakdown (A on it). "View Breakdown" shows at every player count. A new `explain` tip opens each break until the player presses anything, until they first hold View. The Explain legend no longer covers what it labels. **Proposes §2 changes:** reactions become a two-colour diamond (not a hex frame), and a filled element becomes a hollow striped hex with a coloured rim (not a solid hex with faint stripes). BUILD focus and weapon Details name where an element comes from. Select writes "Leans: ◯ Cryo strain".
- **Polish (2026-12-15; review U9–U17).** Breakdown: icons on a line's first row only; 1P serum descriptions wrap (else serums move to page 2); subtitles name the page's sections; stats flow on after items with header/source blocks kept together; one-source stats on one line; untouched key stats share an "At base" line (1P 3 → 2 pages, 4P 7 → 6). Percent bonuses from 0 are signed ("+0%"). Strain counts are ring + pips at every size. 2P implant row shows empty slots. 1P drops the under-card stat change (the rail has it). Picks summary "STAT for Lv 1 · 4 waiting". Hints draw LB against RB as one pair ("LB RB Section"; 3–4P "Tabs").
- **Menu scene (2026-12-25, main session, user: "a 3d scene of biome 1 to use for the menu page … a slow camera orbiting a character as he fights off the wave"; proposed, changes §18.1 and §18.3).** Title and home get a live 3D backdrop: Baseline fights a Biome 1 wave (real sim, `client/src/MenuScene.cs`, data `presentation/menu-scene.json`) while the camera circles once in about 85 s. One circle is one lap of the fight, and it loops without a cut (user: "can we make it loop somehow"): he clears the floor, walks back to his mark, and the next wave comes in. His dodges run in slow motion with the camera keeping up. **Title moves:** EVOLVE at home's spot (x 80, y 136) and "Press any button" left-aligned at x 80, since the fight is on the right; so title → home no longer jumps. **Scrim:** left column 82% to x 320, fading out by x 800; bands at the top and bottom. Help, Playtest, Settings and Lab dim the scene to 92%. Select and the pause menu's Help / Settings are unchanged (flat). Reduced motion stops the orbit; no sound. "No attract mode" still holds: it's a backdrop, it never takes over the screen. Without the data file (or with `--no-menu-scene`) the old flat background and centred title return.
- **BUILD lists what you own at every player count (2026-12-25, playtest "no way to see acquired serums/items"; proposed for §5.8):** under the crafts, 1P keeps its chips; 2P has "Serums: …" and "Items: …" in wrapped text; 3–4P one line each with short names, then "+n more" (View has the rest). Crafts come first: with three craft rows (two at 115%) a quadrant has no lines left, so the strip's right end says "9 serums · 13 items" (glyph and number when that is tight). Quadrant tiles and craft rows are 4–6 px shorter to make the room; three craft rows still show at 100%.
- 2026-12-25 (Biome 2 polish, implementation): Settings has a third page, **SOUND** (GENERAL · SOUND · ACCESSIBILITY): Master, Music, Effects, Interface, Mute. Q-146 (a) asked for the sliders once music arrived; GENERAL had no room for three more rows at 130% text, so §18.5's SOUND group moved to its own page. Keys `audio.music`, `audio.effects`, `audio.interface`. §18.5 and §20.7.1 want an update.
- **BUILD rebuilt for 3–4P (2026-12-25, user: "Like A but want to see implants in body form. Maybe can move the tabs into the top bar. Item list need to be in boxes so it's more readable"; Q-195; proposed for §5 and §19, 1–2P unchanged).** One top bar per panel in every section: player, tabs, money, READY. The tabs keep their badges; at 115% with a TRADE tab some words become glyphs. Left: the player's own character wearing their implants; an empty slot is a dashed ring, the slot in focus a white box, and the body turns round for the torso slot, which sits on the back. Right: four weapon pictures (tier, element, "2×"/"FUSE"), Serums and Items buttons, and one box about the thing in focus. The lists show a box per serum or item with its effect under them, and pages with arrows. Where things went: combine, fuse and feed = A on the weapon (◀▶ in the preview when it has several); sell = hold X, said with its price in the weapon's box; Y = about this; View = the full breakdown (the strip row is gone from BUILD). Button help is one shared line between the panels (3P: the free quarter), and shows pad and keyboard glyphs together only when both are in use. Shop and pick cards are taller, so more of them say what they do. Pictures are stills (`Ui/BuildModels.cs`), rendered once per change and freed when the break closes.
- **One BUILD for 1–4P (2026-12-26, playtest: "playing 1 player, now the two UI feel very different. Let's bring them back closer while still having it adapt to number of players"; Q-197; replaces "1–2P unchanged" above and the 1–2P craft list; proposed for §5 and §19).** The top bar and BUILD are the same code at every count (`BreakScreen.Build.cs`). What changes with room: **3–4P** folds serums and items behind a button each and lists them in the box; **2P** has both lists open side by side and the strains under the body; **1P** adds weapon names on the tiles, full item names, LB and RB beside the tabs, and what a strain's sets give. Page marks for 1–2P lists sit on the list's heading. 1–2P cards are 300 tall. The craft list ("Ready now / One step away") is gone at 1–2P too: a tag on the weapon says it can combine, fuse or feed, and its box says how, what it gives and what is missing. **Every implant spot on the body has a dim box** (user: "Add hint via a dim box for each implant spot", after asking how to select implants): dashed where it is empty, white for the one you are on. Not checked with a real controller.
- **Picks name their strain (2026-12-26, user: "In 1p, The initial pick implant/serum screens are missing the strains info and details"; proposed for §19).** Every implant and serum card has its strain's mark at the right of the kind row, with the name where the row has room (1P). **1–2P:** a box under the cards says, for the card in focus, what it replaces or upgrades, the strain count before and after the pick, and what each set gives with its state; 1P adds the stat changes and what it does with your build ("Fits none of your weapons (shock weapons only)"). 2P cards now hold up to 7 lines, so they say what they do. **3–4P:** the starting picks add the strain count under the card; later picks have the mark and "About this". The words are the same ones "About this" uses.
- **Less text in the menus (2026-12-26, user: "Some menu items have duplicate hover text and bottom text. Less is better here, to keep a crisp menu feel"; proposed for §18, §20).** One thing is said once. Hold buttons (QUIT, Reset all settings, Unlock) already say "hold Ⓐ", so their help line and their entry in the button bar are gone. A help line shows only what the row doesn't say: home keeps LAB's research total, settings keep five short ones. Select: "Press A or Enter to join" is only in P1's column, and the difficulty line no longer repeats its name. Pause: RESTART and ABANDON leave the details to their confirm cards.
- **Wave end (2026-12-26, user: "Dont need 'coins left on ground' text at end of wave. Animation is enough"):** the banner no longer counts the coins pulled in.
- **Loading screen (2026-12-26, main session, user: "Need a placeholder for while it loads. Can also use to build a better loading screen for game in general"; proposed, adds a step before §18.1's title).** Launch: picture (the splash; no engine logo) → same picture with the wordmark, one tip and a progress bar → same picture with "Press any button" → the live scene moves off from that picture. Nothing jumps: wordmark, scrim and picture keep their places. **Loading screen:** wordmark and chip where the title has them; TIP at x 80, y 470 (≤ 4 lines at 480 px, a new one every 7 s, no button names so it holds for any device); bar 480 × 6 at y 680 with the step in words under it. The bar shows real progress and never goes back. **Title and home while the scene still loads:** a 3 px line along the bottom edge, gone when it is ready; the menu works meanwhile. PLAY before the game is ready brings the loading screen back until it is. **Not used** for starting a run or changing biome: nothing loads there (longest frame about 60 ms), so it would only add a wait. Reduced motion: no change, only the bar and short fades move.
- **3–4P SHOP built like BUILD (2026-12-28, user: "The 4P shop ui needs to be redesigned. we need to make it feel less busy while keeping the needed functionality. the build page makes better use of the space"; proposed, replaces §5.7, §5.11 and §19.8 for a quarter of the screen; 1–2P unchanged; `BreakScreen.Shop.cs`, pictures in `ui/img/4p-shop/`).** Offers are tiles: a weapon is its picture and tier, an item its name, both with the price. One box explains the offer you're on: name, mode, element and DPS; what it does; what it changes for a weapon you hold (or a partner it can fuse with later, or your best of that mode); then what Ⓐ does or why it can't, and Ⓧ Lock. **Off the tiles, now only in the box:** mode badge, element, weapon names, item effects, "FULL" and "need n". A tile still shows without words: ⊘ and a grey price (can't pay), a faded picture (no slot for it), a lock, and a blue tag (→ T2, FUSE, FEED; the same tags as BUILD). Bottom row: reroll and the team revive (✚, price or who said yes; its box says what it is) on the left, your weapons as small pictures on the right, outlined when the offer goes into one. Selling stays in BUILD, and the box says so when you have no free slot. "Ⓧ Lock" leaves the shared help line, except while a card's details are open. A request banner at 115% text leaves the box one line, so an item shows its short form. The fit probe now stops on every offer and button at 3–4P, and on the special shop with the revive asked for. Not checked with a real controller.
- **3–4P PICKS built like the shop (2026-12-29, user: "Yes do picks", after the shop above; proposed, replaces §5.5 and the 3–4P part of §19.7 for a quarter of the screen; 1–2P unchanged; `BreakScreen.Picks.cs`, picture `ui/img/4p-shop/picks.jpg`).** Cards are tiles: a stat is its name and number; an implant its name and its piece's picture; a serum or bonus item its name. A mutation has its strain's mark bottom left. A tag bottom right says ★ SET (a set bonus turns on), UPGRADE or SWAP (its body slot is full; also when the swap turns one set on but another off). One box explains the card you're on: name, strain count before → after; what it does; then, while there's room, the set it turns on or off, what it does with your weapons, your stats, and the next set; last what Ⓐ does ("Put it on your legs", "Swap out your Frost Treads"). A stat says "100 now, 105 with this pick". Bottom row: reroll on the left; with a mutation on offer your body slots and strains on the right (the strip above the hints is gone). The starting picks and a bonus item have no reroll, so the box takes that row. **Off the cards, now only in the box:** what each card does, the kind's word, the body slot. Set notes give way to what a card does when both can't fit (115% text). With "Everyone else is ready" up at 115% text one line is left, so a long effect says "Ⓨ says what it does". The fit probe stops on every card at 3–4P: six rolls each of stats, mutations, full slots and the banner, plus starting picks and bonus items. Open: most stats have no words for what they do (only Armor and Luck), so their box is mostly empty; 1–2P still show Reroll on a bonus item, which the rules refuse. Not checked with a real controller.
- **Smaller text, fewer words (2026-12-29, user: "Let's shrink the font a tad, giving the who UI some space to breath. Generally many of the descriptions are too wordy too. Health pick could just be (100 -> 105 Max HP)"; proposed, changes `ui/design-system.md` §3.1 and the wording quoted in the two notes above).** **Type scale, every screen:** min 22 → 20, body 24 → 22, label 26 → 24, num 30 → 28, title 36 → 34 px at 800p; display stays 48. The floor is now 20 px, not 22 (theme, lint and tests follow); the 115% text size gives 23 px back. The room goes to air, not to more facts: gaps in the 3–4P boxes, and an extra fact only shows with clear space above the buttons. **Stat changes** read "100 → 105 Max HP" at every player count, and a stat pick says only that. An item or serum that only changes plain stats shows the change in place of its description. **Descriptions** of items, serums, implants (Mk II too), strain sets and weapons are cut to fragments with the same numbers ("Kills: +8% bio damage for 6 s (max 10×)."); "max n×" = stacks. Dropped as detail: Cryo Mines' half-second arming, "in a cone" on Hydra Gland. **Box words:** "Take", "Equip on legs", "Replace Frost Treads", "Buy → T2"; "★ 2-set · …" and "▼ Cryo 2-set off". 3–4P picks no longer name the next set (Ⓨ has it); 1–2P say "Volt strain 0 → 1" and each set in one line. Character texts, Help and Tips are not shortened. Not checked on a Steam Deck screen.
- **Names back on the 3–4P shop tiles (2026-12-29, user: "I worry just the images/model for the shop will be too confusing for new players. Can we bring the text back somehow?"; proposed, replaces "weapon names … only in the box" in the shop note above).** Every weapon tile has its name on top (short name, then two lines, when it is narrow), a smaller picture under it with the tag beside it, then tier and price. A weapon you have no slot for says **FULL** again, with a grey name and a faded picture. Two-line names with 115% text leave no room for the picture: the name stays, the picture goes, and the tag takes the tier's place (with a three-digit price: its sign only). The comparison line reads "vs your Security SMG: ≈ 25 DPS". "Yours" in the bottom row is still pictures only.
- **Weapon names on BUILD at 1–2P only (2026-12-29, user: "Only on 1 or 2P, otherwise I think build might get too busy again"; proposed).** 1P had them. 2P tiles grow by a strip under the picture with the name (short form, or two lines; one word too long for the tile breaks with a hyphen, "Inciner-ator"), as tall as the longest name held needs. 3–4P tiles stay pictures with a tier; the box names the one in focus. The fit probe puts every weapon in the game on a 2P BUILD and fails if a name is missing.
- **Unlock window, run setup above the roster, a visible way back (2026-12-30, user: "we need some more in game explanation of difficulties", "there is no way back to menu from 'play'", "move the strip to above the character list and make it not jump the rest of the UI down"; proposed).** (1) Beating a step opens its own window on the results, before the NEW UNLOCK card for anything else: "NORMAL UNLOCKED", what is new as 2 to 4 rows of a name and a sentence (data: `brings`, `difficulties.json`), the systems that come later, where to pick it. A or B from anyone closes it; the exit focus is then on CHARACTER SELECT (`StepCard.cs`). (2) Run setup takes the title row instead of the band under the roster. No popup there: its help line already says what a step is. (3) A hint under the roster, at the right: "Ⓑ Main menu" with nobody in or one player who isn't ready (a tap leaves; keyboard Backspace, or Esc before joining); "Ⓑ hold to leave" with two or more in.
- **1P and 2P SHOP and PICKS as tiles (2026-12-30, user: "1p shop / pick need updating to new design", then "fix 2p as well"; proposed, replaces the 1–2P part of §5.5, §5.7 and §19.7–8).** The 3–4P tiles and their one box, larger, with a centred picture. Under the shop: a row of your weapons; the ones the offer touches are outlined. A mutation's box also lists stat changes and strain sets. At 2P the weapon strip above the hints is gone from SHOP and PICKS, so selling is in BUILD only, as at the other counts.
- **Mouse in pause, BUILDS and results (2026-12-30, user: "mouse controls for pause menus/end menu is lacking"; proposed).** Hover moves the focus, a click selects, holding the button fills a hold-to-confirm, right-click is Back, and the key hints at the bottom can be clicked. The confirm card has CANCEL and its action as buttons. One short click never abandons or restarts a run.
- **Mouse in the break, the Exchange and the vote (2026-12-30, user: "and the missing mouse controls"; proposed).** Only in the keyboard player's own panel, and on their own bracket on the vote. The focus follows the mouse when it comes to rest (0.08 s) or clicks, not while it moves, so crossing other offers on the way to Buy or Sell doesn't change what the button acts on. A click is Enter: it buys, takes or votes. The words beside a key, the tabs, page arrows and steppers can be clicked; holds stay holds. READY: with something left to do the first click shows the checklist, the second is ready. A request needs a click to look and one to answer. Clicks in the first half second after a wave do nothing. The disconnect card's "Continue without" can be held with the mouse too.
- **Button prompts (2026-12-30, user: "controller buttons showing even when only using m/k"; proposed).** A screen that belongs to no player shows the last used device's buttons; with no controller connected, always keys. Texts that name a button follow the reader's device.
- **Character select (2026-12-30, user: portraits "feel jumpy", tips ribbon "takes up too much space", starting weapon "needs better ui"; proposed, changes §6).** Locked and unlocked subjects use the same portrait size and rows. Tips is a small switch in the column header. LB / RB or a click opens the weapon grid (pictures, page dots, name, mode, what it does); A or B closes it.
- **PLAYTEST is now SCENARIOS (2026-12-30, user; proposed).** Menu, banner and mockups. IDs (`screen/playtest`) stay.
- **Character select, second round (2026-12-30, user; proposed, changes §6).** The title row holds "Run setup" (Start / Esc) and the way out, which replaces the hint under the roster: "B Menu" alone or with nobody in, "hold B Leave" with others. By mouse, a click beside Run setup closes it. Run setup drops its Main menu button at 1P. Once everyone is ready the seconds stand large over the roster, with what starts and the buttons for now and wait. The Controls sheet shows buttons as pictures. A column's weapon line shows only RB / E (LB / Q still opens it). A subject's highest won step is a diamond on its portrait ("N", "3") and a line in the column.
- **The nudge timer (2026-12-30, user: the countdown "needs a bit more visibility"; proposed).** The player everyone waits for gets the seconds and a bar in their own banner, not only in the shared strip.
- **Text is drawn at window size (2026-12-30, user: "a bit blurry").** The 1280 x 800 layout is scaled, the letters aren't: `Ui.TextPx` asks for glyphs at the final size and snaps the baseline to a pixel.
