using Evolve.Core.Content;
using Evolve.Core.Effects;
using Evolve.Core.Simulation;

namespace Evolve.Core.Tests;

/// <summary>M0 Issue 8: deferred event queue, data-driven verbs, statuses, kill credit for DoT.</summary>
public class EffectsTests
{
    private static readonly PlayerCommand[] Idle = new PlayerCommand[SimConstants.MaxPlayers];

    private static EffectEvent Root(float amount = 0f) =>
        new("trigger:on-hit", 0, 0, -1, -1, 0f, 0f, amount, 1f);

    private static World MakeWorld(int players = 1, string weapon = "weapon/flare-pistol", params EnemySpawn[] enemies) =>
        new(TestContent.Base, new WorldSetup
        {
            PlayerCount = players,
            PlayerWeapons = Enumerable.Repeat(weapon, players).ToArray(),
            Enemies = enemies,
        });

    private static void Run(World w, int ticks, List<SimEvent>? events = null)
    {
        for (int i = 0; i < ticks; i++)
        {
            w.Step(Idle);
            events?.AddRange(w.Events);
        }
    }

    // ---------------------------------------------------------------- the queue

    [Fact]
    public void Chain_StopsAtDepthThree()
    {
        var queue = new EffectQueue();
        var depths = new List<int>();
        queue.RaiseRoot(Root());
        queue.Process(ev =>
        {
            depths.Add(ev.Depth);
            queue.RaiseFollowUp(ev, ev); // every event tries to cause another
        });

        Assert.Equal([0, 1, 2, 3], depths); // depth 3 resolves but queues nothing
        Assert.Equal(1, queue.DroppedByDepth);
        Assert.Equal(0, queue.Pending);
    }

    [Fact]
    public void OverBudget_CarriesOverInOrder_NothingLost()
    {
        var queue = new EffectQueue(budgetPerTick: 100);
        for (int i = 0; i < 250; i++) queue.RaiseRoot(Root(i));
        var seen = new List<float>();

        Assert.Equal(100, queue.Process(ev => seen.Add(ev.Amount)));
        Assert.Equal(150, queue.CarriedOver);
        Assert.Equal(100, queue.Process(ev => seen.Add(ev.Amount)));
        Assert.Equal(50, queue.Process(ev => seen.Add(ev.Amount)));
        Assert.Equal(0, queue.Pending);
        Assert.Equal(Enumerable.Range(0, 250).Select(i => (float)i), seen);
    }

    [Fact]
    public void FollowUpsRaisedWhileProcessing_ShareTheBudget()
    {
        var queue = new EffectQueue(budgetPerTick: 3);
        queue.RaiseRoot(Root());
        queue.RaiseRoot(Root());
        int handled = queue.Process(ev => queue.RaiseFollowUp(ev, ev));
        Assert.Equal(3, handled);
        Assert.True(queue.Pending > 0);
    }

    // ---------------------------------------------------------------- burn from data

    [Fact]
    public void FlarePistol_SetsEnemiesBurning_FromData()
    {
        World w = MakeWorld(enemies: new EnemySpawn("enemy/crawler", 4f, 0f));
        w.ProcLog.Enabled = true;
        int burn = w.Content.StatusIndex("status/burn");
        Assert.True(burn >= 0);

        bool burning = false;
        for (int t = 0; t < 120 && !burning; t++)
        {
            w.Step(Idle);
            foreach (EnemyState e in w.Enemies) burning |= e.StatusStacks(burn) > 0;
        }
        Assert.True(burning);
        Assert.Contains(w.ProcLog.Entries, e => e.Text.Contains("weapon/flare-pistol") && e.Text.Contains("on-hit"));
        Assert.Contains(w.ProcLog.Entries, e => e.Text.Contains("P1 applies status/burn"));
    }

    [Fact]
    public void Reapplying_RefreshesAndStacks_UpToTheCap()
    {
        World w = MakeWorld(enemies: new EnemySpawn("enemy/crawler", 20f, 0f)); // out of range
        int id = w.Enemies[0].Id;
        int burn = w.Content.StatusIndex("status/burn");
        int duration = (int)(w.Content.Statuses[burn].DurationSeconds * SimConstants.TickRate);

        w.ApplyStatus(id, "status/burn", owner: 0);
        Assert.Equal(1, w.StatusStacks(id, "status/burn"));
        Run(w, 60);
        Assert.Equal(duration - 60, w.FindEnemy(id)!.Value.Status(burn)!.RemainingTicks);

        w.ApplyStatus(id, "status/burn", owner: 0);
        Assert.Equal(2, w.StatusStacks(id, "status/burn"));
        Assert.Equal(duration, w.FindEnemy(id)!.Value.Status(burn)!.RemainingTicks);

        w.ApplyStatus(id, "status/burn", owner: 0, stacks: 10);
        Assert.Equal(w.Content.Statuses[burn].MaxStacks, w.StatusStacks(id, "status/burn"));
    }

    [Fact]
    public void Burn_TicksItsDamage_AndExpires()
    {
        World w = MakeWorld(enemies: new EnemySpawn("enemy/crawler", 20f, 0f));
        int id = w.Enemies[0].Id;
        float hp = w.Enemies[0].Hp;
        StatusDef burn = w.Content.Statuses[w.Content.StatusIndex("status/burn")];

        w.ApplyStatus(id, "status/burn", owner: 0);
        var events = new List<SimEvent>();
        Run(w, 60, events);
        Assert.Equal(hp - burn.DamagePerSecond, w.FindEnemy(id)!.Value.Hp, 2);
        Assert.Equal(burn.TicksPerSecond, events.Count(e => e.Type == SimEventType.StatusTick));

        Run(w, (int)(burn.DurationSeconds * SimConstants.TickRate));
        Assert.Equal(0, w.StatusStacks(id, "status/burn"));
    }

    [Fact]
    public void BurnKill_CreditsTheApplier_EvenWhenOut()
    {
        World w = MakeWorld(players: 2, enemies: new EnemySpawn("enemy/crawler", 20f, 0f));
        int id = w.Enemies[0].Id;
        w.ApplyStatus(id, "status/burn", owner: 0, stacks: 5);
        w.SetPlayerOut(0, true);

        var events = new List<SimEvent>();
        Run(w, 180, events);
        SimEvent kill = Assert.Single(events, e => e.Type == SimEventType.Kill);
        Assert.Equal(0, kill.Owner);
        Assert.Equal(id, kill.EntityId);
    }

    [Fact]
    public void BurnKill_CreditsWhoeverDealtMost_TiesGoToNewestStack()
    {
        World most = MakeWorld(players: 2, enemies: new EnemySpawn("enemy/crawler", 20f, 0f));
        int a = most.Enemies[0].Id;
        most.ApplyStatus(a, "status/burn", owner: 1, stacks: 1);
        most.ApplyStatus(a, "status/burn", owner: 0, stacks: 3);
        var events = new List<SimEvent>();
        Run(most, 180, events);
        Assert.Equal(0, events.Single(e => e.Type == SimEventType.Kill).Owner);

        World tie = MakeWorld(players: 2, enemies: new EnemySpawn("enemy/crawler", 20f, 0f));
        int b = tie.Enemies[0].Id;
        tie.ApplyStatus(b, "status/burn", owner: 0, stacks: 2);
        tie.ApplyStatus(b, "status/burn", owner: 1, stacks: 2); // newer
        events.Clear();
        Run(tie, 180, events);
        Assert.Equal(1, events.Single(e => e.Type == SimEventType.Kill).Owner);
    }

    [Fact]
    public void BurnLog_ShowsWhoAppliedAndWhoGotCredit()
    {
        World w = MakeWorld(enemies: new EnemySpawn("enemy/crawler", 20f, 0f));
        w.ProcLog.Enabled = true;
        w.ApplyStatus(w.Enemies[0].Id, "status/burn", owner: 0, stacks: 5);
        Run(w, 120);
        Assert.Contains(w.ProcLog.Entries, e => e.Text.Contains("status/burn tick kills") && e.Text.Contains("credit P1"));
    }

    [Fact]
    public void WorldsWithEffects_StayDeterministic()
    {
        ulong RunOnce()
        {
            World w = MakeWorld(players: 2, enemies: [.. DemoScenesRing()]);
            Run(w, 300);
            return w.ComputeHash();
        }
        Assert.Equal(RunOnce(), RunOnce());
    }

    private static IEnumerable<EnemySpawn> DemoScenesRing() =>
        Enumerable.Range(0, 12).Select(i => new EnemySpawn("enemy/crawler", 6f * MathF.Cos(i * MathF.Tau / 12), 6f * MathF.Sin(i * MathF.Tau / 12)));

    // ---------------------------------------------------------------- validation and plug-ins

    private static LoadResult LoadWithEffect(string effectJson, PluginRegistry? plugins = null)
    {
        using var temp = new TempContent();
        temp.Pack("base", new()
        {
            ["registries/statuses.json"] = File.ReadAllText(Path.Combine(TestContent.ContentRoot, "base", "registries", "statuses.json")),
            ["weapons/w.json"] = TempContent.Weapon("w", extra: $",\"effects\":[{effectJson}]"),
        });
        return ContentLoader.Load(temp.Root, plugins);
    }

    [Theory]
    [InlineData("{\"on\":\"trigger:on-hit\",\"do\":[{\"verb\":\"verb/nope\"}]}", "unknown verb")]
    [InlineData("{\"on\":\"trigger:on-hit\",\"do\":[{\"verb\":\"verb/apply-status\",\"status\":\"status/frostbite\"}]}", "unknown status")]
    [InlineData("{\"on\":\"trigger:on-hit\",\"do\":[{\"verb\":\"verb/apply-status\",\"status\":\"status/burn\",\"stack\":1}]}", "stack")]
    [InlineData("{\"on\":\"trigger:on-hit\",\"do\":[{\"verb\":\"verb/apply-status\"}]}", "status")]
    [InlineData("{\"on\":\"on-hit\",\"do\":[]}", "trigger")]
    [InlineData("{\"on\":\"trigger:on-hit\",\"if\":{\"chance\":2},\"do\":[]}", "chance")]
    public void BadEffects_AreReported(string effect, string expected)
    {
        LoadResult r = LoadWithEffect(effect);
        Assert.False(r.Ok);
        Assert.Contains(r.Report.Errors, e => e.File == "base/weapons/w.json" && (e.Field + " " + e.Message).Contains(expected));
    }

    [Fact]
    public void GoodEffect_Loads()
    {
        LoadResult r = LoadWithEffect("{\"on\":\"trigger:on-hit\",\"if\":{\"chance\":0.5},\"do\":[{\"verb\":\"verb/apply-status\",\"status\":\"status/burn\",\"stacks\":2}]}");
        Assert.True(r.Ok, r.Report.ToString());
        Assert.Single(r.Content!.WeaponEffects(0));
    }

    private sealed record CountParams
    {
        public int Times { get; init; } = 1;
    }

    /// <summary>A verb from outside the core: the queue and world run it with no code that knows about it.</summary>
    private sealed class CountVerb : EffectVerb<CountParams>
    {
        public static int Calls;
        public override string Id => "verb/test-count";
        protected override void Validate(CountParams p, ParamValidation v)
        {
            if (p.Times < 1) v.Error("times", "must be >= 1");
        }
        protected override void Execute(CountParams p, IEffectContext ctx) => Interlocked.Add(ref Calls, p.Times);
    }

    private sealed class TestModule : IPluginModule
    {
        public void Register(PluginRegistry registry) => registry.AddVerb(new CountVerb());
    }

    [Fact]
    public void PluginVerb_RegisteredById_RunsFromData()
    {
        const string effect = "{\"on\":\"trigger:on-kill\",\"do\":[{\"verb\":\"verb/test-count\",\"times\":3}]}";
        Assert.False(LoadWithEffect(effect).Ok); // the core alone doesn't know the verb

        using var temp = new TempContent();
        temp.Pack("base", new()
        {
            ["weapons/w.json"] = TempContent.Weapon("w", damage: 100, extra: $",\"effects\":[{effect}]"),
            ["enemies/e.json"] = TempContent.Enemy("e"),
        });
        LoadResult r = ContentLoader.Load(temp.Root, PluginRegistry.CreateDefault().Add(new TestModule()));
        Assert.True(r.Ok, r.Report.ToString());

        var w = new World(r.Content!, new WorldSetup { PlayerCount = 1, PlayerWeapons = ["weapon/w"], Enemies = [new EnemySpawn("enemy/e", 3f, 0f)] });
        int before = CountVerb.Calls;
        Run(w, 60);
        Assert.Equal(3, CountVerb.Calls - before); // one kill → on-kill → 3
    }

    [Fact]
    public void DuplicateVerbId_IsRejected()
    {
        var registry = PluginRegistry.CreateDefault();
        Assert.Throws<ArgumentException>(() => registry.Add(new CorePlugins()));
    }
}
