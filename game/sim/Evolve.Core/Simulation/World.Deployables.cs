using System;
using System.Collections.Generic;
using Evolve.Core.Content;
using Evolve.Core.Effects;

namespace Evolve.Core.Simulation;

/// <summary>
/// N1 Issue 7: the generic deployable store's world side. Deliveries place deployables of a kind (lob, mine, drone, or an
/// add-on's kind from <c>registries/deployables.json</c>); the kind's behaviour plug-in runs them through
/// <see cref="Weapons.IDeployableContext"/>.
/// </summary>
public sealed partial class World
{
    /// <summary>The kind to place: <paramref name="id"/> if it runs on <paramref name="behaviour"/>, else the first kind that does.</summary>
    internal int DeployKind(string? id, string behaviour)
    {
        IReadOnlyList<DeployableKind> kinds = _content.DeployableKinds;
        if (id != null)
        {
            int k = _content.DeployableIndex(id);
            if (k >= 0 && kinds[k].Behaviour.Id == behaviour) return k;
        }
        for (int k = 0; k < kinds.Count; k++)
            if (kinds[k].Behaviour.Id == behaviour) return k;
        throw new InvalidOperationException($"no deployable kind runs on '{behaviour}' (registries/deployables.json)");
    }

    /// <summary>verb/detonate-deployables: the event weapon's (or its auto part's) detonatable deployables near the event burst now.</summary>
    internal int DetonateDeployables(in EffectEvent cause, float radius, bool onlyArmed)
    {
        int owner = cause.Source, weapon = cause.Weapon;
        if (owner < 0 || weapon < 0) return 0;
        int part = _content.WeaponList[weapon].AutoPart is string partId ? _content.WeaponIndex(partId) : -1;
        int n = 0;
        for (int k = 0; k < _deployables.KindCount; k++)
        {
            Weapons.IDeployableBehaviour behaviour = _content.DeployableKinds[k].Behaviour;
            if (!behaviour.Detonates) continue;
            List<DeployableState> bucket = _deployables.Bucket(k);
            for (int i = bucket.Count - 1; i >= 0; i--)
            {
                if (i >= bucket.Count) continue;
                DeployableState d = bucket[i];
                if (d.Owner != owner || (d.Weapon != weapon && d.Weapon != part)) continue;
                if (onlyArmed && d.ArmTicks > 0) continue;
                float dx = d.X - cause.X, dy = d.Y - cause.Y;
                if (dx * dx + dy * dy > radius * radius) continue;
                bucket.RemoveAt(i);
                behaviour.Detonate(d, _deployRunner);
                n++;
            }
        }
        return n;
    }

    /// <summary>Tests: place an armed (or arming) mine of the first mine kind for a player's loadout slot.</summary>
    internal void AddMineForTest(int owner, int slot, string weaponId, float x, float y, int armTicks = 0, float trigger = 0.9f, float burst = 1.8f) =>
        _deployables.Add(new DeployableState { Kind = DeployKind(null, Weapons.MineDeployable.BehaviourId), Owner = owner, Weapon = _content.WeaponIndex(weaponId),
                                               Slot = slot, X = x, Y = y, ArmTicks = armTicks, TriggerRadius = trigger, BurstRadius = burst });

    /// <summary>Mines out, every kind that runs on <c>deploy/mine</c>.</summary>
    internal int MineCount
    {
        get
        {
            int n = 0;
            for (int k = 0; k < _deployables.KindCount; k++)
                if (_content.DeployableKinds[k].Behaviour.Id == Weapons.MineDeployable.BehaviourId) n += _deployables.Of(k).Length;
            return n;
        }
    }

    internal bool MineAt(float x, float y)
    {
        for (int k = 0; k < _deployables.KindCount; k++)
        {
            if (_content.DeployableKinds[k].Behaviour.Id != Weapons.MineDeployable.BehaviourId) continue;
            foreach (DeployableState d in _deployables.Of(k))
                if (MathF.Abs(d.X - x) < 0.01f && MathF.Abs(d.Y - y) < 0.01f) return true;
        }
        return false;
    }

    /// <summary>The enemy a leech should go for: fewest leeches of its copy, then nearest, then lowest index; -1 if none is in sight.</summary>
    private int LeechHost(int kind, int copyKey, float x, float y, float range)
    {
        int best = -1, bestLoad = int.MaxValue;
        float bestD2 = 0f;
        ReadOnlySpan<DeployableState> leeches = _deployables.Of(kind);
        for (int i = 0; i < _enemies.Count; i++)
        {
            EnemyState e = _enemies[i];
            float dx = e.X - x, dy = e.Y - y, d2 = dx * dx + dy * dy;
            if (e.Dead || e.Away || d2 > range * range) continue;
            int load = 0;
            foreach (DeployableState l in leeches)
                if (l.Target == e.Id && l.CopyKey == copyKey) load++;
            if (load > bestLoad || (load == bestLoad && d2 >= bestD2) || !_arena.ShotClear(x, y, e.X, e.Y)) continue;
            (best, bestLoad, bestD2) = (e.Id, load, d2);
        }
        return best;
    }

    /// <summary>One leech of a weapon copy, from (x, y) at an enemy in range. False with none in range or the copy's cap out.</summary>
    private bool LaunchLeech(int owner, int slot, int weapon, Weapons.LeechParams p, float x, float y, float range)
    {
        int kind = DeployKind(p.Kind, Weapons.LeechDeployable.BehaviourId), copy = owner * 8 + slot, have = 0;
        foreach (DeployableState l in _deployables.Of(kind))
            if (l.CopyKey == copy) have++;
        if (have >= p.Cap) return false;
        int host = LeechHost(kind, copy, x, y, range);
        if (host < 0) return false;
        EnemyState e = _enemies[_enemyIndexById[host]];
        var d = new DeployableState { Kind = kind, Owner = owner, Slot = slot, Weapon = weapon, X = x, Y = y, Data = p, Life = (int)MathF.Round(p.LifeSeconds * SimConstants.TickRate) };
        Weapons.LeechDeployable.Jump(ref d, host, e.X, e.Y);
        _deployables.Add(d);
        return true;
    }

    /// <summary>verb/hatch-leeches: leeches of the event's weapon from where the event happened. Returns how many came out.</summary>
    internal int HatchLeeches(in EffectEvent cause, int count, Weapons.LeechParams p)
    {
        if (cause.Source < 0 || cause.Weapon < 0) return 0;
        int slot = LoadoutSlotOf(cause.Source, cause.Slot, cause.Weapon), n = 0;
        while (slot >= 0 && n < count && LaunchLeech(cause.Source, slot, cause.Weapon, p, cause.X, cause.Y, p.HopRange)) n++;
        return n;
    }

    /// <summary>The world as deployable behaviours see it.</summary>
    private sealed class DeployRunner(World world) : Weapons.IDeployableContext
    {
        public ContentSet Content => world._content;
        public int Tick => world.Tick;

        public bool EnemyWithin(float x, float y, float radius)
        {
            foreach (EnemyState e in world._enemies)
            {
                if (e.Away) continue;
                float dx = e.X - x, dy = e.Y - y;
                if (dx * dx + dy * dy <= radius * radius && !world.IsObjectiveTarget(e)) return true; // proximity reads enemies
            }
            return false;
        }

        public int Burst(in DeployableState d, float x, float y, float radius, bool aimed, float damageScale = 1f, float coreRadius = 0f, int coreExtraStacks = 0)
        {
            world._weaponRunner.Begin(d.Owner, d.Slot, d.Weapon, 0f, aimed, 0f, 0f);
            world._weaponRunner.Extra = d.Extra;
            return world._weaponRunner.HitCircle(x, y, radius, damageScale, coreRadius, coreExtraStacks);
        }

        public void Cloud(in DeployableState d, float x, float y, float radius, float seconds, float damagePerTick, int cap) =>
            world.AddWeaponZone(d.Owner, d.Weapon, x, y, radius, seconds, damagePerTick * world.TierDamage(d.Owner, d.Slot), cap, d.Slot, d.Aimed);

        public void Gather(in DeployableState d, float x, float y, float radius, float distance)
        {
            radius *= world.BlastSize(d.Owner);
            world._events.Add(new SimEvent(SimEventType.Attack, d.Owner, -1, x, y, -radius, d.Weapon, x, y, Flags: SimEventFlags.Gather | (d.Aimed ? SimEventFlags.ByHand : 0)));
            var pack = new List<(float D2, int Index)>();
            for (int i = 0; i < world._enemies.Count; i++)
            {
                EnemyState e = world._enemies[i];
                float dx = e.X - x, dy = e.Y - y, d2 = dx * dx + dy * dy, reach = radius + world.EnemyRadius(e);
                if (!e.Away && d2 <= reach * reach && world._arena.ShotClear(x, y, e.X, e.Y)) pack.Add((d2, i));
            }
            pack.Sort((a, b) => a.D2 != b.D2 ? a.D2.CompareTo(b.D2) : a.Index.CompareTo(b.Index));
            // The nearest goes to the middle, the rest around it with room for their bodies: all on one point would push
            // each other out again at once, further apart than they were.
            float filled = 0f;
            foreach ((_, int i) in pack)
            {
                world.PullEnemy(i, x, y, distance, SimMath.Sqrt(filled / 0.6f));
                float r = world.EnemyRadius(world._enemies[i]);
                filled += r * r;
            }
        }

        public bool EnemyAt(int enemyId, out float x, out float y)
        {
            bool there = world._enemyIndexById.TryGetValue(enemyId, out int i) && !world._enemies[i].Dead && !world._enemies[i].Away;
            (x, y) = there ? (world._enemies[i].X, world._enemies[i].Y) : (0f, 0f);
            return there;
        }

        public int LeechHost(in DeployableState d, float x, float y, float range) => world.LeechHost(d.Kind, d.CopyKey, x, y, range);

        public void Bite(in DeployableState d, int enemyId, float damageScale)
        {
            if (!world._enemyIndexById.TryGetValue(enemyId, out int i)) return;
            world.HitEnemyAt(i, d.Owner, d.Weapon, false, damageScale * world.TierDamage(d.Owner, d.Slot), 0, world._enemies[i].X, world._enemies[i].Y);
        }

        public (float X, float Y) Resolve(float x, float y, float margin) => world._arena.Resolve(x, y, margin);

        public void RunDrone(ref DeployableState d) => world.RunDrone(ref d);
    }
}
