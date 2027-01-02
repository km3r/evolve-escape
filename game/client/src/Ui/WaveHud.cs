using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Evolve.Core.Content;
using Evolve.Core.Simulation;
using Evolve.Ui;
using Godot;
using static Evolve.Client.Ui.Kit.Kit;
using ChipKind = Evolve.Client.Ui.Kit.ChipKind;

namespace Evolve.Client.Ui;

/// <summary>
/// The in-wave HUD (mockups.md §3, S.4, approved 2026-12-22): corner panels (shape + Pn, HP number and bar, currency,
/// queued picks, XP line), an in-world HP bar over each hurt character with the character gauge under it, one wave-intro
/// recap chip per player when a set bonus or an Evolved weapon changed in the break, and the build strip when its setting
/// is on. Weapon readiness has no HUD: it glows on the held weapon (<see cref="WorldView"/>).
/// </summary>
public sealed class WaveHud
{
    /// <summary>Trailer capture (<c>--trailer</c>): draw only what sits in the arena (health bars, zones, revive markers), nothing pinned to the screen.</summary>
    internal static bool WorldOnly;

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

    /// <summary>Setting "Build strip" (off by default, S-c): each player's strains and body slots by their panel.</summary>
    public bool BuildStrip { get; set; }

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

    // The corner panel grows with the text size (mockups.md §3): 236 × 80 at 100%, 282 × 92 at 130%.
    private static float CornerW => MathF.Round(236 + (Ui.TextScale - 1f) * 153);
    private static float CornerH => MathF.Round(80 + (Ui.TextScale - 1f) * 40);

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
        using var text = Ui.TextFor(w.Setup.PlayerCount); // Q-182: 130% shows as 115% at 3–4P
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
            float ow = Ui.Width(Objective, Kit.Kit.TLabel, Ui.Bold);
            var op = new Vector2((c.DesignSize.X - ow) / 2, MathF.Round(c.DesignSize.Y * 0.05f));
            Ui.Text(c, op + new Vector2(0, 2), Objective, Kit.Kit.TLabel, Ui.Shadow, Ui.Bold);
            Ui.Text(c, op, Objective, Kit.Kit.TLabel, Ui.Txt, Ui.Bold);
            if (ObjectiveProgress >= 0f)
            {
                // A thin progress bar under the line (M3 Issue 3; ui-ux §11 refines it).
                float bw = MathF.Max(ow, 220f), bx = (c.DesignSize.X - bw) / 2, by = op.Y + 36;
                c.DrawRect(new Rect2(bx, by, bw, 6), Ui.ScrimBar);
                c.DrawRect(new Rect2(bx, by, bw * Math.Clamp(ObjectiveProgress, 0f, 1f), 6), Ui.Txt);
            }
        }
        if (WorldOnly) return;
        int n = w.Setup.PlayerCount;
        for (int p = 0; p < SimConstants.MaxPlayers; p++)
        {
            bool left = n > 1 && p < n && w.HasLeft(p);
            if (!w.IsActive(p) && !left) continue;
            Vector2 at = CornerAt(c, n == 1 ? 0 : p);
            Corner(c, w, p, at, left);
            if (left) continue;
            // Under a top panel, over a bottom one: the build strip (setting), the recap / LAST LIFE chip, the hint.
            bool top = p < 2 || n == 1, right = n > 1 && p % 2 == 1;
            float y = top ? at.Y + CornerH + S2 : at.Y - S2;
            void Place(float w0, float h, Action<Vector2> draw)
            {
                draw(new Vector2(right ? at.X + CornerW - w0 : at.X, top ? y : y - h));
                y += top ? h + S2 : -h - S2;
            }
            if (BuildStrip) Place(CornerW, 36, v => BuildStripDraw(c, w, p, v));
            if (n == 1 && Objectives.LastLifeChip) Place(ChipWidth("LAST LIFE"), ChipH, v => Chip(c, v, ChipKind.Status, "LAST LIFE"));
            else if (_chip[p].Text is string recap && _time < _chip[p].Until)
            {
                string words = recap + (_chip[p].Struck ? " off" : "");
                Place(ChipWidth(words, _chip[p].Icon), ChipH, v =>
                {
                    Chip(c, v, ChipKind.Status, words, _chip[p].Icon);
                    if (_chip[p].Struck) c.DrawLine(v + new Vector2(S2 - 2, ChipH - 4), v + new Vector2(S2 + IconMin + 2, 4), Ui.Txt, 2.5f);
                });
            }
            if (!breakOpen && w.WaveRoll(p) is ModifierDef roll) // The Gambler's bonus, all wave long
            {
                string words = BreakSections.Describe(w.Content, roll);
                Place(ChipWidth(words), ChipH, v => Chip(c, v, ChipKind.Status, words));
            }
            if (!breakOpen) Hint(c, p, Place);
        }
    }

    /// <summary>
    /// A corner panel (mockups.md §3 HudPanel): owner bar, shape + Pn, currency and queued picks; HP number over its maximum
    /// and the bar (or OUT / REVIVING with the channel in the reviver's colour, or LEFT); the XP line along the bottom.
    /// </summary>
    private void Corner(CanvasItem c, World w, int p, Vector2 at, bool left)
    {
        var r = new Rect2(at, new Vector2(CornerW, CornerH));
        Color pc = Ui.PlayerColor(p);
        bool gone = left || w.IsOut(p);
        Ui.Box(c, r, Ui.Panel with { A = 0.78f }, null, 0, RMd);
        c.DrawRect(new Rect2(r.Position, new Vector2(4, r.Size.Y)), gone ? Ui.LineIdle : pc);
        float x = r.Position.X + 12, y = r.Position.Y + 6, lh = Line(TMin), rowH = Line(TLabel);
        Ui.Draw(c, Ui.Shape(p), new Vector2(x, y + (lh - IconMin) / 2), IconMin, gone ? Ui.Txt2 : pc);
        float tx = x + IconMin + S1;
        tx += Ui.Text(c, new Vector2(tx, y), $"P{p + 1}", TMin, gone ? Ui.Txt2 : Ui.Txt, Ui.Bold) + S2;
        if (left)
        {
            Ui.TextMid(c, new Vector2(x, y + lh + 2), rowH, "LEFT", TLabel, Ui.Txt2, Ui.Bold);
            return;
        }
        if (w.Setup.PlayerCount == 1 && w.Run != null) { ObjectiveHud.Pip(c, w, new Vector2(tx, y + lh / 2 - 13)); tx += 20 + S2; } // solo second wind (§14)
        if (w.IsGod(p)) Ui.Text(c, new Vector2(tx, y), "GOD", TMin, Ui.Txt2, Ui.Bold); // debug console only
        string money = w.Currency(p).ToString("#,0", CultureInfo.InvariantCulture);
        float mx = r.End.X - 8 - Ui.Width(money, TMin, Ui.Bold);
        Ui.Text(c, new Vector2(mx, y), money, TMin, Ui.Txt, Ui.Bold);
        mx -= S1 + IconMin;
        Ui.Draw(c, G.Money, new Vector2(mx, y + (lh - IconMin) / 2), IconMin, Ui.Txt2);
        if (w.PendingPicks(p).Count is int picks and > 0)
        {
            string up = $"⇧{picks}";
            Ui.Text(c, new Vector2(mx - S2 - Ui.Width(up, TMin, Ui.Bold), y), up, TMin, Ui.Txt, Ui.Bold);
        }
        y += lh + 2;
        if (gone)
        {
            float ox = x + Ui.TextMid(c, new Vector2(x, y), rowH, "OUT", TLabel, Ui.Txt, Ui.Bold) + S2;
            if (w.ReviveProgress(p) is float progress and > 0f)
            {
                ox += Ui.TextMid(c, new Vector2(ox, y), rowH, "REVIVING", TMin, Ui.Txt2, Ui.Bold) + S2;
                int by = Enumerable.Range(0, SimConstants.MaxPlayers).FirstOrDefault(q => (w.Revivers(p) & (1 << q)) != 0, -1);
                Meter(c, new Rect2(ox, y + rowH / 2 - 4, MathF.Max(8, r.End.X - 8 - ox), 8), progress, by >= 0 ? Ui.PlayerColor(by) : Ui.Txt2);
            }
        }
        else
        {
            float hp = w.Hp(p), max = MathF.Max(1f, w.MaxHp(p)), share = Math.Clamp(hp / max, 0f, 1f);
            bool low = hp / max <= LowHp;
            string of = "/" + MathF.Ceiling(max).ToString("0", CultureInfo.InvariantCulture);
            float hw = Ui.TextMid(c, new Vector2(x, y), rowH, MathF.Ceiling(hp).ToString("0", CultureInfo.InvariantCulture), TLabel, Ui.Txt, Ui.Bold);
            Ui.TextMid(c, new Vector2(x + hw + 2, y), rowH, of, TMin, Ui.Txt2);
            float bx = x + hw + 2 + Ui.Width(of, TMin) + S2;
            var bar = new Rect2(bx, y + rowH / 2 - 5, r.End.X - 8 - bx, 10);
            Meter(c, bar, Math.Clamp(_lagHp[p] / max, 0f, 1f), Theme.C(UiTokens.HudLag) with { A = 0.6f });
            var fill = new Rect2(bar.Position, new Vector2(bar.Size.X * share, bar.Size.Y));
            c.DrawRect(fill, Ui.Txt);
            if (low)
            {
                if (A11y.ReducedMotion) Hatch(c, fill); // static warning (§20.7.3)
                Ui.Frame(c, r, Ui.Txt.Lerp(pc, 0.5f) with { A = A11y.ReducedMotion ? 1f : A11y.Pulse(_time, 0.3f) }, FocusW, RMd);
            }
        }
        c.DrawRect(new Rect2(r.Position.X + 4, r.End.Y - 3, (r.Size.X - 4) * Math.Clamp(w.Xp(p) / MathF.Max(1f, w.XpToNext(p)), 0f, 1f), 3), gone ? Ui.Txt2 : pc);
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

    /// <summary>The first-element hint by the panel: 360 px at every count, at most 3 lines, one icon, never "…" (S.4).</summary>
    private void Hint(CanvasItem c, int p, Action<float, float, Action<Vector2>> place)
    {
        var h = _hint[p];
        if (h.Text == null || _time >= h.Until) return;
        double left = h.Until - _time;
        float a = (float)Math.Clamp(Math.Min(left, h.Seconds - left) / 0.25, 0, 1);
        const float w = 360;
        float tx = h.Element != null ? S2 + IconMin + S2 : S2;
        Ui.Block b = Ui.Layout(h.Text, TMin, w - tx - S2, Line(TMin) * 3 + 1, null, 3);
        place(w, b.Height + S2, at =>
        {
            Ui.Box(c, new Rect2(at, new Vector2(w, b.Height + S2)), Ui.Tooltip with { A = 0.85f * a }, null, 0, RSm);
            if (h.Element != null) Ui.Element(c, h.Element, at + new Vector2(S2, S1 + (Line(TMin) - IconMin) / 2), IconMin);
            Ui.Draw(c, at + new Vector2(tx, S1), b, Ui.Txt with { A = a }, w - tx - S2);
        });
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
        if (chips.Count > 0) Ui.Text(c, new Vector2(x, at.Y + 6), string.Join(" · ", chips), Kit.Kit.TMin, Ui.Txt with { A = 0.6f });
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
