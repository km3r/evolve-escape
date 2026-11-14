using System;
using System.Collections.Generic;
using System.Linq;

namespace Evolve.Core.Content;

/// <summary>The content the unlock lint reads (M4 Issue 6).</summary>
internal sealed record UnlockInputs(
    SortedDictionary<string, (UnlockTypeDef Def, string File)> Types,
    SortedDictionary<string, ChallengeDef> Challenges, Dictionary<string, string> ChallengeFiles,
    SortedDictionary<string, CharacterDef> Characters, Dictionary<string, string> CharacterFiles,
    SortedDictionary<string, WeaponDef> Weapons, Dictionary<string, string> WeaponFiles,
    SortedDictionary<string, MutationDef> Mutations, Dictionary<string, string> MutationFiles,
    SortedDictionary<string, ItemDef> Items, Dictionary<string, string> ItemFiles,
    SortedDictionary<string, RecipeDef> Recipes, Dictionary<string, string> RecipeFiles,
    SortedDictionary<string, StrainDef> Strains);

public static partial class ContentLoader
{
    /// <summary>
    /// Resolve each challenge's plug-in (<c>use</c>) and check its parameters (M4 Issue 8). A missing <c>use</c> or bad
    /// parameters are errors; an unknown plug-in is a warning and the challenge stays inert (never evaluated, progress
    /// kept: meta-unlocks.md §4, a challenge whose plug-in is missing).
    /// </summary>
    private static CompiledChallenge[] CompileChallenges(SortedDictionary<string, ChallengeDef> challenges, Dictionary<string, string> files, EffectCompileContext ctx)
    {
        var result = new List<CompiledChallenge>();
        foreach (ChallengeDef ch in challenges.Values)
        {
            string file = files[ch.Id];
            if (string.IsNullOrWhiteSpace(ch.Display)) ctx.Report.Error(file, "display", "must not be empty");
            if (ch.Use == null)
            {
                ctx.Report.Error(file, "use", $"needs a challenge plug-in (known: {string.Join(", ", ctx.Plugins.Challenges.Select(c => c.Id))})");
                continue;
            }
            if (!ctx.Plugins.TryGetChallenge(ch.Use, out Profile.IChallengeLogic logic))
            {
                ctx.Report.Warn(file, "use", $"unknown challenge plug-in '{ch.Use}': the challenge is never evaluated (known: {string.Join(", ", ctx.Plugins.Challenges.Select(c => c.Id))})");
                result.Add(new CompiledChallenge(ch, null, null));
                continue;
            }
            object? p = ParsePluginParams(ch.Params, logic.ParamsType, logic.Id, file, "params", ctx.Report);
            if (p == null) continue;
            int before = ctx.Report.ErrorCount;
            logic.Validate(p, new Effects.ParamValidation(ctx.Tags, ctx.KnownIds, ctx.Report, file, "params"));
            if (!ch.ProgressText.Contains("{current}", StringComparison.Ordinal)) ctx.Report.Warn(file, "progressText", "doesn't show {current}");
            if (ctx.Report.ErrorCount == before) result.Add(new CompiledChallenge(ch, logic, p));
        }
        return [.. result];
    }

    /// <summary>The <see cref="UnlockDef"/> fields an unlock type may require.</summary>
    private static readonly string[] UnlockFields = ["cost", "challenge"];

    private static readonly System.Text.RegularExpressions.Regex UnlockTypeIdPattern = new("^[a-z0-9]+(-[a-z0-9]+)*$");

    /// <summary>
    /// The unlock lint (meta-unlocks.md §2 "Lint rules", §2.1): each <c>unlock</c> block names a known type with exactly the
    /// fields it needs (research cost &gt; 0, an existing challenge); Evolved weapons can't be locked; every challenge
    /// unlocks something; starting weapons start unlocked; and locking never breaks the fresh-profile pool (elements,
    /// modes per family, strains and their set bonuses, ≥ 3 implants and serums for every character, G13). Pool rules are
    /// relative to the full pool (min(floor, what the content has)), so small content stays valid. Recipes with a locked
    /// parent are a warning that lists them (Q-115). Returns the valid blocks by content ID.
    /// </summary>
    private static Dictionary<string, UnlockDef> ValidateUnlocks(UnlockInputs c, ValidationReport report)
    {
        foreach ((UnlockTypeDef t, string file) in c.Types.Values)
        {
            string f = $"unlockTypes[{t.Id}]";
            if (!UnlockTypeIdPattern.IsMatch(t.Id)) report.Error(file, $"{f}.id", "must be kebab-case");
            if (string.IsNullOrWhiteSpace(t.Display)) report.Error(file, $"{f}.display", "must not be empty");
            foreach (string r in t.Requires)
                if (!UnlockFields.Contains(r)) report.Error(file, $"{f}.requires", $"unknown field '{r}' (known: {string.Join(", ", UnlockFields)})");
            if (t.StartsUnlocked && t.Requires.Length > 0) report.Error(file, $"{f}.requires", "a type that starts unlocked needs no fields");
        }

        var blocks = new List<(string Id, string File, UnlockDef Unlock)>();
        foreach (CharacterDef ch in c.Characters.Values) if (ch.Unlock is UnlockDef u) blocks.Add((ch.Id, c.CharacterFiles[ch.Id], u));
        foreach (WeaponDef w in c.Weapons.Values)
        {
            if (w.Unlock is not UnlockDef u) continue;
            if (w.Tags.Contains(EngineTags.TierEvolved))
            {
                report.Error(c.WeaponFiles[w.Id], "unlock", "Evolved weapons can't be locked (a recipe is available when both parents are)");
                continue;
            }
            blocks.Add((w.Id, c.WeaponFiles[w.Id], u));
        }
        foreach (MutationDef m in c.Mutations.Values) if (m.Unlock is UnlockDef u) blocks.Add((m.Id, c.MutationFiles[m.Id], u));
        foreach (ItemDef i in c.Items.Values) if (i.Unlock is UnlockDef u) blocks.Add((i.Id, c.ItemFiles[i.Id], u));

        var valid = new Dictionary<string, UnlockDef>(StringComparer.Ordinal);
        var referenced = new HashSet<string>(StringComparer.Ordinal);
        foreach ((string id, string file, UnlockDef u) in blocks)
        {
            if (!c.Types.TryGetValue(u.Type, out var type))
            {
                report.Error(file, "unlock.type", $"unknown unlock type '{u.Type}' (registries/unlock-types.json: {string.Join(", ", c.Types.Keys)})");
                continue;
            }
            bool ok = true;
            bool needsCost = type.Def.Requires.Contains("cost"), needsChallenge = type.Def.Requires.Contains("challenge");
            if (needsCost && u.Cost is not > 0) { report.Error(file, "unlock.cost", $"'{u.Type}' needs a research cost > 0"); ok = false; }
            if (!needsCost && u.Cost != null) { report.Error(file, "unlock.cost", $"'{u.Type}' has no cost"); ok = false; }
            if (needsChallenge)
            {
                if (u.Challenge is not string ch || !c.Challenges.ContainsKey(ch)) { report.Error(file, "unlock.challenge", $"'{u.Challenge}' is not a loaded challenge (challenges/)"); ok = false; }
                else referenced.Add(ch);
            }
            else if (u.Challenge != null) { report.Error(file, "unlock.challenge", $"'{u.Type}' has no challenge"); ok = false; }
            if (ok) valid[id] = u;
        }
        foreach (ChallengeDef ch in c.Challenges.Values)
            if (!referenced.Contains(ch.Id)) report.Error(c.ChallengeFiles[ch.Id], "id", "unlocks nothing: no character, weapon, mutation or item names it in unlock.challenge");

        bool Start(string id) => !valid.TryGetValue(id, out UnlockDef? u) || c.Types[u.Type].Def.StartsUnlocked;

        // Starting kits start unlocked (every character, locked ones included).
        foreach (CharacterDef ch in c.Characters.Values)
            for (int i = 0; i < ch.StartingWeapons.Length; i++)
                if (!Start(ch.StartingWeapons[i]))
                    report.Error(c.CharacterFiles[ch.Id], $"startingWeapons[{i}]", $"'{ch.StartingWeapons[i]}' is locked; every starting weapon must start unlocked");

        // Recipes follow their parents (Q-115): a warning lists each recipe a fresh profile can't see.
        foreach (RecipeDef r in c.Recipes.Values)
            if (r.Parents.Where(p => !Start(p)).ToArray() is { Length: > 0 } lockedParents)
                report.Warn(c.RecipeFiles[r.Id], "parents", $"hidden on a fresh profile: locked parent {string.Join(", ", lockedParents)}");

        // The fresh weapon pool stays whole (§2.1 rule 3): every element, and each mode in as many families (up to 2).
        WeaponDef[] pool = [.. c.Weapons.Values.Where(w => w.InShop && !w.Tags.Contains(EngineTags.TierEvolved))];
        WeaponDef[] fresh = [.. pool.Where(w => Start(w.Id))];
        string FirstLocked(Func<WeaponDef, bool> match) => pool.Where(w => !Start(w.Id) && match(w)).Select(w => c.WeaponFiles[w.Id]).FirstOrDefault() ?? "registries/unlock-types.json";
        foreach (string element in pool.SelectMany(w => w.Tags).Where(t => t.StartsWith("element:", StringComparison.Ordinal)).Distinct())
            if (!fresh.Any(w => w.Tags.Contains(element)))
                report.Error(FirstLocked(w => w.Tags.Contains(element)), "unlock", $"no weapon with {element} is left on a fresh profile");
        foreach (string mode in pool.SelectMany(w => w.Tags).Where(t => t.StartsWith("mode:", StringComparison.Ordinal)).Distinct())
        {
            int Families(IEnumerable<WeaponDef> ws) => ws.Where(w => w.Tags.Contains(mode)).SelectMany(w => w.Tags).Where(t => t.StartsWith("family:", StringComparison.Ordinal)).Distinct().Count();
            int need = Math.Min(2, Families(pool));
            if (Families(fresh) < need)
                report.Error(FirstLocked(w => w.Tags.Contains(mode)), "unlock", $"{mode} weapons are left in {Families(fresh)} famil(ies) on a fresh profile (needs {need})");
        }

        // Strains (§2 lint): ≥ 3 start non-exclusive mutations each, and the top set bonus stays reachable.
        bool MutationFresh(MutationDef m) => Start(m.Id) && (m.Exclusive == null || Start(m.Exclusive));
        foreach (StrainDef st in c.Strains.Values)
        {
            MutationDef[] all = [.. c.Mutations.Values.Where(m => m.Strain == st.Tag && m.Exclusive == null)];
            MutationDef[] open = [.. all.Where(MutationFresh)];
            string file = all.Where(m => !Start(m.Id)).Select(m => c.MutationFiles[m.Id]).FirstOrDefault() ?? "registries/unlock-types.json";
            int need = Math.Min(3, all.Length);
            if (open.Length < need) report.Error(file, "unlock", $"{st.Display} keeps {open.Length} unlocked non-exclusive mutations on a fresh profile (needs {need})");
            int top = st.Sets.Length > 0 ? st.Sets.Max(s => s.Count) : 0;
            bool Reach(MutationDef[] ms) => ms.Any(m => m.Kind == MutationKind.Serum) || ms.Where(m => m.Kind == MutationKind.Implant).Select(m => m.Slot).Distinct().Count() >= top;
            if (top > 0 && Reach(all) && !Reach(open)) report.Error(file, "unlock", $"{st.Display}'s {top}-set can't be reached on a fresh profile");
        }

        // Every character, fresh profile + that character (G13): ≥ 3 offerable implants and ≥ 3 serums (starting picks).
        foreach (CharacterDef ch in c.Characters.Values)
        {
            MutationDef[] all = [.. c.Mutations.Values.Where(m => m.Exclusive == null || m.Exclusive == ch.Id)];
            MutationDef[] open = [.. all.Where(m => Start(m.Id))];
            foreach (MutationKind kind in new[] { MutationKind.Implant, MutationKind.Serum })
            {
                int need = Math.Min(3, all.Count(m => m.Kind == kind)), have = open.Count(m => m.Kind == kind);
                if (have < need) report.Error(c.CharacterFiles[ch.Id], "unlock", $"a fresh profile offers {ch.Display} {have} {kind.ToString().ToLowerInvariant()}s (needs {need})");
            }
        }
        return valid;
    }
}
