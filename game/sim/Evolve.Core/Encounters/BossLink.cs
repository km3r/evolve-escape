using System;
using Evolve.Core.Content;
using Evolve.Core.Effects;
using Evolve.Core.Encounters.Patterns;

namespace Evolve.Core.Encounters;

/// <summary>Another boss in the same fight (<c>params.partners</c> of a boss wave).</summary>
public sealed record BossPartner
{
    public required string Boss { get; init; }
    /// <summary>Where it walks in (inline or a layout reference).</summary>
    public PointRef At { get; init; } = new float[] { 0f, 8f };
}

/// <summary>
/// The rules bosses that share a fight follow (<c>params.link</c> of a boss wave; brood.md "Phases"). When one dies, a window
/// starts for the rest: they take more damage, and if any is still up when it runs out, the rest are enraged: shorter pauses
/// and faster walking, never shorter wind-ups and never immune. The bosses themselves know nothing of it.
/// </summary>
public sealed record BossLinkParams
{
    /// <summary>Seconds to finish the rest, by players up when the first one dies. Someone going out makes it longer at once, never shorter.</summary>
    public Adaptive WindowSeconds { get; init; } = 10f;
    /// <summary>Extra damage the rest take during the window (joins the vulnerability pool and its cap).</summary>
    public float DamageTaken { get; init; } = 0.25f;
    /// <summary>The rest finish the attack they're in, then pause at least this long.</summary>
    public int PauseFrames { get; init; } = 60;
    /// <summary>Enraged: pauses between attacks × this.</summary>
    public float EnragedPauseScale { get; init; } = 0.7f;
    /// <summary>Enraged: walking speed × this (charges keep theirs).</summary>
    public float EnragedSpeedScale { get; init; } = 1.2f;
    /// <summary>Pauses between attacks × this for every boss in the fight.</summary>
    public Adaptive PauseScale { get; init; } = 1f;
    /// <summary>Attacks marked <c>big</c> that may run at once across the fight; a boss that finds none free picks something else.</summary>
    public Adaptive BigAttacks { get; init; } = 1f;

    internal void Validate(ParamValidation v)
    {
        Check(v, "link.windowSeconds", WindowSeconds, x => x > 0f, "must be > 0");
        Check(v, "link.pauseScale", PauseScale, x => x > 0f, "must be > 0");
        Check(v, "link.bigAttacks", BigAttacks, x => x >= 1f && x == MathF.Floor(x), "whole numbers >= 1");
        if (DamageTaken < 0f) v.Error("link.damageTaken", "must be >= 0");
        if (PauseFrames < 0) v.Error("link.pauseFrames", "must be >= 0");
        if (EnragedPauseScale is <= 0f or > 1f) v.Error("link.enragedPauseScale", "in (0, 1]");
        if (EnragedSpeedScale < 1f) v.Error("link.enragedSpeedScale", "must be >= 1");
    }

    private static void Check(ParamValidation v, string field, Adaptive a, Func<float, bool> ok, string message)
    {
        if (a.Kind == AdaptiveKind.ByPhase) v.Error(field, "a number, byUp or byRun (bosses in one fight have their own phases)");
        else if (a.Kind != AdaptiveKind.Plain && a.Values.Length != Simulation.SimConstants.MaxPlayers) v.Error(field, "needs one value per player count (1-4)");
        foreach (float x in a.All) if (!ok(x)) { v.Error(field, message); break; }
    }
}

/// <summary>Where a linked fight stands, for its objective: bosses up, the window (ticks left, -1 = none running) and whether the rest are enraged.</summary>
public readonly record struct BossLinkState(int Alive, int WindowLeft, bool Enraged);
