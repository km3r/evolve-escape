using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Evolve.Core.Content;
using Evolve.Core.Encounters;

namespace Evolve.Core.Simulation;

/// <summary>An arena feature's state (ADR-0004 §5): off → rising (warning) → on → dropping (warning, still on) → off.</summary>
public enum FeatureState : byte { Off, Rising, On, Dropping }

/// <summary>
/// One arena feature instance (ADR-0004 §5, N1 Issue 6): a kind from <c>features/</c>, a shape, a state and its timers.
/// The world's one store of these replaces the old gas, door and pending live-floor lists.
/// </summary>
public struct ArenaFeature
{
    /// <summary>Index into <see cref="ContentSet.FeatureKinds"/>.</summary>
    public int Kind;
    /// <summary>Bounds (a circle's bounding box); a rect is exactly these.</summary>
    public float MinX, MinY, MaxX, MaxY;
    /// <summary>A circle's radius (centre = the bounds' centre); 0 = a rect.</summary>
    public float Radius;
    public FeatureState State;
    /// <summary>The tick a timed warning ends (rising: on; dropping: off); -1 = held by its director.</summary>
    public int WarnUntil;
    /// <summary>Ticks it stays on after a timed rise (-1 = until changed).</summary>
    public int LiveTicks;
    /// <summary>The tick an on feature without a ground zone turns off (-1 = never).</summary>
    public int OffAt;
    /// <summary>The enemy that made it, or <see cref="World.FeatureOwnerObjective"/> / <see cref="World.FeatureOwnerArena"/> / <see cref="World.FeatureOwnerEffect"/>.</summary>
    public int Owner;
    /// <summary>The warning's telegraph (kinds with <c>warningTelegraph</c>), or -1.</summary>
    public int Telegraph;
    /// <summary>The hostile ground zone while on (kinds that hurt per tick), or -1.</summary>
    public int Zone;
    /// <summary>The hurt amount in the kind's unit: damage per zone tick (difficulty-scaled at creation) or the max HP share per second.</summary>
    public float Damage;
    /// <summary>The push-out hit when it goes solid (before difficulty scaling).</summary>
    public float SolidDamage;
    /// <summary>A name <c>verb/feature-set</c> can address, or null.</summary>
    public string? Handle;

    public readonly bool Solid => State is FeatureState.On or FeatureState.Dropping;
    public readonly bool Warned => State is FeatureState.Rising or FeatureState.Dropping;
    public readonly float CenterX => (MinX + MaxX) * 0.5f;
    public readonly float CenterY => (MinY + MaxY) * 0.5f;
    public readonly ObjectiveArea Area => new(MinX, MinY, MaxX, MaxY);

    /// <summary>Edges count as inside (the old gas areas' rule).</summary>
    public readonly bool Contains(float x, float y)
    {
        if (Radius > 0f)
        {
            float dx = x - CenterX, dy = y - CenterY;
            return dx * dx + dy * dy <= Radius * Radius;
        }
        return x >= MinX && x <= MaxX && y >= MinY && y <= MaxY;
    }
}

/// <summary>A new feature for <see cref="World.AddFeature"/> (enemy attacks, <c>verb/feature-add</c>, static arena features).</summary>
public readonly record struct FeatureRequest(int Kind, float MinX, float MinY, float MaxX, float MaxY, float Radius = 0f,
    int WarnTicks = 0, int LiveTicks = -1, int Owner = World.FeatureOwnerEffect, float? Damage = null, float? SolidDamage = null,
    string? Handle = null, bool AttackWarning = false, bool StartOn = false);

/// <summary>An instance's overrides of its kind's numbers, for objective directors (ADR-0004 §5 <c>with</c>).</summary>
public readonly record struct FeatureWith(float? Damage = null, float? SolidDamage = null);

/// <summary>
/// Arena features (ADR-0004 §5, N1 Issue 6): one store of instances for every kind. Hurting kinds either tick a share of
/// max HP 4 times a second (the gas) or own a hostile ground zone while on (the live floor); blocking kinds are the
/// arena's runtime walls (doors). Byte order of the hash is frozen to the lists this replaced, so the goldens hold.
/// </summary>
public sealed partial class World
{
    public const int FeatureOwnerObjective = -1, FeatureOwnerArena = -2, FeatureOwnerEffect = -3;

    private readonly List<ArenaFeature> _features = [];
    private readonly List<(Rect Rect, bool Flow, bool Pit)> _wallsApplied = [];
    private readonly List<(Rect Rect, bool Flow, float Push, bool Pit)> _wallScratch = [];
    /// <summary>The share the objective last set on a share-hurting kind (the old <c>_gasShare</c>; never reset). Hashed in its
    /// old place so the goldens hold; not read by the rules (each instance carries its own share).</summary>
    private float _directorShare;

    private int ZoneIndex(int id)
    {
        for (int i = 0; i < _zones.Count; i++) if (_zones[i].Id == id) return i;
        return -1;
    }

    /// <summary>Every arena feature instance (store order).</summary>
    public ReadOnlySpan<ArenaFeature> Features => CollectionsMarshal.AsSpan(_features);

    /// <summary>The kind of a feature instance.</summary>
    public FeatureKindDef FeatureKind(in ArenaFeature f) => _content.FeatureKinds[f.Kind];

    /// <summary>The areas of one kind's instances that are on (<paramref name="warned"/> false) or warned (true), for the HUD and tests.</summary>
    public List<ObjectiveArea> FeatureAreas(string kind, bool warned)
    {
        int k = _content.FeatureKindIndex(kind);
        var list = new List<ObjectiveArea>();
        foreach (ArenaFeature f in _features)
            if (f.Kind == k && (warned ? f.Warned : f.Solid)) list.Add(f.Area);
        return list;
    }

    /// <summary>The arena's runtime walls (on features that block bodies), in store order.</summary>
    public IReadOnlyList<Rect> Walls => _arena.Doors;

    // ---------------------------------------------------------------- objective directors

    /// <summary>
    /// The objective's instances of one kind from now on (replaces <c>SetGas</c> / <c>SetDoors</c>): an area in
    /// <paramref name="on"/> only is on, in both it is dropping, in <paramref name="warning"/> only it is rising. Instances
    /// keep the given order (on ones first). Blocking kinds apply at once (push-out, flow field).
    /// </summary>
    private void SetObjectiveFeatures(string kindId, IReadOnlyList<ObjectiveArea> on, IReadOnlyList<ObjectiveArea> warning, FeatureWith with)
    {
        int k = _content.FeatureKindIndex(kindId);
        if (k < 0) return; // validated: directors' kinds come from params
        FeatureKindDef kind = _content.FeatureKinds[k];
        for (int i = _features.Count - 1; i >= 0; i--)
            if (_features[i].Kind == k && _features[i].Owner == FeatureOwnerObjective) _features.RemoveAt(i);
        float damage = with.Damage ?? KindDamage(kind);
        float solid = with.SolidDamage ?? kind.OnSolid?.Damage ?? 0f;
        if (ShareHurts(kind)) _directorShare = damage;
        foreach (ObjectiveArea a in on)
        {
            bool warned = false;
            foreach (ObjectiveArea w in warning) if (w == a) { warned = true; break; }
            _features.Add(Held(k, a, warned ? FeatureState.Dropping : FeatureState.On, damage, solid));
        }
        foreach (ObjectiveArea w in warning)
        {
            bool alsoOn = false;
            foreach (ObjectiveArea a in on) if (a == w) { alsoOn = true; break; }
            if (!alsoOn) _features.Add(Held(k, w, FeatureState.Rising, damage, solid));
        }
        if (kind.BlocksBodies) ApplyWalls();
    }

    private static ArenaFeature Held(int kind, ObjectiveArea a, FeatureState state, float damage, float solid) => new()
    {
        Kind = kind, MinX = a.MinX, MinY = a.MinY, MaxX = a.MaxX, MaxY = a.MaxY, State = state, WarnUntil = -1, LiveTicks = -1, OffAt = -1,
        Owner = FeatureOwnerObjective, Telegraph = -1, Zone = -1, Damage = damage, SolidDamage = solid,
    };

    private static float KindDamage(FeatureKindDef kind) => kind.Hurts?.DamagePerTick ?? kind.Hurts?.MaxHpSharePerSecond ?? 0f;

    // ---------------------------------------------------------------- timed features (enemy attacks, verbs, arena)

    /// <summary>
    /// Add a feature (ADR-0004 §5 <c>verb/feature-add</c>, enemy attacks, static arena features). With a warning it rises
    /// first (a telegraph on its shape for <c>warningTelegraph</c> kinds), then goes on for <see cref="FeatureRequest.LiveTicks"/>.
    /// Over <c>encounters.maxFeatures</c> it is dropped. Returns false when dropped.
    /// </summary>
    public bool AddFeature(in FeatureRequest r)
    {
        if (r.Kind < 0 || r.Kind >= _content.FeatureKinds.Count) return false;
        if (_features.Count >= _content.Combat.Encounters.MaxFeatures) return false; // the cap (ADR-0004 §5): dropped
        FeatureKindDef kind = _content.FeatureKinds[r.Kind];
        float damage = r.Damage ?? (kind.Hurts?.DamagePerTick is float d ? _scaling.EnemyDamage(d) : KindDamage(kind));
        var f = new ArenaFeature
        {
            Kind = r.Kind, MinX = r.MinX, MinY = r.MinY, MaxX = r.MaxX, MaxY = r.MaxY, Radius = r.Radius, LiveTicks = r.LiveTicks, OffAt = -1,
            Owner = r.Owner, Telegraph = -1, Zone = -1, Damage = damage, SolidDamage = r.SolidDamage ?? kind.OnSolid?.Damage ?? 0f, Handle = r.Handle,
        };
        int warn = Math.Max(r.WarnTicks, 0);
        if (!r.StartOn && (warn > 0 || kind.WarningFrames > 0))
        {
            // A boss hazard's warning is scaled like an attack wind-up (its impact moves); otherwise at least the kind's.
            warn = r.AttackWarning ? _scaling.AttackTelegraph(warn) : Math.Max(warn, kind.WarningFrames);
            f.State = FeatureState.Rising;
            f.WarnUntil = Tick + warn;
            if (kind.WarningTelegraph) f.Telegraph = AddFeatureTelegraph(f, r.Owner);
            _features.Add(f);
            return true;
        }
        _features.Add(f);
        TurnOn(_features.Count - 1);
        return true;
    }

    /// <summary>The warning telegraph: a line along a rect's x extent (the old live-floor stripes) or a circle.</summary>
    private int AddFeatureTelegraph(in ArenaFeature f, int owner)
    {
        float cy = (f.MinY + f.MaxY) * 0.5f;
        var t = f.Radius > 0f
            ? new TelegraphState
            {
                Id = _nextTelegraphId++, EnemyId = owner, Shape = TelegraphShape.Circle, X = f.CenterX, Y = f.CenterY, DirX = 1f, DirY = 0f,
                Length = f.Radius, Width = f.Radius * 2f, StartTick = Tick, ImpactTick = f.WarnUntil, TokenKey = -1, TokenTarget = -1,
            }
            : f.MaxY - f.MinY > 2f * (f.MaxX - f.MinX) // a strip that runs north to south: the line runs along it
            ? new TelegraphState
            {
                Id = _nextTelegraphId++, EnemyId = owner, Shape = TelegraphShape.Line, X = f.CenterX, Y = f.MinY, DirX = 0f, DirY = 1f,
                Length = f.MaxY - f.MinY, Width = f.MaxX - f.MinX, StartTick = Tick, ImpactTick = f.WarnUntil, TokenKey = -1, TokenTarget = -1,
            }
            : new TelegraphState
            {
                Id = _nextTelegraphId++, EnemyId = owner, Shape = TelegraphShape.Line, X = f.MinX, Y = cy, DirX = 1f, DirY = 0f,
                Length = f.MaxX - f.MinX, Width = f.MaxY - f.MinY, StartTick = Tick, ImpactTick = f.WarnUntil, TokenKey = -1, TokenTarget = -1,
            };
        _telegraphs.Add(t);
        return t.Id;
    }

    /// <summary>A feature goes on: kinds that hurt per tick get their hostile ground zone; blocking kinds become walls.</summary>
    private void TurnOn(int i)
    {
        ref ArenaFeature f = ref CollectionsMarshal.AsSpan(_features)[i];
        FeatureKindDef kind = _content.FeatureKinds[f.Kind];
        f.State = FeatureState.On;
        f.WarnUntil = -1;
        if (kind.Hurts?.DamagePerTick != null)
            f.Zone = AddZone(new ZoneState
            {
                Hostile = true, HurtsEnemies = kind.HurtsEnemies, X = f.CenterX, Y = f.CenterY, Radius = f.Radius,
                HalfWidth = f.Radius > 0f ? 0f : (f.MaxX - f.MinX) * 0.5f, HalfDepth = f.Radius > 0f ? 0f : (f.MaxY - f.MinY) * 0.5f,
                Damage = f.Damage, RemainingTicks = f.LiveTicks, Owner = -1, Weapon = -1, Status = -1, Copy = kind.SharesPoolTimer ? EnemyPoolCopy : 0,
                EnemyScale = kind.Hurts.EnemyMultiplier,
            });
        else if (f.LiveTicks >= 0) f.OffAt = Tick + f.LiveTicks;
        if (kind.BlocksBodies) ApplyWalls();
    }

    /// <summary>
    /// Timed features, once a tick (where the old live-floor bands went live): warnings that ran out go on (moved to the
    /// end of the store, newest last, as the old live list) or off; zones that ran out, and timers, end their features.
    /// </summary>
    private void TickFeatures()
    {
        TickFeatureSchedules();
        bool walls = false;
        for (int i = _features.Count - 1; i >= 0; i--)
        {
            ArenaFeature f = _features[i];
            if (!f.Warned || f.WarnUntil < 0 || Tick < f.WarnUntil) continue;
            if (f.Telegraph >= 0) RemoveTelegraph(f.Telegraph);
            f.Telegraph = -1;
            if (f.State == FeatureState.Dropping)
            {
                walls |= _content.FeatureKinds[f.Kind].BlocksBodies;
                _features.RemoveAt(i); // a timed drop: gone
                continue;
            }
            _features.RemoveAt(i);
            _features.Add(f);
            TurnOn(_features.Count - 1);
        }
        // Forget features whose zone ran out on its own, and end timed ones.
        for (int i = 0; i < _features.Count; i++)
        {
            ArenaFeature f = _features[i];
            bool gone = (f.Zone >= 0 && f.Solid && ZoneIndex(f.Zone) < 0) || (f.OffAt >= 0 && Tick >= f.OffAt);
            if (!gone) continue;
            walls |= _content.FeatureKinds[f.Kind].BlocksBodies;
            _features.RemoveAt(i--);
        }
        if (walls) ApplyWalls();
    }

    /// <summary>
    /// Ends every feature <paramref name="owner"/> made (ADR-0004 §5: an owner's features end with it): warnings are
    /// cancelled now (the telegraph goes, so the client shows a fizzle) and live zones expire on the next zone tick (not
    /// removed here: this can run from damage while zones are being ticked). The Lockdown AI calls it when a boss phase with
    /// no live floor starts (Meltdown), so one started late in phase 3 doesn't carry on into it.
    /// </summary>
    private void EndFeatures(int owner)
    {
        bool walls = false;
        for (int i = _features.Count - 1; i >= 0; i--)
        {
            ArenaFeature f = _features[i];
            if (f.Owner != owner || !f.Warned || f.WarnUntil < 0) continue;
            if (f.Telegraph >= 0) RemoveTelegraph(f.Telegraph);
            walls |= f.Solid && _content.FeatureKinds[f.Kind].BlocksBodies;
            _features.RemoveAt(i);
        }
        for (int i = _features.Count - 1; i >= 0; i--)
        {
            ArenaFeature f = _features[i];
            if (f.Owner != owner || f.State != FeatureState.On) continue;
            if (f.Zone >= 0)
            {
                int z = ZoneIndex(f.Zone);
                if (z >= 0) CollectionsMarshal.AsSpan(_zones)[z].RemainingTicks = 1;
            }
            walls |= _content.FeatureKinds[f.Kind].BlocksBodies;
            _features.RemoveAt(i);
        }
        if (walls) ApplyWalls();
    }

    /// <summary>
    /// <c>verb/feature-set</c> (ADR-0004 §8): <c>drop</c> warns, then turns every on feature with that handle off;
    /// <c>end</c> removes them now. Returns how many it changed.
    /// </summary>
    public int SetFeature(string handle, string op)
    {
        int changed = 0;
        bool walls = false;
        for (int i = _features.Count - 1; i >= 0; i--)
        {
            ref ArenaFeature f = ref CollectionsMarshal.AsSpan(_features)[i];
            if (f.Handle != handle) continue;
            FeatureKindDef kind = _content.FeatureKinds[f.Kind];
            int warn = Math.Max(kind.WarningFrames, 1);
            switch (op)
            {
                case "drop" when f.State == FeatureState.On:
                    if (f.Zone >= 0) { int z = ZoneIndex(f.Zone); if (z >= 0) CollectionsMarshal.AsSpan(_zones)[z].RemainingTicks = warn; }
                    f.State = FeatureState.Dropping;
                    f.WarnUntil = Tick + warn;
                    changed++;
                    break;
                case "end":
                    if (f.Telegraph >= 0) RemoveTelegraph(f.Telegraph);
                    if (f.Zone >= 0) { int z = ZoneIndex(f.Zone); if (z >= 0) CollectionsMarshal.AsSpan(_zones)[z].RemainingTicks = 1; }
                    walls |= f.Solid && kind.BlocksBodies;
                    _features.RemoveAt(i);
                    changed++;
                    break;
            }
        }
        if (walls) ApplyWalls();
        return changed;
    }

    /// <summary>True for a telegraph that belongs to a feature's warning (enemy interrupts leave it: the world owns it).</summary>
    private bool IsFeatureTelegraph(int telegraph)
    {
        foreach (ArenaFeature f in _features) if (f.Telegraph == telegraph) return true;
        return false;
    }

    /// <summary>Static arena features (the arena's <c>features</c>): placed at every wave start, on for the whole wave unless they have a schedule.</summary>
    private void PlaceArenaFeatures()
    {
        _featureSchedules.Clear();
        if (_arena.Id == null || !_content.HasArena(_arena.Id)) return;
        ArenaDef def = _content.Arena(_arena.Id);
        foreach (ArenaFeatureDef s in def.Features)
        {
            int k = _content.FeatureKindIndex(s.Kind);
            float? damage = s.With?.DamagePerTick is float d ? _scaling.EnemyDamage(d) : s.With?.MaxHpSharePerSecond;
            void Place(float[]? rect, float[]? circle)
            {
                // Static features start on: no rise warning at a wave start (the arena is empty).
                if (rect is { Length: 4 })
                    PlaceOne(new FeatureRequest(k, rect[0], rect[1], rect[2], rect[3], Owner: FeatureOwnerArena, Damage: damage, SolidDamage: s.With?.OnSolidDamage, StartOn: true));
                else if (circle is { Length: 3 })
                    PlaceOne(new FeatureRequest(k, circle[0] - circle[2], circle[1] - circle[2], circle[0] + circle[2], circle[1] + circle[2], circle[2],
                                                Owner: FeatureOwnerArena, Damage: damage, SolidDamage: s.With?.OnSolidDamage, StartOn: true));
            }
            void PlaceOne(FeatureRequest r)
            {
                if (s.Schedule is FeatureScheduleDef sch) _featureSchedules.Add((r with { StartOn = false, LiveTicks = sch.OnFrames ?? -1 }, sch)); // World.Hazards.cs
                else AddFeature(r);
            }
            if (s.Layout != null && def.Layouts.TryGetValue(s.Layout, out ArenaLayoutDef? l))
            {
                foreach (ArenaAreaDef a in l.Zones) Place(a.Rect, a.Circle);
                foreach (ArenaAreaDef a in l.Segments) Place(a.Rect, a.Circle);
            }
            else Place(s.Rect, s.Circle);
        }
    }

    /// <summary>The current arena's layout sets (null for the open floor), for directors' layout references.</summary>
    private IReadOnlyDictionary<string, ArenaLayoutDef>? ArenaLayouts =>
        _arena.Id != null && _content.HasArena(_arena.Id) ? _content.Arena(_arena.Id).Layouts : null;

    /// <summary>The running wave's spawn vents or gates (<c>spawns.points</c>, inline or the arena's layout set).</summary>
    private float[][] WaveSpawnPoints => _wave?.Def.Spawns.Points.Resolve(ArenaLayouts) ?? [];

    // ---------------------------------------------------------------- walls (blocking kinds)

    /// <summary>A new arena (and flow field) has no walls: forget the old arena's.</summary>
    private void ClearAppliedWalls() => _wallsApplied.Clear();

    /// <summary>
    /// The walls from the store (solid instances of kinds that block bodies, store order): flow field cells, then push every
    /// body out of a wall that rose. A player inside a wall that just went solid (not one already up) takes its push hit.
    /// Unchanged sets do nothing (no allocation on the common tick).
    /// </summary>
    private void ApplyWalls()
    {
        _wallScratch.Clear();
        foreach (ArenaFeature f in _features)
        {
            if (!f.Solid) continue;
            FeatureKindDef kind = _content.FeatureKinds[f.Kind];
            if (!kind.BlocksBodies) continue;
            _wallScratch.Add((new Rect(f.MinX, f.MinY, f.MaxX, f.MaxY, false), kind.BlocksFlow, kind.OnSolid?.PushOut == false ? 0f : f.SolidDamage, kind.NoFloor));
        }
        if (_wallScratch.Count == _wallsApplied.Count)
        {
            bool same = true;
            for (int i = 0; i < _wallScratch.Count && same; i++) same = WallApplied(_wallScratch[i].Rect);
            if (same) return;
        }
        var next = new List<(Rect Rect, bool Flow, bool Pit)>(_wallScratch.Count);
        foreach ((Rect r, bool flow, _, bool pit) in _wallScratch) next.Add((r, flow, pit));
        Span<bool> caught = stackalloc bool[SimConstants.MaxPlayers];
        Span<float> push = stackalloc float[SimConstants.MaxPlayers];
        for (int p = 0; p < SimConstants.MaxPlayers; p++)
        {
            if (!_active[p] || _out[p]) continue;
            foreach ((Rect r, _, float dmg, _) in _wallScratch)
                if (dmg > 0f && !WallApplied(r) && r.Contains(_x[p], _y[p], PlayerRadius)) { caught[p] = true; push[p] = dmg; break; }
        }
        // A pit is walked round at a body's width, like a fixed obstacle; doors keep their own cells (nothing passes them anyway).
        foreach ((Rect r, bool flow, bool pit) in _wallsApplied) if (flow) _flow.SetDynamic(pit ? _flow.Grow(r) : r, false);
        foreach ((Rect r, bool flow, bool pit) in next) if (flow) _flow.SetDynamic(pit ? _flow.Grow(r) : r, true);
        _enemyFlow = _objFlow = null; // the bots' fields rebuild with the new walls
        _wallsApplied.Clear();
        _wallsApplied.AddRange(next);
        var rects = new List<Rect>(next.Count);
        foreach ((Rect r, _, _) in next) rects.Add(r);
        _arena.SetDoors(rects);
        // Push-out (lockdown-ai.md door rules): nobody stays inside a wall that went solid.
        for (int p = 0; p < SimConstants.MaxPlayers; p++)
        {
            if (_active[p]) (_x[p], _y[p]) = _arena.Resolve(_x[p], _y[p], PlayerRadius);
            if (caught[p]) DamagePlayer(p, _scaling.EnemyDamage(push[p]), -1, DamageKind.Hit, targeted: false);
        }
        Span<EnemyState> enemies = CollectionsMarshal.AsSpan(_enemies);
        for (int i = 0; i < enemies.Length; i++)
            if (!enemies[i].Dead) (enemies[i].X, enemies[i].Y) = _arena.Resolve(enemies[i].X, enemies[i].Y, EnemyRadius(enemies[i]));
    }

    private bool WallApplied(Rect r)
    {
        foreach ((Rect a, _, _) in _wallsApplied)
            if (a.MinX == r.MinX && a.MinY == r.MinY && a.MaxX == r.MaxX && a.MaxY == r.MaxY) return true;
        return false;
    }

    // ---------------------------------------------------------------- hurting kinds that tick a max HP share (the gas)

    private static bool ShareHurts(FeatureKindDef kind) => kind.Hurts?.MaxHpSharePerSecond != null;

    /// <summary>The share per second of the first on share-hurting feature containing the point, or 0.</summary>
    private float ShareHurtAt(float x, float y, bool enemy)
    {
        foreach (ArenaFeature f in _features)
        {
            if (!f.Solid) continue;
            FeatureKindDef kind = _content.FeatureKinds[f.Kind];
            if (!ShareHurts(kind) || (enemy && !kind.HurtsEnemies)) continue;
            if (f.Contains(x, y)) return f.Damage;
        }
        return 0f;
    }

    private bool AnyShareHurt()
    {
        foreach (ArenaFeature f in _features) if (f.Solid && ShareHurts(_content.FeatureKinds[f.Kind])) return true;
        return false;
    }

    /// <summary>True inside an on feature that ticks a max HP share (bad ground for a second wind or a revive).</summary>
    private bool InShareHurt(float x, float y) => ShareHurtAt(x, y, enemy: false) > 0f;

    /// <summary>
    /// The share-hurting features, 4 times a second (interactions.md §11.5, the gas): % max HP, ignores armor, dodge and DR,
    /// never fires on-hurt. Enemies take the same share where the kind hurts them; such a kill credits nobody and drops nothing.
    /// </summary>
    private void TickShareHurts()
    {
        if (!AnyShareHurt() || _waveTicks % (SimConstants.TickRate / 4) != 0) return;
        for (int p = 0; p < SimConstants.MaxPlayers; p++)
        {
            if (!_active[p] || _out[p] || _exited[p] || _god[p] || IsInvulnerable(p)) continue;
            float share = ShareHurtAt(_x[p], _y[p], enemy: false) / 4f;
            if (share <= 0f) continue;
            _hp[p] -= MaxHp(p) * share;
            _events.Add(new SimEvent(SimEventType.PlayerHurt, p, -1, _x[p], _y[p], MaxHp(p) * share));
            if (_hp[p] <= 0f && !LinkSaves(p))
            {
                _hp[p] = 0f;
                _out[p] = true;
                _events.Add(new SimEvent(SimEventType.PlayerOut, p, -1, _x[p], _y[p], 0f));
                OnPlayerOut(p);
            }
        }
        Span<EnemyState> enemies = CollectionsMarshal.AsSpan(_enemies);
        for (int i = 0; i < enemies.Length; i++)
        {
            ref EnemyState e = ref enemies[i];
            if (e.Away || IsObjectiveTarget(e)) continue;
            float share = ShareHurtAt(e.X, e.Y, enemy: true) / 4f;
            if (share <= 0f) continue;
            e.Hp -= e.MaxHp * share;
            if (e.Hp > 0f) continue;
            e.Dead = true; // an environment kill: no credit, no drops (digest C6)
            EnvironmentDeath(e, i);
            _events.Add(new SimEvent(SimEventType.Kill, -1, e.Id, e.X, e.Y, 0f, -1));
        }
    }

    /// <summary>A safe point for a second wind in a share-hurting area: straight out of it and its warning, toward open floor.</summary>
    private (float X, float Y) OutOfShareHurt(float x, float y)
    {
        for (int i = 0; i < 4; i++)
        {
            bool moved = false;
            foreach (ArenaFeature f in _features)
            {
                if (f.State == FeatureState.Off || !ShareHurts(_content.FeatureKinds[f.Kind]) || !f.Contains(x, y)) continue;
                x = f.MinX <= -_arena.HalfWidth + 0.01f ? f.MaxX + 1f : f.MinX - 1f;
                moved = true;
            }
            if (!moved) break;
        }
        return _arena.Resolve(x, y, PlayerRadius);
    }

    // ---------------------------------------------------------------- hash (byte order frozen to the old lists: goldens)

    /// <summary>Where the old gas list was mixed: the x extent of every on share-hurting feature.</summary>
    private void MixShareHurtHash(ref ulong h)
    {
        foreach (ArenaFeature f in _features)
            if (f.Solid && ShareHurts(_content.FeatureKinds[f.Kind])) { StateHash.Mix(ref h, f.MinX); StateHash.Mix(ref h, f.MaxX); }
    }

    /// <summary>Where the old pending hazards and live-floor zones were mixed: timed warnings (telegraph, end tick), then zones (owner, zone).</summary>
    private void MixTimedFeatureHash(ref ulong h)
    {
        foreach (ArenaFeature f in _features)
            if (f.Warned && f.WarnUntil >= 0) { StateHash.Mix(ref h, f.Telegraph); StateHash.Mix(ref h, f.WarnUntil); }
        foreach (ArenaFeature f in _features)
            if (f.Solid && f.Zone >= 0) { StateHash.Mix(ref h, f.Owner); StateHash.Mix(ref h, f.Zone); }
        MixScheduleHash(ref h); // only in arenas with timed features
    }
}
