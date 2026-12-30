using System;
using System.Collections.Generic;
using Evolve.Core.Simulation;
using Godot;

namespace Evolve.Client;

/// <summary>
/// Harpoons, planted guns and thrown bodies (Q-210, batch 2). The streak look <c>"harpoon"</c> is a spear that flies out on
/// a chain and is reeled back in; the deployable renderer <c>turret</c> draws a planted weapon as its own model; and
/// <see cref="Slide"/> turns a push or a pull, which the sim does in one step, into a short slide. Presentation only.
/// </summary>
public sealed partial class WorldView
{
    private const float HarpoonOut = 0.07f, HarpoonSeconds = 0.3f, SlideSeconds = 0.16f;

    private void ThrowHarpoon(in SimEvent e, Color core, float size, Vector3? muzzle)
    {
        Vector3 from = muzzle ?? new Vector3(e.X, 0.6f, -e.Y), to = new(e.DX, 0.6f, -e.DY), along = to - from;
        float len = along.Length();
        if (len < 0.05f) return;
        Vector3 fwd = along / len, side = Vector3.Up.Cross(fwd).Normalized();
        var mesh = new ImmediateMesh();
        StandardMaterial3D mat = StreakMaterial(Colors.White);
        Color steel = new(0.74f, 0.8f, 0.88f), dark = new(0.3f, 0.34f, 0.4f), tip = core.Lerp(Colors.White, 0.35f);
        AddFx(FxMesh(mesh, mat), HarpoonSeconds, (_, t) =>
        {
            float s = t * HarpoonSeconds, reach = s < HarpoonOut ? s / HarpoonOut : 1f - Mathf.SmoothStep(HarpoonOut + 0.02f, HarpoonSeconds, s);
            Vector3 head = from + fwd * (len * MathF.Max(0.02f, reach));
            mesh.ClearSurfaces();
            mesh.SurfaceBegin(Mesh.PrimitiveType.Triangles);
            // The chain: links, every other one turned on its side.
            float run = len * reach;
            const float link = 0.2f;
            for (int k = 0; k * link < run; k++)
            {
                Vector3 a = head - fwd * (k * link), b = head - fwd * MathF.Min(run, (k + 0.8f) * link);
                Quad(mesh, a, b, side * ((k % 2 == 0 ? 0.075f : 0.035f) * size), k % 2 == 0 ? steel : dark);
            }
            // The head: a barbed point in the weapon's colour.
            Vector3 up = Vector3.Up * 0.03f;
            void Tri(Vector3 a, Vector3 b, Vector3 c, Color col) { foreach (Vector3 v in (ReadOnlySpan<Vector3>)[a, b, c]) { mesh.SurfaceSetColor(col); mesh.SurfaceAddVertex(v + up); } }
            Vector3 point = head + fwd * 0.42f * size, wing = side * 0.2f * size, back = head - fwd * 0.1f * size;
            Tri(point, back + wing, head, tip);
            Tri(point, head, back - wing, tip);
            mesh.SurfaceEnd();
        });
    }

    private static void Quad(ImmediateMesh m, Vector3 a, Vector3 b, Vector3 half, Color c)
    {
        foreach (Vector3 v in (ReadOnlySpan<Vector3>)[a - half, a + half, b + half, a - half, b + half, b - half])
        {
            m.SurfaceSetColor(c);
            m.SurfaceAddVertex(v);
        }
    }

    // ---- Planted guns ---------------------------------------------------------------------------------------------

    private readonly Dictionary<int, float> _turretYaw = [];

    /// <summary>A planted weapon: its own model on the floor, up out of the ground while it sets up, turned to what it shoots, on a disc in its owner's colour.</summary>
    private void PlaceTurret(World w, MeshInstance3D node, in DeployableState d, float a)
    {
        node.Visible = w.IsActive(d.Owner) && !w.IsOut(d.Owner);
        Mesh? model = _weaponModel[d.Weapon];
        node.Mesh = model ?? _droneBox;
        node.MaterialOverride = model == null ? DroneMaterial(d.Owner) : null;
        Basis fix = model != null ? Presentation.Entry(_content.WeaponList[d.Weapon].Id)!.Fix() : Basis.Identity;
        float want = d.FromX * d.FromX + d.FromY * d.FromY > 1e-6f ? MathF.Atan2(d.FromX, -d.FromY) : 0f;
        float yaw = _turretYaw.TryGetValue(d.CopyKey, out float had) ? had + Mathf.Wrap(want - had, -MathF.PI, MathF.PI) * Math.Min(1f, 16f * (float)_animDt) : want;
        _turretYaw[d.CopyKey] = yaw;
        float up = d.Duration <= 0 ? 1f : 1f - Math.Clamp((d.ArmTicks - a) / d.Duration, 0f, 1f);
        up = 1f - MathF.Pow(1f - up, 3f);
        var dir = new Vector3(MathF.Sin(yaw), 0f, MathF.Cos(yaw));
        node.Transform = new Transform3D(Basis.LookingAt(dir, Vector3.Up) * fix * Basis.FromScale(Vector3.One * (1.9f * MathF.Max(0.05f, up))), new Vector3(d.X, 0.02f, -d.Y));
        if (node.GetChildCount() == 0)
            node.AddChild(new MeshInstance3D
            {
                Mesh = new TorusMesh { InnerRadius = 0.19f, OuterRadius = 0.22f, Rings = 28, RingSegments = 3 },
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            });
        ((MeshInstance3D)node.GetChild(0)).MaterialOverride = DroneMaterial(d.Owner);
    }

    // ---- Pushes and pulls -----------------------------------------------------------------------------------------

    private readonly Dictionary<int, (int Tick, float DX, float DY, double At)> _slides = [];

    /// <summary>
    /// An enemy the sim moved a long way in one step (Sledge, Riot Shield, harpoons) slides there over <see cref="SlideSeconds"/>:
    /// it is drawn behind its true spot by what's left of the way.
    /// </summary>
    private void Slide(World w, in EnemyState e, ref float x, ref float y)
    {
        float dx = e.X - e.PrevX, dy = e.Y - e.PrevY, d2 = dx * dx + dy * dy;
        if (d2 > 0.3f * 0.3f && d2 < 9f * 9f && !e.Under && (!_slides.TryGetValue(e.Id, out var had) || had.Tick != w.Tick))
            _slides[e.Id] = (w.Tick, dx, dy, _time);
        if (_slides.Count == 0 || !_slides.TryGetValue(e.Id, out var s)) return;
        float t = (float)(_time - s.At) / SlideSeconds;
        if (t >= 1f || t < 0f) { _slides.Remove(e.Id); return; }
        if (s.Tick == w.Tick) (x, y) = (e.X, e.Y); // the step itself: the slide replaces the usual one-frame move
        float left = (1f - t) * (1f - t);
        x -= s.DX * left;
        y -= s.DY * left;
    }
}
