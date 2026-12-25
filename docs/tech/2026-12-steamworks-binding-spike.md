# Steamworks binding spike: GodotSteam vs Steamworks.NET

Status: Proposed · Owner: tech-architect · Last updated: 2026-12-13 · For: N1 Issue 25 (Q-172 (a)); feeds the N4–N5 Steam work (Steam Input, achievements, Deck glyphs, suspend)

One-session desk research from public sources (links at the end). Nothing was added to the project; no binding was installed or built. Versions as listed on 2026-12-13.

## What we need from a binding
- **C# from the Godot .NET client** (.NET 10, literal `net10.0`). The sim core stays engine-free and Steam-free (ADR-0002): Steam lives behind a client interface.
- **Steam Input** (N4–N5): action sets, per-pad identity, Deck/controller glyphs. Base for per-player remap (Q-172).
- **Remote Play Together** at launch (decided): 1–4 local players, one shared screen.
- Achievements and a Steam-aware suspend later; overlay, rich presence nice to have.
- Linux x86_64 native build (this issue) and Windows; headless runs (self-test, export smoke) must work without Steam.

## The two options

| | **Steamworks.NET** | **GodotSteam** |
|---|---|---|
| What it is | Pure C# P/Invoke binding of Valve's flat C API; any .NET app | C++ GDExtension (or engine module / precompiled editor) exposing Steam to Godot's ClassDB; GDScript first |
| Licence | MIT | MIT |
| Latest | NuGet `Steamworks.NET.AnyCPU` 2026.165.3 (2026-10-22), Steamworks SDK 1.65 | 4.24 (Codeberg, last commit 2026-11-10); SDK 1.65 from 4.21 |
| .NET 10 | Built for `net8.0` (C# 12), NuGet lists .NET 10 compatible; a normal package reference in `Evolve.Client.csproj` | No C# API of its own. C# comes from the community **GodotSteam_CSharpBindings** (MIT, "Open Beta", one maintainer, generated glue + patches, targets GodotSteam 4.22 / Godot 4.4+), which lags GodotSteam releases |
| Godot 4.7.2 .NET | Engine-independent: no tie to the Godot version | GDExtension builds track Godot minors; 4.7 is mentioned only in a header-rename note, so 4.7.2 support needs a check (TBD) |
| Steam Input | `SteamInput` (full ISteamInput: action sets, origins/glyphs, per-handle input) | `Steam.input*` methods (full ISteamInput) |
| Remote Play Together | Works with **no SDK code** (Valve: on by default for local co-op titles; store checkbox). Optional `SteamRemotePlay` (sessions, `BSendRemotePlayTogetherInvite`) | Same; `Remote Play` class (invite since 4.18, `enableRemotePlayTogetherDirectInput`) |
| Linux / Deck | linux-x64 tested; needs `libsteam_api.so` next to the binary (known pitfall: a build that looks for `steam_api64` on Linux; fix with the right package/RID or a `NativeLibrary` resolver) | Windows, Linux, macOS binaries shipped in the GDExtension; overlay may not show when run from the editor |
| Shipping | Copy `steam_api64.dll` / `libsteam_api.so` beside the export (one line in `export.ps1`, like `content/`) | Addon folder in `client/` with per-platform native libs; Godot exports them |
| Maintenance | One long-time maintainer since 2013; tracks SDK releases; many open issues (~168) | Active small team, ~200 releases, frequent updates; the C# layer is a separate one-person beta |
| Agents / headless | Plain C#: unit-testable behind an interface; `SteamAPI.Init` failing is a normal code path | Calls go through Godot's dynamic call layer from C# (assumption: Variant-based, untyped at the edges); needs the engine running |

Other options seen and not pursued: Facepunch.Steamworks (forum reports of trouble with Godot), Heathen "Foundation for Steamworks" (Apache 2.0 GDExtension with C# support, needs Godot 4.7; newer and less proven), `Godot.Steamworks.NET` (a thin Godot wrapper over Steamworks.NET; not needed).

## Recommendation
**Steamworks.NET** (the `Steamworks.NET.AnyCPU` NuGet package), behind a small client interface (`IPlatformServices`, with a no-Steam implementation for headless runs, the runner and non-Steam builds).

Why:
1. We are a C# project. Steamworks.NET is a typed C# API with no engine coupling; GodotSteam's C# story is a one-person beta layered on a GDScript-first extension.
2. It doesn't tie Steam to the Godot version: a Godot upgrade (ADR-0001: 4.7.x) can't break it.
3. Steam Input and Remote Play are full in both, so nothing is lost; RPT needs no binding at all for launch.
4. Fits the agent workflow: plain C# behind an interface is testable without Steam or the editor.

Costs to accept: we ship and copy the native `steam_api` libraries ourselves (one export step per platform) and handle Linux library resolution once; callbacks need a `SteamAPI.RunCallbacks()` call per frame in the client.

Fallback: if Steamworks.NET stalls (single maintainer), GodotSteam plus its C# bindings is the switch; the client interface keeps that a contained change.

## Questions for the user (licence and terms; not decided here)
1. **Steamworks SDK terms.** Both bindings need Valve's `steam_api` native libraries and SDK headers, which come under the Steamworks SDK Access Agreement (a Steamworks partner account; Steam Direct fee per app). When do you want to sign up, and are you fine with the agreement's terms? Nothing Steam-specific should be committed before that.
2. **Where the `steam_api` binaries live.** Commit them to the private repo (via LFS, ADR-0005) or keep them outside the repo and fetch them from a local SDK path at export time? Recommendation: outside the repo until (1) is settled.
3. **Third-party notices.** Steamworks.NET (MIT) needs its licence text in the shipped credits/notices. Valve's open-source guidance says copyleft (GPL) code must not ship with the SDK; no GPL dependency exists today. Confirm MIT notices in the credits are acceptable.

## Next steps (when N4 Steam work starts, not now)
- tech-architect: ADR for the binding choice (this note is the input), the `IPlatformServices` seam, and the export step for native libraries.
- A 1-hour proof in the client: `SteamAPI.Init` with app ID 480 (Valve's test app) on Windows and the Linux export; Steam Input action set with glyphs on a pad; RPT session with a guest pad.
- TBD: how RPT guests' pads appear to Godot (assumption: as Steam virtual gamepads, like local pads under Steam Input). Test in the proof.

## Sources
- Steamworks.NET: https://github.com/rlabrecque/Steamworks.NET · https://www.nuget.org/packages/steamworks.net.anycpu · https://steamworks.github.io/installation
- GodotSteam: https://codeberg.org/godotsteam/godotsteam · https://github.com/GodotSteam/GodotSteam (archived, moved to Codeberg) · https://godotsteam.pages.dev/classes/remote_play/
- GodotSteam C# bindings: https://github.com/LauraWebdev/GodotSteam_CSharpBindings
- Valve: https://partner.steamgames.com/doc/features/remoteplay · https://partner.steamgames.com/doc/api/ISteamRemotePlay · https://partner.steamgames.com/doc/sdk/uploading/distributing_opensource
- Godot forum (C# Steam pitfalls): https://forum.godotengine.org/t/c-unable-to-find-an-entry-named-steamapi-init-in-dll-steam-api64-despite-having-both/83143
- Other: https://store.godotengine.org/asset/heathen-engineering/foundation-for-steamworks/ · https://github.com/ryan-linehan/Godot.Steamworks.NET
