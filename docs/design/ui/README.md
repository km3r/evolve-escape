# Screen specs

One file per screen (HUD, shop, character select, pause, results). Owner: ui-ux-designer.

Until a screen is Approved its spec lives in `docs/design/ui-ux.md`: in-wave HUD §4, break and detail modals §5, title / join / character select §6.

- `mockups/m2-break.html` (2026-11-06, revision 2): break, in-wave and character select mockups matching §4–§6; published privately at https://claude.ai/artifact/9hhLCTKTqBboqgvjTupcug

- `design-system.md` (2026-11-24, **Approved** by the user 2026-12-11, N1 Issue 1): tokens (`presentation/ui-theme.json`), type and font candidates, lab-terminal look, string keys, glyph atlas and model-render icons, components, screen router, break section registry, `ui-matrix`, gallery (N1 Issues 19–22).

- `pause-menu.md` (2026-11-16, **Approved** by the user 2026-11-16): the in-run pause menu (playtest F10). Its own file so it doesn't collide with open `ui-ux.md` work; questions Q-130–Q-133; issues in `docs/plan/issues/pause-menu.md`.
