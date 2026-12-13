using System;
using System.Collections.Generic;
using Evolve.Core.Content;
using Evolve.Core.Effects;
using Evolve.Core.Simulation;

namespace Evolve.Core.Encounters;

public sealed record LockdownAiParams
{
    /// <summary>The core (an enemy with a boss block, at the arena centre).</summary>
    public required string Core { get; init; }
    /// <summary>Where the core stands (inline or a layout reference; default the arena centre).</summary>
    public PointRef CoreAt { get; init; } = new float[] { 0f, 0f };
    /// <summary>A lit terminal (an objective target; it arms when broken).</summary>
    public required string Terminal { get; init; }
    /// <summary>Terminal sockets, one per quadrant, clockwise: NE, SE, SW, NW (inline or a layout reference, N1 Issue 6).</summary>
    public PointsRef Terminals { get; init; } = new float[][] { [12f, 7f], [12f, -7f], [-12f, -7f], [-12f, 7f] };
    /// <summary>Damage that arms a lit terminal (flat at every player count: a gate, not a sponge).</summary>
    public float OverrideDamage { get; init; } = 80f;
    public float IntroSeconds { get; init; } = 8f;
    /// <summary>Core window by boss phase (seconds); phases 2–3 at A = 1 use <see cref="SoloWindowSeconds"/>.</summary>
    public float[] WindowSeconds { get; init; } = [5f, 6f, 6f];
    public float SoloWindowSeconds { get; init; } = 5f;
    public float RelightSeconds { get; init; } = 3f;
    public float FailRelightSeconds { get; init; } = 2f;
    /// <summary>Sync window by players up (A = 1–4; A = 1 needs no window).</summary>
    public float[] SyncSeconds { get; init; } = [0f, 3f, 4f, 4f];
    public float WidenPerFailSeconds { get; init; } = 1f;
    public float WidenCapSeconds { get; init; } = 4f;
    /// <summary>Failed syncs in a row before one terminal fewer is needed (Q-095).</summary>
    public int StallAfterFails { get; init; } = 3;
    /// <summary>
    /// The 8 door segments [minX, minY, maxX, maxY] (lockdown-ai.md IDs: 0–3 the horizontal line W to E, 4–7 the vertical
    /// line, N half inner first then S half inner first), usually <c>{ "layout": "doors" }</c> (N1 Issue 6). Null = computed
    /// from the arena's half size, <see cref="DoorHalfThickness"/> and <see cref="CoreRadius"/> (older packs).
    /// </summary>
    public AreasRef? DoorSegments { get; init; }
    /// <summary>The arena feature kind the door segments are (N1 Issue 6).</summary>
    public string DoorFeature { get; init; } = EngineFeatures.Door;
    /// <summary>The door line's half-thickness and the core's radius (doors stop at the core).</summary>
    public float DoorHalfThickness { get; init; } = 0.25f;
    public float CoreRadius { get; init; } = 1.8f;
    public int DoorWarningTicks { get; init; } = 90;
    /// <summary>A player inside a door segment when it goes solid is pushed out and takes this (a light hit, lockdown-ai.md).</summary>
    public float DoorPushDamage { get; init; } = 8f;
    /// <summary>Phase 2: after each window the line drops for this long (regroup), then reseals with the 90 f Door seal.</summary>
    public float LineDownSeconds { get; init; } = 6f;
    public int DropWarningTicks { get; init; } = 60;
    /// <summary>
    /// Revive across doors (M5, lockdown-ai.md): when a player goes out with a charge left, the segments on the shortest
    /// path between their marker's sector and the nearest up teammate's open (after the drop warning) for at most this
    /// long, or until the revive ends, then rise with the usual warning and push (4–8 s).
    /// </summary>
    public float ReviveDoorSeconds { get; init; } = 6f;
    /// <summary>Phase 3: one segment drops every this many seconds (by A: solo faster), for <see cref="SegmentDownSeconds"/>, at most 2 down.</summary>
    public float[] SegmentDropEvery { get; init; } = [6f, 10f, 10f, 10f];
    public float SegmentDownSeconds { get; init; } = 8f;
    public int MaxSegmentsDown { get; init; } = 2;
    /// <summary>Add vents [x, y], one per quadrant: adds come only from vents in occupied sectors, weighted by the up players
    /// in each (lockdown-ai.md "Adds"). Empty = the wave's own spawn points, unweighted.</summary>
    public PointsRef Vents { get; init; } = new float[][] { [7f, 12f], [7f, -12f], [-7f, -12f], [-7f, 12f] };
    /// <summary>Phase 2 door lines (lockdown-ai.md "Door variety"): the first line and how the next is chosen.</summary>
    public Phase2LinesDef Phase2Lines { get; init; } = new();
    /// <summary>Phase 3 door patterns (a weighted deck, never the same twice in a row). Empty = the old random single drops.</summary>
    public DoorPatternDef[] DoorPatterns { get; init; } = [];
    /// <summary>Seconds between phase-3 patterns by players up (A = 1–4): [low, high] each.</summary>
    public float[][] PatternEverySeconds { get; init; } = [[5f, 7f], [8f, 12f], [8f, 12f], [8f, 12f]];
}

/// <summary>Phase 2 door lines: <c>first</c> horizontal (the y = 0 line) or vertical; <c>order</c> alternate or random.</summary>
public sealed record Phase2LinesDef
{
    public string First { get; init; } = "horizontal";
    public string Order { get; init; } = "alternate";
}

/// <summary>A phase-3 door pattern: drop one of <see cref="Sets"/> (segment IDs 0–7) for <see cref="DownSeconds"/>.</summary>
public sealed record DoorPatternDef
{
    public string Id { get; init; } = "";
    public float Weight { get; init; } = 1f;
    public float DownSeconds { get; init; } = 8f;
    public int[][] Sets { get; init; } = [];
}

/// <summary>
/// <c>objective/lockdown-ai</c> (M3 Issues 14–15; docs/design/content/bosses/lockdown-ai.md): the Biome 1 boss. The core sits
/// shelled at the centre. Phase 1 lights one terminal at a time (clockwise from the one farthest from the team); arming it
/// (damage) opens the core for a window. Phases 2–3 raise a door line, then a cross (bodies only; shots pass), light every
/// terminal, and open the core when <c>max(1, min(A, sectors) − stallDrops)</c> terminals in different sectors arm inside the
/// sync window (wider after each fail; one fewer after 3 fails in a row). The wave ends when the core dies.
/// State (Meters): 0–3 terminal state (0 dark, 1 lit, 2 armed), 4–7 lit terminal IDs, 8 timer, 9 step, 10 sync ticks left,
/// 11 fail streak, 12 stall drops, 13 widen seconds, 14 phase seen, 15 next phase-1 terminal, 16–23 segment timers,
/// 24–31 segment states (0 up, 1 dropping, 2 down, 3 rising, 4 absent), 32 next phase-3 drop, 33 the active pattern's
/// down seconds, 34 the phase-2 line (0 horizontal: segments 0–3; 1 vertical: 4–7), 35 the last pattern, 36 same-line run.
/// Boss phase 4 (Meltdown, 2026-11-13): every door drops for good, no terminals, the core stays open ("CORE EXPOSED").
/// </summary>
public sealed class LockdownAiObjective : ObjectiveType<LockdownAiParams>, IObjectiveDirector
{
    public override string Id => "objective/lockdown-ai";

    private const int Intro = 0, Relight = 1, Lit = 2, Open = 3, Rising = 4, MeltdownWait = 5, Exposed = 6;
    private const int Meltdown = 3; // the boss phase index

    protected override void Validate(LockdownAiParams p, ParamValidation v)
    {
        if (!v.HasEnemy(p.Core)) v.Error("core", $"unknown enemy '{p.Core}'");
        if (!v.HasEnemy(p.Terminal)) v.Error("terminal", $"unknown enemy '{p.Terminal}'");
        if (p.Terminals.Inline is float[][] terminals && (terminals.Length != 4 || Array.Exists(terminals, t => t.Length != 2))) v.Error("terminals", "4 sockets [x, y], NE SE SW NW");
        if (p.DoorSegments?.Inline is float[][] segs && (segs.Length != 8 || Array.Exists(segs, r => r.Length != 4))) v.Error("doorSegments", "8 segments [minX, minY, maxX, maxY]");
        if (p.CoreAt.Inline is { Length: not 2 }) v.Error("coreAt", "[x, y]");
        if (!v.HasFeature(p.DoorFeature)) v.Error("doorFeature", $"unknown feature kind '{p.DoorFeature}'");
        if (!(p.OverrideDamage > 0f)) v.Error("overrideDamage", "must be > 0");
        if (p.SyncSeconds.Length != 4 || p.WindowSeconds.Length == 0) v.Error("syncSeconds", "syncSeconds needs 4 values; windowSeconds at least 1");
        if (p.DoorWarningTicks < 60) v.Error("doorWarningTicks", "every door change has at least 60 f of warning");
        if (p.DoorPushDamage < 0f) v.Error("doorPushDamage", "must be >= 0");
        if (p.SegmentDropEvery.Length != 4) v.Error("segmentDropEvery", "needs 4 values (1-4 players up)");
        if (Array.Exists(p.Vents.Inline ?? [], x => x.Length != 2)) v.Error("vents", "each vent is [x, y]");
        if (p.Phase2Lines.First is not ("horizontal" or "vertical") || p.Phase2Lines.Order is not ("alternate" or "random"))
            v.Error("phase2Lines", "first: horizontal | vertical; order: alternate | random");
        foreach (DoorPatternDef d in p.DoorPatterns)
            if (!(d.Weight > 0f) || !(d.DownSeconds > 0f) || d.Sets.Length == 0 || Array.Exists(d.Sets, set => set.Length == 0 || Array.Exists(set, i => i is < 0 or > 7)))
                v.Error("doorPatterns", $"'{d.Id}': weight and downSeconds > 0, sets of segment IDs 0-7");
        if (p.PatternEverySeconds.Length != 4 || Array.Exists(p.PatternEverySeconds, x => x.Length != 2 || x[0] > x[1]))
            v.Error("patternEverySeconds", "4 [low, high] pairs (1-4 players up)");
    }

    private static int Sectors(int phase) => phase == 1 ? 2 : phase == 2 ? 4 : 1;

    /// <summary>A terminal's sector: phase 2 by the line on screen (horizontal: north 0 / south 1; vertical: east 0 / west 1); phase 3 its quadrant.</summary>
    private static int SectorOf(int terminal, int phase, int line) =>
        phase == 1 ? (line == 0 ? (terminal is 0 or 3 ? 0 : 1) : (terminal is 0 or 1 ? 0 : 1)) : phase == 2 ? terminal : 0;

    private static int[] LineSegments(int line) => line == 0 ? [0, 1, 2, 3] : [4, 5, 6, 7];

    public static int Needed(int playersUp, int phase, int stallDrops) =>
        phase == 0 ? 1 : Math.Max(1, Math.Min(Math.Max(1, playersUp), Sectors(phase)) - stallDrops);

    private static ObjectiveArea Segment(LockdownAiParams p, int i, IObjectiveWorld w)
    {
        if (p.DoorSegments?.Resolve(w.Layouts) is { Length: 8 } segs) return new ObjectiveArea(segs[i][0], segs[i][1], segs[i][2], segs[i][3]);
        (float hw, float hd) = w.ArenaHalf;
        float t = p.DoorHalfThickness, c = p.CoreRadius, mx = (c + hw) * 0.5f, my = (c + hd) * 0.5f;
        return i switch
        {
            0 => new ObjectiveArea(-hw, -t, -mx, t),
            1 => new ObjectiveArea(-mx, -t, -c, t),
            2 => new ObjectiveArea(c, -t, mx, t),
            3 => new ObjectiveArea(mx, -t, hw, t),
            4 => new ObjectiveArea(-t, c, t, my),
            5 => new ObjectiveArea(-t, my, t, hd),
            6 => new ObjectiveArea(-t, -my, t, -c),
            _ => new ObjectiveArea(-t, -hd, t, -my),
        };
    }

    private static int SegmentCount(int phase) => phase >= 1 ? 8 : 0;

    // Revive across doors (M5): an overlay on the segment states. Per segment: hold state (0 none, 1 opening warning,
    // 2 held open, 3 closing warning), its timer and the downed slot it opened for; per player: their down was handled.
    private const int RevState = 38, RevTimer = 46, RevHandled = 54, RevMarker = 58;

    /// <summary>The two segments of the arm between two neighbouring quadrants (phase 3), inner first.</summary>
    private static int[] Arm(int a, int b) => (Math.Min(a, b), Math.Max(a, b)) switch
    {
        (0, 1) => [2, 3], // NE / SE: the east arm
        (1, 2) => [6, 7], // SE / SW: the south arm
        (2, 3) => [0, 1], // SW / NW: the west arm
        _ => [4, 5],      // NW / NE: the north arm
    };

    private static (float X, float Y) Centre(ObjectiveArea a) => ((a.MinX + a.MaxX) * 0.5f, (a.MinY + a.MaxY) * 0.5f);

    /// <summary>True while a segment blocks bodies once the revive overlay is applied.</summary>
    private static bool Closed(float[] m, int i) => m[24 + i] is 0 or 1 && m[RevState + i] is 0 or 1;

    /// <summary>
    /// The segments to open between two points: none in the same sector; the line's segment nearest their midpoint in
    /// phase 2; one segment per crossed arm in phase 3 (the shorter way round for opposite quadrants). Arms that already
    /// have an open segment need nothing.
    /// </summary>
    private static List<int> PathSegments(LockdownAiParams p, float[] m, IObjectiveWorld w, int phase, (float X, float Y) a, (float X, float Y) b)
    {
        int line = (int)m[34];
        int sa = SectorAt(a.X, a.Y, phase, line), sb = SectorAt(b.X, b.Y, phase, line);
        var path = new List<int>();
        if (sa == sb) return path;
        (float mx, float my) = ((a.X + b.X) * 0.5f, (a.Y + b.Y) * 0.5f);
        int Nearest(int[] arm, out float dist)
        {
            int best = arm[0];
            dist = float.MaxValue;
            foreach (int i in arm)
            {
                if (!Closed(m, i)) { dist = 0f; return -1; } // already open: nothing to drop on this arm
                (float cx, float cy) = Centre(Segment(p, i, w));
                float d = (cx - mx) * (cx - mx) + (cy - my) * (cy - my);
                if (d < dist) (best, dist) = (i, d);
            }
            return best;
        }
        if (phase == 1)
        {
            int s = Nearest(LineSegments(line), out _);
            if (s >= 0) path.Add(s);
            return path;
        }
        if (((sa - sb) & 3) is 1 or 3) // neighbouring quadrants: one arm
        {
            int s = Nearest(Arm(sa, sb), out _);
            if (s >= 0) path.Add(s);
            return path;
        }
        // Opposite quadrants: through either neighbour; take the way whose doors sit nearer the pair.
        int best1 = -1, best2 = -1;
        float bestCost = float.MaxValue;
        foreach (int via in new[] { (sa + 1) & 3, (sa + 3) & 3 })
        {
            int s1 = Nearest(Arm(sa, via), out float d1), s2 = Nearest(Arm(via, sb), out float d2);
            if (d1 + d2 < bestCost) (best1, best2, bestCost) = (s1, s2, d1 + d2);
        }
        if (best1 >= 0) path.Add(best1);
        if (best2 >= 0) path.Add(best2);
        return path;
    }

    /// <summary>
    /// Per tick (phases 2–3): a new 2P+ down with a charge left opens the doors between the marker and the nearest up
    /// teammate (60 f warning); each held segment rises again (60 f warning, then the push) when that revive ends or after
    /// <see cref="LockdownAiParams.ReviveDoorSeconds"/>. A segment held down by a pattern or by a revive stays down.
    /// </summary>
    private static void TickReviveDoors(LockdownAiParams p, float[] m, IObjectiveWorld w, int phase)
    {
        for (int s = 0; s < SimConstants.MaxPlayers; s++)
        {
            if (!w.ReviveMarkerOpen(s)) { m[RevHandled + s] = 0; continue; }
            if (m[RevHandled + s] != 0) continue;
            m[RevHandled + s] = 1;
            (float X, float Y) at = w.PlayerAt(s), mate = default;
            float best = float.MaxValue;
            for (int q = 0; q < SimConstants.MaxPlayers; q++)
            {
                if (q == s || !w.IsUpPlayer(q)) continue;
                (float qx, float qy) = w.PlayerAt(q);
                float d = (qx - at.X) * (qx - at.X) + (qy - at.Y) * (qy - at.Y);
                if (d < best) (best, mate) = (d, (qx, qy));
            }
            if (best == float.MaxValue) continue; // nobody up to come
            foreach (int i in PathSegments(p, m, w, phase, at, mate))
            {
                m[RevMarker + i] = s;
                if (m[RevState + i] == 3) { m[RevState + i] = 2; m[RevTimer + i] = p.ReviveDoorSeconds * SimConstants.TickRate; } // still open: hold again
                else { m[RevState + i] = 1; m[RevTimer + i] = p.DropWarningTicks; }
            }
        }
        for (int i = 0; i < 8; i++)
        {
            switch ((int)m[RevState + i])
            {
                case 1:
                    if (--m[RevTimer + i] > 0) break;
                    m[RevState + i] = 2;
                    m[RevTimer + i] = p.ReviveDoorSeconds * SimConstants.TickRate;
                    break;
                case 2:
                    if (--m[RevTimer + i] > 0 && w.ReviveMarkerOpen((int)m[RevMarker + i])) break; // the revive ended, or time's up
                    m[RevState + i] = 3;
                    m[RevTimer + i] = p.DropWarningTicks;
                    break;
                case 3:
                    if (--m[RevTimer + i] <= 0) m[RevState + i] = 0; // closes (if its own state is up): bodies in it are pushed
                    break;
            }
        }
    }

    /// <summary>A phase change or Meltdown: every revive hold ends at once (the new doors take over).</summary>
    private static void ClearReviveDoors(float[] m)
    {
        for (int i = 0; i < 8; i++) { m[RevState + i] = 0; m[RevTimer + i] = 0; m[RevMarker + i] = 0; }
    }

    /// <summary>The doors from the segment states: up and dropping ones are closed; dropping and rising ones warn.</summary>
    private static void ApplySegments(LockdownAiParams p, float[] m, IObjectiveWorld w, int phase)
    {
        var closed = new List<ObjectiveArea>();
        var warn = new List<ObjectiveArea>();
        for (int i = 0; i < SegmentCount(phase); i++)
        {
            int state = (int)m[24 + i], hold = (int)m[RevState + i];
            bool baseClosed = state is 0 or 1;
            if (Closed(m, i)) closed.Add(Segment(p, i, w));
            if (state is 1 or 3 || (baseClosed && hold is 1 or 3)) warn.Add(Segment(p, i, w)); // revive drops warn like any drop
        }
        SetDoors(p, w, closed, warn);
    }

    /// <summary>The door segments from now on: closed ones on, warned ones about to change (N1 Issue 6: <c>feature/door</c> instances).</summary>
    private static void SetDoors(LockdownAiParams p, IObjectiveWorld w, IReadOnlyList<ObjectiveArea> closed, IReadOnlyList<ObjectiveArea> warning) =>
        w.SetFeatures(p.DoorFeature, closed, warning, new FeatureWith(SolidDamage: p.DoorPushDamage));

    /// <summary>Segment timers: dropping → down → rising → up. Phase 2: a down line goes away and the next line rises. Meltdown: down for good.</summary>
    private static void TickSegments(LockdownAiParams p, float[] m, int phase, float downSeconds, IObjectiveWorld w)
    {
        for (int i = 0; i < SegmentCount(phase); i++)
        {
            int state = (int)m[24 + i];
            if (state is 0 or 4 || --m[16 + i] > 0) continue;
            switch (state)
            {
                case 1: m[24 + i] = 2; m[16 + i] = downSeconds * SimConstants.TickRate; break;
                case 2:
                    if (phase == 1 || phase >= Meltdown) { m[24 + i] = 4; break; } // phase 2: the next line rises below; Meltdown: gone
                    m[24 + i] = 3; m[16 + i] = p.DropWarningTicks; break;
                case 3: m[24 + i] = 0; break; // up again: bodies in the way are pushed out
            }
        }
        if (phase != 1) return;
        // Phase 2: once the old line is fully gone, the next line (alternate or seeded random, never 3 in a row) rises
        // with the 90 f Door seal; sectors follow it from this tick.
        foreach (int i in LineSegments((int)m[34])) if (m[24 + i] != 4) return;
        int next = (int)m[34];
        if (p.Phase2Lines.Order == "alternate" || m[36] >= 2) next = 1 - next;
        else next = w.Random.NextInt(2);
        m[36] = next == (int)m[34] ? m[36] + 1 : 1;
        m[34] = next;
        foreach (int i in LineSegments(next)) { m[24 + i] = 3; m[16 + i] = p.DoorWarningTicks; }
    }

    /// <summary>Phase 3: the next pattern from the deck (weighted, not the last one), one of its sets, all segments up first.</summary>
    private static void NextPattern(LockdownAiParams p, float[] m, IObjectiveWorld w, int up)
    {
        for (int i = 0; i < 8; i++) if (m[24 + i] != 0 || m[RevState + i] != 0) return; // wait until every segment is up (revive holds too)
        float total = 0f;
        for (int k = 0; k < p.DoorPatterns.Length; k++) if (k != (int)m[35] || p.DoorPatterns.Length == 1) total += p.DoorPatterns[k].Weight;
        float r = w.Random.NextFloat() * total;
        int pick = 0;
        for (int k = 0; k < p.DoorPatterns.Length; k++)
        {
            if (k == (int)m[35] && p.DoorPatterns.Length > 1) continue;
            pick = k;
            r -= p.DoorPatterns[k].Weight;
            if (r < 0f) break;
        }
        DoorPatternDef d = p.DoorPatterns[pick];
        foreach (int i in d.Sets[w.Random.NextInt(d.Sets.Length)]) Drop(p, m, i);
        m[33] = d.DownSeconds;
        m[35] = pick;
        m[32] = PatternInterval(p, w, up);
    }

    private static float PatternInterval(LockdownAiParams p, IObjectiveWorld w, int up)
    {
        float[] range = p.PatternEverySeconds[Math.Clamp(up, 1, 4) - 1];
        return (range[0] + w.Random.NextFloat() * (range[1] - range[0])) * SimConstants.TickRate;
    }

    private static void Drop(LockdownAiParams p, float[] m, int i)
    {
        m[24 + i] = 1;
        m[16 + i] = p.DropWarningTicks;
    }

    /// <summary>Every segment of a phase's door set (phase 2: the current line's 4; phase 3: the cross's 8; Meltdown: none).</summary>
    private static List<ObjectiveArea> Doors(LockdownAiParams p, int phase, IObjectiveWorld w, int line)
    {
        var doors = new List<ObjectiveArea>();
        if (phase == 1) foreach (int i in LineSegments(line)) doors.Add(Segment(p, i, w));
        else if (phase == 2) for (int i = 0; i < 8; i++) doors.Add(Segment(p, i, w));
        return doors;
    }

    public void Tick(object parameters, ref ObjectiveState s, IObjectiveWorld w)
    {
        var p = (LockdownAiParams)parameters;
        if (s.Meters == null)
        {
            s.Meters = new float[RevMarker + 8];
            s.Meters[37] = -1; // the sync need's latched A (M5 Issue 5): the lowest A this cycle; -1 = not latched yet
            for (int i = 4; i < 8; i++) s.Meters[i] = -1;
            s.Meters[34] = p.Phase2Lines.First == "vertical" ? 1 : 0;
            s.Meters[35] = -1;
            s.Meters[10] = -1;
            s.Meters[15] = -1; // the first lit terminal is picked by distance
            s.Meters[8] = p.IntroSeconds * SimConstants.TickRate;
            s.Meters[9] = Intro;
            float[] coreAt = p.CoreAt.Resolve(w.Layouts);
            int core = w.SpawnBoss(p.Core, coreAt[0], coreAt[1]);
            w.SetShelled(core, true);
            s.Spawned = 1;
        }
        float[] m = s.Meters;
        int coreId = w.MarkedId(0);
        if (!w.IsUp(coreId)) return;
        int phase = w.BossPhaseOf(coreId);
        int up = Math.Max(0, w.PlayersUp);

        if (phase != (int)m[14] && phase >= Meltdown)
        {
            // Meltdown: terminals go, every door drops for good, and after the breather the core opens for the rest of the fight.
            // The shell shuts for the breather like any threshold (it was open: the window that crossed 10%), then blows open.
            ClearTerminals(m, w);
            w.SetShelled(coreId, true);
            m[14] = phase;
            for (int i = 0; i < 8; i++) if (m[24 + i] is 0 or 3) Drop(p, m, i);
            ClearReviveDoors(m);
            m[9] = MeltdownWait;
            m[8] = 121; // the breather (120 f)
        }
        else if (phase != (int)m[14])
        {
            // A threshold: every terminal resets, the shell closes, the next door line rises with a warning (in the breather).
            ClearTerminals(m, w);
            w.SetShelled(coreId, true);
            m[12] = 0; // stall drops reset; the fail streak carries over
            int prevPhase = (int)m[14];
            m[14] = phase;
            m[9] = Rising;
            m[8] = p.DoorWarningTicks;
            for (int i = 16; i < 32; i++) m[i] = 0; // every segment up
            ClearReviveDoors(m);
            if (phase == 1) foreach (int i in LineSegments(1 - (int)m[34])) m[24 + i] = 4; // phase 2: only the current line exists
            m[32] = p.DoorPatterns.Length > 0 ? PatternInterval(p, w, up) : p.SegmentDropEvery[Math.Clamp(up, 1, 4) - 1] * SimConstants.TickRate;
            SetDoors(p, w, Doors(p, prevPhase, w, (int)m[34]), Doors(p, phase, w, (int)m[34]));
        }
        else if ((int)m[9] != Rising && phase >= 1)
        {
            TickSegments(p, m, phase, phase == 1 ? p.LineDownSeconds : p.DoorPatterns.Length > 0 && phase == 2 ? m[33] : p.SegmentDownSeconds, w);
            if (phase < Meltdown) TickReviveDoors(p, m, w, phase); // M5: doors open between a downed player and help
            if (phase == 2 && p.DoorPatterns.Length > 0)
            {
                if (--m[32] <= 0) NextPattern(p, m, w, up);
            }
            else if (phase == 2 && --m[32] <= 0)
            {
                // Phase 3: the arena rearranges: one more segment drops (at most two down).
                m[32] = p.SegmentDropEvery[Math.Clamp(up, 1, 4) - 1] * SimConstants.TickRate;
                int down = 0;
                var candidates = new List<int>();
                for (int i = 0; i < 8; i++) { if (m[24 + i] != 0) down++; else candidates.Add(i); }
                if (down < p.MaxSegmentsDown && candidates.Count > 0) Drop(p, m, candidates[w.Random.NextInt(candidates.Count)]);
            }
            ApplySegments(p, m, w, phase);
        }

        switch ((int)m[9])
        {
            case Intro:
            case Relight:
                if (--m[8] > 0) break;
                Light(p, m, w, phase);
                m[9] = Lit;
                break;
            case MeltdownWait:
                if (--m[8] > 0) break;
                w.SetShelled(coreId, false); // for good: no more terminals
                m[9] = Exposed;
                break;
            case Exposed:
                break;
            case Rising:
                if (--m[8] > 0) break;
                SetDoors(p, w, Doors(p, phase, w, (int)m[34]), []);
                m[9] = Relight;
                m[8] = p.RelightSeconds * SimConstants.TickRate;
                break;
            case Lit:
            {
                for (int i = 0; i < 4; i++)
                    if (m[i] == 1 && !w.IsUp((int)m[4 + i])) { m[i] = 2; m[4 + i] = -1; } // broken = armed
                // Q-060: the need follows A down at once (progress made still counts) but never rises mid-cycle: it is
                // latched at the lowest A since the terminals lit and resets at the next Light (levels-and-bosses.md).
                m[37] = m[37] < 0 ? up : Math.Min(m[37], up);
                int needed = Needed((int)m[37], phase, (int)m[12]);
                int armedSectors = 0, armedAny = 0;
                Span<bool> seen = stackalloc bool[4];
                for (int i = 0; i < 4; i++)
                    if (m[i] == 2)
                    {
                        armedAny++;
                        int sector = SectorOf(i, phase, (int)m[34]);
                        if (!seen[sector]) { seen[sector] = true; armedSectors++; }
                    }
                if (armedSectors >= needed)
                {
                    OpenWindow(p, m, w, coreId, phase, up);
                    break;
                }
                if (armedAny > 0 && m[10] < 0) // the first armed terminal starts the sync window
                    m[10] = (p.SyncSeconds[Math.Clamp(up, 1, 4) - 1] + m[13]) * SimConstants.TickRate;
                if (m[10] >= 0 && --m[10] <= 0)
                {
                    // Failed sync: disarm, wider next time, and after enough fails in a row one terminal fewer (Q-095).
                    ClearTerminals(m, w);
                    m[11]++;
                    m[13] = Math.Min(p.WidenCapSeconds, m[13] + p.WidenPerFailSeconds);
                    if (m[11] >= p.StallAfterFails) { m[12]++; m[11] = 0; }
                    m[9] = Relight;
                    m[8] = p.FailRelightSeconds * SimConstants.TickRate;
                }
                break;
            }
            case Open:
                if (--m[8] > 0) break;
                w.SetShelled(coreId, true);
                ClearTerminals(m, w);
                m[9] = Relight;
                m[8] = p.RelightSeconds * SimConstants.TickRate;
                if (phase == 1)
                {
                    // Phase 2: the line drops to regroup, then the next line seals (the other way when alternating): pick your
                    // side. Terminals relight the tick the new line's seal warning starts (2026-11-13: faster cycle).
                    foreach (int i in LineSegments((int)m[34])) Drop(p, m, i);
                    m[8] = p.DropWarningTicks + p.LineDownSeconds * SimConstants.TickRate;
                }
                break;
        }
        float[][] terminals = p.Terminals.Resolve(w.Layouts);
        for (int i = 0; i < 4; i++)
            w.ShowZone(terminals[i][0], terminals[i][1], 1.2f, m[i] / 2f, goal: m[i] == 1);
        OccupiedVents(p, w, phase, (int)m[34]);
    }

    /// <summary>A point's sector by phase: phase 1 one sector; phase 2 by the line on screen (horizontal: north 0 / south 1;
    /// vertical: east 0 / west 1); phase 3 the quadrant (NE, SE, SW, NW); Meltdown one sector.</summary>
    private static int SectorAt(float x, float y, int phase, int line) =>
        phase == 1 ? (line == 0 ? (y >= 0f ? 0 : 1) : (x >= 0f ? 0 : 1))
        : phase == 2 ? (x >= 0f ? (y >= 0f ? 0 : 1) : (y >= 0f ? 3 : 2)) : 0;

    private static void OccupiedVents(LockdownAiParams p, IObjectiveWorld w, int phase, int line)
    {
        float[][] vents = p.Vents.Resolve(w.Layouts);
        if (vents.Length == 0) return;
        Span<int> upIn = stackalloc int[4];
        int up = 0;
        for (int slot = 0; slot < SimConstants.MaxPlayers; slot++)
            if (w.IsUpPlayer(slot)) { (float x, float y) = w.PlayerAt(slot); upIn[SectorAt(x, y, phase, line)]++; up++; }
        var points = new List<(float X, float Y)>();
        foreach (float[] v in vents)
        {
            int weight = up == 0 ? 1 : upIn[SectorAt(v[0], v[1], phase, line)];
            for (int k = 0; k < weight; k++) points.Add((v[0], v[1]));
        }
        if (points.Count > 0) w.SetSpawns(points, 1f);
    }

    /// <summary>The A the HUD shows the need for: the sim's latched A (the director counts up players only), else live.</summary>
    private static int NeedA(float[] m, ObjectiveContext ctx) => m.Length > 37 && m[37] >= 0 ? (int)m[37] : ctx.PlayersUp;

    private static void Light(LockdownAiParams p, float[] m, IObjectiveWorld w, int phase)
    {
        m[37] = -1; // a new cycle: the need reads A afresh
        if (phase == 0)
        {
            int i = m[15] < 0 ? Farthest(p, w) : (int)m[15]; // the first one: the farthest from the team
            LightOne(p, m, w, i);
            m[15] = (i + 1) % 4; // then clockwise
            return;
        }
        for (int i = 0; i < 4; i++) LightOne(p, m, w, i);
    }

    private static void LightOne(LockdownAiParams p, float[] m, IObjectiveWorld w, int i)
    {
        m[i] = 1;
        float[] at = p.Terminals.Resolve(w.Layouts)[i];
        m[4 + i] = w.SpawnUnmarked(p.Terminal, at[0], at[1], p.OverrideDamage);
    }

    private static int Farthest(LockdownAiParams p, IObjectiveWorld w)
    {
        float cx = 0f, cy = 0f;
        int n = 0;
        for (int slot = 0; slot < SimConstants.MaxPlayers; slot++)
            if (w.IsUpPlayer(slot)) { (float x, float y) = w.PlayerAt(slot); cx += x; cy += y; n++; }
        if (n > 0) { cx /= n; cy /= n; }
        int best = 0;
        float bestD = -1f;
        float[][] terminals = p.Terminals.Resolve(w.Layouts);
        for (int i = 0; i < 4; i++)
        {
            float dx = terminals[i][0] - cx, dy = terminals[i][1] - cy, d = dx * dx + dy * dy;
            if (d > bestD) { bestD = d; best = i; }
        }
        return best;
    }

    private static void OpenWindow(LockdownAiParams p, float[] m, IObjectiveWorld w, int coreId, int phase, int up)
    {
        ClearTerminals(m, w); // terminals stay dark while the core is open (no pre-arming)
        w.SetShelled(coreId, false);
        float seconds = phase == 0 ? p.WindowSeconds[0] : up <= 1 ? p.SoloWindowSeconds : p.WindowSeconds[Math.Min(phase, p.WindowSeconds.Length - 1)];
        m[8] = seconds * SimConstants.TickRate;
        m[9] = Open;
        m[11] = 0; // a success resets the fail streak and the stall drops
        m[12] = 0;
    }

    private static void ClearTerminals(float[] m, IObjectiveWorld w)
    {
        for (int i = 0; i < 4; i++)
        {
            if (m[4 + i] >= 0) w.Remove((int)m[4 + i]);
            m[i] = 0;
            m[4 + i] = -1;
        }
        m[10] = -1;
    }

    protected override ObjectiveResult Evaluate(LockdownAiParams p, in ObjectiveContext ctx)
    {
        if (ctx.State.Spawned > 0 && ctx.MarkedAlive == 0) return new(ObjectiveStatus.Success, "Core destroyed", 1f);
        float[]? m = ctx.State.Meters;
        if (m == null) return new(ObjectiveStatus.Running, "LOCKDOWN AI", 0f);
        string text = (int)m[9] switch
        {
            Open => $"CORE OPEN  {MathF.Ceiling(m[8] / SimConstants.TickRate):0}s",
            Rising => "SECTOR SEALING",
            MeltdownWait or Exposed => "CORE EXPOSED",
            Lit when m[10] >= 0 => $"SYNC  {MathF.Ceiling(m[10] / SimConstants.TickRate):0}s · arm {Needed(NeedA(m, ctx), (int)m[14], (int)m[12])} in different sectors",
            Lit => "ARM A TERMINAL",
            _ => "LOCKDOWN AI",
        };
        int ph = (int)m[14];
        var terminals = new int[4];
        var sectors = new int[4];
        int line = m.Length > 34 ? (int)m[34] : 0;
        for (int i = 0; i < 4; i++) { terminals[i] = (int)m[i]; sectors[i] = SectorOf(i, ph, line); }
        bool open = (int)m[9] is Open or Exposed;
        int armed = 0;
        for (int sec = 0; sec < 4; sec++)
            for (int i = 0; i < 4; i++)
                if (terminals[i] == 2 && sectors[i] == sec) { armed++; break; }
        float total = p.SyncSeconds[Math.Clamp(NeedA(m, ctx), 1, 4) - 1] + m[13];
        var sync = new SyncView(Sectors(ph), Needed(NeedA(m, ctx), ph, (int)m[12]), terminals, sectors,
                                m[10] >= 0 ? m[10] / SimConstants.TickRate : -1f, open,
                                (int)m[9] == Exposed ? float.PositiveInfinity : open ? m[8] / SimConstants.TickRate : 0f, (int)m[12], // Meltdown: no closing warning
                                total, armed);
        return new(ObjectiveStatus.Running, text, -1f, sync);
    }
}
