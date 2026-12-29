using System;

namespace Evolve.Core.Simulation;

/// <summary>Every damage source is a hit or a zone (combat-and-controls.md "Dash"). Dash i-frames ignore hits, never zones.</summary>
public enum DamageKind : byte { Hit, Zone }

/// <summary>
/// A ground area that damages on entry and then every <see cref="IntervalTicks"/> while a target stays inside.
/// Hostile zones hurt players (acid, floods, enemy pools); friendly zones hurt enemies (player pools, clouds, patches).
/// Shapes: a circle (<see cref="Radius"/> > 0) or a rectangle (<see cref="HalfWidth"/> × <see cref="HalfDepth"/>).
/// </summary>
public struct ZoneState
{
    public int Id;
    public bool Hostile;
    public float X, Y;
    public float Radius;
    public float HalfWidth, HalfDepth;
    /// <summary>Damage per zone tick (before armor).</summary>
    public float Damage;
    public int IntervalTicks;
    /// <summary>Ticks left; -1 = until removed.</summary>
    public int RemainingTicks;
    /// <summary>The player credited for a friendly zone (-1 = none).</summary>
    public int Owner;
    /// <summary>For a friendly zone: the weapon it came from (status and credit), or -1.</summary>
    public int Weapon;
    /// <summary>Optional status (index) a friendly zone tick applies, or -1.</summary>
    public int Status;
    /// <summary>Slow (0–1) a friendly zone puts on enemies inside it, 0 = none.</summary>
    public float Slow;
    /// <summary>A hostile zone that also hurts enemies (the live floor): no credit, no drops.</summary>
    public bool HurtsEnemies;
    /// <summary>What enemies take of its damage (0 = the same as players).</summary>
    public float EnemyScale;
    /// <summary>
    /// The weapon copy that made it (owner × 8 + loadout slot + 1; 0 = none). Zones of one copy share one tick timer per
    /// enemy, so overlapping clouds or pools tick an enemy once per interval (BUG-0002, spore-pod.md "Overlap").
    /// </summary>
    public int Copy;
    /// <summary>For an effect zone (no weapon): the tags its damage counts as for the owner's modifiers.</summary>
    public string[]? Tags;
    /// <summary>For an effect zone: the tick's proc coefficient.</summary>
    public float Proc;
    /// <summary>Stacks of <see cref="Status"/> per tick (0 = the status's own per-hit stacks).</summary>
    public int StatusStacks;
    /// <summary>The zone's status can trigger reactions (effect zones: ticks are root events).</summary>
    public bool StatusCanReact;
    /// <summary>The placing shot was hand-aimed (G16): its ticks count as hand-aimed hits, whatever the owner does later.</summary>
    public bool Aimed;

    public readonly bool Contains(float px, float py, float radius)
    {
        if (Radius > 0f)
        {
            float dx = px - X, dy = py - Y, r = Radius + radius;
            return dx * dx + dy * dy < r * r;
        }
        return MathF.Abs(px - X) < HalfWidth + radius && MathF.Abs(py - Y) < HalfDepth + radius;
    }
}
