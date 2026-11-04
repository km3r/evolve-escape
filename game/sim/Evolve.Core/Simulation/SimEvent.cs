namespace Evolve.Core.Simulation;

public enum SimEventType : byte
{
    /// <summary>A weapon fired. Owner = player slot.</summary>
    Shot,
    /// <summary>A hit landed. Owner = player slot, EntityId = enemy id, Amount = damage.</summary>
    Hit,
    /// <summary>An enemy died. Owner = player slot with kill credit, EntityId = enemy id.</summary>
    Kill,
    /// <summary>Status damage (a DoT tick). Owner = player slot with credit for it, EntityId = enemy id, Amount = damage.</summary>
    StatusTick,
}

/// <summary>Something that happened this tick. The client turns events into VFX and sound; tests assert on them.</summary>
public readonly record struct SimEvent(SimEventType Type, int Owner, int EntityId, float X, float Y, float Amount);
