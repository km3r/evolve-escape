using System;
using System.Collections.Generic;
using Evolve.Core.Content;

namespace Evolve.Core.Simulation;

/// <summary>
/// Twin's link (Q-220; characters.md): the holder and their nearest ally each get a share of the other's base stats, read from
/// the two characters' own data, never from items, mutations or picks, so nothing is shared onward. Alone, the holder gets a
/// smaller share of their own. A player linked by several Twins keeps the largest share of each stat, like auras.
/// </summary>
public sealed partial class World
{
    private readonly List<ModifierDef>[] _linkMods = [[], [], [], []];
    private readonly int[] _linkedTo = [-1, -1, -1, -1];

    /// <summary>A new ally must be this much nearer (units) to take over a link, so it doesn't flicker between two.</summary>
    private const float LinkHold = 1.5f;

    /// <summary>The ally this player's own link holds now, or -1 (none in range, or the character has no link).</summary>
    public int LinkedTo(int slot) => _linkedTo[slot];

    private void TickLinks()
    {
        bool any = false;
        for (int p = 0; p < SimConstants.MaxPlayers; p++) any |= Character(p)?.Link != null;
        if (!any) return;
        for (int p = 0; p < SimConstants.MaxPlayers; p++)
            _linkedTo[p] = Character(p)?.Link is PlayerLinkDef link && Links(p) ? LinkTarget(p, link.Radius) : -1;
        for (int p = 0; p < SimConstants.MaxPlayers; p++) SetLinkModifiers(p);
    }

    private bool Links(int slot) => _active[slot] && !_out[slot] && !_exited[slot];

    private int LinkTarget(int slot, float radius)
    {
        int best = -1;
        float bestD = float.MaxValue;
        for (int p = 0; p < SimConstants.MaxPlayers; p++)
        {
            if (p == slot || !Links(p)) continue;
            float dx = _x[p] - _x[slot], dy = _y[p] - _y[slot], d = SimMath.Sqrt(dx * dx + dy * dy);
            if (d > radius) continue;
            if (p == _linkedTo[slot]) d -= LinkHold;
            if (d < bestD) (best, bestD) = (p, d);
        }
        return best;
    }

    private void SetLinkModifiers(int slot)
    {
        var want = new SortedDictionary<string, ModifierDef>(StringComparer.Ordinal);
        void Give(int from, int holder, float share)
        {
            foreach (LinkStatDef s in Character(holder)!.Link!.Stats)
            {
                float v = share * BaseOf(from, s.Stat);
                if (v > 0f && (!want.TryGetValue(s.Stat, out ModifierDef? old) || v > old.Value)) want[s.Stat] = new ModifierDef { Stat = s.Stat, Op = s.Op, Value = v };
            }
        }
        for (int t = 0; t < SimConstants.MaxPlayers; t++)
        {
            if (Character(t)?.Link is not PlayerLinkDef link || !Links(t) || !Links(slot)) continue;
            float more = RoleStat(t, StatRole.LinkShare);
            if (_linkedTo[t] == slot) Give(t, t, link.Share + more);
            if (t != slot) continue;
            if (_linkedTo[t] >= 0) Give(_linkedTo[t], t, link.Share + more);
            else Give(t, t, link.Self + more / 2f);
        }
        List<ModifierDef> held = _linkMods[slot];
        bool same = held.Count == want.Count;
        for (int i = 0; same && i < held.Count; i++) same = want.TryGetValue(held[i].Stat, out ModifierDef? w) && w.Value == held[i].Value && w.Op == held[i].Op;
        if (same) return;
        float before = MaxHp(slot);
        foreach (ModifierDef m in held) _modifiers[slot].Remove(m);
        held.Clear();
        held.AddRange(want.Values);
        _modifiers[slot].AddRange(held);
        if (_active[slot] && !_out[slot] && before > 0f) _hp[slot] *= MaxHp(slot) / before; // HP keeps its share: linking neither hurts nor heals
    }

    /// <summary>A stat as the player's character starts with it: its value, or for a bonus stat (0 = none) the whole it adds to (100% + the character's own).</summary>
    private float BaseOf(int slot, string statId)
    {
        StatDef stat = _content.Stats.Get(statId);
        float flat = 0f, increased = 0f;
        foreach (ModifierDef m in Character(slot)?.Modifiers ?? [])
        {
            if (m.Stat != statId || m.Filter != null || m.When != null) continue;
            if (m.Op == ModifierOp.Flat) flat += m.Value; else increased += m.Value;
        }
        return stat.Default > 0f ? (stat.Default + flat) * (1f + increased) : 1f + flat + increased;
    }
}
