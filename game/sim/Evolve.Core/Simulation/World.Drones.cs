using System;
using System.Collections.Generic;
using Evolve.Core.Content;
using Evolve.Core.Effects;

namespace Evolve.Core.Simulation;

/// <summary>
/// Small drones and turrets that belong to a player, not a weapon (Hive, Swarm Host; Q-220). They are deployables whose
/// kind carries a gun (<see cref="DroneDef"/>, <c>registries/deployables.json</c>). The <c>drones</c> stat keeps that many out for
/// good; <c>verb/spawn-drone</c> adds some for a while. Their hits are the owner's root hits with no weapon.
/// </summary>
public sealed partial class World
{
    private const string DronesOut = "count/drones-out", LevelHeld = "count/level";

    private readonly int[] _droneMark = [-1, -1, -1, -1];
    private readonly int[] _droneMarkUntil = new int[SimConstants.MaxPlayers];
    private const int DroneMarkTicks = 2 * SimConstants.TickRate;

    /// <summary>coop.md: a player's drones fight on for 5 s after they go out, then rest until they are back.</summary>
    private const int DroneGraceTicks = 5 * SimConstants.TickRate;
    private readonly int[] _dronesAwakeUntil = new int[SimConstants.MaxPlayers];

    /// <summary>Whether a player's small drones are awake (the client hides them when they aren't).</summary>
    public bool DronesAwake(int slot) => !_out[slot] || Tick < _dronesAwakeUntil[slot];

    /// <summary>Every drone out for a player: the small ones and the ones that are weapons. Turrets don't count.</summary>
    public int DroneCount(int slot)
    {
        int n = 0;
        for (int k = 0; k < _deployables.KindCount; k++)
        {
            if (!_content.DeployableKinds[k].Behaviour.IsDrone) continue;
            foreach (DeployableState d in _deployables.Of(k))
                if (d.Owner == slot) n++;
        }
        return n;
    }

    /// <summary>Whether something the player holds puts drones or turrets out (so drone bonuses are worth offering).</summary>
    private bool MakesDrones(int slot)
    {
        if (RoleStat(slot, StatRole.Drones) >= 1f) return true;
        foreach (CompiledEffect fx in _itemEffects[slot])
            foreach (CompiledVerbCall call in fx.Calls)
                if (call.Verb is Effects.Verbs.SpawnDroneVerb) return true;
        return false;
    }

    /// <summary>Whether a <c>needs</c> filter is met by the player's small drones (their hits carry the kind's tags).</summary>
    private bool DronesMeet(int slot, TagFilterDef need)
    {
        foreach (DeployableKind kind in _content.DeployableKinds)
            if (kind.Def.Drone is DroneDef gun && Stats.TagFilter.Matches(need, gun.Tags, out _)) return MakesDrones(slot);
        return false;
    }

    /// <summary>Keep as many lasting drones out as the <c>drones</c> stat says.</summary>
    private void TickDrones()
    {
        for (int p = 0; p < SimConstants.MaxPlayers; p++)
            if (!_out[p]) _dronesAwakeUntil[p] = Tick + DroneGraceTicks;
        for (int k = 0; k < _deployables.KindCount; k++)
        {
            DeployableKind kind = _content.DeployableKinds[k];
            if (kind.Def.Drone is not DroneDef gun || !kind.Behaviour.IsDrone) continue;
            List<DeployableState> bucket = _deployables.Bucket(k);
            for (int p = 0; p < SimConstants.MaxPlayers; p++)
            {
                int want = _active[p] && !_left[p] ? Math.Clamp((int)(RoleStat(p, StatRole.Drones) + 0.001f), 0, DroneRoom(k, p)) : 0;
                int have = bucket.FindAll(d => d.Owner == p && d.Life == 0).Count;
                for (; have > want; have--) bucket.RemoveAt(bucket.FindLastIndex(d => d.Owner == p && d.Life == 0));
                for (; have < want; have++)
                    if (!AddDrone(k, p, _x[p], _y[p], 0)) break;
            }
            return; // the first drone kind with a gun is the lasting one
        }
    }

    /// <summary>The most of a kind a player can have: its maximum, less the drones that are weapons (one cap of 6 for both; interactions.md).</summary>
    private int DroneRoom(int k, int slot)
    {
        DeployableKind kind = _content.DeployableKinds[k];
        int max = kind.Def.Drone!.Max;
        if (!kind.Behaviour.IsDrone) return max;
        int small = 0;
        foreach (DeployableState d in _deployables.Of(k))
            if (d.Owner == slot) small++;
        return Math.Max(0, max - (DroneCount(slot) - small));
    }

    /// <summary>One more drone of a kind. At the kind's maximum, the one that would leave first makes room (a lasting one) or stays longer.</summary>
    private bool AddDrone(int k, int owner, float x, float y, int life)
    {
        DroneDef gun = _content.DeployableKinds[k].Def.Drone!;
        List<DeployableState> bucket = _deployables.Bucket(k);
        int have = 0, soonest = -1, used = 0;
        for (int i = 0; i < bucket.Count; i++)
        {
            if (bucket[i].Owner != owner) continue;
            have++;
            used |= 1 << bucket[i].Slot;
            if (bucket[i].Life > 0 && (soonest < 0 || bucket[i].Life < bucket[soonest].Life)) soonest = i;
        }
        if (have >= DroneRoom(k, owner))
        {
            if (soonest < 0) return false;
            DeployableState d = bucket[soonest];
            d.Life = life == 0 ? 0 : Math.Max(d.Life, life);
            if (gun.Orbit <= 0f) (d.X, d.Y) = (x, y); // a turret moves to the new spot
            bucket[soonest] = d;
            return true;
        }
        int slot = 0;
        while ((used & 1 << slot) != 0) slot++;
        _deployables.Add(new DeployableState { Kind = k, Owner = owner, Weapon = -1, Slot = slot, X = x, Y = y, Life = life, Elapsed = slot * 7 % Math.Max(1, gun.Frames) });
        return true;
    }

    /// <summary>verb/spawn-drone.</summary>
    internal int SpawnDrone(in EffectEvent cause, string kindId, int count, int frames)
    {
        int k = _content.DeployableIndex(kindId), p = cause.Source;
        if (k < 0 || _content.DeployableKinds[k].Def.Drone is not DroneDef gun || !_active[p] || _out[p]) return 0;
        int n = 0;
        for (; n < count; n++)
            if (!(gun.Orbit > 0f ? AddDrone(k, p, _x[p], _y[p], frames) : AddDrone(k, p, cause.X, cause.Y, frames))) break;
        return n;
    }

    /// <summary>One tick of one drone or turret: keep station by its owner, then shoot the marked enemy, else the nearest in sight.</summary>
    private void RunDrone(ref DeployableState d)
    {
        DroneDef gun = _content.DeployableKinds[d.Kind].Def.Drone!;
        int p = d.Owner;
        if (gun.Orbit > 0f)
        {
            float angle = Tick * 0.03f + d.Slot * (2f * MathF.PI / gun.Max);
            (float cx, float cy, float orbit) = DronePost(p, gun.Orbit);
            float tx = cx + SimMath.Cos(angle) * orbit, ty = cy + SimMath.Sin(angle) * orbit;
            float dx = tx - d.X, dy = ty - d.Y, dist = SimMath.Sqrt(dx * dx + dy * dy), step = gun.Speed * SimConstants.TickSeconds;
            (d.X, d.Y) = dist <= step ? (tx, ty) : (d.X + dx / dist * step, d.Y + dy / dist * step);
        }
        if (!DronesAwake(p) || _exited[p]) return;
        if (d.Elapsed < gun.Frames) d.Elapsed++;
        if (d.Elapsed < gun.Frames) return;
        int target = DroneTarget(p, d.X, d.Y, gun.Range);
        if (target < 0) return;
        d.Elapsed = 0;
        EnemyState e = _enemies[target];
        string[] tags = gun.Tags;
        int status = -1, element = -1;
        if (RoleStat(p, StatRole.DroneElement) > 0f && FirstElement(p) is int el)
        {
            element = el;
            tags = [.. tags, _content.Elements[el].Tag]; // that element's damage bonuses count too
            if (_content.Elements[el].Status is string s) status = _content.StatusIndex(s);
        }
        float damage = Stats.DamageFormula.ScaleNonHit(_content.Stats, HitModifiers(p, false), tags, gun.Damage + gun.PerLevel * _level[p]);
        _events.Add(new SimEvent(SimEventType.DroneShot, p, e.Id, d.X, d.Y, damage, DX: e.X, DY: e.Y, Flags: element));
        _queue.RaiseRoot(new EffectEvent(Triggers.OnHit, 0, p, -1, e.Id, e.X, e.Y, damage, gun.Proc) with
        {
            FollowUpDamage = damage, FollowUpStatus = status, FollowUpStacks = 1, FollowUpCanReact = true,
        });
    }

    // ---------------------------------------------------------------- pointing (Swarm Host, Q-236)

    private readonly bool[] _dronesSent = new bool[SimConstants.MaxPlayers];
    private readonly float[] _dronePostX = new float[SimConstants.MaxPlayers], _dronePostY = new float[SimConstants.MaxPlayers], _dronePostWide = new float[SimConstants.MaxPlayers];

    /// <summary>With nothing to point at, the drones wait this share of their reach out along the aim.</summary>
    private const float PointAtNothing = 0.6f;

    /// <summary>Where a player's drones have been sent, or null while they circle them. For the client.</summary>
    public (float X, float Y, int Enemy)? DronesSentTo(int slot) => _dronesSent[slot] ? (_dronePostX[slot], _dronePostY[slot], _droneMark[slot]) : null;

    /// <summary>The middle and radius of the circle a player's drones fly now.</summary>
    private (float X, float Y, float Orbit) DronePost(int slot, float orbit) =>
        _dronesSent[slot] ? (_dronePostX[slot], _dronePostY[slot], orbit + _dronePostWide[slot]) : (_x[slot], _y[slot], orbit);

    /// <summary>The enemy a player's drone weapon was sent at (enemy ID), or null.</summary>
    private int? SentAt(int slot, int weapon) =>
        _dronesSent[slot] && _droneMark[slot] >= 0 && weapon >= 0 && _content.WeaponDelivery(weapon).Delivery is Weapons.SummonDelivery ? _droneMark[slot] : null;

    /// <summary>
    /// Characters whose drones go where they aim: the enemy nearest the aim line within reach, kept until another is clearly
    /// nearer to it. Letting go of the aim calls them back.
    /// </summary>
    private void TickDronePoints()
    {
        for (int p = 0; p < SimConstants.MaxPlayers; p++)
        {
            if (Character(p)?.DronePoint is not { } point) continue;
            if (!_active[p] || _out[p] || _exited[p] || _aim[p] is not (AimState.Aiming or AimState.Grace))
            {
                if (_dronesSent[p]) (_dronesSent[p], _droneMark[p]) = (false, -1);
                continue;
            }
            float cos = SimMath.Cos(point.HalfAngleDegrees * MathF.PI / 180f), best = float.MaxValue;
            int at = -1;
            for (int i = 0; i < _enemies.Count; i++)
            {
                EnemyState e = _enemies[i];
                if (e.Dead || e.Away || Immune(e)) continue;
                float dx = e.X - _x[p], dy = e.Y - _y[p], d = SimMath.Sqrt(dx * dx + dy * dy), along = dx * _aimX[p] + dy * _aimY[p];
                if (d > point.Reach + EnemyRadius(e) || along < d * cos) continue;
                float off = MathF.Abs(dx * _aimY[p] - dy * _aimX[p]), score = off + 0.25f * d - (_dronesSent[p] && e.Id == _droneMark[p] ? 1f : 0f);
                if (score < best) (best, at) = (score, i);
            }
            _dronesSent[p] = true;
            if (at < 0)
            {
                _droneMark[p] = -1;
                (_dronePostX[p], _dronePostY[p], _dronePostWide[p]) = (_x[p] + _aimX[p] * point.Reach * PointAtNothing, _y[p] + _aimY[p] * point.Reach * PointAtNothing, 0f);
                continue;
            }
            EnemyState to = _enemies[at];
            (_droneMark[p], _droneMarkUntil[p]) = (to.Id, Tick + 2); // renewed every tick they are pointed at it
            (_dronePostX[p], _dronePostY[p], _dronePostWide[p]) = (to.X, to.Y, EnemyRadius(to) * 0.6f);
        }
    }

    /// <summary>The enemy the owner points at or last hit by hand (Hive Mind) when it's in reach and in sight, else the nearest one that is; -1 = none.</summary>
    private int DroneTarget(int owner, float x, float y, float range)
    {
        int best = -1;
        float bestD2 = float.MaxValue;
        for (int i = 0; i < _enemies.Count; i++)
        {
            EnemyState e = _enemies[i];
            if (e.Dead || e.Away || Immune(e)) continue;
            float dx = e.X - x, dy = e.Y - y, d2 = dx * dx + dy * dy, reach = range + EnemyRadius(e);
            if (d2 > reach * reach) continue;
            bool marked = e.Id == _droneMark[owner] && Tick < _droneMarkUntil[owner];
            if (!marked && d2 >= bestD2 || !_arena.ShotClear(x, y, e.X, e.Y)) continue;
            if (marked) return i;
            best = i;
            bestD2 = d2;
        }
        return best;
    }

    /// <summary>The element of the player's first weapon that has one, as an index into the element list.</summary>
    private int? FirstElement(int slot)
    {
        foreach (WeaponSlot held in _loadout[slot])
            foreach (string tag in EffectiveTags(slot, held.Weapon))
                for (int i = 0; i < _content.Elements.Count; i++)
                    if (_content.Elements[i].Tag == tag) return i;
        return null;
    }

    /// <summary>Hive Mind: a hand-aimed hit marks its enemy for the owner's drones.</summary>
    private void MarkForDrones(int owner, int enemyId)
    {
        if (RoleStat(owner, StatRole.DroneFocus) <= 0f) return;
        _droneMark[owner] = enemyId;
        _droneMarkUntil[owner] = Tick + DroneMarkTicks;
    }

    /// <summary>Drones that were only out for a while leave with the wave.</summary>
    private void EndTimedDrones(int slot)
    {
        for (int k = 0; k < _deployables.KindCount; k++)
            if (_content.DeployableKinds[k].Def.Drone != null) _deployables.Bucket(k).RemoveAll(d => d.Owner == slot && d.Life > 0);
        (_droneMark[slot], _dronesSent[slot]) = (-1, false);
    }
}
