using System;
using Evolve.Core.Content;
using Evolve.Core.Effects;

namespace Evolve.Core.Simulation;

/// <summary>
/// Open edges (long-lift.md "Hazards"): an enemy pushed past one is gone. It counts as a normal kill for whoever pushed it: XP,
/// drops, on-kill effects and a Purge's quota. What it would do when it dies (split, burst) happens in the shaft, so nobody sees it.
/// </summary>
public sealed partial class World
{
    /// <summary>What it drops lands this far inside the rail.</summary>
    private const float DropInside = 1f;
    private readonly int _cuePushedOver, _cueSatDown;

    /// <summary>The push would carry its centre to (x, y): true if it went over. Bosses and immovable enemies never get here;
    /// a Hunt's target is pushed like anything else, but never over: one swing would end the wave.</summary>
    private bool PushedOver(ref EnemyState e, float x, float y, int credit, int weapon)
    {
        if (!_arena.OverTheEdge(x, y, EnemyRadius(e)) || _marked.Contains(e.Id) || IsObjectiveTarget(e)) return false;
        RaiseCue(_cuePushedOver, credit, e.Id, x, y, e.Def);
        // Its drops land on the deck, a step in from the rail.
        (e.X, e.Y) = _arena.Resolve(Math.Clamp(x, -_arena.HalfWidth, _arena.HalfWidth), Math.Clamp(y, -_arena.HalfDepth, _arena.HalfDepth), DropInside);
        Kill(ref e, credit, weapon, new EffectEvent("", 0, credit, weapon, e.Id, e.X, e.Y, 0f, 0f), fell: true);
        return true;
    }

    /// <summary>A killing blow whose push would have carried it over: it falls too, instead of vanishing at the rail. Nothing but the cue: it is already dead and paid for.</summary>
    private void KnockedOver(in EnemyState e, float fromX, float fromY, float distance, int credit)
    {
        if (!_arena.HasOpenEdge || _content.EnemyList[e.Def].Resist.Displace == "immune") return;
        float dx = e.X - fromX, dy = e.Y - fromY, d = SimMath.Sqrt(dx * dx + dy * dy);
        if (e.Elite >= 0) distance *= 0.5f;
        if (d < 1e-4f || !_arena.OverTheEdge(e.X + dx / d * distance, e.Y + dy / d * distance, EnemyRadius(e))) return;
        RaiseCue(_cuePushedOver, credit, e.Id, e.X + dx / d * distance, e.Y + dy / d * distance, e.Def);
    }
}
