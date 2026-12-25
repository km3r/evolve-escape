using System;
using System.Collections.Generic;
using Evolve.Core.Simulation;
using Evolve.Ui;
using Godot;

namespace Evolve.Client;

/// <summary>
/// <c>renderer/wall-segment</c> (ADR-0004 §6, N1 Issue 6): every arena feature it draws (the force-field doors) as a laser
/// fence between steel posts (user 2026-11-17: "update the wall model, not obvious what is happening"). Presentation only,
/// from <see cref="World.Features"/> (on = closed, warned = about to change); the sim's rectangles are the true walls and
/// the visuals sit exactly on them. Sizes come from the kind's look (<see cref="FeatureLookDef"/>).
/// <list type="bullet">
/// <item>Posts: solid steel emitter posts (taller than the field, with shadows) at every segment end, kept for the rest of
/// the wave once a line has been used. Their lamps tell the state at a glance: red = a door is up, amber blinking = about
/// to change, dark = open. Two posts with nothing between them is an open gap; with a fence between them, a wall.</item>
/// <item>Rail: a dark floor track with lights between the posts.</item>
/// <item>Rise warning: amber/black hazard stripes on the rail, amber arrows on the floor either side pointing away from
/// it (a rising door pushes you off the line), and the fence's amber strands flickering between the posts.</item>
/// <item>Closed: a 1.2 u fence (hot laser strands over a faint red sheet, white base, hot top strand) that slams up in
/// 6 frames with a white flash, red light spilled on the floor both sides.</item>
/// <item>Drop warning: the fence blinks (2.5 Hz) with bands running down, lamps amber; then it sinks into the rail in 8 frames.</item>
/// </list>
/// </summary>
public sealed partial class WorldView
{
    // Look (FeatureLookDef): height = the playable-space wall height (style guide §2); posts stand above the fence, so they
    // read as the frame; at most postSpacing apart along a line.
    private const float DoorRise = 6f / 60f;
    private const float DoorSink = 8f / 60f;

    private sealed class DoorView
    {
        public MeshInstance3D? Rail, Field, Ghost, Stripes, Spill;
        public ShaderMaterial? RailMat, FieldMat, GhostMat, SpillMat, StripeMat;
        public double Raised = -1, Sunk = -1;
        public bool Closed, Warned;
        public (int, int)[] Posts = [];
        public FeatureLookDef Look = DefaultLook;
    }

    private sealed class PostView
    {
        public required Node3D Root;
        public required StandardMaterial3D Lamp;
        public int State; // this frame: 0 open, 1 closed, 2 warning (the strongest of the doors it holds)
    }

    private readonly Dictionary<(float, float, float, float), DoorView> _doors = [];
    private readonly Dictionary<(int, int), PostView> _posts = [];
    private readonly HashSet<(float, float, float, float)> _doorSeen = [];
    private Shader? _fieldShader;
    private StandardMaterial3D? _postSteel, _postCap;
    private (int, string?) _doorWave = (-1, null);

    private static (float, float, float, float) DoorKey(float minX, float minY, float maxX, float maxY) => (minX, minY, maxX, maxY);

    private readonly Dictionary<(float, float, float, float), int> _doorKinds = [];

    private void RenderWallSegments(World w)
    {
        // A new wave (or none): forget the old wave's rails and posts.
        (int, string?) wave = (w.PriceWave, w.Wave?.Id);
        if (wave != _doorWave)
        {
            foreach (DoorView v in _doors.Values) FreeDoor(v);
            _doors.Clear();
            foreach (PostView p in _posts.Values) p.Root.QueueFree();
            _posts.Clear();
            _doorWave = wave;
        }
        if (w.Wave == null) return;

        _doorSeen.Clear();
        _doorKinds.Clear();
        var warned = new HashSet<(float, float, float, float)>();
        foreach (ArenaFeature f in w.Features)
        {
            if (FeatureRenderer(f.Kind) != FeatureRenderers.WallSegment) continue;
            var key = DoorKey(f.MinX, f.MinY, f.MaxX, f.MaxY);
            _doorKinds[key] = f.Kind;
            if (f.Solid) _doorSeen.Add(key);
            if (f.Warned) warned.Add(key);
        }
        foreach (var k in _doorSeen) Door(k, w, FeatureLook(_doorKinds[k]));
        foreach (var k in warned) Door(k, w, FeatureLook(_doorKinds[k]));

        bool reduce = A11y.FlashReduction;
        foreach (PostView p in _posts.Values) p.State = 0;
        foreach ((var k, DoorView v) in _doors)
        {
            bool closed = _doorSeen.Contains(k), warn = warned.Contains(k);
            if (closed && !v.Closed) { v.Raised = _time; v.Sunk = -1; }
            if (!closed && v.Closed) v.Sunk = _time;
            v.Closed = closed;
            v.Warned = warn;
            int postState = warn ? 2 : closed ? 1 : 0;
            foreach (var pk in v.Posts)
                if (_posts.TryGetValue(pk, out PostView? pv)) pv.State = Math.Max(pv.State, postState);
            float lenX = k.Item3 - k.Item1, lenY = k.Item4 - k.Item2;
            var mid = new Vector3((k.Item1 + k.Item3) * 0.5f, 0f, -(k.Item2 + k.Item4) * 0.5f);

            // Fence: rises over 6 frames with a white flash, sinks over 8 frames when it drops.
            float h = 0f, flash = 0f;
            if (closed)
            {
                float t = (float)(_time - v.Raised) / DoorRise;
                h = 1f - MathF.Pow(1f - Math.Clamp(t, 0f, 1f), 3f);
                flash = A11y.Flash("door-rise", 0.03f, 1f, 0f) * Math.Clamp(1f - (float)(_time - v.Raised) / (12f / 60f), 0f, 1f);
            }
            else if (v.Sunk >= 0)
            {
                float t = (float)(_time - v.Sunk) / DoorSink;
                h = 1f - Math.Clamp(t, 0f, 1f);
                if (t >= 1f) v.Sunk = -1;
            }
            v.Field!.Visible = v.Spill!.Visible = h > 0.01f;
            v.SpillMat!.SetShaderParameter("fade", 1f - h);
            if (v.Field.Visible)
            {
                float fh = v.Look.Height * h;
                v.Field.Transform = new Transform3D(Basis.Identity.Scaled(new Vector3(lenX, fh, lenY)), mid + new Vector3(0f, fh * 0.5f, 0f));
                v.FieldMat!.SetShaderParameter("flash", flash);
                v.FieldMat.SetShaderParameter("dropping", closed && warn);
                v.FieldMat.SetShaderParameter("fade", closed ? 0f : 1f - h);
                v.FieldMat.SetShaderParameter("reduce_flash", reduce);
                if (closed && warn) A11y.Flash("door-drop", 0.03f, 0.55f, reduce ? 0f : (float)A11y.BlinkHz);
            }

            // Rise warning: stripes and push arrows on the floor, the fence's strands flickering (a warned door that isn't up yet).
            bool rising = warn && !closed;
            v.Stripes!.Visible = v.Ghost!.Visible = rising;
            if (rising)
            {
                v.GhostMat!.SetShaderParameter("reduce_flash", reduce);
                A11y.Flash("door-warning", 0.03f, 0.35f, reduce ? 0f : (float)A11y.BlinkHz);
            }

            // Rail lights: hot red under a closed door, blinking amber when one is about to change, dim red otherwise.
            Color lightCol = warn ? Amber : HostileColor;
            float on = closed && !warn ? 1f : warn ? (reduce || A11y.Blink(_time) ? 1f : 0.3f) : 0.35f;
            v.RailMat!.SetShaderParameter("light", lightCol);
            v.RailMat.SetShaderParameter("light_on", on);
        }

        // Post lamps: red while a door they hold is up, amber blinking while one is about to change, dark when open.
        bool blinkOn = reduce || A11y.Blink(_time);
        foreach (PostView p in _posts.Values)
        {
            Color c = p.State switch
            {
                2 => blinkOn ? Amber : Amber.Darkened(0.7f),
                1 => HostileColor.Lerp(Colors.White, 0.15f),
                _ => new Color(0.16f, 0.17f, 0.2f),
            };
            p.Lamp.AlbedoColor = c;
        }
        if (_posts.Count > 0) A11y.Flash("door-post-lamps", 0.005f, 0.6f, reduce ? 0f : (float)A11y.BlinkHz);
    }

    private static readonly Color Amber = new(1f, 0.78f, 0.15f);

    private void Door((float, float, float, float) k, World w, FeatureLookDef look)
    {
        if (_doors.ContainsKey(k)) return;
        _fieldShader ??= GD.Load<Shader>("res://shaders/force_field.gdshader");
        float lenX = k.Item3 - k.Item1, lenY = k.Item4 - k.Item2;
        bool alongX = lenX >= lenY;
        var mid = new Vector3((k.Item1 + k.Item3) * 0.5f, 0f, -(k.Item2 + k.Item4) * 0.5f);
        ShaderMaterial Mat(int mode, int priority)
        {
            var m = new ShaderMaterial { Shader = _fieldShader, RenderPriority = priority };
            m.SetShaderParameter("mode", mode);
            m.SetShaderParameter("along_x", alongX);
            m.SetShaderParameter("hostile", HostileColor);
            return m;
        }
        var v = new DoorView { RailMat = Mat(2, 0), FieldMat = Mat(0, 12), GhostMat = Mat(1, 12), SpillMat = Mat(3, 1), Look = look };
        const float spill = 1.1f;
        v.SpillMat.SetShaderParameter("half_size", new Vector2(lenX * 0.5f, lenY * 0.5f));
        v.SpillMat.SetShaderParameter("spill", spill);
        // Sideways only: segments of one line meet end to end, and spill past the ends would double up at the joints.
        v.Spill = FxMesh(new PlaneMesh { Size = new Vector2(lenX + (alongX ? 0f : 2f * spill), lenY + (alongX ? 2f * spill : 0f)) }, v.SpillMat);
        v.Spill.Position = mid + new Vector3(0f, 0.015f, 0f);
        v.Spill.Visible = false;
        // The rail: 0.05 u tall and a little wider than the door, so it peeks out from under the fence.
        const float railH = 0.05f, pad = 0.12f;
        v.Rail = FxMesh(new BoxMesh { Size = Vector3.One }, v.RailMat);
        v.Rail.Transform = new Transform3D(Basis.Identity.Scaled(new Vector3(lenX + (alongX ? 0f : pad), railH, lenY + (alongX ? pad : 0f))), mid + new Vector3(0f, railH * 0.5f, 0f));
        v.Field = FxMesh(new BoxMesh { Size = Vector3.One }, v.FieldMat);
        v.Field.Visible = false;
        v.Ghost = FxMesh(new BoxMesh { Size = Vector3.One }, v.GhostMat);
        v.Ghost.Transform = new Transform3D(Basis.Identity.Scaled(new Vector3(lenX, look.Height, lenY)), mid + new Vector3(0f, look.Height * 0.5f, 0f));
        v.Ghost.Visible = false;
        // Rise warning on the floor: hazard stripes on the rail, push arrows 1 u out on both sides.
        const float arrows = 1.0f;
        float halfAcross = (alongX ? lenY : lenX) * 0.5f;
        v.Stripes = AddGroundEffect((k.Item1 + k.Item3) * 0.5f, (k.Item2 + k.Item4) * 0.5f,
            lenX * 0.5f + (alongX ? 0f : arrows), lenY * 0.5f + (alongX ? arrows : 0f), true, Colors.White, rectangle: true);
        v.StripeMat = (ShaderMaterial)v.Stripes.MaterialOverride;
        v.StripeMat.SetShaderParameter("style", 2);
        v.StripeMat.SetShaderParameter("core_half", halfAcross + 0.12f);
        v.Stripes.Position += new Vector3(0f, 0.03f, 0f); // over the rail's top
        v.Stripes.Visible = false;
        _root.AddChild(v.Spill);
        _root.AddChild(v.Rail);
        _root.AddChild(v.Field);
        _root.AddChild(v.Ghost);

        // Posts at both ends of the segment (shared at joints) and evenly between, at most PostSpacing apart; none inside
        // a body (the core stands where the lines meet).
        Vector2 from = alongX ? new Vector2(k.Item1, (k.Item2 + k.Item4) * 0.5f) : new Vector2((k.Item1 + k.Item3) * 0.5f, k.Item2);
        Vector2 to = alongX ? new Vector2(k.Item3, (k.Item2 + k.Item4) * 0.5f) : new Vector2((k.Item1 + k.Item3) * 0.5f, k.Item4);
        int gaps = Math.Max(1, (int)MathF.Ceiling(from.DistanceTo(to) / look.PostSpacing));
        var keys = new List<(int, int)>();
        for (int i = 0; i <= gaps; i++)
        {
            Vector2 e = from.Lerp(to, i / (float)gaps);
            var pk = ((int)MathF.Round(e.X * 4f), (int)MathF.Round(e.Y * 4f));
            if (!_posts.ContainsKey(pk))
            {
                bool inside = false;
                foreach (EnemyState en in w.Enemies)
                {
                    float r = _content.EnemyList[en.Def].Stats.Radius + look.PostWidth;
                    if ((new Vector2(en.X, en.Y) - e).LengthSquared() < r * r) { inside = true; break; }
                }
                if (inside) continue;
                _posts[pk] = Post(e, look);
            }
            keys.Add(pk);
        }
        v.Posts = [.. keys];
        _doors[k] = v;
    }

    /// <summary>One emitter post: a dark steel column on a foot, a lit lamp band near the top and a lit lamp on its top face
    /// (what the steep camera sees), casting a shadow.</summary>
    private PostView Post(Vector2 at, FeatureLookDef look)
    {
        float postWidth = look.PostWidth, postHeight = look.PostHeight;
        _postSteel ??= new StandardMaterial3D { AlbedoColor = new Color(0.22f, 0.23f, 0.27f), DiffuseMode = BaseMaterial3D.DiffuseModeEnum.Toon, Roughness = 0.6f };
        _postCap ??= new StandardMaterial3D { AlbedoColor = new Color(0.36f, 0.38f, 0.43f), DiffuseMode = BaseMaterial3D.DiffuseModeEnum.Toon };
        var root = new Node3D { Position = new Vector3(at.X, 0f, -at.Y) };
        var column = new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(postWidth, postHeight, postWidth) }, MaterialOverride = _postSteel, Position = new Vector3(0f, postHeight * 0.5f, 0f) };
        var foot = new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(postWidth + 0.16f, 0.12f, postWidth + 0.16f) }, MaterialOverride = _postCap, Position = new Vector3(0f, 0.06f, 0f) };
        var lampMat = new StandardMaterial3D { AlbedoColor = HostileColor, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, DisableFog = true };
        var lamp = new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(postWidth + 0.04f, 0.22f, postWidth + 0.04f) }, MaterialOverride = lampMat, Position = new Vector3(0f, postHeight - 0.32f, 0f), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
        var cap = new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(postWidth + 0.08f, 0.1f, postWidth + 0.08f) }, MaterialOverride = _postCap, Position = new Vector3(0f, postHeight + 0.05f, 0f) };
        var top = new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(postWidth - 0.2f, 0.06f, postWidth - 0.2f) }, MaterialOverride = lampMat, Position = new Vector3(0f, postHeight + 0.13f, 0f), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
        root.AddChild(foot);
        root.AddChild(column);
        root.AddChild(lamp);
        root.AddChild(cap);
        root.AddChild(top);
        _root.AddChild(root);
        return new PostView { Root = root, Lamp = lampMat };
    }

    private static void FreeDoor(DoorView v)
    {
        v.Rail?.QueueFree();
        v.Field?.QueueFree();
        v.Ghost?.QueueFree();
        v.Spill?.QueueFree();
        v.Stripes?.QueueFree();
    }
}
