using System;
using Evolve.Core.Content;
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
            if (to < 0 && w.IsActive(p) && w.LinkedToDrones(p) && SmallDrone(w, p) is (float dx, float dy)) // alone: the drone is the other half
            {
                to = p;
                (float ax, float ay) = w.Position(p);
                (a, b) = (new Vector3(ax, LinkHeight, -ay), new Vector3(dx, LinkHeight, -dy));
            }
            else if (to >= 0)
            {
                (float ax, float ay) = w.Position(p);
                (float bx, float by) = w.Position(to);
                (a, b) = (new Vector3(ax, LinkHeight, -ay), new Vector3(bx, LinkHeight, -by));
            }
            float len = a.DistanceTo(b) - (to == p ? LinkGap : 2 * LinkGap); // it starts outside the two bodies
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

    /// <summary>The moments of a character's rule: The Gambler's roll over their head, the Medic's heal out to its reach, and
    /// Twin's link snapping (a wave in each player's colour; the line itself is gone until the next wave). True if it was one.</summary>
    private bool CharacterCue(World w, in SimEvent e)
    {
        if (e.Owner < 0 || e.Flags != _waveRollCue && e.Flags != _linkSavedCue && e.Flags != _healPulseCue && e.Flags != _mendedCue) return false;
        (float x, float y) = w.Position(e.Owner);
        var over = new Vector3(x, 1.5f, -y);
        if (e.Flags == _healPulseCue) AddFlash(x, y, e.Amount, new Color("#BFF5E8"), 0.45);
        else if (e.Flags == _mendedCue) MendedLook(w, e);
        else if (e.Flags == _waveRollCue)
        {
            if (w.WaveRoll(e.Owner) is ModifierDef roll) Mote(over, new Color("#FFD166"), 0f, BreakSections.Describe(w.Content, roll), 2.0);
        }
        else
        {
            AddFlash(x, y, 2.6f, Colors.White, 0.45);
            AddFlash(x, y, 1.7f, PlayerColors[e.EntityId >= 0 ? e.EntityId : e.Owner], 0.6);
            Mote(over, Colors.White, 0f, "SAVED", 1.3);
        }
        return true;
    }

    /// <summary>A kill paid out: the amount rises from it, once.</summary>
    private void JackpotMote(in SimEvent e) => Mote(new Vector3(e.X, 1f, -e.Y), new Color("#FFD166"), 0f, $"+{e.Amount:0}");
}
