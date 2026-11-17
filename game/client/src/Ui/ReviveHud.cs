using System;
using Evolve.Core.Simulation;
using Godot;

namespace Evolve.Client.Ui;

/// <summary>
/// M5 Issue 2 (ui-ux §22.1, greybox): 2P+ revive markers drawn over the world like the Hold zones (projected rings), and
/// the team's charge counter. Ring = the sim's revive radius, dashed in the player colour (solid grey when the team has
/// no charges: "BACK AT WAVE END"); a white arc fills clockwise from 12 o'clock with the sim's progress (half opacity
/// while a hit pauses it); each reviver's shape sits on the ring at 12 o'clock; the beacon (shape + cross) floats
/// over the body. Presentation only: every value comes from the sim.
/// </summary>
public static class ReviveHud
{
    private const int Seg = 48;

    public static void Markers(UiCanvas c, World w, Camera3D cam, Func<int, Vector3> body)
    {
        float r = w.Content.Combat.Revive.Radius;
        var ring = new Vector2[Seg + 1];
        for (int m = 0; m < SimConstants.MaxPlayers; m++)
        {
            if (!w.HasReviveMarker(m)) continue;
            (float x, float y) = w.Position(m);
            bool behind = false;
            for (int i = 0; i <= Seg; i++)
            {
                float a = i * MathF.Tau / Seg; // clockwise on screen from 12 o'clock
                var at = new Vector3(x + MathF.Sin(a) * r, 0.05f, -(y + MathF.Cos(a) * r));
                behind |= cam.IsPositionBehind(at);
                ring[i] = c.ToDesign(cam.UnprojectPosition(at));
            }
            if (behind) continue;
            bool locked = w.ReviveLocked(m);
            Color pc = locked ? Ui.Txt2 : Ui.PlayerColor(m);
            c.DrawPolyline(ring, new Color(0, 0, 0, 0.7f), 5f, true); // dark outline: reads on any floor
            if (locked) c.DrawPolyline(ring, pc, 3f, true);
            else
                for (int i = 0; i < Seg; i += 2) c.DrawLine(ring[i], ring[i + 1], pc, 3f, true); // dashed
            float progress = Math.Clamp(w.ReviveProgress(m), 0f, 1f);
            int filled = (int)MathF.Round(Seg * progress);
            if (filled >= 1)
            {
                Color arc = w.RevivePaused(m) ? new Color(1f, 1f, 1f, 0.5f) : Colors.White;
                c.DrawPolyline(ring[..(filled + 1)], arc, 5f, true);
            }
            // Revivers' shapes at 12 o'clock, side by side in slot order (two shapes = the faster rate).
            int revivers = w.Revivers(m), k = 0;
            for (int p = 0; p < SimConstants.MaxPlayers; p++)
            {
                if ((revivers & (1 << p)) == 0) continue;
                Ui.Draw(c, Ui.Shape(p), ring[0] + new Vector2(-8 + 18 * k++, -26), 16, Ui.PlayerColor(p));
            }
            // Beacon: the downed player's shape (identity stays in colour) with a cross under it.
            Vector2 head = c.ToDesign(cam.UnprojectPosition(body(m) + new Vector3(0f, 1.1f, 0f)));
            Ui.Draw(c, Ui.Shape(m), head - new Vector2(14, 28), 28, Ui.PlayerColor(m));
            Cross(c, head + new Vector2(0, 8), 7f, locked);
            if (locked)
            {
                const string back = "BACK AT WAVE END";
                float tw = Ui.Width(back, 22, Ui.Bold);
                Ui.Text(c, head + new Vector2(-tw / 2, 22), back, 22, new Color(0, 0, 0, 0.8f), Ui.Bold);
                Ui.Text(c, head + new Vector2(-tw / 2, 20), back, 22, Ui.Txt2, Ui.Bold);
            }
        }
    }

    /// <summary>The team's charges "✚ ×n" (2P+ runs, ui-ux §22.1): white with charges, grey and struck at 0. Returns its width.</summary>
    public static float Charges(CanvasItem c, World w, Vector2 at)
    {
        if (!w.MarkerRevivesOn) return 0f;
        int n = w.ReviveCharges;
        bool none = n <= 0;
        Cross(c, at + new Vector2(10, 14), 9f, none);
        string text = $"×{n}";
        float tw = Ui.Width(text, 26, Ui.Bold);
        Ui.Text(c, at + new Vector2(24, 2), text, 26, new Color(0, 0, 0, 0.8f), Ui.Bold);
        Ui.Text(c, at + new Vector2(24, 0), text, 26, none ? Ui.Txt2 : Ui.Txt, Ui.Bold);
        return 24 + tw;
    }

    public static float ChargesWidth(World w) => 24 + Ui.Width($"×{w.ReviveCharges}", 26, Ui.Bold);

    /// <summary>The revive cross on a disc; struck through when no charge is left.</summary>
    private static void Cross(CanvasItem c, Vector2 m, float s, bool struck)
    {
        Color fill = struck ? Ui.Off : Colors.White, mark = new Color(0.1f, 0.1f, 0.12f);
        c.DrawCircle(m, s, fill);
        c.DrawRect(new Rect2(m - new Vector2(s * 0.17f, s * 0.67f), new Vector2(s * 0.34f, s * 1.34f)), mark);
        c.DrawRect(new Rect2(m - new Vector2(s * 0.67f, s * 0.17f), new Vector2(s * 1.34f, s * 0.34f)), mark);
        if (struck) c.DrawLine(m + new Vector2(-s, s), m + new Vector2(s, -s), Ui.Txt2, 2f, true);
    }
}
