using System;
using System.Collections.Generic;
using System.Linq;
using Evolve.Client.Ui.Kit;
using Evolve.Core.Content;
using Evolve.Core.Simulation;
using Evolve.Core.Stats;
using Evolve.Ui;
using Godot;
using static Evolve.Client.Ui.Kit.Kit;

namespace Evolve.Client.Ui;

/// <summary>How much room a <see cref="BuildSheet"/> has: the whole screen (1P), half of it (2P), a quadrant (3–4P) or a narrow column (2P+ results).</summary>
public enum SheetSize { Wide, Half, Quad, Column }

/// <summary>
/// One player's Breakdown, live (mockups.md §5.2, approved 2026-12-22): a character sheet. Weapons, the figure with its
/// implants, strains, stats, serums and items each have a place and a shape; one of them has the focus, whatever feeds it
/// (or it feeds) lights up, and one panel puts it into words. The caller owns the frame, the rectangle and the hint bar:
/// it calls <see cref="Update"/> with the player's buttons, <see cref="Draw"/> with a rectangle, and shows
/// <see cref="Hints"/>. Read-only; one instance per player keeps that player's focus and page.
/// </summary>
public sealed class BuildSheet
{
    private enum Part { Body, Weapons, Stats }

    private string _focus = "";
    private int _page, _pages = 1, _lines, _linePages = 1;
    private SheetSize _size;
    private float _scale;
    private bool _moved;
    private readonly Dictionary<string, Rect2> _spots = new(StringComparer.Ordinal);
    private readonly Dictionary<string, int> _window = new(StringComparer.Ordinal); // block → the window of it that shows
    private readonly HashSet<string> _next = new(StringComparer.Ordinal);           // the "+n" cells drawn last

    /// <summary>A last page the caller draws (results: RUN STATS): its title and its content.</summary>
    public (string Title, Action<CanvasItem, Rect2> Draw)? Extra { get; set; }

    /// <summary>The key of the focused thing ("strain:strain:cryo", "weapon:0"; "" before the first draw).</summary>
    public string Focus => _focus;

    public int Pages => _pages;
    public int PageIndex => _page;

    /// <summary>The sheet opens: first page, first focus.</summary>
    public void Reset()
    {
        _focus = "";
        _page = _lines = 0;
        _moved = false;
        _window.Clear();
        _spots.Clear();
    }

    /// <summary>The player's buttons for this frame: stick / d-pad moves the focus, LB / RB pages, Ⓨ the rest of the detail. True when something changed.</summary>
    public bool Update(MenuEdges e)
    {
        if (e.Pressed(Btn.LB)) return Page(-1);
        if (e.Pressed(Btn.RB)) return Page(+1);
        if (e.Pressed(Btn.Y)) return More();
        return e.StepX != 0 || e.StepY != 0 ? Move(e.StepX, e.StepX != 0 ? 0 : e.StepY) : false;
    }

    /// <summary>The mouse points here (design pixels): the thing under it gets the focus.</summary>
    public void Point(Vector2 at)
    {
        foreach ((string key, Rect2 r) in _spots)
            if (r.HasPoint(at) && key != _focus && !_next.Contains(key)) { (_focus, _lines, _moved) = (key, 0, true); return; }
    }

    /// <summary>The previous or next page (no wrap); the focus goes to the first thing on it.</summary>
    public bool Page(int d)
    {
        int to = Math.Clamp(_page + d, 0, _pages - 1);
        if (to == _page) return false;
        _page = to;
        _focus = "";
        _lines = 0;
        _moved = false;
        return true;
    }

    /// <summary>The next lines of the detail, when there are more than fit.</summary>
    public bool More()
    {
        if (_linePages <= 1) return false;
        _lines = (_lines + 1) % _linePages;
        return true;
    }

    /// <summary>The focus moves to the nearest thing in that direction; onto "+n", the block shows its next ones.</summary>
    public bool Move(int dx, int dy)
    {
        if (!_spots.TryGetValue(_focus, out Rect2 at)) return false;
        Vector2 dir = new(dx, dy), from = at.GetCenter();
        string? best = null;
        float cost = float.MaxValue;
        foreach ((string key, Rect2 r) in _spots)
        {
            if (key == _focus) continue;
            // Past this part's edge in that direction; what overlaps sideways beats what's off to one side.
            float ahead = dx != 0 ? (r.GetCenter().X - from.X) * dx : (r.GetCenter().Y - from.Y) * dy;
            if (ahead < 4) continue;
            float side = dx != 0 ? Gap(at.Position.Y, at.End.Y, r.Position.Y, r.End.Y) : Gap(at.Position.X, at.End.X, r.Position.X, r.End.X);
            float off = dx != 0 ? MathF.Abs(r.GetCenter().Y - from.Y) : MathF.Abs(r.GetCenter().X - from.X);
            float edge = MathF.Max(0, dx != 0 ? (dx > 0 ? r.Position.X - at.End.X : at.Position.X - r.End.X) : dy > 0 ? r.Position.Y - at.End.Y : at.Position.Y - r.End.Y);
            float score = edge + side * 3 + off * 0.5f + ahead * 0.1f;
            if (score < cost) { cost = score; best = key; }
        }
        if (best == null) return false;
        if (_next.Contains(best)) _window[best] = _window.GetValueOrDefault(best) + 1; // the block turns over; Draw picks its first one
        _focus = best;
        _lines = 0;
        _moved = true;
        return true;

        static float Gap(float a0, float a1, float b0, float b1) => MathF.Max(0, MathF.Max(b0 - a1, a0 - b1));
    }

    /// <summary>The hints for the sheet's own buttons, after the caller's "Ⓑ Back".</summary>
    public IEnumerable<(string Key, string Label)> Hints(string back = "Back")
    {
        yield return ("B", back);
        if (_linePages > 1) yield return ("Y", "More");
        if (_pages <= 1) yield break;
        yield return ("LB", "");
        yield return ("RB", "Page");
    }

    // ------------------------------------------------------------------ the build as data: things, and what feeds what

    private sealed record Chip_(string Key, string Name, string Short, int Count, string Strain, string Does, bool Serum, List<int> Weapons)
    {
        public string Label => Count > 1 ? $"{Short} ×{Count}" : Short;
        public string Full => Count > 1 ? $"{Name} ×{Count}" : Name;
        /// <summary>An item's pictogram (a serum shows its strain's mark).</summary>
        public string Picture { get; init; } = G.Item;
    }

    /// <summary>One source of a stat. <c>Key</c>: what it lights ("" = the base, the character, picks). <c>When</c>: it only counts sometimes.</summary>
    private sealed record Source(int Order, string Key, string Name, string Amount, float Size, bool Lowers, string When, SourceFill Fill);

    private sealed record Stat_(string Key, string Name, string Value, List<Source> Sources);
    private sealed record Slot_(string Key, string Word, string Name, string Short, string Strain, string Does);
    private sealed record Strain_(string Key, string Name, string Glyph, int Count, int Of, bool On, List<string> Lines);
    private sealed record Weapon_(string Key, string Name, string Short, CardKind Mode, int Tier, bool Evolved, string? Element, bool Filled, string Does, string From, string FilledBy, string[] Tags, string Stats);

    private readonly record struct Words(string Name, string Title, string From, List<(string Text, bool Strong)> Lines);

    private sealed class Build
    {
        public readonly List<Weapon_> Weapons = [];
        public readonly int WeaponSlots;
        public readonly List<Slot_> Slots = [];
        public readonly List<Strain_> Strains = [];
        public readonly List<Chip_> Chips = [];
        public readonly List<Stat_> Stats = [];
        public string Focus = "";
        private HashSet<string> _linked = [];

        /// <summary>A held weapon's damage per second with your stats, and unaimed when that differs (playtest 2026-12-24: no numbers here).</summary>
        private static string WeaponStats(World w, int p, int i)
        {
            WeaponSlot ws = w.WeaponAt(p, i);
            WeaponPreview pv = w.PreviewWeapon(p, w.Content.WeaponList[ws.Weapon].Id, ws.Tier, i);
            string idle = pv.IdleDps > 0f && pv.IdleDps < pv.Dps * 0.99f ? $" · {pv.IdleDps:0} when you don't aim" : "";
            return $"≈ {pv.Dps:0} DPS with your stats (est.){idle}";
        }

        public Build(World w, int p)
        {
            ContentSet content = w.Content;
            List<string> mutations = [.. w.Mutations(p)], items = [.. w.Items(p)];
            string KeyOf(string id) => content.HasMutation(id) ? content.Mutation(id) is { Kind: MutationKind.Implant, Slot: { } s } ? "slot:" + s : "chip:" + id : "";
            foreach (string slot in w.HasImplants ? Ui.BodySlots : []) // a step without implants has no slots to show (Q-230)
            {
                MutationDef? m = w.ImplantIn(p, slot) is string id ? content.Mutation(id) : null;
                Slots.Add(new("slot:" + slot, Ui.SlotWord(slot), m?.Display ?? "", m != null ? ShortName(m.Display) : "", m?.Strain ?? "", m?.Description ?? ""));
            }
            WeaponSlots = Math.Max(w.WeaponCount(p), w.WeaponSlotCount(p));
            for (int i = 0; i < w.WeaponCount(p); i++)
            {
                WeaponSlot ws = w.WeaponAt(p, i);
                WeaponDef d = content.WeaponList[ws.Weapon];
                string[] tags = w.EffectiveTags(p, ws.Weapon);
                ElementDef? el = w.WeaponElement(p, ws.Weapon);
                string? by = w.FillSourceOf(p, ws.Weapon);
                string from = el == null ? "" : by == null ? $"Its own {el.Display}" : $"{el.Display} from {(content.HasMutation(by) ? content.Mutation(by).Display : w.Character(p)?.Display ?? "your character")}";
                CardKind mode = Ui.ModeIcon(tags) switch { G.Aimed => CardKind.Aimed, G.Hybrid => CardKind.Hybrid, _ => CardKind.Auto };
                Weapons.Add(new($"weapon:{i}", d.Display, d.ShortDisplay, mode, ws.Tier, Ui.IsEvolved(d.Tags), el?.Tag, by != null, d.Description, from, by != null ? KeyOf(by) : "", tags, WeaponStats(w, p, i)));
            }
            foreach (IGrouping<string, string> g in mutations.Where(id => content.Mutation(id).Kind == MutationKind.Serum).GroupBy(x => x))
            {
                MutationDef m = content.Mutation(g.Key);
                Chips.Add(new("chip:" + m.Id, m.Display, ShortName(m.Display), g.Count(), m.Strain, m.Description, true, []));
            }
            foreach (IGrouping<string, string> g in items.GroupBy(x => x))
            {
                ItemDef d = content.Item(g.Key);
                List<TagFilterDef> filters = [.. d.Modifiers.Select(m => m.Filter).Concat(d.CountModifiers.Select(m => m.Filter)).OfType<TagFilterDef>()];
                List<int> on = [.. Enumerable.Range(0, Weapons.Count).Where(i => filters.Any(f => TagFilter.Matches(f, Weapons[i].Tags, out _)))];
                Chips.Add(new("chip:" + d.Id, d.Display, ShortName(d.Display), g.Count(), "", d.Description, false, on) { Picture = Ui.PictureOf(d) });
            }
            // Two chips with one short name ("Chip", "Chip") use their whole names instead.
            foreach (IGrouping<string, Chip_> g in Chips.GroupBy(x => x.Short).Where(g => g.Count() > 1).ToList())
                foreach (Chip_ x in g.ToList()) Chips[Chips.IndexOf(x)] = x with { Short = x.Name };
            IReadOnlyCollection<string> on_ = w.ActiveSetBonuses(p);
            foreach (StrainDef s in content.StrainList)
            {
                int count = w.StrainCount(p, s.Tag);
                if (count == 0) continue;
                var lines = new List<string>();
                foreach (SetBonusDef set in s.Sets.OrderBy(x => x.Count))
                {
                    if (count >= set.Count) { lines.Add(set.Description); continue; }
                    lines.Add($"Next ({set.Count}): {set.Description}");
                    break;
                }
                int of = s.Sets.Length > 0 ? s.Sets.Max(x => x.Count) : count;
                Strains.Add(new("strain:" + s.Tag, s.Display, GlyphOf(content, s.Tag), Math.Min(count, of), of, on_.Any(k => k.StartsWith(s.Id + "#", StringComparison.Ordinal)), lines));
            }
            foreach (StatDef st in content.Stats.All.OrderBy(x => x.Order)) AddStat(w, p, st, KeyOf);
        }

        /// <summary>A stat that changed: its value with no weapon in hand, and everything that feeds it (data order: base, character, picks, serums, implants, sets, items, the rest).</summary>
        private void AddStat(World w, int p, StatDef st, Func<string, string> keyOf)
        {
            ContentSet content = w.Content;
            IReadOnlyList<StatSource> raw = w.StatSources(p, st.Id);
            StatValue bare = w.PlayerStatBare(p, st);
            var held = Enumerable.Range(0, w.WeaponCount(p)).SelectMany(i => content.WeaponList[w.WeaponAt(p, i).Weapon].WhileHeld.Where(m => m.Stat == st.Id).Select(m => (Index: i, Mod: m))).ToList();
            if (raw.Count == 0 && held.Count == 0 && MathF.Abs(bare.Value - st.Default) < 0.0005f) return;
            var list = new List<Source>();
            float unit = MathF.Abs(st.Default) > 0.0005f ? MathF.Abs(st.Default) : 1f;
            void Add(int order, string key, string name, ModifierDef m, int count, SourceFill fill)
            {
                string when = Qualifier(content, m);
                float v = m.Value * count, size = m.Op is ModifierOp.Flat or ModifierOp.Set ? MathF.Abs(v) : MathF.Abs(v) * unit;
                list.Add(new(order, key, name, ModText(st, m, count), size, v < 0 && m.Op != ModifierOp.Set, when, when.Length > 0 ? SourceFill.Dashed : fill));
            }
            if (MathF.Abs(st.Default) > 0.0005f) list.Add(new(0, "", "Base", BreakSections.Format(st, st.Default), MathF.Abs(st.Default), false, "", SourceFill.Outline));
            // Stat picks of one kind add up to one piece.
            foreach (IGrouping<ModifierOp, StatSource> g in raw.Where(s => s.Kind == StatSourceKind.StatPick && s.Modifier.Op is ModifierOp.Flat or ModifierOp.Increased).GroupBy(s => s.Modifier.Op))
                Add(2, "", g.Count() > 1 ? $"{g.Count()} picks" : "Pick", g.First().Modifier with { Value = g.Sum(s => s.Modifier.Value * s.Count) }, 1, SourceFill.Solid);
            foreach (StatSource s in raw)
            {
                string name = s.Count > 1 ? $"{s.Display} ×{s.Count}" : s.Display;
                switch (s.Kind)
                {
                    case StatSourceKind.Character: Add(1, "", CharacterName(s.Display), s.Modifier, s.Count, SourceFill.Outline); break;
                    case StatSourceKind.StatPick: if (s.Modifier.Op is not (ModifierOp.Flat or ModifierOp.Increased)) Add(2, "", "Pick", s.Modifier, s.Count, SourceFill.Solid); break;
                    case StatSourceKind.Mutation: Add(keyOf(s.Id).StartsWith("slot:", StringComparison.Ordinal) ? 4 : 3, keyOf(s.Id), name, s.Modifier, s.Count, SourceFill.Striped); break;
                    case StatSourceKind.SetBonus:
                        string[] set = s.Id.Split('#');
                        StrainDef? strain = content.StrainList.FirstOrDefault(x => x.Id == set[0]);
                        Add(5, strain != null ? "strain:" + strain.Tag : "", $"{strain?.Display ?? s.Display} {set[^1]}-set", s.Modifier, s.Count, SourceFill.Striped);
                        break;
                    default: Add(6, "chip:" + s.Id, name, s.Modifier, s.Count, SourceFill.Striped); break;
                }
            }
            foreach ((int i, ModifierDef m) in held) Add(7, $"weapon:{i}", Weapons[i].Short, m, 1, SourceFill.Striped);
            // What no list names (bonuses that count things, effect stacks), so the pieces add up to the value.
            var plain = raw.Where(z => z.Modifier.Filter == null && z.Modifier.When == null).SelectMany(z => Enumerable.Repeat(z.Modifier, z.Count)).Concat(held.Where(h => h.Mod.Filter == null && h.Mod.When == null).Select(h => h.Mod)).ToList();
            float other = bare.Value - StatEvaluator.Evaluate(st, plain, Array.Empty<string>()).Value;
            if (MathF.Abs(other) >= 0.0005f && !bare.WasSet)
                list.Add(new(8, "", "Other", (other > 0 ? "+" : "−") + BreakSections.Format(st, MathF.Abs(other)), MathF.Abs(other), other < 0, "", SourceFill.Striped));
            Stats.Add(new("stat:" + st.Id, st.Display, BreakSections.FormatBonus(st, bare.Value), [.. list.OrderBy(x => x.When.Length > 0).ThenBy(x => x.Order)]));
        }

        public bool Has(string key) => Weapons.Any(x => x.Key == key) || Slots.Any(x => x.Key == key) || Strains.Any(x => x.Key == key) || Chips.Any(x => x.Key == key) || Stats.Any(x => x.Key == key);

        /// <summary>
        /// The first focus (§5.2): the strain one short of its next set (most pieces first), any strain, the first implant, the
        /// first weapon. On a page of its own (<paramref name="on"/>): the first of these it holds, then its first thing.
        /// </summary>
        public string First(Part? on)
        {
            if (on is null or Part.Body)
            {
                if (Strains.Where(s => s.Count < s.Of && s.Lines.Count > 0).OrderByDescending(s => s.Count).FirstOrDefault(s => NextIsOneAway(s)) is { } near) return near.Key;
                if (Strains.Count > 0) return Strains[0].Key;
                if (Slots.FirstOrDefault(s => s.Name.Length > 0) is { } worn) return worn.Key;
                if (on == Part.Body) return Slots.Count > 0 ? Slots[0].Key : "";
            }
            if (on is null or Part.Weapons && Weapons.Count > 0) return Weapons.Count > 0 ? Weapons[0].Key : Slots.Count > 0 ? Slots[0].Key : "";
            return on == Part.Weapons ? Chips.FirstOrDefault()?.Key ?? "" : Stats.FirstOrDefault()?.Key ?? "";
        }

        private static bool NextIsOneAway(Strain_ s) => s.Lines[^1].StartsWith($"Next ({s.Count + 1})", StringComparison.Ordinal);

        public void Aim(string focus)
        {
            Focus = focus;
            _linked = Links(focus);
        }

        private HashSet<string> Links(string key)
        {
            var to = new HashSet<string>(StringComparer.Ordinal);
            void Filled(string k) { foreach (Weapon_ x in Weapons) if (x.FilledBy == k) to.Add(x.Key); }
            void Feeds(string k) { foreach (Stat_ s in Stats) if (s.Sources.Any(x => x.Key == k)) to.Add(s.Key); }
            if (key.StartsWith("strain:", StringComparison.Ordinal))
            {
                string tag = key["strain:".Length..];
                foreach (Slot_ s in Slots) if (s.Strain == tag) { to.Add(s.Key); Filled(s.Key); }
                foreach (Chip_ s in Chips) if (s.Strain == tag) { to.Add(s.Key); Filled(s.Key); }
                Feeds(key);
            }
            else if (Stats.FirstOrDefault(s => s.Key == key) is { } stat)
            {
                foreach (Source s in stat.Sources) if (s.Key.Length > 0) to.Add(s.Key);
            }
            else if (Slots.FirstOrDefault(s => s.Key == key) is { Name.Length: > 0 } slot)
            {
                to.Add("strain:" + slot.Strain);
                Feeds(key);
                Filled(key);
            }
            else if (Chips.FirstOrDefault(s => s.Key == key) is { } chip)
            {
                if (chip.Strain.Length > 0) to.Add("strain:" + chip.Strain);
                Feeds(key);
                Filled(key);
                foreach (int i in chip.Weapons) to.Add(Weapons[i].Key);
            }
            else if (Weapons.FirstOrDefault(s => s.Key == key) is { } weapon)
            {
                if (weapon.FilledBy.Length > 0) to.Add(weapon.FilledBy);
                foreach (Chip_ s in Chips) if (s.Weapons.Any(i => Weapons[i].Key == key)) to.Add(s.Key);
                Feeds(key);
            }
            return to;
        }

        public LinkState State(string key) => key == Focus ? LinkState.Focus : _linked.Contains(key) ? LinkState.Linked : _linked.Count > 0 ? LinkState.Dim : LinkState.None;

        public bool Lit(string key) => State(key) is LinkState.Focus or LinkState.Linked;

        /// <summary>Whether something linked is on <paramref name="page"/> (that page's dot gets a tick).</summary>
        public bool LinksTo(Part page) => _linked.Any(k => PartOf(k) == page);

        public List<SourcePiece> Pieces(Stat_ s)
        {
            bool part = State(s.Key) == LinkState.Linked;
            return [.. s.Sources.Select(x => new SourcePiece(x.Size, x.Fill, !part || x.Key == Focus))];
        }

        public Words Say()
        {
            static List<(string, bool)> One(string a, string b = "") => [.. new[] { (a, true), (b, false) }.Where(l => l.Item1.Length > 0)];
            if (Strains.FirstOrDefault(s => s.Key == Focus) is { } st)
            {
                string star = st.On ? "★ " : "", tag = Focus["strain:".Length..];
                string from = string.Join(" · ", Slots.Where(i => i.Strain == tag).Select(i => i.Name).Concat(Chips.Where(i => i.Strain == tag).Select(i => i.Full)));
                return new($"{star}{st.Name} · {st.Count} of {st.Of}", $"{star}{st.Name} {st.Count} of {st.Of}", "From " + from, [.. st.Lines.Select(l => (l, !l.StartsWith("Next (", StringComparison.Ordinal)))]);
            }
            if (Stats.FirstOrDefault(s => s.Key == Focus) is { } s)
            {
                string some = string.Join(" · ", s.Sources.Where(x => x.When.Length > 0).Select(x => $"{x.Name} {x.Amount} {x.When}"));
                return new($"{s.Name} {s.Value}", $"{s.Name} {s.Value}", "",
                    One(string.Join(" · ", s.Sources.Where(x => x.When.Length == 0).Select(x => $"{x.Name} {(x.Lowers ? "▼ " : "")}{x.Amount}")), some.Length > 0 ? "Sometimes: " + some : ""));
            }
            if (Slots.FirstOrDefault(x => x.Key == Focus) is { } slot)
                return slot.Name.Length == 0 ? new($"{slot.Word} · empty", $"{slot.Word} empty", "", One($"The next {slot.Word.ToLowerInvariant()} implant goes here without replacing one."))
                    : new($"{slot.Name} · {slot.Word}", slot.Name, StrainName(slot.Strain) + " strain", One(slot.Does));
            if (Chips.FirstOrDefault(x => x.Key == Focus) is { } chip) return new(chip.Full, chip.Full, chip.Serum ? StrainName(chip.Strain) + " strain" : "Item", One(chip.Does));
            if (Weapons.FirstOrDefault(x => x.Key == Focus) is { } wp)
            {
                string tier = wp.Evolved ? wp.Tier > 1 ? $"E{wp.Tier}" : "Evolved" : $"T{wp.Tier}";
                return new($"{wp.Name} · {tier} · {wp.Mode}", $"{wp.Name} {tier}", wp.From, One(wp.Stats, wp.Does));
            }
            return new("", "", "", []);
        }

        private string StrainName(string tag) => Strains.FirstOrDefault(s => s.Key == "strain:" + tag)?.Name ?? "";
    }

    private static Part PartOf(string key) => key.StartsWith("stat:", StringComparison.Ordinal) ? Part.Stats
        : key.StartsWith("weapon:", StringComparison.Ordinal) || key.StartsWith("chip:", StringComparison.Ordinal) ? Part.Weapons : Part.Body;

    private static string GlyphOf(ContentSet content, string strainTag) => strainTag.Length > 0 && content.StrainForTag(strainTag)?.Glyph is string g && Theme.Glyphs.Has(g) ? g : G.None;

    /// <summary>"Coolant Serum" → "Coolant", "Spring Tendons" → "Tendons", "Cryo-Lattice" → "Lattice"; a short name stays whole.</summary>
    internal static string ShortName(string name)
    {
        const string mk2 = " Mk II";
        if (name.EndsWith(mk2, StringComparison.Ordinal)) return ShortName(name[..^mk2.Length]) + " II";
        string[] parts = name.Split(' ', '-');
        if (parts.Length < 2 || name.Length <= 9) return name;
        return parts[^1] == "Serum" ? parts[^2] : parts[^1];
    }

    /// <summary>"Subject 01 "Baseline"" → "Baseline": the name that fits a title.</summary>
    internal static string CharacterName(string display) => display.Contains('"') ? display.Split('"')[1] : display;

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

    /// <summary>"(Shock weapons)", "(while aiming)", "(above 50% HP)": to what and when a modifier applies; "" = always.</summary>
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
            if (wc.HandsOff == true) parts.Add("while not aiming");
            if (wc.HpAbove is float ha) parts.Add($"above {ha * 100:0}% HP");
            if (wc.HpAtOrBelow is float hb) parts.Add($"at or below {hb * 100:0}% HP");
            if (wc.FirstHit is bool fh) parts.Add(fh ? "first hit on each enemy" : "after the first hit");
            if (wc.EveryNthHit is int nth) parts.Add($"every {nth}th hit of a weapon"); // 4 and up in the data
            if (wc.TargetStatus is string onStatus) parts.Add($"on enemies with {content.Statuses[content.StatusIndex(onStatus)].Display}");
            if (wc.TriggerAimed is bool ta) parts.Add(ta ? "hand-aimed triggers" : "other triggers");
        }
        return parts.Count > 0 ? $"({string.Join(", ", parts)})" : "";
    }

    // ------------------------------------------------------------------ drawing

    private static bool Big => Ui.TextScale > 1.2f;
    private static float ChipRowH => Line(TMin) + 4;

    /// <summary>
    /// Draw player <paramref name="p"/>'s sheet as a modal in <paramref name="r"/>. <paramref name="title"/>: what the 1P and 2P
    /// title starts with ("MY BUILD", "BUILD"); a quadrant names its page and the focused thing instead.
    /// </summary>
    public void Draw(CanvasItem c, Rect2 r, World w, int p, SheetSize size, string title = "MY BUILD")
    {
        if (size != _size || Ui.TextScale != _scale) { _size = size; _scale = Ui.TextScale; _page = 0; }
        int own = size is SheetSize.Quad or SheetSize.Column ? 3 : size == SheetSize.Half && Big ? 2 : 1;
        _pages = own + (Extra != null ? 1 : 0);
        _page = Math.Clamp(_page, 0, _pages - 1);
        _linePages = 1;
        Ui.Box(c, r, Ui.ModalBg with { A = 1f }, null, 0, RLg); // opaque: nothing shows through the sheet
        if (Extra is { } extra && _page == own)
        {
            _spots.Clear();
            extra.Draw(c, Modal(c, r, extra.Title, _page, _pages, false));
            return;
        }
        var b = new Build(w, p);
        Part? on = size is SheetSize.Quad or SheetSize.Column ? (Part)_page : size == SheetSize.Half && Big && _page == 1 ? Part.Stats : null;
        string? next = _next.Contains(_focus) ? _focus : null; // the focus went onto "+n": the block's new window gives it
        if (next == null && (!b.Has(_focus) || on is Part want && PartOf(_focus) != want)) _focus = b.First(on);
        if (next != null) _focus = FirstShown(b, next);
        else if (!_moved) ShowFocus(b);
        b.Aim(_focus);
        _spots.Clear();
        _next.Clear();
        switch (size)
        {
            case SheetSize.Wide: DrawWide(c, r, w, p, b, title); break;
            case SheetSize.Half: DrawHalf(c, r, w, p, b, title, on == Part.Stats); break;
            default: DrawQuad(c, r, b, (Part)_page, size == SheetSize.Column); break;
        }
    }

    // A block with more than fits shows a window of it that ends in "+n"; stepping onto "+n" turns to the next window.
    private readonly Dictionary<string, int> _fit = new(StringComparer.Ordinal);

    private (int From, int Count, bool More) Window(string block, int total, int cells)
    {
        _fit[block] = cells;
        if (total <= cells) { _window.Remove(block); return (0, total, false); }
        int per = Math.Max(1, cells - 1), windows = (total + per - 1) / per, at = _window.GetValueOrDefault(block) % windows;
        return (at * per, Math.Min(per, total - at * per), true);
    }

    private static List<string> KeysOf(Build b, string block) => block switch
    {
        "+stat" => [.. b.Stats.Select(x => x.Key)],
        "+strain" => [.. b.Strains.Select(x => x.Key)],
        _ => [.. b.Chips.Select(x => x.Key)],
    };

    private string FirstShown(Build b, string block)
    {
        List<string> keys = KeysOf(b, block);
        if (keys.Count == 0) return b.First(null);
        if (block == "+chip") return keys[Math.Clamp(ChipWindow(keys.Count), 0, keys.Count - 1)];
        int per = Math.Max(1, _fit.GetValueOrDefault(block, 2) - 1), windows = (keys.Count + per - 1) / per;
        return keys[_window.GetValueOrDefault(block) % windows * per];
    }

    /// <summary>A focus the player didn't step to (the first one, a build that changed) is brought into its block's window.</summary>
    private void ShowFocus(Build b)
    {
        foreach (string block in new[] { "+stat", "+strain" })
        {
            int i = KeysOf(b, block).IndexOf(_focus);
            if (i >= 0) _window[block] = i / Math.Max(1, _fit.GetValueOrDefault(block, 99) - 1);
        }
    }

    private void Spot(string key, Rect2 r) => _spots[key] = r;

    private void DrawWide(CanvasItem c, Rect2 r, World w, int p, Build b, string title)
    {
        Rect2 a = Modal(c, r, Heading(r.Size.X - 2 * S4 - 60, title, w, p), _page, _pages, false);
        float x = a.Position.X, wid = a.Size.X, y = a.Position.Y + S1, gap = 10;
        var detail = new Rect2(x, a.End.Y - DetailPanelH, wid, DetailPanelH);
        Detail(c, detail, b);
        var chips = new Rect2(x, detail.Position.Y - gap - ChipRowH, wid, ChipRowH);
        Chips(c, chips, b);
        const float weaponsW = 216, statsW = 364;
        float medal = Big ? 64 : 72;
        float strainsY = chips.Position.Y - gap - S1 - medal, h = strainsY - S2 - S1 - y;
        int cells = Math.Max(4, b.WeaponSlots);
        Weapons(c, [.. Enumerable.Range(0, cells).Select(i => new Rect2(x, y + i * (h + S2) / cells, weaponsW, (h + S2) / cells - S2))], b, false);
        var stats = new Rect2(a.End.X - statsW, y, statsW, strainsY + medal - y);
        if (b.Stats.Count > 0) Stats(c, stats, b, 2, S2, false);
        else Nothing(c, new Rect2(stats.Position, new Vector2(stats.Size.X, 64)));
        // The middle: the figure on its scan stand, a card on each side at the height of its body part.
        var mid = new Rect2(x + weaponsW + S4, y, stats.Position.X - S4 - x - weaponsW - S4, h);
        Stand(c, mid);
        float fh = h - S3 * 2, fw = fh * 0.55f, cw = 164, ch = MathF.Max(68, IconCard + Line(TMin) + S3);
        bool beside = Big || (TorsoAt.Y - HeadAt.Y) * fh < ch + S2; // larger text: the ring goes beside the name, or HEAD and TORSO run into each other
        if (beside) ch = Line(TMin) + S2;
        var fig = new Rect2(mid.Position.X + (mid.Size.X - fw) / 2, mid.Position.Y + S3, fw, fh);
        Body(c, fig, i =>
        {
            float cy = Math.Clamp(fig.Position.Y + At(i).Y * fh, mid.Position.Y + S2 + ch / 2, mid.End.Y - S2 - ch / 2);
            return new Rect2(OnRight(i) ? mid.End.X - S2 - cw : mid.Position.X + S2, cy - ch / 2, cw, ch);
        }, b, beside);
        Strains(c, new Rect2(x, strainsY, stats.Position.X - S4 - x, medal), b, medal, Math.Clamp(b.Strains.Count, 4, 8), 1);
    }

    private static string Heading(float room, string title, World w, int p)
    {
        string full = w.Character(p)?.Display ?? $"P{p + 1}", tail = $" · Lv {w.Level(p)}";
        return Ui.First(room, TLabel, Ui.Bold, $"{title} · {full}{tail}", $"{title} · {CharacterName(full)}{tail}", title + tail);
    }

    /// <summary>2P: the three pages stacked over one detail. At 130% the stats get their own page.</summary>
    private void DrawHalf(CanvasItem c, Rect2 r, World w, int p, Build b, string title, bool stats)
    {
        Rect2 a = Modal(c, r, $"{title} · Lv {w.Level(p)}", _page, _pages, false);
        if (Big && (stats ? b.LinksTo(Part.Body) || b.LinksTo(Part.Weapons) : b.LinksTo(Part.Stats))) PageTick(c, r, stats ? 0 : 1);
        float head = Line(TLabel), dy = a.End.Y - 2 * Line(TMin) - head, y = a.Position.Y + S1, end = dy - S2 - S3;
        c.DrawLine(new Vector2(a.Position.X, dy - S2), new Vector2(a.End.X, dy - S2), Ui.Rule, 1);
        Words d = b.Say();
        Ui.Text(c, new Vector2(a.Position.X, dy), Ui.First(a.Size.X, TLabel, Ui.Bold, d.Name, d.Title), TLabel, Ui.Txt, Ui.Bold, a.Size.X);
        DetailLines(c, new Rect2(a.Position.X, dy + head, a.Size.X, 2 * Line(TMin)), QuadLines(b, d), TMin, 2);
        if (Big && stats) { PartDraw(c, new Rect2(a.Position.X, y, a.Size.X, end - y), b, Part.Stats); return; }
        float statsH = Big ? -S4 : b.Stats.Count > 3 ? 2 * StatTileMin(true) + S2 : StatTileMin(false) + S2;
        float weapons = 2 * 50 + S2 + (b.Chips.Count > 0 ? ChipRowH + S2 : 0), body = end - y - 2 * S4 - statsH - weapons;
        PartDraw(c, new Rect2(a.Position.X, y, a.Size.X, body), b, Part.Body);
        PartDraw(c, new Rect2(a.Position.X, y + body + S4, a.Size.X, weapons), b, Part.Weapons);
        if (!Big) PartDraw(c, new Rect2(a.Position.X, end - statsH, a.Size.X, statsH), b, Part.Stats);
    }

    /// <summary>
    /// 3–4P: one page of three. The title names the page and the focused thing, so the detail starts with what it does. In a
    /// <paramref name="column"/> the title has room for the page only, and the detail gets the name and more lines.
    /// </summary>
    private void DrawQuad(CanvasItem c, Rect2 r, Build b, Part page, bool column)
    {
        Words d = b.Say();
        string name = page.ToString().ToUpperInvariant();
        Rect2 a = Modal(c, r, d.Title.Length > 0 && !column ? Ui.First(r.Size.X - 2 * S4 - _pages * 16 - S2, TLabel, Ui.Bold, $"{name} · {d.Title}", d.Title, name) : name, _page, _pages, false);
        for (int i = 0; i < 3; i++)
            if (i != (int)page && b.LinksTo((Part)i)) PageTick(c, r, i);
        if (page == Part.Stats && b.Stats.Count == 0) { Nothing(c, new Rect2(a.Position, new Vector2(a.Size.X, a.Size.Y - S1))); return; }
        const float parts = 140;
        int fit = column ? 4 : a.Size.Y - parts - S3 >= 2 * Line(TMin) ? 2 : 1;
        float dy = a.End.Y - fit * Line(TMin);
        List<(string, bool)> lines = QuadLines(b, d);
        if (column && d.Title.Length > 0) lines = [(d.Title, true), .. lines];
        c.DrawLine(new Vector2(a.Position.X, dy - S1), new Vector2(a.End.X, dy - S1), Ui.Rule, 1);
        DetailLines(c, new Rect2(a.Position.X, dy, a.Size.X, fit * Line(TMin)), lines, TMin, fit);
        PartDraw(c, new Rect2(a.Position, new Vector2(a.Size.X, dy - S1 - S1 - a.Position.Y)), b, page);
    }

    /// <summary>The detail without a "From" column: a weapon's element gets its own line.</summary>
    private static List<(string, bool)> QuadLines(Build b, Words d) =>
        b.Focus.StartsWith("weapon:", StringComparison.Ordinal) && d.From.Length > 0 && !(d.Lines.Count == 1 && d.Lines[0].Text == d.From + ".") ? [.. d.Lines, (d.From + ".", false)] : d.Lines;

    /// <summary>The detail's lines, wrapped; when there are more than <paramref name="fit"/>, Ⓨ shows the next ones.</summary>
    private void DetailLines(CanvasItem c, Rect2 r, List<(string Text, bool Strong)> say, int size, int fit)
    {
        var lines = new List<(string Text, bool Strong)>();
        foreach ((string text, bool strong) in say)
        {
            Ui.Block one = Ui.Layout(text, size, r.Size.X, Line(size) + 1, null, 1); // one line where stepping down allows it
            if (one.Fits) lines.Add((text, strong));
            else foreach (string l in Ui.Wrap(text, size, r.Size.X)) lines.Add((l, strong));
        }
        _linePages = Math.Max(1, (lines.Count + fit - 1) / fit);
        _lines = Math.Min(_lines, _linePages - 1);
        for (int i = 0; i < fit && _lines * fit + i < lines.Count; i++)
        {
            (string text, bool strong) = lines[_lines * fit + i];
            Ui.Text(c, new Vector2(r.Position.X, r.Position.Y + i * Line(size)), text, size, strong ? Ui.Txt : Ui.Txt2, null, r.Size.X);
        }
    }

    /// <summary>1P: the one place with sentences: the focused thing's mark, its name, where it comes from, two lines on what it does.</summary>
    private void Detail(CanvasItem c, Rect2 r, Build b)
    {
        Words d = b.Say();
        const float g = 48;
        Ui.Box(c, r, Ui.Surface0, Ui.LineFrame, Hair, RMd);
        Mark(c, b, new Vector2(r.Position.X + S4, r.Position.Y + (r.Size.Y - g) / 2), g);
        float x = r.Position.X + S4 + g + S4, w = r.End.X - S4 - x, y = r.Position.Y + S1 + 2;
        float nw = Ui.Text(c, new Vector2(x, y), d.Name, TLabel, Ui.Txt, Ui.Bold, w), room = w - nw - S5;
        // "From a · b · c": as many as fit, then "+n" (all of them are lit on the sheet anyway).
        string[] from = d.From.Split(" · ");
        for (int keep = from.Length; keep > 0; keep--)
        {
            string s = string.Join(" · ", from.Take(keep)) + (keep < from.Length ? $" +{from.Length - keep}" : "");
            if (s.Length == 0 || !Ui.FitsAt(s, TMin, room)) continue;
            Ui.Text(c, new Vector2(x + nw + S5, y + (Line(TLabel) - Line(TMin)) / 2), s, TMin, Ui.Txt2, null, room, HorizontalAlignment.Right);
            break;
        }
        DetailLines(c, new Rect2(x, y + Line(TLabel), w, 2 * Line(TBody)), d.Lines, TBody, 2);
    }

    private static void Mark(CanvasItem c, Build b, Vector2 at, float s)
    {
        if (b.Strains.FirstOrDefault(x => x.Key == b.Focus) is { } st) StrainRing(c, at, s, st.Glyph, Ui.Txt);
        else if (b.Slots.FirstOrDefault(x => x.Key == b.Focus) is { } slot) Ui.BodySlot(c, at + new Vector2((s - Ui.BodySlotWidth(s)) / 2, 0), s, slot.Key["slot:".Length..]);
        else if (b.Weapons.FirstOrDefault(x => x.Key == b.Focus) is { } wp) Ui.Draw(c, wp.Mode switch { CardKind.Aimed => G.Aimed, CardKind.Hybrid => G.Hybrid, _ => G.Auto }, at, s, Ui.Txt);
        else if (b.Chips.FirstOrDefault(x => x.Key == b.Focus) is { } chip) { if (chip.Serum) StrainRing(c, at, s, StrainGlyph(chip.Strain), Ui.Txt); else Ui.Draw(c, chip.Picture, at, s, Ui.Txt); }
        else if (b.Focus.Length > 0) Ui.Draw(c, G.Stat, at, s, Ui.Txt);
    }

    private static string StrainGlyph(string tag) => Ui.Content is ContentSet content ? GlyphOf(content, tag) : G.None;

    private static void Nothing(CanvasItem c, Rect2 r)
    {
        DashedFrame(c, r, Ui.LineIdle);
        Ui.TextMid(c, r.Position, r.Size.Y, "Everything is at base.", TBody, Ui.Txt2, Ui.Bold, r.Size.X, HorizontalAlignment.Center);
    }

    private static void DashedFrame(CanvasItem c, Rect2 r, Color col)
    {
        Vector2 a = r.Position, b = new(r.End.X, r.Position.Y), d = new(r.Position.X, r.End.Y), e = r.End;
        foreach ((Vector2 from, Vector2 to) in new[] { (a, b), (b, e), (e, d), (d, a) }) c.DrawDashedLine(from, to, col, 1.5f, 6f);
    }

    private void Weapons(CanvasItem c, Rect2[] cells, Build b, bool oneRow)
    {
        for (int i = 0; i < cells.Length; i++)
        {
            if (i >= b.Weapons.Count) { DashedFrame(c, cells[i], Ui.LineIdle); continue; }
            Weapon_ w = b.Weapons[i];
            Tile(c, cells[i], b.State(w.Key), w.Short, w.Mode, w.Tier, w.Evolved, w.Element, w.Filled, oneRow);
            Spot(w.Key, cells[i]);
        }
    }

    // Body slots in registry order: head, arms, torso, legs. Head and torso have their cards on the right.
    private static bool OnRight(int slot) => slot % 2 == 0;
    private static Vector2 At(int slot) => slot switch { 0 => HeadAt, 1 => ArmAt, 2 => TorsoAt, _ => LegAt };

    private void Body(CanvasItem c, Rect2 fig, Func<int, Rect2> card, Build b, bool beside, bool lines = true)
    {
        BodyPart Of(int i) => i < b.Slots.Count ? new(b.Slots[i].Name.Length > 0, b.State(b.Slots[i].Key)) : default;
        BodyFigure(c, fig, Of(0), Of(1), Of(2), Of(3));
        int n = Math.Min(4, b.Slots.Count);
        if (lines) foreach (int i in Enumerable.Range(0, n).OrderBy(i => b.Lit(b.Slots[i].Key) ? 1 : 0)) // lit lines last, so a dim one never crosses them
        {
            Rect2 r = card(i);
            SlotLine(c, new Vector2(OnRight(i) ? r.Position.X : r.End.X, r.Position.Y + r.Size.Y / 2), fig.Position + fig.Size * At(i), b.State(b.Slots[i].Key));
        }
        for (int i = 0; i < n; i++)
        {
            Slot_ s = b.Slots[i];
            Rect2 r = card(i);
            string name = s.Name.Length == 0 ? "" : !beside && Ui.FitsAt(s.Name, TMin, r.Size.X - 2 * S1, Ui.Bold) ? s.Name : s.Short;
            SlotCard(c, r, name, StrainGlyph(s.Strain), b.State(s.Key), beside);
            Spot(s.Key, r);
        }
    }

    private void Strains(CanvasItem c, Rect2 area, Build b, float d, int cols, int rows)
    {
        (int from, int show, bool more) = Window("+strain", b.Strains.Count, cols * rows);
        float cw = area.Size.X / cols, ch = area.Size.Y / rows;
        Rect2 Cell(int i) => new(area.Position + new Vector2(i % cols * cw, i / cols * ch), new Vector2(cw, ch));
        for (int i = 0; i < show; i++)
        {
            Strain_ s = b.Strains[from + i];
            Vector2 m = Cell(i).GetCenter();
            Medallion(c, m, d, s.Glyph, s.Count, s.Of, s.On, b.State(s.Key));
            Spot(s.Key, new Rect2(m - new Vector2(d, d) / 2, new Vector2(d, d)));
        }
        if (more) MoreCell(c, Cell(show), "+strain", b.Strains.Count - show, b.Strains.Where((_, i) => i < from || i >= from + show).Any(s => b.Lit(s.Key)));
    }

    private void Stats(CanvasItem c, Rect2 area, Build b, int cols, float gap, bool wide)
    {
        int fit = Math.Max(1, (int)((area.Size.Y + gap + 0.5f) / (StatTileMin(wide) + gap))), need = (b.Stats.Count + cols - 1) / cols;
        // A short list keeps the full grid's tile size.
        int rows = Math.Min(fit, Math.Max(need, cols == 2 ? 4 : wide ? 2 : 1));
        (int from, int show, bool more) = Window("+stat", b.Stats.Count, rows * cols);
        float h = (area.Size.Y - gap * (rows - 1)) / rows, w = (area.Size.X - gap * (cols - 1)) / cols;
        if (cols > 2) h = MathF.Min(h, StatTileMin(wide) + 22);
        Rect2 Cell(int i) => new(area.Position + new Vector2(i % cols * (w + gap), i / cols * (h + gap)), new Vector2(w, h));
        for (int i = 0; i < show; i++)
        {
            Stat_ s = b.Stats[from + i];
            // The whole name, else its first words ("Dash cooldown reduction" → "Dash cooldown").
            string[] words = s.Name.Split(' ');
            string name = Ui.First(w - 2 * S2, TMin, null, [.. Enumerable.Range(0, words.Length).Select(k => string.Join(" ", words.Take(words.Length - k)))]);
            StatTile(c, Cell(i), name, s.Value, s.Sources.Any(x => x.Lowers), b.Pieces(s), b.State(s.Key), wide);
            Spot(s.Key, Cell(i));
        }
        if (more) MoreCell(c, Cell(show), "+stat", b.Stats.Count - show, b.Stats.Where((_, i) => i < from || i >= from + show).Any(s => b.Lit(s.Key)));
    }

    /// <summary>"+n": what a window leaves out. It lights up when one of those is linked, so no link goes missing.</summary>
    private void MoreCell(CanvasItem c, Rect2 r, string block, int n, bool lit, int? size = null)
    {
        if (lit) LinkPlate(c, r, LinkState.Linked, RSm);
        Ui.TextMid(c, r.Position, r.Size.Y, $"+{n}", size ?? TLabel, lit ? Ui.Txt : Ui.Txt2, Ui.Bold, r.Size.X, HorizontalAlignment.Center);
        _next.Add(block);
        Spot(block, r);
    }

    private readonly List<int> _chipStarts = [0]; // where each window of the chip row starts (their widths differ)

    private int ChipWindow(int count) => _chipStarts.Count == 0 ? 0 : _chipStarts[_window.GetValueOrDefault("+chip") % _chipStarts.Count] is int s && s < count ? s : 0;

    /// <summary>Serums (pills), then items (square tags), on one row.</summary>
    private void Chips(CanvasItem c, Rect2 row, Build b)
    {
        // Cut the row into windows that each leave room for "+n".
        float more = Ui.Width("+99", TMin, Ui.Bold) + S2;
        float GapBefore(int i, int from) => i == from ? 0 : b.Chips[i].Serum == b.Chips[i - 1].Serum ? S2 : S5;
        float all = Enumerable.Range(0, b.Chips.Count).Sum(i => GapBefore(i, 0) + BuildChipWidth(b.Chips[i].Label));
        _chipStarts.Clear();
        _chipStarts.Add(0);
        if (all > row.Size.X + 0.5f)
        {
            float x0 = 0;
            for (int i = 0; i < b.Chips.Count; i++)
            {
                float w = GapBefore(i, _chipStarts[^1]) + BuildChipWidth(b.Chips[i].Label);
                if (x0 > 0 && x0 + w + S2 + more > row.Size.X + 0.5f) { _chipStarts.Add(i); x0 = BuildChipWidth(b.Chips[i].Label); }
                else x0 += w;
            }
        }
        if (!_moved && b.Chips.FindIndex(k => k.Key == b.Focus) is int at && at >= 0) _window["+chip"] = _chipStarts.FindLastIndex(s => s <= at);
        int win = _window.GetValueOrDefault("+chip") % _chipStarts.Count, from = _chipStarts[win], to = win + 1 < _chipStarts.Count ? _chipStarts[win + 1] : b.Chips.Count;
        float x = row.Position.X;
        for (int i = from; i < to; i++)
        {
            Chip_ s = b.Chips[i];
            x += GapBefore(i, from);
            float w = BuildChip(c, new Vector2(x, row.Position.Y), row.Size.Y, s.Label, s.Serum ? StrainGlyph(s.Strain) : s.Picture, s.Serum, b.State(s.Key));
            Spot(s.Key, new Rect2(x, row.Position.Y, w, row.Size.Y));
            x += w;
        }
        if (_chipStarts.Count > 1) MoreCell(c, new Rect2(x + S2, row.Position.Y, more, row.Size.Y), "+chip", b.Chips.Count - (to - from), b.Chips.Where((_, i) => i < from || i >= to).Any(k => b.Lit(k.Key)), TMin);
    }

    /// <summary>The scan stand behind the figure: a dark bay with corner marks and rings on its floor.</summary>
    private static void Stand(CanvasItem c, Rect2 r)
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

    /// <summary>One page's parts (also the stacked thirds of the 2P sheet).</summary>
    private void PartDraw(CanvasItem c, Rect2 a, Build b, Part page)
    {
        float x = a.Position.X, y = a.Position.Y, w = a.Size.X, h = a.Size.Y;
        bool column = w < 400;
        switch (page)
        {
            case Part.Body when column: // no room beside the figure: its cards go under it (left and right as they'd be)
            {
                float medal = b.Strains.Count > 0 ? 48 : 0, ch = Line(TMin) + S2, cw = (w - S2) / 2;
                float fh = h - 2 * (ch + S2) - (medal > 0 ? medal + S3 : 0) - 2, fw = fh * 0.55f, cy = y + fh + S2;
                Ui.Box(c, new Rect2(x, y, w, fh + 2), Ui.Surface0, null, 0, RMd);
                Body(c, new Rect2(x + (w - fw) / 2, y + 1, fw, fh), i => new Rect2(OnRight(i) ? x + cw + S2 : x, cy + (i >= 2 ? ch + S2 : 0), cw, ch), b, true, lines: false);
                if (medal > 0) Strains(c, new Rect2(x, a.End.Y - medal, w, medal), b, medal, Math.Clamp(b.Strains.Count, 3, 4), 1);
                break;
            }
            case Part.Body:
            {
                bool under = h >= 190 && b.Strains.Count > 0; // tall enough: the strains go under the figure
                float mw = b.Strains.Count > 0 && !under ? 164 : -S3, full = h;
                if (under) h -= 56 + S3;
                float fh = h - 2, fw = fh * 0.55f, cw = 140, ch = MathF.Min(58, (h - S2) / 2);
                var bay = new Rect2(x, y, w - mw - S3, h);
                Ui.Box(c, bay, Ui.Surface0, null, 0, RMd);
                var fig = new Rect2(bay.Position.X + (bay.Size.X - fw) / 2, y + 1, fw, fh);
                Body(c, fig, i => new Rect2(OnRight(i) ? bay.End.X - S1 - cw : bay.Position.X + S1, y + (h - 2 * ch - S2) / 2 + (i >= 2 ? ch + S2 : 0), cw, ch), b, true);
                if (under) Strains(c, new Rect2(x, y + full - 56, w, 56), b, 56, Math.Clamp(b.Strains.Count, 4, 8), 1);
                else if (mw > 0) Strains(c, new Rect2(a.End.X - mw, y, mw, h), b, b.Strains.Count > 4 ? 48 : 56, b.Strains.Count > 4 ? 3 : 2, 2);
                break;
            }
            case Part.Weapons:
            {
                int cells = Math.Max(4, b.WeaponSlots), cols = column ? 1 : 2, rows = (cells + cols - 1) / cols;
                float chip = b.Chips.Count > 0 ? ChipRowH + S2 : 0, th = MathF.Min(56, (h - chip - S2 * (rows - 1)) / rows), tw = (w - S2 * (cols - 1)) / cols;
                Weapons(c, [.. Enumerable.Range(0, cells).Select(i => new Rect2(x + i % cols * (tw + S2), y + i / cols * (th + S2), tw, th))], b, true);
                if (chip > 0) Chips(c, new Rect2(x, y + rows * (th + S2), w, ChipRowH), b);
                break;
            }
            default:
                if (b.Stats.Count == 0) Nothing(c, new Rect2(x, y, w, MathF.Min(h, 64)));
                else if (column) Stats(c, a, b, 2, S2, false);
                else Stats(c, a, b, 3, S2, h + S2 < (b.Stats.Count + 2) / 3 * (StatTileMin(false) + S2)); // the tall tile when every row fits it
                break;
        }
    }

    /// <summary>The tick under a page's dot: something lit is on that page.</summary>
    private void PageTick(CanvasItem c, Rect2 modal, int page) =>
        c.DrawRect(new Rect2(modal.End.X - S4 - _pages * 16 + page * 16 + 1, modal.Position.Y + S2 + (Line(TLabel) - 12) / 2 + 14, 10, 3), Ui.Txt);
}
