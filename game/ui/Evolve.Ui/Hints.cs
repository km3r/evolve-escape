using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Text.Json.Nodes;
using Evolve.Core.Content;

namespace Evolve.Ui;

/// <summary>One contextual hint row (<c>presentation/hints.json</c>; interactions.md §16.7, Q-168 (b)).</summary>
/// <param name="Id">The hint's ID (<c>hint/…</c>); the profile remembers it once seen.</param>
/// <param name="Trigger">What shows it, by ID (<see cref="HintBook.Triggers"/>); the client watches for it per player.</param>
/// <param name="Text">The line, with <c>{field}</c> holes filled from the registries (<see cref="HintBook.Fields"/>).</param>
/// <param name="Seconds">How long it stays in the player's panel.</param>
public sealed record HintDef(string Id, string Trigger, string Text, double Seconds);

/// <summary>
/// Contextual hints (Q-168 (b): per player, once per profile, never pausing the team; the N2 hint system takes the same
/// rows over). N1 Issue 24 adds H1 only: <c>trigger/first-element</c>, the first time a weapon a player holds applies an
/// element status. Text fields come from the registries, so a new element needs no hint edit (rule 9).
/// </summary>
public sealed class HintBook
{
    /// <summary>Triggers this build watches for (the client's <c>Hints</c> panel code). Unknown ones are lint errors.</summary>
    public static readonly string[] Triggers = ["trigger/first-element"];

    /// <summary>Text holes each trigger fills.</summary>
    public static readonly Dictionary<string, string[]> Fields = new(StringComparer.Ordinal)
    {
        ["trigger/first-element"] = ["glyph", "element", "verb", "blurb"],
    };

    public IReadOnlyList<HintDef> Hints { get; init; } = [];
    public List<string> Errors { get; } = [];

    /// <summary>The first hint for a trigger, or null.</summary>
    public HintDef? For(string trigger) => Hints.FirstOrDefault(h => h.Trigger == trigger);

    private static readonly Regex Hole = new(@"\{([a-zA-Z]+)\}");

    /// <summary>Fill the <c>{field}</c> holes; unknown holes stay as written (the lint catches them).</summary>
    public static string Format(string text, IReadOnlyDictionary<string, string> fields) =>
        Hole.Replace(text, m => fields.TryGetValue(m.Groups[1].Value, out string? v) ? v : m.Value);

    /// <summary>The fields of <c>trigger/first-element</c> for one element (the glyph field is its glyph name).</summary>
    public static Dictionary<string, string> ElementFields(ElementDef e) => new(StringComparer.Ordinal)
    {
        ["glyph"] = e.Glyph ?? "", ["element"] = e.Display, ["verb"] = e.Verb ?? "", ["blurb"] = e.Blurb ?? "",
    };

    /// <summary>Load and check <c>presentation/hints.json</c> (packs merge by hint ID).</summary>
    public static HintBook Load(string contentRoot)
    {
        var merged = UiData.Merged(contentRoot, "hints.json");
        var rows = new List<HintDef>();
        var book = new HintBook { Hints = rows };
        if (merged?.Json["hints"] is not JsonObject hints) return book; // no hints: nothing shows
        foreach ((string id, JsonNode? node) in hints)
        {
            string file = $"presentation/hints.json [{id}]";
            if (node is not JsonObject o) { book.Errors.Add($"{file}: must be an object"); continue; }
            foreach ((string key, _) in o)
                if (key is not ("trigger" or "text" or "seconds" or "notes")) book.Errors.Add($"{file}.{key}: unknown field");
            string trigger = UiData.Str(o["trigger"]), text = UiData.Str(o["text"]);
            double seconds = UiData.Num(o["seconds"], 6);
            if (!id.StartsWith("hint/", StringComparison.Ordinal)) book.Errors.Add($"{file}: IDs are 'hint/<name>'");
            if (Array.IndexOf(Triggers, trigger) < 0) book.Errors.Add($"{file}.trigger: '{trigger}' is not a trigger this build watches ({string.Join(", ", Triggers)})");
            if (text.Trim().Length == 0) book.Errors.Add($"{file}.text: empty");
            if (!(seconds > 0 && seconds <= 30)) book.Errors.Add($"{file}.seconds: must be in (0, 30]");
            if (Fields.TryGetValue(trigger, out string[]? allowed))
                foreach (Match m in Hole.Matches(text))
                    if (Array.IndexOf(allowed, m.Groups[1].Value) < 0) book.Errors.Add($"{file}.text: '{{{m.Groups[1].Value}}}' is not a field of {trigger} ({string.Join(", ", allowed)})");
            rows.Add(new HintDef(id, trigger, text, seconds));
        }
        return book;
    }
}

/// <summary>
/// The element text lint (interactions.md §16.10): every element row has a <c>verb</c> and a <c>blurb</c> (cards, Help and
/// the first-element hint show them). Runs in <c>validate</c>, not the loader, so frozen fixture packs still load.
/// </summary>
public static class ElementTextLint
{
    public static List<ValidationIssue> Check(ContentSet c)
    {
        var issues = new List<ValidationIssue>();
        foreach (ElementDef e in c.Elements)
        {
            if (string.IsNullOrWhiteSpace(e.Verb)) issues.Add(new(Severity.Error, "registries/elements.json", $"{e.Id}.verb", "every element needs a verb (cards and Help show \"Display · Verb\")"));
            if (string.IsNullOrWhiteSpace(e.Blurb)) issues.Add(new(Severity.Error, "registries/elements.json", $"{e.Id}.blurb", "every element needs a blurb (Help and the first-element hint)"));
        }
        return issues;
    }
}
