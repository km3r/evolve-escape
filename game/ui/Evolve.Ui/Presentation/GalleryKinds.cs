using System;
using System.Collections.Generic;
using System.Linq;
using Evolve.Core.Content;

namespace Evolve.Ui;

/// <summary>
/// N1 Issue 13: what the client's content gallery (<c>--gallery &lt;kind&gt;</c>) shows: every ID of a kind that draws as a
/// model, in ID order, paged. Kinds: weapons, enemies (bosses excluded), bosses, characters, implants (every worn piece a
/// mutation mounts, plus any implant presentation entry). Singular names work too.
/// </summary>
public static class GalleryKinds
{
    public static readonly string[] Names = ["weapons", "enemies", "bosses", "characters", "implants"];

    /// <summary>IDs per page (6 × 4).</summary>
    public const int Columns = 6, Rows = 4, PerPage = Columns * Rows;

    /// <summary>The canonical kind for a name ("weapon" → "weapons"), or null.</summary>
    public static string? Normalize(string kind)
    {
        string k = kind.Trim().ToLowerInvariant();
        string? hit = Names.FirstOrDefault(n => n == k || n.TrimEnd('s') == k || (n == "enemies" && k == "enemy") || (n == "bosses" && k == "boss"));
        return hit;
    }

    /// <summary>Every ID of the kind, sorted; empty for an unknown kind.</summary>
    public static List<string> Ids(ContentSet content, PresentationBook? book, string kind)
    {
        IEnumerable<string> ids = Normalize(kind) switch
        {
            "weapons" => content.WeaponList.Select(w => w.Id),
            "enemies" => content.EnemyList.Where(e => e.Boss == null).Select(e => e.Id),
            "bosses" => content.EnemyList.Where(e => e.Boss != null).Select(e => e.Id),
            "characters" => content.CharacterList.Select(c => c.Id),
            "implants" => PresentationLint.ImplantPieces(content)
                .Concat(book?.Entries.Where(e => e.Id.StartsWith("implant/", StringComparison.Ordinal)).Select(e => e.Id) ?? []),
            _ => [],
        };
        return ids.Distinct(StringComparer.Ordinal).OrderBy(x => x, StringComparer.Ordinal).ToList();
    }

    public static int PageCount(int count) => Math.Max(1, (count + PerPage - 1) / PerPage);

    /// <summary>The IDs on a page (0-based, clamped).</summary>
    public static List<string> Page(List<string> ids, int page) =>
        ids.Skip(Math.Clamp(page, 0, PageCount(ids.Count) - 1) * PerPage).Take(PerPage).ToList();
}
