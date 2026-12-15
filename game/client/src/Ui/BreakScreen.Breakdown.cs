using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Evolve.Core.Content;
using Evolve.Core.Simulation;
using Evolve.Core.Stats;
using Godot;

namespace Evolve.Client.Ui;

/// <summary>
/// BUILD › Breakdown (build legibility round 3, user 2026-12-12): the detailed build subscreen, opened from the BUILD tab's
/// ▸ Breakdown row or View from any tab, and by Pause › BUILDS. Page 1 is the body diagram (implants on the figure, each
/// with its strain ring and its own hit's element); 1P adds strains and serums beside it. Later pages: strains and serums
/// (2–4P), weapons with where their element comes from, items, then every stat with its sources.
/// </summary>
public sealed partial class BreakScreen
{
    private static readonly Color Dim = new("#3A4556"), DashCol = new("#5A6576");

    private Rect2 BreakdownRect(Lay l) => l.N == 1 ? new Rect2(0, 96, l.Panel.Size.X, 596) : l.Modal;

    private void DrawBreakdown(Xf t, World w, int p, Lay l, Panel s)
    {
        CanvasItem c = t.C;
        Rect2 r = t.R(BreakdownRect(l));
        c.DrawRect(r.Grow(2), new Color("#0E1116")); // opaque: a subscreen, not a pop-up over the tab
        Ui.Box(c, r, Ui.ModalBg, Ui.PlayerColor(p), 2, 6);
        int fs = l.N == 1 ? 22 : 20;
        float x = r.Position.X + 14, y = r.Position.Y + 8;
        float headH = Ui.Pitch(fs + 4) + 6;
        // Header: "BUILD › Breakdown" (Pause › BUILDS: "Build"), page dots on the right.
        bool wide = l.N == 1;
        bool strainsOnBody = wide; // 1P: strains and serums sit beside the figure on page 1
        float bodyW = wide ? MathF.Min(560, r.Size.X * 0.48f) : r.Size.X - 20;
        var column = new Rect2(r.Position.X + bodyW + 30, y + headH + 2, r.End.X - (r.Position.X + bodyW + 30) - 16, r.End.Y - 10 - (y + headH) - 2);
        // 1P: serums stay beside the figure only when every one fits with its description; else they move to page 2 (U10).
        bool serumsOnBody = wide && StrainsAndSerums(c, w, p, column, serums: true, draw: false);
        List<Line> lines = BreakdownLines(w, p, l.N == 1 ? 22 : 20, includeStrains: !strainsOnBody, includeSerums: !serumsOnBody);
        float top = y + headH, bottom = r.End.Y - 10;
        float lineW = r.Size.X - 28;
        List<List<(Line L, string Text, bool First)>> pages = PaginateLines(lines, lineW, top, bottom);
        s.Pages = 1 + pages.Count;
        s.Page = Math.Clamp(s.Page, 0, s.Pages - 1);
        string dots = string.Join(" ", Enumerable.Range(0, s.Pages).Select(i => i == s.Page ? "●" : "○"));
        float dotsW = Ui.Width(dots, 18) + 4;
        Ui.Text(c, new Vector2(r.End.X - 14 - dotsW, y + 4), dots, 18, Ui.Txt2);
        string title = _sheetsOnly ? "Build" : "BUILD › Breakdown";
        float tw = Ui.Text(c, new Vector2(x, y), title, fs + 4, Ui.Txt, Ui.Bold, r.Size.X - 40 - dotsW);
        // The subtitle names what this page holds (review U11): its section headers' first words.
        string sub = s.Page == 0 ? (wide ? "body · implants · strains" : "body · implants")
            : string.Join(" · ", pages[s.Page - 1].Where(e => e.L.Caps && e.First).Select(e => e.L.Text.Split(' ')[0].ToLowerInvariant()).Distinct());
        if (Ui.FitsAt(sub, 18, r.End.X - 30 - dotsW - (x + tw + 14))) Ui.TextMid(c, new Vector2(x + tw + 14, y), Ui.Pitch(fs + 4), sub, 18, Ui.Txt2);
        c.DrawLine(new Vector2(r.Position.X + 10, top - 4), new Vector2(r.End.X - 10, top - 4), Ui.Rule, 1);

        if (s.Page == 0)
        {
            BodyMap(c, w, p, new Rect2(r.Position.X + 10, top, bodyW, bottom - top), fs);
            if (wide) StrainsAndSerums(c, w, p, column, serumsOnBody, draw: true);
            return;
        }
        DrawLinePage(c, pages[s.Page - 1], r.Position.X + 14, top, lineW);
    }

    // ---------------------------------------------------------------- page 1: the body diagram

    /// <summary>The figure with one callout per body slot (head right, arms left, torso right, legs left).</summary>
    private void BodyMap(CanvasItem c, World w, int p, Rect2 a, int fs)
    {
        float figH = MathF.Min(a.Size.Y - 8, 330), figW = MathF.Round(figH * 0.5f);
        var fig = new Rect2(a.Position.X + (a.Size.X - figW) / 2, a.Position.Y + (a.Size.Y - figH) / 2, figW, figH);
        IReadOnlyList<string> slots = Ui.BodySlots;
        string S(int i) => i < slots.Count ? slots[i] : "";
        bool Has(int i) => w.ImplantIn(p, S(i)) != null;
        Figure(c, fig, Has(0), Has(1), Has(2), Has(3));
        float colW = (a.Size.X - figW) / 2 - 14;
        // Callout anchors as shares of the figure height: head, arms, torso, legs.
        (int Slot, bool Right, float At)[] spots = [(0, true, 0.0f), (1, false, 0.18f), (2, true, 0.40f), (3, false, 0.62f)];
        foreach ((int i, bool right, float at) in spots)
        {
            float cx = right ? fig.End.X + 14 : a.Position.X;
            float cy = fig.Position.Y + figH * at;
            float maxH = figH * 0.36f;
            Callout(c, w, p, S(i), new Rect2(cx, cy, colW, maxH), right ? HorizontalAlignment.Left : HorizontalAlignment.Right, fs);
        }
    }

    /// <summary>A simple figure: occupied parts solid white, empty parts dim with a dashed outline.</summary>
    private static void Figure(CanvasItem c, Rect2 f, bool head, bool arms, bool torso, bool legs)
    {
        float W = f.Size.X, H = f.Size.Y;
        Vector2 P(float x, float y) => f.Position + new Vector2(x * W, y * H);
        float limb = MathF.Max(5f, W * 0.13f);
        // Arms and legs: thick rounded strokes.
        Color armC = arms ? Ui.Txt : Dim, legC = legs ? Ui.Txt : Dim;
        c.DrawLine(P(0.30f, 0.24f), P(0.10f, 0.54f), armC, limb);
        c.DrawLine(P(0.70f, 0.24f), P(0.90f, 0.54f), armC, limb);
        c.DrawCircle(P(0.10f, 0.54f), limb / 2, armC);
        c.DrawCircle(P(0.90f, 0.54f), limb / 2, armC);
        c.DrawLine(P(0.40f, 0.58f), P(0.36f, 0.96f), legC, limb * 1.1f);
        c.DrawLine(P(0.60f, 0.58f), P(0.64f, 0.96f), legC, limb * 1.1f);
        // Torso: a trapezoid.
        Vector2[] body = [P(0.30f, 0.22f), P(0.70f, 0.22f), P(0.76f, 0.56f), P(0.24f, 0.56f)];
        if (torso) c.DrawColoredPolygon(body, Ui.Txt);
        else
        {
            c.DrawColoredPolygon(body, new Color("#1B2230"));
            for (int k = 0; k < 4; k++) c.DrawDashedLine(body[k], body[(k + 1) % 4], DashCol, 2, 6);
        }
        // Head.
        Vector2 hc = P(0.5f, 0.10f);
        float hr = W * 0.19f;
        if (head) c.DrawCircle(hc, hr, Ui.Txt);
        else
        {
            c.DrawCircle(hc, hr, new Color("#1B2230"));
            for (int k = 0; k < 16; k += 2) c.DrawArc(hc, hr, k * Mathf.Tau / 16, (k + 1) * Mathf.Tau / 16, 4, DashCol, 2, true);
        }
    }

    /// <summary>
    /// One slot's callout: the slot word, the implant (or "empty"), its strain ring, and its own hit's element (a hex,
    /// "own Cryo hit") or "no hit of its own" so an implant's element never reads as a weapon's.
    /// </summary>
    private static void Callout(CanvasItem c, World w, int p, string slot, Rect2 r, HorizontalAlignment align, int fs)
    {
        bool right = align == HorizontalAlignment.Right;
        float y = r.Position.Y;
        float X(float width) => right ? r.End.X - width : r.Position.X;
        string slotWord = Ui.SlotWord(slot).ToUpperInvariant();
        string? id = w.ImplantIn(p, slot);
        MutationDef? m = id != null ? w.Content.Mutation(id) : null;
        // Row 1: SLOT (+ the strain ring).
        float ringS = 18, sw = Ui.Width(slotWord, 16, Ui.Bold);
        float row1 = sw + (m != null ? ringS + 6 : 0);
        float x1 = X(row1);
        Ui.Text(c, new Vector2(x1, y), slotWord, 16, Ui.Txt2, Ui.Bold);
        if (m != null) Ui.TagMark(c, m.Strain, new Vector2(x1 + sw + 6, y - 1), ringS);
        y += Ui.Pitch(20);
        if (m == null)
        {
            Ui.Block e = Ui.Layout("empty: an implant from a pick goes here", fs - 2, r.Size.X, Ui.Pitch(fs) * 2, null, 2);
            if (e.Fits) Ui.Draw(c, new Vector2(r.Position.X, y), e, Ui.Off, r.Size.X, align);
            else Ui.Text(c, new Vector2(X(Ui.Width("empty", fs - 2)), y), "empty", fs - 2, Ui.Off);
            return;
        }
        // Row 2: the implant name (two lines at most).
        Ui.Block name = Ui.Layout(m.Display, fs, r.Size.X, Ui.Pitch(fs + 4) * 2, Ui.Bold, 2);
        y += Ui.Draw(c, new Vector2(r.Position.X, y), name, Ui.Txt, r.Size.X, align);
        // Row 3: its own hit.
        string? hit = OwnHitElement(w.Content, m);
        if (hit != null && w.Content.ElementForTag(hit) is ElementDef el)
        {
            string words = Ui.FirstAt(r.Size.X - 24, fs - 4, null, $"own {el.Display} hit", el.Display);
            float ww = Ui.Width(words, fs - 4) + 22;
            float hx = X(ww);
            Ui.Element(c, hit, new Vector2(hx, y + 1), 16);
            Ui.Text(c, new Vector2(hx + 22, y), words, fs - 4, Ui.Txt2);
        }
        else
        {
            string words = Ui.FirstAt(r.Size.X, fs - 4, null, "no hit of its own", "passive");
            Ui.Text(c, new Vector2(X(Ui.Width(words, fs - 4)), y), words, fs - 4, Ui.Txt2);
        }
        y += Ui.Pitch(fs);
        // Row 4 (room permitting): the description, wrapped.
        float left = r.End.Y - y;
        if (left >= Ui.Pitch(fs - 4))
        {
            Ui.Block d = Ui.Layout(m.Description, fs - 4, r.Size.X, left, null, 3);
            if (d.Fits) Ui.Draw(c, new Vector2(r.Position.X, y + 2), d, Ui.Off, r.Size.X, align);
        }
    }

    /// <summary>The element of an implant's own hit (an effect verb's <c>element:</c> tag, else its status's element), or null.</summary>
    internal static string? OwnHitElement(ContentSet content, MutationDef m)
    {
        foreach (EffectDef e in m.Effects)
            foreach (VerbCallDef v in e.Do)
            {
                if (v.Params.TryGetValue("tags", out JsonElement tags) && tags.ValueKind == JsonValueKind.Array)
                    foreach (JsonElement tag in tags.EnumerateArray())
                        if (tag.ValueKind == JsonValueKind.String && tag.GetString() is string s && s.StartsWith("element:", StringComparison.Ordinal)) return s;
                if (v.Params.TryGetValue("status", out JsonElement st) && st.ValueKind == JsonValueKind.String
                    && content.Statuses.FirstOrDefault(x => x.Id == st.GetString()) is { Element: string se }) return se;
            }
        return null;
    }

    /// <summary>
    /// 1P page 1, right side: strains with every set in words, then serums (repeats folded) with their description beside
    /// the name or wrapped under it. With <paramref name="draw"/> false it only measures. True when everything fitted.
    /// </summary>
    private static bool StrainsAndSerums(CanvasItem c, World w, int p, Rect2 r, bool serums, bool draw)
    {
        float x = r.Position.X, y = r.Position.Y, wid = r.Size.X;
        float Text(Vector2 at, string text, int size, Color col, Font? f = null, float maxW = 0)
        {
            if (draw) return maxW > 0 ? Ui.Text(c, at, text, size, col, f, maxW) : Ui.Text(c, at, text, size, col, f);
            return Ui.Width(text, size, f ?? Ui.Body);
        }
        float Mark(string tag, Vector2 at, float size) => draw ? Ui.TagMark(c, tag, at, size) : Ui.TagMarkWidth(tag, size);
        Text(new Vector2(x, y), "STRAINS · mutation families, bonuses at 2 and 3", 18, Ui.Txt2, Ui.Bold, wid);
        y += Ui.Pitch(24);
        List<StrainRow> rows = StrainRows(w, p);
        if (rows.Count == 0) { Text(new Vector2(x, y), "None yet", 20, Ui.Off); y += Ui.Pitch(26); }
        foreach (StrainRow sr in rows)
        {
            if (y + Ui.Pitch(26) > r.End.Y) return false;
            float sx = x + Mark(sr.Strain.Tag, new Vector2(x, y + 1), 22) + 8;
            sx += Text(new Vector2(sx, y), $"{sr.Strain.Display} strain", 22, Ui.Txt, Ui.Bold) + 10;
            int of = sr.Strain.Sets.Length > 0 ? sr.Strain.Sets.Max(z => z.Count) : sr.Count;
            if (draw) Ui.Pips(c, new Vector2(sx, y + 1), 22, Math.Min(sr.Count, of), of, Ui.Txt);
            y += Ui.Pitch(28);
            foreach (SetBonusDef set in sr.Strain.Sets.OrderBy(z => z.Count))
            {
                bool on = sr.Count >= set.Count;
                string text = $"{(on ? "✓" : "·")} {set.Count}: {set.Description.TrimEnd('.')}{(on ? "" : $" · {set.Count - sr.Count} more")}";
                Ui.Block b = Ui.Layout(text, 20, wid - 30, r.End.Y - y, null, 2);
                if (!b.Fits) return false;
                y += draw ? Ui.Draw(c, new Vector2(x + 30, y), b, on ? Ui.Gain : Ui.Txt2, wid - 30) : b.Height;
            }
            y += 6;
        }
        var list = w.Mutations(p).Select(id => w.Content.Mutation(id)).Where(m => m.Kind == MutationKind.Serum).GroupBy(m => m.Id).ToList();
        if (!serums || list.Count == 0) return true;
        if (y + 6 + Ui.Pitch(24) * 2 > r.End.Y) return false;
        y += 6;
        Text(new Vector2(x, y), "SERUMS", 18, Ui.Txt2, Ui.Bold);
        y += Ui.Pitch(24);
        foreach (var g in list)
        {
            MutationDef m = g.First();
            if (y + Ui.Pitch(24) > r.End.Y) return false;
            float sx = x + Mark(m.Strain, new Vector2(x, y + 1), 20) + 8;
            string head = $"{m.Display}{(g.Count() > 1 ? " ×" + g.Count() : "")}";
            sx += Text(new Vector2(sx, y), head, 20, Ui.Txt, Ui.Bold) + 10;
            if (Ui.FitsAt(m.Description, 18, x + wid - sx))
            {
                Text(new Vector2(sx, y + 1), m.Description, 18, Ui.Txt2);
                y += Ui.Pitch(26);
                continue;
            }
            y += Ui.Pitch(24);
            Ui.Block d = Ui.Layout(m.Description, 18, wid - 30, r.End.Y - y, null, 2);
            if (!d.Fits) return false;
            y += (draw ? Ui.Draw(c, new Vector2(x + 30, y), d, Ui.Txt2, wid - 30) : d.Height) + 4;
        }
        return true;
    }

    // ---------------------------------------------------------------- later pages: lines

    /// <summary>
    /// The Breakdown's line pages: strains and serums (when page 1 has no room for them), weapons with their element's
    /// source, items, then a page break and every stat with its sources ("Stat pick · Lv 1 +8%", "Ionized Serum +15%
    /// (Shock weapons)"); stats at their default with no source are left out, except the key stats.
    /// </summary>
    private List<Line> BreakdownLines(World w, int p, int fs, bool includeStrains, bool includeSerums)
    {
        var lines = new List<Line>();
        Color tx = Ui.Txt, t2 = Ui.Txt2;
        ContentSet content = w.Content;
        if (includeStrains)
        {
            lines.Add(new("STRAINS · mutation families", fs, t2, Caps: true));
            List<StrainRow> strains = StrainRows(w, p);
            if (strains.Count == 0) lines.Add(new("None yet", fs, Ui.Off));
            foreach (StrainRow st in strains)
            {
                int of = st.Strain.Sets.Length > 0 ? st.Strain.Sets.Max(z => z.Count) : st.Count;
                lines.Add(new($"{st.Strain.Display} strain", fs, tx, Bold: true, Tag: st.Strain.Tag, PipHave: Math.Min(st.Count, of), PipOf: of)); // pips, as on 1P (U14)
                foreach (SetBonusDef set in st.Strain.Sets.OrderBy(x => x.Count))
                    lines.Add(new($"{(st.Count >= set.Count ? "✓" : "·")} {set.Count}: {set.Description.TrimEnd('.')}{(st.Count >= set.Count ? "" : $" · {set.Count - st.Count} more")}", fs - 2, st.Count >= set.Count ? Ui.Gain : t2));
            }
        }
        if (includeSerums)
        {
            var serums = w.Mutations(p).Select(id => content.Mutation(id)).Where(m => m.Kind == MutationKind.Serum).GroupBy(m => m.Id).ToList();
            if (serums.Count > 0)
            {
                lines.Add(new("SERUMS", fs, t2, Caps: true));
                foreach (var g in serums)
                    lines.Add(new($"{g.First().Display}{(g.Count() > 1 ? " ×" + g.Count() : "")}: {g.First().Description}", fs - 2, tx, Tag: g.First().Strain));
            }
        }
        lines.Add(new("WEAPONS · element and where it comes from", fs, t2, Caps: true));
        for (int i = 0; i < w.WeaponCount(p); i++)
        {
            WeaponSlot ws = w.WeaponAt(p, i);
            string[] tags = w.EffectiveTags(p, ws.Weapon);
            lines.Add(new($"{TileName(w, p, i)} · {Ui.ModeWord(tags).ToLowerInvariant()} · {ElementSource(w, p, ws.Weapon)}", fs - 2, tx, Icon: Ui.ModeIcon(tags)));
        }
        IReadOnlyList<string> items = w.Items(p);
        if (items.Count > 0)
        {
            lines.Add(new("ITEMS", fs, t2, Caps: true));
            foreach (var g in items.GroupBy(x => x))
                lines.Add(new($"{content.Item(g.Key).Display}{(g.Count() > 1 ? " ×" + g.Count() : "")}: {content.Item(g.Key).Description}", fs - 2, tx, Icon: Icon.Item));
        }
        // Stats flow on after the items (review U11/U12): a stat with sources gets a block; the key stats with no source
        // share one "At base" line instead of a block each.
        lines.Add(new("STATS · where each number comes from", fs, t2, Caps: true, Tag: "stats"));
        string[] key = new[] { StatRole.MaxHp, StatRole.Armor, StatRole.Damage, StatRole.AttackSpeed, StatRole.CritChance, StatRole.MoveSpeed }
            .Select(r => content.Stats.ByRole(r)?.Id).OfType<string>().ToArray();
        var atBase = new List<string>();
        foreach (StatDef st in content.Stats.All.OrderBy(x => Array.IndexOf(key, x.Id) is int k && k >= 0 ? k : 100).ThenBy(x => x.Order))
        {
            IReadOnlyList<StatSource> sources = w.StatSources(p, st.Id);
            StatValue bare = w.PlayerStatBare(p, st);
            bool isKey = Array.IndexOf(key, st.Id) >= 0;
            bool atDefault = MathF.Abs(bare.Value - st.Default) < 0.0005f;
            if (sources.Count == 0 && atDefault)
            {
                if (isKey) atBase.Add($"{st.Display} {BreakSections.FormatBonus(st, bare.Value)}");
                continue;
            }
            // Count modifiers and effect stacks aren't listed by source: show what's left over so the lines add up.
            var plain = sources.Where(z => z.Modifier.Filter == null && z.Modifier.When == null).SelectMany(z => Enumerable.Repeat(z.Modifier, z.Count)).ToList();
            float other = bare.Value - StatEvaluator.Evaluate(st, plain, Array.Empty<string>()).Value;
            bool hasOther = MathF.Abs(other) >= 0.0005f && !bare.WasSet;
            string value = BreakSections.FormatBonus(st, bare.Value);
            if (sources.Count == 1 && !hasOther)
            {
                // One source: one line, "Firearm damage +10% ← Ballistics Chip" (review U12: fewer pages at 3–4P).
                StatSource one = sources[0];
                string mod = ModText(st, one.Modifier, one.Count);
                string who = $"{one.Display}{(one.Count > 1 ? " ×" + one.Count : "")}";
                // "←" when the source makes the whole value; else the value, then what the source adds and when
                // ("Damage +0% · +15% from Ionized Serum (Shock weapons)").
                lines.Add(new(mod == value || mod.TrimStart('+') == value
                    ? $"{st.Display} {value} ← {who}{Qualifier(content, one.Modifier)}"
                    : $"{st.Display} {value} · {mod} from {who}{Qualifier(content, one.Modifier)}", fs - 2, tx, Tag: "stats"));
                continue;
            }
            lines.Add(new($"{st.Display}   {value}", fs - 2, tx, Bold: true, Tag: "stats"));
            foreach (StatSource src in sources)
                lines.Add(new($"    {src.Display}{(src.Count > 1 ? " ×" + src.Count : "")}   {ModText(st, src.Modifier, src.Count)}{Qualifier(content, src.Modifier)}", fs - 4, t2, Tag: "stats"));
            if (hasOther)
                lines.Add(new($"    other effects   {(other > 0 ? "+" : "−")}{BreakSections.Format(st, MathF.Abs(other))}", fs - 4, t2, Tag: "stats"));
        }
        if (atBase.Count > 0) lines.Add(new("At base: " + string.Join(" · ", atBase), fs - 4, t2, Tag: "stats"));
        return lines;
    }

    /// <summary>A held weapon's element and where it comes from: "Cryo ← Coolant Serum", "Shock (its own)", "no element".</summary>
    private static string ElementSource(World w, int p, int weapon)
    {
        if (w.WeaponElement(p, weapon) is not ElementDef e) return "no element";
        if (w.FillSourceOf(p, weapon) is not string src) return $"{e.Display} (its own)";
        return $"{e.Display} ← {(w.Content.HasMutation(src) ? w.Content.Mutation(src).Display : w.Character(p)?.Display ?? "character")}";
    }

    /// <summary>A modifier's value in words: flat in the stat's own format ("+8%", "+4"), increased "+15%", more "×1.15".</summary>
    private static string ModText(StatDef st, ModifierDef m, int count)
    {
        float v = m.Value * count;
        string sign = v < 0 ? "−" : "+";
        return m.Op switch
        {
            ModifierOp.Flat => sign + BreakSections.Format(st, MathF.Abs(v)),
            ModifierOp.Increased => sign + (MathF.Abs(v) * 100f).ToString("0.#", System.Globalization.CultureInfo.InvariantCulture) + "%",
            ModifierOp.More => "×" + MathF.Pow(1f + m.Value, count).ToString("0.##", System.Globalization.CultureInfo.InvariantCulture),
            _ => "= " + BreakSections.Format(st, m.Value),
        };
    }

    /// <summary>" (Shock weapons)", " (while aiming)", " (above 50% HP)": when and to what a modifier applies.</summary>
    private static string Qualifier(ContentSet content, ModifierDef m)
    {
        var parts = new List<string>();
        if (m.Filter is TagFilterDef f)
        {
            string Word(string tag) => content.ElementForTag(tag) is ElementDef e ? e.Display
                : content.Tags.Def(tag)?.Display is { Length: > 0 } d ? d.ToLowerInvariant() : tag[(tag.IndexOf(':') + 1)..];
            var words = new List<string>();
            if (f.All.Length > 0) words.Add(string.Join(" ", f.All.Select(Word)));
            if (f.Any.Length > 0) words.Add(string.Join(" or ", f.Any.Select(Word)));
            if (f.None.Length > 0) words.Add("non-" + string.Join(", non-", f.None.Select(Word)));
            if (words.Count > 0) parts.Add(string.Join(" ", words) + " weapons");
        }
        if (m.When is ModifierConditionDef wc)
        {
            if (wc.Aimed == true) parts.Add("while aiming");
            if (wc.Aimed == false) parts.Add("on fallback fire");
            if (wc.HpAbove is float ha) parts.Add($"above {ha * 100:0}% HP");
            if (wc.HpAtOrBelow is float hb) parts.Add($"at or below {hb * 100:0}% HP");
        }
        return parts.Count > 0 ? $" ({string.Join(", ", parts)})" : "";
    }

    /// <summary>
    /// Wrap lines into pages between <paramref name="top"/> and <paramref name="bottom"/> (a Break line starts a page).
    /// A section header keeps its first line with it, and a stat keeps its source lines with it (review U11).
    /// </summary>
    private static List<List<(Line L, string Text, bool First)>> PaginateLines(List<Line> lines, float width, float top, float bottom)
    {
        float Indent(Line ln) => ln.Tag is string tg && tg != "stats" ? Ui.TagMarkWidth(tg, 20) + 8 : ln.Icon != Icon.None ? 28 : 0;
        float PartH(Line ln) => Ui.Pitch((ln.Caps ? 18 : ln.Size) + (ln.Caps ? 12 : 6));
        List<string> Parts(Line ln) => Ui.Wrap(ln.Text, ln.Caps ? 18 : ln.Size, width - Indent(ln) - (ln.PipOf > 0 ? ln.PipOf * 9 + 10 : 0), 8, ln.Bold || ln.Caps ? Ui.Bold : Ui.Body).ToList();
        bool StatHead(Line ln) => ln.Tag == "stats" && ln.Bold;
        var pages = new List<List<(Line, string, bool)>> { new() };
        float yy = top;
        for (int i = 0; i < lines.Count; i++)
        {
            Line ln = lines[i];
            if (ln.Break) { if (pages[^1].Count > 0) { pages.Add([]); yy = top; } continue; }
            List<string> parts = Parts(ln);
            float block = parts.Count * PartH(ln);
            if (ln.Caps && i + 1 < lines.Count && !lines[i + 1].Break) block += PartH(lines[i + 1]); // header + first line
            if (StatHead(ln))
                for (int j = i + 1; j < lines.Count && lines[j].Tag == "stats" && !lines[j].Bold && !lines[j].Text.StartsWith("At base", StringComparison.Ordinal); j++)
                    block += Parts(lines[j]).Count * PartH(lines[j]);
            if (yy + block > bottom && pages[^1].Count > 0 && block <= bottom - top) { pages.Add([]); yy = top; }
            for (int k = 0; k < parts.Count; k++)
            {
                float h = PartH(ln);
                if (yy + h > bottom && pages[^1].Count > 0) { pages.Add([]); yy = top; }
                pages[^1].Add((ln, parts[k], k == 0));
                yy += h;
            }
        }
        if (pages[^1].Count == 0) pages.RemoveAt(pages.Count - 1);
        return pages;
    }

    private static void DrawLinePage(CanvasItem c, List<(Line L, string Text, bool First)> page, float x, float top, float width)
    {
        float yy = top;
        foreach ((Line ln, string text, bool first) in page)
        {
            int size = ln.Caps ? 18 : ln.Size;
            if (ln.Caps)
            {
                yy += 4;
                Ui.Text(c, new Vector2(x, yy), text, 18, new Color("#A0A8B4"), Ui.Bold, width);
                yy += Ui.Pitch(size + 8);
                continue;
            }
            float indent = 0;
            // The icon or strain ring marks a line's first wrapped part only (review U9); later parts keep the indent.
            if (ln.Tag is string tg && tg != "stats") { if (first) Ui.TagMark(c, tg, new Vector2(x, yy + 1), 20); indent = Ui.TagMarkWidth(tg, 20) + 8; }
            else if (ln.Icon != Icon.None) { if (first) Ui.Draw(c, ln.Icon, new Vector2(x, yy + 1), 20, ln.IconColor ?? ln.Color); indent = 28; }
            float tw = Ui.Text(c, new Vector2(x + indent, yy), text, size, ln.Color, ln.Bold ? Ui.Bold : null, width - indent);
            if (first && ln.PipOf > 0) Ui.Pips(c, new Vector2(x + indent + tw + 10, yy + 1), size, ln.PipHave, ln.PipOf, Ui.Txt);
            yy += Ui.Pitch(size + 6);
        }
    }
}
