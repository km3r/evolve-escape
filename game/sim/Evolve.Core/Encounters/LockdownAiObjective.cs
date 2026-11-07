using System;
using System.Collections.Generic;
using Evolve.Core.Effects;
using Evolve.Core.Simulation;

namespace Evolve.Core.Encounters;

public sealed record LockdownAiParams
{
    /// <summary>The core (an enemy with a boss block, at the arena centre).</summary>
    public required string Core { get; init; }
    /// <summary>A lit terminal (an objective target; it arms when broken).</summary>
    public required string Terminal { get; init; }
    /// <summary>Terminal sockets, one per quadrant, clockwise: NE, SE, SW, NW.</summary>
    public float[][] Terminals { get; init; } = [[12f, 7f], [12f, -7f], [-12f, -7f], [-12f, 7f]];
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
    /// <summary>The door line's half-thickness and the core's radius (doors stop at the core).</summary>
    public float DoorHalfThickness { get; init; } = 0.25f;
    public float CoreRadius { get; init; } = 1.8f;
    public int DoorWarningTicks { get; init; } = 90;
}

/// <summary>
/// <c>objective/lockdown-ai</c> (M3 Issues 14–15; docs/design/content/bosses/lockdown-ai.md): the Biome 1 boss. The core sits
/// shelled at the centre. Phase 1 lights one terminal at a time (clockwise from the one farthest from the team); arming it
/// (damage) opens the core for a window. Phases 2–3 raise a door line, then a cross (bodies only; shots pass), light every
/// terminal, and open the core when <c>max(1, min(A, sectors) − stallDrops)</c> terminals in different sectors arm inside the
/// sync window (wider after each fail; one fewer after 3 fails in a row). The wave ends when the core dies.
/// State (Meters): 0–3 terminal state (0 dark, 1 lit, 2 armed), 4–7 lit terminal IDs, 8 timer, 9 step, 10 sync ticks left,
/// 11 fail streak, 12 stall drops, 13 widen seconds, 14 phase seen, 15 next phase-1 terminal.
/// </summary>
public sealed class LockdownAiObjective : ObjectiveType<LockdownAiParams>, IObjectiveDirector
{
    public override string Id => "objective/lockdown-ai";

    private const int Intro = 0, Relight = 1, Lit = 2, Open = 3, Rising = 4;

    protected override void Validate(LockdownAiParams p, ParamValidation v)
    {
        if (!v.HasId(p.Core)) v.Error("core", $"unknown enemy '{p.Core}'");
        if (!v.HasId(p.Terminal)) v.Error("terminal", $"unknown enemy '{p.Terminal}'");
        if (p.Terminals.Length != 4 || Array.Exists(p.Terminals, t => t.Length != 2)) v.Error("terminals", "4 sockets [x, y], NE SE SW NW");
        if (!(p.OverrideDamage > 0f)) v.Error("overrideDamage", "must be > 0");
        if (p.SyncSeconds.Length != 4 || p.WindowSeconds.Length == 0) v.Error("syncSeconds", "syncSeconds needs 4 values; windowSeconds at least 1");
        if (p.DoorWarningTicks < 60) v.Error("doorWarningTicks", "every door change has at least 60 f of warning");
    }

    private static int Sectors(int phase) => phase == 0 ? 1 : phase == 1 ? 2 : 4;

    /// <summary>A terminal's sector: phase 2 by the y = 0 line (north 0, south 1); phase 3 its quadrant.</summary>
    private static int SectorOf(int terminal, int phase) => phase == 1 ? (terminal is 0 or 3 ? 0 : 1) : terminal;

    public static int Needed(int playersUp, int phase, int stallDrops) =>
        phase == 0 ? 1 : Math.Max(1, Math.Min(Math.Max(1, playersUp), Sectors(phase)) - stallDrops);

    private static List<ObjectiveArea> Doors(LockdownAiParams p, int phase, IObjectiveWorld w)
    {
        var doors = new List<ObjectiveArea>();
        (float hw, float hd) = w.ArenaHalf;
        float t = p.DoorHalfThickness, c = p.CoreRadius;
        if (phase >= 1)
        {
            doors.Add(new ObjectiveArea(-hw, -t, -c, t)); // west arm
            doors.Add(new ObjectiveArea(c, -t, hw, t));   // east arm
        }
        if (phase >= 2)
        {
            doors.Add(new ObjectiveArea(-t, c, t, hd));   // north arm
            doors.Add(new ObjectiveArea(-t, -hd, t, -c)); // south arm
        }
        return doors;
    }

    public void Tick(object parameters, ref ObjectiveState s, IObjectiveWorld w)
    {
        var p = (LockdownAiParams)parameters;
        if (s.Meters == null)
        {
            s.Meters = new float[16];
            for (int i = 4; i < 8; i++) s.Meters[i] = -1;
            s.Meters[10] = -1;
            s.Meters[15] = -1; // the first lit terminal is picked by distance
            s.Meters[8] = p.IntroSeconds * SimConstants.TickRate;
            s.Meters[9] = Intro;
            int core = w.SpawnBoss(p.Core, 0f, 0f);
            w.SetShelled(core, true);
            s.Spawned = 1;
        }
        float[] m = s.Meters;
        int coreId = w.MarkedId(0);
        if (!w.IsUp(coreId)) return;
        int phase = w.BossPhaseOf(coreId);
        int up = Math.Max(0, w.PlayersUp);

        if (phase != (int)m[14])
        {
            // A threshold: every terminal resets, the shell closes, the next door line rises with a warning (in the breather).
            ClearTerminals(m, w);
            w.SetShelled(coreId, true);
            m[12] = 0; // stall drops reset; the fail streak carries over
            m[14] = phase;
            m[9] = Rising;
            m[8] = p.DoorWarningTicks;
            w.SetDoors(Doors(p, phase - 1, w), Doors(p, phase, w));
        }

        switch ((int)m[9])
        {
            case Intro:
            case Relight:
                if (--m[8] > 0) break;
                Light(p, m, w, phase);
                m[9] = Lit;
                break;
            case Rising:
                if (--m[8] > 0) break;
                w.SetDoors(Doors(p, phase, w), []);
                m[9] = Relight;
                m[8] = p.RelightSeconds * SimConstants.TickRate;
                break;
            case Lit:
            {
                for (int i = 0; i < 4; i++)
                    if (m[i] == 1 && !w.IsUp((int)m[4 + i])) { m[i] = 2; m[4 + i] = -1; } // broken = armed
                int needed = Needed(up, phase, (int)m[12]);
                int armedSectors = 0, armedAny = 0;
                var seen = new bool[4];
                for (int i = 0; i < 4; i++)
                    if (m[i] == 2)
                    {
                        armedAny++;
                        int sector = SectorOf(i, phase);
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
                break;
        }
        for (int i = 0; i < 4; i++)
            w.ShowZone(p.Terminals[i][0], p.Terminals[i][1], 1.2f, m[i] / 2f, goal: m[i] == 1);
    }

    private static void Light(LockdownAiParams p, float[] m, IObjectiveWorld w, int phase)
    {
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
        m[4 + i] = w.SpawnUnmarked(p.Terminal, p.Terminals[i][0], p.Terminals[i][1], p.OverrideDamage);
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
        for (int i = 0; i < 4; i++)
        {
            float dx = p.Terminals[i][0] - cx, dy = p.Terminals[i][1] - cy, d = dx * dx + dy * dy;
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
            Lit when m[10] >= 0 => $"SYNC  {MathF.Ceiling(m[10] / SimConstants.TickRate):0}s · arm {Needed(ctx.PlayersUp, (int)m[14], (int)m[12])} in different sectors",
            Lit => "ARM A TERMINAL",
            _ => "LOCKDOWN AI",
        };
        return new(ObjectiveStatus.Running, text, -1f);
    }
}
