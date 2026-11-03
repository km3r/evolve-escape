using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Evolve.Core.Content;

/// <summary>Result of loading a content folder. <see cref="Content"/> is null when there are errors.</summary>
public sealed record LoadResult(ContentSet? Content, ValidationReport Report)
{
    public bool Ok => Content != null && !Report.HasErrors;
}

/// <summary>
/// Loads content packs from disk (ADR-0003): <c>manifest.json</c> → each pack's <c>pack.json</c>, registries and
/// content folders. Never throws for bad content: every problem goes into the <see cref="ValidationReport"/>.
/// </summary>
public static class ContentLoader
{
    public const int SupportedContentFormat = 1;
    public const int SupportedManifestFormat = 1;

    internal static readonly JsonSerializerOptions Json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        ReadCommentHandling = JsonCommentHandling.Disallow,
        AllowTrailingCommas = false,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, allowIntegerValues: false) },
    };

    /// <summary>Content folders a pack may contain, and the ID kind each one holds.</summary>
    private static readonly Dictionary<string, string> KindFolders = new()
    {
        ["weapons"] = "weapon",
        ["enemies"] = "enemy",
        ["items"] = "item",
    };

    /// <summary>Stat roles the damage formula can't work without.</summary>
    private static readonly StatRole[] RequiredRoles =
        [StatRole.Damage, StatRole.CritChance, StatRole.CritMultiplier, StatRole.AttackSpeed];

    /// <summary>Folders that are part of the format but not content kinds (or not supported yet, which is a warning).</summary>
    private static readonly HashSet<string> NonContentFolders = ["registries", "presentation", "schemas"];

    public static LoadResult Load(string contentRoot)
    {
        var report = new ValidationReport();
        string root = Path.GetFullPath(contentRoot);
        string manifestPath = Path.Combine(root, "manifest.json");

        ManifestDef? manifest = Read<ManifestDef>(manifestPath, root, report);
        if (manifest == null) return new LoadResult(null, report);
        if (manifest.Format != SupportedManifestFormat)
            report.Error("manifest.json", "format", $"unsupported manifest format {manifest.Format} (supported: {SupportedManifestFormat})");

        var tags = new TagRegistry();
        var weapons = new SortedDictionary<string, WeaponDef>(StringComparer.Ordinal);
        var enemies = new SortedDictionary<string, EnemyDef>(StringComparer.Ordinal);
        var items = new SortedDictionary<string, ItemDef>(StringComparer.Ordinal);
        var weaponFiles = new Dictionary<string, string>();
        var enemyFiles = new Dictionary<string, string>();
        var itemFiles = new Dictionary<string, string>();
        var statDefs = new List<(StatDef Stat, string File)>();
        var damageRules = new DamageRulesDef();
        var loadedPacks = new List<string>();

        // Pass 1: packs, registries and raw content.
        foreach (string packName in manifest.Packs)
        {
            string packDir = Path.Combine(root, packName);
            if (!Directory.Exists(packDir))
            {
                report.Error("manifest.json", "packs", $"pack folder '{packName}' not found");
                continue;
            }

            PackDef? pack = Read<PackDef>(Path.Combine(packDir, "pack.json"), root, report);
            if (pack == null) continue;
            if (pack.Id != packName) report.Error(Rel(root, packDir, "pack.json"), "id", $"pack id '{pack.Id}' must match its folder name '{packName}'");
            if (pack.ContentFormat != SupportedContentFormat)
                report.Error(Rel(root, packDir, "pack.json"), "contentFormat", $"unsupported content format {pack.ContentFormat} (supported: {SupportedContentFormat})");
            foreach (string dep in pack.DependsOn)
                if (!loadedPacks.Contains(dep))
                    report.Error(Rel(root, packDir, "pack.json"), "dependsOn", $"depends on '{dep}', which must load earlier in manifest.json");
            loadedPacks.Add(packName);

            string tagsPath = Path.Combine(packDir, "registries", "tags.json");
            if (File.Exists(tagsPath))
            {
                TagRegistryDef? reg = Read<TagRegistryDef>(tagsPath, root, report);
                if (reg != null)
                    foreach (TagNamespaceDef ns in reg.Namespaces)
                        foreach (TagValueDef v in ns.Values)
                            tags.Add(ns.Namespace, v.Id);
            }

            string statsPath = Path.Combine(packDir, "registries", "stats.json");
            if (File.Exists(statsPath))
            {
                StatRegistryDef? reg = Read<StatRegistryDef>(statsPath, root, report);
                if (reg != null)
                {
                    foreach (StatDef s in reg.Stats) statDefs.Add((s, Rel(root, statsPath)));
                    if (reg.DamageRules != null) damageRules = reg.DamageRules; // later packs override
                }
            }

            foreach (string dir in Directory.GetDirectories(packDir).OrderBy(d => d, StringComparer.Ordinal))
            {
                string folder = Path.GetFileName(dir);
                if (NonContentFolders.Contains(folder)) continue;
                if (!KindFolders.TryGetValue(folder, out string? kind))
                {
                    report.Warn(Rel(root, dir), "", $"content folder '{folder}' is not a supported kind yet; skipped");
                    continue;
                }

                foreach (string file in Directory.GetFiles(dir, "*.json").OrderBy(f => f, StringComparer.Ordinal))
                {
                    string rel = Rel(root, file);
                    string expectedId = kind + "/" + Path.GetFileNameWithoutExtension(file);
                    switch (kind)
                    {
                        case "weapon":
                            AddItem(Read<WeaponDef>(file, root, report), w => w.Id, w => w.Override, expectedId, rel, weapons, weaponFiles, report);
                            break;
                        case "enemy":
                            AddItem(Read<EnemyDef>(file, root, report), e => e.Id, e => e.Override, expectedId, rel, enemies, enemyFiles, report);
                            break;
                        case "item":
                            AddItem(Read<ItemDef>(file, root, report), i => i.Id, i => i.Override, expectedId, rel, items, itemFiles, report);
                            break;
                    }
                }
            }
        }

        // Pass 2: everything that needs the full picture (tags, references, rules).
        Stats.StatRegistry stats = BuildStats(statDefs, damageRules, tags, report);
        foreach (WeaponDef w in weapons.Values) ValidateWeapon(w, weaponFiles[w.Id], tags, weapons, report);
        foreach (EnemyDef e in enemies.Values) ValidateEnemy(e, enemyFiles[e.Id], tags, report);
        foreach (ItemDef i in items.Values) ValidateItem(i, itemFiles[i.Id], tags, stats, report);

        if (report.HasErrors) return new LoadResult(null, report);
        return new LoadResult(new ContentSet(tags, stats, loadedPacks, weapons, enemies, items, Fingerprint(root, manifest.Packs)), report);
    }

    private static Stats.StatRegistry BuildStats(List<(StatDef Stat, string File)> defs, DamageRulesDef rules, TagRegistry tags, ValidationReport report)
    {
        var seen = new Dictionary<string, string>();
        var roles = new Dictionary<StatRole, string>();
        var families = new Dictionary<string, string>();
        var valid = new List<StatDef>();

        foreach ((StatDef s, string file) in defs)
        {
            string field = $"stats[{s.Id}]";
            if (!s.Id.StartsWith("stat/", StringComparison.Ordinal) || s.Id.Length <= 5)
                report.Error(file, field, $"stat id '{s.Id}' must look like stat/<name>");
            if (seen.TryGetValue(s.Id, out string? first))
            {
                report.Error(file, field, $"'{s.Id}' is already defined in {first}");
                continue;
            }
            seen[s.Id] = file;
            if (!(s.Min <= s.Default && s.Default <= s.Max))
                report.Error(file, field, $"needs min <= default <= max (got {s.Min} / {s.Default} / {s.Max})");

            if (s.Role == StatRole.FamilyDamage)
            {
                if (s.FamilyTag == null || !s.FamilyTag.StartsWith("family:", StringComparison.Ordinal) || !tags.Contains(s.FamilyTag))
                    report.Error(file, field, $"role familyDamage needs a valid familyTag (got '{s.FamilyTag}')");
                else if (!families.TryAdd(s.FamilyTag, s.Id))
                    report.Error(file, field, $"{s.FamilyTag} already has a family stat ({families[s.FamilyTag]})");
            }
            else
            {
                if (s.FamilyTag != null) report.Error(file, field, "familyTag is only allowed with role familyDamage");
                if (s.Role != StatRole.None && !roles.TryAdd(s.Role, s.Id))
                    report.Error(file, field, $"role {s.Role} is already taken by {roles[s.Role]}");
            }
            valid.Add(s);
        }

        foreach (StatRole role in RequiredRoles)
            if (!roles.ContainsKey(role))
                report.Error("registries/stats.json", "stats", $"the damage formula needs a stat with role '{JsonNamingPolicy.CamelCase.ConvertName(role.ToString())}'");

        if (rules.ArmorConstant <= 0) report.Error("registries/stats.json", "damageRules.armorConstant", "must be > 0");
        if (rules.MinDamage < 0) report.Error("registries/stats.json", "damageRules.minDamage", "must be >= 0");
        return new Stats.StatRegistry(valid, rules);
    }

    private static void ValidateItem(ItemDef item, string file, TagRegistry tags, Stats.StatRegistry stats, ValidationReport report)
    {
        ValidateTags(item.Tags, file, tags, report);
        if (item.Price < 0) report.Error(file, "price", "must be >= 0");
        ValidateModifiers(item.Modifiers, "modifiers", file, tags, stats, report);
    }

    private static void ValidateModifiers(ModifierDef[] mods, string field, string file, TagRegistry tags, Stats.StatRegistry stats, ValidationReport report)
    {
        for (int i = 0; i < mods.Length; i++)
        {
            ModifierDef m = mods[i];
            string f = $"{field}[{i}]";
            if (!stats.Contains(m.Stat)) report.Error(file, $"{f}.stat", $"unknown stat '{m.Stat}' (add it to registries/stats.json first)");
            if (!float.IsFinite(m.Value)) report.Error(file, $"{f}.value", "must be a finite number");
            if (m.Filter == null) continue;
            CheckFilterTags(m.Filter.All, $"{f}.filter.all", file, tags, report);
            CheckFilterTags(m.Filter.Any, $"{f}.filter.any", file, tags, report);
            CheckFilterTags(m.Filter.None, $"{f}.filter.none", file, tags, report);
        }
    }

    private static void CheckFilterTags(string[] filterTags, string field, string file, TagRegistry tags, ValidationReport report)
    {
        for (int i = 0; i < filterTags.Length; i++)
            if (!tags.Contains(filterTags[i]))
                report.Error(file, $"{field}[{i}]", $"unknown tag '{filterTags[i]}'");
    }

    private static void AddItem<T>(T? item, Func<T, string> id, Func<T, bool> isOverride, string expectedId, string rel,
                                   SortedDictionary<string, T> items, Dictionary<string, string> files, ValidationReport report)
        where T : class
    {
        if (item == null) return;
        string itemId = id(item);
        if (itemId != expectedId)
        {
            report.Error(rel, "id", $"id '{itemId}' must match the file path ('{expectedId}')");
            return;
        }
        if (items.ContainsKey(itemId) && !isOverride(item))
        {
            report.Error(rel, "id", $"'{itemId}' is already defined in {files[itemId]}; set \"override\": true in a later pack to replace it");
            return;
        }
        items[itemId] = item;
        files[itemId] = rel;
    }

    private static void ValidateWeapon(WeaponDef w, string file, TagRegistry tags, SortedDictionary<string, WeaponDef> weapons, ValidationReport report)
    {
        ValidateTags(w.Tags, file, tags, report);
        RequireCount(w.Tags, "mode", 1, 1, file, report);
        RequireCount(w.Tags, "tier", 1, 1, file, report);
        RequireCount(w.Tags, "delivery", 1, 2, file, report);
        bool evolved = w.Tags.Contains("tier:evolved");
        RequireCount(w.Tags, "family", 1, evolved ? 2 : 1, file, report);
        RequireCount(w.Tags, "element", 0, evolved ? 2 : 1, file, report);
        if (w.Tags.Contains("mode:hybrid") && !evolved) report.Error(file, "tags", "mode:hybrid is only allowed on tier:evolved weapons");

        if (w.Stats.Damage <= 0) report.Error(file, "stats.damage", "must be > 0");
        if (w.Stats.AttacksPerSecond <= 0) report.Error(file, "stats.attacksPerSecond", "must be > 0");
        if (w.Stats.Range <= 0) report.Error(file, "stats.range", "must be > 0");
        if (w.Stats.ProjectileSpeed <= 0) report.Error(file, "stats.projectileSpeed", "must be > 0");
        if (w.Stats.ProcCoefficient is < 0 or > 1) report.Error(file, "stats.procCoefficient", "must be between 0 and 1");
        if (w.Price < 0) report.Error(file, "price", "must be >= 0");

        // Recipe-graph rules (ADR-0003 §6.4): Evolved weapons never fuse again, so they can't be partners or have partners.
        if (evolved && w.FusesWith.Length > 0)
            report.Error(file, "fusesWith", "an Evolved weapon (tier:evolved) can't fuse again, so it can't list fusion partners");
        for (int i = 0; i < w.FusesWith.Length; i++)
        {
            if (!weapons.TryGetValue(w.FusesWith[i], out WeaponDef? partner))
                report.Error(file, $"fusesWith[{i}]", $"unknown weapon '{w.FusesWith[i]}'");
            else if (partner.Tags.Contains("tier:evolved"))
                report.Error(file, $"fusesWith[{i}]", $"'{partner.Id}' is an Evolved weapon and can't be a fusion parent");
        }
    }

    private static void ValidateEnemy(EnemyDef e, string file, TagRegistry tags, ValidationReport report)
    {
        ValidateTags(e.Tags, file, tags, report);
        if (e.Stats.Hp <= 0) report.Error(file, "stats.hp", "must be > 0");
        if (e.Stats.Radius <= 0) report.Error(file, "stats.radius", "must be > 0");
        if (e.Stats.MoveSpeed < 0) report.Error(file, "stats.moveSpeed", "must be >= 0");
        if (e.ThreatCost < 0) report.Error(file, "threatCost", "must be >= 0");
    }

    private static void ValidateTags(string[] itemTags, string file, TagRegistry tags, ValidationReport report)
    {
        for (int i = 0; i < itemTags.Length; i++)
        {
            string tag = itemTags[i];
            if (!TagRegistry.TrySplit(tag, out string ns, out _))
                report.Error(file, $"tags[{i}]", $"'{tag}' is not a namespaced tag (expected namespace:value)");
            else if (!tags.HasNamespace(ns))
                report.Error(file, $"tags[{i}]", $"unknown tag namespace '{ns}' in '{tag}'");
            else if (!tags.Contains(tag))
                report.Error(file, $"tags[{i}]", $"unknown tag '{tag}' (add it to registries/tags.json first)");
        }
    }

    private static void RequireCount(string[] itemTags, string ns, int min, int max, string file, ValidationReport report)
    {
        int n = itemTags.Count(t => t.StartsWith(ns + ":", StringComparison.Ordinal));
        if (n < min || n > max)
            report.Error(file, "tags", min == max ? $"needs exactly {min} '{ns}:' tag (has {n})" : $"needs {min}-{max} '{ns}:' tags (has {n})");
    }

    private static T? Read<T>(string path, string root, ValidationReport report) where T : class
    {
        string rel = Rel(root, path);
        if (!File.Exists(path))
        {
            report.Error(rel, "", "file not found");
            return null;
        }
        try
        {
            T? value = JsonSerializer.Deserialize<T>(File.ReadAllText(path), Json);
            if (value == null) report.Error(rel, "", "file is empty or null");
            return value;
        }
        catch (JsonException ex)
        {
            report.Error(rel, ex.Path ?? "$", CleanMessage(ex.Message));
            return null;
        }
    }

    private static string CleanMessage(string message)
    {
        // System.Text.Json appends "Path: ... | LineNumber: ..."; the path is already in the field column.
        int cut = message.IndexOf(" Path:", StringComparison.Ordinal);
        return cut > 0 ? message[..cut] : message;
    }

    private static string Rel(string root, params string[] parts) =>
        Path.GetRelativePath(root, Path.Combine(parts)).Replace('\\', '/');

    private static string Fingerprint(string root, IEnumerable<string> packs)
    {
        ulong h = 14695981039346656037UL;
        foreach (string pack in packs)
        {
            string packDir = Path.Combine(root, pack);
            if (!Directory.Exists(packDir)) continue;
            foreach (string file in Directory.GetFiles(packDir, "*.json", SearchOption.AllDirectories)
                                             .Select(f => Rel(root, f)).OrderBy(f => f, StringComparer.Ordinal))
            {
                foreach (char c in file) Mix(ref h, c);
                foreach (byte b in File.ReadAllBytes(Path.Combine(root, file))) Mix(ref h, b);
            }
        }
        return h.ToString("X16");

        static void Mix(ref ulong hash, int v)
        {
            unchecked
            {
                hash ^= (uint)v;
                hash *= 1099511628211UL;
            }
        }
    }
}
