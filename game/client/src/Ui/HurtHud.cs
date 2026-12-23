using System;
using Evolve.Core.Feedback;
using Evolve.Core.Simulation;
using Evolve.Ui;
using Godot;

namespace Evolve.Client.Ui;

/// <summary>
/// A hit on a player (playtest 2026-12-22 H3): a red arc around the character on the side it came from (a full ring for
/// a hazard underfoot), the HP lost as one number per run of hits, and in 1P a glow at that edge of the screen. In co-op
/// nothing uses the shared edges. Numbers and times are <c>feedback.json</c> "hurt"; the HUD only draws.
/// </summary>
public static class HurtHud
{
    private const int ArcSegments = 14;

    public static void Paint(UiCanvas c, World w, WorldView view)
    {
        HurtFeed feed = view.Feedback.Hurt;
        double now = view.Feedback.Now;
        Camera3D cam = view.Camera;
        for (int p = 0; p < SimConstants.MaxPlayers; p++)
        {
            if (!w.IsActive(p)) continue;
            Vector3 body = view.PlayerPosition(p);
            if (cam.IsPositionBehind(body)) continue;
            foreach ((HurtMark m, float alpha) in feed.Marks(p, now))
            {
                Arc(c, cam, body, m, alpha);
                if (m.Directed && feed.Def.EdgeGlow && w.Setup.PlayerCount == 1) EdgeGlow(c, cam, body, m, alpha);
            }
            if (feed.Number(p, now) is (HurtNumber n, float age) && !w.IsOut(p)) Number(c, cam, body, n, age);
        }
    }

    /// <summary>On the ground around the feet: 70° toward the source, thicker for a bigger hit, on a dark under-stroke.</summary>
    private static void Arc(UiCanvas c, Camera3D cam, Vector3 body, in HurtMark m, float alpha)
    {
        float half = m.Directed ? Mathf.DegToRad(35f) : MathF.PI;
        int n = m.Directed ? ArcSegments : ArcSegments * 3;
        var pts = new Vector2[n + 1];
        for (int i = 0; i <= n; i++)
        {
            float a = m.Angle - half + 2f * half * i / n;
            pts[i] = c.ToDesign(cam.UnprojectPosition(new Vector3(body.X + MathF.Cos(a) * 1.25f, 0.08f, body.Z - MathF.Sin(a) * 1.25f)));
        }
        float thick = (m.Directed ? 7f : 4f) * (0.6f + 0.4f * m.Strength);
        c.DrawPolyline(pts, Ui.Shadow with { A = 0.7f * alpha }, thick + 4f, true);
        c.DrawPolyline(pts, WorldView.HostileColor with { A = alpha }, thick, true);
    }

    /// <summary>"−12" beside the head, above the in-world bar: it rises a little (reduced motion: stays) and fades.</summary>
    private static void Number(UiCanvas c, Camera3D cam, Vector3 body, in HurtNumber n, float age)
    {
        Vector2 at = c.ToDesign(cam.UnprojectPosition(body + new Vector3(0f, 1.1f, 0f)));
        string s = "−" + MathF.Max(1f, MathF.Round(n.Total)).ToString("0", System.Globalization.CultureInfo.InvariantCulture);
        const int size = 30;
        float rise = A11y.ReducedMotion ? 0f : 14f * age;
        var pos = new Vector2(at.X - Ui.Width(s, size, Ui.Bold) / 2f, MathF.Max(8f, at.Y - 56f - rise));
        float alpha = age < 0.5f ? 1f : 1f - (age - 0.5f) * 2f;
        foreach (Vector2 o in Outline) Ui.Text(c, pos + o, s, size, Ui.Shadow with { A = alpha }, Ui.Bold);
        Ui.Text(c, pos, s, size, Theme.C(UiTokens.DeltaLoss) with { A = alpha }, Ui.Bold);
    }

    private static readonly Vector2[] Outline = [new(-2, 0), new(2, 0), new(0, -2), new(0, 2)];

    private static readonly Vector2[] _quad = new Vector2[4];
    private static readonly Color[] _quadColors = new Color[4];

    /// <summary>
    /// 1P: a soft red band along the screen edge where the line from the character toward the source leaves the screen.
    /// About 4% of the screen, one swell per hit direction (hits from the same side refresh it, they don't re-flash).
    /// </summary>
    private static void EdgeGlow(UiCanvas c, Camera3D cam, Vector3 body, in HurtMark m, float alpha)
    {
        Vector2 size = c.DesignSize, from = c.ToDesign(cam.UnprojectPosition(body));
        Vector2 dir = c.ToDesign(cam.UnprojectPosition(body + new Vector3(MathF.Cos(m.Angle), 0f, -MathF.Sin(m.Angle)))) - from;
        if (dir.LengthSquared() < 1e-4f) return;
        dir = dir.Normalized();
        // How far to each edge along the line; the nearest is where it leaves the screen.
        float tx = dir.X > 0 ? (size.X - from.X) / dir.X : dir.X < 0 ? -from.X / dir.X : float.MaxValue;
        float ty = dir.Y > 0 ? (size.Y - from.Y) / dir.Y : dir.Y < 0 ? -from.Y / dir.Y : float.MaxValue;
        bool side = tx < ty; // left or right edge
        Vector2 hit = from + dir * MathF.Max(0f, MathF.Min(tx, ty));
        const float depth = 72f, halfLen = 260f;
        const int n = 12;
        float peak = A11y.Flash("player-hurt-edge", 0.04f, 0.75f * alpha, 0f);
        Color red = WorldView.HostileColor;
        Vector2 inward = side ? new Vector2(dir.X > 0 ? -depth : depth, 0) : new Vector2(0, dir.Y > 0 ? -depth : depth);
        Vector2 along = side ? Vector2.Down : Vector2.Right;
        Vector2 At(float d) { Vector2 q = hit + along * d; return side ? new Vector2(dir.X > 0 ? size.X : 0, q.Y) : new Vector2(q.X, dir.Y > 0 ? size.Y : 0); }
        float Fade(float d) { float k = 1f - MathF.Abs(d) / halfLen; return k * k * (3f - 2f * k); }
        for (int i = 0; i < n; i++)
        {
            float d0 = -halfLen + 2f * halfLen * i / n, d1 = -halfLen + 2f * halfLen * (i + 1) / n;
            _quad[0] = At(d0); _quad[1] = At(d1); _quad[2] = At(d1) + inward; _quad[3] = At(d0) + inward;
            _quadColors[0] = red with { A = peak * Fade(d0) }; _quadColors[1] = red with { A = peak * Fade(d1) };
            _quadColors[2] = _quadColors[3] = red with { A = 0f };
            c.DrawPolygon(_quad, _quadColors);
        }
    }
}
