# UI/UX review of every screen

Status: Proposed · Owner: ui-ux-designer · Last updated: 2027-01-01

Asked by the user: consistent design that is simple, informative and self-explanatory without being wordy, and follows the art style; design tweaks welcome.

**Verdict: the layouts are good; the language isn't consistent yet.** The break screens (shop, picks, BUILD) and character select already follow the principles: pictures first, one box that explains, few words. Most problems come from four causes: one thing drawn or named several ways, screens the newer tile design never reached, symbols that nothing explains, and text that describes an older build.

**Update, same day.** The user: "do it all but menu, propose some alternatives for the menu design (less cream, thats more just first biome look). also skip E3 (too wordy for mid round)". **Built:** every finding except E3, and proposals P1–P4. **Then P5:** the user picked B, tank glass, and it is built (Q-265). **Not built:** E3 (the user's choice). "Now" below is how it was before.

| Built differently from the text below | Why |
|---|---|
| No string table. Tests check the words where they are: retired words, symbols our fonts lack, player shapes used for anything else | The tests stop the drift now. Moving every string is a large change with nothing to see; worth doing when a second language is real |
| ⬆ ⬇ instead of ▲ ▼ for stat changes | ▲ is player 2 (B4) |
| Symbols are a small font built from our own icons (`game/tools/symbol-font.py`) | They work in any sentence, and can't fall back to the computer's fonts |
| C8: characters show in the Codex while locked, and everything else stays "???" | This narrows Q-200 for characters only |

**Method.** 1,012 screen states captured at 1280×800 and 100% text, none with a text-fit issue; about 30 of them, plus about 30 live captures (menu, select, all break tabs, vote, waves, a boss, results), looked at by eye. Causes checked in code. Rules used: `vision.md` pillars, `ui/mockups.md` "Simplify pass" (one question per screen, each fact once), `ui/design-system.md`, `art/style-guide.md`. "DEMO" and "GOD" in the pictures are test labels.

## What works (keep)
- **Shop and picks:** about 33 separate texts on the 1P shop, against a target of 35 and 75 before.
- **Character select:** face, role, weapon and rule in one look, for four players at once.
- **The unlock window** ("NORMAL UNLOCKED"): what is new, in three names and three sentences.
- **Player identity:** colour and shape together, everywhere.
- **The title scene:** the best use of the game's own art in the UI.

## Findings
Priority: **P1** = misleads or hides something · **P2** = breaks consistency or a rule we set · **P3** = polish. Size: S, M, L.

### A. Wrong or missing
| # | P | Finding | Fix | Size |
|---|---|---|---|---|
| A1 | P1 | **Item cards on 3–4P picks are blank**, including the first choice of every Easy to Hard run ([picture](2027-01-01-ui-ux-review/f1-empty-cards.jpg)). `BreakScreen.Picks.cs` draws a picture for implants and serums in a quarter panel, but has no case for items | Draw the item's own pictogram, as the shop does | S |
| A2 | P1 | **Controls teach a button that does nothing.** LB / E "Interact" is in Help and in select's Controls sheet; nothing in the game reads it | Remove the row until something uses it | S |
| A3 | P1 | **Help describes an older build.** "Trading isn't in this build yet" (it is) · "Weapon previews come in a later build" (they are in the shop) · strains "shown by coloured chip" (white ring) · "the pip next to Lv" (no Lv there) · "from your loadout" (the tab is BUILD) · only Biome 1's two bosses | Correct the text; build the boss page from data, as wave types already are | S |
| A4 | P1 | **18 of the 20 stats you can pick have no explanation.** "+0.15 Threat" says nothing; only Armor and Luck have words | One line per stat, in `stats.json`. See P3 | S |
| A5 | P2 | The wave-start banner covers the top players' heads for 3–4 s in co-op, while enemies arrive | Move it up, right under the objective | S |
| A6 | P2 | Developer wording reaches players: "The reference every other character is balanced against" (Codex), "Lost: outcome bonus · lost-run floor" (Abandon) | Rewrite in the game's voice: "Lost: the bonus for finishing" | S |

### B. One thing, one symbol
| # | P | Finding | Fix | Size |
|---|---|---|---|---|
| B1 | P1 | **Money is drawn two ways, and neither looks like the gold shards you pick up** ([picture](2027-01-01-ui-ux-review/f2-symbols.jpg)). Both look like targets, next to real aim icons | One gold shard icon everywhere. The number stays white, so it can't be mistaken for P2's amber | S |
| B2 | P1 | **245 symbols in UI text and data come from fallback system fonts**, not our icon set (27 different ones, 70 of them ◎). The chain on BUILD shows up as a purple picture. They depend on what the computer has installed, so Linux and the Steam Deck may show others (not tested). The design system already forbids this | Draw them from the icon set through the one text function; add a check that fails on new ones | M |
| B3 | P1 | **PURGE's icon is an X, beside the X for "failed".** A lost Purge reads "W2 XX" on the results | New Purge icon | S |
| B4 | P2 | **Player shapes are used for other things:** ▲ is also ASCEND, ◆ is also difficulty and the bonus mark, and Help uses ● ▲ ■ ◆ as bullets, on pages near the one that says shapes mean players | Keep the four shapes for players only | S |
| B5 | P2 | A team revive is a flag in waves and a cross in the shop; the cross is also healing and second wind | One revive icon: a person with an up arrow | S |

### C. One thing, one name
| # | P | Now | Proposed | Size |
|---|---|---|---|---|
| C1 | P2 | BUILD · BUILDS · MY BUILD · "My build" · "Build sheet" · "full build sheet" | **BUILD** (the tab) and **FULL BUILD** (the detail page) | S |
| C2 | P2 | currency · coins · money · ◎ | **money** in words, the shard icon with numbers | S |
| C3 | P2 | Y is About this · Info · More · Details · Build | **Details** wherever it explains what you're on | S |
| C4 | P2 | Tier: T1 · TIER 1 · small squares | **T1** | S |
| C5 | P2 | Stat changes: "0 → 10 Luck" · "Armor 0 → +4 ▲" · "▼ 0% → -8% Damage" | **Armor 0 → 4**, with ▲ or ▼ in front | S |
| C6 | P2 | Objectives count in different directions and styles: "PURGE 0 / 34" · "HUNT · TARGETS 0 / 3" · "LOCKDOWN 4 / 4 vents open" · "3 / 3 nests left" ([picture](2027-01-01-ui-ux-review/f3-objective-lines.jpg)) | Always count up to done: **LOCKDOWN 0 / 4 shut** | S |
| C7 | P3 | Button hints in a different order on each screen; A is "Do it" in 3–4P | Always A, B, X, Y, then the rest; drop "Do it" (the box names the action) | S |
| C8 | P3 | A locked character has a name and picture in select and the Lab, but is "???" in the Codex | Show characters in the Codex too; keep "???" (Q-200, your decision) for the rest | S |

### D. Screens the new design didn't reach
| # | P | Finding | Fix | Size |
|---|---|---|---|---|
| D1 | P2 | **MY BUILD shows a grey dummy and no pictures**, one press from BUILD, which shows your own character and weapons. The striped bars under stats are never explained | P4 below | M |
| D2 | P2 | Results lists weapons as text, with no character and a mostly empty page. It is the screen for showing off a build | Your character and weapon pictures, from BUILD's code | M |
| D3 | P2 | Vote cards are more than half empty, and their icons are text-sized | P2 below | S |
| D4 | P3 | READY at 1P is one or two rows on an empty screen | Show the next wave's card there, as on the vote | S |
| D5 | P3 | Stat picks are the only cards with no picture | P3 below | S |

### E. Hard to read in a fight
| # | P | Finding | Fix | Size |
|---|---|---|---|---|
| E1 | P1 | **The limit bar has no words, and four kinds of mark** (diamond, thin lines, dotted line, stripes). Help needs three paragraphs for it | P1 below | S |
| E2 | P2 | The objective box is 50% see-through. Over cream walls its text contrast is 4.2–4.7 to 1, on a busy background; the corner panels (78%) reach about 10 | Use the corner panels' 78% | S |
| E3 | P3 | "OUT" doesn't say what happens next | "OUT · back at wave end", or the revive icon while a charge is left | S |

## Proposals (mock-ups)
| # | What changes | Picture |
|---|---|---|
| **P1 Objective** | Darker box; counts up; "+5 for 0:42" with the money icon; a gold mark where the full bonus ends, red where the wave fails; the fade lines go; new revive icon | [before / after](2027-01-01-ui-ux-review/p1-hud.jpg) |
| **P2 Vote** | Big wave icon, prize under "WIN IT, GET", and the rule about failing said once instead of on every card | [before / after](2027-01-01-ui-ux-review/p2-vote.jpg) |
| **P3 Stat picks** | One pictogram per stat, and one sentence on what it does | [before / after](2027-01-01-ui-ux-review/p3-stat-picks.jpg) |
| **P4 Full build** | Your character and weapons; stats as "name, value, from what". White frames still show what feeds the thing you're on. **Replaces the character sheet you approved on 2026-12-22** (`ui/mockups.md` §5.2): the idea stays, the dummy goes. Still to place: element marks on the weapons | [before / after](2027-01-01-ui-ux-review/p4-full-build.jpg) |
| **P5 Look** | Four options below. The user picked **B**; built | below |

Icons in the mock-ups are sketches; art-director draws the real ones. P1–P4 show 1P or 4P only. The other player counts use the same parts and need their own check.

### P5: make the UI belong to the world
The world is chunky, with dark outlines. The UI is thin grey lines on near-black, and could belong to any game. The [first idea](2027-01-01-ui-ux-review/p5-look.jpg) was cream plates with teal ends; the user turned it down, because cream is only the first biome. Four new ones, each on the menu and on the pause card:

| | Look | For | Against |
|---|---|---|---|
| **A** | [Steel plates](2027-01-01-ui-ux-review/p5-a-steel.jpg): riveted slate, dark outlines, white fill on the chosen row | fits every biome; simplest to build; nothing clashes with player or element colours | the quietest: the least character |
| **B** | [Tank glass](2027-01-01-ui-ux-review/p5-b-tank-glass.jpg): rows and panels are the specimen tanks, and the chosen one lights up | the most "lab escape"; ties to the title scene | pale blue-green sits near the cryo and P3 colours; glow needs care on busy screens |
| **C** | [Big words, no boxes](2027-01-01-ui-ux-review/p5-c-big-words.jpg): large plain lettering, the scene shows through | the simplest to read, and shows the most of the game's art | needs a dark side to sit on; doesn't help dense screens like the shop |
| **D** | [Biome plates](2027-01-01-ui-ux-review/p5-d-biome-plates.jpg): A's plates in the colours of the furthest biome you have reached: teal, then moss and violet, then rust | the menu changes as you get further; the world sets the colour | three palettes to check; the rust has to stay clear of P2's amber and the danger red |

**The user picked B.** (Recommended was D.) As built, resting rims are a muted grey-green instead of bright: no near-white passes the colour-blind check against the players' colours, white included. Only the row you're on lights up. In a fight, panels stay dark and quiet (pillar 1) in all four. The mock-ups use real captures, but the plates are sketches.

## Why it drifts, and how to stop it
- **The UI rules can't be found.** `ui-ux.md` is 300 KB, with the newest rules in its review notes; `design-system.md` still lists the old text sizes in its table. Write one page of current rules (names, symbols, button order, number formats) and move the history out.
- **Text lives in code.** The approved string table (`design-system.md` §5) was never built, so nobody can see all the words at once. Build it, with a check for banned words ("currency", "loadout").
- Both are cheap now and save work in 0.4, when three levels of information will multiply the text.

## Suggested order (1–3 are done)
1. **Fixes, no design choice:** A1, A2, A3, A5, A6, B3, C4, E2.
2. **One language:** the rules page, then B1, B2, B4, B5, C1–C3, C5–C7.
3. **Proposals P1–P4**, then D2 and D4.
4. **P5**, if approved, before 0.5 starts on art.

## Not covered
- Real controllers, a TV at couch distance, a Steam Deck screen, and the Linux build.
- 115% and 130% text, except the pause screens (no fit issues).
- Live 2–3P breaks, Biome 2 and 3 waves in their own arenas, the survey and disconnect windows.
- No player has been watched using any of this. The 0.4 first-timer test is the real check of "self-explanatory".
