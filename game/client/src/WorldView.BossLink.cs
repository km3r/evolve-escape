using System;
using System.Collections.Generic;
using Evolve.Core.Simulation;
using Godot;

namespace Evolve.Client;

/// <summary>
/// Bosses that share a fight (brood.md): a slack cord between them that snaps when one dies, the one that's left throbbing in
/// the hostile colour while the kill window runs, and glowing with it once enraged. Presentation only.
/// </summary>
public sealed partial class WorldView
{
    private const int CordParts = 12;
    private const float SnapSeconds = 0.35f;
    private static readonly Color BossCordColor = new("6e3a4a"); // the palette's wine: flesh, not a danger area
    private readonly List<MeshInstance3D> _bossCord = [];
    private StandardMaterial3D? _bossCordMat, _linkOverlay;
    private Vector3 _cordFrom, _cordTo;
    private double _cordSnapAt = -99;
    private bool _cordWhole;
    /// <summary>This frame's link (bodies are drawn just before the cord, so they read the last frame's).</summary>
    private BossLinkView? _link;

    private void RenderBossLink(World w)
    {
        int n = 0;
        BossLinkView? link = _link = w.BossLink;
        _bossCordMat ??= new StandardMaterial3D { AlbedoColor = BossCordColor, Roughness = 1f };
        var up = new List<Vector3>();
        RenderStages(w, link);
        if (link is { Stage: null })
            foreach (int id in link.Members)
                if (w.FindEnemy(id) is EnemyState e) up.Add(new Vector3(e.X, 1.2f, -e.Y));
        if (link is { Stage: not null }) _cordWhole = false; // parts of one machine: no cord
        else if (link != null && up.Count >= 2)
        {
            for (int i = 1; i < up.Count; i++) Cord(up[i - 1], up[i], 0f, ref n);
            (_cordFrom, _cordTo, _cordWhole) = (up[0], up[1], true);
        }
        else if (link != null && _cordWhole) (_cordSnapAt, _cordWhole) = (_time, false);
        else if (link == null) (_cordSnapAt, _cordWhole) = (-99, false);
        float gone = (float)(_time - _cordSnapAt) / SnapSeconds;
        if (link != null && !_cordWhole && gone < 1f) Cord(_cordFrom, _cordTo, gone, ref n);
        HideFrom(_bossCord, n);
    }

    /// <summary>A sagging cord of thick beads; <paramref name="gone"/> 0-1 pulls it apart from the middle.</summary>
    private void Cord(Vector3 a, Vector3 b, float gone, ref int n)
    {
        float len = (b - a).Length();
        if (len < 0.5f) return;
        float sag = Math.Clamp(1.1f - len * 0.05f, 0.3f, 1f);
        Vector3 At(float t)
        {
            float pulled = t < 0.5f ? t * (1f - gone) : 1f - (1f - t) * (1f - gone);
            Vector3 p = a.Lerp(b, pulled);
            return p with { Y = MathF.Max(0.12f, p.Y - 4f * t * (1f - t) * sag) };
        }
        for (int i = 0; i < CordParts; i++)
        {
            float t0 = i / (float)CordParts, t1 = (i + 1f) / CordParts;
            if (gone > 0f && t0 < 0.5f && t1 > 0.5f) continue;
            Vector3 p = At(t0), q = At(t1), d = q - p;
            float l = d.Length();
            if (l < 0.02f) continue;
            float thick = i % 3 == 1 ? 0.3f : 0.2f; // knotted
            FromPool(_bossCord, n++, _cordMesh, _bossCordMat!).Transform =
                new Transform3D(Basis.LookingAt(d / l, Vector3.Up) * Basis.FromScale(new Vector3(thick, thick, l * 1.06f)), (p + q) * 0.5f);
        }
    }

    /// <summary>The body of a linked boss: throbbing while the window runs, a steady glow once enraged; null = its usual rim.</summary>
    private Material? LinkOverlay(in EnemyState e)
    {
        if (_link is not { } link || !System.Linq.Enumerable.Contains(link.Members, e.Id) || link.WindowLeft < 0 && !link.Enraged) return null;
        _linkOverlay ??= new StandardMaterial3D { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, Transparency = BaseMaterial3D.TransparencyEnum.Alpha };
        float a = 0.24f; // light enough that its own red lanes stay the reddest thing
        if (!link.Enraged) a = A11y.FlashReduction ? 0.22f : 0.2f + 0.16f * MathF.Sin((float)_time * Mathf.Tau * (link.WindowLeft < 3 * SimConstants.TickRate ? 2f : 1f));
        _linkOverlay.AlbedoColor = HostileColor with { A = a };
        return _linkOverlay;
    }
}
