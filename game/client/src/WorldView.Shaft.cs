using System;
using System.Collections.Generic;
using Evolve.Core.Simulation;
using Evolve.Ui;
using Godot;

namespace Evolve.Client;

/// <summary>
/// The lift moving (docs/art/warehouse-look.md): the shaft is cut open at the deck's height, so there is a gap round the deck, then
/// the top of the shaft's wall, then darkness. Ledges, lamps, the far wall and a counterweight slide down through the gap at
/// the lift's speed. Where enemies board, the wall opens on a lit warehouse floor and that side's gate drops. A stopped
/// engine stops all of it with a jolt and dims the lamps. Presentation only.
/// </summary>
public sealed partial class WorldView
{
    private sealed class ShaftView
    {
        public required ShaderMaterial Beams, FarWall;
        public required Node3D Weight;
        public float Climbed, Speed, Power = 1f;
        public bool Moving;
        public readonly Dictionary<string, Landing> Landings = [];
    }

    /// <summary>One warehouse floor the lift passes: level with the deck while enemies board from it, then left behind below.</summary>
    private sealed class Landing
    {
        public required Node3D Root, Lid;
        public required ShaderMaterial Spill, Floor;
        public required StandardMaterial3D LidWall, LidDark;
        public float Down = Gone, Light, Gate;
        /// <summary>How far it has sunk when the wall above its opening has closed over it, and when it is out of sight.</summary>
        public const float Closed = 3f, Gone = 14f;
    }

    private ShaftView? _shaft;
    private double _shaftTime;

    /// <summary>Metres a second the shaft goes by at full speed: slow, so it is never taken for a warning.</summary>
    private const float ClimbSpeed = 2f;
    /// <summary>The gap between the deck and the shaft's wall, and how thick that wall is where it is cut.</summary>
    private const float ShaftGap = 3.6f, ShaftWall = 0.9f, CutHeight = 0.9f, LampEvery = 9f;

    private float LandingWidth(string side) => side is "north" or "south" ? MathF.Min(16f, _arenaW * 0.45f) : MathF.Min(12f, _arenaD * 0.5f);
    private float GateHalf(string side) => LandingWidth(side) / 2f - 1f;
    private static float SideYaw(string side) => side switch { "north" => 0f, "south" => 180f, "west" => 90f, _ => -90f };

    private void BuildShaft(Func<string, Mesh?> piece)
    {
        float hw = _arenaW / 2f, hd = _arenaD / 2f;
        StandardMaterial3D cut = Metal("#3A3A38");

        // The far wall, seen face on through the gap behind the deck.
        var far = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/shaft_wall.gdshader") };
        const float deep = 16f;
        _arena!.AddChild(new MeshInstance3D
        {
            Mesh = new PlaneMesh { Size = new Vector2(_arenaW + 2f * ShaftGap, deep + CutHeight), Orientation = PlaneMesh.OrientationEnum.Z },
            Position = new Vector3(0f, (CutHeight - deep) / 2f, -hd - ShaftGap), MaterialOverride = far, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        });

        var boxes = new List<(Vector3 Size, Vector3 At, float Phase, float Top, float Lamp)>();
        const int rows = 2;
        float inX = hw + ShaftGap, inZ = hd + ShaftGap;
        for (int i = 0; i < rows; i++)
        {
            float ph = i / (float)rows;
            foreach (float s in new[] { -1f, 1f })
            {
                boxes.Add((new Vector3(1.3f, 0.4f, 2f * inZ), new Vector3(s * (inX - 0.65f), 0f, 0f), ph, 0f, 0f));       // a ledge along the wall
                for (int k = -1; k <= 1; k++)
                {
                    boxes.Add((new Vector3(2.1f, 0.7f, 0.5f), new Vector3(s * (inX - 1.05f), 0f, k * 6.5f), ph + 0.03f, 0f, 0f)); // its brackets
                    boxes.Add((new Vector3(0.36f, 0.3f, 1.3f), new Vector3(s * (inX - 1.5f), 0f, k * 6.5f + 3.2f), ph + 0.01f, 0f, 1f));
                }
            }
            boxes.Add((new Vector3(2f * inX, 0.4f, 1.1f), new Vector3(0f, 0f, inZ - 0.55f), ph, -1f, 0f));
            boxes.Add((new Vector3(2f * inX, 0.4f, 1f), new Vector3(0f, 0f, -inZ + 0.5f), ph, 0f, 0f));
        }
        var mm = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseCustomData = true, Mesh = new BoxMesh { Size = Vector3.One }, InstanceCount = boxes.Count };
        for (int i = 0; i < boxes.Count; i++)
        {
            mm.SetInstanceTransform(i, new Transform3D(Basis.FromScale(boxes[i].Size), boxes[i].At));
            mm.SetInstanceCustomData(i, new Color(boxes[i].Phase, boxes[i].Top, boxes[i].Lamp));
        }
        mm.CustomAabb = new Aabb(new Vector3(-hw - 20f, -20f, -hd - 20f), new Vector3(_arenaW + 40f, 30f, _arenaD + 40f));
        var beams = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/shaft.gdshader") };
        beams.SetShaderParameter("loop_height", rows * LampEvery);
        _arena.AddChild(new MultiMeshInstance3D { Multimesh = mm, MaterialOverride = beams, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });

        // The counterweight comes down as the lift goes up, twice as fast past us.
        var weight = new Node3D { Position = new Vector3(hw + 2.1f, 0f, -hd * 0.62f) };
        if (piece("counterweight") is Mesh cw) weight.AddChild(new MeshInstance3D { Mesh = cw, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
        _arena.AddChild(weight);
        _shaft = new ShaftView { Beams = beams, FarWall = far, Weight = weight };

        foreach (string side in DressingDef.Sides) _shaft.Landings[side] = BuildLanding(side, piece, cut);
    }

    private Landing BuildLanding(string side, Func<string, Mesh?> piece, StandardMaterial3D cut)
    {
        bool alongX = side is "north" or "south";
        float half = (alongX ? _arenaW : _arenaD) / 2f, off = (alongX ? _arenaD : _arenaW) / 2f, width = LandingWidth(side);
        float wall = off + ShaftGap, from = off + 1.25f;
        var turn = new Vector3(0f, Mathf.DegToRad(SideYaw(side)), 0f); // built facing +z (the deck), then turned to its side
        var fixedPart = new Node3D { Rotation = turn };
        _arena!.AddChild(fixedPart);
        MeshInstance3D Box(Node3D to, Vector3 size, Vector3 at, Material m)
        {
            var node = new MeshInstance3D { Mesh = new BoxMesh { Size = size }, Position = at, MaterialOverride = m, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
            to.AddChild(node);
            return node;
        }
        // The cut top of the shaft's wall, either side of the opening, with a steel jamb at each end of it.
        float run = half + ShaftGap + (alongX ? ShaftWall : 0f) - width / 2f;
        // Behind the wall is solid ground: it hides what is further down the shaft.
        var solid = new StandardMaterial3D { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, DisableFog = true, AlbedoColor = _env!.BackgroundColor };
        const float room = 12f;
        foreach (float s in new[] { -1f, 1f })
        {
            Box(fixedPart, new Vector3(run, 0.5f, ShaftWall), new Vector3(s * (width / 2f + run / 2f), CutHeight - 0.25f, -wall - ShaftWall / 2f), cut);
            Box(fixedPart, new Vector3(run + 14f, 0.02f, room + 4f), new Vector3(s * (width / 2f + run / 2f + 7f), CutHeight - 0.05f, -wall - 0.3f - (room + 4f) / 2f), solid);
            Box(fixedPart, new Vector3(0.45f, 0.62f, ShaftWall + 0.3f), new Vector3(s * (width / 2f + 0.1f), CutHeight - 0.25f, -wall - ShaftWall / 2f), Metal("#6E726F"));
        }

        // The warehouse floor: a bridge over the gap and the room behind it, on the same cracked concrete as the loading dock.
        var root = new Node3D { Visible = false, Rotation = turn };
        _arena.AddChild(root);
        var floor = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/stage_floor.gdshader") };
        floor.SetShaderParameter("base_color", new Color("#4A4843"));
        floor.SetShaderParameter("seam_color", new Color("#2C2B29"));
        floor.SetShaderParameter("stain_color", new Color("#36332F"));
        floor.SetShaderParameter("half_size", new Vector2(200f, 200f));
        var lamp = new Vector4[DressingDef.MaxPools];
        Vector3 spot = new Basis(Vector3.Up, turn.Y) * new Vector3(0f, 0f, -wall - 1.5f);
        lamp[0] = new Vector4(spot.X, spot.Z, 8f, 0.75f);
        floor.SetShaderParameter("pools", lamp);
        floor.SetShaderParameter("pool_count", 1);
        root.AddChild(new MeshInstance3D { Mesh = new PlaneMesh { Size = new Vector2(width, wall - from + room) }, Position = new Vector3(0f, 0f, -(from + wall + room) / 2f), MaterialOverride = floor, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
        Box(root, new Vector3(width, 0.6f, wall - from + 1f), new Vector3(0f, -0.32f, -(from + wall + 1f) / 2f), Metal("#4A4E50"));
        Box(root, new Vector3(width, 0.18f, 0.24f), new Vector3(0f, -0.08f, -from - 0.1f), Metal("#8A8C86")); // a worn steel sill, where it meets the deck
        void Add(string role, float x, float back, float yaw)
        {
            if (piece(role) is Mesh m) root.AddChild(Prop(m, new Vector3(x, 0f, -wall - back), yaw, 1f));
        }
        // Stock along both sides of an aisle that leads to the lift: the way they come is clear.
        float w2 = width / 2f;
        foreach (float s in new[] { -1f, 1f })
        {
            Add("rack", s * (w2 - 1.2f), 3f, 90f * s);
            Add("rack", s * (w2 - 1.2f), 6.4f, 90f * s);
        }
        Add("drums", -w2 + 3.6f, 2.2f, 12f);
        Add("crate", w2 - 3.1f, 1.9f, 25f);
        Add("breakable", w2 - 3.6f, 4f, -8f);

        // What closes over it: the wall above the opening comes down with the climb.
        var lid = new Node3D { Rotation = turn };
        var lidWall = (StandardMaterial3D)cut.Duplicate();
        var lidDark = (StandardMaterial3D)solid.Duplicate();
        lidWall.Transparency = lidDark.Transparency = BaseMaterial3D.TransparencyEnum.Alpha;
        lidDark.RenderPriority = 10;
        lidWall.RenderPriority = 11;
        Box(lid, new Vector3(width, 0.02f, room + 4f), new Vector3(0f, CutHeight - 0.04f, -wall - 0.3f - (room + 4f) / 2f), lidDark);
        Box(lid, new Vector3(width, 0.5f, ShaftWall), new Vector3(0f, CutHeight - 0.25f, -wall - ShaftWall / 2f), lidWall);
        _arena.AddChild(lid);

        // The light it throws onto the deck: the cue for where they come from, and the only part always on screen.
        var spill = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/light_wash.gdshader"), RenderPriority = -7 };
        spill.SetShaderParameter("tint", new Color("#E8D3A8"));
        spill.SetShaderParameter("strength", 0f);
        var quad = new MeshInstance3D { Mesh = new PlaneMesh { Size = new Vector2(width + 2f, 8f) }, Position = new Vector3(0f, 0.016f, 4f - off), MaterialOverride = spill, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
        fixedPart.AddChild(quad);
        return new Landing { Root = root, Lid = lid, Spill = spill, Floor = floor, LidWall = lidWall, LidDark = lidDark };
    }

    /// <summary>The shaft slides past at the lift's speed: a stopped engine stops it, which is the biggest sign there is.</summary>
    /// <summary>The lift's speed in a wave without engines to guard: clamps hold it still, Hold's zones bring it up to speed, else a steady climb.</summary>
    private float WithoutEngines(World w)
    {
        foreach (int id in w.MarkedTargets) if (w.FindEnemy(id) is EnemyState e && _content.EnemyList[e.Def].ObjectiveTarget) return 0f;
        if (w.BossLink?.Stage is BossStageView stage) return stage.Stage == stage.Count - 1 ? 0f : 0.25f; // the Retriever holds it back; then it is at the top
        if (w.ObjectiveZones.Count == 0) return 0.6f;
        float fill = 0f;
        foreach (Evolve.Core.Encounters.ObjectiveZone z in w.ObjectiveZones) fill += z.Fill / w.ObjectiveZones.Count;
        return 0.15f + 0.85f * fill;
    }

    private void RenderShaft(World w)
    {
        float dt = (float)Math.Clamp(_time - _shaftTime, 0.0, 0.1);
        _shaftTime = _time;
        if (_shaft is not ShaftView s)
        {
            SpinProps(1f, dt);
            return;
        }
        int running = 0;
        foreach (GuardedState g in w.Guarded) running += g.Running ? 1 : 0;
        float want = w.InBreak ? 0f : w.Guarded.Count == 0 ? WithoutEngines(w) : running == 0 ? 0f : MathF.Max(0.5f, running / (float)w.Guarded.Count - w.ObjectiveDrag); // Hook Drones hold it back: shoot one and it picks up
        bool moving = want > 0f;
        if (moving != s.Moving)
        {
            Feedback.Shake.Add(moving ? 0.3f : 0.45f, playerCaused: false); // it lurches off, and stops harder
            s.Moving = moving;
        }
        s.Speed += (want - s.Speed) * Math.Min(1f, dt * (want < s.Speed ? 4f : 1.6f));
        s.Climbed += s.Speed * ClimbSpeed * dt;
        s.Power += ((moving || w.Guarded.Count == 0 ? 1f : 0.25f) - s.Power) * Math.Min(1f, dt * 3f);
        s.Beams.SetShaderParameter("scroll", s.Climbed);
        s.FarWall.SetShaderParameter("scroll", s.Climbed);
        SpinProps(s.Speed, dt);
        // A lamp level with the deck lights its sides for a moment: the floor itself says the lift is climbing.
        float lampAt = (s.Climbed / LampEvery + 0.5f) % 1f - 0.5f;
        _stageFloor?.SetShaderParameter("passing", A11y.ReducedMotion ? 0.35f : MathF.Exp(-lampAt * lampAt * 26f));
        _stageFloor?.SetShaderParameter("power", s.Power);
        float cw = s.Climbed * 2f % 46f;
        s.Weight.Position = s.Weight.Position with { Y = -cw };
        s.Weight.Visible = cw is > 0.6f and < 14f;

        IReadOnlyList<(float X, float Y)> at = w.Guarded.Count > 0 && !w.InBreak ? w.CalledSpawns : [];
        foreach ((string side, Landing l) in s.Landings)
        {
            bool called = false;
            foreach ((float x, float y) in at) called |= SideOf(x, y) == side;
            if (side == "north" && _lastStage) (called, l.Down) = (true, 0f); // the doors at the top
            if (called && l.Down > Landing.Closed) l.Down = 0f; // the next floor comes level
            l.Down = Math.Min(Landing.Gone, l.Down + (called ? 0.06f : ClimbSpeed) * s.Speed * dt);
            l.Light += ((called ? 1f : 0f) - l.Light) * Math.Min(1f, dt * 3f);
            float open = Math.Clamp(1.4f - l.Down / Landing.Closed * 1.4f, 0f, 1f) * Math.Min(1f, l.Light * 1.5f + (called ? 0f : 1f));
            l.Root.Visible = l.Down < Landing.Gone;
            l.Root.Position = new Vector3(0f, -0.06f - l.Down, 0f);
            l.Floor.SetShaderParameter("power", l.Light);
            l.Spill.SetShaderParameter("strength", 0.17f * l.Light);
            l.LidWall.AlbedoColor = l.LidWall.AlbedoColor with { A = 1f - open };
            l.LidDark.AlbedoColor = l.LidDark.AlbedoColor with { A = 1f - open };
            l.Lid.Visible = open < 0.99f;
            if (side == "north") s.FarWall.SetShaderParameter("opening", new Vector3(open > 0.01f ? LandingWidth(side) / 2f : 0f, -0.3f - l.Down, 3.5f));
            // The gate: down while they come aboard, up again behind them.
            l.Gate += ((called ? 1f : 0f) - l.Gate) * Math.Min(1f, dt * 5f);
            if (_gates.TryGetValue(side, out List<Node3D>? gates))
                foreach (Node3D gate in gates) gate.Position = new Vector3(0f, -0.98f * l.Gate, 0f);
        }
    }

    private string SideOf(float x, float y) =>
        MathF.Abs(x) / _arenaW > MathF.Abs(y) / _arenaD ? x > 0f ? "east" : "west" : y > 0f ? "north" : "south";
}
