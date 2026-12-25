using System;
using Evolve.Core.Content;
using Evolve.Core.Simulation;

namespace Evolve.Core.Bots;

/// <summary>What bots know about timed floor hazards (Biome 2): warned floor is floor to leave, and a pit is walked round.</summary>
internal static class BotHazards
{
    /// <summary>Danger of standing where the floor is about to turn bad (after the bot's reaction delay).</summary>
    public static float Warned(World world, float x, float y, BotProfile prof)
    {
        float d = 0f;
        foreach (ref readonly ArenaFeature f in world.Features)
        {
            if (f.Owner != World.FeatureOwnerArena || f.State != FeatureState.Rising) continue;
            FeatureKindDef kind = world.FeatureKind(f);
            if (kind.Hurts?.DamagePerTick == null && !kind.NoFloor || world.Tick < f.WarnUntil - kind.WarningFrames + prof.ReactionTicks) continue;
            if (f.Contains(x, y)) d += kind.NoFloor ? 3f : 1.5f;
        }
        return d;
    }

    /// <summary>The planned step would walk into a pit's edge: go along the edge instead, the way the step leans, else round the nearer corner.</summary>
    public static PlayerCommand RoundPits(World world, float px, float py, PlayerCommand c)
    {
        if (c.MoveX == 0f && c.MoveY == 0f) return c;
        const float ahead = 0.8f;
        foreach (ref readonly ArenaFeature f in world.Features)
        {
            if (!f.Solid || !world.FeatureKind(f).NoFloor || !f.Contains(px + c.MoveX * ahead, py + c.MoveY * ahead)) continue;
            bool alongY = px <= f.MinX || px >= f.MaxX;
            float lean = alongY ? c.MoveY : c.MoveX;
            if (MathF.Abs(lean) < 0.35f) lean = alongY ? (py < f.CenterY ? -1f : 1f) : px < f.CenterX ? -1f : 1f;
            return alongY ? new PlayerCommand(0f, MathF.Sign(lean), c.AimX, c.AimY, c.Buttons) : new PlayerCommand(MathF.Sign(lean), 0f, c.AimX, c.AimY, c.Buttons);
        }
        return c;
    }
}
