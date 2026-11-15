using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;
using Evolve.Core.Content;
using Evolve.Core.Simulation;

namespace Evolve.Core.Menus;

// Main-menu data (ui-ux §18.4 Help, §18.10 Playtest): client-only presentation files under
// content/<pack>/presentation/, read like feedback.json. Engine-free so the shipped files are checked by dotnet test.

public sealed record HelpControlDef
{
    /// <summary>Pad names on pad topics (LS, "LB RB", "hold X"), key names on keyboard topics (WASD, LMB, "Q E").</summary>
    public required string Key { get; init; }
    public required string Text { get; init; }
}

public sealed record HelpBlockDef
{
    /// <summary>A drawn icon by name (aimed, coin, serum, …); none when missing.</summary>
    public string? Icon { get; init; }
    public required string Heading { get; init; }
    public string Text { get; init; } = "";
}

public sealed record HelpPageDef
{
    public string? Heading { get; init; }
    public HelpControlDef[] Controls { get; init; } = [];
    public HelpBlockDef[] Blocks { get; init; } = [];
    public string? Footer { get; init; }
}

public sealed record HelpTopicDef
{
    public required string Id { get; init; }
    public required string Title { get; init; }
    /// <summary>"pad" or "keyboard": the glyph style of a controls topic.</summary>
    public string? Device { get; init; }
    public HelpPageDef[] Pages { get; init; } = [];
    /// <summary>Pages built from a content registry after the static ones (see <see cref="HelpBook.Generators"/>).</summary>
    public string? Generate { get; init; }
}

public sealed record HelpGroupDef
{
    public required string Title { get; init; }
    public HelpTopicDef[] Topics { get; init; } = [];
}

public sealed record HelpDoc
{
    public string? Notes { get; init; }
    public HelpGroupDef[] Groups { get; init; } = [];
    /// <summary>One line per reaction ID (what it does): reaction data has no player-facing text of its own.</summary>
    public Dictionary<string, string> ReactionText { get; init; } = new();
    /// <summary>One line per element ID (the status it applies).</summary>
    public Dictionary<string, string> ElementText { get; init; } = new();

    public static HelpDoc Load(string path) => MenuJson.Read<HelpDoc>(path) ?? new HelpDoc();
}

/// <summary>A ready-to-draw help block: a named icon, or a text glyph (wave types, rewards), or element glyphs.</summary>
public sealed record HelpBlockView(string? Icon, string? Glyph, string[] Elements, string Heading, string Text);

public sealed record HelpPageView(string? Heading, HelpControlDef[] Controls, HelpBlockView[] Blocks, string? Footer);

public sealed record HelpTopicView(string Group, string Id, string Title, bool Keyboard, IReadOnlyList<HelpPageView> Pages);

/// <summary>Builds the help topics: static pages from help.json, plus pages generated from the content registries.</summary>
public static class HelpBook
{
    public const int BlocksPerPage = 5;

    /// <summary>The <c>generate</c> values the help understands. Each makes blocks from loaded content.</summary>
    public static readonly IReadOnlyDictionary<string, Func<ContentSet, HelpDoc, IEnumerable<HelpBlockView>>> Generators =
        new Dictionary<string, Func<ContentSet, HelpDoc, IEnumerable<HelpBlockView>>>(StringComparer.Ordinal)
        {
            ["waveTypes"] = (c, _) => c.WaveTypes.Select(t => new HelpBlockView(null, t.Icon, [], t.Display,
                string.Join(". ", new[] { t.HudGoal, t.HowTo }.Where(s => !string.IsNullOrWhiteSpace(s))) + ".")),
            ["elements"] = (c, d) => c.Elements.Select(e => new HelpBlockView(null, null, [e.Tag], e.Display,
                d.ElementText.TryGetValue(e.Id, out string? t) ? t : e.Status != null ? $"Applies {Words(e.Status)}." : "")),
            ["reactions"] = (c, d) => c.Reactions.Select(r => new HelpBlockView(null, null, r.Elements, r.Display,
                (string.Join(" + ", r.Elements.Select(t => c.ElementForTag(t)?.Display ?? t)) + ": " +
                 (d.ReactionText.TryGetValue(r.Id, out string? t) ? t : "")).TrimEnd(' ', ':'))),
            ["strains"] = (c, _) => c.StrainList.Select(s => new HelpBlockView("implant", null, [], s.Display,
                string.Join(" · ", s.Sets.OrderBy(x => x.Count).Select(x => $"{x.Count}: {x.Description}")))),
            ["branchRewards"] = (c, _) => c.BranchRewardList.Select(b => new HelpBlockView(null, b.Def.Icon, [], b.Def.Display, b.Def.CardText ?? "")),
        };

    public static List<HelpTopicView> Build(HelpDoc doc, ContentSet content)
    {
        var topics = new List<HelpTopicView>();
        foreach (HelpGroupDef g in doc.Groups)
            foreach (HelpTopicDef t in g.Topics)
            {
                var pages = t.Pages.Select(p => new HelpPageView(p.Heading, p.Controls,
                    p.Blocks.Select(b => new HelpBlockView(b.Icon, null, [], b.Heading, b.Text)).ToArray(), p.Footer)).ToList();
                if (t.Generate != null && Generators.TryGetValue(t.Generate, out var gen))
                {
                    List<HelpBlockView> blocks = gen(content, doc).ToList();
                    for (int i = 0; i < blocks.Count; i += BlocksPerPage)
                        pages.Add(new HelpPageView(null, [], blocks.Skip(i).Take(BlocksPerPage).ToArray(), null));
                }
                if (pages.Count == 0) pages.Add(new HelpPageView(null, [], [new HelpBlockView(null, null, [], t.Title, "Nothing here yet.")], null));
                topics.Add(new HelpTopicView(g.Title, t.Id, t.Title, t.Device == "keyboard", pages));
            }
        return topics;
    }

    /// <summary>Problems a help file has (unknown generator, too much on a page): for tests and the self-test.</summary>
    public static List<string> Check(HelpDoc doc)
    {
        var issues = new List<string>();
        foreach (HelpTopicDef t in doc.Groups.SelectMany(g => g.Topics))
        {
            if (t.Generate != null && !Generators.ContainsKey(t.Generate)) issues.Add($"{t.Id}: unknown generate '{t.Generate}'");
            foreach (HelpPageDef p in t.Pages)
            {
                if (p.Controls.Length > 9) issues.Add($"{t.Id}: {p.Controls.Length} controls on a page (max 9)");
                if (p.Blocks.Length > BlocksPerPage) issues.Add($"{t.Id}: {p.Blocks.Length} blocks on a page (max {BlocksPerPage})");
            }
        }
        if (doc.Groups.Sum(g => g.Topics.Length) > 14) issues.Add("more than 14 topics: the list won't fit");
        return issues;
    }

    private static string Words(string id) => id.Contains('/') ? id[(id.IndexOf('/') + 1)..].Replace('-', ' ') : id;
}

public sealed record PlaytestLaunchDef
{
    public string? Run { get; init; }
    public string? Wave { get; init; }
    public string? Arena { get; init; }
    /// <summary>Debug console lines run once when the session starts (recorded in the replay).</summary>
    public string[] Console { get; init; } = [];
    /// <summary>A difficulty ID to preset in select (the team can still change it); null = the last pick.</summary>
    public string? Difficulty { get; init; }
    /// <summary><c>all</c>: every character and offer is available for this scenario, whatever the profile has unlocked.</summary>
    public string? Unlocks { get; init; }

    /// <summary>The scenario ignores the profile's unlocks (<see cref="Unlocks"/> is <c>all</c>).</summary>
    public bool AllUnlocked => Unlocks == "all";
}

public sealed record PlaytestScenarioDef
{
    public required string Id { get; init; }
    public required string Title { get; init; }
    public string Players { get; init; } = "1–4";
    public int Minutes { get; init; }
    public string Summary { get; init; } = "";
    public string[] Try { get; init; } = [];
    public string[] Watch { get; init; } = [];
    public PlaytestLaunchDef Launch { get; init; } = new();

    /// <summary>Why this scenario can't launch with this content (a missing ID), or null when it can.</summary>
    public string? Unavailable(ContentSet c)
    {
        if (Launch.Run != null && !c.HasRun(Launch.Run)) return $"no run {Launch.Run}";
        if (Launch.Wave != null && !c.HasWave(Launch.Wave)) return $"no wave {Launch.Wave}";
        if (Launch.Arena != null && !c.HasArena(Launch.Arena)) return $"no arena {Launch.Arena}";
        if (Launch.Difficulty != null && c.Difficulty(Launch.Difficulty) == null) return $"no difficulty {Launch.Difficulty}";
        if (Launch.Unlocks is not (null or "all")) return $"unlocks must be \"all\" or absent, not {Launch.Unlocks}";
        return null;
    }

    /// <summary>The world it starts (as joined play does): the run, else a single wave in an arena, else Biome 1.</summary>
    public WorldSetup Setup(int players, string[] characters) => new()
    {
        PlayerCount = players,
        PlayerCharacters = characters,
        PlayerWeapons = characters.Length > 0 ? [] : Enumerable.Repeat("weapon/security-smg", players).ToArray(),
        Run = Launch.Run ?? (Launch.Wave == null ? "run/biome-1" : null),
        Wave = Launch.Run == null ? Launch.Wave : null,
        Arena = Launch.Arena ?? (Launch.Run == null && Launch.Wave != null ? "arena/cellblock-a" : null),
        Difficulty = Launch.Difficulty,
    };
}

public sealed record PlaytestGuideDef
{
    public string Title { get; init; } = "How to playtest";
    public string Players { get; init; } = "";
    public int Minutes { get; init; }
    public string Summary { get; init; } = "";
    public HelpPageDef[] Pages { get; init; } = [];
}

public sealed record PlaytestDoc
{
    public const int MaxScenarios = 8;
    public string? Notes { get; init; }
    public PlaytestGuideDef? Guide { get; init; }
    public PlaytestScenarioDef[] Scenarios { get; init; } = [];

    public static PlaytestDoc Load(string path) => MenuJson.Read<PlaytestDoc>(path) ?? new PlaytestDoc();
}

internal static class MenuJson
{
    private static readonly JsonSerializerOptions Json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow, // a typo in a field name fails loudly in tests
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };

    /// <summary>The file's contents, or null when it doesn't exist. Bad JSON throws (the caller shows the error).</summary>
    public static T? Read<T>(string path) where T : class =>
        File.Exists(path) ? JsonSerializer.Deserialize<T>(File.ReadAllText(path), Json) : null;
}
