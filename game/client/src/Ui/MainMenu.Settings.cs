using System;
using System.Collections.Generic;
using Evolve.Client.Ui.Kit;
using Evolve.Core.Profile;
using Evolve.Ui;
using Evolve.Ui.Router;
using Godot;
using static Evolve.Client.Ui.Kit.Kit;

namespace Evolve.Client.Ui;

/// <summary>
/// Settings › ACCESSIBILITY (ui-ux §20.7.1, M4 Issue 9): screen shake, flash reduction, reduced motion and text size,
/// each with a live preview of the focused row in the pane on the right. GENERAL keeps the §18.5 layout; LB/RB pages.
/// </summary>
public sealed partial class MainMenu
{
    private const int SettingsTabHit = 5000;
    private double _previewAt;

    /// <summary>The title row with the page tabs next to the title (x 300–760). Returns the body's top.</summary>
    private float SettingsHeader(UiCanvas c, string note)
    {
        float top = Header(c, "SETTINGS", note, X1 - 760 - S5);
        var r = new Rect2(300, Top + (MathF.Max(48, Line(TTitle)) - TabsH) / 2, 460, TabsH);
        string[] pages = GameSettings.Pages;
        var tabs = new List<TabItem>();
        for (int i = 0; i < pages.Length; i++)
        {
            tabs.Add(new TabItem(pages[i], "", i == _setPage ? TabState.Current : TabState.Available));
            _hits.Add((new Rect2(r.Position.X + i * r.Size.X / pages.Length, r.Position.Y, r.Size.X / pages.Length, r.Size.Y), SettingsTabHit + i, 0));
        }
        Tabs(c, r, tabs, Ui.Txt);
        return top;
    }

    /// <summary>Rows x 38–720 in their groups, the focused row's live preview on the right.</summary>
    private void PaintAccessibility(UiCanvas c, float top)
    {
        const float w = 720 - X0;
        float y = top, rh = MathF.Max(48, StepperH), hb = SettingsFooter(c);
        for (int i = 0; i < Rows.Count; i++)
        {
            if (i == 0 || Rows[i].Group != Rows[i - 1].Group) y += Caps(c, new Vector2(X0, y), Rows[i].Group, w) + S1;
            SettingRow(c, new Rect2(X0, y, w, rh), i);
            y += rh + S2;
        }
        SettingDef focused = Rows[Math.Clamp(_row, 0, Rows.Count - 1)];
        string help = focused.Help + focused.Key switch
        {
            GameSettings.ReducedMotion when _settings.On(GameSettings.ReducedMotion) => " Screen shake is set separately (above).",
            GameSettings.TextScale when _settings.Get(GameSettings.TextScale) == "130" => " With 3–4 players it stops at 115%.", // Q-182
            _ => "",
        };
        float hy = HelpLine(c, help, hb);
        HintBar(c, [("↑↓", "Move"), ("◀▶", "Change"), ("LB", ""), ("RB", "Page"), ("B", "Back")]);
        _hits.Add((new Rect2(900, Bottom - HintH, X1 - 900, HintH), -2, 0));
        Preview(c, focused.Key, new Rect2(752, top, X1 - 752, hy - S3 - top));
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

    /// <summary>The preview pane: a live sample of the focused row at the current settings.</summary>
    private void Preview(UiCanvas c, string key, Rect2 pane)
    {
        Vector2 shake = Vector2.Zero;
        if (_time < _shakeUntil)
        {
            float k = (float)((_shakeUntil - _time) / 0.3) * _settings.Fraction(GameSettings.Shake) * 8f; // the pane shakes (§20.7.1)
            shake = new Vector2(MathF.Sin((float)_time * 90f), MathF.Cos((float)_time * 70f)) * k;
        }
        pane.Position += shake;
        PanelFrame(c, pane);
        Vector2 o = pane.Position;
        float px = o.X + S4, pw = pane.Size.X - 2 * S4, py = o.Y + S3;
        py += Caps(c, new Vector2(px, py), "PREVIEW · " + Rows[Math.Clamp(_row, 0, Rows.Count - 1)].Label.ToUpperInvariant() + " " + _settings.Label(key).ToUpperInvariant(), pw) + S2;
        double t = (_time - _previewAt) % 2.0; // a 2 s loop
        List<string> text = PreviewText(key);
        switch (key)
        {
            case GameSettings.Shake:
                Ui.Text(c, new Vector2(px, py), text[1], TBody, Ui.Txt2, null, pw);
                MiniArena(c, new Rect2(px, o.Y + 160, pw, 300));
                break;
            case GameSettings.FlashReduction:
                for (int i = 0; i < 3; i++)
                {
                    Vector2 m = o + new Vector2(90 + i * 156, 260);
                    FlashSample(c, i, m, t);
                    Ui.Text(c, new Vector2(m.X - 74, m.Y + 80), text[i], TMin, Ui.Txt2, null, 148, HorizontalAlignment.Center);
                }
                Ui.Text(c, new Vector2(px, py), A11y.FlashReduction ? "Tints, no strobes" : "Full flashes", TBody, Ui.Txt2, null, pw);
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
                Ui.Text(c, new Vector2(dn.X - 70, o.Y + 400), text[0], TMin, Ui.Txt2, null, 190, HorizontalAlignment.Center);
                // A panel sliding in from the right, or a 0.15 s fade.
                var panel = new Rect2(o + new Vector2(280, 220), new Vector2(180, 140));
                float k2 = (float)Math.Clamp(t / (A11y.ReducedMotion ? 0.15 : 0.3), 0, 1);
                if (A11y.ReducedMotion) Ui.Box(c, panel, Ui.Card with { A = k2 }, Ui.Txt2 with { A = k2 }, 1, 6);
                else
                {
                    float ease = 1f - (1f - k2) * (1f - k2);
                    Ui.Box(c, new Rect2(panel.Position + new Vector2((1f - ease) * 140f, 0), panel.Size), Ui.Card with { A = ease }, Ui.Txt2, 1, 6);
                }
                Ui.Text(c, new Vector2(panel.Position.X - 10, o.Y + 400), text[1], TMin, Ui.Txt2, null, 200, HorizontalAlignment.Center);
                Ui.Text(c, new Vector2(px, py), A11y.ReducedMotion ? "Fades in place" : "Moves and slides", TBody, Ui.Txt2, null, pw);
                break;
            default:
                // Text size: a player's line, a shop card, its hints and a modal's words, all at the chosen size.
                Ui.Draw(c, G.Circle, new Vector2(px, py + (Line(TLabel) - IconMin) / 2), IconMin, Ui.PlayerColor(0));
                Ui.Text(c, new Vector2(px + IconMin + S2, py), text[0], TLabel, Ui.Txt, Ui.Bold, pw - IconMin - S2);
                py += Line(TLabel) + S2;
                Vector2 card = new(220, CardMin(220).Y);
                Card(c, new Rect2(px, py, card.X, card.Y), CardKind.Item, CardState.None, text[1], 45);
                py += card.Y + S3;
                Kit.Kit.HintBar(c, new Rect2(px, py, pw, HintH), [("A", "Buy"), ("Y", "Details"), ("B", "Back")], Kb);
                py += HintH + S3;
                TextBlock(c, new Rect2(px, py, pw, pane.End.Y - S3 - py), text[2], TBody, Ui.Txt);
                break;
        }
    }

    /// <summary>A small arena for the shake preview: floor grid, three enemies, a player.</summary>
    private static void MiniArena(CanvasItem c, Rect2 r)
    {
        Ui.Box(c, r, Theme.C(UiTokens.SurfacePreview), Ui.Rule, Hair, RMd);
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
