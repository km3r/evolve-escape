---
name: new-content
description: Spec a new piece of game content — weapon, character, item, enemy, boss, arena, status effect or general mechanic — from the project template, register its tags and interactions, and get a balance and QA sanity check. Use when the user says "add a weapon/enemy/boss…", "design a character that…", "new item idea", or brainstorms content to keep.
---

# New content

Arguments: `<type> <name>` plus any idea text. Types: `weapon`, `character`, `item`, `enemy`, `boss`, `arena`, `status`, `mechanic`. If the type is unclear, ask.

## Steps
1. **Check it's new.** Grep `docs/design/content/` and `docs/design/interactions.md` for similar content. If something close exists, show it and ask whether to extend it or make a new one.
2. **Draft from the template.** Copy `docs/templates/spec-<type>.md` (use `spec-mechanic.md` for `status` and `mechanic`) to `docs/design/content/<type>s/<kebab-name>.md`. Set `Status: Draft`, today's date, and the owner:
   - weapon, enemy → `combat-designer`
   - character, item, status, mechanic → `systems-designer`
   - boss, arena → `level-boss-designer`
   Have the owner agent fill it in from the user's idea. Missing details become `TBD:`; don't invent major direction.
3. **Register interactions.** Have `systems-designer` add the item's tags (new ones need definitions) and its matrix rows to `docs/design/interactions.md`, and name the worst combo it enables.
4. **Sanity checks, in parallel:**
   - `balance-analyst`: is the intended power band plausible? Any unbounded stack? Answer in under 150 words.
   - `qa-lead`: edge cases, co-op cases, and what debug tooling is needed. Answer in under 150 words.
   Add both under the spec's `## Review notes`.
5. **Data and code.** Once the spec is approved, add the content by following the matching recipe in `docs/tech/extending.md` (data files; a plug-in only for genuinely new logic), then run `evolve-runner validate` and a bot run.
6. **Report** to the user: a 3–5 line summary of the content, the tags, the worst combo and how it is limited, plus any `TBD:` items that need their call.

Batches: for several items, run steps 2–3 for each item, then do step 4 once over the whole batch. Combos inside the batch matter most.
