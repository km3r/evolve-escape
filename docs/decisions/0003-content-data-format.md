# 0003: Content data format

Status: **Accepted** · Owner: tech-architect · Date: 2026-11-03 · Decided: 2026-11-03 · Supersedes: — · Superseded by: —

## Context
- The user chose **JSON + schema** for content (first-playable PRD).
- ADR-0002 keeps game rules in an engine-free C# sim core, so content must load **without Godot**: the game, the headless runner, the tests and the balance tools all read the same files.
- **Expandability is a user requirement** (CLAUDE.md rule 9; PRD Extensibility):
  - New content is data files.
  - Stats, tags, elements, reactions, wave types, branch rewards and modifiers are **registries in data**, not enums.
  - New mechanics are **plug-ins registered by ID**.
  - Removed content never breaks saves.
- The closed, namespaced tag vocabulary lives in `docs/design/interactions.md` §1.

## Options
1. **JSON files + C# typed loader + C# validator, with JSON Schema exported from the C# types** (recommended).
2. JSON validated by hand-written JSON Schema files and a schema library. That needs an extra dependency, and the schemas drift from the C# types.
3. YAML or TOML. Rejected by the user in favor of JSON.
4. Godot `.tres` resources. Rejected because the sim core couldn't load them alone.

## Decision
Option 1. The details follow.

### 1. Packs and folders
Content comes in **packs**: plain folders read from disk, never Godot resources. The base game is the `base` pack; add-ons and future expansions are more packs.

```
game/content/
  manifest.json                 load order: ["base", ...]
  base/
    pack.json                   { id, version, contentFormat, dependsOn }
    registries/                 stats, tags, elements, reactions, statuses,
                                wave-types, branch-rewards, wave-modifiers, difficulties
    weapons/  recipes/  mutations/  strains/  items/  characters/
    enemies/  elite-traits/  arenas/  biomes/  bosses/  runs/
    presentation/               visuals and sounds by content ID (client only)
```

- **One item per file.** The file name is the item's name.
- **IDs** are `kind/name` in kebab-case (`weapon/railgun`, `enemy/crawler`, `stat/attack-speed`). The `id` field must match the file's path. References always use full IDs, and the validator checks that each reference points at the right kind.
- **Load order:** packs load in manifest order. A later pack may **add** registry entries and items, and may **override** an item with the same ID only if it sets `"override": true`. A silent ID clash is an error.
- **Where the game finds content:** the exported game reads `content/` next to the executable; editor runs read the repo's `game/content/`. The export script copies `game/content/` next to the exe, so a release build is exe + content folder, and add-on packs can simply be dropped in.

### 2. Registries (nothing that can grow is an enum)
| Registry | Entry fields (minimum) | Used by |
|---|---|---|
| `stats` | id, display, format (flat/percent/seconds), default, min, max, stacking (`additive`, `multiplicative`, `diminishing`, `max`), group, displayOrder | Stats module, UI |
| `tags` | namespace, values [{id, description, appliesTo}] | validator, modifiers, filters |
| `elements` | id, status (ID), color/shape keys (presentation) | Effects, presentation |
| `statuses` | id, element?, maxStacks, duration, tickRate, onTick [effects] | Effects |
| `reactions` | id, elements [a, b], cooldownSeconds, effects [...], bossResistFlag? | Effects |
| `wave-types` | id, objective (plug-in ID), params schema, defaults (soft/hard limits) | Encounters |
| `branch-rewards` | id, reward (plug-in ID), params, minPlayers | Run |
| `wave-modifiers` | id, effects or plug-in ID | Encounters |
| `difficulties` | id, display, knobs (multipliers by name) | Run, Encounters |

The C# code works with registry entries by ID. **No sim or client code may contain a hardcoded list of registry values** (a lint enforces this; M0 Issue 14).

### 3. Modifiers and filters
Anything that changes stats uses one shape:
```json
{ "stat": "stat/damage", "op": "increased", "value": 0.20,
  "filter": { "all": ["family:firearm"], "any": [], "none": ["mode:auto"] } }
```
- `op` ∈ `flat`, `increased` (the additive pool), `more` (separate multiplier), `set`.
- Filters match **tags** from the closed registry, never content names.
- Special rules from `interactions.md` (hybrid at half strength, dual-family using the higher stat) are applied by the Stats module, never per item.

### 4. Effects: triggers → verbs
Behaviour is a list of effects. Each one is a trigger, optional conditions, and a list of verb calls:
```json
{ "on": "trigger:on-hit",
  "if": { "chance": 0.25, "targetHas": ["element:cryo"], "source": { "all": ["mode:aimed"] } },
  "do": [ { "verb": "verb/apply-status", "status": "status/burn", "stacks": 1 },
          { "verb": "verb/spawn-area", "shape": "circle", "radius": 2.0, "effects": "..." } ] }
```
- **Verbs are plug-ins.** Each verb is a C# class implementing `IEffectVerb`: an ID, a typed parameter object that the validator checks, and `Execute(context)`. Follow-ups are always queued in the deferred event queue (depth limit, per-tick budget; `interactions.md` §3), never run inline.
- **Starting verb library (M0–M2):** deal-damage, apply-status, spawn-projectile, spawn-area, spawn-summon, spawn-deployable, heal, shield, buff (temporary modifier), knockback, pull, chain, explode, grant-currency, grant-xp, spawn-enemy, set-flag, play-cue (presentation event).
- **Bespoke behaviour by ID.** When verbs can't express something (e.g. Hydra Gland), data uses `{ "verb": "verb/behaviour", "behaviour": "behaviour/hydra-gland", "params": { ... } }`. That points to a C# class implementing `IBehaviour`. It is still a plug-in with a contract test, still data-referenced, and still uses the same queue.

### 5. Plug-in interfaces and registration
| Interface | What it adds | Examples |
|---|---|---|
| `IEffectVerb` | a verb | apply-status, chain |
| `IBehaviour` | bespoke weapon, implant or boss logic | Hydra Gland, Coilgun beam |
| `IObjectiveType` | a wave type's objective | survive, purge, hunt, hold, lockdown, escape |
| `IEnemyBehaviour` | movement or attack patterns that enemies combine | chase, keep-range, lunge, slam |
| `ICharacterMechanic` | a character's unique mechanic | heat gauge |
| `IBranchReward` | a choice-point reward | special shop, Exchange |
| `IStatusLogic` (optional) | non-standard status rules | freeze threshold |

- **Registration is explicit, with no reflection scanning:** each plug-in assembly has one `IPluginModule.Register(PluginRegistry)` that adds its plug-ins by ID. The core module registers the built-ins; add-on packs may ship a plug-in assembly, which is later work beyond the slice.
- **Every interface has a contract test** that every registered implementation must pass: deterministic, uses only the queue, validates its params, and has no static state.

### 6. Validation (all errors in one pass)
1. **Shape:** typed deserialization with unknown fields rejected (`UnmappedMemberHandling.Disallow`), required fields, types and ranges.
2. **Registries:** every tag, stat, element, status and verb ID exists; verb params validate against that verb's parameter type.
3. **References:** every ID resolves to the right kind; there are no cycles where they're forbidden.
4. **Graph rules:** recipe partners (1 in the slice, 2–3 at full scale), no Evolved weapon as a parent, character restriction consistency.
5. **Coverage lints** (warnings, or errors where `interactions.md` says so): element coverage, tag budget per Evolved weapon, family/mode spread.

The report lists every problem as `file › field › message`. A dev build refuses to start on errors; a release build falls back to the last valid set (PRD failure defaults). `Evolve.Runner validate` runs the same checks from the command line.

**JSON Schema files** are exported from the C# definition types (via `System.Text.Json`'s schema exporter on .NET 9+) into `game/content/schemas/` for editors and agents. The C# validator stays the authority.

### 7. Versions and saves
- `pack.json` has `contentFormat` (an integer). Loading older formats runs **migrations** in C#, one per version step.
- Saves (profile) store content **IDs only**. On load, unknown IDs (removed content or a missing add-on) are skipped and listed in a notice, never a crash (PRD story 67).

### 8. Presentation data (client only)
`presentation/<kind>/<name>.json` maps a content ID to its model, materials, VFX, SFX and icon. The sim never reads it. A missing entry or asset falls back to the greybox visual for that kind, so new content always shows up even before it has art.

### 9. Strings
Each item's player-facing text lives in its file for now (`display`, `description`). Localization keys are a later change done by migration.

## Worked examples (abridged; the full fixtures become M0 Issue 3 test data)

**Weapon** `weapons/railgun.json`
```json
{ "id": "weapon/railgun", "display": "Railgun",
  "tags": ["mode:aimed", "family:firearm", "delivery:beam", "effect:pierce", "tier:1"],
  "stats": { "damage": 30, "attacksPerSecond": 0.8, "range": 18, "procCoefficient": 1.0, "pierce": 3 },
  "tiers": { "2": { "damage": 42 }, "3": { "damage": 58 }, "4": { "damage": 80 } },
  "effects": [], "price": 25, "fusesWith": ["weapon/tesla-coil"] }
```

**Recipe** `recipes/coilgun.json`
```json
{ "id": "recipe/coilgun", "parents": ["weapon/railgun", "weapon/tesla-coil"], "minTier": 2, "fee": 30,
  "result": "weapon/coilgun", "hint": { "partnerTags": ["family:tech", "element:shock"] } }
```
The result `weapon/coilgun` is a normal weapon file tagged `tier:evolved` (and `mode:hybrid` here), with its own tags as the recipe decides.

**Serum** `mutations/neurotoxin-serum.json`
```json
{ "id": "mutation/neurotoxin-serum", "display": "Neurotoxin Serum",
  "tags": ["mutation:serum", "strain:toxin"],
  "effects": [ { "on": "passive", "do": [ { "verb": "verb/fill-element", "element": "element/toxic",
                 "filter": { "all": ["family:bio"] } } ] } ] }
```

**Implant** `mutations/hydra-gland.json`
```json
{ "id": "mutation/hydra-gland", "display": "Hydra Gland",
  "tags": ["mutation:implant", "slot:arms", "strain:neural"],
  "effects": [ { "on": "trigger:on-fire", "if": { "source": { "all": ["mode:aimed"] } },
                 "do": [ { "verb": "verb/behaviour", "behaviour": "behaviour/hydra-gland",
                           "params": { "extraShots": 2, "damageFactor": 0.35, "coneDegrees": 30 } } ] } ] }
```
(`trigger:on-fire` would be a new trigger value, added to the tag registry first, per rule 4.)

**Strain** `strains/cryo.json`
```json
{ "id": "strain/cryo", "display": "Cryo-line",
  "bonuses": { "2": [ { "stat": "stat/freeze-duration", "op": "increased", "value": 0.30 } ],
               "3": [ { "on": "passive", "do": [ { "verb": "verb/buff",
                        "target": "enemies-with:element:cryo", "stat": "stat/damage-taken", "op": "increased", "value": 0.25 } ] } ] } }
```

**Item** `items/targeting-chip.json`
```json
{ "id": "item/targeting-chip", "display": "Targeting Chip", "price": 18, "tags": ["effect:status"],
  "modifiers": [ { "stat": "stat/crit-chance", "op": "flat", "value": 0.05, "filter": { "all": ["mode:aimed"] } } ] }
```

**Character** `characters/bulwark.json`
```json
{ "id": "character/bulwark", "display": "Bulwark", "role": "tank",
  "modifiers": [ { "stat": "stat/armor", "op": "flat", "value": 6 }, { "stat": "stat/move-speed", "op": "increased", "value": -0.10 } ],
  "restrictions": { "noFamily": [] }, "weaponSlots": 4, "startingWeapons": ["weapon/security-smg"],
  "mechanic": null, "mutationLean": { "strain/myo": 2.0 }, "unlock": { "starter": true } }
```

**Enemy** `enemies/lunger.json`
```json
{ "id": "enemy/lunger", "display": "Lunger", "tags": [], "threatCost": 3,
  "stats": { "hp": 30, "moveSpeed": 3.2, "radius": 0.4, "contactDamage": 8 },
  "behaviours": [ { "use": "behaviour/chase" },
                  { "use": "behaviour/lunge", "params": { "range": 6, "windupFrames": 30, "dashSpeed": 14, "cooldown": 3 } } ] }
```

**Wave** inside `biomes/containment.json`
```json
{ "id": "biome/containment", "arenas": ["arena/cellblock-a", "arena/checkpoint"],
  "waves": [ { "slot": 1, "type": "wave-type/survive", "params": { "seconds": 40 }, "pool": ["enemy/crawler", "enemy/guard"] },
             { "slot": 3, "choice": [ { "type": "wave-type/hunt", "reward": "branch-reward/bonus-item" },
                                      { "type": "wave-type/purge", "reward": "branch-reward/extra-money" } ] } ],
  "miniBoss": "boss/warden-unit", "boss": "boss/lockdown-ai" }
```

**Boss phase** inside `bosses/warden-unit.json`
```json
{ "id": "boss/warden-unit", "tags": ["enemy:boss"], "hp": 1500,
  "resist": { "freeze": 0.5, "stun": 0.5, "shatter": 0.5 },
  "phases": [ { "untilHpBelow": 0.5, "attacks": [
      { "id": "sweep-laser", "windupFrames": 36, "telegraph": "cone", "do": [ { "verb": "verb/spawn-area", "shape": "cone", "angle": 60, "damage": 20 } ] },
      { "id": "charge", "windupFrames": 30, "telegraph": "line", "do": [ { "verb": "verb/behaviour", "behaviour": "behaviour/boss-charge" } ] } ] },
    { "untilHpBelow": 0.0, "attacks": [ "...phase 2..." ] } ] }
```

## Consequences
- Adding content is adding files; adding a kind of thing is a registry entry; adding logic is one plug-in class plus its contract test. Core loops don't change.
- The validator and the plug-in registry are the gatekeepers. Their quality decides how safe expansion is, so both get thorough tests in M0.
- JSON has no comments. Rationale lives in design docs, with an optional `"notes"` field (ignored by the loader) for short reminders.
- JSON Schema export needs .NET 9+, another reason to prefer .NET 10 (M0 Issue 2 check). On .NET 8 the C# validator still works; only the editor schemas are skipped.
- Modding comes almost for free (packs + overrides), but plug-in assemblies from add-ons are out of scope for the first playable.

## Approval
**Accepted by the user on 2026-11-03** as drafted.
