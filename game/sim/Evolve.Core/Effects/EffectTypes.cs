using Evolve.Core.Content;
using System.Collections.Generic;

namespace Evolve.Core.Effects;

/// <summary>A verb call resolved at load time: the verb plug-in and its checked parameters.</summary>
public readonly record struct CompiledVerbCall(IEffectVerb Verb, object Params);

/// <summary>
/// An effect from a content file, resolved at load time so nothing is parsed during play.
/// <see cref="Key"/> is unique across all loaded content (no-self-trigger rule); <see cref="SourceId"/> is the
/// content item it came from, e.g. <c>weapon/flare-pistol</c>.
/// </summary>
public sealed record CompiledEffect(int Key, string SourceId, string Trigger, float Chance, CompiledVerbCall[] Calls, bool? Aimed = null, TagFilterDef? SourceFilter = null, int CooldownFrames = 0,
                                    bool? Crit = null, bool NeedsFrozen = false, bool CooldownPerWeapon = false, bool? Moving = null,
                                    string? TargetStatus = null, bool OncePerTarget = false, int EveryNth = 0, float? HpAtOrBelow = null, int UnhurtTicks = 0)
{
    /// <summary>It has a condition the world checks (Q-220): its target's status, once per enemy, every Nth time, or the owner's HP and last hit.</summary>
    public bool AsksWorld { get; } = TargetStatus != null || OncePerTarget || EveryNth > 1 || HpAtOrBelow != null || UnhurtTicks > 0;
}

public readonly record struct ProcLogEntry(int Tick, int Depth, string Text);

/// <summary>
/// The proc-chain log (interactions.md §3 debug, PRD story 57): who applied, who triggered and who got credit.
/// Off by default; the debug overlay and tests turn it on. Keeps the newest <see cref="Capacity"/> lines.
/// </summary>
public sealed class ProcLog
{
    private readonly Queue<ProcLogEntry> _entries = new();

    public int Capacity { get; init; } = 64;
    public bool Enabled { get; set; }

    public IReadOnlyCollection<ProcLogEntry> Entries => _entries;

    public void Add(int tick, int depth, string text)
    {
        if (!Enabled) return;
        _entries.Enqueue(new ProcLogEntry(tick, depth, text));
        while (_entries.Count > Capacity) _entries.Dequeue();
    }

    public void Clear() => _entries.Clear();
}

/// <summary>One stack of a status: who applied it and its damage snapshot (interactions.md §4.1).</summary>
public readonly record struct StatusStack(int Owner, int Weapon, float DamagePerSecond, int Order);

/// <summary>One status slot on one enemy. All stacks share one duration.</summary>
public sealed class StatusSlot
{
    public StatusSlot(int status) => Status = status;

    /// <summary>Index into <see cref="Content.ContentSet.Statuses"/>.</summary>
    public int Status { get; }
    public int RemainingTicks { get; internal set; }
    public int TickTimer { get; internal set; }
    internal List<StatusStack> StackList { get; } = new(4);
    public IReadOnlyList<StatusStack> Stacks => StackList;
}
