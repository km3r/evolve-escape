using System.Collections.Generic;
using Evolve.Core.Content;
using Evolve.Core.Effects;
using Evolve.Core.Enemies;
using Evolve.Core.Simulation;

namespace Evolve.Core.Encounters.Patterns;

/// <summary>Fixed sizes of a pattern's runtime state (ADR-0004 §4: up to 8 channels, assumption).</summary>
public static class PatternLimits
{
    public const int MaxChannels = 8;
    /// <summary>Nesting of step lists in flight (an attack, a piece's <c>on</c> branch, a <c>repeat</c>).</summary>
    public const int MaxDepth = 8;
    /// <summary><c>async</c> strikes alive at once on one boss.</summary>
    public const int MaxAsync = 4;
    /// <summary>Clocks per pattern.</summary>
    public const int MaxClocks = 8;
}

/// <summary>A compiled <c>if</c>: the data's fields, plus the index of its <c>pending</c> event (-1 = none).</summary>
public sealed record PatternCondition(PatternConditionDef Def, int Pending);

public enum TelegraphAim : byte { Target, Facing, Self }
public enum StrikeMode : byte { Once, Ring, None }

/// <summary>One step of an attack, <c>onEnter</c> or <c>on</c> branch (ADR-0004 §2 "Step kinds"), compiled at load.</summary>
public abstract record PatternStep
{
    public PatternCondition? If { get; init; }
}

/// <summary><c>telegraph</c>: show a shape, wait for impact (unless async), then strike once, as a ring, or not at all.</summary>
public sealed record TelegraphStep : PatternStep
{
    public TelegraphShape Shape { get; init; }
    public TelegraphAim Aim { get; init; }
    public float Length { get; init; }
    /// <summary>The length is the distance to the first shot-blocking wall, at most <see cref="Length"/>.</summary>
    public bool ToWall { get; init; }
    public float Width { get; init; }
    public int Count { get; init; }
    public required Adaptive WindupFrames { get; init; }
    public StrikeMode Strike { get; init; }
    public float Damage { get; init; }
    public float RingStart { get; init; }
    public float RingSpeed { get; init; }
    public float RingMax { get; init; }
    public float RingBand { get; init; } = 1f;
    /// <summary>Frames after impact before the first strike tick (as coded: the Lockdown AI's purge ring started a frame late).</summary>
    public int StrikeDelay { get; init; }
    public bool Async { get; init; }
}

/// <summary><c>use</c>: run a behaviour piece until it returns an outcome, then its <c>on</c> branch (a step list ID).</summary>
public sealed record UseStep : PatternStep
{
    public required IPatternPiece Piece { get; init; }
    public required object Params { get; init; }
    public IReadOnlyDictionary<string, int> On { get; init; } = new Dictionary<string, int>();
}

/// <summary><c>do</c>: encounter verbs, instant.</summary>
public sealed record DoStep : PatternStep
{
    public required CompiledVerbCall[] Calls { get; init; }
}

/// <summary><c>wait</c>: recovery or a pause; <see cref="Hold"/> = stand still, else the phase's idle movement.</summary>
public sealed record WaitStep : PatternStep
{
    public required Adaptive Frames { get; init; }
    public bool Hold { get; init; } = true;
}

/// <summary><c>repeat</c>: run a step list <see cref="Times"/> times.</summary>
public sealed record RepeatStep : PatternStep
{
    public required Adaptive Times { get; init; }
    public int Body { get; init; }
}

/// <summary>One attack a phase may pick.</summary>
public sealed record PatternEntry(int Attack, float Weight, PatternCondition? If, int MaxStreak, Adaptive? EverySeconds, int Clock, bool ResetAtEnd, int? GapFrames);

public sealed record PatternPhase
{
    /// <summary>The <c>onEnter</c> step list, or -1.</summary>
    public int OnEnter { get; init; } = -1;
    /// <summary>The idle movement behaviour, or null to hold.</summary>
    public CompiledBehaviour? Idle { get; init; }
    public int GapFrames { get; init; }
    public bool Weighted { get; init; }
    public bool UsesAttackToken { get; init; } = true;
    public PatternEntry[] Attacks { get; init; } = [];
    /// <summary>The entry of the move the phase can't end without having played; -1 = none.</summary>
    public int ShowFirst { get; init; } = -1;
}

/// <summary>
/// A boss pattern compiled from its <c>boss</c> block (ADR-0004 §2): every step list in one table (attacks, <c>onEnter</c>,
/// <c>on</c> branches, <c>repeat</c> bodies; <c>ref</c> fragments are inlined), the phases, and the channel slots.
/// </summary>
public sealed record CompiledPattern
{
    public required PatternStep[][] Lists { get; init; }
    public required string[] AttackNames { get; init; }
    /// <summary>Attack index → its step list.</summary>
    public required int[] AttackLists { get; init; }
    /// <summary>Attack index → it counts against a linked fight's big attacks.</summary>
    public required bool[] Big { get; init; }
    public required PatternPhase[] Phases { get; init; }
    /// <summary>The boss's channel IDs, in slot order (slot = index).</summary>
    public required string[] Channels { get; init; }
    /// <summary>Each channel slot's default and engine role.</summary>
    public required ChannelDef[] ChannelDefs { get; init; }
    public string[] PendingEvents { get; init; } = [];
    public int ClockCount { get; init; }
    /// <summary>The gap an interrupted attack leaves at least (<c>boss.interruptGapFrames</c>; the Warden's coded 30 f by default).</summary>
    public int InterruptGapFrames { get; init; } = PatternRunner.InterruptGap;
    /// <summary>The attack that takes it out of the way and back (<c>boss.leave</c>); -1 = none.</summary>
    public int Leave { get; init; } = -1;
    /// <summary>The director track (ADR-0004 §7), run at the objective's place in the tick; empty = none.</summary>
    public DirectorEntry[] Director { get; init; } = [];

    public int ChannelSlot(string id)
    {
        for (int i = 0; i < Channels.Length; i++) if (Channels[i] == id) return i;
        return -1;
    }
}
