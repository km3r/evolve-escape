using Evolve.Core.Bots;
using Evolve.Core.Content;
using Evolve.Core.Effects;
using Evolve.Core.Encounters;
using Evolve.Core.Encounters.Patterns;
using Evolve.Core.Profile;
using Evolve.Core.Runs;
using Evolve.Core.Simulation;

namespace Evolve.Core.Tests;

// ---------------------------------------------------------------- the add-on's plug-ins (they live outside the core)

public sealed record ResonateParams
{
    public required string Status { get; init; }
    public required string Stat { get; init; }
    public float PerPoint { get; init; } = 1f;
}

/// <summary><c>verb/test-resonate</c>: applies 1 + floor(owner's stat × perPoint) stacks, so the new stat is visible in play.</summary>
public sealed class ResonateVerb : EffectVerb<ResonateParams>
{
    public override string Id => "verb/test-resonate";

    protected override void Validate(ResonateParams p, ParamValidation v)
    {
        if (!v.HasStatus(p.Status)) v.Error("status", $"unknown status '{p.Status}'");
        if (!v.HasStat(p.Stat)) v.Error("stat", $"unknown stat '{p.Stat}'");
        if (p.PerPoint < 0f) v.Error("perPoint", "must be >= 0");
    }

    protected override void Execute(ResonateParams p, IEffectContext ctx)
    {
        EffectEvent ev = ctx.Event;
        if (ev.Target < 0 || ev.Source < 0) return;
        int stacks = 1 + (int)MathF.Floor(ctx.PlayerStat(ev.Source, p.Stat) * p.PerPoint);
        ctx.ApplyStatus(ev.Target, p.Status, ev.Source, ev.Weapon, stacks);
    }
}

public sealed record CullParams
{
    public required int Kills { get; init; }
}

/// <summary><c>objective/test-cull</c>: kill N enemies.</summary>
public sealed class CullObjective : ObjectiveType<CullParams>
{
    public override string Id => "objective/test-cull";

    protected override void Validate(CullParams p, ParamValidation v)
    {
        if (p.Kills < 1) v.Error("kills", "must be >= 1");
    }

    protected override ObjectiveResult Evaluate(CullParams p, in ObjectiveContext ctx) =>
        ctx.Kills >= p.Kills ? new(ObjectiveStatus.Success, "Culled")
        : new(ObjectiveStatus.Running, $"CULL  {ctx.Kills}/{p.Kills}");
}

public sealed record TestPulseParams
{
    public float Radius { get; init; } = 3f;
    public Adaptive WindupFrames { get; init; } = 30f;
    public Adaptive Pulses { get; init; } = 1f;
    public float Damage { get; init; } = 5f;
}

/// <summary>
/// <c>piece/test-pulse</c> (N1 Issue 8, ADR-0004 §3 add-on fixture): a boss piece from outside the core: <c>pulses</c> circle
/// slams around the body, one after another, each hitting once at impact. Outcome <c>done</c>.
/// </summary>
public sealed class TestPulsePiece : PatternPiece<TestPulseParams>
{
    public override string Id => "piece/test-pulse";
    public override IReadOnlyList<string> Outcomes { get; } = ["done"];

    protected override void Validate(TestPulseParams p, ParamValidation v)
    {
        if (!(p.Radius > 0f)) v.Error("radius", "must be > 0");
        foreach (float n in p.Pulses.All) if (n < 1) v.Error("pulses", "must be >= 1");
    }

    protected override IEnumerable<int> WindupTicks(TestPulseParams p) => Ints(p.WindupFrames);

    protected override void Start(TestPulseParams p, ref PieceState s, IPatternContext ctx)
    {
        s.Count = (int)ctx.Resolve(p.Pulses);
        s.Tel0 = ctx.BeginTelegraph(Simulation.TelegraphShape.Circle, 1f, 0f, p.Radius, 0f, (int)ctx.Resolve(p.WindupFrames));
    }

    protected override PieceResult Tick(TestPulseParams p, ref PieceState s, IPatternContext ctx)
    {
        ctx.Hold();
        if (!ctx.TelegraphReady(s.Tel0)) return PieceResult.Running;
        ctx.HitPlayersInTelegraph(s.Tel0, p.Damage, DamageKind.Hit);
        ctx.EndTelegraph(s.Tel0);
        s.Tel0 = -1;
        if (--s.Count <= 0) return PieceResult.Finish("done");
        s.Tel0 = ctx.BeginTelegraph(Simulation.TelegraphShape.Circle, 1f, 0f, p.Radius, 0f, (int)ctx.Resolve(p.WindupFrames));
        return PieceResult.Running;
    }
}

public sealed class SonicAddonPlugins : IPluginModule
{
    public void Register(PluginRegistry registry)
    {
        registry.AddVerb(new ResonateVerb());
        registry.AddObjective(new CullObjective());
        registry.AddPiece(new TestPulsePiece()); // N1 Issue 8: a boss piece from the add-on's own module
    }
}

/// <summary>Base content plus the add-on fixture, in a temp content folder.</summary>
internal static class AddonContent
{
    public static string FixtureDir => Path.Combine(TestContent.ContentRoot, "..", "sim", "Evolve.Core.Tests", "Fixtures", "addon-sonic");

    public static PluginRegistry Plugins() => PluginRegistry.CreateDefault().Add(new SonicAddonPlugins());

    private static readonly Lazy<ContentSet> Loaded = new(() =>
    {
        string root = Path.Combine(Path.GetTempPath(), "evolve-tests", "addon-" + Guid.NewGuid().ToString("N"));
        Copy(Path.Combine(TestContent.ContentRoot, "base"), Path.Combine(root, "base"));
        Copy(FixtureDir, Path.Combine(root, "addon-sonic"));
        File.WriteAllText(Path.Combine(root, "manifest.json"), "{\"format\":1,\"packs\":[\"base\",\"addon-sonic\"]}");
        LoadResult r = ContentLoader.Load(root, Plugins());
        if (!r.Ok) throw new InvalidOperationException("base + add-on failed to load:\n" + r.Report);
        return r.Content!;
    });

    public static ContentSet Set => Loaded.Value;

    private static void Copy(string from, string to)
    {
        foreach (string dir in Directory.GetDirectories(from, "*", SearchOption.AllDirectories))
            Directory.CreateDirectory(Path.Combine(to, Path.GetRelativePath(from, dir)));
        Directory.CreateDirectory(to);
        foreach (string file in Directory.GetFiles(from, "*", SearchOption.AllDirectories))
            File.Copy(file, Path.Combine(to, Path.GetRelativePath(from, file)), overwrite: true);
    }
}

/// <summary>M0 Issue 14: an add-on adds a stat, tag, element, verb, enemy and wave type with no core code edits.</summary>
public class AddonTests
{
    [Fact]
    public void Addon_LoadsWithBase()
    {
        ContentSet c = AddonContent.Set;
        Assert.True(c.Tags.Contains("element:sonic"));
        Assert.True(c.Stats.Contains("stat/sonic-power"));
        Assert.Equal("status/resonance", c.ElementForTag("element:sonic")!.Status);
        Assert.True(c.HasEnemy("enemy/echo-mite"));
        Assert.Contains(c.WaveTypes, t => t.Id == "wave-type/cull");
        Assert.True(c.HasWave("wave/sonic-cull"));
    }

    [Fact]
    public void Addon_NeedsItsPlugins()
    {
        string root = Path.Combine(Path.GetTempPath(), "evolve-tests", "addon-noplug-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        foreach (string pack in new[] { "base", "addon-sonic" })
        {
            string from = pack == "base" ? Path.Combine(TestContent.ContentRoot, "base") : AddonContent.FixtureDir;
            foreach (string file in Directory.GetFiles(from, "*", SearchOption.AllDirectories))
            {
                string dest = Path.Combine(root, pack, Path.GetRelativePath(from, file));
                Directory.CreateDirectory(Path.GetDirectoryName(dest)!);
                File.Copy(file, dest);
            }
        }
        File.WriteAllText(Path.Combine(root, "manifest.json"), "{\"format\":1,\"packs\":[\"base\",\"addon-sonic\"]}");
        LoadResult r = ContentLoader.Load(root); // core plug-ins only
        Assert.False(r.Ok);
        Assert.Contains(r.Report.Errors, e => e.Message.Contains("verb/test-resonate"));
        Assert.Contains(r.Report.Errors, e => e.Message.Contains("objective/test-cull"));
        Assert.Contains(r.Report.Errors, e => e.Message.Contains("piece/test-pulse"));
    }

    [Fact]
    public void BotsPlayTheAddonWave_AndEveryNewPieceHasAVisibleEffect()
    {
        ContentSet c = AddonContent.Set;
        var options = new BotRunOptions
        {
            Players = 1,
            Wave = "wave/sonic-cull",
            Weapons = ["weapon/sonic-emitter"],
            Items = [["item/sonic-amp"]],
            BudgetMsPerTick = TestBudget.Ms,
        };
        var w = new World(c, BotRunner.SetupFor(c, options, 3));
        int resonance = c.StatusIndex("status/resonance");
        var commands = new PlayerCommand[SimConstants.MaxPlayers];
        int firstStacks = 0, mitesKilled = 0, resonanceTicks = 0;
        while (w.Wave!.Value.Status == ObjectiveStatus.Running && w.Tick < 130 * SimConstants.TickRate)
        {
            BotInput.Fill(w, commands);
            w.Step(commands);
            foreach (EnemyState e in w.Enemies)
                if (firstStacks == 0 && e.StatusStacks(resonance) > 0) firstStacks = e.StatusStacks(resonance);
            foreach (SimEvent ev in w.Events)
            {
                if (ev.Type == SimEventType.Kill) mitesKilled++;
                if (ev.Type == SimEventType.StatusTick && ev.Amount > 0f) resonanceTicks++;
            }
        }

        Assert.Equal(ObjectiveStatus.Success, w.Wave!.Value.Status);          // new wave type + objective plug-in
        Assert.True(mitesKilled >= 30);                                         // new enemy spawned and fought
        Assert.Equal(4, firstStacks); // new element's status on hit (1, interactions.md §4.3) + new verb: 1 + sonic power 2 (new stat via the item)
        Assert.True(resonanceTicks > 0);                                        // new element's status deals damage
        Assert.Equal(2f, w.PlayerStat(0, c.Stats.Get("stat/sonic-power")).Value);

        Assert.Equal(0, BotRunner.Run(c, options with { Seeds = 3 }).ExitCode);
    }

    // ---------------------------------------------------------------- a data-only boss (N1 Issue 8, ADR-0004 §3; spike row 7)

    [Theory]
    [InlineData(1)]
    [InlineData(3)]
    public void Addon_ADataOnlyBoss_WithItsOwnPiece_PlaysInABotWave(int players)
    {
        ContentSet c = AddonContent.Set;
        Assert.NotNull(c.EnemyPattern(c.EnemyIndex("enemy/echo-warden")));
        var options = new BotRunOptions { Players = players, Wave = "wave/sonic-boss", God = true, BudgetMsPerTick = TestBudget.Ms };
        var w = new World(c, BotRunner.SetupFor(c, options, 7));
        for (int p = 0; p < players; p++) w.SetGodMode(p, true);
        var commands = new PlayerCommand[SimConstants.MaxPlayers];
        int pulses = 0, sweeps = 0, slams = 0, phases = 0, mites = 0, chimes = 0;
        var seen = new HashSet<int>();
        int boss = -1, mite = c.EnemyIndex("enemy/echo-mite"), chime = c.CueIndex("cue/sonic-chime");
        while (w.Wave!.Value.Status == ObjectiveStatus.Running && w.Tick < 150 * SimConstants.TickRate)
        {
            BotInput.Fill(w, commands);
            w.Step(commands);
            boss = w.BossBar?.EnemyId ?? boss;
            if (w.Tick < 45) mites = Math.Max(mites, w.SpawnMarkers.ToArray().Count(m => m.Enemy == mite));
            foreach (TelegraphState t in w.Telegraphs)
            {
                if (t.EnemyId != boss || !seen.Add(t.Id)) continue;
                if (t.Shape == TelegraphShape.Circle) pulses++;
                if (t.Shape == TelegraphShape.Arc) sweeps++;
                if (t.Shape == TelegraphShape.Line && t.Width > 1f) slams++;
            }
            foreach (SimEvent e in w.Events)
            {
                if (e.Type == SimEventType.Cue && e.Flags == c.CueIndex("cue/boss-phase")) phases++;
                if (e.Type == SimEventType.Cue && e.Flags == chime && e.Owner < 0) chimes++;
            }
        }
        Assert.Equal(ObjectiveStatus.Success, w.Wave!.Value.Status); // the boss died: the wave was won
        Assert.True(pulses > 0, "the add-on's own piece ran");
        Assert.True(slams > 0, "a core telegraph step ran");
        Assert.Equal(1, phases);
        Assert.Equal(players switch { 1 => 2, 2 => 3, _ => 4 }, mites); // onEnter verb/spawn-enemy, byUp
        Assert.True(chimes > 0, "the piece's on.done branch ran its verbs");
        _ = sweeps; // phase 2's sweep needs a player within 8 u; not every seed gets one
    }

    // ---------------------------------------------------------------- deployable kinds (N1 Issue 7)

    [Fact]
    public void Addon_AddsADeployableKind_FromDataOnly()
    {
        ContentSet c = AddonContent.Set;
        int kind = c.DeployableIndex("deployable/echo-beacon");
        Assert.True(kind >= 3, "add-on kinds come after the base kinds (lob, mine, drone keep their order)");
        Assert.Equal(["deployable/lob", "deployable/mine", "deployable/drone"], c.DeployableKinds.Take(3).Select(k => k.Def.Id));
        DeployableKind k = c.DeployableKinds[kind];
        Assert.Equal("deploy/mine", k.Behaviour.Id);    // an existing behaviour plug-in…
        Assert.Equal("beacon", k.Def.Presentation);      // …its own renderer key…
        Assert.Equal(2 * SimConstants.TickRate, k.LifetimeTicks); // …and its own lifetime

        var w = new World(c, new WorldSetup { PlayerCount = 1, PlayerWeapons = ["weapon/echo-beacon-layer"], Enemies = [new EnemySpawn("enemy/sentry", 6f, 0f)] });
        w.SetGodMode(0, true);
        var commands = new PlayerCommand[SimConstants.MaxPlayers];
        for (int t = 0; t < 120 && w.DeployablesOf("deployable/echo-beacon").Length == 0; t++) w.Step(commands);
        ReadOnlySpan<DeployableState> beacons = w.DeployablesOf("deployable/echo-beacon");
        Assert.Equal(1, beacons.Length);
        Assert.Equal(0, w.DeployablesOf("deployable/mine").Length); // the weapon's kind, not the base mine
        DeployableState first = beacons[0];
        Assert.Equal(kind, first.Kind);
        Assert.InRange(first.Life, 1, k.LifetimeTicks);

        // Out of the static sentry's reach it never triggers: it expires after its lifetime, with no burst.
        int id = first.Id, hits = 0;
        for (int t = 0; t < k.LifetimeTicks + 2; t++)
        {
            w.Step(commands);
            hits += w.Events.Count(e => e.Type == SimEventType.Attack && e.Amount < 0f); // burst rings
        }
        Assert.DoesNotContain(id, w.DeployablesOf("deployable/echo-beacon").ToArray().Select(b => b.Id));
        Assert.Equal(0, hits);
        Assert.InRange(w.DeployablesOf("deployable/echo-beacon").Length, 1, 3); // newer ones, capped per copy
    }

    [Fact]
    public void DeliveryKind_MustRunOnTheDeliverysBehaviour()
    {
        string root = Path.Combine(Path.GetTempPath(), "evolve-tests", "addon-badkind-" + Guid.NewGuid().ToString("N"));
        foreach (string pack in new[] { "base", "addon-sonic" })
        {
            string from = pack == "base" ? Path.Combine(TestContent.ContentRoot, "base") : AddonContent.FixtureDir;
            foreach (string file in Directory.GetFiles(from, "*", SearchOption.AllDirectories))
            {
                string dest = Path.Combine(root, pack, Path.GetRelativePath(from, file));
                Directory.CreateDirectory(Path.GetDirectoryName(dest)!);
                File.Copy(file, dest);
            }
        }
        File.WriteAllText(Path.Combine(root, "manifest.json"), "{\"format\":1,\"packs\":[\"base\",\"addon-sonic\"]}");
        // A lob delivery naming the add-on's mine kind, and a mine delivery naming a kind nobody defined.
        File.WriteAllText(Path.Combine(root, "addon-sonic", "weapons", "bad-lobber.json"), """
            { "id": "weapon/bad-lobber", "display": "Bad Lobber", "tags": ["mode:auto", "family:tech", "delivery:deployable", "tier:1"],
              "stats": { "damage": 5, "attacksPerSecond": 1, "range": 8 },
              "delivery": { "use": "delivery/lob", "params": { "kind": "deployable/echo-beacon" } } }
            """);
        File.WriteAllText(Path.Combine(root, "addon-sonic", "weapons", "bad-layer.json"), """
            { "id": "weapon/bad-layer", "display": "Bad Layer", "tags": ["mode:auto", "family:tech", "delivery:deployable", "tier:1"],
              "stats": { "damage": 5, "attacksPerSecond": 1, "range": 8 },
              "delivery": { "use": "delivery/mine", "params": { "kind": "deployable/nowhere" } } }
            """);
        LoadResult r = ContentLoader.Load(root, AddonContent.Plugins());
        Assert.False(r.Ok);
        Assert.Contains(r.Report.Errors, e => e.Field.Contains("kind") && e.Message.Contains("deployable/echo-beacon") && e.Message.Contains("deploy/lob"));
        Assert.Contains(r.Report.Errors, e => e.Field.Contains("kind") && e.Message.Contains("deployable/nowhere"));
    }

    // ---------------------------------------------------------------- saves survive removed content

    [Fact]
    public void ProfileWithAddonIds_LoadsWithoutTheAddon_KeepingThemDormant() // Q-102
    {
        string path = Path.Combine(Path.GetTempPath(), "evolve-tests", Guid.NewGuid().ToString("N"), "profile.json");
        ProfileStore.Save(path, new ProfileData
        {
            Unlocks = ["weapon/flare-pistol", "weapon/sonic-emitter", "enemy/echo-mite"],
            DiscoveredRecipes = ["recipe/removed-in-a-test"],
            ResearchData = 40,
        });
        Assert.True(ProfileStore.Load(path, AddonContent.Set).Profile.Unlocks.Contains("weapon/sonic-emitter"));

        ProfileLoadResult r = ProfileStore.Load(path, TestContent.Base);
        Assert.Equal(["weapon/flare-pistol"], ProfileStore.Installed(r.Profile.Unlocks, TestContent.Base));
        Assert.Empty(ProfileStore.Installed(r.Profile.DiscoveredRecipes, TestContent.Base));
        Assert.Equal(40, r.Profile.ResearchData);
        Assert.Equal(["weapon/sonic-emitter", "enemy/echo-mite", "recipe/removed-in-a-test"], r.DormantIds);
        Assert.Contains(r.Notices, n => n.Contains("weapon/sonic-emitter") && n.Contains("kept"));

        // Saved back without the add-on, then loaded with it again: nothing was lost.
        ProfileStore.Save(path, r.Profile);
        Assert.Contains("weapon/sonic-emitter", ProfileStore.Load(path, AddonContent.Set).Profile.Unlocks);
        Assert.Contains("recipe/removed-in-a-test", ProfileStore.Load(path, AddonContent.Set).Profile.DiscoveredRecipes);
    }

    [Fact]
    public void CorruptProfile_RestoresTheLastGoodCopy_AndSaysSo()
    {
        string dir = Path.Combine(Path.GetTempPath(), "evolve-tests", Guid.NewGuid().ToString("N"));
        string path = Path.Combine(dir, "profile.json");
        ProfileStore.Save(path, new ProfileData { ResearchData = 10 });
        ProfileStore.Save(path, new ProfileData { ResearchData = 20 }); // first save becomes .bak
        File.WriteAllText(path, "{ not json");

        ProfileLoadResult r = ProfileStore.Load(path, TestContent.Base);
        Assert.Equal(10, r.Profile.ResearchData);
        Assert.Contains(r.Notices, n => n.Contains("restored"));
        Assert.Contains(Directory.GetFiles(dir), f => f.Contains(".corrupt-"));
    }

    [Fact]
    public void MissingProfile_StartsFresh_Quietly()
    {
        ProfileLoadResult r = ProfileStore.Load(Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"), "p.json"), TestContent.Base);
        Assert.Empty(r.Notices);
        Assert.Equal(ProfileData.CurrentVersion, r.Profile.Version);
    }
}
