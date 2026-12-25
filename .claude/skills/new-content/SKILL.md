---
name: new-content
description: Spec a new piece of game content — weapon, character, item, enemy, boss, arena, status effect or general mechanic — from the project template, register its tags and interactions, and get a balance and QA sanity check. Use when the user says "add a weapon/enemy/boss…", "design a character that…", "new item idea", or brainstorms content to keep.
---

# New content

Arguments: `<type> <name>` plus any idea text. Types: `weapon`, `character`, `item`, `enemy`, `boss`, `arena`, `status`, `mechanic`. If the type is unclear, ask.

## Steps
1. **Check it's new.** Grep `docs/design/content/` and `docs/design/interactions.md` for similar content. If something close exists, show it and ask whether to extend it or make a new one.
2. **Scaffold, then draft.** For `weapon`, `enemy`, `character`, `item`, `mutation`, `arena` and `boss`, run the scaffolder (N1 Issue 13):
   `dotnet run --project game/tools/Evolve.Runner -c Release -- new <type> <kebab-name> [--display "Name"]`
   It writes the data file(s) (placeholder numbers and tags, marked `SCAFFOLD` in `notes`), a greybox presentation stub, the spec stub at `docs/design/content/<type>s/<kebab-name>.md` (title, `Status: Draft`, owner and today's date filled in), regenerates `docs/design/interactions-rows.md` (the item's row comes from its data tags) and runs `validate`. Use `--dry-run` first if unsure; it never overwrites, and `new <type> <name> --remove` undoes a scaffold nobody has edited yet. For `status` and `mechanic` (no scaffold), copy `docs/templates/spec-mechanic.md` to `docs/design/content/mechanics/<kebab-name>.md` by hand, with `Status: Draft` and today's date. Owners:
   - weapon, enemy → `combat-designer`
   - character, item, status, mechanic → `systems-designer`
   - boss, arena → `level-boss-designer`
   Have the owner agent fill in the spec from the user's idea. Missing details become `TBD:`; don't invent major direction. The data stays a placeholder until the spec is approved (step 5).
3. **Register interactions.** Have `systems-designer` set the item's real tags in its data file (new tags need a definition in `interactions.md` §1 and `registries/tags.json`), add its hand note to `docs/design/interactions.md` §12 (key interactions, worst combo, limit), then run `evolve-runner interactions-rows` to regenerate the per-content rows. Never hand-edit `interactions-rows.md`.
4. **Sanity checks, in parallel:**
   - `balance-analyst`: is the intended power band plausible? Any unbounded stack? Answer in under 150 words.
   - `qa-lead`: edge cases, co-op cases, and what debug tooling is needed. Answer in under 150 words.
   Add both under the spec's `## Review notes`.
5. **Data and code.** Once the spec is approved, replace the scaffold's placeholders by following the matching recipe in `docs/tech/extending.md` (data files; a plug-in only for genuinely new logic), drop the `SCAFFOLD` notes, then run `evolve-runner validate` and a bot run. Look at it: `--gallery <kind>s` in the client (weapons, enemies, bosses, characters, implants; greybox until the art is in) and, for a boss, `--demo --boss <id> --phase n` to start straight in any phase.
6. **Report** to the user: a 3–5 line summary of the content, the tags, the worst combo and how it is limited, plus any `TBD:` items that need their call.

Batches: for several items, run steps 2–3 for each item, then do step 4 once over the whole batch. Combos inside the batch matter most.
