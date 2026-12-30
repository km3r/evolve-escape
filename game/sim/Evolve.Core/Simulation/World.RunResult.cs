using System;
using System.Collections.Generic;
using System.Linq;
using Evolve.Core.Profile;

namespace Evolve.Core.Simulation;

public sealed partial class World
{
    /// <summary>Each slot's end-of-wave build snapshot, for the run result (read by the meta, never by the rules).</summary>
    private PlayerBuild[][] _slotBuilds = [];

    private void SnapshotSlotBuild(int index)
    {
        if (_slotBuilds.Length != _outcomes.Length) _slotBuilds = new PlayerBuild[_outcomes.Length][];
        if (index < 0 || index >= _slotBuilds.Length) return;
        var players = new List<PlayerBuild>();
        for (int p = 0; p < SimConstants.MaxPlayers; p++)
        {
            if (!_active[p]) continue;
            var strains = new SortedDictionary<string, int>(StringComparer.Ordinal);
            foreach (string id in _mutations[p])
            {
                string strain = _content.Mutation(id).Strain;
                strains[strain] = strains.GetValueOrDefault(strain) + 1;
            }
            WeaponRecord[] weapons = [.. Enumerable.Range(0, WeaponCount(p)).Select(i => new WeaponRecord(WeaponId(p, i), WeaponAt(p, i).Tier))];
            var sets = new List<string>();
            foreach (Content.StrainDef st in _content.StrainList) // the keys RefreshSetBonuses turned on (G09)
                foreach (Content.SetBonusDef set in st.Sets)
                    if (_activeSets[p].Contains($"{st.Id}#{set.Count}")) sets.Add($"{st.Tag}#{set.Count}");
            sets.Sort(StringComparer.Ordinal);
            players.Add(new PlayerBuild(p, CharacterIdAt(p), !_out[p], strains, weapons) 
            {
                ActiveSets = [.. sets],
                SharedWeaponTags = weapons.Length == 0 ? [] : [.. weapons.Select(x => (IEnumerable<string>)_content.Weapon(x.Id).Tags).Aggregate((a, b) => a.Intersect(b)).Order(StringComparer.Ordinal)],
            });
        }
        _slotBuilds[index] = [.. players];
    }

    /// <summary>What each player holds once the wave's bonuses are paid: the number the break opens with.</summary>
    private void SnapshotCurrency()
    {
        if (_waveIndex < _slotBuilds.Length && _slotBuilds[_waveIndex] is PlayerBuild[] builds)
            _slotBuilds[_waveIndex] = [.. builds.Select(b => b with { Currency = _currency[b.Slot] })];
    }

    private string? CharacterIdAt(int p) => _character[p] >= 0 ? _content.CharacterList[_character[p]].Id : null;

    /// <summary>
    /// The run's result for the profile (M4 Issue 3). Call it once the run has ended (won or lost); before that it
    /// describes the run so far (the client uses that for an abandoned run).
    /// </summary>
    public RunResult BuildRunResult()
    {
        if (_run == null) throw new InvalidOperationException("not a run (a single wave or scene has no run result)");
        var slots = new SlotRecord[_slots.Count];
        for (int i = 0; i < slots.Length; i++)
        {
            SlotOutcome o = _outcomes[i];
            PlayerBuild[] builds = i < _slotBuilds.Length && _slotBuilds[i] != null ? _slotBuilds[i] : [];
            string wave = o.Result == SlotResult.NotReached && _slots[i].IsChoice ? "" : WaveIdAt(i);
            slots[i] = new SlotRecord(wave, _slots[i].Role, o.Result, o.Branch, o.Ticks, builds, _content.SlotRole(_slots[i].Role)?.Boss == true);
        }
        return new RunResult
        {
            Run = _run.Id,
            Seed = Setup.Seed,
            PlayerCount = Setup.PlayerCount,
            Difficulty = _scaling.DifficultyId,
            Outcome = RunOutcome,
            Ticks = RunTicks,
            Characters = [.. Enumerable.Range(0, SimConstants.MaxPlayers).Where(p => _active[p]).Select(CharacterIdAt)],
            Slots = slots,
        };
    }
}
