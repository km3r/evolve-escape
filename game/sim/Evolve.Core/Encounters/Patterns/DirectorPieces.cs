using System;
using System.Collections.Generic;
using Evolve.Core.Content;
using Evolve.Core.Effects;
using Evolve.Core.Simulation;

namespace Evolve.Core.Encounters.Patterns;

public sealed record TerminalSyncParams
{
    /// <summary>A lit terminal (an objective target; it arms when broken).</summary>
    public required string Terminal { get; init; }
    /// <summary>Terminal sockets, clockwise (inline or a layout reference). Phase "one" lights them in this order.</summary>
    public PointsRef Sockets { get; init; } = new float[][] { [12f, 7f], [12f, -7f], [-12f, -7f], [-12f, 7f] };
    /// <summary>Damage that arms a lit terminal (flat at every player count: a gate, not a sponge).</summary>
    public float OverrideDamage { get; init; } = 80f;
    /// <summary>The wait before the first terminal lights.</summary>
    public float IntroSeconds { get; init; } = 8f;
    /// <summary>
    /// By phase: <c>one</c> (one terminal at a time: first the farthest from the team's centre, then clockwise; arming it opens
    /// the shell), <c>all</c> (light every socket; open when enough sectors arm inside the sync window) or <c>expose</c> (no
    /// terminals; the shell opens for good after <see cref="ExposeFrames"/>).
    /// </summary>
    public string[] LightMode { get; init; } = ["one", "all", "all", "expose"];
    /// <summary>By phase: how the arena splits into sectors for the sync need (<c>one</c>, <c>halves</c>, <c>quadrants</c>).</summary>
    public string[] Sectors { get; init; } = ["one", "halves", "quadrants", "one"];
    /// <summary>The shell's open window (seconds), by phase.</summary>
    public Adaptive WindowSeconds { get; init; } = 6f;
    /// <summary>The window in <c>all</c> phases when one player (or none) is up.</summary>
    public float SoloWindowSeconds { get; init; } = 5f;
    /// <summary>After a threshold's door seal, before the terminals light.</summary>
    public float RelightSeconds { get; init; } = 3f;
    /// <summary>After a window closes, before the terminals light, by phase (a line phase waits for the line to drop and the next one to start rising).</summary>
    public Adaptive WindowRelightSeconds { get; init; } = 3f;
    public float FailRelightSeconds { get; init; } = 2f;
    /// <summary>The sync window by players up when the first terminal arms (1 player needs none).</summary>
    public Adaptive SyncSeconds { get; init; } = new() { Kind = AdaptiveKind.ByUp, Values = [0f, 3f, 4f, 4f] };
    public float WidenPerFailSeconds { get; init; } = 1f;
    public float WidenCapSeconds { get; init; } = 4f;
    /// <summary>Failed syncs in a row before one sector fewer is needed (Q-095).</summary>
    public int StallAfterFails { get; init; } = 3;
    /// <summary>An <c>expose</c> phase: frames from the threshold until the shell opens for good (as coded: the breather + 1).</summary>
    public int ExposeFrames { get; init; } = 121;
    /// <summary>The HUD ring around each socket.</summary>
    public float ZoneRadius { get; init; } = 1.2f;
    public string ShellChannel { get; init; } = "channel/shell";
}

/// <summary>
/// <c>piece/terminal-sync</c> (ADR-0004 §8; the Lockdown AI's cycle, lockdown-ai.md "Terminal rules" and "Sync rules"): the boss's
/// shell (<c>channel/shell</c>) stays shut until terminals arm. <c>one</c> phases light one socket at a time; <c>all</c> phases
/// light every socket and open the shell when <c>max(1, min(A, sectors) − stallDrops)</c> sectors arm inside the sync window,
/// A latched at the lowest players-up since the terminals lit (Q-060). A failed sync disarms everything, widens the next window
/// (capped), and every <c>stallAfterFails</c> fails in a row needs one sector fewer; a success resets both. Terminals stay dark
/// while the shell is open; a threshold clears them and shuts the shell; an <c>expose</c> phase opens it for good. Sets
/// <c>channel/window-left</c>, <c>channel/sync-need</c> and <c>channel/sync-armed</c> for the rig. Outcomes: <c>armed</c> (the first
/// terminal of a sync armed), <c>synced</c> (the shell opened), <c>failed</c>, <c>closed</c> (a window ended). Uses: the Lockdown
/// AI's core; any shielded boss gated by switches (a biome-2 reactor with valves).
/// State: I 0–3 terminal state (0 dark, 1 lit, 2 armed), I 4–7 their enemy IDs, I 8 step, I 9 fail streak, I 10 stall drops,
/// I 11 next socket (phase "one"), I 12 the latched A (−1 = not yet); M 0 step timer, M 1 sync frames left (−1 = none), M 2 widen.
/// </summary>
public sealed class TerminalSyncPiece : DirectorPiece<TerminalSyncParams>
{
    public override string Id => "piece/terminal-sync";
    public override IReadOnlyList<string> Outcomes { get; } = ["armed", "synced", "failed", "closed"];

    private const int Intro = 0, Relight = 1, Lit = 2, Open = 3, Sealing = 4, ExposeWait = 5, Exposed = 6;
    private const int Step = 8, Streak = 9, Stall = 10, NextSocket = 11, Latch = 12;
    private const int Timer = 0, Sync = 1, Widen = 2;

    protected override void Validate(TerminalSyncParams p, ParamValidation v)
    {
        if (!v.HasEnemy(p.Terminal)) v.Error("terminal", $"unknown enemy '{p.Terminal}'");
        if (p.Sockets.Inline is float[][] s && (s.Length != 4 || Array.Exists(s, t => t.Length != 2))) v.Error("sockets", "4 sockets [x, y], clockwise");
        if (!(p.OverrideDamage > 0f)) v.Error("overrideDamage", "must be > 0");
        if (p.LightMode.Length == 0 || Array.Exists(p.LightMode, m => m is not ("one" or "all" or "expose"))) v.Error("lightMode", "by phase: one | all | expose");
        if (p.Sectors.Length == 0 || Array.Exists(p.Sectors, m => !Patterns.Sectors.Valid(m))) v.Error("sectors", "by phase: one | halves | quadrants");
        if (p.SyncSeconds.Kind != AdaptiveKind.ByUp) v.Error("syncSeconds", "{ \"byUp\": [1P, 2P, 3P, 4P] }");
        if (p.StallAfterFails < 1) v.Error("stallAfterFails", "must be >= 1");
        if (p.ExposeFrames < 1 || p.WidenCapSeconds < 0f || p.WidenPerFailSeconds < 0f) v.Error("exposeFrames", "exposeFrames >= 1; widening >= 0");
        if (!p.ShellChannel.StartsWith("channel/", StringComparison.Ordinal) || !v.HasId(p.ShellChannel)) v.Error("shellChannel", $"unknown channel '{p.ShellChannel}'");
    }

    private static int Sectors(TerminalSyncParams p, int phase) => Patterns.Sectors.Count(ByPhase(p.Sectors, phase));

    /// <summary>Sectors to arm: 1 in a <c>one</c> phase, else <c>max(1, min(max(1, A), sectors) − stallDrops)</c>.</summary>
    public static int Needed(int playersUp, int sectors, bool onePhase, int stallDrops) =>
        onePhase ? 1 : Math.Max(1, Math.Min(Math.Max(1, playersUp), sectors) - stallDrops);

    private static int NeededFor(TerminalSyncParams p, int phase, int a, int stall) => Needed(a, Sectors(p, phase), ByPhase(p.LightMode, phase) == "one", stall);

    protected override void Start(TerminalSyncParams p, DirectorPieceState s, IDirectorContext ctx)
    {
        s.I[Latch] = -1;
        for (int i = 0; i < 4; i++) s.I[4 + i] = -1;
        s.M[Sync] = -1f;
        s.I[NextSocket] = -1; // the first lit terminal is picked by distance
        s.M[Timer] = p.IntroSeconds * SimConstants.TickRate;
        s.I[Step] = Intro;
        ctx.SetChannel(p.ShellChannel, 1f, 0);
    }

    protected override void OnPhase(TerminalSyncParams p, DirectorPieceState s, IDirectorContext ctx, int phase, int previous)
    {
        // A threshold: every terminal resets and the shell shuts (in the breather). Expose: then it opens for good.
        ClearTerminals(s, ctx);
        ctx.SetChannel(p.ShellChannel, 1f, 0);
        if (ByPhase(p.LightMode, phase) == "expose")
        {
            s.I[Step] = ExposeWait;
            s.M[Timer] = p.ExposeFrames;
            return;
        }
        s.I[Stall] = 0; // stall drops reset; the fail streak carries over
        s.I[Step] = Sealing; // the new door set rises (feature-deck), then the relight
    }

    protected override void Apply(TerminalSyncParams p, DirectorPieceState s, IDirectorContext ctx, bool phaseChanged)
    {
        int phase = ctx.Phase;
        int up = Math.Max(0, ctx.PlayersUp);
        switch (s.I[Step])
        {
            case Intro:
            case Relight:
                if (--s.M[Timer] > 0) break;
                Light(p, s, ctx, phase);
                s.I[Step] = Lit;
                break;
            case ExposeWait:
                if (--s.M[Timer] > 0) break;
                ctx.SetChannel(p.ShellChannel, 0f, 0); // for good: no more terminals
                s.I[Step] = Exposed;
                break;
            case Exposed:
                break;
            case Sealing:
                if (ctx.Segments.Sealing > 0) break;
                s.I[Step] = Relight;
                s.M[Timer] = p.RelightSeconds * SimConstants.TickRate;
                break;
            case Lit:
            {
                for (int i = 0; i < 4; i++)
                    if (s.I[i] == 1 && !ctx.IsUp(s.I[4 + i])) { s.I[i] = 2; s.I[4 + i] = -1; } // broken = armed
                // Q-060: the need follows A down at once but never rises mid-cycle (latched until the next light).
                s.I[Latch] = s.I[Latch] < 0 ? up : Math.Min(s.I[Latch], up);
                int needed = NeededFor(p, phase, s.I[Latch], s.I[Stall]);
                (int armedSectors, int armedAny) = Armed(p, s, ctx.Segments, phase, ctx.Layouts);
                if (armedSectors >= needed)
                {
                    OpenWindow(p, s, ctx, phase, up);
                    break;
                }
                if (armedAny > 0 && s.M[Sync] < 0) // the first armed terminal starts the sync window
                {
                    s.M[Sync] = (p.SyncSeconds.Resolve(up, ctx.PlayerCount, phase) + s.M[Widen]) * SimConstants.TickRate;
                    ctx.Emit("armed");
                }
                if (s.M[Sync] >= 0 && --s.M[Sync] <= 0)
                {
                    // Failed sync: disarm, wider next time, and after enough fails in a row one sector fewer (Q-095).
                    ClearTerminals(s, ctx);
                    s.I[Streak]++;
                    s.M[Widen] = MathF.Min(p.WidenCapSeconds, s.M[Widen] + p.WidenPerFailSeconds);
                    if (s.I[Streak] >= p.StallAfterFails) { s.I[Stall]++; s.I[Streak] = 0; }
                    s.I[Step] = Relight;
                    s.M[Timer] = p.FailRelightSeconds * SimConstants.TickRate;
                    ctx.Emit("failed");
                }
                break;
            }
            case Open:
                if (--s.M[Timer] > 0) break;
                ctx.SetChannel(p.ShellChannel, 1f, 0);
                ClearTerminals(s, ctx);
                s.I[Step] = Relight;
                s.M[Timer] = p.WindowRelightSeconds.Resolve(up, ctx.PlayerCount, phase) * SimConstants.TickRate;
                ctx.Emit("closed"); // a line phase drops its line here (the data's on branch)
                break;
        }
        float[][] sockets = p.Sockets.Resolve(ctx.Layouts);
        for (int i = 0; i < 4 && i < sockets.Length; i++)
            ctx.ShowZone(sockets[i][0], sockets[i][1], p.ZoneRadius, s.I[i] / 2f, s.I[i] == 1);
        // The rig's channels (presentation only): window left, the sync need and the armed sectors.
        bool open = s.I[Step] is Open or Exposed;
        ctx.SetChannel("channel/window-left", s.I[Step] == Open ? s.M[Timer] / SimConstants.TickRate : s.I[Step] == Exposed ? 999f : 0f, 0);
        ctx.SetChannel("channel/sync-need", open ? 0f : NeededFor(p, phase, s.I[Latch] >= 0 ? s.I[Latch] : up, s.I[Stall]), 0);
        ctx.SetChannel("channel/sync-armed", Armed(p, s, ctx.Segments, phase, ctx.Layouts).Sectors, 0);
    }

    private static (int Sectors, int Any) Armed(TerminalSyncParams p, DirectorPieceState s, SegmentSet seg, int phase, IReadOnlyDictionary<string, ArenaLayoutDef>? layouts)
    {
        float[][] sockets = p.Sockets.Resolve(layouts);
        string mode = ByPhase(p.Sectors, phase);
        int sectors = 0, any = 0;
        Span<bool> seen = stackalloc bool[4];
        for (int i = 0; i < 4 && i < sockets.Length; i++)
            if (s.I[i] == 2)
            {
                any++;
                int sector = Patterns.Sectors.At(mode, sockets[i][0], sockets[i][1], seg);
                if (!seen[sector]) { seen[sector] = true; sectors++; }
            }
        return (sectors, any);
    }

    private static void Light(TerminalSyncParams p, DirectorPieceState s, IDirectorContext ctx, int phase)
    {
        s.I[Latch] = -1; // a new cycle: the need reads A afresh
        if (ByPhase(p.LightMode, phase) == "one")
        {
            int i = s.I[NextSocket] < 0 ? Farthest(p, ctx) : s.I[NextSocket]; // the first one: the farthest from the team
            LightOne(p, s, ctx, i);
            s.I[NextSocket] = (i + 1) % 4; // then clockwise
            return;
        }
        for (int i = 0; i < 4; i++) LightOne(p, s, ctx, i);
    }

    private static void LightOne(TerminalSyncParams p, DirectorPieceState s, IDirectorContext ctx, int i)
    {
        s.I[i] = 1;
        float[] at = p.Sockets.Resolve(ctx.Layouts)[i];
        s.I[4 + i] = ctx.SpawnUnmarked(p.Terminal, at[0], at[1], p.OverrideDamage);
    }

    private static int Farthest(TerminalSyncParams p, IDirectorContext ctx)
    {
        float cx = 0f, cy = 0f;
        int n = 0;
        for (int slot = 0; slot < SimConstants.MaxPlayers; slot++)
            if (ctx.IsUpPlayer(slot)) { (float x, float y) = ctx.PlayerAt(slot); cx += x; cy += y; n++; }
        if (n > 0) { cx /= n; cy /= n; }
        int best = 0;
        float bestD = -1f;
        float[][] sockets = p.Sockets.Resolve(ctx.Layouts);
        for (int i = 0; i < 4; i++)
        {
            float dx = sockets[i][0] - cx, dy = sockets[i][1] - cy, d = dx * dx + dy * dy;
            if (d > bestD) { bestD = d; best = i; }
        }
        return best;
    }

    private static void OpenWindow(TerminalSyncParams p, DirectorPieceState s, IDirectorContext ctx, int phase, int up)
    {
        ClearTerminals(s, ctx); // terminals stay dark while the shell is open (no pre-arming)
        ctx.SetChannel(p.ShellChannel, 0f, 0);
        float seconds = ByPhase(p.LightMode, phase) == "all" && up <= 1 ? p.SoloWindowSeconds : p.WindowSeconds.Resolve(up, ctx.PlayerCount, phase);
        s.M[Timer] = seconds * SimConstants.TickRate;
        s.I[Step] = Open;
        s.I[Streak] = 0; // a success resets the fail streak and the stall drops
        s.I[Stall] = 0;
        ctx.Emit("synced");
    }

    private static void ClearTerminals(DirectorPieceState s, IDirectorContext ctx)
    {
        for (int i = 0; i < 4; i++)
        {
            if (s.I[4 + i] >= 0) ctx.Remove(s.I[4 + i]);
            s.I[i] = 0;
            s.I[4 + i] = -1;
        }
        s.M[Sync] = -1f;
    }

    protected override DirectorStatus? Status(TerminalSyncParams p, DirectorPieceState s, SegmentSet seg, int phase, int playersUp, string bossName, IReadOnlyDictionary<string, ArenaLayoutDef>? layouts)
    {
        int needA = s.I[Latch] >= 0 ? s.I[Latch] : playersUp; // the HUD shows the sim's latched A, else live
        int step = s.I[Step];
        string text = step switch
        {
            Open => $"CORE OPEN  {MathF.Ceiling(s.M[Timer] / SimConstants.TickRate):0}s",
            Sealing => "SECTOR SEALING",
            ExposeWait or Exposed => "CORE EXPOSED",
            Lit when s.M[Sync] >= 0 => $"SYNC  {MathF.Ceiling(s.M[Sync] / SimConstants.TickRate):0}s · arm {NeededFor(p, phase, needA, s.I[Stall])} in different sectors",
            Lit => "ARM A TERMINAL",
            _ => bossName.ToUpperInvariant(),
        };
        var terminals = new int[4];
        var sectors = new int[4];
        string mode = ByPhase(p.Sectors, phase);
        float[][] sockets = p.Sockets.Resolve(layouts);
        for (int i = 0; i < 4 && i < sockets.Length; i++) { terminals[i] = s.I[i]; sectors[i] = Patterns.Sectors.At(mode, sockets[i][0], sockets[i][1], seg); }
        bool open = step is Open or Exposed;
        int armed = 0;
        for (int sec = 0; sec < 4; sec++)
            for (int i = 0; i < 4; i++)
                if (terminals[i] == 2 && sectors[i] == sec) { armed++; break; }
        float total = p.SyncSeconds.Resolve(needA, 1, phase) + s.M[Widen];
        var sync = new SyncView(Sectors(p, phase), NeededFor(p, phase, needA, s.I[Stall]), terminals, sectors,
                                s.M[Sync] >= 0 ? s.M[Sync] / SimConstants.TickRate : -1f, open,
                                step == Exposed ? float.PositiveInfinity : open ? s.M[Timer] / SimConstants.TickRate : 0f, s.I[Stall], total, armed);
        return new DirectorStatus(text, sync, "Core destroyed");
    }
}

/// <summary>A deck card (lockdown-ai.md "Door variety"): drop one of <see cref="Sets"/> (segment indices) for <see cref="DownSeconds"/>.</summary>
public sealed record DeckCardDef
{
    public string Id { get; init; } = "";
    public float Weight { get; init; } = 1f;
    public float DownSeconds { get; init; } = 8f;
    public int[][] Sets { get; init; } = [];
}

public sealed record FeatureDeckParams
{
    /// <summary>The segments [minX, minY, maxX, maxY] (usually <c>{ "layout": "doors" }</c>), up to 16.</summary>
    public required AreasRef Segments { get; init; }
    /// <summary>The feature kind each segment is.</summary>
    public string Feature { get; init; } = EngineFeatures.Door;
    /// <summary>A player inside a segment when it goes solid is pushed out and takes this.</summary>
    public float PushDamage { get; init; } = 8f;
    public int DropWarningFrames { get; init; } = 60;
    /// <summary>A threshold's seal and a line's rise.</summary>
    public int RiseWarningFrames { get; init; } = 90;
    /// <summary>
    /// By phase: <c>none</c> (no segments), <c>alternate</c> (one line group at a time; a <c>verb/feature-set</c> on
    /// <see cref="LineHandle"/> with op <c>drop</c> drops it, then the next one rises), <c>deck</c> (every segment; cards
    /// from <see cref="Cards"/> drop sets on a timer) or <c>drop-all</c> (every segment drops for good; no seal).
    /// </summary>
    public string[] Mode { get; init; } = ["none", "alternate", "deck", "drop-all"];
    /// <summary>The line groups (segment indices), for <c>alternate</c> phases and the <c>halves</c> sector rule.</summary>
    public int[][] Lines { get; init; } = [[0, 1, 2, 3], [4, 5, 6, 7]];
    public int FirstLine { get; init; }
    /// <summary><c>alternate</c>, or <c>random</c> (seeded; never 3 in a row).</summary>
    public string LineOrder { get; init; } = "alternate";
    /// <summary>How long a dropped segment stays down, by phase (<c>deck</c> phases use the card's).</summary>
    public Adaptive DownSeconds { get; init; } = 8f;
    /// <summary>The deck: weighted, never the same card twice in a row; one of its sets at random.</summary>
    public DeckCardDef[] Cards { get; init; } = [];
    /// <summary>Seconds between cards by players up (A = 1–4): [low, high] each; the next roll waits until every segment is up.</summary>
    public float[][] CardEverySeconds { get; init; } = [[5f, 7f], [8f, 12f], [8f, 12f], [8f, 12f]];
    /// <summary>The handle a <c>verb/feature-set</c> uses to drop the line group that exists now.</summary>
    public string LineHandle { get; init; } = "door-line";
}

/// <summary>
/// <c>piece/feature-deck</c> (ADR-0004 §8; lockdown-ai.md "Door rules" and "Door variety"): a set of feature segments
/// (<c>feature/door</c>) the director drives. A threshold resets them and seals the new phase's set with a warning (or, in a
/// <c>drop-all</c> phase, drops every one for good). <c>alternate</c> phases hold one line group: dropping it (a step, by
/// handle) lowers it for its down time, then the next group rises (alternate, or seeded random never 3 in a row).
/// <c>deck</c> phases hold every segment and drop one card's set at a time on a timer by players up, waiting until every
/// segment (and revive hold) is back up. Every change has its warning; bodies inside a rising segment are pushed out.
/// Draws come from the encounter stream: line order, card, set, interval. Uses: the Lockdown AI's door cross; any arena that
/// rearranges (a biome-2 flood gate deck, shutters).
/// State: I 0 the last card (−1 = none), I 1 the same-line run; M 0 frames to the next card, M 1 the active card's down seconds.
/// The segments themselves are the director's shared <see cref="SegmentSet"/>.
/// </summary>
public sealed class FeatureDeckPiece : DirectorPiece<FeatureDeckParams>
{
    public override string Id => "piece/feature-deck";

    private const int LastCard = 0, SameRun = 1;
    private const int NextRoll = 0, CardDown = 1;

    protected override void Validate(FeatureDeckParams p, ParamValidation v)
    {
        if (p.Segments.Inline is float[][] segs && (segs.Length is 0 or > SegmentSet.Max || Array.Exists(segs, r => r.Length != 4)))
            v.Error("segments", $"1-{SegmentSet.Max} segments [minX, minY, maxX, maxY]");
        if (!v.HasFeature(p.Feature)) v.Error("feature", $"unknown feature kind '{p.Feature}'");
        if (p.PushDamage < 0f) v.Error("pushDamage", "must be >= 0");
        if (p.DropWarningFrames < 60 || p.RiseWarningFrames < 60) v.Error("dropWarningFrames", "every door change has at least 60 f of warning");
        if (p.Mode.Length == 0 || Array.Exists(p.Mode, m => m is not ("none" or "alternate" or "deck" or "drop-all"))) v.Error("mode", "by phase: none | alternate | deck | drop-all");
        if (p.LineOrder is not ("alternate" or "random")) v.Error("lineOrder", "alternate | random");
        if (p.Lines.Length is 1 or > 2 || Array.Exists(p.Lines, l => l.Length == 0 || Array.Exists(l, i => i is < 0 or >= SegmentSet.Max))) v.Error("lines", "two groups of segment indices");
        if (p.FirstLine < 0 || p.FirstLine >= Math.Max(1, p.Lines.Length)) v.Error("firstLine", "an index into lines");
        foreach (DeckCardDef d in p.Cards)
            if (!(d.Weight > 0f) || !(d.DownSeconds > 0f) || d.Sets.Length == 0 || Array.Exists(d.Sets, set => set.Length == 0 || Array.Exists(set, i => i is < 0 or >= SegmentSet.Max)))
                v.Error("cards", $"'{d.Id}': weight and downSeconds > 0, sets of segment indices");
        if (Array.IndexOf(p.Mode, "deck") >= 0 && p.Cards.Length == 0) v.Error("cards", "a deck phase needs cards");
        if (p.CardEverySeconds.Length != 4 || Array.Exists(p.CardEverySeconds, x => x.Length != 2 || x[0] > x[1])) v.Error("cardEverySeconds", "4 [low, high] pairs (1-4 players up)");
    }

    protected override IEnumerable<int> WarningTicks(FeatureDeckParams p) => [p.DropWarningFrames, p.RiseWarningFrames];

    protected override void Start(FeatureDeckParams p, DirectorPieceState s, IDirectorContext ctx)
    {
        SegmentSet seg = ctx.Segments;
        float[][] rects = p.Segments.Resolve(ctx.Layouts);
        seg.Count = Math.Min(rects.Length, SegmentSet.Max);
        for (int i = 0; i < seg.Count; i++) seg.Rects[i] = rects[i];
        seg.Lines = p.Lines;
        seg.Line = p.FirstLine;
        s.I[LastCard] = -1;
    }

    private static string Mode(FeatureDeckParams p, int phase) => ByPhase(p.Mode, phase);

    /// <summary>A phase's standing segments: the line group that exists now, every segment, or none.</summary>
    private static List<ObjectiveArea> Doors(FeatureDeckParams p, SegmentSet seg, int phase)
    {
        var doors = new List<ObjectiveArea>();
        string mode = Mode(p, phase);
        if (mode == "alternate") foreach (int i in seg.LineSegments(seg.Line)) doors.Add(seg.Area(i));
        else if (mode == "deck") for (int i = 0; i < seg.Count; i++) doors.Add(seg.Area(i));
        return doors;
    }

    protected override void OnPhase(FeatureDeckParams p, DirectorPieceState s, IDirectorContext ctx, int phase, int previous)
    {
        SegmentSet seg = ctx.Segments;
        if (Mode(p, phase) == "drop-all")
        {
            for (int i = 0; i < seg.Count; i++) if (seg.Base[i] is 0 or 3) Drop(p, seg, i); // every door drops for good
            return;
        }
        for (int i = 0; i < seg.Count; i++) { seg.Base[i] = 0; seg.BaseTimer[i] = 0f; } // every segment up
        if (Mode(p, phase) == "alternate") // only the current line exists
            for (int g = 0; g < seg.Lines.Length; g++)
                if (g != seg.Line) foreach (int i in seg.Lines[g]) seg.Base[i] = 4;
        if (p.Cards.Length > 0) s.M[NextRoll] = CardInterval(p, ctx, Math.Max(0, ctx.PlayersUp));
        // The new set rises with a warning (in the breather), the old one standing meanwhile.
        seg.Sealing = p.RiseWarningFrames;
        ctx.SetFeatures(p.Feature, Doors(p, seg, previous), Doors(p, seg, phase), new FeatureWith(SolidDamage: p.PushDamage));
    }

    protected override void Update(FeatureDeckParams p, DirectorPieceState s, IDirectorContext ctx, bool phaseChanged)
    {
        SegmentSet seg = ctx.Segments;
        int phase = ctx.Phase;
        if (phaseChanged || seg.Sealing > 0 || Mode(p, phase) == "none") return;
        string mode = Mode(p, phase);
        float down = mode == "deck" ? s.M[CardDown] : ctx.Resolve(p.DownSeconds);
        for (int i = 0; i < seg.Count; i++)
        {
            int state = seg.Base[i];
            if (state is 0 or 4 || --seg.BaseTimer[i] > 0) continue;
            switch (state)
            {
                case 1: seg.Base[i] = 2; seg.BaseTimer[i] = down * SimConstants.TickRate; break;
                case 2:
                    if (mode != "deck") { seg.Base[i] = 4; break; } // a line goes (the next one rises below); drop-all: gone
                    seg.Base[i] = 3; seg.BaseTimer[i] = p.DropWarningFrames; break;
                case 3: seg.Base[i] = 0; break; // up again: bodies in the way are pushed out
            }
        }
        if (mode != "alternate") return;
        // Once the old line is fully gone, the next line (alternate, or seeded random never 3 in a row) rises with the seal
        // warning; sectors follow it from this tick.
        foreach (int i in seg.LineSegments(seg.Line)) if (seg.Base[i] != 4) return;
        int next = seg.Line;
        if (p.LineOrder == "alternate" || s.I[SameRun] >= 2) next = 1 - next;
        else next = ctx.Random.NextInt(2);
        s.I[SameRun] = next == seg.Line ? s.I[SameRun] + 1 : 1;
        seg.Line = next;
        foreach (int i in seg.LineSegments(next)) { seg.Base[i] = 3; seg.BaseTimer[i] = p.RiseWarningFrames; }
    }

    protected override void Apply(FeatureDeckParams p, DirectorPieceState s, IDirectorContext ctx, bool phaseChanged)
    {
        SegmentSet seg = ctx.Segments;
        int phase = ctx.Phase;
        if (seg.Sealing > 0)
        {
            if (--seg.Sealing == 0) ctx.SetFeatures(p.Feature, Doors(p, seg, phase), [], new FeatureWith(SolidDamage: p.PushDamage));
            return;
        }
        if (phaseChanged || Mode(p, phase) == "none") return;
        if (Mode(p, phase) == "deck" && --s.M[NextRoll] <= 0) NextCard(p, s, ctx);
        ApplySegments(p, seg, ctx);
    }

    /// <summary>A <c>verb/feature-set</c> on the line handle: <c>drop</c> lowers the line group that exists now (alternate phases).</summary>
    public override bool OnFeatureSet(FeatureDeckParams p, DirectorPieceState s, IDirectorContext ctx, string handle, string op)
    {
        if (handle != p.LineHandle) return false;
        if (op == "drop" && Mode(p, ctx.Phase) == "alternate")
            foreach (int i in ctx.Segments.LineSegments(ctx.Segments.Line)) Drop(p, ctx.Segments, i);
        return true;
    }

    private static void NextCard(FeatureDeckParams p, DirectorPieceState s, IDirectorContext ctx)
    {
        SegmentSet seg = ctx.Segments;
        for (int i = 0; i < seg.Count; i++) if (seg.Base[i] != 0 || seg.Hold[i] != 0) return; // wait until every segment is up (holds too)
        int last = s.I[LastCard];
        float total = 0f;
        for (int k = 0; k < p.Cards.Length; k++) if (k != last || p.Cards.Length == 1) total += p.Cards[k].Weight;
        float r = ctx.Random.NextFloat() * total;
        int pick = 0;
        for (int k = 0; k < p.Cards.Length; k++)
        {
            if (k == last && p.Cards.Length > 1) continue;
            pick = k;
            r -= p.Cards[k].Weight;
            if (r < 0f) break;
        }
        DeckCardDef d = p.Cards[pick];
        foreach (int i in d.Sets[ctx.Random.NextInt(d.Sets.Length)]) Drop(p, seg, i);
        s.M[CardDown] = d.DownSeconds;
        s.I[LastCard] = pick;
        s.M[NextRoll] = CardInterval(p, ctx, Math.Max(0, ctx.PlayersUp));
    }

    private static float CardInterval(FeatureDeckParams p, IDirectorContext ctx, int up)
    {
        float[] range = p.CardEverySeconds[Math.Clamp(up, 1, 4) - 1];
        return (range[0] + ctx.Random.NextFloat() * (range[1] - range[0])) * SimConstants.TickRate;
    }

    private static void Drop(FeatureDeckParams p, SegmentSet seg, int i)
    {
        if (i >= seg.Count) return;
        seg.Base[i] = 1;
        seg.BaseTimer[i] = p.DropWarningFrames;
    }

    /// <summary>The features from the segment states: up and dropping ones are on (unless held open); dropping and rising ones warn.</summary>
    private static void ApplySegments(FeatureDeckParams p, SegmentSet seg, IDirectorContext ctx)
    {
        var closed = new List<ObjectiveArea>();
        var warn = new List<ObjectiveArea>();
        for (int i = 0; i < seg.Count; i++)
        {
            int state = seg.Base[i], hold = seg.Hold[i];
            bool baseClosed = state is 0 or 1;
            if (seg.Closed(i)) closed.Add(seg.Area(i));
            if (state is 1 or 3 || (baseClosed && hold is 1 or 3)) warn.Add(seg.Area(i)); // revive drops warn like any drop
        }
        ctx.SetFeatures(p.Feature, closed, warn, new FeatureWith(SolidDamage: p.PushDamage));
    }
}

public sealed record RevivePathDoorsParams
{
    /// <summary>How long a path segment stays open at most (the revive ending closes it sooner).</summary>
    public float HoldSeconds { get; init; } = 6f;
    public int WarningFrames { get; init; } = 60;
    /// <summary>By phase: the sector rule (<c>halves</c>: the line group's nearest segment opens; <c>quadrants</c>: connectors).</summary>
    public string[] Sectors { get; init; } = ["one", "halves", "quadrants", "one"];
    /// <summary>The phases it runs in.</summary>
    public int[] Phases { get; init; } = [1, 2];
    /// <summary>The segments (inner first) between two neighbouring quadrants, keyed "a-b" with a &lt; b.</summary>
    public Dictionary<string, int[]> Connectors { get; init; } = new()
    {
        ["0-1"] = [2, 3], ["1-2"] = [6, 7], ["2-3"] = [0, 1], ["0-3"] = [4, 5],
    };
}

/// <summary>
/// <c>piece/revive-path-doors</c> (ADR-0004 §8 (+); lockdown-ai.md "Door rules", M5 revive across doors): when a 2P+ player goes
/// out with a revive charge left, the segments on the shortest path between their marker's sector and the nearest up teammate's
/// open (after the warning) for at most <c>holdSeconds</c>, or until the revive ends, then rise with the usual warning and push.
/// Neighbouring quadrants open one connector; opposite ones open two via the neighbour whose segments sit nearer the pair;
/// <c>halves</c> opens the line's nearest segment; nothing in the same sector or when the way is already open. A hold overlays
/// the feature-deck's segment states (a segment down for either stays down). Uses: the Lockdown AI's doors; any sectored arena.
/// State: I 0–3 per player, their down was handled. The holds are the director's shared <see cref="SegmentSet"/>.
/// </summary>
public sealed class RevivePathDoorsPiece : DirectorPiece<RevivePathDoorsParams>
{
    public override string Id => "piece/revive-path-doors";

    protected override void Validate(RevivePathDoorsParams p, ParamValidation v)
    {
        if (!(p.HoldSeconds > 0f)) v.Error("holdSeconds", "must be > 0");
        if (p.WarningFrames < 60) v.Error("warningFrames", "every door change has at least 60 f of warning");
        if (p.Sectors.Length == 0 || Array.Exists(p.Sectors, m => !Patterns.Sectors.Valid(m))) v.Error("sectors", "by phase: one | halves | quadrants");
        foreach ((string key, int[] arm) in p.Connectors)
            if (key is not ("0-1" or "1-2" or "2-3" or "0-3") || arm.Length == 0) v.Error("connectors", "keys 0-1, 1-2, 2-3, 0-3; each a list of segment indices");
    }

    protected override IEnumerable<int> WarningTicks(RevivePathDoorsParams p) => [p.WarningFrames];

    protected override void OnPhase(RevivePathDoorsParams p, DirectorPieceState s, IDirectorContext ctx, int phase, int previous)
    {
        SegmentSet seg = ctx.Segments; // a threshold: every hold ends at once (the new doors take over)
        for (int i = 0; i < SegmentSet.Max; i++) { seg.Hold[i] = 0; seg.HoldTimer[i] = 0f; seg.HoldMarker[i] = 0; }
    }

    protected override void Update(RevivePathDoorsParams p, DirectorPieceState s, IDirectorContext ctx, bool phaseChanged)
    {
        SegmentSet seg = ctx.Segments;
        int phase = ctx.Phase;
        if (phaseChanged || seg.Sealing > 0 || Array.IndexOf(p.Phases, phase) < 0) return;
        for (int slot = 0; slot < SimConstants.MaxPlayers; slot++)
        {
            if (!ctx.ReviveMarkerOpen(slot)) { s.I[slot] = 0; continue; }
            if (s.I[slot] != 0) continue;
            s.I[slot] = 1;
            (float X, float Y) at = ctx.PlayerAt(slot), mate = default;
            float best = float.MaxValue;
            for (int q = 0; q < SimConstants.MaxPlayers; q++)
            {
                if (q == slot || !ctx.IsUpPlayer(q)) continue;
                (float qx, float qy) = ctx.PlayerAt(q);
                float d = (qx - at.X) * (qx - at.X) + (qy - at.Y) * (qy - at.Y);
                if (d < best) (best, mate) = (d, (qx, qy));
            }
            if (best == float.MaxValue) continue; // nobody up to come
            foreach (int i in PathSegments(p, seg, ByPhase(p.Sectors, phase), at, mate))
            {
                seg.HoldMarker[i] = slot;
                if (seg.Hold[i] == 3) { seg.Hold[i] = 2; seg.HoldTimer[i] = p.HoldSeconds * SimConstants.TickRate; } // still open: hold again
                else { seg.Hold[i] = 1; seg.HoldTimer[i] = p.WarningFrames; }
            }
        }
        for (int i = 0; i < seg.Count; i++)
        {
            switch (seg.Hold[i])
            {
                case 1:
                    if (--seg.HoldTimer[i] > 0) break;
                    seg.Hold[i] = 2;
                    seg.HoldTimer[i] = p.HoldSeconds * SimConstants.TickRate;
                    break;
                case 2:
                    if (--seg.HoldTimer[i] > 0 && ctx.ReviveMarkerOpen(seg.HoldMarker[i])) break; // the revive ended, or time's up
                    seg.Hold[i] = 3;
                    seg.HoldTimer[i] = p.WarningFrames;
                    break;
                case 3:
                    if (--seg.HoldTimer[i] <= 0) seg.Hold[i] = 0; // closes (if its base is up): bodies in it are pushed
                    break;
            }
        }
    }

    private int[] Connector(RevivePathDoorsParams p, int a, int b) =>
        p.Connectors.TryGetValue($"{Math.Min(a, b)}-{Math.Max(a, b)}", out int[]? arm) ? arm : [];

    /// <summary>
    /// The segments to open between two points: none in the same sector; the line's segment nearest their midpoint
    /// (<c>halves</c>); one segment per crossed connector (<c>quadrants</c>, the shorter way round for opposite quadrants).
    /// A connector that already has an open segment needs nothing.
    /// </summary>
    private List<int> PathSegments(RevivePathDoorsParams p, SegmentSet seg, string mode, (float X, float Y) a, (float X, float Y) b)
    {
        int sa = Patterns.Sectors.At(mode, a.X, a.Y, seg), sb = Patterns.Sectors.At(mode, b.X, b.Y, seg);
        var path = new List<int>();
        if (sa == sb) return path;
        (float mx, float my) = ((a.X + b.X) * 0.5f, (a.Y + b.Y) * 0.5f);
        int Nearest(int[] arm, out float dist)
        {
            int best = arm.Length > 0 ? arm[0] : -1;
            dist = float.MaxValue;
            foreach (int i in arm)
            {
                if (i >= seg.Count) continue;
                if (!seg.Closed(i)) { dist = 0f; return -1; } // already open: nothing to drop on this connector
                (float cx, float cy) = seg.Centre(i);
                float d = (cx - mx) * (cx - mx) + (cy - my) * (cy - my);
                if (d < dist) (best, dist) = (i, d);
            }
            return best;
        }
        if (mode == "halves")
        {
            int s = Nearest(seg.LineSegments(seg.Line), out _);
            if (s >= 0) path.Add(s);
            return path;
        }
        if (((sa - sb) & 3) is 1 or 3) // neighbouring quadrants: one connector
        {
            int s = Nearest(Connector(p, sa, sb), out _);
            if (s >= 0) path.Add(s);
            return path;
        }
        // Opposite quadrants: through either neighbour; take the way whose segments sit nearer the pair.
        int best1 = -1, best2 = -1;
        float bestCost = float.MaxValue;
        foreach (int via in new[] { (sa + 1) & 3, (sa + 3) & 3 })
        {
            int s1 = Nearest(Connector(p, sa, via), out float d1), s2 = Nearest(Connector(p, via, sb), out float d2);
            if (d1 + d2 < bestCost) (best1, best2, bestCost) = (s1, s2, d1 + d2);
        }
        if (best1 >= 0) path.Add(best1);
        if (best2 >= 0) path.Add(best2);
        return path;
    }
}

public sealed record OccupiedSectorSpawnsParams
{
    /// <summary>Add vents [x, y] (inline or a layout reference).</summary>
    public required PointsRef Vents { get; init; }
    /// <summary>By phase: the sector rule.</summary>
    public string[] Sectors { get; init; } = ["one", "halves", "quadrants", "one"];
}

/// <summary>
/// <c>piece/occupied-sector-spawns</c> (ADR-0004 §8 (+); lockdown-ai.md "Adds"): every tick, the wave's adds come from the vents,
/// each weighted by the up players in its sector (downed bodies don't count); every vent equal when nobody is up. Uses: the
/// Lockdown AI's vents; any sectored arena that should press the occupied side.
/// </summary>
public sealed class OccupiedSectorSpawnsPiece : DirectorPiece<OccupiedSectorSpawnsParams>
{
    public override string Id => "piece/occupied-sector-spawns";

    protected override void Validate(OccupiedSectorSpawnsParams p, ParamValidation v)
    {
        if (Array.Exists(p.Vents.Inline ?? [], x => x.Length != 2)) v.Error("vents", "each vent is [x, y]");
        if (p.Sectors.Length == 0 || Array.Exists(p.Sectors, m => !Patterns.Sectors.Valid(m))) v.Error("sectors", "by phase: one | halves | quadrants");
    }

    protected override void Apply(OccupiedSectorSpawnsParams p, DirectorPieceState s, IDirectorContext ctx, bool phaseChanged)
    {
        float[][] vents = p.Vents.Resolve(ctx.Layouts);
        if (vents.Length == 0) return;
        string mode = ByPhase(p.Sectors, ctx.Phase);
        Span<int> upIn = stackalloc int[4];
        int up = 0;
        for (int slot = 0; slot < SimConstants.MaxPlayers; slot++)
            if (ctx.IsUpPlayer(slot)) { (float x, float y) = ctx.PlayerAt(slot); upIn[Patterns.Sectors.At(mode, x, y, ctx.Segments)]++; up++; }
        var points = new List<(float X, float Y)>();
        foreach (float[] v in vents)
        {
            int weight = up == 0 ? 1 : upIn[Patterns.Sectors.At(mode, v[0], v[1], ctx.Segments)];
            for (int k = 0; k < weight; k++) points.Add((v[0], v[1]));
        }
        if (points.Count > 0) ctx.SetSpawns(points, 1f);
    }
}
