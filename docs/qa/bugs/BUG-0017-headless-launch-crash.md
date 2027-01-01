# BUG-0017: About one in seven launches without a window crashes

Severity: S4 (test tools only; a game with a window can't hit it, see below)
Status: Fixed 2027-01-01 in 7849b006
Found: 2027-01-01, by the QA probes and by the 0.2 Issue 2 session (5 of 15 launches of an exported build) · Build/version: 0.1.1 · Frequency: 6 of 40

## Repro steps
Launch without a window, other than `--selftest`, a few dozen times: `<godot> --headless --path game/client -- --fake-pads 1 --select-keys "1:A A A A" --no-warm-up --profile <scratch.json> --quit-at 1`. Editor and exported builds both do it.

## Expected
Exit code 0.

## Actual
Exit code 139 (access violation 0xC0000005) during startup. Some logs show "Attempting to initialize the wrong RID" and a stack in `Presentation.MeshFor`; others stop after the first lines.

## Cause
`PreloadModels` has Godot read about 170 models on several worker threads, and each one creates meshes. The headless renderer keeps them in a list without a lock (`RID_Owner<DummyMesh>` in Godot's `servers/rendering/dummy/storage/mesh_storage.h`), so two threads can damage it. The crash comes then, or later when the main thread uses it.

| Launches | Crashed |
|---|---|
| Preloading on, 4 at a time | 4 of 24 |
| Preloading on, one at a time | 2 of 16 |
| Preloading off (the fix), 4 at a time | 0 of 96 |
| Exported build with the fix, 4 at a time | 0 of 32 |

## Can players get it?
No. With a window, Godot uses its real renderers, and both keep meshes in a list with a lock (`RID_Owner<Mesh, true>`, Forward+ and Compatibility). None of about 20 windowed launches in this QA pass crashed.

## Fix
A launch without a window no longer preloads (`Main.cs`); the self-test already didn't. Windowed launches are unchanged. `qa-probes.ps1` makes 8 headless launches in every `check.ps1`.
