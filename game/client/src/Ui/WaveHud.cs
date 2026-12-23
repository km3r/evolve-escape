using System;
using System.Collections.Generic;
using System.Linq;
using Evolve.Core.Content;
using Evolve.Core.Simulation;
using Evolve.Ui;
using Godot;

namespace Evolve.Client.Ui;

/// <summary>
/// The in-wave HUD (ui-ux.md §4, Approved 2026-11-06): corner panels (shape + character, HP bar + number, currency,
/// queued picks), an in-world HP bar over each hurt character with the character gauge under it, one wave-intro recap
/// chip per player when a set bonus or an Evolved weapon changed in the break, and the 1P build strip. Weapon
/// readiness has no HUD: it glows on the held weapon (<see cref="WorldView"/>).
/// </summary>
public sealed class WaveHud
{
    public const float LowHp = 0.3f; // ui-ux §4 "lowHpFraction ~25–30%" (TBD: move to data with the HUD settings)
    private const double ShowAfterChange = 2.0, LagSeconds = 0.4, ChipSeconds = 2.0;

    private readonly CanvasLayer _layer;
    private readonly UiCanvas _canvas;
    private readonly WorldView _view;
    private World? _w;
    private double _time;
    private readonly float[] _lastHp = new float[SimConstants.MaxPlayers], _lagHp = new float[SimConstants.MaxPlayers];
    private readonly double[] _changedAt = new double[SimConstants.MaxPlayers], _lagUntil = new double[SimConstants.MaxPlayers];
    private bool _wasInBreak;
    private readonly HashSet<string>[] _setsAtBreak = [[], [], [], []];
    private readonly HashSet<int>[] _evolvedAtBreak = [[], [], [], []];
    private readonly (string Text, string Icon, bool Struck, double Until)[] _chip = new (string, string, bool, double)[SimConstants.MaxPlayers];

    public bool Visible { get; set; } = true;

    /// <summary>
    /// A contextual hint in a player's own panel (Q-168 (b); N1 Issue 24 H1, interactions.md §16.7): an element glyph and
    /// a line from <c>presentation/hints.json</c>. Never pauses; one per panel at a time (a newer one replaces it).
    /// </summary>
    private readonly (string? Text, string? Element, double Until, double Seconds)[] _hint = new (string?, string?, double, double)[SimConstants.MaxPlayers];

    /// <summary>Show a hint in player <paramref name="p"/>'s panel for <paramref name="seconds"/>.</summary>
    public void ShowHint(int p, string? elementTag, string text, double seconds)
    {
        if (p >= 0 && p < _hint.Length) _hint[p] = (text, elementTag, _time + seconds, seconds);
    }

    /// <summary>The hint now showing in a player's panel, or null (probes and tests).</summary>
    public string? HintText(int p) => p >= 0 && p < _hint.Length && _hint[p].Text != null && _time < _hint[p].Until ? _hint[p].Text : null;

    /// <summary>The M3 objective block, boss block, banners and markers (ui-ux §11–§14).</summary>
    public ObjectiveHud Objectives { get; }

    /// <summary>Top centre fallback text for scenes without a wave (set by the client each frame; "" hides it).</summary>
    public string Objective { get; set; } = "";

    /// <summary>The objective's progress 0–1 for the bar under it (−1 hides the bar).</summary>
    public float ObjectiveProgress { get; set; } = -1f;

    /// <summary>Setting "Build strip": Auto (1P on, 2P+ off) / On / Off.</summary>
    public bool? BuildStrip { get; set; }

    public WaveHud(Node parent, WorldView view)
    {
        _view = view;
        Objectives = new ObjectiveHud(view);
        _layer = new CanvasLayer { Layer = 2 };
        parent.AddChild(_layer);
        _canvas = new UiCanvas(Paint) { Center = false }; // the HUD anchors to the window's own edges (5% safe zone)
        _layer.AddChild(_canvas);
    }

    public void Update(World? w, double delta)
    {
        _time += delta;
        _w = w;
        _layer.Visible = Visible && w != null;
        if (w == null) return;
        Objectives.Update(w, delta);
        bool inBreak = w.InBreak;
        if (inBreak && !_wasInBreak) Snapshot(w);
        if (!inBreak && _wasInBreak) Recap(w);
        _wasInBreak = inBreak;
        for (int p = 0; p < SimConstants.MaxPlayers; p++)
        {
            if (!w.IsActive(p)) continue;
            float hp = w.Hp(p);
            if (MathF.Abs(hp - _lastHp[p]) > 0.01f)
            {
                _changedAt[p] = _time;
                if (hp < _lastHp[p]) { _lagHp[p] = MathF.Max(_lagHp[p], _lastHp[p]); _lagUntil[p] = _time + LagSeconds; }
            }
            _lastHp[p] = hp;
            if (_time > _lagUntil[p]) _lagHp[p] = MathF.Max(hp, _lagHp[p] - w.MaxHp(p) * 2f * (float)delta); // then drains
        }
        _canvas.QueueRedraw();
    }

    private void Snapshot(World w)
    {
        for (int p = 0; p < SimConstants.MaxPlayers; p++)
        {
            _setsAtBreak[p] = [.. w.ActiveSetBonuses(p)];
            _evolvedAtBreak[p] = [.. Enumerable.Range(0, w.WeaponCount(p)).Select(i => w.WeaponAt(p, i).Weapon).Where(x => IsEvolved(w, x))];
        }
    }

    /// <summary>At most one chip per player (user: "very minimal"): a set OFF beats a new Evolved weapon, which beats a set ON.</summary>
    private void Recap(World w)
    {
        for (int p = 0; p < SimConstants.MaxPlayers; p++)
        {
            _chip[p] = default;
            if (!w.IsActive(p)) continue;
            var now = new HashSet<string>(w.ActiveSetBonuses(p));
            string? off = _setsAtBreak[p].FirstOrDefault(k => !now.Contains(k));
            string? on = now.FirstOrDefault(k => !_setsAtBreak[p].Contains(k));
            int evolved = Enumerable.Range(0, w.WeaponCount(p)).Select(i => w.WeaponAt(p, i).Weapon).FirstOrDefault(x => IsEvolved(w, x) && !_evolvedAtBreak[p].Contains(x), -1);
            double until = _time + ChipSeconds;
            if (off != null) _chip[p] = (SetName(w, off), G.Star, true, until);
            else if (evolved >= 0) _chip[p] = (w.Content.WeaponList[evolved].Display, G.Evolved, false, until);
            else if (on != null) _chip[p] = (SetName(w, on), G.Star, false, until);
        }
    }

    private static string SetName(World w, string key)
    {
        // Keys are "strain/myo#2".
        string[] parts = key.Split('#');
        string display = w.Content.StrainList.FirstOrDefault(s => s.Id == parts[0])?.Display ?? parts[0];
        return $"{display} {parts[1]}";
    }

    private static bool IsEvolved(World w, int weapon) => Ui.IsEvolved(w.Content.WeaponList[weapon].Tags);

    // ------------------------------------------------------------------ drawing

    // The corner panel grows with the text size (ui-ux §20.7.4): 18% × 9% at 100%, 20% × 10% at 115%, 22% × 11% at 130%.
    private static float CornerW => 236 * (1f + (Ui.TextScale - 1f) * 0.65f);
    private static float CornerH => 72 * (1f + (Ui.TextScale - 1f) * 0.75f);

    /// <summary>The four corner panels inside the 5% safe zone of the actual window (ui-ux §1), not of a centred 16:10 box.</summary>
    private static Vector2 CornerAt(UiCanvas c, int corner)
    {
        Vector2 d = c.DesignSize;
        float mx = MathF.Round(d.X * 0.05f), my = MathF.Round(d.Y * 0.05f);
        bool right = corner % 2 == 1, bottom = corner >= 2;
        return new Vector2(right ? d.X - mx - CornerW : mx, bottom ? d.Y - my - CornerH : my);
    }

    private void Paint(UiCanvas c)
    {
        if (_w is not World w) return;
        bool breakOpen = w.InBreak;
        // In-world bars first (under the HUD), nearer players (lower on screen) drawn last so they sit on top.
        if (!breakOpen)
            foreach (int p in Enumerable.Range(0, SimConstants.MaxPlayers).Where(w.IsActive).OrderBy(p => _view.PlayerPosition(p).Z))
                InWorldBar(c, w, p);
        if (!breakOpen)
        {
            VolumeDraw(c, w);
            ObjectiveZonesDraw(c, w);
            ReviveHud.Markers(c, w, _view.Camera, _view.PlayerPosition); // M5 Issue 2: 2P+ revive markers
            if (TintingFeatures(w)) Identity(c, w); // the tint recolours bodies: ring + shape on top (§2)
            HurtHud.Paint(c, w, _view); // what hit you, from where, for how much (H3)
        }
        if (w.Wave != null) Objectives.Paint(c, w); // in a break: only the wave-end banner, before the break panels open
        else if (Objective.Length > 0)
        {
            // Top centre of the window, with a 2 px shadow so it reads on any floor.
            float ow = Ui.Width(Objective, 26, Ui.Bold);
            var op = new Vector2((c.DesignSize.X - ow) / 2, MathF.Round(c.DesignSize.Y * 0.05f));
            Ui.Text(c, op + new Vector2(0, 2), Objective, 26, Ui.Shadow, Ui.Bold);
            Ui.Text(c, op, Objective, 26, Ui.Txt, Ui.Bold);
            if (ObjectiveProgress >= 0f)
            {
                // A thin progress bar under the line (M3 Issue 3; ui-ux §11 refines it).
                float bw = MathF.Max(ow, 220f), bx = (c.DesignSize.X - bw) / 2, by = op.Y + 36;
                c.DrawRect(new Rect2(bx, by, bw, 6), Ui.ScrimBar);
                c.DrawRect(new Rect2(bx, by, bw * Math.Clamp(ObjectiveProgress, 0f, 1f), 6), Ui.Txt);
            }
        }
        int n = w.Setup.PlayerCount;
        for (int p = 0; p < SimConstants.MaxPlayers; p++)
        {
            if (!w.IsActive(p)) continue;
            Vector2 at = CornerAt(c, n == 1 ? 0 : p);
            Corner(c, w, p, at);
            bool top = p < 2 || n == 1;
            float y = top ? at.Y + CornerH + 8 : at.Y - 44;
            if (n == 1 && (BuildStrip ?? true)) { BuildStripDraw(c, w, p, new Vector2(at.X, at.Y + CornerH + 8)); y += 46; }
            else if (n > 1 && BuildStrip == true) BuildStripDraw(c, w, p, new Vector2(at.X, top ? at.Y + CornerH + 8 : at.Y - 46));
            Chip(c, p, new Vector2(at.X, y));
            if (n == 1 && Objectives.LastLifeChip) LastLife(c, new Vector2(at.X, y));
            if (!breakOpen) Hint(c, p, new Vector2(at.X, top ? y + 44 : y - 8), top);
        }
    }

    private static void LastLife(CanvasItem c, Vector2 at)
    {
        var r = new Rect2(at, new Vector2(150, 34));
        Ui.Box(c, r, Ui.Panel with { A = 0.85f }, Ui.Txt2, 1.5f, 5);
        Ui.TextMid(c, at, 34, "LAST LIFE", 22, Ui.Txt, Ui.Bold, r.Size.X, HorizontalAlignment.Center);
    }

    private void Corner(CanvasItem c, World w, int p, Vector2 at)
    {
        var r = new Rect2(at, new Vector2(CornerW, CornerH));
        Color pc = Ui.PlayerColor(p);
        bool isOut = w.IsOut(p);
        Ui.Box(c, r, Ui.Panel with { A = 0.78f }, null, 0, 4);
        c.DrawRect(new Rect2(r.Position, new Vector2(4, r.Size.Y)), isOut ? Ui.Off : pc);
        float x = at.X + 12;
        Ui.Draw(c, Ui.Shape(p), new Vector2(x, at.Y + 9), 20, isOut ? Ui.Off : pc);
        string name = w.Character(p)?.Display ?? $"P{p + 1}";
        if (name.Contains('"')) name = name.Split('"')[1];
        string right = isOut ? (w.ReviveProgress(p) > 0f ? "REVIVING" : "OUT") : w.IsGod(p) ? $"GOD · Lv {w.Level(p)}" : $"Lv {w.Level(p)}";
        float rw = Ui.Width(right, 22);
        float pipW = w.Setup.PlayerCount == 1 && w.Run != null ? 26 : 0;
        Ui.Text(c, new Vector2(r.End.X - 10 - rw, at.Y + 5), right, 22, Ui.Txt2);
        Ui.Text(c, new Vector2(x + 26, at.Y + 5), name, 22, isOut ? Ui.Off : Ui.Txt, Ui.Bold, r.End.X - 18 - rw - pipW - (x + 26));
        if (pipW > 0) ObjectiveHud.Pip(c, w, new Vector2(r.End.X - 10 - rw - pipW, at.Y + 3)); // solo second wind (§14)
        float hp = w.Hp(p), max = MathF.Max(1f, w.MaxHp(p));
        bool low = !isOut && hp / max <= LowHp;
        float pulse = low ? A11y.Pulse(_time, 0.3f) : 1f;
        float row = at.Y + Ui.Pitch(33); // the HP / currency row follows the text size
        var bar = new Rect2(x, row + 7, 96, 12);
        c.DrawRect(bar, Ui.BarTrack);
        c.DrawRect(new Rect2(bar.Position, new Vector2(bar.Size.X * Math.Clamp(_lagHp[p] / max, 0f, 1f), bar.Size.Y)), Theme.C(UiTokens.HudLag) with { A = 0.6f });
        c.DrawRect(new Rect2(bar.Position, new Vector2(bar.Size.X * Math.Clamp(hp / max, 0f, 1f), bar.Size.Y)), isOut ? Ui.Off : Ui.Txt with { A = pulse });
        if (low && A11y.ReducedMotion) Hatch(c, new Rect2(bar.Position, new Vector2(bar.Size.X * Math.Clamp(hp / max, 0f, 1f), bar.Size.Y))); // static warning (§20.7.3)
        float hpEnd = bar.End.X + 8 + Ui.Text(c, new Vector2(bar.End.X + 8, row), isOut ? "–" : MathF.Ceiling(hp).ToString("0", System.Globalization.CultureInfo.InvariantCulture), 22, Ui.Txt, Ui.Bold);
        int picks = w.PendingPicks(p).Count;
        string picksText = picks > 0 ? $"⇧{picks}" : "";
        float picksW = picks > 0 ? Ui.Width(picksText, 22, Ui.Bold) + 8 : 0;
        float cx = MathF.Max(r.End.X - 84 - (Ui.TextScale > 1f ? picksW : 0), hpEnd + 10); // never under the HP number
        Ui.Draw(c, G.Coin, new Vector2(cx, row + 6), 16, Ui.Txt);
        float curEnd = cx + 20 + Ui.Text(c, new Vector2(cx + 20, row), w.Currency(p).ToString(System.Globalization.CultureInfo.InvariantCulture), 22, Ui.Txt);
        if (picks > 0) Ui.Text(c, new Vector2(MathF.Max(r.End.X - 8 - Ui.Width(picksText, 22, Ui.Bold), curEnd + 6), row), picksText, 22, Ui.Txt, Ui.Bold);
        // A 3 px XP line along the bottom edge (level progress; M2 Issue 3).
        c.DrawRect(new Rect2(r.Position.X + 4, r.End.Y - 3, (r.Size.X - 4) * Math.Clamp(w.Xp(p) / MathF.Max(1f, w.XpToNext(p)), 0f, 1f), 3), Ui.Txt2 with { A = 0.6f });
    }

    /// <summary>
    /// <c>renderer/volume</c> arena features (ADR-0004 §6, N1 Issue 6; the Escape gas, M3 Issue 8): on areas tinted, warned
    /// areas (the next step's band) outlined (ui-ux §11 refines it). Colours from the kind's look.
    /// </summary>
    private readonly Vector3[] _quad3 = new Vector3[4];
    private readonly Vector2[] _quad2 = new Vector2[4], _ring5 = new Vector2[5];

    private void VolumeDraw(UiCanvas c, World w)
    {
        Camera3D cam = _view.Camera;
        void Area(Evolve.Core.Encounters.ObjectiveArea a, Color fill, Color edge)
        {
            _quad3[0] = new(a.MinX, 0.05f, -a.MinY); _quad3[1] = new(a.MaxX, 0.05f, -a.MinY);
            _quad3[2] = new(a.MaxX, 0.05f, -a.MaxY); _quad3[3] = new(a.MinX, 0.05f, -a.MaxY);
            foreach (Vector3 v in _quad3) if (cam.IsPositionBehind(v)) return;
            for (int i = 0; i < 4; i++) _quad2[i] = _ring5[i] = c.ToDesign(cam.UnprojectPosition(_quad3[i]));
            _ring5[4] = _ring5[0];
            if (fill.A > 0f) c.DrawColoredPolygon(_quad2, fill);
            c.DrawPolyline(_ring5, edge, 3f, true);
        }
        static Color C(float[] v) => Theme.Rgba(v, Ui.White); // feature looks are data (presentation/arena-features)
        foreach (ArenaFeature f in w.Features)
            if (f.Solid && _view.FeatureRenderer(f.Kind) == FeatureRenderers.Volume)
                Area(f.Area, C(_view.FeatureLook(f.Kind).Fill), C(_view.FeatureLook(f.Kind).Edge));
        foreach (ArenaFeature f in w.Features)
            if (f.Warned && _view.FeatureRenderer(f.Kind) == FeatureRenderers.Volume)
                Area(f.Area, Colors.Transparent, C(_view.FeatureLook(f.Kind).WarningEdge));
        // Wall segments are drawn in the world, as force fields with height (WorldView.FeatureWalls.cs, 2026-11-17).
    }

    /// <summary>True while an on volume or wall feature tints bodies (gas, doors).</summary>
    private bool TintingFeatures(World w)
    {
        foreach (ArenaFeature f in w.Features)
            if (f.Solid && _view.FeatureRenderer(f.Kind) is FeatureRenderers.Volume or FeatureRenderers.WallSegment) return true;
        return false;
    }

    /// <summary>Each up player's identity ring and shape, drawn over world tints (gas, doors) so colour + shape survive.</summary>
    private void Identity(UiCanvas c, World w)
    {
        Camera3D cam = _view.Camera;
        for (int p = 0; p < SimConstants.MaxPlayers; p++)
        {
            if (!w.IsActive(p) || w.IsOut(p)) continue;
            Vector3 body = _view.PlayerPosition(p);
            if (cam.IsPositionBehind(body)) continue;
            Color pc = Ui.PlayerColor(p);
            const int seg = 24;
            var ring = new Vector2[seg + 1];
            for (int i = 0; i <= seg; i++)
            {
                float a = i * MathF.Tau / seg;
                ring[i] = c.ToDesign(cam.UnprojectPosition(new Vector3(body.X + MathF.Cos(a) * 0.7f, 0.06f, body.Z + MathF.Sin(a) * 0.7f)));
            }
            c.DrawPolyline(ring, Ui.ScrimBreak, 5f, true);
            c.DrawPolyline(ring, pc, 3f, true);
            Vector2 head = c.ToDesign(cam.UnprojectPosition(body + new Vector3(0, 1.25f, 0)));
            Ui.Draw(c, Ui.Shape(p), head - new Vector2(9, 18), 18, pc);
        }
    }

    /// <summary>Objective zones (Hold, M3 Issue 6): a ring on the floor with a fill arc for the meter (ui-ux §11 refines it).</summary>
    private void ObjectiveZonesDraw(UiCanvas c, World w)
    {
        Camera3D cam = _view.Camera;
        foreach (Evolve.Core.Encounters.ObjectiveZone z in w.ObjectiveZones)
        {
            const int seg = 40;
            var ring = new Vector2[seg + 1];
            bool behind = false;
            for (int i = 0; i <= seg; i++)
            {
                float a = i * MathF.Tau / seg;
                var at = new Vector3(z.X + MathF.Cos(a) * z.Radius, 0.05f, -(z.Y + MathF.Sin(a) * z.Radius));
                behind |= cam.IsPositionBehind(at);
                ring[i] = c.ToDesign(cam.UnprojectPosition(at));
            }
            if (behind) continue;
            Color full = z.Fill >= 1f ? Theme.C(UiTokens.HudZone) with { A = 0.9f } : Ui.White with { A = 0.55f };
            c.DrawPolyline(ring, full, 3f, true);
            int filled = (int)MathF.Round(seg * Math.Clamp(z.Fill, 0f, 1f));
            if (filled >= 2) c.DrawPolyline(ring[..(filled + 1)], Theme.C(UiTokens.HudZone), 7f, true);
        }
    }

    private void InWorldBar(UiCanvas c, World w, int p)
    {
        if (w.IsOut(p)) return; // the revive marker replaces it
        float hp = w.Hp(p), max = MathF.Max(1f, w.MaxHp(p));
        bool low = hp / max <= LowHp;
        var gauge = w.MechanicView(p);
        bool showGauge = gauge is Evolve.Core.Characters.MechanicView g && (g.Gauge > 0.001f || g.Active);
        bool showHp = hp < max - 0.01f || _time - _changedAt[p] < ShowAfterChange || low; // Auto: hidden at full HP
        if (!showHp && !showGauge) return;
        Camera3D cam = _view.Camera;
        Vector3 body = _view.PlayerPosition(p);
        Vector3 head = body + new Vector3(0, 0.95f, 0), feet = body with { Y = 0f };
        if (cam.IsPositionBehind(head)) return;
        Vector2 top = c.ToDesign(cam.UnprojectPosition(head)), bottom = c.ToDesign(cam.UnprojectPosition(feet));
        float playerH = MathF.Max(8f, bottom.Y - top.Y);
        float width = Math.Clamp(0.88f * playerH, 42f, 64f);
        float y = top.Y - 6f - 8f;
        if (y < 8f) y = bottom.Y + 14f; // flips under the feet ring at the screen top
        Color pc = Ui.PlayerColor(p);
        if (showHp)
        {
            var r = new Rect2(top.X - width / 2, y, width, 8);
            c.DrawRect(r, Ui.ScrimHud);
            c.DrawRect(r, pc, false, 1.5f);
            var inner = new Rect2(r.Position + new Vector2(2, 2), r.Size - new Vector2(4, 4));
            c.DrawRect(new Rect2(inner.Position, new Vector2(inner.Size.X * Math.Clamp(_lagHp[p] / max, 0f, 1f), inner.Size.Y)), Theme.C(UiTokens.HudLag) with { A = 0.7f });
            float alpha = low ? A11y.Pulse(_time, 0.3f) : 1f;
            c.DrawRect(new Rect2(inner.Position, new Vector2(inner.Size.X * Math.Clamp(hp / max, 0f, 1f), inner.Size.Y)), Ui.Txt with { A = alpha });
            for (int q = 1; q < 4; q++) c.DrawLine(inner.Position + new Vector2(inner.Size.X * q / 4f, 0), inner.Position + new Vector2(inner.Size.X * q / 4f, inner.Size.Y), Ui.ScrimBar, 1f);
            y += 10;
        }
        if (showGauge && gauge is Evolve.Core.Characters.MechanicView m)
        {
            var r = new Rect2(top.X - width / 2, y, width, 5);
            c.DrawRect(r, Ui.ScrimHud);
            c.DrawRect(r, Ui.Txt2, false, 1f);
            // Warning / vent blink at 2.5 Hz (under 3 Hz, §20.7.2); flash reduction: steady (warning = orange + hatching,
            // vent = white + "VENT").
            bool steady = A11y.FlashReduction, blink = A11y.Blink(_time);
            A11y.Flash("heat-gauge", 0.001f, 1f, m.Active || m.Warning ? (steady ? 0f : (float)A11y.BlinkHz) : 0f);
            Color fill = m.Active ? (steady || blink ? Ui.Focus : Theme.C(UiTokens.HudVent)) : m.Warning && blink && !steady ? Ui.Focus : Theme.C(UiTokens.HudVent);
            var gaugeFill = new Rect2(r.Position + new Vector2(1, 1), new Vector2((r.Size.X - 2) * Math.Clamp(m.Active ? 1f : m.Gauge, 0f, 1f), 3));
            c.DrawRect(gaugeFill, fill);
            if (steady && m.Warning && !m.Active) Hatch(c, gaugeFill);
            if (steady && m.Active) Ui.Text(c, new Vector2(r.End.X + 6, r.Position.Y - 10), "VENT", 20, Ui.Txt, Ui.Bold);
            float notch = r.Position.X + r.Size.X * 0.8f;
            c.DrawLine(new Vector2(notch, r.Position.Y - 2), new Vector2(notch, r.End.Y + 2), Ui.Txt, 1.5f);
        }
    }

    private void Hint(CanvasItem c, int p, Vector2 at, bool top)
    {
        var h = _hint[p];
        if (h.Text == null || _time >= h.Until) return;
        double left = h.Until - _time;
        float a = (float)Math.Clamp(Math.Min(left, h.Seconds - left) / 0.25, 0, 1);
        const int fs = 22;
        const float maxW = 360f;
        List<string> lines = Ui.Wrap(h.Text, fs, maxW - 52, 4);
        float lh = Ui.Pitch(fs) + 6, hgt = lines.Count * lh + 16;
        var r = new Rect2(new Vector2(at.X, top ? at.Y : at.Y - hgt), new Vector2(maxW, hgt));
        Ui.Box(c, r, Ui.Panel with { A = 0.85f * a }, Ui.PlayerColor(p) with { A = a }, 1.5f, 5);
        if (h.Element != null) Ui.Element(c, h.Element, new Vector2(r.Position.X + 10, r.Position.Y + 8), 26);
        for (int i = 0; i < lines.Count; i++)
            Ui.Text(c, new Vector2(r.Position.X + 44, r.Position.Y + 8 + i * lh), lines[i], fs, Ui.Txt with { A = a });
    }

    private void Chip(CanvasItem c, int p, Vector2 at)
    {
        var chip = _chip[p];
        if (chip.Text == null || _time >= chip.Until) return;
        double left = chip.Until - _time;
        float a = (float)Math.Clamp(Math.Min(left, ChipSeconds - left) / 0.2, 0, 1); // 0.2 s fades
        float w = Ui.Width(chip.Text, 24, Ui.Bold) + 54;
        var r = new Rect2(at, new Vector2(w, 36));
        Ui.Box(c, r, Ui.Panel with { A = 0.8f * a }, Ui.PlayerColor(p) with { A = a }, 1.5f, 5);
        Ui.Draw(c, chip.Icon, new Vector2(at.X + 10, at.Y + 7), 22, Ui.Txt with { A = a });
        if (chip.Struck) c.DrawLine(new Vector2(at.X + 8, at.Y + 30), new Vector2(at.X + 34, at.Y + 6), Ui.Txt with { A = a }, 2.5f);
        Ui.TextMid(c, new Vector2(at.X + 42, at.Y), 36, chip.Text + (chip.Struck ? " off" : ""), 24, Ui.Txt with { A = a }, Ui.Bold);
    }

    private static void BuildStripDraw(CanvasItem c, World w, int p, Vector2 at)
    {
        var occupied = new HashSet<string>(Ui.BodySlots.Where(s => w.ImplantIn(p, s) != null));
        float x = at.X;
        Ui.BodySlot(c, new Vector2(x, at.Y), 36, null, occupied);
        x += 36;
        var chips = new List<string>();
        foreach (StrainDef s in w.Content.StrainList)
        {
            int count = w.StrainCount(p, s.Tag);
            if (count == 0) continue;
            int sets = w.ActiveSetBonuses(p).Count(k => k.StartsWith(s.Id + "#", StringComparison.Ordinal));
            chips.Add($"{s.Display} {count}{new string('★', sets)}");
        }
        if (chips.Count > 0) Ui.Text(c, new Vector2(x, at.Y + 6), string.Join(" · ", chips), 22, Ui.Txt with { A = 0.6f });
    }

    /// <summary>2 px diagonal hatching over a fill: the static warning look (reduced motion / flash reduction, §20.7.2–3).</summary>
    private static void Hatch(CanvasItem c, Rect2 r)
    {
        if (r.Size.X <= 0 || r.Size.Y <= 0) return;
        var dark = Ui.Black with { A = 0.55f };
        for (float x = r.Position.X - r.Size.Y; x < r.End.X; x += 5f)
        {
            float x0 = MathF.Max(x, r.Position.X), x1 = MathF.Min(x + r.Size.Y, r.End.X);
            if (x1 <= x0) continue;
            c.DrawLine(new Vector2(x0, r.End.Y - (x0 - x)), new Vector2(x1, r.End.Y - (x1 - x)), dark, 1.5f);
        }
    }
}
