using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using Evolve.Core.Content;
using Evolve.Core.Effects;
using Evolve.Core.Stats;

namespace Evolve.Core.Simulation;

/// <summary>A timed, stacking stat modifier on a player (<c>verb/buff</c>): one modifier copy per stack.</summary>
internal sealed class PlayerBuff(string key, ModifierDef modifier)
{
    public string Key { get; } = key;
    public ModifierDef Modifier { get; } = modifier;
    public int Stacks;
    public int Until;
}

/// <summary>
/// Implants (M2 Issue 6; progression.md §3.1, §3.4): one per body slot. Taking an implant for a full slot needs a
/// confirm that lists what is lost; the replace removes the old implant's modifiers, effects, fills and buffs, and HP
/// clamps down (never up). Also the player-side effect hooks implants need: on-dash, on-hurt, area damage and buffs.
/// </summary>
public sealed partial class World
{
    private readonly List<PlayerBuff>[] _buffs = [[], [], [], []];

    /// <summary>The implant in a body slot (<c>slot:arms</c> …), or null.</summary>
    public string? ImplantIn(int slot, string bodySlot)
    {
        foreach (string id in _mutations[slot])
        {
            MutationDef m = _content.Mutation(id);
            if (m.Kind == MutationKind.Implant && m.Slot == bodySlot) return id;
        }
        return null;
    }

    /// <summary>The implant taking <paramref name="mutationId"/> would replace (same body slot), or null.</summary>
    public string? ReplacedBy(int slot, string mutationId)
    {
        if (!_content.HasMutation(mutationId)) return null; // an item card (bonus item pick) replaces nothing
        MutationDef m = _content.Mutation(mutationId);
        if (m.Kind != MutationKind.Implant) return null;
        string? old = ImplantIn(slot, m.Slot!);
        return old != null && old == m.UpgradeOf ? null : old; // its own Mk II costs nothing
    }

    /// <summary>The implant that leaves the body when this one goes in: another one of its slot, or the one it upgrades.</summary>
    private string? TakesOut(int slot, MutationDef m) => m.Kind == MutationKind.Implant ? ImplantIn(slot, m.Slot!) : null;

    /// <summary>What replacing <paramref name="oldId"/> loses, for the confirm (progression.md §3.4).</summary>
    public IReadOnlyList<string> ReplaceLosses(int slot, string oldId)
    {
        MutationDef old = _content.Mutation(oldId);
        var lines = new List<string> { $"lose {old.Display}" };
        string strain = old.Strain["strain:".Length..];
        int count = StrainCount(slot, old.Strain);
        lines.Add($"{char.ToUpperInvariant(strain[0])}{strain[1..]} strain {count} → {count - 1}");
        foreach (string bonus in SetBonusesLostBy(slot, oldId)) lines.Add($"lose set bonus: {bonus}");
        foreach (ModifierDef mod in old.Modifiers)
            if (mod.Stat == _content.Stats.ByRole(StatRole.MaxHp)?.Id) lines.Add($"max HP {(mod.Value >= 0 ? "-" : "+")}{MathF.Abs(mod.Value):0.#}");
        if (old.Fill != null) lines.Add($"weapons filled by it lose {old.Fill.Element["element:".Length..]}");
        return lines;
    }

    /// <summary>Remove one copy of a mutation: its modifiers, effects, fill and buffs; HP clamps to the new max.</summary>
    public bool RemoveMutation(int slot, string mutationId)
    {
        if (!_mutations[slot].Remove(mutationId)) return false;
        MutationDef m = _content.Mutation(mutationId);
        RemoveModifiers(slot, m.Modifiers);
        foreach (CompiledEffect fx in _content.MutationEffects(mutationId)) _itemEffects[slot].Remove(fx);
        if (_fills[slot].RemoveAll(f => f.Source == mutationId) > 0) RebuildFills(slot); // §3.3 rule 4: re-check the rest
        EndBuffs(slot, mutationId);
        RefreshSetBonuses(slot);
        RefreshCountModifiers(slot);
        _hp[slot] = MathF.Min(_hp[slot], MaxHp(slot)); // clamps down, never up (no free heal)
        return true;
    }

    /// <summary>
    /// Take a player's whole build: weapons, items, mutations and the buffs they left (console <c>strip</c>: a playtest
    /// scenario's next station starts from nothing). Level, stat picks and currency stay.
    /// </summary>
    public void ClearBuild(int slot)
    {
        while (RemoveWeapon(slot, 0)) { }
        while (_mutations[slot].Count > 0) RemoveMutation(slot, _mutations[slot][^1]);
        foreach (string id in _ownedItems[slot].ToArray())
        {
            _ownedItems[slot].Remove(id);
            RemoveModifiers(slot, _content.Item(id).Modifiers);
            foreach (CompiledEffect fx in _content.ItemEffects(id)) _itemEffects[slot].Remove(fx);
        }
        foreach (string key in _buffs[slot].Select(b => b.Key).Distinct().ToArray()) EndBuffs(slot, key);
        RefreshSetBonuses(slot);
        RefreshCountModifiers(slot);
        _hp[slot] = MathF.Min(_hp[slot], MaxHp(slot));
    }

    /// <summary>Apply a buff stack (refreshing every stack) up to the cap.</summary>
    internal void BuffPlayer(int slot, string key, ModifierDef modifier, int frames, int maxStacks)
    {
        PlayerBuff? b = _buffs[slot].Find(x => x.Key == key);
        if (b == null) _buffs[slot].Add(b = new PlayerBuff(key, modifier));
        if (b.Stacks < maxStacks)
        {
            b.Stacks++;
            _modifiers[slot].Add(b.Modifier);
        }
        b.Until = Tick + frames;
    }

    /// <summary>How long a buff still runs (ticks; 0 = the player doesn't have it), for the client.</summary>
    public int BuffTicksLeft(int slot, string key) => _buffs[slot].Find(x => x.Key == key) is PlayerBuff b ? Math.Max(0, b.Until - Tick) : 0;

    private void EndBuffs(int slot, string key)
    {
        for (int i = _buffs[slot].Count - 1; i >= 0; i--)
        {
            PlayerBuff b = _buffs[slot][i];
            if (b.Key != key) continue;
            for (int s = 0; s < b.Stacks; s++) _modifiers[slot].Remove(b.Modifier);
            _buffs[slot].RemoveAt(i);
        }
    }

    private void TickBuffs()
    {
        for (int p = 0; p < SimConstants.MaxPlayers; p++)
            for (int i = _buffs[p].Count - 1; i >= 0; i--)
                if (Tick >= _buffs[p][i].Until) EndBuffs(p, _buffs[p][i].Key);
    }

    /// <summary>Area damage as follow-up hits (verb/area-damage): non-hit scaling by the owner's stats for the area's tags,
    /// an optional status (it can react when the area is a root event) and a push away from the centre.</summary>
    internal int DamageArea(in EffectEvent cause, float x, float y, in AreaHit area, bool zap = false)
    {
        int owner = cause.Source;
        float scaled = DamageFormula.ScaleNonHit(_content.Stats, HitModifiers(owner, cause.Aimed), area.Tags, area.Damage) + area.Extra; // G16: the cause's origin flag
        int status = area.Status != null ? _content.StatusIndex(area.Status) : -1;
        float blast = BlastSize(owner);
        int hits = 0;
        float limit = area.MaxTargets > 0 ? NthNearest(x, y, area) : float.MaxValue;
        Span<EnemyState> enemies = CollectionsMarshal.AsSpan(_enemies);
        for (int i = 0; i < enemies.Length && (area.MaxTargets <= 0 || hits < area.MaxTargets); i++)
        {
            ref EnemyState e = ref enemies[i];
            if (e.Away || e.Id == area.Exclude) continue;
            float dx = e.X - x, dy = e.Y - y, r = area.Radius * blast + EnemyRadius(e);
            if (dx * dx + dy * dy > r * r || dx * dx + dy * dy > limit) continue;
            _queue.RaiseFollowUp(cause, cause with
            {
                Trigger = Triggers.OnHit, Weapon = -1, Target = e.Id, X = e.X, Y = e.Y, Amount = scaled,
                ProcCoefficient = area.Proc, FollowUpDamage = scaled, FollowUpStatus = status,
                FollowUpCanReact = area.CanReact, FollowUpStacks = area.StatusStacks,
            });
            if (area.Knockback > 0f) PushEnemy(ref e, x, y, area.Knockback, owner);
            if (zap) RaisePulse(owner, area, e.X, e.Y, EnemyRadius(e) + 0.4f);
            hits++;
        }
        return hits;
    }

    private readonly int _cuePulse;

    private void RaisePulse(int owner, in AreaHit area, float x, float y, float radius) =>
        RaiseCue(_cuePulse, owner, area.Status != null ? _content.StatusIndex(area.Status) : -1, x, y, radius);

    private readonly List<float> _nearScratch = [];

    /// <summary>The squared distance of the area's last target when it only takes the nearest few.</summary>
    private float NthNearest(float x, float y, in AreaHit area)
    {
        _nearScratch.Clear();
        foreach (EnemyState e in _enemies)
            if (!e.Away && e.Id != area.Exclude) _nearScratch.Add((e.X - x) * (e.X - x) + (e.Y - y) * (e.Y - y));
        if (_nearScratch.Count <= area.MaxTargets) return float.MaxValue;
        _nearScratch.Sort();
        return _nearScratch[area.MaxTargets - 1];
    }

    /// <summary>How big this player's blasts are (1 = normal).</summary>
    internal float BlastSize(int owner) =>
        owner >= 0 && _content.Stats.ByRole(StatRole.BlastSize) is StatDef s ? 1f + PlayerStat(owner, s).Value : 1f;

    /// <summary>
    /// Knockback (interactions.md §5.8): elites move half as far; bosses and <c>resist.displace: immune</c> enemies don't
    /// move. A push of at least 0.5 u interrupts a wind-up (matrix "forced move"; bosses never); big enemies
    /// need more (<c>resist.steadyUnder</c>, Q-233).
    /// </summary>
    internal void PushEnemy(ref EnemyState e, float fromX, float fromY, float distance, int credit = -1, int weapon = -1, bool over = true)
    {
        EnemyDef def = _content.EnemyList[e.Def];
        if (def.Resist.Displace == "immune" || Array.IndexOf(def.Tags, EngineTags.EnemyBoss) >= 0) return;
        if (e.Elite >= 0 || Array.IndexOf(def.Tags, EngineTags.EnemyElite) >= 0) distance *= 0.5f;
        float dx = e.X - fromX, dy = e.Y - fromY, d = SimMath.Sqrt(dx * dx + dy * dy);
        if (d < 1e-4f) (dx, dy, d) = (1f, 0f, 1f);
        if (over && _arena.HasOpenEdge && PushedOver(ref e, e.X + dx / d * distance, e.Y + dy / d * distance, credit, weapon)) return;
        (e.X, e.Y) = _arena.Resolve(e.X + dx / d * distance, e.Y + dy / d * distance, EnemyRadius(e));
        if (distance >= MathF.Max(0.5f, def.Resist.SteadyUnder)) InterruptBehaviours(ref e);
    }

    /// <summary>Pull an enemy up to <paramref name="distance"/> toward a point, never closer than <paramref name="stopAt"/>: a push from its far side, so the same resists and interrupts. An armed mine on the way catches it. It reels in: never over an open edge.</summary>
    internal void PullEnemy(int index, float toX, float toY, float distance, float stopAt)
    {
        ref EnemyState e = ref CollectionsMarshal.AsSpan(_enemies)[index];
        float dx = e.X - toX, dy = e.Y - toY, d = SimMath.Sqrt(dx * dx + dy * dy);
        distance = MathF.Min(distance, d - stopAt);
        for (int k = 0; k < _deployables.KindCount && distance > 0f; k++)
        {
            if (_content.DeployableKinds[k].Behaviour.Id != Weapons.MineDeployable.BehaviourId) continue;
            foreach (DeployableState mine in _deployables.Of(k))
            {
                float mx = e.X - mine.X, my = e.Y - mine.Y, along = (mx * dx + my * dy) / d, across = MathF.Abs(mx * dy - my * dx) / d;
                if (mine.ArmTicks <= 0 && along > 0f && across <= mine.TriggerRadius) distance = MathF.Min(distance, along);
            }
        }
        if (!e.Dead && distance > 0f) PushEnemy(ref e, e.X + dx, e.Y + dy, distance, over: false);
    }

    private readonly Dictionary<string, int> _zoneKeys = new(StringComparer.Ordinal);

    /// <summary>A friendly zone from an effect (verb/spawn-zone). One key per owner shares a tick timer; past the cap the oldest ends.</summary>
    internal void SpawnEffectZone(int owner, float x, float y, in ZoneSpawn spawn, bool aimed = false)
    {
        if (owner < 0 || owner >= SimConstants.MaxPlayers || !_active[owner]) return;
        if (!_zoneKeys.TryGetValue(spawn.Key, out int keyId)) _zoneKeys[spawn.Key] = keyId = _zoneKeys.Count;
        int copy = (1 << 24) | (owner << 16) | keyId; // never collides with weapon copies (owner × 8 + slot + 1)
        int count = 0;
        foreach (ZoneState z in _zones) if (z.Copy == copy) count++;
        for (int i = 0; i < _zones.Count && count >= spawn.Cap; i++)
            if (_zones[i].Copy == copy)
            {
                _zones.RemoveAt(i--);
                count--;
            }
        AddZone(new ZoneState
        {
            Hostile = false, X = x, Y = y, Radius = spawn.Radius * BlastSize(owner), Damage = spawn.Damage, RemainingTicks = spawn.Frames,
            Owner = owner, Weapon = -1, Status = spawn.Status != null ? _content.StatusIndex(spawn.Status) : -1,
            IntervalTicks = spawn.IntervalFrames, Copy = copy, Tags = spawn.Tags, Proc = spawn.Proc,
            StatusStacks = spawn.StatusStacks, StatusCanReact = spawn.CanReact, Aimed = aimed, // G16: the cause's flag
        });
    }

    private readonly SortedDictionary<int, int>[] _fxReadyAt = [new(), new(), new(), new()];

    /// <summary>Effect cooldowns (<c>cooldownFrames</c>), per owner per effect: true and the cooldown starts, or false while it runs.</summary>
    internal bool TryStartCooldown(int owner, CompiledEffect fx, int weapon)
    {
        if (owner < 0 || owner >= SimConstants.MaxPlayers) return true;
        int key = fx.CooldownPerWeapon ? (fx.Key << 10) | (weapon + 1) : fx.Key << 10;
        if (_fxReadyAt[owner].TryGetValue(key, out int ready) && Tick < ready) return false;
        _fxReadyAt[owner][key] = Tick + fx.CooldownFrames;
        return true;
    }

    /// <summary>
    /// The player's character has an effect with a cooldown (Bulwark's shield charge): how long until it is ready (ticks; 0 = now),
    /// or -1 when it has none. For the client.
    /// </summary>
    public int CharacterEffectReadyIn(int slot)
    {
        if (Character(slot) is not CharacterDef c) return -1;
        foreach (CompiledEffect fx in _content.CharacterEffects(c.Id))
            if (fx.CooldownFrames > 0) return _fxReadyAt[slot].TryGetValue(fx.Key << 10, out int ready) ? Math.Max(0, ready - Tick) : 0;
        return -1;
    }

    /// <summary>Wave end: effect cooldowns restart, timed buffs end and the focus target clears, so a break's length never
    /// changes the next wave (the sim clock keeps running in breaks).</summary>
    private void ClearTimedEffects(int p)
    {
        _fxReadyAt[p].Clear();
        _fxOnce[p].Clear();
        _fxCount[p].Clear();
        EndTimedDrones(p);
        for (int i = _buffs[p].Count - 1; i >= 0; i--) EndBuffs(p, _buffs[p][i].Key);
        _focusId[p] = -1;
    }

    /// <summary>Frozen, or a boss Frosted (counts as frozen for Shatter, Brittle and Shard Spine, §5.8).</summary>
    private bool FrozenOrFrosted(in EnemyState e)
    {
        if (e.FrozenTicks > 0) return true;
        if (e.Statuses == null) return false;
        for (int s = 0; s < e.Statuses.Length; s++)
            if (e.Statuses[s] != null && _content.StatusLogic(s)?.Logic.Freezes == true && IsFrosted(e, s)) return true;
        return false;
    }

    /// <summary>trigger:on-freeze for the player who caused it (Cryo-line 3).</summary>
    internal void RaiseOnFreeze(int owner, int weapon, in EnemyState e, EffectEvent? cause)
    {
        if (owner < 0) return;
        _queue.RaiseRoot(new EffectEvent(EngineTags.OnFreeze, 0, owner, weapon, e.Id, e.X, e.Y, 0f, 1f, cause?.Chain, TargetFrozen: true));
    }

    /// <summary>verb/seek-hits: follow-up hits on the nearest other enemies around the event (Shard Spine).</summary>
    internal int SeekHits(in EffectEvent cause, int count, float radius, float share, string? statusId, int stacks)
    {
        int status = statusId != null ? _content.StatusIndex(statusId) : -1;
        var picks = new List<(float D2, int Id, float X, float Y)>();
        foreach (EnemyState e in _enemies)
        {
            if (e.Away || e.Id == cause.Target) continue;
            float dx = e.X - cause.X, dy = e.Y - cause.Y, d2 = dx * dx + dy * dy;
            if (d2 <= radius * radius) picks.Add((d2, e.Id, e.X, e.Y));
        }
        picks.Sort((a, b) => a.D2 != b.D2 ? a.D2.CompareTo(b.D2) : a.Id.CompareTo(b.Id));
        float damage = share * cause.Amount;
        int n = Math.Min(count, picks.Count);
        for (int i = 0; i < n; i++)
            _queue.RaiseFollowUp(cause, cause with
            {
                Trigger = Triggers.OnHit, Target = picks[i].Id, X = picks[i].X, Y = picks[i].Y, Amount = damage,
                ProcCoefficient = cause.ProcCoefficient * 0.5f, FollowUpDamage = damage, FollowUpStatus = status,
                FollowUpStacks = stacks, FollowUpCanReact = false, Crit = false, TargetFrozen = false,
            });
        return n;
    }

    private void MixImplantHash(ref ulong h)
    {
        for (int p = 0; p < SimConstants.MaxPlayers; p++)
            foreach (PlayerBuff b in _buffs[p])
            {
                StateHash.Mix(ref h, b.Key);
                StateHash.Mix(ref h, b.Stacks);
                StateHash.Mix(ref h, b.Until);
            }
        for (int p = 0; p < SimConstants.MaxPlayers; p++)
            foreach ((int key, int ready) in _fxReadyAt[p])
            {
                StateHash.Mix(ref h, key);
                StateHash.Mix(ref h, ready);
            }
    }
}
