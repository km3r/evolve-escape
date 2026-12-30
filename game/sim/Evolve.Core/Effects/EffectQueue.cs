using System;
using System.Collections.Generic;
using Evolve.Core.Simulation;

namespace Evolve.Core.Effects;

/// <summary>The effects that already ran in a chain, so an effect can't trigger itself (interactions.md §3).</summary>
public sealed class EffectChain
{
    public EffectChain(int effectKey, EffectChain? parent)
    {
        EffectKey = effectKey;
        Parent = parent;
    }

    public int EffectKey { get; }
    public EffectChain? Parent { get; }

    public static bool Contains(EffectChain? chain, int effectKey)
    {
        for (EffectChain? c = chain; c != null; c = c.Parent)
            if (c.EffectKey == effectKey) return true;
        return false;
    }
}

/// <summary>
/// Something effects can react to. Root events (a weapon hit, a DoT tick) have depth 0; each follow-up is parent + 1.
/// <see cref="Source"/> is the player slot with credit (-1 = none), <see cref="Target"/> an enemy id (-1 = none).
/// </summary>
public readonly record struct EffectEvent(
    string Trigger,
    int Depth,
    int Source,
    int Weapon,
    int Target,
    float X,
    float Y,
    float Amount,
    float ProcCoefficient,
    EffectChain? Chain = null,
    bool Aimed = false,
    float FollowUpDamage = 0f,
    int FollowUpStatus = -1,
    bool FollowUpCanReact = false,
    int FollowUpStacks = 0,
    bool Crit = false,
    bool TargetFrozen = false,
    int Slot = -1,
    bool Extra = false,
    bool AllyFirst = false, // on-reaction: a consumed stack of the status already on the target belongs to another player (coop.md "Credit details")
    int Healed = -1); // on-heal: the player who gained the HP (a slot; may be the healer)

/// <summary>
/// The deferred event queue (interactions.md §3). Follow-ups never run inside the event that caused them: they are
/// queued and processed FIFO. A depth-3 event still resolves but queues nothing. Each tick processes at most
/// <see cref="BudgetPerTick"/> events; the rest carry over, in order, to later ticks. Knows nothing about specific verbs.
/// </summary>
public sealed class EffectQueue
{
    public const int MaxDepth = 3;

    private readonly Queue<EffectEvent> _queue = new();

    public EffectQueue(int budgetPerTick = 2000, int cap = 20000)
    {
        if (budgetPerTick < 1) throw new ArgumentOutOfRangeException(nameof(budgetPerTick));
        BudgetPerTick = budgetPerTick;
        Cap = cap;
    }

    public int BudgetPerTick { get; }

    /// <summary>Past this many pending events, new depth-2+ events are dropped (roots and depth 1 never are).</summary>
    public int Cap { get; }

    public int Pending => _queue.Count;

    /// <summary>Drop every pending event (wave end: nothing carries into the break).</summary>
    public void Clear() => _queue.Clear();

    /// <summary>The most events ever pending at once (bot runner reports it).</summary>
    public int PeakPending { get; private set; }

    /// <summary>Follow-ups dropped because their parent was already at <see cref="MaxDepth"/>.</summary>
    public long DroppedByDepth { get; private set; }

    /// <summary>Follow-ups dropped because the queue was over <see cref="Cap"/>.</summary>
    public long DroppedByCap { get; private set; }

    /// <summary>Events left over after the last <see cref="Process"/> (carried to the next tick).</summary>
    public int CarriedOver { get; private set; }

    /// <summary>Queue a root event (depth 0).</summary>
    public void RaiseRoot(EffectEvent ev)
    {
        _queue.Enqueue(ev with { Depth = 0 });
        if (_queue.Count > PeakPending) PeakPending = _queue.Count;
    }

    /// <summary>Queue a follow-up of <paramref name="parent"/> at depth + 1. Returns false if it was dropped.</summary>
    public bool RaiseFollowUp(in EffectEvent parent, EffectEvent child)
    {
        if (parent.Depth >= MaxDepth)
        {
            DroppedByDepth++;
            return false;
        }
        int depth = parent.Depth + 1;
        if (_queue.Count >= Cap && depth >= 2)
        {
            DroppedByCap++;
            return false;
        }
        _queue.Enqueue(child with { Depth = depth });
        if (_queue.Count > PeakPending) PeakPending = _queue.Count;
        return true;
    }

    /// <summary>
    /// Handle queued events in order until the queue is empty or the budget is spent. Events raised while handling
    /// join the back of the queue and may run this tick if budget is left. Returns how many events were handled.
    /// </summary>
    public int Process(Action<EffectEvent> handle)
    {
        int handled = 0;
        while (handled < BudgetPerTick && _queue.TryDequeue(out EffectEvent ev))
        {
            handle(ev);
            handled++;
        }
        CarriedOver = _queue.Count;
        return handled;
    }

    internal void MixInto(ref ulong h)
    {
        StateHash.Mix(ref h, _queue.Count);
        foreach (EffectEvent ev in _queue)
        {
            StateHash.Mix(ref h, ev.Trigger);
            StateHash.Mix(ref h, ev.Depth);
            StateHash.Mix(ref h, ev.Source);
            StateHash.Mix(ref h, ev.Weapon);
            StateHash.Mix(ref h, ev.Target);
            StateHash.Mix(ref h, ev.Amount);
            StateHash.Mix(ref h, ev.ProcCoefficient);
            StateHash.Mix(ref h, ev.FollowUpDamage);
            StateHash.Mix(ref h, ev.FollowUpStatus);
            StateHash.Mix(ref h, ev.Aimed);
            if (ev.Healed >= 0) StateHash.Mix(ref h, ev.Healed);
            for (EffectChain? c = ev.Chain; c != null; c = c.Parent) StateHash.Mix(ref h, c.EffectKey);
        }
    }
}
