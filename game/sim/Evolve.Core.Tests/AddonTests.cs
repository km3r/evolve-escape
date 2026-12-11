using Evolve.Core.Bots;
using Evolve.Core.Content;
using Evolve.Core.Effects;
using Evolve.Core.Encounters;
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

public sealed class SonicAddonPlugins : IPluginModule
{
    public void Register(PluginRegistry registry)
    {
        registry.AddVerb(new ResonateVerb());
        registry.AddObjective(new CullObjective());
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
            BudgetMsPerTick = 50,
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
