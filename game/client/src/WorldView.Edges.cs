using System;
using System.Collections.Generic;
using Evolve.Core.Content;
using Evolve.Core.Simulation;
using Evolve.Ui;
using Godot;

namespace Evolve.Client;

/// <summary>
/// The Long Lift's two deck hazards (long-lift.md "Hazards"). An enemy pushed over an open edge tips over the rail and drops into
/// the shaft, turning as it goes (<c>cue/pushed-over</c>). <c>renderer/girder</c>: under the warning's stripes a beam's shadow
/// gathers, then the beam slams along the strip and is gone again. Presentation only.
/// </summary>
public sealed partial class WorldView
{
    private const float FallSeconds = 0.85f, FallDepth = 15f, FallOut = 0.95f;
    private const int BeamIn = 7, BeamOut = 14;

    private sealed class Faller
    {
        public required MeshInstance3D Node;
        public required Transform3D Fix;
        public Vector3 From, Out;
        public float Scale, Spin;
        public double Born;
    }

    private readonly List<Faller> _fallers = [];

    private void AddFaller(World w, in SimEvent e)
    {
        int def = (int)e.Amount;
        if (Cinematic || def < 0 || def >= _enemyModel.Length || _enemyModel[def] is not Mesh mesh) return;
        ArenaLayout a = w.Arena;
        // From where it stood at the rail, outward: the nearest side, whatever way the push went.
        float x = Math.Clamp(e.X, -a.HalfWidth, a.HalfWidth), y = Math.Clamp(e.Y, -a.HalfDepth, a.HalfDepth);
        bool ends = a.HalfWidth - MathF.Abs(x) < a.HalfDepth - MathF.Abs(y);
        var node = new MeshInstance3D { Mesh = mesh, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
        _root.AddChild(node);
        PresentationEntry? entry = Presentation.Entry(_content.EnemyList[def].Id);
        _fallers.Add(new Faller
        {
            Node = node, Fix = new Transform3D(entry?.Fix() ?? Basis.Identity, Vector3.Zero), From = new Vector3(x, 0.4f, -y),
            Out = ends ? new Vector3(MathF.CopySign(1f, x), 0f, 0f) : new Vector3(0f, 0f, -MathF.CopySign(1f, y)),
            Scale = _enemyScale[def], Spin = (e.EntityId % 7 - 3) * 0.5f, Born = _time,
        });
    }

    private void RenderFallers()
    {
        for (int i = _fallers.Count - 1; i >= 0; i--)
        {
            Faller f = _fallers[i];
            float t = (float)(_time - f.Born) / FallSeconds;
            if (t >= 1f) { f.Node.QueueFree(); _fallers.RemoveAt(i); continue; }
            // Up over the rail first, then down and away: smaller, so the drop shows from straight above.
            float over = Math.Min(1f, t * 4f), down = Math.Max(0f, t - 0.18f) / 0.82f;
            Vector3 at = f.From + f.Out * (FallOut * over) + Vector3.Up * (0.9f * MathF.Sin(over * MathF.PI) - FallDepth * down * down);
            Vector3 axis = f.Out.Cross(Vector3.Up);
            Basis turn = new Basis(axis, -t * 5.5f) * new Basis(Vector3.Up, f.Spin * (1f + t * 2f));
            f.Node.Transform = new Transform3D(turn * Basis.FromScale(Vector3.One * f.Scale * (1f - 0.65f * down)), at) * f.Fix;
        }
    }

    // ---------------------------------------------------------------- renderer/girder

    private sealed class GirderView
    {
        public required Node3D Beam;
        public required MeshInstance3D Shadow;
        public required StandardMaterial3D ShadowMat;
        public float Length;
        public bool Across; // a crane's load: east to west
        public int HitTick = -1;
        public ArenaFeature Last;
        public bool Struck;
    }

    private readonly Dictionary<(int Kind, float X, float Y), GirderView> _girders = [];

    private void RenderGirders(World w)
    {
        foreach (ArenaFeature f in w.Features)
        {
            if (FeatureRenderer(f.Kind) != FeatureRenderers.Girder || f.State == FeatureState.Off) continue;
            var key = (f.Kind, f.MinX, f.MinY);
            if (!_girders.TryGetValue(key, out GirderView? v)) v = _girders[key] = MakeGirder(f);
            if (f.State == FeatureState.Rising) (v.HitTick, v.Struck) = (f.WarnUntil, false);
            v.Last = f;
        }
        foreach (var key in new List<(int, float, float)>(_girders.Keys))
        {
            GirderView v = _girders[key];
            int left = v.HitTick - w.Tick;
            float warning = Math.Max(1, w.FeatureKind(v.Last).WarningFrames);
            if (left < -BeamOut || w.InBreak)
            {
                v.Beam.QueueFree();
                v.Shadow.QueueFree();
                _girders.Remove(key);
                continue;
            }
            // The shadow narrows and darkens as the beam comes; the beam itself is only there for a blink.
            float near = Math.Clamp(1f - left / warning, 0f, 1f);
            v.Shadow.Visible = left > 0;
            v.Shadow.Scale = v.Across ? new Vector3(1f, 1f, 1.35f - 0.35f * near) : new Vector3(1.35f - 0.35f * near, 1f, 1f);
            v.ShadowMat.AlbedoColor = new Color(0.02f, 0.02f, 0.03f, 0.05f + 0.4f * near * near);
            v.Beam.Visible = left <= BeamIn;
            float along = left > 0 ? left / (float)BeamIn : left < -5 ? (left + 5) / (float)(BeamOut - 5) : 0f; // 1 = still north of the deck, 0 = on the strip, -1 = gone south
            float gone = along * (v.Length + 8f), up = 0.55f + MathF.Abs(along) * 1.5f;
            v.Beam.Position = v.Across ? new Vector3(v.Last.CenterX - gone, up, -v.Last.CenterY) : new Vector3(v.Last.CenterX, up, -v.Last.CenterY - gone);
            if (left <= 0 && !v.Struck)
            {
                v.Struck = true;
                Feedback.Shake.Add(0.35f, playerCaused: false);
            }
        }
    }

    private GirderView MakeGirder(in ArenaFeature f)
    {
        bool across = f.MaxX - f.MinX > f.MaxY - f.MinY;
        float wide = MathF.Min(f.MaxX - f.MinX, f.MaxY - f.MinY), full = MathF.Max(f.MaxX - f.MinX, f.MaxY - f.MinY), length = full + 2f;
        var beam = new Node3D { RotationDegrees = new Vector3(0f, across ? 90f : 0f, 0f) };
        StandardMaterial3D steel = Metal("#A2A6A1", outline: true), dark = Metal("#5B5F62"), rust = Metal("#7A4A32");
        void Box(Vector3 size, Vector3 at, Material m) => beam.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = size }, Position = at, MaterialOverride = m });
        Box(new Vector3(wide * 0.78f, 0.22f, length), new Vector3(0f, 0.55f, 0f), steel); // an I-beam: the top flange, the web, the lower flange
        Box(new Vector3(wide * 0.16f, 0.9f, length), Vector3.Zero, dark);
        Box(new Vector3(wide * 0.78f, 0.22f, length), new Vector3(0f, -0.45f, 0f), dark);
        for (float z = -length / 2f + 2f; z < length / 2f; z += 4f) Box(new Vector3(wide * 0.8f, 0.06f, 0.5f), new Vector3(0f, 0.68f, z), rust); // plates where it was riveted
        _root.AddChild(beam);
        var mat = new StandardMaterial3D { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, Transparency = BaseMaterial3D.TransparencyEnum.Alpha, RenderPriority = 5 };
        var shadow = new MeshInstance3D
        {
            Mesh = new PlaneMesh { Size = across ? new Vector2(full, wide * 0.8f) : new Vector2(wide * 0.8f, full) }, MaterialOverride = mat, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            Position = new Vector3(f.CenterX, 0.03f, -f.CenterY),
        };
        _root.AddChild(shadow);
        return new GirderView { Beam = beam, Shadow = shadow, ShadowMat = mat, Length = full, Across = across };
    }
}
