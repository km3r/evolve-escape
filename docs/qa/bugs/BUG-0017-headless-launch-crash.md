# BUG-0017: A launch without a window crashes now and then

Severity: S4 (agents' tools only; players always have a window)
Status: Fixed 2027-01-01; `qa-probes.ps1` launches the game headless 8 times per run
Found: 2027-01-01, by the new QA probes · Build/version: 0.1.1 · Frequency: 1 of the first 8 launches

## Repro steps
Run any headless launch other than `--selftest` several times, for example `--launch-probe`.

## Expected
The game starts.

## Actual
"Attempting to initialize the wrong RID", then an access violation while the view builds its models.

## Cause and fix
Models were being loaded on worker threads while the main thread built them, and Godot's headless renderer can't take meshes from two threads. A headless launch no longer preloads (`Main.cs`); the self-test already didn't.
