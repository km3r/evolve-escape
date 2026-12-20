using System;
using System.Collections.Generic;
using Evolve.Core.Profile;
using Evolve.Ui;
using Evolve.Ui.Router;
using Godot;

namespace Evolve.Client.Ui;

/// <summary>
/// Settings › ACCESSIBILITY (ui-ux §20.7.1, M4 Issue 9): screen shake, flash reduction, reduced motion and text size,
/// each with a live preview of the focused row in the pane on the right. GENERAL keeps the §18.5 layout; LB/RB pages.
/// </summary>
public sealed partial class MainMenu
{
    private const int SettingsTabHit = 5000;
    private double _previewAt;

    /// <summary>The two page tabs next to the title (x 300–700, y 28–68; focus as Help topics).</summary>
    private void SettingsTabs(UiCanvas c)
    {
        float x = 300;
        for (int i = 0; i < GameSettings.Pages.Length; i++)
        {
            string label = GameSettings.Pages[i];
            float w = Ui.Width(label, 22, Ui.Bold) + 32;
            var r = new Rect2(x, 28, w, 40);
            bool on = i == _setPage;
            if (on) Ui.Box(c, r, Ui.Card, Ui.Txt, 2, 5);
            else Ui.Frame(c, r, Ui.Rule, 1, 5);
            Ui.TextMid(c, r.Position, r.Size.Y, label, 22, on ? Ui.Txt : Ui.Txt2, Ui.Bold, w, HorizontalAlignment.Center);
            _hits.Add((r, SettingsTabHit + i, 0));
            x += w + 12;
        }
    }

    private void PaintAccessibility(UiCanvas c)
    {
        Ui.Text(c, new Vector2(38, 24), "SETTINGS", 36, Ui.Txt, Ui.Bold);
        SettingsTabs(c);
        c.DrawLine(new Vector2(38, 88), new Vector2(1242, 88), Ui.Rule, 1);
        // Rows x 38–718 (680 × 48), pitch 56; headings 22 px Off; label 26 px at x 62; ◀ value ▶ x 470–694.
        float y = 104;
        string group = "";
        for (int i = 0; i < Rows.Count; i++)
        {
            SettingDef d = Rows[i];
            if (d.Group != group)
            {
                group = d.Group;
                Ui.Text(c, new Vector2(50, y), group, 22, Ui.Off, Ui.Bold);
                y += 32;
            }
            var r = new Rect2(38, y, 680, 48);
            y += 56;
            bool on = i == _row;
            if (on)
            {
                Ui.Box(c, r, Ui.Card, Ui.Txt, 2, 6);
                Ui.TextMid(c, new Vector2(44, r.Position.Y), 48, "▸", 22, Ui.Txt, Ui.Bold);
            }
            _hits.Add((r, i, 0));
            Ui.TextMid(c, new Vector2(LabelX(44, 62), r.Position.Y), 48, d.Label, 26, on ? Ui.Txt : Ui.Txt2, on ? Ui.Bold : null, 390);
            float my = r.Position.Y + 24;
            bool canL = _settings.CanStep(d.Key, -1), canR = _settings.CanStep(d.Key, +1);
            Arrow(c, new Vector2(484, my), -1, on && canL ? Ui.Txt : Ui.Off);
            Arrow(c, new Vector2(680, my), +1, on && canR ? Ui.Txt : Ui.Off);
            _hits.Add((new Rect2(458, r.Position.Y, 52, 48), i, -1));
            _hits.Add((new Rect2(654, r.Position.Y, 52, 48), i, +1));
            Color vc = on ? Ui.Txt : Ui.Txt2;
            Ui.TextMid(c, new Vector2(502, r.Position.Y), 44, _settings.Label(d.Key), 26, vc, Ui.Bold, 160, HorizontalAlignment.Center);
            if (d.Kind == SettingKind.Percent) Ui.Bar(c, new Rect2(522, r.Position.Y + 40, 120, 3), _settings.Fraction(d.Key), vc);
        }
        // Help line y 664 (+ the reduced-motion note about shake), coming later y 704.
        SettingDef focused = Rows[Math.Clamp(_row, 0, Rows.Count - 1)];
        string help = focused.Help + (focused.Key == GameSettings.ReducedMotion && _settings.On(GameSettings.ReducedMotion) ? " Screen shake is set separately (above)." : "");
        Ui.Text(c, new Vector2(38, 664), help, 24, Ui.Txt2, null, 1204);
        Ui.Text(c, new Vector2(38, 704), "Coming later: " + string.Join(" · ", GameSettings.ComingLater), 22, Ui.Off, null, 1204);
        HintBar(c, [("↑↓", "Move"), ("◀▶", "Change"), ("LB", ""), ("RB", "Page"), ("B", "Back")]);
        _hits.Add((new Rect2(900, 744, 342, 32), -2, 0));
        Preview(c, focused.Key);
    }

    /// <summary>How many lines the focused row's preview draws (the self-test's "it builds" check; drawing needs a frame).</summary>
    private int PreviewLines() => PreviewText(Rows[Math.Clamp(_row, 0, Rows.Count - 1)].Key).Count;

    private List<string> PreviewText(string key) => key switch
    {
        GameSettings.Shake => ["Screen shake " + _settings.Label(GameSettings.Shake), "Change it to feel the new strength."],
        GameSettings.FlashReduction => ["Enemy hit", "Slam strike", "Shock status"],
        GameSettings.ReducedMotion => ["Damage numbers", "Panels sliding in"],
        _ => ["P1 Baseline · Lv 4", "Ricochet Rounds", "Sell this weapon? You lose its fusion progress."],
    };

    /// <summary>The preview pane (x 750–1242, y 104–700): a live sample of the focused row at the current settings.</summary>
    private void Preview(UiCanvas c, string key)
    {
        var pane = new Rect2(750, 104, 492, 596);
        Vector2 shake = Vector2.Zero;
        if (_time < _shakeUntil)
        {
            float k = (float)((_shakeUntil - _time) / 0.3) * _settings.Fraction(GameSettings.Shake) * 8f; // the pane shakes (§20.7.1)
            shake = new Vector2(MathF.Sin((float)_time * 90f), MathF.Cos((float)_time * 70f)) * k;
        }
        pane.Position += shake;
        Ui.Box(c, pane, Ui.Panel, Ui.Rule, 1, 6);
        Vector2 o = pane.Position;
        Ui.Text(c, o + new Vector2(16, 12), "PREVIEW", 22, Ui.Off, Ui.Bold);
        double t = (_time - _previewAt) % 2.0; // a 2 s loop
        List<string> text = PreviewText(key);
        switch (key)
        {
            case GameSettings.Shake:
                Ui.Text(c, o + new Vector2(16, 60), text[0], 26, Ui.Txt, Ui.Bold, pane.Size.X - 32);
                Ui.Text(c, o + new Vector2(16, 100), text[1], 24, Ui.Txt2, null, pane.Size.X - 32);
                MiniArena(c, new Rect2(o + new Vector2(16, 160), new Vector2(pane.Size.X - 32, 300)));
                break;
            case GameSettings.FlashReduction:
                for (int i = 0; i < 3; i++)
                {
                    Vector2 m = o + new Vector2(90 + i * 156, 260);
                    FlashSample(c, i, m, t);
                    Ui.Text(c, new Vector2(m.X - 74, m.Y + 80), text[i], 22, Ui.Txt2, null, 148, HorizontalAlignment.Center);
                }
                Ui.Text(c, o + new Vector2(16, 480), A11y.FlashReduction ? "Flash reduction ON: tints, no strobes" : "Flash reduction OFF", 24, Ui.Txt, Ui.Bold, pane.Size.X - 32);
                break;
            case GameSettings.ReducedMotion:
                // A damage number: rise + scale pop, or in place with a 0.4 s fade.
                Vector2 dn = o + new Vector2(120, 300);
                float age = (float)t;
                if (age < 0.6f)
                {
                    float a = A11y.ReducedMotion ? Math.Clamp(1f - (age - 0.2f) / 0.4f, 0f, 1f) : 1f - (age / 0.6f) * (age / 0.6f);
                    float rise = A11y.ReducedMotion ? 0f : age * 80f;
                    int size = A11y.ReducedMotion ? 36 : (int)(36 * (1f + 0.3f * MathF.Max(0f, 1f - age * 8f)));
                    Ui.Text(c, dn - new Vector2(0, rise), "128", size, Ui.Txt with { A = a }, Ui.Bold);
                }
                Ui.Text(c, new Vector2(dn.X - 70, o.Y + 400), text[0], 22, Ui.Txt2, null, 180, HorizontalAlignment.Center);
                // A panel sliding in from the right, or a 0.15 s fade.
                var panel = new Rect2(o + new Vector2(280, 220), new Vector2(180, 140));
                float k2 = (float)Math.Clamp(t / (A11y.ReducedMotion ? 0.15 : 0.3), 0, 1);
                if (A11y.ReducedMotion) Ui.Box(c, panel, Ui.Card with { A = k2 }, Ui.Txt2 with { A = k2 }, 1, 6);
                else
                {
                    float ease = 1f - (1f - k2) * (1f - k2);
                    Ui.Box(c, new Rect2(panel.Position + new Vector2((1f - ease) * 140f, 0), panel.Size), Ui.Card with { A = ease }, Ui.Txt2, 1, 6);
                }
                Ui.Text(c, new Vector2(panel.Position.X - 10, o.Y + 400), text[1], 22, Ui.Txt2, null, 200, HorizontalAlignment.Center);
                Ui.Text(c, o + new Vector2(16, 480), A11y.ReducedMotion ? "Reduced motion ON" : "Reduced motion OFF", 24, Ui.Txt, Ui.Bold, pane.Size.X - 32);
                break;
            default:
                // Text size: a 1P corner panel, a 2P shop card and a modal line at the chosen size.
                var corner = new Rect2(o + new Vector2(16, 56), new Vector2(300, 96));
                Ui.Box(c, corner, Ui.Panel with { A = 0.9f }, Ui.PlayerColor(0), 2, 6);
                Ui.Draw(c, G.Circle, corner.Position + new Vector2(10, 10), 18, Ui.PlayerColor(0));
                Ui.Text(c, corner.Position + new Vector2(34, 6), text[0], 22, Ui.Txt, Ui.Bold, corner.Size.X - 44);
                Ui.Bar(c, new Rect2(corner.Position + new Vector2(10, 50), new Vector2(150, 12)), 0.7f, Ui.Txt);
                Ui.Text(c, corner.Position + new Vector2(170, 42), "84", 22, Ui.Txt, Ui.Bold);
                Ui.Draw(c, G.Coin, corner.Position + new Vector2(214, 48), 16, Ui.Txt);
                Ui.Text(c, corner.Position + new Vector2(234, 42), "126", 22, Ui.Txt);
                var card = new Rect2(o + new Vector2(16, 176), new Vector2(220, 236));
                Ui.Box(c, card, Ui.CardItem, Ui.CardLine, 1, 6);
                Ui.Draw(c, G.Item, card.Position + new Vector2(12, 12), 22, Ui.Txt);
                float ny = card.Position.Y + 120;
                foreach (string line in Ui.Wrap(text[1], 26, card.Size.X - 24, 2, Ui.Bold)) { Ui.Text(c, new Vector2(card.Position.X + 12, ny), line, 26, Ui.Txt, Ui.Bold, card.Size.X - 24); ny += Ui.LineH(26); }
                Ui.Draw(c, G.Coin, new Vector2(card.Position.X + 12, card.End.Y - 34), 20, Ui.Txt);
                Ui.Text(c, new Vector2(card.Position.X + 38, card.End.Y - 8 - Ui.LineH(24)), "45", 24, Ui.Txt, Ui.Bold);
                var modal = new Rect2(o + new Vector2(16, 436), new Vector2(pane.Size.X - 32, 136));
                Ui.Box(c, modal, Ui.ModalBg, Ui.CardLine, 1, 6);
                float my2 = modal.Position.Y + 12;
                foreach (string line in Ui.Wrap(text[2], 24, modal.Size.X - 32, 3)) { Ui.Text(c, new Vector2(modal.Position.X + 16, my2), line, 24, Ui.Txt); my2 += Ui.LineH(24); }
                break;
        }
    }

    /// <summary>A small arena for the shake preview: floor grid, three enemies, a player.</summary>
    private static void MiniArena(CanvasItem c, Rect2 r)
    {
        Ui.Box(c, r, Theme.C(UiTokens.SurfacePreview), Ui.Rule, 1, 6);
        for (float x = r.Position.X + 30; x < r.End.X; x += 40) c.DrawLine(new Vector2(x, r.Position.Y + 2), new Vector2(x, r.End.Y - 2), Theme.C(UiTokens.PreviewGrid), 1);
        for (float y = r.Position.Y + 30; y < r.End.Y; y += 40) c.DrawLine(new Vector2(r.Position.X + 2, y), new Vector2(r.End.X - 2, y), Theme.C(UiTokens.PreviewGrid), 1);
        Ui.Draw(c, G.Circle, r.GetCenter() - new Vector2(12, 12), 24, Ui.PlayerColor(0));
        for (int i = 0; i < 3; i++) c.DrawCircle(r.Position + new Vector2(80 + i * 130, 70 + (i % 2) * 150), 12, Theme.C(UiTokens.PreviewBody));
    }

    /// <summary>
    /// One flash sample (the preview obeys the flash rules itself): 0 = an enemy hit (white for 2 frames, or a 35% tint),
    /// 1 = a slam strike (white, or light hostile #FF8FA6), 2 = a Shock status (a 2.7 Hz glow, or steady + jitter).
    /// </summary>
    private static void FlashSample(CanvasItem c, int kind, Vector2 m, double t)
    {
        var body = Theme.C(UiTokens.PreviewBody);
        var hostile = Theme.C(UiTokens.Hostile);
        var shock = Theme.C(UiTokens.PreviewShock);
        switch (kind)
        {
            case 0:
                bool hit = t is >= 0.5 and < 0.5 + 2.0 / 60.0 || t is >= 1.4 and < 1.4 + 2.0 / 60.0;
                float f = hit ? A11y.Flash("preview-hit", 0.003f, A11y.FlashReduction ? 0.35f : 1f, 0f) : 0f;
                c.DrawCircle(m, 30, body.Lerp(Ui.White, f));
                break;
            case 1:
                double since = t - 1.0;
                c.DrawArc(m, 56, 0, Mathf.Tau, 40, Theme.C(UiTokens.PreviewFlashRing), 4, true);
                c.DrawArc(m, 52, 0, Mathf.Tau, 40, Theme.C(UiTokens.PreviewFlashInner), 2, true); // the inner line, kept all along
                if (since is >= 0 and < 2.0 / 60.0)
                    c.DrawCircle(m, 50, A11y.FlashReduction ? Theme.C(UiTokens.PreviewFlashSoft) : Ui.White);
                else if (since is >= 0 and < 0.2) c.DrawCircle(m, 50, hostile with { A = 0.75f * (1f - (float)since / 0.2f) });
                else c.DrawCircle(m, 50, hostile with { A = 0.1f + 0.2f * (float)Math.Clamp(t, 0, 1) });
                c.DrawCircle(m, 16, body);
                break;
            default:
                float glow = A11y.FlashReduction ? 0.9f : 0.75f + 0.25f * MathF.Sin((float)t * 17f);
                Vector2 jitter = A11y.FlashReduction && !A11y.ReducedMotion ? new Vector2(MathF.Sin((float)t * 40f), MathF.Cos((float)t * 33f)) * 1.5f : Vector2.Zero;
                c.DrawCircle(m + jitter, 30, body.Lerp(shock, 0.6f * glow));
                Ui.Draw(c, G.Shock, m + jitter - new Vector2(12, 12), 24, Ui.White);
                break;
        }
    }
}
