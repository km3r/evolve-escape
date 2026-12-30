using System;
using System.Collections.Generic;
using System.Linq;
using Evolve.Core.Content;
using Evolve.Core.Simulation;
using Godot;

namespace Evolve.Client;

/// <summary>
/// M6 B5 r3 markers (presentation only): the heal pickup's spawn pop, shared-radius ring and rising "+" motes (asset-list §3), and the level-up ring burst (style guide §9).
/// </summary>
public sealed partial class WorldView
{
    private readonly Dictionary<int, double> _healBorn = [];
    private readonly List<MeshInstance3D> _healRings = [];
    private ShaderMaterial? _healRingMat;

    /// <summary>A heal pickup's spawn pop: 0 → 1.2 → 1.0 over 0.25 s, with a white ring flash r 1 the first frame it shows.</summary>
    private float HealPop(in HealPickupState k)
    {
        if (!_healBorn.TryGetValue(k.Id, out double born))
        {
            _healBorn[k.Id] = born = _time;
            AddFlash(k.X, k.Y, 1f, Colors.White, 0.3);
        }
        float t = (float)((_time - born) / 0.25);
        if (t >= 1f || A11y.ReducedMotion) return 1f;
        return t < 0.6f ? 1.2f * t / 0.6f : 1.2f - 0.2f * (t - 0.6f) / 0.4f;
    }

    /// <summary>At 2P+ a soft white friendly ring (≤ 25%) at the shared heal radius around each heal: "stand together to share it".</summary>
    private void HealRings(World w, ReadOnlySpan<HealPickupState> heals)
    {
        int players = 0;
        for (int p = 0; p < SimConstants.MaxPlayers; p++) if (w.IsActive(p)) players++;
        int used = 0;
        float radius = w.HealRules?.Radius ?? 0f;
        if (players >= 2 && radius > 0f)
        {
            if (_healRingMat == null)
            {
                _healRingMat = new ShaderMaterial { Shader = _softDisc ??= GD.Load<Shader>("res://shaders/soft_disc.gdshader"), RenderPriority = -1 };
                _healRingMat.SetShaderParameter("tint", new Color(0.96f, 1f, 0.98f, 0.22f));
                _healRingMat.SetShaderParameter("feather", 0.08f);
                _healRingMat.SetShaderParameter("inner", 0.94f);
            }
            foreach (HealPickupState k in heals)
            {
                if (used == _healRings.Count)
                {
                    var m = FxMesh(new QuadMesh { Size = Vector2.One }, _healRingMat);
                    m.RotationDegrees = new Vector3(-90f, 0f, 0f);
                    _root.AddChild(m);
                    _healRings.Add(m);
                }
                MeshInstance3D ring = _healRings[used++];
                ring.Visible = true;
                ring.Position = new Vector3(k.X, 0.025f, -k.Y);
                ring.Scale = new Vector3(radius * 2f, radius * 2f, 1f);
            }
        }
        for (int i = used; i < _healRings.Count; i++) _healRings[i].Visible = false;
        if (_healBorn.Count > heals.Length + 8) // forget collected heals
        {
            var live = new HashSet<int>();
            foreach (HealPickupState k in heals) live.Add(k.Id);
            foreach (int id in new List<int>(_healBorn.Keys)) if (!live.Contains(id)) _healBorn.Remove(id);
        }
    }

    private readonly MeshInstance3D?[] _groundRings = new MeshInstance3D?[SimConstants.MaxPlayers];

    /// <summary>The ring a character's rule reaches (Meltdown's heat, Q-220): faint, in the element's colour, under a player who is up.</summary>
    private void GroundRings(World w)
    {
        for (int p = 0; p < SimConstants.MaxPlayers; p++)
        {
            Evolve.Ui.GroundRingDef? def = w.IsActive(p) && !w.IsOut(p) && w.Character(p) is CharacterDef ch ? Presentation.Entry(ch.Id)?.GroundRing : null;
            MeshInstance3D? ring = _groundRings[p];
            if (def == null)
            {
                if (ring != null) ring.Visible = false;
                continue;
            }
            if (ring == null)
            {
                Color tint = new(w.Content.Elements.First(e => e.Id == def.Element).Color);
                var mat = new ShaderMaterial { Shader = _softDisc ??= GD.Load<Shader>("res://shaders/soft_disc.gdshader"), RenderPriority = -1 };
                mat.SetShaderParameter("tint", new Color(tint, 0.3f));
                mat.SetShaderParameter("feather", 0.06f);
                mat.SetShaderParameter("inner", 0.95f);
                _groundRings[p] = ring = FxMesh(new QuadMesh { Size = Vector2.One }, mat);
                ring.RotationDegrees = new Vector3(-90f, 0f, 0f);
                _root.AddChild(ring);
            }
            Vector3 at = PlayerPosition(p);
            ring.Visible = true;
            ring.Position = new Vector3(at.X, 0.03f, at.Z);
            float grow = w.Content.Stats.ByRole(StatRole.BlastSize) is StatDef blast ? 1f + w.PlayerStat(p, blast).Value : 1f; // wider blasts widen the rule too
            ring.Scale = new Vector3(def.Radius * 2f * grow, def.Radius * 2f * grow, 1f);
        }
    }

    /// <summary>Rising white/teal "+" motes on every player the shared heal reached (style guide §9 heal: crosses, rising, slow).</summary>
    private void HealMotes(World w, float x, float y)
    {
        float r = w.HealRules?.Radius ?? 5f;
        for (int p = 0; p < SimConstants.MaxPlayers; p++)
        {
            if (!w.IsActive(p)) continue;
            (float px, float py) = w.Position(p);
            if ((px - x) * (px - x) + (py - y) * (py - y) > r * r) continue;
            for (int i = 0; i < 3; i++) Mote(new Vector3(px + (i - 1) * 0.35f, 1.0f + 0.15f * i, -py), i == 1 ? new Color("#5FD6C0") : new Color("#F4FFFA"), 0.08f * i);
        }
    }

    private void Mote(Vector3 start, Color c0, float delay, string text = "+", double seconds = 0.75)
    {
        var label = new Label3D
        {
            Text = text, FontSize = 64, PixelSize = 0.013f, OutlineSize = 10, OutlineModulate = new Color(0.1f, 0.16f, 0.15f, 0f),
            Billboard = BaseMaterial3D.BillboardModeEnum.Enabled, NoDepthTest = true, Shaded = false, Modulate = c0 with { A = 0f }, Position = start,
        };
        AddFx(label, seconds, (_, t) =>
        {
            float k = Math.Clamp((t - delay) / (1f - delay), 0f, 1f);
            float a = k <= 0f ? 0f : 1f - k * k;
            label.Position = start + Vector3.Up * 0.9f * k;
            label.Modulate = c0 with { A = a };
            label.OutlineModulate = label.OutlineModulate with { A = 0.8f * a };
        });
    }

    /// <summary>Level up: two quick rings at the feet in the owner colour (never over the character).</summary>
    private void LevelUpBurst(World w, int p)
    {
        (float px, float py) = w.Position(p);
        AddFlash(px, py, 1.5f, PlayerColors[p], 0.45);
        AddFlash(px, py, 0.9f, Colors.White, 0.25);
    }
}
