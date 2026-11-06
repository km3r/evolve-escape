# UI / UX

Status: Draft · Owner: ui-ux-designer · Last updated: 2026-11-03

Covers the in-wave HUD, the between-wave flow (picks, shop, trades, ready, vote), devices and accessibility for 1–4 players on one shared screen. Per-screen specs will split out into `docs/design/ui/` once a screen leaves Draft.

## 1. Global rules
| Rule | Value |
|---|---|
| **Safe zone** | all HUD inside a 5% inset on every edge (proposal; TV overscan). Play area = everything inside the four corner panels |
| **Min text** | 2.8% of screen height (20 px @720p, 22 px @800p Deck, 30 px @1080p) (proposal). Body 3.3%, headings 4.5% |
| **Min icon** | 4.5% of screen height (32 px @720p) for anything you must read in play; 3.3% for card details in the shop |
| **Test targets** | 1280×720, 1280×800 (Deck / Windows handheld), 1920×1080, at 2.5 m from a 50" TV; text scale 100/125/150% |
| **No color alone** | every color-coded thing also has a shape, glyph or text |
| **Input hints** | glyphs match each player's own device (Xbox, PlayStation, Deck, KBM) in that player's panel |
| **Sim is the source** | every preview (stat deltas, fuse result, trade tax, "can receive?") is a sim-core query, never UI math (§9) |

## 2. Identity and palette (coordinate with art-director; their style guide owns final hex values)
Shape families never overlap: **players = solid geometric shapes**, **elements = pictograms**, **reactions = pictograms with a frame**, **weapon mode = badge**.

### Players (color + shape, always both)
| Slot | Shape | Color (proposal, Okabe-Ito based) | Where it shows |
|---|---|---|---|
| P1 | ● circle | sky blue `#56B4E9` | ground ring, shape marker on the ring, corner panel frame, shop panel frame, cursor/reticle, vote marker, damage-number outline, owned pickups, revive marker, thin projectile trail |
| P2 | ▲ triangle | orange `#E69F00` | same |
| P3 | ■ square | reddish purple `#CC79A7` | same |
| P4 | ◆ diamond | yellow `#F0E442` | same |
- Player color only appears as **thin lines, outlines and frames**, never large fills, so it doesn't fight element colors (art's "element = projectile core, owner = thin trail").
- Duplicate characters are allowed; slot color + shape carries identity (owner call).
- Colorblind modes swap hues but **never the shapes**; test deuteranopia, protanopia, tritanopia and greyscale.

### Elements, statuses and reactions (proposal)
| Element | Glyph | Core color | Status on enemy |
|---|---|---|---|
| `element:thermal` | flame (teardrop, point up, flicker cut) | orange-red | burn |
| `element:cryo` | six-arm snowflake ✱ | ice cyan | chill → freeze (stack ticks) |
| `element:shock` | zigzag bolt | electric violet-white | jolt |
| `element:toxic` | three-bubble cluster | acid green | corrode |

| Reaction | Glyph (in a hex frame) |
|---|---|
| Shatter | cracked shard |
| Combust | eight-point burst |
| Conduct | chain link |
| Thermal shock | split shield |
| Overload | concentric pulse rings |
| Frostbite | jagged droplet |

**Status icons over enemies** (100+ enemies can't all carry icons):
- **Regular enemies:** no icons; status reads from body overlays by shape of motion (art: embers, frost crust, arcs, drips).
- **Elites, bosses, Hunt targets:** a pip row above the head, one pip per status slot (max 4, one per element), stack count as tick marks under the glyph.
- Reaction pops show the reaction glyph for ~0.4 s at the target (capped by the global VFX pool).
- Setting **Status icons:** Elites only (default) / All / Off (global).

### Weapon mode badge (top-left of every weapon card and inventory tile)
| Mode | Badge | Card corners |
|---|---|---|
| `mode:auto` | orbit-arrows ⟳ + "AUTO" | rounded |
| `mode:aimed` | crosshair ⌖ + "AIMED" | notched (cut) |
| `mode:hybrid` | split badge ⟳│⌖ + "HYBRID" | rounded top, notched bottom |
Hybrid tooltip: "Fires on its own; aim for its bonus. Counts as auto **and** aimed for mutations, at half strength each" (half strength is a proposal pending balance).

## 3. Controls and input hints
| Action | Pad (Q-055) | KBM (Q-056) |
|---|---|---|
| Move | left stick | WASD |
| Aim aimed weapons | right stick | mouse cursor |
| Focus / fire | **RT** (aimed weapons at full rate) | **LMB held** = aimed weapons fire at the cursor; released = auto fallback (same as an idle pad stick) |
| Dash | **LT** | Space |
| Interact | **LB** | E |
| Reserved | **RB** (no binding; no hint shown) | RMB |
| Pause | Start / Menu (any player) | Esc |
| Revive | stand on the marker, **no button** | same |
- Hints never show RB or A in combat. Interactables show an "LB" (or "E") glyph in the player's color only while that player is in range.
- Per-player options (Q-043): remap everything, hold/toggle for RT focus and LMB fire, stick deadzones, aim-assist strength.
- One KBM player max (assumption: one mouse per PC).

## 4. In-wave HUD
**Priority:** (1) own HP, (2) what's about to hurt you (art, not HUD), (3) aimed-weapon state at the character, (4) wave objective + timer, (5) currency, (6) team revive charges, (7) level-up pending badge.

```
+--------------------------------- 5% safe zone ----------------------------------+
| [● P1 Baseline]                [ WAVE 7 · HUNT · 0:42 ]               [P2 ▲ ...]|
| [HP ▓▓▓▓▓░░ 84  $120  ⇧2]      [ elite 0/1   ⚕ ×2   ]                           |
|                                                                                 |
|                         ╭─ aimed arc ─╮                                         |
|                            (character)  ▌← character gauge (if any)             |
|                         ◯● ← identity ring = dash ring                          |
|                                                                                 |
|                 [⚕▲]  ← revive marker of out player P2 (ring = revive radius)   |
| [■ P3 ...]                                                          [◆ P4 ...] |
+---------------------------------------------------------------------------------+
```
- **Corner panel** (≤18% width × 9% height, proposal): shape + character name, HP bar + number, currency, `⇧n` = n level-up picks queued. Nothing else during waves. 1P uses only the top-left corner.
- **Top center:** wave number, wave type, timer or progress (soft limit shown as a ring around the timer), team revive charges `⚕ ×n`. Boss bar sits below it during boss fights. Escape waves show the shapes of players who have **exited**.

### Near-character widget budget: max 3 (proposal)
| # | Widget | Shows | Rule |
|---|---|---|---|
| 1 | **Identity + dash ring** (ground, under feet) | player color ring, shape marker at the front; fills clockwise while dash cools, glints when ready; 2 ticks if 2 charges | always |
| 2 | **Aimed arc** (in aim direction) | ammo / cooldown / charge, one segment per aimed or hybrid weapon (max 4); **bright while aiming, hollow and dim in auto fallback** | only if the build has an aimed or hybrid weapon |
| 3 | **Character gauge** (thin bar beside the character) | one character mechanic, e.g. Overclocked heat with an overheat warning notch | only if the character has one |
- Nothing else attaches to the character. Low HP is a **state** of widget 1 (ring pulses + notched edge), not a new widget. Player statuses (burning, slowed) read from the character's VFX.

### Revive (Q-055, Q-038, Q-054)
| State | Shows |
|---|---|
| Player goes out (2P+) | corner panel greys out with "OUT · spectating"; a **revive marker** (their shape, their color, ⚕) stands where they went down, with a dashed ground ring = revive radius |
| Teammate stands in the ring | a **channel ring** fills around the marker (~2 s, core-loop), drawn with the reviver's shape ticks; with 2+ revivers, one segment each. Leaving the ring drains it (speed, decay and interrupts: combat-designer) |
| Revive completes | `⚕` flies from the top-center counter to the marker; counter ticks down |
| Team has 0 charges | marker shows ⚕ crossed out and "Back at wave end"; no ring drawn |
| **Solo (1P) second wind** | corner panel shows a `⚕` "second wind ready" icon by the HP bar. At 0 HP: a countdown ring at the character for the delay, slow desaturate vignette (no flash), then "SECOND WIND" and partial HP. No charge left = icon gone; 0 HP ends the run |

### Damage numbers
| Mode (global) | Meaning on a shared screen |
|---|---|
| Off | none |
| **Own only** | each player's numbers draw only within their own near zone (radius ≈ 25% of screen height around their character), where their eyes are. Far-off drone, beam and DoT hits stay silent |
| All | every number, owner-colored outline |
| Merged | one total per enemy per 0.5 s, owner = top contributor |
- **Defaults:** 1–2P **All**; 3–4P **Own only** (proposal). DoT ticks always merge. Global cap ~40 numbers on screen (tune); crits and reactions get priority.

## 5. Between-wave flow (Q-050, Q-051)
### Order
```
wave ends ─► "WAVE CLEAR" banner ~1.5 s (systems defines the wave-end order: currency pull-in, partial heal, returns)
          ─► each player, in their own panel, at their own pace:
               1. LEVEL-UP PICKS (queued, oldest first; skipped if none)
               2. SHOP: buy · sell · reroll · lock · fuse (incl. combine 2 copies) [+ TRADE tab at an Exchange]
               3. READY
          ─► all ready ─► CHOICE-POINT VOTE (only at choice points) ─► "WAVE 8 · HUNT" 3-s intro ─► wave
```
- Picks come first so the shop's previews include them. A queued pick can't be deferred (proposal).
- **Ready** is a toggle: B un-readies until the break ends. Readying with open picks isn't possible.
- **Break length target** ~30–45 s (Q-050); the UI's job is to make that achievable, not to enforce it.

### Panel layout by player count
| Players | Layout | Shared info |
|---|---|---|
| 1 | one centered panel at 1.4× scale; full stat sheet visible beside the shop | inside the panel |
| 2 | left / right halves | thin top strip |
| 3 | three quadrants; 4th quadrant = shared info | quadrant |
| 4 | four quadrants | thin center cross-strip |
Shared info: wave/biome, next wave or "choice point next" (branch cards peekable read-only), team revive charges, hard-cap timer if on, who is ready (shapes with ✔).

### Shop panel (quadrant at 720p = 640×360)
```
+-- ▲ P2 Bulwark ------------------------------- $142 · Lv 9 --- [SHOP] Trade --+
| ┌ ⌖ AIMED ┐ ┌ ⟳ AUTO   ┐ ┌ ITEM     ┐ ┌ ⟳│⌖ HYBRID┐                ✉1 LB   |
| │Railgun  │ │Tesla Coil│ │Cold Plate│ │Coilgun   │                          |
| │T2  $45  │ │T1 $30 ⛓  │ │$25  🔒   │ │T? evolved│                          |
| └─────────┘ └──────────┘ └──────────┘ └──────────┘                          |
| Railgun T2 · family:firearm · delivery:projectile · effect:pierce            |
|  vs your Railgun T1: Damage 12→18 · different tier, won't combine            |
|  Damage 18→24 ▲  Crit 5%→8% ▲  +2 more (⧉ all stats)                         |
|  ★ 3 of your mutations affect this · ⛓ fuses with your Tesla Coil → ???      |
| Weapons [⌖Rail T1][⟳SMG T2][⟳Saw T1][ — ]   Implants [H][A●][T][L●]         |
| A buy  X reroll $8  Y lock / hold Y sell  ⧉ stats  hold RT ready             |
+-------------------------------------------------------------------------------+
```
Card info, in priority order: mode badge → name → tier → price → element glyph → synergy/recipe ribbon → tags (on focus only).
- **Compare without leaving the offer:** focusing an offer highlights the owned weapon it combines with, fuses with or competes with in the inventory row, and the detail lines show "vs your …".
- **Compact before → after:** max 3 delta lines, sorted by size, ▲/▼ arrows plus sign (not color alone), "+N more".
- **Stat detail toggle** (⧉ View / Tab): the offer row is replaced by the full sheet (~15+ stats) in two columns by group (Survival · Offense · Utility · Team); rows changed by the focused offer show before → after; right stick scrolls when text scaling overflows. Toggle again to return; focus is kept.
- **Synergy hints:** "★ n of your mutations affect this" (tag match count), "+2 Thermal you own", strain progress on mutation cards ("Pyro 1→2 ★ set bonus").
- **Recipe highlight:** an offer that completes a recipe with an owned weapon gets a **⛓ FUSES** ribbon, and the owned partner pulses. Undiscovered: "fuses with your Tesla Coil → ???"; discovered: the Evolved weapon's name. Requirements show inline ("both T2+: Tesla Coil T1 ✗", fee). Hints for unowned partners use tag chips ("fuses with a `delivery:strike` weapon").
- **Fuse / combine:** A on an owned weapon → valid partners light up (others dim with reason) → A on a partner → preview (result, tags kept, fee) → hold A to confirm (irreversible). One mode, no nested menus.
- **Slots flex:** weapon row shows exactly the character's slot count (tiles shrink to min icon size up to 6; 7+ wraps to a second row; TBD: real slot range, systems). Implants are always 4 (Head, Arms, Torso, Legs).
- **Slots full:** buying a weapon that doesn't combine is blocked with "Sell or fuse first" (no auto-sell).

### Level-up picks (in the same panel, step 1)
```
+-- ● P1 Baseline ---------- LEVEL-UP 2 of 3 · MUTATION (Lv 8) ------- $88 ----+
| ┌ SERUM      ┐ ┌ SERUM      ┐ ┌ IMPLANT · Arms     ┐          X reroll $6    |
| │Adrenal     │ │Cryo Serum  │ │Hydra Gland         │                         |
| │strain:myo  │ │strain:cryo │ │strain:neural       │                         |
| │Myo 1→2 ★   │ │Cryo 1→2 ★  │ │⚠ replaces Cryo-Lattice                       |
| └────────────┘ └────────────┘ └────────────────────┘                         |
|  Attack speed 10%→25% ▲  Move speed 0%→5% ▲            ⧉ all stats            |
| Implants [H —][A Cryo-Lattice][T —][L Spring Tendons]   Strains Myo 1·Cryo 2  |
| A pick   X reroll   ⧉ stats                                                   |
+-------------------------------------------------------------------------------+
```
- Stat picks (odd levels) use the same frame with 3 stat cards.
- **Implant replace confirm** (modal inside the panel): old → new implant, **"You lose: Cryo 2-set (freezes last 30% longer)"**, "You gain: Neural 1→2", stat deltas, HP clamp note if max HP drops. Hold A to replace, B back.

### Exchange trades (Q-044; TRADE tab, Exchange only)
Handshake for every trade: **initiator picks action → target → amount/weapon → preview → Send · receiver accepts in their own panel · atomic** (nothing moves until everyone involved accepts).

| Action | Initiator sets | Preview before Send | Receiver sees | Blocked when (reason shown on the target chip) |
|---|---|---|---|---|
| Gift currency | target, amount (d-pad ±5, hold to speed up) | "You pay $20 · tax $4 · P3 gets $16" | "● P1 gifts you $16" | sender can't afford |
| Pool for a buy | started from an offer (LB "Pool"); contributors + shares (default: shortfall split evenly) | each share, its tax, total | "● P1 pools for Railgun T2: you pay $12 (tax $2)" | a contributor can't afford their share |
| Pass a weapon | target, owned weapon | "Fee $15 (you pay)" | "● P1 passes you Railgun T2" | **no free slot**; **character can't equip** (e.g. "Swarm Host can't use `family:firearm`"); sender can't afford fee |
- Incoming requests land in the receiver's **inbox** (✉n badge, LB to open; A accept, B decline). Max 3 incoming per player, 1 outgoing per player (proposal).
- If the receiver becomes ineligible after Send (filled their last slot), Accept stays disabled with the reason; they can sell, then accept.
- A pool auto-locks its offer while pending. Pending requests expire when the break ends (nothing moves).

### Team buys: revive charges (Q-054; any shop that sells them)
- Card shows "TEAM BUY · $X each (split n ways)". Any player presses A → a request goes to every other player's inbox → each accepts → bought once all accept (atomic). The initiator's B cancels.
- A player who can't afford their share sees "Need $N more" with Accept disabled; the initiator sees which shape is short. TBD (systems): uneven splits.
- 1P: a normal buy.

### Ready, nudge and hard cap
| Players | Rule |
|---|---|
| 1 | **Ready button only.** No nudge, no countdown |
| 2–4 | When all but one are ready, a **nudge countdown** (proposal: 20 s at 2P, 15 s at 3–4P; tune) shows on the last player's panel ("Team is ready · 0:15") and in the shared strip. At 0 it **does not** start the wave: the panel frame pulses gently and a soft chime repeats every 10 s (with a visual cue). Ready players may press Y once per break to "ping" (one more pulse) |
| any, **hard cap on** | Settings › Gameplay › Break time limit: **Off (default)** / 45 / 60 / 90 s (global, changeable from pause). Timer shows in the shared strip from the break's start. At 0: queued picks auto-resolve (the highlighted offer, but never one that replaces an implant: take the first non-replacing offer, else carry the pick to the next break); pending trades and team buys cancel; unspent currency and locks stay; everyone is readied |

### Choice-point vote (Q-024, Q-025)
```
+----------------------- CHOICE POINT · Containment · W2 → W3 ----------- 0:08 --+
|  ┌ HUNT ⌖ ──────────┐  ┌ PURGE ───────────┐  ┌ SURVIVE · fog ─────┐            |
|  │ [wave icon]      │  │ [wave icon]      │  │ [wave icon]        │            |
|  │ elite modifier ☠ │  │                  │  │                    │            |
|  │ REWARD: special  │  │ REWARD: +money   │  │ REWARD: Exchange   │            |
|  │ shop             │  │                  │  │                    │            |
|  │  ● ✔   ▲ ✔       │  │  ■ ✔             │  │                    │            |
|  └──────────────────┘  └──────────────────┘  └────────────────────┘            |
|  ◆ P4 hovering…        Majority of confirmed votes wins · ties random           |
+---------------------------------------------------------------------------------+
```
- Opens after **everyone is ready**; full shared screen. Card priority: wave type → reward → modifier/difficulty pips → votes.
- Each player's marker (shape + color) moves between cards; **A confirms, B un-confirms** until time runs out.
- Timer ~10 s (2P+). Ends early 1 s after every player has confirmed. 1P: no timer unless the hard cap is on.
- **Result:** majority of confirmed votes; tie → random among the tied (vote-tie RNG stream, shown as a 1 s flicker); **nobody confirmed → random among all branches**, labeled "No votes · random" (proposal).

## 6. Devices, join and disconnect (Q-053)
- *Decided (Q-064):* the disconnect pause offers **"continue without Pn"** (confirmed by the remaining players): that character stays out for the rest of the run and their panel shows "left".
- **Join:** press any button on the title and character-select screens. Each player picks a character in their own panel and readies. The player count **locks when the run starts**; a new pad pressed mid-run gets a toast "Run in progress · join next run".
- **Disconnect (any time: wave, break, vote, trade):** the game pauses. Overlay: "▲ P2's controller disconnected · reconnect it, or press A on any free controller to take over ▲ P2". All timers freeze (wave, nudge, hard cap, vote, pending trades). On resume: a 3-s countdown in waves; the vote gets +3 s.
- **Reassign mid-run:** Pause › Controllers lists each slot's device; press A on a device to claim a slot. KBM counts as one device.
- **KBM cursor:** in waves it is the aim reticle (player shape + color), confined to the game window. In shop and character select it is **confined to that player's panel**; on the vote screen it moves that player's marker between cards. Every screen is also fully navigable with keys (WASD/arrows, Enter, Esc) and with a d-pad.

## 7. Input map per state
| State | Pad | KBM |
|---|---|---|
| Wave | §3 | §3 |
| Out (spectating) | none (camera is shared) | none |
| Picks | d-pad/LS move · A pick · X reroll · ⧉ stats · Start pause | arrows/WASD or mouse · Enter/click · R · Tab · Esc |
| Shop | d-pad/LS move · A buy / select · X reroll · Y lock (offer) / hold Y sell (owned) · LB inbox · RB Shop↔Trade (Exchange) · ⧉ stats · RS scroll stats · hold RT ready · B back / un-ready | mouse or arrows · click/Enter · R · F / hold F · E · T · Tab · wheel · hold Space ready · Esc |
| Trade | same as Shop; d-pad ←/→ amount; A send | arrows / wheel amount; Enter |
| Confirm modals | hold A confirm · B back | hold Enter · Esc |
| Vote | d-pad/LS move marker · A confirm · B un-confirm | mouse/arrows · click/Enter · Esc |
| Disconnect pause | A on a free pad = take over slot | Enter = take over slot |
- Hold-to-confirm (0.5 s, tune) guards sell, fuse and implant replace; per player it can switch to **press twice**. A held RT/LMB from the wave must be released before it counts as "ready".

## 8. Accessibility
- Colorblind modes (global): deuteranopia, protanopia, tritanopia presets; shapes and glyphs never change. Every screen gets a greyscale check.
- Remapping, hold/toggle for any held input (RT focus, LMB fire, hold-to-confirm), deadzones, aim assist: **per player** (Q-043).
- Screen shake (off/low/full), flash reduction (second-wind and reaction pops respect it), text scale 100/125/150%, damage numbers, status icons: **global** (Q-043).
- At 150% text in 3–4P quadrants the shop switches to a **focus layout**: 2 cards visible, scroll for more.
- Visual cues for audio: nudge chime → frame pulse; teammate out → their corner panel flashes and the marker pulses; revive charge spent → counter animation; boss telegraph stingers → art's ground telegraphs. Subtitles for boss intros.

## 9. Sim-core needs (for tech-architect)
`PreviewOffer(player, offer)` and `PreviewPick(player, pick)` → stat deltas + strain/set changes + lost set bonus · `PreviewFuse(player, a, b)` → result (discovered or ???), tags, fee, requirement failures · `CanReceive(player, weapon)` → ok or reason · `TradeQuote(action, from, to, amount)` → tax/fee/net · shop, pick, trade, team-buy and vote actions as sim commands (replays cover breaks).

## Open / TBD
- Final hex values and element pictograms (art-director style guide).
- Real range of weapon slots per character (systems).
- Team-buy splits when a player is short (systems).
- Revive channel decay, multi-reviver speed, damage interrupts (combat).
- Validate text/icon minimums on a TV and the Windows handheld.

## Review notes

### 2026-11-03 whole-design review: **Revise** (full report: `docs/reviews/2026-11-03-whole-design.md`)
- Between-wave flow (Q-051): queue picks inside each player's shop panel; slow-player nudge. Shop countdown breaks at 1P.
- Exchange trade handshake across quadrants. Palette overload: shape coding for elements and status icons on 100+ enemies (with art).
- 15+ stats won't fit a 720p quadrant: stat-detail toggle; previews need a sim-core API.
- `hybrid` badge; highlight recipe-completing offers; implant-replace confirm shows a lost set bonus; damage numbers "own only" at 3–4P.
- Near-character widget cap; mouse cursor confined to its quadrant; vote when nobody votes; disconnect during a vote or trade.
- **Revision 2026-11-03:** resolved between-wave order + nudge/1P ready/hard cap, vote no-votes and disconnect rules, trade handshake + team-buy split, revive marker/charges/second wind, Q-055 layout and Q-056 KBM, palette/shape coding, mode badges incl. `hybrid`, recipe highlight, implant-replace confirm, stat-detail toggle, widget budget, damage-number defaults, flexible slots, unplug pause, sim preview API; still open: final palette (art), slot range and short-share team buys (systems), revive channel details (combat), on-device size tests.

### 2026-11-06 qa-lead (M2 QA plan, `docs/qa/test-plans/m2-build-craft.md`)
- Weapon, combine and fusion offers still have no preview (Issue 14 "not yet"); the M2 playtest will ask about it. The fuse entry should show fee and refund (G07).
- If actions after ready stay allowed (G05, `core-loop.md` notes), the panel should show "ready" while the player keeps shopping.
- Check: with the debug console open, Enter must not also confirm the highlighted break entry (matrix R19).
