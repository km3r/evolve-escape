using System;
using Evolve.Core.Content;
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
    /// <summary>Per-thing meters (Hold: one per zone, 0–1). Allocated by the director on its first tick.</summary>
    public float[]? Meters;
}

/// <summary>A zone an objective shows this tick (Hold), for the HUD: centre, radius, fill 0–1.</summary>
public readonly record struct ObjectiveZone(float X, float Y, float Radius, float Fill, bool Goal = true);

/// <summary>An axis-aligned area (arena units): an arena feature's shape (sealed gas, a door segment). Edges count as inside.</summary>
public readonly record struct ObjectiveArea(float MinX, float MinY, float MaxX, float MaxY)
{
    public bool Contains(float x, float y) => x >= MinX && x <= MaxX && y >= MinY && y <= MaxY;
}

/// <summary>
/// What a director may do to the wave (M3 Issues 5–8): spawn and mark targets, read them back. Narrow on purpose, so a
/// new objective type stays a plug-in (rule 9) and never reaches into the world.
/// </summary>
public interface IObjectiveWorld
{
    int ElapsedTicks { get; }
    int PlayerCount { get; }
    /// <summary>The run's difficulty × player count (M4 Issue 4). Default: neutral.</summary>
    RunScaling Scaling => RunScaling.Neutral;
    int PlayersUp { get; }
    /// <summary>Up players who have been up at least <paramref name="ticks"/> (a revive restarts it; M5 Issue 5). Default: <see cref="PlayersUp"/>.</summary>
    int PlayersUpFor(int ticks) => PlayersUp;
    /// <summary>Spawn a marked elite target (with a random trait) inside the frame, at least <paramref name="minPlayerDistance"/>
    /// from every player, with <paramref name="hp"/> max HP. Returns its enemy ID.</summary>
    int SpawnTarget(string enemyId, float hp, float minPlayerDistance, float[][]? sockets = null, float rewardThreat = 0f);
    /// <summary>The wave's own spawn vents or gates (data), for objectives that weight them.</summary>
    System.Collections.Generic.IReadOnlyList<float[]> SpawnPoints { get; }
    /// <summary>The wave's alive cap at this player count (before any objective limit).</summary>
    int AliveCap { get; }
    /// <summary>Spend the spawn budget only every this many ticks (bursts); 0 = every tick.</summary>
    void SetSpawnBurst(int ticks);
    /// <summary>The zones shown this tick so far (Hold reads its own meters back).</summary>
    System.Collections.Generic.IReadOnlyList<ObjectiveZone> Zones { get; }
    /// <summary>Out, but a solo second wind brings them back: still in the wave (Escape must wait for them).</summary>
    bool IsReturningPlayer(int slot);
    /// <summary>Kills this wave (every kill, as the objective context counts them).</summary>
    int Kills { get; }
    /// <summary>Cap the wave's alive count from now on (Purge's crisp end); <c>int.MaxValue</c> lifts it.</summary>
    void LimitAlive(int maxAlive);
    /// <summary>Spawn plain enemies near a point (escorts).</summary>
    void SpawnNear(string enemyId, int count, int nearEnemyId, float radius);
    /// <summary>Marked targets still alive.</summary>
    int MarkedAlive { get; }
    /// <summary>Players inside a circle who aren't out (out bodies never count).</summary>
    int PlayersInside(float x, float y, float radius);
    /// <summary>Show a zone this tick (the HUD draws it). <paramref name="goal"/>: bots should head there.</summary>
    void ShowZone(float x, float y, float radius, float fill, bool goal = true);
    /// <summary>A spot for this tick that an enemy may sit down on (<c>behaviour/sit-on-spot</c>). Default: nobody does.</summary>
    void OfferSpot(float x, float y) { }
    /// <summary>The arena's half extents (units).</summary>
    (float HalfWidth, float HalfDepth) ArenaHalf { get; }
    /// <summary>
    /// The objective's arena features of one kind from now on (ADR-0004 §5, N1 Issue 6; replaces <c>SetGas</c> and
    /// <c>SetDoors</c>): an area only in <paramref name="on"/> is on, in both lists it is on and warned (about to drop),
    /// only in <paramref name="warning"/> it is warned (about to rise). <paramref name="with"/> overrides the kind's numbers
    /// (the gas's share, a door's push hit). Blocking kinds apply at once: bodies inside a rising wall are pushed out, a
    /// player pushed out takes the push hit (i-frames dodge it, the push still happens).
    /// </summary>
    void SetFeatures(string kind, System.Collections.Generic.IReadOnlyList<ObjectiveArea> on, System.Collections.Generic.IReadOnlyList<ObjectiveArea> warning, FeatureWith with = default);
    /// <summary>The current arena's layout sets, for params that refer to them (<see cref="PointsRef"/>). Default: none.</summary>
    System.Collections.Generic.IReadOnlyDictionary<string, ArenaLayoutDef>? Layouts => null;
    /// <summary>A player's position (any state).</summary>
    (float X, float Y) PlayerAt(int slot);
    bool IsUpPlayer(int slot);
    /// <summary>A 2P+ revive marker for this slot that can still be used (the team has a charge; M5). Default: none.</summary>
    bool ReviveMarkerOpen(int slot) => false;
    /// <summary>Lock a player on the pad: exited (no movement, invulnerable, still firing).</summary>
    void Exit(int slot);
    bool IsExited(int slot);
    /// <summary>Spawn a boss (HP by player count), marked. Returns its enemy ID.</summary>
    int SpawnBoss(string enemyId, float x, float y);
    /// <summary>The marked boss's HP share left (0 when dead or none).</summary>
    float BossHpShare(int enemyId);
    /// <summary>A boss's phase (0-based) and whether it's in its breather.</summary>
    int BossPhaseOf(int enemyId);
    bool InBreather(int enemyId);
    /// <summary>Spawn a plain objective target (not marked, e.g. a lit terminal). Returns its enemy ID.</summary>
    int SpawnUnmarked(string enemyId, float x, float y, float hp);
    /// <summary>Remove an objective target without effect (a terminal going dark).</summary>
    void Remove(int enemyId);
    /// <summary>Place a marked objective target (a vent) at a point with <paramref name="hp"/> max HP. Returns its enemy ID.</summary>
    int SpawnObjective(string enemyId, float x, float y, float hp);
    /// <summary>Marked targets (spawn order) and whether one is still up, for directors that track them one by one.</summary>
    int MarkedId(int index);
    bool IsUp(int enemyId);
    /// <summary>Where the wave's spawns come from from now on (empty = the arena edge), and a scale on the spawn budget.</summary>
    void SetSpawns(System.Collections.Generic.IReadOnlyList<(float X, float Y)> points, float scale);
    /// <summary>True when a player who isn't out is within <paramref name="radius"/> of a point.</summary>
    bool PlayerNear(float x, float y, float radius);
    ref Pcg32 Random { get; }
    /// <summary>Run a patterned boss's director track for this tick (ADR-0004 §7). Default: none.</summary>
    void TickBossDirector(int enemyId) { }
    /// <summary>The bosses marked so far fight as one group from here on (<see cref="BossLinkParams"/>).</summary>
    void LinkBosses(BossLinkParams link) { }
    /// <summary>Run the linked fight's window and rage for this tick.</summary>
    BossLinkState TickBossLink() => default;

    // ---- things the team protects (Ascend's engines, World.Guarded.cs)
    int Tick => ElapsedTicks;
    System.Collections.Generic.IReadOnlyList<GuardedState> Guarded => [];
    /// <summary>What hooked enemies take off this wave's progress together (0 = nothing).</summary>
    float Drag => 0f;
    void PlaceGuarded(GuardedState state) { }
    void SetGuarded(int index, GuardedState state) { }
    /// <summary>Throw every enemy within <paramref name="radius"/> of a point back from it.</summary>
    void PushEnemies(float x, float y, float radius, float distance) { }
    /// <summary>Announce a moment (<c>registries/cues.json</c>) for sound and visuals.</summary>
    void Cue(string cue, float x, float y, float value) { }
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
    /// <summary>Threat-equivalent XP and currency per base target (m3-wave-types.md: 20 × slotMult); at 3P+ the same
    /// total splits over the targets. Replaces the elite ×3 for targets; lost if they escape. 0 = the body's normal reward.</summary>
    public float RewardThreat { get; init; }
    /// <summary>Target sockets [x, y] (containment.md H1–H3), inline or a layout reference: a free one farthest from the team,
    /// ≥ minPlayerDistance from every player when possible. Empty = any open point inside the frame.</summary>
    public PointsRef Sockets { get; init; } = PointsRef.Empty;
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
        foreach (string e in p.TargetPool) if (!v.HasEnemy(e)) v.Error("targetPool", $"unknown enemy '{e}'");
        if (p.EscortEnemy != null && !v.HasEnemy(p.EscortEnemy)) v.Error("escortEnemy", $"unknown enemy '{p.EscortEnemy}'");
        if (Array.Exists(p.Sockets.Inline ?? [], so => so.Length != 2)) v.Error("sockets", "each socket is [x, y]");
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
        float[][] sockets = p.Sockets.Resolve(w.Layouts);
        int id = w.SpawnTarget(p.TargetPool[s.Spawned % p.TargetPool.Length], hpEach, p.MinPlayerDistance, sockets.Length > 0 ? sockets : null,
                               p.RewardThreat * baseCount / total);
        if (p.EscortEnemy != null) w.SpawnNear(p.EscortEnemy, Count(p.Escorts, w.PlayerCount), id, 2.5f);
        s.Spawned++;
        s.NextTick = w.ElapsedTicks + (int)(p.StaggerSeconds * SimConstants.TickRate);
    }

    protected override ObjectiveResult Evaluate(HuntParams p, in ObjectiveContext ctx)
    {
        int total = Count(p.Targets, ctx.PlayerCount);
        int dead = ctx.State.Spawned - ctx.MarkedAlive;
        if (ctx.State.Spawned >= total && ctx.MarkedAlive == 0) return new(ObjectiveStatus.Success, "Targets down", 1f);
        return new(ObjectiveStatus.Running, $"HUNT · TARGETS {dead} / {total}", dead / (float)total);
    }
}

public sealed record HoldParams
{
    /// <summary>Zone centres in arena units, inline or a layout reference (<c>{ "layout": "hold-zones" }</c>, N1 Issue 6).</summary>
    public required PointsRef Zones { get; init; }
    /// <summary>Seconds of full-rate charge for the whole wave.</summary>
    public float ChargeSeconds { get; init; } = 40f;
    /// <summary>Each zone's share of the charge by player count (1 zone: [1]; 2 zones: [0.5, 0.75, 0.75, 0.75]).</summary>
    public float[] ZoneShare { get; init; } = [1f];
    /// <summary>Zone radius by player count (1 value or 4).</summary>
    public float[] ZoneRadius { get; init; } = [3f, 3.5f, 4f, 4.5f];
    /// <summary>The rate's floor share: <c>base + (1 − base) × min(k, A) / A</c> (Q-098: 0.5).</summary>
    public float BaseShare { get; init; } = 0.5f;
    /// <summary>The wave's vent nearest each unfilled zone spawns this many times as often (m3-wave-types.md: ×2). 1 = off.</summary>
    public int UnfilledZoneVentWeight { get; init; } = 2;
    /// <summary>A revived player counts in A only after this long (they count in k at once; levels-and-bosses.md, 3–8 s).</summary>
    public float ReviveGraceSeconds { get; init; } = 5f;
}

/// <summary>
/// <c>objective/hold</c> (M3 Issue 6; m3-wave-types.md, Q-098): stand in the zones to charge them. One meter per zone, all
/// must fill; a full meter stays full and an empty zone holds its charge. Rate per zone with k players inside of A up:
/// <c>base + (1 − base) × min(k, A) / A</c>. Out players never count.
/// </summary>
public sealed class HoldObjective : ObjectiveType<HoldParams>, IObjectiveDirector
{
    public override string Id => "objective/hold";

    private static float Pick(float[] v, int players) => v.Length == 1 ? v[0] : v[Math.Clamp(players, 1, 4) - 1];

    protected override void Validate(HoldParams p, ParamValidation v)
    {
        if (p.Zones.Inline is float[][] zones && (zones.Length is < 1 or > 3 || Array.Exists(zones, z => z.Length != 2))) v.Error("zones", "1-3 zones, each [x, y]");
        if (!(p.ChargeSeconds > 0f)) v.Error("chargeSeconds", "must be > 0");
        if (p.ZoneShare.Length is not (1 or 4) || Array.Exists(p.ZoneShare, x => !(x > 0f))) v.Error("zoneShare", "1 value or 4, each > 0");
        if (p.ZoneRadius.Length is not (1 or 4) || Array.Exists(p.ZoneRadius, x => !(x > 0f))) v.Error("zoneRadius", "1 value or 4, each > 0");
        if (p.BaseShare is < 0f or > 1f) v.Error("baseShare", "must be 0-1");
    }

    public void Tick(object parameters, ref ObjectiveState s, IObjectiveWorld w)
    {
        var p = (HoldParams)parameters;
        float[][] zonesAt = p.Zones.Resolve(w.Layouts);
        s.Meters ??= new float[zonesAt.Length];
        float r = Pick(p.ZoneRadius, w.PlayerCount);
        // Q-060 / Q-155 (b): A = players up (a revived player after the grace), read live, for the rate and the zone share;
        // the meters keep their fill as a fraction. Zone radius stays by the run count.
        int a = Math.Max(1, w.PlayersUpFor((int)MathF.Round(p.ReviveGraceSeconds * SimConstants.TickRate)));
        float perTick = 1f / (p.ChargeSeconds * Pick(p.ZoneShare, a) * SimConstants.TickRate);
        for (int i = 0; i < zonesAt.Length; i++)
        {
            float x = zonesAt[i][0], y = zonesAt[i][1];
            int k = w.PlayersInside(x, y, r);
            if (k > 0 && s.Meters[i] < 1f)
                s.Meters[i] = MathF.Min(1f, s.Meters[i] + perTick * (p.BaseShare + (1f - p.BaseShare) * Math.Min(k, a) / a));
            w.ShowZone(x, y, r, s.Meters[i], goal: s.Meters[i] < 1f);
            if (s.Meters[i] < 1f) w.OfferSpot(x, y);
        }

        WeightVents((HoldParams)parameters, w);
    }
    /// <summary>Spawns favour the vent nearest each unfilled zone (pressure where the team must go).</summary>
    private static void WeightVents(HoldParams p, IObjectiveWorld w)
    {
        System.Collections.Generic.IReadOnlyList<float[]> pts = w.SpawnPoints;
        if (pts.Count == 0 || p.UnfilledZoneVentWeight <= 1) return;
        var list = new System.Collections.Generic.List<(float X, float Y)>();
        foreach (float[] pt in pts) list.Add((pt[0], pt[1]));
        foreach (ObjectiveZone z in w.Zones)
        {
            if (!z.Goal || z.Fill >= 1f) continue;
            int best = 0;
            float bestD = float.MaxValue;
            for (int i = 0; i < pts.Count; i++)
            {
                float dx = pts[i][0] - z.X, dy = pts[i][1] - z.Y, d = dx * dx + dy * dy;
                if (d < bestD) { bestD = d; best = i; }
            }
            for (int r = 1; r < p.UnfilledZoneVentWeight; r++) list.Add((pts[best][0], pts[best][1]));
        }
        w.SetSpawns(list, 1f);
    }


    protected override ObjectiveResult Evaluate(HoldParams p, in ObjectiveContext ctx)
    {
        float[]? m = ctx.State.Meters;
        if (m == null) return new(ObjectiveStatus.Running, "HOLD  0%", 0f);
        float sum = 0f;
        bool all = true;
        foreach (float v in m) { sum += v; all &= v >= 1f; }
        float avg = sum / m.Length;
        return all ? new(ObjectiveStatus.Success, "Zones charged", 1f)
                   : new(ObjectiveStatus.Running, $"HOLD  {MathF.Floor(avg * 100f):0}%", avg);
    }
}

public sealed record LockdownParams
{
    /// <summary>Vent sockets in arena units, inline or a layout reference (N1 Issue 6); the first N are used.</summary>
    public required PointsRef Sockets { get; init; }
    /// <summary>Vents by run player count (1 value or 4): Q-097, +1 at 3P+.</summary>
    public required int[] Vents { get; init; }
    /// <summary>Max HP per base vent at 1P; the total (× base count × hpMultiplier[N]) splits evenly over the vents.</summary>
    public required float VentHp { get; init; }
    public float[] HpMultiplier { get; init; } = [1f, 1.6f, 2.1f, 2.6f];
    public required string VentEnemy { get; init; }
    /// <summary>What the HUD calls them ("vents", "nests").</summary>
    public string TargetWord { get; init; } = "vents";
    /// <summary>Spawns scale by <c>floor + (1 − floor) × open / total</c>.</summary>
    public float OutputFloor { get; init; } = 0.4f;
    /// <summary>A vent with a player this close passes its spawns to the other open vents.</summary>
    public float QuietRadius { get; init; } = 4f;
    /// <summary>Vents spit their share in bursts this often (m3-wave-types.md: ~2.5 s). 0 = every tick.</summary>
    public float BurstSeconds { get; init; } = 2.5f;
}

/// <summary>
/// <c>objective/lockdown</c> (M3 Issue 7; m3-wave-types.md): shut every vent by damaging it. The wave's spawns come out of the
/// open vents, easing as vents shut; a camped vent passes its share to the others. Vents are objective targets
/// (interactions.md §11.2).
/// </summary>
public sealed class LockdownObjective : ObjectiveType<LockdownParams>, IObjectiveDirector
{
    public override string Id => "objective/lockdown";

    protected override void Validate(LockdownParams p, ParamValidation v)
    {
        if (p.Vents.Length is not (1 or 4) || Array.Exists(p.Vents, n => n < 1)) v.Error("vents", "1 value or 4, each >= 1");
        if (p.Sockets.Inline is float[][] sockets)
        {
            if (Array.Exists(sockets, s => s.Length != 2)) v.Error("sockets", "each socket is [x, y]");
            foreach (int n in p.Vents) if (n > sockets.Length) v.Error("vents", $"{n} vents but only {sockets.Length} sockets");
        }
        if (!(p.VentHp > 0f)) v.Error("ventHp", "must be > 0");
        if (p.HpMultiplier.Length != 4) v.Error("hpMultiplier", "needs 4 values (1-4 players)");
        if (!v.HasEnemy(p.VentEnemy)) v.Error("ventEnemy", $"unknown enemy '{p.VentEnemy}'");
        if (p.OutputFloor is < 0f or > 1f) v.Error("outputFloor", "must be 0-1");
    }

    public void Tick(object parameters, ref ObjectiveState s, IObjectiveWorld w)
    {
        var p = (LockdownParams)parameters;
        float[][] sockets = p.Sockets.Resolve(w.Layouts);
        int total = Math.Min(HuntObjective.Count(p.Vents, w.PlayerCount), sockets.Length);
        if (s.Spawned == 0)
        {
            float hpEach = p.VentHp * p.Vents[0] * p.HpMultiplier[Math.Clamp(w.PlayerCount, 1, 4) - 1] / total;
            for (int i = 0; i < total; i++) w.SpawnObjective(p.VentEnemy, sockets[i][0], sockets[i][1], hpEach);
            s.Spawned = total;
        }
        var open = new System.Collections.Generic.List<(float, float)>();
        var quiet = new System.Collections.Generic.List<(float, float)>();
        for (int i = 0; i < total; i++)
        {
            if (!w.IsUp(w.MarkedId(i))) continue;
            (float x, float y) = (sockets[i][0], sockets[i][1]);
            if (w.PlayerNear(x, y, p.QuietRadius)) quiet.Add((x, y)); else open.Add((x, y));
        }
        int up = open.Count + quiet.Count;
        if (open.Count == 0) open = quiet; // every open vent camped: they all keep spawning
        w.SetSpawns(open, p.OutputFloor + (1f - p.OutputFloor) * up / total);
        w.SetSpawnBurst((int)(p.BurstSeconds * SimConstants.TickRate));
    }

    protected override ObjectiveResult Evaluate(LockdownParams p, in ObjectiveContext ctx)
    {
        int total = HuntObjective.Count(p.Vents, ctx.PlayerCount);
        if (ctx.State.Spawned > 0 && ctx.MarkedAlive == 0) return new(ObjectiveStatus.Success, p.TargetWord == "vents" ? "All vents shut" : $"All {p.TargetWord} destroyed", 1f);
        int open = ctx.State.Spawned == 0 ? total : ctx.MarkedAlive;
        return new(ObjectiveStatus.Running, $"LOCKDOWN  {open} / {total} {p.TargetWord} {(p.TargetWord == "vents" ? "open" : "left")}", (total - open) / (float)total);
    }
}

public sealed record EscapeParams
{
    /// <summary>The exit pad's centre, inline or a layout reference. The gas comes from the far side along x and steps toward it.</summary>
    public required PointRef Pad { get; init; }
    /// <summary>The arena feature kind the sealed gas is (N1 Issue 6).</summary>
    public string GasFeature { get; init; } = EngineFeatures.Gas;
    /// <summary>What the HUD line calls it ("· gas 0:12").</summary>
    public string GasLabel { get; init; } = "gas";
    /// <summary>The arena feature kind the bulkheads are (N1 Issue 6).</summary>
    public string DoorFeature { get; init; } = EngineFeatures.Door;
    public int Steps { get; init; } = 4;
    public float StepSeconds { get; init; } = 12f;
    public int WarningTicks { get; init; } = 90;
    /// <summary>The pad opens once this many steps have sealed (the second-to-last: 3 of 4).</summary>
    public int PadOpensAfterStep { get; init; } = 3;
    public float GasMaxHpPerSecond { get; init; } = 0.15f;
    /// <summary>Pad radius by player count (1 value or 4).</summary>
    public float[] PadRadius { get; init; } = [2f, 2.5f, 3f, 3.5f];
    /// <summary>The alive cap scales by the open (unsealed) share of the arena, never below this (m3-wave-types.md: 40%).</summary>
    public float OpenAreaFloor { get; init; } = 0.4f;
    /// <summary>Bulkhead breakout (wave-types-pass.md §2.1, Q-125 B): full-depth doors across the gas axis, in order toward
    /// the pad. Each opens when its release panels are broken, or by force when the gas seals up to it. With bulkheads the
    /// lift opens when the last one opens (not on a timer). Empty = the timed pad (<see cref="PadOpensAfterStep"/>).</summary>
    public EscapeBulkhead[] Bulkheads { get; init; } = [];
    /// <summary>Release panels per bulkhead by run player count (1 value or 4): the first N of a bulkhead's sockets.</summary>
    public int[] Panels { get; init; } = [1, 1, 2, 2];
    public string PanelEnemy { get; init; } = "enemy/terminal";
    /// <summary>A bulkhead's total panel HP × this by player count, split evenly over its panels (Q-097 pattern).</summary>
    public float[] PanelHpMultiplier { get; init; } = [1f, 1.6f, 2.1f, 2.6f];
    /// <summary>Door depth along the gas axis (units).</summary>
    public float DoorThickness { get; init; } = 0.6f;
    /// <summary>A closed bulkhead is forced open once the sealed gas reaches within this of it.</summary>
    public float ForceOpenMargin { get; init; } = 1.5f;
}

/// <summary>One Escape bulkhead: its line on the gas axis, its panels' total HP at 1P and its panel sockets [x, y] on the
/// team's side (the first is the solo one).</summary>
public sealed record EscapeBulkhead
{
    public required float X { get; init; }
    public required float Hp { get; init; }
    public required float[][] Panels { get; init; }
}

/// <summary>
/// <c>objective/escape</c> (M3 Issue 8; m3-wave-types.md, interactions.md §11.5): gas seals the arena in steps toward an exit
/// pad, each step warned ahead. The pad opens after the second-to-last step; an up player on it is exited (locked,
/// invulnerable, still firing). The wave ends when every up player has exited. Pursuers come from the gas side.
/// </summary>
public sealed class EscapeObjective : ObjectiveType<EscapeParams>, IObjectiveDirector
{
    public override string Id => "objective/escape";

    protected override void Validate(EscapeParams p, ParamValidation v)
    {
        if (p.Pad.Inline is { Length: not 2 }) v.Error("pad", "[x, y]");
        if (!v.HasFeature(p.GasFeature)) v.Error("gasFeature", $"unknown feature kind '{p.GasFeature}'");
        if (!v.HasFeature(p.DoorFeature)) v.Error("doorFeature", $"unknown feature kind '{p.DoorFeature}'");
        float[] pad = p.Pad.Inline ?? [];
        if (p.Steps is < 1 or > 8) v.Error("steps", "must be 1-8");
        if (p.StepSeconds <= 0f) v.Error("stepSeconds", "must be > 0");
        if (p.WarningTicks < 60) v.Error("warningTicks", "the warning floor is 60 frames");
        if (p.PadOpensAfterStep < 0 || p.PadOpensAfterStep > p.Steps) v.Error("padOpensAfterStep", "must be 0..steps");
        if (p.GasMaxHpPerSecond is <= 0f or > 1f) v.Error("gasMaxHpPerSecond", "must be above 0, at most 1");
        if (p.PadRadius.Length is not (1 or 4)) v.Error("padRadius", "1 value or 4");
        if (p.Bulkheads.Length == 0) return;
        if (p.Panels.Length is not (1 or 4) || Array.Exists(p.Panels, n => n < 1)) v.Error("panels", "1 value or 4, each >= 1");
        if (p.PanelHpMultiplier.Length != 4) v.Error("panelHpMultiplier", "needs 4 values (1-4 players)");
        if (!v.HasEnemy(p.PanelEnemy)) v.Error("panelEnemy", $"unknown enemy '{p.PanelEnemy}'");
        if (!(p.DoorThickness > 0f) || p.ForceOpenMargin < 0f) v.Error("doorThickness", "doorThickness > 0, forceOpenMargin >= 0");
        int most = 0;
        foreach (int n in p.Panels) most = Math.Max(most, n);
        float dir = pad.Length == 2 && pad[0] < 0f ? -1f : 1f, last = float.NegativeInfinity;
        foreach (EscapeBulkhead b in p.Bulkheads)
        {
            if (!(b.Hp > 0f)) v.Error("bulkheads", "hp must be > 0");
            if (b.Panels.Length < most || Array.Exists(b.Panels, so => so.Length != 2)) v.Error("bulkheads", $"each needs >= {most} panel sockets [x, y]");
            if (dir * b.X <= last) v.Error("bulkheads", "in order toward the pad");
            last = dir * b.X;
            if (pad.Length == 2 && dir * b.X >= dir * pad[0]) v.Error("bulkheads", "every bulkhead sits before the pad");
        }
    }

    private static float Radius(EscapeParams p, int players) => p.PadRadius.Length == 1 ? p.PadRadius[0] : p.PadRadius[Math.Clamp(players, 1, 4) - 1];

    /// <summary>Gas bounds after <paramref name="steps"/> steps: from the far edge toward the pad along x.</summary>
    private static ObjectiveArea Sealed(EscapeParams p, float[] pad, IObjectiveWorld w, int steps, float radius)
    {
        (float hw, float hd) = w.ArenaHalf;
        float dir = pad[0] >= 0f ? 1f : -1f, far = -dir * hw, stop = pad[0] - dir * (radius + 0.5f);
        float front = far + (stop - far) * steps / p.Steps;
        return dir > 0f ? new ObjectiveArea(-hw, -hd, front, hd) : new ObjectiveArea(front, -hd, hw, hd);
    }

    public void Tick(object parameters, ref ObjectiveState s, IObjectiveWorld w)
    {
        var p = (EscapeParams)parameters;
        float[] pad = p.Pad.Resolve(w.Layouts);
        float r = Radius(p, w.PlayerCount);
        int stepTicks = (int)(p.StepSeconds * SimConstants.TickRate);
        while (s.Counter < p.Steps && w.ElapsedTicks >= (s.Counter + 1) * stepTicks) s.Counter++;
        var gas = new System.Collections.Generic.List<ObjectiveArea>();
        var warn = new System.Collections.Generic.List<ObjectiveArea>();
        if (s.Counter > 0) gas.Add(Sealed(p, pad, w, s.Counter, r));
        // The warning × the difficulty starts earlier; the seal doesn't move. It never starts before the wave start or the
        // previous seal (G08).
        int warnFrom = Math.Max(s.Counter * stepTicks, (s.Counter + 1) * stepTicks - w.Scaling.Warning(p.WarningTicks));
        if (s.Counter < p.Steps && w.ElapsedTicks >= warnFrom) warn.Add(Sealed(p, pad, w, s.Counter + 1, r));
        w.SetFeatures(p.GasFeature, gas, warn, new FeatureWith(Damage: p.GasMaxHpPerSecond));
        bool bulkheads = p.Bulkheads.Length > 0;
        float dir = pad[0] >= 0f ? 1f : -1f;
        // The sealed front's inner edge (the far edge before the first step).
        float gasFront = gas.Count > 0 ? (dir > 0f ? gas[0].MaxX : gas[0].MinX) : -dir * w.ArenaHalf.HalfWidth;
        float doorLine = bulkheads ? Breakout(p, pad, ref s, w, gasFront) : float.NaN;
        bool open = bulkheads ? float.IsNaN(doorLine) : s.Counter >= p.PadOpensAfterStep;
        // Timed pad: shown from the start. Bulkheads: no ring until the lift opens (a ring that does nothing reads as the goal).
        if (open || !bulkheads) w.ShowZone(pad[0], pad[1], r, open ? 1f : 0f, goal: true);
        int remaining = 0;
        for (int slot = 0; slot < SimConstants.MaxPlayers; slot++)
        {
            if (w.IsReturningPlayer(slot)) { remaining++; continue; } // a solo second wind: not done until they stand up and exit
            if (!w.IsUpPlayer(slot)) continue;
            (float x, float y) = w.PlayerAt(slot);
            float dx = x - pad[0], dy = y - pad[1];
            if (open && !w.IsExited(slot) && dx * dx + dy * dy <= r * r) w.Exit(slot);
            if (!w.IsExited(slot)) remaining++;
        }
        s.Spawned = remaining;
        s.Charge = open ? 1f : 0f;
        // Pursuers come from the gas side: just inside the gas front.
        ObjectiveArea front = gas.Count > 0 ? gas[0] : Sealed(p, pad, w, 0, r);
        float fx = pad[0] >= 0f ? front.MaxX - 1f : front.MinX + 1f;
        (float _, float hd) = w.ArenaHalf;
        var spawns = new System.Collections.Generic.List<(float X, float Y)> { (fx, -hd * 0.6f), (fx, 0f), (fx, hd * 0.6f) };
        // Bulkheads: the wall vents in the open stretch ahead (past the gas, before the first closed door) join in, so an
        // opened door can let pursuers in from the front too.
        if (bulkheads)
            foreach (float[] pt in w.SpawnPoints)
                if (dir * pt[0] > dir * gasFront && (float.IsNaN(doorLine) || dir * pt[0] < dir * doorLine)) spawns.Add((pt[0], pt[1]));
        w.SetSpawns(spawns, 1f);
        // Fewer chasers as the arena closes (the open share of its width), never below the floor.
        (float hw2, float _) = w.ArenaHalf;
        float sealedW = gas.Count > 0 ? gas[0].MaxX - gas[0].MinX : 0f;
        float openShare = Math.Clamp(1f - sealedW / MathF.Max(1f, 2f * hw2), 0f, 1f);
        w.LimitAlive(Math.Max(1, (int)(w.AliveCap * MathF.Max(p.OpenAreaFloor, openShare))));
    }

    /// <summary>
    /// Bulkheads (wave-types-pass.md §2.1): light the next closed bulkhead's panels; open it when they're all broken or when
    /// the gas front reaches it (its panels go dark); keep the rest closed. Meters[i] = 1 once bulkhead i is open; NextTick =
    /// bulkheads whose panels have spawned. Returns the first closed bulkhead's line, or NaN when all are open.
    /// </summary>
    private static float Breakout(EscapeParams p, float[] pad, ref ObjectiveState s, IObjectiveWorld w, float gasFront)
    {
        int k = p.Bulkheads.Length, n = HuntObjective.Count(p.Panels, w.PlayerCount);
        s.Meters ??= new float[k];
        float dir = pad[0] >= 0f ? 1f : -1f;
        int opened = 0;
        while (opened < k && s.Meters[opened] >= 1f) opened++;
        while (opened < k)
        {
            EscapeBulkhead b = p.Bulkheads[opened];
            if (s.NextTick <= opened)
            {
                float hpEach = b.Hp * p.Panels[0] * p.PanelHpMultiplier[Math.Clamp(w.PlayerCount, 1, 4) - 1] / n;
                for (int j = 0; j < n; j++) w.SpawnObjective(p.PanelEnemy, b.Panels[j][0], b.Panels[j][1], hpEach);
                s.NextTick = opened + 1;
            }
            bool broken = true;
            for (int j = 0; j < n; j++) broken &= !w.IsUp(w.MarkedId(opened * n + j));
            bool forced = dir * gasFront >= dir * b.X - p.ForceOpenMargin;
            if (!broken && !forced) break;
            if (!broken) for (int j = 0; j < n; j++) w.Remove(w.MarkedId(opened * n + j)); // emergency release: panels go dark
            s.Meters[opened] = 1f;
            opened++;
        }
        float hd = w.ArenaHalf.HalfDepth, t = p.DoorThickness * 0.5f;
        var closed = new System.Collections.Generic.List<ObjectiveArea>();
        for (int i = opened; i < k; i++) closed.Add(new ObjectiveArea(p.Bulkheads[i].X - t, -hd, p.Bulkheads[i].X + t, hd));
        w.SetFeatures(p.DoorFeature, closed, [], new FeatureWith(SolidDamage: 0f)); // bulkheads push out without a hit
        return opened < k ? p.Bulkheads[opened].X : float.NaN;
    }

    protected override ObjectiveResult Evaluate(EscapeParams p, in ObjectiveContext ctx)
    {
        bool open = ctx.State.Charge >= 1f;
        if (open && ctx.State.Spawned == 0 && ctx.PlayersUp > 0) return new(ObjectiveStatus.Success, "Escaped", 1f);
        if (!open && p.Bulkheads.Length > 0)
        {
            int k = p.Bulkheads.Length, done = 0;
            if (ctx.State.Meters is float[] m) foreach (float v in m) if (v >= 1f) done++;
            int next = Math.Max(0, (ctx.State.Counter + 1) * (int)(p.StepSeconds * SimConstants.TickRate) - ctx.ElapsedTicks);
            int secs = (int)MathF.Ceiling(next / (float)SimConstants.TickRate);
            string gasIn = ctx.State.Counter < p.Steps ? $" · {p.GasLabel} {secs / 60}:{secs % 60:00}" : "";
            return new(ObjectiveStatus.Running, $"ESCAPE · OPEN BULKHEAD {Math.Min(done + 1, k)} / {k}{gasIn}", done / (float)k * 0.5f);
        }
        if (!open)
        {
            int next = Math.Max(0, (ctx.State.Counter + 1) * (int)(p.StepSeconds * SimConstants.TickRate) - ctx.ElapsedTicks);
            int secs = (int)MathF.Ceiling(next / (float)SimConstants.TickRate);
            return new(ObjectiveStatus.Running, $"ESCAPE · SEAL {ctx.State.Counter} / {p.Steps} · next {secs / 60}:{secs % 60:00}",
                       ctx.State.Counter / (float)p.Steps * 0.5f);
        }
        int exited = ctx.PlayersUp - ctx.State.Spawned;
        return new(ObjectiveStatus.Running, $"ESCAPE · PAD OPEN · {Math.Max(0, exited)} / {ctx.PlayersUp} on the lift", 0.5f + 0.5f * Math.Max(0, exited) / Math.Max(1, ctx.PlayersUp));
    }
}

public sealed record BossWaveParams
{
    public required string Boss { get; init; }
    /// <summary>Where it walks in (inline or a layout reference).</summary>
    public PointRef At { get; init; } = new float[] { 0f, 8f };
    /// <summary>Add spawn points (the gates), inline or a layout reference; empty = the arena edge.</summary>
    public PointsRef Gates { get; init; } = PointsRef.Empty;
    /// <summary>More bosses in the same fight; they need a <see cref="Link"/>. The wave is won when all of them are dead.</summary>
    public BossPartner[] Partners { get; init; } = [];
    public BossLinkParams? Link { get; init; }
}

/// <summary>
/// <c>objective/boss</c> (M3 Issue 13): a mini-boss or biome boss wave. The boss walks in at the start; adds come from the
/// gates out of the wave's budget; the wave ends when the boss dies. At the hard limit it withdraws: the wave fails and the
/// run goes on (Q-094; the wave-end cleanup takes it away).
/// </summary>
public sealed class BossObjective : ObjectiveType<BossWaveParams>, IObjectiveDirector
{
    public override string Id => "objective/boss";

    protected override void Validate(BossWaveParams p, ParamValidation v)
    {
        if (!v.HasEnemy(p.Boss)) v.Error("boss", $"unknown enemy '{p.Boss}'");
        if (p.At.Inline is { Length: not 2 }) v.Error("at", "[x, y]");
        if (Array.Exists(p.Gates.Inline ?? [], g => g.Length != 2)) v.Error("gates", "each gate is [x, y]");
        for (int i = 0; i < p.Partners.Length; i++)
        {
            if (!v.HasEnemy(p.Partners[i].Boss)) v.Error($"partners[{i}].boss", $"unknown enemy '{p.Partners[i].Boss}'");
            if (p.Partners[i].At.Inline is { Length: not 2 }) v.Error($"partners[{i}].at", "[x, y]");
        }
        if (p.Partners.Length > 0 != (p.Link != null)) v.Error("link", "partners and link go together");
        p.Link?.Validate(v, p.Partners.Length + 1);
    }

    public void Tick(object parameters, ref ObjectiveState s, IObjectiveWorld w)
    {
        var p = (BossWaveParams)parameters;
        if (s.Spawned == 0)
        {
            float[] at = p.At.Resolve(w.Layouts);
            w.SpawnBoss(p.Boss, at[0], at[1]);
            foreach (BossPartner more in p.Partners)
            {
                float[] there = more.At.Resolve(w.Layouts);
                w.SpawnBoss(more.Boss, there[0], there[1]);
            }
            if (p.Link != null) w.LinkBosses(p.Link);
            s.Spawned = 1;
            var gates = new System.Collections.Generic.List<(float, float)>();
            foreach (float[] g in p.Gates.Resolve(w.Layouts)) gates.Add((g[0], g[1]));
            if (gates.Count > 0) w.SetSpawns(gates, 1f);
        }
        int boss = w.MarkedId(0);
        if (w.IsUp(boss)) w.TickBossDirector(boss); // its director track (ADR-0004 §7: terminals, doors, vents), if it has one
        s.Charge = w.BossHpShare(boss);
        if (p.Link == null) return;
        for (int i = 1; i <= p.Partners.Length; i++)
        {
            if (w.IsUp(w.MarkedId(i))) w.TickBossDirector(w.MarkedId(i));
            s.Charge += w.BossHpShare(w.MarkedId(i));
        }
        s.Charge /= p.Partners.Length + 1;
        BossLinkState link = w.TickBossLink();
        if (link.Calm) w.LimitAlive(0); // nothing more comes near the end
        (s.Counter, s.NextTick, s.Spawned) = (link.Alive, link.WindowLeft, link.Enraged ? 2 : 1);
    }

    /// <summary>A linked fight's line (pause, telemetry): how many are left, the window, the rage.</summary>
    private static string LinkText(int bosses, in ObjectiveState s) =>
        s.Spawned == 2 ? "ENRAGED · FINISH IT"
        : s.NextTick >= 0 ? $"FINISH THE OTHER · {(s.NextTick + SimConstants.TickRate - 1) / SimConstants.TickRate}"
        : bosses == 2 ? "DEFEAT BOTH" : $"DEFEAT ALL {bosses}";

    protected override ObjectiveResult Evaluate(BossWaveParams p, in ObjectiveContext ctx)
    {
        if (ctx.State.Spawned > 0 && ctx.MarkedAlive == 0) return new(ObjectiveStatus.Success, ctx.Director?.SuccessText ?? "Boss down", 1f);
        if (ctx.Director is Patterns.DirectorStatus d && d.Text.Length > 0) return new(ObjectiveStatus.Running, d.Text, -1f, d.Sync); // the director's line (the sync row)
        return new(ObjectiveStatus.Running, p.Link != null ? LinkText(p.Partners.Length + 1, ctx.State) : "DEFEAT THE BOSS", 1f - ctx.State.Charge);
    }
}
