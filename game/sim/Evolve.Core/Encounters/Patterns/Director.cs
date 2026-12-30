using System;
using System.Collections.Generic;
using Evolve.Core.Content;
using Evolve.Core.Effects;
using Evolve.Core.Effects.Verbs;
using Evolve.Core.Simulation;

namespace Evolve.Core.Encounters.Patterns;

/// <summary>
/// One director piece's state (ADR-0004 §3 "No state outside PieceState", sized for the director's longer-lived pieces): a
/// fixed block of numbers the director runner owns and hashes with the boss. Each piece documents its slots.
/// </summary>
public sealed class DirectorPieceState
{
    public const int Size = 48;
    public readonly float[] M = new float[Size];
    public readonly int[] I = new int[Size];

    internal void MixInto(ref ulong h)
    {
        foreach (float v in M) StateHash.Mix(ref h, v);
        foreach (int v in I) StateHash.Mix(ref h, v);
    }
}

/// <summary>
/// A director's door segments (ADR-0004 §5 "segments", §7 "Doors become <c>feature/door</c> instances"): the one shared
/// table <c>piece/feature-deck</c> configures and drives, <c>piece/revive-path-doors</c> holds open, and the sector rules
/// read (the active line group splits the arena in halves). Per segment: a base state (0 up, 1 dropping, 2 down, 3 rising,
/// 4 absent) with its timer, and a hold overlay (0 none, 1 opening, 2 held open, 3 closing) with its timer and the slot it
/// opened for. A segment blocks bodies while its base is up or dropping and no hold has opened it.
/// </summary>
public sealed class SegmentSet
{
    public const int Max = 16;
    /// <summary>Configured by the deck (0 = no segments).</summary>
    public int Count;
    /// <summary>[minX, minY, maxX, maxY] per segment, resolved from the deck's layout (derived; not state).</summary>
    public readonly float[][] Rects = new float[Max][];
    public readonly int[] Base = new int[Max];
    public readonly float[] BaseTimer = new float[Max];
    public readonly int[] Hold = new int[Max];
    public readonly float[] HoldTimer = new float[Max];
    public readonly int[] HoldMarker = new int[Max];
    /// <summary>The line group that exists now (the halves sector rule splits along it).</summary>
    public int Line;
    /// <summary>The line groups (segment indices per group), from the deck (derived; not state).</summary>
    public int[][] Lines = [];
    /// <summary>Frames left of the threshold seal (the new door set rising); the cycle and the holds wait for it.</summary>
    public int Sealing;

    /// <summary>True while segment <paramref name="i"/> blocks bodies (base up or dropping, not held open).</summary>
    public bool Closed(int i) => Base[i] is 0 or 1 && Hold[i] is 0 or 1;

    public (float X, float Y) Centre(int i) => ((Rects[i][0] + Rects[i][2]) * 0.5f, (Rects[i][1] + Rects[i][3]) * 0.5f);

    public ObjectiveArea Area(int i) => new(Rects[i][0], Rects[i][1], Rects[i][2], Rects[i][3]);

    /// <summary>The current line group's segments (empty without groups).</summary>
    public int[] LineSegments(int line) => line >= 0 && line < Lines.Length ? Lines[line] : [];

    internal void MixInto(ref ulong h)
    {
        StateHash.Mix(ref h, Count);
        for (int i = 0; i < Count; i++)
        {
            StateHash.Mix(ref h, Base[i]);
            StateHash.Mix(ref h, BaseTimer[i]);
            StateHash.Mix(ref h, Hold[i]);
            StateHash.Mix(ref h, HoldTimer[i]);
            StateHash.Mix(ref h, HoldMarker[i]);
        }
        StateHash.Mix(ref h, Line);
        StateHash.Mix(ref h, Sealing);
    }
}

/// <summary>
/// How a director splits the arena into sectors (lockdown-ai.md "Sync rules"): <c>one</c> (the whole arena), <c>halves</c>
/// (the two sides of the line group that exists now: a wide line splits north/south, a tall one east/west) or
/// <c>quadrants</c> (NE 0, SE 1, SW 2, NW 3, clockwise). Index 0 is north (or east) for halves.
/// </summary>
public static class Sectors
{
    public static int Count(string mode) => mode switch { "halves" => 2, "quadrants" => 4, _ => 1 };

    public static bool Valid(string mode) => mode is "one" or "halves" or "quadrants";

    public static int At(string mode, float x, float y, SegmentSet segments)
    {
        switch (mode)
        {
            case "halves":
            {
                int[] line = segments.LineSegments(segments.Line);
                if (line.Length == 0) return y >= 0f ? 0 : 1;
                float minX = float.MaxValue, minY = float.MaxValue, maxX = float.MinValue, maxY = float.MinValue;
                foreach (int i in line)
                {
                    float[] r = segments.Rects[i];
                    minX = MathF.Min(minX, r[0]); minY = MathF.Min(minY, r[1]);
                    maxX = MathF.Max(maxX, r[2]); maxY = MathF.Max(maxY, r[3]);
                }
                // A wide line splits north / south at its centre; a tall one east / west.
                return maxX - minX >= maxY - minY ? (y >= (minY + maxY) * 0.5f ? 0 : 1) : (x >= (minX + maxX) * 0.5f ? 0 : 1);
            }
            case "quadrants":
                return x >= 0f ? (y >= 0f ? 0 : 1) : (y >= 0f ? 3 : 2);
            default:
                return 0;
        }
    }
}

/// <summary>The HUD line and sync view a director piece shows for its wave (ui-ux §13.1), in place of the objective's own.</summary>
public sealed record DirectorStatus(string Text, SyncView? Sync, string? SuccessText = null);

/// <summary>
/// What a director piece sees (ADR-0004 §7 "director"): the boss (its channels and phase), the players, the arena's layouts
/// and features (objective-owned, like the old objective director's), the encounter random stream, objective targets,
/// spawn points and zones. Runs at the objective's place in the tick (after the enemies), as the old director did.
/// </summary>
public interface IDirectorContext
{
    int BossId { get; }
    float BossX { get; }
    float BossY { get; }
    int Phase { get; }
    int PlayerCount { get; }
    int PlayersUp { get; }
    float Resolve(Adaptive value);
    /// <summary>The run plays this step of the ladder or a later one.</summary>
    bool StepReached(string difficulty) => false;
    ref Pcg32 Random { get; }
    (float HalfWidth, float HalfDepth) ArenaHalf { get; }
    IReadOnlyDictionary<string, ArenaLayoutDef>? Layouts { get; }
    (float X, float Y) PlayerAt(int slot);
    bool IsUpPlayer(int slot);
    bool ReviveMarkerOpen(int slot);
    int SpawnUnmarked(string enemyId, float x, float y, float hp);
    void Remove(int enemyId);
    bool IsUp(int enemyId);
    void ShowZone(float x, float y, float radius, float fill, bool goal);
    void SetSpawns(IReadOnlyList<(float X, float Y)> points, float scale);
    void SetFeatures(string kind, IReadOnlyList<ObjectiveArea> on, IReadOnlyList<ObjectiveArea> warning, FeatureWith with);
    /// <summary>Put a feature on an area for the rest of the wave, after a warning.</summary>
    void AddFeature(string kind, ObjectiveArea area, int warnFrames, float? damage) { }
    float Channel(string id);
    void SetChannel(string id, float value, int frames);
    SegmentSet Segments { get; }
    /// <summary>Run this piece's <c>on</c> branch for <paramref name="outcome"/> now (instant steps).</summary>
    void Emit(string outcome);
}

/// <summary>
/// A director piece (ADR-0004 §7–§8): a generic C# plug-in for a boss's second track, the director, registered by ID like
/// attack pieces (<c>piece/…</c>, named by what it does). The director runs every piece every tick in list order, in two
/// passes: <see cref="Update"/> (timers) then <see cref="Apply"/> (decisions and the world), after <see cref="OnPhase"/> on a
/// threshold. Outcomes run the entry's <c>on</c> branch (instant steps). Contract test: <c>DirectorTests</c>.
/// </summary>
public interface IDirectorPiece
{
    string Id { get; }
    Type ParamsType { get; }
    IReadOnlyList<string> Outcomes { get; }
    void Validate(object parameters, ParamValidation validation);
    /// <summary>Every warning it shows (frames), for the telegraph floor.</summary>
    IEnumerable<int> WarningTicks(object parameters);
    /// <summary>The first director tick (the boss has just spawned).</summary>
    void Start(object parameters, DirectorPieceState state, IDirectorContext context);
    /// <summary>The boss crossed into <paramref name="phase"/> this tick (before the passes).</summary>
    void OnPhase(object parameters, DirectorPieceState state, IDirectorContext context, int phase, int previous);
    void Update(object parameters, DirectorPieceState state, IDirectorContext context, bool phaseChanged);
    void Apply(object parameters, DirectorPieceState state, IDirectorContext context, bool phaseChanged);
    /// <summary>A <c>verb/feature-set</c> from a director branch, offered to each piece first; true = handled.</summary>
    bool OnFeatureSet(object parameters, DirectorPieceState state, IDirectorContext context, string handle, string op) => false;
    /// <summary>The HUD line, or null to leave the objective's.</summary>
    DirectorStatus? Status(object parameters, DirectorPieceState state, SegmentSet segments, int phase, int playersUp, string bossName, IReadOnlyDictionary<string, ArenaLayoutDef>? layouts) => null;
}

/// <summary>Typed base class for director pieces.</summary>
public abstract class DirectorPiece<TParams> : IDirectorPiece where TParams : class
{
    public abstract string Id { get; }
    public Type ParamsType => typeof(TParams);
    public virtual IReadOnlyList<string> Outcomes { get; } = [];
    void IDirectorPiece.Validate(object p, ParamValidation v) => Validate((TParams)p, v);
    IEnumerable<int> IDirectorPiece.WarningTicks(object p) => WarningTicks((TParams)p);
    void IDirectorPiece.Start(object p, DirectorPieceState s, IDirectorContext c) => Start((TParams)p, s, c);
    void IDirectorPiece.OnPhase(object p, DirectorPieceState s, IDirectorContext c, int phase, int previous) => OnPhase((TParams)p, s, c, phase, previous);
    void IDirectorPiece.Update(object p, DirectorPieceState s, IDirectorContext c, bool changed) => Update((TParams)p, s, c, changed);
    void IDirectorPiece.Apply(object p, DirectorPieceState s, IDirectorContext c, bool changed) => Apply((TParams)p, s, c, changed);
    bool IDirectorPiece.OnFeatureSet(object p, DirectorPieceState s, IDirectorContext c, string handle, string op) => OnFeatureSet((TParams)p, s, c, handle, op);
    DirectorStatus? IDirectorPiece.Status(object p, DirectorPieceState s, SegmentSet seg, int phase, int up, string name, IReadOnlyDictionary<string, ArenaLayoutDef>? layouts) => Status((TParams)p, s, seg, phase, up, name, layouts);
    protected virtual void Validate(TParams p, ParamValidation v) { }
    protected virtual IEnumerable<int> WarningTicks(TParams p) => [];
    protected virtual void Start(TParams p, DirectorPieceState s, IDirectorContext ctx) { }
    protected virtual void OnPhase(TParams p, DirectorPieceState s, IDirectorContext ctx, int phase, int previous) { }
    protected virtual void Update(TParams p, DirectorPieceState s, IDirectorContext ctx, bool phaseChanged) { }
    protected virtual void Apply(TParams p, DirectorPieceState s, IDirectorContext ctx, bool phaseChanged) { }
    protected virtual DirectorStatus? Status(TParams p, DirectorPieceState s, SegmentSet segments, int phase, int playersUp, string bossName, IReadOnlyDictionary<string, ArenaLayoutDef>? layouts) => null;

    /// <summary>A <c>verb/feature-set</c> from a director branch, offered to each piece first; true = this piece handled the handle.</summary>
    public virtual bool OnFeatureSet(TParams p, DirectorPieceState s, IDirectorContext ctx, string handle, string op) => false;

    /// <summary>A by-phase string list's value (clamped), for params like <c>sectors</c>.</summary>
    protected static string ByPhase(string[] values, int phase) => values.Length == 0 ? "" : values[Math.Clamp(phase, 0, values.Length - 1)];
}

/// <summary>One compiled director entry: its piece, params and <c>on</c> branches (step list IDs in the pattern's table).</summary>
public sealed record DirectorEntry(IDirectorPiece Piece, object Params, IReadOnlyDictionary<string, int> On, string? FromDifficulty = null)
{
    /// <summary>It runs on this step of the ladder.</summary>
    public bool Runs(IDirectorContext ctx) => FromDifficulty == null || ctx.StepReached(FromDifficulty);
}

/// <summary>A boss's director runtime (hashed with its pattern state).</summary>
public sealed class DirectorState
{
    public bool Started;
    public int PhaseSeen;
    public readonly DirectorPieceState[] Pieces;
    public readonly SegmentSet Segments = new();

    public DirectorState(int pieces)
    {
        Pieces = new DirectorPieceState[pieces];
        for (int i = 0; i < pieces; i++) Pieces[i] = new DirectorPieceState();
    }

    internal void MixInto(ref ulong h)
    {
        StateHash.Mix(ref h, Started ? 1 : 0);
        StateHash.Mix(ref h, PhaseSeen);
        foreach (DirectorPieceState p in Pieces) p.MixInto(ref h);
        Segments.MixInto(ref h);
    }
}

/// <summary>The director's runtime context: the pieces' view plus the encounter-verb context its <c>on</c> branches run in.</summary>
internal interface IDirectorRuntime : IDirectorContext
{
    /// <summary>The entry running now (its <c>on</c> branches answer <see cref="IDirectorContext.Emit"/>).</summary>
    int Entry { get; set; }
}

/// <summary>
/// The director runner (ADR-0004 §7): every tick the boss is alive, at the objective's place in the tick. The first tick starts
/// each piece; a threshold calls <c>OnPhase</c> on each (list order); then every piece's <c>Update</c>, then every piece's
/// <c>Apply</c>. This keeps the old director's order of operations: phase change → segments → revive doors → deck → cycle →
/// zones → vents.
/// </summary>
internal static class DirectorRunner
{
    public static void Tick(CompiledPattern p, DirectorState s, IDirectorRuntime ctx)
    {
        if (!s.Started)
        {
            s.Started = true;
            s.PhaseSeen = ctx.Phase;
            for (int i = 0; i < p.Director.Length; i++) if (p.Director[i].Runs(ctx)) { ctx.Entry = i; p.Director[i].Piece.Start(p.Director[i].Params, s.Pieces[i], ctx); }
        }
        int phase = ctx.Phase;
        bool changed = phase != s.PhaseSeen;
        if (changed)
        {
            int previous = s.PhaseSeen;
            s.PhaseSeen = phase;
            for (int i = 0; i < p.Director.Length; i++) if (p.Director[i].Runs(ctx)) { ctx.Entry = i; p.Director[i].Piece.OnPhase(p.Director[i].Params, s.Pieces[i], ctx, phase, previous); }
        }
        for (int i = 0; i < p.Director.Length; i++) if (p.Director[i].Runs(ctx)) { ctx.Entry = i; p.Director[i].Piece.Update(p.Director[i].Params, s.Pieces[i], ctx, changed); }
        for (int i = 0; i < p.Director.Length; i++) if (p.Director[i].Runs(ctx)) { ctx.Entry = i; p.Director[i].Piece.Apply(p.Director[i].Params, s.Pieces[i], ctx, changed); }
    }

    /// <summary>The first piece's HUD status, or null.</summary>
    public static DirectorStatus? Status(CompiledPattern p, DirectorState s, int playersUp, string bossName, IReadOnlyDictionary<string, ArenaLayoutDef>? layouts)
    {
        if (!s.Started) return null;
        for (int i = 0; i < p.Director.Length; i++)
            if (p.Director[i].Piece.Status(p.Director[i].Params, s.Pieces[i], s.Segments, s.PhaseSeen, playersUp, bossName, layouts) is DirectorStatus st) return st;
        return null;
    }

    /// <summary>Run an <c>on</c> branch's instant steps (validated: <c>do</c> only).</summary>
    public static void RunBranch(CompiledPattern p, int list, IEncounterContext verbs)
    {
        foreach (PatternStep step in p.Lists[list])
            if (step is DoStep d)
                foreach (CompiledVerbCall call in d.Calls) call.Verb.Execute(call.Params, verbs);
    }
}
