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
/// What a 3–4P panel does its own way (Q-195): one top bar with the tabs in it, one shared help line between the panels,
/// and BUILD as pictures: your body wearing its implants on the left, weapon tiles on the right, a button each for serums
/// and items, and one box that explains whatever is selected. 1–2P don't come here.
/// </summary>
public sealed partial class BreakScreen
{
    // Focus rows on a quarter's BUILD: tiles 0, the two buttons 1, the open list from 2, the body slots from BodyRow.
    private const int ButtonRow = 1, ListRow0 = 2, BodyRow = 1000;

    // ================================================================== the top bar

    /// <summary>Where the tabs go in the header: after "P1", before the money (which can be four digits).</summary>
    private static Rect2 QuarterTabs(World w, int p, Lay l)
    {
        float x = l.Frame.Position.X + S3 + IconMin + S2 + Ui.Width($"P{p + 1}", TLabel, Ui.Bold) + S2;
        float right = l.Ready.Position.X - S3 - (w.IsPrepBreak ? 0 : IconMin + S1 + Ui.Width(Money(w.Currency(p)), TMin, Ui.Bold) + S2);
        return new Rect2(x, l.Ready.Position.Y, right - x, l.Ready.Size.Y);
    }

    /// <summary>
    /// The tabs at their own widths; the current one is a filled box with the owner's line under it. Too long: they move
    /// closer, then badges keep only their number, then (four tabs at 115% text) the others show a glyph for their word, last first.
    /// </summary>
    private void QuarterTabRow(CanvasItem c, World w, int p, Lay l, int on)
    {
        Rect2 r = l.Tabs;
        if (w.IsPrepBreak)
        {
            string label = PrepLabel(w, p);
            Ui.TextMid(c, r.Position, r.Size.Y, Ui.First(r.Size.X, TMin, Ui.Bold, label, label.Replace("STARTING ", "", StringComparison.Ordinal)), TMin, Ui.Txt2, Ui.Bold, r.Size.X);
            return;
        }
        List<int> ids = TabOrder(w, p);
        string Label(int i) => UiHost.Sections.Get(SectionId(i))?.Label ?? SectionId(i);
        string Glyph(int i) => Ui.IconByName(UiHost.Sections.Get(SectionId(i))?.Glyph) is { Length: > 0 } g ? g : G.Stat;
        var words = new HashSet<int>(ids);
        bool numbers = false;
        float pad = 7, gap;
        string Badge(int i) => TabBadge(w, p, i) is var b && numbers && b.Length > 1 ? b.TrimStart('⇧', '⛓') : b;
        float Width(int i) => (words.Contains(i) ? Ui.Width(Label(i), TMin, Ui.Bold) : IconMin) + (Badge(i).Length > 0 ? S1 + Ui.Width(Badge(i), TMin, Ui.Bold) : 0) + 2 * pad;
        for (int step = 0; ; step++)
        {
            gap = ids.Count > 1 ? MathF.Min(S3, (r.Size.X - ids.Sum(Width)) / (ids.Count - 1)) : 0;
            int drop = ids.Count + 1 - step; // steps 2 on: a word less each
            if (gap >= (step == 0 ? 0 : 1) || drop < 0) break;
            if (step == 0) pad = 5;
            else if (step == 1) numbers = true;
            else if (drop < ids.Count && ids[drop] != on) words.Remove(ids[drop]);
        }
        float x = r.Position.X;
        foreach (int i in ids)
        {
            var tr = new Rect2(x, r.Position.Y, Width(i), r.Size.Y);
            Color col = i == on ? Ui.Txt : SectionEnabled(w, p, i) ? Ui.Txt2 : Ui.Off;
            if (i == on)
            {
                Ui.Box(c, tr, Ui.Tile, null, 0, RSm);
                c.DrawRect(new Rect2(tr.Position.X + 2, tr.End.Y - 3, tr.Size.X - 4, 3), Ui.PlayerColor(p));
            }
            float tx = x + pad;
            if (words.Contains(i)) tx += Ui.TextMid(c, new Vector2(tx, tr.Position.Y), tr.Size.Y, Label(i), TMin, col, Ui.Bold);
            else { Ui.Draw(c, Glyph(i), new Vector2(tx, tr.Position.Y + (tr.Size.Y - IconMin) / 2), IconMin, col); tx += IconMin; }
            if (Badge(i) is { Length: > 0 } b) Ui.TextMid(c, new Vector2(tx + S1, tr.Position.Y), tr.Size.Y, b, TMin, i == on ? Ui.Txt : Ui.ChainBlue, Ui.Bold);
            x += tr.Size.X + gap;
        }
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
            if (s.Section == 1) x.Add(("X", "Lock"));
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
            if (hold) x += Ui.TextMid(c, new Vector2(x, y), h, "hold", TMin, Ui.Txt2) + S1;
            if (pad) x += Ui.Button(c, new Vector2(x, y + (h - HelpGlyph) / 2), b, false, (int)HelpGlyph) + S1;
            if (key) x += Ui.Button(c, new Vector2(x, y + (h - HelpGlyph) / 2), b, true, (int)HelpGlyph) + S1;
            if (label.Length > 0) x += Ui.TextMid(c, new Vector2(x, y), h, label, TMin, Ui.Txt2) + HelpGap;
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

    /// <summary>A quarter's BUILD: the body column and its picture, the tiles, the two buttons, the box, and the list's boxes on the page in view.</summary>
    private sealed class Quarter
    {
        public Rect2 Body, Box;
        public Rect2[] Tiles = [];
        public Rect2[] Buttons = [];
        public string[] Slots = [];
        public Rect2[][] SlotBoxes = [];
        /// <summary>The open list (−1 none, 0 serums, 1 items), every row of it, and the page in view.</summary>
        public int Open = -1, Page, Pages = 1, PerPage = 1;
        public List<Owned> List = [];
        public List<List<int>> Rows = [];
        public Dictionary<int, Rect2> Cells = [];
        /// <summary>The column the page mark needs: "1/3", wider from ten pages on.</summary>
        public float PagerW;
        public float EffectY;
    }

    private static List<Owned> OwnedOf(World w, int p, int list)
    {
        List<(string Id, string Name, int Count)> own = list == 0
            ? [.. w.Mutations(p).ToArray().Where(id => w.Content.Mutation(id).Kind == MutationKind.Serum).GroupBy(x => x).Select(g => (g.Key, w.Content.Mutation(g.Key).Display, g.Count()))]
            : [.. w.Items(p).ToArray().GroupBy(x => x).Select(g => (g.Key, w.Content.Item(g.Key).Display, g.Count()))];
        return [.. own.Select(o => new Owned(o.Id, BuildSheet.ShortName(o.Name) is var s && own.Count(x => BuildSheet.ShortName(x.Name) == s) == 1 ? s : o.Name, o.Count))];
    }

    private static string OwnedWords(Owned o) => o.Count > 1 ? $"{o.Name} ×{o.Count}" : o.Name;

    private static string DoesOf(World w, int list, string id) => list == 0 ? w.Content.Mutation(id).Description : w.Content.Item(id).Description;

    /// <summary>The open list: the button in focus opens its own; inside a list it stays open.</summary>
    private static int OpenList(Panel s) => s.Focus[2].Row switch { >= BodyRow or < ButtonRow => -1, ButtonRow => Math.Clamp(s.Focus[2].Col, 0, 1), _ => s.OwnedList };

    private Quarter QuarterFor(World w, int p, Lay l)
    {
        Panel s = _p[p];
        Rect2 sec = l.Section;
        var q = new Quarter { Slots = [.. Ui.BodySlots] };
        float bodyW = MathF.Round(sec.Size.X * 0.29f), gap = S2;
        // The body: as large as its column allows, a picture of a fixed shape.
        float bw = MathF.Min(bodyW, sec.Size.Y * BuildModels.BodyAspect), bh = bw / BuildModels.BodyAspect;
        q.Body = new Rect2(sec.Position.X + (bodyW - bw) / 2, sec.Position.Y + (sec.Size.Y - bh) / 2, bw, bh);
        BuildModels.Body? body = BuildModels.BodyOf(w, p, FromBehind(s, q.Slots));
        q.SlotBoxes = [.. q.Slots.Select((slot, i) => body != null && body.Slots.TryGetValue(slot, out Rect2[]? at) && at.Length > 0
            ? [.. at.Select(b => new Rect2(q.Body.Position + b.Position * q.Body.Size, b.Size * q.Body.Size))]
            : FlatSlot(q.Body, i))];

        var right = new Rect2(sec.Position.X + bodyW + S3, sec.Position.Y, sec.Size.X - bodyW - S3, sec.Size.Y);
        float line = Line(TMin), btnH = line + S3, tileH = MathF.Min(94, (right.Size.Y - btnH - 2 * gap) * 0.345f);
        q.Tiles = Cells(right, w.SlotsShown(p), tileH, S2);
        q.Buttons = Cells(new Rect2(right.Position.X, right.Position.Y + tileH + gap, right.Size.X, btnH), 2, btnH, S2);
        float by = q.Buttons[0].End.Y + gap;
        q.Box = new Rect2(right.Position.X, by, right.Size.X, right.End.Y - by);

        q.Open = OpenList(s);
        if (q.Open < 0) return q;
        q.List = OwnedOf(w, p, q.Open);
        if (q.List.Count == 0) return q;
        // The boxes, in rows; under them the effect of the one you're on (two lines where any needs it).
        Rect2 inner = q.Box.GrowIndividual(-S2, -S2, -S2, -S1);
        float cellH = line + CellPad, step = cellH + S1;
        int effect = q.List.Any(o => !Ui.Fits(DoesOf(w, q.Open, o.Id), TMin, inner.Size.X)) ? 2 : 1;
        q.PerPage = Math.Max(1, (int)((inner.Size.Y - effect * line + S1) / step));
        q.Rows = Flow(q.List, inner.Size.X);
        q.Pages = (q.Rows.Count + q.PerPage - 1) / q.PerPage;
        foreach (string widest in new[] { "8/8", "88/88" })
        {
            if (q.Pages < 2 || (q.Pages < 10 && q.PagerW > 0)) break;
            q.PagerW = MathF.Max(IconMin, Ui.Width(widest, TMin, Ui.Bold));
            q.Rows = Flow(q.List, inner.Size.X - q.PagerW - S2);
            q.Pages = (q.Rows.Count + q.PerPage - 1) / q.PerPage;
        }
        q.Page = Math.Clamp(s.Focus[2].Row - ListRow0, 0, q.Rows.Count - 1) / q.PerPage;
        float wide = inner.Size.X - (q.Pages > 1 ? q.PagerW + S2 : 0);
        for (int i = q.Page * q.PerPage; i < Math.Min(q.Rows.Count, (q.Page + 1) * q.PerPage); i++)
        {
            float x = inner.Position.X, y = inner.Position.Y + (i - q.Page * q.PerPage) * step;
            // A full row's boxes share what's left over, so the right edges line up.
            float natural = q.Rows[i].Sum(k => CellW(q.List[k])) + S1 * (q.Rows[i].Count - 1), extra = i < q.Rows.Count - 1 ? (wide - natural) / q.Rows[i].Count : 0;
            foreach (int k in q.Rows[i])
            {
                float cw = MathF.Min(CellW(q.List[k]) + extra, wide);
                q.Cells[k] = new Rect2(x, y, cw, cellH);
                x += cw + S1;
            }
        }
        q.EffectY = inner.End.Y - effect * line;
        return q;
    }

    private const float CellPad = 2;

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

    private void QuarterItems(List<Item> items, World w, int p, Lay l)
    {
        Quarter q = QuarterFor(w, p, l);
        for (int i = 0; i < w.WeaponCount(p); i++) items.Add(new Item(Kind.Tile, i, 0, i, q.Tiles[i]));
        for (int i = 0; i < 2; i++) items.Add(new Item(Kind.OwnedButton, i, ButtonRow, i, q.Buttons[i]));
        for (int r = 0; r < q.Rows.Count; r++)
            for (int k = 0; k < q.Rows[r].Count; k++)
                items.Add(new Item(Kind.Owned, q.Rows[r][k], ListRow0 + r, k, q.Cells.TryGetValue(q.Rows[r][k], out Rect2 at) ? at : new Rect2(q.Box.Position, Vector2.Zero)));
        for (int i = 0; i < q.Slots.Length; i++) items.Add(new Item(Kind.Slot, i, BodyRow + i, 0, q.SlotBoxes[i].Aggregate((a, b) => a.Merge(b))));
    }

    // ================================================================== BUILD: moving around

    /// <summary>
    /// The stick goes where it points: body slots up and down on the left, → to the row beside them; tiles, buttons and
    /// list on the right, ← from their left end to the body slot beside them. Null: ↑ out of the top (READY).
    /// </summary>
    private static Item? MoveQuarter(Panel s, List<Item> items, Item cur, int dx, int dy)
    {
        static Item Near(IEnumerable<Item> of, float y) => of.OrderBy(i => MathF.Abs(i.Rect.GetCenter().Y - y)).First();
        List<Item> body = [.. items.Where(i => i.Kind == Kind.Slot)];
        float cy = cur.Rect.GetCenter().Y;
        if (cur.Kind == Kind.Slot)
        {
            if (dy < 0 && cur.Index == 0) return null;
            if (dy != 0) return body[Math.Clamp(cur.Index + dy, 0, body.Count - 1)];
            return dx > 0 ? Near(items.Where(i => i.Col == 0 && i.Row < ListRow0), cy) : cur;
        }
        if (dy < 0 && !items.Exists(i => i.Row < cur.Row)) return null;
        if (dx < 0 && cur.Col == 0 && body.Count > 0) return cur.Kind == Kind.Tile ? body[0] : Near(body, cy);
        if (dy < 0 && cur.Row == ListRow0) return items.First(i => i.Kind == Kind.OwnedButton && i.Index == s.OwnedList);
        List<Item> right = [.. items.Where(i => i.Kind != Kind.Slot)];
        if (cur.Kind == Kind.Owned && dy != 0)
        {
            // A row on another page has no place on screen yet: keep to the same share of the row.
            int to = Math.Clamp(cur.Row + dy, ListRow0, right.Max(i => i.Row)), n = right.Count(i => i.Row == cur.Row), m = right.Count(i => i.Row == to);
            return right.First(i => i.Row == to && i.Col == Math.Clamp((int)MathF.Round((cur.Col + 0.5f) * m / n - 0.5f), 0, m - 1));
        }
        Item next = Move(right, cur, dx, dy);
        if (next.Kind == Kind.Owned && cur.Kind == Kind.OwnedButton) s.OwnedList = cur.Index; // into the list of the button you came from
        return next;
    }

    /// <summary>From the Serums or Items button into its list.</summary>
    private static void EnterList(World w, int p, Panel s, int list)
    {
        s.OwnedList = list;
        if (OwnedOf(w, p, list).Count > 0) s.Focus[2] = (ListRow0, 0);
    }

    // ================================================================== BUILD: what a weapon can do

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
            if (cp.Blocked == null) now.Add(new(CraftKind.Combine, Math.Min(i, twin), Math.Max(i, twin), [$"Combine both into T{cp.ToTier} · free", $"Combine into T{cp.ToTier}"], $"×{cp.DamageRatio.ToString("0.##", CultureInfo.InvariantCulture)} damage, and a slot opens"));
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
                    res.Description.Length > 0 ? res.Description : $"≈ {w.EstimateDps(p, f.ResultId, w.FusedLevel(me.Tier, w.WeaponAt(p, k).Tier)):0} DPS, and a slot opens"));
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

    private void DrawQuarter(CanvasItem c, World w, int p, Lay l, Item? cur, bool kb)
    {
        Panel s = _p[p];
        Quarter q = QuarterFor(w, p, l);
        DrawBody(c, w, p, s, q, cur);
        List<Deed> deeds = cur is { Kind: Kind.Tile } on ? Deeds(w, p, on.Index) : [];
        for (int i = 0; i < q.Tiles.Length; i++)
        {
            if (i >= w.WeaponCount(p)) { Dashed(c, q.Tiles[i], Ui.LineIdle); continue; }
            bool focus = cur is { Kind: Kind.Tile } f && f.Index == i, partner = !focus && deeds.Count > 0 && deeds[0].Ready && (deeds[0].A == i || deeds[0].B == i);
            PictureTile(c, w, p, q.Tiles[i], i, focus, partner);
        }
        (int serums, int its) = OwnedCount(w, p);
        for (int i = 0; i < 2; i++)
        {
            bool focus = cur is { Kind: Kind.OwnedButton } f && f.Index == i, open = cur is { Kind: Kind.Owned } && s.OwnedList == i;
            Rect2 r = q.Buttons[i];
            Ui.Box(c, r, Ui.ButtonBg, focus ? Ui.Focus : open ? Ui.Txt2 : Ui.LineIdle, focus ? FocusW : open ? FrameW : Hair, RMd);
            string words = i == 0 ? $"Serums {serums}" : $"Items {its}";
            float x = r.Position.X + (r.Size.X - IconMin - S2 - Ui.Width(words, TMin, Ui.Bold)) / 2;
            Ui.Draw(c, i == 0 ? G.Serum : G.Item, new Vector2(x, r.Position.Y + (r.Size.Y - IconMin) / 2), IconMin, Ui.Txt);
            Ui.TextMid(c, new Vector2(x + IconMin + S2, r.Position.Y), r.Size.Y, words, TMin, Ui.Txt, Ui.Bold);
        }
        Ui.Box(c, q.Box, Ui.Tile, null, 0, RSm);
        if (cur is not Item it) return;
        switch (it.Kind)
        {
            case Kind.Tile: WeaponBox(c, w, p, q.Box, it, deeds, kb); break;
            case Kind.Slot: SlotBox(c, w, p, q.Box, q.Slots[it.Index]); break;
            default: ListBox(c, w, q, it, kb); break;
        }
    }

    /// <summary>The body in its implants. An empty slot has a dashed ring where its implant would go; the slot you're on has a white box.</summary>
    private static void DrawBody(CanvasItem c, World w, int p, Panel s, Quarter q, Item? cur)
    {
        BuildModels.Body? body = BuildModels.BodyOf(w, p, FromBehind(s, q.Slots));
        if (body != null) c.DrawTextureRect(body.Picture, q.Body, false);
        else Ui.BodySlot(c, q.Body.Position + new Vector2((q.Body.Size.X - Ui.BodySlotWidth(q.Body.Size.Y)) / 2, 0), q.Body.Size.Y, null, Occupied(w, p));
        for (int i = 0; i < q.Slots.Length; i++)
        {
            if (cur is { Kind: Kind.Slot } f && f.Index == i) { foreach (Rect2 r in q.SlotBoxes[i]) Ui.Frame(c, r.Grow(3), Ui.Focus, FocusW, RSm); continue; }
            if (body == null || w.ImplantIn(p, q.Slots[i]) != null) continue;
            // One small empty ring per slot. A piece for the back would sit behind the shoulder: seen from the front its ring goes on the chest.
            Vector2 at = q.SlotBoxes[i].MinBy(b => b.Position.X).GetCenter(); // of a pair, the near one
            if (BuildModels.OnTheBack(q.Slots[i]) && !FromBehind(s, q.Slots) && Array.Find(q.SlotBoxes, b => b.Length == 2) is Rect2[] pair) at = (pair[0].GetCenter() + pair[1].GetCenter()) / 2;
            c.DrawCircle(at, 11, Ui.Surface0 with { A = 0.7f });
            for (int k = 0; k < 8; k++) c.DrawArc(at, 9, k * Mathf.Tau / 8, (k + 0.6f) * Mathf.Tau / 8, 4, Ui.Txt, 1.5f, true);
        }
    }

    /// <summary>A weapon as a picture: tier bottom left, element bottom right, and a tag when it can combine, fuse or feed now.</summary>
    private void PictureTile(CanvasItem c, World w, int p, Rect2 r, int index, bool focus, bool partner)
    {
        WeaponSlot ws = w.WeaponAt(p, index);
        WeaponDef wd = w.Content.WeaponList[ws.Weapon];
        (string? elem, bool filled) = ElementOf(w, p, ws.Weapon);
        Ui.Box(c, r, Ui.Tile, focus ? Ui.Focus : Ui.LineIdle, focus ? FocusW : Hair, RSm);
        if (partner) for (int k = 0; k < 2; k++) Ui.Frame(c, r.Grow(1 + k * 3), Ui.Txt2, 1, RSm + k * 3);
        float pw = MathF.Min(r.Size.X - 6, (r.Size.Y - 6) * BuildModels.WeaponAspect), ph = pw / BuildModels.WeaponAspect;
        if (BuildModels.Weapon(wd.Id) is Texture2D pic) c.DrawTextureRect(pic, new Rect2(r.Position + (r.Size - new Vector2(pw, ph)) / 2, new Vector2(pw, ph)), false);
        else Ui.TextMid(c, r.Position, r.Size.Y, Ui.First(r.Size.X - 2 * S1, TMin, Ui.Bold, wd.ShortDisplay, wd.ShortDisplay.Split(' ')[0]), TMin, Ui.Txt, Ui.Bold, r.Size.X, HorizontalAlignment.Center);
        string tier = TierWord(w, ws);
        float line = Line(TMin);
        Ui.Box(c, new Rect2(r.Position.X + 3, r.End.Y - 3 - line, Ui.Width(tier, TMin, Ui.Bold) + 2 * S1, line), Ui.Tile with { A = 0.75f }, null, 0, RSm); // over a busy picture the tier still reads
        Ui.Text(c, new Vector2(r.Position.X + 3 + S1, r.End.Y - 3 - line), tier, TMin, Ui.Txt, Ui.Bold);
        if (elem != null) Ui.Element(c, elem, r.End - new Vector2(IconMin + S1, IconMin + S1), IconMin, filled);
        if (Deeds(w, p, index) is { Count: > 0 } d && d[0].Ready)
        {
            string tag = d[0].Kind switch { CraftKind.Combine => "2×", CraftKind.Fuse => "FUSE", _ => "FEED" };
            float gw = Ui.Width(tag, TMin, Ui.Bold) + S2;
            var tr = new Rect2(r.End.X - S1 - gw, r.Position.Y + S1, gw, line - 2);
            Ui.Box(c, tr, Ui.ChainBlue, null, 0, RSm);
            Ui.TextMid(c, tr.Position, tr.Size.Y, tag, TMin, Ui.Ink, Ui.Bold, gw, HorizontalAlignment.Center);
        }
        if (focus) SellBar(c, r, p);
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

    private void WeaponBox(CanvasItem c, World w, int p, Rect2 box, Item cur, List<Deed> deeds, bool kb)
    {
        Rect2 b = BoxInner(box);
        WeaponSlot ws = w.WeaponAt(p, cur.Index);
        WeaponDef wd = w.Content.WeaponList[ws.Weapon];
        string t = TierWord(w, ws);
        float line = Line(TMin), y = BoxTitle(c, b, $"≈ {w.PreviewWeapon(p, wd.Id, ws.Tier, cur.Index).Dps:0} DPS", $"{wd.Display} {t}", $"{wd.ShortDisplay} {t}");
        // The last line: what it sells for, beside its button.
        float foot = b.End.Y - line;
        if (w.WeaponCount(p) > 1)
        {
            string sell = $"Sell ◎{w.SellValue(p, cur.Index)}";
            float x = b.End.X - (Ui.Width("hold", TMin) + S1 + Ui.ButtonWidth("X", kb, (int)IconMin) + S1 + Ui.Width(sell, TMin));
            x += Ui.TextMid(c, new Vector2(x, foot), line, "hold", TMin, Ui.Txt2) + S1;
            x += Ui.Button(c, new Vector2(x, foot + (line - IconMin) / 2), "X", kb, (int)IconMin) + S1;
            Ui.TextMid(c, new Vector2(x, foot), line, sell, TMin, Ui.Txt2);
        }
        int ready = deeds.Count(d => d.Ready);
        for (int i = 0; i < deeds.Count && y + line <= foot + 0.5f; i++)
        {
            Deed d = deeds[i];
            float x = b.Position.X;
            if (i > 0 || !d.Ready)
            {
                string[] words = d.Ready ? [.. d.Words.Select(o => "or " + char.ToLowerInvariant(o[0]) + o[1..])] : d.Words;
                Ui.Text(c, new Vector2(x, y), Ui.First(b.Size.X, TMin, null, words), TMin, d.Ready ? Ui.ChainBlue : Ui.Txt2, null, b.Size.X);
                y += line;
                continue;
            }
            x += Ui.Button(c, new Vector2(x, y + (line - IconMin) / 2), "A", kb, (int)IconMin) + S2;
            Ui.Text(c, new Vector2(x, y), Ui.First(b.End.X - x, TMin, Ui.Bold, d.Words), TMin, Ui.ChainBlue, Ui.Bold, b.End.X - x);
            y += line;
            float left = foot - y - Math.Min(ready - 1, 1) * line; // the next way keeps its line
            if (d.Result.Length == 0 || left < line - 0.5f) continue;
            Ui.Block say = SentenceBlock(d.Result, TMin, b.Size.X, left + 0.5f);
            if (say.Fits) y += Ui.Draw(c, new Vector2(b.Position.X, y), say, Ui.Txt2, b.Size.X);
        }
        if (deeds.Count == 0 && y + line <= foot + 0.5f)
        {
            Ui.Text(c, new Vector2(b.Position.X, y), IsEvolved(w, ws.Weapon) ? "Feed it a copy of a parent weapon" : "Top tier", TMin, Ui.Txt2);
            y += line;
        }
        // Tips on: this weapon's tip, where a line is free.
        if (!TipsOn(p) || foot - y < line - 0.5f || TipKey(w, p, cur) is not string key || !Tips.TryGetValue(key, out string? text) || !Ui.Fits(text, TMin, b.Size.X - IconMin - S2)) return;
        Mark(c, new Vector2(b.Position.X, foot - line + (line - IconMin) / 2), "?");
        Ui.Text(c, new Vector2(b.Position.X + IconMin + S2, foot - line), text, TMin, Ui.ChainBlue);
    }

    private static void SlotBox(CanvasItem c, World w, int p, Rect2 box, string slot)
    {
        Rect2 b = BoxInner(box);
        string word = Ui.SlotWord(slot).ToLowerInvariant();
        if (w.ImplantIn(p, slot) is not string id)
        {
            float at = BoxTitle(c, b, word, "Empty slot");
            Ui.Draw(c, new Vector2(b.Position.X, at), Ui.Layout($"No implant for your {word} yet. They come from your picks.", TMin, b.Size.X, b.End.Y - at), Ui.Txt2, b.Size.X);
            return;
        }
        MutationDef m = w.Content.Mutation(id);
        float y = BoxTitle(c, b, word, m.Display, BuildSheet.ShortName(m.Display)), foot = b.End.Y - Line(TMin);
        StrainFoot(c, w, p, m.Strain, b.Position.X, foot);
        Ui.Draw(c, new Vector2(b.Position.X, y), SentenceBlock(m.Description, TMin, b.Size.X, foot - y + 0.5f), Ui.Txt2, b.Size.X);
    }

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

    private static void ListBox(CanvasItem c, World w, Quarter q, Item it, bool kb)
    {
        float line = Line(TMin);
        if (q.List.Count == 0)
        {
            Rect2 b = BoxInner(q.Box);
            float at = BoxTitle(c, b, "", q.Open == 0 ? "No serums yet" : "No items yet");
            Ui.Text(c, new Vector2(b.Position.X, at), q.Open == 0 ? "They come from your picks." : "They come from the shop.", TMin, Ui.Txt2);
            return;
        }
        int on = it.Kind == Kind.Owned ? it.Index : -1;
        foreach ((int k, Rect2 r) in q.Cells)
        {
            Ui.Box(c, r, Ui.ButtonBg, k == on ? Ui.Focus : Ui.LineIdle, k == on ? FocusW : Hair, RSm);
            Ui.TextMid(c, r.Position, r.Size.Y, OwnedWords(q.List[k]), TMin, Ui.Txt, null, r.Size.X, HorizontalAlignment.Center);
        }
        if (q.Pages > 1)
        {
            // Which page, with an arrow each way there is more.
            float px = q.Box.End.X - S2 - q.PagerW, top = q.Box.Position.Y + S2, h = q.PerPage * (line + CellPad + S1) - S1;
            Ui.TextMid(c, new Vector2(px, top), h, $"{q.Page + 1}/{q.Pages}", TMin, Ui.Txt2, Ui.Bold, q.PagerW, HorizontalAlignment.Center);
            Arrow(c, new Vector2(px + q.PagerW / 2, top + 7), -1, q.Page > 0);
            Arrow(c, new Vector2(px + q.PagerW / 2, top + h - 7), +1, q.Page < q.Pages - 1);
        }
        float x = q.Box.Position.X + S2, width = q.Box.Size.X - 2 * S2;
        if (on < 0)
        {
            x += Ui.Button(c, new Vector2(x, q.EffectY + (line - IconMin) / 2), "A", kb, (int)IconMin) + S2;
            Ui.Text(c, new Vector2(x, q.EffectY), "See what each one does", TMin, Ui.Txt2);
            return;
        }
        Ui.Draw(c, new Vector2(x, q.EffectY), SentenceBlock(DoesOf(w, q.Open, q.List[on].Id), TMin, width, q.Box.End.Y - S1 - q.EffectY + 0.5f), Ui.Txt, width);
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
            lines.Add(new($"Item · you have {w.Items(p).Count(x => x == id)}", t2, Icon: G.Item));
            WithBuild(AffectedWeapons(w, p, d.Modifiers));
            return new([d.Display.ToUpperInvariant()], lines);
        }
        MutationDef m = w.Content.Mutation(id);
        lines.Add(new(m.Description, tx));
        if (m.Kind == MutationKind.Implant) lines.Add(new($"{Ui.SlotWord(m.Slot)} implant · always on", t2, Slot: m.Slot));
        else lines.Add(new($"Serum · you have {w.Mutations(p).ToArray().Count(x => x == id)}", t2, Icon: G.Serum));
        if (w.Content.StrainForTag(m.Strain) is StrainDef st)
        {
            int have = w.StrainCount(p, m.Strain);
            lines.Add(new($"{st.Display} strain: you have {have}", tx, Bold: true, Tag: st.Tag));
            foreach (SetBonusDef set in st.Sets.OrderBy(x => x.Count))
                lines.Add(new($"{set.Count}-set, {SetState(set.Count, have, have)}: {set.Description}", have >= set.Count ? tx : t2, Icon: G.Star, IconColor: have >= set.Count ? Ui.StrainColor(st.Tag) : Ui.Off));
        }
        WithBuild(AffectedWeapons(w, p, m.Modifiers));
        return new([m.Display.ToUpperInvariant()], lines);
    }

    // ================================================================== checks

    /// <summary>The fit probe: every 3–4P panel's BUILD with <paramref name="kind"/> selected ("slot", "tile", "serums", "items", "serum", "item"; index −1 = the last).</summary>
    internal void ProbeBuild(World w, string kind, int index)
    {
        ProbeState(2, false);
        using var cap = new TextCap(w.Setup.PlayerCount);
        for (int p = 0; p < w.Setup.PlayerCount; p++)
        {
            Panel s = _p[p];
            s.OwnedList = kind is "items" or "item" ? 1 : 0;
            if (kind is "serum" or "item") s.Focus[2] = (ListRow0, 0);
            Kind want = kind switch { "slot" => Kind.Slot, "tile" => Kind.Tile, "serum" or "item" => Kind.Owned, _ => Kind.OwnedButton };
            List<Item> of = [.. Items(w, p, 2, LayoutFor(w, p)).Where(i => i.Kind == want)];
            if (of.Count == 0) { s.Focus[2] = (0, 0); continue; }
            Item to = want == Kind.OwnedButton ? of[s.OwnedList] : of[index < 0 ? ^1 : Math.Min(index, of.Count - 1)];
            s.Focus[2] = (to.Row, to.Col);
        }
    }

    /// <summary>Self-test: from the first tile, the stick reaches everything on a quarter's BUILD (each body slot, weapon, button, serum and item) and leaves it upwards. Null when it does.</summary>
    internal string? ReachesAll(World w)
    {
        if (w.Setup.PlayerCount < 3) return null;
        using var cap = new TextCap(w.Setup.PlayerCount);
        for (int p = 0; p < w.Setup.PlayerCount; p++)
        {
            Panel s = _p[p];
            s.Section = 2;
            Lay l = LayoutFor(w, p);
            var seen = new HashSet<(Kind, int, int)>();
            var todo = new Queue<((int Row, int Col) Focus, int List)>();
            todo.Enqueue(((0, 0), 0));
            bool up = false;
            while (todo.TryDequeue(out var at))
            {
                (s.Focus[2], s.OwnedList) = at;
                List<Item> items = Items(w, p, 2, l);
                Item cur = Focused(s, items);
                if (!seen.Add((cur.Kind, cur.Index, cur.Kind == Kind.Owned ? s.OwnedList : 0))) continue;
                foreach ((int dx, int dy) in new[] { (-1, 0), (1, 0), (0, -1), (0, 1) })
                {
                    s.OwnedList = at.List;
                    if (MoveQuarter(s, items, cur, dx, dy) is Item to) todo.Enqueue(((to.Row, to.Col), s.OwnedList));
                    else up = true;
                }
            }
            int want = w.WeaponCount(p) + 2 + Ui.BodySlots.Count + OwnedOf(w, p, 0).Count + OwnedOf(w, p, 1).Count;
            Array.Clear(s.Focus);
            if (seen.Count != want || !up) return $"P{p + 1}: the stick reaches {seen.Count} of {want} things on BUILD{(up ? "" : ", and never READY")}";
        }
        return null;
    }
}
