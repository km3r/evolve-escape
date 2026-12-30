using System;
using Evolve.Core.Simulation;
using Godot;

namespace Evolve.Client;

/// <summary>
/// Twin's link (Q-220): a thin line on the floor from the Twin to the ally the link holds, half in each player's colour, so both
/// see who shares with whom. A stand-in until the character's art round. And the coins over a kill that paid out (Jackpot Gland).
/// </summary>
public sealed partial class WorldView
{
    private const float LinkWidth = 0.09f, LinkHeight = 0.05f, LinkGap = 0.55f;
    private readonly MeshInstance3D?[] _linkLines = new MeshInstance3D?[SimConstants.MaxPlayers * 2];
    private static readonly BoxMesh LinkBox = new() { Size = Vector3.One };

    private void SyncLinks(World w)
    {
        for (int p = 0; p < SimConstants.MaxPlayers; p++)
        {
            int to = w.IsActive(p) ? w.LinkedTo(p) : -1;
            Vector3 a = Vector3.Zero, b = Vector3.Zero;
            if (to >= 0)
            {
                (float ax, float ay) = w.Position(p);
                (float bx, float by) = w.Position(to);
                (a, b) = (new Vector3(ax, LinkHeight, -ay), new Vector3(bx, LinkHeight, -by));
            }
            float len = a.DistanceTo(b) - 2 * LinkGap; // it starts outside the two bodies
            Vector3 dir = len > 0.05f ? (b - a).Normalized() : Vector3.Forward, from = a + dir * LinkGap;
            for (int half = 0; half < 2; half++)
            {
                MeshInstance3D? line = _linkLines[p * 2 + half];
                if (to < 0 || len <= 0.05f)
                {
                    if (line != null) line.Visible = false;
                    continue;
                }
                if (line == null)
                {
                    _linkLines[p * 2 + half] = line = new MeshInstance3D { Mesh = LinkBox, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
                    _root.AddChild(line);
                }
                line.Visible = true;
                line.MaterialOverride = Toon(PlayerColors[half == 0 ? p : to]);
                line.Transform = new Transform3D(Basis.LookingAt(dir, Vector3.Up) * Basis.FromScale(new Vector3(LinkWidth, 0.02f, len / 2)), from + dir * len * (0.25f + 0.5f * half));
            }
        }
    }

    /// <summary>A kill paid out: the amount rises from it, once.</summary>
    private void JackpotMote(in SimEvent e) => Mote(new Vector3(e.X, 1f, -e.Y), new Color("#FFD166"), 0f, $"+{e.Amount:0}");
}
