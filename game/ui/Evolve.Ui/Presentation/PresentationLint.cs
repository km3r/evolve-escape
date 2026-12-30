using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Evolve.Core.Content;

namespace Evolve.Ui;

/// <summary>Style keys the client's look code knows (WorldView.Looks.cs reads these lists; the lint checks data against them).</summary>
public static class PresentationStyles
{
    public static readonly string[] Muzzle = ["burst", "cone", "ring", "star", "none"];
    public static readonly string[] Streak = ["bar", "beam", "bolt", "burn", "harpoon"];
    public static readonly string[] Aim = ["chevron", "laser", "cone", "lob"];
    /// <summary>How a cone attack looks (WorldView.Looks.cs, .Streams.cs, .Swing.cs, .Whip.cs).</summary>
    public static readonly string[] Cone = ["wedge", "flame", "spray", "swing", "whip"];
    /// <summary>Impact spark shapes (WorldView.Sparks.cs; interactions.md §16.3).</summary>
    public static readonly string[] Spark = ["tongues", "shard", "fork", "splat"];
}

/// <summary>
/// The presentation lint (N1 Issue 11), run by <c>evolve-runner validate</c> and by dev builds of the client at start-up.
/// Every problem is a <see cref="ValidationIssue"/> (<c>file › field › message</c>):
/// <list type="bullet">
/// <item>parse errors: bad JSON, an unknown (typo'd) field, a wrong type (<see cref="PresentationBook"/>);</item>
/// <item><b>coverage</b>: every weapon, enemy and character, every arena and every implant piece a mutation can mount has a
/// model (an arena: a kit), or says <c>"greybox": true</c>; otherwise it would draw as a plain box (playtest 2026-11-17 G9:
/// "some item or weapon was just an orbiting cube");</item>
/// <item>references: an entry's ID names real content, <c>kit</c> / <c>dirtSet</c> name entries of that kind, weapon looks use
/// known shot shapes and styles, and (given the client folder) every <c>res://</c> file exists.</item>
/// </list>
/// </summary>
public static class PresentationLint
{
    /// <summary>The client's part-rig drivers (ADR-0004 §6, <c>rig-driver/…</c>; game/client/src/WorldView.Rig.cs, WorldView.AttackSources.cs).</summary>
    public static readonly string[] RigDrivers = ["rig-driver/hinge", "rig-driver/gait", "rig-driver/poses", "rig-driver/dock", "rig-driver/limb", "rig-driver/attack-sources"];

    /// <summary>Kinds whose content draws as a model, the presentation folder each lives in, and the field that holds it.</summary>
    private static readonly (string Prefix, string Folder)[] Modelled =
        [("weapon", "weapons"), ("enemy", "enemies"), ("character", "characters"), ("arena", "arenas"), ("implant", "implants")];

    /// <summary>ID prefixes that must name loaded content (a typo'd ID would leave the real one without a model).</summary>
    private static readonly HashSet<string> ContentPrefixes =
        ["weapon", "enemy", "character", "arena", "elite-trait", "wave", "element", "reaction", "feature", "implant"];

    /// <param name="clientDir">The Godot project folder (where <c>res://</c> points); null skips the file checks.</param>
    public static List<ValidationIssue> Check(PresentationBook book, ContentSet content, string? clientDir = null)
    {
        var issues = new List<ValidationIssue>(book.Issues);
        void Error(string file, string field, string msg) => issues.Add(new(Severity.Error, file, field, msg));
        void Warn(string file, string field, string msg) => issues.Add(new(Severity.Warning, file, field, msg));
        void LintDressing(PresentationEntry e, DressingDef s, string file) // docs/art/warehouse-look.md
        {
            if (Array.IndexOf(DressingDef.Outsides, s.Outside) < 0) Error(file, "dressing.outside", $"unknown outside '{s.Outside}' (known: {string.Join(", ", DressingDef.Outsides)})");
            if (s.Pools.Count > DressingDef.MaxPools) Error(file, "dressing.pools", $"{s.Pools.Count} pools; the floor shows at most {DressingDef.MaxPools}");
            Dictionary<string, string>? pieces = e.Kit != null ? book.Entry(e.Kit)?.Pieces : null;
            foreach ((string side, string piece) in s.Edges)
            {
                if (side != DressingDef.Gap && Array.IndexOf(DressingDef.Sides, side) < 0) Error(file, "dressing.edges", $"unknown side '{side}' (known: {string.Join(", ", DressingDef.Sides)})");
                foreach (string one in piece.Split(',', StringSplitOptions.TrimEntries))
                    if (pieces?.ContainsKey(one) != true) Error(file, $"dressing.edges.{side}", $"the kit has no piece '{one}'");
            }
            if (s.Grates.Count > DressingDef.MaxGrates) Error(file, "dressing.grates", $"{s.Grates.Count} grates; the floor shows at most {DressingDef.MaxGrates}");
            ArenaDef? arena = content.HasArena(e.Id) ? content.Arena(e.Id) : null;
            foreach (ArenaObstacleDef o in arena?.Obstacles ?? [])
                if (o.Look == DressingDef.Gap && o.BlocksShots) Error(file, "obstacles", "a gap that stops shots: they would hit thin air (blocksShots: false)");
                else if (o.Look.Length > 0 && o.Look != DressingDef.Gap && pieces?.ContainsKey(o.Look) != true) Error(file, "obstacles", $"the kit has no piece '{o.Look}'");
            if (arena?.Obstacles.Count(o => o.Look == DressingDef.Gap) > DressingDef.MaxGaps) Error(file, "obstacles", $"at most {DressingDef.MaxGaps} gaps");
            for (int i = 0; i < s.Props.Count; i++)
            {
                StageProp p = s.Props[i];
                if (pieces?.ContainsKey(p.Piece) != true) Error(file, $"dressing.props[{i}].piece", $"the kit has no piece '{p.Piece}'");
                if (arena != null && p.Up > -1.5f && Math.Abs(p.X) < arena.Width / 2f && Math.Abs(p.Y) < arena.Depth / 2f && !arena.Obstacles.Any(o => o.Look == DressingDef.Gap && Math.Abs(p.X - o.X) <= o.Width / 2f && Math.Abs(p.Y - o.Y) <= o.Depth / 2f))
                    Error(file, $"dressing.props[{i}]", "inside the play area, where it would look solid but not be: use an arena obstacle");
            }
        }

        // ---- Coverage: everything that draws as a model has one, or is greybox on purpose.
        var needModel = new List<string>();
        needModel.AddRange(content.WeaponList.Select(w => w.Id));
        needModel.AddRange(content.EnemyList.Select(e => e.Id));
        needModel.AddRange(content.CharacterList.Select(c => c.Id));
        needModel.AddRange(content.ArenaList.Select(a => a.Id));
        needModel.AddRange(ImplantPieces(content).Distinct(StringComparer.Ordinal).OrderBy(x => x, StringComparer.Ordinal));
        foreach (string id in needModel)
        {
            PresentationEntry? e = book.Entry(id);
            string prefix = id[..id.IndexOf('/')];
            string field = prefix == "arena" ? "kit" : "model";
            if (e == null)
            {
                string folder = Modelled.First(m => m.Prefix == prefix).Folder;
                Error($"presentation/{folder}/{id[(id.IndexOf('/') + 1)..]}.json", field,
                    $"'{id}' has no presentation entry, so it draws as a plain greybox box (G9); add a {field}, or an entry with \"greybox\": true");
                continue;
            }
            string file = book.FileOf(id)!;
            bool has = prefix == "arena" ? e.Kit != null : e.Model != null;
            if (!has && !e.Greybox)
                Error(file, field, $"'{id}' has no {field}, so it draws as a plain greybox box (G9); add one, or \"greybox\": true");
            if (prefix == "implant" && has && e.Mount == null && !e.Greybox)
                Error(file, "mount", $"'{id}' has a model but no mount, so it is never worn; add a mount, or \"greybox\": true");
        }

        // ---- N1 Issue 24 (§16.3): every element sparks on impact.
        foreach (ElementDef el in content.Elements)
            if (book.Entry(el.Id) is PresentationEntry pe && pe.Spark == null)
                Warn(book.FileOf(el.Id)!, "spark", $"'{el.Id}' has no impact spark (hits that add its stacks show nothing)");

        // ---- Per entry: greybox vs model, IDs, references, files.
        var known = KnownIds(content);
        Dictionary<string, ShotShapeDef> shapes = book.Entry("vfx/shot-shapes")?.Shapes ?? [];
        foreach (PresentationEntry e in book.Entries)
        {
            string file = book.FileOf(e.Id) ?? "(code)";
            int slash = e.Id.IndexOf('/');
            string prefix = slash > 0 ? e.Id[..slash] : "";
            if (slash <= 0) Error(file, "id", $"'{e.Id}' is not a '<kind>/<name>' ID");
            else if (ContentPrefixes.Contains(prefix) && !known.Contains(e.Id))
                Error(file, "id", $"'{e.Id}' is not a loaded content ID (typo? the real one would then have no presentation)");
            if (e.GroundRing is GroundRingDef ring)
            {
                if (!(ring.Radius > 0f)) Error(file, "groundRing.radius", "must be > 0");
                if (!content.Elements.Any(el => el.Id == ring.Element)) Error(file, "groundRing.element", $"unknown element '{ring.Element}'");
            }
            if (e.Greybox && (e.Model != null || e.Kit != null))
                Warn(file, "greybox", $"'{e.Id}' is greybox but has a {(e.Model != null ? "model" : "kit")}; drop \"greybox\" once the art is in");
            if (e.Floor is FloorDef floor && Array.IndexOf(FloorDef.Styles, floor.Style) < 0)
                Error(file, "floor.style", $"unknown floor style '{floor.Style}' (known: {string.Join(", ", FloorDef.Styles)})");
            if (e.Dressing is DressingDef dressing) LintDressing(e, dressing, file);
            if (e.Kit != null && book.Entry(e.Kit)?.Pieces == null)
                Error(file, "kit", $"'{e.Kit}' is not a kit entry (presentation/kits/*.json with \"pieces\")");
            if (e.Rig is RigDef rig) // N1 Issue 9: the part rig's drivers are a client registry; channels come from registries/channels.json
            {
                if (e.Model == null) Error(file, "rig", $"'{e.Id}' has a rig but no model to drive");
                for (int i = 0; i < rig.Drivers.Count; i++)
                {
                    RigDriverDef d = rig.Drivers[i];
                    if (Array.IndexOf(RigDrivers, d.Use) < 0) Error(file, $"rig.drivers[{i}].use", $"unknown rig driver '{d.Use}' (known: {string.Join(", ", RigDrivers)})");
                    foreach (string? ch in new[] { d.From, d.Timer })
                        if (ch != null && !ch.StartsWith("channel/", StringComparison.Ordinal)) Error(file, $"rig.drivers[{i}]", $"'{ch}' is not a channel ID (channel/…)");
                }
            }
            if (e.DirtSet != null && book.Entry(e.DirtSet)?.Dirt == null)
                Error(file, "dirtSet", $"'{e.DirtSet}' is not a dirt set entry (presentation/dirt/*.json with \"dirt\")");
            if (e.Look is WeaponLookDef look)
            {
                if (look.Shot != null && !shapes.ContainsKey(look.Shot))
                    Error(file, "look.shot", $"unknown shot shape '{look.Shot}' (vfx/shot-shapes has: {string.Join(", ", shapes.Keys.OrderBy(k => k, StringComparer.Ordinal))})");
                CheckStyle(look.Muzzle, PresentationStyles.Muzzle, "look.muzzle");
                CheckStyle(look.Streak, PresentationStyles.Streak, "look.streak");
                CheckStyle(look.Aim, PresentationStyles.Aim, "look.aim");
                CheckStyle(look.Cone, PresentationStyles.Cone, "look.cone");
            }
            if (e.Spark is SparkDef spark)
            {
                CheckStyle(spark.Shape, PresentationStyles.Spark, "spark.shape");
                if (spark.Sizes.Length != 3 || spark.Sizes.Any(x => !(x > 0f))) Error(file, "spark.sizes", "needs 3 sizes > 0 (stacks 1-2, 3-4, 5+)");
                if (!(spark.Seconds > 0f && spark.Seconds <= 0.5f)) Error(file, "spark.seconds", "must be in (0, 0.5] (style guide §9)");
            }
            if (e.SparkRules is SparkRulesDef sr && (sr.MinFrames < 4 || sr.MinFrames > 10 || sr.ScreenCap < 1 || sr.FlashReductionGain is <= 0f or > 0.6f))
                Error(file, "sparkRules", "minFrames 4-10, screenCap >= 1, flashReductionGain in (0, 0.6] (§16.3)");
            if (clientDir != null)
                foreach ((string field, string path) in AssetPaths(e))
                {
                    if (!path.StartsWith("res://", StringComparison.Ordinal))
                        Error(file, field, $"'{path}' must be a res:// path under game/client");
                    else if (!File.Exists(Path.Combine(clientDir, path["res://".Length..])))
                        Error(file, field, $"'{path}' is not a file under the client folder (missing or misspelled; it would draw greybox)");
                }

            void CheckStyle(string value, string[] allowed, string field)
            {
                if (Array.IndexOf(allowed, value) < 0) Error(file, field, $"unknown style '{value}' (known: {string.Join(", ", allowed)})");
            }
        }
        return issues;
    }

    /// <summary>The implant piece every implant mutation mounts: <c>implant/&lt;strain&gt;-&lt;slot&gt;</c> (WorldView.Implants.cs).</summary>
    public static IEnumerable<string> ImplantPieces(ContentSet content)
    {
        foreach (MutationDef m in content.MutationList)
            if (m.Kind == MutationKind.Implant && m.Slot != null)
                yield return PieceId(m.Strain, m.Slot);
    }

    public static string PieceId(string strain, string slot) => $"implant/{strain[(strain.IndexOf(':') + 1)..]}-{slot[(slot.IndexOf(':') + 1)..]}";

    private static HashSet<string> KnownIds(ContentSet c)
    {
        var ids = new HashSet<string>(c.AllIds, StringComparer.Ordinal);
        ids.UnionWith(c.Reactions.Select(r => r.Id));
        ids.UnionWith(c.FeatureKinds.Select(k => k.Presentation ?? k.Id));
        // Any strain × body slot is a valid piece (the dev flag --implant-kit wears a whole strain's kit).
        foreach (string strain in c.Tags.Values("strain"))
            foreach (string slot in c.Tags.Values("slot"))
                ids.Add(PieceId(strain, slot));
        return ids;
    }

    private static IEnumerable<(string Field, string Path)> AssetPaths(PresentationEntry e)
    {
        if (e.Model != null) yield return ("model", e.Model);
        if (e.Remnant != null) yield return ("remnant", e.Remnant);
        if (e.Stages != null)
            for (int i = 0; i < e.Stages.Count; i++) yield return ($"stages[{i}].model", e.Stages[i].Model);
        if (e.Sites != null)
            for (int i = 0; i < e.Sites.Count; i++) yield return ($"sites[{i}].model", e.Sites[i].Model);
        if (e.Pieces != null)
            foreach ((string role, string path) in e.Pieces.OrderBy(p => p.Key, StringComparer.Ordinal)) yield return ($"pieces.{role}", path);
    }
}
