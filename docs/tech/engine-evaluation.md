# Engine evaluation

Status: Done. Godot chosen after the spike (ADR-0001, 2026-11-03) · Owner: tech-architect · Last updated: 2026-11-03

Supports ADR-0001. Facts were checked on 2026-11-02 and 2026-11-03. Re-check versions and terms before the final decision.

## What the game needs from an engine (updated with the user's answers)
- **Low-poly 3D with a top-down camera** (Q-004). The gameplay itself happens on a flat plane.
- Hundreds of animated enemies and thousands of projectiles at 60 fps. **Steam Deck is the floor** (Q-002).
- 4 local players (Q-003): controller hotplug, per-device mapping, keyboard/mouse and pads mixed.
- Steam integration, including Remote Play Together. Online later (Q-010), so the code must allow netcode to be added later.
- **C#** (Q-012).
- Agent-friendly: text project files, headless runs, a command-line build, runnable automated tests.

## Candidates
| | Godot 4.x (.NET) | Unity 6 | Unreal 5 |
|---|---|---|---|
| Language | C# (.NET 8+), GDScript also available | C# | C++ and Blueprints (no official C#) |
| License | MIT, free | Personal plan free under $200k revenue and funding; Pro is a paid per-seat subscription; no runtime fee | Free until $1M lifetime gross per product, then 5% (3.5% when also launched on the Epic Games Store) |
| Project files | Text (`.tscn`, `.tres`, `.cs`) | YAML scenes and prefabs with GUIDs and meta files: editable but noisy | Mostly **binary** `.uasset`/`.umap`; Blueprints can't be edited as text |
| Headless / CLI | `--headless`, CLI export, `dotnet test` | Batchmode builds and tests (heavier) | Commandlets and automation tests (heavy) |
| 3D rendering for low-poly | Good (Forward+ / Mobile renderers) | Very good (URP) | Excellent, but overkill; heavy on Deck |
| Many animated enemies | Needs custom work: GPU instancing (MultiMesh) + vertex-animation textures | Strong: GPU instancing, DOTS / Entities Graphics, many ready-made vertex-animation tools | Strong (Mass Entity, Niagara), heavy |
| Local multi-controller | Built in by device ID; small custom layer for per-player mapping | New Input System `PlayerInputManager` (strong) | Enhanced Input; local multiplayer supported |
| Online later | Basic high-level multiplayer; we'd build our own on top of the sim core | Netcode for GameObjects / Entities, plus third-party options | Best built-in networking (replication) |
| Consoles | Third-party porting companies | First-party | First-party |
| Iteration | Fast (C# rebuilds are quick) | Medium (domain reloads) | Slow (C++ compiles) |

Bevy (Rust) and MonoGame/FNA were dropped: Bevy isn't C# and changes its API every release; MonoGame would need all the 3D tooling built by hand. GameMaker was dropped because it's 2D-focused.

## Weighted scoring (1–5)
| Criterion | Weight | Godot (C#) | Unity 6 | Unreal 5 |
|---|---|---|---|---|
| Agent-friendliness | 5 | 5: text everywhere | 3: editor-heavy, noisy YAML | 2: binary assets |
| Genre fit (low-poly 3D, many entities, input) | 5 | 3: crowd rendering needs custom work | 5: mature crowd tools | 3: powerful but heavy for Deck |
| Shipping (Steam, Deck, consoles) | 3 | 4 | 5 | 5 |
| Cost and license risk | 3 | 5 | 3 | 4 |
| Iteration speed | 3 | 4 | 3 | 2 |
| Longevity | 2 | 4 | 4 | 5 |
| Online-later path | 2 | 3 | 4 | 5 |
| **Weighted total (max 115)** | | **93** | **89** | **78** |

The deciding factors are agent-friendliness (Godot) against mature 3D crowd tooling (Unity). The spike tests exactly that.

## Two-engine spike (approved 2026-11-03)
The full plan, with versions, performance bars that account for the fast dev PC, phases, the decision rule and the user's setup checklist, is in **`spike-plan.md`**. In short: the same throwaway prototype in Godot 4.7.2 (.NET) and Unity 6.3 LTS, driven by the shared C# sim core (ADR-0002, accepted), measured on crowd performance, input, headless testing, determinism, agent-verifiability and iteration speed.

## Sources
- Godot release history: [godotengine.org 4.6.2 article](https://godotengine.org/article/maintenance-release-godot-4-6-2/), [APKMirror Godot 4.6.0](https://www.apkmirror.com/?p=12268842)
- Unity: [pricing updates](https://unity.com/blog/news/plan-pricing-and-packaging-updates), [support: runtime fee cancelled, $200k cap](https://support.unity.com/hc/en-us/articles/30322080156692)
- Unreal: [Epic FAQ](https://gateway.unrealengine.com/en-US/faq), [PC Gamer: first $1M royalty-free](https://pcgamer.com/unreal-engine-games-no-longer-owe-royalties-on-their-first-dollar1m-in-revenue), [Wccftech: 3.5% with Epic Games Store launch](https://wccftech.com/epic-games-unreal-fest-showcases-new-features-for-unreal-engine-5/amp/)
- Bevy 0.19 (dropped): [bevy.org/news](https://bevy.org/news/)
