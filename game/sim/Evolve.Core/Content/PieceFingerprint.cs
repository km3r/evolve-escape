using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;

namespace Evolve.Core.Content;

/// <summary>
/// One weapon, item, mutation or character as a short hash of what it does: its file's JSON without <c>notes</c>, in a fixed
/// order, plus the hidden weapon parts it names. A rating is stored with it (docs/tech/playtest-tools.md), so the review
/// page can say whether the piece changed since. <see cref="ContentSet.Fingerprint"/> changes with any file, this only
/// with the piece. <c>tools/content-review/content.py</c> computes the same value: change both together.
/// </summary>
public static class PieceFingerprint
{
    private static readonly Dictionary<string, string> Folders = new(StringComparer.Ordinal)
    {
        ["weapon"] = "weapons", ["item"] = "items", ["mutation"] = "mutations", ["character"] = "characters",
    };

    /// <summary>The piece's hash, or null when <paramref name="id"/> isn't a piece of <paramref name="pack"/>.</summary>
    public static string? Of(string contentRoot, string id, string pack = "base")
    {
        if (FileOf(contentRoot, id, pack) is not string file) return null;
        var text = new StringBuilder();
        var parts = new List<string>();
        using (JsonDocument doc = JsonDocument.Parse(File.ReadAllText(file))) Write(doc.RootElement, text, parts);
        foreach (string part in parts.Distinct().OrderBy(p => p, StringComparer.Ordinal))
        {
            if (part == id || FileOf(contentRoot, part, pack) is not string partFile) continue;
            using JsonDocument doc = JsonDocument.Parse(File.ReadAllText(partFile));
            if (doc.RootElement.TryGetProperty("part", out JsonElement p) && p.ValueKind == JsonValueKind.True) Write(doc.RootElement, text, []);
        }
        ulong h = 14695981039346656037UL;
        foreach (byte b in Encoding.UTF8.GetBytes(text.ToString()))
            unchecked { h ^= b; h *= 1099511628211UL; }
        return h.ToString("X16");
    }

    private static string? FileOf(string root, string id, string pack)
    {
        int slash = id.IndexOf('/');
        if (slash <= 0 || !Folders.TryGetValue(id[..slash], out string? folder)) return null;
        string name = id[(slash + 1)..];
        if (name.Length == 0 || name.Any(c => c != '-' && !char.IsAsciiLetterOrDigit(c))) return null; // style/aimed/hard and the like
        string file = Path.Combine(root, pack, folder, name + ".json");
        return File.Exists(file) ? file : null;
    }

    /// <summary>Keys sorted, <c>notes</c> left out, numbers exactly as written; a length before each string keeps it unambiguous.</summary>
    private static void Write(JsonElement e, StringBuilder text, List<string> parts)
    {
        switch (e.ValueKind)
        {
            case JsonValueKind.Object:
                text.Append('{');
                foreach (JsonProperty p in e.EnumerateObject().Where(p => p.Name != "notes").OrderBy(p => p.Name, StringComparer.Ordinal))
                {
                    text.Append(p.Name).Append(':');
                    Write(p.Value, text, parts);
                }
                text.Append('}');
                break;
            case JsonValueKind.Array:
                text.Append('[');
                foreach (JsonElement x in e.EnumerateArray()) { Write(x, text, parts); text.Append(','); }
                text.Append(']');
                break;
            case JsonValueKind.String:
                string s = e.GetString()!;
                text.Append('"').Append(Encoding.UTF8.GetByteCount(s)).Append('"').Append(s);
                if (s.StartsWith("weapon/", StringComparison.Ordinal)) parts.Add(s);
                break;
            case JsonValueKind.Number: text.Append(e.GetRawText()); break;
            case JsonValueKind.True: text.Append('t'); break;
            case JsonValueKind.False: text.Append('f'); break;
            default: text.Append('n'); break;
        }
    }
}
