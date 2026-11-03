# UI / UX

Status: Draft · Owner: ui-ux-designer · Last updated: 2026-11-03

## Player identity
Each player slot has a color and a shape marker (P1 ●, P2 ▲, P3 ■, P4 ◆, as placeholders), used on the character ring, the HUD panel, damage numbers, cursors in menus, and owned pickups. Colorblind-safe set TBD with art-director.

## In-wave HUD (draft)
```
+--[P1 ● HP ▓▓▓░ $120]------------[WAVE 7  0:42]------------[P2 ▲ HP ▓▓░░ $95]--+
|                                                                               |
|                         (clean play area, safe zone)                         |
|                                                                               |
+--[P3 ■ HP ▓▓▓▓ $60]---------------------------------------------[P4 ◆ ...]----+
```
- Each corner panel shows only HP, currency and a level-up indicator.
- Aimed-weapon state (charge, cooldown) sits *at the character* as a small arc.
- A player who is out has their panel greyed out, and a **revive marker** shows where they went down. A teammate standing on it sees a channel ring. The team's **revive charges** are shown once at the top (Q-011, Q-038).
- **Dash cooldown** is a small ring at the character, not in the corner.
- **Wave objective** (type, progress, timer or soft limit) sits at the top center next to the wave number.

## Shop (draft concept)
- The screen splits into one panel per player (2P: halves, 3–4P: quadrants), and everyone shops at once.
- Each offer card shows: name, the `auto`/`aimed` badge, tags, price, a stat delta preview, and a synergy hint ("+2 fire you own").
- Ready-up per player; an optional countdown starts when all but one are ready.
- Selling, locking and rerolling are one button each, with no nested menus.
- **Exchange** (branch reward): the normal shop plus a trade panel for gifting currency, pooling for a buy and passing weapons, each showing its tax or fee before confirming.

## Choice-point vote (new)
Between waves at a choice point: 2–3 branch cards (wave type icon + reward), each player's marker moves between them, a ~10 s timer, majority wins and ties are random (Q-025). Must be readable from the couch at a glance.

## Join and character select
Press any button to join, choose a character within your own panel, and ready up. Controllers can be reassigned from pause.

## Accessibility baseline
See the `ui-ux-designer` agent prompt: colorblind modes, remapping, hold/toggle, shake and flash reduction, text scaling, visual cues for audio.

**Who sets what (decided, Q-043):** input settings (aim-assist strength, remapping, hold/toggle, stick deadzones) are per player; visual settings (shake, flashes, colorblind mode, text size, damage numbers) are global, since it's one shared screen.

## Open / TBD
- The shop must support 4 players at once (Q-003, decided), including fusion previews and recipe hints (`progression.md`).
- Level-up screens: a stat pick (odd levels) or a mutation pick (even levels; serums and implants), with the 4 implant body slots shown and a confirm step before replacing one.
- Recipe hints: how to show "fuses with a `blade` weapon" on a small card.
- Minimum text size for TV distance (test at 720p and on Steam Deck).
- Damage number defaults.

## Review notes

### 2026-11-03 whole-design review: **Revise** (full report: `docs/reviews/2026-11-03-whole-design.md`)
- Between-wave flow (Q-051): queue picks inside each player's shop panel; slow-player nudge. Shop countdown breaks at 1P.
- Exchange trade handshake across quadrants. Palette overload: shape coding for elements and status icons on 100+ enemies (with art).
- 15+ stats won't fit a 720p quadrant: stat-detail toggle; previews need a sim-core API.
- `hybrid` badge; highlight recipe-completing offers; implant-replace confirm shows a lost set bonus; damage numbers "own only" at 3–4P.
- Near-character widget cap; mouse cursor confined to its quadrant; vote when nobody votes; disconnect during a vote or trade.
