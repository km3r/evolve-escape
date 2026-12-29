using Evolve.Core.Bots;
using Evolve.Core.Content;
using Evolve.Core.Profile;
using Evolve.Core.Replay;
using Evolve.Core.Runs;
using Evolve.Core.Simulation;
using Evolve.Core.Stats;

namespace Evolve.Core.Tests;

/// <summary>
/// M4 Issue 12: Triage and Sightline (Q-114) and the engine pieces they need: the character <c>aura</c> (G15 largest
/// candidate, <c>selfScaleShare</c>, cap, out holders), regen on live wave ticks (G19), the hit's origin aim flag (G16,
/// G17), <c>apply-status maxActiveTargets</c> (G18), and Steady Hand unlocking Sightline (QA TP-m4-55 to 89).
/// </summary>
public class TriageSightlineTests
{
    private static ContentSet C => TestContent.Base;
    private static readonly PlayerCommand[] Idle = new PlayerCommand[SimConstants.MaxPlayers];
    private static StatDef Stat(string id) => C.Stats.Get(id);
    private const string Triage = "character/triage", Sightline = "character/sightline", Baseline = "character/baseline";

    private static World Team(params string[] characters) =>
        new(C, new WorldSetup { PlayerCount = characters.Length, PlayerCharacters = characters });

    private static float Regen(World w, int p) => w.PlayerStat(p, Stat("stat/hp-regen")).Value;
    private static float Rate(World w, int p) => w.PlayerStat(p, Stat("stat/attack-speed")).Value;

    private static void AddSupportPower(World w, int p, float v) =>
        w.AddModifiers(p, [new ModifierDef { Stat = "stat/support-power", Op = ModifierOp.Flat, Value = v }]);

    // ---------------------------------------------------------------- data

    [Fact]
    public void TheSpecNumbers_AreInData()
    {
        CharacterDef t = C.Character(Triage), s = C.Character(Sightline);
        Assert.Equal(("role/support", "weapon/spore-pod"), (t.Role, t.StartingWeapons.Single()));
        Assert.Equal(("role/damage", "weapon/railgun"), (s.Role, s.StartingWeapons.Single()));
        PlayerAuraDef a = t.Aura!;
        Assert.Equal(("stat/hp-regen", 6f, 0.35f, 0.35f, 0.9f, 0.5f), (a.Stat, a.Radius, a.Ally, a.Self, a.Max, a.SelfScaleShare));
        Assert.Equal(("research", 80), (t.Unlock!.Type, t.Unlock.Cost!.Value));
        Assert.Equal(("challenge", "challenge/steady-hand"), (s.Unlock!.Type, s.Unlock.Challenge));
        Assert.Equal(Triage, C.Mutation("mutation/stim-injectors").Exclusive);
        Assert.Equal(Sightline, C.Mutation("mutation/spotter-lens").Exclusive);
        Assert.Equal(["character/sightline"], C.UnlockedBy("challenge/steady-hand"));
    }

    [Fact]
    public void AFreshProfile_HasTheFiveStarters_AndNotTheNewTwo_OrTheirExclusives()
    {
        string[] fresh = UnlockRules.Available(C, []);
        Assert.Equal(["character/baseline", "character/bulwark", "character/cryo-failure", "character/medic-specimen", "character/overclocked"], fresh.Where(C.HasCharacter));
        Assert.DoesNotContain("mutation/stim-injectors", fresh);
        Assert.DoesNotContain("mutation/spotter-lens", fresh);
        string[] both = UnlockRules.Available(C, [Triage, Sightline]);
        Assert.Contains("mutation/stim-injectors", both);
        Assert.Contains("mutation/spotter-lens", both);
        Assert.Equal("Triage unlocked + Stim Injectors", UnlockRules.UnlockLine(C, Triage)); // G21
        Assert.Equal("Sightline unlocked + Spotter Lens", UnlockRules.UnlockLine(C, Sightline));
    }

    // ---------------------------------------------------------------- Triage: Mending mist (G15, G19)

    [Fact]
    public void Solo_SelfRegen_IsSelfTimesHalfSupportPower_AndStopsAtMaxHp() // TP-m4-55
    {
        World w = Team(Triage);
        w.Step(Idle);
        Assert.Equal(0.35f * (1f + 0.3f * 0.5f), Regen(w, 0), 4); // 0.4025 HP/s
        float max = w.Hp(0);
        w.DamagePlayer(0, max / 2f);
        float before = w.Hp(0);
        for (int t = 0; t < 600; t++) w.Step(Idle);
        Assert.Equal(before + 10f * 0.4025f, w.Hp(0), 1);
        for (int t = 0; t < 600 * 20; t++) w.Step(Idle);
        Assert.Equal(max, w.Hp(0), 3); // never past max HP
    }

    [Theory]
    [InlineData(5.9f, true)]
    [InlineData(6.0f, true)]
    [InlineData(6.1f, false)]
    public void Ally_InRangeAt6_GetsAllyTimesSupportPower(float distance, bool inRange) // TP-m4-56
    {
        World w = Team(Triage, Baseline);
        (float x, float y) = w.Position(0);
        w.SetPlayerPosition(1, x + distance, y);
        w.Step(Idle);
        Assert.Equal(inRange ? 0.35f * 1.3f : 0f, Regen(w, 1), 4);
    }

    [Fact]
    public void TheAllyValue_NeverPassesTheCap() // TP-m4-57
    {
        World w = Team(Triage, Baseline);
        AddSupportPower(w, 0, 2f); // SP 2.3
        (float x, float y) = w.Position(0);
        w.SetPlayerPosition(1, x + 2f, y);
        w.Step(Idle);
        Assert.Equal(0.9f, Regen(w, 1), 4); // min(0.9, 0.35 × 3.3)
        Assert.Equal(0.35f * (1f + 2.3f * 0.5f), Regen(w, 0), 4); // self 0.7525, under the cap
    }

    [Fact]
    public void TwoTriages_LargestCandidate_NeverASum() // TP-m4-58, G15
    {
        World w = Team(Triage, Triage, Baseline);
        AddSupportPower(w, 1, 0.7f); // Triage B: SP 1.0
        (float x, float y) = w.Position(0);
        w.SetPlayerPosition(1, x + 4f, y);
        w.SetPlayerPosition(2, x + 2f, y); // between them
        w.Step(Idle);
        Assert.Equal(0.7f, Regen(w, 0), 4);        // max(own self 0.4025, B's ally 0.35 × 2)
        Assert.Equal(0.35f * 1.5f, Regen(w, 1), 4); // max(own self 0.525, A's ally 0.455)
        Assert.Equal(0.7f, Regen(w, 2), 4);        // the strongest ally value, not 0.455 + 0.7
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public void NTriages_Together_EachGetsTheLargestCandidate(int n) // E32
    {
        World w = Team([.. Enumerable.Repeat(Triage, n)]);
        (float x, float y) = w.Position(0);
        for (int p = 1; p < n; p++) w.SetPlayerPosition(p, x + p, y);
        w.Step(Idle);
        for (int p = 0; p < n; p++) Assert.Equal(n == 1 ? 0.4025f : 0.455f, Regen(w, p), 4);
    }

    [Theory]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public void TriageOut_StopsTheAura_TheSameTick_AndItReturnsWithTheHolder(int n) // TP-m4-60
    {
        World w = Team([Triage, .. Enumerable.Repeat(Baseline, n - 1)]);
        w.GiveMutation(0, "mutation/stim-injectors");
        (float x, float y) = w.Position(0);
        for (int p = 1; p < n; p++) w.SetPlayerPosition(p, x + p, y);
        w.Step(Idle);
        for (int p = 1; p < n; p++) Assert.Equal((0.455f, 0.13f), (Regen(w, p), Rate(w, p)), new FloatPair(4));
        w.DamagePlayer(0, 100000f);
        Assert.True(w.IsOut(0));
        for (int p = 1; p < n; p++) Assert.Equal((0f, 0f), (Regen(w, p), Rate(w, p)), new FloatPair(4)); // no Step needed: same tick
        float hp = w.Hp(1);
        w.DamagePlayer(1, 10f);
        for (int t = 0; t < 120; t++) w.Step(Idle);
        Assert.Equal(hp - 10f, w.Hp(1), 3); // no regen while Triage is out
        w.SetPlayerOut(0, false); // back (revives: M5)
        w.Step(Idle);
        Assert.Equal(0.455f, Regen(w, 1), 4);
    }

    [Fact]
    public void AnOutAlly_GainsNothing() // TP-m4-61
    {
        World w = Team(Triage, Baseline);
        (float x, float y) = w.Position(0);
        w.SetPlayerPosition(1, x + 1f, y);
        w.DamagePlayer(1, 100000f);
        for (int t = 0; t < 300; t++) w.Step(Idle);
        Assert.Equal(0f, w.Hp(1));
        Assert.Equal(0f, Regen(w, 1));
    }

    [Fact]
    public void Regen_TicksOnlyOnLiveWaveTicks_NotInTheBreak() // TP-m4-60, E29 (G19)
    {
        var s = new RunSession(C, new WorldSetup { PlayerCount = 1, Run = "run/biome-1", Seed = 3, PlayerCharacters = [Triage] });
        s.Act(new BreakCommand(0, "action/ready")); // leave the prep break
        TestSteps.Until(s, () => !s.World.InBreak, 600, "W1 starts");
        for (int t = 0; t < 30; t++) s.Step(Idle);
        Assert.True(s.World.DamagePlayer(0, 30f) > 0f);
        float a = s.World.Hp(0);
        s.Step(Idle);
        Assert.True(s.World.Hp(0) > a, "regen on a live wave tick");
        s.Console("wave win");
        Assert.True(s.World.InBreak);
        float b = s.World.Hp(0);
        for (int t = 0; t < 600; t++) s.Step(Idle);
        Assert.Equal(b, s.World.Hp(0)); // breaks are frozen: no regen
    }

    [Fact]
    public void StimInjectors_SelfAndAlly_AndReplaceRemovesIt() // TP-m4-66, 68
    {
        World w = Team(Triage, Baseline);
        (float x, float y) = w.Position(0);
        w.SetPlayerPosition(1, x + 3f, y);
        w.GiveMutation(0, "mutation/stim-injectors");
        w.Step(Idle);
        Assert.Equal(0.25f, Rate(w, 0), 4);
        Assert.Equal(0.1f * 1.3f, Rate(w, 1), 4);
        AddSupportPower(w, 0, 2f);
        w.Step(Idle);
        Assert.Equal(0.25f, Rate(w, 1), 4); // ally capped at +25%
        w.GiveMutation(0, "mutation/hydra-gland"); // the other Arms implant replaces it
        Assert.DoesNotContain("mutation/stim-injectors", w.Mutations(0));
        w.Step(Idle);
        Assert.Equal((0f, 0f), (Rate(w, 0), Rate(w, 1)), new FloatPair(4));
    }

    [Fact]
    public void Regen_FiresNoTriggers() // TP-m4-63
    {
        World w = Team(Triage, Baseline);
        w.GiveMutation(1, "mutation/reactive-plating"); // on-hurt
        (float x, float y) = w.Position(0);
        w.SetPlayerPosition(1, x + 1f, y);
        w.DamagePlayer(1, 30f);
        w.Step(Idle);
        for (int t = 0; t < 600; t++)
        {
            w.Step(Idle);
            Assert.DoesNotContain(w.Events, e => e.Type is SimEventType.PlayerHurt);
        }
    }

    // ---------------------------------------------------------------- Sightline: Dead eye (G16, G17)

    /// <summary>One player of <paramref name="character"/> with one weapon, god mode, a brute at +X.</summary>
    private static (World W, int Enemy) Range(string character, string weapon, float distance)
    {
        var w = new World(C, new WorldSetup { PlayerCount = 1, PlayerCharacters = [character], PlayerLoadouts = [[weapon]] });
        w.SetGodMode(0, true);
        (float x, float y) = w.Position(0);
        return (w, w.SpawnEnemy("enemy/brute", x + distance, y));
    }

    /// <summary>The step-3 "× increased" factor of the first hit on the enemy: fire by hand for one tick, then let go.</summary>
    private static (float Factor, bool ByHand, AimState AtHit) FirstHit(string character, string weapon, bool hand)
    {
        (World w, int enemy) = Range(character, weapon, 9f);
        var aim = new PlayerCommand[SimConstants.MaxPlayers];
        aim[0] = new PlayerCommand(0f, 0f, 1f, 0f, 0);
        for (int t = 0; t < 400; t++)
        {
            w.Step(hand && t == 0 ? aim : Idle);
            SimEvent? hit = w.Events.Cast<SimEvent?>().FirstOrDefault(e => e!.Value.Type == SimEventType.Hit && e.Value.EntityId == enemy);
            if (hit is SimEvent h)
            {
                DamageResult r = w.LastHit(0)!;
                return (r.Steps[2].Value / r.Steps[0].Value, (h.Flags & SimEventFlags.ByHand) != 0, w.Aim(0));
            }
        }
        throw new Xunit.Sdk.XunitException("no hit");
    }

    [Fact]
    public void AHandAimedShot_StillCountsAsHandAimed_AfterTheStickGoesIdle() // TP-m4-72, the acceptance criterion
    {
        (float sight, bool byHand, AimState at) = FirstHit(Sightline, "weapon/flare-pistol", hand: true);
        Assert.True(byHand);
        Assert.Equal(AimState.Fallback, at); // the stick went idle before it landed
        Assert.Equal(1.25f, sight, 3);       // Dead eye still applies (the origin flag, G16)
        Assert.Equal(1f, FirstHit(Baseline, "weapon/flare-pistol", hand: true).Factor, 3);
    }

    [Fact]
    public void AFallbackShot_GetsNoBonus() // TP-m4-69
    {
        (float sight, bool byHand, _) = FirstHit(Sightline, "weapon/flare-pistol", hand: false);
        Assert.False(byHand);
        Assert.Equal(1f, sight, 3);
    }

    [Fact]
    public void AutoWeapons_Minus25_EvenWhileTheStickAims() // Tunnel vision: `when: { aimed: false }` reads the hit
    {
        Assert.Equal(0.75f, FirstHit(Sightline, "weapon/security-smg", hand: true).Factor, 3);
        Assert.Equal(0.75f, FirstHit(Sightline, "weapon/security-smg", hand: false).Factor, 3);
    }

    [Fact]
    public void HitModifiers_SwapAimedConditionals_ByTheHitsFlag()
    {
        World w = Team(Sightline);
        var aim = new PlayerCommand[SimConstants.MaxPlayers];
        aim[0] = new PlayerCommand(0f, 0f, 1f, 0f, 0);
        w.Step(aim);
        Assert.NotEqual(AimState.Fallback, w.Aim(0));
        IReadOnlyList<ModifierDef> live = w.HitModifiers(0, aimed: true);
        Assert.Same(w.HitModifiers(0, true), live); // agrees with the live state: the same list
        IReadOnlyList<ModifierDef> fallback = w.HitModifiers(0, aimed: false);
        Assert.DoesNotContain(fallback, m => m.When?.Aimed == true);
        Assert.Contains(fallback, m => m.When?.Aimed == false);
        Assert.DoesNotContain(live, m => m.When?.Aimed == false);
    }

    [Fact]
    public void Hybrids_NetPlusHalf_ByHand_AndMinusHalf_OnFallback() // G17, TP-m4-74
    {
        IReadOnlyList<ModifierDef> mods(bool aimed)
        {
            World w = Team(Sightline);
            return w.HitModifiers(0, aimed);
        }
        string[] coilgun = [.. C.Weapon("weapon/coilgun").Tags];
        float Pool(bool aimed) => DamageFormula.DamageModifiers(C.Stats, mods(aimed), coilgun).Increased;
        Assert.Equal(0.125f, Pool(true), 3);
        Assert.Equal(-0.125f, Pool(false), 3);
    }

    // ---------------------------------------------------------------- Spotter Lens (G18)

    private static World Lens(int players = 1)
    {
        var w = new World(C, new WorldSetup { PlayerCount = players, PlayerCharacters = [.. Enumerable.Repeat(Sightline, players)], PlayerLoadouts = [.. Enumerable.Repeat(new[] { "weapon/railgun" }, players)] });
        for (int p = 0; p < players; p++)
        {
            w.SetGodMode(p, true);
            w.GiveMutation(p, "mutation/spotter-lens");
            w.AddModifiers(p, [new ModifierDef { Stat = "stat/crit-chance", Op = ModifierOp.Flat, Value = 1f }, // every hit crits
                               new ModifierDef { Stat = "stat/damage", Op = ModifierOp.Increased, Value = -0.85f }]); // and the brutes live
        }
        return w;
    }

    private static void AimUntilHit(World w, int p, float ax, float ay, int enemy)
    {
        var aim = new PlayerCommand[SimConstants.MaxPlayers];
        aim[p] = new PlayerCommand(0f, 0f, ax, ay, 0);
        for (int t = 0; t < 120; t++)
        {
            w.Step(aim);
            if (w.Events.Any(e => e.Type == SimEventType.Hit && e.EntityId == enemy && e.Owner == p)) { w.Step(Idle); return; }
        }
        throw new Xunit.Sdk.XunitException("no hit");
    }

    [Fact]
    public void LensMark_MovesToTheNewTarget_OneAtATime() // TP-m4-76
    {
        World w = Lens();
        (float x, float y) = w.Position(0);
        int a = w.SpawnEnemy("enemy/brute", x + 5f, y), b = w.SpawnEnemy("enemy/brute", x, y + 5f);
        AimUntilHit(w, 0, 1f, 0f, a);
        Assert.Equal(1, w.StatusStacks(a, "status/mark"));
        Assert.Equal([a], w.KeyedTargets(0));
        AimUntilHit(w, 0, 0f, 1f, b);
        Assert.Equal((0, 1), (w.StatusStacks(a, "status/mark"), w.StatusStacks(b, "status/mark")));
        Assert.Equal([b], w.KeyedTargets(0));
    }

    [Fact]
    public void FallbackCrits_NeverMark()
    {
        World w = Lens();
        (float x, float y) = w.Position(0);
        int a = w.SpawnEnemy("enemy/brute", x + 5f, y);
        int hits = 0;
        for (int t = 0; t < 240; t++)
        {
            w.Step(Idle);
            hits += w.Events.Count(e => e.Type == SimEventType.Hit && e.EntityId == a);
        }
        Assert.True(hits > 0, "fallback shots hit");
        Assert.Equal(0, w.StatusStacks(a, "status/mark"));
        Assert.Empty(w.KeyedTargets(0));
    }

    [Fact]
    public void APierce_MarksExactlyOne_TheLastInHitOrder() // TP-m4-79
    {
        World w = Lens();
        (float x, float y) = w.Position(0);
        int[] line = [w.SpawnEnemy("enemy/brute", x + 4f, y), w.SpawnEnemy("enemy/brute", x + 6f, y), w.SpawnEnemy("enemy/brute", x + 8f, y)];
        AimUntilHit(w, 0, 1f, 0f, line[0]);
        int marked = line.Count(id => w.StatusStacks(id, "status/mark") > 0);
        Assert.Equal(1, marked);
        Assert.Single(w.KeyedTargets(0));
        Assert.Equal(1, w.StatusStacks(w.KeyedTargets(0)[0], "status/mark"));
    }

    [Fact]
    public void TwoSightlines_OnOneTarget_OneMark_AndAMoveDoesntEndTheOthers() // TP-m4-78, G18 "equal: becomes yours"
    {
        World w = Lens(2);
        (float x, float y) = w.Position(0);
        w.SetPlayerPosition(1, x, y);
        int a = w.SpawnEnemy("enemy/brute", x + 5f, y), b = w.SpawnEnemy("enemy/brute", x, y + 5f);
        AimUntilHit(w, 0, 1f, 0f, a);
        AimUntilHit(w, 1, 1f, 0f, a); // equal mark: refresh, now P2's
        Assert.Equal(1, w.StatusStacks(a, "status/mark"));
        Assert.Equal((0, 1), (w.KeyedTargets(0).Count, w.KeyedTargets(1).Count));
        AimUntilHit(w, 0, 0f, 1f, b); // P1 marks B; A stays P2's
        Assert.Equal((1, 1), (w.StatusStacks(a, "status/mark"), w.StatusStacks(b, "status/mark")));
    }

    [Fact]
    public void AnOutHolder_MarksNothingNew_AndTheOldMarkRunsOn() // E27
    {
        World w = Lens();
        (float x, float y) = w.Position(0);
        int a = w.SpawnEnemy("enemy/brute", x + 5f, y);
        AimUntilHit(w, 0, 1f, 0f, a);
        var ev = new Effects.EffectEvent(Triggers.OnHit, 0, 0, 0, a, 0f, 0f, 10f, 1f, Aimed: true, Crit: true);
        w.SetPlayerOut(0, true);
        Assert.False(w.ApplyKeyedStatus(ev, "status/mark", 1, 1));
        Assert.Equal(1, w.StatusStacks(a, "status/mark")); // still there until it expires
    }

    // ---------------------------------------------------------------- Steady Hand → Sightline

    [Fact]
    public void SteadyHand_FromARunResult_UnlocksSightline_AndSpotterLensFollows() // TP-m4-80, 83
    {
        static PlayerBuild B(int slot, params string[] sets) =>
            new(slot, Baseline, true, new SortedDictionary<string, int> { ["strain:neural"] = 2, ["strain:cryo"] = 2 }, []) { ActiveSets = sets };
        RunResult r = new()
        {
            Run = "run/biome-1", Seed = 1, PlayerCount = 2, Outcome = RunOutcome.Lost, Ticks = 100, Characters = [Baseline, Baseline],
            Slots = [new SlotRecord("wave/warden-unit", "mini-boss", SlotResult.Cleared, -1, 100, [B(0, "strain:neural#2"), B(1, "strain:cryo#2")])],
        };
        ApplyResult a = ProfileRules.Apply(new ProfileData(), r, "2026-11-14", C);
        Assert.Equal(["challenge/steady-hand", "challenge/cold-storage"], a.Challenges.Where(c => c.Completed).Select(c => c.Id)); // registry order (G21)
        ChallengeOutcome steady = a.Challenges.First();
        Assert.Equal((0, "Sightline unlocked + Spotter Lens"), (steady.Slot, steady.Lines.Single()));
        string[] next = UnlockRules.Available(C, a.Profile);
        Assert.Contains(Sightline, next);
        Assert.Contains("mutation/spotter-lens", next);
        Assert.DoesNotContain(Triage, next);
        Assert.Equal("Best: Neural 2/2", a.Challenges.First().Text);
    }

    // ---------------------------------------------------------------- bots

    [Theory]
    [InlineData(Triage, 1)]
    [InlineData(Triage, 4)]
    [InlineData(Sightline, 1)]
    [InlineData(Sightline, 4)]
    public void BotRuns_WithEachCharacter_FinishClean(string character, int players)
    {
        var s = new RunSession(C, new WorldSetup
        {
            PlayerCount = players, Run = "run/biome-1", Seed = 11, PlayerCharacters = [.. Enumerable.Repeat(character, players)],
        });
        s.Console("god all on");
        for (int t = 0; t < 120 * SimConstants.TickRate && s.World.RunOutcome == RunOutcome.Running; t++)
        {
            BotBreak.Act(s);
            var cmds = new PlayerCommand[SimConstants.MaxPlayers];
            BotInput.Fill(s.World, cmds);
            s.Step(cmds);
        }
        Assert.True(s.World.Tick > 0);
    }
}

/// <summary>Compares (float, float) pairs to a precision.</summary>
internal sealed class FloatPair(int digits) : IEqualityComparer<(float, float)>
{
    public bool Equals((float, float) a, (float, float) b) => Math.Round(a.Item1 - b.Item1, digits) == 0 && Math.Round(a.Item2 - b.Item2, digits) == 0;
    public int GetHashCode((float, float) obj) => 0;
}
