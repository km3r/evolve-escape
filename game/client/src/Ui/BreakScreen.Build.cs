using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Evolve.Client.Ui.Kit;
using Evolve.Core.Content;
using Evolve.Core.Runs;
using Evolve.Core.Simulation;
using Evolve.Ui.Kit;
using Godot;
using static Evolve.Client.Ui.Kit.Kit;

namespace Evolve.Client.Ui;

/// <summary>
/// The frame's top bar and BUILD, the same at every player count (Q-195; one screen for 1–4P since the playtest of 2026-12-26).
/// The top bar has the tabs in it. BUILD is pictures: your body wearing its implants on the left, weapon tiles on the right,
/// your serums and items in boxes, and one box that explains whatever is selected. What changes with the room a panel has:
/// a quarter folds the two lists behind a button each and explains in the same box; a half or the whole screen has both
/// lists open side by side, your strains under the body, and (1P) names on the tiles. Also here: the 3–4P shared help line.
/// </summary>
public sealed partial class BreakScreen
{
    // Focus rows on BUILD: tiles 0, the two list buttons 1 (a quarter only), serums from 2, items from 500, body slots from BodyRow.
    private const int ButtonRow = 1, SerumRow0 = 2, ItemRow0 = 500, BodyRow = 1000;

    /// <summary>The list a focus row is in (0 serums, 1 items), and a list's first row.</summary>
    private static int ListOf(int row) => row >= ItemRow0 ? 1 : 0;
    private static int FirstRow(int list) => list == 0 ? SerumRow0 : ItemRow0;

    // ================================================================== the top bar

    /// <summary>Where the tabs go in the header: after "P1", before the money (which can be four digits).</summary>
    private static Rect2 HeaderTabs(World w, int p, Lay l)
    {
        float x = l.Frame.Position.X + S3 + IconMin + S2 + Ui.Width($"P{p + 1}", TLabel, Ui.Bold) + (l.Large ? S5 : S2);
        float right = l.Ready.Position.X - S3 - (w.IsPrepBreak ? 0 : IconMin + S1 + Ui.Width(Money(w.Currency(p)), l.HeadText, Ui.Bold) + S2);
        return new Rect2(x, l.Ready.Position.Y, right - x, l.Ready.Size.Y);
    }

    /// <summary>
    /// The tabs at their own widths; the current one is a filled box with the owner's line under it. Too long: they move
    /// closer, then badges keep only their number, then (four tabs at 115% text) the others show a glyph for their word, last
    /// first. 1P has room for LB and RB at the ends (off while a modal has them for its pages).
    /// </summary>
    private void TabRow(CanvasItem c, World w, int p, Lay l, Panel s, bool kb)
    {
        Rect2 r = l.Tabs;
        int on = s.Section, size = l.HeadText;
        if (w.IsPrepBreak)
        {
            string label = PrepLabel(w, p);
            float used = Ui.TextMid(c, r.Position, r.Size.Y, Ui.First(r.Size.X, size, Ui.Bold, label, label.Replace("STARTING ", "", StringComparison.Ordinal)), size, Ui.Txt2, Ui.Bold, r.Size.X);
            if (l.Large && PrepLine(w) is var where && used + S5 + Ui.Width(where, TMin) <= r.Size.X) Ui.TextMid(c, r.Position, r.Size.Y, where, TMin, Ui.Txt2, null, r.Size.X, HorizontalAlignment.Right);
            return;
        }
        List<int> ids = TabOrder(w, p);
        string Label(int i) => UiHost.Sections.Get(SectionId(i))?.Label ?? SectionId(i);
        string Glyph(int i) => Ui.IconByName(UiHost.Sections.Get(SectionId(i))?.Glyph) is { Length: > 0 } g ? g : G.Stat;
        var words = new HashSet<int>(ids);
        bool numbers = false;
        float pad = l.Large ? S3 : 7, gap, ends = l.Large ? Ui.ButtonWidth("LB", kb, 26) + Ui.ButtonWidth("RB", kb, 26) + 2 * S3 : 0;
        string Badge(int i) => TabBadge(w, p, i) is var b && numbers && b.Length > 1 ? b.TrimStart('⇧', '⛓') : b;
        float Width(int i) => (words.Contains(i) ? Ui.Width(Label(i), size, Ui.Bold) : IconMin) + (Badge(i).Length > 0 ? S1 + Ui.Width(Badge(i), size, Ui.Bold) : 0) + 2 * pad;
        for (int step = 0; ; step++)
        {
            gap = ids.Count > 1 ? MathF.Min(S3, (r.Size.X - ends - ids.Sum(Width)) / (ids.Count - 1)) : 0;
            int drop = ids.Count + 1 - step; // steps 2 on: a word less each
            if (gap >= (step == 0 ? 0 : 1) || drop < 0) break;
            if (step == 0) pad = 5;
            else if (step == 1) numbers = true;
            else if (drop < ids.Count && ids[drop] != on) words.Remove(ids[drop]);
        }
        float x = r.Position.X, by = r.Position.Y + (r.Size.Y - 26) / 2;
        if (l.Large)
        {
            if (s.Modal == Modal.None) Tap(kb, x, x + Ui.Button(c, new Vector2(x, by), "LB", kb), r.Position.Y, r.Size.Y, "LB");
            x += Ui.ButtonWidth("LB", kb, 26) + S3;
        }
        foreach (int i in ids)
        {
            var tr = new Rect2(x, r.Position.Y, Width(i), r.Size.Y);
            Color col = i == on ? Ui.Txt : SectionEnabled(w, p, i) ? Ui.Txt2 : Ui.Off;
            if (SectionEnabled(w, p, i)) Spot(kb, tr, TabSpot + i);
            if (i == on)
            {
                Ui.Box(c, tr, Ui.Tile, null, 0, RSm);
                c.DrawRect(new Rect2(tr.Position.X + 2, tr.End.Y - 3, tr.Size.X - 4, 3), Ui.PlayerColor(p));
            }
            float tx = x + pad;
            if (words.Contains(i)) tx += Ui.TextMid(c, new Vector2(tx, tr.Position.Y), tr.Size.Y, Label(i), size, col, Ui.Bold);
            else { Ui.Draw(c, Glyph(i), new Vector2(tx, tr.Position.Y + (tr.Size.Y - IconMin) / 2), IconMin, col); tx += IconMin; }
            if (Badge(i) is { Length: > 0 } b) Ui.TextMid(c, new Vector2(tx + S1, tr.Position.Y), tr.Size.Y, b, size, i == on ? Ui.Txt : Ui.ChainBlue, Ui.Bold);
            x += tr.Size.X + gap;
        }
        if (l.Large && s.Modal == Modal.None) Tap(kb, x - gap + S3, x - gap + S3 + Ui.Button(c, new Vector2(x - gap + S3, by), "RB", kb), r.Position.Y, r.Size.Y, "RB");
    }

    // ================================================================== the shared help line

    /// <summary>
    /// What the buttons do, for everyone, most needed first. X changes with the section, so it says each thing it does
    /// where someone is; the rest stays put while players move around. Selling is said in the weapon's own box, with its price.
    /// </summary>
    private List<(string Key, string Label)> SharedHelp(World w)
    {
        var x = new List<(string, string)>();
        bool paged = false;
        for (int p = 0; p < w.Setup.PlayerCount; p++)
        {
            Panel s = _p[p];
            paged |= s.Modal != Modal.None && (s.Pages > 1 || s.Modal == Modal.Sheet);
            if (s.Section == 1 && s.Modal == Modal.Detail) x.Add(("X", "Lock")); // the shop's box says it, but the open card covers it
            if (s.Section == TradeSection) x.Add(("X", "Cancel"));
            if (s.Section == ReadySection && w.VoteSlot >= 0 && w.VoteOf(p) >= 0) x.Add(("X", "Clear vote"));
        }
        var help = new List<(string, string)> { ("A", "Do it"), ("B", "Back"), ("Y", "About this") };
        help.AddRange(x.Distinct());
        help.Add(("LB", ""));
        help.Add(("RB", paged ? "Pages" : "Tabs"));
        if (!w.IsPrepBreak) help.Add(("View", "My build"));
        help.Add(("hold View", "Explain"));
        return help;
    }

    /// <summary>Which button pictures the players at the screen need: a pad's, the keyboard's, or both.</summary>
    private (bool Pad, bool Key) Devices(World w)
    {
        bool key = false, pad = false;
        for (int p = 0; p < w.Setup.PlayerCount; p++) if (Ui.IsKeyboard(DeviceOf(p))) key = true; else pad = true;
        return (pad, key);
    }

    private const float HelpGap = 18, HelpGlyph = 24;

    private static float HelpWidth((string Key, string Label) h, bool pad, bool key)
    {
        bool hold = h.Key.StartsWith("hold ", StringComparison.Ordinal);
        string b = hold ? h.Key[5..] : h.Key;
        return (hold ? Ui.Width("hold", TMin) + S1 : 0) + (pad ? Ui.ButtonWidth(b, false, (int)HelpGlyph) + S1 : 0) + (key ? Ui.ButtonWidth(b, true, (int)HelpGlyph) + S1 : 0)
            + (h.Label.Length > 0 ? Ui.Width(h.Label, TMin) + HelpGap : 0);
    }

    /// <summary>Rows of help that fit <paramref name="room"/> each, whole hints only; what doesn't fit in <paramref name="rows"/> rows is left out.</summary>
    private List<List<(string Key, string Label)>> HelpRows(World w, float room, int rows)
    {
        (bool pad, bool key) = Devices(w);
        var all = new List<List<(string, string)>> { new() };
        List<(string Key, string Label)> help = SharedHelp(w);
        float x = 0;
        for (int i = 0; i < help.Count; i++)
        {
            bool pair = help[i].Label.Length == 0; // LB belongs to the RB after it
            float need = HelpWidth(help[i], pad, key) + (pair ? HelpWidth(help[i + 1], pad, key) : 0);
            if (x + need - HelpGap > room)
            {
                if (all.Count == rows) { if (pair) i++; continue; }
                all.Add([]);
                x = 0;
            }
            all[^1].Add(help[i]);
            if (pair) all[^1].Add(help[++i]);
            x += need;
        }
        return all;
    }

    private void HelpRow(CanvasItem c, World w, List<(string Key, string Label)> row, float x, float y, float h)
    {
        (bool pad, bool key) = Devices(w);
        foreach ((string k, string label) in row)
        {
            bool hold = k.StartsWith("hold ", StringComparison.Ordinal);
            string b = hold ? k[5..] : k;
            float from = x;
            if (hold) x += Ui.TextMid(c, new Vector2(x, y), h, "hold", TMin, Ui.Txt2) + S1;
            if (pad) x += Ui.Button(c, new Vector2(x, y + (h - HelpGlyph) / 2), b, false, (int)HelpGlyph) + S1;
            if (key) x += Ui.Button(c, new Vector2(x, y + (h - HelpGlyph) / 2), b, true, (int)HelpGlyph) + S1;
            if (label.Length > 0) x += Ui.TextMid(c, new Vector2(x, y), h, label, TMin, Ui.Txt2) + HelpGap;
            Tap(key, from, x - (label.Length > 0 ? HelpGap : 0), y, h, k);
        }
    }

    private float RowWidth(World w, List<(string Key, string Label)> row)
    {
        (bool pad, bool key) = Devices(w);
        return row.Sum(h => HelpWidth(h, pad, key)) - HelpGap;
    }

    /// <summary>4P: the line between the panels, what comes next on the left and the buttons on the right. Each panel's own READY says who is ready.</summary>
    private void SharedLine(CanvasItem c, World w, Rect2 r)
    {
        Ui.Box(c, r, Ui.Strip, null, 0, RSm); // the arena behind must not show through the words
        r = r.GrowIndividual(-S2, 0, -S2, 0);
        float room = r.Size.X, lw = Ui.TextMid(c, r.Position, r.Size.Y, StripLead(w, room * 0.45f), TMin, Ui.Txt, Ui.Bold, room);
        List<(string Key, string Label)> row = HelpRows(w, room - lw - S5, 1)[0];
        HelpRow(c, w, row, r.End.X - RowWidth(w, row), r.Position.Y, r.Size.Y);
    }

    // ================================================================== BUILD: where things are

    /// <summary>A box in the serums or items list: what it is and how many.</summary>
    private readonly record struct Owned(string Id, string Name, int Count);

    /// <summary>One list's boxes: everything you own of that kind in rows, the page in view and where its boxes are.</summary>
    private sealed class OwnList
    {
        public List<Owned> Own = [];
        public List<List<int>> Rows = [];
        public Dictionary<int, Rect2> Cells = [];
        public int Page, Pages = 1, PerPage = 1;
        /// <summary>Where the page mark goes ("1/3" between its arrows): a column beside the boxes, or (1–2P) the end of the list's heading.</summary>
        public Rect2 Pager;
        public bool OnHeading;
    }

    /// <summary>BUILD's places: the body and its picture, the strains under it (1–2P), the tiles, a button or heading per list, the lists in view, and the box that explains.</summary>
    private sealed class BuildPage
    {
        public Rect2 Body, Strains, Box;
        public Rect2[] Tiles = [], Heads = [];
        public string[] Slots = [];
        public Rect2[][] SlotBoxes = [];
        /// <summary>Both lists stay open (1–2P). Folded (a quarter): the lists show in <see cref="Box"/>, one at a time.</summary>
        public bool Unfolded;
        /// <summary>The list in the box of a quarter: −1 none, 0 serums, 1 items.</summary>
        public int Open = -1;
        public OwnList?[] Lists = new OwnList?[2];
        public float EffectY;
        /// <summary>2P: the height of the name strip under each weapon's picture (0: none).</summary>
        public float NameH;
        /// <summary>The box's text size.</summary>
        public int Text = TMin;
    }

    /// <summary>What a player holds of one kind, copies grouped. <paramref name="full"/>: whole names, else the short ones that stay unique.</summary>
    private static List<Owned> OwnedOf(World w, int p, int list, bool full = false)
    {
        List<(string Id, string Name, int Count)> own = list == 0
            ? [.. w.Mutations(p).ToArray().Where(id => w.Content.Mutation(id).Kind == MutationKind.Serum).GroupBy(x => x).Select(g => (g.Key, w.Content.Mutation(g.Key).Display, g.Count()))]
            : [.. w.Items(p).ToArray().GroupBy(x => x).Select(g => (g.Key, w.Content.Item(g.Key).Display, g.Count()))];
        return [.. own.Select(o => new Owned(o.Id, !full && BuildSheet.ShortName(o.Name) is var s && own.Count(x => BuildSheet.ShortName(x.Name) == s) == 1 ? s : o.Name, o.Count))];
    }

    private static string OwnedWords(Owned o) => o.Count > 1 ? $"{o.Name} ×{o.Count}" : o.Name;

    private static string DoesOf(World w, int list, string id) => list == 0 ? w.Content.Mutation(id).Description : w.Content.Item(id).Description;

    private static (int Serums, int Items) OwnedCount(World w, int p) => (w.Mutations(p).ToArray().Count(id => w.Content.Mutation(id).Kind == MutationKind.Serum), w.Items(p).Count);

    /// <summary>A quarter's open list: the button in focus opens its own; inside a list it stays open.</summary>
    private static int OpenList(World w, Panel s) => s.Focus[2].Row switch { >= BodyRow or < ButtonRow => -1, ButtonRow => Math.Clamp(s.Focus[2].Col, FirstList(w), 1), var row => ListOf(row) };

    /// <summary>The first list shown: serums, or items on a step of the ladder without serums (Q-230).</summary>
    private static int FirstList(World w) => w.HasSerums ? 0 : 1;

    private BuildPage PageFor(World w, int p, Lay l)
    {
        Panel s = _p[p];
        Rect2 sec = l.Section;
        var q = new BuildPage { Slots = w.HasImplants ? [.. Ui.BodySlots] : [], Unfolded = !l.Small, Text = l.Large ? TBody : TMin };
        float line = Line(TMin), bodyW = MathF.Round(sec.Size.X * (l.Large ? 0.27f : l.Small ? 0.29f : 0.31f)), gap = l.Large ? S3 : S2, split = l.Large ? S5 : S3;
        // The body: as large as its column allows, a picture of a fixed shape. With height to spare, your strains go under it.
        int strains = q.Unfolded ? Math.Min(StrainRows(w, p).Count, 5) : 0;
        float under = strains > 0 ? strains * (line + 2) + S3 : 0, room = sec.Size.Y - under;
        float bw = MathF.Min(bodyW, room * BuildModels.BodyAspect), bh = bw / BuildModels.BodyAspect;
        q.Body = new Rect2(sec.Position.X + (bodyW - bw) / 2, sec.Position.Y + (q.Unfolded ? 0 : (room - bh) / 2), bw, bh);
        q.Strains = new Rect2(sec.Position.X, q.Body.End.Y + S3, bodyW, under);
        BuildModels.Body? body = BuildModels.BodyOf(w, p, FromBehind(s, q.Slots));
        q.SlotBoxes = [.. q.Slots.Select((slot, i) => body != null && body.Slots.TryGetValue(slot, out Rect2[]? at) && at.Length > 0
            ? [.. at.Select(b => new Rect2(q.Body.Position + b.Position * q.Body.Size, b.Size * q.Body.Size))]
            : FlatSlot(q.Body, i))];

        var right = new Rect2(sec.Position.X + bodyW + split, sec.Position.Y, sec.Size.X - bodyW - split, sec.Size.Y);
        float headH = line + (q.Unfolded ? S1 : S3), tileH = l.Large ? Math.Max(OwnedCount(w, p).Serums, w.Items(p).Count) > 10 ? 150 : 200 : l.Small ? MathF.Min(94, (right.Size.Y - headH - 2 * gap) * 0.345f) : 104;
        if (l.N == 2) // half a screen has the height for names under the pictures (user 2026-12-29), as many lines as yours need
        {
            float cell = Cells(right, w.SlotsShown(p), 1, S2)[0].Size.X;
            q.NameH = Enumerable.Range(0, w.WeaponCount(p)).Select(i => TileName(w.Content.WeaponList[w.WeaponAt(p, i).Weapon], cell)?.Height ?? 0).DefaultIfEmpty(0).Max();
            if (q.NameH > 0) q.NameH += S1;
            tileH += q.NameH;
        }
        q.Tiles = Cells(right, w.SlotsShown(p), tileH, l.Large ? S3 : S2);
        int first = FirstList(w);
        q.Heads = Cells(new Rect2(right.Position.X, right.Position.Y + tileH + gap, right.Size.X, headH), 2 - first, headH, l.Large ? S4 : S2);
        if (first > 0) q.Heads = [default, q.Heads[0]]; // the items have the whole width
        float y = q.Heads[1].End.Y + (q.Unfolded ? 0 : gap);
        if (!q.Unfolded)
        {
            q.Box = new Rect2(right.Position.X, y, right.Size.X, right.End.Y - y);
            q.Open = OpenList(w, s);
            if (q.Open < 0) return q;
            var own = new OwnList { Own = OwnedOf(w, p, q.Open) };
            q.Lists[q.Open] = own;
            if (own.Own.Count == 0) return q;
            // The boxes, in rows; under them the effect of the one you're on (two lines where any needs it).
            Rect2 inner = q.Box.GrowIndividual(-S2, -S2, -S2, -S1);
            int effect = own.Own.Any(o => !Ui.Fits(DoesOf(w, q.Open, o.Id), TMin, inner.Size.X)) ? 2 : 1;
            q.EffectY = inner.End.Y - effect * line;
            Fill(own, inner with { Size = new Vector2(inner.Size.X, inner.Size.Y - effect * line) }, s.Focus[2].Row - FirstRow(q.Open), false);
            return q;
        }
        // Both lists side by side, as tall as the longer one needs; the box takes the rest and never gets too small to explain.
        float least = Line(TLabel) + 5 * Line(q.Text) + S4;
        for (int list = first; list < 2; list++)
        {
            var at = new Rect2(q.Heads[list].Position.X, y, q.Heads[list].Size.X, right.End.Y - least - gap - y);
            int focus = s.Focus[2].Row is int row and >= SerumRow0 and < BodyRow && ListOf(row) == list ? row - FirstRow(list) : 0;
            // Whole names while they all fit on one page, else the short ones.
            var own = new OwnList { Own = OwnedOf(w, p, list, true) };
            if (own.Own.Count > 0 && own.Own.Max(CellW) <= at.Size.X) Fill(own, at, focus, true);
            else own.Pages = 2;
            if (own.Pages > 1) Fill(own = new OwnList { Own = OwnedOf(w, p, list) }, at, focus, true);
            // The mark: "1/3" between its arrows, or the arrows alone beside a heading that needs the room.
            float mark = Ui.Width($"{own.Pages}/{own.Pages}", TMin, Ui.Bold) + 2 * PageArrow;
            if (IconMin + S2 + Ui.Width(HeadWords(w, p, list), TMin, Ui.Bold) + S2 + mark > q.Heads[list].Size.X) mark = 2 * PageArrow;
            own.Pager = new Rect2(q.Heads[list].End.X - mark, q.Heads[list].Position.Y, mark, headH);
            own.OnHeading = true;
            q.Lists[list] = own;
        }
        y += q.Lists.OfType<OwnList>().Max(o => Math.Clamp(o.Rows.Count, 1, o.PerPage)) * (line + CellPad + S1) - S1 + gap;
        q.Box = new Rect2(right.Position.X, y, right.Size.X, MathF.Min(right.End.Y - y, least + 3 * Line(q.Text))); // no taller than words can fill
        return q;
    }

    /// <summary>Puts a list's boxes into <paramref name="r"/>: its page with row <paramref name="at"/>. <paramref name="grid"/>: equal boxes in columns, else each as wide as its words.</summary>
    private static void Fill(OwnList o, Rect2 r, int at, bool grid)
    {
        if (o.Own.Count == 0) return;
        float cellH = Line(TMin) + CellPad, step = cellH + S1, pager = 0;
        int cols = 1;
        void Rows(float width)
        {
            cols = Math.Max(1, (int)((width + S1) / (o.Own.Max(CellW) + S1)));
            o.Rows = grid ? [.. Enumerable.Range(0, o.Own.Count).Chunk(cols).Select(k => k.ToList())] : Flow(o.Own, width);
            o.Pages = (o.Rows.Count + o.PerPage - 1) / o.PerPage;
        }
        o.PerPage = Math.Max(1, (int)((r.Size.Y + S1) / step));
        Rows(r.Size.X);
        foreach (string widest in new[] { "8/8", "88/88" })
        {
            if (grid || o.Pages < 2 || (o.Pages < 10 && pager > 0)) break;
            pager = MathF.Max(IconMin, Ui.Width(widest, TMin, Ui.Bold));
            Rows(r.Size.X - pager - S2);
        }
        o.Page = Math.Clamp(at, 0, o.Rows.Count - 1) / o.PerPage;
        float wide = r.Size.X - (pager > 0 ? pager + S2 : 0);
        o.Pager = new Rect2(r.End.X - pager, r.Position.Y, pager, o.PerPage * step - S1);
        for (int i = o.Page * o.PerPage; i < Math.Min(o.Rows.Count, (o.Page + 1) * o.PerPage); i++)
        {
            float x = r.Position.X, y = r.Position.Y + (i - o.Page * o.PerPage) * step;
            // A full row's boxes share what's left over, so the right edges line up.
            float natural = o.Rows[i].Sum(k => CellW(o.Own[k])) + S1 * (o.Rows[i].Count - 1), extra = i < o.Rows.Count - 1 ? (wide - natural) / o.Rows[i].Count : 0;
            foreach (int k in o.Rows[i])
            {
                float cw = grid ? (wide - S1 * (cols - 1)) / cols : MathF.Min(CellW(o.Own[k]) + extra, wide);
                o.Cells[k] = new Rect2(x, y, cw, cellH);
                x += cw + S1;
            }
        }
    }

    private static string HeadWords(World w, int p, int list) => OwnedCount(w, p) is var n && list == 0 ? $"Serums {n.Serums}" : $"Items {n.Items}";

    private const float CellPad = 2, PageArrow = 20;

    private static float CellW(Owned o) => Ui.Width(OwnedWords(o), TMin) + 2 * S2;

    private static List<List<int>> Flow(List<Owned> own, float room)
    {
        var rows = new List<List<int>> { new() };
        float x = 0;
        for (int i = 0; i < own.Count; i++)
        {
            float cw = CellW(own[i]);
            if (x > 0 && x + cw > room) { rows.Add([]); x = 0; }
            rows[^1].Add(i);
            x += cw + S1;
        }
        return rows;
    }

    /// <summary>Torso implants sit on the back, so the body turns round while you're on that slot.</summary>
    private static bool FromBehind(Panel s, string[] slots) => s.Section == 2 && s.Focus[2].Row >= BodyRow && s.Focus[2].Row - BodyRow < slots.Length && BuildModels.OnTheBack(slots[s.Focus[2].Row - BodyRow]);

    /// <summary>No model: the slot's place on the kit's flat body picture (<see cref="Ui.BodySlot"/>, 24×32).</summary>
    private static Rect2[] FlatSlot(Rect2 r, int slot)
    {
        float k = r.Size.Y / 32f;
        Vector2 o = r.Position + new Vector2((r.Size.X - 24 * k) / 2, 0);
        Rect2 At(float x, float y, float w, float h) => new(o + new Vector2(x, y) * k, new Vector2(w, h) * k);
        return slot switch { 0 => [At(8, 1, 8, 8)], 1 => [At(2, 10, 4, 11), At(18, 10, 4, 11)], 2 => [At(7, 10, 10, 11)], _ => [At(7, 22, 10, 9)] };
    }

    private void BuildItems(List<Item> items, World w, int p, Lay l)
    {
        BuildPage q = PageFor(w, p, l);
        for (int i = 0; i < w.WeaponCount(p); i++) items.Add(new Item(Kind.Tile, i, 0, i, q.Tiles[i]));
        for (int i = FirstList(w); i < 2 && !q.Unfolded; i++) items.Add(new Item(Kind.OwnedButton, i, ButtonRow, i, q.Heads[i]));
        for (int list = 0; list < 2; list++)
        {
            if (q.Lists[list] is not OwnList own) continue;
            for (int r = 0; r < own.Rows.Count; r++)
                for (int k = 0; k < own.Rows[r].Count; k++)
                    items.Add(new Item(Kind.Owned, own.Rows[r][k], FirstRow(list) + r, k, own.Cells.TryGetValue(own.Rows[r][k], out Rect2 at) ? at : default)); // on another page: no place yet
        }
        for (int i = 0; i < q.Slots.Length; i++) items.Add(new Item(Kind.Slot, i, BodyRow + i, 0, q.SlotBoxes[i].Aggregate((a, b) => a.Merge(b))));
    }

    // ================================================================== BUILD: moving around

    /// <summary>
    /// The stick goes where it points: body slots up and down on the left, → to what's beside them; tiles, buttons and
    /// lists on the right, ← from their left end to the body slot beside them. Null: ↑ out of the top (READY).
    /// </summary>
    private static Item? MoveBuild(List<Item> items, Item cur, int dx, int dy)
    {
        static Item NearY(IEnumerable<Item> of, float y) => of.OrderBy(i => MathF.Abs(i.Rect.GetCenter().Y - y)).First();
        static Item NearX(IEnumerable<Item> of, float x) => of.OrderBy(i => MathF.Abs(i.Rect.GetCenter().X - x)).First();
        List<Item> body = [.. items.Where(i => i.Kind == Kind.Slot)], seen = [.. items.Where(i => i.Kind != Kind.Slot && i.Rect.HasArea())];
        Vector2 at = cur.Rect.GetCenter();
        if (cur.Kind == Kind.Slot)
        {
            if (dy < 0 && cur.Index == 0) return null;
            if (dy != 0) return body[Math.Clamp(cur.Index + dy, 0, body.Count - 1)];
            float left = seen.Count > 0 ? seen.Min(i => i.Rect.Position.X) : 0;
            return dx > 0 && seen.Count > 0 ? NearY(seen.Where(i => i.Rect.Position.X < left + 1), at.Y) : cur; // the right side's left edge
        }
        bool folded = items.Exists(i => i.Kind == Kind.OwnedButton);
        if (dx != 0)
        {
            Item next = Move([.. items.Where(i => i.Kind != Kind.Slot)], cur, dx, 0);
            if (next != cur) return next;
            // Past the row's end: the other list beside it, else (←) the body.
            List<Item> beside = cur.Kind == Kind.Owned && !folded ? [.. seen.Where(i => i.Kind == Kind.Owned && ListOf(i.Row) == ListOf(cur.Row) + dx)] : [];
            if (beside.Count > 0)
            {
                int row = NearY(beside, at.Y).Row;
                return beside.Where(i => i.Row == row).OrderBy(i => i.Col * dx).First();
            }
            return dx < 0 && body.Count > 0 ? cur.Kind == Kind.Tile ? body[0] : NearY(body, at.Y) : cur;
        }
        if (dy == 0) return cur;
        if (cur.Kind == Kind.Owned)
        {
            List<Item> list = [.. items.Where(i => i.Kind == Kind.Owned && ListOf(i.Row) == ListOf(cur.Row))];
            int to = cur.Row + dy, n = list.Count(i => i.Row == cur.Row), m = list.Count(i => i.Row == to);
            // A row on another page has no place on screen yet: keep to the same share of the row.
            if (m > 0) return list.First(i => i.Row == to && i.Col == (folded ? Math.Clamp((int)MathF.Round((cur.Col + 0.5f) * m / n - 0.5f), 0, m - 1) : Math.Min(cur.Col, m - 1)));
            if (dy > 0) return cur;
            return folded ? items.First(i => i.Kind == Kind.OwnedButton && i.Index == ListOf(cur.Row)) : NearX(items.Where(i => i.Kind == Kind.Tile), at.X);
        }
        if (dy < 0) return cur.Kind == Kind.OwnedButton && items.Exists(i => i.Kind == Kind.Tile) ? NearX(items.Where(i => i.Kind == Kind.Tile), at.X) : null;
        if (cur.Kind == Kind.Tile && folded) return NearX(items.Where(i => i.Kind == Kind.OwnedButton), at.X);
        List<Item> under = [.. items.Where(i => i.Kind == Kind.Owned && i.Row == FirstRow(ListOf(i.Row)))]; // each list's first row
        return under.Count > 0 ? NearX(under, at.X) : cur;
    }

    /// <summary>From the Serums or Items button into its list.</summary>
    private static void EnterList(World w, int p, Panel s, int list)
    {
        if (OwnedOf(w, p, list).Count > 0) s.Focus[2] = (FirstRow(list), 0);
    }

    // ================================================================== BUILD: what a weapon can do

    private enum CraftKind { Combine, Fuse, Blocked, Feed }

    /// <summary>How many different crafts are ready now (BUILD's badge). A weapon's extra copies still make one combine.</summary>
    private static int ReadyCrafts(World w, int p) => Enumerable.Range(0, w.WeaponCount(p)).SelectMany(i => Deeds(w, p, i)).Where(d => d.Ready)
        .Select(d => d.Kind == CraftKind.Combine ? (d.Kind, w.WeaponAt(p, d.A).Weapon, w.WeaponAt(p, d.A).Tier) : (d.Kind, d.A, d.B)).Distinct().Count();

    /// <summary>One thing a held weapon can do now, or what it still needs. <paramref name="Words"/>: longest form first.</summary>
    private readonly record struct Deed(CraftKind Kind, int A, int B, string[] Words, string Result = "")
    {
        public bool Ready => Kind != CraftKind.Blocked;
    }

    /// <summary>Everything a weapon can do: ready first (combine, fuse, feed), then what's missing. Two copies of one partner count once.</summary>
    private static List<Deed> Deeds(World w, int p, int i)
    {
        var now = new List<Deed>();
        var later = new List<Deed>();
        ContentSet c = w.Content;
        WeaponSlot me = w.WeaponAt(p, i);
        WeaponDef Def(int k) => c.WeaponList[w.WeaponAt(p, k).Weapon];
        CombinePreview cp = w.PreviewCombine(p, i);
        int twin = w.CombinePartner(p, i);
        if (twin >= 0)
        {
            if (cp.Blocked == null) now.Add(new(CraftKind.Combine, Math.Min(i, twin), Math.Max(i, twin), [$"Combine both into T{cp.ToTier} · free", $"Combine into T{cp.ToTier}"], $"×{cp.DamageRatio.ToString("0.##", CultureInfo.InvariantCulture)} damage, frees a slot"));
            else later.Add(new(CraftKind.Blocked, i, twin, [$"Combine into T{cp.ToTier}: {cp.Blocked}", Cap(cp.Blocked)]));
        }
        else if (!IsEvolved(w, me.Weapon) && cp.ToTier > cp.FromTier) later.Add(new(CraftKind.Blocked, i, -1, [$"T{me.Tier + 1} needs another {Def(i).ShortDisplay} T{me.Tier}", $"T{me.Tier + 1} needs a second T{me.Tier}"]));
        var seen = new HashSet<(int, int)>();
        for (int k = 0; k < w.WeaponCount(p); k++)
        {
            if (k == i || w.PreviewFuse(p, Math.Min(i, k), Math.Max(i, k)) is not FusePreview f || !seen.Add((w.WeaponAt(p, k).Weapon, w.WeaponAt(p, k).Tier))) continue;
            WeaponDef res = c.Weapon(f.ResultId);
            string with = Def(k).ShortDisplay;
            if (f.Blocked == null)
                now.Add(new(CraftKind.Fuse, Math.Min(i, k), Math.Max(i, k), [$"Fuse with {with} into {res.Display} · fee ◎{f.Fee}", $"Fuse with {with} into {res.ShortDisplay} · ◎{f.Fee}", $"Fuse into {res.Display} · fee ◎{f.Fee}", $"Fuse into {res.ShortDisplay} · ◎{f.Fee}"],
                    res.Description.Length > 0 ? res.Description : $"≈ {w.EstimateDps(p, f.ResultId, w.FusedLevel(me.Tier, w.WeaponAt(p, k).Tier)):0} DPS, frees a slot"));
            else later.Add(new(CraftKind.Blocked, Math.Min(i, k), Math.Max(i, k), [$"{res.Display} with {with}: {f.Blocked}", $"{res.ShortDisplay}: {f.Blocked}", $"{res.ShortDisplay} · {f.Blocked.Split(':')[0]}"]));
        }
        for (int k = 0; k < w.WeaponCount(p); k++)
        {
            int copy = w.FeedCopyFor(p, k);
            if (copy < 0 || k != i && copy != i) continue;
            string to = Def(k).ShortDisplay, eat = $"{Def(copy).ShortDisplay} T{w.WeaponAt(p, copy).Tier}";
            now.Add(new(CraftKind.Feed, k, copy, k == i ? [$"Feed it your {eat} · free", $"Feed it {eat}"] : [$"Feed it to your {to} · free", $"Feed it to {to}"], FeedWords(w, w.WeaponAt(p, k), w.WeaponAt(p, copy).Tier)));
        }
        return [.. now, .. later];
    }

    /// <summary>A on a tile: feeding happens at once (free, as before); combining and fusing open the preview; nothing ready: about it.</summary>
    private void TileAct(World w, int p, Panel s, Item cur)
    {
        List<Deed> ready = [.. Deeds(w, p, cur.Index).Where(d => d.Ready)];
        if (ready.Count == 0) { Open(s, Modal.Detail, cur); return; }
        if (ready.Count == 1 && ready[0].Kind == CraftKind.Feed) { Send(p, new BreakCommand(p, "action/combine", "feed", ready[0].B)); return; }
        s.Deed = 0;
        SetDeed(s, ready[0]);
        Open(s, Modal.Craft, cur);
    }

    private static void SetDeed(Panel s, Deed d) => (s.CraftA, s.CraftB, s.CraftFuse, s.CraftFeed, s.ShopFuse) = (d.A, d.B, d.Kind == CraftKind.Fuse, d.Kind == CraftKind.Feed, false);

    /// <summary>← → in the preview: the weapon's other ready crafts.</summary>
    private static void StepDeed(World w, int p, Panel s, int dx)
    {
        List<Deed> ready = [.. Deeds(w, p, s.Target.Index).Where(d => d.Ready)];
        if (ready.Count < 2) return;
        s.Deed = Math.Clamp(s.Deed + dx, 0, ready.Count - 1);
        SetDeed(s, ready[s.Deed]);
    }

    // ================================================================== BUILD: drawing

    private void DrawBuild(CanvasItem c, World w, int p, Lay l, Item? cur, bool kb)
    {
        Panel s = _p[p];
        BuildPage q = PageFor(w, p, l);
        DrawBody(c, w, p, s, q, cur, kb);
        if (q.Unfolded)
        {
            float sy = q.Strains.Position.Y;
            foreach (StrainRow st in StrainRows(w, p).Take(5))
            {
                float sw = StrainWidth(w, p, st.Strain.Tag);
                StrainFoot(c, w, p, st.Strain.Tag, q.Strains.Position.X + MathF.Max(0, (q.Strains.Size.X - sw) / 2), sy);
                sy += Line(TMin) + 2;
            }
        }
        List<Deed> deeds = cur is { Kind: Kind.Tile } on ? Deeds(w, p, on.Index) : [];
        for (int i = 0; i < q.Tiles.Length; i++)
        {
            if (i >= w.WeaponCount(p))
            {
                Dashed(c, q.Tiles[i], Ui.LineIdle);
                if (l.Large) Ui.TextMid(c, q.Tiles[i].Position, q.Tiles[i].Size.Y, "Empty slot", TMin, Ui.Txt2, null, q.Tiles[i].Size.X, HorizontalAlignment.Center);
                continue;
            }
            bool focus = cur is { Kind: Kind.Tile } f && f.Index == i, partner = !focus && deeds.Count > 0 && deeds[0].Ready && (deeds[0].A == i || deeds[0].B == i);
            PictureTile(c, w, p, q.Tiles[i], i, focus, partner, l.Large, q.NameH);
        }
        for (int i = FirstList(w); i < 2; i++)
        {
            Rect2 r = q.Heads[i];
            string words = HeadWords(w, p, i);
            if (q.Unfolded && q.Lists[i] is { Pages: > 1 } paged) words = Ui.FirstAt(r.Size.X - paged.Pager.Size.X - IconMin - S2, TMin, Ui.Bold, words, words.Split(' ')[^1]);
            float x = r.Position.X;
            if (!q.Unfolded)
            {
                bool focus = cur is { Kind: Kind.OwnedButton } f && f.Index == i, open = cur is { Kind: Kind.Owned } on2 && ListOf(on2.Row) == i;
                Ui.Box(c, r, Ui.ButtonBg, focus ? Ui.Focus : open ? Ui.Txt2 : Ui.LineIdle, focus ? FocusW : open ? FrameW : Hair, RMd);
                x += (r.Size.X - IconMin - S2 - Ui.Width(words, TMin, Ui.Bold)) / 2;
            }
            Ui.Draw(c, i == 0 ? G.Serum : G.Item, new Vector2(x, r.Position.Y + (r.Size.Y - IconMin) / 2), IconMin, Ui.Txt);
            Ui.TextMid(c, new Vector2(x + IconMin + S2, r.Position.Y), r.Size.Y, words, TMin, Ui.Txt, Ui.Bold);
            if (!q.Unfolded || q.Lists[i] is not OwnList own) continue;
            if (own.Own.Count > 0) Boxes(c, own, cur is { Kind: Kind.Owned } o && ListOf(o.Row) == i ? o.Index : -1, i, kb);
            else Ui.Text(c, new Vector2(r.Position.X, r.End.Y), i == 0 ? "From your picks" : "From the shop", TMin, Ui.Txt2, null, r.Size.X);
        }
        Ui.Box(c, q.Box, Ui.Tile, null, 0, RSm);
        if (cur is not Item it) return;
        switch (it.Kind)
        {
            case Kind.Tile: WeaponBox(c, w, p, q, it, deeds, kb); break;
            case Kind.Slot: SlotBox(c, w, p, q, q.Slots[it.Index]); break;
            case Kind.Owned when q.Unfolded: OwnedBox(c, w, p, q, it); break;
            default: ListBox(c, w, q, it, kb); break;
        }
    }

    /// <summary>The body in its implants. Every slot has a dim box, so you see they can be picked (user 2026-12-26): dashed where it's empty, white for the one you're on.</summary>
    private static void DrawBody(CanvasItem c, World w, int p, Panel s, BuildPage q, Item? cur, bool kb)
    {
        BuildModels.Body? body = BuildModels.BodyOf(w, p, FromBehind(s, q.Slots));
        if (body != null) c.DrawTextureRect(body.Picture(c, q.Body.Size), q.Body, false);
        else Ui.BodySlot(c, q.Body.Position + new Vector2((q.Body.Size.X - Ui.BodySlotWidth(q.Body.Size.Y)) / 2, 0), q.Body.Size.Y, null, Occupied(w, p));
        for (int i = 0; i < q.Slots.Length; i++)
        {
            bool on = cur is { Kind: Kind.Slot } f && f.Index == i, empty = w.ImplantIn(p, q.Slots[i]) == null;
            Rect2[] boxes = q.SlotBoxes[i];
            // A piece for the back sits behind the shoulder: seen from the front its box goes on the chest, between the arms'.
            if (BuildModels.OnTheBack(q.Slots[i]) && !FromBehind(s, q.Slots) && Array.Find(q.SlotBoxes, b => b.Length == 2) is Rect2[] pair)
            {
                float x0 = MathF.Min(pair[0].End.X, pair[1].End.X), x1 = MathF.Max(pair[0].Position.X, pair[1].Position.X), wide = MathF.Max(x1 - x0 - 12, q.Body.Size.X * 0.15f);
                float mid = (pair[0].GetCenter().Y + pair[1].GetCenter().Y) / 2;
                boxes = [new Rect2((x0 + x1 - wide) / 2, mid - wide * 0.45f, wide, wide)];
            }
            foreach (Rect2 r in boxes)
            {
                Spot(kb, r.Grow(3), SpotOf(new Item(Kind.Slot, i, BodyRow + i, 0, r)));
                if (on) Ui.Frame(c, r.Grow(3), Ui.Focus, FocusW, RSm);
                else Ui.Frame(c, r.Grow(3), Ui.Surface0 with { A = 0.55f }, FrameW + 2, RSm); // a dark edge under the light one: suits are white
                if (on) continue;
                if (empty) Dashed(c, r.Grow(2), Ui.Txt with { A = 0.6f });
                else Ui.Frame(c, r.Grow(2), Ui.Txt with { A = 0.5f }, FrameW, RSm);
            }
        }
    }

    /// <summary>A weapon's name under its 2P tile's picture: one line, else two, in its full or short form; one long word breaks with a hyphen (null when nothing fits).</summary>
    private static Ui.Block? TileName(WeaponDef wd, float tile)
    {
        float width = tile - 2 * S1;
        string word = wd.ShortDisplay.Split(' ')[0];
        int cut = (int)MathF.Ceiling(word.Length * 0.6f); // "Inciner-ator"
        foreach ((string name, int lines) in new[] { (wd.Display, 1), (wd.ShortDisplay, 1), (wd.Display, 2), (wd.ShortDisplay, 2), ($"{word[..cut]}- {word[cut..]}", 2) })
            if (Ui.Layout(name, TMin, width, Line(TMin) * lines + 1, Ui.Bold, lines, lineK: 1.06f) is { Fits: true } b) return b;
        return null;
    }

    /// <summary>
    /// A weapon as a picture: tier (1P: and name) bottom left, element bottom right, and a tag when it can combine, fuse or
    /// feed now. <paramref name="nameH"/>: a strip under the picture for its name (2P).
    /// </summary>
    private void PictureTile(CanvasItem c, World w, int p, Rect2 r, int index, bool focus, bool partner, bool named, float nameH)
    {
        WeaponSlot ws = w.WeaponAt(p, index);
        WeaponDef wd = w.Content.WeaponList[ws.Weapon];
        (string? elem, bool filled) = ElementOf(w, p, ws.Weapon);
        Ui.Box(c, r, Ui.Tile, focus ? Ui.Focus : Ui.LineIdle, focus ? FocusW : Hair, RSm);
        if (partner) for (int k = 0; k < 2; k++) Ui.Frame(c, r.Grow(1 + k * 3), Ui.Txt2, 1, RSm + k * 3);
        if (nameH > 0 && TileName(wd, r.Size.X) is Ui.Block nb)
            Ui.Draw(c, new Vector2(r.Position.X + S1, r.End.Y - nameH + (nameH - nb.Height) / 2 - 2), nb, Ui.Txt, r.Size.X - 2 * S1, HorizontalAlignment.Center);
        Rect2 whole = r;
        r = r with { Size = new Vector2(r.Size.X, r.Size.Y - nameH) }; // the rest is the picture's
        float line = Line(TMin), foot = named ? line : 0, pw = MathF.Min(r.Size.X - 6, (r.Size.Y - foot - 6) * BuildModels.WeaponAspect), ph = pw / BuildModels.WeaponAspect;
        if (BuildModels.Weapon(wd.Id, c, ph) is Texture2D pic) c.DrawTextureRect(pic, new Rect2(r.Position + (r.Size - new Vector2(pw, ph + foot)) / 2, new Vector2(pw, ph)), false);
        else if (nameH <= 0) Ui.TextMid(c, r.Position, r.Size.Y, Ui.First(r.Size.X - 2 * S1, TMin, Ui.Bold, wd.ShortDisplay, wd.ShortDisplay.Split(' ')[0]), TMin, Ui.Txt, Ui.Bold, r.Size.X, HorizontalAlignment.Center);
        string tier = TierWord(w, ws);
        if (named) tier = Ui.First(r.Size.X - 2 * S1 - 6 - (elem != null ? IconMin + S1 : 0), TMin, Ui.Bold, $"{wd.Display} {tier}", $"{wd.ShortDisplay} {tier}", tier);
        Ui.Box(c, new Rect2(r.Position.X + 3, r.End.Y - 3 - line, Ui.Width(tier, TMin, Ui.Bold) + 2 * S1, line), Ui.Tile with { A = 0.75f }, null, 0, RSm); // over a busy picture the tier still reads
        Ui.Text(c, new Vector2(r.Position.X + 3 + S1, r.End.Y - 3 - line), tier, TMin, Ui.Txt, Ui.Bold, r.Size.X - 2 * S1 - 6 - (elem != null ? IconMin + S1 : 0));
        if (elem != null) Ui.Element(c, elem, r.End - new Vector2(IconMin + S1, IconMin + S1), IconMin, filled);
        if (Deeds(w, p, index) is { Count: > 0 } d && d[0].Ready)
        {
            string tag = d[0].Kind switch { CraftKind.Combine => "2×", CraftKind.Fuse => "FUSE", _ => "FEED" };
            float gw = Ui.Width(tag, TMin, Ui.Bold) + S2;
            var tr = new Rect2(r.End.X - S1 - gw, r.Position.Y + S1, gw, line - 2);
            Ui.Box(c, tr, Ui.ChainBlue, null, 0, RSm);
            Ui.TextMid(c, tr.Position, tr.Size.Y, tag, TMin, Ui.Ink, Ui.Bold, gw, HorizontalAlignment.Center);
        }
        if (focus) SellBar(c, whole, p);
    }

    /// <summary>The box's title row: a name, and one fact at its right end. Returns the y under it.</summary>
    private static float BoxTitle(CanvasItem c, Rect2 b, string right, params string[] name)
    {
        float rw = right.Length > 0 ? Ui.Width(right, TMin) + S3 : 0, room = b.Size.X - rw;
        Ui.Text(c, b.Position, Ui.First(room, TLabel, Ui.Bold, name), TLabel, Ui.Txt, Ui.Bold, room);
        if (rw > 0) Ui.Text(c, new Vector2(b.End.X - rw + S3, b.Position.Y + (Line(TLabel) - Line(TMin)) / 2), right, TMin, Ui.Txt2);
        return b.Position.Y + Line(TLabel) + 2;
    }

    private static Rect2 BoxInner(Rect2 box) => box.GrowIndividual(-S3, -S2, -S3, -S1);

    private void WeaponBox(CanvasItem c, World w, int p, BuildPage q, Item cur, List<Deed> deeds, bool kb)
    {
        int size = q.Text;
        Rect2 b = BoxInner(q.Box);
        WeaponSlot ws = w.WeaponAt(p, cur.Index);
        WeaponDef wd = w.Content.WeaponList[ws.Weapon];
        string t = TierWord(w, ws);
        float line = Line(size), y = BoxTitle(c, b, $"≈ {w.PreviewWeapon(p, wd.Id, ws.Tier, cur.Index).Dps:0} DPS", $"{wd.Display} {t}", $"{wd.ShortDisplay} {t}");
        // The last line: what it sells for, beside its button.
        float foot = b.End.Y - line;
        if (w.WeaponCount(p) > 1)
        {
            string sell = $"Sell ◎{w.SellValue(p, cur.Index)}";
            float x = b.End.X - (Ui.Width("hold", size) + S1 + Ui.ButtonWidth("X", kb, (int)IconMin) + S1 + Ui.Width(sell, size));
            x += Ui.TextMid(c, new Vector2(x, foot), line, "hold", size, Ui.Txt2) + S1;
            x += Ui.Button(c, new Vector2(x, foot + (line - IconMin) / 2), "X", kb, (int)IconMin) + S1;
            Ui.TextMid(c, new Vector2(x, foot), line, sell, size, Ui.Txt2);
            Tap(kb, b.End.X - (Ui.Width("hold", size) + S1 + Ui.ButtonWidth("X", kb, (int)IconMin) + S1 + Ui.Width(sell, size)), b.End.X, foot, line, "hold X");
        }
        if (q.Unfolded && foot - y >= (deeds.Count + 3) * line) // room to say what it is before what it can become
            y += Ui.Draw(c, new Vector2(b.Position.X, y), SentenceBlock(WeaponWords(w, wd), size, b.Size.X, MathF.Min(line * 3, foot - y - (deeds.Count + 1) * line) + 2), Ui.Txt, b.Size.X) + S2;
        int ready = deeds.Count(d => d.Ready);
        for (int i = 0; i < deeds.Count && y + line <= foot + 0.5f; i++)
        {
            Deed d = deeds[i];
            float x = b.Position.X;
            if (i > 0 || !d.Ready)
            {
                string[] words = d.Ready ? [.. d.Words.Select(o => "or " + char.ToLowerInvariant(o[0]) + o[1..])] : d.Words;
                Ui.Text(c, new Vector2(x, y), Ui.First(b.Size.X, size, null, words), size, d.Ready ? Ui.ChainBlue : Ui.Txt2, null, b.Size.X);
                y += line;
                continue;
            }
            x += Ui.Button(c, new Vector2(x, y + (line - IconMin) / 2), "A", kb, (int)IconMin) + S2;
            Ui.Text(c, new Vector2(x, y), Ui.First(b.End.X - x, size, Ui.Bold, d.Words), size, Ui.ChainBlue, Ui.Bold, b.End.X - x);
            Tap(kb, b.Position.X, b.End.X, y, line, "A");
            y += line;
            float left = foot - y - Math.Min(ready - 1, 1) * line; // the next way keeps its line
            if (d.Result.Length == 0 || left < line - 0.5f) continue;
            string result = d.Result;
            if (q.Unfolded && d.Kind == CraftKind.Fuse && w.PreviewFuse(p, d.A, d.B) is FusePreview f)
            {
                float dps = w.EstimateDps(p, f.ResultId, w.FusedLevel(w.WeaponAt(p, d.A).Tier, w.WeaponAt(p, d.B).Tier));
                float parent = new[] { d.A, d.B }.Max(k => w.EstimateDps(p, w.WeaponId(p, k), w.WeaponAt(p, k).Tier));
                result = $"{result.TrimEnd('.')}. ≈ {dps:0} DPS, ×{(dps / MathF.Max(1f, parent)).ToString("0.#", CultureInfo.InvariantCulture)} your stronger one.";
            }
            Ui.Block say = SentenceBlock(result, size, b.Size.X, left + 0.5f);
            if (say.Fits) y += Ui.Draw(c, new Vector2(b.Position.X, y), say, Ui.Txt2, b.Size.X);
        }
        if (deeds.Count == 0 && y + line <= foot + 0.5f)
        {
            Ui.Text(c, new Vector2(b.Position.X, y), IsEvolved(w, ws.Weapon) ? "Feed it a parent weapon" : "Top tier", size, Ui.Txt2);
            y += line;
        }
        // Tips on: this weapon's tip, where a line is free.
        if (!TipsOn(p) || foot - y < line - 0.5f || TipKey(w, p, cur) is not string key || !Tips.TryGetValue(key, out string? text) || !Ui.FitsAt(text, size, b.Size.X - IconMin - S2)) return;
        Mark(c, new Vector2(b.Position.X, foot - line + (line - IconMin) / 2), "?");
        Ui.Text(c, new Vector2(b.Position.X + IconMin + S2, foot - line), text, size, Ui.ChainBlue);
    }

    private static void SlotBox(CanvasItem c, World w, int p, BuildPage q, string slot)
    {
        Rect2 b = BoxInner(q.Box);
        string word = Ui.SlotWord(slot).ToLowerInvariant();
        if (w.ImplantIn(p, slot) is not string id)
        {
            float at = BoxTitle(c, b, word, "Empty slot");
            Ui.Draw(c, new Vector2(b.Position.X, at), Ui.Layout("Implants come from picks.", q.Text, b.Size.X, b.End.Y - at), Ui.Txt2, b.Size.X);
            return;
        }
        MutationBox(c, w, p, q, id, word);
    }

    /// <summary>1–2P: the serum or item in focus, by its full name (a quarter says it under the open list instead).</summary>
    private static void OwnedBox(CanvasItem c, World w, int p, BuildPage q, Item it)
    {
        int list = ListOf(it.Row);
        Owned o = q.Lists[list]!.Own[it.Index];
        string have = o.Count > 1 ? $"you have {o.Count}" : list == 0 ? "serum" : "item";
        if (list == 0) { MutationBox(c, w, p, q, o.Id, have); return; }
        Rect2 b = BoxInner(q.Box);
        float y = BoxTitle(c, b, have, w.Content.Item(o.Id).Display, o.Name);
        Ui.Draw(c, new Vector2(b.Position.X, y), SentenceBlock(DoesOf(w, list, o.Id), q.Text, b.Size.X, b.End.Y - y + 0.5f), Ui.Txt2, b.Size.X);
    }

    /// <summary>What an implant or serum does, and how far its strain is.</summary>
    private static void MutationBox(CanvasItem c, World w, int p, BuildPage q, string id, string right)
    {
        Rect2 b = BoxInner(q.Box);
        MutationDef m = w.Content.Mutation(id);
        float y = BoxTitle(c, b, right, m.Display, BuildSheet.ShortName(m.Display)), foot = b.End.Y - Line(TMin);
        Ui.Block does = SentenceBlock(m.Description, q.Text, b.Size.X, foot - y + 0.5f);
        y += Ui.Draw(c, new Vector2(b.Position.X, y), does, Ui.Txt2, b.Size.X) + S2;
        if (w.Content.StrainForTag(m.Strain) is not StrainDef st) return;
        if (q.Unfolded && y + (st.Sets.Length + 1) * (Line(q.Text) + 2) <= b.End.Y) // room for what the strain's sets give
        {
            StrainFoot(c, w, p, m.Strain, b.Position.X, y);
            y += Line(TMin) + 2;
            int have = w.StrainCount(p, m.Strain);
            foreach (SetBonusDef set in st.Sets.OrderBy(x => x.Count))
            {
                Ui.Block say = SentenceBlock($"{set.Count}: {set.Description}", q.Text, b.Size.X - IconMin - S2, b.End.Y - y + 0.5f);
                if (!say.Fits) return;
                Ui.Draw(c, G.Star, new Vector2(b.Position.X, y + (Line(q.Text) - IconMin) / 2), IconMin, have >= set.Count ? Ui.Txt : Ui.Off);
                y += Ui.Draw(c, new Vector2(b.Position.X + IconMin + S2, y), say, have >= set.Count ? Ui.Txt : Ui.Txt2, b.Size.X - IconMin - S2) + 2;
            }
            return;
        }
        StrainFoot(c, w, p, m.Strain, b.Position.X, foot);
    }

    private static float StrainWidth(World w, int p, string strain) => w.Content.StrainForTag(strain) is not StrainDef st ? 0
        : w.StrainCount(p, strain) is var have && (st.Sets.Length > 0 ? st.Sets.Max(z => z.Count) : have) is var of ? IconMin + S2 + Ui.Width($"{st.Display} {Math.Min(have, of)}/{of}", TMin, Ui.Bold) + S1 + st.Sets.Count(z => z.Count <= have) * IconMin : 0;

    /// <summary>"Volt 3/3 ★": how far a strain is, a star for each set bonus that's on.</summary>
    private static void StrainFoot(CanvasItem c, World w, int p, string strain, float x, float y)
    {
        if (w.Content.StrainForTag(strain) is not StrainDef st) return;
        int have = w.StrainCount(p, strain), of = st.Sets.Length > 0 ? st.Sets.Max(z => z.Count) : have, on = st.Sets.Count(z => z.Count <= have);
        float iy = y + (Line(TMin) - IconMin) / 2;
        Ui.TagMark(c, st.Tag, new Vector2(x, iy), IconMin);
        x += IconMin + S2;
        x += Ui.Text(c, new Vector2(x, y), $"{st.Display} {Math.Min(have, of)}/{of}", TMin, Ui.Txt, Ui.Bold) + S1;
        for (int i = 0; i < on; i++, x += IconMin) Ui.Draw(c, G.Star, new Vector2(x, iy), IconMin, Ui.Txt);
    }

    /// <summary>A quarter's box with a list in it: its boxes, and what the one in focus does.</summary>
    private static void ListBox(CanvasItem c, World w, BuildPage q, Item it, bool kb)
    {
        float line = Line(TMin);
        if (q.Open < 0 || q.Lists[q.Open] is not { Own.Count: > 0 } own)
        {
            Rect2 b = BoxInner(q.Box);
            float at = BoxTitle(c, b, "", q.Open == 0 ? "No serums yet" : "No items yet");
            Ui.Text(c, new Vector2(b.Position.X, at), q.Open == 0 ? "From picks." : "From the shop.", TMin, Ui.Txt2);
            return;
        }
        int on = it.Kind == Kind.Owned ? it.Index : -1;
        Boxes(c, own, on, q.Open, kb);
        float x = q.Box.Position.X + S2, width = q.Box.Size.X - 2 * S2;
        if (on < 0)
        {
            x += Ui.Button(c, new Vector2(x, q.EffectY + (line - IconMin) / 2), "A", kb, (int)IconMin) + S2;
            Ui.Text(c, new Vector2(x, q.EffectY), "See what each one does", TMin, Ui.Txt2);
            Tap(kb, q.Box.Position.X + S2, q.Box.End.X - S2, q.EffectY, line, "A");
            return;
        }
        Ui.Draw(c, new Vector2(x, q.EffectY), SentenceBlock(DoesOf(w, q.Open, own.Own[on].Id), TMin, width, q.Box.End.Y - S1 - q.EffectY + 0.5f), Ui.Txt, width);
    }

    /// <summary>A list's boxes on the page in view, and which page that is, with an arrow each way there is more.</summary>
    private static void Boxes(CanvasItem c, OwnList own, int on, int list, bool kb)
    {
        foreach ((int k, Rect2 r) in own.Cells)
        {
            Ui.Box(c, r, Ui.ButtonBg, k == on ? Ui.Focus : Ui.LineIdle, k == on ? FocusW : Hair, RSm);
            Ui.TextMid(c, r.Position, r.Size.Y, OwnedWords(own.Own[k]), TMin, Ui.Txt, null, r.Size.X, HorizontalAlignment.Center);
        }
        if (own.Pages < 2) return;
        Rect2 m = own.Pager;
        Vector2 half = own.OnHeading ? new Vector2(m.Size.X / 2, m.Size.Y) : new Vector2(m.Size.X, m.Size.Y / 2);
        Spot(kb, new Rect2(m.Position, half), PageSpot + list * 2);
        Spot(kb, new Rect2(m.End - half, half), PageSpot + list * 2 + 1);
        if (!own.OnHeading || m.Size.X > 2 * PageArrow) Ui.TextMid(c, m.Position, m.Size.Y, $"{own.Page + 1}/{own.Pages}", TMin, Ui.Txt2, Ui.Bold, m.Size.X, HorizontalAlignment.Center);
        if (own.OnHeading) // on the heading's line: an arrow each side
        {
            Arrow(c, new Vector2(m.Position.X + PageArrow / 2 - 2, m.GetCenter().Y), -1, own.Page > 0);
            Arrow(c, new Vector2(m.End.X - PageArrow / 2 + 2, m.GetCenter().Y), +1, own.Page < own.Pages - 1);
            return;
        }
        Arrow(c, new Vector2(m.GetCenter().X, m.Position.Y + 7), -1, own.Page > 0);
        Arrow(c, new Vector2(m.GetCenter().X, m.End.Y - 7), +1, own.Page < own.Pages - 1);
    }

    private static void Arrow(CanvasItem c, Vector2 mid, int dir, bool on) =>
        c.DrawColoredPolygon([mid + new Vector2(-8, -5 * dir), mid + new Vector2(8, -5 * dir), mid + new Vector2(0, 6 * dir)], on ? Ui.Txt : Ui.Off with { A = 0.4f });

    // ================================================================== words

    /// <summary>"About this" for an implant, serum or item you hold: what it does, its strain and sets, what it does for your weapons.</summary>
    private static ModalText OwnedContent(World w, int p, string id, bool item)
    {
        var lines = new List<Line>();
        Color tx = Ui.Txt, t2 = Ui.Txt2;
        void WithBuild(List<string> rows)
        {
            if (rows.Count > 0) lines.Add(new("With your build", t2, Caps: true));
            foreach (string r in rows) lines.Add(new(Cap(r), tx));
        }
        if (item)
        {
            ItemDef d = w.Content.Item(id);
            lines.Add(new(d.Description, tx));
            lines.Add(new($"Item · you have {w.Items(p).Count(x => x == id)}", t2, Icon: Ui.PictureOf(w.Content.Item(id))));
            WithBuild(AffectedWeapons(w, p, d.Modifiers));
            return new([d.Display.ToUpperInvariant()], lines);
        }
        MutationDef m = w.Content.Mutation(id);
        lines.Add(new(m.Description, tx));
        if (m.Kind == MutationKind.Implant) lines.Add(new($"{Ui.SlotWord(m.Slot)} implant", t2, Slot: m.Slot));
        else lines.Add(new($"Serum · you have {w.Mutations(p).ToArray().Count(x => x == id)}", t2, Icon: Ui.PictureOf(w.Content.Mutation(id))));
        if (w.Content.StrainForTag(m.Strain) is StrainDef st)
        {
            int have = w.StrainCount(p, m.Strain);
            lines.Add(new($"{st.Display} strain {have}", tx, Bold: true, Tag: st.Tag));
            foreach (SetBonusDef set in st.Sets.OrderBy(x => x.Count))
                lines.Add(new($"{set.Count}-set{SetState(set.Count, have, have)}: {set.Description}", have >= set.Count ? tx : t2, Icon: G.Star, IconColor: have >= set.Count ? Ui.StrainColor(st.Tag) : Ui.Off));
        }
        WithBuild(AffectedWeapons(w, p, m.Modifiers));
        return new([m.Display.ToUpperInvariant()], lines);
    }

    // ================================================================== checks

    /// <summary>The fit probe: every panel's BUILD with <paramref name="kind"/> selected ("slot", "tile", "serums", "items", "serum", "item"; index −1 = the last).</summary>
    internal void ProbeBuild(World w, string kind, int index)
    {
        ProbeState(2, false);
        using var cap = new TextCap(w.Setup.PlayerCount);
        for (int p = 0; p < w.Setup.PlayerCount; p++)
        {
            Panel s = _p[p];
            int list = kind is "items" or "item" ? 1 : 0;
            if (kind is "serum" or "item") s.Focus[2] = (FirstRow(list), 0);
            Kind want = kind switch { "slot" => Kind.Slot, "tile" => Kind.Tile, "serum" or "item" => Kind.Owned, _ => Kind.OwnedButton };
            List<Item> of = [.. Items(w, p, 2, LayoutFor(w, p)).Where(i => i.Kind == want && (want != Kind.Owned || ListOf(i.Row) == list))];
            if (of.Count == 0) { s.Focus[2] = (0, 0); continue; }
            Item to = want == Kind.OwnedButton ? of[list] : of[index < 0 ? ^1 : Math.Min(index, of.Count - 1)];
            s.Focus[2] = (to.Row, to.Col);
        }
    }

    /// <summary>Self-test: from the first tile, the stick reaches everything on BUILD (each body slot, weapon, list button, serum and item) and leaves it upwards. Null when it does.</summary>
    internal string? ReachesAll(World w)
    {
        using var cap = new TextCap(w.Setup.PlayerCount);
        for (int p = 0; p < w.Setup.PlayerCount; p++)
        {
            Panel s = _p[p];
            s.Section = 2;
            Lay l = LayoutFor(w, p);
            var seen = new HashSet<(Kind, int, int)>();
            var todo = new Queue<(int Row, int Col)>();
            todo.Enqueue((0, 0));
            bool up = false;
            while (todo.TryDequeue(out (int, int) at))
            {
                s.Focus[2] = at;
                List<Item> items = Items(w, p, 2, l);
                Item cur = Focused(s, items);
                if (!seen.Add((cur.Kind, cur.Index, cur.Kind == Kind.Owned ? ListOf(cur.Row) : 0))) continue;
                foreach ((int dx, int dy) in new[] { (-1, 0), (1, 0), (0, -1), (0, 1) })
                    if (MoveBuild(items, cur, dx, dy) is Item to) todo.Enqueue((to.Row, to.Col));
                    else up = true;
            }
            int want = w.WeaponCount(p) + (l.Small ? 2 : 0) + Ui.BodySlots.Count + OwnedOf(w, p, 0).Count + OwnedOf(w, p, 1).Count;
            Array.Clear(s.Focus);
            if (seen.Count != want || !up) return $"P{p + 1}: the stick reaches {seen.Count} of {want} things on BUILD{(up ? "" : ", and never READY")}";
        }
        return null;
    }
}
