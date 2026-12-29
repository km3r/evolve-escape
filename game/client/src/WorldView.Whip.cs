using System;
using Evolve.Core.Simulation;
using Evolve.Ui;
using Godot;

namespace Evolve.Client;

/// <summary>
/// Whips (Q-210, Eel Lash): a cone weapon whose look says <c>"cone": "whip"</c>. The handle is swung like a hammer
/// (WorldView.Swing.cs), and a lash rolls out of it across the cone: the base leads, the tip trails behind and then
/// overtakes it with a crack at the far side. Reach and angle are the attack's own. Presentation only.
/// </summary>
public sealed partial class WorldView
{
    private const double WhipSeconds = 0.36;
    private const int WhipSegs = 22;

    private void StartWhip(int p, int slot, in SimEvent e, Color core, bool byHand)
    {
        var d = new Vector3(e.DX - e.X, 0f, -(e.DY - e.Y));
        float reach = d.Length(), half = e.Amount;
        if (reach < 0.05f) return;
        d /= reach;
        float side = _swingSide[p, slot] == 0f ? -1f : _swingSide[p, slot], end = -side;
        (_swingSide[p, slot], _swingAt[p, slot], _swingHalf[p, slot]) = (end, _time, half);
        var body = new Vector3(e.X, 0f, -e.Y);
        var mesh = new ImmediateMesh();
        StandardMaterial3D mat = StreakMaterial(Colors.White);
        mat.BlendMode = BaseMaterial3D.BlendModeEnum.Add;
        float strength = (byHand ? 1f : 0.55f) * (A11y.FlashReduction ? 0.6f : 1f), wide = byHand ? 1f : 0.6f;
        var line = new Vector3[WhipSegs + 1];
        var kink = new float[WhipSegs + 1];
        for (int k = 0; k <= WhipSegs; k++) kink[k] = PuffRand(-1f, 1f);
        Color hot = core.Lerp(Colors.White, 0.75f);
        bool cracked = false;
        AddFx(FxMesh(mesh, mat), WhipSeconds, (_, t) =>
        {
            float s = t * (float)WhipSeconds / SwingSeconds, fade = Math.Clamp(1.9f - s, 0f, 1f);
            // It rides along with its owner, out of the hand that swings it.
            Vector3 root = p < _players.Length && _players[p] != null ? _players[p].Position with { Y = 0f } : body;
            Vector3 hand = _mzValid[p, slot] ? _mzWorld[p, slot] : root + d * 0.4f + new Vector3(0f, 0.7f, 0f);
            float extend = Mathf.SmoothStep(0f, 0.55f, s) * 0.55f + 0.45f;
            for (int k = 0; k <= WhipSegs; k++)
            {
                float v = k / (float)WhipSegs, u = Math.Clamp(s * 1.45f - v * v * 0.45f, 0f, 1f);
                u = 1f - MathF.Pow(1f - u, 2f);
                Vector3 dir = new Basis(Vector3.Up, end * half * (2f * u - 1f)) * d;
                Vector3 far = root + dir * (reach * extend * v) + new Vector3(0f, 0.55f + 0.25f * MathF.Sin(v * MathF.PI) * (1f - s * 0.4f), 0f);
                line[k] = hand.Lerp(far, Mathf.SmoothStep(0f, 0.3f, v)) + Vector3.Up.Cross(dir) * (kink[k] * 0.07f * v);
            }
            mesh.ClearSurfaces();
            mesh.SurfaceBegin(Mesh.PrimitiveType.Triangles);
            Lash(mesh, line, 0.42f * wide, core with { A = 0.3f * fade * strength });
            Lash(mesh, line, 0.15f * wide, hot with { A = 0.95f * fade * strength });
            mesh.SurfaceEnd();
            if (cracked || s < 0.85f) return;
            cracked = true;
            // The crack: short forks off the tip and the outer third of the lash.
            Vector3 tip = line[WhipSegs];
            for (int k = 0; k < (byHand ? 5 : 2); k++)
            {
                Vector3 from = k < 3 ? tip : line[WhipSegs - 4 * (k - 2)];
                Vector3 to = from + new Basis(Vector3.Up, PuffRand(-1.3f, 1.3f)) * d * PuffRand(0.5f, 1.1f);
                AddRibbon(from.X, -from.Z, to.X, -to.Z, hot, 0.1f, 0.12, from, 0.2f, strength);
            }
        });
    }

    /// <summary>A flat tapering ribbon through the points, thick at the handle and thin at the tip.</summary>
    private static void Lash(ImmediateMesh m, Vector3[] line, float width, Color colour)
    {
        Vector3 pl = default, pr = default;
        for (int k = 0; k < line.Length; k++)
        {
            Vector3 along = (line[Math.Min(k + 1, line.Length - 1)] - line[Math.Max(k - 1, 0)]) with { Y = 0f };
            Vector3 side = along.LengthSquared() > 1e-8f ? Vector3.Up.Cross(along).Normalized() : Vector3.Right;
            float half = width * 0.5f * (1f - 0.65f * k / (line.Length - 1));
            Vector3 l = line[k] - side * half, r = line[k] + side * half;
            if (k > 0)
                foreach (Vector3 v in (ReadOnlySpan<Vector3>)[pl, pr, r, pl, r, l])
                {
                    m.SurfaceSetColor(colour);
                    m.SurfaceAddVertex(v);
                }
            (pl, pr) = (l, r);
        }
    }
}
