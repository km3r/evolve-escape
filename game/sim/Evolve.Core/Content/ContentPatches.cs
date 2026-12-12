using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace Evolve.Core.Content;

/// <summary>
/// One numeric change to content data, applied while it loads (playtest tuning; docs/tech/playtest-tools.md). The data
/// files never change: the loader patches each file's JSON in memory before reading it, the patched set gets its own
/// fingerprint, and replays carry the patches so they verify against the same numbers.
/// </summary>
/// <remarks>
/// <para><see cref="Files"/>: a path relative to the pack folder, <c>*</c> matching within one path segment
/// (<c>weapons/*.json</c>, <c>registries/progression.json</c>). Every pack is searched.</para>
/// <para><see cref="Path"/>: dot-separated steps into the JSON: a property name, an array index, <c>*</c> (every element
/// or property) or <c>[field=value]</c> (the array elements whose <c>field</c> equals <c>value</c>), e.g.
/// <c>stats.damage</c>, <c>difficulties.[id=difficulty/hard].budgetMultiplier</c>, <c>playerMultiplier.*</c>.</para>
/// <para>A patch that changes nothing in the whole load is an error (a typo must never look like a no-op).</para>
/// </remarks>
public sealed record ContentPatch
{
    public required string Files { get; init; }
    public required string Path { get; init; }
    /// <summary><c>mul</c> (default), <c>add</c> or <c>set</c>.</summary>
    public string Op { get; init; } = "mul";
    public required double Value { get; init; }
    /// <summary>Round the result to a whole number (integer fields such as counts and ticks).</summary>
    public bool Round { get; init; }

    public static readonly string[] Ops = ["mul", "add", "set"];

    /// <summary>A short line for logs and HUDs: <c>weapons/*.json stats.damage ×1.2</c>.</summary>
    public override string ToString() =>
        $"{Files} {Path} {Op switch { "add" => Value >= 0 ? "+" : "", "set" => "=", _ => "×" }}{Value.ToString("0.###", CultureInfo.InvariantCulture)}{(Round ? " (round)" : "")}";

    /// <summary>
    /// Parse the compact CLI form <c>files:path=value</c>, <c>files:path+=value</c> (add), <c>files:path:=value</c> (set);
    /// a trailing <c>~</c> on the value rounds. Returns null with <paramref name="error"/> on a bad spec.
    /// </summary>
    public static ContentPatch? Parse(string spec, out string? error)
    {
        error = null;
        int colon = spec.IndexOf(':');
        int eq = spec.IndexOf('=', Math.Max(colon, 0));
        if (colon <= 0 || eq <= colon + 1)
        {
            error = $"'{spec}': expected <files>:<path>=<value> (e.g. weapons/*.json:stats.damage=1.2)";
            return null;
        }
        string files = spec[..colon], path = spec[(colon + 1)..eq], value = spec[(eq + 1)..];
        string op = "mul";
        if (path.EndsWith('+')) { op = "add"; path = path[..^1]; }
        else if (path.EndsWith(':')) { op = "set"; path = path[..^1]; }
        bool round = value.EndsWith('~');
        if (round) value = value[..^1];
        if (!double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out double v) || double.IsNaN(v) || double.IsInfinity(v))
        {
            error = $"'{spec}': '{value}' is not a number";
            return null;
        }
        return new ContentPatch { Files = files, Path = path, Op = op, Value = v, Round = round };
    }

    /// <summary>Why this patch can't be applied at all (bad op, empty path), or null.</summary>
    public string? Problem()
    {
        if (!Ops.Contains(Op)) return $"op '{Op}' must be one of {string.Join(", ", Ops)}";
        if (string.IsNullOrWhiteSpace(Files) || string.IsNullOrWhiteSpace(Path)) return "files and path are required";
        if (double.IsNaN(Value) || double.IsInfinity(Value)) return "value must be a finite number";
        return null;
    }

    internal bool MatchesFile(string packRelative)
    {
        string pattern = "^" + Regex.Escape(Files.Replace('\\', '/')).Replace("\\*", "[^/]*") + "$";
        return Regex.IsMatch(packRelative, pattern, RegexOptions.CultureInvariant);
    }

    /// <summary>Apply to one parsed file. Returns how many numbers changed; non-numeric targets add to <paramref name="problems"/>.</summary>
    internal int Apply(JsonNode root, List<string> problems)
    {
        int hits = 0;
        string[] steps = Path.Split('.', StringSplitOptions.RemoveEmptyEntries);
        Walk(root, null, null, -1, steps, 0, ref hits, problems);
        return hits;
    }

    private void Walk(JsonNode? node, JsonNode? parent, string? key, int index, string[] steps, int at, ref int hits, List<string> problems)
    {
        if (node == null) return;
        if (at == steps.Length)
        {
            if (node is not JsonValue v || v.GetValueKind() != JsonValueKind.Number)
            {
                problems.Add($"'{Path}' reaches a {node.GetValueKind().ToString().ToLowerInvariant()}, not a number");
                return;
            }
            double before = double.Parse(v.ToJsonString(), NumberStyles.Float, CultureInfo.InvariantCulture); // an earlier patch may have left a long or double node
            double after = Op switch { "add" => before + Value, "set" => Value, _ => before * Value };
            if (Round) after = Math.Round(after, MidpointRounding.AwayFromZero);
            JsonNode replacement = after == Math.Floor(after) && Math.Abs(after) < 9e15 ? JsonValue.Create((long)after) : JsonValue.Create(after);
            if (parent is JsonObject o) o[key!] = replacement;
            else if (parent is JsonArray a) a[index] = replacement;
            hits++;
            return;
        }
        string step = steps[at];
        if (step == "*")
        {
            if (node is JsonObject o)
                foreach (string k in o.Select(p => p.Key).ToList()) Walk(o[k], o, k, -1, steps, at + 1, ref hits, problems);
            else if (node is JsonArray a)
                for (int i = 0; i < a.Count; i++) Walk(a[i], a, null, i, steps, at + 1, ref hits, problems);
            return;
        }
        if (step.StartsWith('[') && step.EndsWith(']') && step.IndexOf('=') is int eq && eq > 1)
        {
            if (node is not JsonArray arr) return;
            string field = step[1..eq], want = step[(eq + 1)..^1];
            for (int i = 0; i < arr.Count; i++)
                if (arr[i] is JsonObject el && el[field] is JsonValue fv && fv.ToString() == want) Walk(el, arr, null, i, steps, at + 1, ref hits, problems);
            return;
        }
        if (node is JsonObject obj) { if (obj.TryGetPropertyValue(step, out JsonNode? child)) Walk(child, obj, step, -1, steps, at + 1, ref hits, problems); }
        else if (node is JsonArray list && int.TryParse(step, NumberStyles.Integer, CultureInfo.InvariantCulture, out int n) && n >= 0 && n < list.Count)
            Walk(list[n], list, null, n, steps, at + 1, ref hits, problems);
    }

    /// <summary>A stable text for fingerprints and logs (one patch per line, in order).</summary>
    public static string Describe(IReadOnlyList<ContentPatch> patches)
    {
        var sb = new StringBuilder();
        foreach (ContentPatch p in patches)
            sb.Append(p.Files).Append('|').Append(p.Path).Append('|').Append(p.Op).Append('|')
              .Append(p.Value.ToString("R", CultureInfo.InvariantCulture)).Append('|').Append(p.Round ? '1' : '0').Append('\n');
        return sb.ToString();
    }
}

public static partial class ContentLoader
{
    /// <summary>The patches of the load running on this thread (null = none). Set only inside <see cref="Load"/>.</summary>
    [ThreadStatic] private static PatchState? _patching;

    private sealed class PatchState(IReadOnlyList<ContentPatch> patches)
    {
        public readonly IReadOnlyList<ContentPatch> Patches = patches;
        public readonly int[] Hits = new int[patches.Count];
    }

    /// <summary>The file's text with this load's patches applied (unchanged when none match it).</summary>
    private static string Patched(string rel, string text, ValidationReport report)
    {
        if (_patching is not PatchState st) return text;
        int slash = rel.IndexOf('/');
        string inPack = slash >= 0 ? rel[(slash + 1)..] : rel;
        List<int>? matching = null;
        for (int i = 0; i < st.Patches.Count; i++)
            if (st.Patches[i].MatchesFile(inPack)) (matching ??= []).Add(i);
        if (matching == null) return text;
        JsonNode? root;
        try { root = JsonNode.Parse(text); }
        catch (JsonException) { return text; } // the real read reports the syntax error
        if (root == null) return text;
        foreach (int i in matching)
        {
            var problems = new List<string>();
            st.Hits[i] += st.Patches[i].Apply(root, problems);
            foreach (string p in problems) report.Error(rel, "tuning", $"{st.Patches[i]}: {p}");
        }
        return root.ToJsonString();
    }

    /// <summary>After the load: every patch must have changed something.</summary>
    private static void CheckPatches(ValidationReport report)
    {
        if (_patching is not PatchState st) return;
        for (int i = 0; i < st.Patches.Count; i++)
        {
            if (st.Patches[i].Problem() is string why) report.Error("tuning", $"patches[{i}]", $"{st.Patches[i]}: {why}");
            else if (st.Hits[i] == 0) report.Error("tuning", $"patches[{i}]", $"{st.Patches[i]}: matched no number in any content file");
        }
    }

    /// <summary>The untuned fingerprint when there are no patches; otherwise it mixes in the patch list.</summary>
    private static string TunedFingerprint(string fingerprint)
    {
        if (_patching is not PatchState st || st.Patches.Count == 0) return fingerprint;
        ulong h = ulong.Parse(fingerprint, NumberStyles.HexNumber, CultureInfo.InvariantCulture);
        foreach (char c in "tuning\n" + ContentPatch.Describe(st.Patches))
            unchecked { h ^= c; h *= 1099511628211UL; }
        return h.ToString("X16");
    }
}
