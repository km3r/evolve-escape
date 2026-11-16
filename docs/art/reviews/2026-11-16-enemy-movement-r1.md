# Art review: enemy movement r1

Date: 2026-11-16 · Shown by: art-director (side session) · Verdicts by: user

Ask: **"enemies need movement too"** (after the character movement r1). All eight moving or aiming model enemies: Crawler, Lunger, Brute, Bloater, Guard, Shield Projector, Sentry, Sniper Drone. The Warden Unit and the Lockdown Core keep their accepted B3 boss motion. Vent and terminal are props. Presentation only: the sim, golden hash and tests are untouched.

## Audit (before)
| Problem | Seen on | Cause |
|---|---|---|
| Rigid statue sliding across the floor; no legs move | all 8 (the crowd capsule's walk cycle never shows: every enemy has a model) | static meshes, no rig; a model enemy is only placed and turned |
| Facing snaps in one frame; when it stops it turns to face the camera | all moving enemies | facing = this tick's move, (0, 1) when still |
| No wind-up, strike or recovery pose: the telegraph alone shows the attack | Lunger, Brute, Guard, Bloater, Sentry, Drone | nothing reads the attack state |
| Sentry turret never turns toward its target | Sentry | moveSpeed 0, so it always faces the camera |
| Guard and Drone face where they walk, not who they shoot | Guard (keeps range), Drone (edge hover) | facing from movement only |

## Change (r1)
- **Rigs:** each enemy gets its own small skeleton (`tools/assetgen/blender/rig_enemy.py`; spec per enemy in `art-src/<class>/<name>/creature-rig.json`). There are no clips: the client poses the bones.
  - Primitive kits (Crawler, Bloater, Sentry): each part goes whole to one bone.
  - Sculpted meshes (Lunger, Guard, Brute, Shield Projector): heat weights on a watertight proxy, made rigid, with a short blend at the joints (rig.py's method).
  - The Guard and Lunger model turn is baked into the mesh; presentation yaw is now 0 and the Guard's visor accents are turned with it.
  - The Sniper Drone is not rigged: it moves as one piece.
- **Motion layer** (`game/client/src/WorldView.Creatures.cs`; values per enemy in `presentation/enemies/*.json` `creature`, record `CreatureDef`):
  - Legs swing by distance travelled. Each step length is set from that rig's leg length, so the ground covered matches the stride, and the legs swing along the actual move direction.
  - The body bobs and rolls with the steps, leans into the move on a spring (weight on start and stop) and breathes when idle.
  - Turning is smoothed at a per-enemy rate. An enemy keeps its last facing when it stops, instead of snapping to the camera.
  - It flinches back on a hit.
  - Attack poses come from its own telegraph: wind-up eases in with the telegraph, the strike holds while active, and recovery fades after.
  - Hit-stop, freeze and stun hold the pose.
- **Overlays** (hit flash, freeze shell, hostile rim, elite overlay, status looks) work as before, on the skinned mesh. Eye accents ride the nearest bone.

| Enemy | Role | Flavour (r1) |
|---|---|---|
| Crawler | swarm chaser | six-leg tripod skitter (alternating sets of three legs), fast short steps, head bob, quick breathing |
| Lunger | pouncer | diagonal trot, head nod, tail wag. Wind-up: crouch, hind legs bunch, tremble. Lunge: stretched out, forelegs reaching, hind legs pushing. Recovery: stumble |
| Brute | heavy | slow stomp with big sway, knuckle arm swinging, shoulders rolling. Sweep: rears back and twists the club away, swings through and down, slumps |
| Bloater | fuse bomb | waddle with big roll and arm swing, wobbly lean. Fuse: swells, arms up, shakes |
| Guard | ranged | faces its target while walking, so it strafes and backpedals to keep range. Aim: braces. Burst: recoil shake |
| Shield Projector | support | three-leg tripod step (legs one after another), springy top-heavy lean, dish scans side to side |
| Sentry | turret | base fixed, turret turns to its target and tracks the fan. Spin-up: barrel lifts, trembles. Firing: recoil buzz. After: barrel droops |
| Sniper Drone | sniper | hovers and bobs, banks into its moves, faces its target. Lock: shudder. Shot: recoil kick back, then settles |

Review tooling (presentation only):
- Client flags: `--enemy-demo` (P1, unarmed and in god mode, walks a slow circle, then stands; enemies come from `--console "spawn …"`) and `--no-creature` (the old rigid motion, for before/after).
- The screenshot series prints the first enemy's screen position for cropping.
- Script: `tools/review/enemy_gif.py` (fixed 30 fps, before/after GIF and MP4).

## Shown
- Before/after GIFs: Crawler, Lunger, Brute, Bloater; Shield Projector, Sentry, Guard; Sniper Drone.

## Checks
- `dotnet test game/Evolve.slnx`: 786 passed. Golden: PASS (31C35283E3D1F9AF). Self-test: PASS. The self-test crowd scene still matches the sim with 275 enemies.
- iGPU bench (`bench.ps1 -GpuIndex 1 -Resolution 1280x800`; 272 enemies, mostly Crawlers, all skinned). Within the style guide §16 Deck-proxy bar (≥ 60 fps, 1% low ≥ 50), but main-thread CPU is up ~2.2 ms:

| Label | Avg FPS | 1% low | Main-thread CPU avg / p99 ms | GPU avg / p99 ms | Note |
|---|---|---|---|---|---|
| off (`--no-creature`, same build) | 145 | 144 | 2.18 / 3.04 | 6.09 / 6.25 | before |
| first cut | 124 | 96 | 5.70 / 6.55 | 6.24 / 6.63 | every bone, every frame |
| creature-r1 | 141 | 120 | 4.34 / 5.29 | 6.18 / 6.36 | per-bone engine calls cached, unchanged bones skipped; above 48 creatures, each one's bones update on alternate frames (30 Hz, staggered); the body still moves every frame |

  Measured split: body motion ~0.8 ms, bone posing ~1.4 ms at 270 creatures. TBD: if the Deck itself shows CPU pressure, a lower bone rate for far or tiny enemies is the next lever.

## Verdicts
| Enemy | Verdict (user's words) | Change |
|---|---|---|
| Crawler | r1: "crawler feels like its moving to fast that itll became too busy with a bunch on screen"; r2 accepted ("Accept all") | r2: half the step rate (step length 0.4 → 0.8 u: ~3.7 steps/s at its 3 u/s instead of ~7.5), lift 18 → 12°, swing 22 → 26°, head bob calmer (no double-time twist), breathing 1.2 → 0.5 Hz, turn 12 → 8, less bob and roll. Shown: 14-Crawler crowd, r1 beside r2. The walk speed itself is sim data (3 u/s, combat-designer's), unchanged |
| Lunger | accepted ("Accept all") | none |
| Brute | accepted ("Accept all") | none |
| Bloater | accepted ("Accept all") | none |
| Guard | accepted ("Accept all") | none |
| Shield Projector | accepted ("Accept all") | none |
| Sentry | accepted ("Accept all") | none |
| Sniper Drone | accepted ("Accept all") | none |
