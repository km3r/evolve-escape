using System.Collections.Generic;

namespace Evolve.Core.Simulation;

/// <summary>
/// Spots an objective offers to enemies that sit down on it (long-lift.md, the Ballast): the middle of the lift, the Hold zones.
/// The objective names them again every tick; which enemy has which one, and what it weighs, is on the enemy.
/// </summary>
public sealed partial class World
{
    private readonly List<(float X, float Y)> _spots = [];
    private readonly List<(float X, float Y)> _spotFieldsFor = []; // the spots _spotFields were made for
    private readonly List<FlowField?> _spotFields = [];
    private const float HeavyClearance = 0.85f; // a Ballast is 0.9 across its middle: the crowd's field would run it into corners
    private FlowField? _heavyFloor;
    private int _heavyFloorFor;

    /// <summary>The spots open this tick, for tests and tools.</summary>
    public IReadOnlyList<(float X, float Y)> SitSpots => _spots;

    private bool SpotOpen(in EnemyState e) => e.HasSpot && _spots.Contains((e.SpotX, e.SpotY));

    /// <summary>The enemy's own spot, or the closest one nobody has.</summary>
    private bool TakeSpot(ref EnemyState e)
    {
        if (SpotOpen(e)) return true;
        e.HasSpot = false;
        float best = float.MaxValue;
        (float X, float Y) at = default;
        foreach ((float x, float y) in _spots)
        {
            float d = (x - e.X) * (x - e.X) + (y - e.Y) * (y - e.Y);
            if (d >= best || Taken(x, y)) continue;
            (best, at) = (d, (x, y));
        }
        if (best == float.MaxValue) return false;
        (e.HasSpot, e.SpotX, e.SpotY) = (true, at.X, at.Y);
        return true;
    }

    private bool Taken(float x, float y)
    {
        foreach (EnemyState o in _enemies) if (!o.Dead && o.HasSpot && o.SpotX == x && o.SpotY == y) return true;
        return false;
    }

    /// <summary>The way to an enemy's spot, round walls; straight there from close by.</summary>
    private (float X, float Y) SpotDirection(in EnemyState e)
    {
        float dx = e.SpotX - e.X, dy = e.SpotY - e.Y;
        if (dx * dx + dy * dy < 1f) return (dx, dy);
        int i = _spots.IndexOf((e.SpotX, e.SpotY));
        if (i < 0) return (dx, dy);
        bool same = _spotFieldsFor.Count == _spots.Count && _heavyFloor != null && _heavyFloorFor == _flow.WallVersion;
        for (int k = 0; same && k < _spots.Count; k++) same = _spotFieldsFor[k] == _spots[k];
        if (!same)
        {
            _spotFieldsFor.Clear();
            _spotFieldsFor.AddRange(_spots);
            _spotFields.Clear();
            foreach (var _ in _spots) _spotFields.Add(null);
            _heavyFloor = new FlowField(_arena, clearance: HeavyClearance);
            foreach ((Rect r, bool flow, _) in _wallsApplied) if (flow) _heavyFloor.SetDynamic(_heavyFloor.Grow(r), true);
            _heavyFloorFor = _flow.WallVersion;
        }
        FlowField? field = _spotFields[i];
        if (field == null || Tick % FlowRebuildTicks == 0) (_spotFields[i] = field ??= new FlowField(_heavyFloor!)).Build([_spots[i]]);
        (float fx, float fy) = field.Direction(e.X, e.Y);
        return fx == 0f && fy == 0f ? (dx, dy) : (fx, fy);
    }

    private FlowField? _wideWay;
    private (int Walls, float Radius) _wideWayFor;

    /// <summary>The way to a point for a big body, round walls and solid features. One field: it is only searched again when the
    /// point's cell or a wall changes. False when no way is wide enough.</summary>
    private bool WideWay(float x, float y, float toX, float toY, float radius, out float dx, out float dy)
    {
        var key = (_flow.WallVersion, radius);
        if (_wideWay == null || _wideWayFor != key)
        {
            _wideWay = new FlowField(_arena, clearance: radius - 0.15f);
            foreach ((Rect r, bool flow, _) in _wallsApplied) if (flow) _wideWay.SetDynamic(_wideWay.Grow(r), true);
            _wideWayFor = key;
        }
        _wideWay.Build([(toX, toY)]);
        (dx, dy) = _wideWay.Direction(x, y);
        if (dx != 0f || dy != 0f) return true;
        (dx, dy) = (toX - x, toY - y);
        return dx * dx + dy * dy < 1f;
    }

    private void ClearSpots()
    {
        _wideWay = null;
        _spots.Clear();
        _spotFieldsFor.Clear();
        _spotFields.Clear();
        _heavyFloor = null;
    }

    private sealed partial class EnemyRunner
    {
        public bool Sitting => Me.Sits;
        public bool TakeSpot(out float x, out float y)
        {
            bool has = world.TakeSpot(ref Me);
            (x, y) = (Me.SpotX, Me.SpotY);
            return has;
        }
        public void MoveToSpot(float speedScale)
        {
            (float dx, float dy) = world.SpotDirection(Me);
            MoveDirection(dx, dy, world._content.EnemyList[Me.Def].Stats.MoveSpeed * speedScale);
        }
        public void SitDown(bool on, float weight)
        {
            if (on && !Me.Sits) world.RaiseCue(world._cueSatDown, -1, Me.Id, Me.X, Me.Y, weight);
            (Me.Sits, Me.Weight) = (on, on ? weight : 0f);
        }
    }
}
