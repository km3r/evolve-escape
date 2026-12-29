using System;
using System.Collections.Generic;
using Evolve.Core.Content;
using Evolve.Core.Effects;

namespace Evolve.Core.Simulation;

/// <summary>
/// M2 pending pieces D (interactions.md §10.5): player auras (Taunt Gland), the focus target auto weapons prefer
/// (Targeting Eye) and extra shot copies on <c>trigger:on-fire</c> (Hydra Gland).
/// </summary>
public sealed partial class World
{
    // ---------------------------------------------------------------- auras

    /// <summary>The aura modifier each player holds now, per stat (one per stat: the strongest source wins).</summary>
    private readonly Dictionary<string, ModifierDef>[] _auraMods = [new(StringComparer.Ordinal), new(StringComparer.Ordinal), new(StringComparer.Ordinal), new(StringComparer.Ordinal)];

    /// <summary>Re-evaluate every player aura on every player: self value for the holder, ally value within the radius.</summary>
    private void TickAuras()
    {
        Dictionary<string, float>? best = null;
        for (int t = 0; t < SimConstants.MaxPlayers; t++)
        {
            best?.Clear();
            if (_active[t] && !_out[t])
                for (int s = 0; s < SimConstants.MaxPlayers; s++)
                {
                    if (!_active[s] || _out[s]) continue; // auras stop while the holder is out (§5.6)
                    if (_character[s] >= 0 && _content.CharacterList[_character[s]].Aura is PlayerAuraDef own) AuraCandidate(s, t, own, ref best);
                    foreach (string id in _mutations[s])
                        if (_content.Mutation(id).Aura is PlayerAuraDef aura) AuraCandidate(s, t, aura, ref best);
                    foreach (string id in _ownedItems[s])
                        if (_content.Item(id).Aura is PlayerAuraDef itemAura) AuraCandidate(s, t, itemAura, ref best);
                }
            SetAuraModifiers(t, best);
        }
    }

    /// <summary>
    /// One aura's candidate value for player <paramref name="t"/> (G15): the holder's self value, or the ally value in
    /// range. Per player per stat the largest candidate wins, never a sum. Self × (1 + scale × selfScaleShare) when the
    /// aura has a share (Triage), capped at max.
    /// </summary>
    private void AuraCandidate(int s, int t, PlayerAuraDef aura, ref Dictionary<string, float>? best)
    {
        float v;
        if (s == t)
            v = aura.SelfScaleShare > 0f && aura.ScaleStat != null
                ? MathF.Min(aura.Max, aura.Self * (1f + MathF.Max(0f, PlayerStat(s, _content.Stats.Get(aura.ScaleStat)).Value) * aura.SelfScaleShare))
                : aura.Self;
        else
        {
            float dx = _x[s] - _x[t], dy = _y[s] - _y[t];
            if (dx * dx + dy * dy > aura.Radius * aura.Radius) return;
            float scale = aura.ScaleStat != null ? 1f + MathF.Max(0f, PlayerStat(s, _content.Stats.Get(aura.ScaleStat)).Value) : 1f;
            v = MathF.Min(aura.Max, aura.Ally * scale);
        }
        best ??= new Dictionary<string, float>(StringComparer.Ordinal);
        if (v > 0f && (!best.TryGetValue(aura.Stat, out float old) || v > old)) best[aura.Stat] = v;
    }

    /// <summary>A holder just went out: its auras stop at once for everyone (G19, TP-m4-60), not from the next tick.</summary>
    private void DropAurasOf(int slot)
    {
        bool holds = _character[slot] >= 0 && _content.CharacterList[_character[slot]].Aura != null
            || _ownedItems[slot].Exists(id => _content.Item(id).Aura != null);
        if (holds) TickAuras();
    }

    private void SetAuraModifiers(int slot, Dictionary<string, float>? values)
    {
        Dictionary<string, ModifierDef> held = _auraMods[slot];
        if (held.Count == 0 && (values == null || values.Count == 0)) return;
        foreach (string stat in new List<string>(held.Keys))
            if (values == null || !values.TryGetValue(stat, out float v) || v != held[stat].Value)
            {
                _modifiers[slot].Remove(held[stat]);
                held.Remove(stat);
            }
        if (values == null) return;
        foreach ((string stat, float v) in values)
        {
            if (held.ContainsKey(stat)) continue;
            var mod = new ModifierDef { Stat = stat, Op = ModifierOp.Flat, Value = v };
            held[stat] = mod;
            _modifiers[slot].Add(mod);
        }
    }

    // ---------------------------------------------------------------- focus target

    private readonly int[] _focusId = [-1, -1, -1, -1];
    private readonly int[] _focusUntil = new int[SimConstants.MaxPlayers];

    /// <summary>A hand-aimed hit makes its enemy the player's focus target for the focus-target stat's seconds.</summary>
    private void SetFocus(int owner, int enemyId)
    {
        if (owner < 0 || owner >= SimConstants.MaxPlayers) return;
        MarkForDrones(owner, enemyId);
        float seconds = RoleStat(owner, StatRole.FocusTarget);
        if (seconds <= 0f) return;
        _focusId[owner] = enemyId;
        _focusUntil[owner] = Tick + (int)MathF.Round(seconds * SimConstants.TickRate);
    }

    /// <summary>The player's live focus target (enemy id), or null.</summary>
    internal int? FocusOf(int owner)
    {
        if (owner < 0 || owner >= SimConstants.MaxPlayers || _focusId[owner] < 0) return null;
        if (Tick >= _focusUntil[owner] || !_enemyIndexById.TryGetValue(_focusId[owner], out int i) || _enemies[i].Dead)
        {
            _focusId[owner] = -1;
            return null;
        }
        return _focusId[owner];
    }

    /// <summary>The focus target's index when it's in range and in line of sight from (x, y); otherwise <paramref name="fallback"/>.</summary>
    internal int PreferFocus(int owner, float x, float y, float range, int fallback)
    {
        if (FocusOf(owner) is not int id || !_enemyIndexById.TryGetValue(id, out int i)) return fallback;
        EnemyState e = _enemies[i];
        float dx = e.X - x, dy = e.Y - y;
        return dx * dx + dy * dy <= range * range && _arena.ShotClear(x, y, e.X, e.Y) ? i : fallback;
    }

    internal bool IsAutoWeapon(int weapon) =>
        weapon >= 0 && Array.IndexOf(_content.WeaponList[weapon].Tags, EngineTags.ModeAuto) >= 0;

    // ---------------------------------------------------------------- on-fire and extra shots

    /// <summary>What one shot spawned, kept until the queue runs its on-fire effects.</summary>
    private readonly Dictionary<int, (List<ProjectileState> Projectiles, List<DeployableState> Deployables)> _lastShot = new();

    /// <summary>A hand-aimed shot: remember what it spawned and raise <c>trigger:on-fire</c> (only for players with on-fire effects).</summary>
    private void RaiseOnFire(int p, int slot, int weapon, int projectilesBefore)
    {
        bool listens = false;
        foreach (CompiledEffect fx in _itemEffects[p])
            if (fx.Trigger == EngineTags.OnFire) { listens = true; break; }
        if (!listens) return;
        var shot = (new List<ProjectileState>(), new List<DeployableState>());
        for (int i = projectilesBefore; i < _projectiles.Count; i++) shot.Item1.Add(_projectiles[i]);
        // Deployables the shot spawned, of kinds extra shots copy (lobs; _deployBefore was taken before the shot).
        for (int k = 0; k < _deployables.KindCount; k++)
        {
            if (!_content.DeployableKinds[k].Behaviour.CopiedByExtraShots) continue;
            ReadOnlySpan<DeployableState> of = _deployables.Of(k);
            for (int i = _deployBefore[k]; i < of.Length; i++) shot.Item2.Add(of[i]);
        }
        _lastShot[p * 8 + slot] = shot;
        _queue.RaiseRoot(new EffectEvent(EngineTags.OnFire, 0, p, weapon, -1, _x[p], _y[p], 0f, _content.WeaponList[weapon].Stats.ProcCoefficient,
                                         Aimed: true, Slot: slot));
    }

    /// <summary>verb/extra-shots: rotated copies of the remembered shot, for a share of its damage, without weapon effects.</summary>
    internal int ExtraShots(in EffectEvent cause, int count, float spreadDegrees, float share)
    {
        if (cause.Source < 0 || cause.Slot < 0 || !_lastShot.TryGetValue(cause.Source * 8 + cause.Slot, out var shot)) return 0;
        int made = 0;
        for (int k = 0; k < count; k++)
        {
            // +spread, −spread, +2×spread, −2×spread …
            float angle = spreadDegrees * (k / 2 + 1) * (k % 2 == 0 ? 1f : -1f) * MathF.PI / 180f;
            float cos = SimMath.Cos(angle), sin = SimMath.Sin(angle);
            foreach (ProjectileState src in shot.Projectiles)
            {
                ProjectileState pr = src;
                pr.X = pr.PrevX = src.PrevX;
                pr.Y = pr.PrevY = src.PrevY;
                pr.VX = src.VX * cos - src.VY * sin;
                pr.VY = src.VX * sin + src.VY * cos;
                pr.LastHit = -1;
                pr.Dead = false;
                pr.Extra = true;
                pr.Scale = share;
                _projectiles.Add(pr);
                made++;
            }
            foreach (DeployableState src in shot.Deployables)
            {
                DeployableState copy = src;
                _content.DeployableKinds[src.Kind].Behaviour.MakeExtra(ref copy, cos, sin, share, _deployRunner);
                _deployables.Add(copy);
                made++;
            }
        }
        _lastShot.Remove(cause.Source * 8 + cause.Slot);
        return made;
    }

    private void MixBridgeHash(ref ulong h)
    {
        for (int p = 0; p < SimConstants.MaxPlayers; p++)
        {
            StateHash.Mix(ref h, _focusId[p]);
            StateHash.Mix(ref h, _focusUntil[p]);
        }
    }
}
