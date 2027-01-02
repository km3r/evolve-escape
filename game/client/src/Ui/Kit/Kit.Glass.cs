using System;
using Evolve.Ui;
using Godot;

namespace Evolve.Client.Ui.Kit;

// The tank look (Q-265 (b), user 2027-01-01): menus and shared screens are made of the specimen tanks' parts. A row is a
// tank on its side: a dark cap at each end, a thin bright rim, glass between. The one you're on lights up, with dark words.
// A panel is a tank standing up. In a fight, and inside a player's own panel, the plain dark parts stay.

public static partial class Kit
{
    private static readonly Color GlassTop = Theme.C(UiTokens.GlassTop), GlassBottom = Theme.C(UiTokens.GlassBottom), GlassRim = Theme.C(UiTokens.GlassRim),
        GlassCap = Theme.C(UiTokens.GlassCap), GlassLit = Theme.C(UiTokens.GlassLit), GlassLine = Theme.C(UiTokens.GlassLine);

    private static readonly StyleBoxFlat Cap_ = new() { AntiAliasing = true };
    private static readonly StyleBoxFlat Glow_ = new() { AntiAliasing = true, DrawCenter = false };

    /// <summary>How wide a row's cap is at each end: words and chips start inside it.</summary>
    public static float TankCap(float rowH) => MathF.Min(20, MathF.Round(rowH * 0.4f));

    /// <summary>A list row (<see cref="ListRow"/>) as a tank: what every menu's rows are.</summary>
    public static void TankRow(CanvasItem c, Rect2 r, string label, string value = "", bool focus = false, bool disabled = false, string reason = "")
    {
        TankBody(c, r, focus, disabled);
        float pad = TankCap(r.Size.Y) + S2, vw = value.Length > 0 ? MathF.Min(Ui.Width(value, TLabel, Ui.Bold), r.Size.X * 0.4f) + S2 : 0;
        string text = disabled && reason.Length > 0 ? $"{label} · {reason}" : label;
        Color words = disabled ? Ui.Txt2 : focus ? GlassInk : Ui.Txt;
        Ui.TextMid(c, r.Position + new Vector2(pad, 0), r.Size.Y, text, TLabel, words, Ui.Bold, r.Size.X - 2 * pad - vw);
        if (vw > 0) Ui.TextMid(c, new Vector2(r.End.X - pad - vw + S2, r.Position.Y), r.Size.Y, value, TLabel, focus ? GlassInk : Ui.Txt2, Ui.Bold, vw - S2 + 0.5f, HorizontalAlignment.Right);
    }

    /// <summary>Words on a lit tank.</summary>
    private static Color GlassInk => Theme.C(UiTokens.Ink);

    /// <summary>A tank lying down: glass between two capped ends. Lit: you're on it (a white frame too, as everywhere). A disabled one you're on gets the frame without the light.</summary>
    private static void TankBody(CanvasItem c, Rect2 r, bool lit, bool disabled = false)
    {
        float cap = TankCap(r.Size.Y);
        int round = (int)MathF.Min(RLg + 2, r.Size.Y / 2);
        bool on = lit && !disabled;
        if (on)
        {
            Glow_.SetCornerRadiusAll(round);
            Glow_.ShadowColor = GlassLit with { A = 0.35f };
            Glow_.ShadowSize = 12;
            c.DrawStyleBox(Glow_, r);
        }
        var glass = new Rect2(r.Position.X + cap, r.Position.Y, r.Size.X - 2 * cap, r.Size.Y);
        Gradient(c, glass, on ? Ui.White : GlassTop, on ? GlassLit : GlassBottom);
        if (on) Ui.Probe?.Cover(c, glass);
        Color rim = on ? Ui.White : disabled ? GlassLine with { A = GlassLine.A * 0.5f } : GlassLine;
        c.DrawLine(glass.Position, new Vector2(glass.End.X, glass.Position.Y), rim, 1);
        c.DrawLine(new Vector2(glass.Position.X, glass.End.Y), glass.End, rim, 1);
        Color ends = on ? GlassInk : disabled ? GlassCap with { A = 0.5f } : GlassCap;
        EndCap(c, new Rect2(r.Position, new Vector2(cap, r.Size.Y)), round, ends, left: true);
        EndCap(c, new Rect2(r.End.X - cap, r.Position.Y, cap, r.Size.Y), round, ends, left: false);
        Color ring = on ? Ui.White : disabled ? GlassLine : GlassRim;
        c.DrawRect(new Rect2(r.Position.X + cap - 3, r.Position.Y, 3, r.Size.Y), ring);
        c.DrawRect(new Rect2(r.End.X - cap, r.Position.Y, 3, r.Size.Y), ring);
        if (lit) Ui.Frame(c, r.Grow(2), Ui.Focus, FocusW, round + 2);
    }

    private static void EndCap(CanvasItem c, Rect2 r, int round, Color col, bool left)
    {
        Cap_.BgColor = col;
        Cap_.CornerRadiusTopLeft = Cap_.CornerRadiusBottomLeft = left ? round : 0;
        Cap_.CornerRadiusTopRight = Cap_.CornerRadiusBottomRight = left ? 0 : round;
        c.DrawStyleBox(Cap_, r);
    }

    private static void Gradient(CanvasItem c, Rect2 r, Color top, Color bottom) =>
        c.DrawPolygon([r.Position, new Vector2(r.End.X, r.Position.Y), r.End, new Vector2(r.Position.X, r.End.Y)], [top, top, bottom, bottom]);

    /// <summary>
    /// A tank standing up, for a shared panel: a dark lid of <paramref name="lid"/> px (the title goes on it), a bright rim, glass,
    /// and a dark base. <paramref name="owner"/>: whose it is (the pause card), on the rims. The glass is nearly solid, so words read over a fight.
    /// </summary>
    public static void TankPanel(CanvasItem c, Rect2 r, float lid = 10, Color? owner = null)
    {
        const float foot = 10, over = 5; // the lid and base stand out a little, as the tanks' do
        Color rim = owner ?? GlassRim;
        Ui.Box(c, r, Theme.C(UiTokens.GlassPanel), owner ?? GlassLine, owner != null ? FrameW : Hair, 0);
        Gradient(c, new Rect2(r.Position.X + 2, r.Position.Y + lid, r.Size.X - 4, MathF.Min(140, r.Size.Y - lid - foot)), GlassTop with { A = 0.5f }, GlassTop with { A = 0f });
        Ui.Box(c, new Rect2(r.Position.X - over, r.Position.Y - 2, r.Size.X + 2 * over, lid + 2), GlassCap, null, 0, (int)MathF.Min(RMd, lid / 2));
        Ui.Box(c, new Rect2(r.Position.X - over, r.End.Y - foot + 2, r.Size.X + 2 * over, foot), GlassCap, null, 0, 5);
        c.DrawRect(new Rect2(r.Position.X - over + 2, r.Position.Y + lid - 1, r.Size.X + 2 * over - 4, 3), rim);
        c.DrawRect(new Rect2(r.Position.X - over + 2, r.End.Y - foot, r.Size.X + 2 * over - 4, 3), rim);
    }

    /// <summary>A reading pane beside a list (Lab, Codex, Settings preview): its lid and base stand just outside <paramref name="r"/>, so the words keep their room.</summary>
    public static void TankPane(CanvasItem c, Rect2 r) => TankPanel(c, r.GrowIndividual(0, 9, 0, 9));

    /// <summary>A shared window (<see cref="Modal"/>, centred) as a tank: the title on the lid. Returns the body rectangle.</summary>
    public static Rect2 TankModal(CanvasItem c, Rect2 r, string title)
    {
        float th = Line(TLabel) + S2;
        TankPanel(c, r, th + S2);
        Ui.Text(c, r.Position + new Vector2(S4, S2), title, TLabel, Ui.Txt, Ui.Bold, r.Size.X - 2 * S4);
        return new Rect2(r.Position + new Vector2(S4, th + S4), new Vector2(r.Size.X - 2 * S4, r.Size.Y - th - S4 - S4));
    }

    /// <summary>The game's name over the scene: lit from behind like the tanks, with a hard shadow under it.</summary>
    public static void GlowText(CanvasItem c, Vector2 pos, float h, string s, int size, float maxW = -1)
    {
        int px = Ui.Scaled(size);
        while (maxW > 0 && px > 24 && Ui.Bold.GetStringSize(s, HorizontalAlignment.Left, -1, px).X > maxW) px--;
        var at = new Vector2(pos.X, pos.Y + (h - Ui.Bold.GetHeight(px)) / 2 + Ui.Bold.GetAscent(px));
        for (int k = 3; k >= 1; k--) c.DrawStringOutline(Ui.Bold, at, s, HorizontalAlignment.Left, -1, px, k * 8, GlassLit with { A = 0.05f });
        c.DrawString(Ui.Bold, at + new Vector2(0, MathF.Max(3, px / 18f)), s, HorizontalAlignment.Left, -1, px, GlassInk);
        Ui.TextMid(c, pos, h, s, size, Ui.Txt, Ui.Bold, maxW);
    }
}
