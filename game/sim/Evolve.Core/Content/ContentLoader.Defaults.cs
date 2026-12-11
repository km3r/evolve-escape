using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Evolve.Core.Content;

public static partial class ContentLoader
{
    private const string DefaultsFile = "presentation/defaults.json";

    /// <summary>
    /// Merge every pack's <c>presentation/defaults.json</c> (N1 Issue 10): later packs replace top-level fields. Null when
    /// no pack has one (the caller then uses <see cref="DefaultsDef.Legacy"/>).
    /// </summary>
    private static DefaultsDef? ReadDefaults(string root, IEnumerable<string> packs, ValidationReport report)
    {
        JsonObject? merged = null;
        foreach (string pack in packs)
        {
            string path = Path.Combine(root, pack, "presentation", "defaults.json");
            if (!File.Exists(path)) continue;
            string rel = Rel(root, path);
            try
            {
                if (JsonNode.Parse(File.ReadAllText(path)) is not JsonObject obj)
                {
                    report.Error(rel, "", "must be a JSON object");
                    continue;
                }
                merged ??= new JsonObject();
                foreach ((string key, JsonNode? value) in obj.ToList())
                {
                    obj.Remove(key);
                    merged[key] = value;
                }
            }
            catch (JsonException ex)
            {
                report.Error(rel, "$", CleanMessage(ex.Message));
            }
        }
        if (merged == null) return null;
        try
        {
            return merged.Deserialize<DefaultsDef>(Json) ?? new DefaultsDef();
        }
        catch (JsonException ex)
        {
            report.Error(DefaultsFile, ex.Path ?? "$", CleanMessage(ex.Message));
            return new DefaultsDef();
        }
    }

    /// <summary>The lookups the defaults check needs, by ID kind (the prefix before the slash).</summary>
    private sealed record DefaultsLookups(IReadOnlyDictionary<string, Func<string, bool>> Kinds);

    /// <summary>
    /// Every ID in <c>defaults.json</c> must exist as its kind (QA 10-03). The core fields are required; the scene sections
    /// (crowd, aim sheet, lineup, bench) are checked only where filled in.
    /// </summary>
    private static void ValidateDefaults(DefaultsDef d, DefaultsLookups look, ValidationReport report)
    {
        void Id(string field, string? id, string kind, bool required)
        {
            if (string.IsNullOrEmpty(id))
            {
                if (required) report.Error(DefaultsFile, field, $"needs a {kind}/… ID");
                return;
            }
            if (!id.StartsWith(kind + "/", StringComparison.Ordinal)) report.Error(DefaultsFile, field, $"'{id}' is not a {kind}/… ID");
            else if (!look.Kinds[kind](id)) report.Error(DefaultsFile, field, $"unknown {kind} '{id}'");
        }
        void Ids(string field, string[] ids, string kind, bool required)
        {
            if (ids.Length == 0 && required) report.Error(DefaultsFile, field, $"needs at least one {kind}/… ID");
            for (int i = 0; i < ids.Length; i++) Id($"{field}[{i}]", ids[i], kind, true);
        }

        Id("weapon", d.Weapon, "weapon", true);
        Id("run", d.Run, "run", true);
        Id("wave", d.Wave, "wave", true);
        Id("arena", d.Arena, "arena", true);
        Id("demoEnemy", d.DemoEnemy, "enemy", true);
        Ids("botWeapons", d.BotWeapons, "weapon", true);
        Id("economyRun", d.EconomyRun, "run", true);

        Ids("crowd.weapons", d.Crowd.Weapons, "weapon", false);
        Id("crowd.enemy", d.Crowd.Enemy, "enemy", false);
        Id("crowd.artCharacter", d.Crowd.ArtCharacter, "character", false);
        Id("crowd.artEnemy", d.Crowd.ArtEnemy, "enemy", false);

        Ids("aimSheet.weapons", d.AimSheet.Weapons, "weapon", false);
        Id("aimSheet.enemy", d.AimSheet.Enemy, "enemy", false);
        Id("aimSheet.arena", d.AimSheet.Arena, "arena", false);

        Id("lineup.statusEnemy", d.Lineup.StatusEnemy, "enemy", false);
        Id("lineup.stagedEnemy", d.Lineup.StagedEnemy, "enemy", false);

        Id("bench.run", d.Bench.Run, "run", false);
        Ids("bench.characters", d.Bench.Characters, "character", false);
        for (int p = 0; p < d.Bench.Builds.Length; p++) Ids($"bench.builds[{p}]", d.Bench.Builds[p], "weapon", false);
        for (int p = 0; p < d.Bench.Implants.Length; p++) Ids($"bench.implants[{p}]", d.Bench.Implants[p], "mutation", false);
        Ids("bench.serums", d.Bench.Serums, "mutation", false);
        Ids("bench.items", d.Bench.Items, "item", false);
        Id("bench.boss", d.Bench.Boss, "enemy", false);
    }

    /// <summary>Slot roles (N1 Issue 10): unique IDs with a display word; with none registered, the legacy rows.</summary>
    private static IReadOnlyList<SlotRoleDef> BuildSlotRoles(SortedDictionary<string, (SlotRoleDef Def, string File)> defs, ValidationReport report)
    {
        if (defs.Count == 0) return SlotRoleDef.Legacy;
        foreach ((SlotRoleDef r, string file) in defs.Values)
        {
            if (!r.Id.StartsWith("slot-role/", StringComparison.Ordinal)) report.Error(file, $"slotRoles[{r.Id}].id", "must start with 'slot-role/'");
            if (string.IsNullOrWhiteSpace(r.Display)) report.Error(file, $"slotRoles[{r.Id}].display", "must not be empty");
        }
        return defs.Values.Select(d => d.Def).ToList();
    }
}
