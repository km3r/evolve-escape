---
name: balance-pass
description: Run a balance analysis over content specs or data files — DPS/TTK curves, economy, upgrade value outliers, dominant picks, broken combos, co-op scaling — and write a dated report with recommended changes. Use after content is added or numbers change, before a playtest, or when the user asks "is this balanced", "what's overpowered", "check the numbers".
---

# Balance pass

Argument: a scope (`all`, a content type like `weapons`, a list of files, or a question such as "are aimed weapons worth it?"). The default is everything changed since the last report in `docs/balance/`.

## Steps
1. **Gather inputs.** Read `docs/design/interactions.md` (formula order, caps, tags), `docs/design/progression.md`, `docs/design/difficulty.md` (target TTK and pressure curves), and the content in scope. Once data files exist, read numbers from the data files rather than the prose specs. If they disagree, report it as a finding.
2. **Run the analysis** with the `balance-analyst` agent. Ask for:
   - The standard model set (effective DPS at low/median/high aim skill, TTK per archetype, economy by wave, upgrade value per cost).
   - A combo search over the tag registry: the top stacks and every trigger loop.
   - Co-op checks at 1 and 4 players.
   - A simulation when a closed-form answer isn't enough: through the C# sim core once it exists (ADR-0002), otherwise a Python sketch in `docs/balance/tools/` (standard library only). Always use a fixed seed.
3. **Write the report** to `docs/balance/YYYY-MM-DD-<scope>.md` using `docs/templates/balance-report.md`.
4. **Route the findings.** Number problems stay with balance. Design problems (a mechanic that can't be balanced as designed) go as notes to the owning designer's doc under `## Review notes`.
5. **Tell the user:** the top 3 findings, the recommended changes, and which ones need their decision. Do not apply number changes to specs or data without the user's OK, unless they already said to.
