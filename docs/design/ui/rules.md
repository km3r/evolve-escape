# UI rules, on one page

Status: Proposed · Owner: ui-ux-designer · Last updated: 2027-01-01

What every screen follows today. Where an older doc disagrees, this page is right. Why each rule exists: `docs/reviews/2027-01-01-ui-ux-review.md`. Sizes, colours and parts: `design-system.md`.

## 1. Before you draw
- One question per screen. Each fact once per screen.
- A picture or icon first, then a number, then words. Words only where a player would otherwise guess.
- One box explains the thing you're on. Nothing else has sentences.
- In a fight: no sentences at all, except a wave's goal while it starts.

## 2. Names
| Say | For | Never |
|---|---|---|
| **money**, or ◎ with a number | what enemies drop and the shop takes | currency, coins |
| **BUILD** | the break's tab | loadout |
| **FULL BUILD** | the page with everything you have | my build, build sheet, breakdown |
| **Details** | the button that explains what you're on | info, more, about this |
| **T1–T4**, **E** for evolved (E2) | a weapon's tier | TIER 1, squares |
| **prize** | what winning a voted wave gives | reward (in the game's text) |

`SymbolFontTests` fails on the first four rows' retired words.

## 3. Symbols
One thing has one symbol, on every screen. In text, type the character; it is drawn from our own icon.

| Symbol | Means | Symbol | Means |
|---|---|---|---|
| ● ▲ ■ ◆ | players 1–4, **nothing else** | ◎ | money (always the gold shard) |
| ⬆ ⬇ | a stat goes up or down | ⇧ | level-up, a pick waits |
| person with arrow | revive | ♛ | boss |
| ⛓ | combine or fuse | ⬢ | evolved |
| ★ | a strain's set bonus | ✓ ✗ | done, failed |
| ↻ | reroll | ⊘ | can't |

Wave types: ⧗ survive · tally marks purge · ☠ hunt · ⬡ hold · ▦ lockdown · ⇥ escape · ⤒ ascend.

**A new symbol:** add the SVG and its `symbols` entry in `presentation/glyphs.json`, then run `uv run game/tools/symbol-font.py` and commit the font. A test fails if the font is out of date, or if any text uses a character our fonts don't have.

## 4. Numbers
| What | Write |
|---|---|
| A change | `⬆ Armor 0 → 4`: arrow, name, before, after |
| A goal | count **up** to done: `0 / 4 vents shut` |
| A price | ◎ then the number; the number stays white |
| A stat that only changes sometimes | `varies`; the detail says when |
| Time | `0:42`; under ten seconds of effect, `4 s` |

## 5. Buttons
- Hints always run A, B, X, Y, move, LB / RB, View, Start. `Ui.Hints` sorts them.
- A does what the box says ("Equip on legs"). It is never labelled "Do it".
- Don't teach a button nothing reads.

## 6. Colour
- White frame: where you are, or what feeds the thing you're on. Player colours: that player. Gold: money, and the full-bonus mark on the time bar. Red: danger and failing.
- Colour never says anything alone; a shape, sign or word says it too.
- Boxes in a fight are 78% dark, so text reads over pale walls.

## 7. The time bar
White fills as time runs · gold mark: the full bonus ends · red stripes: no bonus, more enemies · red end: the wave fails.

## Open
- The menus' look: Q-265.
- Words still live in code and data files, not in one string table (`design-system.md` §5). The tests above check them where they are.
