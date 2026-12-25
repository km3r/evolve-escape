using System;
using Evolve.Core.Simulation;
using Evolve.Ui;
using Godot;

namespace Evolve.Client;

/// <summary>
/// Stage dirt (G10; docs/art/stage-dirt.md): each wave's grime on the arena floor and walls, rebuilt when the run seed, the
/// wave index or the arena changes. Presentation only: it reads the seed and wave index and never touches the sim's RNG.
/// </summary>
public sealed partial class WorldView
{
    private Node3D? _dirt;
    private (ulong Seed, int Wave)? _dirtKey;

    private void EnsureDirt(World world)
    {
        if (_arena == null) return;
        ulong seed = world.Rng.Seed;
        int wave = world.Run?.WaveIndex ?? 0;
        if (_dirtKey is { } k && k.Seed == seed && k.Wave == wave) return;
        _dirtKey = (seed, wave);
        _dirt?.QueueFree();
        _dirt = null;
        // Missing data = a clean floor, no error: no arena id, no entry, no set, or a set without kinds.
        string? arenaId = world.Arena.Id;
        if (arenaId == null || Presentation.Entry(arenaId)?.DirtSet is not string setId || Presentation.Entry(setId)?.Dirt is not DirtDef def) return;
        if (DirtOff) return;
        _dirt = StageDirt.Build(def, world.Arena, seed, wave, arenaId, out string summary);
        if (_dirt == null) return;
        _arena.AddChild(_dirt);
        GD.Print(summary);
    }

    /// <summary>Debug: <c>--no-dirt</c> draws the clean floor (to compare in screenshots).</summary>
    public static bool DirtOff { get; set; }
}
