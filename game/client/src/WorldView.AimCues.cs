using System;
using Evolve.Core.Content;
using Evolve.Core.Feedback;
using Evolve.Core.Simulation;
using Evolve.Core.Weapons;
using Godot;

namespace Evolve.Client;

/// <summary>
/// N1 Issue 23 (combat-and-controls.md "Aimed vs idle fallback, third pass"): the Live vs Idle aim-state cues. Live = a line
/// from you to a ring (the indicator draws out, a tip reticle where the shot lands, the Railgun's charge read, full owner-colour
/// shots); Idle = no line, the AUTO ring at your feet, brackets on the lock, small greyish shots and the weapon held low.
/// Every number is <c>feedback.json</c> <c>aimState</c> (<see cref="AimStateDef"/>); the sim's aim state is the only source.
/// </summary>
public sealed partial class WorldView
{
    private AimStateDef AimCues => Feedback.Def.AimState;

    private readonly double[] _liveSince = new double[SimConstants.MaxPlayers], _graceSince = new double[SimConstants.MaxPlayers];
    private readonly AimState[] _cueState = new AimState[SimConstants.MaxPlayers];
    private readonly float[] _prevAimCooldown = new float[SimConstants.MaxPlayers];
    private readonly double[] _chargeGlintUntil = new double[SimConstants.MaxPlayers];
    private readonly float[] _holdPitch = new float[SimConstants.MaxPlayers];
    private readonly MeshInstance3D?[] _reticles = new MeshInstance3D?[SimConstants.MaxPlayers];
    private bool[] _weaponModeAimed = [];

    /// <summary>What the aim-state cues show for a player this frame (the self-test's A7 check reads it).</summary>
    public readonly record struct AimCueView(bool Indicator, bool Reticle, bool AutoRing, float HoldPitchDegrees, float IndicatorAlpha);

    public AimCueView AimCueFor(int p) => new(
        _aimArrows[p].Visible, _reticles[p]?.Visible == true, _autoRings[p]?.Visible == true, _holdPitch[p], _aimBright[p].AlbedoColor.A);

    /// <summary>The last drawn fallback shot of an aimed weapon: core scale and trail length share (self-test A7); NaN = none yet.</summary>
    public (float Scale, float Trail, float TrailSaturation) LastFallbackShot { get; private set; } = (float.NaN, float.NaN, float.NaN);

    /// <summary>True for <c>mode:aimed</c> weapons (not hybrids): only their idle shots take the fallback look.</summary>
    private bool IsModeAimed(int weapon)
    {
        if (_weaponModeAimed.Length != _content.WeaponList.Count)
        {
            _weaponModeAimed = new bool[_content.WeaponList.Count];
            for (int i = 0; i < _weaponModeAimed.Length; i++)
                _weaponModeAimed[i] = Array.IndexOf(_content.WeaponList[i].Tags, EngineTags.ModeAimed) >= 0;
        }
        return weapon >= 0 && weapon < _weaponModeAimed.Length && _weaponModeAimed[weapon];
    }

    /// <summary>A colour pulled toward its own grey: <paramref name="keep"/> 1 = unchanged, 0 = grey.</summary>
    private static Color Desaturate(Color c, float keep)
    {
        float l = 0.299f * c.R + 0.587f * c.G + 0.114f * c.B;
        var grey = new Color(l, l, l, c.A);
        return grey.Lerp(c, Math.Clamp(keep, 0f, 1f));
    }

    /// <summary>World units that span <paramref name="px"/> design pixels (1280×800) on screen at <paramref name="at"/>; 0 if unknown.</summary>
    private float PxToWorld(Vector3 at, float px)
    {
        if (px <= 0f || !Camera.IsInsideTree()) return 0f;
        Vector2 a = Camera.UnprojectPosition(at), b = Camera.UnprojectPosition(at + Camera.GlobalBasis.X);
        float perUnit = a.DistanceTo(b);
        float height = Camera.GetViewport()?.GetVisibleRect().Size.Y ?? 800f;
        if (perUnit < 1e-3f || height < 1f) return 0f;
        return px * (height / 800f) / perUnit;
    }

    /// <summary>
    /// Per frame, per player with an aimed weapon: the state's timers, the indicator's draw-out and alpha (grace fade, charge
    /// read) and the tip reticle. Call after <see cref="PlaceAim"/> while Live.
    /// </summary>
    private void LiveCues(World w, int p, MeshInstance3D arrow, Vector3 feet, Vector3 dir)
    {
        AimStateDef cfg = AimCues;
        AimState s = w.Aim(p);
        if (_cueState[p] == AimState.Fallback && s != AimState.Fallback) _liveSince[p] = _time;
        if (s == AimState.Grace && _cueState[p] != AimState.Grace) _graceSince[p] = _time;
        _cueState[p] = s;

        // Draw-out: the indicator grows 0 → full over indicatorDrawFrames from the frame the state went live.
        float grow = cfg.IndicatorDrawFrames > 0 ? Math.Clamp((float)(_time - _liveSince[p]) * 60f / cfg.IndicatorDrawFrames, 0f, 1f) : 1f;
        arrow.Basis *= Basis.FromScale(new Vector3(1f, 1f, MathF.Max(0.01f, grow)));

        // Alpha: live, fading over the grace, times the laser's charge read.
        float alpha = cfg.LiveAlpha;
        if (s == AimState.Grace)
        {
            float g = Math.Clamp((float)(_time - _graceSince[p]) * 60f / Math.Max(1, _content.Combat.AimGraceTicks), 0f, 1f);
            alpha = Mathf.Lerp(cfg.LiveAlpha, cfg.GraceAlphaEnd, g);
        }
        int slot = AimSlot(w, p);
        int weapon = slot >= 0 ? w.WeaponAt(p, slot).Weapon : -1;
        string style = weapon >= 0 ? _look[weapon].Aim : "chevron";
        Color baseColor = PlayerColors[p].Lightened(0.45f);
        if (style == "laser" && slot >= 0)
        {
            // The Railgun's charge read (presentation only): dim → bright over the last chargeFillFrames of the cooldown, a glint when ready.
            float cd = w.WeaponAt(p, slot).Cooldown;
            float fill = cfg.ChargeFillFrames > 0 ? 1f - Math.Clamp(cd / cfg.ChargeFillFrames, 0f, 1f) : 1f;
            if (cd <= 0.01f && _prevAimCooldown[p] > 0.01f) _chargeGlintUntil[p] = _time + 6.0 / 60.0;
            _prevAimCooldown[p] = cd;
            alpha *= Mathf.Lerp(cfg.ChargeDimAlpha, 1f, fill);
            if (_time < _chargeGlintUntil[p]) { alpha = 1f; baseColor = Colors.White; }
            // Screen-space floor for the laser's width.
            float minW = PxToWorld(feet, cfg.MinCuePx);
            Vector3 x = arrow.Basis.X;
            if (minW > 0f && x.Length() < minW) arrow.Basis = new Basis(x.Normalized() * minW, arrow.Basis.Y, arrow.Basis.Z);
        }
        _aimBright[p].AlbedoColor = baseColor with { A = alpha };

        // The tip reticle: where the shot will land now.
        Vector3? end = weapon >= 0 ? ShotEnd(w, p, slot, weapon, style, dir) : null;
        PlaceReticle(p, end, cfg, alpha);
    }

    /// <summary>Idle frame: hide the Live cues and reset the timers (so the next live entry draws out again).</summary>
    private void IdleCues(int p)
    {
        _cueState[p] = AimState.Fallback;
        if (_reticles[p] != null) _reticles[p]!.Visible = false;
    }

    /// <summary>
    /// Where the hand shot lands: the first enemy on the line (laser, chevron) or the wall; the cone's far edge; the lob's
    /// landing point (the reticle there is its core ring).
    /// </summary>
    private Vector3? ShotEnd(World w, int p, int slot, int weapon, string style, Vector3 dir)
    {
        Vector3 d = dir.LengthSquared() > 1e-6f ? dir.Normalized() : Vector3.Forward;
        (float px, float py) = w.Position(p);
        float ax = d.X, ay = -d.Z, range = SlotRange(w, p, slot, weapon);
        if (style == "lob" && _content.WeaponDelivery(weapon).Params is LobParams lob)
        {
            float dist = LobDistance(w, p, d, range, lob.MinRange);
            return new Vector3(px + ax * dist, 0.05f, -(py + ay * dist));
        }
        float reach = range;
        for (float t = 0.5f; t <= range; t += 0.5f)
            if (w.Arena.StopsShot(px + ax * t, py + ay * t)) { reach = t; break; }
        if (style != "cone")
            foreach (EnemyState e in w.Enemies)
            {
                float vx = e.X - px, vy = e.Y - py, along = vx * ax + vy * ay, across = MathF.Abs(-vx * ay + vy * ax);
                float r = _content.EnemyList[e.Def].Stats.Radius;
                if (along > 0f && along < reach && across <= r + 0.2f) reach = along;
            }
        return new Vector3(px + ax * reach, 0.05f, -(py + ay * reach));
    }

    private void PlaceReticle(int p, Vector3? at, AimStateDef cfg, float alpha)
    {
        if (at is not Vector3 pos)
        {
            if (_reticles[p] != null) _reticles[p]!.Visible = false;
            return;
        }
        MeshInstance3D r = _reticles[p] ??= BuildReticle(p);
        r.Visible = true;
        float radius = MathF.Max(cfg.ReticleRadius, PxToWorld(pos, cfg.MinReticlePx) * 0.5f);
        r.Position = pos;
        r.Scale = new Vector3(radius, 1f, radius);
        if (r.MaterialOverride is StandardMaterial3D m) m.AlbedoColor = PlayerColors[p] with { A = Math.Clamp(alpha + 0.15f, 0f, 1f) };
    }

    /// <summary>A unit reticle: an owner-colour ring with four crosshair ticks pointing in.</summary>
    private MeshInstance3D BuildReticle(int p)
    {
        var mat = new StandardMaterial3D
        {
            AlbedoColor = PlayerColors[p], ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha, RenderPriority = 4, NoDepthTest = true,
        };
        var ring = new MeshInstance3D
        {
            Mesh = new TorusMesh { InnerRadius = 0.82f, OuterRadius = 1f, Rings = 24, RingSegments = 3 },
            MaterialOverride = mat, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, Visible = false,
        };
        for (int i = 0; i < 4; i++)
        {
            float a = i * Mathf.Pi / 2f;
            ring.AddChild(new MeshInstance3D
            {
                Mesh = new BoxMesh { Size = new Vector3(0.5f, 0.02f, 0.16f) }, MaterialOverride = mat,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                Transform = new Transform3D(new Basis(Vector3.Up, -a), new Vector3(MathF.Cos(a) * 0.95f, 0f, MathF.Sin(a) * 0.95f)),
            });
        }
        _root.AddChild(ring);
        return ring;
    }

    /// <summary>Idle: the held weapon pitched down and dropped (a held-model offset only, no rig change).</summary>
    private void HoldLow(World w, int p, int weapon, ref Vector3 pos, ref Vector3 dir)
    {
        if (!_weaponHeld[weapon]) return;
        bool idle = w.Aim(p) == AimState.Fallback;
        float pitch = idle ? AimCues.FallbackHoldPitchDegrees : 0f;
        _holdPitch[p] = pitch;
        if (!idle || dir.LengthSquared() < 1e-6f) return;
        pos += Vector3.Down * AimCues.FallbackHoldDrop;
        float rad = Mathf.DegToRad(pitch);
        Vector3 flat = dir.Normalized();
        dir = flat * MathF.Cos(rad) + Vector3.Down * MathF.Sin(rad);
    }
}
