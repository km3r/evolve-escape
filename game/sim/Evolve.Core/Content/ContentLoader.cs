using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;
using Evolve.Core.Effects;
using Evolve.Core.Encounters;
using Evolve.Core.Simulation;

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
public static partial class ContentLoader
{
    public const int SupportedContentFormat = ContentMigrations.Latest;
    /// <summary>The oldest pack format that still loads (through <see cref="ContentMigrations"/>).</summary>
    public const int OldestContentFormat = 1;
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
        ["waves"] = "wave",
        ["arenas"] = "arena",
        ["characters"] = "character",
        ["elite-traits"] = "elite-trait",
        ["runs"] = "run",
        ["biomes"] = "biome",
        ["mutations"] = "mutation",
        ["strains"] = "strain",
        ["recipes"] = "recipe",
        ["challenges"] = "challenge",
        ["features"] = "feature",
    };

    /// <summary>Stat roles the damage formula can't work without.</summary>
    private static readonly StatRole[] RequiredRoles =
        [StatRole.Damage, StatRole.CritChance, StatRole.CritMultiplier, StatRole.AttackSpeed];

    /// <summary>Folders that are part of the format but not content kinds (or not supported yet, which is a warning).</summary>
    private static readonly HashSet<string> NonContentFolders = ["registries", "presentation", "schemas"];

    /// <summary>
    /// Load and validate content. <paramref name="plugins"/> defaults to the core plug-ins. <paramref name="patches"/>
    /// (playtest tuning, <see cref="ContentPatch"/>) change numbers in memory as files are read; the files never change.
    /// </summary>
    public static LoadResult Load(string contentRoot, PluginRegistry? plugins = null, IReadOnlyList<ContentPatch>? patches = null)
    {
        if (patches == null || patches.Count == 0) return LoadCore(contentRoot, plugins);
        var bad = new ValidationReport();
        for (int i = 0; i < patches.Count; i++)
            if (patches[i].Problem() is string why) bad.Error("tuning", $"patches[{i}]", $"{patches[i]}: {why}");
        if (bad.HasErrors) return new LoadResult(null, bad);
        _patching = new PatchState(patches);
        try { return LoadCore(contentRoot, plugins); }
        finally { _patching = null; }
    }

    private static LoadResult LoadCore(string contentRoot, PluginRegistry? plugins)
    {
        plugins ??= PluginRegistry.CreateDefault();
        var report = new ValidationReport();
        string root = Path.GetFullPath(contentRoot);
        string manifestPath = Path.Combine(root, "manifest.json");

        ManifestDef? manifest = Read<ManifestDef>(manifestPath, root, report);
        if (manifest == null) return new LoadResult(null, report);
        if (manifest.Format != SupportedManifestFormat)
            report.Error("manifest.json", "format", $"unsupported manifest format {manifest.Format} (supported: {SupportedManifestFormat})");
        else if (ContentMigrations.MigratedCopy(root, manifest.Packs) is (string copy, List<string> notes))
        {
            // An old pack (N1 Issue 9: per-boss behaviours): load a migrated copy, with a note per pack.
            LoadResult migrated = Load(copy, plugins);
            foreach (string n in notes) migrated.Report.Warn("manifest.json", "packs", n);
            return migrated;
        }

        var tags = new TagRegistry();
        var weapons = new SortedDictionary<string, WeaponDef>(StringComparer.Ordinal);
        var enemies = new SortedDictionary<string, EnemyDef>(StringComparer.Ordinal);
        var items = new SortedDictionary<string, ItemDef>(StringComparer.Ordinal);
        var weaponFiles = new Dictionary<string, string>();
        var enemyFiles = new Dictionary<string, string>();
        var itemFiles = new Dictionary<string, string>();
        var waves = new SortedDictionary<string, WaveDef>(StringComparer.Ordinal);
        var waveFiles = new Dictionary<string, string>();
        var waveTypeDefs = new List<(WaveTypeDef Type, string File)>();
        var reactionDefs = new List<(ReactionDef Reaction, string File)>();
        float reactionBaseFloor = 0f;
        var arenas = new SortedDictionary<string, ArenaDef>(StringComparer.Ordinal);
        var arenaFiles = new Dictionary<string, string>();
        var featureKinds = new SortedDictionary<string, FeatureKindDef>(StringComparer.Ordinal);
        var featureFiles = new Dictionary<string, string>();
        var characters = new SortedDictionary<string, CharacterDef>(StringComparer.Ordinal);
        var characterFiles = new Dictionary<string, string>();
        var traits = new SortedDictionary<string, EliteTraitDef>(StringComparer.Ordinal);
        var traitFiles = new Dictionary<string, string>();
        var runs = new SortedDictionary<string, RunDef>(StringComparer.Ordinal);
        var runFiles = new Dictionary<string, string>();
        var rewardDefs = new SortedDictionary<string, (BranchRewardDef Def, string File)>(StringComparer.Ordinal);
        var linkDefs = new SortedDictionary<string, LinkDef>(StringComparer.Ordinal);
        var roleDefs = new SortedDictionary<string, RoleDef>(StringComparer.Ordinal);
        var slotRoleDefs = new SortedDictionary<string, (SlotRoleDef Def, string File)>(StringComparer.Ordinal);
        var cueDefs = new SortedDictionary<string, (SimCueDef Def, string File)>(StringComparer.Ordinal);
        var channelDefs = new SortedDictionary<string, (ChannelDef Def, string File)>(StringComparer.Ordinal);
        var difficultyDefs = new SortedDictionary<string, (DifficultyDef Def, string File)>(StringComparer.Ordinal);
        var biomes = new SortedDictionary<string, BiomeDef>(StringComparer.Ordinal);
        var biomeFiles = new Dictionary<string, string>();
        var recipes = new SortedDictionary<string, RecipeDef>(StringComparer.Ordinal);
        var recipeFiles = new Dictionary<string, string>();
        var strains = new SortedDictionary<string, StrainDef>(StringComparer.Ordinal);
        var strainFiles = new Dictionary<string, string>();
        var mutations = new SortedDictionary<string, MutationDef>(StringComparer.Ordinal);
        var mutationFiles = new Dictionary<string, string>();
        var statDefs = new List<(StatDef Stat, string File)>();
        var damageRules = new DamageRulesDef();
        var statusDefs = new List<(StatusDef Status, string File)>();
        var elementDefs = new List<(ElementDef Element, string File)>();
        var camera = new CameraRulesDef();
        var combat = new CombatRulesDef();
        var progression = new ProgressionRulesDef();
        var statPicks = new StatPickPoolDef();
        var shop = new ShopRulesDef();
        var meta = new MetaRulesDef();
        var unlockTypes = new SortedDictionary<string, (UnlockTypeDef Def, string File)>(StringComparer.Ordinal);
        var tools = new List<ToolDef>();
        var challenges = new SortedDictionary<string, ChallengeDef>(StringComparer.Ordinal);
        var challengeFiles = new Dictionary<string, string>();
        var deployableDefs = new List<(DeployableKindDef Def, string File)>();
        string statPicksFile = "registries/stat-picks.json";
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
            if (pack.ContentFormat < OldestContentFormat || pack.ContentFormat > SupportedContentFormat)
                report.Error(Rel(root, packDir, "pack.json"), "contentFormat", $"unsupported content format {pack.ContentFormat} (supported: {OldestContentFormat}-{SupportedContentFormat})");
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
                            tags.Add(ns.Namespace, v);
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

            string statusesPath = Path.Combine(packDir, "registries", "statuses.json");
            if (File.Exists(statusesPath))
            {
                StatusRegistryDef? reg = Read<StatusRegistryDef>(statusesPath, root, report);
                if (reg != null) foreach (StatusDef s in reg.Statuses) statusDefs.Add((s, Rel(root, statusesPath)));
            }

            string combatPath = Path.Combine(packDir, "registries", "combat.json");
            if (File.Exists(combatPath) && Read<CombatRulesDef>(combatPath, root, report) is CombatRulesDef cr)
            {
                combat = cr; // later packs replace it
                string rel = Rel(root, combatPath);
                if (cr.AimFallbackRate is < 0f or > 1f) report.Error(rel, "aimFallbackRate", "must be between 0 and 1");
                if (cr.AimGraceTicks < 0) report.Error(rel, "aimGraceTicks", "must be >= 0");
                if (cr.AimDeadzone is < 0f or >= 1f) report.Error(rel, "aimDeadzone", "must be in [0, 1)");
            }

            string progressionPath = Path.Combine(packDir, "registries", "progression.json");
            if (File.Exists(progressionPath) && Read<ProgressionRulesDef>(progressionPath, root, report) is ProgressionRulesDef pr)
            {
                progression = pr; // later packs replace it
                ValidateProgression(pr, Rel(root, progressionPath), report);
            }

            string statPicksPath = Path.Combine(packDir, "registries", "stat-picks.json");
            if (File.Exists(statPicksPath) && Read<StatPickPoolDef>(statPicksPath, root, report) is StatPickPoolDef sp)
            {
                statPicks = sp; // later packs replace it
                statPicksFile = Rel(root, statPicksPath);
            }

            string shopPath = Path.Combine(packDir, "registries", "shop.json");
            if (File.Exists(shopPath) && Read<ShopRulesDef>(shopPath, root, report) is ShopRulesDef sr)
            {
                shop = sr; // later packs replace it
                string rel = Rel(root, shopPath);
                if (sr.OffersPerBreak is < 1 or > 8) report.Error(rel, "offersPerBreak", "must be 1-8");
                if (sr.SpecialShop.Offers is < 1 or > 8) report.Error(rel, "specialShop.offers", "must be 1-8");
                if (sr.WeaponPrice.Length != 4 || sr.WeaponPrice.Any(p => p < 0f)) report.Error(rel, "weaponPrice", "needs 4 prices >= 0 (tiers 1-4)");
                if (sr.ItemChance is < 0f or > 1f || sr.SellFraction is < 0f or > 1f || sr.Inflation < 0f) report.Error(rel, "itemChance", "itemChance and sellFraction in [0, 1], inflation >= 0");
                // coop.md §4 fee ≥ tax guard: passing a weapon must never beat selling it and gifting the money.
                if (sr.Exchange.PassFeeRate < sr.Exchange.TaxRate * sr.SellFraction)
                    report.Error(rel, "exchange.passFeeRate", $"must be ≥ taxRate × sellFraction ({sr.Exchange.TaxRate * sr.SellFraction:0.###})");
                if (sr.Exchange.TaxRate is < 0f or >= 1f) report.Error(rel, "exchange.taxRate", "must be in [0, 1)");
                if (sr.TierOdds.Length == 0 || sr.TierOdds.Any(t => t.Weights.Length != 4 || t.Weights.Any(w => w < 0) || t.Weights.Sum() <= 0))
                    report.Error(rel, "tierOdds", "each entry needs 4 weights >= 0, not all 0");
                if (sr.Affinity is ShopAffinityDef af)
                {
                    if (af.TargetShare is <= 0f or >= 1f) report.Error(rel, "affinity.targetShare", "must be in (0, 1)");
                    if (af.MinMultiplier <= 0f || af.MaxMultiplier < af.MinMultiplier) report.Error(rel, "affinity.minMultiplier", "need 0 < minMultiplier <= maxMultiplier");
                    foreach (string id in af.Match)
                        if (!Simulation.OfferAffinity.Matchers.ContainsKey(id))
                            report.Error(rel, "affinity.match", $"unknown affinity plug-in '{id}' (known: {string.Join(", ", Simulation.OfferAffinity.Matchers.Keys)})");
                }
                if (sr.Explore is { Slots: < 0 } || sr.Explore?.Slots > sr.OffersPerBreak) report.Error(rel, "explore.slots", "must be 0..offersPerBreak");
                if (sr.Pity is { Breaks: < 1 }) report.Error(rel, "pity.breaks", "must be >= 1");
                if (sr.Nudge is ShopNudgeDef nu && (nu.PerPiece is not (>= 0f and <= 5f) || nu.MaxPieces is not (>= 0f and <= 10f) || nu.WeaponPiece is not (>= 0f and <= 1f)
                    || nu.WeaponCards is not (>= 0f and <= 1f) || nu.MutationCards is not (>= 0f and <= 1f)))
                    report.Error(rel, "nudge", "perPiece must be 0-5, maxPieces 0-10, weaponPiece, weaponCards and mutationCards 0-1");
                if (sr.Luck is ShopLuckDef lu && (lu.TierPerPoint is not (>= 0f and <= 0.1f) || lu.RarityPerPoint is not (>= 0f and <= 0.5f)))
                    report.Error(rel, "luck", "tierPerPoint must be 0-0.1 and rarityPerPoint 0-0.5");
                foreach (ShopSteerRuleDef st in sr.Steer?.Rules ?? [])
                {
                    if (!Simulation.OfferSteer.Rules.ContainsKey(st.When))
                        report.Error(rel, "steer.rules", $"unknown steering plug-in '{st.When}' (known: {string.Join(", ", Simulation.OfferSteer.Rules.Keys)})");
                    if (st.Weight is not (>= 0.01f and <= 10f)) report.Error(rel, "steer.rules", $"'{st.When}' weight must be 0.01-10 (steering never removes a card)");
                }
            }

            string metaPath = Path.Combine(packDir, "registries", "meta.json");
            if (File.Exists(metaPath) && Read<MetaRulesDef>(metaPath, root, report) is MetaRulesDef mr)
            {
                meta = mr; // later packs replace it
                ValidateMeta(mr, Rel(root, metaPath), report);
            }

            string cameraPath = Path.Combine(packDir, "registries", "camera.json");
            if (File.Exists(cameraPath) && Read<CameraRulesDef>(cameraPath, root, report) is CameraRulesDef cam)
            {
                camera = cam; // later packs replace it
                ValidateCamera(cam, Rel(root, cameraPath), report);
            }

            string reactionsPath = Path.Combine(packDir, "registries", "reactions.json");
            if (File.Exists(reactionsPath))
            {
                ReactionRegistryDef? reg = Read<ReactionRegistryDef>(reactionsPath, root, report);
                if (reg != null) foreach (ReactionDef r in reg.Reactions) reactionDefs.Add((r, Rel(root, reactionsPath)));
                if (reg?.ReactionBaseFloor is float floor)
                {
                    if (!(floor >= 0f)) report.Error(Rel(root, reactionsPath), "reactionBaseFloor", "must be >= 0");
                    reactionBaseFloor = floor; // later packs replace it (§16.5)
                }
            }

            string rewardsPath = Path.Combine(packDir, "registries", "branch-rewards.json");
            if (File.Exists(rewardsPath))
            {
                BranchRewardRegistryDef? reg = Read<BranchRewardRegistryDef>(rewardsPath, root, report);
                if (reg != null) foreach (BranchRewardDef r in reg.BranchRewards) rewardDefs[r.Id] = (r, Rel(root, rewardsPath)); // later packs replace a row
            }

            string linksPath = Path.Combine(packDir, "registries", "links.json");
            if (File.Exists(linksPath))
                foreach (LinkDef l in Read<LinkRegistryDef>(linksPath, root, report)?.Links ?? []) linkDefs[l.Id] = l; // later packs replace a row
            string rolesPath = Path.Combine(packDir, "registries", "roles.json");
            if (File.Exists(rolesPath))
            {
                RoleRegistryDef? reg = Read<RoleRegistryDef>(rolesPath, root, report);
                if (reg != null) foreach (RoleDef r in reg.Roles) roleDefs[r.Id] = r; // later packs replace a row
                if (reg != null) foreach (SlotRoleDef r in reg.SlotRoles) slotRoleDefs[r.Id] = (r, Rel(root, rolesPath));
            }

            string cuesPath = Path.Combine(packDir, "registries", "cues.json");
            if (File.Exists(cuesPath) && Read<CueRegistryDef>(cuesPath, root, report) is CueRegistryDef cuesReg)
            {
                string rel = Rel(root, cuesPath);
                var seen = new HashSet<string>(StringComparer.Ordinal);
                foreach (SimCueDef cue in cuesReg.Cues)
                {
                    if (!cue.Id.StartsWith("cue/", StringComparison.Ordinal) || cue.Id.Length <= 4) report.Error(rel, $"cues[{cue.Id}]", "a cue ID looks like cue/<name>");
                    else if (!seen.Add(cue.Id)) report.Error(rel, $"cues[{cue.Id}]", "listed twice in one file");
                    else cueDefs[cue.Id] = (cue, rel); // later packs replace a row
                }
            }

            string channelsPath = Path.Combine(packDir, "registries", "channels.json");
            if (File.Exists(channelsPath) && Read<ChannelRegistryDef>(channelsPath, root, report) is ChannelRegistryDef channelsReg)
            {
                string rel = Rel(root, channelsPath);
                var seen = new HashSet<string>(StringComparer.Ordinal);
                foreach (ChannelDef ch in channelsReg.Channels)
                {
                    if (!ch.Id.StartsWith("channel/", StringComparison.Ordinal) || ch.Id.Length <= 8) report.Error(rel, $"channels[{ch.Id}]", "a channel ID looks like channel/<name>");
                    else if (!seen.Add(ch.Id)) report.Error(rel, $"channels[{ch.Id}]", "listed twice in one file");
                    else channelDefs[ch.Id] = (ch, rel); // later packs replace a row
                }
            }

            string difficultiesPath = Path.Combine(packDir, "registries", "difficulties.json");
            if (File.Exists(difficultiesPath))
            {
                DifficultyRegistryDef? reg = Read<DifficultyRegistryDef>(difficultiesPath, root, report);
                string rel = Rel(root, difficultiesPath);
                var seen = new HashSet<string>(StringComparer.Ordinal);
                if (reg != null)
                    foreach (DifficultyDef d in reg.Difficulties)
                    {
                        if (!seen.Add(d.Id)) report.Error(rel, $"difficulties[{d.Id}]", "listed twice in one file");
                        difficultyDefs[d.Id] = (d, rel); // later packs replace a row
                    }
            }

            string unlockTypesPath = Path.Combine(packDir, "registries", "unlock-types.json");
            if (File.Exists(unlockTypesPath) && Read<UnlockTypeRegistryDef>(unlockTypesPath, root, report) is UnlockTypeRegistryDef utr)
                foreach (UnlockTypeDef t in utr.UnlockTypes) unlockTypes[t.Id] = (t, Rel(root, unlockTypesPath)); // later packs replace a row

            string toolsPath = Path.Combine(packDir, "registries", "tools.json");
            if (File.Exists(toolsPath) && Read<ToolRegistryDef>(toolsPath, root, report) is ToolRegistryDef tor)
                foreach (ToolDef t in tor.Tools)
                {
                    int at = tools.FindIndex(x => x.Id == t.Id);
                    if (at >= 0) tools[at] = t; // later packs replace a row in place
                    else tools.Add(t);
                }

            string waveTypesPath = Path.Combine(packDir, "registries", "wave-types.json");
            if (File.Exists(waveTypesPath))
            {
                WaveTypeRegistryDef? reg = Read<WaveTypeRegistryDef>(waveTypesPath, root, report);
                if (reg != null) foreach (WaveTypeDef t in reg.WaveTypes) waveTypeDefs.Add((t, Rel(root, waveTypesPath)));
            }

            string deployablesPath = Path.Combine(packDir, "registries", "deployables.json");
            if (File.Exists(deployablesPath) && Read<DeployableRegistryDef>(deployablesPath, root, report) is DeployableRegistryDef dr)
                foreach (DeployableKindDef d in dr.Deployables)
                {
                    int at = deployableDefs.FindIndex(x => x.Def.Id == d.Id);
                    if (at >= 0) deployableDefs[at] = (d, Rel(root, deployablesPath)); // later packs replace a row in place
                    else deployableDefs.Add((d, Rel(root, deployablesPath)));
                }

            string elementsPath = Path.Combine(packDir, "registries", "elements.json");
            if (File.Exists(elementsPath))
            {
                ElementRegistryDef? reg = Read<ElementRegistryDef>(elementsPath, root, report);
                if (reg != null) foreach (ElementDef e in reg.Elements) elementDefs.Add((e, Rel(root, elementsPath)));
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
                        case "wave":
                            AddItem(Read<WaveDef>(file, root, report), w => w.Id, w => w.Override, expectedId, rel, waves, waveFiles, report);
                            break;
                        case "arena":
                            AddItem(Read<ArenaDef>(file, root, report), a => a.Id, a => a.Override, expectedId, rel, arenas, arenaFiles, report);
                            break;
                        case "elite-trait":
                            AddItem(Read<EliteTraitDef>(file, root, report), c => c.Id, c => c.Override, expectedId, rel, traits, traitFiles, report);
                            break;
                        case "character":
                            AddItem(Read<CharacterDef>(file, root, report), c => c.Id, c => c.Override, expectedId, rel, characters, characterFiles, report);
                            break;
                        case "run":
                            AddItem(Read<RunDef>(file, root, report), r => r.Id, r => r.Override, expectedId, rel, runs, runFiles, report);
                            break;
                        case "biome":
                            AddItem(Read<BiomeDef>(file, root, report), b => b.Id, b => b.Override, expectedId, rel, biomes, biomeFiles, report);
                            break;
                        case "recipe":
                            AddItem(Read<RecipeDef>(file, root, report), r => r.Id, r => r.Override, expectedId, rel, recipes, recipeFiles, report);
                            break;
                        case "strain":
                            AddItem(Read<StrainDef>(file, root, report), s => s.Id, s => s.Override, expectedId, rel, strains, strainFiles, report);
                            break;
                        case "mutation":
                            AddItem(Read<MutationDef>(file, root, report), m => m.Id, m => m.Override, expectedId, rel, mutations, mutationFiles, report);
                            break;
                        case "challenge":
                            AddItem(Read<ChallengeDef>(file, root, report), c => c.Id, c => c.Override, expectedId, rel, challenges, challengeFiles, report);
                            break;
                        case "feature":
                            AddItem(Read<FeatureKindDef>(file, root, report), f => f.Id, f => f.Override, expectedId, rel, featureKinds, featureFiles, report);
                            break;
                    }
                }
            }
        }

        // Pass 2: everything that needs the full picture (tags, references, rules).
        Stats.StatRegistry stats = BuildStats(statDefs, damageRules, tags, report);
        foreach (string engineTag in EngineTags.All)
            if (!tags.Contains(engineTag)) report.Warn("registries/tags.json", "namespaces", $"the engine has rules for {engineTag}, but no pack defines it");
        List<StatusDef> statuses = BuildStatuses(statusDefs, tags, report);
        var statusIds = statuses.Select(s => s.Id).ToHashSet();
        List<ElementDef> elements = BuildElements(elementDefs, tags, statusIds, report);
        var knownIds = new HashSet<string>(StringComparer.Ordinal);
        knownIds.UnionWith(statusIds);
        knownIds.UnionWith(stats.All.Select(st => st.Id));
        knownIds.UnionWith(elements.Select(e => e.Id));
        knownIds.UnionWith(weapons.Keys);
        knownIds.UnionWith(enemies.Keys);
        knownIds.UnionWith(items.Keys);
        knownIds.UnionWith(characters.Keys);
        knownIds.UnionWith(traits.Keys);
        foreach (MutationDef m in mutations.Values.Where(m => m.Mk2 != null).ToList())
        {
            MutationMk2Def up = m.Mk2!;
            string id = m.Id + ContentSet.Mk2Suffix;
            if (m.Kind != MutationKind.Implant) report.Error(mutationFiles[m.Id], "mk2", "only implants have a Mk II");
            if (mutations.ContainsKey(id)) report.Error(mutationFiles[m.Id], "mk2", $"'{id}' exists as a file; a Mk II is written in its implant's own file");
            mutations[id] = m with
            {
                Id = id, Display = m.Display + " Mk II", Description = up.Description, UpgradeOf = m.Id, Mk2 = null, Unlock = null,
                Modifiers = up.Modifiers ?? m.Modifiers, Effects = up.Effects ?? m.Effects, CountModifiers = up.CountModifiers ?? m.CountModifiers, Aura = up.Aura ?? m.Aura,
            };
            mutationFiles[id] = mutationFiles[m.Id];
        }
        knownIds.UnionWith(mutations.Keys);
        List<SimCueDef> cues = BuildCues(cueDefs, report);
        List<ChannelDef> channels = BuildChannels(channelDefs, report);
        knownIds.UnionWith(channels.Select(c => c.Id));
        knownIds.UnionWith(cues.Select(c => c.Id));
        List<FeatureKindDef> features = BuildFeatureKinds(featureKinds, featureFiles, combat, report);
        knownIds.UnionWith(features.Select(f => f.Id));
        var effects = new Dictionary<string, CompiledEffect[]>();
        int nextEffectKey = 0;
        List<DeployableKind> deployables = BuildDeployables(deployableDefs, plugins, report);
        foreach (DeployableKind k in deployables)
        {
            if (k.Def.Drone is not DroneDef gun) continue;
            knownIds.Add(k.Def.Id); // verb/spawn-drone may name it
            foreach (string t in gun.Tags)
                if (!tags.Contains(t)) report.Error("registries/deployables.json", $"deployables[{k.Def.Id}].drone.tags", $"unknown tag '{t}'");
        }
        var effectCtx = new EffectCompileContext(tags, knownIds, plugins, report,
            deployables.ToDictionary(k => k.Def.Id, k => k.Behaviour.Id, StringComparer.Ordinal));
        List<WaveTypeDef> waveTypes = BuildWaveTypes(waveTypeDefs, plugins, report);
        List<ReactionDef> reactions = BuildReactions(reactionDefs, tags, statusIds, report);
        var statusFiles = new Dictionary<string, string>();
        foreach ((StatusDef st, string f) in statusDefs) statusFiles.TryAdd(st.Id, f);
        CompiledStatusLogic?[] statusLogics = statuses.Select(st => CompileStatusLogic(st, statusFiles[st.Id], effectCtx)).ToArray();
        foreach (ArenaDef a in arenas.Values) ValidateArena(a, arenaFiles[a.Id], camera, features, report);
        var compiledWaves = new List<CompiledWave>();
        foreach (WaveDef w in waves.Values)
            if (CompileWave(w, waveFiles[w.Id], waveTypes, enemies, effectCtx) is CompiledWave cw) compiledWaves.Add(cw);

        foreach (WeaponDef w in weapons.Values)
        {
            ValidateWeapon(w, weaponFiles[w.Id], tags, weapons, report);
            ValidateModifiers(w.WhileHeld, "whileHeld", weaponFiles[w.Id], tags, stats, report);
            effects[w.Id] = CompileEffects(w.Effects, w.Id, weaponFiles[w.Id], effectCtx, ref nextEffectKey);
            CheckOwnElementStatus(w, effects[w.Id], weaponFiles[w.Id], elements, report);
        }
        var behaviours = new List<Enemies.CompiledBehaviour[]>();
        var patterns = new List<Encounters.Patterns.CompiledPattern?>();
        foreach (EnemyDef e in enemies.Values)
        {
            ValidateEnemy(e, enemyFiles[e.Id], tags, report);
            behaviours.Add(CompileBehaviours(e, enemyFiles[e.Id], effectCtx, combat));
            patterns.Add(CompilePattern(e, enemyFiles[e.Id], effectCtx, combat, channels));
        }
        foreach (ItemDef i in items.Values)
        {
            ValidateItem(i, itemFiles[i.Id], tags, stats, report);
            foreach (string link in i.Links)
                if (!linkDefs.ContainsKey(link)) report.Error(itemFiles[i.Id], "links", $"unknown combo theme '{link}' (registries/links.json: {string.Join(", ", linkDefs.Keys)})");
            effects[i.Id] = CompileEffects(i.Effects, i.Id, itemFiles[i.Id], effectCtx, ref nextEffectKey);
        }

        foreach (EliteTraitDef t in traits.Values) ValidateTrait(t, traitFiles[t.Id], tags, enemies, report);
        if (!tags.Contains(combat.EliteTag)) report.Error("registries/combat.json", "eliteTag", $"unknown tag '{combat.EliteTag}'");
        foreach (CharacterDef c in characters.Values) ValidateCharacter(c, characterFiles[c.Id], tags, stats, weapons, elements, report);
        if (roleDefs.Count > 0)
            foreach (CharacterDef c in characters.Values)
                if (!roleDefs.ContainsKey(c.Role)) report.Error(characterFiles[c.Id], "role", $"unknown role '{c.Role}' (registries/roles.json)");
        List<CompiledBranchReward> rewards = CompileBranchRewards(rewardDefs, plugins, tags, report);
        IReadOnlyList<SlotRoleDef> slotRoles = BuildSlotRoles(slotRoleDefs, report);
        foreach (BiomeDef b in biomes.Values)
        {
            ValidateBiome(b, biomeFiles[b.Id], waves, arenas, rewards, report);
            for (int i = 0; i < b.Slots.Length; i++)
                if (b.Slots[i].Role is string sr && !slotRoles.Any(r => r.Id == sr))
                    report.Error(biomeFiles[b.Id], $"slots[{i}].role", $"unknown slot role '{sr}' (registries/roles.json slotRoles)");
        }
        foreach (WaveDef w in waves.Values)
            if (w.Arena != null && !arenas.ContainsKey(w.Arena)) report.Error(waveFiles[w.Id], "arena", $"unknown arena '{w.Arena}'");
        foreach (CompiledWave cw in compiledWaves) ValidateLayoutRefs(cw, waveFiles[cw.Def.Id], arenas, report);
        foreach (RunDef r in runs.Values) ValidateRun(r, runFiles[r.Id], waves, arenas, biomes, report);
        var mutationEffects = new Dictionary<string, CompiledEffect[]>();
        foreach (MutationDef m in mutations.Values)
        {
            ValidateMutation(m, mutationFiles[m.Id], tags, stats, characters, report);
            foreach (ModifierDef mod in m.Modifiers)
                if (mod.When?.TargetStatus is string onStatus && !statusIds.Contains(onStatus)) report.Error(mutationFiles[m.Id], "modifiers.when.targetStatus", $"unknown status '{onStatus}'");
            mutationEffects[m.Id] = CompileEffects(m.Effects, m.Id, mutationFiles[m.Id], effectCtx, ref nextEffectKey);
        }
        ValidateRecipes(recipes, recipeFiles, weapons, report);
        if (shop.Explore is { Slots: > 0 } ex && !tags.Namespaces.Contains(ex.Namespace))
            report.Error("registries/shop.json", "explore.namespace", $"'{ex.Namespace}' is not a tag namespace");
        var setEffects = new Dictionary<string, CompiledEffect[]>();
        foreach (StrainDef st in strains.Values)
        {
            string sf = strainFiles[st.Id];
            if (!st.Tag.StartsWith("strain:", StringComparison.Ordinal) || !tags.Contains(st.Tag)) report.Error(sf, "tag", $"'{st.Tag}' is not a strain tag");
            if (strains.Values.Count(o => o.Tag == st.Tag) > 1) report.Error(sf, "tag", $"another strain already uses '{st.Tag}'");
            // ui-ux §21: every strain shows as a coloured chip with a pictogram (the palette lint checks the colours).
            if (st.Color == null || !IsHexColor(st.Color)) report.Error(sf, "color", $"'{st.Color}' must be a #RRGGBB color (the strain chip, ui-ux §21)");
            if (string.IsNullOrWhiteSpace(st.Glyph)) report.Error(sf, "glyph", "needs a pictogram name (the strain chip, ui-ux §21)");
            for (int i = 0; i < st.Sets.Length; i++)
            {
                SetBonusDef bonus = st.Sets[i];
                if (bonus.Count < 2) report.Error(sf, $"sets[{i}].count", "must be >= 2");
                ValidateModifiers(bonus.Modifiers, $"sets[{i}].modifiers", sf, tags, stats, report);
                foreach (ModifierDef mod in bonus.Modifiers)
                    if (mod.When?.TargetStatus is string onStatus && !statusIds.Contains(onStatus)) report.Error(sf, $"sets[{i}].modifiers.when.targetStatus", $"unknown status '{onStatus}'");
                setEffects[$"{st.Id}#{bonus.Count}"] = CompileEffects(bonus.Effects, $"{st.Id}#{bonus.Count}", sf, effectCtx, ref nextEffectKey);
            }
        }
        // Last, so the keys of every other effect stay what they were.
        var characterEffects = new Dictionary<string, CompiledEffect[]>();
        foreach (CharacterDef c in characters.Values)
        {
            ValidateCountModifiers(c.CountModifiers, characterFiles[c.Id], stats, report);
            if (c.PriceSwing is < 0f or > 0.9f) report.Error(characterFiles[c.Id], "priceSwing", "must be 0-0.9");
            ValidateModifiers(c.WaveRolls, "waveRolls", characterFiles[c.Id], tags, stats, report);
            if (c.DronePoint is { } point && (!(point.Reach > 0f) || point.HalfAngleDegrees is <= 0f or > 90f)) report.Error(characterFiles[c.Id], "dronePoint", "needs reach > 0 and halfAngleDegrees in (0, 90]");
            if (c.Link is not PlayerLinkDef link) continue;
            if (link.BreakBuff != null) ValidateModifiers([link.BreakBuff], "link.breakBuff", characterFiles[c.Id], tags, stats, report);
            if (link.BreakBuff != null != link.BreakFrames > 0) report.Error(characterFiles[c.Id], "link.breakFrames", "breakBuff and breakFrames go together");
            if (!(link.SaveAlone >= 0f && link.SaveAlone <= 1f)) report.Error(characterFiles[c.Id], "link.saveAlone", "must be 0..1");
            if (link.DronesAlone < 0 || link.DronesAlone > 0 && stats.ByRole(StatRole.Drones) == null) report.Error(characterFiles[c.Id], "link.dronesAlone", "must be >= 0, and needs a drones stat");
            if (!(link.Radius > 0f) || link.Share is < 0f or > 1f || link.Self is < 0f or > 1f || link.Save is < 0f or > 1f) report.Error(characterFiles[c.Id], "link", "needs radius > 0, share, self and save 0-1");
            foreach (LinkStatDef s in link.Stats)
                if (!stats.Contains(s.Stat)) report.Error(characterFiles[c.Id], "link.stats", $"unknown stat '{s.Stat}'");
        }
        foreach (CharacterDef c in characters.Values)
            if (c.Effects.Length > 0) characterEffects[c.Id] = CompileEffects(c.Effects, c.Id, characterFiles[c.Id], effectCtx, ref nextEffectKey);
        foreach (CharacterDef c in characters.Values)
            foreach (string s in c.StrainLean)
                if (!s.StartsWith("strain:", StringComparison.Ordinal) || !tags.Contains(s)) report.Error(characterFiles[c.Id], "strainLean", $"'{s}' is not a strain tag");
        ValidateStatPicks(statPicks, statPicksFile, stats, characters, report);
        ValidateDifficulties(difficultyDefs, combat, compiledWaves, enemies, behaviours, report);
        foreach ((DifficultyDef d, string file) in difficultyDefs.Values)
        {
            foreach (string t in d.ClosedTools)
                if (!tools.Exists(x => x.Id == t)) report.Error(file, $"difficulties[{d.Id}].closedTools", $"unknown tool '{t}'");
            foreach (StepNoteDef n in d.Brings)
                if (n.Title.Length is 0 or > StepNoteDef.MaxTitle || n.Text.Length is 0 or > StepNoteDef.MaxText)
                    report.Error(file, $"difficulties[{d.Id}].brings", $"'{n.Title}': a title of 1-{StepNoteDef.MaxTitle} characters and a text of 1-{StepNoteDef.MaxText}");
            if (d.Run != null && !runs.ContainsKey(d.Run)) report.Error(file, $"difficulties[{d.Id}].run", $"unknown run '{d.Run}'");
            foreach (string b in d.BudgetByBiome.Keys)
                if (!biomes.ContainsKey(b)) report.Error(file, $"difficulties[{d.Id}].budgetByBiome", $"unknown biome '{b}'");
        }
        foreach (ItemDef i in items.Values)
        {
            if (i.NeedsTool != null && !tools.Exists(x => x.Id == i.NeedsTool)) report.Error(itemFiles[i.Id], "needsTool", $"unknown tool '{i.NeedsTool}'");
            if (i.MaxHeld < 0) report.Error(itemFiles[i.Id], "maxHeld", "must be >= 0 (0 = no limit)");
        }
        ValidateVariants(enemies, enemyFiles, difficultyDefs, biomes, compiledWaves, waveFiles, report);
        foreach (EliteTraitDef t in traits.Values)
        {
            if (t.FromDifficulty != null && !difficultyDefs.ContainsKey(t.FromDifficulty)) report.Error(traitFiles[t.Id], "fromDifficulty", $"unknown difficulty '{t.FromDifficulty}'");
            if (t.Rally is { } rally && (!(rally.Radius > 0f) || rally.SpeedBonus is <= 0f or > 1f)) report.Error(traitFiles[t.Id], "rally", "radius > 0, speedBonus in (0, 1]");
        }
        foreach (CompiledWave cw in compiledWaves)
            foreach (string least in cw.Def.Spawns.FromDifficulty.Values)
                if (!difficultyDefs.ContainsKey(least)) report.Error(waveFiles[cw.Def.Id], "spawns.fromDifficulty", $"unknown difficulty '{least}'");
        Dictionary<string, UnlockDef> unlocks = ValidateUnlocks(new UnlockInputs(unlockTypes, challenges, challengeFiles, characters, characterFiles,
            weapons, weaponFiles, mutations, mutationFiles, items, itemFiles, recipes, recipeFiles, strains), report);
        CompiledChallenge[] compiledChallenges = CompileChallenges(challenges, challengeFiles, effectCtx with { KnownIds = new HashSet<string>(knownIds.Concat(waves.Keys), StringComparer.Ordinal) });

        // N1 Issue 10: default and bench IDs (presentation/defaults.json); checked only when a pack has the file.
        DefaultsDef? defaults = ReadDefaults(root, loadedPacks, report);
        if (defaults != null)
            ValidateDefaults(defaults, new DefaultsLookups(new Dictionary<string, Func<string, bool>>
            {
                ["weapon"] = weapons.ContainsKey, ["enemy"] = enemies.ContainsKey, ["item"] = items.ContainsKey,
                ["run"] = runs.ContainsKey, ["wave"] = waves.ContainsKey, ["arena"] = arenas.ContainsKey,
                ["character"] = characters.ContainsKey, ["mutation"] = mutations.ContainsKey,
            }), report);

        CheckPatches(report);
        if (report.HasErrors) return new LoadResult(null, report);
        var registries = new ContentRegistries(tags, stats, statuses, elements, camera, combat, waveTypes, statusLogics, plugins);
        var set = new ContentSet(registries, loadedPacks, weapons, enemies, items, effects, compiledWaves, arenas, TunedFingerprint(Fingerprint(root, manifest.Packs)));
        set.SetBehaviours(behaviours.ToArray());
        set.SetPatterns(patterns.ToArray(), channels);
        set.SetReactions(reactions, reactionBaseFloor);
        set.SetEliteTraits(traits.Values.ToArray());
        set.SetRuns(runs.Values.ToArray());
        set.SetBiomes(biomes.Values.ToArray());
        set.SetBranchRewards(rewards);
        set.SetProgression(progression);
        set.SetStatPicks(statPicks);
        set.SetShop(shop);
        set.SetMeta(meta);
        set.SetUnlocks(unlockTypes.Values.Select(t => t.Def), challenges.Values.ToArray(), unlocks, compiledChallenges);
        set.SetMutations(mutations.Values.ToArray(), mutationEffects);
        set.SetStrains(strains.Values.ToArray(), setEffects);
        set.SetRecipes(recipes.Values.ToArray());
        set.SetRoles(roleDefs.Values, slotRoles);
        set.SetLinks(linkDefs.Values);
        set.SetDefaults(defaults ?? DefaultsDef.Legacy);
        set.SetDeployables(deployables);
        set.SetCues(cues);
        set.SetFeatureKinds(features);
        set.SetDifficulties(difficultyDefs.Values.Select(d => d.Def));
        set.Tools = tools;
        set.SetCharacters(characters.Values.ToArray(), characters.Values.Select(c => CompileMechanic(c, characterFiles[c.Id], effectCtx)).ToArray(), characterEffects);
        set.SetDeliveries(weapons.Values.Select(w => CompileDelivery(w, weaponFiles[w.Id], effectCtx)).ToArray());
        return new LoadResult(set, report);
    }

    private sealed record EffectCompileContext(TagRegistry Tags, IReadOnlySet<string> KnownIds, PluginRegistry Plugins, ValidationReport Report,
                                               IReadOnlyDictionary<string, string>? Deployables = null);

    /// <summary>
    /// N1 Issue 7: deployable kinds in registry order (base first, then add-ons). A pack set without
    /// <c>registries/deployables.json</c> gets <see cref="DeployableKindDef.Legacy"/>.
    /// </summary>
    private static List<DeployableKind> BuildDeployables(List<(DeployableKindDef Def, string File)> defs, PluginRegistry plugins, ValidationReport report)
    {
        if (defs.Count == 0) defs = DeployableKindDef.Legacy.Select(d => (d, "(legacy deployable kinds)")).ToList();
        var kinds = new List<DeployableKind>();
        foreach ((DeployableKindDef d, string file) in defs)
        {
            string field = $"deployables[{d.Id}]";
            int before = report.ErrorCount;
            if (!d.Id.StartsWith("deployable/", StringComparison.Ordinal) || d.Id.Length <= "deployable/".Length)
                report.Error(file, field, $"'{d.Id}' must look like deployable/<name>");
            if (!plugins.TryGetDeployable(d.Use, out Weapons.IDeployableBehaviour behaviour))
                report.Error(file, $"{field}.use", $"unknown deployable behaviour '{d.Use}' (known: {string.Join(", ", plugins.Deployables.Select(b => b.Id))})");
            if (string.IsNullOrWhiteSpace(d.Presentation)) report.Error(file, $"{field}.presentation", "needs a renderer key (lob, mine, drone, …)");
            if (!(d.LifetimeSeconds >= 0f)) report.Error(file, $"{field}.lifetimeSeconds", "must be >= 0");
            if (d.Drone is DroneDef gun && (!(gun.Damage >= 0f) || gun.PerLevel < 0f || gun.Frames < 1 || !(gun.Range > 0f) || gun.Proc is < 0f or > 1f || gun.Max is < 1 or > 8 || gun.Orbit < 0f || !(gun.Speed > 0f)))
                report.Error(file, $"{field}.drone", "needs damage >= 0, frames >= 1, range > 0, proc 0-1, max 1-8, orbit >= 0 and speed > 0");
            if (behaviour != null && behaviour.NeedsGun != (d.Drone != null)) report.Error(file, $"{field}.drone", behaviour.NeedsGun ? $"'{d.Use}' needs a drone block" : $"'{d.Use}' doesn't use a drone block");
            if (report.ErrorCount != before) continue;
            int life = d.LifetimeSeconds > 0f ? Math.Max(1, (int)MathF.Round(d.LifetimeSeconds * Simulation.SimConstants.TickRate)) : 0;
            kinds.Add(new DeployableKind(kinds.Count, d, behaviour!, life));
        }
        return kinds;
    }

    /// <summary>The cue registry, sorted by ID; an engine cue no pack defines is added with a warning (older packs still load).</summary>
    private static List<SimCueDef> BuildCues(SortedDictionary<string, (SimCueDef Def, string File)> defs, ValidationReport report)
    {
        var all = new SortedDictionary<string, SimCueDef>(StringComparer.Ordinal);
        foreach ((string id, (SimCueDef def, _)) in defs) all[id] = def;
        foreach (string id in EngineCues.All)
        {
            if (all.ContainsKey(id)) continue;
            report.Warn("registries/cues.json", "cues", $"the engine raises {id}, but no pack defines it (added)");
            all[id] = new SimCueDef { Id = id, Description = "engine cue (not in data)" };
        }
        return [.. all.Values];
    }


    private static CompiledStatusLogic? CompileStatusLogic(StatusDef s, string file, EffectCompileContext ctx)
    {
        if (s.Logic == null) return null;
        string field = $"statuses[{s.Id}].logic";
        if (!ctx.Plugins.TryGetStatusLogic(s.Logic.Use, out IStatusLogic logic))
        {
            ctx.Report.Error(file, $"{field}.use", $"unknown status logic '{s.Logic.Use}' (known: {string.Join(", ", ctx.Plugins.StatusLogics.Select(l => l.Id))})");
            return null;
        }
        try
        {
            object? p = JsonSerializer.Deserialize(JsonSerializer.SerializeToElement(s.Logic.Params, Json), logic.ParamsType, Json);
            if (p == null) return null;
            logic.Validate(p, new ParamValidation(ctx.Tags, ctx.KnownIds, ctx.Report, file, field));
            return new CompiledStatusLogic(logic, p);
        }
        catch (JsonException ex)
        {
            ctx.Report.Error(file, field, $"{logic.Id}: {CleanMessage(ex.Message)}");
            return null;
        }
    }

    /// <summary>
    /// Resolve an enemy's behaviours; every wind-up must respect the telegraph floor (enemies.md, 24 frames), and a
    /// <c>heavy</c> attack must recover at least <c>heavyRecoveryMinFrames</c> (G17).
    /// </summary>
    private static Enemies.CompiledBehaviour[] CompileBehaviours(EnemyDef e, string file, EffectCompileContext ctx, CombatRulesDef combat)
    {
        int floor = combat.TelegraphFloorTicks;
        if (e.MaxAlive.Length is not (0 or SimConstants.MaxPlayers)) ctx.Report.Error(file, "maxAlive", $"needs {SimConstants.MaxPlayers} values (1-4 players) or none");
        if (e.MaxAlive.Any(m => m < 1)) ctx.Report.Error(file, "maxAlive", "must be >= 1");
        var result = new List<Enemies.CompiledBehaviour>();
        for (int i = 0; i < e.Behaviours.Length; i++)
        {
            EnemyBehaviourDef b = e.Behaviours[i];
            string field = $"behaviours[{i}]";
            if (!ctx.Plugins.TryGetBehaviour(b.Use, out Enemies.IEnemyBehaviour behaviour))
            {
                ctx.Report.Error(file, $"{field}.use", $"unknown behaviour '{b.Use}' (known: {string.Join(", ", ctx.Plugins.Behaviours.Select(x => x.Id))})");
                continue;
            }
            try
            {
                string json = b.Params.ValueKind == JsonValueKind.Undefined ? "{}" : b.Params.GetRawText();
                object? p = JsonSerializer.Deserialize(json, behaviour.ParamsType, Json);
                if (p == null) continue;
                behaviour.Validate(p, new ParamValidation(ctx.Tags, ctx.KnownIds, ctx.Report, file, $"{field}.params"));
                foreach (int w in behaviour.WindupTicks(p))
                    if (w < floor) ctx.Report.Error(file, $"{field}.params", $"a {w}-tick wind-up is under the {floor}-tick telegraph floor");
                if (b.Heavy)
                {
                    int[] recovery = behaviour.RecoveryTicks(p).ToArray();
                    if (recovery.Length == 0) ctx.Report.Error(file, $"{field}.heavy", $"{behaviour.Id} has no attack recovery, so it can't be heavy");
                    foreach (int r in recovery)
                        if (r < combat.HeavyRecoveryMinFrames)
                            ctx.Report.Error(file, $"{field}.params", $"a heavy attack needs >= {combat.HeavyRecoveryMinFrames} recovery frames (punish window); has {r}");
                }
                if (b.TokensPerTarget is < 1) ctx.Report.Error(file, $"{field}.tokensPerTarget", "must be >= 1");
                if (b.TokensPerTarget != null && !behaviour.WindupTicks(p).Any())
                    ctx.Report.Error(file, $"{field}.tokensPerTarget", $"{behaviour.Id} has no attack to hold a token");
                result.Add(new Enemies.CompiledBehaviour(behaviour, p, b.Heavy, b.TokensPerTarget, b.TokenGroup));
            }
            catch (JsonException ex)
            {
                ctx.Report.Error(file, $"{field}.params", $"{behaviour.Id}: {CleanMessage(ex.Message)}");
            }
        }
        return result.ToArray();
    }

    private static Characters.CompiledMechanic? CompileMechanic(CharacterDef c, string file, EffectCompileContext ctx)
    {
        if (c.Mechanic == null) return null;
        if (!ctx.Plugins.TryGetMechanic(c.Mechanic.Use, out Characters.ICharacterMechanic mechanic))
        {
            ctx.Report.Error(file, "mechanic.use", $"unknown mechanic '{c.Mechanic.Use}' (known: {string.Join(", ", ctx.Plugins.Mechanics.Select(m => m.Id))})");
            return null;
        }
        try
        {
            string json = c.Mechanic.Params.ValueKind == JsonValueKind.Undefined ? "{}" : c.Mechanic.Params.GetRawText();
            object? p = JsonSerializer.Deserialize(json, mechanic.ParamsType, Json);
            if (p == null) return null;
            mechanic.Validate(p, new ParamValidation(ctx.Tags, ctx.KnownIds, ctx.Report, file, "mechanic.params"));
            return new Characters.CompiledMechanic(mechanic, p);
        }
        catch (JsonException ex)
        {
            ctx.Report.Error(file, "mechanic.params", $"{mechanic.Id}: {CleanMessage(ex.Message)}");
            return null;
        }
    }

    private static Weapons.CompiledDelivery CompileDelivery(WeaponDef w, string file, EffectCompileContext ctx)
    {
        string use = w.Delivery?.Use ?? "delivery/projectile";
        if (!ctx.Plugins.TryGetDelivery(use, out Weapons.IWeaponDelivery delivery))
        {
            ctx.Report.Error(file, "delivery.use", $"unknown delivery '{use}' (known: {string.Join(", ", ctx.Plugins.Deliveries.Select(d => d.Id))})");
            return new Weapons.CompiledDelivery(new Weapons.ProjectileDelivery(), new Weapons.ProjectileParams());
        }
        try
        {
            string json = w.Delivery == null || w.Delivery.Params.ValueKind == JsonValueKind.Undefined
                ? (use == "delivery/projectile" ? $"{{\"pierce\":{w.Stats.Pierce}}}" : "{}")
                : w.Delivery.Params.GetRawText();
            object? p = JsonSerializer.Deserialize(json, delivery.ParamsType, Json);
            if (p != null)
            {
                delivery.Validate(p, new ParamValidation(ctx.Tags, ctx.KnownIds, ctx.Report, file, "delivery.params", ctx.Deployables));
                return new Weapons.CompiledDelivery(delivery, p);
            }
        }
        catch (JsonException ex)
        {
            ctx.Report.Error(file, "delivery.params", $"{delivery.Id}: {CleanMessage(ex.Message)}");
        }
        return new Weapons.CompiledDelivery(new Weapons.ProjectileDelivery(), new Weapons.ProjectileParams());
    }

    /// <summary>interactions.md §4.3 lint: a weapon's own element status is applied by the element; listing it again double-dips.</summary>
    private static void CheckOwnElementStatus(WeaponDef w, CompiledEffect[] effects, string file, List<ElementDef> elements, ValidationReport report)
    {
        if (w.Stats.StatusStacks is < 1) report.Error(file, "stats.statusStacks", "must be >= 1");
        if (w.Stats.StatusEvery < 1) report.Error(file, "stats.statusEvery", "must be >= 1");
        var own = elements.Where(e => e.Status != null && w.Tags.Contains(e.Tag)).Select(e => e.Status!).ToHashSet();
        for (int i = 0; i < effects.Length; i++)
        {
            if (effects[i].Trigger != EngineTags.OnHit) continue;
            foreach (CompiledVerbCall call in effects[i].Calls)
                if (call.Params is Effects.Verbs.ApplyStatusParams p && own.Contains(p.Status))
                    report.Error(file, "effects", $"{p.Status} is this weapon's element status, which every hit applies already (interactions.md §4.3); remove the explicit effect");
        }
    }

    private static List<ReactionDef> BuildReactions(List<(ReactionDef Reaction, string File)> defs, TagRegistry tags, IReadOnlySet<string> statuses, ValidationReport report)
    {
        var seen = new Dictionary<string, string>();
        var pairs = new Dictionary<string, string>();
        var valid = new List<ReactionDef>();
        foreach ((ReactionDef r, string file) in defs)
        {
            string field = $"reactions[{r.Id}]";
            if (!r.Id.StartsWith("reaction/", StringComparison.Ordinal) || r.Id.Length <= 9) report.Error(file, field, $"reaction id '{r.Id}' must look like reaction/<name>");
            if (!seen.TryAdd(r.Id, file))
            {
                report.Error(file, field, $"'{r.Id}' is already defined in {seen[r.Id]}");
                continue;
            }
            if (r.Elements.Length != 2 || r.Elements[0] == r.Elements[1]) report.Error(file, $"{field}.elements", "needs two different element: tags");
            foreach (string el in r.Elements)
                if (!el.StartsWith("element:", StringComparison.Ordinal) || !tags.Contains(el)) report.Error(file, $"{field}.elements", $"'{el}' is not an element: tag");
            if (r.Elements.Length == 2)
            {
                string key = string.CompareOrdinal(r.Elements[0], r.Elements[1]) < 0 ? r.Elements[0] + "+" + r.Elements[1] : r.Elements[1] + "+" + r.Elements[0];
                if (!pairs.TryAdd(key, r.Id)) report.Error(file, $"{field}.elements", $"{key} already has a reaction ({pairs[key]})");
            }
            foreach (string? st in new[] { r.SpreadStatus, r.JumpStatus, r.JumpPreferStatus, r.Patch?.Status })
                if (st != null && !statuses.Contains(st)) report.Error(file, field, $"unknown status '{st}'");
            foreach (string tag in r.StunResist.Keys)
                if (!tags.Contains(tag)) report.Error(file, $"{field}.stunResist", $"unknown tag '{tag}'");
            if (r.BossTag != null && !tags.Contains(r.BossTag)) report.Error(file, $"{field}.bossTag", $"unknown tag '{r.BossTag}'");
            if (r.DamageFraction < 0f || r.Radius < 0f || r.CooldownSeconds < 0f || r.Jumps < 0) report.Error(file, field, "numbers must be >= 0");
            valid.Add(r);
        }
        valid.Sort((a, b) => a.Priority != b.Priority ? a.Priority.CompareTo(b.Priority) : string.CompareOrdinal(a.Id, b.Id));
        return valid;
    }

    private static List<WaveTypeDef> BuildWaveTypes(List<(WaveTypeDef Type, string File)> defs, PluginRegistry plugins, ValidationReport report)
    {
        var seen = new Dictionary<string, string>();
        var valid = new List<WaveTypeDef>();
        foreach ((WaveTypeDef t, string file) in defs)
        {
            string field = $"waveTypes[{t.Id}]";
            if (!t.Id.StartsWith("wave-type/", StringComparison.Ordinal) || t.Id.Length <= 10)
                report.Error(file, field, $"wave type id '{t.Id}' must look like wave-type/<name>");
            if (!seen.TryAdd(t.Id, file))
            {
                report.Error(file, field, $"'{t.Id}' is already defined in {seen[t.Id]}");
                continue;
            }
            if (!plugins.TryGetObjective(t.Objective, out _))
                report.Error(file, $"{field}.objective", $"unknown objective plug-in '{t.Objective}' (known: {string.Join(", ", plugins.Objectives.Select(o => o.Id))})");
            valid.Add(t);
        }
        valid.Sort((a, b) => string.CompareOrdinal(a.Id, b.Id));
        return valid;
    }

    private static CompiledWave? CompileWave(WaveDef w, string file, List<WaveTypeDef> types, SortedDictionary<string, EnemyDef> enemies, EffectCompileContext ctx)
    {
        ValidationReport report = ctx.Report;
        int before = report.ErrorCount;
        WaveTypeDef? type = types.FirstOrDefault(t => t.Id == w.Type);
        IObjectiveType? objective = null;
        if (type == null) report.Error(file, "type", $"unknown wave type '{w.Type}' (add it to registries/wave-types.json first)");
        else ctx.Plugins.TryGetObjective(type.Objective, out objective!);

        object? parameters = null;
        if (objective != null)
        {
            try
            {
                string json = w.Params.ValueKind == JsonValueKind.Undefined ? "{}" : w.Params.GetRawText();
                parameters = JsonSerializer.Deserialize(json, objective.ParamsType, Json);
                if (parameters == null) report.Error(file, "params", $"{objective.Id}: missing parameters");
                else objective.Validate(parameters, new ParamValidation(ctx.Tags, ctx.KnownIds, report, file, "params"));
            }
            catch (JsonException ex)
            {
                report.Error(file, "params", $"{objective.Id}: {CleanMessage(ex.Message)}");
            }
        }

        if (w.Spawns.Pool.Length == 0) report.Error(file, "spawns.pool", "needs at least one enemy");
        var enemyIds = enemies.Keys.ToList();
        var pool = new List<int>();
        for (int i = 0; i < w.Spawns.Pool.Length; i++)
        {
            int index = enemyIds.IndexOf(w.Spawns.Pool[i]);
            if (index < 0) report.Error(file, $"spawns.pool[{i}]", $"unknown enemy '{w.Spawns.Pool[i]}'");
            else pool.Add(index);
        }
        if (!(w.Spawns.PerSecond > 0f)) report.Error(file, "spawns.perSecond", "must be > 0");
        if (w.Spawns.PoolWeights.Length != 0 && (w.Spawns.PoolWeights.Length != w.Spawns.Pool.Length || w.Spawns.PoolWeights.Any(x => !(x >= 0f)) || w.Spawns.PoolWeights.Sum() <= 0f))
            report.Error(file, "spawns.poolWeights", "one weight >= 0 per pool entry, not all 0");
        if (w.Spawns.FromDifficulty.Count > 0 && w.Spawns.PoolWeights.Length == 0) report.Error(file, "spawns.fromDifficulty", "needs poolWeights (an unweighted pool draws from every entry)");
        foreach ((string enemy, string least) in w.Spawns.FromDifficulty)
        {
            if (!w.Spawns.Pool.Contains(enemy)) report.Error(file, "spawns.fromDifficulty", $"'{enemy}' is not in the pool");
            if (!DifficultyIdPattern.IsMatch(least)) report.Error(file, "spawns.fromDifficulty", $"unknown difficulty '{least}'");
        }
        if (w.Spawns.Pool.Length > 0 && w.Spawns.Pool.All(w.Spawns.FromDifficulty.ContainsKey)) report.Error(file, "spawns.fromDifficulty", "at least one pool enemy must come on every difficulty");
        if (w.Spawns.SpawnMarkerTicks < 0) report.Error(file, "spawns.spawnMarkerTicks", "must be >= 0");
        if ((w.Spawns.Points.Inline ?? []).Any(pt => pt.Length != 2)) report.Error(file, "spawns.points", "each point is [x, y]");
        if (w.Spawns.Budget is WaveBudgetDef b)
        {
            if (b.Rate is float rate)
            {
                if (!(rate > 0f) || !(b.RampSeconds >= 0f) || b.RampFrom is < 0f or > 1f) report.Error(file, "spawns.budget.rate", "rate > 0, rampSeconds >= 0, rampFrom 0-1");
            }
            else
            {
                if (!(b.Threat > 0f) || !(b.Seconds > 0f)) report.Error(file, "spawns.budget", "threat and seconds must be > 0 (or give a rate)");
                if (b.Curve.Length < 2 || b.Curve[0] != 0f || MathF.Abs(b.Curve[^1] - 1f) > 1e-4f || b.Curve.Zip(b.Curve.Skip(1)).Any(p => p.Second < p.First))
                    report.Error(file, "spawns.budget.curve", "a cumulative curve: at least 2 points, from 0 to 1, never falling");
            }
            if (b.MinAlive.Length is not (0 or 4)) report.Error(file, "spawns.budget.minAlive", "needs 4 values (1-4 players) or none");
            foreach ((string name, int len) in new[] { ("playerMultiplier", b.PlayerMultiplier.Length), ("maxAlive", b.MaxAlive.Length), ("enemyHpMultiplier", b.EnemyHpMultiplier.Length), ("eliteChanceMultiplier", b.EliteChanceMultiplier.Length) })
                if (len != 4) report.Error(file, $"spawns.budget.{name}", "needs 4 values (1-4 players)");
            if (b.MaxAlive.Any(m => m < 1)) report.Error(file, "spawns.budget.maxAlive", "must be >= 1");
            if (b.EliteChance is < 0f or > 1f || b.EliteThreatMultiplier < 1f) report.Error(file, "spawns.budget", "eliteChance 0-1, eliteThreatMultiplier >= 1");
            foreach (string id in w.Spawns.Pool)
                if (enemies.TryGetValue(id, out EnemyDef? e) && e.ThreatCost <= 0) report.Error(file, "spawns.pool", $"'{id}' has no threatCost, so a budget can't buy it");
        }
        if (w.Spawns.MaxAlive < 1) report.Error(file, "spawns.maxAlive", "must be >= 1");
        // Per-type caps (G23): the enemy's own maxAlive, which a wave may lower but never raise.
        var typeCaps = new Dictionary<int, int[]>();
        foreach (int index in pool.Distinct())
            if (enemies[enemyIds[index]].MaxAlive is { Length: SimConstants.MaxPlayers } own) typeCaps[index] = (int[])own.Clone();
        foreach ((string id, int[] caps) in w.Spawns.MaxAliveByType)
        {
            string field = $"spawns.maxAliveByType.{id}";
            int index = enemyIds.IndexOf(id);
            if (index < 0 || !pool.Contains(index)) { report.Error(file, field, $"'{id}' is not in this wave's pool"); continue; }
            if (caps.Length != SimConstants.MaxPlayers || caps.Any(c => c < 0)) { report.Error(file, field, "needs 4 values >= 0 (1-4 players)"); continue; }
            int[] own = typeCaps.GetValueOrDefault(index) ?? [int.MaxValue, int.MaxValue, int.MaxValue, int.MaxValue];
            for (int n = 0; n < caps.Length; n++)
            {
                if (caps[n] > own[n]) report.Error(file, field, $"a wave may only lower '{id}''s maxAlive ({own[n]} at {n + 1}P), not raise it to {caps[n]}");
                own[n] = Math.Min(own[n], caps[n]);
            }
            typeCaps[index] = own;
        }
        if (w.Spawns.StartDelaySeconds < 0f) report.Error(file, "spawns.startDelaySeconds", "must be >= 0");
        if (w.Spawns.MinPlayerDistance < 0f) report.Error(file, "spawns.minPlayerDistance", "must be >= 0");
        if (!(w.HardLimitSeconds > 0f)) report.Error(file, "hardLimitSeconds", "must be > 0");
        if (w.SoftLimitSeconds is float soft && !(soft > 0f && soft < w.HardLimitSeconds))
            report.Error(file, "softLimitSeconds", "must be > 0 and below hardLimitSeconds");
        if (w.TargetSeconds is float target && !(target > 0f && w.SoftLimitSeconds is float s2 && target < s2))
            report.Error(file, "targetSeconds", "needs a soft limit, and must be > 0 and below it");

        return report.ErrorCount == before && type != null && objective != null && parameters != null
            ? new CompiledWave(w, type, objective, parameters, pool.ToArray(), typeCaps)
            : null;
    }

    private static List<StatusDef> BuildStatuses(List<(StatusDef Status, string File)> defs, TagRegistry tags, ValidationReport report)
    {
        var seen = new Dictionary<string, string>();
        var valid = new List<StatusDef>();
        foreach ((StatusDef s, string file) in defs)
        {
            string field = $"statuses[{s.Id}]";
            if (!s.Id.StartsWith("status/", StringComparison.Ordinal) || s.Id.Length <= 7)
                report.Error(file, field, $"status id '{s.Id}' must look like status/<name>");
            if (!seen.TryAdd(s.Id, file))
            {
                report.Error(file, field, $"'{s.Id}' is already defined in {seen[s.Id]}");
                continue;
            }
            if (s.Element != null && (!s.Element.StartsWith("element:", StringComparison.Ordinal) || !tags.Contains(s.Element)))
                report.Error(file, $"{field}.element", $"'{s.Element}' is not an element: tag in the tag registry");
            if (s.MaxStacks < 1) report.Error(file, $"{field}.maxStacks", "must be >= 1");
            if (!(s.DurationSeconds > 0f)) report.Error(file, $"{field}.durationSeconds", "must be > 0");
            if (s.TicksPerSecond < 0 || s.TicksPerSecond > Simulation.SimConstants.TickRate ||
                (s.TicksPerSecond > 0 && Simulation.SimConstants.TickRate % s.TicksPerSecond != 0))
                report.Error(file, $"{field}.ticksPerSecond", $"must be 0 or divide {Simulation.SimConstants.TickRate} evenly (e.g. 10)");
            if (s.DamagePerSecond < 0f) report.Error(file, $"{field}.damagePerSecond", "must be >= 0");
            if (s.DamagePerSecond > 0f && s.TicksPerSecond == 0) report.Error(file, $"{field}.ticksPerSecond", "a damaging status needs ticksPerSecond > 0");
            if (s.StacksPerHit < 1) report.Error(file, $"{field}.stacksPerHit", "must be >= 1");
            if (s.SlowPerStack is < 0f or > 1f) report.Error(file, $"{field}.slowPerStack", "must be between 0 and 1");
            if (s.ArmorShredPerStack < 0f) report.Error(file, $"{field}.armorShredPerStack", "must be >= 0");
            if (!(s.VulnerabilityPerStack >= 0f)) report.Error(file, $"{field}.vulnerabilityPerStack", "must be >= 0");
            foreach ((string tag, float cap) in s.SlowCaps)
            {
                if (!tags.Contains(tag)) report.Error(file, $"{field}.slowCaps", $"unknown tag '{tag}'");
                if (cap is < 0f or > 1f) report.Error(file, $"{field}.slowCaps", $"{tag}: must be between 0 and 1");
            }
            valid.Add(s);
        }
        valid.Sort((a, b) => string.CompareOrdinal(a.Id, b.Id));
        return valid;
    }

    private static List<ElementDef> BuildElements(List<(ElementDef Element, string File)> defs, TagRegistry tags, IReadOnlySet<string> statuses, ValidationReport report)
    {
        var seen = new Dictionary<string, string>();
        var tagsSeen = new Dictionary<string, string>();
        var valid = new List<ElementDef>();
        foreach ((ElementDef e, string file) in defs)
        {
            string field = $"elements[{e.Id}]";
            if (!e.Id.StartsWith("element/", StringComparison.Ordinal) || e.Id.Length <= 8)
                report.Error(file, field, $"element id '{e.Id}' must look like element/<name>");
            if (!seen.TryAdd(e.Id, file))
            {
                report.Error(file, field, $"'{e.Id}' is already defined in {seen[e.Id]}");
                continue;
            }
            if (!e.Tag.StartsWith("element:", StringComparison.Ordinal) || !tags.Contains(e.Tag))
                report.Error(file, $"{field}.tag", $"'{e.Tag}' is not an element: tag in the tag registry");
            else if (!tagsSeen.TryAdd(e.Tag, e.Id))
                report.Error(file, $"{field}.tag", $"{e.Tag} already belongs to {tagsSeen[e.Tag]}");
            if (e.Status != null && !statuses.Contains(e.Status))
                report.Error(file, $"{field}.status", $"unknown status '{e.Status}'");
            if (!IsHexColor(e.Color)) report.Error(file, $"{field}.color", $"'{e.Color}' must be a #RRGGBB color");
            valid.Add(e);
        }
        valid.Sort((a, b) => string.CompareOrdinal(a.Id, b.Id));
        return valid;
    }

    private static void ValidateCamera(CameraRulesDef c, string file, ValidationReport report)
    {
        if (c.PitchDegrees is <= 0f or > 90f) report.Error(file, "pitchDegrees", "must be in (0, 90]");
        if (!(c.MinSize > 0f)) report.Error(file, "minSize", "must be > 0");
        if (!(c.MaxSize >= c.MinSize)) report.Error(file, "maxSize", "must be >= minSize");
        if (c.Margin < 0f) report.Error(file, "margin", "must be >= 0");
        if (c.WallInset is < 0f or >= 0.5f) report.Error(file, "wallInset", "must be in [0, 0.5)");
        if (!(c.ReferenceAspect > 0f)) report.Error(file, "referenceAspect", "must be > 0");
        if (c.EaseSeconds < 0f) report.Error(file, "easeSeconds", "must be >= 0");
        if (c.MaxPanSpeed < 0f || c.MaxZoomSpeed < 0f) report.Error(file, "maxPanSpeed", "maxPanSpeed and maxZoomSpeed must be >= 0 (0 = no cap)");
    }

    private static void ValidateArena(ArenaDef a, string file, CameraRulesDef cameraDef, IReadOnlyList<FeatureKindDef> features, ValidationReport report)
    {
        if (!(a.Width > 0f) || !(a.Depth > 0f))
        {
            report.Error(file, "width", "width and depth must be > 0");
            return;
        }
        // levels-and-bosses.md: every arena fits the max-zoom frame with HUD margins (90% x 80%, proposal).
        var camera = new Simulation.CameraRules(cameraDef);
        float fitW = camera.GroundWidth(cameraDef.MaxSize) * 0.9f, fitD = camera.GroundDepth(cameraDef.MaxSize) * 0.8f;
        if (a.Width > fitW + 0.01f || a.Depth > fitD + 0.01f)
            report.Warn(file, "width", $"{a.Width} x {a.Depth} is bigger than the playable part of the max-zoom frame ({fitW:0.#} x {fitD:0.#})");
        float hw = a.Width / 2f, hd = a.Depth / 2f;
        for (int i = 0; i < a.Obstacles.Length; i++)
        {
            ArenaObstacleDef o = a.Obstacles[i];
            if (!(o.Width > 0f) || !(o.Depth > 0f)) report.Error(file, $"obstacles[{i}]", "width and depth must be > 0");
            if (o.X - o.Width / 2f < -hw || o.X + o.Width / 2f > hw || o.Y - o.Depth / 2f < -hd || o.Y + o.Depth / 2f > hd)
                report.Error(file, $"obstacles[{i}]", "must lie inside the arena");
        }
        foreach (string edge in a.OpenEdges)
            if (Array.IndexOf(Simulation.ArenaLayout.Sides, edge) < 0) report.Error(file, "openEdges", $"unknown side '{edge}' ({string.Join(", ", Simulation.ArenaLayout.Sides)})");
        if (a.PlayerSpawns.Length == 0) report.Error(file, "playerSpawns", "needs at least one spawn point");
        Simulation.ArenaLayout layout = Simulation.ArenaLayout.From(a);
        for (int i = 0; i < a.PlayerSpawns.Length; i++)
        {
            ArenaPointDef p = a.PlayerSpawns[i];
            if (!layout.InBounds(p.X, p.Y, 0.5f)) report.Error(file, $"playerSpawns[{i}]", "must be inside the arena (0.5 u from the edge)");
            else if (layout.Blocked(p.X, p.Y, 0.5f)) report.Error(file, $"playerSpawns[{i}]", "is inside or touching an obstacle");
        }
        ValidateArenaLayouts(a, file, features, report);
    }

    private static bool IsHexColor(string s) =>
        s.Length == 7 && s[0] == '#' && s.Skip(1).All(Uri.IsHexDigit);

    /// <summary>Check effects and resolve each verb call to its plug-in and typed parameters.</summary>
    private static CompiledEffect[] CompileEffects(EffectDef[] defs, string sourceId, string file, EffectCompileContext ctx, ref int nextKey)
    {
        var result = new List<CompiledEffect>(defs.Length);
        for (int i = 0; i < defs.Length; i++)
        {
            EffectDef fx = defs[i];
            string field = $"effects[{i}]";
            bool ok = true;
            if (!fx.On.StartsWith("trigger:", StringComparison.Ordinal) || !ctx.Tags.Contains(fx.On))
            {
                ctx.Report.Error(file, $"{field}.on", $"'{fx.On}' is not a trigger: tag in the tag registry");
                ok = false;
            }
            float chance = fx.If?.Chance ?? 1f;
            bool? aimedOnly = fx.If?.Aimed;
            if (chance is < 0f or > 1f)
            {
                ctx.Report.Error(file, $"{field}.if.chance", "must be between 0 and 1");
                ok = false;
            }
            if (fx.Do.Length == 0) ctx.Report.Warn(file, $"{field}.do", "effect does nothing");

            var calls = new List<CompiledVerbCall>(fx.Do.Length);
            for (int c = 0; c < fx.Do.Length; c++)
            {
                VerbCallDef call = fx.Do[c];
                string callField = $"{field}.do[{c}]";
                if (!ctx.Plugins.TryGetVerb(call.Verb, out IEffectVerb verb))
                {
                    ctx.Report.Error(file, $"{callField}.verb", $"unknown verb '{call.Verb}' (known: {string.Join(", ", ctx.Plugins.Verbs.Select(v => v.Id))})");
                    ok = false;
                    continue;
                }
                if ((verb.Contexts & VerbContexts.Player) == 0) // ADR-0004 §8: an encounter verb can't run in a player effect
                {
                    ctx.Report.Error(file, $"{callField}.verb", $"{verb.Id} runs in boss patterns only, not in a player effect");
                    ok = false;
                    continue;
                }
                object? parameters;
                try
                {
                    parameters = JsonSerializer.Deserialize(JsonSerializer.SerializeToElement(call.Params, Json), verb.ParamsType, Json);
                }
                catch (JsonException ex)
                {
                    ctx.Report.Error(file, callField, $"{verb.Id}: {CleanMessage(ex.Message)}");
                    ok = false;
                    continue;
                }
                if (parameters == null)
                {
                    ctx.Report.Error(file, callField, $"{verb.Id}: missing parameters");
                    ok = false;
                    continue;
                }
                int before = ctx.Report.ErrorCount;
                verb.Validate(parameters, new ParamValidation(ctx.Tags, ctx.KnownIds, ctx.Report, file, callField));
                if (ctx.Report.ErrorCount != before) ok = false;
                calls.Add(new CompiledVerbCall(verb, parameters));
            }
            if (fx.If?.Source is TagFilterDef sf)
                foreach (string t in sf.All.Concat(sf.Any).Concat(sf.None))
                    if (!ctx.Tags.Contains(t)) { ctx.Report.Error(file, $"{field}.if.source", $"unknown tag '{t}'"); ok = false; }
            if (fx.CooldownFrames < 0) { ctx.Report.Error(file, $"{field}.cooldownFrames", "must be >= 0"); ok = false; }
            if (fx.If?.TargetState is not (null or "frozen")) { ctx.Report.Error(file, $"{field}.if.targetState", "must be 'frozen' or left out"); ok = false; }
            if (fx.If?.TargetStatus is string onStatus && !(onStatus.StartsWith("status/", StringComparison.Ordinal) && ctx.KnownIds.Contains(onStatus))) { ctx.Report.Error(file, $"{field}.if.targetStatus", $"unknown status '{onStatus}'"); ok = false; }
            if (fx.If?.EveryNth < 0) { ctx.Report.Error(file, $"{field}.if.everyNth", "must be >= 0"); ok = false; }
            if (fx.If?.HpAtOrBelow is not (null or (> 0f and <= 1f))) { ctx.Report.Error(file, $"{field}.if.hpAtOrBelow", "must be a share of HP (0-1)"); ok = false; }
            if (fx.If?.UnhurtSeconds < 0f) { ctx.Report.Error(file, $"{field}.if.unhurtSeconds", "must be >= 0"); ok = false; }
            if (ok) result.Add(new CompiledEffect(nextKey++, sourceId, fx.On, chance, calls.ToArray(), aimedOnly, fx.If?.Source, fx.CooldownFrames,
                                                  fx.If?.Crit, fx.If?.TargetState == "frozen", fx.CooldownPerWeapon, fx.If?.Moving,
                                                  fx.If?.TargetStatus, fx.If?.OncePerTarget == true, fx.If?.EveryNth ?? 0, fx.If?.HpAtOrBelow,
                                                  (int)MathF.Round((fx.If?.UnhurtSeconds ?? 0f) * Simulation.SimConstants.TickRate)));
        }
        return result.ToArray();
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
        if (item.Rarity is < 1 or > 3) report.Error(file, "rarity", "must be 1-3");
        ValidateModifiers(item.Modifiers, "modifiers", file, tags, stats, report);
        ValidateCountModifiers(item.CountModifiers, file, stats, report);
        if (item.Aura is PlayerAuraDef aura) ValidateAura(aura, file, stats, report);
        if (item.PriceRisePerCopy < 0) report.Error(file, "priceRisePerCopy", "must be >= 0");
        if (item.PriceRisePerCopy > 0 && item.Unique) report.Error(file, "priceRisePerCopy", "a unique item is only sold once");
    }

    private static void ValidateCountModifiers(CountModifierDef[] mods, string file, Stats.StatRegistry stats, ValidationReport report)
    {
        for (int i = 0; i < mods.Length; i++)
        {
            if (!stats.Contains(mods[i].Stat)) report.Error(file, $"countModifiers[{i}].stat", $"unknown stat '{mods[i].Stat}'");
            if (!World.CountSources.ContainsKey(mods[i].Count))
                report.Error(file, $"countModifiers[{i}].count", $"unknown count '{mods[i].Count}' (known: {string.Join(", ", World.CountSources.Keys)})");
            if (mods[i].Status != null && mods[i].Count != "count/enemies-near") report.Error(file, $"countModifiers[{i}].status", "only count/enemies-near reads a status");
        }
    }

    private static readonly System.Text.RegularExpressions.Regex DifficultyIdPattern = new("^difficulty/[a-z0-9]+(-[a-z0-9]+)*$");

    /// <summary>Variants (Q-239): a real enemy to stand in for, that no variant stands in for itself, on known steps and never in a pool.</summary>
    private static void ValidateVariants(SortedDictionary<string, EnemyDef> enemies, Dictionary<string, string> files,
                                         SortedDictionary<string, (DifficultyDef Def, string File)> steps, SortedDictionary<string, BiomeDef> biomes,
                                         List<CompiledWave> waves, Dictionary<string, string> waveFiles, ValidationReport report)
    {
        foreach (EnemyDef e in enemies.Values)
        {
            if (e.Shield is { } s && (s.HalfAngleDegrees is <= 0f or > 180f || s.Block is <= 0f or > 1f)) report.Error(files[e.Id], "shield", "halfAngleDegrees in (0, 180], block in (0, 1]");
            if (e.Variant is not { } v) continue;
            string file = files[e.Id];
            if (!enemies.TryGetValue(v.Of, out EnemyDef? of) || of.Variant != null || v.Of == e.Id) report.Error(file, "variant.of", $"'{v.Of}' isn't an enemy a variant can stand in for");
            if (v.Share.Count == 0) report.Error(file, "variant.share", "needs at least one step");
            foreach ((string step, float share) in v.Share)
                if (!steps.ContainsKey(step)) report.Error(file, "variant.share", $"unknown difficulty '{step}'");
                else if (!(share >= 0f && share <= 1f)) report.Error(file, "variant.share", "shares are 0 to 1");
            foreach (string b in v.Biomes)
                if (!biomes.ContainsKey(b)) report.Error(file, "variant.biomes", $"unknown biome '{b}'");
        }
        foreach (CompiledWave w in waves)
            foreach (string id in w.Def.Spawns.Pool)
                if (enemies.TryGetValue(id, out EnemyDef? e) && e.Variant != null) report.Error(waveFiles[w.Def.Id], "spawns.pool", $"'{id}' is a variant: list '{e.Variant.Of}', the ladder brings it");
    }

    /// <summary>
    /// The difficulties registry lint (difficulty.md "Loader validation"): rules 1–4 and 6, plus a warning-only telegraph
    /// pass (rule 5). Unknown fields are already errors (rule 7).
    /// </summary>
    private static void ValidateDifficulties(SortedDictionary<string, (DifficultyDef Def, string File)> defs, CombatRulesDef combat,
                                             List<CompiledWave> waves, SortedDictionary<string, EnemyDef> enemies,
                                             List<Enemies.CompiledBehaviour[]> behaviours, ValidationReport report)
    {
        if (defs.Count == 0) return;
        foreach ((DifficultyDef d, string file) in defs.Values)
        {
            string f = $"difficulties[{d.Id}]";
            // 1. ID, display and description.
            if (!DifficultyIdPattern.IsMatch(d.Id)) report.Error(file, $"{f}.id", "must be difficulty/<kebab-case>");
            if (string.IsNullOrWhiteSpace(d.Display) || d.Display.Length > 12) report.Error(file, $"{f}.display", "1-12 characters");
            if (d.Description.Length > 70 || d.Description.Contains('\n')) report.Error(file, $"{f}.description", "one line, at most 70 characters");
            // 3. Multipliers: finite and > 0 (research may be 0); outside 0.25-4 warns.
            foreach ((string name, float v) in new[]
                     {
                         ("budgetMultiplier", d.BudgetMultiplier), ("enemyHpMultiplier", d.EnemyHpMultiplier), ("enemyDamageMultiplier", d.EnemyDamageMultiplier),
                         ("eliteChanceMultiplier", d.EliteChanceMultiplier), ("eliteSpeedMultiplier", d.EliteSpeedMultiplier), ("telegraphMultiplier", d.TelegraphMultiplier),
                         ("healDropMultiplier", d.HealDropMultiplier), ("bossHpMultiplier", d.BossHpMultiplier), ("objectiveHpMultiplier", d.ObjectiveHpMultiplier),
                         ("xpPerKillMultiplier", d.XpPerKillMultiplier), ("currencyPerKillMultiplier", d.CurrencyPerKillMultiplier), ("researchMultiplier", d.ResearchMultiplier),
                     })
            {
                bool zeroOk = name == "researchMultiplier";
                if (!float.IsFinite(v) || v < 0f || (v == 0f && !zeroOk)) report.Error(file, $"{f}.{name}", zeroOk ? "must be finite and >= 0" : "must be finite and > 0");
                else if (v != 0f && v is < 0.25f or > 4f) report.Warn(file, $"{f}.{name}", $"{v} is outside 0.25-4");
            }
            foreach ((string name, float[] v) in new[] { ("budgetByPlayers", d.BudgetByPlayers), ("enemyDamageByPlayers", d.EnemyDamageByPlayers) })
                if (v.Length != SimConstants.MaxPlayers || Array.Exists(v, x => !float.IsFinite(x) || x <= 0f))
                    report.Error(file, $"{f}.{name}", "needs 4 values > 0 (1-4 players)");
            if (d.EliteTraits is < 1 or > 2) report.Error(file, $"{f}.eliteTraits", "1 or 2");
            foreach ((string biome, float v) in d.BudgetByBiome)
                if (!float.IsFinite(v) || v <= 0f) report.Error(file, $"{f}.budgetByBiome", $"{biome} must be > 0");
            // Research is fixed-point (‰, QA G02): more than 3 decimals would be rounded.
            if (float.IsFinite(d.ResearchMultiplier) && d.ResearchMultiplier is >= 0f and < 1000f
                && (decimal)d.ResearchMultiplier * 1000m is decimal permille && permille != decimal.Truncate(permille))
                report.Warn(file, $"{f}.researchMultiplier", $"{d.ResearchMultiplier} has more than 3 decimals; research uses {Profile.ProfileRules.Permille(d.ResearchMultiplier)}‰");
            // 4. Revive pool: reviveCharges[n] + bonus >= 0 for every player count (0 warns: no second wind).
            for (int n = 1; n <= SimConstants.MaxPlayers && combat.ReviveCharges.Length > 0; n++)
            {
                int pool = combat.ReviveCharges[Math.Min(n, combat.ReviveCharges.Length) - 1] + d.ReviveChargesBonus;
                if (pool < 0) report.Error(file, $"{f}.reviveChargesBonus", $"leaves {pool} revive charges at {n}P");
                else if (pool == 0) report.Warn(file, $"{f}.reviveChargesBonus", $"leaves no revive charge at {n}P (no second wind)");
            }
            // 6. Derived clamps that the difficulty hits.
            foreach (CompiledWave w in waves)
            {
                if (w.Def.Spawns.Budget is not WaveBudgetDef b || b.EliteChanceMultiplier.Length != SimConstants.MaxPlayers) continue;
                for (int n = 0; n < SimConstants.MaxPlayers; n++)
                    if (b.EliteChance * b.EliteChanceMultiplier[n] * d.EliteChanceMultiplier > Simulation.RunScaling.EliteChanceClamp)
                    {
                        report.Warn(file, $"{f}.eliteChanceMultiplier", $"{w.Def.Id} at {n + 1}P: elite chance clamps at {Simulation.RunScaling.EliteChanceClamp}");
                        break;
                    }
            }
            if (d.EliteSpeedMultiplier != 1f)
                foreach (EnemyDef e in enemies.Values)
                    if (e.Stats.MoveSpeed * d.EliteSpeedMultiplier > combat.EnemySpeedCap)
                        report.Warn(file, $"{f}.eliteSpeedMultiplier", $"{e.Id} as an elite clamps at enemySpeedCap {combat.EnemySpeedCap}");
            // 5. Telegraph lint (warning only): a scaled wind-up or spawn marker that the floor has to clamp.
            if (d.TelegraphMultiplier < 1f)
            {
                int floor = combat.TelegraphFloorTicks, clamped = 0;
                foreach (Enemies.CompiledBehaviour[] list in behaviours)
                    foreach (Enemies.CompiledBehaviour cb in list)
                        foreach (int t in cb.Behaviour.WindupTicks(cb.Params))
                            if (Simulation.RunScaling.ScaleTicks(t, d.TelegraphMultiplier) < floor) clamped++;
                foreach (CompiledWave w in waves)
                    if (w.Def.Spawns.SpawnMarkerTicks > 0 && Simulation.RunScaling.ScaleTicks(w.Def.Spawns.SpawnMarkerTicks, d.TelegraphMultiplier) < floor) clamped++;
                if (clamped > 0) report.Warn(file, $"{f}.telegraphMultiplier", $"{clamped} telegraph(s) are clamped by the {floor}-tick floor");
            }
        }
        // 2. Exactly one default; order ties warn (broken by ID).
        int defaults = defs.Values.Count(x => x.Def.Default);
        if (defaults != 1)
            report.Error(defs.Values.First().File, "difficulties", $"exactly one loaded difficulty must be the default (found {defaults})");
        foreach (IGrouping<int, (DifficultyDef Def, string File)> tie in defs.Values.GroupBy(x => x.Def.Order).Where(g => g.Count() > 1))
            report.Warn(tie.First().File, "difficulties", $"order {tie.Key} is shared by {string.Join(", ", tie.Select(x => x.Def.Id))} (sorted by ID)");
    }

    /// <summary>Research term keys a <c>labels</c> entry may name (meta-unlocks.md §1; the outcome keys come from <see cref="RunOutcome"/>).</summary>
    internal static readonly string[] ResearchLabelKeys = ["base", "slotsCleared", "slotsFailed", "bossKills", "multiplier", "floor", "none.scenario", "none.tainted", "none.noFights"];

    /// <summary>The run outcomes <c>outcomeBonus</c> may name: every <see cref="RunOutcome"/> but Running, in lower case.</summary>
    internal static IEnumerable<string> OutcomeKeys() =>
        Enum.GetNames<RunOutcome>().Where(n => n != nameof(RunOutcome.Running)).Select(n => n.ToLowerInvariant());

    /// <summary><c>registries/meta.json</c> (M4 Issue 5): every research term is an integer >= 0; the history keeps >= 1 run.</summary>
    private static void ValidateMeta(MetaRulesDef m, string file, ValidationReport report)
    {
        ResearchRulesDef r = m.Research;
        foreach ((string name, int v) in new[]
                 {
                     ("research.base", r.Base), ("research.perSlotCleared", r.PerSlotCleared), ("research.perSlotFailed", r.PerSlotFailed),
                     ("research.perBossKill", r.PerBossKill), ("research.lostFloor", r.LostFloor), ("research.floorMinSlotsEnded", r.FloorMinSlotsEnded),
                 })
            if (v < 0) report.Error(file, name, "must be >= 0");
        string[] outcomes = [.. OutcomeKeys()];
        foreach ((string key, int v) in r.OutcomeBonus)
        {
            if (!outcomes.Contains(key)) report.Error(file, $"research.outcomeBonus.{key}", $"unknown outcome (known: {string.Join(", ", outcomes)})");
            if (v < 0) report.Error(file, $"research.outcomeBonus.{key}", "must be >= 0");
        }
        foreach (string key in r.Labels.Keys)
            if (!ResearchLabelKeys.Contains(key) && !outcomes.Any(o => key == "outcome." + o))
                report.Warn(file, $"research.labels.{key}", "not a research term; it is never shown");
        if (m.RunHistoryMax < 1) report.Error(file, "runHistoryMax", "must be >= 1");
    }

    private static void ValidateProgression(ProgressionRulesDef r, string file, ValidationReport report)
    {
        if (r.XpMultiplier.Length != SimConstants.MaxPlayers || r.CurrencyMultiplier.Length != SimConstants.MaxPlayers)
            report.Error(file, "xpMultiplier", "xpMultiplier and currencyMultiplier need 4 values (1-4 players)");
        if (r.XpMultiplier.Any(x => !(x >= 0f)) || r.CurrencyMultiplier.Any(x => !(x >= 0f))) report.Error(file, "xpMultiplier", "multipliers must be >= 0");
        if (!(r.LevelXpBase > 0f) || r.LevelXpStep < 0f) report.Error(file, "levelXpBase", "levelXpBase must be > 0 and levelXpStep >= 0");
        if (!(r.CollectRadius > 0f) || r.MagnetRadius < r.CollectRadius || r.MagnetSpeed < 0f) report.Error(file, "magnetRadius", "collectRadius > 0, magnetRadius >= collectRadius, magnetSpeed >= 0");
        if (r.MaxFloorPickups < 1) report.Error(file, "maxFloorPickups", "must be >= 1");
        if (r.HealPickups is HealPickupRulesDef hp)
        {
            if (hp.Chance < 0f || hp.EliteChance < 0f || hp.MaxChance is < 0f or > 1f) report.Error(file, "healPickups", "chances must be 0..1");
            if (hp.ChanceMultiplier.Length == 0 || hp.MaxPerWave.Length == 0) report.Error(file, "healPickups", "chanceMultiplier and maxPerWave need a value per player count");
            if (hp.MaxOnFloor < 1 || !(hp.HealFraction > 0f) || hp.MaxHealFraction < hp.HealFraction || !(hp.Radius > 0f) || !(hp.CollectRadius > 0f))
                report.Error(file, "healPickups", "maxOnFloor >= 1, healFraction > 0, maxHealFraction >= healFraction, radii > 0");
        }
        if (r.XpPerThreat < 0f || r.CurrencyPerThreat < 0f || r.EliteRewardMultiplier < 0f) report.Error(file, "xpPerThreat", "rewards must be >= 0");
        if (r.TimeBonus.AmountByWave.Length == 0 || Array.Exists(r.TimeBonus.AmountByWave, a => a.Length != 2))
            report.Error(file, "timeBonus.amountByWave", "needs at least one [wave, amount] pair");
        if (!(r.TimeBonus.FadeStepSeconds > 0f) || r.TimeBonus.FadeStep is <= 0f or > 1f) report.Error(file, "timeBonus", "fadeStepSeconds > 0, fadeStep in (0, 1]");
        if (!(r.SoftLimit.StepSeconds > 0f)) report.Error(file, "softLimit.stepSeconds", "must be > 0");
    }

    /// <summary>The recipe graph (PRD story 53): known parents and result, no Evolved parent, no pair twice, fusesWith agrees.</summary>
    private static void ValidateRecipes(SortedDictionary<string, RecipeDef> recipes, Dictionary<string, string> files, SortedDictionary<string, WeaponDef> weapons, ValidationReport report)
    {
        var pairs = new Dictionary<string, string>();
        foreach (RecipeDef r in recipes.Values)
        {
            string f = files[r.Id];
            bool Evolved(WeaponDef w) => Array.IndexOf(w.Tags, EngineTags.TierEvolved) >= 0;
            if (r.Parents.Length != 2 || r.Parents[0] == r.Parents[1]) { report.Error(f, "parents", "needs two different weapons (same weapon twice is a combine)"); continue; }
            foreach (string p in r.Parents)
            {
                if (!weapons.TryGetValue(p, out WeaponDef? pw)) report.Error(f, "parents", $"unknown weapon '{p}'");
                else if (Evolved(pw)) report.Error(f, "parents", $"'{p}' is Evolved: Evolved weapons never fuse again");
            }
            if (!weapons.TryGetValue(r.Result, out WeaponDef? res)) report.Error(f, "result", $"unknown weapon '{r.Result}'");
            else if (!Evolved(res)) report.Error(f, "result", $"'{r.Result}' must be tagged {EngineTags.TierEvolved}");
            string key = string.Join("+", r.Parents.OrderBy(x => x, StringComparer.Ordinal));
            if (pairs.TryGetValue(key, out string? other)) report.Error(f, "parents", $"the pair {key} already fuses in {other}");
            else pairs[key] = r.Id;
            for (int i = 0; i < 2; i++)
                if (weapons.TryGetValue(r.Parents[i], out WeaponDef? pw) && pw.FusesWith.Length > 0 && Array.IndexOf(pw.FusesWith, r.Parents[1 - i]) < 0)
                    report.Warn(f, "parents", $"'{r.Parents[i]}' doesn't list '{r.Parents[1 - i]}' in fusesWith (hints read fusesWith)");
        }
    }

    private static void ValidateMutation(MutationDef m, string file, TagRegistry tags, Stats.StatRegistry stats, SortedDictionary<string, CharacterDef> characters, ValidationReport report)
    {
        ValidateTags(m.Tags, file, tags, report);
        if (!m.Strain.StartsWith("strain:", StringComparison.Ordinal) || !tags.Contains(m.Strain)) report.Error(file, "strain", $"'{m.Strain}' is not a strain tag");
        if (m.Kind == MutationKind.Implant && (m.Slot == null || !m.Slot.StartsWith("slot:", StringComparison.Ordinal) || !tags.Contains(m.Slot)))
            report.Error(file, "slot", "an implant needs a slot: tag (slot:head, slot:arms, slot:torso, slot:legs)");
        if (m.Kind == MutationKind.Serum && m.Slot != null) report.Error(file, "slot", "serums have no body slot");
        ValidateModifiers(m.Modifiers, "modifiers", file, tags, stats, report);
        ValidateCountModifiers(m.CountModifiers, file, stats, report);
        if (m.Fill != null && (!m.Fill.Element.StartsWith("element:", StringComparison.Ordinal) || !tags.Contains(m.Fill.Element)))
            report.Error(file, "fill.element", $"'{m.Fill.Element}' is not an element tag");
        if (m.Exclusive != null && !characters.ContainsKey(m.Exclusive)) report.Error(file, "exclusive", $"unknown character '{m.Exclusive}'");
        if (!(m.Weight > 0f)) report.Error(file, "weight", "must be > 0");
        foreach (TagFilterDef need in m.Needs)
            foreach (string t in need.All.Concat(need.Any).Concat(need.None))
                if (!tags.Contains(t)) report.Error(file, "needs", $"unknown tag '{t}'");
        if (m.Aura is PlayerAuraDef aura) ValidateAura(aura, file, stats, report);
    }

    private static void ValidateAura(PlayerAuraDef aura, string file, Stats.StatRegistry stats, ValidationReport report)
    {
        if (!stats.Contains(aura.Stat)) report.Error(file, "aura.stat", $"unknown stat '{aura.Stat}'");
        if (aura.ScaleStat != null && !stats.Contains(aura.ScaleStat)) report.Error(file, "aura.scaleStat", $"unknown stat '{aura.ScaleStat}'");
        if (!(aura.Radius > 0f)) report.Error(file, "aura.radius", "must be > 0");
        if (aura.Ally < 0f || aura.Self < 0f || aura.Max < 0f) report.Error(file, "aura", "ally, self and max must be >= 0");
        if (aura.SelfScaleShare is < 0f or > 1f) report.Error(file, "aura.selfScaleShare", "must be 0-1");
        if (aura.SelfScaleShare > 0f && aura.ScaleStat == null) report.Error(file, "aura.selfScaleShare", "needs a scaleStat");
    }

    private static void ValidateStatPicks(StatPickPoolDef pool, string file, Stats.StatRegistry stats, SortedDictionary<string, CharacterDef> characters, ValidationReport report)
    {
        if (pool.CardsPerOffer < 1) report.Error(file, "cardsPerOffer", "must be >= 1");
        if (pool.TierOdds.Length == 0 || pool.TierOdds.Any(t => t.Weights.Length != 3 || t.Weights.Any(w => w < 0) || t.Weights.Sum() <= 0))
            report.Error(file, "tierOdds", "each entry needs 3 weights >= 0, not all 0");
        for (int i = 0; i < pool.Cards.Length; i++)
        {
            StatPickCardDef c = pool.Cards[i];
            if (!stats.Contains(c.Stat)) report.Error(file, $"cards[{i}].stat", $"unknown stat '{c.Stat}'");
            if (c.Values.Length != 3) report.Error(file, $"cards[{i}].values", "needs 3 values (tiers I-III)");
            if (!(c.Weight > 0f)) report.Error(file, $"cards[{i}].weight", "must be > 0");
            foreach (string l in c.Lean)
                if (!characters.ContainsKey(l)) report.Error(file, $"cards[{i}].lean", $"unknown character '{l}'");
        }
        if (pool.LuckPerPoint is not (>= 0f and <= 0.1f)) report.Error(file, "luckPerPoint", "must be 0-0.1");
        if (pool.Cards.Length > 0 && pool.Cards.Length < pool.CardsPerOffer)
            report.Error(file, "cards", $"needs at least {pool.CardsPerOffer} cards (no duplicate stats in a roll)");
    }

    private static List<CompiledBranchReward> CompileBranchRewards(SortedDictionary<string, (BranchRewardDef Def, string File)> defs, PluginRegistry plugins,
                                                                   TagRegistry tags, ValidationReport report)
    {
        var result = new List<CompiledBranchReward>();
        var noIds = new HashSet<string>();
        foreach ((BranchRewardDef d, string file) in defs.Values)
        {
            string field = $"branchRewards[{d.Id}]";
            if (!d.Id.StartsWith("branch-reward/", StringComparison.Ordinal)) { report.Error(file, field, $"'{d.Id}' must look like branch-reward/<name>"); continue; }
            if (!plugins.TryGetBranchReward(d.Logic, out Runs.IBranchReward logic))
            {
                report.Error(file, $"{field}.logic", $"unknown reward plug-in '{d.Logic}' (known: {string.Join(", ", plugins.BranchRewards.Select(r => r.Id))})");
                continue;
            }
            object? parameters = ParsePluginParams(d.Params, logic.ParamsType, logic.Id, file, $"{field}.params", report);
            if (parameters == null) continue;
            int before = report.ErrorCount;
            logic.Validate(parameters, new ParamValidation(tags, noIds, report, file, $"{field}.params"));
            var conditions = new List<(Runs.IBranchCondition, object)>();
            foreach (BranchConditionDef c in d.Conditions)
            {
                if (!plugins.TryGetBranchCondition(c.Id, out Runs.IBranchCondition cond)) { report.Error(file, $"{field}.conditions", $"unknown condition '{c.Id}'"); continue; }
                object cp = System.Text.Json.JsonSerializer.Deserialize(System.Text.Json.JsonSerializer.Serialize(new { min = c.Min }, Json), cond.ParamsType, Json)!; // the row's id isn't a parameter
                cond.Validate(cp, new ParamValidation(tags, noIds, report, file, $"{field}.conditions"));
                conditions.Add((cond, cp));
            }
            if (report.ErrorCount == before) result.Add(new CompiledBranchReward(d, logic, parameters, conditions.ToArray()));
        }
        return result;
    }

    private static object? ParsePluginParams(System.Text.Json.JsonElement raw, Type type, string pluginId, string file, string field, ValidationReport report)
    {
        try
        {
            string json = raw.ValueKind == System.Text.Json.JsonValueKind.Undefined ? "{}" : raw.GetRawText();
            object? p = System.Text.Json.JsonSerializer.Deserialize(json, type, Json);
            if (p == null) report.Error(file, field, $"{pluginId}: missing parameters");
            return p;
        }
        catch (System.Text.Json.JsonException ex)
        {
            report.Error(file, field, $"{pluginId}: {CleanMessage(ex.Message)}");
            return null;
        }
    }

    private static void ValidateBiome(BiomeDef b, string file, SortedDictionary<string, WaveDef> waves, SortedDictionary<string, ArenaDef> arenas,
                                      List<CompiledBranchReward> rewards, ValidationReport report)
    {
        var rewardIds = new HashSet<string>(rewards.Select(r => r.Def.Id));
        if (b.Slots.Length == 0) report.Error(file, "slots", "needs at least one slot");
        if (b.Arena != null && !arenas.ContainsKey(b.Arena)) report.Error(file, "arena", $"unknown arena '{b.Arena}'");
        for (int i = 0; i < b.Slots.Length; i++)
        {
            BiomeSlotDef s = b.Slots[i];
            string f = $"slots[{i}]";
            if ((s.Wave == null) == (s.Branches.Length == 0)) { report.Error(file, f, "a slot has a wave or branches (one, not both)"); continue; }
            if (s.Reward != null && s.Branches.Length > 0) report.Error(file, $"{f}.reward", "a choice slot's rewards belong to its branches");
            if (s.Reward != null && !rewardIds.Contains(s.Reward)) report.Error(file, $"{f}.reward", $"unknown branch reward '{s.Reward}'");
            if (s.Wave != null && !waves.ContainsKey(s.Wave)) report.Error(file, $"{f}.wave", $"unknown wave '{s.Wave}'");
            if (s.Branches.Length == 1) report.Warn(file, $"{f}.branches", "a choice with one branch is no choice");
            for (int j = 0; j < s.Branches.Length; j++)
            {
                if (!waves.ContainsKey(s.Branches[j].Wave)) report.Error(file, $"{f}.branches[{j}].wave", $"unknown wave '{s.Branches[j].Wave}'");
                if (s.Branches[j].Reward is string rid && !rewardIds.Contains(rid)) report.Error(file, $"{f}.branches[{j}].reward", $"unknown branch reward '{rid}'");
            }
            if (s.Branches.Count(x => x.Default) > 1) report.Error(file, $"{f}.branches", "at most one default branch");
            if (s.Branches.Length > 0 && s.Fallback == null)
                for (int n = 1; n <= SimConstants.MaxPlayers; n++)
                    if (!s.Branches.Any(x => x.Reward is not string rid || rewards.FirstOrDefault(r => r.Def.Id == rid) is not CompiledBranchReward cr || cr.ValidFor(n)))
                    {
                        report.Error(file, $"{f}.branches", $"no branch is valid at {n} player(s) and there's no fallback");
                        break;
                    }
            if (s.Branches.Where(x => x.Reward != null).GroupBy(x => x.Reward).Any(g => g.Count() > 1))
                report.Error(file, $"{f}.branches", "two branches with the same reward (branch-rewards.md §1.1)");
            if (s.Fallback is BranchDef fb)
            {
                if (!waves.ContainsKey(fb.Wave)) report.Error(file, $"{f}.fallback.wave", $"unknown wave '{fb.Wave}'");
                if (fb.Reward is string fr && !rewardIds.Contains(fr)) report.Error(file, $"{f}.fallback.reward", $"unknown branch reward '{fr}'");
            }
        }
    }

    private static void ValidateRun(RunDef r, string file, SortedDictionary<string, WaveDef> waves, SortedDictionary<string, ArenaDef> arenas,
                                    SortedDictionary<string, BiomeDef> biomes, ValidationReport report)
    {
        if ((r.Waves.Length == 0) == (r.Biomes.Length == 0)) report.Error(file, "waves", "a run lists either waves or biomes (one, not both)");
        for (int i = 0; i < r.Waves.Length; i++)
            if (!waves.ContainsKey(r.Waves[i])) report.Error(file, $"waves[{i}]", $"unknown wave '{r.Waves[i]}'");
        for (int i = 0; i < r.Biomes.Length; i++)
            if (!biomes.ContainsKey(r.Biomes[i])) report.Error(file, $"biomes[{i}]", $"unknown biome '{r.Biomes[i]}'");
        if (r.Arena != null && !arenas.ContainsKey(r.Arena)) report.Error(file, "arena", $"unknown arena '{r.Arena}'");
        if (r.ReturnHpFraction is <= 0f or > 1f || r.WaveEndHealFraction is < 0f or > 1f)
            report.Error(file, "returnHpFraction", "returnHpFraction must be in (0, 1], waveEndHealFraction in [0, 1]");
        if (!(r.BreakNudgeSeconds > 0f)) report.Error(file, "breakNudgeSeconds", "must be > 0");
    }

    private static void ValidateTrait(EliteTraitDef t, string file, TagRegistry tags, SortedDictionary<string, EnemyDef> enemies, ValidationReport report)
    {
        if (string.IsNullOrWhiteSpace(t.Display)) report.Error(file, "display", "must not be empty");
        if (t.Armor < 0f || t.ArmorCap < 0f) report.Error(file, "armor", "armor and armorCap must be >= 0");
        if (t.MoveSpeedBonus < -0.5f || t.MoveSpeedBonus > 2f) report.Error(file, "moveSpeedBonus", "must be -0.5 to 2");
        for (int i = 0; i < t.ExcludeEnemies.Length; i++)
            if (!enemies.ContainsKey(t.ExcludeEnemies[i])) report.Error(file, $"excludeEnemies[{i}]", $"unknown enemy '{t.ExcludeEnemies[i]}'");
        if (t.DeathBurst is EliteDeathBurstDef b)
        {
            if (b.FuseTicks < 24) report.Error(file, "deathBurst.fuseTicks", "a death burst telegraphs at least 24 frames (the telegraph floor)");
            if (!(b.Radius > 0f) || b.Damage < 0f) report.Error(file, "deathBurst", "radius must be > 0 and damage >= 0");
            foreach (string tag in b.RadiusByTag.Keys)
                if (!tags.Contains(tag)) report.Error(file, "deathBurst.radiusByTag", $"unknown tag '{tag}'");
        }
    }

    private static void ValidateCharacter(CharacterDef c, string file, TagRegistry tags, Stats.StatRegistry stats,
                                          SortedDictionary<string, WeaponDef> weapons, List<ElementDef> elements, ValidationReport report)
    {
        if (string.IsNullOrWhiteSpace(c.Display)) report.Error(file, "display", "must not be empty");
        if (string.IsNullOrWhiteSpace(c.Role)) report.Error(file, "role", "must not be empty");
        if (c.WeaponSlots is < 1 or > 8) report.Error(file, "weaponSlots", "must be 1-8");
        if (c.StartingWeapons.Length == 0) report.Error(file, "startingWeapons", "needs at least one weapon");
        if (c.StartingWeapons.Length > c.WeaponSlots)
            report.Error(file, "startingWeapons", $"{c.StartingWeapons.Length} weapons don't fit in {c.WeaponSlots} weapon slots");
        ValidateModifiers(c.Modifiers, "modifiers", file, tags, stats, report);
        if (c.Aura is PlayerAuraDef aura) ValidateAura(aura, file, stats, report);
        CheckFilterTags(c.CannotUse, "cannotUse", file, tags, report);
        CheckFilterTags(c.OnlyUse, "onlyUse", file, tags, report);
        for (int i = 0; i < c.StartingWeapons.Length; i++)
        {
            string id = c.StartingWeapons[i];
            if (!weapons.TryGetValue(id, out WeaponDef? w)) report.Error(file, $"startingWeapons[{i}]", $"unknown weapon '{id}'");
            else if (c.OnlyUse.Length > 0 && !w.Tags.Any(c.OnlyUse.Contains))
                report.Error(file, $"startingWeapons[{i}]", $"'{c.StartingWeapons[i]}' has none of the tags in onlyUse");
            else if (w.Tags.FirstOrDefault(c.CannotUse.Contains) is string banned)
                report.Error(file, $"startingWeapons[{i}]", $"'{id}' carries '{banned}', which this character can't use");
        }
        for (int i = 0; i < c.StartingChoices.Length; i++)
        {
            string id = c.StartingChoices[i];
            if (!weapons.TryGetValue(id, out WeaponDef? w)) report.Error(file, $"startingChoices[{i}]", $"unknown weapon '{id}'");
            else if (c.StartingWeapons.Contains(id) || Array.IndexOf(c.StartingChoices, id) != i) report.Error(file, $"startingChoices[{i}]", $"'{id}' is already a start");
            else if (!Runs.StartRules.IsBase(w)) report.Error(file, $"startingChoices[{i}]", $"'{id}' is not a base weapon the shop sells");
            else if (!Runs.StartRules.CanHold(c, w)) report.Error(file, $"startingChoices[{i}]", $"this character can't hold '{id}' (onlyUse, cannotUse)");
        }
        if (c.StartingAny && c.StartingChoices.Length > 0) report.Error(file, "startingAny", "startingAny already covers startingChoices");
        if (c.ElementFill != null && !elements.Any(e => e.Tag == c.ElementFill))
            report.Error(file, "elementFill", $"'{c.ElementFill}' is not an element tag (registries/elements.json)");
    }

    private static void ValidateModifiers(ModifierDef[] mods, string field, string file, TagRegistry tags, Stats.StatRegistry stats, ValidationReport report)
    {
        for (int i = 0; i < mods.Length; i++)
        {
            ModifierDef m = mods[i];
            string f = $"{field}[{i}]";
            if (!stats.Contains(m.Stat)) report.Error(file, $"{f}.stat", $"unknown stat '{m.Stat}' (add it to registries/stats.json first)");
            if (!float.IsFinite(m.Value)) report.Error(file, $"{f}.value", "must be a finite number");
            if (m.When is ModifierConditionDef w && (w.HpAbove is < 0f or > 1f || w.HpAtOrBelow is < 0f or > 1f))
                report.Error(file, $"{f}.when", "HP shares must be between 0 and 1");
            if (m.When?.EveryNthHit is < 2) report.Error(file, $"{f}.when.everyNthHit", "must be >= 2");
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
        bool evolved = w.Tags.Contains(EngineTags.TierEvolved);
        RequireCount(w.Tags, "family", 1, evolved ? 2 : 1, file, report);
        RequireCount(w.Tags, "element", 0, evolved ? 2 : 1, file, report);
        if (w.Tags.Contains(EngineTags.ModeHybrid) && !evolved) report.Error(file, "tags", "mode:hybrid is only allowed on tier:evolved weapons");

        if (w.Stats.Damage <= 0) report.Error(file, "stats.damage", "must be > 0");
        if (w.TierDamage != null && (w.TierDamage.Length != 4 || w.TierDamage.Any(t => !(t > 0f)))) report.Error(file, "tierDamage", "needs 4 values > 0 (T1-T4)");
        if (w.Stats.AttacksPerSecond <= 0) report.Error(file, "stats.attacksPerSecond", "must be > 0");
        if (w.Stats.Range <= 0) report.Error(file, "stats.range", "must be > 0");
        if (w.Stats.ProjectileSpeed <= 0) report.Error(file, "stats.projectileSpeed", "must be > 0");
        if (w.Stats.ProcCoefficient is < 0 or > 1) report.Error(file, "stats.procCoefficient", "must be between 0 and 1");
        if (w.Price < 0) report.Error(file, "price", "must be >= 0");

        // Two-part hybrids and element choice (M2 Evolved).
        if (w.AutoPart != null)
        {
            if (!weapons.TryGetValue(w.AutoPart, out WeaponDef? part)) report.Error(file, "autoPart", $"unknown weapon '{w.AutoPart}'");
            else if (!part.Part) report.Error(file, "autoPart", $"'{w.AutoPart}' must be marked \"part\": true");
            else if (part.AutoPart != null) report.Error(file, "autoPart", $"'{w.AutoPart}' can't have an auto part of its own");
        }
        if (w.Part && (w.InShop || w.FusesWith.Length > 0)) report.Error(file, "part", "a part weapon is never stocked or fused: set inShop false, no fusesWith");
        if (w.HitElement != null && !w.Tags.Contains(w.HitElement)) report.Error(file, "hitElement", $"'{w.HitElement}' isn't one of the weapon's element tags");
        foreach (string el in w.ElementCycle)
            if (!w.Tags.Contains(el) || !el.StartsWith("element:", StringComparison.Ordinal)) report.Error(file, "elementCycle", $"'{el}' isn't one of the weapon's element tags");

        // Recipe-graph rules (ADR-0003 §6.4): Evolved weapons never fuse again, so they can't be partners or have partners.
        if (evolved && w.FusesWith.Length > 0)
            report.Error(file, "fusesWith", "an Evolved weapon (tier:evolved) can't fuse again, so it can't list fusion partners");
        for (int i = 0; i < w.FusesWith.Length; i++)
        {
            if (!weapons.TryGetValue(w.FusesWith[i], out WeaponDef? partner))
                report.Error(file, $"fusesWith[{i}]", $"unknown weapon '{w.FusesWith[i]}'");
            else if (partner.Tags.Contains(EngineTags.TierEvolved))
                report.Error(file, $"fusesWith[{i}]", $"'{partner.Id}' is an Evolved weapon and can't be a fusion parent");
        }
    }

    private static void ValidateEnemy(EnemyDef e, string file, TagRegistry tags, ValidationReport report)
    {
        ValidateTags(e.Tags, file, tags, report);
        if (e.Stats.Hp <= 0) report.Error(file, "stats.hp", "must be > 0");
        if (e.Stats.Radius <= 0) report.Error(file, "stats.radius", "must be > 0");
        if (e.Resist.Displace is not (null or "immune")) report.Error(file, "resist.displace", "must be 'immune' or left out");
        if (e.Boss is BossDef boss)
        {
            if (boss.Phases.Length == 0 || boss.Phases[0].FromHp != 1f) report.Error(file, "boss.phases", "phase 1 starts at fromHp 1.0");
            for (int i = 1; i < boss.Phases.Length; i++)
                if (!(boss.Phases[i].FromHp < boss.Phases[i - 1].FromHp && boss.Phases[i].FromHp > 0f))
                    report.Error(file, $"boss.phases[{i}].fromHp", "phases go down in HP share, each above 0");
            if (boss.HpByPlayers.Length != 4) report.Error(file, "boss.hpByPlayers", "needs 4 values (1-4 players)");
            if (boss.BreatherTicks < 0) report.Error(file, "boss.breatherTicks", "must be >= 0");
            if (!tags.Contains(EngineTags.EnemyBoss) || !e.Tags.Contains(EngineTags.EnemyBoss)) report.Error(file, "tags", $"a boss is tagged {EngineTags.EnemyBoss} (its resist flags, §5.8)");
        }
        if (e.Stats.MoveSpeed < 0) report.Error(file, "stats.moveSpeed", "must be >= 0");
        if (e.ThreatCost < 0) report.Error(file, "threatCost", "must be >= 0");
        if (e.RewardByPlayers is float[] rb && (rb.Length != SimConstants.MaxPlayers || Array.Exists(rb, x => !(x > 0f))))
            report.Error(file, "rewardByPlayers", "4 values (1-4 players), each > 0");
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
            T? value = JsonSerializer.Deserialize<T>(Patched(rel, File.ReadAllText(path), report), Json);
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
                // CR bytes are skipped, so a checkout with CRLF line endings (git autocrlf) and one with LF give the same
                // fingerprint: replays and the golden fixture verify on any machine.
                foreach (byte b in File.ReadAllBytes(Path.Combine(root, file)))
                    if (b != (byte)'\r') Mix(ref h, b);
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
