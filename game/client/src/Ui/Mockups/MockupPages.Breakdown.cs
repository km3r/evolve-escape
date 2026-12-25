using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using Evolve.Client.Ui.Kit;
using Godot;
using static Evolve.Client.Ui.Kit.Kit;

namespace Evolve.Client.Ui.Mockups;

// §5.2 the Breakdown: a character sheet. Weapons left, the figure with its implants in the middle, stats right, strains and
// chips under them, one detail panel. One thing has the focus; everything that feeds it, or that it feeds, lights up.
public sealed partial class MockupPages
{
    /// <summary>The Breakdown's pages at 3–4P, in order (1P and 2P: everything on one page).</summary>
    private enum BdPage { Body, Weapons, Stats }

    /// <summary>Pieces in the largest strain set (the ring's segments).</summary>
    private const int StrainMax = 3;

    private void BreakdownPage(UiCanvas c, int sub, int n)
    {
        List<BreakPanel> panels = BreakFrame(c, n, "BUILD", new BreakOpts(Exchange: n > 1, TabKeys: false));
        // One page per 4P quadrant, so one sheet has them all; the 1P subs show three different focuses.
        string wide = sub switch { 0 => "strain:Cryo", 1 => "stat:Max HP", _ => "slot:HEAD" };
        (BdPage Page, string Focus)[] quads = sub == 0
            ? [(BdPage.Body, "strain:Cryo"), (BdPage.Stats, "stat:Armor"), (BdPage.Weapons, "weapon:0"), (BdPage.Body, "slot:HEAD")]
            : [(BdPage.Weapons, "weapon:2"), (BdPage.Body, "strain:Myo"), (BdPage.Stats, ""), (BdPage.Weapons, "weapon:1")];
        foreach (BreakPanel bp in panels)
        {
            if (bp.Large)
            {
                float top = bp.Section.Position.Y - S2;
                BreakdownWide(c, new Rect2(X0, top, X1 - X0, bp.Hints.Position.Y - S4 - top), bp.P, wide);
                Hints(c, bp, [("B", "Back")]);
                continue;
            }
            bool more = BreakdownQuad(c, PanelModal(c, bp, 0), bp.P, quads[bp.P].Page, quads[bp.P].Focus);
            Hints(c, bp, more ? [("B", "Back"), ("Y", "More"), ("LB", ""), ("RB", "Page")] : [("B", "Back"), ("LB", ""), ("RB", "Page")]);
        }
    }

    private string BreakdownTitle(int p) => $"{D.S("breakdown.title")} · {Name(p)} · Lv {D.I($"cast.{p}.level")}";

    // ------------------------------------------------------------------ the build as data: things, and what feeds what

    /// <summary>A serum or an item.</summary>
    private sealed record BdChip(string Name, string Short, int Count, string Strain, string Does, bool Serum, List<int> Weapons)
    {
        public string Key => "chip:" + Name;
        public string Label => Count > 1 ? $"{Short} ×{Count}" : Short;
        public string Full => Count > 1 ? $"{Name} ×{Count}" : Name;
    }

    private sealed record BdSource(string Kind, string Name, string Amount, string Sometimes)
    {
        public float Size => float.TryParse(new string([.. Amount.Where(ch => char.IsDigit(ch) || ch == '.')]), System.Globalization.CultureInfo.InvariantCulture, out float v) ? v : 0;
        public bool Lowers => Amount.StartsWith('−');
    }

    private sealed record BdStat(string Name, string Short, string Value, List<BdSource> Sources);

    private sealed record BdSlot(string Slot, string Name, string Short, string Strain, string Does);

    private sealed record BdStrain(string Name, int Count, bool On, List<string> Sets);

    /// <summary>
    /// One player's build and one focus. Keys: <c>weapon:0</c>, <c>slot:HEAD</c>, <c>strain:Cryo</c>, <c>stat:Armor</c>,
    /// <c>chip:Coolant Serum</c>. The links come from the parts (each strain, source and filled element), not from a list.
    /// </summary>
    private sealed class BdBuild
    {
        public readonly List<JsonNode> Weapons;
        public readonly List<string> WeaponDoes;
        public readonly List<BdSlot> Slots;
        public readonly List<BdStrain> Strains;
        public readonly List<BdChip> Chips;
        public readonly List<BdStat> Stats;
        public readonly string Focus;
        private readonly HashSet<string> _linked;

        public BdBuild(MockData d, int p, string focus)
        {
            Focus = focus;
            Weapons = d.A($"weapons.{p}");
            WeaponDoes = d.Strs($"breakdown.weapons.{p}");
            Slots = [.. (d.N($"implants.{p}") as JsonObject ?? []).Select(kv =>
            {
                string name = MockData.S(kv.Value);
                JsonNode? i = d.N("implantInfo")?[name];
                return new BdSlot(kv.Key, name, MockData.S(i?["short"]), MockData.S(i?["strain"]), MockData.S(i?["does"]));
            })];
            Strains = [.. d.A($"strains.{p}").Select(s => new BdStrain(MockData.S(s[0]), MockData.I(s[1]), MockData.B(s[2]), d.Strs($"breakdown.sets.{MockData.S(s[0])}")))];
            Chips = [.. new[] { "serums", "items" }.SelectMany(kind => d.A($"{kind}.{p}").Select(s => new BdChip(MockData.S(s["name"]), MockData.S(s["short"]), MockData.I(s["count"]),
                MockData.S(s["strain"]), MockData.S(s["does"]), kind == "serums", [.. (s["weapons"] as JsonArray ?? []).Select(MockData.I)])))];
            Stats = [.. d.A($"breakdown.stats.{p}").Select(s => new BdStat(MockData.S(s["name"]), MockData.S(s["short"]) is { Length: > 0 } sh ? sh : MockData.S(s["name"]), MockData.S(s["value"]),
                [.. (s["sources"] as JsonArray ?? []).Select(x => new BdSource(MockData.S(x?["kind"]), MockData.S(x?["name"]), MockData.S(x?["amount"]), MockData.S(x?["sometimes"])))]))];
            _linked = Links(focus);
        }

        /// <summary>The key a stat source lights: its serum or item, its implant's slot, its set's strain; "" for the base, character and picks.</summary>
        public string KeyOf(BdSource s) => s.Kind switch
        {
            "serum" or "item" => "chip:" + s.Name,
            "implant" => "slot:" + (Slots.FirstOrDefault(i => i.Name == s.Name)?.Slot ?? ""),
            "set" => "strain:" + s.Name.Split(' ')[0],
            _ => "",
        };

        /// <summary>The key of the serum or implant called <paramref name="name"/> ("" = none).</summary>
        private string KeyOfMutation(string name) => name.Length == 0 ? "" : Slots.FirstOrDefault(i => i.Name == name) is { } s ? "slot:" + s.Slot : "chip:" + name;

        private HashSet<string> Links(string key)
        {
            var to = new HashSet<string>();
            int colon = key.IndexOf(':');
            if (colon < 0) return to;
            string id = key[(colon + 1)..];
            void Mutation(string k, string strain) // a serum or implant: its strain, the stats it changes, the weapons it gave an element
            {
                if (strain.Length > 0) to.Add("strain:" + strain);
                foreach (BdStat s in Stats.Where(s => s.Sources.Any(x => KeyOf(x) == k))) to.Add("stat:" + s.Name);
                Filled(k);
            }
            void Filled(string k)
            {
                for (int i = 0; i < Weapons.Count; i++) if (KeyOfMutation(MockData.S(Weapons[i]["filledBy"])) == k) to.Add($"weapon:{i}");
            }
            switch (key[..colon])
            {
                case "strain":
                    foreach (BdSlot s in Slots.Where(s => s.Strain == id)) { to.Add("slot:" + s.Slot); Filled("slot:" + s.Slot); }
                    foreach (BdChip s in Chips.Where(s => s.Strain == id)) { to.Add(s.Key); Filled(s.Key); }
                    foreach (BdStat s in Stats.Where(s => s.Sources.Any(x => KeyOf(x) == key))) to.Add("stat:" + s.Name);
                    break;
                case "stat":
                    foreach (string k in Stats.Where(s => s.Name == id).SelectMany(s => s.Sources).Select(KeyOf)) if (k.Length > 0) to.Add(k);
                    break;
                case "slot":
                    if (Slots.FirstOrDefault(s => s.Slot == id) is { Name.Length: > 0 } slot) Mutation(key, slot.Strain);
                    break;
                case "chip":
                    if (Chips.FirstOrDefault(s => s.Name == id) is not { } chip) break;
                    Mutation(key, chip.Strain);
                    foreach (int i in chip.Weapons) to.Add($"weapon:{i}");
                    break;
                case "weapon":
                    int w = int.Parse(id);
                    if (w < Weapons.Count && KeyOfMutation(MockData.S(Weapons[w]["filledBy"])) is { Length: > 0 } by) to.Add(by);
                    foreach (BdChip s in Chips.Where(s => s.Weapons.Contains(w))) to.Add(s.Key);
                    break;
            }
            return to;
        }

        public LinkState State(string key) => key == Focus ? LinkState.Focus : _linked.Contains(key) ? LinkState.Linked : _linked.Count > 0 ? LinkState.Dim : LinkState.None;

        public bool Lit(string key) => State(key) is LinkState.Focus or LinkState.Linked;

        /// <summary>Whether something linked is on <paramref name="page"/> (3–4P: that page's dot gets a tick).</summary>
        public bool LinksTo(BdPage page) => _linked.Any(k => page switch
        {
            BdPage.Body => k.StartsWith("slot:") || k.StartsWith("strain:"),
            BdPage.Weapons => k.StartsWith("weapon:") || k.StartsWith("chip:"),
            _ => k.StartsWith("stat:"),
        });

        /// <summary>A stat's bar. On a linked stat only the piece the focus feeds stays lit.</summary>
        public List<SourcePiece> Pieces(BdStat s)
        {
            bool part = State("stat:" + s.Name) == LinkState.Linked;
            return [.. s.Sources.Select(x => new SourcePiece(x.Size, x.Sometimes.Length > 0 ? SourceFill.Dashed : x.Kind is "base" or "character" ? SourceFill.Outline : x.Kind == "picks" ? SourceFill.Solid : SourceFill.Striped,
                !part || KeyOf(x) == Focus))];
        }
    }

    /// <summary>The focused thing in words. <c>Title</c>: its short name for a quadrant's title.</summary>
    private readonly record struct BdWords(string Name, string Title, string From, string Line1, string Line2);

    private BdWords Words(BdBuild b)
    {
        int colon = b.Focus.IndexOf(':');
        if (colon < 0) return default;
        string id = b.Focus[(colon + 1)..];
        switch (b.Focus[..colon])
        {
            case "strain" when b.Strains.FirstOrDefault(s => s.Name == id) is { } s:
            {
                string star = s.On ? "★ " : "", from = string.Join(" · ", b.Slots.Where(i => i.Strain == id).Select(i => i.Name).Concat(b.Chips.Where(i => i.Strain == id).Select(i => i.Full)));
                return new($"{star}{id} · {s.Count} of {StrainMax}", $"{star}{id} {s.Count} of {StrainMax}", "From " + from, s.Sets.ElementAtOrDefault(0) ?? "", s.Sets.ElementAtOrDefault(1) ?? "");
            }
            case "stat" when b.Stats.FirstOrDefault(s => s.Name == id) is { } s:
            {
                string One(BdSource x) => $"{b.Chips.FirstOrDefault(i => i.Name == x.Name)?.Full ?? x.Name} {(x.Lowers && x.Kind is "serum" or "implant" or "item" ? "▼ " : "")}{x.Amount}";
                string some = string.Join(" · ", s.Sources.Where(x => x.Sometimes.Length > 0).Select(x => $"{x.Name} {x.Amount} {x.Sometimes}"));
                return new($"{s.Name} {s.Value}", $"{s.Name} {s.Value}", "", string.Join(" · ", s.Sources.Where(x => x.Sometimes.Length == 0).Select(One)), some.Length > 0 ? "Sometimes: " + some : "");
            }
            case "slot" when b.Slots.FirstOrDefault(s => s.Slot == id) is { } s:
                if (s.Name.Length == 0) return new($"{id} · empty", $"{id} empty", "", D.S("breakdown.slotNext").Replace("{slot}", id.ToLowerInvariant()), "");
                return new($"{s.Name} · {id}", s.Name, $"{s.Strain} strain", s.Does, "");
            case "chip" when b.Chips.FirstOrDefault(s => s.Name == id) is { } s:
                return new(s.Full, s.Full, s.Serum ? $"{s.Strain} strain" : "Item", s.Does, "");
            case "weapon" when b.Weapons.ElementAtOrDefault(int.Parse(id)) is { } w:
            {
                string el = MockData.S(w["element"]), by = MockData.S(w["filledBy"]), does = b.WeaponDoes.ElementAtOrDefault(int.Parse(id)) ?? "";
                el = el.Length > 0 ? char.ToUpperInvariant(el[0]) + el[1..] : "";
                string src = el.Length == 0 ? "" : by.Length > 0 ? $"{el} from {by}" : $"Its own {el}";
                string mode = Mode(MockData.S(w["mode"])).ToString();
                return new($"{MockData.S(w["name"])} · {TierWord(w)} · {mode}", $"{MockData.S(w["name"])} {TierWord(w)}", src, does.Length > 0 ? does : src.Length > 0 ? src + "." : "", "");
            }
            default: return default;
        }
    }

    // ------------------------------------------------------------------ the parts

    private string StrainGlyph(string strain)
    {
        string? g = strain.Length > 0 ? Ui.Content?.StrainForTag("strain:" + strain.ToLowerInvariant())?.Glyph : null;
        return Theme.Glyphs.Has(g) ? g! : D.StrainGlyph(strain);
    }

    /// <summary>The focused thing's mark, for the detail panel.</summary>
    private void BdMark(UiCanvas c, BdBuild b, Vector2 at, float s)
    {
        string kind = b.Focus.Split(':')[0], id = b.Focus[(kind.Length + 1)..];
        switch (kind)
        {
            case "strain":
                BdStrain st = b.Strains.First(x => x.Name == id);
                StrainRing(c, at, s, StrainGlyph(st.Name), Ui.Txt);
                break;
            case "slot": Ui.BodySlot(c, at + new Vector2((s - Ui.BodySlotWidth(s)) / 2, 0), s, "slot:" + id.ToLowerInvariant()); break;
            case "weapon": CardKind m = Mode(MockData.S(b.Weapons[int.Parse(id)]["mode"])); Ui.Draw(c, ModeGlyph(m), at, s, Ui.Txt); break;
            case "chip": BdChip chip = b.Chips.First(x => x.Name == id); if (chip.Serum) StrainRing(c, at, s, StrainGlyph(chip.Strain), Ui.Txt); else Ui.Draw(c, G.Item, at, s, Ui.Txt); break;
            default: Ui.Draw(c, G.Stat, at, s, Ui.Txt); break;
        }
    }

    private static string ModeGlyph(CardKind m) => m == CardKind.Aimed ? G.Aimed : m == CardKind.Hybrid ? G.Hybrid : G.Auto;

    private void BdWeapons(UiCanvas c, Rect2[] cells, BdBuild b, bool oneRow)
    {
        for (int i = 0; i < cells.Length; i++)
        {
            if (i >= b.Weapons.Count) { Dashed(c, cells[i], Ui.LineIdle); continue; }
            JsonNode w = b.Weapons[i];
            Tile(c, cells[i], b.State($"weapon:{i}"), MockData.S(w["short"]), Mode(MockData.S(w["mode"])), MockData.I(w["tier"]), MockData.B(w["evolved"]), ElementTag(w), MockData.B(w["filled"]), oneRow);
        }
    }

    /// <summary>The figure with its slot cards: ARMS and LEGS left, HEAD and TORSO right, each joined to its body part.</summary>
    private void BdBody(UiCanvas c, Rect2 fig, Func<string, Rect2> card, BdBuild b, bool beside)
    {
        BodyPart Part(string slot) => new(b.Slots.Any(s => s.Slot == slot && s.Name.Length > 0), b.State("slot:" + slot));
        BodyFigure(c, fig, Part("HEAD"), Part("ARMS"), Part("TORSO"), Part("LEGS"));
        // Lit lines last, so a dim one never crosses them.
        foreach (BdSlot s in b.Slots.OrderBy(s => b.State("slot:" + s.Slot) is LinkState.Focus or LinkState.Linked ? 1 : 0))
        {
            Rect2 r = card(s.Slot);
            Vector2 share = s.Slot switch { "HEAD" => HeadAt, "ARMS" => ArmAt, "TORSO" => TorsoAt, _ => LegAt };
            bool right = s.Slot is "HEAD" or "TORSO";
            SlotLine(c, new Vector2(right ? r.Position.X : r.End.X, r.Position.Y + r.Size.Y / 2), fig.Position + fig.Size * share, b.State("slot:" + s.Slot));
        }
        foreach (BdSlot s in b.Slots)
        {
            Rect2 r = card(s.Slot);
            string name = s.Name.Length == 0 ? "" : !beside && Ui.FitsAt(s.Name, TMin, r.Size.X - 2 * S1, Ui.Bold) ? s.Name : s.Short;
            SlotCard(c, r, name, StrainGlyph(s.Strain), b.State("slot:" + s.Slot), beside);
        }
    }

    /// <summary>Strain medallions in equal cells, <paramref name="cols"/> to a row; what doesn't fit is "+n".</summary>
    private void BdStrains(UiCanvas c, Rect2 area, BdBuild b, float d, int cols, int rows)
    {
        int fit = cols * rows, show = b.Strains.Count > fit ? fit - 1 : b.Strains.Count;
        float cw = area.Size.X / cols, ch = area.Size.Y / rows;
        for (int i = 0; i < show; i++)
        {
            BdStrain s = b.Strains[i];
            Medallion(c, area.Position + new Vector2((i % cols + 0.5f) * cw, (i / cols + 0.5f) * ch), d, StrainGlyph(s.Name), s.Count, StrainMax, s.On, b.State("strain:" + s.Name));
        }
        if (show < b.Strains.Count) More(c, new Rect2(area.Position + new Vector2(show % cols * cw, show / cols * ch), new Vector2(cw, ch)), b.Strains.Count - show, b.Strains.Skip(show).Any(s => b.Lit("strain:" + s.Name)));
    }

    private void BdStats(UiCanvas c, Rect2 area, BdBuild b, int cols, float gap, bool wide)
    {
        int fit = Math.Max(1, (int)((area.Size.Y + gap + 0.5f) / (StatTileMin(wide) + gap))), need = (b.Stats.Count + cols - 1) / cols;
        // A short list keeps the full grid's tile size; past the last row the last cell says how many more there are.
        int rows = Math.Min(fit, Math.Max(need, cols == 2 ? 4 : wide ? 2 : 1)), cells = rows * cols, show = b.Stats.Count > cells ? cells - 1 : b.Stats.Count;
        float h = (area.Size.Y - gap * (rows - 1)) / rows, w = (area.Size.X - gap * (cols - 1)) / cols;
        if (cols > 2) h = MathF.Min(h, StatTileMin(wide) + 22);
        Rect2 Cell(int i) => new(area.Position + new Vector2(i % cols * (w + gap), i / cols * (h + gap)), new Vector2(w, h));
        for (int i = 0; i < show; i++)
        {
            BdStat s = b.Stats[i];
            string name = Ui.FitsAt(s.Name, TMin, w - 2 * S2) ? s.Name : s.Short;
            StatTile(c, Cell(i), name, s.Value, s.Sources.Any(x => x.Lowers), b.Pieces(s), b.State("stat:" + s.Name), wide);
        }
        if (show < b.Stats.Count) More(c, Cell(show), b.Stats.Count - show, b.Stats.Skip(show).Any(s => b.Lit("stat:" + s.Name)));
    }

    /// <summary>"+n": what a window leaves out. It lights up like a linked part when one of those is linked, so no link goes missing.</summary>
    private static void More(UiCanvas c, Rect2 r, int n, bool lit, int? size = null)
    {
        if (lit) LinkPlate(c, r, LinkState.Linked, RSm);
        Ui.TextMid(c, r.Position, r.Size.Y, $"+{n}", size ?? TLabel, lit ? Ui.Txt : Ui.Txt2, Ui.Bold, r.Size.X, HorizontalAlignment.Center);
    }

    /// <summary>Serums (pills), then items (square tags), on one row; the window ends in "+n" when there are more.</summary>
    private void BdChips(UiCanvas c, Rect2 row, BdBuild b)
    {
        float x = row.Position.X, more = Ui.Width("+99", TMin, Ui.Bold) + S2;
        for (int i = 0; i < b.Chips.Count; i++)
        {
            BdChip s = b.Chips[i];
            if (i > 0) x += s.Serum == b.Chips[i - 1].Serum ? S2 : S5;
            float w = BuildChipWidth(s.Label);
            if (x + w + (i + 1 < b.Chips.Count ? S2 + more : 0) > row.End.X + 0.5f) { More(c, new Rect2(x, row.Position.Y, more, row.Size.Y), b.Chips.Count - i, b.Chips.Skip(i).Any(k => b.Lit(k.Key)), TMin); return; }
            x += BuildChip(c, new Vector2(x, row.Position.Y), row.Size.Y, s.Label, s.Serum ? StrainGlyph(s.Strain) : G.Item, s.Serum, b.State(s.Key));
        }
    }

    private static float BdChipH => Line(TMin) + 4;

    // ------------------------------------------------------------------ 1P: the whole sheet

    /// <summary>
    /// 1P (and Pause › BUILDS): from the bottom up the detail, the chips and the strains have fixed heights; the weapons, the
    /// figure and the stats share what's left, so a taller panel gives them more.
    /// </summary>
    private void BreakdownWide(UiCanvas c, Rect2 r, int p, string focus)
    {
        var b = new BdBuild(D, p, focus);
        Rect2 a = Modal(c, r, BreakdownTitle(p), 0, 1, false);
        float x = a.Position.X, w = a.Size.X, y = a.Position.Y + S1, gap = 10;
        var detail = new Rect2(x, a.End.Y - DetailPanelH, w, DetailPanelH);
        BdWords d = Words(b);
        DetailPanel(c, detail, (at, s) => BdMark(c, b, at, s), d.Name, d.From, d.Line1, d.Line2);
        var chips = new Rect2(x, detail.Position.Y - gap - BdChipH, w, BdChipH);
        BdChips(c, chips, b);
        const float weaponsW = 216, statsW = 364;
        float medal = Big ? 64 : 72;
        float strainsY = chips.Position.Y - gap - S1 - medal, h = strainsY - S2 - S1 - y;
        var weapons = new Rect2(x, y, weaponsW, h);
        BdWeapons(c, [.. Enumerable.Range(0, 4).Select(i => new Rect2(x, y + i * (h + S2) / 4, weaponsW, (h + S2) / 4 - S2))], b, false);
        var stats = new Rect2(a.End.X - statsW, y, statsW, strainsY + medal - y);
        BdStats(c, stats, b, 2, S2, false);
        // The middle: the figure on its scan stand, a card on each side at the height of its body part.
        var mid = new Rect2(weapons.End.X + S4, y, stats.Position.X - S4 - weapons.End.X - S4, h);
        Stand(c, mid);
        float fh = h - S3 * 2, fw = fh * 0.55f, cw = 164, ch = MathF.Max(68, IconCard + Line(TMin) + S3);
        // Larger text: the ring goes beside the name, or HEAD and TORSO run into each other.
        bool beside = Big || (TorsoAt.Y - HeadAt.Y) * fh < ch + S2;
        if (beside) ch = Line(TMin) + S2;
        var fig = new Rect2(mid.Position.X + (mid.Size.X - fw) / 2, mid.Position.Y + S3, fw, fh);
        Rect2 Card(string slot)
        {
            float at = slot switch { "HEAD" => HeadAt.Y, "ARMS" => ArmAt.Y, "TORSO" => TorsoAt.Y, _ => LegAt.Y };
            float cy = Math.Clamp(fig.Position.Y + at * fh, mid.Position.Y + S2 + ch / 2, mid.End.Y - S2 - ch / 2);
            return new Rect2(slot is "HEAD" or "TORSO" ? mid.End.X - S2 - cw : mid.Position.X + S2, cy - ch / 2, cw, ch);
        }
        BdBody(c, fig, Card, b, beside);
        BdStrains(c, new Rect2(x, strainsY, stats.Position.X - S4 - x, medal), b, medal, Math.Clamp(b.Strains.Count, 4, 8), 1);
    }

    /// <summary>The scan stand behind the figure: a dark bay with corner marks and rings on its floor, so the middle reads as a subject, not a gap.</summary>
    private static void Stand(UiCanvas c, Rect2 r)
    {
        Ui.Box(c, r, Ui.Surface0, null, 0, RMd);
        Ticks(c, r.Grow(-6), Ui.LineOff);
        var m = new Vector2(r.Position.X + r.Size.X / 2, r.End.Y - 20);
        foreach (float rx in new[] { 0.16f, 0.26f, 0.36f })
        {
            var pts = new Vector2[49];
            for (int i = 0; i < 49; i++) pts[i] = m + new Vector2(MathF.Cos(i * Mathf.Tau / 48) * rx * r.Size.X, MathF.Sin(i * Mathf.Tau / 48) * rx * r.Size.X * 0.12f);
            c.DrawPolyline(pts, Ui.LineIdle, 1.5f, true);
        }
    }

    // ------------------------------------------------------------------ 2–4P

    /// <summary>
    /// 3–4P: one page of three in a player's panel. The title names the page and the focused thing. Returns true when only one
    /// of its two detail lines fits (Ⓨ More has the other).
    /// </summary>
    private bool BreakdownQuad(UiCanvas c, Rect2 r, int p, BdPage page, string focus)
    {
        var b = new BdBuild(D, p, focus);
        BdWords d = Words(b);
        string name = page.ToString().ToUpperInvariant();
        Rect2 a = Modal(c, r, d.Title is { Length: > 0 } ? $"{name} · {d.Title}" : name, (int)page, 3, false);
        for (int i = 0; i < 3; i++) // a tick under the dots of the pages that hold something lit
            if (i != (int)page && b.LinksTo((BdPage)i)) PageTick(c, r, 3, i);
        if (page == BdPage.Stats && b.Stats.Count == 0) { EmptyState(c, new Rect2(a.Position, a.Size), D.S("breakdown.statsNone"), a.Size.Y - S1); return false; }
        List<string> lines = QuadLines(b, d);
        const float parts = 140;
        int fit = a.Size.Y - parts - S3 >= 2 * Line(TMin) ? 2 : 1;
        float dy = a.End.Y - fit * Line(TMin);
        c.DrawLine(new Vector2(a.Position.X, dy - S1), new Vector2(a.End.X, dy - S1), Ui.Rule, 1);
        // With one line, the next set step matters most.
        bool more = lines.Count > fit;
        if (more) lines = [focus.StartsWith("strain:") ? lines[1] : lines[0]];
        for (int i = 0; i < lines.Count; i++) Ui.Text(c, new Vector2(a.Position.X, dy + i * Line(TMin)), lines[i], TMin, i == 0 ? Ui.Txt : Ui.Txt2, null, a.Size.X);
        QuadPart(c, new Rect2(a.Position, new Vector2(a.Size.X, dy - S1 - S1 - a.Position.Y)), b, page);
        return more;
    }

    /// <summary>The detail's lines without a "From" column: what the title already says is left out.</summary>
    private static List<string> QuadLines(BdBuild b, BdWords d)
    {
        List<string> lines = [d.Line1, d.Line2];
        if (b.Focus.StartsWith("weapon:") && d.From?.Length > 0 && d.Line1 != d.From + ".") lines = [d.Line1, d.From + "."];
        return [.. lines.Where(l => l is { Length: > 0 })];
    }

    /// <summary>One page's parts (also the stacked thirds of the 2P sheet).</summary>
    private void QuadPart(UiCanvas c, Rect2 a, BdBuild b, BdPage page)
    {
        float x = a.Position.X, y = a.Position.Y, w = a.Size.X, h = a.Size.Y;
        switch (page)
        {
            case BdPage.Body:
            {
                // Tall enough: the strains go under the figure, so it can grow without running under its cards.
                bool under = h >= 190 && b.Strains.Count > 0;
                float md = 48, mw = b.Strains.Count > 0 && !under ? 164 : -S3, full = h;
                if (under) h -= 56 + S3;
                float fh = h - 2, fw = fh * 0.55f, cw = 140, ch = MathF.Min(58, (h - S2) / 2);
                var bay = new Rect2(x, y, w - mw - S3, h);
                Ui.Box(c, bay, Ui.Surface0, null, 0, RMd);
                var fig = new Rect2(bay.Position.X + (bay.Size.X - fw) / 2, y + 1, fw, fh);
                Rect2 Card(string slot)
                {
                    bool right = slot is "HEAD" or "TORSO", low = slot is "TORSO" or "LEGS";
                    float top = y + (h - 2 * ch - S2) / 2 + (low ? ch + S2 : 0);
                    return new Rect2(right ? bay.End.X - S1 - cw : bay.Position.X + S1, top, cw, ch);
                }
                BdBody(c, fig, Card, b, true);
                if (under) BdStrains(c, new Rect2(x, y + full - 56, w, 56), b, 56, Math.Clamp(b.Strains.Count, 4, 8), 1);
                else if (mw > 0) BdStrains(c, new Rect2(a.End.X - mw, y, mw, h), b, b.Strains.Count > 4 ? md : 56, b.Strains.Count > 4 ? 3 : 2, 2);
                break;
            }
            case BdPage.Weapons:
            {
                float chip = b.Chips.Count > 0 ? BdChipH + S2 : 0, th = MathF.Min(56, (h - chip - S2) / 2), tw = (w - S2) / 2;
                BdWeapons(c, [.. Enumerable.Range(0, 4).Select(i => new Rect2(x + i % 2 * (tw + S2), y + i / 2 * (th + S2), tw, th))], b, true);
                if (chip > 0) BdChips(c, new Rect2(x, y + 2 * th + 2 * S2, w, BdChipH), b);
                break;
            }
            default: BdStats(c, a, b, 3, S2, h + S2 < (b.Stats.Count + 2) / 3 * (StatTileMin(false) + S2)); break; // the tall tile when every row fits it
        }
    }

    /// <summary>
    /// 2P: half a screen has room for the three pages stacked over one detail, so there is no paging. At 130% the stats get
    /// their own page (<paramref name="stats"/>). Returns true when it's paged.
    /// </summary>
    private bool BreakdownHalf(UiCanvas c, Rect2 r, int p, string focus, bool stats)
    {
        var b = new BdBuild(D, p, focus);
        BdWords d = Words(b);
        Rect2 a = Modal(c, r, $"{D.S("breakdown.title")} · Lv {D.I($"cast.{p}.level")}", stats ? 1 : 0, Big ? 2 : 1, false);
        if (Big && (stats ? b.LinksTo(BdPage.Body) || b.LinksTo(BdPage.Weapons) : b.LinksTo(BdPage.Stats))) PageTick(c, r, 2, stats ? 0 : 1);
        float lines = 2 * Line(TMin), head = Line(TLabel), dy = a.End.Y - lines - head, y = a.Position.Y + S1, end = dy - S2 - S3;
        c.DrawLine(new Vector2(a.Position.X, dy - S2), new Vector2(a.End.X, dy - S2), Ui.Rule, 1);
        Ui.Text(c, new Vector2(a.Position.X, dy), d.Name ?? "", TLabel, Ui.Txt, Ui.Bold, a.Size.X);
        List<string> say = QuadLines(b, d);
        for (int i = 0; i < say.Count; i++) Ui.Text(c, new Vector2(a.Position.X, dy + head + i * Line(TMin)), say[i], TMin, i == 0 ? Ui.Txt : Ui.Txt2, null, a.Size.X);
        if (Big && stats) { QuadPart(c, new Rect2(a.Position.X, y, a.Size.X, end - y), b, BdPage.Stats); return true; }
        // The figure gets what the other two don't need.
        float statsH = Big ? -S4 : b.Stats.Count > 3 ? 2 * StatTileMin(true) + S2 : StatTileMin(false) + S2, weapons = 2 * 50 + S2 + (b.Chips.Count > 0 ? BdChipH + S2 : 0), body = end - y - 2 * S4 - statsH - weapons;
        QuadPart(c, new Rect2(a.Position.X, y, a.Size.X, body), b, BdPage.Body);
        QuadPart(c, new Rect2(a.Position.X, y + body + S4, a.Size.X, weapons), b, BdPage.Weapons);
        if (!Big) QuadPart(c, new Rect2(a.Position.X, end - statsH, a.Size.X, statsH), b, BdPage.Stats);
        return Big;
    }

    /// <summary>The tick under a page's dot: something lit is on that page.</summary>
    private static void PageTick(UiCanvas c, Rect2 modal, int pages, int page) =>
        c.DrawRect(new Rect2(modal.End.X - S4 - pages * 16 + page * 16 + 1, modal.Position.Y + S2 + (Line(TLabel) - 12) / 2 + 14, 10, 3), Ui.Txt);
}
