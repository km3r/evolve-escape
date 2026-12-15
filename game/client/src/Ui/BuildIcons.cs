using System;
using System.Collections.Generic;
using System.Linq;
using Evolve.Core.Content;
using Evolve.Core.Simulation;
using Godot;

namespace Evolve.Client.Ui;

/// <summary>
/// The build icon language (ui-ux §21, F14): one resolver from a tag (or icon key) to a drawn mark, read from the
/// registries (elements.json, strains/*.json, tags.json glyph), and the pairing-mark row the cards and the build view
/// share. Nothing here names a strain, family or element: glyph names map to pictograms, unknown ones show a letter.
/// </summary>
public static partial class Ui
{
    /// <summary>The strain chip's pictogram colour (ui-ux §21.2 art token; palette.json buildLint ink).</summary>
    public static readonly Color Ink = new("#10141A");

    /// <summary>Glyph names (content) → drawn pictograms. Must cover <see cref="Evolve.Core.Feedback.BuildIcons.Glyphs"/> (self-test).</summary>
    public static readonly IReadOnlyDictionary<string, Icon> Glyphs = new Dictionary<string, Icon>(StringComparer.Ordinal)
    {
        ["flame"] = Icon.Thermal, ["snowflake"] = Icon.Cryo, ["bolt"] = Icon.Shock, ["bubbles"] = Icon.Toxic,
        ["shard"] = Icon.Shard, ["coil"] = Icon.Coil, ["fiber"] = Icon.Fiber, ["neuron"] = Icon.Neuron,
        ["bullet"] = Icon.Bullet, ["blade"] = Icon.Blade, ["leaf"] = Icon.Leaf, ["gear"] = Icon.Gear,
        ["auto"] = Icon.Auto, ["aimed"] = Icon.Aimed, ["hybrid"] = Icon.Hybrid, ["serum"] = Icon.Serum, ["implant"] = Icon.Implant,
    };

    /// <summary>A named icon for data that names one (help.json, playtest.json): glyph names plus the UI's own icons.</summary>
    public static Icon IconByName(string? name) => name switch
    {
        null => Icon.None,
        _ when Glyphs.TryGetValue(name, out Icon g) => g,
        "coin" => Icon.Coin, "stat" => Icon.Stat, "check" => Icon.Check, "star" => Icon.Star, "circle" => Icon.Circle,
        "triangle" => Icon.Triangle, "square" => Icon.Square, "diamond" => Icon.Diamond, "item" => Icon.Item, "chain" => Icon.Chain,
        "lock" => Icon.Lock, "reroll" => Icon.Reroll, "evolved" => Icon.Evolved, "cryo" => Icon.Cryo, "shock" => Icon.Shock,
        "thermal" => Icon.Thermal, "toxic" => Icon.Toxic, "ban" => Icon.Ban, "link" => Icon.Link,
        _ => Icon.None,
    };

    private static void DrawBuildIcon(CanvasItem c, Icon icon, Vector2 m, float r, float lw, Color col)
    {
        switch (icon)
        {
            case Icon.Bullet:
                c.DrawColoredPolygon([m + new Vector2(0, -r * 0.85f), m + new Vector2(r * 0.3f, -r * 0.35f), m + new Vector2(r * 0.3f, r * 0.8f),
                                      m + new Vector2(-r * 0.3f, r * 0.8f), m + new Vector2(-r * 0.3f, -r * 0.35f)], col);
                break;
            case Icon.Blade:
                c.DrawLine(m + new Vector2(-r * 0.45f, r * 0.45f), m + new Vector2(r * 0.75f, -r * 0.75f), col, lw * 1.6f);
                c.DrawLine(m + new Vector2(-r * 0.62f, r * 0.08f), m + new Vector2(-r * 0.08f, r * 0.62f), col, lw * 1.3f); // guard
                c.DrawLine(m + new Vector2(-r * 0.45f, r * 0.45f), m + new Vector2(-r * 0.8f, r * 0.8f), col, lw * 1.3f);   // grip
                break;
            case Icon.Leaf:
            {
                var pts = new Vector2[17];
                for (int i = 0; i <= 8; i++)
                {
                    float t = i / 8f, bulge = MathF.Sin(t * Mathf.Pi) * r * 0.42f;
                    Vector2 along = new Vector2(-0.7f, 0.7f).Lerp(new Vector2(0.7f, -0.7f), t) * r, n = new Vector2(0.707f, 0.707f);
                    pts[i] = m + along + n * bulge;
                    pts[16 - i] = m + along - n * bulge;
                }
                c.DrawColoredPolygon(pts, col);
                c.DrawLine(m + new Vector2(-r * 0.85f, r * 0.85f), m + new Vector2(r * 0.4f, -r * 0.4f), Ink, MathF.Max(1f, lw * 0.7f));
                break;
            }
            case Icon.Gear:
                for (int i = 0; i < 8; i++)
                {
                    Vector2 d = new(MathF.Cos(i * Mathf.Tau / 8), MathF.Sin(i * Mathf.Tau / 8));
                    c.DrawLine(m + d * r * 0.45f, m + d * r * 0.85f, col, lw * 1.5f);
                }
                c.DrawArc(m, r * 0.5f, 0, Mathf.Tau, 18, col, lw * 1.3f, true);
                c.DrawCircle(m, r * 0.16f, col);
                break;
            case Icon.Shard:
                c.DrawColoredPolygon([m + new Vector2(0, -r * 0.9f), m + new Vector2(r * 0.48f, -r * 0.15f), m + new Vector2(0, r * 0.9f), m + new Vector2(-r * 0.48f, -r * 0.15f)], col);
                break;
            case Icon.Coil:
            {
                var pts = new Vector2[24];
                for (int i = 0; i < pts.Length; i++)
                {
                    float t = i / (pts.Length - 1f), a = t * Mathf.Tau * 2.5f;
                    pts[i] = m + new Vector2(-r * 0.75f + t * r * 1.5f + MathF.Sin(a) * r * 0.18f, MathF.Cos(a) * r * 0.55f);
                }
                c.DrawPolyline(pts, col, lw * 1.2f, true);
                break;
            }
            case Icon.Fiber:
                for (int k = -1; k <= 1; k++)
                {
                    var pts = new Vector2[10];
                    for (int i = 0; i < pts.Length; i++)
                    {
                        float t = i / (pts.Length - 1f);
                        pts[i] = m + new Vector2(k * r * 0.42f + MathF.Sin(t * Mathf.Pi) * r * 0.22f, -r * 0.85f + t * r * 1.7f);
                    }
                    c.DrawPolyline(pts, col, lw * 1.2f, true);
                }
                break;
            case Icon.Neuron: // a cell body with two forked dendrites up and one long axon down (never an X: that reads as "cancel")
            {
                Vector2 body = m + new Vector2(0, -r * 0.1f);
                c.DrawCircle(body, r * 0.3f, col);
                c.DrawLine(body, m + new Vector2(0, r * 0.9f), col, lw * 1.3f);
                foreach (float sx in new[] { -1f, 1f })
                {
                    Vector2 fork = body + new Vector2(sx * r * 0.45f, -r * 0.45f);
                    c.DrawLine(body, fork, col, lw * 1.2f);
                    c.DrawLine(fork, fork + new Vector2(sx * r * 0.3f, r * 0.05f), col, lw * 1.1f);
                    c.DrawLine(fork, fork + new Vector2(0, -r * 0.3f), col, lw * 1.1f);
                }
                break;
            }
            case Icon.Link: // fits: a bridge |—| (two posts and a span; no rings, so it never reads as ⛓ or as a digit)
                c.DrawLine(m + new Vector2(-r * 0.7f, -r * 0.5f), m + new Vector2(-r * 0.7f, r * 0.5f), col, lw * 1.5f);
                c.DrawLine(m + new Vector2(r * 0.7f, -r * 0.5f), m + new Vector2(r * 0.7f, r * 0.5f), col, lw * 1.5f);
                c.DrawLine(m + new Vector2(-r * 0.7f, 0), m + new Vector2(r * 0.7f, 0), col, lw * 1.5f);
                break;
        }
    }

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
                if (st?.Glyph != null && Glyphs.TryGetValue(st.Glyph, out Icon g)) Draw(c, g, pos + new Vector2(s, s) * 0.2f, s * 0.6f, ring);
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
                if (glyph != null && Glyphs.TryGetValue(glyph, out Icon g)) Draw(c, g, pos + new Vector2(h * 0.14f, h * 0.15f), h * 0.7f, tint ?? Txt);
                else LetterIn(c, new Rect2(pos, new Vector2(w - h * 0.3f, h)), Content?.Tags.Def(key)?.Display is { Length: > 0 } d ? d : key[(colon + 1)..], s, tint ?? Txt);
                return w;
            }
            case "mode":
            case "mutation":
            {
                string? glyph = Content?.Tags.Def(key)?.Glyph;
                Icon icon = glyph != null && Glyphs.TryGetValue(glyph, out Icon g) ? g : IconByName(key[(colon + 1)..]);
                Draw(c, icon, pos, s, tint ?? Txt);
                return s;
            }
            case "item":
                Draw(c, Icon.Item, pos, s, tint ?? Txt);
                return s;
            case "set":
                Draw(c, Icon.Star, pos, s, tint ?? Txt);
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
            if (!ReactionGlyph(c, rd.Glyph, pos + new Vector2(s - gs, s - gs) * 0.5f, gs, ca, cb))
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

    /// <summary>The reaction pictogram names <see cref="ReactionGlyph"/> draws (the self-test checks content against them).</summary>
    public static readonly IReadOnlySet<string> ReactionGlyphs = new HashSet<string>(StringComparer.Ordinal) { "shards", "burst", "hops", "split-shield", "pulse", "frost-drop" };

    /// <summary>The reaction pictograms (art style guide §5, unit square, centre 0.5), coloured by the reaction's own pair:
    /// <paramref name="a"/> = its first element, <paramref name="b"/> = its second. False for an unknown glyph.</summary>
    private static bool ReactionGlyph(CanvasItem c, string? glyph, Vector2 pos, float s, Color a, Color b)
    {
        Vector2 P(float x, float y) => pos + new Vector2(x, y) * s;
        float w = MathF.Max(2f, s * 0.09f);
        Color card = Card;
        switch (glyph)
        {
            case "shards": // a white rhombus cut by two cracks
                c.DrawColoredPolygon([P(0.5f, 0.2f), P(0.7f, 0.5f), P(0.5f, 0.8f), P(0.3f, 0.5f)], Txt);
                c.DrawLine(P(0.5f, 0.5f), P(0.36f, 0.34f), card, w);
                c.DrawLine(P(0.5f, 0.5f), P(0.62f, 0.7f), card, w);
                return true;
            case "burst": // 8 rays from a hollow centre: long ones white, short ones the first element
                for (int i = 0; i < 8; i++)
                {
                    float ang = i * Mathf.Pi / 4;
                    Vector2 d = new(MathF.Cos(ang), MathF.Sin(ang));
                    bool straight = i % 2 == 0;
                    c.DrawLine(P(0.5f, 0.5f) + d * s * 0.1f, P(0.5f, 0.5f) + d * s * (straight ? 0.32f : 0.22f), straight ? Txt : a, w);
                }
                return true;
            case "hops": // three white diamonds joined by two arches in the first element's colour
            {
                foreach (float x in new[] { 0.22f, 0.5f, 0.78f })
                    c.DrawColoredPolygon([P(x, 0.59f), P(x + 0.07f, 0.66f), P(x, 0.73f), P(x - 0.07f, 0.66f)], Txt);
                for (int k = 0; k < 2; k++)
                {
                    float x0 = 0.22f + k * 0.28f;
                    var arch = new Vector2[9];
                    for (int i = 0; i < 9; i++)
                    {
                        float t = i / 8f;
                        arch[i] = P(x0 + t * 0.28f, 0.66f - MathF.Sin(t * Mathf.Pi) * 0.32f);
                    }
                    c.DrawPolyline(arch, a, w, true);
                }
                return true;
            }
            case "split-shield": // a shield split by a zigzag, halves pulled apart: left the first element, right the second
                c.DrawColoredPolygon([P(0.23f, 0.24f), P(0.47f, 0.24f), P(0.42f, 0.36f), P(0.49f, 0.48f), P(0.42f, 0.6f), P(0.45f, 0.74f), P(0.23f, 0.5f)], a);
                c.DrawColoredPolygon([P(0.53f, 0.24f), P(0.77f, 0.24f), P(0.77f, 0.5f), P(0.55f, 0.8f), P(0.52f, 0.6f), P(0.59f, 0.48f), P(0.52f, 0.36f)], b);
                return true;
            case "pulse": // a white core and arcs left and right: inner white, outer the second element ("((◆))")
                c.DrawColoredPolygon([P(0.5f, 0.42f), P(0.58f, 0.5f), P(0.5f, 0.58f), P(0.42f, 0.5f)], Txt);
                foreach ((float r, Color col) in new[] { (0.18f, Txt), (0.3f, b) })
                {
                    float span = 40f * Mathf.Pi / 180f;
                    c.DrawArc(P(0.5f, 0.5f), s * r, -span, span, 8, col, w, true);
                    c.DrawArc(P(0.5f, 0.5f), s * r, Mathf.Pi - span, Mathf.Pi + span, 8, col, w, true);
                }
                return true;
            case "frost-drop": // a drop in the second element's colour with a white band of icicle teeth
            {
                var drop = new List<Vector2> { P(0.5f, 0.2f) };
                for (int i = 0; i <= 8; i++)
                {
                    float ang = -0.1f + i / 8f * (Mathf.Pi + 0.2f);
                    drop.Add(P(0.5f + MathF.Cos(ang) * 0.16f, 0.52f + MathF.Sin(ang) * 0.12f) with { });
                }
                drop.Reverse(1, drop.Count - 1);
                c.DrawColoredPolygon([.. drop], b);
                c.DrawColoredPolygon([P(0.36f, 0.62f), P(0.42f, 0.8f), P(0.5f, 0.64f), P(0.58f, 0.8f), P(0.64f, 0.62f)], Txt);
                return true;
            }
        }
        return false;
    }

    private static void LetterIn(CanvasItem c, Rect2 r, string word, float s, Color col)
    {
        string letter = word.Length > 0 ? char.ToUpperInvariant(word[0]).ToString() : "?";
        int fs = Math.Max(12, (int)(s * 0.62f / TextScale));
        TextMid(c, r.Position, r.Size.Y, letter, fs, col, Bold, r.Size.X, HorizontalAlignment.Center);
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

    /// <summary>The order marks show in (strongest first): fuse, feed, twin, set, reaction, boosted by, fits.</summary>
    private static int Rank(PairingKind k) => k switch
    {
        PairingKind.Fuse => 0, PairingKind.Feed => 1, PairingKind.Twin => 2, PairingKind.SetBonus => 3, PairingKind.Strain => 4,
        PairingKind.Reaction => 5, PairingKind.BoostedBy => 6, PairingKind.Fits => 7, _ => 8,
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
            case PairingKind.Fuse: Draw(c, Icon.Chain, pos, s, Txt); break;
            case PairingKind.Feed: Draw(c, Icon.Evolved, pos, s, Txt); break;
            case PairingKind.Twin: TextMid(c, pos, s, "×2", 20, Txt, Bold); break;
            case PairingKind.SetBonus: Draw(c, Icon.Star, pos, s, StrainColor(p.Icon)); break;
            case PairingKind.Strain: TagMark(c, p.Icon ?? "strain:?", pos, s); break;
            case PairingKind.Reaction: TagMark(c, p.Icon ?? "", pos, s); break;
            case PairingKind.BoostedBy:
                if (p.Icon2 == "set") Draw(c, Icon.Star, pos, s, StrainColor(p.Icon));
                else if (p.Icon != null && p.Icon.StartsWith("strain:", StringComparison.Ordinal)) TagMark(c, p.Icon, pos, s);
                else TagMark(c, p.Icon ?? "item", pos, s);
                break;
            case PairingKind.Fits:
            case PairingKind.FitsNone:
            {
                Color col = p.Kind == PairingKind.Fits ? Txt : Txt2;
                Draw(c, Icon.Link, pos, s, col);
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
