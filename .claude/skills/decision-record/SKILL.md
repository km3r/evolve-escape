---
name: decision-record
description: Write an Architecture/Design Decision Record (ADR) for an important or hard-to-reverse choice — engine, language, library, data format, architecture pattern, or a major design direction — with researched options, weighted trade-offs and a recommendation. Use when the user asks "which engine/library should we use", "let's decide X", or when an agent hits a choice that should be recorded.
---

# Decision record

Argument: the decision topic.

## Steps
1. **Number it.** Find the next free number in `docs/decisions/` (format `NNNN-kebab-title.md`). Copy `docs/templates/adr.md`.
2. **Pick the owner.** Technical topics go to `tech-architect`. Design-direction topics go to `game-director`, with the relevant designer.
3. **Research.** The owner states the context and the constraints (link the vision pillars and any related ADRs), lists 2–5 real options, and checks current facts on the web (versions, licensing, pricing, platform support), citing sources inline. Never rely on memory for facts that change over time.
4. **Weigh the options.** Use a criteria table with visible weights. Score each option 1–5 with a one-line reason per cell. Include "do nothing / defer" when that's a real option.
5. **Recommend.** State a confidence level (low/med/high), what would change the recommendation, and the cheapest experiment that would raise confidence, such as a 1–2 day spike with a pass/fail bar.
6. **Status** stays `Proposed`. Only the user moves it to `Accepted`. When accepted, record the date and update any docs it affects (CLAUDE.md, agent prompts that mention "engine TBD", etc.).
7. Add a linked entry to `docs/open-questions.md` and show the user the recommendation and the decision to make.

Superseding: never edit an Accepted ADR's decision. Write a new ADR that supersedes it, and mark the old one `Superseded by NNNN`.
