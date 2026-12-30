using System;
using System.Collections.Generic;
using Evolve.Core.Content;
using Evolve.Core.Effects;
using Evolve.Core.Simulation;

namespace Evolve.Core.Encounters;

public sealed record AscendParams
{
    /// <summary>Seconds of climb with every engine running. Kills never shorten it.</summary>
    public float ClimbSeconds { get; init; } = 45f;
    /// <summary>Floors the HUD counts down over the climb.</summary>
    public int Floors { get; init; } = 12;
    /// <summary>Engine centres by player count: alone, two or three players, four.</summary>
    public required PointsRef EnginesSolo { get; init; }
    public PointsRef EnginesTeam { get; init; } = PointsRef.Empty;
    public PointsRef EnginesFour { get; init; } = PointsRef.Empty;
    /// <summary>The feature kind that makes an engine solid.</summary>
    public required string EngineFeature { get; init; }
    public float EngineWidth { get; init; } = 4f;
    public float EngineDepth { get; init; } = 3f;
    public float EngineHp { get; init; } = 100f;
    /// <summary>It mends itself after this long untouched, this fast.</summary>
    public float RepairDelaySeconds { get; init; } = 3f;
    public float RepairPerSecond { get; init; } = 10f;
    /// <summary>The lift never climbs slower than this share while any engine runs.</summary>
    public float SlowestShare { get; init; } = 0.5f;
    /// <summary>Stand this close to a stopped engine for this long to start it; two players take half, three or more a third.</summary>
    public float RestartRadius { get; init; } = 4f;
    public float RestartSeconds { get; init; } = 3f;
    /// <summary>Its HP share when it starts again, how long nothing can hurt it, and the blast that clears its sides.</summary>
    public float RestartHpShare { get; init; } = 0.6f;
    public float RestartSafeSeconds { get; init; } = 8f;
    public float RestartPushRadius { get; init; } = 5f;
    public float RestartPush { get; init; } = 4f;
    /// <summary>After this much standing still in one wave an engine starts by itself and can't be stopped again.</summary>
    public float EmergencySeconds { get; init; } = 20f;
    /// <summary>The lift passes a landing this often; enemies board from that side only.</summary>
    public float CallSeconds { get; init; } = 9f;
    /// <summary>Sides open per call by player count, and how many more in the last call.</summary>
    public int[] SidesOpen { get; init; } = [1, 1, 1, 2];
    public int LastCallExtra { get; init; } = 1;
    public PointsRef North { get; init; } = PointsRef.Empty;
    public PointsRef East { get; init; } = PointsRef.Empty;
    public PointsRef South { get; init; } = PointsRef.Empty;
    public PointsRef West { get; init; } = PointsRef.Empty;
    /// <summary>Where a Ballast may sit down; points inside or against an engine of this player count don't count.</summary>
    public PointsRef SitSpots { get; init; } = PointsRef.Empty;

    internal PointsRef EnginesFor(int players) => players >= 4 && !EnginesFour.IsEmpty ? EnginesFour : players >= 2 && !EnginesTeam.IsEmpty ? EnginesTeam : EnginesSolo;
}

/// <summary>
/// <c>objective/ascend</c> (long-lift.md): the lift climbs while its engines run; the wave is won at the top. Enemies stop
/// engines, players start them again by standing beside them. Stopping costs time, never the run. Enemies board from one
/// side at a time, so the fight is on the way to the engine and not at it.
/// </summary>
public sealed class AscendObjective : ObjectiveType<AscendParams>, IObjectiveDirector
{
    public override string Id => "objective/ascend";

    // ObjectiveState: Charge = seconds climbed; NextTick = the next side call; Spawned = calls so far; Counter = ticks stood still;
    // Meters = [first side, second side (-1 = none), engines running, engines, the worst running engine's HP share, what hooked enemies slow it by].
    private const int Side = 0, Side2 = 1, Running = 2, Engines = 3, Worst = 4, Slowed = 5;
    /// <summary>The HUD line says how much the worst engine has left once it has lost this much: it can be off the screen.</summary>
    private const float Untouched = 0.95f;

    protected override void Validate(AscendParams p, ParamValidation v)
    {
        if (!(p.ClimbSeconds > 0f)) v.Error("climbSeconds", "must be > 0");
        if (p.Floors < 1) v.Error("floors", "must be >= 1");
        if (p.EnginesSolo.IsEmpty) v.Error("enginesSolo", "needs at least one engine");
        if (!(p.EngineWidth > 0f) || !(p.EngineDepth > 0f) || !(p.EngineHp > 0f)) v.Error("engineHp", "size and HP must be > 0");
        if (!(p.RestartSeconds > 0f) || !(p.RestartRadius > 0f)) v.Error("restartSeconds", "must be > 0");
        if (p.RestartHpShare is <= 0f or > 1f) v.Error("restartHpShare", "must be above 0, at most 1");
        if (p.SlowestShare is < 0f or > 1f) v.Error("slowestShare", "must be 0-1");
        if (!(p.CallSeconds > 0f)) v.Error("callSeconds", "must be > 0");
        if (p.SidesOpen.Length is not (1 or 4) || Array.Exists(p.SidesOpen, n => n is < 1 or > 2)) v.Error("sidesOpen", "1 value or 4, each 1 or 2");
    }

    public void Tick(object parameters, ref ObjectiveState s, IObjectiveWorld w)
    {
        var p = (AscendParams)parameters;
        if (s.Meters == null)
        {
            float[][] at = p.EnginesFor(w.PlayerCount).Resolve(w.Layouts);
            var bodies = new List<ObjectiveArea>();
            foreach (float[] e in at)
            {
                w.PlaceGuarded(new GuardedState { X = e[0], Y = e[1], HalfW = p.EngineWidth / 2f, HalfD = p.EngineDepth / 2f, Hp = p.EngineHp, MaxHp = p.EngineHp, Running = true, LastHurt = -1 });
                bodies.Add(new ObjectiveArea(e[0] - p.EngineWidth / 2f, e[1] - p.EngineDepth / 2f, e[0] + p.EngineWidth / 2f, e[1] + p.EngineDepth / 2f));
            }
            w.SetFeatures(p.EngineFeature, bodies, []);
            s.Meters = [-1f, -1f, at.Length, at.Length, 1f, 0f];
        }
        foreach (float[] at in p.SitSpots.IsEmpty ? [] : p.SitSpots.Resolve(w.Layouts))
        {
            bool free = true;
            foreach (GuardedState g in w.Guarded) free &= g.Edge(at[0], at[1]).Distance >= 1f;
            if (free) w.OfferSpot(at[0], at[1]);
        }
        Call(p, ref s, w);
        int running = TickEngines(p, ref s, w);
        s.Meters![Running] = running;
        s.Meters[Worst] = 1f;
        foreach (GuardedState g in w.Guarded) if (g.Running && g.MaxHp > 0f) s.Meters[Worst] = MathF.Min(s.Meters[Worst], g.Hp / g.MaxHp);
        float engines = s.Meters[Engines] == 0f ? 1f : running / s.Meters[Engines];
        float speed = engines <= 0f ? 0f : MathF.Max(p.SlowestShare, engines - w.Drag);
        s.Meters[Slowed] = MathF.Max(0f, engines - speed);
        s.Charge += speed / SimConstants.TickRate;
    }

    private static int TickEngines(AscendParams p, ref ObjectiveState s, IObjectiveWorld w)
    {
        int running = 0, now = w.Tick;
        for (int i = 0; i < w.Guarded.Count; i++)
        {
            GuardedState g = w.Guarded[i];
            if (g.Running && g.Hp <= 0f)
            {
                (g.Running, g.Restart) = (false, 0f);
                w.Cue(EngineCues.EngineStopped, g.X, g.Y, i);
            }
            else if (g.Running && g.Hp < g.MaxHp && now - g.LastHurt >= p.RepairDelaySeconds * SimConstants.TickRate)
                g.Hp = MathF.Min(g.MaxHp, g.Hp + p.RepairPerSecond / SimConstants.TickRate);
            if (!g.Running)
            {
                int k = Math.Min(3, w.PlayersInside(g.X, g.Y, p.RestartRadius));
                float step = 1f / (p.RestartSeconds * SimConstants.TickRate);
                g.Restart = k > 0 ? MathF.Min(1f, g.Restart + step * k) : MathF.Max(0f, g.Restart - step * 0.25f); // stepping out to dodge costs little
                if (g.Restart < 1f) w.ShowZone(g.X, g.Y, p.RestartRadius, g.Restart);
                else Start(p, ref g, w, i, now + (int)(p.RestartSafeSeconds * SimConstants.TickRate));
            }
            if (g.Running) running++;
            w.SetGuarded(i, g);
        }
        if (running > 0 || w.Guarded.Count == 0) return running;
        // Standing still: after a while the emergency power takes over, so a wave always ends.
        if (++s.Counter < p.EmergencySeconds * SimConstants.TickRate) return 0;
        GuardedState first = w.Guarded[0];
        Start(p, ref first, w, 0, int.MaxValue);
        w.SetGuarded(0, first);
        return 1;
    }

    private static void Start(AscendParams p, ref GuardedState g, IObjectiveWorld w, int index, int safeUntil)
    {
        (g.Running, g.Restart, g.Hp, g.SafeUntil) = (true, 0f, g.MaxHp * p.RestartHpShare, safeUntil);
        w.PushEnemies(g.X, g.Y, p.RestartPushRadius, p.RestartPush);
        w.Cue(EngineCues.EngineStarted, g.X, g.Y, index);
    }

    /// <summary>The lift passes the next landing: enemies come from that side (never the same one twice in a row).</summary>
    private static void Call(AscendParams p, ref ObjectiveState s, IObjectiveWorld w)
    {
        if (w.ElapsedTicks < s.NextTick) return;
        PointsRef[] refs = [p.North, p.East, p.South, p.West];
        var sides = new List<int>();
        for (int i = 0; i < refs.Length; i++) if (!refs[i].IsEmpty) sides.Add(i);
        s.NextTick = w.ElapsedTicks + (int)(p.CallSeconds * SimConstants.TickRate);
        if (sides.Count == 0) return;
        bool last = s.Charge + p.CallSeconds >= p.ClimbSeconds;
        int open = (p.SidesOpen.Length == 1 ? p.SidesOpen[0] : p.SidesOpen[Math.Clamp(w.PlayerCount, 1, 4) - 1]) + (last ? p.LastCallExtra : 0);
        int before = (int)s.Meters![Side];
        if (sides.Count > 1) sides.Remove(before);
        int a = sides[(int)(w.Random.NextFloat() * sides.Count) % sides.Count];
        sides.Remove(a);
        int b = open > 1 && sides.Count > 0 ? sides[(int)(w.Random.NextFloat() * sides.Count) % sides.Count] : -1;
        (s.Meters[Side], s.Meters[Side2]) = (a, b);
        s.Spawned++;
        var points = new List<(float X, float Y)>();
        foreach (int side in new[] { a, b })
            if (side >= 0) foreach (float[] at in refs[side].Resolve(w.Layouts)) points.Add((at[0], at[1]));
        w.SetSpawns(points, 1f);
        w.Cue(EngineCues.LandingPassed, points.Count > 0 ? points[0].X : 0f, points.Count > 0 ? points[0].Y : 0f, a);
    }

    protected override ObjectiveResult Evaluate(AscendParams p, in ObjectiveContext ctx)
    {
        float share = Math.Clamp(ctx.State.Charge / p.ClimbSeconds, 0f, 1f);
        if (share >= 1f) return new(ObjectiveStatus.Success, "Top floor", 1f);
        int floor = (int)MathF.Ceiling((1f - share) * p.Floors);
        if (ctx.State.Meters is not { } m) return new(ObjectiveStatus.Running, $"ASCEND · FLOOR −{floor}", share);
        // The restart rings show in the same bar, so a team's line stays short; alone there is room to say what to do.
        if (m[Engines] > 0f && m[Running] <= 0f) return new(ObjectiveStatus.Running, m[Engines] > 1f ? "ENGINES STOPPED" : "ENGINE STOPPED · STAND BY IT", share);
        string line = $"FLOOR −{floor}";
        if (m[Running] >= m[Engines] && m[Worst] < Untouched) line += $" · ENGINE {MathF.Max(5f, MathF.Ceiling(m[Worst] * 20f) * 5f):0}%";
        if (m[Slowed] > 0.01f) line += $" · SLOWED {m[Slowed] * 100f:0}%";
        return new(ObjectiveStatus.Running, line.Contains(" · ") ? line : "ASCEND · " + line, share);
    }
}
