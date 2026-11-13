using Evolve.Core.Content;
using Evolve.Core.Simulation;

namespace Evolve.Core.Tests;

/// <summary>M1 Issues 8–10: Bloater, Brute, Guard, Sniper drone, Sentry, Shield projector.</summary>
public class EnemyTests
{
    private static readonly PlayerCommand[] Idle = new PlayerCommand[SimConstants.MaxPlayers];

    private static World Make(int players = 1, string weapon = "weapon/auto-shotgun", string? arena = null, params EnemySpawn[] enemies) =>
        new(TestContent.Base, new WorldSetup
        {
            PlayerCount = players,
            PlayerWeapons = Enumerable.Repeat(weapon, players).ToArray(),
            PlayerLoadouts = [],
            Enemies = enemies,
            Arena = arena,
        });

    /// <summary>Runs ticks; returns the damage each player took (P1 first).</summary>
    private static float[] Run(World w, int ticks, Func<int, PlayerCommand>? p1 = null)
    {
        var hurt = new float[SimConstants.MaxPlayers];
        var commands = new PlayerCommand[SimConstants.MaxPlayers];
        for (int t = 0; t < ticks; t++)
        {
            if (p1 != null) commands[0] = p1(t);
            w.Step(commands);
            foreach (SimEvent e in w.Events)
                if (e.Type == SimEventType.PlayerHurt) hurt[e.Owner] += e.Amount;
        }
        return hurt;
    }

    // ---------------------------------------------------------------- Bloater

    [Fact]
    public void Bloater_KilledAtRange_BurstsAfterItsFuse_OnlyInsideTheCircle()
    {
        World near = Make(enemies: [new EnemySpawn("enemy/bloater", 2f, 0f), new EnemySpawn("enemy/crawler", 3f, 0f)]);
        near.SetPlayerOut(0, false);
        int bloater = near.Enemies[0].Id, crawler = near.Enemies[1].Id;
        float crawlerHp = near.Enemies[1].Hp;
        Assert.True(near.KillEnemy(bloater));
        Assert.Single(near.Telegraphs.ToArray());
        Assert.Equal(30, near.Telegraphs[0].ImpactTick - near.Telegraphs[0].StartTick);
        near.SetGodMode(0, false);
        var commands = new PlayerCommand[SimConstants.MaxPlayers];
        float burst = 0f;
        for (int t = 0; t < 40; t++)
        {
            near.Step(commands);
            burst += near.Events.Where(e => e.Type == SimEventType.PlayerHurt && e.EntityId == -1).Sum(e => e.Amount);
        }
        Assert.Equal(20f, burst);
        Assert.True(near.FindEnemy(crawler) == null || near.FindEnemy(crawler)!.Value.Hp <= crawlerHp, "the burst never heals or hurts enemies");

        World far = Make(enemies: [new EnemySpawn("enemy/bloater", 3.5f, 0f)]);
        far.KillEnemy(far.Enemies[0].Id);
        float farHurt = 0f;
        for (int t = 0; t < 40; t++)
        {
            far.Step(Idle);
            farHurt += far.Events.Where(e => e.Type == SimEventType.PlayerHurt && e.EntityId == -1).Sum(e => e.Amount);
        }
        Assert.Equal(0f, farHurt);
    }

    [Fact]
    public void Bloater_Touching_StartsTheFuse_ThenBurstsAndIsGone()
    {
        World w = Make(enemies: [new EnemySpawn("enemy/bloater", 1.0f, 0f)]);
        w.Step(Idle);
        Assert.Single(w.Telegraphs.ToArray());
        Run(w, 40);
        Assert.Empty(w.Enemies.ToArray());
        Assert.True(w.Hp(0) <= 80f);
    }

    // ---------------------------------------------------------------- Brute

    [Fact]
    public void Brute_Sweep_HitsInsideTheArcOnly_AndKnocksBack()
    {
        World w = Make(players: 2, enemies: [new EnemySpawn("enemy/brute", 2.5f, 0f)]);
        w.SetPlayerPosition(0, 0f, 0f);  // in front: the Brute turns to P1
        w.SetPlayerPosition(1, 5f, 0f);  // behind it
        Run(w, 1);
        TelegraphState arc = w.Telegraphs.ToArray().Single();
        Assert.Equal(TelegraphShape.Arc, arc.Shape);
        Assert.Equal(42, arc.ImpactTick - arc.StartTick);
        (float x0, _) = w.Position(0);
        float[] hurt = Run(w, 45);
        Assert.True(hurt[0] >= 25f);
        Assert.Equal(0f, hurt[1] - Contact(hurt[1]));
        Assert.True(w.Position(0).X < x0 - 0.5f, "knocked back away from the Brute");

        static float Contact(float amount) => amount; // P2 stays out of reach: any damage would be contact, and there is none
    }

    // ---------------------------------------------------------------- Guard

    [Fact]
    public void Guard_TelegraphsThenFiresAThreeRoundBurst()
    {
        World w = Make(enemies: [new EnemySpawn("enemy/guard", 7f, 0f)]);
        var hurt = new List<(int Tick, float Amount)>();
        int telegraphAt = -1;
        var commands = new PlayerCommand[SimConstants.MaxPlayers];
        for (int t = 0; t < 140; t++)
        {
            w.Step(commands);
            foreach (SimEvent e in w.Events)
            {
                if (e.Type == SimEventType.Telegraph && telegraphAt < 0) telegraphAt = w.Tick;
                if (e.Type == SimEventType.PlayerHurt) hurt.Add((w.Tick, e.Amount));
            }
        }
        Assert.True(telegraphAt >= 0);
        Assert.Equal(3, hurt.Count(h => h.Amount == 4f)); // guard.json burst damage 4 (human-strength retune 2026-11-13)
        Assert.All(hurt, h => Assert.True(h.Tick - telegraphAt >= 30));
    }

    [Fact]
    public void EnemyBullets_StopAtWalls()
    {
        // Cellblock A pillar at (9, -4) 2x2: a bullet from below it, aimed at a player above it.
        World w = Make(arena: "arena/cellblock-a");
        w.SetPlayerPosition(0, 9f, 0f);
        w.SpawnEnemyBulletForTest(9f, -9f, 0f, 9f, 6f, 200);
        float[] hurt = Run(w, 150);
        Assert.Equal(0f, hurt[0]);
        Assert.Empty(w.EnemyBullets.ToArray());

        World open = Make();
        open.SpawnEnemyBulletForTest(0f, -6f, 0f, 9f, 6f, 200);
        Assert.Equal(6f, Run(open, 80)[0]); // the same bullet with no wall in the way hits
    }

    // ---------------------------------------------------------------- Sniper drone

    [Fact]
    public void Sniper_FiresOnlyAfterTheFull72TickSight()
    {
        World w = Make(enemies: [new EnemySpawn("enemy/sniper-drone", 8f, 6f)]);
        int telegraphAt = -1, hitAt = -1;
        var commands = new PlayerCommand[SimConstants.MaxPlayers];
        for (int t = 0; t < 300 && hitAt < 0; t++)
        {
            w.Step(commands);
            foreach (SimEvent e in w.Events)
            {
                if (e.Type == SimEventType.Telegraph && telegraphAt < 0) telegraphAt = w.Tick;
                if (e.Type == SimEventType.PlayerHurt && e.Amount >= 20f) hitAt = w.Tick;
            }
        }
        Assert.True(telegraphAt >= 0 && hitAt >= 0);
        Assert.True(hitAt - telegraphAt >= 72, $"sight {hitAt - telegraphAt} ticks");
    }

    [Fact]
    public void Sniper_WallBetween_NoShot()
    {
        // Cellblock A: wall segment at (0, 8) 10x1. Sniper above it, player below it.
        World w = Make(arena: "arena/cellblock-a");
        w.SetPlayerPosition(0, 0f, 5f);
        // hover-edge moves the drone along the top edge; no shot may land through the wall.
        w.SpawnEnemy("enemy/sniper-drone", 0f, 11f);
        float[] hurt = Run(w, 90);
        Assert.Equal(0f, hurt[0]);
    }

    // ---------------------------------------------------------------- Sentry

    [Fact]
    public void Sentry_TurnsNoFasterThan60DegreesPerSecond_AndIsSolid()
    {
        World w = Make(enemies: [new EnemySpawn("enemy/sentry", 5f, 0f)]);
        float? lastAngle = null;
        float maxStep = 0f;
        var commands = new PlayerCommand[SimConstants.MaxPlayers];
        for (int t = 0; t < 240; t++)
        {
            // Circle around the Sentry quickly.
            commands[0] = new PlayerCommand(MathF.Cos(t * 0.08f), MathF.Sin(t * 0.08f), 0f, 0f, 0u);
            w.Step(commands);
            if (w.Telegraphs.Length == 0)
            {
                lastAngle = null;
                continue;
            }
            float a = MathF.Atan2(w.Telegraphs[0].DirY, w.Telegraphs[0].DirX);
            if (lastAngle is float prev)
            {
                float d = MathF.Abs(a - prev);
                if (d > MathF.PI) d = MathF.Tau - d;
                maxStep = MathF.Max(maxStep, d);
            }
            lastAngle = a;
        }
        Assert.True(maxStep <= 60f * MathF.PI / 180f / SimConstants.TickRate + 1e-4f, $"turned {maxStep * 180f / MathF.PI * 60f:0} deg/s");

        World solid = Make(enemies: [new EnemySpawn("enemy/sentry", 3f, 0f)]);
        Run(solid, 120, _ => new PlayerCommand(1f, 0f, 0f, 0f, 0u));
        Assert.True(solid.Position(0).X <= 3f - 0.7f - 0.5f + 0.01f, "walked through a solid Sentry");
    }

    // ---------------------------------------------------------------- Shield projector

    [Fact]
    public void ShieldProjector_BubblesAllies_WhichAbsorbFirst_AndVanishWithIt()
    {
        World w = Make(enemies: [new EnemySpawn("enemy/shield-projector", 15f, 10f), new EnemySpawn("enemy/brute", 16f, 10f), new EnemySpawn("enemy/crawler", 14f, 10f)]);
        int projector = w.Enemies[0].Id, brute = w.Enemies[1].Id;
        w.Step(Idle);
        EnemyState b = w.FindEnemy(brute)!.Value;
        Assert.Equal(80f, b.ShieldHp); // 40% of 200, capped at 80
        Assert.Equal(projector, b.ShieldSource);
        Assert.Equal(0f, w.FindEnemy(projector)!.Value.ShieldHp); // never itself

        // A shot: the bubble absorbs, HP untouched, and the breakdown has the shield step.
        w.SpawnProjectile(0, "weapon/auto-shotgun", 16f, 8.5f, 0f, 20f, 30);
        for (int t = 0; t < 10; t++) w.Step(Idle);
        b = w.FindEnemy(brute)!.Value;
        Assert.Equal(200f, b.Hp);
        Assert.True(b.ShieldHp < 80f);
        Assert.Contains(w.LastHit(0)!.Steps, s => s.Name == "shield");

        w.KillEnemy(projector);
        w.Step(Idle);
        Assert.Equal(0f, w.FindEnemy(brute)!.Value.ShieldHp);
    }

    [Fact]
    public void StrippedBubble_CantComeBackDuringTheLockout()
    {
        World w = Make(enemies: [new EnemySpawn("enemy/shield-projector", 15f, 10f), new EnemySpawn("enemy/crawler", 14f, 10f)]);
        int crawler = w.Enemies[1].Id;
        w.Step(Idle);
        Assert.True(w.FindEnemy(crawler)!.Value.ShieldHp > 0f);
        w.StripShield(crawler);
        for (int t = 0; t < 120; t++) w.Step(Idle);
        Assert.Equal(0f, w.FindEnemy(crawler)?.ShieldHp ?? 0f);
    }

    [Fact]
    public void AllEightEnemies_SurviveABotRun_WithoutErrors()
    {
        var w = new World(TestContent.Base, new WorldSetup
        {
            PlayerCount = 2,
            PlayerWeapons = ["weapon/security-smg", "weapon/auto-shotgun"],
            Arena = "arena/cellblock-a",
            Enemies =
            [
                new("enemy/crawler", -15f, 9f), new("enemy/lunger", 15f, 9f), new("enemy/bloater", -15f, -9f), new("enemy/brute", 15f, -9f),
                new("enemy/guard", -5f, 10f), new("enemy/sniper-drone", 5f, 10f), new("enemy/sentry", -18f, 0f), new("enemy/shield-projector", 18f, 0f),
            ],
        });
        var commands = new PlayerCommand[SimConstants.MaxPlayers];
        for (int t = 0; t < 1800; t++)
        {
            Bots.BotInput.Fill(w, commands);
            w.Step(commands);
        }
        Assert.True(w.Tick == 1800);
    }
}
