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

    /// <summary>Links that already saved someone this wave: they stay broken until the next one.</summary>
    private readonly bool[] _linkSpent = new bool[SimConstants.MaxPlayers];

    /// <summary>True while this player's link has saved someone and is broken for the rest of the wave.</summary>
    public bool LinkBroken(int slot) => _linkSpent[slot];

    /// <summary>
    /// Someone just reached 0 HP: a link that holds them breaks and keeps them up, with a share of their HP and the short
    /// invulnerability of a second wind. Once a wave per link; the lowest slot's link goes first.
    /// </summary>
    private bool LinkSaves(int slot)
    {
        for (int t = 0; t < SimConstants.MaxPlayers; t++)
        {
            if (Character(t)?.Link is not { Save: > 0f } link || _linkSpent[t] || !Links(t) || _linkedTo[t] < 0 && (t != slot || !LinkedToDrones(t)) || t != slot && _linkedTo[t] != slot) continue;
            int other = t == slot ? _linkedTo[t] : t; // -1 = the drones of a Twin alone
            _linkSpent[t] = true;
            _linkedTo[t] = -1;
            _hp[slot] = MathF.Max(1f, MaxHp(slot) * (other < 0 && link.SaveAlone > 0f ? link.SaveAlone : link.Save));
            _invulnUntil[slot] = Tick + Ticks(_content.Combat.SecondWind.InvulnSeconds);
            if (link.BreakBuff is { } rage) // both of them, wherever they stand
            {
                BuffPlayer(slot, LinkBreakKey, rage, link.BreakFrames, 1);
                if (other >= 0) BuffPlayer(other, LinkBreakKey, rage, link.BreakFrames, 1);
            }
            RaiseCue(_content.CueIndex(EngineCues.LinkSaved), slot, other, _x[slot], _y[slot], 0f);
            if (ProcLog.Enabled) ProcLog.Add(Tick, 0, Fmt($"{PlayerName(slot)} is kept up by {PlayerName(t)}'s link"));
            return true;
        }
        return false;
    }

    private const string LinkBreakKey = "link-break";

    /// <summary>How long the bonus of a broken link still runs on this player (ticks; 0 = not at all), for the client.</summary>
    public int LinkBreakTicksLeft(int slot) => BuffTicksLeft(slot, LinkBreakKey);

    /// <summary>Alone in the run (from the start, or since the others left it), the link holds on to the character's own drones instead (until it saves them).</summary>
    public bool LinkedToDrones(int slot) => PlayersInRun == 1 && Character(slot)?.Link is { DronesAlone: > 0 } && !_linkSpent[slot] && Links(slot);

    private void TickLinks()
    {
        bool any = false;
        for (int p = 0; p < SimConstants.MaxPlayers; p++) any |= Character(p)?.Link != null;
        if (!any) return;
        for (int p = 0; p < SimConstants.MaxPlayers; p++)
            _linkedTo[p] = Character(p)?.Link is PlayerLinkDef link && Links(p) && !_linkSpent[p] ? LinkTarget(p, link.Radius) : -1;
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
            if (LinkedToDrones(t) && _content.Stats.ByRole(StatRole.Drones) is StatDef drones) want[drones.Id] = new ModifierDef { Stat = drones.Id, Op = ModifierOp.Flat, Value = link.DronesAlone };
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
