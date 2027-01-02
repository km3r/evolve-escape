using System;
using System.Collections.Generic;
using System.Linq;
using Evolve.Client.Ui.Kit;
using Evolve.Core.Content;
using Evolve.Core.Profile;
using Evolve.Core.Runs;
using Evolve.Ui;
using Evolve.Ui.Router;
using Godot;
using static Evolve.Client.Ui.Kit.Kit;

namespace Evolve.Client.Ui;

/// <summary>What the codex needs from the client (ui-ux §25): its rules over the content, its data file, and the live profile. It never writes.</summary>
public sealed class CodexHost
{
    public required Evolve.Core.Profile.Codex Rules { get; init; }
    public required CodexBook Book { get; init; }
    public required Func<ProfileData> Profile { get; init; }
}

/// <summary>
/// The codex (ui-ux §25): everything in the game by category, with how many of each the player has. Categories on the
/// left (codex.json), a paged grid of entries (no scrolling, Q-084), and the Lab's detail pane. An entry the player
/// doesn't have is a dimmed "???" that says how to get it. One shared focus that any connected device drives, like the
/// menu (Q-105).
/// </summary>
public sealed partial class MainMenu
{
    private const int CodexRows = 4, CodexPerPage = CodexRows * 3, CodexCatHit = 1000;
    private const float CodexListW = 254, CodexGridX = 306, CodexGridW = 460;

    /// <summary>The codex's data; null hides CODEX from the menu.</summary>
    public CodexHost? Codex { get; set; }

    private int _codexCat, _codexCard;
    private (ProfileData Of, CodexView View, IReadOnlyList<CodexCategory> Cats)? _codex; // for the profile it was read from

    private (ProfileData Of, CodexView View, IReadOnlyList<CodexCategory> Cats) CodexNow
    {
        get
        {
            ProfileData p = Codex!.Profile();
            if (_codex is { } had && ReferenceEquals(had.Of, p)) return had;
            CodexView view = Codex.Rules.View(p);
            var now = (p, view, Codex.Rules.Build(Codex.Book.Categories, view));
            _codex = now;
            return now;
        }
    }

    private IReadOnlyList<CodexCategory> CodexCats => CodexNow.Cats;

    /// <summary>The entries on the grid: all of them, or only the player's (codex.json <c>locked</c>).</summary>
    private IReadOnlyList<CodexEntry> CodexShown(int cat) =>
        cat >= CodexCats.Count ? [] : Codex!.Book.HideLocked ? [.. CodexCats[cat].Entries.Where(e => e.Known)] : CodexCats[cat].Entries;

    private int CodexCount => CodexShown(_codexCat).Count;
    private int CodexPages => Math.Max(1, (CodexCount + CodexPerPage - 1) / CodexPerPage);

    private void OpenCodex()
    {
        Go(ScreenIds.Codex);
        _codex = null;
        OpenCodexCat(0);
    }

    /// <summary>The pictures it made are drawn nowhere else on the menu: they go with it.</summary>
    private void CloseCodex()
    {
        BuildModels.Release();
        Portraits.Release(Codex!.Rules.Content.EnemyList.Select(e => e.Id));
        _codexMade.Clear();
    }

    private void OpenCodexCat(int cat)
    {
        _codexCat = Math.Clamp(cat, 0, Math.Max(0, CodexCats.Count - 1)); // no wrap
        FocusCodexCard(0);
    }

    private void FocusCodexCard(int i)
    {
        _codexCard = Math.Clamp(i, 0, Math.Max(0, CodexCount - 1));
        _panePage = 0;
    }

    private void CodexInput(MenuEdges e, bool back)
    {
        if (e.StepX != 0 || e.StepY != 0) { if (CodexCount > 0 && GridStep(_codexCard, CodexCount, CodexRows, e.StepX, e.StepY) is int to && to != _codexCard) FocusCodexCard(to); }
        else if (e.Pressed(Btn.RB)) { if (_codexCat + 1 < CodexCats.Count) OpenCodexCat(_codexCat + 1); }
        else if (e.Pressed(Btn.LB)) { if (_codexCat > 0) OpenCodexCat(_codexCat - 1); }
        else if (e.Pressed(Btn.Y)) _panePage++;
        else if (back) Back();
    }

    private void CodexMouse(int item, int dir, bool click)
    {
        if (item is >= 0 and < CodexCatHit && item != _codexCard) FocusCodexCard(item); // hover focuses an entry
        if (!click) return;
        if (item is >= CodexCatHit and < LabUnlockHit) OpenCodexCat(item - CodexCatHit);
        else if (item == LabPaneHit) _panePage++;
        else if (item == -1 && Math.Clamp(_codexCard / CodexPerPage + dir, 0, CodexPages - 1) is int page && page != _codexCard / CodexPerPage) FocusCodexCard(page * CodexPerPage);
    }

    // ------------------------------------------------------------------ checks (self-test)

    /// <summary>Text-fit probe: every entry of every category focused once, so each page and each pane is drawn.</summary>
    internal IEnumerable<(string Name, Action Show)> CodexProbeStates()
    {
        for (int t = 0; t < CodexCats.Count; t++)
            for (int i = 0; i < CodexShown(t).Count; i++)
            {
                int tt = t, ii = i;
                yield return ($"codex {CodexCats[t].Def.Label} {i}", () => { Open(); OpenCodex(); OpenCodexCat(tt); FocusCodexCard(ii); });
            }
    }

    /// <summary>
    /// Walks the codex at <paramref name="pads"/> connected pads with scripted presses: open from the menu, every category,
    /// every page to the last entry and back, back to CODEX. Returns (passed, expected).
    /// </summary>
    public (int Passed, int Expected) ExerciseCodex(int pads)
    {
        int checks = 0, expected = 0;
        void Check(bool ok, string what) { expected++; if (ok) checks++; else GD.Print($"codex check failed: {what} (category {_codexCat}, entry {_codexCard})"); }
        var devices = Enumerable.Range(0, pads).Select(i => Evolve.Core.Input.DeviceId.Pad(90 + i)).Append(Evolve.Core.Input.DeviceId.KeyboardMouse).ToList();
        void Run(string keys)
        {
            Script(keys);
            for (int f = 0, after = 0; f < 6000 && after < 3; f++)
            {
                Update(1.0 / 60.0, devices, false);
                if (_script.Count == 0 && _scriptWait <= 0) after++;
            }
        }
        Open();
        Run(string.Join(' ', Enumerable.Repeat("down", Math.Max(0, Array.IndexOf(Shown, ScreenIds.Codex)))) + " A");
        Check(_page == ScreenIds.Codex && _codexCat == 0 && _codexCard == 0, "opens on the first entry");
        for (int t = 0; t < CodexCats.Count; t++)
        {
            Check(_codexCat == t && CodexCats[t].Known <= CodexCats[t].Total, $"category {t}");
            for (int p = 1; p < CodexPages; p++) Run("right right right");
            Check(_codexCard / CodexPerPage == CodexPages - 1, $"category {t}: right reaches the last page");
            Run(string.Join(' ', Enumerable.Repeat("down", CodexRows)) + " right right right");
            Check(_codexCard == CodexCount - 1, $"category {t}: the last entry");
            CodexEntry last = CodexShown(t)[_codexCard];
            Check(CodexPaneText(CodexCats[t], last).Any(s => s.Length > 0), $"{last.Id} has nothing to say");
            Check(last.Known || !CodexPaneText(CodexCats[t], last).Any(s => s.Contains(last.Display, StringComparison.OrdinalIgnoreCase)), $"{last.Id} names itself while locked");
            Run("RB");
        }
        Check(_codexCat == CodexCats.Count - 1, "no wrap at the end");
        Run(string.Join(' ', Enumerable.Repeat("LB", CodexCats.Count)));
        Check(_codexCat == 0, "LB back to the first");
        Run("Y B");
        Check(_page == ScreenIds.Menu && _focus == ScreenIds.Codex, "back to CODEX");
        Close();
        return (checks, expected);
    }

    // ================================================================== drawing (§25, 1280×800)

    private void PaintCodex(UiCanvas c)
    {
        IReadOnlyList<CodexCategory> cats = CodexCats;
        float top = Header(c, "CODEX", $"{cats.Sum(k => k.Known)} / {cats.Sum(k => k.Total)} found"), end = HelpBottom;

        // Categories with their counts.
        float rh = MathF.Min(MathF.Max(44, Line(TLabel) + S3), (end - top) / Math.Max(1, cats.Count) - S1);
        for (int t = 0; t < cats.Count; t++)
        {
            var r = new Rect2(X0, top + t * (rh + S1), CodexListW, rh);
            ListRow(c, r, cats[t].Def.Label, $"{cats[t].Known} / {cats[t].Total}");
            if (t == _codexCat) c.DrawRect(new Rect2(r.Position.X, r.Position.Y + S2, S1, r.Size.Y - 2 * S2), Ui.Txt); // where LB / RB stands, as a tab's bar: the focus is on the grid
            _hits.Add((r, CodexCatHit + t, 0));
        }

        // Entries, 12 a page (3 × 4).
        IReadOnlyList<CodexEntry> shown = CodexShown(_codexCat);
        float cw = (CodexGridW - 2 * S2) / 3, ch = (end - top - S5 - (CodexRows - 1) * S2) / CodexRows; // the dots' room stays, so tiles keep one size
        int page = _codexCard / CodexPerPage;
        for (int k = 0; k < CodexPerPage && page * CodexPerPage + k < shown.Count; k++)
        {
            int i = page * CodexPerPage + k;
            var r = new Rect2(CodexGridX + k % 3 * (cw + S2), top + k / 3 * (ch + S2), cw, ch);
            _hits.Add((r, i, 0));
            CodexTile(c, r, shown[i], i == _codexCard);
        }
        if (shown.Count == 0) Ui.Text(c, new Vector2(CodexGridX, top + 120), "Nothing found yet.", TBody, Ui.Txt2, null, CodexGridW, HorizontalAlignment.Center);
        if (CodexPages > 1) Pager(c, CodexGridX, end - 6, page, CodexPages);

        // The detail pane (the Lab's).
        var pane = new Rect2(PaneLX, top, X1 - PaneLX, end - top);
        PanelFrame(c, pane);
        if (_codexCard < shown.Count)
        {
            CodexEntry e = shown[_codexCard];
            CodexCategory cat = cats[_codexCat];
            PaneBody(c, pane, Named(e) ? e.Display : "???", CodexKind(cat.Def, e), Named(e) ? r => CodexPicture(c, e.Id, r, live: true) : null, CodexPaneText(cat, e), pane.End.Y - S4, big: HasModel(e.Id) ? 240 : 128);
        }

        float chipsX = LabDeviceChips(c, Bottom - HintH);
        Kit.Kit.HintBar(c, new Rect2(X0, Bottom - HintH, chipsX - S4 - X0, HintH), [("↑↓◀▶", "Move"), ("LB", ""), ("RB", "Category"), ("Y", "Details"), ("B", "Back")], Kb);
        _hits.Add((new Rect2(X0, Bottom - HintH, 400, HintH), -2, 0));
    }

    /// <summary>Whether an entry shows its name and picture: what you have, and every subject (select and the Lab name the locked ones too).</summary>
    private bool Named(CodexEntry e) => e.Known || Codex!.Rules.Content.HasCharacter(e.Id);

    private void CodexTile(UiCanvas c, Rect2 r, CodexEntry e, bool on)
    {
        LabFrame(c, r, on);
        ContentSet content = Codex!.Rules.Content;
        if (!Named(e))
        {
            // A lock where something unlocks it (the Lab, a challenge); just "???" where you have to find it.
            bool locked = UnlockRules.IsLockable(content, e.Id) && !content.RecipeList.Any(x => x.Result == e.Id);
            float h = Line(TLabel) + (locked ? S1 + IconMin : 0), y = r.GetCenter().Y - h / 2;
            if (locked) Ui.Draw(c, G.Lock, new Vector2(r.GetCenter().X - IconMin / 2, y), IconMin, Ui.Off);
            Ui.Text(c, new Vector2(r.Position.X, y + h - Line(TLabel)), "???", TLabel, Ui.Off, Ui.Bold, r.Size.X, HorizontalAlignment.Center);
            return;
        }
        float w = r.Size.X - 2 * S2;
        Ui.Block name = Ui.Layout(SelectScreen.Short(e.Display), TMin, w, 2 * Line(TMin), Ui.Bold, 2);
        float ny = r.End.Y - S1 - name.Height, ph = ny - r.Position.Y - S2;
        CodexPicture(c, e.Id, new Rect2(r.Position.X + S2, r.Position.Y + S1, w, ph).GrowIndividual(-S3, -S2, -S3, 0), live: false);
        Ui.Draw(c, new Vector2(r.Position.X + S2, ny), name, e.Known ? Ui.Txt : Ui.Txt2, w, HorizontalAlignment.Center);
        // The marks its cards carry elsewhere: a weapon's mode and element, a mutation's strain, an item's rarity.
        Vector2 left = r.Position + new Vector2(S2, S2), right = new(r.End.X - S2 - IconMin, r.Position.Y + S2);
        if (!e.Known) { Ui.Draw(c, G.Lock, right, IconMin, Ui.Txt2); return; }
        if (content.HasWeapon(e.Id))
        {
            string[] tags = content.Weapon(e.Id).Tags;
            Ui.Draw(c, Ui.ModeIcon(tags), left, IconMin, Ui.Txt);
            Ui.Element(c, tags.FirstOrDefault(t => content.ElementForTag(t) != null), right, IconMin);
        }
        else if (content.HasMutation(e.Id)) Ui.TagMark(c, content.Mutation(e.Id).Strain, right, IconMin);
        else if (content.HasItem(e.Id))
            for (int k = 0; k < content.Item(e.Id).Rarity; k++) c.DrawCircle(left + new Vector2(5 + k * 14, 5), 4, Ui.Txt2);
    }

    /// <summary>The word over an entry's text: its category's, and what the Lab and the boss bar add.</summary>
    private string CodexKind(CodexCategoryDef def, CodexEntry e)
    {
        ContentSet content = Codex!.Rules.Content;
        if (!e.Known) return def.One;
        if (content.HasCharacter(e.Id)) return $"{def.One} · {(content.Role(content.Character(e.Id).Role)?.Display ?? "").ToUpperInvariant()}";
        if (content.HasEnemy(e.Id) && content.Enemy(e.Id) is { Boss: not null } boss)
            return (Codex.Rules.RoleOf(e.Id)?.ToUpperInvariant() ?? def.One) + (boss.Epithet is { Length: > 0 } ep ? $" · {ep}" : "");
        return def.One;
    }

    /// <summary>An entry's paragraphs: how to get it, or the words the rest of the game uses for it plus what only the codex can say.</summary>
    private List<string> CodexPaneText(CodexCategory cat, CodexEntry e)
    {
        Evolve.Core.Profile.Codex rules = Codex!.Rules;
        ContentSet content = rules.Content;
        (ProfileData profile, CodexView view, _) = CodexNow;
        if (!e.Known) return [.. rules.HowTo(e.Id, profile, view).Append(cat.Def.LockedText).Where(s => s.Length > 0)];
        List<string> lines = EntryBody(content, e.Id);
        if (Codex.Book.Text(e.Id) is { Length: > 0 } text) lines.Insert(0, text);
        if (content.HasWeapon(e.Id))
        {
            lines.Add(Ui.WeaponStats(content, content.Weapon(e.Id)));
            if (content.RecipeList.FirstOrDefault(r => r.Result == e.Id) is RecipeDef made)
                lines.Add("Fused from " + string.Join(" + ", made.Parents.Select(p => content.Weapon(p).Display)));
            foreach (string hint in RecipeHints.For(content, e.Id, view.Recipes, view.Available.Contains).Distinct()) // a partner by its tags until you've fused it
                lines.Add(char.ToUpperInvariant(hint[0]) + hint[1..]);
        }
        else if (content.StrainList.FirstOrDefault(s => s.Id == e.Id) is StrainDef strain)
        {
            lines.AddRange(strain.Sets.OrderBy(s => s.Count).Select(s => $"{s.Count}-set: {s.Description}"));
            MutationDef[] all = [.. content.MutationList.Where(m => m.Strain == strain.Tag || m.Strain == strain.Id)];
            string[] have = [.. all.Where(m => view.Available.Contains(m.Id)).Select(m => m.Display)];
            lines.Add(string.Join(", ", have) + (have.Length < all.Length ? $" · {all.Length - have.Length} locked" : ""));
        }
        else if (content.HasBiome(e.Id))
        {
            if (content.Biome(e.Id).Arrival is BiomeArrivalDef arrival) lines.AddRange(arrival.Card.Select(l => l.Text));
            EnemyDef[] foes = [.. rules.FoesIn(e.Id).Select(content.Enemy)];
            string Met(string word, bool boss) => $"{word} met: {foes.Count(f => f.Boss != null == boss && view.Met.Contains(f.Id))} / {foes.Count(f => f.Boss != null == boss)}";
            lines.Add(Met("Enemies", false));
            lines.Add(Met("Bosses", true));
        }
        else if (content.HasEnemy(e.Id) && rules.FoundIn(e.Id, view) is { Length: > 0 } at) lines.Add(at);
        return lines;
    }

    // ------------------------------------------------------------------ pictures

    /// <summary>Whether an entry shows a model (drawn large in the pane) rather than an icon.</summary>
    private bool HasModel(string id)
    {
        ContentSet content = Codex!.Rules.Content;
        return content.HasCharacter(id) || content.HasWeapon(id) || content.HasEnemy(id) || content.HasMutation(id) && content.Mutation(id).Kind == MutationKind.Implant;
    }

    private readonly HashSet<string> _codexMade = new(StringComparer.Ordinal);
    private ulong _codexMadeAt = ulong.MaxValue;

    /// <summary>One model picture made per frame, so a page of twelve doesn't open with a hitch.</summary>
    private bool MayMake(string id)
    {
        if (_codexMade.Contains(id)) return true;
        if (_codexMadeAt == Engine.GetProcessFrames()) return false;
        _codexMadeAt = Engine.GetProcessFrames();
        return _codexMade.Add(id);
    }

    /// <summary>
    /// An entry's picture: its in-game model (a subject, enemy or boss moves in the pane; an implant shows its kit piece),
    /// else the icon the rest of the game uses for its kind.
    /// </summary>
    private void CodexPicture(UiCanvas c, string id, Rect2 r, bool live)
    {
        ContentSet content = Codex!.Rules.Content;
        float high = MathF.Min(r.Size.Y, r.Size.X / BuildModels.WeaponAspect); // a weapon's or kit piece's picture
        void Fit(Texture2D? t)
        {
            if (t == null) return;
            float s = MathF.Min(r.Size.X / t.GetWidth(), r.Size.Y / t.GetHeight());
            var size = new Vector2(t.GetWidth(), t.GetHeight()) * s;
            c.DrawTextureRect(t, new Rect2(r.GetCenter() - size / 2, size), false);
        }
        void Icon(string glyph)
        {
            float s = MathF.Min(r.Size.X, r.Size.Y) * 0.75f;
            Ui.Draw(c, glyph, r.GetCenter() - new Vector2(s, s) / 2, s, Ui.Txt);
        }
        if (content.HasCharacter(id)) { if (MayMake(id)) SelectScreen.Figure(c, content, content.Character(id), r, !CodexNow.View.Available.Contains(id)); }
        else if (content.HasEnemy(id)) { if (MayMake(id)) Fit(live ? Portraits.Get(id, c, MathF.Min(r.Size.X, r.Size.Y)) : Portraits.Still(id, c, MathF.Min(r.Size.X, r.Size.Y))); }
        else if (content.HasWeapon(id))
        {
            if (!MayMake(id)) return;
            if (BuildModels.Weapon(id, c, high, alone: true) is Texture2D t) Fit(t);
            else Icon(Ui.ModeIcon(content.Weapon(id).Tags));
        }
        else if (content.HasMutation(id))
        {
            MutationDef m = content.Mutation(id);
            if (m.Kind == MutationKind.Serum) { Icon(Ui.PictureOf(m)); return; }
            if (!MayMake(id)) return;
            if (BuildModels.Weapon(BuildModels.KitPiece(m.Strain, m.Slot ?? ""), c, high, alone: true) is Texture2D t) Fit(t);
            else Icon(G.Implant);
        }
        else if (content.HasItem(id)) Icon(Ui.PictureOf(content.Item(id)));
        else if (content.StrainList.FirstOrDefault(s => s.Id == id) is StrainDef strain)
        {
            float s = MathF.Min(r.Size.X, r.Size.Y) * 0.8f;
            Ui.TagMark(c, strain.Tag, r.GetCenter() - new Vector2(s, s) / 2, s);
        }
        else Icon("wave-hold"); // biomes have no picture yet
    }
}
