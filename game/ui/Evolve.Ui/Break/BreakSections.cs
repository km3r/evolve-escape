using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using Evolve.Ui.Router;

namespace Evolve.Ui.Break;

/// <summary>What break section conditions may read (ADR-0006 §7: a read-only run view). Flags let an add-on condition read more without a core edit.</summary>
public interface IBreakView
{
    bool IsPrepBreak { get; }
    bool ExchangeOpen { get; }
    bool HasOffer(int slot);
    bool Flag(string name);
}

/// <summary>Section IDs the core draws (design-system §10). Strings: an add-on adds its own in data plus one plug-in.</summary>
public static class SectionIds
{
    public const string Picks = "section/picks", Shop = "section/shop", Loadout = "section/loadout", Trade = "section/trade", Ready = "section/ready";
}

/// <summary>The core conditions for break sections.</summary>
public static class BreakConditions
{
    public const string ExchangeBreak = "cond/exchange-break", NotPrepBreak = "cond/not-prep-break", PrepBreak = "cond/prep-break", OfferWaiting = "cond/offer-waiting";

    public static Conditions<IBreakView> Core()
    {
        var c = new Conditions<IBreakView>();
        c.Register(ExchangeBreak, v => v.ExchangeOpen);
        c.Register(NotPrepBreak, v => !v.IsPrepBreak);
        c.Register(PrepBreak, v => v.IsPrepBreak);
        c.Register(OfferWaiting, (v, slot) => slot >= 0 && v.HasOffer(slot));
        return c;
    }
}

/// <summary>
/// One break section (<c>presentation/break-sections.json</c>, design-system §10): tab order, label, glyph, when it is
/// shown, when it is enabled (a disabled tab is dimmed and LB/RB skip it), and its claim on the opening focus (the
/// highest-priority section whose <see cref="OpenFirstWhen"/> holds opens first).
/// </summary>
public sealed record BreakSectionDef(string Id, int Order, string Label, string Glyph, string ShownWhen, string EnabledWhen, string OpenFirstWhen, int OpenFirstPriority);

/// <summary>The break section registry: definitions from data, resolved against conditions per player.</summary>
public sealed class BreakSectionBook
{
    private readonly List<BreakSectionDef> _defs = [];

    public IReadOnlyList<BreakSectionDef> All => _defs;
    public List<string> Errors { get; } = [];
    public List<string> Warnings { get; } = [];
    public Conditions<IBreakView> Conditions { get; private set; } = BreakConditions.Core();

    public BreakSectionDef? Get(string? id) => _defs.FirstOrDefault(d => d.Id == id);

    /// <summary>
    /// Load from every pack. <paramref name="conditions"/>: the registered conditions (an unknown ID is an error);
    /// <paramref name="plugins"/>: the section plug-in IDs (a section with no plug-in is skipped with a warning).
    /// <paramref name="glyphs"/>: checks glyph names when given.
    /// </summary>
    public static BreakSectionBook Load(string contentRoot, Conditions<IBreakView>? conditions = null, Func<string, bool>? plugins = null, GlyphIndex? glyphs = null)
    {
        var book = new BreakSectionBook { Conditions = conditions ?? BreakConditions.Core() };
        var merged = UiData.Merged(contentRoot, "break-sections.json");
        if (merged == null) { book.Errors.Add("presentation/break-sections.json: missing"); return book; }
        if (merged.Value.Json["sections"] is not JsonObject sections) { book.Errors.Add("presentation/break-sections.json: no 'sections' object"); return book; }
        foreach ((string id, JsonNode? node) in sections)
        {
            string where = $"presentation/break-sections.json [{id}]";
            if (!id.StartsWith("section/", StringComparison.Ordinal)) { book.Errors.Add($"{where}: a section ID starts with 'section/'"); continue; }
            if (node is not JsonObject o) { book.Errors.Add($"{where}: must be an object"); continue; }
            foreach ((string key, _) in o)
                if (key is not ("order" or "label" or "glyph" or "shownWhen" or "enabledWhen" or "openFirst" or "notes"))
                    book.Errors.Add($"{where}.{key}: unknown field");
            string label = UiData.Str(o["label"]);
            if (label.Length == 0) book.Errors.Add($"{where}.label: missing");
            string when = "", glyph = UiData.Str(o["glyph"]);
            int prio = 0;
            if (o["openFirst"] is JsonObject of)
            {
                when = UiData.Str(of["when"], Conditions<IBreakView>.Always);
                prio = (int)UiData.Num(of["priority"]);
            }
            var def = new BreakSectionDef(id, (int)UiData.Num(o["order"]), label, glyph,
                UiData.Str(o["shownWhen"], Conditions<IBreakView>.Always), UiData.Str(o["enabledWhen"], Conditions<IBreakView>.Always), when, prio);
            foreach ((string field, string cond) in new[] { ("shownWhen", def.ShownWhen), ("enabledWhen", def.EnabledWhen), ("openFirst.when", def.OpenFirstWhen) })
                if (!book.Conditions.Has(cond)) book.Errors.Add($"{where}.{field}: no condition '{cond}' is registered");
            if (glyphs != null && glyph.Length > 0 && !glyphs.Has(glyph)) book.Errors.Add($"{where}.glyph: no glyph '{glyph}' in glyphs.json");
            if (plugins != null && !plugins(id)) { book.Warnings.Add($"{where}: no section plug-in with this ID in this build; the section is skipped"); continue; }
            book._defs.Add(def);
        }
        book._defs.Sort((a, b) => a.Order != b.Order ? a.Order.CompareTo(b.Order) : string.CompareOrdinal(a.Id, b.Id));
        if (book._defs.Count == 0) book.Errors.Add("presentation/break-sections.json: no sections");
        return book;
    }

    /// <summary>The tabs <paramref name="slot"/> sees, in order.</summary>
    public List<BreakSectionDef> Shown(IBreakView v, int slot) => [.. _defs.Where(d => Conditions.Eval(d.ShownWhen, v, slot))];

    public bool Enabled(BreakSectionDef d, IBreakView v, int slot) => Conditions.Eval(d.EnabledWhen, v, slot);

    /// <summary>The section focus opens on: the highest-priority shown, enabled section whose opening condition holds; else the first enabled one.</summary>
    public string? OpenFirst(IBreakView v, int slot)
    {
        List<BreakSectionDef> shown = Shown(v, slot);
        BreakSectionDef? best = shown.Where(d => d.OpenFirstWhen.Length > 0 && Enabled(d, v, slot) && Conditions.Eval(d.OpenFirstWhen, v, slot))
            .OrderByDescending(d => d.OpenFirstPriority).FirstOrDefault();
        return (best ?? shown.FirstOrDefault(d => Enabled(d, v, slot)) ?? shown.FirstOrDefault())?.Id;
    }

    /// <summary>
    /// LB/RB from <paramref name="current"/>: the next shown, enabled section that way, no wrap (RB always ends on the
    /// last, ui-ux §5.3); stays when there is none. A current section that isn't shown starts from the opening one.
    /// </summary>
    public string? Step(string? current, int dir, IBreakView v, int slot)
    {
        List<BreakSectionDef> shown = Shown(v, slot);
        int at = shown.FindIndex(d => d.Id == current);
        if (at < 0) return OpenFirst(v, slot);
        for (int i = at + Math.Sign(dir); i >= 0 && i < shown.Count; i += Math.Sign(dir))
            if (Enabled(shown[i], v, slot)) return shown[i].Id;
        return current;
    }
}
