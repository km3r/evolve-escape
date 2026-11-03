---
name: qa-plan
description: Write a test plan for a feature or content batch — functional checks, edge cases, the co-op/input matrix (pairwise), build-interaction charters, automation candidates and debug tooling needs. Use before implementing or merging a feature, when a spec moves to Proposed, or when the user asks "how do we test this", "what could break".
---

# QA plan

Argument: a feature name, spec path, or content batch.

## Steps
1. Have `qa-lead` read the spec(s), `docs/design/interactions.md`, `docs/qa/regression.md` and existing related plans.
2. Write `docs/qa/test-plans/<feature>.md` from `docs/templates/test-plan.md`, containing:
   - **Spec gaps** found while planning. Send each one to the spec owner as a review note.
   - **Functional cases** `TP-<feature>-##`: preconditions, steps, expected result.
   - **Edge cases:** zero and max values, caps, stacking, timing (wave end, pause, death, transitions).
   - **Co-op and input matrix:** a pairwise selection over players (1–4) × devices × device events × player state × timing. Show the selected rows, not the full product.
   - **Interaction charters:** time-boxed exploratory sessions on the riskiest tag combinations.
   - **Automation candidates:** what should be a unit test, a headless sim test, or a data-validation rule.
   - **Debug tooling needed** to run the plan efficiently.
   - **Regression additions:** cases to add to `docs/qa/regression.md` once the feature ships.
3. Report to the user: the number of cases, the top 3 risks, spec gaps that need a decision, and the tooling requests.
