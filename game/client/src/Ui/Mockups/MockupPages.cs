using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;
using Evolve.Client.Ui.Kit;
using Evolve.Ui;
using Evolve.Ui.Kit;
using Godot;
using static Evolve.Client.Ui.Kit.Kit;

namespace Evolve.Client.Ui.Mockups;

/// <summary>
/// The all-screens redesign mock-ups (N1 Issue 22; spec: docs/design/ui/mockups.md, ui-ux-designer). Each screen is a
/// full-screen gallery page (<c>--gallery mockups --gallery-page mockup/&lt;id&gt;[:sub]</c>) composed from the Issue 21 kit
/// (<see cref="Kit.Kit"/>) and tokens only, with the fake data of <c>game/fixtures/ui-mockups/mockups.json</c>. Gallery
/// only: no game screen draws these. Where the spec names a gap (§13.3), a part that already has a static draw routine
/// calls it and is captioned "legacy draw"; anything else is a dashed <c>line.idle</c> placeholder named "GAP: …" with
/// its content sketched from kit pieces, so the sheets show what N2 must build. Choices C1–C7 (§12) use the recommended
/// option; C3 and C4 also render their main alternative as a sub-page captioned "alt".
/// </summary>
public sealed partial class MockupPages
{
    /// <summary>Pulses and timers are frozen at this time so every shot is the same picture.</summary>
    private const double T = 0.3;

    private static readonly int[] One = [1], OneFour = [1, 4], OneTwoFour = [1, 2, 4], AllCounts = [1, 2, 3, 4], TwoFour = [2, 4], Two = [2];

    private readonly MockData D = MockData.Load();
    private Texture2D? _arena1, _arena4;
    private bool _arenaLoaded;

    /// <summary>Every mock-up page in spec order (§1–§11, page IDs of §13.1).</summary>
    public List<Gallery.FullPage> Pages() =>
    [
        // §1 Title and main menu
        Page("mockup/title", "TITLE", TitlePage, Sub("title: wordmark + press any button", One)),
        Page("mockup/menu", "MAIN MENU", MenuPage, Sub("home · P = devices connected (1 and 4) · C6 (a) empty right area", OneFour)),
        Page("mockup/menu-playtest", "PLAYTEST (dev only)", PlaytestPage, Sub("PLAYTEST list + TRY / WATCH FOR (light, kit port)", One)),
        // §2 Character select
        Page("mockup/select", "CHARACTER SELECT", SelectPage, Sub("join, pick, ready · 4P mixed states", OneFour), Sub(":2 launch-size roster (20 tiles × 96 px)", OneFour)),
        // §3 In-wave HUD
        Page("mockup/hud", "IN-WAVE HUD", HudPage, Sub("W3 Lockdown · corner panels, objective, world widgets", OneFour), Sub(":2 boss block (Lockdown AI sync)", OneFour),
            Sub(":3 wave intro + recap chips", OneFour)),
        // §4 Level-up and PICKS
        Page("mockup/break-picks", "BREAK · PICKS", PicksPage, Sub("PICKS · P2 implant replace confirm (4P)", OneTwoFour), Sub(":2 P2 replace confirm full size at 2P", Two)),
        // §5 The break
        Page("mockup/break-shop", "BREAK · SHOP", ShopPage, Sub("SHOP · 4 states (focus, detail modal, can't afford, loadout full)", AllCounts)),
        Page("mockup/break-build", "BREAK · BUILD + FUSION", BuildPage, Sub("BUILD · craft bracket, craft list, P2 fusion preview", OneFour)),
        Page("mockup/break-breakdown", "BREAK · BREAKDOWN", BreakdownPage, Sub("Breakdown page 1 (body figure) / pages per player", OneFour), Sub("breakdown:2 page 2 (weapons)", OneFour)),
        Page("mockup/break-trade", "BREAK · TRADE (Exchange)", TradePage, Sub("TRADE · composer, pool, request banner, blocked · C3 (a) glyph tabs when tight", TwoFour),
            Sub("alt: C3 (b) two tab rows", TwoFour)),
        Page("mockup/break-ready", "BREAK · READY", ReadyPage, Sub("READY · C2 (b) checklist · P3 nudged", OneFour), Sub(":2 C2 (a) today's one summary line (comparison)", OneFour)),
        Page("mockup/break-prep", "BREAK · PREP", PrepPage, Sub("PREP (before W1) · backdrop + top line", OneFour)),
        // §6 Vote
        Page("mockup/vote", "CHOICE-POINT VOTE", VotePage, Sub("vote board · 2 voted, 1 choosing, 1 later", OneFour), Sub(":2 last call", OneFour)),
        // §7 Pause, disconnect, playtest cards
        Page("mockup/pause", "PAUSE", PausePage, Sub("C4 (b) wide card + THIS WAVE pane", OneFour), Sub("alt: C4 (a) today's narrow card (comparison)", OneFour)),
        Page("mockup/pause-builds", "PAUSE · BUILDS", PauseBuildsPage, Sub("BUILDS: each player's Breakdown in their quadrant", OneTwoFour)),
        Page("mockup/pause-confirm", "PAUSE · CONFIRM", PauseConfirmPage, Sub("ABANDON confirm · irreversible hold + countdown", OneFour)),
        Page("mockup/disconnect", "DISCONNECT", DisconnectPage, Sub("controller dropped · hazard header · hold to continue", OneFour)),
        Page("mockup/playtest-note", "PLAYTEST CARDS (dev only)", PlaytestNotePage, Sub("NOTE card", OneFour), Sub("after-wave pulse survey (one column per player)", OneFour)),
        // §8 Results
        Page("mockup/results", "RESULTS", ResultsPage, Sub("1P win · C5 (b) RUN STATS block (sample) / 4P win columns", OneFour), Sub(":2 4P loss with a left slot", OneFour)),
        Page("mockup/results-unlock", "RESULTS · NEW UNLOCK", ResultsUnlockPage, Sub("NEW UNLOCK card", OneFour)),
        // §9–§11 Shared menu screens
        Page("mockup/menu-lab", "THE LAB", LabPage, Sub("SUBJECTS tab · pane with UNLOCK hold", One), Sub(":2 CHALLENGES tab", One)),
        Page("mockup/menu-settings", "SETTINGS", SettingsPage, Sub("GENERAL · rows option (a) · Reset hold", One), Sub(":2 ACCESSIBILITY · C7 (b) live preview pane", One)),
        Page("mockup/menu-help", "HELP", HelpPage, Sub("topic: Combine & fusion, page 1 / 2", One), Sub(":2 Controller › In a wave", One)),
    ];

    private static Gallery.SubPage Sub(string caption, int[] counts) => new(caption, counts);

    private static Gallery.FullPage Page(string id, string title, Action<UiCanvas, int, int> paint, params Gallery.SubPage[] subs) => new(id, title, subs, paint);

    // ================================================================== chrome grammar (§0.1)

    private const float X0 = 38, X1 = 1242, Top = 24, Bottom = 776;
    private static readonly Vector2 Canvas = new(Ui.W, Ui.H);

    /// <summary>The title row (x 38–1242, y 24–72): caps title left, context right; the 1 px rule under it. Returns the body top.</summary>
    private static float TitleRow(UiCanvas c, string title, string right = "", float x0 = X0, float x1 = X1)
    {
        float h = MathF.Max(48, Line(TTitle));
        float rw = right.Length > 0 ? MathF.Min(Ui.Width(right, TBody, Ui.Bold), (x1 - x0) * 0.5f) : 0;
        Ui.TextMid(c, new Vector2(x0, Top), h, title, TTitle, Ui.Txt, Ui.Bold, x1 - x0 - rw - S4);
        if (rw > 0) Ui.TextMid(c, new Vector2(x1 - rw, Top), h, right, TBody, Ui.Txt2, Ui.Bold, rw, HorizontalAlignment.Right);
        float ry = Top + h + 16;
        c.DrawLine(new Vector2(x0, ry), new Vector2(x1, ry), Ui.Rule, 1);
        return ry + 12;
    }

    /// <summary>The help line (type.body, text.2) ending at <paramref name="bottom"/> (y 728 by default). Returns its top.</summary>
    private static float HelpLine(UiCanvas c, string s, float bottom = 728, float x0 = X0, float x1 = X1)
    {
        float y = bottom - Line(TBody);
        Ui.Text(c, new Vector2(x0, y), s, TBody, Ui.Txt2, null, x1 - x0);
        return y;
    }

    private static float HintH => MathF.Max(32, Line(TMin) + 8);

    /// <summary>A hint bar ending at <paramref name="bottom"/> (y 744–776 by default). Returns its top.</summary>
    private static float HintRow(UiCanvas c, (string, string)[] hints, bool keyboard, float x0 = X0, float x1 = X1, float bottom = Bottom)
    {
        float h = HintH;
        HintBar(c, new Rect2(x0, bottom - h, x1 - x0, h), hints, keyboard);
        return bottom - h;
    }

    // ================================================================== gaps and legacy draws (§13.3)

    /// <summary>A dashed rectangle in <paramref name="col"/>.</summary>
    private static void Dashed(CanvasItem c, Rect2 r, Color col)
    {
        Vector2 a = r.Position, b = new(r.End.X, r.Position.Y), d = new(r.Position.X, r.End.Y), e = r.End;
        foreach ((Vector2 from, Vector2 to) in new[] { (a, b), (b, e), (e, d), (d, a) }) c.DrawDashedLine(from, to, col, 1.5f, 6f);
    }

    /// <summary>
    /// A gap placeholder (§13.3 builder rule): a dashed <c>line.idle</c> frame and "GAP: name" in type.min; <paramref name="lines"/>
    /// sketch its content (as many as fit). Returns the area under the label for a kit-piece sketch.
    /// </summary>
    private static Rect2 Gap(CanvasItem c, Rect2 r, string name, params string[] lines)
    {
        Dashed(c, r, GapLine);
        float x = r.Position.X + S2, w = r.Size.X - 2 * S2, y = r.Position.Y + S1;
        if (r.Size.Y >= Line(TMin) + S1)
        {
            Ui.Text(c, new Vector2(x, y), "GAP: " + name, TMin, Ui.Txt2, Ui.Bold, w);
            y += Line(TMin);
        }
        foreach (string line in lines)
        {
            if (y + Line(TMin) > r.End.Y + 0.5f) break;
            Ui.Text(c, new Vector2(x, y), line, TMin, Ui.Txt2, null, w);
            y += Line(TMin);
        }
        return new Rect2(x, y, w, MathF.Max(0, r.End.Y - y - S1));
    }

    /// <summary>A gap that is only its label on one line (small slots: a chip, a mark).</summary>
    /// <summary>The placeholder line: <c>line.idle</c>, or <c>text.2</c> over the arena backdrop (HUD), where line.idle doesn't show.</summary>
    [ThreadStatic] private static Color? _gapLine;
    private static Color GapLine => _gapLine ?? Ui.LineIdle;

    private static void GapInline(CanvasItem c, Rect2 r, string name)
    {
        Dashed(c, r, GapLine);
        Ui.TextMid(c, r.Position + new Vector2(S1, 0), r.Size.Y, name, TMin, Ui.Txt2, Ui.Bold, MathF.Max(8, r.Size.X - 2 * S1));
    }

    /// <summary>The "legacy draw" caption (§13.3): a status chip at the top-right corner of a region drawn by an existing static routine.</summary>
    private static void Legacy(CanvasItem c, Rect2 r, string what = "legacy draw")
    {
        float w = ChipWidth(what);
        Chip(c, new Vector2(r.End.X - w, r.Position.Y), ChipKind.Status, what);
    }

    // ================================================================== backdrops

    /// <summary>The full-screen grid backdrop (title, menu, Help, Settings, Lab, select, results, PREP).</summary>
    private static void Grid(UiCanvas c) => Backdrop(c, Canvas);

    /// <summary>A real Cellblock wave frame (captured with --no-hud; mockups.md §13.2), with <c>scrim.break</c> on top for later breaks.</summary>
    private void Arena(UiCanvas c, int players, bool scrim)
    {
        if (!_arenaLoaded)
        {
            _arenaLoaded = true;
            _arena1 = MockData.Texture("arena-1p.png");
            _arena4 = MockData.Texture("arena-4p.png");
        }
        Texture2D? t = players == 1 ? _arena1 ?? _arena4 : _arena4 ?? _arena1;
        if (t != null) c.DrawTextureRect(t, new Rect2(Vector2.Zero, Canvas), false);
        else Grid(c);
        if (scrim) c.DrawRect(new Rect2(-3000, -3000, Canvas.X + 6000, Canvas.Y + 6000), Ui.ScrimBreak);
    }

    // ================================================================== the cast (§0)

    private string Name(int p) => D.S($"cast.{p}.name");
    private string Short(int p) => D.S($"cast.{p}.short");
    private bool Kb(int p) => D.B($"cast.{p}.keyboard");

    /// <summary>The quadrant solver's layout for <paramref name="n"/> players on the 1280×800 canvas at the current text size.</summary>
    private static QuadrantLayout Quad(int n) => QuadrantSolver.Solve(n, Ui.W, Ui.H, Theme.Size("safe.menu", 0.03f), Ui.TextScale);

    private static Rect2 R(RectF r) => new(r.X, r.Y, r.W, r.H);

    /// <summary>The longest of the player's names that fits <paramref name="room"/> (full, first word, none: never "…").</summary>
    private static string FitName(string name, float room, int size, Font? f = null) =>
        Ui.Fits(name, size, room, f) ? name : Ui.Fits(name.Split(' ')[0], size, room, f) ? name.Split(' ')[0] : "";

    /// <summary>A player's select-column x (4 fixed columns of 295 at x 38 / 341 / 644 / 947, §2).</summary>
    private static Rect2 Column(int i, float y0, float y1) => new(X0 + i * 303, y0, 295, y1 - y0);

    private static CardKind Mode(string m) => m switch { "aimed" => CardKind.Aimed, "hybrid" => CardKind.Hybrid, _ => CardKind.Auto };

    private static string? ElementTag(JsonNode? w) => MockData.S(w?["element"]) is { Length: > 0 } e ? "element:" + e : null;

    /// <summary>
    /// An ElementMark (gap; legacy draw: <see cref="Ui.Element"/>): solid hex = the weapon's own element, hollow striped =
    /// filled by a mutation (round 3 U6).
    /// </summary>
    private static void ElementMark(CanvasItem c, string? tag, Vector2 pos, float s, bool filled) => Ui.Element(c, tag, pos, s, filled);

    /// <summary>A StrainMark (gap; legacy draw: <see cref="Ui.TagMark"/> ring + <see cref="Ui.Pips"/>). Returns the width.</summary>
    private float StrainMark(CanvasItem c, string name, int count, bool set, Vector2 pos, float s, bool pips = true)
    {
        string tag = "strain:" + name.ToLowerInvariant();
        if (Ui.Content?.StrainForTag(tag) != null) Ui.TagMark(c, tag, pos, s);
        else // a stress-fixture strain the content doesn't have: the same white ring + its fixture glyph
        {
            c.DrawArc(pos + new Vector2(s, s) * 0.5f, s * 0.5f - 1f, 0, Mathf.Tau, 24, Ui.Txt, MathF.Max(1.5f, s * 0.08f), true);
            if (D.StrainGlyph(name) is { Length: > 0 } g) Ui.Draw(c, g, pos + new Vector2(s, s) * 0.2f, s * 0.6f, Ui.Txt);
        }
        float w = s;
        if (pips) w += S1 + Ui.Pips(c, pos + new Vector2(s + S1, 0), s, Math.Min(count, 3), 3, Ui.Txt);
        if (set) { Ui.Draw(c, G.Star, pos + new Vector2(w + S1, (s - IconMin) / 2), IconMin, Ui.Txt); w += S1 + IconMin; }
        return w;
    }

    /// <summary>The 4 weapon tiles of a player (owned weapons, then empty slots).</summary>
    private void WeaponTiles(CanvasItem c, int p, Rect2 area, float gap, int focus = -1, int target = -1, bool shortNames = false)
    {
        List<JsonNode> ws = D.A($"weapons.{p}");
        Rect2[] cols = [.. QuadrantSolver.Columns(new RectF(area.Position.X, area.Position.Y, area.Size.X, area.Size.Y), 4, gap).Select(R)];
        for (int i = 0; i < 4; i++)
        {
            Rect2 r = cols[i];
            if (i >= ws.Count) { Tile(c, r, TileState.Empty); continue; }
            JsonNode w = ws[i];
            string name = MockData.S(w["name"]), sn = MockData.S(w["short"]);
            float room = r.Size.X - 2 * S2 - IconMin * 2 - 8;
            string shown = !shortNames && Ui.Fits(name, TLabel, room, Ui.Bold) ? name : sn;
            bool evolved = MockData.B(w["evolved"]);
            TileState st = i == focus ? TileState.Focus : i == target ? TileState.Target : TileState.Filled;
            Tile(c, r, st, shown, Mode(MockData.S(w["mode"])), MockData.I(w["tier"]), evolved, ElementTag(w));
            if (evolved) Ui.Frame(c, r.Grow(-3), Ui.Txt2, 1, RSm); // the Evolved double frame (design-system §7)
            // A filled element (given by a mutation) is the hollow striped hex over the kit's solid one (round 3 U6; legacy draw).
            if (ElementTag(w) is string el && MockData.B(w["filled"]))
            {
                var at = new Vector2(r.End.X - S2 - IconMin, r.Position.Y + S2 + (Line(TLabel) - IconMin) / 2);
                Ui.Box(c, new Rect2(at, new Vector2(IconMin, IconMin)), Ui.Tile, null, 0, 0);
                ElementMark(c, el, at, IconMin, true);
            }
        }
    }
}

/// <summary>The mock-up fixture (<c>game/fixtures/ui-mockups/mockups.json</c>) read by dotted path ("cast.0.name").</summary>
internal sealed class MockData
{
    private readonly JsonNode? _root;
    private readonly Dictionary<string, string> _strainGlyphs = new(StringComparer.OrdinalIgnoreCase);

    private MockData(JsonNode? root, StressFixture? stress)
    {
        _root = root;
        foreach (StressFixture.Strain s in stress?.Strains ?? []) _strainGlyphs[s.Name] = s.Glyph;
    }

    /// <summary><c>game/fixtures/ui-mockups/</c> (next to the stress fixture, under the game folder).</summary>
    public static string Dir => Path.Combine(Path.GetDirectoryName(StressFixture.DefaultPath(ContentPaths.ContentRoot()))!, "..", "ui-mockups");

    public static MockData Load()
    {
        string path = Path.Combine(Dir, "mockups.json");
        JsonNode? root = null;
        StressFixture? stress = null;
        try { root = JsonNode.Parse(File.ReadAllText(path)); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.Text.Json.JsonException) { GD.PrintErr($"mockups: {path}: {e.Message}"); }
        try { stress = StressFixture.Load(StressFixture.DefaultPath(ContentPaths.ContentRoot())); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.Text.Json.JsonException or KeyNotFoundException) { GD.PrintErr($"mockups: stress fixture: {e.Message}"); }
        return new MockData(root, stress);
    }

    /// <summary>A PNG next to the fixture (the arena backdrops), or null when it isn't there (exported builds).</summary>
    public static Texture2D? Texture(string file)
    {
        string path = Path.GetFullPath(Path.Combine(Dir, file));
        if (!File.Exists(path)) return null;
        Image img = Image.LoadFromFile(path);
        return img == null || img.IsEmpty() ? null : ImageTexture.CreateFromImage(img);
    }

    public string StrainGlyph(string name) => _strainGlyphs.GetValueOrDefault(name, "");

    public JsonNode? N(string path)
    {
        JsonNode? n = _root;
        foreach (string part in path.Split('.'))
        {
            if (n == null) return null;
            n = n is JsonArray a ? int.TryParse(part, out int i) && i >= 0 && i < a.Count ? a[i] : null : n[part];
        }
        return n;
    }

    public string S(string path) => S(N(path));
    public int I(string path) => I(N(path));
    public float F(string path) => F(N(path));
    public bool B(string path) => B(N(path));
    public List<JsonNode> A(string path) => N(path) is JsonArray a ? [.. a.Where(x => x != null).Select(x => x!)] : [];
    public List<string> Strs(string path) => [.. A(path).Select(S)];

    public static string S(JsonNode? n) => n is JsonValue v ? v.TryGetValue(out string? s) ? s : v.ToJsonString() : "";
    public static int I(JsonNode? n) => n is JsonValue v && v.TryGetValue(out int i) ? i : n is JsonValue d && d.TryGetValue(out double x) ? (int)x : 0;
    public static float F(JsonNode? n) => n is JsonValue v && v.TryGetValue(out double d) ? (float)d : 0f;
    public static bool B(JsonNode? n) => n is JsonValue v && v.TryGetValue(out bool b) && b;
}
