using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using Evolve.Core.Content;
using Evolve.Core.Runs;

namespace Evolve.Core.Profile;

/// <summary>
/// One codex category from <c>presentation/codex.json</c> (ui-ux §25): where it sits, what it's called, the plug-in that
/// lists its entries (<see cref="Codex.Sources"/>), the word over an entry's body, and what a locked entry says.
/// </summary>
public sealed record CodexCategoryDef(string Id, int Order, string Label, string One, string Source, string LockedText);

/// <summary>One entry: a content ID, and whether the player has it (unlocked, discovered or met).</summary>
public sealed record CodexEntry(string Id, string Display, bool Known);

/// <summary>A category as a profile sees it. <see cref="Known"/> of <see cref="Total"/> is the count on its row.</summary>
public sealed record CodexCategory(CodexCategoryDef Def, IReadOnlyList<CodexEntry> Entries)
{
    public int Known => Entries.Count(e => e.Known);
    public int Total => Entries.Count;
}

/// <summary>What the profile has: usable IDs (<see cref="UnlockRules.Available(ContentSet, ProfileData)"/>), recipes discovered, and things met.</summary>
public sealed record CodexView(IReadOnlySet<string> Available, IReadOnlySet<string> Recipes, IReadOnlySet<string> Met);

/// <summary>
/// The codex (ui-ux §25): everything in the game by category, and what this profile has unlocked, discovered or met. Pure
/// functions of content and profile. Nothing lists content by hand: categories are data, their entries come from the
/// content lists, and which biomes, enemies and bosses belong is read from the runs players can pick.
/// </summary>
public sealed class Codex
{
    /// <summary>The entry plug-ins a category names by ID (rule 9): each lists its content, known or not.</summary>
    public static readonly IReadOnlyDictionary<string, Func<Codex, CodexView, IEnumerable<CodexEntry>>> Sources =
        new Dictionary<string, Func<Codex, CodexView, IEnumerable<CodexEntry>>>(StringComparer.Ordinal)
        {
            ["codex-source/characters"] = (x, v) => x.Content.CharacterList.Select(c => new CodexEntry(c.Id, c.Display, v.Available.Contains(c.Id))),
            ["codex-source/weapons"] = (x, v) => x.Content.WeaponList.Where(w => !w.Part && !x._made.Contains(w.Id))
                .OrderBy(w => w.Display, StringComparer.Ordinal).Select(w => new CodexEntry(w.Id, w.Display, v.Available.Contains(w.Id))),
            ["codex-source/evolved"] = (x, v) => x.Content.RecipeList
                .Select(r => new CodexEntry(r.Result, x.Content.Weapon(r.Result).Display, v.Recipes.Contains(r.Id))).OrderBy(e => e.Display, StringComparer.Ordinal),
            ["codex-source/items"] = (x, v) => x.Content.ItemList.OrderBy(i => i.Rarity).ThenBy(i => i.Display, StringComparer.Ordinal)
                .Select(i => new CodexEntry(i.Id, i.Display, v.Available.Contains(i.Id))),
            ["codex-source/implants"] = (x, v) => x.Mutations(MutationKind.Implant, v),
            ["codex-source/serums"] = (x, v) => x.Mutations(MutationKind.Serum, v),
            ["codex-source/strains"] = (x, _) => x.Content.StrainList.Select(s => new CodexEntry(s.Id, s.Display, true)), // never locked: Help lists them too
            ["codex-source/biomes"] = (x, v) => x.OrMet(x._biomes, v, x.Content.HasBiome).Select(id => new CodexEntry(id, x.Content.Biome(id).Display, v.Met.Contains(id))),
            ["codex-source/enemies"] = (x, v) => x.Foes(v, boss: false),
            ["codex-source/bosses"] = (x, v) => x.Foes(v, boss: true),
        };

    private readonly HashSet<string> _made;
    private readonly List<string> _biomes = [], _foes = [];
    private readonly Dictionary<string, List<string>> _foesIn = new(StringComparer.Ordinal);

    public ContentSet Content { get; }
    /// <summary>The biomes of the runs players can pick, in run order.</summary>
    public IReadOnlyList<string> Biomes => _biomes;

    /// <summary><paramref name="runs"/>: the runs players can pick (menu.json); the default run is always one of them. Test runs' content isn't listed until it's met.</summary>
    public Codex(ContentSet content, IEnumerable<string> runs)
    {
        Content = content;
        _made = [.. content.RecipeList.Select(r => r.Result)];
        foreach (string run in runs.Prepend(content.Defaults.Run).Where(content.HasRun))
            foreach (string b in content.Run(run).Biomes)
            {
                if (_biomes.Contains(b)) continue;
                _biomes.Add(b);
                foreach (string e in FoesIn(b)) if (!_foes.Contains(e)) _foes.Add(e);
            }
    }

    private IEnumerable<CodexEntry> Mutations(MutationKind kind, CodexView v) =>
        Content.MutationList.Where(m => m.Kind == kind).OrderBy(m => m.Strain, StringComparer.Ordinal).ThenBy(m => m.Display, StringComparer.Ordinal)
            .Select(m => new CodexEntry(m.Id, m.Display, v.Available.Contains(m.Id)));

    /// <summary>The listed IDs, then anything else of the kind the player has met (a biome since taken off the menu).</summary>
    private IEnumerable<string> OrMet(List<string> listed, CodexView v, Func<string, bool> kind) =>
        listed.Concat(v.Met.Where(id => kind(id) && !listed.Contains(id)).Order(StringComparer.Ordinal));

    private IEnumerable<CodexEntry> Foes(CodexView v, bool boss) =>
        OrMet(_foes, v, id => Content.HasEnemy(id) && Counts(Content.Enemy(id))).Select(Content.Enemy).Where(e => e.Boss != null == boss)
            .Select(e => new CodexEntry(e.Id, e.Display, v.Met.Contains(e.Id)));

    /// <summary>Whether an enemy is a creature to meet: not an objective target (a vent, a terminal, a nest).</summary>
    public static bool Counts(EnemyDef e) => !e.ObjectiveTarget;

    // ---------------------------------------------------------------- where things are found

    private static IEnumerable<string> WavesOf(BiomeSlotDef s) =>
        (s.Wave is string w ? [w] : Array.Empty<string>()).Concat(s.Branches.Select(b => b.Wave)).Concat(s.Fallback is BranchDef f ? [f.Wave] : []);

    /// <summary>The enemies and bosses a biome's waves can bring, in the order they come, with what those spawn themselves.</summary>
    public IReadOnlyList<string> FoesIn(string biome)
    {
        if (_foesIn.TryGetValue(biome, out List<string>? had)) return had;
        var found = new List<string>();
        foreach (string wave in Content.Biome(biome).Slots.SelectMany(WavesOf)) AddWave(wave, found, biome);
        return _foesIn[biome] = found;
    }

    private void AddWave(string wave, List<string> found, string? biome)
    {
        if (!Content.HasWave(wave)) return;
        WaveDef def = Content.Wave(wave).Def;
        foreach (string id in def.Spawns.Pool) AddFoe(id, found, biome);
        foreach (string id in EnemiesNamed([def.Params])) AddFoe(id, found, biome);
    }

    private void AddFoe(string id, List<string> found, string? biome)
    {
        if (found.Contains(id) || !Content.HasEnemy(id) || !Counts(Content.Enemy(id))) return;
        found.Add(id);
        EnemyDef e = Content.Enemy(id);
        IEnumerable<JsonElement> data = e.Behaviours.Select(b => b.Params);
        if (e.Boss is BossDef boss)
            data = data.Append(boss.Director).Concat(boss.Phases.SelectMany(p => p.OnEnter ?? []))
                .Concat(boss.Attacks?.Values.SelectMany(a => a.Steps) ?? []).Concat(boss.Fragments?.Values ?? Enumerable.Empty<JsonElement>());
        foreach (string child in EnemiesNamed(data)) AddFoe(child, found, biome);
        if (biome == null) return;
        foreach (int v in Content.VariantsOf(Content.EnemyIndex(id))) // the ones that take its place on later steps
            if (Content.EnemyList[v].Variant!.Biomes is { Length: 0 } || Content.EnemyList[v].Variant!.Biomes.Contains(biome)) AddFoe(Content.EnemyList[v].Id, found, biome);
    }

    /// <summary>Every enemy ID written anywhere in plug-in data: a wave's boss, a splitter's children, a boss's deployed turrets.</summary>
    private IEnumerable<string> EnemiesNamed(IEnumerable<JsonElement> data) => data.SelectMany(Strings).Where(Content.HasEnemy);

    private static IEnumerable<string> Strings(JsonElement e) => e.ValueKind switch
    {
        JsonValueKind.String => [e.GetString()!],
        JsonValueKind.Array => e.EnumerateArray().SelectMany(Strings),
        JsonValueKind.Object => e.EnumerateObject().SelectMany(p => Strings(p.Value)),
        _ => [],
    };

    /// <summary>The slot role a boss fights in ("Mini-boss", "Boss"), or null for one that has none.</summary>
    public string? RoleOf(string boss)
    {
        foreach (BiomeSlotDef s in _biomes.SelectMany(b => Content.Biome(b).Slots))
            if (s.Role is string role && s.Wave is string w && Content.HasWave(w) && EnemiesNamed([Content.Wave(w).Def.Params]).Contains(boss))
                return Content.SlotRole(role)?.Display;
        return null;
    }

    /// <summary>"Found in Containment, Overgrown Labs": the listed biomes it comes in that the player has been to; "" when none.</summary>
    public string FoundIn(string foe, CodexView v)
    {
        string[] at = [.. _biomes.Where(b => v.Met.Contains(b) && FoesIn(b).Contains(foe)).Select(b => Content.Biome(b).Display)];
        return at.Length == 0 ? "" : "Found in " + string.Join(", ", at);
    }

    // ---------------------------------------------------------------- what the profile has

    public CodexView View(ProfileData profile) => new(
        UnlockRules.Available(Content, profile).ToHashSet(StringComparer.Ordinal),
        ProfileStore.Installed(profile.DiscoveredRecipes, Content).ToHashSet(StringComparer.Ordinal),
        Met(profile));

    /// <summary>
    /// What the player has met: the profile's list, plus what an older save proves without one. A finished run means the
    /// default run's first biome and its first fight; a cleared run means every fixed fight of that biome, bosses included.
    /// Branch fights and later biomes can't be told from an old save, so they wait until they're met again.
    /// </summary>
    private HashSet<string> Met(ProfileData profile)
    {
        HashSet<string> met = [.. ProfileStore.Installed(profile.Met, Content)]; // dormant IDs stay in the profile only (Q-102)
        if (profile.RunsEnded <= 0 || !Content.HasRun(Content.Defaults.Run) || Content.Run(Content.Defaults.Run).Biomes is not [string first, ..]) return met;
        met.Add(first);
        var fought = new List<string>();
        foreach (string wave in Content.Biome(first).Slots.Select(s => s.Wave).OfType<string>().Take(profile.RunsCleared > 0 ? int.MaxValue : 1)) AddWave(wave, fought, null); // never the ones a later step brings
        met.UnionWith(fought);
        return met;
    }

    /// <summary>The profile with <paramref name="ids"/> met; the same instance when nothing is new.</summary>
    public static ProfileData MarkMet(ProfileData profile, IEnumerable<string> ids)
    {
        string[] all = [.. profile.Met.Union(ids, StringComparer.Ordinal).Order(StringComparer.Ordinal)];
        return all.Length == profile.Met.Length ? profile : profile with { Met = all };
    }

    /// <summary>The categories in order with their entries. One whose source this build doesn't have, or with nothing in it, is left out.</summary>
    public IReadOnlyList<CodexCategory> Build(IEnumerable<CodexCategoryDef> categories, CodexView view) =>
        [.. categories.Where(d => Sources.ContainsKey(d.Source)).OrderBy(d => d.Order).ThenBy(d => d.Id, StringComparer.Ordinal)
            .Select(d => new CodexCategory(d, [.. Sources[d.Source](this, view)])).Where(c => c.Total > 0)];

    // ---------------------------------------------------------------- what a locked entry says

    /// <summary>
    /// How to get a locked entry: its unlock condition, or for an Evolved weapon its parents by their tags (never by name,
    /// as <see cref="RecipeHints"/>). Empty when there is nothing to say but the category's own line. Never the entry's name.
    /// </summary>
    public IReadOnlyList<string> HowTo(string id, ProfileData profile, CodexView view)
    {
        if (Content.RecipeList.FirstOrDefault(r => r.Result == id) is RecipeDef recipe)
            return recipe.Parents.All(view.Available.Contains)
                ? ["Fuse two weapons:", .. recipe.Parents.Select(p => "· " + RecipeHints.Describe(Content.Weapon(p)))]
                : ["Fuse two weapons. One of them is still locked."];
        if (!UnlockRules.IsLockable(Content, id)) return [];
        // An exclusive mutation comes with its character.
        if (Content.HasMutation(id) && Content.Mutation(id).Exclusive is string owner && !view.Available.Contains(owner))
            return ["Comes with a subject you haven't unlocked.", .. HowTo(owner, profile, view)];
        if (UnlockRules.Condition(Content, id, profile) is not UnlockCondition u) return [];
        return Content.UnlockOf(id)?.Cost is int cost
            ? [$"Costs {cost.ToString(CultureInfo.InvariantCulture)} research data. You have {profile.ResearchData.ToString(CultureInfo.InvariantCulture)}.", "Unlock it in the LAB."]
            : [.. new[] { u.Line, u.Condition, u.Detail }.Where(s => s.Length > 0)];
    }
}
