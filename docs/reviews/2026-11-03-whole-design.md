# Whole-design review: 2026-11-03

Status: Done · Run by: `/design-review` · Synthesis: game-director
Reviewers: balance-analyst, combat-designer, difficulty-designer, ui-ux-designer, qa-lead, tech-architect, art-director
Scope: `docs/vision.md`, all of `docs/design/`, decided entries in `docs/open-questions.md`

## Verdict: Revise
The pillars and direction hold. But the run doesn't fit its own ~30 min target, co-op scaling breaks the progression math, and the trigger/tag/effect model has gaps that would block ADR-0003. Fix these before any doc moves to Proposed.

## Blocking issues (ranked)
Type **a** = the owner can fix it within decided direction. Type **b** = needs a user decision (question in `open-questions.md`).

| # | Theme | Issue | Raised by | Owner | Type |
|---|---|---|---|---|---|
| 1 | Run length | 18 waves + 6 boss fights + ~20 breaks + votes ≈ 35–41 min vs ~30 (Q-009); a biome ≈ 13 min | difficulty, balance | difficulty | b: Q-050 |
| 2 | Between-wave flow | stat pick + mutation pick(s) + rerolls + implant confirms + shop + fusion + trades + vote, for 4 players at once; no order, slow-player rule or cap | ui-ux, qa | ui-ux | b: Q-051 (+ a: pick order) |
| 3 | Co-op scaling | full XP to everyone × 2.6× spawns → ~28 levels / ~14 mutations at 4P vs ~20 / ~10 solo; per-player currency ≈ 0.65× | difficulty, balance | balance / difficulty | b: Q-052 |
| 4 | Cascade safety | recursion guard covers hits only; on-death spreads (Pyro/Toxin/Volt sets, Combust, Conduct) can chain through a packed crowd in one tick; no drone cap; reaction cooldown has no defined scope | tech, balance, qa | systems + tech | a: deferred event queue, per-tick budget, spreads count toward depth, summon caps |
| 5 | Tags and effects | `melee` defined twice; `pierce`, `blade` unregistered; `fused`/`evolved` alias; hybrid membership undefined; dual-family stats double-dip; character rules vs tags (Swarm Host vs Gunship Drone); no effect model for implants/Evolved | tech, combat, qa, balance | systems (tags), tech (ADR-0003) | a |
| 6 | Elements and statuses | Cryo Failure breaks Q-040; fill order and whether fills survive fusion undefined; stack/refresh/consume rules undefined; reaction credit TBD in two docs but written as decided in a third | tech, balance, combat, qa | systems; combat aligns | a |
| 7 | Aim math and controls | low-skill aiming loses to idling (pillar 2); "idle" undefined on mouse and keyboard; revive on A breaks the thumb rule; Ascension 2 pushes telegraphs below the 24-frame floor | balance, combat | combat + balance | a (fallback penalty ≈ −55–60%; absolute 24-frame floor) + b: Q-055, Q-056 |
| 8 | Camera and readability | max zoom-out unset; friendly and hostile ground hazards look the same; palette overloaded (4 players, 4 elements, 6 reactions, enemy bullets, colorblind) | art, ui-ux | art + ui-ux | a (shape/edge rule, element shapes) + b: Q-059 |
| 9 | Out / revive / devices | "Out" means 0 HP and "everyone out" of an Escape exit; solo revive charge has no use; join/unplug undefined; Exchange handshake undefined | qa, difficulty, ui-ux | systems (coop), ui-ux | b: Q-053, Q-054 (+ a) |
| 10 | Content volume | ~20 characters, ~30 weapons + ~40 Evolved, 14 archetypes, 6 bosses; no sourcing plan or license tracking | art | art | b: Q-057, Q-058 |

### Quick doc fixes (type a)
- `interactions.md` §2 still lists a "weak-point bonus" (contradicts Q-027/Q-035).
- `melee` tag says "no projectile", but the harpoon and gravity gun don't fit.
- `levels-and-bosses.md` lets the mini-boss be a branch (contradicts Q-037's fixed slot).
- Ascension 5 is ambiguous (price or 2 charges per revive?); Ascension 6 turns 2-branch choices into none.
- Shop countdown "when all but one are ready" breaks at 1P and is odd at 2P.
- Wave-end order is undefined: returning player's HP, partial heal, uncollected currency, several level-ups.
- `reaction` tag in `interactions.md` lists 4 of the 6 reactions.

## Non-blocking suggestions
- **tech:** statuses in fixed per-enemy slot arrays; DoT ticks at ~10 Hz; pooled and capped VFX; merged damage numbers; per-player RNG streams (shop, offers, rerolls, The Gambler) plus streams for vote ties and elite traits; shop/pick/vote/trade actions as sim commands so replays cover breaks; recipe discovery is presentation-only meta; dynamic obstacles in the flow field; line-of-sight and height flags for cover and lobs; content lints for the recipe graph and tag coverage.
- **art:** Evolved weapons VFX-led (kitbash the parents + a signature effect); element = projectile core color, owner = thin trail; player-VFX opacity setting; telegraphs and bullets emissive through fog and power cuts; landing decals for lobs; iGPU overdraw bench before locking VFX; set the enemy alive cap by squint test.
- **ui-ux:** a `hybrid` weapon badge; highlight shop offers that complete a recipe; implant-replace confirm shows a lost set bonus; damage numbers "own only" at 3–4P; a stat-detail toggle; flexible panels for varying slot counts; a cap on widgets near the character; mouse cursor confined to its own shop quadrant.
- **difficulty/balance:** soft limits should shrink rewards rather than ramp hard (avoids death spirals); check whether Extra XP and Special shop branches dominate; consider a 4P revive pool of 4; armor-shred floor for shared debuffs; weapon-pass fee ≥ the gift tax (blocks buy → pass → sell); Threat and Support power need solo value.
- **combat:** each element gets at least one auto and one aimed weapon across at least 3 families; Overclocked's self-stun needs a telegraph and cap; hit-stop freezes only the hit entity; enemy Turret vs player turret need different names and looks.
- **qa:** debug tooling: fixed displayed seed, state hash + replay, per-player spawn weapon/tier/mutation/implant, grant XP/level, set wave/biome/type/modifier, force branches and votes, set currency and revive charges, force out/revive, god mode, spawn enemy group or elite trait, skip boss phase, bot virtual players, simulated unplug, per-hit damage breakdown, tag/element inspector, reaction and proc-chain log.

### Owner calls (not for the user)
Bosses get resist flags for freeze, Shatter and Overload · duplicate characters are allowed (player color carries identity) · weapon passes to ineligible players are blocked (no auto-sell) · no movement accuracy penalty for aimed weapons · the first profile to unlock ascension unlocks it for the group.

## Disagreements (unresolved)
| Topic | Side A | Side B |
|---|---|---|
| Break length | ui-ux: breaks are already too short for the content | balance, difficulty: cut breaks to ~30 s for run length. Settled by Q-050 + Q-051 together |
| Revive input | combat: hold LB near the marker | ui-ux: stand on the marker, no button (Q-055) |
| Projectile color | combat: per-player tint | art: element is the core color, owner a thin trail; ui-ux: plus shape coding for elements |
| Fixing aim math | balance: bigger fallback penalty, or drop "aiming matches auto at the low end" | combat: define mouse-and-keyboard "idle" (Q-056) before any eDPS check |

## Questions for the user
Added to `docs/open-questions.md` as **Q-050 to Q-059**: run length · between-wave timer · co-op XP/currency scaling · mid-run join/leave and scaling basis · solo revive charge and who pays · revive input and implant actives · mouse-and-keyboard aiming · implant and Evolved art scope · asset source · shared-camera limits.

Tech questions routed to ADRs instead of the queue:
- Bespoke Evolved weapons and implants as C# behaviours referenced by ID from data (bends "content is data"): recommend yes, in ADR-0003.
- Commit to host-authoritative netcode for later, so cross-machine float determinism stops mattering: recommend yes, in a follow-up ADR.

## Pending glossary changes (game-director)
"Out" = 0 HP only; rename Escape's "everyone out" to "everyone exits" · `evolved` is the canonical tag (`fused` an alias) · namespaced tags (`family:`, `delivery:`, `element:`, `mode:`).

## Full reviewer reports
Kept in this session's transcript; the points above are the deduplicated content. Doc-specific items are listed under each doc's `## Review notes`.
