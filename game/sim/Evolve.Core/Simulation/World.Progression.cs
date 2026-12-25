using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Evolve.Core.Content;

namespace Evolve.Core.Simulation;

/// <summary>What a level-up offers: odd levels a stat pick, even levels a mutation pick (progression.md §2).</summary>
/// <summary>Level-up picks alternate Stat and Mutation; Item is a free item pick (the Bonus item branch reward, M3 Issue 9).</summary>
public enum PickKind { Stat, Mutation, Item }

/// <summary>A pick earned by a level-up and not taken yet; picks carry over between breaks, in level order.</summary>
public readonly record struct PendingPick(int Level, PickKind Kind, int[]? RarityWeights = null, int MinRarity = 0, MutationKind? Only = null);

/// <summary>A currency drop on the floor (M2 Issue 3). Whoever touches it gets it; the magnet pulls only toward the nearest player.</summary>
public struct PickupState
{
    public int Id;
    public float X, Y, PrevX, PrevY;
    public int Amount;
}

/// <summary>
/// XP, levels and currency (M2 Issue 3; core-loop.md, coop.md, Q-052). Every active player gets each kill's XP; kills
/// drop currency pickups; XP and currency per kill scale by the run's player count so levels and per-player income
/// stay about flat. Numbers live in <c>registries/progression.json</c>.
/// </summary>
public sealed partial class World
{
    private readonly float[] _xp = new float[SimConstants.MaxPlayers];
    private readonly int[] _level = new int[SimConstants.MaxPlayers];
    private readonly int[] _currency = new int[SimConstants.MaxPlayers];
    private readonly List<PendingPick>[] _picks = [[], [], [], []];
    private readonly List<PickupState> _pickups = [];
    private int _nextPickupId;
    private float _currencyCarry;

    private ProgressionRulesDef Progression => _content.Progression;

    public float Xp(int slot) => _xp[slot];
    public int Level(int slot) => _level[slot];
    public int Currency(int slot) => _currency[slot];

    /// <summary>XP needed to go from the player's current level to the next.</summary>
    public float XpToNext(int slot) => Progression.LevelXpBase + Progression.LevelXpStep * _level[slot];

    /// <summary>Picks waiting for the player, oldest level first.</summary>
    public IReadOnlyList<PendingPick> PendingPicks(int slot) => _picks[slot];

    /// <summary>Currency drops on the floor.</summary>
    public ReadOnlySpan<PickupState> Pickups => CollectionsMarshal.AsSpan(_pickups);

    /// <summary>Add (or with a negative amount, take) currency. Never below 0. Debug, tests and break actions use it.</summary>
    public void AddCurrency(int slot, int amount)
    {
        if (_left[slot]) return; // frozen wallet (M5 Issue 8)
        int before = _currency[slot];
        _currency[slot] = Math.Max(0, before + amount);
        if (_currency[slot] > before) _earned[slot] += _currency[slot] - before;
        else _spent[slot] += before - _currency[slot];
    }

    // Economy statistics (M2 Issue 18): totals for the economy simulator. Derived, so not part of the state hash.
    private readonly int[] _earned = new int[SimConstants.MaxPlayers];
    private readonly int[] _spent = new int[SimConstants.MaxPlayers];

    /// <summary>Currency the player has gained this run (pickups, the wave-end split, sales, refunds, grants).</summary>
    public int CurrencyEarned(int slot) => _earned[slot];

    // N1 Issue 14 (the runner's XP column): XP gained this run. Derived, so not part of the state hash.
    private readonly float[] _xpEarned = new float[SimConstants.MaxPlayers];

    /// <summary>XP the player has gained this run (every level's XP plus the current bar).</summary>
    public float XpEarned(int slot) => _xpEarned[slot];

    /// <summary>Currency the player has paid this run (purchases, rerolls, fees).</summary>
    public int CurrencySpent(int slot) => _spent[slot];

    private void Earn(int slot, int amount)
    {
        if (_left[slot]) return; // frozen wallet
        _currency[slot] += amount;
        _earned[slot] += amount;
    }

    /// <summary>Pay <paramref name="amount"/> if the player can; false (and nothing changes) if not.</summary>
    public bool TrySpend(int slot, int amount)
    {
        if (amount < 0 || _currency[slot] < amount) return false;
        _currency[slot] -= amount;
        _spent[slot] += amount;
        return true;
    }

    /// <summary>Give one player XP; level-ups queue picks.</summary>
    public void GiveXp(int slot, float xp)
    {
        if (!_active[slot] || _left[slot] || !(xp > 0f)) return; // a player who left gets no XP
        _xp[slot] += xp;
        _xpEarned[slot] += xp;
        while (_xp[slot] >= XpToNext(slot))
        {
            _xp[slot] -= XpToNext(slot);
            _level[slot]++;
            _picks[slot].Add(new PendingPick(_level[slot], _level[slot] % 2 == 1 ? PickKind.Stat : PickKind.Mutation));
            _events.Add(new SimEvent(SimEventType.LevelUp, slot, _level[slot], _x[slot], _y[slot], _level[slot]));
        }
        RefreshOffer(slot); // levels gained during a break (debug) get an offer at once
    }

    /// <summary>Remove a taken pick (the first pending one of that kind). False if there is none.</summary>
    internal bool TakePick(int slot, PickKind kind)
    {
        int i = _picks[slot].FindIndex(p => p.Kind == kind);
        if (i < 0) return false;
        _picks[slot].RemoveAt(i);
        return true;
    }

    /// <summary>Kill rewards: XP to every active player, a currency drop where it died (both scaled by player count).</summary>
    private void KillRewards(in EnemyState e)
    {
        EnemyDef def = _content.EnemyList[e.Def];
        ProgressionRulesDef r = Progression;
        bool own = e.RewardThreat > 0f; // an objective's reward (a Hunt target) replaces the archetype's and the elite ×3
        float elite = !own && e.Elite >= 0 ? r.EliteRewardMultiplier : 1f;
        // Q-152 (a): enemies whose count doesn't scale with the players (bosses) pay up by the run's player count.
        if (def.RewardByPlayers is float[] byPlayers) elite *= byPlayers[Math.Clamp(Setup.PlayerCount, 1, byPlayers.Length) - 1];
        float xp = (own ? e.RewardThreat * r.XpPerThreat : def.Xp ?? def.ThreatCost * r.XpPerThreat) * _scaling.XpPerKill(r.XpMultiplier) * elite * (r.SoftLimit.ShrinkXp ? WaveRewardScale : 1f);
        for (int p = 0; p < SimConstants.MaxPlayers; p++) GiveXp(p, xp);

        _currencyCarry += (own ? e.RewardThreat * r.CurrencyPerThreat : def.Currency ?? def.ThreatCost * r.CurrencyPerThreat) * _scaling.CurrencyPerKill(r.CurrencyMultiplier) * elite * WaveRewardScale; // soft limit
        int amount = (int)_currencyCarry;
        if (amount <= 0) return;
        _currencyCarry -= amount;
        if (_pickups.Count >= r.MaxFloorPickups)
        {
            // Too many on the floor: the oldest drop absorbs it (deterministic, keeps the count bounded).
            PickupState oldest = _pickups[0];
            oldest.Amount += amount;
            _pickups[0] = oldest;
            return;
        }
        _pickups.Add(new PickupState { Id = _nextPickupId++, X = e.X, Y = e.Y, PrevX = e.X, PrevY = e.Y, Amount = amount });
    }

    /// <summary>Each tick: pickups drift toward the nearest player inside their magnet range; touching one collects it.</summary>
    private void UpdatePickups()
    {
        if (_pickups.Count == 0) return;
        ProgressionRulesDef r = Progression;
        StatDef? range = _content.Stats.ByRole(StatRole.PickupRange);
        Span<PickupState> pickups = CollectionsMarshal.AsSpan(_pickups);
        bool collected = false;
        for (int i = 0; i < pickups.Length; i++)
        {
            ref PickupState k = ref pickups[i];
            k.PrevX = k.X;
            k.PrevY = k.Y;
            int nearest = -1;
            float best = float.MaxValue;
            for (int p = 0; p < SimConstants.MaxPlayers; p++)
            {
                if (!_active[p] || _out[p]) continue;
                float dx = _x[p] - k.X, dy = _y[p] - k.Y, d2 = dx * dx + dy * dy;
                if (d2 < best)
                {
                    best = d2;
                    nearest = p;
                }
            }
            if (nearest < 0) continue;
            float d = SimMath.Sqrt(best);
            float bonus = range != null ? PlayerStat(nearest, range).Value : 0f;
            if (d <= r.CollectRadius * (1f + bonus))
            {
                Earn(nearest, k.Amount);
                _events.Add(new SimEvent(SimEventType.Pickup, nearest, k.Id, k.X, k.Y, k.Amount));
                k.Amount = 0;
                collected = true;
            }
            else if (d <= r.MagnetRadius * (1f + bonus))
            {
                float step = MathF.Min(d, r.MagnetSpeed * SimConstants.TickSeconds);
                k.X += (_x[nearest] - k.X) / d * step;
                k.Y += (_y[nearest] - k.Y) / d * step;
            }
        }
        if (collected) _pickups.RemoveAll(k => k.Amount == 0);
    }

    /// <summary>What each player got from the floor at the last wave end (the first slots may get one more): the HUD says so.</summary>
    public int LastPullIn { get; private set; }

    /// <summary>Wave end (core-loop.md step 2): floor currency is pulled in and split evenly among all players, out ones too.</summary>
    private void PullInCurrency()
    {
        int total = 0;
        foreach (PickupState k in _pickups) total += k.Amount;
        _pickups.Clear();
        LastPullIn = total / Math.Max(1, PlayersInRun);
        if (total == 0) return;
        int players = Math.Max(1, PlayersInRun), share = total / players, rest = total % players; // players still in (coop.md)
        for (int p = 0, given = 0; p < SimConstants.MaxPlayers; p++)
        {
            if (!InRun(p)) continue;
            Earn(p, share + (given++ < rest ? 1 : 0)); // the remainder goes in slot order
        }
    }

    private void MixProgressionHash(ref ulong h)
    {
        for (int p = 0; p < SimConstants.MaxPlayers; p++)
        {
            StateHash.Mix(ref h, _xp[p]);
            StateHash.Mix(ref h, _level[p]);
            StateHash.Mix(ref h, _currency[p]);
            StateHash.Mix(ref h, _picks[p].Count);
            foreach (PendingPick k in _picks[p]) StateHash.Mix(ref h, (k.Level * 4 + (int)k.Kind) * 3 + (k.Only is MutationKind o ? 1 + (int)o : 0));
        }
        StateHash.Mix(ref h, _currencyCarry);
        StateHash.Mix(ref h, _nextPickupId);
        foreach (PickupState k in _pickups)
        {
            StateHash.Mix(ref h, k.Id);
            StateHash.Mix(ref h, k.X);
            StateHash.Mix(ref h, k.Y);
            StateHash.Mix(ref h, k.Amount);
        }
    }
}
