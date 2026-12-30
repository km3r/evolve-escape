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
    /// <summary>A player took damage. Owner = player slot, EntityId = enemy id (-1 = none), Amount = damage after armor (0 = dodged or god mode).</summary>
    PlayerHurt,
    /// <summary>A player went out (0 HP). Owner = player slot, EntityId = the enemy that did it (-1 = none).</summary>
    PlayerOut,
    /// <summary>A player started a dash. Owner = player slot.</summary>
    Dash,
    /// <summary>An enemy telegraph appeared. EntityId = enemy id, Amount = wind-up ticks.</summary>
    Telegraph,
    /// <summary>A weapon attack shape for visuals: from (X, Y) to (DX, DY); Amount = cone half-angle (radians) or 0 for a line.</summary>
    Attack,
    /// <summary>A reaction fired. Owner = triggering player, EntityId = target, Amount = index into ContentSet.Reactions,
    /// Flags = bitmask (bit = player slot) of the consumed stacks' owners (interactions.md §16.4 ally combo; presentation only).</summary>
    Reaction,
    /// <summary>A character mechanic signal. Owner = player slot, Amount = (float)<see cref="Characters.MechanicSignal"/> (nothing else: named moments are <see cref="Cue"/> events).</summary>
    Mechanic,
    /// <summary>A run's wave ended in success (M2). EntityId = wave index, Amount = 1 if that was the last wave (run won).</summary>
    WaveEnd,
    /// <summary>A player levelled up (M2). Owner = player slot, EntityId and Amount = the new level.</summary>
    LevelUp,
    /// <summary>A player collected currency (M2). Owner = player slot, EntityId = pickup id, Amount = currency.</summary>
    Pickup,
    /// <summary>A player fused two weapons (M2). Owner = player slot, EntityId = the Evolved weapon's index.</summary>
    Fused,
    /// <summary>A heal pickup was collected (Q-108). Owner = collector, EntityId = pickup id, Amount = HP healed in total.</summary>
    HealPickup,
    /// <summary>A parent copy was fed into an Evolved weapon (Q-109). Owner = player slot, EntityId = the weapon's index, Amount = its new level.</summary>
    Fed,
    /// <summary>A player's aimed weapons switched between hand aim and fallback (C10). Owner = player slot, Amount = 1 by hand, 0 fallback.</summary>
    AimState,
    /// <summary>An Exchange request changed (M5 Issue 6). Owner = sender, EntityId = request id, Amount = what arrived (accepted) or was offered (sent), Weapon = receiver, Flags = (int)<see cref="TradeEvent"/>.</summary>
    Trade,
    /// <summary>A team revive-charge purchase changed (M5 Issue 3). Owner = initiator, EntityId = who declined/cancelled (-1), Amount = price, Flags = (int)<see cref="TradeEvent"/> (Accepted = bought).</summary>
    ChargeBuy,
    /// <summary>A player left the run for good ("continue without Pn", M5 Issue 8). Owner = player slot.</summary>
    PlayerLeft,
    /// <summary>
    /// A named sim cue (N1 Issue 5, ADR-0004 §1): Flags = index into <c>ContentSet.Cues</c> (<c>registries/cues.json</c>),
    /// EntityId = the subject (an enemy id, -1 = none), Owner = the player involved (-1 = none), (X, Y) = where, Amount =
    /// the cue's value (e.g. <c>cue/boss-phase</c>: the new phase index). Raised by the engine (<c>EngineCues</c>) or by
    /// <c>verb/play-cue</c>; presentation and audio subscribe by cue ID.
    /// </summary>
    Cue,
    /// <summary>
    /// A status gained stacks on an enemy (interactions.md §16.3 impact sparks, §16.7 first-element hint; presentation only,
    /// no rule reads it). Owner = applier (-1 = none), EntityId = enemy id, Amount = the slot's stacks after, Weapon = the
    /// applying weapon (-1 = none), Flags = index into <c>ContentSet.Statuses</c>.
    /// </summary>
    StatusAdded,
    /// <summary>A small drone or turret fired (Q-220; presentation only). Owner = whose it is, EntityId = the enemy it hit, (X, Y) = where it
    /// is, (DX, DY) = where the enemy is, Flags = index into <c>ContentSet.Elements</c> (-1 = none).</summary>
    DroneShot,
    /// <summary>An effect healed a player (<c>verb/heal</c>; presentation only). Owner = who was healed, Amount = HP gained.</summary>
    Healed,
}

/// <summary><see cref="SimEvent.Flags"/> bits (C10, combat-and-controls.md "Fallback read, second pass").</summary>
public static class SimEventFlags
{
    /// <summary>A shot or hit from a weapon aimed by hand (not fallback, not auto).</summary>
    public const int ByHand = 1;
    /// <summary>A hit from a reaction.</summary>
    public const int ReactionHit = 2;
    /// <summary>An Attack ring that drags enemies in instead of hitting them (Gravity Gun).</summary>
    public const int Gather = 4;
}

/// <summary>Something that happened this tick. The client turns events into VFX and sound; tests assert on them.</summary>
/// <param name="Weapon">For Shot, Hit and Kill: index into <c>ContentSet.WeaponList</c> of the weapon responsible (-1 = none).</param>
/// <param name="Flags"><see cref="SimEventFlags"/> bits (Shot and Hit: by hand; Hit: from a reaction); Trade and ChargeBuy: the <c>TradeEvent</c>; Cue: the cue's index.</param>
/// <param name="DX">Shot: its direction. PlayerHurt: the unit direction toward what hurt the player (0, 0 = none, e.g. a hazard underfoot).</param>
public readonly record struct SimEvent(SimEventType Type, int Owner, int EntityId, float X, float Y, float Amount, int Weapon = -1, float DX = 0f, float DY = 0f, int Flags = 0);
