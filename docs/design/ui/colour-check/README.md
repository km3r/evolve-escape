# UI colour check (accepted reference)

Status: Approved (user, 2026-12-21) · Owner: ui-ux-designer · Last updated: 2026-12-21

What the user approved: `approved-overview.jpg` (4P player frames; the launch-size strains, stat changes and weapon tiles at 1P), in normal colour, deuteranopia, protanopia, tritanopia and greyscale. The other files show the first 4P sheet of each gallery page the same way.

- **The rule to keep:** no piece relies on colour alone. Players have a shape, gains and losses have arrows, elements and strains have a symbol.
- **Scope:** the shared UI kit (Issue 21), not in-wave telegraphs or projectiles.
- **Remake:** `pwsh game/tools/ui-matrix.ps1 -Resolutions 1920x1080` writes every sheet to `game/build/ui-matrix/`. Compare with these after a colour or kit change; a new reference needs the user's approval.
