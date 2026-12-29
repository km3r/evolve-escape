using System;
using System.Collections.Generic;
using Evolve.Core.Simulation;
using Evolve.Ui;
using Godot;

namespace Evolve.Client;

/// <summary>
/// Swung weapons (playtest 2026-12-26, "sledge hammer have weird attack animations"): a cone weapon whose look says
/// <c>"cone": "swing"</c> is swung, not fired. It waits cocked to one side, sweeps across its cone on the hit with the arm
/// and the hips behind it, and stays on the far side, so the next swing comes back the other way and nothing has to reset.
/// The sim's hit is instant; the sweep starts on that tick and is over in about a sixth of a second. Presentation only.
/// </summary>
public sealed partial class WorldView
{
    private const float SwingSeconds = 0.17f, SwingSettle = 0.3f, SwingDraw = 0.2f;
    private readonly double[,] _swingAt = new double[SimConstants.MaxPlayers, MuzzleSlots];
    /// <summary>The side the weapon is cocked to: +1 = its owner's left, −1 = right (0 = not swung yet).</summary>
    private readonly float[,] _swingSide = new float[SimConstants.MaxPlayers, MuzzleSlots], _swingHalf = new float[SimConstants.MaxPlayers, MuzzleSlots];
    private readonly Dictionary<int, Mesh> _swingArcs = [];

    /// <summary>A swung weapon this frame: turned from the aim (radians, + = left), raised, its head trailing the arm, and stretched by speed.</summary>
    private readonly record struct SwingPose(float Yaw, float Pitch, float Wrist, float Stretch, bool Moving);

    private bool IsSwung(int weapon) => weapon >= 0 && _look[weapon].Cone is "swing" or "whip";

    private SwingPose SwingFor(World w, int p, int i)
    {
        if (i >= MuzzleSlots) return default;
        WeaponSlot slot = w.WeaponAt(p, i);
        if (_swingSide[p, i] == 0f) (_swingSide[p, i], _swingAt[p, i]) = (-1f, double.NegativeInfinity);
        float side = _swingSide[p, i], t = (float)(_time - _swingAt[p, i]);
        float wide = MathF.Max(_swingHalf[p, i], Mathf.DegToRad(w.Aim(p) == AimState.Fallback ? 28f : 50f)) + Mathf.DegToRad(16f);
        const float raised = 0.55f, low = -0.3f;
        if (t < SwingSeconds)
        {
            // Fast out of the shoulder, slowing as it lands; it dips to hip height through the middle. `side` is where it ends up.
            float u = 1f - MathF.Pow(1f - t / SwingSeconds, 2.2f), dip = MathF.Sin(u * MathF.PI);
            return new(Mathf.Lerp(-side * wide, side * wide, u), Mathf.Lerp(raised * (1f - u), low, dip), Mathf.DegToRad(38f) * side * (2f * u - 1f), 1f + 0.5f * dip, true);
        }
        // Follow-through: it carries on a little, then comes up; just before it's ready again it is drawn further back.
        float up = Mathf.SmoothStep(0f, 1f, (t - SwingSeconds) / SwingSettle), draw = 1f - Math.Clamp(slot.Cooldown / (SwingDraw * SimConstants.TickRate), 0f, 1f);
        float over = MathF.Sin(Math.Clamp((t - SwingSeconds) / SwingSettle, 0f, 1f) * MathF.PI) * 0.18f;
        return new(side * (wide * (0.92f + 0.12f * draw) + over), Mathf.Lerp(0f, raised, up) + 0.2f * draw * up, Mathf.DegToRad(38f) * side, 1f, t < SwingSeconds + SwingSettle);
    }

    /// <summary>How far the hips follow the swing (radians), for the body's facing.</summary>
    private float SwingTwist(World w, int p)
    {
        for (int i = 0; i < Math.Min(w.WeaponCount(p), MuzzleSlots); i++)
            if (IsSwung(w.WeaponAt(p, i).Weapon) && _swingSide[p, i] != 0f && SwingFor(w, p, i) is { Moving: true } s) return s.Yaw * 0.28f * (1f - Math.Clamp((float)(_time - _swingAt[p, i] - SwingSeconds) / SwingSettle, 0f, 1f));
        return 0f;
    }

    private int HeldSlot(World w, int p, int k)
    {
        for (int i = 0, n = 0; i < w.WeaponCount(p); i++)
            if (_weaponHeld[w.WeaponAt(p, i).Weapon] && n++ == k) return i;
        return -1;
    }

    /// <summary>A swing lands: turn the weapon loose, sweep the air it moves over its true reach, and kick up dust along the far edge.</summary>
    private void StartSwing(int p, int slot, in SimEvent e, Color tint, bool byHand)
    {
        var d = new Vector3(e.DX - e.X, 0f, -(e.DY - e.Y));
        float reach = d.Length();
        if (reach < 0.05f) return;
        d /= reach;
        float side = _swingSide[p, slot] == 0f ? -1f : _swingSide[p, slot];
        (_swingSide[p, slot], _swingAt[p, slot], _swingHalf[p, slot]) = (-side, _time, e.Amount);
        float end = -side; // +1 = sweeps toward its owner's left
        var mat = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/swing.gdshader"), RenderPriority = 2 };
        Color air = new Color(0.86f, 0.89f, 0.96f).Lerp(tint, 0.35f);
        mat.SetShaderParameter("tint", air);
        mat.SetShaderParameter("seed", PuffRand(0f, 50f));
        var arc = FxMesh(SwingArc(Math.Clamp((int)MathF.Round(Mathf.RadToDeg(e.Amount)), 4, 85)), mat);
        // The arc mesh sweeps left to right (−x to +x, −z forward); mirrored when the swing goes the other way.
        Basis facing = Basis.LookingAt(d, Vector3.Up);
        arc.Transform = new Transform3D(new Basis(facing.X * (end > 0f ? -reach : reach), Vector3.Up, facing.Z * reach), new Vector3(e.X, 0.5f, -e.Y));
        float gain = (byHand ? 1.1f : 0.6f) * (A11y.FlashReduction ? 0.6f : 1f);
        AddFx(arc, 0.34, (_, t) =>
        {
            float s = t * 0.34f / SwingSeconds, u = s < 1f ? 1f - MathF.Pow(1f - s, 2.2f) : 1f;
            mat.SetShaderParameter("head", u * 1.02f + MathF.Max(0f, s - 1f) * 0.25f);
            mat.SetShaderParameter("gain", gain * (s < 1f ? 1f : MathF.Max(0f, 1f - (s - 1f))));
        });
        int n = byHand ? 11 : 4;
        for (int k = 0; k < n; k++)
        {
            float u = (k + PuffRand(0.1f, 0.9f)) / n, turn = Mathf.Lerp(-end, end, u) * e.Amount * 0.92f;
            Vector3 dir = new Basis(Vector3.Up, turn) * d;
            AddPuff(new Puff { Kind = PuffKind.Dust, Start = new Vector3(e.X, 0.12f, -e.Y) + dir * reach * PuffRand(0.5f, 0.8f), Dir = dir, Dist = PuffRand(0.5f, 1.1f), Rise = PuffRand(0.05f, 0.25f), Born = _time + u * SwingSeconds * 0.8f, Life = PuffRand(0.4f, 0.65f), From = 0.25f, To = PuffRand(0.8f, 1.3f), Tint = new Color(0.62f, 0.64f, 0.68f).Lerp(tint, 0.25f), Alpha = 0.5f });
        }
    }

    /// <summary>A unit fan with its UVs along the swing and out from the hand, for a half-angle in whole degrees.</summary>
    private Mesh SwingArc(int degrees)
    {
        if (_swingArcs.TryGetValue(degrees, out Mesh? m)) return m;
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        float a = Mathf.DegToRad(degrees);
        const int segs = 20;
        const float inner = 0.16f;
        void V(int s, float v)
        {
            float t = -a + 2f * a * s / segs, r = inner + (1f - inner) * v;
            st.SetUV(new Vector2(s / (float)segs, v));
            st.AddVertex(new Vector3(MathF.Sin(t) * r, 0f, -MathF.Cos(t) * r));
        }
        for (int s = 0; s < segs; s++) { V(s, 0f); V(s, 1f); V(s + 1, 1f); V(s, 0f); V(s + 1, 1f); V(s + 1, 0f); }
        return _swingArcs[degrees] = st.Commit();
    }
}
