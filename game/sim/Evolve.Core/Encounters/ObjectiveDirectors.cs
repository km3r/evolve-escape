using System;
using Evolve.Core.Effects;
using Evolve.Core.Simulation;

namespace Evolve.Core.Encounters;

/// <summary>
/// An objective's own state for one wave (M3): a few counters the world keeps, resets at wave start and hashes. Directors
/// write it in <see cref="IObjectiveDirector.Tick"/>; <see cref="IObjectiveType.Evaluate"/> reads it via the context.
/// </summary>
public struct ObjectiveState
{
    public int Spawned;
    public int NextTick;
    public int Counter;
    public float Charge;
}

/// <summary>
/// What a director may do to the wave (M3 Issues 5–8): spawn and mark targets, read them back. Narrow on purpose, so a
/// new objective type stays a plug-in (rule 9) and never reaches into the world.
/// </summary>
public interface IObjectiveWorld
{
    int ElapsedTicks { get; }
    int PlayerCount { get; }
    int PlayersUp { get; }
    /// <summary>Spawn a marked elite target (with a random trait) inside the frame, at least <paramref name="minPlayerDistance"/>
    /// from every player, with <paramref name="hp"/> max HP. Returns its enemy ID.</summary>
    int SpawnTarget(string enemyId, float hp, float minPlayerDistance);
    /// <summary>Spawn plain enemies near a point (escorts).</summary>
    void SpawnNear(string enemyId, int count, int nearEnemyId, float radius);
    /// <summary>Marked targets still alive.</summary>
    int MarkedAlive { get; }
    ref Pcg32 Random { get; }
}

/// <summary>An objective that also acts each tick (spawns, timers). Optional: pure objectives like Survive don't need it.</summary>
public interface IObjectiveDirector
{
    void Tick(object parameters, ref ObjectiveState state, IObjectiveWorld world);
}

public sealed record HuntParams
{
    /// <summary>Targets by run player count (1 value or 4): Q-097, more things at 3P+.</summary>
    public required int[] Targets { get; init; }
    /// <summary>Max HP per base target at 1P; the total (× base count × hpMultiplier[N]) splits evenly over the targets.</summary>
    public required float TargetHp { get; init; }
    public float[] HpMultiplier { get; init; } = [1f, 1.6f, 2.1f, 2.6f];
    /// <summary>Enemy bodies, in order (elite Brute, then Guard …).</summary>
    public required string[] TargetPool { get; init; }
    public float FirstSeconds { get; init; } = 4f;
    /// <summary>The next target comes this long after the last, or at once when the last one dies.</summary>
    public float StaggerSeconds { get; init; } = 12f;
    public float MinPlayerDistance { get; init; } = 10f;
    public string? EscortEnemy { get; init; }
    /// <summary>Escorts per target by player count (1 value or 4).</summary>
    public int[] Escorts { get; init; } = [0];
}

/// <summary>
/// <c>objective/hunt</c> (M3 Issue 5; m3-wave-types.md): kill the marked elite target(s). They stagger in (the first at
/// a few seconds, then every stagger or when the last dies), spawn inside the frame away from players, and the wave ends
/// when every target is dead. More players: more targets, same total HP (Q-097).
/// </summary>
public sealed class HuntObjective : ObjectiveType<HuntParams>, IObjectiveDirector
{
    public override string Id => "objective/hunt";

    public static int Count(int[] values, int players) => values.Length == 1 ? values[0] : values[Math.Clamp(players, 1, 4) - 1];

    protected override void Validate(HuntParams p, ParamValidation v)
    {
        if (p.Targets.Length is not (1 or 4) || Array.Exists(p.Targets, t => t < 1)) v.Error("targets", "1 value or 4, each >= 1");
        if (!(p.TargetHp > 0f)) v.Error("targetHp", "must be > 0");
        if (p.HpMultiplier.Length != 4) v.Error("hpMultiplier", "needs 4 values (1-4 players)");
        if (p.TargetPool.Length == 0) v.Error("targetPool", "needs at least one enemy");
        foreach (string e in p.TargetPool) if (!v.HasId(e)) v.Error("targetPool", $"unknown enemy '{e}'");
        if (p.EscortEnemy != null && !v.HasId(p.EscortEnemy)) v.Error("escortEnemy", $"unknown enemy '{p.EscortEnemy}'");
        if (p.Escorts.Length is not (1 or 4)) v.Error("escorts", "1 value or 4");
        if (p.StaggerSeconds <= 0f || p.FirstSeconds < 0f) v.Error("staggerSeconds", "stagger > 0, first >= 0");
    }

    public void Tick(object parameters, ref ObjectiveState s, IObjectiveWorld w)
    {
        var p = (HuntParams)parameters;
        int total = Count(p.Targets, w.PlayerCount);
        if (s.Spawned >= total) return;
        if (s.Spawned == 0 && s.NextTick == 0) s.NextTick = (int)(p.FirstSeconds * SimConstants.TickRate);
        bool lastDead = s.Spawned > 0 && w.MarkedAlive == 0;
        if (w.ElapsedTicks < s.NextTick && !lastDead) return;
        int baseCount = p.Targets[0];
        float hpEach = p.TargetHp * baseCount * p.HpMultiplier[Math.Clamp(w.PlayerCount, 1, 4) - 1] / total;
        int id = w.SpawnTarget(p.TargetPool[s.Spawned % p.TargetPool.Length], hpEach, p.MinPlayerDistance);
        if (p.EscortEnemy != null) w.SpawnNear(p.EscortEnemy, Count(p.Escorts, w.PlayerCount), id, 2.5f);
        s.Spawned++;
        s.NextTick = w.ElapsedTicks + (int)(p.StaggerSeconds * SimConstants.TickRate);
    }

    protected override ObjectiveResult Evaluate(HuntParams p, in ObjectiveContext ctx)
    {
        int total = Count(p.Targets, ctx.PlayerCount);
        int dead = ctx.State.Spawned - ctx.MarkedAlive;
        if (ctx.State.Spawned >= total && ctx.MarkedAlive == 0) return new(ObjectiveStatus.Success, "Targets down", 1f);
        return new(ObjectiveStatus.Running, $"HUNT  {dead} / {total}", dead / (float)total);
    }
}
