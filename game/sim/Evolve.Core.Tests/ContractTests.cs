using System.Text.RegularExpressions;
using Evolve.Core.Content;
using Evolve.Core.Effects;
using Evolve.Core.Encounters;
using Evolve.Core.Simulation;

namespace Evolve.Core.Tests;

/// <summary>
/// M0 Issue 14: every registered plug-in passes its interface contract (ADR-0003 §5). A new plug-in must add a sample
/// parameter object below, or this test fails and says so.
/// </summary>
public class ContractTests
{
    private static readonly Dictionary<string, string> Samples = new()
    {
        ["verb/apply-status"] = "{\"status\":\"status/burn\",\"stacks\":2}",
        ["verb/area-damage"] = "{\"radius\":2.2,\"damage\":8,\"perLevel\":2,\"tags\":[\"family:melee\"]}",
        ["verb/spawn-zone"] = "{\"key\":\"mutation/x\",\"radius\":1.8,\"frames\":180,\"damage\":2,\"status\":\"status/chill\"}",
        ["verb/seek-hits"] = "{\"count\":3,\"radius\":6,\"share\":0.4,\"status\":\"status/chill\"}",
        ["verb/extra-shots"] = "{\"count\":2,\"spreadDegrees\":15,\"damage\":0.35}",
        ["verb/detonate-deployables"] = "{\"radius\":3}",
        ["verb/hatch-leeches"] = "{\"count\":2,\"leech\":{\"cap\":4}}",
        ["verb/grant-currency"] = "{\"fraction\":0.1,\"max\":15}",
        ["verb/heal"] = "{\"amount\":2}",
        ["verb/spawn-drone"] = "{\"kind\":\"deployable/small-drone\",\"count\":2,\"frames\":120}",
        ["verb/spread-status"] = "{\"status\":\"status/corrode\",\"count\":3,\"radius\":4}",
        ["verb/bounce-hit"] = "{\"range\":4,\"damageShare\":0.4}",
        ["verb/buff"] = "{\"stat\":\"stat/armor\",\"value\":3,\"frames\":180,\"maxStacks\":3,\"key\":\"mutation/x\"}",
        ["verb/play-cue"] = "{\"cue\":\"cue/sonic-chime\",\"value\":1}",
        ["verb/feature-add"] = "{\"feature\":\"feature/live-floor\",\"radius\":2,\"frames\":120}",
        ["verb/feature-set"] = "{\"handle\":\"rift\",\"op\":\"drop\"}",
        ["verb/spawn-enemy"] = "{\"enemy\":\"enemy/crawler\",\"count\":{\"byUp\":[1,2,3,3]},\"markerFrames\":45}",
        ["verb/set-channel"] = "{\"channel\":\"channel/vuln\",\"value\":0.25,\"frames\":60}",
        ["verb/test-resonate"] = "{\"status\":\"status/resonance\",\"stat\":\"stat/sonic-power\"}",
        ["objective/survive"] = "{\"seconds\":30}",
        ["objective/purge"] = "{\"quota\":[40,64,84,104]}",
        ["objective/hold"] = "{\"zones\":[[0,0]],\"chargeSeconds\":10}",
        ["objective/lockdown"] = "{\"sockets\":[[0,0],[2,0]],\"vents\":[2],\"ventHp\":100,\"ventEnemy\":\"enemy/crawler\"}",
        ["objective/ascend"] = """{ "enginesSolo": [[0, 0]], "engineFeature": "feature/lift-engine", "north": [[0, 11]], "east": [[17, 0]] }""",
        ["objective/escape"] = "{\"pad\":[10,0]}",
        ["objective/boss"] = "{\"boss\":\"enemy/brute\"}",
        ["objective/lockdown-ai"] = "{\"core\":\"enemy/brute\",\"terminal\":\"enemy/crawler\"}",
        ["objective/hunt"] = "{\"targets\":[1,1,2,2],\"targetHp\":500,\"targetPool\":[\"enemy/brute\"]}",
        ["objective/test-cull"] = "{\"kills\":5}",
        ["status-logic/freeze"] = "{\"threshold\":5,\"freezeSeconds\":1.5,\"resist\":{\"enemy:boss\":0}}",
        ["status-logic/chain"] = "{\"radius\":3,\"damageShare\":0.3}",
        ["behaviour/chase"] = "{\"speedScale\":1}",
        ["behaviour/lunge"] = "{\"windupTicks\":36,\"damage\":12,\"kind\":\"hit\"}",
        ["behaviour/fuse-burst"] = "{\"radius\":2.5,\"fuseTicks\":30,\"damage\":20,\"kind\":\"hit\"}",
        ["behaviour/lockdown-ai"] = "{\"deployEnemy\":\"enemy/crawler\"}",
        ["behaviour/warden-unit"] = "{\"deployEnemy\":\"enemy/crawler\"}",
        ["behaviour/sweep"] = "{\"windupTicks\":42,\"damage\":25,\"kind\":\"hit\"}",
        ["behaviour/keep-range"] = "{\"min\":5,\"max\":8}",
        ["behaviour/burst-fire"] = "{\"windupTicks\":30,\"damage\":6,\"kind\":\"hit\"}",
        ["behaviour/lob-pool"] = "{\"windupTicks\":30,\"flightTicks\":40,\"damage\":8,\"kind\":\"hit\",\"poolDamage\":4}",
        ["behaviour/leap-slam"] = "{\"windupTicks\":45,\"damage\":20,\"kind\":\"hit\"}",
        ["behaviour/snare"] = "{\"windupTicks\":36,\"damage\":6,\"kind\":\"hit\"}",
        ["behaviour/burrow"] = "{\"windupTicks\":42,\"damage\":14,\"kind\":\"hit\"}",
        ["behaviour/brood"] = "{\"enemyId\":\"enemy/crawler\"}",
        ["behaviour/heal-tether"] = "{\"sharePerSecond\":0.06}",
        ["behaviour/flank"] = "{\"ringRadius\":4.5}",
        ["behaviour/screen"] = """{ "standOff": 3 }""",
        ["behaviour/seek-objective"] = """{ "damage": 2 }""",
        ["behaviour/lift-drag"] = """{ "share": 0.15 }""",
        ["behaviour/rail"] = """{ "from": [-12, 11], "to": [12, 11] }""",
        ["behaviour/sit-on-spot"] = """{ "share": 0.25 }""",
        ["behaviour/split-on-death"] = "{\"enemyId\":\"enemy/crawler\"}",
        ["behaviour/hover-edge"] = "{\"inset\":2.5}",
        ["behaviour/sniper"] = "{\"damage\":25,\"kind\":\"hit\"}",
        ["behaviour/spread-fire"] = "{\"windupTicks\":30,\"damage\":5,\"kind\":\"hit\"}",
        ["behaviour/follow-allies"] = "{\"distance\":2.5}",
        ["behaviour/shield-projector"] = "{\"radius\":5}",
        ["delivery/projectile"] = "{\"pierce\":0}",
        ["delivery/beam"] = "{\"chargedPierce\":4}",
        ["delivery/lob"] = "{\"burstRadius\":2.2}",
        ["delivery/strike"] = "{\"targets\":1}",
        ["delivery/orbit"] = "{\"saws\":2}",
        ["delivery/cone"] = "{\"halfAngleDegrees\":20,\"poolRadius\":1}",
        ["delivery/aura"] = "{\"arcs\":3}",
        ["delivery/summon"] = "{\"orbitRadius\":1.8}",
        ["delivery/mine"] = "{\"cap\":4}",
        ["delivery/turret"] = "{\"arcs\":3}",
        ["delivery/leech"] = "{\"cap\":5}",
        ["delivery/trail"] = "{\"radius\":1.4}",
        ["mechanic/heat-gauge"] = "{\"heatPerWeaponSecond\":0.05,\"ventTicks\":42}",
        ["challenge/boss-kill-with-build"] = "{\"boss\":\"wave/a\",\"set\":\"test-a#2\"}",
        ["challenge/boss-kill-with-weapons"] = "{\"boss\":\"wave/a\",\"tag\":\"family:melee\"}",
        ["challenge/hold-currency"] = "{\"amount\":10}",
    };

    private static PluginRegistry All => AddonContent.Plugins();

    public static IEnumerable<object[]> VerbIds() => All.Verbs.Select(v => new object[] { v.Id });
    public static IEnumerable<object[]> ObjectiveIds() => All.Objectives.Select(o => new object[] { o.Id });
    public static IEnumerable<object[]> StatusLogicIds() => All.StatusLogics.Select(o => new object[] { o.Id });
    public static IEnumerable<object[]> BehaviourIds() => All.Behaviours.Select(o => new object[] { o.Id });
    public static IEnumerable<object[]> DeliveryIds() => All.Deliveries.Select(o => new object[] { o.Id });
    public static IEnumerable<object[]> MechanicIds() => All.Mechanics.Select(o => new object[] { o.Id });
    public static IEnumerable<object[]> ChallengeIds() => All.Challenges.Select(o => new object[] { o.Id });

    [Theory]
    [MemberData(nameof(ChallengeIds))]
    public void EveryChallenge_PassesTheContract(string id)
    {
        Assert.True(Samples.TryGetValue(id, out string? sample), $"add a sample parameter object for {id} to ContractTests.Samples");
        All.TryGetChallenge(id, out Profile.IChallengeLogic challenge);
        Assert.Empty(PluginContracts.CheckChallenge(challenge, sample!));
    }

    [Theory]
    [MemberData(nameof(MechanicIds))]
    public void EveryMechanic_PassesTheContract(string id)
    {
        Assert.True(Samples.TryGetValue(id, out string? sample), $"add a sample parameter object for {id} to ContractTests.Samples");
        All.TryGetMechanic(id, out Characters.ICharacterMechanic mechanic);
        Assert.Empty(PluginContracts.CheckMechanic(mechanic, sample!));
    }

    [Theory]
    [MemberData(nameof(DeliveryIds))]
    public void EveryDelivery_PassesTheContract(string id)
    {
        Assert.True(Samples.TryGetValue(id, out string? sample), $"add a sample parameter object for {id} to ContractTests.Samples");
        All.TryGetDelivery(id, out Weapons.IWeaponDelivery delivery);
        Assert.Empty(PluginContracts.CheckDelivery(delivery, sample!));
    }

    [Theory]
    [MemberData(nameof(BehaviourIds))]
    public void EveryBehaviour_PassesTheContract(string id)
    {
        Assert.True(Samples.TryGetValue(id, out string? sample), $"add a sample parameter object for {id} to ContractTests.Samples");
        All.TryGetBehaviour(id, out Enemies.IEnemyBehaviour behaviour);
        Assert.Empty(PluginContracts.CheckBehaviour(behaviour, sample!));
    }

    [Theory]
    [MemberData(nameof(StatusLogicIds))]
    public void EveryStatusLogic_PassesTheContract(string id)
    {
        Assert.True(Samples.TryGetValue(id, out string? sample), $"add a sample parameter object for {id} to ContractTests.Samples");
        All.TryGetStatusLogic(id, out IStatusLogic logic);
        Assert.Empty(PluginContracts.CheckStatusLogic(logic, sample!));
    }

    [Theory]
    [MemberData(nameof(VerbIds))]
    public void EveryVerb_PassesTheContract(string id)
    {
        Assert.True(Samples.TryGetValue(id, out string? sample), $"add a sample parameter object for {id} to ContractTests.Samples");
        All.TryGetVerb(id, out IEffectVerb verb);
        Assert.Empty(PluginContracts.CheckVerb(verb, sample!, AddonContent.Set));
    }

    [Theory]
    [MemberData(nameof(ObjectiveIds))]
    public void EveryObjective_PassesTheContract(string id)
    {
        Assert.True(Samples.TryGetValue(id, out string? sample), $"add a sample parameter object for {id} to ContractTests.Samples");
        All.TryGetObjective(id, out IObjectiveType objective);
        Assert.Empty(PluginContracts.CheckObjective(objective, sample!));
    }

    // ---- plug-ins that break the contract must fail it

    private sealed record LooseParams
    {
        public int Amount { get; init; }
    }

    private sealed class StatefulVerb : EffectVerb<LooseParams>
    {
        private static int s_calls;
        private int _calls;
        public override string Id => "verb/BadName";
        protected override void Execute(LooseParams p, IEffectContext ctx)
        {
            s_calls++;
            _calls++;
            ctx.Raise("trigger:on-hit", ctx.Event.Target, _calls + s_calls); // different every call
        }
    }

    private sealed class ThrowsWithoutTarget : EffectVerb<LooseParams>
    {
        public override string Id => "verb/fragile";
        protected override void Execute(LooseParams p, IEffectContext ctx)
        {
            if (ctx.Event.Target < 0) throw new InvalidOperationException("no target");
        }
    }

    private sealed class ImpureObjective : ObjectiveType<LooseParams>
    {
        private int _evaluations;
        public override string Id => "objective/impure";
        protected override ObjectiveResult Evaluate(LooseParams p, in ObjectiveContext ctx) =>
            new(ObjectiveStatus.Running, (++_evaluations).ToString());
    }

    [Fact]
    public void BrokenVerb_FailsTheContract()
    {
        IReadOnlyList<string> problems = PluginContracts.CheckVerb(new StatefulVerb(), "{\"amount\":1}");
        Assert.Contains(problems, p => p.Contains("must look like verb/"));
        Assert.Contains(problems, p => p.Contains("mutable static state"));
        Assert.Contains(problems, p => p.Contains("mutable instance state"));
        Assert.Contains(problems, p => p.Contains("not deterministic"));

        Assert.Contains(PluginContracts.CheckVerb(new ThrowsWithoutTarget(), "{}"), p => p.Contains("no target"));
    }

    [Fact]
    public void BrokenObjective_FailsTheContract()
    {
        IReadOnlyList<string> problems = PluginContracts.CheckObjective(new ImpureObjective(), "{}");
        Assert.Contains(problems, p => p.Contains("not pure"));
        Assert.Contains(problems, p => p.Contains("mutable instance state"));
    }

    // ---- statuses are data; every one must follow the status rules (interactions.md §4.1)

    public static IEnumerable<object[]> StatusIds() => AddonContent.Set.Statuses.Select(s => new object[] { s.Id });

    [Theory]
    [MemberData(nameof(StatusIds))]
    public void EveryStatus_RefreshesStacksCapsTicksAndExpires(string id)
    {
        ContentSet c = AddonContent.Set;
        StatusDef def = c.Statuses[c.StatusIndex(id)];
        var w = new World(c, new WorldSetup { PlayerCount = 1, PlayerWeapons = ["weapon/security-smg"], Enemies = [new EnemySpawn("enemy/crawler", 20f, 0f)] });
        int enemy = w.Enemies[0].Id;
        var idle = new PlayerCommand[SimConstants.MaxPlayers];
        int duration = (int)MathF.Round(def.DurationSeconds * SimConstants.TickRate);

        w.ApplyStatus(enemy, id, owner: 0);
        int ticks = 0;
        for (int t = 0; t < SimConstants.TickRate; t++)
        {
            w.Step(idle);
            ticks += w.Events.Count(e => e.Type == SimEventType.StatusTick);
        }
        if (def.DamagePerSecond > 0f) Assert.Equal(Math.Min(def.TicksPerSecond, def.TicksPerSecond * duration / SimConstants.TickRate), ticks);

        w.ApplyStatus(enemy, id, owner: 0, stacks: def.MaxStacks + 3);
        if (def.Logic == null) Assert.Equal(def.MaxStacks, w.StatusStacks(enemy, id));
        else Assert.InRange(w.StatusStacks(enemy, id), 0, def.MaxStacks); // a logic may consume stacks (freeze)
        Assert.Equal(duration, w.FindEnemy(enemy)?.Status(c.StatusIndex(id))?.RemainingTicks ?? duration);

        for (int t = 0; t < duration + 1; t++) w.Step(idle);
        Assert.Equal(0, w.StatusStacks(enemy, id));
    }
}

/// <summary>
/// M0 Issue 14 lint: no hardcoded lists of registry values in sim or client code (PRD Extensibility rules). Tag values
/// the engine implements rules for live only in <see cref="EngineTags"/>.
/// </summary>
public class RegistryLintTests
{
    private static readonly Regex RegistryLiteral = new(
        // Plug-in IDs (verb/, objective/, behaviour/) are owned by code, so they aren't listed here.
        "\"((stat|status|element|reaction|wave-type|branch-reward|wave-modifier|difficulty|cue)/[a-z0-9-]+|" +
        "(mode|family|delivery|element|effect|mutation|slot|strain|tier|enemy|trigger):[a-z0-9-]+)\"");

    private static readonly Regex RegistryEnum = new(
        @"\benum\s+(Stat|Stats|Element|Elements|Tag|Tags|Reaction|Reactions|WaveType|Status|Statuses|BranchReward|Difficulty|Strain|Family|Delivery|Trigger)(Type|Kind|Id)?\b");

    private static IEnumerable<string> SourceFiles()
    {
        string game = Path.GetFullPath(Path.Combine(TestContent.ContentRoot, ".."));
        foreach (string dir in new[] { Path.Combine(game, "sim", "Evolve.Core"), Path.Combine(game, "client", "src") })
            foreach (string file in Directory.GetFiles(dir, "*.cs", SearchOption.AllDirectories))
                if (!file.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}") && !file.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}"))
                    yield return file;
    }

    [Fact]
    public void NoRegistryValuesHardcodedInCode()
    {
        var hits = new List<string>();
        foreach (string file in SourceFiles())
        {
            bool allowed = Path.GetFileName(file) is "EngineTags.cs" or "ContentMigrations.cs"; // migrations name the old format's IDs
            string[] lines = File.ReadAllLines(file);
            for (int i = 0; i < lines.Length; i++)
            {
                string code = StripComment(lines[i]);
                if (!allowed && RegistryLiteral.IsMatch(code)) hits.Add($"{Path.GetFileName(file)}:{i + 1}: {lines[i].Trim()}");
                if (RegistryEnum.IsMatch(code)) hits.Add($"{Path.GetFileName(file)}:{i + 1}: registry enum: {lines[i].Trim()}");
            }
        }
        Assert.True(hits.Count == 0, "registry values must come from data (or EngineTags for engine rules):\n" + string.Join("\n", hits));
    }

    [Fact]
    public void LintCatchesAStatEnum_AndAnElementLiteral()
    {
        Assert.Matches(RegistryEnum, "public enum Element { Thermal, Cryo }");
        Assert.Matches(RegistryLiteral, "if (tag == \"element:thermal\")");
        Assert.Matches(RegistryLiteral, "Get(\"stat/damage\")");
        Assert.Matches(RegistryLiteral, "CueIndex(\"cue/boss-phase\")"); // N1 Issue 5: engine cues live in EngineCues
        Assert.DoesNotMatch(RegistryLiteral, "tag.StartsWith(\"family:\")");
    }

    private static string StripComment(string line)
    {
        string t = line.TrimStart();
        if (t.StartsWith("//", StringComparison.Ordinal)) return "";
        int i = line.IndexOf(" // ", StringComparison.Ordinal);
        return i >= 0 ? line[..i] : line;
    }
}
