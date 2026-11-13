using System;

namespace Evolve.Core.Simulation;

/// <summary>Independent random streams per system, so adding randomness in one system never shifts another.</summary>
public enum RngSystem
{
    Spawns = 0,
    Combat = 1,
    Loot = 2,
    Encounters = 3,
    Votes = 4,
    EliteTraits = 5,
    EnemyAi = 6,
    /// <summary>Heal pickup drop rolls (Q-108): their own stream, so heal rolls never shift spawns or loot.</summary>
    HealDrops = 7,
}

/// <summary>
/// All random streams for one run, derived from the run seed: one per <see cref="RngSystem"/> plus one per player slot
/// (shop offers, rerolls, level-up picks). Part of the hashed state.
/// </summary>
public sealed class RngStreams
{
    private const ulong PlayerStreamBase = 1000;
    private readonly Pcg32[] _systems;
    private readonly Pcg32[] _players = new Pcg32[SimConstants.MaxPlayers];

    public RngStreams(ulong seed)
    {
        Seed = seed;
        int systemCount = Enum.GetValues<RngSystem>().Length;
        _systems = new Pcg32[systemCount];
        for (int i = 0; i < systemCount; i++) _systems[i] = new Pcg32(seed, (ulong)i + 1);
        for (int p = 0; p < SimConstants.MaxPlayers; p++) _players[p] = new Pcg32(seed, PlayerStreamBase + (ulong)p);
    }

    public ulong Seed { get; private set; }

    /// <summary>Restart every stream from a new seed (debug console <c>seed &lt;n&gt;</c>; recorded like any command).</summary>
    public void Reseed(ulong seed)
    {
        Seed = seed;
        for (int i = 0; i < _systems.Length; i++) _systems[i] = new Pcg32(seed, (ulong)i + 1);
        for (int p = 0; p < SimConstants.MaxPlayers; p++) _players[p] = new Pcg32(seed, PlayerStreamBase + (ulong)p);
    }

    public ref Pcg32 System(RngSystem system) => ref _systems[(int)system];

    public ref Pcg32 Player(int slot) => ref _players[slot];

    internal void MixInto(ref ulong hash)
    {
        foreach (Pcg32 r in _systems) StateHash.Mix64(ref hash, r.State);
        foreach (Pcg32 r in _players) StateHash.Mix64(ref hash, r.State);
    }
}
