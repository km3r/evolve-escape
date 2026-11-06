# UI / UX

Status: Proposed · Owner: ui-ux-designer · Last updated: 2026-11-06

Covers the in-wave HUD, the between-wave **break** (picks, shop, loadout crafting, ready; trades and vote later), devices and accessibility for 1–4 players on one shared screen. Per-screen specs split out into `docs/design/ui/` once a screen is Approved. Numbers here are intent and ranges; tunable values live in data (`registries/`, run definitions).

## 1. Global rules
| Rule | Value |
|---|---|
| **Safe zone** | in-wave HUD inside a **5%** inset (TV overscan). Break screens: backgrounds may bleed to the edge, text and focusable content stay inside a **3%** inset (38 × 24 px at 1280×800) (proposal). Setting *Screen margin* 0–5% moves both |
| **Text sizes** (% of screen height; px at 800p · 1080p) | min **2.8%** (22 · 30) · body 3.0–3.3% (24–26 · 32–36) · card name 3.3% (26 · 36) · numbers/headings 3.75% (30 · 40) · titles 4.5% (36 · 49). Nothing below min, at any player count |
| **Icon sizes** | in-wave 4.5% (36 px @800p) · break card details 3.3% (26 px) |
| **Test targets** | 1280×800 (Deck, binding case), 1280×720, 1920×1080, at 2.5 m from a 50" TV; text scale 100/125/150% |
| **No color alone** | every color-coded thing also has a shape, glyph or text |
| **Input hints** | glyphs match each player's own device (Xbox, PlayStation, Deck, KBM) in that player's panel |
| **Sim is the source** | every preview (stat deltas, DPS estimate, fuse result, fee/refund, "can buy?") is a sim-core query, never UI math (§9) |
| **Losses are never hidden** | a ▼ change or "you lose" line is always in the compact view, never behind "+n more" |

## 2. Identity and palette (art-director's style guide owns final hex values)
Shape families never overlap: **players = solid geometric shapes**, **elements = pictograms**, **reactions = pictograms with a frame**, **weapon mode = badge**.

### Players (color + shape, always both)
| Slot | Shape | Color (style guide §5 = build `WorldView.PlayerColors`) | Where it shows |
|---|---|---|---|
| P1 | ● circle | blue `#4A90FF` | ground ring + shape marker, corner panel frame, break panel frame, cursor/reticle, vote marker, damage-number outline, owned pickups, revive marker, thin projectile trail |
| P2 | ▲ triangle | amber `#FFB020` | same |
| P3 | ■ square | mint `#3FE0A0` | same |
| P4 | ◆ diamond | violet `#B070FF` | same |
- **2026-11-06:** adopted the art/build set; it replaces this doc's earlier Okabe-Ito proposal (one set in docs and build). **TBD (art + ui):** protan/deutan/tritan + greyscale check. Watch: amber P2 vs pickup gold `#FFC83D` (so currency in panels is a **white number + coin glyph**, never gold text), mint P3 vs Toxic/Cryo cores. Shapes carry identity if hues collide.
- Player color only appears as **thin lines, outlines and frames**, never large fills (art: element = projectile core, owner = thin trail). Panel text is white/grey, not player-tinted.
- Duplicate characters are allowed; slot color + shape carries identity.
- Colorblind modes swap hues but **never the shapes**.

### Elements, statuses and reactions
Element glyphs and core colors: style guide §5 (Thermal flame · Cryo hex shard · Shock zigzag · Toxic droplets). Reactions use a glyph in a hex frame (Shatter cracked shard, Combust burst, Conduct chain link, Thermal shock split shield, Overload pulse rings, Frostbite jagged droplet).
- **Fill vs native element** (break only): native = solid glyph; filled (from a mutation, `progression.md` §3.3) = glyph in a **dashed circle**; focus shows the source ("Cryo · from Coolant Serum"). A replace that removes a fill is visible before it happens (§5.5).
- **Status icons over enemies:** regular enemies none (shader states, art §10); elites/bosses/Hunt targets a pip row (max 4 + non-element statuses such as Brittle, §10). Setting *Status icons*: Elites only (default) / All / Off.

### Weapon mode badge (top-left of every weapon card and tile)
| Mode | Badge | Card corners |
|---|---|---|
| `mode:auto` | ⟳ "AUTO" | rounded |
| `mode:aimed` | ⌖ "AIMED" | notched |
| `mode:hybrid` | ⟳│⌖ "HYBRID" | rounded top, notched bottom |
| `tier:evolved` | adds a double frame + "EVOLVED" | — |

Hybrid help line: "Fires on its own; aim it for its hand part. Counts as auto and aimed for mutations, at half strength."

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
| Build peek (proposal, Q list) | hold **View** | hold Tab |
| Revive | stand on the marker, no button | same |
- Hints never show RB or A in combat. Interactables show "LB"/"E" in the player's color only while in range.
- Per-player options (Q-043): remap everything, hold/toggle for RT and LMB, deadzones, aim assist. One KBM player max (assumption).

## 4. In-wave HUD
**Priority:** (1) own HP, (2) what's about to hurt you (art), (3) aimed-weapon state at the character, (4) wave objective + timer, (5) currency, (6) team revive charges, (7) level-up pending badge.

```
+--------------------------------- 5% safe zone ----------------------------------+
| [● P1 Baseline]                [ WAVE 7 · HUNT · 0:42 ]               [P2 ▲ ...]|
| [HP ▓▓▓▓▓░░ 84  $120  ⇧2]      [ elite 0/1   ⚕ ×2   ]                           |
|                         ╭─ aimed arc ─╮                                         |
|                            (character)  ▌← character gauge (if any)             |
|                         ◯● ← identity ring = dash ring                          |
|                 [⚕▲]  ← revive marker of out player P2                          |
| [■ P3 ...]                                                          [◆ P4 ...] |
+---------------------------------------------------------------------------------+
```
- **Corner panel** (≤ 18% width × 9% height): shape + character, HP bar + number, currency, `⇧n` queued picks. Nothing else in waves at 2–4P. 1P uses only the top-left. Build text today is 20 px: raise to the 22 px minimum.
- **Top center:** wave number, type, timer/progress, team revive charges `⚕ ×n`; boss bar below it.

### Near-character widget budget: max 3
| # | Widget | Shows | Rule |
|---|---|---|---|
| 1 | **Identity + dash ring** | player color ring, shape marker in front; fills while dash cools | always |
| 2 | **Aimed arc** | one segment per aimed or hybrid weapon (max 4): ammo/cooldown/charge; **bright while aiming, hollow and dim in fallback** | only with an aimed or hybrid weapon |
| 3 | **Character gauge** | one character mechanic (Overclocked heat + warning notch) | only if the character has one |
- Low HP is a state of widget 1. Player statuses and buffs (Reactive Plating, Taunt aura) read from VFX (§10), not new widgets.

### Build-craft info during waves (M2)
Builds only change in the break, so waves show build state **once, at the wave intro**, then get out of the way.
| What | 1P | 2–4P | Where else |
|---|---|---|---|
| **Wave-intro recap** (3-s "WAVE n" intro) | toasts by the corner panel, max 2 per player, 2 s: "★ Neural 2 ON · aimed +15%", "✕ Myo 2 OFF", "⟳│⌖ Coilgun ready" | same, in each corner | — |
| Implant slots, strain counts + ★ | **build strip** under the corner panel: 4 slot icons (26 px, empty = outline) + strain chips "Neural 2★ Myo 1" at 60% opacity (1P corner budget 18% × 14%) | none | pause › Builds; build peek |
| Evolved weapons, hybrids | hybrid **hand part** = one aimed-arc segment (Coilgun charge, Baton slam cooldown, Beacon flare cooldown); auto part has no HUD | same | art cues §10 |
| Element fills | none (projectile cores show elements, art §6) | none | break loadout tiles (§2) |
| Set-bonus triggers (Myo 3 shockwave, Cryo 3 Brittle) | world VFX only (§10) | same | — |
| **Build peek** (proposal) | hold View / Tab: the corner panel grows into a build card (≤ 25% × 25% of screen, in its own corner): weapons with tier + element, implants by slot, strains ★ with next set text; release closes; no pause | same, per player, only their corner | — |
| **Pause › Builds** | full sheet: weapons, implants, strains + set texts, items, all stats | one page per player (halves/quadrants), each player scrolls their own with RS | — |
- Setting *Build strip*: Auto (1P on, 2P+ off) / On / Off (global).

### Revive (M5; Q-055, Q-038, Q-054)
| State | Shows |
|---|---|
| Player out (2P+) | corner panel grey "OUT · spectating"; **revive marker** (shape, color, ⚕) with a dashed ring = revive radius |
| Teammate in the ring | channel ring fills (~2 s), reviver shape ticks; one segment per reviver |
| Revive done | `⚕` flies from the counter to the marker |
| 0 charges | marker ⚕ crossed out, "Back at wave end" |
| Solo second wind | `⚕` icon by the HP bar; at 0 HP a countdown ring + slow desaturate (no flash), "SECOND WIND" |

### Damage numbers
Off / **Own only** (own near zone, radius ≈ 25% of screen height) / All / Merged (one total per enemy per 0.5 s). Defaults 1–2P All, 3–4P Own only. DoT ticks merge; cap ~40 on screen; crits and reactions first.

## 5. The break (M2 build-craft screens)
### 5.1 Flow
```
wave ends ─► "WAVE CLEAR" ~1.5 s ─► panels slide in (0.3 s); arena frozen behind, dimmed
          ─► each player, at their own pace, in their own panel: PICKS · SHOP · LOADOUT · READY
          ─► all ready ─► (choice-point vote, M3) ─► "WAVE n" intro 3 s + build recap ─► wave
```
- **Arena behind:** frozen by the sim; rendered at ~30% brightness, desaturated (no blur: iGPU). Corner HUD hidden (panel headers replace it). Panels are 92% opaque, so the arena only shows at gaps.
- Picks come first so the shop's previews include them. Picks can be left: they carry over (core-loop).
- Ready players **can keep acting** (G05): they stay ready; the header keeps "✔ READY".

### 5.2 Layouts by player count (1280×800; 1080p scales by height, extra 16:9 width widens cards, never adds cards)
| Players | Panels | Shared info | Panel content box |
|---|---|---|---|
| 1 | one full-screen panel: section body left (800 px), **build column** right (380 px: implants, strains, full stat sheet always visible) | in the header | 1204 × 752 |
| 2 | left / right **tall halves** | top strip, 36 px | 596 × 708 each |
| 3 | three quadrants (P1 TL, P2 TR, P3 BL); BR quadrant = shared: next wave, big ready list, nudge, team glance (each player's ★ sets + Evolved) (assumption) | BR quadrant | 596 × 352 |
| 4 | four quadrants | **center strip**, 36 px | 596 × 352 each |

Shared info: next wave + type, who is ready (shapes with ✔ / …), nudge countdown, hard-cap timer if on, revive charges (M5), "choice point next" (M3).

**One section model at every player count** (a player learns it once); bigger panels show more of it at once, not a different structure. Prices and values in the wireframes are illustrative (data decides).

**1P** (SHOP focused)
```
+-- ● P1 Baseline · Lv 6 ▓▓░ · ◎ 86 ---------------- next: WAVE 3/3 SURVIVE · ☐ READY --+
| LB  PICKS ✓ · [SHOP] · LOADOUT ⛓1 · READY  RB    | BUILD                               |
| ┌⟳ AUTO   ┐┌⌖ AIMED ✱┐┌ ITEM     ┐┌ ITEM   🔒┐   | H Targeting Eye   Neural            |
| │Security ││Cryo     ││Recipe    ││Ballistics│   | A Hydra Gland     Neural            |
| │SMG   T1 ││Grenade T1│Scanner   ││Chip      │   | T —   L Spring Tendons  Myo         |
| │$23 twin ││$23  ⛓   ││$42 perm. ││$24       │   | Neural 2★ aimed +15% while aiming   |
| └─────────┘└─────────┘└──────────┘└──────────┘   | Myo 1 → 2: +4 armor                 |
| [ ↻ Reroll $4 · then $6 ]                        | SURVIVAL Max HP 100 · Armor 0 …     |
| Security SMG T1 · auto · stream 6/s · firearm    | OFFENSE  Damage 0% · Firearm 10% …  |
| Twin: you own SMG T1 → combine to T2 (free)      | UTILITY  Move 0% · Luck 0 …         |
| ≈ 33 DPS with your stats (est.) · ★ 2 apply      | TEAM     Support 0% · Threat 0      |
| [⌖Railgun T2][⟳Tesla Coil T2 ϟ][⟳SMG T1][ — ]    |                     RS scroll       |
| Ⓐ Buy   Ⓧ Lock   Ⓨ All stats   LB/RB Section   hold Ⓧ on a weapon: Sell               |
+----------------------------------------------------------------------------------------+
```
**2P** (P1 ready and still crafting, G05; P2 in the implant confirm with the nudge at 0)
```
+== next WAVE 3/3 SURVIVE ·  ● ✔  ▲ …  · waiting on ▲ P2 =================================+
+-- ● P1 Baseline ◎86 Lv6 ✔ READY ------+ +-- ▲ P2 Bulwark ◎54 Lv6 ☐ ------------------+
| PICKS · SHOP · [LOADOUT ⛓1] · READY ✔ | | everyone else is ready and waiting on you  |
| FUSE Railgun T2 + Tesla Coil T2       | | [PICKS ⇧1] · SHOP · LOADOUT · READY        |
|  → ⟳│⌖ HYBRID · COILGUN · EVOLVED     | | REPLACE HEAD IMPLANT?                      |
|  hand: charged beam, pierce 6         | |  Taunt Gland → Synapse Relay (Volt)        |
|  idle: arc to nearest (≤ 7 m)         | |  You lose: Taunt Gland · Myo 2 → 1         |
|  ≈ 1.4× Railgun T2 by hand (est.)     | |   Myo 2-set OFF: +4 armor.                 |
|  Weapons 3/4 → 2/4                    | |  You gain: Volt 0 → 1                      |
|  Fee $46 · refund $0 · ◎86 → ◎40      | |  Armor 6 → 2 ▼−4 · Chain jumps 0 → 1 ▲+1   |
| [⌖Rail T2][⟳Tesla T2ϟ][⟳SMG T1][ — ]  | | [⟳Bone Saw T2][⟳Prod T1ϟ][ — ][ — ]        |
| H Eye A Hydra T — L Spring · Neural2★ | | H Taunt T Plating · Myo 2★                 |
| hold Ⓐ Fuse   Ⓑ Back                  | | hold Ⓐ Replace   Ⓑ Keep Taunt Gland        |
+---------------------------------------+ +--------------------------------------------+
```
**4P** (two of four quadrants + the center strip)
```
+- ● P1 Baseline ◎86 Lv6 ⌖2⟳2⟳1· ✔ ----+ +- ◆ P4 Overclocked ◎25 Lv5 ⟳1⌖2⟳1⟳2 ☐ -+
| PICKS · [SHOP] · LOADOUT⛓ · READY ✔   | | everyone else is ready and waiting on you|
| [⟳SMG   ][⌖Cryo   ][ITEM   ][ITEM 🔒] | | PICKS · [SHOP] · LOADOUT · READY         |
| [T1 $23 ][Gren T1 ][Scanner][Ballist]| | [⟳Tesla ][⌖Flare ][ITEM    ][⟳SMG   ]   |
| [twin   ][$23  ⛓  ][$42    ][$24    ]| | [T1 ⊘FULL][T1 ⊘FULL][Lockbox⊘$23][→T2]|
| [↻ $4]  SMG T1 · twin → combine to T2 | | [↻ $4]  Loadout full · sell first        |
| Ⓐ Buy  Ⓧ Lock  Ⓨ Stats  LB/RB         | | Ⓐ Buy  Ⓧ Lock  Ⓨ Stats  LB/RB            |
+== next WAVE 3/3 SURVIVE · ● ✔  ▲ ✔  ■ ✔  ◆ … · waiting on ◆ P4 ==========================+
```

### 5.3 Panel anatomy and focus
| Part | Content | Rule |
|---|---|---|
| **Header** (fixed) | shape + "P1" + character · `◎ 86` (◎ = coin glyph, white; written `$` in this doc) · Lv + XP bar · **ready chip** (☐ not ready / ✔ READY) · at 4P: mini loadout (4 mode icons + tier digit) | never scrolls; the 2P+ nudge banner sits under it |
| **Section strip** | `LB  PICKS ⇧1 · SHOP · LOADOUT ⛓1 · READY  RB` | badges: ⇧n picks waiting (✓ none), ⛓n crafts possible now, ✔ ready |
| **Section body** | the section's rows (below) | d-pad grid |
| **Detail lines** | focused item: name + behaviour, compact preview, compare/ribbon | 1P 7 lines · 2P 5 · 4P 3 |
| **Build strip** (1P column, 2P bottom) | weapon tiles, implants H/A/T/L, strain chips | 4P: header minis only; Y shows all |
| **Hint bar** | device glyphs for the focused thing | ≤ 4 actions at 4P |

**Focus rules**
- **LB/RB** = previous/next section, **no wrap**: RB always ends on READY, so "RB RB RB A" readies from anywhere.
- **D-pad / LS** moves inside a section on a grid of rows (cards row → button row → tiles row); no wrap; LS repeats after 0.35 s hold (≈ 8/s).
- **Opening focus:** PICKS card 1 if a pick waits, else SHOP card 1. After the last pick resolves, focus moves to SHOP card 1 (0.3 s slide).
- **Focus memory** per section per player, for the break; reset at the next break.
- **Bought / gone:** the card leaves a non-focusable "SOLD" ghost (positions stay stable); focus moves right, else left, else to the Reroll button.
- **Empty sections stay** (stable tab positions): PICKS "No picks waiting", LOADOUT "No combines or fusions yet" + hints.
- **KBM:** cursor confined to the player's panel; hover = focus, click = confirm, right-click = Alt, wheel = scroll; keys as in §7.

### 5.4 PICKS
3 cards + a **Reroll** button below them (separate stat / mutation counters: "↻ Reroll $2 · then $3").
| Card | Shows (priority order) |
|---|---|
| **Stat** | value + stat ("+8% Attack speed") · tier as roman + pips (I ▮, II ▮▮, III ▮▮▮; not color) · before → after on the card ("0% → 8%") |
| **Serum** | badge "SERUM" (flask) · name · strain chip · **set progress** "Myo 1→2 ★" (★ = this pick completes a set; the set text shows in detail) · card text (detail at 4P) · **trade-off line** prefixed ▼ ("▼ Firearms −8% damage") · "Baseline only" chip for exclusives |
| **Implant** | badge "IMPLANT · ARMS" (body-slot icon) · same as serum · free slot: "→ empty Arms slot" · full slot: **"⚠ replaces Hydra Gland"** |
- Header line of the section: "LEVEL 6 · MUTATION · 1 of 2 waiting". Implant strip + strain chips under the cards (1P/2P; 4P on Y).

### 5.5 Implant replace confirm (modal inside the panel)
A on a "replaces" card opens it; it covers the section body only.
```
REPLACE HEAD IMPLANT?
  Taunt Gland (Myo)  →  Synapse Relay (Volt)
  You lose:  Taunt Gland: Allies within 6 m take 10% less damage; you take 5% less.
             Myo 2 → 1 · Myo 2-set OFF: +4 armor.
  You gain:  Volt 0 → 1   (Volt 2-set at 2: your jolt chains jump to 1 more enemy.)
  Armor 6 → 2 ▼ −4 · Damage reduction 5% → 0% ▼ · Chain jumps 0 → 1 ▲ +1
  hold Ⓐ Replace          Ⓑ Keep Taunt Gland
```
- Lines appear only when they apply, in this order: implant lost (its card text), strain count + each set bonus lost (its data `description`), **fills removed** ("Security SMG loses Cryo (from …)"), **max HP** ("Max HP 120 → 100 · HP 112 → 100" clamp), summons lost, then gains, then stat deltas (losses first).
- Hold Ⓐ 0.5 s (ring fills around the glyph; release cancels). B returns to the cards with nothing changed.

### 5.6 SHOP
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
- **Compare without leaving the offer:** focusing a weapon card outlines the owned tile it combines with, fuses with or duplicates; the detail lines say "vs your Security SMG T1".
- **Sell is weapons only** (Q-079): items have no sell action.

### 5.7 LOADOUT (combine, fuse, sell)
Row 1: **weapon tiles** (one per slot: mode badge, short name, tier, element glyph native/filled, Evolved double frame; empty = "—"). Row 2+: **craft list**, sorted: possible now → blocked → hints.
| Entry | Text (example) | A |
|---|---|---|
| Combine | "COMBINE 2× Security SMG T1 → T2 · free" | opens preview |
| Fuse | "FUSE Railgun T2 + Tesla Coil T2 → Coilgun · fee $46 · refund $0" | opens preview |
| Blocked fuse | "… → Shatter Baton · needs T2+: Cattle Prod T1" | detail only |
| Short of fee | "fee $46 · you have $32 · the refund comes after the fee" (G07) | detail only |
| Hint (undiscovered) | "Security SMG: fuses with an auto tech weapon" | detail only |
| Hint (discovered / Recipe Scanner) | "Security SMG + Attack Drone → Gunship Drone" (+ "Scanner" chip when exact only this run) | detail only |
- Focusing an entry outlines both parent tiles. **Hold Ⓧ on a tile = sell** "+$9" (Evolved "as T3"); disabled on the last weapon ("you need at least one weapon").
- **Craft preview** (modal in the section body), then **hold Ⓐ** to confirm, Ⓑ back:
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
- **Result visibility:** owning both parents shows the full result even if undiscovered (proposal, Q list); unowned partners stay hints.

### 5.8 Previews (before → after)
| Offer | Compact (1P/2P ≤ 3 lines, 4P ≤ 2) | Status |
|---|---|---|
| Stat card, serum, implant, item | changed stats "Attack speed 10% → 25% ▲ +15%" + set line + fill line ("Coolant: Security SMG becomes Cryo") | built (Issue 14); add set/fill lines |
| Implant replace | §5.5 | built (text list) |
| Weapon offer | (1) behaviour: "auto · stream · 6/s · firearm" (2) "≈ 33 DPS with your stats (est.)" vs your best same-mode weapon (3) ribbon line: twin / fuses / ★ names | **not built** |
| Combine | tier multiplier, slot freed, sell value change | **not built** |
| Fusion | §5.7 preview | **not built** |
- Format: name, before → after, ▲/▼ + signed delta (never color alone); sorted by relative size, **losses always shown**; "+n more · Ⓨ all stats".
- **Ⓨ all stats:** 2P/3P/4P replace the section body with the full sheet (30 stats in four groups from the stat registry: Survival · Offense · Utility · Team; two columns; RS scrolls); rows changed by the focused offer show before → after. 1P: the build column already shows it; Ⓨ expands it over the section body. Ⓨ again or Ⓑ returns; focus kept.

### 5.9 READY, nudge and hard cap
- READY section = one big button + summary: "$86 unspent · 1 pick waiting (carries over) · 1 card locked". A readies (no extra modal: the warning is on the button).
- Ready: header chip "✔ READY", button "✔ READY · Ⓑ not ready". The player may keep shopping; actions don't un-ready (G05).

| Players | Rule |
|---|---|
| 1 | Ready only. No countdown, no nudge |
| 2–4 | When all but one are ready: the **last player's** header shows a banner "Everyone else is ready · 0:15" with a draining bar; the shared strip shows "waiting on ▲ P2 · 0:15". Ready players see only the strip. Duration: run data `breakNudgeSeconds` (20 s today; ui wants 20 s at 2P, 15 s at 3–4P, tune) |
| 2–4, at 0 | **Never forced** (Q-051, Q-082). Banner text: "everyone else is ready and waiting on you"; the panel frame pulses gently (opacity 60↔100%, 1 Hz, no flash; flash-reduction safe); soft chime every 10 s (audio) with the pulse as its visual cue. Strip: "waiting on ▲ P2" |
| any, hard cap on | Settings › Gameplay › Break time limit: Off (default) / 45 / 60 / 90 s. Timer in the strip from break start. At 0: queued picks auto-resolve (never an implant replace), pending trades cancel, everyone is readied |
- Later (not M2): a ready player's A on their READY button sends one "ping" pulse to the last player, once per break.

### 5.10 Readability per layout (800p)
| | 1P | 2P | 3P / 4P |
|---|---|---|---|
| Shop card | 170 × 230 | 137 × 200 | 137 × 128 |
| Pick card | 230 × 260 | 185 × 200 | 185 × 128 |
| Card text | name 26, body 24 | name 24, body 22 | name 22–24 (2 lines), no body (→ detail) |
| Detail lines | 7 | 5 | 3 |
| Tags | in detail | on Ⓨ | on Ⓨ |
| Loadout / implants / strains | bottom row + build column | build strip (short names) | header minis; Picks shows a strain line; full on Ⓨ |
| Hint bar | all actions | all actions | ≤ 4 actions |
| **150% text** | 3 cards visible, scroll | 2 cards visible, scroll | **focus layout**: one focused card at full width, "◀ 2/4 ▶" and 24 px neighbor stubs; detail 2 lines; character name → "P1" |
- At 125% names truncate to 2 lines with "…"; the full name is always in the detail line.

### 5.11 Edge cases
| Case | Behaviour |
|---|---|
| 4 players at once | independent cursors, sections and modals; nothing waits on another panel |
| Disconnect mid-break | pause overlay over everything; panels, nudge and hard cap freeze; **a running hold is cancelled, the modal stays open**, nothing auto-confirms (R13); on reconnect focus is where it was |
| Hotplug a new pad | no new panel (count locked); toast "Run in progress · join next run" (R18) |
| "Continue without Pn" | that panel shows "left", counts as ready |
| Player was out at wave end | back at 50% (+25%); break is normal |
| Ready player in a modal when the last player readies | the wave starts on that tick (G05): the modal closes without acting. TBD (systems): a ~2-s "launching" beat in the strip where Ⓑ un-ready cancels |
| Debug console open (R19) | Enter/keys never reach panels: built (`KeyboardSuppressed`). Residual: keys still held when the console closes must not count as a fresh press (prime the edge state on close) |
| Only 1 weapon | sell disabled with the reason |
| All 4 shop cards sold | "Sold out · ↻ Reroll $n" |

### 5.12 Later breaks (out of M2 scope; unchanged in intent)
- **Exchange trades (Q-044):** a TRADE section appears between LOADOUT and READY only at an Exchange. Handshake: initiator picks action → target → amount/weapon → preview (tax/fee) → Send; receiver accepts in their own panel (inbox ✉n on their TRADE tab); atomic. Gift currency, pool for a buy, pass a weapon (blocked if no free slot or the character can't equip). Max 3 incoming / 1 outgoing per player; pending requests expire at break end.
- **Team buys (Q-054, Q-065):** "TEAM BUY · $X split n ways" card; every other player accepts in their own panel; short players pay what they have, the rest split. 1P: a normal buy.
- **Choice-point vote (Q-024, Q-025):** full shared screen after everyone is ready; each player's shape marker moves between branch cards; A confirms, B un-confirms; ~10 s (2P+); majority of confirmed votes, ties random (1 s flicker), nobody voted → random among all, labelled.

## 6. Devices, join and disconnect (Q-053, Q-064)
- **Join:** press any button on title and character select; count locks at run start.
- **Disconnect (any time):** pause; "▲ P2's controller disconnected · reconnect it, or press A on any free controller to take over ▲ P2". All timers freeze. Resume: 3-s countdown in waves; vote +3 s. Option "continue without Pn" (Q-064).
- **Reassign mid-run:** Pause › Controllers. KBM counts as one device.
- **KBM cursor:** in waves the aim reticle; in break and character select confined to that player's panel.

## 7. Input map per state
**Break model (proposal, Q list): Confirm · Back · Alt · Detail · Section**, the same in every section.
| Role | Pad | KBM | Picks | Shop | Loadout | Ready |
|---|---|---|---|---|---|---|
| **Confirm** | A | Enter / click | pick (replace → modal) | buy · Reroll button | open craft preview | ready |
| **Hold Confirm** | hold A 0.5 s | hold Enter / LMB | in replace modal | — | in craft preview (combine, fuse) | — |
| **Back** | B | Backspace | close modal/sheet → else un-ready | same | same | un-ready |
| **Alt** | X (tap) | L / right-click | — | lock / unlock card | — | — |
| **Hold Alt** | hold X 0.5 s | hold L | — | sell focused weapon tile | sell focused weapon tile | — |
| **Detail** | Y | Tab | all stats | all stats | all stats | all stats |
| **Section** | LB / RB | Q / E | ← / → section, no wrap | | | |
| Move | d-pad / LS | arrows / WASD / mouse | grid | grid | grid | — |
| Scroll | RS | wheel | sheet / long text | | | |
| Pause | Start | Esc | shared pause | | | |
- Hold-to-confirm guards everything that destroys something you own: implant replace, combine, fuse, sell. Per player it can switch to **press twice**. A held RT/LMB from the wave is ignored until released.

| Other states | Pad | KBM |
|---|---|---|
| Wave | §3 | §3 |
| Out (spectating) | none | none |
| Vote | d-pad/LS marker · A confirm · B un-confirm | mouse/arrows · Enter · Backspace |
| Disconnect pause | A on a free pad = take over the slot | Enter = take over |

**What the build must change** (`BreakPanels.cs`, `BreakSections.cs`, `GodotInput.MenuNav`, `PlayerPanels.cs`):
1. Panel geometry per player count (§5.2) instead of four fixed 560×300 boxes.
2. Sections as tabs with LB/RB (Q/E); a 2D grid inside sections; cards instead of text lines; Reroll as a button row.
3. Sell moves from list entries to hold-X on weapon tiles; combine/fuse/replace need hold-A in a preview modal.
4. Back is layered (modal → sheet → un-ready).
5. Fuse entries show "fee $X · refund $Y" and blocked reasons inline (G07); reroll disabled "all cards locked" (G06, sim side too).
6. Header ready chip that persists while acting (G05); the nudge countdown only on the last player's panel + strip (today every panel shows it).
7. Weapon, combine and fusion previews (Issue 14 remainder; needs §9 queries).
8. Corner-panel text 20 → 22 px; prime menu edges when the console closes (R19).

## 8. Accessibility
- Colorblind modes (global): deuteranopia, protanopia, tritanopia; shapes, glyphs and ▲▼ never change. Greyscale check on every screen.
- Per player (Q-043): remapping, hold/toggle for any held input (RT, LMB, hold-to-confirm → press twice), deadzones, aim assist.
- Global: screen shake, flash reduction (nudge pulse, second wind, reaction pops), text scale 100/125/150% (§5.10), damage numbers, status icons, build strip, player VFX opacity.
- Visual cues for audio: nudge chime → frame pulse; set ON/OFF recap toasts carry their own text; teammate out → corner panel flash + marker pulse; boss stingers → art telegraphs. Subtitles for boss intros.

## 9. Sim-core needs (tech-architect)
Built: `PreviewStats`, `OfferModifiers`, `ReplaceLosses`, `BuyCombinesInto`, `RecipeFor`, `FusionFee`, `SellValue`, `RecipeHints`.
Needed: `PreviewWeapon(player, offer)` → behaviour summary + **DPS estimate** (single target, sustained, by hand vs idle; model owned by balance-analyst, labelled "est.") · `PreviewCombine(player, slot)` → tier multiplier, sell change · `PreviewFuse(player, a, b)` → result, tags kept/dropped, fills dropped, fee, **refund**, net currency, which held mutations apply (full/half/none), requirement failures · `CanReroll` → "all cards locked" (G06) · replace losses as structured lines (implant, sets, fills, max HP, summons) so the UI can order them.

## 10. Visual cues for M2 mechanics (asks to art-director)
Filed as a 2026-11-06 Review note in `docs/art/style-guide.md`: Taunt Gland aura, Targeting Eye focus, Brittle, Frost Treads and Rot Grinder patches, Shard Spine shards, and which part of a two-part hybrid (Coilgun, Shatter Baton, Cryoflare Beacon) is firing. UI side: the hybrid hand part owns the aimed-arc segment (§4); Brittle gets a pip on elites/bosses; nothing else adds HUD.

## Open / TBD
- Colorblind check of the adopted player colors (art + ui); amber vs pickup gold.
- DPS-estimate model for weapon/fusion previews (balance-analyst).
- Launch beat after the last ready (systems; §5.11).
- Nudge duration per player count (data has one value).
- Validate sizes on a TV at 2.5 m and on the Deck; real slot range per character (systems).

## Review notes

### 2026-11-03 whole-design review: **Revise** (full report: `docs/reviews/2026-11-03-whole-design.md`)
- Between-wave flow (Q-051), Exchange handshake, palette overload, 15+ stats in a quadrant, previews via sim, hybrid badge, recipe highlight, implant-replace losses, widget cap, cursor confinement, vote without votes, disconnects.
- **Revision 2026-11-03:** resolved all of the above in draft; still open then: final palette (art), slot range and short-share team buys (systems), revive channel details (combat), on-device size tests.

### 2026-11-06 qa-lead (M2 QA plan, `docs/qa/test-plans/m2-build-craft.md`)
- Weapon, combine and fusion offers still have no preview (Issue 14 "not yet"); the fuse entry should show fee and refund (G07).
- If actions after ready stay allowed (G05), the panel should show "ready" while the player keeps shopping.
- Check: with the debug console open, Enter must not also confirm the highlighted break entry (matrix R19).

### 2026-11-06 ui-ux-designer (M2 build-craft UI pass) → Proposed
- **Break rewritten (§5):** one section model at every player count (PICKS · SHOP · LOADOUT · READY, LB/RB, no wrap), layouts per count with sizes, card anatomy, implant replace confirm, shop states (twin combine Q-082, full, can't afford, locked, all-locked G06), LOADOUT craft list with fee/refund (G07), previews incl. the unbuilt weapon/combine/fusion ones, nudge never forces (Q-051/Q-082) with the 0-state text, ready players keep acting (G05), 150% focus layout, edge cases incl. R19 and R13.
- **Button map (§7)** resolved toward the build: A/B/X/Y = Confirm/Back/Alt/Detail + LB/RB sections; sell = hold X on a weapon; item sell removed (Q-079); old X-reroll / Y-lock / hold-RT-ready dropped. Build change list in §7.
- **Player colors (§2):** adopted the art/build set; colorblind check TBD.
- **Waves (§4):** wave-intro build recap, 1P build strip, hybrid hand part on the aimed arc, build peek (proposal), Pause › Builds.
- **Art asks (§10)** filed in `docs/art/style-guide.md` Review notes.
- Major choices sent to game-director for `open-questions.md`: break button map + Ready input, one section model vs stacked list, fusion result visibility before discovery, in-wave build peek.
