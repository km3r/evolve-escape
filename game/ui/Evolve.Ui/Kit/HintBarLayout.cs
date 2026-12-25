using System;
using System.Collections.Generic;

namespace Evolve.Ui.Kit;

/// <summary>One hint: a device key ("A", "LB", "View"; "hold A" for a hold) and its label (may be empty).</summary>
public readonly record struct Hint(string Key, string Label)
{
    public bool IsHold => Key.StartsWith("hold ", StringComparison.Ordinal);
    public string Button => IsHold ? Key[5..] : Key;
}

/// <summary>
/// The HintBar drop order (design-system §7; ui-ux §5.3): when the hints don't fit, the gaps tighten first, then the
/// RB label of an LB RB pair goes ("LB RB Section" → "LB RB", review 2026-12-13 U17), then View, then the LB/RB pair
/// together, then trailing hints. Never cut mid-label. An unlabelled LB sits tight against the RB after it
/// (<see cref="PairGap"/>), so the two read as one control. Pure: widths come from a delegate (the client measures with
/// its font and button glyphs; a button's width includes its 6 px pad before the label).
/// </summary>
public static class HintBarLayout
{
    public const float Gap = 18f, TightGap = 10f;
    /// <summary>The space after an unlabelled LB (the button's 6 px pad becomes 2 px).</summary>
    public const float PairGap = -4f;

    /// <summary>An unlabelled LB: drawn against the RB after it.</summary>
    public static bool Paired(Hint h) => h.Key == "LB" && h.Label.Length == 0;

    /// <summary>The hints to draw and the gap between them, given each hint's width without gaps and the room.</summary>
    public static (List<Hint> Kept, float Gap) Fit(IEnumerable<Hint> items, Func<Hint, float> width, float room)
    {
        var list = new List<Hint>(items);
        float gap = Gap;
        float Measure()
        {
            float w = 0;
            foreach (Hint h in list) w += width(h) + (Paired(h) ? PairGap : gap);
            return w - gap;
        }
        if (Measure() > room) gap = TightGap;
        int rb = list.FindIndex(i => i.Key == "RB");
        if (Measure() > room && rb > 0 && list[rb - 1].Key == "LB" && list[rb].Label.Length > 0) list[rb] = list[rb] with { Label = "" };
        while (Measure() > room && list.Count > 1)
        {
            int drop = list.FindIndex(i => i.Key == "View");
            if (drop < 0) drop = list.FindIndex(i => i.Key == "LB");
            if (drop >= 0 && list[drop].Key == "LB" && drop + 1 < list.Count && list[drop + 1].Key == "RB") { list.RemoveAt(drop + 1); list.RemoveAt(drop); continue; }
            list.RemoveAt(drop >= 0 ? drop : list.Count - 1);
        }
        return (list, gap);
    }
}

/// <summary>
/// StatDelta text (design-system §7): before → after with ▲ / ▼ always shown (the glyph carries the meaning, colour is
/// the second cue) and losses never hidden. Formatting of the values is the caller's (the stat's own format).
/// </summary>
public static class StatDeltaText
{
    /// <summary>+1 gain, -1 loss, 0 unchanged. <paramref name="lowerIsBetter"/> flips it (cooldowns).</summary>
    public static int Sign(double before, double after, bool lowerIsBetter = false)
    {
        int s = after > before ? 1 : after < before ? -1 : 0;
        return lowerIsBetter ? -s : s;
    }

    /// <summary>The compact delta, e.g. "+3", "−0.5" (a real minus sign; the arrow glyph is drawn beside it).</summary>
    public static string Delta(double before, double after, Func<double, string> format)
    {
        double d = after - before;
        string body = format(Math.Abs(d));
        return d < 0 ? "−" + body : "+" + body;
    }

    /// <summary>
    /// Order rows for display: losses first (a loss always wins, ui-ux §5.3), then gains, then unchanged; stable otherwise.
    /// </summary>
    public static List<T> LossesFirst<T>(IEnumerable<T> rows, Func<T, int> sign)
    {
        var list = new List<(T Row, int I)>();
        int i = 0;
        foreach (T r in rows) list.Add((r, i++));
        list.Sort((a, b) =>
        {
            int ra = Rank(sign(a.Row)), rb = Rank(sign(b.Row));
            return ra != rb ? ra.CompareTo(rb) : a.I.CompareTo(b.I);
        });
        return list.ConvertAll(x => x.Row);
        static int Rank(int s) => s < 0 ? 0 : s > 0 ? 1 : 2;
    }
}
