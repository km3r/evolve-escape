using System.Collections.Generic;
using Evolve.Core.Content;

namespace Evolve.Ui;

/// <summary>
/// Icon coverage (N1 Issue 11; ui-ux §21): everything the build strip and cards draw as a pictogram (elements, strains,
/// reactions, and the <c>mode:</c>, <c>family:</c> and <c>mutation:</c> tags) names a glyph in <c>presentation/glyphs.json</c>.
/// A gap falls back to a letter, a dot or a spark (ui-ux §21.1), so each is a named warning, not an error.
/// </summary>
public static class IconCoverage
{
    /// <summary>Tag namespaces drawn as a glyph (BuildIcons.cs); the others draw as words or colour.</summary>
    public static readonly string[] GlyphNamespaces = ["mode", "family", "mutation"];

    public static List<ValidationIssue> Check(GlyphIndex glyphs, ContentSet c)
    {
        var issues = new List<ValidationIssue>();
        void Need(string file, string id, string? glyph, string fallback)
        {
            if (string.IsNullOrEmpty(glyph))
                issues.Add(new(Severity.Warning, file, $"{id}.glyph", $"no glyph; shows {fallback}"));
            else if (!glyphs.Has(glyph))
                issues.Add(new(Severity.Warning, file, $"{id}.glyph", $"'{glyph}' is not in presentation/glyphs.json; shows {fallback}"));
        }
        foreach (ElementDef e in c.Elements) Need("registries/elements.json", e.Id, e.Glyph, "a plain dot");
        foreach (StrainDef s in c.StrainList) Need($"strains/{s.Id[(s.Id.IndexOf('/') + 1)..]}.json", s.Id, s.Glyph, "a letter");
        foreach (MutationDef m in c.MutationList)
            if (m.Kind == MutationKind.Serum) Need($"mutations/{m.Id[(m.Id.IndexOf('/') + 1)..]}.json", m.Id, m.Glyph, "the serum mark");
        foreach (ItemDef i in c.ItemList)
            if (i.Glyph != null) Need($"items/{i.Id[(i.Id.IndexOf('/') + 1)..]}.json", i.Id, i.Glyph, "the item mark");
        foreach (ReactionDef r in c.Reactions) Need("registries/reactions.json", r.Id, r.Glyph, "a spark");
        foreach (string ns in GlyphNamespaces)
            foreach (string v in c.Tags.Values(ns))
                Need("registries/tags.json", $"{ns}:{v}", c.Tags.Def($"{ns}:{v}")?.Glyph, "a letter");
        foreach (BiomeDef b in c.BiomeList)
            foreach (BiomeCardLine line in b.Arrival?.Card ?? [])
                Need($"biomes/{b.Id[(b.Id.IndexOf('/') + 1)..]}.json", $"{b.Id} arrival card", line.Icon, "nothing");
        return issues;
    }
}
