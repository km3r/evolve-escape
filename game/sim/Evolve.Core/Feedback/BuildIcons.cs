using System;
using System.Collections.Generic;
using Evolve.Core.Content;

namespace Evolve.Core.Feedback;

/// <summary>
/// The pictogram names content may use for build icons (ui-ux §21.1): <c>elements.json</c> <c>glyph</c>,
/// <c>strains/*.json</c> <c>glyph</c>, <c>tags.json</c> value <c>glyph</c>. The client draws each one (its self-test
/// checks every name here resolves); a name not on the list falls back to the display word's first letter, and
/// <c>validate</c> warns about it so a fallback never ships silently. Presentation only: the sim never reads it.
/// </summary>
public static class BuildIcons
{
    public static readonly IReadOnlySet<string> Glyphs = new HashSet<string>(StringComparer.Ordinal)
    {
        // elements
        "flame", "snowflake", "bolt", "bubbles",
        // strains (ui-ux §21.2; pyro ember, hive comb, cardio heart, toxin drop come with their strains)
        "shard", "coil", "fiber", "neuron",
        // families
        "bullet", "blade", "leaf", "gear",
        // mode and mutation kind
        "auto", "aimed", "hybrid", "serum", "implant",
        // reactions (art style guide §5: drawn in the two-colour hex)
        "shards", "burst", "hops", "split-shield", "pulse", "frost-drop",
    };

    /// <summary>Every glyph name in content that the client can't draw (each falls back to a letter).</summary>
    public static List<string> Fallbacks(ContentSet c)
    {
        var list = new List<string>();
        foreach (ElementDef e in c.Elements)
            if (e.Glyph != null && !Glyphs.Contains(e.Glyph)) list.Add($"registries/elements.json [{e.Id}.glyph]: '{e.Glyph}' is not a drawn pictogram; shows the letter {e.Display[0]}");
        foreach (StrainDef s in c.StrainList)
            if (s.Glyph != null && !Glyphs.Contains(s.Glyph)) list.Add($"strains [{s.Id}.glyph]: '{s.Glyph}' is not a drawn pictogram; shows the letter {s.Display[0]}");
        foreach (ReactionDef r in c.Reactions)
            if (r.Glyph != null && !Glyphs.Contains(r.Glyph)) list.Add($"registries/reactions.json [{r.Id}.glyph]: '{r.Glyph}' is not a drawn pictogram; shows a spark");
        foreach (string ns in c.Tags.Namespaces)
            foreach (string v in c.Tags.Values(ns))
                if (c.Tags.Def($"{ns}:{v}") is TagValueDef d && d.Glyph != null && !Glyphs.Contains(d.Glyph))
                    list.Add($"registries/tags.json [{ns}:{v}.glyph]: '{d.Glyph}' is not a drawn pictogram; shows a letter");
        return list;
    }
}
