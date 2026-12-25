using Evolve.Core.Content;
using Evolve.Core.Feedback;
using Evolve.Core.Input;
using Evolve.Core.Simulation;
using Evolve.Core.Weapons;

namespace Evolve.Core.Tests;

/// <summary>
/// N1 Issue 23 (combat-and-controls.md "Aimed vs idle fallback, third pass", acceptance tests A1–A6): the idle fallback
/// fires the plain shot (cone = a narrow jet, lob = line of sight only), the state machine's events, the fallback shot sound.
/// </summary>
public class AimedFallbackTests
{
    private static readonly PlayerCommand[] NoInput = new PlayerCommand[SimConstants.MaxPlayers];
    private static PlayerCommand Aim(float x, float y) => new(0f, 0f, x, y, 0u);

    private const string Cone = "\"delivery\":{\"use\":\"delivery/cone\",\"params\":{\"halfAngleDegrees\":28,\"targets\":3}}";

    /// <summary>An aimed cone and an auto cone (both 28° × 3, fallback params left to their defaults) and a static dummy.</summary>
    private static ContentSet ConeContent()
    {
        using var temp = new TempContent();
        temp.Pack("base", new()
        {
            ["weapons/jet.json"] = TempContent.Weapon("jet", tags: "\"mode:aimed\",\"family:bio\",\"delivery:area\",\"tier:1\"", aps: 6, range: 8, extra: "," + Cone),
            ["weapons/spray.json"] = TempContent.Weapon("spray", tags: "\"mode:auto\",\"family:bio\",\"delivery:area\",\"tier:1\"", aps: 6, range: 8, extra: "," + Cone),
            ["enemies/dummy.json"] = "{\"id\":\"enemy/dummy\",\"display\":\"dummy\",\"stats\":{\"hp\":1000000,\"radius\":0.2,\"moveSpeed\":0}}",
        });
        LoadResult r = temp.Load();
        Assert.True(r.Ok, r.Report.ToString());
        return r.Content!;
    }

    /// <summary>5 enemies in a 30° fan (−15°…+15°, 7.5° apart) at <paramref name="dist"/> to the right.</summary>
    private static EnemySpawn[] Fan(string enemy, float dist) =>
        [.. Enumerable.Range(0, 5).Select(i => { float a = (-15f + 7.5f * i) * MathF.PI / 180f; return new EnemySpawn(enemy, MathF.Cos(a) * dist, MathF.Sin(a) * dist); })];

    private static World Make(ContentSet c, string weapon, params EnemySpawn[] enemies)
    {
        var w = new World(c, new WorldSetup { PlayerCount = 1, PlayerWeapons = [weapon], Enemies = enemies });
        w.SetGodMode(0, true);
        return w;
    }

    /// <summary>Per fired pulse of <paramref name="weapon"/>: the hit enemies' angles (°) off that pulse's direction.</summary>
    private static List<List<float>> Pulses(World w, string weapon, int ticks, Func<int, PlayerCommand> cmd)
    {
        var pulses = new List<List<float>>();
        var commands = new PlayerCommand[SimConstants.MaxPlayers];
        for (int t = 0; t < ticks; t++)
        {
            commands[0] = cmd(t);
            w.Step(commands);
            var pos = w.Enemies.ToArray().ToDictionary(e => e.Id, e => (e.X, e.Y));
            float dirX = 0f, dirY = 0f;
            List<float>? cur = null;
            foreach (SimEvent e in w.Events)
            {
                if (e.Weapon < 0 || w.Content.WeaponList[e.Weapon].Id != weapon) continue;
                if (e.Type == SimEventType.Attack) { (dirX, dirY) = (e.DX - e.X, e.DY - e.Y); pulses.Add(cur = []); }
                else if (e.Type == SimEventType.Hit && cur != null && pos.TryGetValue(e.EntityId, out var p))
                {
                    (float px, float py) = w.Position(0);
                    float a = MathF.Atan2(p.Y - py, p.X - px) - MathF.Atan2(dirY, dirX);
                    cur.Add(MathF.Abs(MathF.IEEERemainder(a, MathF.Tau)) * 180f / MathF.PI);
                }
            }
        }
        return pulses;
    }

    // ---- A1: cone on fallback = a narrow jet at the lock --------------------------------------------------------

    [Fact]
    public void A1_Cone_OnFallback_IsANarrowJetAtTheLock_ByHandTheFullCone_AutoUnchanged()
    {
        ContentSet c = ConeContent();
        var cone = (ConeParams)c.WeaponDelivery(c.WeaponIndex("weapon/jet")).Params;
        Assert.Equal(6f, cone.FallbackHalfAngleDegrees); // the defaults: new content gets the jet for free
        Assert.Equal(1, cone.FallbackTargets);

        List<List<float>> idle = Pulses(Make(c, "weapon/jet", Fan("enemy/dummy", 5f)), "weapon/jet", 240, _ => default);
        Assert.True(idle.Count >= 8, $"fallback fired {idle.Count} pulses");
        Assert.All(idle, p => Assert.InRange(p.Count, 1, cone.FallbackTargets));
        Assert.All(idle.SelectMany(p => p), a => Assert.True(a <= cone.FallbackHalfAngleDegrees + 0.01f, $"a jet hit {a}° off its lock"));

        List<List<float>> hand = Pulses(Make(c, "weapon/jet", Fan("enemy/dummy", 5f)), "weapon/jet", 60, _ => Aim(1f, 0f));
        Assert.Equal(cone.Targets, hand.Max(p => p.Count)); // the wide spray: 3 of the 5
        Assert.Contains(hand.SelectMany(p => p), a => a > 10f);

        List<List<float>> auto = Pulses(Make(c, "weapon/spray", Fan("enemy/dummy", 5f)), "weapon/spray", 60, _ => default);
        Assert.Equal(cone.Targets, auto.Max(p => p.Count)); // an auto cone is never "on fallback"
    }

    [Fact]
    public void A1_BaseCones_DeclareTheirJetInData()
    {
        foreach (string id in new[] { "weapon/incinerator", "weapon/acid-sprayer", "weapon/napalm-lance" })
        {
            var p = (ConeParams)TestContent.Base.WeaponDelivery(TestContent.Base.WeaponIndex(id)).Params;
            Assert.True(p.FallbackHalfAngleDegrees < p.HalfAngleDegrees, $"{id}: the jet is narrower than the hand cone");
            // The jet is defined by its narrower angle; its target count may match the hand cone (spec range 1–3), as tuned
            // for the trap line (docs/balance/2026-11-25-idle-cone-fallback.md: Acid Sprayer needs 2 to idle at ~0.80).
            Assert.True(p.FallbackTargets <= p.Targets, $"{id}: the jet never hits more than the hand cone");
        }
        World w = Make(TestContent.Base, "weapon/incinerator", Fan("enemy/sentry", 3f));
        var inc = (ConeParams)TestContent.Base.WeaponDelivery(TestContent.Base.WeaponIndex("weapon/incinerator")).Params;
        List<List<float>> idle = Pulses(w, "weapon/incinerator", 120, _ => default);
        Assert.NotEmpty(idle);
        Assert.All(idle, p => Assert.True(p.Count <= inc.FallbackTargets));
    }

    [Fact]
    public void ConeValidation_RejectsBadFallbackParams()
    {
        using var temp = new TempContent();
        temp.Pack("base", new()
        {
            ["weapons/bad.json"] = TempContent.Weapon("bad", tags: "\"mode:aimed\",\"family:bio\",\"delivery:area\",\"tier:1\"",
                extra: ",\"delivery\":{\"use\":\"delivery/cone\",\"params\":{\"fallbackHalfAngleDegrees\":0,\"fallbackTargets\":0}}"),
            ["weapons/lob.json"] = TempContent.Weapon("lob", tags: "\"mode:aimed\",\"family:bio\",\"delivery:area\",\"tier:1\"",
                extra: ",\"delivery\":{\"use\":\"delivery/lob\",\"params\":{\"fallbackNeedsSight\":false}}"),
        });
        LoadResult r = temp.Load();
        string report = r.Report.ToString();
        Assert.Contains("fallbackHalfAngleDegrees", report);
        Assert.Contains("fallbackTargets", report);
        Assert.DoesNotContain("fallbackNeedsSight", report); // the lob key is accepted
    }

    // ---- A2: lob on fallback needs line of sight ----------------------------------------------------------------

    private static World BehindPillar()
    {
        // Cellblock A pillar at (9, -4): the player left of it, the only enemy on the far side.
        var w = new World(TestContent.Base, new WorldSetup
        {
            PlayerCount = 1, PlayerWeapons = ["weapon/cryo-grenade"], Arena = "arena/cellblock-a",
            Enemies = [new EnemySpawn("enemy/sentry", 11.5f, -4f)],
        });
        w.SetGodMode(0, true);
        w.SetPlayerPosition(0, 3f, -4f);
        return w;
    }

    [Fact]
    public void A2_Lob_OnFallback_NeverThrowsAtATargetBehindCover_ByHandItLandsBehindTheWall()
    {
        World idle = BehindPillar();
        int shots = 0, lobs = 0;
        for (int t = 0; t < 300; t++)
        {
            idle.Step(NoInput);
            shots += idle.Events.Count(e => e.Type == SimEventType.Shot);
            lobs += idle.DeployablesOf("deployable/lob").Length;
        }
        Assert.Equal(0, shots);
        Assert.Equal(0, lobs);
        Assert.True(idle.WeaponAt(0, 0).Cooldown <= 0f, "the weapon stays ready");

        World hand = BehindPillar();
        var landedX = new List<float>();
        for (int t = 0; t < 60; t++)
        {
            hand.Step([Aim(1f, 0f), default, default, default]);
            foreach (DeployableState l in hand.DeployablesOf("deployable/lob")) landedX.Add(l.X);
        }
        Assert.NotEmpty(landedX);
        Assert.All(landedX, x => Assert.True(x > 9.5f, $"a hand lob lands behind the pillar (x {x})"));
    }

    [Fact]
    public void A2_Lob_OnFallback_StillThrowsAtAVisibleTarget()
    {
        World w = Make(TestContent.Base, "weapon/cryo-grenade", new EnemySpawn("enemy/sentry", 6f, 0f));
        int shots = 0;
        for (int t = 0; t < 300; t++)
        {
            w.Step(NoInput);
            shots += w.Events.Count(e => e.Type == SimEventType.Shot);
        }
        Assert.InRange(shots, 1, 3); // 0.9/s × 0.45 for 5 s ≈ 2
    }

    // ---- A3: the plain shot per weapon --------------------------------------------------------------------------

    [Fact]
    public void A3_Railgun_FallbackHitsOneOfThreeLinedUp_ByHandAllThree()
    {
        EnemySpawn[] line = [new("enemy/sentry", 3f, 0f), new("enemy/sentry", 5f, 0f), new("enemy/sentry", 7f, 0f)];
        World idle = Make(TestContent.Base, "weapon/railgun", line), hand = Make(TestContent.Base, "weapon/railgun", line);
        var idleHits = new List<SimEvent>(); var handHits = new List<SimEvent>();
        for (int t = 0; t < 2; t++)
        {
            idle.Step(NoInput); idleHits.AddRange(idle.Events.Where(e => e.Type == SimEventType.Hit));
            hand.Step([Aim(1f, 0f), default, default, default]); handHits.AddRange(hand.Events.Where(e => e.Type == SimEventType.Hit));
        }
        Assert.Single(idleHits);
        Assert.Equal(3, handHits.Count); // pierce 4: every one of the three
    }

    [Fact]
    public void A3_Grenade_FallbackLobsCarryNoCore_HandLobsDo()
    {
        World idle = Make(TestContent.Base, "weapon/cryo-grenade", new EnemySpawn("enemy/sentry", 6f, 0f));
        World hand = Make(TestContent.Base, "weapon/cryo-grenade", new EnemySpawn("enemy/sentry", 6f, 0f));
        var idleCore = new List<int>(); var handCore = new List<int>();
        for (int t = 0; t < 300; t++)
        {
            idle.Step(NoInput);
            hand.Step([Aim(1f, 0f), default, default, default]);
            foreach (DeployableState l in idle.DeployablesOf("deployable/lob")) idleCore.Add(((LobLanding)l.Data!).CoreExtraStacks);
            foreach (DeployableState l in hand.DeployablesOf("deployable/lob")) handCore.Add(((LobLanding)l.Data!).CoreExtraStacks);
        }
        Assert.NotEmpty(idleCore);
        Assert.All(idleCore, s => Assert.Equal(0, s));
        Assert.Contains(handCore, s => s > 0);
    }

    [Fact]
    public void A3_Acid_NoPoolsAfterThreeSecondsOfFallback_AndAJet()
    {
        World w = Make(TestContent.Base, "weapon/acid-sprayer", new EnemySpawn("enemy/sentry", 3f, 0f), new EnemySpawn("enemy/sentry", 3f, 0.6f));
        List<List<float>> pulses = Pulses(w, "weapon/acid-sprayer", 3 * SimConstants.TickRate, _ => default);
        Assert.NotEmpty(pulses);
        Assert.Equal(0, w.Zones.Length);
        Assert.All(pulses, p => Assert.True(p.Count <= 1));
    }

    // ---- A4: the state machine's events -------------------------------------------------------------------------

    private static List<(int Step, float Amount)> AimEvents(World w, int steps, Func<int, PlayerCommand> cmd)
    {
        var events = new List<(int, float)>();
        for (int s = 0; s < steps; s++)
        {
            w.Step([cmd(s), default, default, default]);
            foreach (SimEvent e in w.Events) if (e.Type == SimEventType.AimState && e.Owner == 0) events.Add((s, e.Amount));
        }
        return events;
    }

    [Fact]
    public void A4_LiveAtT_OneHandEventAtT_FallbackEventAtLastLivePlusGracePlusOne()
    {
        ContentSet c = TestContent.Base;
        int grace = c.Combat.AimGraceTicks;
        const int T = 30, R = 90;
        World w = Make(c, "weapon/flare-pistol", new EnemySpawn("enemy/sentry", 6f, 0f));
        var events = AimEvents(w, 200, s => s >= T && s <= R ? Aim(0f, 1f) : default);
        Assert.Equal([(T, 1f), (R + grace + 1, 0f)], events);
    }

    [Fact]
    public void A4_AFlickBackWithinGrace_EmitsNothing()
    {
        int grace = TestContent.Base.Combat.AimGraceTicks;
        World w = Make(TestContent.Base, "weapon/flare-pistol", new EnemySpawn("enemy/sentry", 6f, 0f));
        // live 10–40, let go for grace-1 steps, live again until 100, then idle out.
        var events = AimEvents(w, 160, s => (s >= 10 && s <= 40) || (s >= 40 + grace && s <= 100) ? Aim(1f, 0f) : default);
        Assert.Equal([(10, 1f), (100 + grace + 1, 0f)], events);
    }

    [Fact]
    public void A4_KeyboardMouse_GoesLiveOnlyWithLmbHeld()
    {
        PlayerCommand cursor = InputMapping.FromKeyboardMouse(new DeviceState { CursorDirX = 0f, CursorDirY = 1f, CursorValid = true });
        PlayerCommand lmb = InputMapping.FromKeyboardMouse(new DeviceState { CursorDirX = 0f, CursorDirY = 1f, CursorValid = true, MouseFire = true });
        Assert.Empty(AimEvents(Make(TestContent.Base, "weapon/flare-pistol"), 60, _ => cursor));
        Assert.Equal([(20, 1f)], AimEvents(Make(TestContent.Base, "weapon/flare-pistol"), 60, s => s >= 20 ? lmb : cursor));
    }

    [Fact]
    public void A4_AnOutPlayer_EmitsNoAimEvents()
    {
        var w = new World(TestContent.Base, new WorldSetup { PlayerCount = 2, PlayerLoadouts = [["weapon/flare-pistol"], ["weapon/flare-pistol"]], Enemies = [new EnemySpawn("enemy/sentry", 6f, 0f)] });
        w.SetGodMode(1, true);
        w.Step(NoInput);
        w.ForceOut(0);
        Assert.True(w.IsOut(0));
        var events = new List<SimEvent>();
        for (int s = 0; s < 120; s++)
        {
            w.Step([s % 40 < 20 ? Aim(1f, 0f) : default, default, default, default]);
            events.AddRange(w.Events.Where(e => e.Type == SimEventType.AimState && e.Owner == 0));
        }
        Assert.Empty(events);
    }

    // ---- A5: the fallback shot sound ----------------------------------------------------------------------------

    [Fact]
    public void A5_FallbackShots_SoundAsShotFallback_HandShotsAsTheirWeapon()
    {
        FeedbackDef def = FeedbackDef.Load(Path.Combine(TestContent.ContentRoot, "base", "presentation", "feedback.json"));
        var map = new SoundMap(def);
        Assert.Contains("shot/fallback", SoundKeys.Fixed);
        Assert.Equal("shot/fallback/weapon/flare-pistol", SoundKeys.FallbackShot("weapon/flare-pistol"));
        int generic = map.Exact("shot/fallback"), flare = map.Exact("shot/weapon/flare-pistol");
        Assert.True(generic >= 0 && flare >= 0);
        Assert.Equal(generic, map.Resolve("shot/fallback/weapon/flare-pistol"));
        Assert.True(map.Cues[generic].Priority < map.Cues[flare].Priority, "a fallback shot ranks below a hand shot");
        Assert.True(map.Cues[generic].VolumeDb < map.Cues[flare].VolumeDb, "and plays quieter");
        Assert.Contains(SoundCoverage.Required(TestContent.Base), r => r.Key == "shot/fallback/weapon/railgun");
        Assert.DoesNotContain(SoundCoverage.Required(TestContent.Base), r => r.Key == "shot/fallback/weapon/security-smg"); // autos have no fallback

        List<int> Cues(Func<int, PlayerCommand> cmd)
        {
            World w = Make(TestContent.Base, "weapon/flare-pistol", new EnemySpawn("enemy/brute", 0f, 4f));
            var watch = new SoundWatch(map, TestContent.Base);
            var plays = new List<SoundPlay>();
            for (int s = 0; s < 200; s++)
            {
                w.Step([cmd(s), default, default, default]);
                watch.Events(w, 0, plays);
            }
            return [.. plays.Select(p => p.Cue)];
        }
        List<int> idle = Cues(_ => default), hand = Cues(_ => Aim(0f, 1f));
        Assert.Contains(generic, idle);
        Assert.DoesNotContain(flare, idle);
        Assert.Contains(flare, hand);
        Assert.DoesNotContain(generic, hand);
    }

    [Fact]
    public void A5_AimCues_AreRetunedToBeAudible()
    {
        FeedbackDef def = FeedbackDef.Load(Path.Combine(TestContent.ContentRoot, "base", "presentation", "feedback.json"));
        foreach (string key in new[] { "aim/hand", "aim/fallback" })
        {
            CueDef cue = def.Cues.Single(c => c.On == key);
            Assert.True(cue.VolumeDb >= -3f, $"{key} at {cue.VolumeDb} dB");
            Assert.True(cue.Synth != null && cue.Synth.Ms >= 30, $"{key} is more than a tick");
        }
    }

    // ---- A6: rate-neutral ---------------------------------------------------------------------------------------

    [Theory]
    [InlineData("weapon/flare-pistol")]
    [InlineData("weapon/incinerator")]
    [InlineData("weapon/acid-sprayer")]
    [InlineData("weapon/railgun")]
    [InlineData("weapon/cryo-grenade")]
    public void A6_ShotCounts_Over600Ticks_MatchTheRatePerState(string weapon)
    {
        WeaponDef def = TestContent.Base.Weapon(weapon);
        int Count(Func<int, PlayerCommand> cmd)
        {
            World w = Make(TestContent.Base, weapon);
            int shots = 0;
            for (int t = 0; t < 600; t++)
            {
                if (!w.Enemies.ToArray().Any(e => !e.Dead)) w.SpawnEnemy("enemy/brute", 3f, 0f);
                w.Step([cmd(t), default, default, default]);
                shots += w.Events.Count(e => e.Type == SimEventType.Shot);
            }
            return shots;
        }
        float hand = def.Stats.AttacksPerSecond * 10f, idle = hand * TestContent.Base.Combat.AimFallbackRate;
        Assert.InRange(Count(_ => Aim(1f, 0f)), hand - 1.5f, hand + 1.5f);
        Assert.InRange(Count(_ => default), idle - 2f, idle + 2f);
    }
}
