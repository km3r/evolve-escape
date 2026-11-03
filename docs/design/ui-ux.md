# UI / UX

Status: Draft · Owner: ui-ux-designer · Last updated: 2026-11-02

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
- A player who is out has their panel greyed out, with "back next shop" (Q-011).

## Shop (draft concept)
- The screen splits into one panel per player (2P: halves, 3–4P: quadrants), and everyone shops at once.
- Each offer card shows: name, the `auto`/`aimed` badge, tags, price, a stat delta preview, and a synergy hint ("+2 fire you own").
- Ready-up per player; an optional countdown starts when all but one are ready.
- Selling, locking and rerolling are one button each, with no nested menus.

## Join and character select
Press any button to join, choose a character within your own panel, and ready up. Controllers can be reassigned from pause.

## Accessibility baseline
See the `ui-ux-designer` agent prompt: colorblind modes, remapping, hold/toggle, shake and flash reduction, text scaling, visual cues for audio.

## Open / TBD
- The shop must support 4 players at once (Q-003, decided), including mutation picks and fusion previews (`progression.md`).
- Recipe hints: how to show "fuses with a `blade` weapon" on a small card.
- Minimum text size for TV distance (test at 720p and on Steam Deck).
- Damage number defaults.

## Review notes
