# Screen specs

One file per screen (HUD, shop, character select, pause, results). Owner: ui-ux-designer.

Until a screen is Approved its spec lives in `docs/design/ui-ux.md`: in-wave HUD §4, break and detail modals §5, title / join / character select §6.

- **`rules.md`** (2027-01-01, Proposed): the rules in force on one page: names, symbols, numbers, button order. Start here.

- `mockups/m2-break.html` (2026-11-06, revision 2): break, in-wave and character select mockups matching §4–§6; published privately at https://claude.ai/artifact/9hhLCTKTqBboqgvjTupcug

- `design-system.md` (2026-11-24, **Approved** by the user 2026-12-11, N1 Issue 1): tokens (`presentation/ui-theme.json`), type and font candidates, lab-terminal look, string keys, glyph atlas and model-render icons, components, screen router, break section registry, `ui-matrix`, gallery (N1 Issues 19–22).

- `mockups.md` (2026-12-21, **Approved** by the user 2026-12-21, N1 Issue 22; it is the N2 build spec): what every all-screens redesign mock-up on the gallery shows (1P and 4P, stress fixture for the break), the redesign delta per screen, seven choices for the user, and the gallery builder's page IDs, fake data and component gaps.

- `colour-check/` (**Approved** by the user 2026-12-21): the UI kit in normal colour, three kinds of colour blindness and greyscale; later UI changes are compared with it.

- `pause-menu.md` (2026-11-16, **Approved** by the user 2026-11-16): the in-run pause menu (playtest F10). Its own file so it doesn't collide with open `ui-ux.md` work; questions Q-130–Q-133; issues in `docs/plan/issues/pause-menu.md`.
