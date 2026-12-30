using System;
using System.Collections.Generic;
using System.Linq;
using Evolve.Core.Content;
using Evolve.Core.Profile;
using Evolve.Core.Simulation;
using Evolve.Ui;

namespace Evolve.Client;

/// <summary>
/// The codex's client half (ui-ux §25): its host for the main menu, and what the player has met. Biomes, enemies and
/// bosses go into the profile the first time a real run shows them. Presentation-only: the sim never reads the list.
/// </summary>
public partial class Main
{
    private readonly HashSet<string> _metNow = new(StringComparer.Ordinal); // checked against the profile already, this session
    private bool _metDirty;

    /// <summary>The codex over <paramref name="content"/> for a profile (the live one, or a self-test's).</summary>
    private static Ui.CodexHost NewCodex(ContentSet content, Func<ProfileData> profile) => new()
    {
        Rules = new Codex(content, Evolve.Core.Profile.LadderRules.Runs(content)),
        Book = CodexBook.Load(ContentPaths.ContentRoot()),
        Profile = profile,
    };

    /// <summary>A profile that has everything (self-test, screenshots).</summary>
    private static ProfileData EverythingFound(ContentSet content) => new()
    {
        Unlocks = [.. content.CharacterList.Select(c => c.Id).Concat(content.WeaponList.Select(w => w.Id)).Concat(content.ItemList.Select(i => i.Id)).Concat(content.MutationList.Select(m => m.Id))],
        DiscoveredRecipes = [.. content.RecipeList.Select(r => r.Id)],
        Met = [.. content.BiomeList.Select(b => b.Id).Concat(content.EnemyList.Where(Codex.Counts).Select(e => e.Id))],
        RunsEnded = 1,
    };

    /// <summary>
    /// The biome the run is in and every enemy alive in it are met. Demos, benches, playtest scenarios (Q-107) and debug
    /// runs don't count. The file is written between fights (or when the run ends or is left), never in the middle of one.
    /// </summary>
    private void NoteMet(World w)
    {
        if (_mode != Mode.Playing || _scenario != null || _session?.Tainted != false || w.Run is not RunView run) return;
        if (run.BiomeId is string biome) Meet(biome);
        foreach (ref readonly EnemyState e in w.Enemies)
            if (w.Content.EnemyList[e.Def] is EnemyDef def && Codex.Counts(def)) Meet(def.Id);
        if (w.InBreak) SaveMet();
    }

    private void Meet(string id)
    {
        if (!_metNow.Add(id)) return;
        ProfileData next = Codex.MarkMet(_profile, [id]);
        if (ReferenceEquals(next, _profile)) return;
        _profile = next;
        _metDirty = true;
    }

    private void SaveMet()
    {
        if (!_metDirty) return;
        _metDirty = false;
        SaveProfile();
    }
}
