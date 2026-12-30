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
/// One shared phase of a fight with several parts. Parts are numbered as they come in: 0 = the wave's boss, then its partners.
/// Every part is in its own phase of the same number, and its HP can't fall below that part's next <c>fromHp</c> until the stage is over.
/// </summary>
public sealed record BossStageDef
{
    /// <summary>The stage is over when all of these are down to that (the last stage: when everything is dead). One that gets there early leaves.</summary>
    public int[] Needs { get; init; } = [];
    /// <summary>Parts that stay out of the way for the whole stage.</summary>
    public int[] Out { get; init; } = [];
    /// <summary>Parts of which only one is in at a time, for <see cref="TurnSeconds"/> each.</summary>
    public int[] Turns { get; init; } = [];
    public Adaptive TurnSeconds { get; init; } = 12f;
    /// <summary>They only take turns before this step of the ladder; from it on all of them are in.</summary>
    public string? TurnsBefore { get; init; }
    /// <summary>Everything leaves and nothing happens for this long before the stage starts (not before the first).</summary>
    public int BreatherFrames { get; init; } = 120;
    /// <summary>Pauses × this while only one part is left in.</summary>
    public float AlonePauseScale { get; init; } = 1f;
    public string? Notes { get; init; }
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
    /// <summary>
    /// Shared phases (retriever.md): the parts move from stage to stage together, by what the team has broken, with no kill window
    /// and no rage. Empty = each boss has only its own phases, and a death starts the window.
    /// </summary>
    public BossStageDef[] Stages { get; init; } = [];
    /// <summary>With <see cref="Stages"/>: adds stop once this share of the whole fight's HP is left (0 = never).</summary>
    public float CalmBelow { get; init; }

    internal void Validate(ParamValidation v, int members)
    {
        Check(v, "link.windowSeconds", WindowSeconds, x => x > 0f, "must be > 0");
        Check(v, "link.pauseScale", PauseScale, x => x > 0f, "must be > 0");
        Check(v, "link.bigAttacks", BigAttacks, x => x >= 1f && x == MathF.Floor(x), "whole numbers >= 1");
        if (CalmBelow is < 0f or >= 1f) v.Error("link.calmBelow", "a share of HP, 0 to 1");
        for (int i = 0; i < Stages.Length; i++)
        {
            BossStageDef s = Stages[i];
            foreach (int m in (int[])[.. s.Needs, .. s.Out, .. s.Turns])
                if (m < 0 || m >= members) { v.Error($"link.stages[{i}]", $"parts are numbered 0 to {members - 1}: the boss, then its partners"); break; }
            if (i < Stages.Length - 1 && s.Needs.Length == 0) v.Error($"link.stages[{i}].needs", "which parts must reach their next phase's HP before the fight moves on");
            foreach (int m in s.Needs) if (Array.IndexOf(s.Out, m) >= 0) v.Error($"link.stages[{i}].needs", "a part that sits out can't be hurt");
            if (s.BreatherFrames < 0) v.Error($"link.stages[{i}].breatherFrames", "must be >= 0");
            if (!(s.AlonePauseScale > 0f)) v.Error($"link.stages[{i}].alonePauseScale", "must be > 0");
            Check(v, $"link.stages[{i}].turnSeconds", s.TurnSeconds, x => x > 0f, "must be > 0");
        }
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
public readonly record struct BossLinkState(int Alive, int WindowLeft, bool Enraged, bool Calm = false);
