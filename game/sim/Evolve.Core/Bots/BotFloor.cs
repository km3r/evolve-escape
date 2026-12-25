using System;
using Evolve.Core.Simulation;

namespace Evolve.Core.Bots;

/// <summary>
/// Bots in a boss room whose floor floods (Specimen Zero): they leave floor that is bad or about to be, dash over a channel
/// when the far side is dry, and otherwise walk along its edge.
/// </summary>
internal static class BotFloor
{
    private const float Ahead = 0.8f;

    public static PlayerCommand StayDry(World world, int p, PlayerCommand c, BotProfile prof)
    {
        if (!world.AnyLastingHazard(prof.ReactionTicks)) return c;
        (float px, float py) = world.Position(p);
        bool canDash = world.DashCooldown(p) <= 0 && !world.IsDashing(p);
        uint dash = canDash ? (uint)Input.CommandButtons.Dash : 0u;
        if (world.OnLastingHazard(px, py))
        {
            (float dx, float dy) = world.NearestDryFloor(px, py);
            (dx, dy) = (dx - px, dy - py);
            float d = SimMath.Sqrt(dx * dx + dy * dy);
            return d < 1e-3f ? c : new PlayerCommand(dx / d, dy / d, c.AimX, c.AimY, c.Buttons | (d > 1f ? dash : 0u));
        }
        if (c.MoveX == 0f && c.MoveY == 0f || world.IsDashing(p) || !world.OnLastingHazard(px + c.MoveX * Ahead, py + c.MoveY * Ahead)) return c;
        float reach = world.Content.Combat.DashDistance, len = SimMath.Sqrt(c.MoveX * c.MoveX + c.MoveY * c.MoveY);
        float lx = px + c.MoveX / len * reach, ly = py + c.MoveY / len * reach;
        if (canDash && world.Arena.InBounds(lx, ly, 0.5f) && !world.OnLastingHazard(lx, ly)) return new PlayerCommand(c.MoveX, c.MoveY, c.AimX, c.AimY, c.Buttons | dash);
        bool xWet = world.OnLastingHazard(px + MathF.Sign(c.MoveX) * Ahead, py), yWet = world.OnLastingHazard(px, py + MathF.Sign(c.MoveY) * Ahead);
        return new PlayerCommand(xWet ? 0f : c.MoveX, yWet ? 0f : c.MoveY, c.AimX, c.AimY, c.Buttons & ~(uint)Input.CommandButtons.Dash);
    }
}
