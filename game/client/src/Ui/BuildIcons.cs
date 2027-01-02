using System;
using System.Collections.Generic;
using System.Linq;
using Evolve.Core.Content;
using Evolve.Core.Simulation;
using Evolve.Ui;
using Godot;

namespace Evolve.Client.Ui;

/// <summary>
/// The build icon language (ui-ux §21, F14): one resolver from a tag (or icon key) to a drawn mark, read from the
/// registries (elements.json, strains/*.json, tags.json glyph), and the pairing-mark row the cards and the build view
/// share. Nothing here names a strain, family or element: glyph names map to pictograms, unknown ones show a letter.
/// </summary>
public static partial class Ui
{
    /// <summary>The strain chip's pictogram colour (ui-ux §21.2; ui-theme.json <c>ink</c>, linted against palette.json buildLint).</summary>
    public static readonly Color Ink = Theme.C(UiTokens.Ink);

    /// <summary>A mutation's pictogram (Q-169): a serum's own, else its kind's.</summary>
    public static string PictureOf(MutationDef m) => Theme.Glyphs.Has(m.Glyph) ? m.Glyph! : m.Kind == MutationKind.Serum ? G.Serum : G.Implant;
    /// <summary>An item's pictogram: its own, else the item mark.</summary>
    public static string PictureOf(ItemDef i) => Theme.Glyphs.Has(i.Glyph) ? i.Glyph! : G.Item;

    /// <summary>A stat's pictogram, else the plus.</summary>
    public static string PictureOf(StatDef s) => Theme.Glyphs.Has(s.Glyph) ? s.Glyph! : G.Stat;

    /// <summary>A named glyph for data that names one (help.json, playtest.json, tags.json): the name itself when glyphs.json has it, else none.</summary>
    public static string IconByName(string? name) => Theme.Glyphs.Has(name) ? name! : G.None;

    // ---------------------------------------------------------------- the tag resolver

    /// <summary>
    /// A strain's colour in build screens: always white (build legibility round 3: colour means element, so strains are
    /// shape + glyph, never the element hues their data colours echo). The data colour stays for art and the palette lint.
    /// </summary>
    public static Color StrainColor(string? strainTag) => Txt;

    /// <summary>How wide <see cref="TagMark"/> draws a key at height <paramref name="s"/>.</summary>
    public static float TagMarkWidth(string key, float s) =>
        key.StartsWith("strain:", StringComparison.Ordinal) ? s
        : key.StartsWith("family:", StringComparison.Ordinal) ? MathF.Round(s * 1.3f)
        : s;

    /// <summary>
    /// Draw any build key at height <paramref name="s"/> (ui-ux §21.2): <c>element:x</c> bare coloured pictogram ·
    /// <c>strain:x</c> filled chip with an ink pictogram · <c>family:x</c> white pictogram in a tag outline · <c>mode:x</c>
    /// and <c>mutation:x</c> white icons · <c>reaction/…</c> a two-colour diamond around the reaction's pictogram · <c>item</c>,
    /// <c>set</c> (★, <paramref name="tint"/> or white). Returns the width drawn.
    /// </summary>
    public static float TagMark(CanvasItem c, string key, Vector2 pos, float s, Color? tint = null)
    {
        int colon = key.IndexOf(':');
        string ns = colon > 0 ? key[..colon] : key;
        switch (ns)
        {
            case "element":
                Element(c, key, pos, s);
                return s;
            case "strain":
            {
                // A white ring with a white pictogram (round 3): a family mark, never an element colour.
                var r = new Rect2(pos, new Vector2(s, s));
                StrainDef? st = Content?.StrainForTag(key);
                Color ring = tint ?? Txt;
                c.DrawArc(pos + new Vector2(s, s) * 0.5f, s * 0.5f - 1f, 0, Mathf.Tau, 24, ring, MathF.Max(1.5f, s * 0.08f), true);
                if (Theme.Glyphs.Has(st?.Glyph)) Draw(c, st!.Glyph!, pos + new Vector2(s, s) * 0.2f, s * 0.6f, ring);
                else LetterIn(c, r, st?.Display ?? key[(colon + 1)..], s, ring);
                return s;
            }
            case "family":
            {
                float w = TagMarkWidth(key, s), lw = 1.5f, h = s;
                // Price-tag pentagon, point right: the family frame (never a serum/item icon or a keycap).
                Vector2[] tag = [pos + new Vector2(lw, lw), pos + new Vector2(w - h * 0.35f, lw), pos + new Vector2(w - lw, h / 2),
                                 pos + new Vector2(w - h * 0.35f, h - lw), pos + new Vector2(lw, h - lw), pos + new Vector2(lw, lw)];
                c.DrawPolyline(tag, tint ?? Txt, lw, true);
                string? glyph = Content?.Tags.Def(key)?.Glyph;
                if (Theme.Glyphs.Has(glyph)) Draw(c, glyph!, pos + new Vector2(h * 0.14f, h * 0.15f), h * 0.7f, tint ?? Txt);
                else LetterIn(c, new Rect2(pos, new Vector2(w - h * 0.3f, h)), Content?.Tags.Def(key)?.Display is { Length: > 0 } d ? d : key[(colon + 1)..], s, tint ?? Txt);
                return w;
            }
            case "mode":
            case "mutation":
            {
                string? glyph = Content?.Tags.Def(key)?.Glyph;
                string icon = Theme.Glyphs.Has(glyph) ? glyph! : IconByName(key[(colon + 1)..]);
                Draw(c, icon, pos, s, tint ?? Txt);
                return s;
            }
            case "item":
                Draw(c, G.Item, pos, s, tint ?? Txt);
                return s;
            case "set":
                Draw(c, G.Star, pos, s, tint ?? Txt);
                return s;
        }
        if (Content?.Reactions.FirstOrDefault(x => x.Id == key) is ReactionDef rd)
        {
            // Reaction: a bold diamond, its left half in one element's colour and its right half in the other's, around the
            // reaction's pictogram. Not a hex: a hex always means one element (review 2026-12-13 U5; was the §2 hex frame).
            Vector2 m = pos + new Vector2(s, s) * 0.5f;
            float w2 = MathF.Max(2f, s * 0.1f), rr = s * 0.5f - w2 * 0.5f;
            Vector2 top = m + new Vector2(0, -rr), right = m + new Vector2(rr, 0), bottom = m + new Vector2(0, rr), left = m + new Vector2(-rr, 0);
            Color ca = rd.Elements.Length > 0 ? ElementIcon(rd.Elements[0]).Color : Txt, cb = rd.Elements.Length > 1 ? ElementIcon(rd.Elements[1]).Color : Txt;
            c.DrawPolyline([top, left, bottom], ca, w2, true); // left half
            c.DrawPolyline([top, right, bottom], cb, w2, true); // right half
            float gs = s * 0.8f;
            if (Theme.Glyphs.Get(rd.Glyph) is { Family: "reaction" }) Draw(c, rd.Glyph!, pos + new Vector2(s - gs, s - gs) * 0.5f, gs, Txt, ca, cb);
            else
            {
                var spark = new Vector2[8];
                for (int i = 0; i < 8; i++)
                {
                    float a = -Mathf.Pi / 2 + i * Mathf.Pi / 4;
                    spark[i] = m + new Vector2(MathF.Cos(a), MathF.Sin(a)) * (i % 2 == 0 ? rr * 0.55f : rr * 0.18f);
                }
                c.DrawColoredPolygon(spark, tint ?? Txt);
            }
            return s;
        }
        LetterIn(c, new Rect2(pos, new Vector2(s, s)), key, s, tint ?? Txt);
        return s;
    }

    private static void LetterIn(CanvasItem c, Rect2 r, string word, float s, Color col)
    {
        string letter = word.Length > 0 ? char.ToUpperInvariant(word[0]).ToString() : "?";
        int fs = Math.Max(12, (int)(s * 0.62f / TextScale));
        GlyphLabel(c, r.Position, r.Size.X, r.Size.Y, letter, fs, col); // the letter stands in for a missing glyph
    }

    // ---------------------------------------------------------------- pairing marks

    /// <summary>Bar pips toward a set (▮▮▯, never circles: ui-ux §21.2). Returns the width.</summary>
    public static float Pips(CanvasItem c, Vector2 pos, float h, int have, int of, Color on)
    {
        float bw = MathF.Max(4f, h * 0.24f), gap = MathF.Max(2f, h * 0.12f), x = pos.X;
        for (int i = 0; i < of; i++)
        {
            var r = new Rect2(x, pos.Y + h * 0.15f, bw, h * 0.7f);
            if (i < have) c.DrawRect(r, on);
            else c.DrawRect(r, Txt2, false, 1f);
            x += bw + gap;
        }
        return x - pos.X - gap;
    }

    /// <summary>The order marks show in (strongest first): fuse, feed, twin, set, combo, reaction, boosted by, fits.</summary>
    private static int Rank(PairingKind k) => k switch
    {
        PairingKind.Fuse => 0, PairingKind.Feed => 1, PairingKind.Twin => 2, PairingKind.SetBonus => 3, PairingKind.Strain => 4,
        PairingKind.Combo => 5, PairingKind.Reaction => 6, PairingKind.BoostedBy => 7, PairingKind.Fits => 8, _ => 9,
    };

    public static IEnumerable<Pairing> Ranked(IEnumerable<Pairing> marks) => marks.OrderBy(p => Rank(p.Kind));

    /// <summary>
    /// One row of pairing marks at height <paramref name="s"/> (ui-ux §21.4: 26 px at 1P, 22 px at 2P–4P), at most
    /// <paramref name="max"/> marks, then "+n"; stops before <paramref name="maxW"/>. Returns the width drawn.
    /// </summary>
    public static float PairMarks(CanvasItem c, IEnumerable<Pairing> marks, Vector2 pos, float s, int max, float maxW)
    {
        List<Pairing> list = Ranked(marks).ToList();
        float x = pos.X, gap = MathF.Round(s * 0.3f);
        int shown = 0;
        foreach (Pairing p in list)
        {
            float w = PairMarkWidth(p, s);
            bool last = shown == list.Count - 1;
            if (shown >= max || x - pos.X + w + (last ? 0 : Width("+9", 20, Bold) + gap) > maxW)
            {
                Text(c, new Vector2(x, pos.Y + (s - LineH(20)) / 2), $"+{list.Count - shown}", 20, Txt2, Bold);
                return x - pos.X + Width($"+{list.Count - shown}", 20, Bold);
            }
            PairMark(c, p, new Vector2(x, pos.Y), s);
            x += w + gap;
            shown++;
        }
        return Math.Max(0, x - pos.X - gap);
    }

    public static float PairMarkWidth(Pairing p, float s) => p.Kind switch
    {
        PairingKind.BoostedBy => p.Icon != null && p.Icon.StartsWith("strain:", StringComparison.Ordinal) && p.Icon2 != "set" ? TagMarkWidth(p.Icon, s) : s,
        PairingKind.Fits or PairingKind.FitsNone => s + 5 + Width(p.Count.ToString(), 20, Bold),
        PairingKind.Twin => Width("×2", 20, Bold),
        PairingKind.Strain => TagMarkWidth(p.Icon ?? "strain:", s),
        _ => s,
    };

    /// <summary>One pairing mark (see <see cref="PairMarks"/>).</summary>
    public static void PairMark(CanvasItem c, Pairing p, Vector2 pos, float s)
    {
        switch (p.Kind)
        {
            case PairingKind.Fuse: Draw(c, G.Chain, pos, s, Txt); break;
            case PairingKind.Feed: Draw(c, G.Evolved, pos, s, Txt); break;
            case PairingKind.Twin: TextMid(c, pos, s, "×2", 20, Txt, Bold); break;
            case PairingKind.Combo: Draw(c, G.Star, pos, s, Txt); break;
            case PairingKind.SetBonus: Draw(c, G.Star, pos, s, StrainColor(p.Icon)); break;
            case PairingKind.Strain: TagMark(c, p.Icon ?? "strain:?", pos, s); break;
            case PairingKind.Reaction: TagMark(c, p.Icon ?? "", pos, s); break;
            case PairingKind.BoostedBy:
                if (p.Icon2 == "set") Draw(c, G.Star, pos, s, StrainColor(p.Icon));
                else if (p.Icon != null && p.Icon.StartsWith("strain:", StringComparison.Ordinal)) TagMark(c, p.Icon, pos, s);
                else TagMark(c, p.Icon ?? "item", pos, s);
                break;
            case PairingKind.Fits:
            case PairingKind.FitsNone:
            {
                Color col = p.Kind == PairingKind.Fits ? Txt : Txt2;
                Draw(c, G.Link, pos, s, col);
                TextMid(c, pos + new Vector2(s + 5, 0), s, p.Count.ToString(), 20, col, Bold);
                break;
            }
        }
    }

    /// <summary>A mark in words for summary lines and the legend: "boosted by Focus Serum", "fits 2 of 3 weapons".</summary>
    public static string PairWords(Pairing p) => p.Kind switch
    {
        PairingKind.Fuse => $"fuses with your {p.Name}",
        PairingKind.Feed => $"feeds your {p.Name} E{p.Count}",
        PairingKind.Twin => $"twin of your {p.Name} T{p.Count}",
        PairingKind.BoostedBy => $"boosted by {p.Name}",
        PairingKind.Combo => $"combo with your {p.Name}",
        PairingKind.Fits => $"fits {p.Count} of your {p.Of} weapon{(p.Of == 1 ? "" : "s")}",
        PairingKind.FitsNone => $"fits none of your weapons{(p.Name.Length > 0 ? $" ({p.Name})" : "")}",
        PairingKind.Strain => $"{p.Name} {p.Count}/{p.Of}",
        PairingKind.SetBonus => $"completes the {p.Name} {p.Count}-set",
        PairingKind.Reaction => $"{p.Name} with your {p.Detail}",
        _ => p.Name,
    };

    /// <summary>"Pairs: boosted by Focus Serum · Frostbite with your Cryo Mines" (strain progress left out: the card shows it).</summary>
    public static string PairLine(IEnumerable<Pairing> marks)
    {
        List<string> words = Ranked(marks).Where(p => p.Kind != PairingKind.Strain).Select(PairWords).ToList();
        return words.Count == 0 ? "" : PairPrefix + string.Join(" · ", words);
    }

    private const string PairPrefix = "Pairs: ";

    /// <summary>
    /// A <see cref="PairLine"/> too wide for <paramref name="maxW"/> keeps its first pairs and ends "+N" (as the marks
    /// do) instead of a "…" (playtest 2026-11-16 F5). Any other text comes back unchanged.
    /// </summary>
    public static string PairLineFit(string line, int size, float maxW, Font f)
    {
        if (!line.StartsWith(PairPrefix, StringComparison.Ordinal) || Fits(line, size, maxW, f)) return line;
        string[] parts = line[PairPrefix.Length..].Split(" · ");
        for (int keep = parts.Length - 1; keep >= 1; keep--)
        {
            string s = PairPrefix + string.Join(" · ", parts.Take(keep)) + $" +{parts.Length - keep}";
            if (Fits(s, size, maxW, f)) return s;
        }
        return $"Pairs: {parts.Length}";
    }
}
