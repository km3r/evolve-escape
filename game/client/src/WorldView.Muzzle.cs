using System;
using System.Collections.Generic;
using Evolve.Core.Simulation;
using Evolve.Ui;
using Godot;

namespace Evolve.Client;

/// <summary>
/// Shots leave the weapon that fired them (presentation only; tunables in <c>presentation/vfx/muzzle.json</c>, rule 9).
/// The sim fires every shot from the body centre; the client starts each new shot at its weapon's muzzle and draws it on a
/// straight line that meets the sim's path <see cref="MuzzleDef.ConvergeDistance"/> m out (linear, so it never curves:
/// playtest 2026-11-16 F11, the eased blend read as a bending bullet). An orbiting weapon swings to face the way it fired,
/// every weapon kicks back a little, and a short flash sits on the muzzle. Beam, cone and arc streaks start there too.
/// <para>
/// Which weapon fired a shot: <see cref="ProjectileState.Slot"/>. Which shots are new: the sim keeps its projectile list
/// in order (survivors in order, new shots appended), and each step sets a survivor's previous position to its last
/// position, so <see cref="TrackShots"/> pairs this step's list with the last one exactly after every step.
/// </para>
/// </summary>
public sealed partial class WorldView
{
    private MuzzleDef _muzzle = new();

    // Per shot, index-aligned with World.Projectiles after the last OnStep.
    private float[] _trkX = [], _trkY = [], _trkPX = [], _trkPY = [];
    private Vector3[] _trkOff = [];
    private int[] _trkBorn = [];
    private int _trkN = -1, _trkTick = -1;
    private World? _trkWorld;
    // Scratch for the swap.
    private float[] _nX = [], _nY = [], _nPX = [], _nPY = [];
    private Vector3[] _nOff = [];
    private int[] _nBorn = [];

    // Per weapon slot (player × loadout slot), from the last rendered frame.
    private const int MuzzleSlots = 8;
    private readonly bool[,] _mzValid = new bool[SimConstants.MaxPlayers, MuzzleSlots];
    private readonly Vector3[,] _mzPivot = new Vector3[SimConstants.MaxPlayers, MuzzleSlots]; // weapon origin − body centre
    private readonly Vector3[,] _mzWorld = new Vector3[SimConstants.MaxPlayers, MuzzleSlots];
    private readonly Vector3[,] _mzFireDir = new Vector3[SimConstants.MaxPlayers, MuzzleSlots];
    private readonly double[,] _mzFireAt = new double[SimConstants.MaxPlayers, MuzzleSlots];
    private readonly double[,] _mzFlashAt = new double[SimConstants.MaxPlayers, MuzzleSlots];
    /// <summary>Flash reduction (§20.7.2): nothing alternates faster than 3 Hz, so a slot flashes at most every third of a second.</summary>
    private const double ReducedFlashGap = 1.0 / 3.0;
    private readonly int[,] _mzWeapon = new int[SimConstants.MaxPlayers, MuzzleSlots];
    private Vector3?[] _muzzleTip = [];


    private void BuildMuzzle()
    {
        _muzzle = Presentation.Entry("vfx/muzzle")?.Muzzle ?? new MuzzleDef();
        _muzzleTip = new Vector3?[_content.WeaponList.Count];
        for (int p = 0; p < SimConstants.MaxPlayers; p++)
            for (int i = 0; i < MuzzleSlots; i++) _mzFireAt[p, i] = _mzFlashAt[p, i] = double.NegativeInfinity;
    }

    /// <summary>The muzzle in the weapon node's aim frame (−Z = forward): the front face of the posed model's bounds.</summary>
    private Vector3 MuzzleTip(int weapon)
    {
        if (_muzzleTip[weapon] is Vector3 tip) return tip;
        Mesh mesh = _weaponModel[weapon] ?? _weaponGreybox;
        Basis fix = _weaponModel[weapon] != null ? Presentation.Entry(_content.WeaponList[weapon].Id)!.Fix() : Basis.Identity;
        Aabb box = mesh.GetAabb();
        Vector3 min = new(float.MaxValue, float.MaxValue, float.MaxValue), max = -min;
        for (int c = 0; c < 8; c++)
        {
            Vector3 v = fix * box.GetEndpoint(c);
            min = min.Min(v);
            max = max.Max(v);
        }
        tip = new Vector3((min.X + max.X) * 0.5f, (min.Y + max.Y) * 0.5f, min.Z + _muzzle.TipInset);
        _muzzleTip[weapon] = tip;
        return tip;
    }

    /// <summary>
    /// Weapon placement hook (RenderPlayers): an orbiting weapon swings to face the way it last fired and eases back to its resting
    /// direction (its eased aim, M6 movement r2); every weapon kicks back along its fire direction. Records where the weapon and its muzzle are this frame.
    /// </summary>
    private void PlaceWeapon(int p, int i, int weapon, bool orbiting, Vector3 centre, ref Vector3 pos, ref Vector3 dir)
    {
        if (i >= MuzzleSlots) return;
        float since = (float)(_time - _mzFireAt[p, i]);
        Vector3 fire = _mzFireDir[p, i];
        if (since >= 0f && fire.LengthSquared() > 1e-6f)
        {
            if (orbiting)
            {
                float hold = _muzzle.FaceSeconds, back = MathF.Max(1e-3f, _muzzle.ReturnSeconds);
                float face = since <= hold ? 1f : 1f - Mathf.SmoothStep(0f, 1f, (since - hold) / back);
                if (face > 0f)
                {
                    Vector3 blended = dir.Normalized() * (1f - face) + fire * face;
                    dir = blended.LengthSquared() > 1e-4f ? blended : fire;
                }
            }
            float kick = _muzzle.RecoilSeconds > 0f ? 1f - Math.Clamp(since / _muzzle.RecoilSeconds, 0f, 1f) : 0f;
            if (!IsSwung(weapon)) pos -= fire * (_muzzle.Recoil * kick * kick); // a hammer doesn't kick
        }
        _mzValid[p, i] = true;
        _mzWeapon[p, i] = weapon;
        _mzPivot[p, i] = pos - centre;
        if (dir.LengthSquared() > 1e-6f) _mzWorld[p, i] = pos + Basis.LookingAt(dir.Normalized(), Vector3.Up) * MuzzleTip(weapon);
    }

    private void HideWeapon(int p, int i)
    {
        if (i < MuzzleSlots) _mzValid[p, i] = false;
    }

    /// <summary>
    /// After every sim step: pair this step's shots with the last step's (in order) and give each new shot fired from a
    /// weapon slot its muzzle offset. Marks the slot as just fired (for the swing, kick and flash).
    /// </summary>
    private void TrackShots(World w)
    {
        ReadOnlySpan<ProjectileState> shots = w.Projectiles;
        int n = shots.Length;
        if (_nX.Length < n)
        {
            int cap = NextPow2(Math.Max(n, 64));
            _nX = new float[cap]; _nY = new float[cap]; _nPX = new float[cap]; _nPY = new float[cap];
            _nOff = new Vector3[cap]; _nBorn = new int[cap];
        }
        bool continuous = ReferenceEquals(w, _trkWorld) && _trkN >= 0;
        int old = continuous ? _trkN : 0, j = 0;
        for (int k = 0; k < n; k++)
        {
            ref readonly ProjectileState s = ref shots[k];
            // Survivors keep their order: skip the last step's shots that died until this one's predecessor turns up.
            int found = -1;
            for (int probe = j; probe < old; probe++)
            {
                bool moved = s.PrevX == _trkX[probe] && s.PrevY == _trkY[probe];
                bool still = s.PrevX == _trkPX[probe] && s.PrevY == _trkPY[probe] && s.X == _trkX[probe] && s.Y == _trkY[probe];
                if (moved || still) { found = probe; break; }
            }
            if (found >= 0)
            {
                _nOff[k] = _trkOff[found];
                _nBorn[k] = _trkBorn[found];
                j = found + 1;
            }
            else
            {
                _nOff[k] = continuous ? NewShotOffset(w, s) : Vector3.Zero;
                _nBorn[k] = w.Tick;
                j = old; // everything after the first new shot is new too
            }
            _nX[k] = s.X; _nY[k] = s.Y; _nPX[k] = s.PrevX; _nPY[k] = s.PrevY;
        }
        (_trkX, _nX) = (_nX, _trkX);
        (_trkY, _nY) = (_nY, _trkY);
        (_trkPX, _nPX) = (_nPX, _trkPX);
        (_trkPY, _nPY) = (_nPY, _trkPY);
        (_trkOff, _nOff) = (_nOff, _trkOff);
        (_trkBorn, _nBorn) = (_nBorn, _trkBorn);
        _trkN = n;
        _trkTick = w.Tick;
        _trkWorld = w;
    }

    /// <summary>A new shot's offset from its sim spawn point to its weapon's muzzle (zero when it didn't leave a drawn weapon).</summary>
    private Vector3 NewShotOffset(World w, in ProjectileState s)
    {
        int p = s.Owner, i = s.Slot;
        if (p < 0 || p >= SimConstants.MaxPlayers || i < 0 || i >= MuzzleSlots || !w.IsActive(p) || !_mzValid[p, i] || _mzWeapon[p, i] != s.Weapon) return Vector3.Zero;
        // Only shots from the body (not ones that start elsewhere: drones, splits).
        (float px, float py) = w.Position(p);
        if (MathF.Abs(s.PrevX - px) > 0.05f || MathF.Abs(s.PrevY - py) > 0.05f) return Vector3.Zero;
        Vector3 dir = FireDirection(w, p, i, s.VX, s.VY);
        MarkFired(w, p, i, dir);
        Vector3 muzzle = _mzPivot[p, i] + Basis.LookingAt(dir, Vector3.Up) * MuzzleTip(s.Weapon);
        return muzzle + new Vector3(0f, BodyCentre - ProjectileHeight, 0f);
    }

    /// <summary>The slot's own aim (the centre of a spread) when the sim set one, else the shot's flight.</summary>
    private static Vector3 FireDirection(World w, int p, int i, float vx, float vy)
    {
        WeaponSlot slot = w.WeaponAt(p, i);
        var d = new Vector3(slot.AimX, 0f, -slot.AimY);
        if (d.LengthSquared() < 1e-6f) d = new Vector3(vx, 0f, -vy);
        return d.LengthSquared() > 1e-8f ? d.Normalized() : Vector3.Forward;
    }

    private Vector3 _lastShotAt;
    private double _lastShotTime = -100.0;

    /// <summary>Where the latest shot left its weapon and how long ago (s), for the menu scene's muzzle light.</summary>
    public (Vector3 At, double Age)? LastShot => _lastShotTime < 0 ? null : (_lastShotAt, _time - _lastShotTime);

    private void MarkFired(World w, int p, int i, Vector3 dir)
    {
        if (_mzFireAt[p, i] == _time && _mzFireDir[p, i] == dir) return; // pellets of one spread: one swing, one flash
        _mzFireAt[p, i] = _time;
        _mzFireDir[p, i] = dir;
        (_lastShotAt, _lastShotTime) = (_mzWorld[p, i], _time);
        if (!A11y.FlashReduction || _time - _mzFlashAt[p, i] >= ReducedFlashGap) _mzFlashAt[p, i] = _time;
    }

    /// <summary>
    /// A streak (beam, cone pulse, arc) from a player's body: the muzzle of the slot holding that weapon that fired this
    /// step (the highest cooldown), or null when it didn't come from a drawn weapon.
    /// </summary>
    private Vector3? StreakMuzzle(World w, in SimEvent e, out int slotFired)
    {
        slotFired = -1;
        int p = e.Owner;
        if (p < 0 || p >= SimConstants.MaxPlayers || e.Weapon < 0 || !w.IsActive(p)) return null;
        (float px, float py) = w.Position(p);
        if (MathF.Abs(e.X - px) > 0.05f || MathF.Abs(e.Y - py) > 0.05f) return null;
        int best = -1;
        float cd = float.NegativeInfinity;
        for (int i = 0; i < Math.Min(w.WeaponCount(p), MuzzleSlots); i++)
        {
            WeaponSlot slot = w.WeaponAt(p, i);
            if (slot.Weapon != e.Weapon || !_mzValid[p, i]) continue;
            float c = MathF.Max(slot.Cooldown, slot.PartCooldown);
            if (c > cd) { cd = c; best = i; }
        }
        if (best < 0) return null;
        slotFired = best;
        var d = new Vector3(e.DX - e.X, 0f, -(e.DY - e.Y));
        if (d.LengthSquared() < 1e-6f) return null;
        d = d.Normalized();
        MarkFired(w, p, best, d);
        return new Vector3(px, BodyCentre, -py) +_mzPivot[p, best] + Basis.LookingAt(d, Vector3.Up) * MuzzleTip(e.Weapon);
    }

    /// <summary>
    /// A shot's draw offset this frame (render alpha <paramref name="a"/>, flight speed <paramref name="speed"/> m/s): its
    /// muzzle offset shrinking linearly with the distance flown, so the drawn shot runs straight from the muzzle to the sim
    /// path; and how much of its trail shows (none at the muzzle, all once on the sim path).
    /// </summary>
    private Vector3 ShotOffset(World w, int index, int n, float a, float speed, out float trail)
    {
        trail = 1f;
        if (!ReferenceEquals(w, _trkWorld) || _trkN != n || _trkTick != w.Tick || index >= n) return Vector3.Zero;
        Vector3 off = _trkOff[index];
        if (off == Vector3.Zero) return off;
        float age = ((w.Tick - _trkBorn[index]) + a) * SimConstants.TickSeconds;
        float t = Math.Clamp(age * speed / MathF.Max(0.1f, _muzzle.ConvergeDistance), 0f, 1f); // linear: a straight line
        if (t >= 1f) return Vector3.Zero;
        trail = t;
        return off * (1f - t);
    }

    /// <summary>
    /// The muzzle flashes: one short flash per slot that just fired, riding on the muzzle, in its weapon's style
    /// (<see cref="WeaponLookDef.Muzzle"/>: a glow, a spray fan, a ring round the barrel or a cross flare; G6).
    /// </summary>
    private void RenderMuzzleFlashes(World w)
    {
        float life = MathF.Max(1e-3f, _muzzle.FlashSeconds);
        float peak = A11y.FlashReduction ? 0.5f : 1f;
        foreach (string style in MuzzleStyles) _flashCount[style] = 0;
        for (int p = 0; p < SimConstants.MaxPlayers; p++)
            for (int i = 0; i < MuzzleSlots; i++)
            {
                float t = (float)(_time - _mzFlashAt[p, i]) / life;
                if (t < 0f || t >= 1f || !_mzValid[p, i] || !w.IsActive(p) || w.IsOut(p)) continue;
                int weapon = _mzWeapon[p, i];
                WeaponLookDef look = _look[weapon];
                if (look.Muzzle == "none") continue;
                float rate = _content.WeaponList[weapon].Stats.AttacksPerSecond;
                float shown = A11y.Flash("muzzle", 0.0005f, peak, A11y.FlashReduction ? MathF.Min(rate, 3f) : rate);
                string style = Array.IndexOf(MuzzleStyles, look.Muzzle) >= 0 ? look.Muzzle : "burst";
                (MultiMesh mm, float[] buf) = FlashSet(style);
                float s = _muzzle.FlashSize * look.MuzzleSize * (style == "ring" ? 0.6f + 0.6f * t : 1f - 0.45f * t);
                Color c = _weaponCore[weapon].Lerp(Colors.White, 0.55f);
                float k = shown * (1f - t);
                Vector3 at = _mzWorld[p, i], fd = _mzFireDir[p, i];
                Basis b = (fd.LengthSquared() > 1e-6f ? Basis.LookingAt(fd.Normalized(), Vector3.Up) : Basis.Identity).Scaled(new Vector3(s, s, s));
                int o = _flashCount[style]++ * 16;
                buf[o + 0] = b.X.X; buf[o + 1] = b.Y.X; buf[o + 2] = b.Z.X; buf[o + 3] = at.X;
                buf[o + 4] = b.X.Y; buf[o + 5] = b.Y.Y; buf[o + 6] = b.Z.Y; buf[o + 7] = at.Y;
                buf[o + 8] = b.X.Z; buf[o + 9] = b.Y.Z; buf[o + 10] = b.Z.Z; buf[o + 11] = at.Z;
                buf[o + 12] = c.R; buf[o + 13] = c.G; buf[o + 14] = c.B; buf[o + 15] = k;
            }
        foreach ((string style, (MultiMesh mm, float[] buf)) in _flashSets)
        {
            int count = _flashCount.GetValueOrDefault(style);
            if (count > 0) RenderingServer.MultimeshSetBuffer(mm.GetRid(), buf);
            mm.VisibleInstanceCount = count;
        }
    }

    private readonly Dictionary<string, int> _flashCount = [];
}
