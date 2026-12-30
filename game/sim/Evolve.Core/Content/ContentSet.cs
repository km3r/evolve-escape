using System;
using System.Collections.Generic;
using System.Linq;
using Evolve.Core.Effects;
using Evolve.Core.Encounters;
using Evolve.Core.Stats;

namespace Evolve.Core.Content;

/// <summary>Registries and plug-ins a <see cref="ContentSet"/> is built from (internal, filled by the loader).</summary>
internal sealed record ContentRegistries(
    TagRegistry Tags,
    StatRegistry Stats,
    IReadOnlyList<StatusDef> Statuses,
    IReadOnlyList<ElementDef> Elements,
    CameraRulesDef Camera,
    CombatRulesDef Combat,
    IReadOnlyList<WaveTypeDef> WaveTypes,
    IReadOnlyList<CompiledStatusLogic?> StatusLogics,
    PluginRegistry Plugins);

/// <summary>A challenge resolved at load time: its file, its plug-in and checked parameters (both null when the plug-in is missing).</summary>
public sealed record CompiledChallenge(ChallengeDef Def, Profile.IChallengeLogic? Logic, object? Params);

/// <summary>A branch reward resolved at load time: its row, logic plug-in, checked parameters and conditions.</summary>
public sealed record CompiledBranchReward(BranchRewardDef Def, Runs.IBranchReward Logic, object Params, (Runs.IBranchCondition Condition, object Params)[] Conditions)
{
    /// <summary>Its plug-in pays nothing (<c>reward/none</c>): the client's check, never the rule ID (N1 Issue 10).</summary>
    public bool IsNone => Logic.IsNone;

    public bool ValidFor(int playersInRun)
    {
        foreach ((Runs.IBranchCondition c, object p) in Conditions)
            if (!c.Holds(p, playersInRun)) return false;
        return true;
    }
}

/// <summary>A wave resolved at load time: its type, objective plug-in with checked parameters, and spawn pool.</summary>
/// <summary>A validated wave. <see cref="TypeCaps"/>: per-type alive caps by enemy index, by player count 1–4 (enemy data, lowered by the wave).</summary>
public sealed record CompiledWave(WaveDef Def, WaveTypeDef Type, IObjectiveType Objective, object ObjectiveParams, int[] Pool,
                                  IReadOnlyDictionary<int, int[]>? TypeCaps = null);

/// <summary>
/// All loaded, validated content. Immutable after loading. Lookups are by full ID (<c>kind/name</c>);
/// ordered lists are sorted by ID so iteration is deterministic.
/// </summary>
public sealed class ContentSet
{
    private readonly SortedDictionary<string, WeaponDef> _weapons;
    private readonly SortedDictionary<string, EnemyDef> _enemies;
    private readonly SortedDictionary<string, ItemDef> _items;
    private readonly Dictionary<string, int> _weaponIndex;
    private readonly Dictionary<string, int> _enemyIndex;
    private readonly Dictionary<string, int> _statusIndex;
    private readonly Dictionary<string, ElementDef> _elementByTag;
    private readonly CompiledEffect[][] _weaponEffects;
    private readonly Dictionary<string, CompiledEffect[]> _itemEffects;
    private readonly Dictionary<string, CompiledWave> _waves;
    private readonly SortedDictionary<string, ArenaDef> _arenas;
    private readonly IReadOnlyList<CompiledStatusLogic?> _statusLogics;
    private Enemies.CompiledBehaviour[][] _behaviours = [];

    internal ContentSet(ContentRegistries registries, IReadOnlyList<string> packs, SortedDictionary<string, WeaponDef> weapons,
                        SortedDictionary<string, EnemyDef> enemies, SortedDictionary<string, ItemDef> items,
                        IReadOnlyDictionary<string, CompiledEffect[]> effects, IReadOnlyList<CompiledWave> waves, SortedDictionary<string, ArenaDef> arenas, string fingerprint)
    {
        Tags = registries.Tags;
        Stats = registries.Stats;
        Statuses = registries.Statuses;
        Elements = registries.Elements;
        Plugins = registries.Plugins;
        Camera = registries.Camera;
        Combat = registries.Combat;
        _statusLogics = registries.StatusLogics;
        Packs = packs;
        _weapons = weapons;
        _enemies = enemies;
        _items = items;
        WeaponList = weapons.Values.ToArray();
        EnemyList = enemies.Values.ToArray();
        ItemList = items.Values.ToArray();
        _weaponIndex = WeaponList.Select((w, i) => (w.Id, i)).ToDictionary(p => p.Id, p => p.i);
        _enemyIndex = EnemyList.Select((e, i) => (e.Id, i)).ToDictionary(p => p.Id, p => p.i);
        _statusIndex = Statuses.Select((s, i) => (s.Id, i)).ToDictionary(p => p.Id, p => p.i);
        _elementByTag = Elements.ToDictionary(e => e.Tag);
        _weaponEffects = WeaponList.Select(w => effects.TryGetValue(w.Id, out CompiledEffect[]? fx) ? fx : []).ToArray();
        _itemEffects = ItemList.ToDictionary(i => i.Id, i => effects.TryGetValue(i.Id, out CompiledEffect[]? fx) ? fx : []);
        WaveTypes = registries.WaveTypes;
        WaveList = waves;
        _waves = waves.ToDictionary(w => w.Def.Id);
        _arenas = arenas;
        ArenaList = arenas.Values.ToArray();
        Fingerprint = fingerprint;

        var ids = new HashSet<string>(StringComparer.Ordinal);
        ids.UnionWith(WeaponList.Select(w => w.Id));
        ids.UnionWith(EnemyList.Select(e => e.Id));
        ids.UnionWith(ItemList.Select(i => i.Id));
        ids.UnionWith(Statuses.Select(st => st.Id));
        ids.UnionWith(Elements.Select(e => e.Id));
        ids.UnionWith(DeployableKinds.Where(k => k.Def.Drone != null).Select(k => k.Def.Id));
        ids.UnionWith(Stats.All.Select(st => st.Id));
        ids.UnionWith(WaveTypes.Select(t => t.Id));
        ids.UnionWith(waves.Select(w => w.Def.Id));
        ids.UnionWith(arenas.Keys);
        _allIds = ids;
    }

    private readonly HashSet<string> _allIds;

    /// <summary>Every content and registry ID that loaded (weapons, enemies, items, characters, statuses, elements, stats, waves, wave types).</summary>
    public IReadOnlySet<string> AllIds => _allIds;

    private Dictionary<string, int> _characterIndex = [];

    internal void SetEliteTraits(EliteTraitDef[] traits)
    {
        // Pairs (steps with eliteTraits 2) are traits too, so everything that asks an elite for its trait keeps asking for one.
        var pairs = new List<EliteTraitDef>();
        for (int a = 0; a < traits.Length; a++)
            for (int b = a + 1; b < traits.Length; b++)
                if (traits[a].Biomes.Length == 0 || traits[b].Biomes.Length == 0 || traits[a].Biomes.Intersect(traits[b].Biomes).Any()) // never both in one biome: no pair
                    pairs.Add(Pair(traits[a], traits[b]));
        EliteTraits = [.. traits, .. pairs];
        _allIds.UnionWith(traits.Select(t => t.Id));
    }

    private static EliteTraitDef Pair(EliteTraitDef a, EliteTraitDef b) => a with
    {
        Id = $"{a.Id}+{b.Id[(b.Id.IndexOf('/') + 1)..]}",
        Display = $"{a.Display}, {b.Display}",
        Description = $"{a.Description} {b.Description}",
        Armor = a.Armor + b.Armor,
        ArmorCap = Math.Max(a.ArmorCap, b.ArmorCap),
        MoveSpeedBonus = a.MoveSpeedBonus + b.MoveSpeedBonus,
        DeathBurst = a.DeathBurst ?? b.DeathBurst,
        Regen = a.Regen ?? b.Regen,
        Rally = a.Rally ?? b.Rally,
        ExcludeEnemies = [.. a.ExcludeEnemies.Union(b.ExcludeEnemies)],
        Biomes = a.Biomes.Length == 0 ? b.Biomes : b.Biomes.Length == 0 ? a.Biomes : [.. a.Biomes.Intersect(b.Biomes)],
        RequiresMovement = a.RequiresMovement || b.RequiresMovement,
        Parts = [a.Id, b.Id],
    };

    private int[][] _variantsOf = [];
    private int[] _baseOf = [];

    /// <summary>The enemies that can take this one's place (<see cref="EnemyVariantDef"/>), in ID order.</summary>
    public int[] VariantsOf(int enemy)
    {
        if (_variantsOf.Length == 0)
        {
            _baseOf = [.. EnemyList.Select((e, i) => e.Variant is { } v && _enemyIndex.TryGetValue(v.Of, out int b) ? b : i)];
            _variantsOf = [.. EnemyList.Select((_, i) => Enumerable.Range(0, EnemyList.Count).Where(k => k != i && _baseOf[k] == i).ToArray())];
        }
        return _variantsOf[enemy];
    }

    /// <summary>The enemy whose place this one takes, or itself. They share caps, attack tokens, and looks and sounds where the variant has none of its own.</summary>
    public int BaseOf(int enemy)
    {
        VariantsOf(enemy);
        return _baseOf[enemy];
    }

    /// <summary>Every elite trait, sorted by ID, then every pair of two (<see cref="EliteTraitDef.Parts"/>).</summary>
    public IReadOnlyList<EliteTraitDef> EliteTraits { get; private set; } = [];

    /// <summary>Position of a trait in <see cref="EliteTraits"/>, or -1.</summary>
    public int EliteTraitIndex(string id)
    {
        for (int i = 0; i < EliteTraits.Count; i++) if (EliteTraits[i].Id == id) return i;
        return -1;
    }

    private Characters.CompiledMechanic?[] _mechanics = [];

    /// <summary>A character's mechanic plug-in with its parameters (index into <see cref="CharacterList"/>), or null.</summary>
    public Characters.CompiledMechanic? CharacterMechanic(int characterIndex) => _mechanics[characterIndex];

    private Dictionary<string, CompiledEffect[]> _characterEffects = new();
    /// <summary>A character's own trigger effects (Q-220).</summary>
    public IReadOnlyList<CompiledEffect> CharacterEffects(string id) => _characterEffects.TryGetValue(id, out CompiledEffect[]? fx) ? fx : [];

    internal void SetCharacters(CharacterDef[] characters, Characters.CompiledMechanic?[] mechanics, Dictionary<string, CompiledEffect[]> effects)
    {
        _characterEffects = effects;
        CharacterList = characters;
        _mechanics = mechanics;
        _characterIndex = characters.Select((c, i) => (c.Id, i)).ToDictionary(p => p.Id, p => p.i);
        _allIds.UnionWith(characters.Select(c => c.Id));
    }

    /// <summary>Every character, sorted by ID (character select lists the unlocked ones).</summary>
    public IReadOnlyList<CharacterDef> CharacterList { get; private set; } = [];
    public bool HasCharacter(string id) => _characterIndex.ContainsKey(id);
    public CharacterDef Character(string id) => _characterIndex.TryGetValue(id, out int i) ? CharacterList[i] : throw new KeyNotFoundException($"unknown character '{id}'");
    internal int CharacterIndex(string id) => _characterIndex.TryGetValue(id, out int i) ? i : throw new KeyNotFoundException(id);

    private Dictionary<string, RunDef> _runs = [];

    /// <summary>XP, level and currency rules (<c>registries/progression.json</c>, M2).</summary>
    public ProgressionRulesDef Progression { get; private set; } = new();

    internal void SetProgression(ProgressionRulesDef rules) => Progression = rules;

    /// <summary>The odd-level stat cards (<c>registries/stat-picks.json</c>, M2).</summary>
    public StatPickPoolDef StatPicks { get; private set; } = new();

    internal void SetStatPicks(StatPickPoolDef pool) => StatPicks = pool;

    /// <summary>Shop rules (<c>registries/shop.json</c>, M2).</summary>
    public ShopRulesDef Shop { get; private set; } = new();

    internal void SetShop(ShopRulesDef rules) => Shop = rules;

    /// <summary>The research formula and run-history cap (<c>registries/meta.json</c>, M4 Issue 5).</summary>
    public MetaRulesDef Meta { get; private set; } = new();

    internal void SetMeta(MetaRulesDef rules) => Meta = rules;

    private Dictionary<string, UnlockDef> _unlocks = new(StringComparer.Ordinal);
    private Dictionary<string, UnlockTypeDef> _unlockTypes = new(StringComparer.Ordinal);
    private ChallengeDef[] _challenges = [];
    private CompiledChallenge[] _challengesInOrder = [];

    internal void SetUnlocks(IEnumerable<UnlockTypeDef> types, ChallengeDef[] challenges, Dictionary<string, UnlockDef> unlocks, CompiledChallenge[] compiled)
    {
        _unlockTypes = types.ToDictionary(t => t.Id, StringComparer.Ordinal);
        _challenges = challenges;
        _unlocks = unlocks;
        _challengesInOrder = [.. compiled.OrderBy(c => c.Def.Order).ThenBy(c => c.Def.Id, StringComparer.Ordinal)];
        _allIds.UnionWith(challenges.Select(c => c.Id));
    }

    /// <summary>Every challenge with its plug-in (null if missing) and parameters, in registry order (<c>order</c>, then ID).</summary>
    public IReadOnlyList<CompiledChallenge> ChallengesInOrder => _challengesInOrder;

    public CompiledChallenge? CompiledChallenge(string id) => Array.Find(_challengesInOrder, c => c.Def.Id == id);

    /// <summary>The content IDs whose <c>unlock.challenge</c> names <paramref name="challengeId"/>, sorted.</summary>
    public string[] UnlockedBy(string challengeId) =>
        [.. _unlocks.Where(kv => kv.Value.Challenge == challengeId).Select(kv => kv.Key).OrderBy(x => x, StringComparer.Ordinal)];

    /// <summary>Unlock types (<c>registries/unlock-types.json</c>), by ID.</summary>
    public IReadOnlyDictionary<string, UnlockTypeDef> UnlockTypes => _unlockTypes;

    /// <summary>Every challenge (<c>challenges/</c>), sorted by ID.</summary>
    public IReadOnlyList<ChallengeDef> ChallengeList => _challenges;

    public ChallengeDef? Challenge(string id) => Array.Find(_challenges, c => c.Id == id);

    /// <summary>The <c>unlock</c> block of a character, weapon, mutation or item, or null (it starts unlocked).</summary>
    public UnlockDef? UnlockOf(string id) => _unlocks.GetValueOrDefault(id);

    /// <summary>
    /// True when the content is available on a fresh profile by its own rule (no block, or a <c>start</c>-type block).
    /// An exclusive mutation also needs its character (<see cref="Profile.UnlockRules.Available"/>).
    /// </summary>
    public bool StartsUnlocked(string id) =>
        UnlockOf(id) is not UnlockDef u || (_unlockTypes.TryGetValue(u.Type, out UnlockTypeDef? t) && t.StartsUnlocked);

    private Dictionary<string, MutationDef> _mutations = [];
    private Dictionary<string, CompiledEffect[]> _mutationEffects = [];

    internal void SetMutations(MutationDef[] mutations, Dictionary<string, CompiledEffect[]> effects)
    {
        MutationList = [.. mutations.Where(m => m.UpgradeOf == null)];
        _mutations = mutations.ToDictionary(m => m.Id);
        _mutationEffects = effects;
        _allIds.UnionWith(mutations.Select(m => m.Id));
    }

    private Dictionary<(string, string), RecipeDef> _recipes = [];
    private Dictionary<string, RecipeDef> _recipeByResult = [];

    internal void SetRecipes(RecipeDef[] recipes)
    {
        RecipeList = recipes;
        _recipes = [];
        _recipeByResult = [];
        foreach (RecipeDef r in recipes)
        {
            _recipeByResult.TryAdd(r.Result, r);
            _recipes[(r.Parents[0], r.Parents[1])] = r;
            _recipes[(r.Parents[1], r.Parents[0])] = r;
        }
        _allIds.UnionWith(recipes.Select(r => r.Id));
    }

    /// <summary>Every fusion recipe, sorted by ID (M2).</summary>
    public IReadOnlyList<RecipeDef> RecipeList { get; private set; } = [];

    /// <summary>The recipe for two weapons (either order), or null.</summary>
    public RecipeDef? RecipeFor(string a, string b) => _recipes.GetValueOrDefault((a, b));

    /// <summary>The recipe that makes an Evolved weapon (its parents can feed it, Q-109), or null.</summary>
    public RecipeDef? RecipeByResult(string evolvedId) => _recipeByResult.GetValueOrDefault(evolvedId);

    private Dictionary<string, StrainDef> _strainByTag = [];
    private Dictionary<string, CompiledEffect[]> _setEffects = [];

    private Dictionary<string, RoleDef> _roles = [];

    private Dictionary<string, SlotRoleDef> _slotRoles = [];

    private LinkDef[] _links = [];
    internal void SetLinks(IEnumerable<LinkDef> links) => _links = [.. links.OrderBy(l => l.Id, StringComparer.Ordinal)];
    /// <summary>Combo themes (<c>registries/links.json</c>), by ID.</summary>
    public IReadOnlyList<LinkDef> Links => _links;

    internal void SetRoles(IEnumerable<RoleDef> roles, IEnumerable<SlotRoleDef> slotRoles)
    {
        _roles = roles.ToDictionary(r => r.Id);
        _slotRoles = slotRoles.ToDictionary(r => r.Id);
    }

    /// <summary>A team role from <c>registries/roles.json</c>, or null.</summary>
    public RoleDef? Role(string id) => _roles.GetValueOrDefault(id);

    /// <summary>Every role, sorted by ID.</summary>
    public IReadOnlyList<RoleDef> Roles => _roles.Values.OrderBy(r => r.Id, StringComparer.Ordinal).ToList();

    /// <summary>A biome slot's role (<c>registries/roles.json</c> <c>slotRoles</c>, N1 Issue 10), or null.</summary>
    public SlotRoleDef? SlotRole(string? id) => id == null ? null : _slotRoles.GetValueOrDefault(id);

    /// <summary>A slot role's display word ("Mini-boss"), or the ID itself when it isn't registered.</summary>
    public string SlotRoleWord(string id) => SlotRole(id)?.Display ?? id;

    /// <summary>Default and bench IDs (<c>presentation/defaults.json</c>, N1 Issue 10).</summary>
    public DefaultsDef Defaults { get; private set; } = DefaultsDef.Legacy;

    internal void SetDefaults(DefaultsDef defaults) => Defaults = defaults;

    private Dictionary<string, int> _deployableIndex = new(StringComparer.Ordinal);

    /// <summary>Deployable kinds (N1 Issue 7) in registry order: the order they run, hash and draw in.</summary>
    public IReadOnlyList<DeployableKind> DeployableKinds { get; private set; } = [];

    /// <summary>Position of a deployable kind in <see cref="DeployableKinds"/>, or -1.</summary>
    public int DeployableIndex(string id) => _deployableIndex.TryGetValue(id, out int i) ? i : -1;

    internal void SetDeployables(IReadOnlyList<DeployableKind> kinds)
    {
        DeployableKinds = kinds;
        _deployableIndex = kinds.ToDictionary(k => k.Def.Id, k => k.Index, StringComparer.Ordinal);
    }

    private Dictionary<string, int> _cueIndex = [];

    internal void SetCues(IReadOnlyList<SimCueDef> cues)
    {
        Cues = cues;
        _cueIndex = cues.Select((c, i) => (c.Id, i)).ToDictionary(p => p.Id, p => p.i);
        _allIds.UnionWith(cues.Select(c => c.Id));
    }

    /// <summary>Every sim cue (<c>registries/cues.json</c> plus any engine cue no pack defines), sorted by ID. A <c>Cue</c> event's <c>Flags</c> index this list.</summary>
    public IReadOnlyList<SimCueDef> Cues { get; private set; } = [];

    /// <summary>Position of a cue in <see cref="Cues"/>, or -1.</summary>
    public int CueIndex(string id) => _cueIndex.TryGetValue(id, out int i) ? i : -1;

    private Dictionary<string, int> _featureIndex = [];

    internal void SetFeatureKinds(IReadOnlyList<FeatureKindDef> kinds)
    {
        FeatureKinds = kinds;
        _featureIndex = kinds.Select((k, i) => (k.Id, i)).ToDictionary(p => p.Id, p => p.i);
        _allIds.UnionWith(kinds.Select(k => k.Id));
    }

    /// <summary>Every arena feature kind (<c>features/</c> plus any engine kind no pack defines), sorted by ID (ADR-0004 §5).</summary>
    public IReadOnlyList<FeatureKindDef> FeatureKinds { get; private set; } = [];

    /// <summary>Position of a feature kind in <see cref="FeatureKinds"/>, or -1.</summary>
    public int FeatureKindIndex(string id) => _featureIndex.TryGetValue(id, out int i) ? i : -1;

    private DifficultyDef[] _difficulties = [];

    internal void SetDifficulties(IEnumerable<DifficultyDef> difficulties)
    {
        _difficulties = difficulties.OrderBy(d => d.Order).ThenBy(d => d.Id, StringComparer.Ordinal).ToArray();
        _allIds.UnionWith(_difficulties.Select(d => d.Id));
    }

    /// <summary>Every difficulty (<c>registries/difficulties.json</c>, M4 Issue 4), sorted by <c>order</c>, ties by ID. Empty when no pack has one.</summary>
    public IReadOnlyList<DifficultyDef> Difficulties => _difficulties;

    /// <summary>Every system a ladder step can close (<c>registries/tools.json</c>, Q-230).</summary>
    public IReadOnlyList<ToolDef> Tools { get; internal set; } = [];

    /// <summary>A difficulty by ID, or null.</summary>
    public DifficultyDef? Difficulty(string id) => Array.Find(_difficulties, d => d.Id == id);

    /// <summary>The entry marked <c>default</c> (the loader guarantees exactly one when any is loaded), or null with no registry.</summary>
    public DifficultyDef? DefaultDifficulty => Array.Find(_difficulties, d => d.Default);

    internal void SetStrains(StrainDef[] strains, Dictionary<string, CompiledEffect[]> setEffects)
    {
        StrainList = strains;
        _strainByTag = strains.ToDictionary(s => s.Tag);
        _setEffects = setEffects;
        _allIds.UnionWith(strains.Select(s => s.Id));
    }

    /// <summary>Every strain, sorted by ID (M2).</summary>
    public IReadOnlyList<StrainDef> StrainList { get; private set; } = [];
    public StrainDef? StrainForTag(string tag) => _strainByTag.GetValueOrDefault(tag);
    /// <summary>A set bonus's compiled effects, keyed <c>strain/x#2</c>.</summary>
    public IReadOnlyList<CompiledEffect> SetEffects(string strainId, int count) => _setEffects.TryGetValue($"{strainId}#{count}", out CompiledEffect[]? fx) ? fx : [];

    /// <summary>What the ID of an implant's Mk II ends in (Q-193).</summary>
    public const string Mk2Suffix = "-mk2";
    /// <summary>The Mk II of an implant, or null.</summary>
    public MutationDef? Mk2Of(string implantId) => _mutations.GetValueOrDefault(implantId + Mk2Suffix);

    /// <summary>Every mutation, sorted by ID (M2). An implant's Mk II isn't in it (<see cref="Mk2Of"/>).</summary>
    public IReadOnlyList<MutationDef> MutationList { get; private set; } = [];
    public bool HasMutation(string id) => _mutations.ContainsKey(id);
    public MutationDef Mutation(string id) => _mutations.TryGetValue(id, out MutationDef? m) ? m : throw new KeyNotFoundException($"unknown mutation '{id}'");
    public IReadOnlyList<CompiledEffect> MutationEffects(string id) => _mutationEffects.TryGetValue(id, out CompiledEffect[]? fx) ? fx : [];

    internal void SetRuns(RunDef[] runs)
    {
        RunList = runs;
        _runs = runs.ToDictionary(r => r.Id);
        _allIds.UnionWith(runs.Select(r => r.Id));
    }

    private Dictionary<string, BiomeDef> _biomes = [];
    private Dictionary<string, CompiledBranchReward> _branchRewards = [];

    internal void SetBranchRewards(List<CompiledBranchReward> rewards)
    {
        BranchRewardList = rewards;
        _branchRewards = rewards.ToDictionary(r => r.Def.Id);
    }

    /// <summary>The branch-reward registry (M3), sorted by ID.</summary>
    public IReadOnlyList<CompiledBranchReward> BranchRewardList { get; private set; } = [];
    public bool HasBranchReward(string id) => _branchRewards.ContainsKey(id);
    public CompiledBranchReward BranchReward(string id) => _branchRewards.TryGetValue(id, out CompiledBranchReward? r) ? r : throw new KeyNotFoundException($"unknown branch reward '{id}'");

    internal void SetBiomes(BiomeDef[] biomes)
    {
        BiomeList = biomes;
        _biomes = biomes.ToDictionary(b => b.Id);
        _allIds.UnionWith(biomes.Select(b => b.Id));
    }

    /// <summary>Every biome, sorted by ID (M3).</summary>
    public IReadOnlyList<BiomeDef> BiomeList { get; private set; } = [];
    public bool HasBiome(string id) => _biomes.ContainsKey(id);
    public BiomeDef Biome(string id) => _biomes.TryGetValue(id, out BiomeDef? b) ? b : throw new KeyNotFoundException($"unknown biome '{id}'");

    /// <summary>How many fights a run has (waves, or every biome's slots).</summary>
    public int RunSlotCount(string runId)
    {
        RunDef r = Run(runId);
        return r.Waves.Length > 0 ? r.Waves.Length : r.Biomes.Sum(b => Biome(b).Slots.Length);
    }

    /// <summary>The arena a run plays in: the run's, else its first biome's.</summary>
    public string? RunArena(string runId)
    {
        RunDef r = Run(runId);
        return r.Arena ?? (r.Biomes.Length > 0 ? Biome(r.Biomes[0]).Arena : null);
    }

    /// <summary>Every run definition, sorted by ID (M2: flat wave lists; M3: biomes).</summary>
    public IReadOnlyList<RunDef> RunList { get; private set; } = [];
    public bool HasRun(string id) => _runs.ContainsKey(id);
    public RunDef Run(string id) => _runs.TryGetValue(id, out RunDef? r) ? r : throw new KeyNotFoundException($"unknown run '{id}'");

    /// <summary>True if any loaded content or registry entry has this ID. Saves use it to skip removed content.</summary>
    public bool Contains(string id) => AllIds.Contains(id);

    public IReadOnlyList<ArenaDef> ArenaList { get; }
    public bool HasArena(string id) => _arenas.ContainsKey(id);
    public ArenaDef Arena(string id) => _arenas.TryGetValue(id, out ArenaDef? a) ? a : throw new KeyNotFoundException($"unknown arena '{id}'");

    public IReadOnlyList<WaveTypeDef> WaveTypes { get; }
    public IReadOnlyList<CompiledWave> WaveList { get; }
    public bool HasWave(string id) => _waves.ContainsKey(id);
    public CompiledWave Wave(string id) => _waves.TryGetValue(id, out CompiledWave? w) ? w : throw new KeyNotFoundException($"unknown wave '{id}'");

    public TagRegistry Tags { get; }
    public StatRegistry Stats { get; }
    public IReadOnlyList<string> Packs { get; }
    public IReadOnlyList<WeaponDef> WeaponList { get; }
    public IReadOnlyList<EnemyDef> EnemyList { get; }
    public IReadOnlyList<ItemDef> ItemList { get; }

    /// <summary>Every status from <c>registries/statuses.json</c>, sorted by ID. Enemies index their status slots by position here.</summary>
    public IReadOnlyList<StatusDef> Statuses { get; }

    /// <summary>Every element from <c>registries/elements.json</c>, sorted by ID.</summary>
    public IReadOnlyList<ElementDef> Elements { get; }

    /// <summary>Camera framing and hard-wall rules.</summary>
    public CameraRulesDef Camera { get; }

    /// <summary>Aiming rules (fallback rate, grace, deadzone).</summary>
    public CombatRulesDef Combat { get; }

    /// <summary>The plug-ins this content was validated against (verbs, later behaviours and objectives).</summary>
    public PluginRegistry Plugins { get; }

    /// <summary>Hash of every content file's path and bytes. Replays record it to detect content changes.</summary>
    public string Fingerprint { get; }

    public WeaponDef Weapon(string id) => _weapons.TryGetValue(id, out WeaponDef? w) ? w : throw new KeyNotFoundException($"unknown weapon '{id}'");
    public EnemyDef Enemy(string id) => _enemies.TryGetValue(id, out EnemyDef? e) ? e : throw new KeyNotFoundException($"unknown enemy '{id}'");
    public ItemDef Item(string id) => _items.TryGetValue(id, out ItemDef? i) ? i : throw new KeyNotFoundException($"unknown item '{id}'");

    public bool HasWeapon(string id) => _weapons.ContainsKey(id);
    public bool HasEnemy(string id) => _enemies.ContainsKey(id);
    public bool HasItem(string id) => _items.ContainsKey(id);

    /// <summary>An enemy's behaviours (index into <see cref="EnemyList"/>), in run order. Empty = chase.</summary>
    public IReadOnlyList<Enemies.CompiledBehaviour> EnemyBehaviours(int enemyIndex) => _behaviours[enemyIndex];

    internal void SetBehaviours(Enemies.CompiledBehaviour[][] behaviours) => _behaviours = behaviours;

    private Encounters.Patterns.CompiledPattern?[] _patterns = [];

    internal void SetPatterns(Encounters.Patterns.CompiledPattern?[] patterns, IReadOnlyList<ChannelDef> channels)
    {
        _patterns = patterns;
        Channels = channels;
        _allIds.UnionWith(channels.Select(c => c.Id));
    }

    /// <summary>A patterned boss's compiled pattern (ADR-0004 §2; index into <see cref="EnemyList"/>), or null: it plays its behaviours.</summary>
    public Encounters.Patterns.CompiledPattern? EnemyPattern(int enemyIndex) => enemyIndex < _patterns.Length ? _patterns[enemyIndex] : null;

    /// <summary>Every boss channel (<c>registries/channels.json</c>), sorted by ID.</summary>
    public IReadOnlyList<ChannelDef> Channels { get; private set; } = [];

    internal void SetReactions(IReadOnlyList<ReactionDef> reactions, float baseFloor = 0f)
    {
        Reactions = reactions;
        ReactionBaseFloor = baseFloor;
    }

    /// <summary><c>reactions.json</c> <c>reactionBaseFloor</c> (interactions.md §16.5): the least base a root-triggered reaction has, before the tier factor. 0 = none.</summary>
    public float ReactionBaseFloor { get; private set; }

    private Weapons.CompiledDelivery[] _deliveries = [];

    internal void SetDeliveries(Weapons.CompiledDelivery[] deliveries) => _deliveries = deliveries;

    /// <summary>A weapon's delivery (index into <see cref="WeaponList"/>); weapons that name none get a projectile.</summary>
    public Weapons.CompiledDelivery WeaponDelivery(int weaponIndex) => _deliveries[weaponIndex];

    /// <summary>Every reaction, in priority order (lowest first, then by ID).</summary>
    public IReadOnlyList<ReactionDef> Reactions { get; private set; } = [];

    /// <summary>A status's logic plug-in with its parameters, or null.</summary>
    public CompiledStatusLogic? StatusLogic(int statusIndex) => _statusLogics[statusIndex];

    /// <summary>The status index an element applies on hit (§4.3), or -1.</summary>
    public int ElementStatus(ElementDef element) => element.Status != null ? StatusIndex(element.Status) : -1;

    /// <summary>Position of a status in <see cref="Statuses"/>, or -1.</summary>
    public int StatusIndex(string id) => _statusIndex.TryGetValue(id, out int i) ? i : -1;

    /// <summary>The element for an <c>element:</c> tag, or null.</summary>
    public ElementDef? ElementForTag(string tag) => _elementByTag.TryGetValue(tag, out ElementDef? e) ? e : null;

    /// <summary>The first element tag on a weapon (its core color), or null for element-less weapons.</summary>
    public ElementDef? WeaponElement(int weaponIndex)
    {
        foreach (string tag in WeaponList[weaponIndex].Tags)
            if (_elementByTag.TryGetValue(tag, out ElementDef? e)) return e;
        return null;
    }

    /// <summary>A weapon's effects, resolved at load time.</summary>
    public IReadOnlyList<CompiledEffect> WeaponEffects(int weaponIndex) => _weaponEffects[weaponIndex];

    /// <summary>An item's effects, resolved at load time.</summary>
    public IReadOnlyList<CompiledEffect> ItemEffects(string itemId) => _itemEffects.TryGetValue(itemId, out CompiledEffect[]? fx) ? fx : [];

    public int WeaponIndex(string id) => _weaponIndex.TryGetValue(id, out int i) ? i : throw new KeyNotFoundException(id);
    internal int EnemyIndex(string id) => _enemyIndex.TryGetValue(id, out int i) ? i : throw new KeyNotFoundException(id);
}
