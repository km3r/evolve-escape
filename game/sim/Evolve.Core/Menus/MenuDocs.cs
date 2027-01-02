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

/// <summary>
/// One legend section (ui-ux §21.6): <see cref="From"/> builds its rows from content (<c>tags:&lt;namespace&gt;</c>,
/// <c>elements</c>, <c>strains</c>), else <see cref="Rows"/> lists them. A row key is a tag, a reaction ID,
/// <c>icon:&lt;name&gt;</c>, <c>pair:&lt;kind&gt;</c>, or <c>first:reaction</c> / <c>first:strain</c> (the first in content).
/// </summary>
public sealed record HelpLegendSectionDef
{
    public required string Title { get; init; }
    public string? From { get; init; }
    public HelpLegendRow[] Rows { get; init; } = [];
}

public sealed record HelpLegendDef
{
    public HelpLegendSectionDef[] Sections { get; init; } = [];
    /// <summary>Short hints by key (tag, element ID, strain ID) for generated rows; none = the word alone.</summary>
    public Dictionary<string, string> Text { get; init; } = new();
}

/// <summary>A legend row: the icon key, the word, a short hint (one line; the client never truncates it silently).</summary>
public sealed record HelpLegendRow(string Key, string Word, string Hint = "");

public sealed record HelpLegendSection(string Title, HelpLegendRow[] Rows);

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
    /// <summary>The "Icons at a glance" legend (ui-ux §21.6): sections from registries or listed rows.</summary>
    public HelpLegendDef Legend { get; init; } = new();
    /// <summary>
    /// Break-screen tips (build legibility round 3): one short line per key, shown under the focused thing in the panel
    /// of a player who has Tips on (character select, View). The UI picks a key from what's focused (<see cref="TipKeys"/>).
    /// </summary>
    public Dictionary<string, string> Tips { get; init; } = new();

    /// <summary>Every tip key the break screen can ask for; help.json must have a line for each (MenuDocsTests).</summary>
    public static readonly string[] TipKeys =
        ["element", "strain", "implant", "serum", "stat", "item", "auto", "aimed", "combine", "fuse", "hint", "reroll", "breakdown", "ready", "explain"];

    public static HelpDoc Load(string path) => MenuJson.Read<HelpDoc>(path) ?? new HelpDoc();
}

/// <summary>A ready-to-draw help block: a named icon, or a text glyph (wave types, rewards), or element glyphs.</summary>
public sealed record HelpBlockView(string? Icon, string? Glyph, string[] Elements, string Heading, string Text);

public sealed record HelpPageView(string? Heading, HelpControlDef[] Controls, HelpBlockView[] Blocks, string? Footer, HelpLegendSection[]? Legend = null);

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
            // N1 Issue 24 (§16.2 F1): "Thermal · Burn" and the element's blurb; help.json elementText is the fallback.
            ["elements"] = (c, d) => c.Elements.Select(e => new HelpBlockView(null, null, [e.Tag], string.IsNullOrWhiteSpace(e.Verb) ? e.Display : $"{e.Display} · {e.Verb}",
                !string.IsNullOrWhiteSpace(e.Blurb) ? e.Blurb : d.ElementText.TryGetValue(e.Id, out string? t) ? t : e.Status != null ? $"Applies {Words(e.Status)}." : "")),
            ["reactions"] = (c, d) => c.Reactions.Select(r => new HelpBlockView(null, null, r.Elements, r.Display,
                (string.Join(" + ", r.Elements.Select(t => c.ElementForTag(t)?.Display ?? t)) + ": " +
                 (d.ReactionText.TryGetValue(r.Id, out string? t) ? t : "")).TrimEnd(' ', ':'))),
            ["strains"] = (c, _) => c.StrainList.Select(s => new HelpBlockView("implant", null, [], s.Display,
                string.Join(" · ", s.Sets.OrderBy(x => x.Count).Select(x => $"{x.Count}-set: {x.Description}")))),
            ["branchRewards"] = (c, _) => c.BranchRewardList.Select(b => new HelpBlockView(null, b.Def.Icon, [], b.Def.Display, b.Def.CardText ?? "")),
        };

    /// <summary>The legend's sections, rows resolved from content (ui-ux §21.6). The client pages them by text size.</summary>
    public static HelpLegendSection[] Legend(ContentSet c, HelpDoc d)
    {
        string Hint(string key) => d.Legend.Text.TryGetValue(key, out string? t) ? t : "";
        static string Cap(string id) => id.Length > 0 ? char.ToUpperInvariant(id[0]) + id[1..] : id;
        var list = new List<HelpLegendSection>();
        foreach (HelpLegendSectionDef s in d.Legend.Sections)
        {
            IEnumerable<HelpLegendRow> rows = s.From switch
            {
                "elements" => c.Elements.Select(e => new HelpLegendRow(e.Tag, e.Display, Hint(e.Id) is { Length: > 0 } h ? h : e.Status != null ? $"applies {Cap(Words(e.Status))}" : "")),
                "strains" => c.StrainList.Select(st => new HelpLegendRow(st.Tag, st.Display, Hint(st.Id) is { Length: > 0 } h ? h : "sets at " + string.Join(" and ", st.Sets.OrderBy(x => x.Count).Select(x => x.Count)))),
                string f when f.StartsWith("tags:", StringComparison.Ordinal) => c.Tags.Values(f[5..]).Select(v =>
                {
                    string key = $"{f[5..]}:{v}";
                    TagValueDef? def = c.Tags.Def(key);
                    return new HelpLegendRow(key, def?.Display is { Length: > 0 } dd ? dd : Cap(v), Hint(key));
                }),
                _ => s.Rows.Select(r => r with
                {
                    Key = r.Key switch
                    {
                        "first:reaction" => c.Reactions.Count > 0 ? c.Reactions[0].Id : "icon:link",
                        "first:strain" => c.StrainList.Count > 0 ? c.StrainList[0].Tag : "icon:serum",
                        _ => r.Key,
                    },
                }),
            };
            HelpLegendRow[] arr = rows.ToArray();
            if (arr.Length > 0) list.Add(new HelpLegendSection(s.Title, arr));
        }
        return list.ToArray();
    }

    public static List<HelpTopicView> Build(HelpDoc doc, ContentSet content)
    {
        var topics = new List<HelpTopicView>();
        foreach (HelpGroupDef g in doc.Groups)
            foreach (HelpTopicDef t in g.Topics)
            {
                var pages = t.Pages.Select(p => new HelpPageView(p.Heading, p.Controls,
                    p.Blocks.Select(b => new HelpBlockView(b.Icon, null, [], b.Heading, b.Text)).ToArray(), p.Footer)).ToList();
                // "a+b" concatenates generators (Elements & reactions, §21.6), each starting on a new page.
                foreach (string part in (t.Generate ?? "").Split('+', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                {
                    if (part == "legend")
                    {
                        pages.Add(new HelpPageView(null, [], [], null, Legend(content, doc)));
                        continue;
                    }
                    if (!Generators.TryGetValue(part, out var gen)) continue;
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
            foreach (string part in (t.Generate ?? "").Split('+', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                if (part != "legend" && !Generators.ContainsKey(part)) issues.Add($"{t.Id}: unknown generate '{part}'");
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

    /// <summary>A fixed seed, so every tester (and every relaunch) plays the same spawns and shops; null = a new seed each time.</summary>
    public ulong? Seed { get; init; }
    /// <summary>Start-of-run tuning (content patches): knobs from tuning.json by ID, or raw patches. Recorded in the replay.</summary>
    public PlaytestTuneDef[] Tuning { get; init; } = [];
    /// <summary>
    /// Blind A/B: each launch rolls one variant (in turn, so a tester sees each), adds its tuning and console lines, and
    /// logs which it was without showing it. The questions then compare them.
    /// </summary>
    public PlaytestVariantDef[] Variants { get; init; } = [];

    /// <summary>A character ID select starts on for every player; they can still pick another.</summary>
    public string? Character { get; init; }

    /// <summary>The scenario ignores the profile's unlocks (<see cref="Unlocks"/> is <c>all</c>).</summary>
    public bool AllUnlocked => Unlocks == "all";
}

/// <summary>One start-of-run tuning entry: a knob from tuning.json (<see cref="Knob"/> + <see cref="Value"/>), or a raw patch.</summary>
public sealed record PlaytestTuneDef
{
    public string? Knob { get; init; }
    public string? Files { get; init; }
    public string? Path { get; init; }
    public string Op { get; init; } = "mul";
    public double Value { get; init; } = 1;
    public bool Round { get; init; }

    /// <summary>The content patches this entry stands for (none for a knob at its neutral value).</summary>
    public IReadOnlyList<ContentPatch> Resolve(TuningDoc knobs, ContentSet? content = null)
    {
        if (Knob != null)
            return knobs.Find(Knob, content) is TuningKnobDef k ? k.PatchesFor(Value) : throw new ArgumentException($"no tuning knob '{Knob}'");
        if (Files == null || Path == null) throw new ArgumentException("a tuning entry needs a knob, or files and path");
        return [new ContentPatch { Files = Files, Path = Path, Op = Op, Value = Value, Round = Round }];
    }
}

/// <summary>A blind A/B variant: its own tuning and console lines on top of the scenario's.</summary>
public sealed record PlaytestVariantDef
{
    public required string Id { get; init; }
    /// <summary>What differs, for the report only (never shown in game).</summary>
    public string Note { get; init; } = "";
    public PlaytestTuneDef[] Tuning { get; init; } = [];
    public string[] Console { get; init; } = [];
}

/// <summary>One survey question (the after-wave pulse, a scenario's questions): pick one option with left/right.</summary>
public sealed record SurveyQuestionDef
{
    public required string Id { get; init; }
    public required string Text { get; init; }
    public required string[] Options { get; init; }
    /// <summary>The option the cursor starts on (0-based); −1 = the middle one.</summary>
    public int Start { get; init; } = -1;
}

/// <summary>
/// One wave of a review scenario (0.2 Issue 11): what everyone holds in it, and what they rate when it ends. The run must
/// have one slot per station. A station starts from an empty build unless it says <see cref="Keep"/>.
/// </summary>
public sealed record PlaytestStationDef
{
    /// <summary>Most pieces one rating card has room for.</summary>
    public const int MaxRated = 4;

    /// <summary>Shown when the station starts; the names of <see cref="Give"/> when absent.</summary>
    public string? Title { get; init; }
    /// <summary>Weapons, items and mutations by full ID: handed out, and rated when the wave ends.</summary>
    public string[] Give { get; init; } = [];
    /// <summary>Handed out too, but not rated: what the rated pieces need to show what they do.</summary>
    public string[] With { get; init; } = [];
    /// <summary>Rated on top of <see cref="Give"/>: a character, or a play-style cell (<c>style/aimed/hard</c>).</summary>
    public string[] Rate { get; init; } = [];
    /// <summary>The last station's build stays and this one adds to it.</summary>
    public bool Keep { get; init; }
    /// <summary>The tier of the weapons this station hands out.</summary>
    public int Tier { get; init; } = 1;
    /// <summary>More console lines, after the build (tougher enemies, money).</summary>
    public string[] Console { get; init; } = [];

    /// <summary>The console lines that set the station up, for every player. Recorded in the replay like any other.</summary>
    public IEnumerable<string> Lines()
    {
        if (!Keep) yield return "strip all";
        foreach (string id in With.Concat(Give))
            yield return $"give {id[..id.IndexOf('/')]} {id} all" + (Tier > 1 && id.StartsWith("weapon/", StringComparison.Ordinal) ? $" {Tier}" : "");
        foreach (string line in Console) yield return line;
    }

    /// <summary>Everything rated after this station.</summary>
    public IEnumerable<string> Rated => Give.Concat(Rate);

    public string TitleFor(ContentSet c) => Title ?? string.Join(" · ", Give.Select(id => NameOf(c, id)));

    /// <summary>A piece's display name; a play-style cell reads "Aimed" from its ID.</summary>
    public static string NameOf(ContentSet c, string id) => id.Split('/') switch
    {
        ["weapon", _] when c.HasWeapon(id) => c.Weapon(id).Display,
        ["item", _] when c.HasItem(id) => c.Item(id).Display,
        ["mutation", _] when c.HasMutation(id) => c.Mutation(id).Display,
        ["character", _] => c.CharacterList.FirstOrDefault(x => x.Id == id)?.Display ?? id,
        ["style", var s, ..] when s.Length > 0 => char.ToUpperInvariant(s[0]) + s[1..].Replace('-', ' ') + " play",
        _ => id,
    };

    /// <summary>Why this station can't run with this content, or null.</summary>
    public string? Problem(ContentSet c)
    {
        foreach (string id in Give.Concat(With))
            if (!(id.StartsWith("weapon/", StringComparison.Ordinal) && c.HasWeapon(id) || id.StartsWith("item/", StringComparison.Ordinal) && c.HasItem(id) ||
                  id.StartsWith("mutation/", StringComparison.Ordinal) && c.HasMutation(id))) return $"no weapon, item or mutation {id}";
        foreach (string id in Rate)
            if (id.StartsWith("character/", StringComparison.Ordinal) ? c.CharacterList.All(x => x.Id != id) : !id.StartsWith("style/", StringComparison.Ordinal)) return $"can't rate {id}";
        return Rated.Count() > MaxRated ? $"rates {Rated.Count()} pieces (max {MaxRated})" : null;
    }
}

/// <summary>A player at the end of a station: their character and every weapon, item and mutation they held.</summary>
public sealed record PlaytestRater(string Character, IReadOnlyCollection<string> Held);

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
    /// <summary>Asked when the run ends (results), each player on their own pad: the scenario's own question.</summary>
    public SurveyQuestionDef[] Questions { get; init; } = [];
    /// <summary>The list it is shown in (<see cref="PlaytestDoc.Groups"/>).</summary>
    public string Group { get; init; } = PlaytestDoc.PlayGroup;
    /// <summary>A review scenario: one station a wave, each rated when its wave ends. Empty = an ordinary scenario.</summary>
    public PlaytestStationDef[] Stations { get; init; } = [];

    /// <summary>The console lines of the first start: the scenario's own, then the first station's.</summary>
    public string[] StartLines => [.. Launch.Console, .. Stations.Take(1).SelectMany(s => s.Lines())];

    /// <summary>The scenario's own setup turns this live knob to this value (so a rating isn't marked as given for tuned numbers).</summary>
    public bool Tunes(string knob, float value) =>
        Launch.Console.Concat(Stations.SelectMany(s => s.Console)).Select(l => l.Split(' '))
            .Any(t => t.Length == 3 && t[0] == "tune" && t[1].Equals(knob, StringComparison.OrdinalIgnoreCase) &&
                      float.TryParse(t[2], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float v) && v == value);

    /// <summary>The feel scale of a rating card: 1 bad to 5 great, or <see cref="NotNoticed"/>.</summary>
    public static readonly string[] RatingScale = [NotNoticed, "1", "2", "3", "4", "5"];
    public const string NotNoticed = "?";

    /// <summary>
    /// Whether a player can judge a piece after a station: they held it (or, for a play style, everything handed out), and
    /// for a character they played it. Someone whose character can't hold the weapon must not rate it.
    /// </summary>
    public bool CanRate(int index, string id, PlaytestRater who) =>
        index >= 0 && index < Stations.Length && id.Split('/')[0] switch
        {
            "character" => who.Character == id,
            "style" => Stations[index].With.All(who.Held.Contains),
            _ => who.Held.Contains(id),
        };

    /// <summary>The rating card after station <paramref name="index"/>: what at least one of the players can judge.</summary>
    public SurveyQuestionDef[] RatingQuestions(int index, ContentSet c, IReadOnlyCollection<PlaytestRater> players) =>
        index < 0 || index >= Stations.Length ? []
        : [.. Stations[index].Rated.Where(id => players.Any(p => CanRate(index, id, p)))
            .Select(id => new SurveyQuestionDef { Id = id, Text = PlaytestStationDef.NameOf(c, id), Options = RatingScale, Start = 3 })];

    /// <summary>Why this scenario can't launch with this content (a missing ID), or null when it can.</summary>
    public string? Unavailable(ContentSet c)
    {
        if (Launch.Variants.Length == 1) return "a blind A/B needs 2+ variants";
        if (Launch.Variants.Select(v => v.Id).Distinct().Count() != Launch.Variants.Length) return "variant IDs repeat";
        if (Launch.Run != null && !c.HasRun(Launch.Run)) return $"no run {Launch.Run}";
        if (Launch.Wave != null && !c.HasWave(Launch.Wave)) return $"no wave {Launch.Wave}";
        if (Launch.Arena != null && !c.HasArena(Launch.Arena)) return $"no arena {Launch.Arena}";
        if (Launch.Difficulty != null && c.Difficulty(Launch.Difficulty) == null) return $"no difficulty {Launch.Difficulty}";
        if (Launch.Character != null && c.CharacterList.All(x => x.Id != Launch.Character)) return $"no character {Launch.Character}";
        if (Stations.Length > 0 && (Launch.Run == null || c.Run(Launch.Run) is var run && run.Waves.Length + run.Biomes.Sum(b => c.Biome(b).Slots.Length) != Stations.Length)) return $"{Launch.Run ?? "no run"} needs one wave per station ({Stations.Length})";
        if (Stations.Select(s => s.Problem(c)).FirstOrDefault(p => p != null) is string bad) return bad;
        if (Launch.Unlocks is not (null or "all")) return $"unlocks must be \"all\" or absent, not {Launch.Unlocks}";
        return null;
    }

    /// <summary>The world it starts (as joined play does): the run, else a single wave in an arena, else the default run
    /// (<c>presentation/defaults.json</c>).</summary>
    public WorldSetup Setup(ContentSet c, int players, string[] characters) => new()
    {
        PlayerCount = players,
        PlayerCharacters = characters,
        PlayerWeapons = characters.Length > 0 ? [] : Enumerable.Repeat(c.Defaults.Weapon, players).ToArray(),
        Run = Launch.Run ?? (Launch.Wave == null ? c.Defaults.Run : null),
        Wave = Launch.Run == null ? Launch.Wave : null,
        Arena = Launch.Arena ?? (Launch.Run == null && Launch.Wave != null ? c.Defaults.Arena : null),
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
    /// <summary>A group's list scrolls; past this the menu stops adding rows (keep each list short enough to browse).</summary>
    public const int MaxScenarios = 40;
    public const string PlayGroup = "play";
    /// <summary>The review scenarios (0.2 Issue 11), next to playtest.json: same format, added after its own.</summary>
    public const string ReviewFile = "playtest-review.json";
    public string? Notes { get; init; }
    public PlaytestGuideDef? Guide { get; init; }
    public PlaytestScenarioDef[] Scenarios { get; init; } = [];
    /// <summary>The scenario lists, in menu order; ◀▶ steps through them.</summary>
    public PlaytestGroupDef[] Groups { get; init; } = [];
    /// <summary>The after-wave pulse survey (each player, one tap per question); empty = no pulse.</summary>
    public SurveyQuestionDef[] Pulse { get; init; } = [];
    /// <summary>Tags offered on the feedback card (Bug, Too hard …), in order.</summary>
    public string[] NoteTags { get; init; } = [];

    public static PlaytestDoc Load(string path)
    {
        PlaytestDoc doc = MenuJson.Read<PlaytestDoc>(path) ?? new PlaytestDoc();
        PlaytestDoc? review = MenuJson.Read<PlaytestDoc>(Path.Combine(Path.GetDirectoryName(path) ?? "", ReviewFile));
        doc = review == null ? doc : doc with { Scenarios = [.. doc.Scenarios, .. review.Scenarios], Groups = [.. doc.Groups, .. review.Groups] };
        return doc.Groups.Length > 0 ? doc : doc with { Groups = [new PlaytestGroupDef { Id = PlayGroup, Title = "Play" }] };
    }

    public PlaytestScenarioDef[] InGroup(string id) => [.. Scenarios.Where(s => s.Group == id).Take(MaxScenarios)];
}

/// <summary>A list of scenarios in the menu.</summary>
public sealed record PlaytestGroupDef
{
    public required string Id { get; init; }
    public required string Title { get; init; }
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

/// <summary>
/// A start-of-run tuning knob (<c>presentation/tuning.json</c>; playtest tools): a labelled value that turns into content
/// patches. <see cref="Each"/> makes one knob per content item of a kind (<c>weapon</c>, <c>enemy</c> …), so new content
/// gets its knobs with no edit here.
/// </summary>
public sealed record TuningKnobDef
{
    public required string Id { get; init; }
    public required string Label { get; init; }
    public string Group { get; init; } = "";
    /// <summary>The values left/right steps through (the default should be one of them).</summary>
    public double[] Steps { get; init; } = [0.5, 0.75, 0.9, 1, 1.1, 1.25, 1.5, 2];
    public double Default { get; init; } = 1;
    /// <summary>Patch templates: files, path, op, round; the knob's value fills <c>value</c>. <c>{file}</c> in files is the item's file (with <see cref="Each"/>).</summary>
    public PlaytestTuneDef[] Patches { get; init; } = [];
    /// <summary>A content kind: one knob per item (<c>{display}</c> and <c>{id}</c> in the label, <c>{file}</c> in files).</summary>
    public string? Each { get; init; }

    public IReadOnlyList<ContentPatch> PatchesFor(double value) =>
        value == Default ? [] : [.. Patches.Select(p => new ContentPatch { Files = p.Files ?? "", Path = p.Path ?? "", Op = p.Op, Value = value, Round = p.Round })];

    /// <summary>A label for the value: ×1.25, +2, =40.</summary>
    public string Format(double value) =>
        (Patches.FirstOrDefault()?.Op ?? "mul") switch { "add" => value.ToString("+0.##;-0.##;0", System.Globalization.CultureInfo.InvariantCulture), "set" => value.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture), _ => "×" + value.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture) };
}

public sealed record TuningDoc
{
    public string? Notes { get; init; }
    public TuningKnobDef[] Knobs { get; init; } = [];

    public static TuningDoc Load(string path) => MenuJson.Read<TuningDoc>(path) ?? new TuningDoc();

    /// <summary>Content folder for each <see cref="TuningKnobDef.Each"/> kind.</summary>
    public static readonly IReadOnlyDictionary<string, string> KindFolders = new Dictionary<string, string>
    {
        ["weapon"] = "weapons", ["enemy"] = "enemies", ["item"] = "items", ["character"] = "characters", ["mutation"] = "mutations",
    };

    /// <summary>Every knob, with <see cref="TuningKnobDef.Each"/> expanded over the content (IDs <c>&lt;knob&gt;:&lt;item id&gt;</c>).</summary>
    public IReadOnlyList<TuningKnobDef> Expand(ContentSet? content)
    {
        var list = new List<TuningKnobDef>();
        foreach (TuningKnobDef k in Knobs)
        {
            if (k.Each == null) { list.Add(k); continue; }
            if (content == null) continue;
            foreach (var (id, display) in Items(content, k.Each))
            {
                string file = $"{KindFolders[k.Each]}/{id[(id.IndexOf('/') + 1)..]}.json";
                list.Add(k with
                {
                    Id = $"{k.Id}:{id}",
                    Label = k.Label.Replace("{display}", display).Replace("{id}", id),
                    Each = null,
                    Patches = [.. k.Patches.Select(p => p with { Files = (p.Files ?? "{file}").Replace("{file}", file) })],
                });
            }
        }
        return list;
    }

    public TuningKnobDef? Find(string id, ContentSet? content) => Expand(content).FirstOrDefault(k => k.Id == id);

    private static IEnumerable<(string Id, string Display)> Items(ContentSet c, string kind) => kind switch
    {
        "weapon" => c.WeaponList.Select(w => (w.Id, w.Display)),
        "enemy" => c.EnemyList.Select(e => (e.Id, e.Display)),
        "character" => c.CharacterList.Select(x => (x.Id, x.Display)),
        _ => [],
    };

    /// <summary>Problems a test should catch: unknown kinds, bad ops, a default not among the steps.</summary>
    public List<string> Check()
    {
        var issues = new List<string>();
        foreach (TuningKnobDef k in Knobs)
        {
            if (k.Each != null && !KindFolders.ContainsKey(k.Each)) issues.Add($"{k.Id}: each '{k.Each}' is not one of {string.Join(", ", KindFolders.Keys)}");
            if (!k.Steps.Contains(k.Default)) issues.Add($"{k.Id}: default {k.Default} is not one of its steps");
            if (k.Patches.Length == 0) issues.Add($"{k.Id}: no patches");
            foreach (PlaytestTuneDef p in k.Patches)
                if (!ContentPatch.Ops.Contains(p.Op) || p.Path == null || p.Files == null && k.Each == null) issues.Add($"{k.Id}: a patch needs files (or each), path and a known op");
        }
        if (Knobs.Select(k => k.Id).Distinct().Count() != Knobs.Length) issues.Add("knob IDs repeat");
        return issues;
    }
}
