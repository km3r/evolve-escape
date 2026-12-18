using Evolve.Core.Content;
using Evolve.Core.Input;
using Evolve.Core.Replay;
using Evolve.Core.Simulation;

namespace Evolve.Core.Tests;

/// <summary>The M2 pending engine pieces (interactions.md §10.5) and the specs they unlock.</summary>
public class PendingPieceTests
{
    private static readonly PlayerCommand[] Idle = new PlayerCommand[SimConstants.MaxPlayers];
    private static StatDef Stat(string id) => TestContent.Base.Stats.Get(id);

    private static World Solo(params string[] loadout) =>
        new(TestContent.Base, new WorldSetup { PlayerCount = 1, PlayerLoadouts = [loadout.Length > 0 ? loadout : ["weapon/railgun"]] });

    [Fact]
    public void FocusSerum_AppliesOnlyWhileAimingByHand()
    {
        World w = Solo("weapon/railgun");
        w.GiveMutation(0, "mutation/focus-serum");
        float baseCrit = Stat("stat/crit-chance").Default;
        w.Step(Idle); // not aiming: fallback
        Assert.Equal(baseCrit, w.PlayerStat(0, Stat("stat/crit-chance")).Value, 3);
        var aim = new PlayerCommand[SimConstants.MaxPlayers];
        aim[0] = new PlayerCommand(0f, 0f, 1f, 0f, 0);
        w.Step(aim);
        Assert.Equal(baseCrit + 0.08f, w.PlayerStat(0, Stat("stat/crit-chance")).Value, 3);
    }

    [Fact]
    public void OverclockSerum_FlipsAtHalfHp()
    {
        World w = Solo();
        w.GiveMutation(0, "mutation/overclock-serum");
        w.Step(Idle);
        Assert.Equal(0.25f, w.PlayerStat(0, Stat("stat/attack-speed")).Value, 3);
        w.DamagePlayer(0, w.Hp(0) * 0.6f);
        w.Step(Idle);
        Assert.Equal(-0.15f, w.PlayerStat(0, Stat("stat/attack-speed")).Value, 3);
    }

    [Fact]
    public void SynapseRelay_AndVoltSets_RaiseChainStats()
    {
        World w = Solo();
        w.GiveMutation(0, "mutation/synapse-relay"); // Q-177 (b): reach and share, no jump add
        Assert.Equal(0f, w.PlayerStat(0, Stat("stat/chain-jumps")).Value, 3);
        Assert.Equal(1.5f, w.PlayerStat(0, Stat("stat/chain-radius")).Value, 3);
        Assert.Equal(0.7f, w.PlayerStat(0, Stat("stat/chain-damage")).Value, 3);
        w.GiveMutation(0, "mutation/ionized-serum"); // Volt 2: +1 jump
        Assert.Equal(1f, w.PlayerStat(0, Stat("stat/chain-jumps")).Value, 3);
        w.GiveMutation(0, "mutation/galvanic-serum"); // Volt 3: chains can react
        Assert.Equal(1f, w.PlayerStat(0, Stat("stat/chain-can-react")).Value, 3);
    }

    private static int ChainHitCount(World w, int ticks)
    {
        int hits = 0;
        for (int t = 0; t < ticks; t++)
        {
            w.Step(Idle);
            foreach (SimEvent e in w.Events) if (e.Type == SimEventType.Hit) hits++;
        }
        return hits;
    }

    [Fact]
    public void MoreChainJumps_MeansMoreChainHits()
    {
        int ChainHits(bool volt2)
        {
            World w = Solo("weapon/tesla-coil");
            w.GiveMutation(0, "mutation/ionized-serum");
            if (volt2) w.GiveMutation(0, "mutation/galvanic-serum"); // Volt 2: +1 jump (Galvanic fills nothing on a Shock weapon)
            (float x, float y) = w.Position(0);
            for (int i = 0; i < 6; i++) w.SpawnEnemy("enemy/brute", x + 2.5f + i * 1.4f, y);
            return ChainHitCount(w, 120);
        }
        Assert.True(ChainHits(true) > ChainHits(false));
    }

    [Fact]
    public void SynapseRelay_ChainsReachFurther_AndHitHarder()
    {
        // One jolted target, a second enemy 3.5 u away: out of jolt's 2.5 u reach, inside Relay's 2.5 + 1.5.
        (int Hits, float Max) Chain(bool relay)
        {
            World w = Solo("weapon/cattle-prod"); // short reach: it never hits them itself
            if (relay) w.GiveMutation(0, "mutation/synapse-relay");
            (float x, float y) = w.Position(0);
            int a = w.SpawnEnemy("enemy/brute", x + 6f, y);
            int b = w.SpawnEnemy("enemy/brute", x + 9.5f, y);
            Assert.True(w.ApplyStatusFromHit(a, "status/jolt", 0, 1, 20f));
            int hits = 0;
            float max = 0f;
            for (int t = 0; t < 3; t++)
            {
                w.Step(Idle);
                foreach (SimEvent e in w.Events)
                    if (e.Type == SimEventType.Hit && e.EntityId == b) { hits++; max = MathF.Max(max, e.Amount); }
            }
            return (hits, max);
        }
        Assert.Equal(0, Chain(false).Hits);
        (int hits, float amount) = Chain(true);
        Assert.Equal(1, hits);
        Assert.True(amount > 0.9f * 20f * 0.3f * 2f, $"share 0.3 + 0.7 = 1.0 of the 20 hit (armor aside): got {amount}");
    }

    [Fact]
    public void ConditionalModifiers_AreRemovedWithTheirMutation()
    {
        World w = Solo();
        w.GiveMutation(0, "mutation/overclock-serum");
        w.Step(Idle);
        Assert.True(w.RemoveMutation(0, "mutation/overclock-serum"));
        w.Step(Idle);
        Assert.Equal(0f, w.PlayerStat(0, Stat("stat/attack-speed")).Value, 3);
    }

    // ---------------------------------------------------------------- batch B: cooldowns, dash end, vent, effect zones, knockback

    private static PlayerCommand[] Press(uint buttons, float mx = 0f, float my = 0f)
    {
        var c = new PlayerCommand[SimConstants.MaxPlayers];
        c[0] = new PlayerCommand(mx, my, 0f, 0f, buttons);
        return c;
    }

    private static int AreaHits(World w) => w.Events.ToArray().Count(e => e.Type == SimEventType.Hit && e.Owner == 0 && e.Weapon < 0);
    private static EnemyState Enemy(World w, int id) => w.Enemies.ToArray().First(e => e.Id == id);

    [Fact]
    public void Myo3_ShockwaveOnHurt_HasA90FrameCooldown()
    {
        World w = Solo();
        foreach (string m in new[] { "adrenal-serum", "hypertrophy-serum", "reactive-plating" }) w.GiveMutation(0, "mutation/" + m);
        (float x, float y) = w.Position(0);
        w.SpawnEnemy("enemy/brute", x + 1.5f, y);
        int Hurt()
        {
            w.DamagePlayer(0, 5f);
            int hits = 0;
            for (int t = 0; t < 2; t++) { w.Step(Idle); hits += AreaHits(w); }
            return hits;
        }
        Assert.Equal(1, Hurt());
        for (int t = 0; t < 40; t++) w.Step(Idle);
        Assert.Equal(0, Hurt()); // inside the 90 f cooldown
        for (int t = 0; t < 60; t++) w.Step(Idle);
        Assert.Equal(1, Hurt());
    }

    [Fact]
    public void Myo3_ShockwaveScalesWithArmor_AndPushesEnemies()
    {
        World w = Solo();
        foreach (string m in new[] { "adrenal-serum", "hypertrophy-serum", "reactive-plating" }) w.GiveMutation(0, "mutation/" + m);
        (float x, float y) = w.Position(0);
        int id = w.SpawnEnemy("enemy/brute", x + 1.5f, y);
        float before = Enemy(w, id).X;
        w.DamagePlayer(0, 5f);
        w.Step(Idle);
        SimEvent hit = w.Events.ToArray().First(e => e.Type == SimEventType.Hit && e.Weapon < 0);
        Assert.True(hit.Amount > 10f, $"armor should add damage, got {hit.Amount}");
        Assert.True(Enemy(w, id).X > before + 0.5f, "the shockwave pushes away from the player");
    }

    [Fact]
    public void SpringTendons_ShockwaveLandsWhereTheDashEnds_AndPushes_ButNotTheSentry()
    {
        World w = Solo();
        w.GiveMutation(0, "mutation/spring-tendons");
        (float x, float y) = w.Position(0);
        float d = TestContent.Base.Combat.DashDistance;
        int start = w.SpawnEnemy("enemy/brute", x - 1.5f, y);
        int end = w.SpawnEnemy("enemy/brute", x + d + 1.5f, y + 0.3f);
        int sentry = w.SpawnEnemy("enemy/sentry", x + d, y - 1.5f);
        float endX = Enemy(w, end).X;
        (float sx, float sy) = (Enemy(w, sentry).X, Enemy(w, sentry).Y);
        w.Step(Press((uint)CommandButtons.Dash, 1f, 0f));
        var areaHit = new HashSet<int>();
        for (int t = 0; t < TestContent.Base.Combat.DashTicks + 2; t++)
        {
            w.Step(Idle);
            foreach (SimEvent e in w.Events) if (e.Type == SimEventType.Hit && e.Weapon < 0) areaHit.Add(e.EntityId);
        }
        Assert.Contains(end, areaHit);
        Assert.Contains(sentry, areaHit);
        Assert.DoesNotContain(start, areaHit); // nothing where the dash started
        Assert.True(Enemy(w, end).X > endX + 0.5f, "pushed away");
        Assert.Equal(sx, Enemy(w, sentry).X, 3); // resist.displace: immune
        Assert.Equal(sy, Enemy(w, sentry).Y, 3);
    }

    [Fact]
    public void DischargeCoil_PulsesWhenTheVentStarts()
    {
        var w = new World(TestContent.Base, new WorldSetup { PlayerCount = 1, PlayerCharacters = ["character/overclocked"] });
        w.GiveMutation(0, "mutation/discharge-coil");
        (float x, float y) = w.Position(0);
        int id = w.SpawnEnemy("enemy/brute", x + 2.5f, y);
        w.SetMechanicGaugeForTest(0, 0.99f);
        int ventTick = -1, firstArea = -1;
        for (int t = 0; t < 400 && (ventTick < 0 || firstArea < 0); t++)
        {
            w.Step(Idle);
            foreach (SimEvent e in w.Events)
                if (e.Type == SimEventType.Mechanic && e.Owner == 0 && (int)e.Amount == (int)Characters.MechanicSignal.ActiveStart && ventTick < 0) ventTick = w.Tick;
            if (firstArea < 0 && AreaHits(w) > 0) firstArea = w.Tick;
        }
        Assert.True(ventTick > 0, "the vent never started");
        Assert.InRange(firstArea - ventTick, 0, 1);
    }

    [Fact]
    public void FrostTreads_LeavesChillingPatches_CappedAtTwo()
    {
        World w = Solo();
        w.GiveMutation(0, "mutation/frost-treads");
        (float x, float y) = w.Position(0);
        int id = w.SpawnEnemy("enemy/brute", x, y + 1f);
        int Patches() => w.Zones.ToArray().Count(z => z.Owner == 0 && !z.Hostile && z.Weapon < 0);
        w.Step(Press((uint)CommandButtons.Dash, 1f, 0f));
        Assert.Equal(1, Patches());
        w.Step(Idle);
        Assert.True(w.StatusStacks(id, "status/chill") >= 1, "the patch chills enemies inside");
        for (int i = 0; i < 3; i++)
        {
            for (int t = 0; t < 100; t++) w.Step(Idle); // past the dash cooldown
            w.Step(Press((uint)CommandButtons.Dash, i % 2 == 0 ? -1f : 1f, 0f));
        }
        Assert.Equal(2, Patches());
    }

    // ---------------------------------------------------------------- batch C: on-freeze, Brittle, crit and frozen conditions, reaction damage

    private static PlayerCommand[] AimRight()
    {
        var c = new PlayerCommand[SimConstants.MaxPlayers];
        c[0] = new PlayerCommand(0f, 0f, 1f, 0f, 0);
        return c;
    }

    [Fact]
    public void Cryo3_FreezingMakesBrittle_HeldWhileFrozen_ThenA60FrameTail()
    {
        World w = Solo();
        foreach (string m in new[] { "coolant-serum", "hypothermic-serum", "frost-treads" }) w.GiveMutation(0, "mutation/" + m);
        (float x, float y) = w.Position(0);
        int id = w.SpawnEnemy("enemy/brute", x - 30f, y); // far behind: the gun never hits it
        w.ApplyStatus(id, "status/chill", 0, 5);
        Assert.True(Enemy(w, id).FrozenTicks > 0);
        w.Step(Idle);
        Assert.Equal(1, w.StatusStacks(id, "status/brittle"));
        int thawed = -1;
        for (int t = 0; t < 400 && w.StatusStacks(id, "status/brittle") > 0; t++)
        {
            w.Step(Idle);
            if (thawed < 0 && Enemy(w, id).FrozenTicks == 0) thawed = w.Tick;
        }
        Assert.True(thawed > 0);
        Assert.InRange(w.Tick - thawed, 55, 65); // the tail
    }

    [Fact]
    public void Cryo2Only_FreezingDoesNotMakeBrittle()
    {
        World w = Solo();
        foreach (string m in new[] { "coolant-serum", "hypothermic-serum" }) w.GiveMutation(0, "mutation/" + m);
        (float x, float y) = w.Position(0);
        int id = w.SpawnEnemy("enemy/brute", x - 30f, y);
        w.ApplyStatus(id, "status/chill", 0, 5);
        w.Step(Idle);
        Assert.Equal(0, w.StatusStacks(id, "status/brittle"));
    }

    [Fact]
    public void Neural3_ReactionDamage_OnlyForHandAimedTriggers()
    {
        World w = Solo();
        Assert.Equal(0f, w.ReactionDamageBonus(0, true), 3);
        foreach (string m in new[] { "focus-serum", "reflex-serum", "adaptive-cortex-serum" }) w.GiveMutation(0, "mutation/" + m);
        Assert.Equal(0.3f, w.ReactionDamageBonus(0, true), 3);
        Assert.Equal(0f, w.ReactionDamageBonus(0, false), 3);
    }

    [Fact]
    public void CryoLattice_HandAimedHitsBurstIntoFrost_OnOtherEnemies()
    {
        int NeighbourChill(bool aim, float crit)
        {
            World w = Solo("weapon/railgun");
            w.GiveMutation(0, "mutation/cryo-lattice-implant");
            w.AddModifiers(0, [new ModifierDef { Stat = "stat/crit-chance", Op = ModifierOp.Flat, Value = crit }]);
            (float x, float y) = w.Position(0);
            w.SpawnEnemy("enemy/brute", x + 4f, y);
            int other = w.SpawnEnemy("enemy/brute", x + 4.3f, y + 1.3f);
            for (int t = 0; t < 90; t++) w.Step(aim ? AimRight() : Idle);
            return w.StatusStacks(other, "status/chill");
        }
        Assert.True(NeighbourChill(aim: true, crit: 1f) > 0, "an aimed crit bursts");
        Assert.Equal(0, NeighbourChill(aim: false, crit: 1f)); // fallback shots never
        Assert.True(NeighbourChill(aim: true, crit: -1f) > 0, "any hand-aimed hit bursts now (2026-11-13 implant pass)");
    }

    [Fact]
    public void ShardSpine_FrozenKills_SendShardsToNearbyEnemies()
    {
        (int Chilled, int Hit) Run(bool freeze)
        {
            World w = Solo("weapon/railgun");
            w.GiveMutation(0, "mutation/shard-spine");
            (float x, float y) = w.Position(0);
            int target = w.SpawnEnemy("enemy/crawler", x + 3f, y);
            int a = w.SpawnEnemy("enemy/brute", x + 3f, y + 2.5f), b = w.SpawnEnemy("enemy/brute", x + 3f, y - 2.5f); // tough enough to survive the stronger shards
            if (freeze) w.ApplyStatus(target, "status/chill", 0, 5);
            var hitIds = new HashSet<int>();
            for (int t = 0; t < 70 && w.Enemies.ToArray().Any(e => e.Id == target && !e.Dead); t++)
            {
                w.Step(AimRight());
                foreach (SimEvent e in w.Events) if (e.Type == SimEventType.Hit) hitIds.Add(e.EntityId);
            }
            for (int t = 0; t < 3; t++)
            {
                w.Step(Idle);
                foreach (SimEvent e in w.Events) if (e.Type == SimEventType.Hit) hitIds.Add(e.EntityId);
            }
            int chilled = (w.StatusStacks(a, "status/chill") > 0 ? 1 : 0) + (w.StatusStacks(b, "status/chill") > 0 ? 1 : 0);
            return (chilled, (hitIds.Contains(a) ? 1 : 0) + (hitIds.Contains(b) ? 1 : 0));
        }
        Assert.Equal((2, 2), Run(freeze: true));
        Assert.Equal((0, 0), Run(freeze: false));
    }

    // ---------------------------------------------------------------- batch D: auras, focus target, extra shots

    [Fact]
    public void TauntGland_AlliesNearbyTakeLessDamage_SelfLess_StopsWhenOut()
    {
        var w = new World(TestContent.Base, new WorldSetup { PlayerCount = 2, PlayerLoadouts = [["weapon/railgun"], ["weapon/railgun"]] });
        StatDef dr = Stat("stat/damage-reduction");
        float threat0 = w.PlayerStat(0, Stat("stat/threat")).Value;
        w.GiveMutation(0, "mutation/taunt-gland");
        Assert.Equal(threat0 + 0.5f, w.PlayerStat(0, Stat("stat/threat")).Value, 3);
        (float x, float y) = w.Position(0);
        w.SetPlayerPosition(1, x + 3f, y);
        w.Step(Idle);
        Assert.Equal(0.20f, w.PlayerStat(0, dr).Value, 3); // 2026-11-13 implant pass
        Assert.Equal(0.10f, w.PlayerStat(1, dr).Value, 3);
        float near = w.DamagePlayer(1, 20f);
        w.SetPlayerPosition(1, x + 9f, y);
        w.Step(Idle);
        Assert.Equal(0f, w.PlayerStat(1, dr).Value, 3);
        Assert.True(w.DamagePlayer(1, 20f) > near, "out of the aura, the same hit hurts more");
        w.SetPlayerPosition(1, x + 3f, y);
        w.DamagePlayer(0, 10000f); // the holder is out: the aura stops
        w.Step(Idle);
        Assert.Equal(0f, w.PlayerStat(1, dr).Value, 3);
    }

    [Fact]
    public void HydraGland_HandAimedProjectileShots_GetTwoWeakerCopies()
    {
        int Projectiles(bool hydra, bool aim)
        {
            World w = Solo("weapon/flare-pistol");
            if (hydra) w.GiveMutation(0, "mutation/hydra-gland");
            (float x, float y) = w.Position(0);
            w.SpawnEnemy("enemy/brute", x + 8f, y);
            // The first shot and what it brings (copies spawn when the queue runs, a tick later).
            int t0 = -1, most = 0;
            for (int t = 0; t < 60 && (t0 < 0 || t <= t0 + 2); t++)
            {
                w.Step(aim ? AimRight() : Idle);
                int alive = w.Projectiles.ToArray().Count(pr => !pr.Dead);
                if (alive > 0 && t0 < 0) t0 = t;
                most = Math.Max(most, alive);
            }
            return most;
        }
        Assert.Equal(1, Projectiles(hydra: false, aim: true));
        Assert.Equal(3, Projectiles(hydra: true, aim: true));
        Assert.Equal(1, Projectiles(hydra: true, aim: false)); // fallback shots don't count
    }

    [Fact]
    public void HydraGland_RailgunBeamDoesNotQualify()
    {
        World w = Solo("weapon/railgun");
        w.GiveMutation(0, "mutation/hydra-gland");
        (float x, float y) = w.Position(0);
        w.SpawnEnemy("enemy/brute", x + 8f, y);
        for (int t = 0; t < 40; t++)
        {
            w.Step(AimRight());
            Assert.Empty(w.Projectiles.ToArray());
        }
    }

    [Fact]
    public void TargetingEye_AutoWeaponsFollowTheLastHandAimedHit()
    {
        (int OnFar, int OnNear) SmgHits(bool eye)
        {
            World w = Solo("weapon/railgun", "weapon/security-smg");
            if (eye) w.GiveMutation(0, "mutation/targeting-eye");
            (float x, float y) = w.Position(0);
            int far = w.SpawnEnemy("enemy/brute", x + 7f, y);
            int near = w.SpawnEnemy("enemy/brute", x + 2.5f, y + 3f);
            int smg = TestContent.Base.WeaponIndex("weapon/security-smg");
            int onFar = 0, onNear = 0;
            for (int t = 0; t < 90; t++)
            {
                w.Step(AimRight());
                foreach (SimEvent e in w.Events)
                    if (e.Type == SimEventType.Hit && e.Weapon == smg)
                    {
                        if (e.EntityId == far) onFar++;
                        if (e.EntityId == near) onNear++;
                    }
            }
            return (onFar, onNear);
        }
        (int farOff, int nearOff) = SmgHits(eye: false);
        (int farOn, int nearOn) = SmgHits(eye: true);
        Assert.True(nearOff > farOff, $"without the eye the SMG takes the nearest ({nearOff} vs {farOff})");
        Assert.True(farOn > nearOn, $"with the eye it follows the aimed target ({farOn} vs {nearOn})");
    }

    // ---------------------------------------------------------------- batch E: two-part hybrids, element alternation, spore clouds

    private static Dictionary<int, int> HitsByWeapon(World w, int ticks, Func<PlayerCommand[]> input)
    {
        var hits = new Dictionary<int, int>();
        for (int t = 0; t < ticks; t++)
        {
            w.Step(input());
            foreach (SimEvent e in w.Events)
                if (e.Type == SimEventType.Hit && e.Owner == 0 && e.Weapon >= 0) hits[e.Weapon] = hits.GetValueOrDefault(e.Weapon) + 1;
        }
        return hits;
    }

    private static int W(string id) => TestContent.Base.WeaponIndex(id);

    [Fact]
    public void Coilgun_IdleFiresOnlyTheArc_AimingAddsTheBeam()
    {
        World idle = Solo("weapon/coilgun");
        (float x, float y) = idle.Position(0);
        idle.SpawnEnemy("enemy/brute", x + 4f, y);
        Dictionary<int, int> a = HitsByWeapon(idle, 90, () => Idle);
        Assert.True(a.GetValueOrDefault(W("weapon/coilgun-arc")) > 0, "the arc fires on its own");
        Assert.Equal(0, a.GetValueOrDefault(W("weapon/coilgun")));

        World aimed = Solo("weapon/coilgun");
        aimed.SpawnEnemy("enemy/brute", x + 4f, y);
        Dictionary<int, int> b = HitsByWeapon(aimed, 90, AimRight);
        Assert.True(b.GetValueOrDefault(W("weapon/coilgun")) > 0, "by hand the beam fires");
        Assert.True(b.GetValueOrDefault(W("weapon/coilgun-arc")) > 0, "and the arc keeps going");
    }

    [Fact]
    public void ShatterBaton_JabJolts_SlamChills_TogetherTheyShatter()
    {
        World idle = Solo("weapon/shatter-baton");
        (float x, float y) = idle.Position(0);
        int id = idle.SpawnEnemy("enemy/brute", x + 2f, y);
        for (int t = 0; t < 30; t++) idle.Step(Idle);
        Assert.True(idle.StatusStacks(id, "status/jolt") > 0, "jabs jolt");
        Assert.Equal(0, idle.StatusStacks(id, "status/chill")); // no slam while idle

        World aimed = Solo("weapon/shatter-baton");
        int target = aimed.SpawnEnemy("enemy/brute", x + 3f, y);
        bool shattered = false;
        for (int t = 0; t < 300 && !shattered; t++)
        {
            aimed.Step(AimRight());
            shattered = aimed.Events.ToArray().Any(e => e.Type == SimEventType.Reaction);
        }
        Assert.True(shattered, "jab jolt + slam freeze reacts");
    }

    [Fact]
    public void CryoflareBeacon_IdleSeedsMines_AFlareSetsOffArmedMinesNearItsTarget()
    {
        World idle = Solo("weapon/cryoflare-beacon");
        (float x, float y) = idle.Position(0);
        idle.SpawnEnemy("enemy/sentry", x + 7f, y);
        for (int t = 0; t < 120; t++)
        {
            idle.Step(Idle);
            Assert.Empty(idle.Projectiles.ToArray()); // no flares while idle
        }
        Assert.True(idle.MineCount > 0, "mines are seeded while idle");

        World w = Solo("weapon/cryoflare-beacon");
        int sentry = w.SpawnEnemy("enemy/sentry", x + 7f, y);
        w.AddMineForTest(0, 0, "weapon/cryoflare-mines", x + 7f, y + 2.5f);      // near the target: goes off
        w.AddMineForTest(0, 0, "weapon/cryoflare-mines", x + 7f, y - 6f);        // far: stays
        w.AddMineForTest(0, 0, "weapon/cryoflare-mines", x + 7f, y - 2.5f, 600); // near but unarmed: stays
        bool reacted = false;
        for (int t = 0; t < 60 && w.StatusStacks(sentry, "status/mark") == 0; t++)
        {
            w.Step(AimRight());
            reacted |= w.Events.ToArray().Any(e => e.Type == SimEventType.Reaction);
        }
        for (int t = 0; t < 2; t++)
        {
            w.Step(AimRight());
            reacted |= w.Events.ToArray().Any(e => e.Type == SimEventType.Reaction);
        }
        Assert.True(w.StatusStacks(sentry, "status/mark") > 0, "hand-aimed flares mark");
        Assert.False(w.MineAt(x + 7f, y + 2.5f), "the armed mine near the target went off");
        Assert.True(w.MineAt(x + 7f, y - 6f), "the far mine stays");
        Assert.True(w.MineAt(x + 7f, y - 2.5f), "the unarmed mine stays");
        Assert.True(reacted, "its Cryo burst on the burning target is a Thermal shock");
    }

    [Fact]
    public void NapalmLance_ByHandAlternatesToxicAndThermal_FallbackIsToxicOnly()
    {
        World aimed = Solo("weapon/napalm-lance");
        (float x, float y) = aimed.Position(0);
        int a = aimed.SpawnEnemy("enemy/brute", x + 4f, y);
        bool burn = false, corrode = false, combust = false;
        for (int t = 0; t < 60; t++)
        {
            aimed.Step(AimRight());
            burn |= aimed.StatusStacks(a, "status/burn") > 0;
            corrode |= aimed.StatusStacks(a, "status/corrode") > 0;
            combust |= aimed.Events.ToArray().Any(e => e.Type == SimEventType.Reaction);
        }
        Assert.True(burn && corrode || combust, $"both elements by hand (burn {burn}, corrode {corrode}, reaction {combust})");
        Assert.True(combust, "Toxic then Thermal on one enemy reacts");

        World idle = Solo("weapon/napalm-lance");
        int b = idle.SpawnEnemy("enemy/brute", x + 4f, y);
        for (int t = 0; t < 90; t++)
        {
            idle.Step(Idle);
            Assert.Equal(0, idle.StatusStacks(b, "status/burn"));
        }
        Assert.True(idle.StatusStacks(b, "status/corrode") > 0, "fallback pulses are Toxic");
    }

    [Fact]
    public void RotGrinder_SawHitsDropSporeClouds_CappedAtThree()
    {
        World w = Solo("weapon/rot-grinder");
        w.SetGodMode(0, true);
        (float x, float y) = w.Position(0);
        for (int i = 0; i < 4; i++) w.SpawnEnemy("enemy/brute", x + 1.3f * MathF.Cos(i * 1.57f), y + 1.3f * MathF.Sin(i * 1.57f));
        int most = 0;
        for (int t = 0; t < 400; t++)
        {
            w.Step(Idle);
            most = Math.Max(most, w.Zones.ToArray().Count(z => z.Owner == 0 && z.Weapon < 0));
        }
        Assert.Equal(3, most);
    }

    [Fact]
    public void EvolvedWeapons_FourBotsHoldingAllOfThem_PlayAWaveWithoutErrors()
    {
        string[][] loadouts =
        [
            ["weapon/coilgun", "weapon/shatter-baton"],
            ["weapon/cryoflare-beacon", "weapon/napalm-lance"],
            ["weapon/rot-grinder", "weapon/gunship-drone"],
            ["weapon/coilgun", "weapon/cryoflare-beacon"],
        ];
        var session = new RunSession(TestContent.Base, new WorldSetup { PlayerCount = 4, Run = "run/test-3", Seed = 7, PlayerLoadouts = loadouts });
        session.Console("god all on");
        var commands = new PlayerCommand[SimConstants.MaxPlayers];
        var hitWeapons = new HashSet<int>();
        for (int t = 0; t < 2400; t++)
        {
            Bots.BotInput.Fill(session.World, commands);
            session.Step(commands);
            foreach (SimEvent e in session.World.Events) if (e.Type == SimEventType.Hit && e.Weapon >= 0) hitWeapons.Add(e.Weapon);
        }
        // Bots kite, so the melee parts (jab, saws) rarely connect here; their own tests cover them.
        string[] expected = ["weapon/coilgun-arc", "weapon/cryoflare-mines", "weapon/napalm-lance"];
        Assert.Empty(expected.Where(id => !hitWeapons.Contains(W(id))));
    }
}
