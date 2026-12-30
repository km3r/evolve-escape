using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Evolve.Core.Content;

namespace Evolve.Core.Simulation;

/// <summary>A heal on the floor (Q-108). It doesn't drift; touching it heals every up player near it.</summary>
public struct HealPickupState
{
    public int Id;
    public float X, Y;
}

/// <summary>
/// Heal pickups (Q-108, decided 2026-11-13: "heals are rare drops"; spec: progression.md / coop.md "Heal pickups").
/// A kill rolls a small chance (elites more) on its own RNG stream, so spawn and loot rolls never shift. The drop waits
/// until someone near it is hurt, then heals every up player in its radius. Capped per wave and on the floor; cleared at
/// wave end. The chance and the amount are stats (<see cref="StatRole.HealDropChance"/>, <see cref="StatRole.HealPickupPower"/>)
/// that items and stat picks can raise later. Numbers in <c>registries/progression.json</c> <c>healPickups</c>.
/// </summary>
public sealed partial class World
{
    private readonly List<HealPickupState> _heals = [];
    private int _nextHealId, _healsThisWave;

    /// <summary>Heals on the floor.</summary>
    public ReadOnlySpan<HealPickupState> HealPickups => CollectionsMarshal.AsSpan(_heals);

    /// <summary>The heal rules (null = no heal drops).</summary>
    public HealPickupRulesDef? HealRules => Progression.HealPickups;

    /// <summary>A kill's heal roll: after its currency; the killer's drop-chance stat raises the chance.</summary>
    private void MaybeDropHeal(in EnemyState e, int credit)
    {
        if (HealRules is not HealPickupRulesDef r || _wave == null) return; // waves only (not the demo ring)
        if (!_content.EnemyList[e.Def].CountsForQuota) return; // a child pays nothing
        int n = Math.Clamp(Setup.PlayerCount, 1, SimConstants.MaxPlayers) - 1;
        if (_healsThisWave >= Math.Max(1, _scaling.HealMaxPerWave(r.MaxPerWave[Math.Min(n, r.MaxPerWave.Length - 1)])) || _heals.Count >= r.MaxOnFloor) return;
        float chance = HealDropChance(r, e.Elite >= 0, credit);
        if (!(Rng.System(RngSystem.HealDrops).NextFloat() < chance)) return;
        float x = Math.Clamp(e.X, -_arena.HalfWidth + 1f, _arena.HalfWidth - 1f), y = Math.Clamp(e.Y, -_arena.HalfDepth + 1f, _arena.HalfDepth - 1f);
        _heals.Add(new HealPickupState { Id = _nextHealId++, X = x, Y = y });
        _healsThisWave++;
    }

    /// <summary>The chance that a kill by this player drops a heal: their drop-chance stat and Luck, the player count and the difficulty.</summary>
    internal float HealDropChance(HealPickupRulesDef r, bool elite, int credit)
    {
        int n = Math.Clamp(Setup.PlayerCount, 1, SimConstants.MaxPlayers) - 1;
        float bonus = credit is >= 0 and < SimConstants.MaxPlayers ? RoleStat(credit, StatRole.HealDropChance) + r.LuckPerPoint * Luck(credit) : 0f;
        float chance = (elite ? r.EliteChance : r.Chance) * MathF.Max(0f, 1f + bonus) * r.ChanceMultiplier[Math.Min(n, r.ChanceMultiplier.Length - 1)];
        return Math.Min(_scaling.HealChance(chance), r.MaxChance); // difficulty × before the clamp (Q-108)
    }

    /// <summary>Tests: put a heal on the floor.</summary>
    internal void DropHealForTest(float x, float y) => _heals.Add(new HealPickupState { Id = _nextHealId++, X = x, Y = y });

    private bool HealUp(int p) => _active[p] && !_out[p] && !_exited[p];

    /// <summary>Each tick: an up player touching a heal collects it if anyone up within its radius is hurt.</summary>
    private void UpdateHealPickups()
    {
        if (_heals.Count == 0 || HealRules is not HealPickupRulesDef r) return;
        StatDef? range = _content.Stats.ByRole(StatRole.PickupRange);
        StatDef? power = _content.Stats.ByRole(StatRole.HealPickupPower);
        for (int i = _heals.Count - 1; i >= 0; i--)
        {
            HealPickupState k = _heals[i];
            int collector = -1;
            bool anyHurt = false;
            for (int p = 0; p < SimConstants.MaxPlayers; p++)
            {
                if (!HealUp(p)) continue;
                float dx = _x[p] - k.X, dy = _y[p] - k.Y, d2 = dx * dx + dy * dy;
                if (d2 <= r.Radius * r.Radius && _hp[p] < MaxHp(p)) anyHurt = true;
                float reach = r.CollectRadius * (1f + (range != null ? PlayerStat(p, range).Value : 0f));
                if (collector < 0 && d2 <= reach * reach) collector = p;
            }
            if (collector < 0 || !anyHurt) continue;
            float healed = 0f;
            for (int p = 0; p < SimConstants.MaxPlayers; p++)
            {
                if (!HealUp(p)) continue;
                float dx = _x[p] - k.X, dy = _y[p] - k.Y;
                if (dx * dx + dy * dy > r.Radius * r.Radius) continue;
                float share = Math.Min(r.MaxHealFraction, r.HealFraction * (1f + (power != null ? PlayerStat(p, power).Value : 0f)));
                float before = _hp[p];
                _hp[p] = Math.Min(MaxHp(p), _hp[p] + share * MaxHp(p));
                healed += _hp[p] - before;
                RaiseHeal(collector, p, _hp[p] - before);
            }
            _events.Add(new SimEvent(SimEventType.HealPickup, collector, k.Id, k.X, k.Y, healed));
            _heals.RemoveAt(i);
        }
    }

    private void MixHealHash(ref ulong h)
    {
        StateHash.Mix(ref h, _nextHealId);
        StateHash.Mix(ref h, _healsThisWave);
        foreach (HealPickupState k in _heals)
        {
            StateHash.Mix(ref h, k.Id);
            StateHash.Mix(ref h, k.X);
            StateHash.Mix(ref h, k.Y);
        }
    }
}
