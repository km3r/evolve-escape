using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading.Tasks;
using Evolve.Core.Bots;
using Evolve.Core.Content;
using Evolve.Core.Replay;
using Evolve.Core.Simulation;

namespace Evolve.Core.Balance;

/// <summary>A set build the lab tests items on (<c>fixtures/item-lab/builds.json</c>). Weapons are <c>id@tier</c>.</summary>
public sealed record LabBuild
{
    public required string Id { get; init; }
    public string Stage { get; init; } = "mid";
    public required string Character { get; init; }
    public required string[] Weapons { get; init; }
    public string[] Mutations { get; init; } = [];
    public string[] Items { get; init; } = [];
    public int Currency { get; init; }
    /// <summary>Enemy strength the gauntlet starts at, so a stronger build still falls in about a minute.</summary>
    public float StartLevel { get; init; } = 1f;
    /// <summary>Bot knobs for this build on top of the play style (a melee player stays close).</summary>
    public string Knobs { get; init; } = "";
}

/// <summary>How the lab's bots play: a profile plus knobs. Trials spread their runs over every style.</summary>
public sealed record LabStyle(string Id, string Profile, string Knobs)
{
    public BotProfile Build() => BotProfile.With(BotProfile.ByName(Profile), Knobs);
}

/// <summary>A combo someone designed: parts that should be worth more together than apart. A part listed twice is two copies;
/// parts joined with + count as one (three implants against the item that feeds on them).</summary>
public sealed record LabCombo
{
    public required string Id { get; init; }
    public required string Build { get; init; }
    public required string[] Parts { get; init; }
    /// <summary>Bot knobs for players of this combo (a dash build dashes).</summary>
    public string Knobs { get; init; } = "";
}

public sealed record LabSetup
{
    public string? Notes { get; init; }
    public required LabBuild[] Builds { get; init; }
    public required LabStyle[] Styles { get; init; }
    public LabCombo[] Combos { get; init; } = [];
}

/// <summary>One gauntlet run: how tough the enemies were when the build fell, and how it got there.</summary>
/// <param name="Power">ln of the enemy strength reached. 0.10 more = enemies about 10% tougher handled.</param>
public readonly record struct LabScore(float Power, float Seconds, float DamagePerSecond, float HpLostPerMinute);

/// <summary>
/// The item lab (docs/balance/item-simulator-plan.md): a bot plays a set build in a steady stream of enemies that gets
/// tougher every few seconds until it falls. How far it gets is one number for offence and defence together, so an item's
/// worth is how much further the same build gets with it. Candidates live in a pack the game never loads.
/// </summary>
public sealed class ItemLab(ContentSet content, LabSetup setup)
{
    public const string Wave = "wave/lab-gauntlet";
    /// <summary>Enemy HP and damage grow by this share every <see cref="StepSeconds"/>.</summary>
    public const float StepGrowth = 0.12f;
    public const int StepSeconds = 10;

    public ContentSet Content { get; } = content;
    public LabSetup Setup { get; } = setup;
    public int Jobs { get; init; } = 8;
    public int Players { get; init; } = 1;
    /// <summary>How fast enemy damage grows next to enemy HP (1 = the same). Below 1, killing power counts for more.
    /// 0.5 matches full runs best (r = 0.95 over 10 item sets, 2026-12-22; <c>lab check</c>).</summary>
    public float DamageGrowthShare { get; init; } = 0.5f;

    private readonly BotProfile[] _styles = [.. setup.Styles.Select(s => s.Build())];

    // ---------------------------------------------------------------- loading

    /// <summary>Load the content with one more pack on top, from a temporary copy. The content folder never changes.</summary>
    public static LoadResult LoadWithPack(string contentRoot, string packDir, IReadOnlyList<ContentPatch>? patches = null)
    {
        string dir = Path.Combine(Path.GetTempPath(), "evolve-lab-" + Guid.NewGuid().ToString("N")[..12]);
        try
        {
            Copy(contentRoot, dir);
            string name = JsonNode.Parse(File.ReadAllText(Path.Combine(packDir, "pack.json")))!["id"]!.GetValue<string>();
            Copy(packDir, Path.Combine(dir, name));
            string manifestPath = Path.Combine(dir, "manifest.json");
            JsonNode manifest = JsonNode.Parse(File.ReadAllText(manifestPath))!;
            manifest["packs"]!.AsArray().Add(name);
            File.WriteAllText(manifestPath, manifest.ToJsonString());
            return ContentLoader.Load(dir, patches: patches);
        }
        finally
        {
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
        }
    }

    private static void Copy(string from, string to)
    {
        Directory.CreateDirectory(to);
        foreach (string f in Directory.GetFiles(from)) File.Copy(f, Path.Combine(to, Path.GetFileName(f)));
        foreach (string d in Directory.GetDirectories(from)) Copy(d, Path.Combine(to, Path.GetFileName(d)));
    }

    public static LabSetup ReadSetup(string path) => JsonSerializer.Deserialize<LabSetup>(File.ReadAllText(path),
        new JsonSerializerOptions { PropertyNameCaseInsensitive = true, ReadCommentHandling = JsonCommentHandling.Skip }) ?? throw new InvalidDataException(path);

    /// <summary>Items a shop can sell (a price above 0), by ID.</summary>
    public IReadOnlyList<ItemDef> ShopItems => [.. Content.ItemList.Where(i => i.Price > 0).OrderBy(i => i.Id, StringComparer.Ordinal)];

    /// <summary>Mutations any character can be offered.</summary>
    public IReadOnlyList<MutationDef> OpenMutations => [.. Content.MutationList.Where(m => m.Exclusive == null).OrderBy(m => m.Id, StringComparer.Ordinal)];

    // ---------------------------------------------------------------- one run

    /// <summary>Play the gauntlet once. Solo: until the first down. A team: until the first player who holds the extras is down.</summary>
    public LabScore Run(LabBuild build, IEnumerable<string> extraItems, IEnumerable<string> extraMutations, ulong seed)
    {
        BotProfile style = _styles[(int)(seed % (ulong)_styles.Length)];
        if (build.Knobs.Length > 0) style = BotProfile.With(style, build.Knobs);
        string[] ids = [.. build.Weapons.Select(x => x.Split('@')[0])];
        var session = new RunSession(Content, new WorldSetup
        {
            PlayerCount = Players, Seed = seed, Wave = Wave, Arena = "arena/cellblock-a",
            PlayerCharacters = [.. Enumerable.Repeat(build.Character, Players)],
            PlayerLoadouts = [.. Enumerable.Repeat(new[] { ids[0] }, Players)],
        });
        World w = session.World;
        w.ExplainHits = false;
        for (int p = 0; p < Players; p++)
        {
            while (w.WeaponCount(p) > 0) w.RemoveWeapon(p, 0);
            foreach (string weapon in build.Weapons)
            {
                string[] x = weapon.Split('@');
                if (!w.AddWeapon(p, x[0], x.Length > 1 ? int.Parse(x[1], CultureInfo.InvariantCulture) : 1)) throw new ArgumentException($"{build.Id}: can't hold {weapon}");
            }
            foreach (string m in build.Mutations.Concat(p == 0 ? extraMutations : [])) w.GiveMutation(p, m);
            foreach (string i in build.Items.Concat(p == 0 ? extraItems : [])) w.GiveItem(p, i);
            if (build.Currency > 0) session.Console(string.Create(CultureInfo.InvariantCulture, $"give currency {build.Currency} {p + 1}"));
        }
        var commands = new PlayerCommand[SimConstants.MaxPlayers];
        float level = 0f, dealt = 0f, lost = 0f;
        int step = StepSeconds * SimConstants.TickRate, limit = 390 * SimConstants.TickRate;
        while (w.Tick < limit)
        {
            if (w.Tick % step == 0)
            {
                level = w.Tick == 0 ? build.StartLevel : level * (1f + StepGrowth);
                w.Tune("enemyHp", MathF.Min(20f, level), out _);
                w.Tune("enemyDamage", MathF.Min(20f, (float)SimMath.Pow(level, DamageGrowthShare)), out _);
            }
            BotInput.Fill(w, commands, profile: style);
            session.Step(commands);
            bool down = false;
            foreach (SimEvent e in w.Events)
            {
                if (e.Owner < 0 || e.Type is not (SimEventType.Hit or SimEventType.StatusTick or SimEventType.PlayerHurt or SimEventType.PlayerOut)) continue;
                if (e.Type == SimEventType.PlayerOut) down |= e.Owner == 0 && e.Amount <= 0f || Enumerable.Range(0, Players).All(w.IsOut);
                else if (e.Type == SimEventType.PlayerHurt) lost += e.Amount;
                else dealt += e.Amount;
            }
            if (down) break;
        }
        float seconds = w.Tick / (float)SimConstants.TickRate;
        // Continuous between steps, so two runs that fall in the same step still compare.
        float power = SimMath.Log(build.StartLevel) + seconds / StepSeconds * SimMath.Log(1f + StepGrowth);
        return new LabScore(power, seconds, dealt / seconds, lost / seconds * 60f);
    }

    /// <summary>Many runs at once: job → score, in order, the same for any <see cref="Jobs"/>.</summary>
    public LabScore[] RunAll(IReadOnlyList<LabJob> jobs)
    {
        var scores = new LabScore[jobs.Count];
        Parallel.For(0, jobs.Count, new ParallelOptions { MaxDegreeOfParallelism = Jobs }, i => scores[i] = Run(jobs[i].Build, jobs[i].Items, jobs[i].Mutations, jobs[i].Seed));
        return scores;
    }
}

public readonly record struct LabJob(LabBuild Build, string[] Items, string[] Mutations, ulong Seed);
