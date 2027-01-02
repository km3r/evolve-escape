using System.Collections.Generic;
using System;
using Evolve.Core.Simulation;

namespace Evolve.Core.Bots;

/// <summary>
/// Placeholder bots (M0 Issue 11): each bot walks toward the nearest enemy until it is in weapon range, keeps its
/// distance, and strafes around it. A pure function of the world state, so bot runs are deterministic and replayable.
/// Smarter bots (dodging telegraphs, picking upgrades) come with the systems they need.
/// </summary>
public static class BotInput
{
    /// <summary>Write bot commands into <paramref name="commands"/> for every active slot in <paramref name="slotMask"/>.</summary>
    public static void Fill(World world, Span<PlayerCommand> commands, int slotMask = 0b1111, BotProfile? profile = null)
    {
        BotProfile own = profile ?? BotProfile.Perfect;
        ReadOnlySpan<EnemyState> enemies = world.Enemies;
        for (int p = 0; p < SimConstants.MaxPlayers; p++)
        {
            BotProfile prof = own;
            if ((slotMask & (1 << p)) == 0) continue;
            commands[p] = default;
            if (!world.IsActive(p) || world.IsOut(p)) continue;

            (float px, float py) = world.Position(p);
            float best = float.MaxValue, ex = 0f, ey = 0f;
            foreach (EnemyState e in enemies)
            {
                if (e.Under && world.InBossGroup(e.Id)) continue; // a part of a boss that is over the side
                if (World.ShellShut(e)) continue; // a closed shell (the Lockdown AI's core) can't be hurt
                float dx = e.X - px, dy = e.Y - py, d2 = dx * dx + dy * dy;
                if (d2 < best)
                {
                    best = d2;
                    ex = e.X;
                    ey = e.Y;
                }
            }
            bool last = BotLink.LastOne(world, px, py, ref best, ref ex, ref ey) || BotLink.Part(world, px, py, ref best, ref ex, ref ey); // a linked fight's window: finish the boss that's left
            bool guard = !last && BotGuard.AtTheEngine(world, p, px, py, ref best, ref ex, ref ey, prof); // someone is cutting the engine
            if (best == float.MaxValue)
            {
                // Nothing to fight: drift back toward the middle.
                commands[p] = Toward(-px, -py, 0.5f);
                continue;
            }

            // Keep the longest-reaching weapon in range; the others fire when enemies come closer.
            float range = 4f;
            for (int w = 0; w < world.WeaponCount(p); w++) range = MathF.Max(range, world.Content.Weapon(world.WeaponId(p, w)).Stats.Range);
            float shoot = range;
            if (prof.BrawlReach(world, p) is > 0f and var reach)
            {
                range = reach;
                prof = prof with { StandoffNear = 0.4f, StandoffFar = 0.8f, KiteRadius = reach * 0.5f };
            }
            (int Id, float X, float Y) round = prof.KnowsMoves > 0f && !last && !guard ? BotMoves.Retarget(world, p, px, py, ref best, ref ex, ref ey, prof) : (-1, 0f, 0f);
            float d = SimMath.Sqrt(best);
            float tx = (ex - px) / MathF.Max(d, 1e-4f), ty = (ey - py) / MathF.Max(d, 1e-4f);
            float side = p % 2 == 0 ? 1f : -1f;
            // Aim at the nearest enemy when it's in reach and in the clear, so aimed weapons get hand-aimed shots.
            bool canAim = d <= shoot && world.Arena.ShotClear(px, py, ex, ey);
            float aimX = canAim ? tx : 0f, aimY = canAim ? ty : 0f;
            if (d > range * prof.StandoffFar || !world.Arena.ShotClear(px, py, ex, ey))
            {
                // Walk around walls toward the nearest enemy; straight at it when the path says we're there.
                (float fx, float fy) = guard ? BotGuard.Way(world, px, py, ex, ey) : last ? (0f, 0f) : world.PathToNearestEnemy(px, py);
                commands[p] = fx == 0f && fy == 0f ? new PlayerCommand(tx, ty, aimX, aimY, 0u) : new PlayerCommand(fx, fy, aimX, aimY, 0u);
            }
            else if (d < range * prof.StandoffNear) commands[p] = new PlayerCommand(-tx, -ty, aimX, aimY, 0u);
            else commands[p] = new PlayerCommand(-ty * side, tx * side, aimX, aimY, 0u); // strafe
            if (range < 4f && !guard && !last && BotGuard.ToTheRail(world, px, py, d) is (float rx, float ry) && (rx != 0f || ry != 0f)) commands[p] = new PlayerCommand(rx, ry, aimX, aimY, 0u);
            if (round.Id >= 0)
            {
                float rd = MathF.Max(1e-3f, SimMath.Sqrt((round.X - px) * (round.X - px) + (round.Y - py) * (round.Y - py)));
                (float ox, float oy) = BotMoves.Round((round.X - px) / rd, (round.Y - py) / rd, rd, side);
                commands[p] = new PlayerCommand(ox, oy, aimX, aimY, 0u);
            }
            bool called = HoldZone(world, p, px, py, commands);
            (float enemyAimX, float enemyAimY) = (commands[p].AimX, commands[p].AimY);
            (float walkX, float walkY) = (commands[p].MoveX, commands[p].MoveY);
            PushObjectives(world, p, px, py, range, commands);
            called |= commands[p].MoveX != walkX || commands[p].MoveY != walkY;
            AimAtObjective(world, p, px, py, commands);
            BotGuard.AtADockedBoss(world, p, px, py, range, commands);
            if (prof.IsPerfect)
            {
                GoRevive(world, p, px, py, commands);
                DodgeBeams(world, p, px, py, commands, prof);
                BotLink.OffTheLeash(world, p, commands, prof);
                commands[p] = BotHazards.RoundPits(world, px, py, commands[p]);
                HandsOff(world, p, commands);
                continue;
            }
            bool objectiveAim = commands[p].AimX != enemyAimX || commands[p].AimY != enemyAimY;
            Handicap(world, p, tx, ty, objectiveAim, prof.StaysInTheFight && (called || d > prof.KiteRadius), commands, prof);
            if (prof.LooksAhead)
            {
                (float planX, float planY) = (commands[p].MoveX, commands[p].MoveY);
                GoRevive(world, p, px, py, commands);
                bool reviving = commands[p].MoveX != planX || commands[p].MoveY != planY;
                commands[p] = BotSteer.Steer(world, p, commands[p], commands[p].MoveX, commands[p].MoveY, reviving ? 0f : 1f, round.Id, prof);
                DodgeBeams(world, p, px, py, commands, prof);
                commands[p] = BotHazards.RoundPits(world, px, py, commands[p]);
                if (prof.DashChance > 0f) DashOut(world, p, commands, prof);
                BotLink.OffTheLeash(world, p, commands, prof);
                commands[p] = BotFloor.StayDry(world, p, commands[p], prof);
                HandsOff(world, p, commands);
                continue;
            }
            GoRevive(world, p, px, py, commands); // a revive beats kiting; dodges below still win
            if (!DodgeBeams(world, p, px, py, commands, prof) && prof.KiteRadius <= 0f) DodgeTelegraphs(world, p, px, py, commands, prof); // kiting already treats noticed telegraphs as no-go floor
            commands[p] = BotHazards.RoundPits(world, px, py, commands[p]);
            if (prof.DashChance > 0f) DashOut(world, p, commands, prof);
            BotLink.OffTheLeash(world, p, commands, prof);
            commands[p] = BotFloor.StayDry(world, p, commands[p], prof);
            HandsOff(world, p, commands);
        }
    }

    /// <summary>With only auto weapons and something that pays for not aiming (Autopilot), leave the aim alone, as a player would.
    /// Everyone else plays as before.</summary>
    private static void HandsOff(World world, int p, Span<PlayerCommand> commands)
    {
        if (!world.GainsHandsOff(p) || world.Character(p)?.DronePoint != null) return;
        for (int i = 0; i < world.WeaponCount(p); i++)
            if (System.Array.IndexOf(world.Content.Weapon(world.WeaponId(p, i)).Tags, Content.EngineTags.ModeAuto) < 0) return;
        PlayerCommand c = commands[p];
        commands[p] = new PlayerCommand(c.MoveX, c.MoveY, 0f, 0f, c.Buttons);
    }

    // ------------------------------------------------------------------ human-strength handicaps (difficulty.md C1)

    private const ulong SaltAim = 1, SaltObjective = 2, SaltError = 3, SaltBeam = 4, SaltDodge = 5, SaltBullet = 6, SaltDash = 7;

    /// <summary>Crowded and the dash is ready: dash the way the bot is already moving (it kites, so that is away).</summary>
    private static void DashOut(World world, int p, Span<PlayerCommand> commands, BotProfile prof)
    {
        PlayerCommand c = commands[p];
        if (world.DashCooldown(p) > 0 || world.IsDashing(p) || c.MoveX == 0f && c.MoveY == 0f) return;
        if (BotProfile.Draw(world.Setup.Seed, p, SaltDash, world.Tick / 30) >= prof.DashChance) return;
        (float px, float py) = world.Position(p);
        foreach (EnemyState e in world.Enemies)
        {
            float dx = e.X - px, dy = e.Y - py;
            if (dx * dx + dy * dy > 9f) continue;
            commands[p] = new PlayerCommand(c.MoveX, c.MoveY, c.AimX, c.AimY, c.Buttons | (uint)Input.CommandButtons.Dash);
            return;
        }
    }

    /// <summary>The soonest enemy bullet that would pass within reach in the next 0.6 s: step off its line (null = none).</summary>
    private static (float X, float Y)? Sidestep(World world, int p)
    {
        (float px, float py) = world.Position(p);
        float best = 0.6f;
        (float X, float Y)? dir = null;
        foreach (EnemyBulletState b in world.EnemyBullets)
        {
            float rx = px - b.X, ry = py - b.Y, vv = b.VX * b.VX + b.VY * b.VY;
            if (vv < 1e-4f) continue;
            float t = (rx * b.VX + ry * b.VY) / vv;
            if (t <= 0.05f || t >= best) continue;
            float mx = rx - b.VX * t, my = ry - b.VY * t;
            float reach = b.Radius + 0.7f;
            if (mx * mx + my * my > reach * reach) continue;
            float v = SimMath.Sqrt(vv), side = (mx * -b.VY + my * b.VX) >= 0f ? 1f : -1f; // away from the line, on the side we're on
            best = t;
            dir = (-b.VY / v * side, b.VX / v * side);
        }
        return dir;
    }

    /// <summary>Hand-aim in spells (else the aimed weapons fall back), aim with an error, back off when hurt.</summary>
    private static void Handicap(World world, int p, float tx, float ty, bool objectiveAim, bool holdsOn, Span<PlayerCommand> commands, BotProfile prof)
    {
        ulong seed = world.Setup.Seed;
        long tick = world.Tick;
        PlayerCommand c = commands[p];
        float share = objectiveAim ? prof.ObjectiveAimShare : prof.HandAimShare;
        float aimX = c.AimX, aimY = c.AimY;
        if ((aimX != 0f || aimY != 0f) && BotProfile.Draw(seed, p, objectiveAim ? SaltObjective : SaltAim, tick / Math.Max(1, prof.AimSpellTicks)) >= share)
            aimX = aimY = 0f; // not aiming by hand this spell: fallback fire
        if ((aimX != 0f || aimY != 0f) && prof.AimErrorDeg > 0f)
        {
            long bucket = tick / Math.Max(1, prof.AimErrorTicks);
            // About normal: the sum of three uniforms (variance 1/4), times 2 for a unit standard deviation.
            float n = (BotProfile.Draw(seed, p, SaltError, bucket * 3) + BotProfile.Draw(seed, p, SaltError, bucket * 3 + 1)
                       + BotProfile.Draw(seed, p, SaltError, bucket * 3 + 2) - 1.5f) * 2f;
            float deg = Math.Clamp(n * prof.AimErrorDeg, -prof.AimErrorClampDeg, prof.AimErrorClampDeg);
            float rad = deg * MathF.PI / 180f, cs = SimMath.Cos(rad), sn = SimMath.Sin(rad);
            (aimX, aimY) = (aimX * cs - aimY * sn, aimX * sn + aimY * cs);
        }
        float moveX = c.MoveX, moveY = c.MoveY;
        if (prof.KiteRadius > 0f && !prof.LooksAhead) (moveX, moveY) = Kite(world, p, moveX, moveY, prof);
        if (prof.BulletDodgeChance > 0f && !prof.LooksAhead && BotProfile.Draw(seed, p, SaltBullet, tick / 15) < prof.BulletDodgeChance
            && Sidestep(world, p) is (float sx, float sy)) (moveX, moveY) = (sx, sy);
        if (!holdsOn && prof.RetreatBelowHp > 0f && world.Hp(p) < world.MaxHp(p) * prof.RetreatBelowHp) (moveX, moveY) = (-tx, -ty);
        // Hurt: walk to a heal pickup within 10 u (Q-108), as a player would.
        if (world.Hp(p) < world.MaxHp(p) * 0.7f)
        {
            (float px, float py) = world.Position(p);
            float best = 100f;
            foreach (HealPickupState h in world.HealPickups)
            {
                float dx = h.X - px, dy = h.Y - py, d2 = dx * dx + dy * dy;
                if (d2 < best) { best = d2; float d = MathF.Max(1e-3f, SimMath.Sqrt(d2)); (moveX, moveY) = (dx / d, dy / d); }
            }
        }
        commands[p] = new PlayerCommand(moveX, moveY, aimX, aimY, c.Buttons);
    }

    /// <summary>
    /// Kiting: with enemies close, try 16 directions one step ahead and take the safest (crowd closeness squared, walls and
    /// cover as no-go), leaning toward the planned move. A player outruns the crowd by circling, not by backing into a wall.
    /// Objective targets and shelled enemies don't count.
    /// </summary>
    private static (float X, float Y) Kite(World world, int p, float moveX, float moveY, BotProfile prof)
    {
        (float px, float py) = world.Position(p);
        float r = prof.KiteRadius;
        if (Danger(world, p, px, py, r, prof) < 0.15f) return (moveX, moveY);
        float bestScore = float.MaxValue, bx = moveX, by = moveY, step = 1.5f;
        for (int i = 0; i < 16; i++)
        {
            float a = i * MathF.PI / 8f, dx = SimMath.Cos(a), dy = SimMath.Sin(a);
            float fx = px + dx * step, fy = py + dy * step;
            if (!world.Arena.InBounds(fx, fy, 0.8f) || world.Arena.Blocked(fx, fy, 0.5f) || world.Arena.Blocked(px + dx * step * 0.5f, py + dy * step * 0.5f, 0.5f)) continue;
            float score = Danger(world, p, fx, fy, r, prof) - prof.KiteKeep * 0.3f * (dx * moveX + dy * moveY);
            // Keep away from the edge band so circling has room.
            float hw = world.Arena.HalfWidth, hd = world.Arena.HalfDepth;
            if (hw > 4f) score += MathF.Max(0f, MathF.Abs(fx) - (hw - 3f)) * 0.3f;
            if (hd > 4f) score += MathF.Max(0f, MathF.Abs(fy) - (hd - 3f)) * 0.3f;
            score += BotGuard.OffTheRing(world, px, py, fx, fy);
            if (score < bestScore) { bestScore = score; bx = dx; by = dy; }
        }
        return (bx, by);
    }

    private static float Danger(World world, int p, float x, float y, float r, BotProfile prof)
    {
        float d = BotHazards.Warned(world, x, y, prof);
        // Telegraphs the bot has noticed (reaction delay, one dodge draw each) count as no-go floor until their dash ends.
        foreach (TelegraphState t in world.Telegraphs)
            if (world.Tick >= t.StartTick + prof.ReactionTicks && world.Tick < t.ImpactTick + 15 && t.Contains(x, y, 0.6f)
                && BotProfile.Draw(world.Setup.Seed, p, SaltDodge, t.Id) < prof.TelegraphDodgeChance) d += 3f;
        foreach (ZoneState z in world.Zones)
            if (z.Copy == World.EnemyPoolCopy && z.Contains(x, y, 0.3f)) d += 1.5f; // acid: a person steps out, but walks through it to escape a crowd
        foreach (EnemyState e in world.Enemies)
        {
            if (e.Dead || World.ShellShut(e) || world.Content.EnemyList[e.Def].ObjectiveTarget) continue;
            float dx = x - e.X, dy = y - e.Y, dist2 = dx * dx + dy * dy;
            if (dist2 >= r * r) continue;
            float c = 1f - SimMath.Sqrt(dist2) / r;
            d += c * c;
        }
        return d;
    }

    /// <summary>Step out of a telegraph covering the bot (boss beams: <see cref="DodgeBeams"/>), after the reaction delay, if the draw says so.</summary>
    private static void DodgeTelegraphs(World world, int p, float px, float py, Span<PlayerCommand> commands, BotProfile prof)
    {
        if (prof.TelegraphDodgeChance <= 0f) return;
        foreach (TelegraphState t in world.Telegraphs)
        {
            if (world.Tick < t.StartTick + prof.ReactionTicks || world.Tick >= t.ImpactTick + 15 || !t.Contains(px, py, 0.6f)) continue; // lunges and charges hit through their dash, after impact
            if (BotProfile.Draw(world.Setup.Seed, p, SaltDodge, t.Id) >= prof.TelegraphDodgeChance) continue;
            float ox, oy;
            if (t.Shape == TelegraphShape.Line)
            {
                float side = ((px - t.X) * -t.DirY + (py - t.Y) * t.DirX) >= 0f ? 1f : -1f;
                (ox, oy) = (-t.DirY * side, t.DirX * side);
            }
            else
            {
                float dx = px - t.X, dy = py - t.Y, dd = SimMath.Sqrt(dx * dx + dy * dy);
                (ox, oy) = dd < 1e-3f ? (1f, 0f) : (dx / dd, dy / dd);
            }
            PlayerCommand c = commands[p];
            commands[p] = new PlayerCommand(ox, oy, c.AimX, c.AimY, c.Buttons);
            return;
        }
    }

    /// <summary>
    /// Boss beams (the Warden's sweep, the Lockdown AI's laser; warden-unit.md: "dash across the beam"): when a live beam
    /// from a boss passes within reach, dash across it (perpendicular), so the dash i-frames carry the bot through.
    /// </summary>
    private static bool DodgeBeams(World world, int p, float px, float py, Span<PlayerCommand> commands, BotProfile prof)
    {
        if (world.BossBar is not Simulation.BossBarView bar) return false;
        foreach (TelegraphState t in world.Telegraphs)
        {
            if (t.EnemyId != bar.EnemyId && !world.InBossGroup(t.EnemyId) || t.Shape != TelegraphShape.Line || world.Tick < t.ImpactTick) continue;
            // Distance from the bot to the beam segment.
            float lx = px - t.X, ly = py - t.Y;
            float along = Math.Clamp(lx * t.DirX + ly * t.DirY, 0f, t.Length);
            float cx = t.X + t.DirX * along - px, cy = t.Y + t.DirY * along - py;
            if (cx * cx + cy * cy > 1.6f * 1.6f) continue;
            if (!prof.IsPerfect && BotProfile.Draw(world.Setup.Seed, p, SaltBeam, t.Id) >= prof.BeamDodgeChance) continue;
            float side = (lx * -t.DirY + ly * t.DirX) >= 0f ? 1f : -1f; // across the beam, through it
            PlayerCommand c = commands[p];
            commands[p] = new PlayerCommand(t.DirY * side, -t.DirX * side, c.AimX, c.AimY, c.Buttons | (uint)Input.CommandButtons.Dash);
            return true;
        }
        return false;
    }

    /// <summary>
    /// Objective targets (Lockdown vents; M3 Issue 17): hand-aim at the nearest one in reach and in the clear; with none in
    /// reach, walk toward the nearest (around walls) while the autos keep the horde off. Hold zones still win the feet.
    /// </summary>
    private static void PushObjectives(World world, int p, float px, float py, float range, Span<PlayerCommand> commands)
    {
        float best = range * range, ax = 0f, ay = 0f;
        bool any = false;
        foreach (EnemyState e in world.Enemies)
        {
            if (World.ShellShut(e) || !world.Content.EnemyList[e.Def].ObjectiveTarget) continue;
            any = true;
            float dx = e.X - px, dy = e.Y - py, d2 = dx * dx + dy * dy;
            if (d2 < best && world.Arena.ShotClear(px, py, e.X, e.Y)) { best = d2; ax = dx; ay = dy; }
        }
        if (!any) return;
        PlayerCommand c = commands[p];
        if (ax != 0f || ay != 0f)
        {
            float d = SimMath.Sqrt(best);
            commands[p] = new PlayerCommand(c.MoveX, c.MoveY, ax / d, ay / d, c.Buttons);
            return;
        }
        foreach (Encounters.ObjectiveZone z in world.ObjectiveZones) if (z.Goal && z.Radius > 1.5f) return; // a Hold zone owns the feet
        (float fx, float fy) = world.PathToNearestObjectiveTarget(px, py);
        if (fx != 0f || fy != 0f) commands[p] = new PlayerCommand(fx, fy, c.AimX, c.AimY, c.Buttons);
    }

    /// <summary>Lit terminals (an objective target inside a goal zone): aim at the nearest one in reach (M3 Issue 14).</summary>
    private static void AimAtObjective(World world, int p, float px, float py, Span<PlayerCommand> commands)
    {
        IReadOnlyList<Encounters.ObjectiveZone> zones = world.ObjectiveZones;
        if (zones.Count == 0) return;
        // An open core first (its window is short), then lit terminals.
        if (world.BossBar is Simulation.BossBarView bar && !bar.Breather)
            foreach (EnemyState e in world.Enemies)
                if (e.Id == bar.EnemyId && !World.ShellShut(e) && world.Content.EnemyList[e.Def].Stats.MoveSpeed <= 0f && world.Arena.ShotClear(px, py, e.X, e.Y))
                {
                    float bx = e.X - px, by = e.Y - py, bd = MathF.Max(1e-4f, SimMath.Sqrt(bx * bx + by * by));
                    PlayerCommand bc = commands[p];
                    commands[p] = new PlayerCommand(bc.MoveX, bc.MoveY, bx / bd, by / bd, bc.Buttons);
                    return;
                }
        float range = 4f;
        for (int w = 0; w < world.WeaponCount(p); w++) range = MathF.Max(range, world.Content.Weapon(world.WeaponId(p, w)).Stats.Range);
        float best = range * range;
        float ax = 0f, ay = 0f;
        foreach (EnemyState e in world.Enemies)
        {
            if (e.Dead || !world.Content.EnemyList[e.Def].ObjectiveTarget) continue;
            bool goal = false;
            foreach (Encounters.ObjectiveZone z in zones)
                if (z.Goal && MathF.Abs(z.X - e.X) < 1.5f && MathF.Abs(z.Y - e.Y) < 1.5f) goal = true;
            if (!goal) continue;
            float dx = e.X - px, dy = e.Y - py, d2 = dx * dx + dy * dy;
            if (d2 < best && world.Arena.ShotClear(px, py, e.X, e.Y)) { best = d2; ax = dx; ay = dy; }
        }
        if (ax == 0f && ay == 0f) return;
        float d = SimMath.Sqrt(best);
        PlayerCommand c = commands[p];
        commands[p] = new PlayerCommand(c.MoveX, c.MoveY, ax / d, ay / d, c.Buttons);
    }

    /// <summary>Hold waves (M3 Issue 6): walk to an unfilled zone (players spread across zones) and keep firing from it. True = a zone calls.</summary>
    private static bool HoldZone(World world, int p, float px, float py, Span<PlayerCommand> commands)
    {
        IReadOnlyList<Encounters.ObjectiveZone> zones = world.ObjectiveZones;
        if (zones.Count == 0) return false;
        var open = new List<Encounters.ObjectiveZone>();
        foreach (Encounters.ObjectiveZone z in zones) if (z.Goal && BotGuard.GoesToRestart(world, px, py, z.X, z.Y)) open.Add(z);
        if (open.Count == 0) return false;
        Encounters.ObjectiveZone zone = open[p % open.Count];
        float dx = zone.X - px, dy = zone.Y - py, d = SimMath.Sqrt(dx * dx + dy * dy);
        if (d <= zone.Radius * 0.6f) return true; // inside: fight as usual
        PlayerCommand c = commands[p];
        commands[p] = new PlayerCommand(dx / d, dy / d, c.AimX, c.AimY, c.Buttons);
        return true;
    }

    /// <summary>
    /// M5 Issue 2: each usable revive marker draws the nearest up bot (ties to the lower slot), which walks into the ring
    /// and stays near its centre while still firing. A bot already channelling keeps its marker.
    /// </summary>
    private static void GoRevive(World world, int p, float px, float py, Span<PlayerCommand> commands)
    {
        if (!world.MarkerRevivesOn || world.ReviveCharges <= 0) return;
        int target = world.RevivingMarker(p);
        if (target < 0)
        {
            float best = float.MaxValue;
            for (int m = 0; m < SimConstants.MaxPlayers; m++)
            {
                if (!world.HasReviveMarker(m) || NearestReviver(world, m) != p) continue;
                (float mx, float my) = world.Position(m);
                float d2 = (mx - px) * (mx - px) + (my - py) * (my - py);
                if (d2 < best) (best, target) = (d2, m);
            }
        }
        if (target < 0) return;
        (float tx, float ty) = world.Position(target);
        float dx = tx - px, dy = ty - py, d = SimMath.Sqrt(dx * dx + dy * dy);
        if (d <= world.Content.Combat.Revive.Radius * 0.4f) commands[p] = new PlayerCommand(0f, 0f, commands[p].AimX, commands[p].AimY, commands[p].Buttons);
        else commands[p] = new PlayerCommand(dx / d, dy / d, commands[p].AimX, commands[p].AimY, commands[p].Buttons);
    }

    /// <summary>The up player nearest this marker (-1 none).</summary>
    private static int NearestReviver(World world, int m)
    {
        (float mx, float my) = world.Position(m);
        float best = float.MaxValue;
        int who = -1;
        for (int r = 0; r < SimConstants.MaxPlayers; r++)
        {
            if (!world.IsActive(r) || world.IsOut(r)) continue;
            (float rx, float ry) = world.Position(r);
            float d2 = (mx - rx) * (mx - rx) + (my - ry) * (my - ry);
            if (d2 < best) (best, who) = (d2, r);
        }
        return who;
    }

    private static PlayerCommand Toward(float dx, float dy, float speed)
    {
        float d = SimMath.Sqrt(dx * dx + dy * dy);
        return d < 0.5f ? default : new PlayerCommand(dx / d * speed, dy / d * speed, 0f, 0f, 0u);
    }
}
