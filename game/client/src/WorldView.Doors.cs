using System;
using System.Collections.Generic;
using Evolve.Core.Encounters;
using Evolve.Core.Simulation;
using Godot;

namespace Evolve.Client;

/// <summary>
/// Lockdown AI doors as force fields with height (user 2026-11-17: "update the wall model, not obvious what is
/// happening"; was a flat red tint drawn by the HUD). Presentation only, from <see cref="World.Doors"/> and
/// <see cref="World.DoorWarnings"/>; the sim's rectangles are the true walls and the visuals sit exactly on them.
/// <list type="bullet">
/// <item>Rail: a dark floor track with lights, kept for the rest of the wave once a door has used it (where lines can rise).</item>
/// <item>Rise warning: amber chevrons on the floor and an amber ghost of the wall that is coming, pulsing.</item>
/// <item>Closed: a 1.2 u red force field (hot top edge, white base, ribs, scan bands) that slams up in 6 frames with a white
/// flash, and red light spilled on the floor both sides (so the line reads even end-on to the camera).</item>
/// <item>Drop warning: the field blinks (2.5 Hz) with bands running down; then it sinks into the rail in 8 frames.</item>
/// </list>
/// </summary>
public sealed partial class WorldView
{
    private const float DoorHeight = 1.2f;   // the playable-space wall height (style guide §2)
    private const float DoorRise = 6f / 60f;
    private const float DoorSink = 8f / 60f;

    private sealed class DoorView
    {
        public MeshInstance3D? Rail, Field, Ghost, Stripes, Spill;
        public ShaderMaterial? RailMat, FieldMat, GhostMat, SpillMat;
        public double Raised = -1, Sunk = -1;
        public bool Closed, Warned;
    }

    private readonly Dictionary<(float, float, float, float), DoorView> _doors = [];
    private readonly HashSet<(float, float, float, float)> _doorSeen = [];
    private Shader? _fieldShader;
    private (int, string?) _doorWave = (-1, null);

    private static (float, float, float, float) DoorKey(float minX, float minY, float maxX, float maxY) => (minX, minY, maxX, maxY);

    private void RenderDoors(World w)
    {
        // A new wave (or none): forget the old wave's rails.
        (int, string?) wave = (w.PriceWave, w.Wave?.Id);
        if (wave != _doorWave)
        {
            foreach (DoorView v in _doors.Values) FreeDoor(v);
            _doors.Clear();
            _doorWave = wave;
        }
        if (w.Wave == null) return;

        _doorSeen.Clear();
        foreach (Rect r in w.Doors) _doorSeen.Add(DoorKey(r.MinX, r.MinY, r.MaxX, r.MaxY));
        var warned = new HashSet<(float, float, float, float)>();
        foreach (ObjectiveArea a in w.DoorWarnings) warned.Add(DoorKey(a.MinX, a.MinY, a.MaxX, a.MaxY));
        foreach (var k in _doorSeen) Door(k);
        foreach (var k in warned) Door(k);

        bool reduce = A11y.FlashReduction;
        foreach ((var k, DoorView v) in _doors)
        {
            bool closed = _doorSeen.Contains(k), warn = warned.Contains(k);
            if (closed && !v.Closed) { v.Raised = _time; v.Sunk = -1; }
            if (!closed && v.Closed) v.Sunk = _time;
            v.Closed = closed;
            v.Warned = warn;
            float lenX = k.Item3 - k.Item1, lenY = k.Item4 - k.Item2;
            var mid = new Vector3((k.Item1 + k.Item3) * 0.5f, 0f, -(k.Item2 + k.Item4) * 0.5f);

            // Field: rises over 6 frames with a white flash, sinks over 8 frames when it drops.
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
                float fh = DoorHeight * h;
                v.Field.Transform = new Transform3D(Basis.Identity.Scaled(new Vector3(lenX, fh, lenY)), mid + new Vector3(0f, fh * 0.5f, 0f));
                v.FieldMat!.SetShaderParameter("flash", flash);
                v.FieldMat.SetShaderParameter("dropping", closed && warn);
                v.FieldMat.SetShaderParameter("fade", closed ? 0f : 1f - h);
                v.FieldMat.SetShaderParameter("reduce_flash", reduce);
                if (closed && warn) A11y.Flash("door-drop", 0.03f, 0.55f, reduce ? 0f : (float)A11y.BlinkHz);
            }

            // Rise warning: chevrons and the ghost (a warned door that isn't up yet).
            bool rising = warn && !closed;
            v.Stripes!.Visible = v.Ghost!.Visible = rising;
            if (rising)
            {
                v.GhostMat!.SetShaderParameter("reduce_flash", reduce);
                A11y.Flash("door-warning", 0.03f, 0.35f, reduce ? 0f : (float)A11y.BlinkHz);
            }

            // Rail lights: hot red under a closed door, blinking amber when one is about to change, dim red otherwise.
            Color lightCol = warn ? new Color(1f, 0.78f, 0.15f) : HostileColor;
            float on = closed && !warn ? 1f : warn ? (reduce || A11y.Blink(_time) ? 1f : 0.3f) : 0.35f;
            v.RailMat!.SetShaderParameter("light", lightCol);
            v.RailMat.SetShaderParameter("light_on", on);
        }
    }

    private void Door((float, float, float, float) k)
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
        var v = new DoorView { RailMat = Mat(2, 0), FieldMat = Mat(0, 12), GhostMat = Mat(1, 12), SpillMat = Mat(3, 1) };
        const float spill = 1.1f;
        v.SpillMat.SetShaderParameter("half_size", new Vector2(lenX * 0.5f, lenY * 0.5f));
        v.SpillMat.SetShaderParameter("spill", spill);
        // Sideways only: segments of one line meet end to end, and spill past the ends would double up at the joints.
        v.Spill = FxMesh(new PlaneMesh { Size = new Vector2(lenX + (alongX ? 0f : 2f * spill), lenY + (alongX ? 2f * spill : 0f)) }, v.SpillMat);
        v.Spill.Position = mid + new Vector3(0f, 0.015f, 0f);
        v.Spill.Visible = false;
        // The rail: 0.05 u tall and a little wider than the door, so it peeks out from under the field.
        const float railH = 0.05f, pad = 0.12f;
        v.Rail = FxMesh(new BoxMesh { Size = Vector3.One }, v.RailMat);
        v.Rail.Transform = new Transform3D(Basis.Identity.Scaled(new Vector3(lenX + (alongX ? 0f : pad), railH, lenY + (alongX ? pad : 0f))), mid + new Vector3(0f, railH * 0.5f, 0f));
        v.Field = FxMesh(new BoxMesh { Size = Vector3.One }, v.FieldMat);
        v.Field.Visible = false;
        v.Ghost = FxMesh(new BoxMesh { Size = Vector3.One }, v.GhostMat);
        v.Ghost.Transform = new Transform3D(Basis.Identity.Scaled(new Vector3(lenX, DoorHeight, lenY)), mid + new Vector3(0f, DoorHeight * 0.5f, 0f));
        v.Ghost.Visible = false;
        v.Stripes = AddGroundEffect((k.Item1 + k.Item3) * 0.5f, (k.Item2 + k.Item4) * 0.5f, lenX * 0.5f + 0.15f, lenY * 0.5f + 0.15f, true, Colors.White, rectangle: true);
        ((ShaderMaterial)v.Stripes.MaterialOverride).SetShaderParameter("style", 2);
        v.Stripes.Position += new Vector3(0f, 0.03f, 0f); // over the rail's top
        v.Stripes.Visible = false;
        _root.AddChild(v.Spill);
        _root.AddChild(v.Rail);
        _root.AddChild(v.Field);
        _root.AddChild(v.Ghost);
        _doors[k] = v;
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
