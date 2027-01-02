using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Evolve.Client.Ui.Kit;
using Evolve.Core.Content;
using Evolve.Core.Profile;
using Evolve.Ui.Router;
using Godot;
using static Evolve.Client.Ui.Kit.Kit;

namespace Evolve.Client.Ui;

/// <summary>
/// What the Lab needs from the client (M4 Issue 7): the content, the live profile, whether it is read-only, the atomic
/// purchase (deduct + unlock + save, <see cref="LabRules.Purchase"/>) and "seen" for NEW. The self-test passes scratch ones.
/// </summary>
public sealed class LabHost
{
    public required ContentSet Content { get; init; }
    public required Func<ProfileData> Profile { get; init; }
    public Func<bool> ReadOnly { get; init; } = () => false;
    /// <summary>Buy an ID: returns the result; on success the client has already swapped in and saved the new profile.</summary>
    public required Func<string, BuyResult> Buy { get; init; }
    /// <summary>These IDs were seen (NEW clears; the client saves).</summary>
    public Action<IEnumerable<string>> Seen { get; init; } = _ => { };
}

/// <summary>
/// The Lab (ui-ux §20.5, M4 Issue 7): spend research data on unlocks. Tabs by kind (SUBJECTS · WEAPONS · MUTATIONS ·
/// ITEMS · CHALLENGES) with locked counts, 6 cards a page (no scrolling, Q-084), a detail pane with the cost or the
/// condition and progress (never fusion partners). Buying is hold Ⓐ 0.5 s or press twice; deduct + unlock + save is one
/// step (<see cref="LabRules.Purchase"/>). One shared focus that any connected device drives, like the menu (Q-105).
/// </summary>
public sealed partial class MainMenu
{
    private const int LabPerPage = 6, LabTabHit = 1000, LabUnlockHit = 2000, LabPaneHit = 3000;
    private const float LabGuardSeconds = 0.5f;

    /// <summary>The Lab's data and actions; null hides LAB from the menu.</summary>
    public LabHost? Lab { get; set; }

    private int _labTab, _labCard, _panePage;
    private string[][] _labOrder = []; // per tab: the IDs in the order fixed on entry (a purchase never moves cards)
    private readonly HashSet<string> _labSeenNow = new(StringComparer.Ordinal); // NEW cleared this visit but still focused
    private double _labGuardUntil, _labCountAt = -99;
    private int _labCountStart, _labCountEnd;

    private int LabTabs => LabRules.Kinds.Count + 1; // + CHALLENGES
    private bool OnChallenges => _labTab == LabRules.Kinds.Count;
    private ProfileData LabProfile => Lab!.Profile();
    private bool LabReadOnly => Lab?.ReadOnly() == true;

    private void OpenLab()
    {
        Go(ScreenIds.Lab);
        IReadOnlyList<LabTab> tabs = LabRules.Catalog(Lab!.Content, LabProfile); // sorted on entry only (§20.5 Order)
        _labOrder = [.. tabs.Select(t => t.Entries.Select(e => e.Id).ToArray()),
                     Lab.Content.ChallengesInOrder.Select(ch => ch.Def.Id).ToArray()];
        _labTab = 0;
        _labSeenNow.Clear();
        _labCountAt = -99;
        FocusLabCard(0);
    }

    private int LabCount => _labOrder.Length > _labTab ? _labOrder[_labTab].Length : 0;
    private int LabPages => Math.Max(1, (LabCount + LabPerPage - 1) / LabPerPage);
    private int LabPageOf => _labCard / LabPerPage;

    private LabEntry? LabEntryAt(int tab, int i) =>
        tab < LabRules.Kinds.Count && i >= 0 && i < _labOrder[tab].Length ? LabRules.Entry(Lab!.Content, LabProfile, _labOrder[tab][i]) : null;

    private ChallengeStatus? ChallengeAt(int i) =>
        OnChallenges && i >= 0 && i < LabCount ? ChallengeRules.Status(Lab!.Content, LabProfile, _labOrder[_labTab][i]) : null;

    private LabEntry? FocusedEntry => LabEntryAt(_labTab, _labCard);

    /// <summary>Focus a card; a NEW card that gets focus is seen (cleared in the profile, the chip stays until focus leaves).</summary>
    private void FocusLabCard(int i)
    {
        int to = LabCount == 0 ? 0 : Math.Clamp(i, 0, LabCount - 1);
        if (to != _labCard) CancelHold();
        _labCard = to;
        _panePage = 0;
        _labSeenNow.RemoveWhere(id => FocusedEntry?.Id != id);
        if (FocusedEntry is { IsNew: true } e)
        {
            _labSeenNow.Add(e.Id);
            Lab!.Seen([e.Id]);
        }
    }

    private void MoveLabTab(int dir)
    {
        int to = Math.Clamp(_labTab + dir, 0, LabTabs - 1); // no wrap
        if (to == _labTab) return;
        _labTab = to;
        _labCard = -1;
        FocusLabCard(0);
    }

    private void MoveLabCard(int dx, int dy)
    {
        if (LabCount > 0 && GridStep(_labCard, LabCount, LabPerPage / 3, dx, dy) is int to && to != _labCard) FocusLabCard(to);
    }

    /// <summary>
    /// ✥ on a paged grid, 3 across and <paramref name="rows"/> down (the Lab, the codex): past the right / left edge of a row =
    /// the next / previous page (no wrap at the ends). Returns the card it lands on.
    /// </summary>
    private static int GridStep(int at, int count, int rows, int dx, int dy)
    {
        int perPage = rows * 3, page = at / perPage, local = at % perPage, col = local % 3, row = local / 3, first = page * perPage;
        int onPage = Math.Min(perPage, count - first);
        if (dy != 0)
        {
            int to = row + dy;
            return to < 0 || to >= rows || to * 3 >= onPage ? at : first + Math.Min(to * 3 + col, onPage - 1); // a shorter row: its last card
        }
        if (dx > 0 && (col == 2 || local + 1 >= onPage)) return first + perPage < count ? Math.Min(count - 1, first + perPage + row * 3) : at;
        if (dx < 0 && col == 0) return page > 0 ? first - perPage + row * 3 + 2 : at;
        return at + dx;
    }

    private void TurnLabPage(int dir)
    {
        int page = Math.Clamp(LabPageOf + dir, 0, LabPages - 1);
        if (page != LabPageOf) FocusLabCard(page * LabPerPage);
    }

    /// <summary>A on the focused card: buy (hold or press twice), or say why not.</summary>
    private void LabConfirm(MenuEdges? e)
    {
        if (_time < _labGuardUntil) return; // input ignored for 0.5 s after a purchase
        if (FocusedEntry is not LabEntry entry) return;
        if (LabReadOnly) { Toast(LabRules.Reason(BuyStatus.ReadOnly, 0)); return; }
        switch (entry.State)
        {
            case LabState.Affordable: StartHold(e); break;
            case LabState.Short: Toast(LabRules.Reason(BuyStatus.Short, entry.Need)); break; // the ring never starts
            case LabState.Challenge: Toast(LabRules.Reason(BuyStatus.ChallengeOnly, 0)); break;
            // Unlocked: A does nothing.
        }
    }

    private bool LabHoldTarget => _page == ScreenIds.Lab && !LabReadOnly && _time >= _labGuardUntil && FocusedEntry is { State: LabState.Affordable };

    /// <summary>The hold or second press completed: the atomic purchase.</summary>
    private void LabBuy()
    {
        if (FocusedEntry is not LabEntry entry) return;
        int before = LabProfile.ResearchData;
        BuyResult r = Lab!.Buy(entry.Id);
        _labGuardUntil = _time + LabGuardSeconds;
        if (!r.Ok)
        {
            Toast(r.Reason);
            return;
        }
        _labSeenNow.Add(entry.Id); // it's NEW now (select shows it); focus stays on the card
        _labCountStart = before;
        _labCountEnd = LabProfile.ResearchData;
        _labCountAt = _time;
        Toast($"{UnlockRules.UnlockLine(Lab.Content, entry.Id)} · saved");
    }

    private void LabInput(MenuEdges e, bool back)
    {
        if (e.StepX != 0 || e.StepY != 0) MoveLabCard(e.StepX, e.StepY);
        else if (e.Pressed(Btn.RB)) MoveLabTab(+1);
        else if (e.Pressed(Btn.LB)) MoveLabTab(-1);
        else if (e.Pressed(Btn.Y)) _panePage++;
        else if (e.Pressed(Btn.A)) LabConfirm(e);
        else if (back) Back();
    }

    private void LabMouse(int item, int dir, bool click)
    {
        if (item >= 0 && item < LabTabHit && item != _labCard) FocusLabCard(item); // hover focuses a card
        if (!click) return;
        if (item >= LabTabHit && item < LabUnlockHit) { _labTab = item - LabTabHit; _labCard = -1; FocusLabCard(0); }
        else if (item == LabUnlockHit) { LabConfirm(null); _mouseHoldItem = LabUnlockHit; }
        else if (item == LabPaneHit) _panePage++;
        else if (item == -1) TurnLabPage(dir);
    }

    /// <summary>The research total as shown: counts down after a purchase (0.5 s); reduced motion jumps.</summary>
    private int LabTotalShown()
    {
        int now = LabProfile.ResearchData;
        double t = _time - _labCountAt;
        if (A11y.ReducedMotion || t >= 0.5 || _labCountEnd != now) return now;
        return (int)MathF.Round(Mathf.Lerp(_labCountStart, _labCountEnd, (float)(t / 0.5)));
    }

    // ------------------------------------------------------------------ headless check (self-test)

    /// <summary>
    /// Walks the Lab at <paramref name="pads"/> connected pads with scripted presses: open from the menu, every tab, a
    /// refused short buy, a challenge card, a press-twice buy and a hold buy (deducted, unlocked, NEW), back to LAB.
    /// Returns (passed, expected). <see cref="Lab"/> must be a scratch host (nothing here touches the real profile).
    /// </summary>
    public (int Passed, int Expected) ExerciseLab(int pads)
    {
        int checks = 0, expected = 0;
        void Check(bool ok) { expected++; if (ok) checks++; else GD.Print($"lab check {expected} failed (toast '{_toast}', tab {_labTab}, card {_labCard})"); }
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
        Check(Shown.Contains(ScreenIds.Lab) && Array.IndexOf(Shown, ScreenIds.Lab) == 1); // PLAY · LAB · …
        Run("down A");
        Check(_page == ScreenIds.Lab && _labTab == 0 && _labOrder.Length == LabTabs);
        int seenTabs = 0;
        for (int t = 0; t < LabTabs; t++) { if (_labTab == t) seenTabs++; Run("RB"); }
        Check(seenTabs == LabTabs && _labTab == LabTabs - 1); // no wrap at the end
        Run(string.Join(' ', Enumerable.Repeat("LB", LabTabs)));
        Check(_labTab == 0);
        // Find a card per state across the tabs.
        (int Tab, int Card)? Find(LabState s)
        {
            for (int t = 0; t < LabRules.Kinds.Count; t++)
                for (int i = 0; i < _labOrder[t].Length; i++)
                    if (LabEntryAt(t, i)?.State == s) return (t, i);
            return null;
        }
        void Go((int Tab, int Card) at)
        {
            Run(string.Join(' ', Enumerable.Repeat("LB", LabTabs)) + " " + string.Join(' ', Enumerable.Repeat("RB", at.Tab)));
            _labCard = -1;
            FocusLabCard(at.Card);
        }
        int research = LabProfile.ResearchData;
        if (Find(LabState.Short) is { } shortAt)
        {
            Go(shortAt);
            Run("A wait:0.2 A");
            Check(LabProfile.ResearchData == research && FocusedEntry?.State == LabState.Short && _toast.StartsWith("Need ", StringComparison.Ordinal));
        }
        if (Find(LabState.Challenge) is { } chAt)
        {
            Go(chAt);
            Run("hold:A A"); // a hold never starts on it; A says why
            Check(FocusedEntry?.State == LabState.Challenge && _toast.Contains("challenge", StringComparison.Ordinal));
        }
        if (Find(LabState.Affordable) is { } buyAt)
        {
            Go(buyAt);
            string id = FocusedEntry!.Id;
            int cost = FocusedEntry.Cost;
            Run("A wait:0.5 A"); // press twice (0.3–1.5 s)
            Check(LabProfile.ResearchData == research - cost && LabProfile.Unlocks.Contains(id) && FocusedEntry?.State == LabState.Unlocked);
            Check(_toast.EndsWith("· saved", StringComparison.Ordinal) && _labOrder[buyAt.Tab][buyAt.Card] == id); // the card doesn't move
            research = LabProfile.ResearchData;
        }
        if (Find(LabState.Affordable) is { } holdAt)
        {
            Go(holdAt);
            int cost = FocusedEntry!.Cost;
            Run("wait:0.6 hold:A");
            Check(LabProfile.ResearchData == research - cost && FocusedEntry?.State == LabState.Unlocked);
        }
        Run("B");
        Check(_page == ScreenIds.Menu && _focus == ScreenIds.Lab);
        Close();
        return (checks, expected);
    }

    /// <summary>
    /// A host whose purchases must fail (read-only profile, or a save that fails): hold and press-twice on an affordable
    /// card spend nothing and show <paramref name="reason"/>. Returns true when nothing changed.
    /// </summary>
    public bool ExerciseLabRefusal(string reason)
    {
        var devices = new List<Evolve.Core.Input.DeviceId> { Evolve.Core.Input.DeviceId.Pad(90), Evolve.Core.Input.DeviceId.KeyboardMouse };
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
        Run("down A");
        ProfileData before = LabProfile;
        for (int t = 0; t < LabRules.Kinds.Count; t++)
            for (int i = 0; i < _labOrder[t].Length; i++)
                if (LabEntryAt(t, i)?.State == LabState.Affordable)
                {
                    _labTab = t;
                    _labCard = -1;
                    FocusLabCard(i);
                    Run("hold:A wait:0.6 A wait:0.5 A");
                    bool ok = ReferenceEquals(before, LabProfile) && _toast == reason;
                    Run("B");
                    Close();
                    return ok;
                }
        Close();
        return false;
    }

    // ================================================================== drawing (§20.5, 1280×800)

    private const float LabListW = 720, LabCardW = 232, PaneLX = 782;

    private static string TabWord(string kind) => kind switch
    {
        "character" => "SUBJECTS", "weapon" => "WEAPONS", "mutation" => "MUTATIONS", "item" => "ITEMS", _ => kind.ToUpperInvariant() + "S",
    };

    private static string KindWord(ContentSet content, LabEntry e) => e.Kind switch
    {
        "character" => "SUBJECT",
        "mutation" => content.Mutation(e.Id).Kind == MutationKind.Serum ? "SERUM" : "IMPLANT",
        _ => e.Kind.ToUpperInvariant(),
    };

    /// <summary>"▣ 129" with the {rd} chip glyph drawn (§20.1). Returns the width.</summary>
    private static float Research(CanvasItem c, Vector2 pos, string text, int size, Color col, Font? f = null)
    {
        float s = size * 0.9f;
        Ui.Draw(c, G.Chip, pos + new Vector2(0, (Ui.Body.GetHeight(Ui.Scaled(size)) - s) * 0.5f), s, col);
        return s + 6 + Ui.Text(c, pos + new Vector2(s + 6, 0), text, size, col, f);
    }

    private void PaintLab(UiCanvas c)
    {
        ContentSet content = Lab!.Content;
        ProfileData profile = LabProfile;
        bool ro = LabReadOnly;
        // The title row, the research total right.
        string words = "research data" + (ro ? " (read-only)" : "");
        float top = Header(c, "THE LAB", words), th = MathF.Max(48, Line(TTitle));
        string total = LabTotalShown().ToString(CultureInfo.InvariantCulture);
        Chip(c, new Vector2(X1 - Ui.Width(words, TBody) - S2 - ChipWidth(total, G.Chip), Top + (th - ChipH) / 2), ChipKind.Research, total, G.Chip);

        // Tabs, x 38–758: label + locked count (none: everything in it is unlocked).
        IReadOnlyList<LabTab> catalog = LabRules.Catalog(content, profile);
        var tabs = new List<TabItem>();
        for (int t = 0; t < LabTabs; t++)
        {
            int locked = t < LabRules.Kinds.Count ? catalog[t].Locked : _labOrder[t].Count(id => ChallengeRules.Status(content, profile, id) is { Completed: false });
            tabs.Add(new TabItem(t < LabRules.Kinds.Count ? TabWord(LabRules.Kinds[t]) : "CHALLENGES", locked > 0 ? locked.ToString(CultureInfo.InvariantCulture) : "", t == _labTab ? TabState.Current : TabState.Available));
        }
        var tr = new Rect2(X0, top, LabListW, MathF.Max(44, TabsH));
        using (Ui.TextFor(4)) Tabs(c, tr, tabs, Ui.Txt); // five tabs have no room for 130%: at most 115%, so they keep one size
        for (int t = 0; t < LabTabs; t++) _hits.Add((new Rect2(tr.Position.X + t * tr.Size.X / LabTabs, tr.Position.Y, tr.Size.X / LabTabs, tr.Size.Y), LabTabHit + t, 0));

        // The footer line, then the body between it and the tabs.
        float fy = 732 - Line(TBody), end = MathF.Min(700, fy - S1);
        Ui.Text(c, new Vector2(X0, fy), profile.ResearchData == 0 && profile.ResearchEarnedTotal == 0
            ? "Every run earns research data, win or lose: fights cleared, bosses down, and the outcome."
            : "Every run earns research data, win or lose. Unlocks add options, never power.", TBody, Ui.Txt2, null, X1 - X0);

        // Cards, 6 a page (3 × 2).
        float cy = tr.End.Y + S4, ch = MathF.Min(236, (end - cy - S3 - S5) / 2);
        int page = LabPageOf;
        for (int k = 0; k < LabPerPage; k++)
        {
            int i = page * LabPerPage + k;
            if (i >= LabCount) break;
            var r = new Rect2(X0 + k % 3 * (LabCardW + S3), cy + k / 3 * (ch + S3), LabCardW, ch);
            _hits.Add((r, i, 0));
            if (OnChallenges) ChallengeCard(c, r, ChallengeAt(i)!, i == _labCard);
            else if (LabEntryAt(_labTab, i) is LabEntry e) LabCard(c, r, e, i == _labCard);
        }
        if (LabCount == 0) Ui.Text(c, new Vector2(X0, 260), "Nothing to unlock here.", TBody, Ui.Txt2, null, LabListW, HorizontalAlignment.Center);
        if (LabPages > 1) // dots, with arrows for the mouse
            Pager(c, X0, end - 6, page, LabPages);

        // The detail pane: a shared surface (corner ticks).
        var pane = new Rect2(PaneLX, top, X1 - PaneLX, end - top);
        TankPane(c, pane);
        if (OnChallenges) { if (ChallengeAt(_labCard) is ChallengeStatus cs) ChallengePane(c, pane, cs); }
        else if (FocusedEntry is LabEntry fe) LabPane(c, pane, fe, ro);

        List<(string, string)> hints = [("↑↓◀▶", "Move"), ("LB", ""), ("RB", "Tab"), ("Y", "Details"), ("B", "Back")]; // the unlock button says its own hold
        float chipsX = LabDeviceChips(c, Bottom - HintH);
        Kit.Kit.HintBar(c, new Rect2(X0, Bottom - HintH, chipsX - S4 - X0, HintH), hints, Kb);
        _hits.Add((new Rect2(X0, Bottom - HintH, 400, HintH), -2, 0));
    }

    /// <summary>A grid's page dots with an arrow each side for the mouse, centred on <paramref name="my"/>.</summary>
    private void Pager(UiCanvas c, float x, float my, int page, int pages)
    {
        float dx = x + 28;
        Arrow(c, new Vector2(x + 10, my), -1, page > 0 ? Ui.Txt : Ui.Off);
        dx += PageDots(c, new Vector2(dx, my - 6), page, pages);
        Arrow(c, new Vector2(dx + 14, my), +1, page + 1 < pages ? Ui.Txt : Ui.Off);
        _hits.Add((new Rect2(x - 6, my - 14, 32, 28), -1, -1));
        _hits.Add((new Rect2(dx, my - 14, 32, 28), -1, +1));
    }

    /// <summary>The connected devices, small, right of the hint bar (any of them drives the Lab, Q-105). Returns the left x.</summary>
    private float LabDeviceChips(UiCanvas c, float y)
    {
        float x = X1 + S1;
        foreach (Evolve.Core.Input.DeviceId d in _devices.OrderBy(d => d.Kind == Evolve.Core.Input.DeviceKind.KeyboardMouse ? 99 : d.Index).Reverse())
        {
            x -= 34 + S1;
            Ui.Box(c, new Rect2(x, y, 34, HintH), Ui.SlotBg, Ui.LineFrame, Hair, RSm);
            DeviceIcon(c, new Vector2(x + 4, y + (HintH - 20) / 2), d.Kind == Evolve.Core.Input.DeviceKind.KeyboardMouse);
        }
        return x;
    }

    /// <summary>A Lab card's body: fill, frame, white focus. Everything on it dims to 70% once it's unlocked.</summary>
    private static void LabFrame(UiCanvas c, Rect2 r, bool on) => Ui.Box(c, r, Ui.Card, on ? Ui.Focus : Ui.CardLine, on ? FocusW : Hair, RMd);

    private void LabCard(UiCanvas c, Rect2 r, LabEntry e, bool on)
    {
        ContentSet content = Lab!.Content;
        Color txt = Ui.Txt with { A = e.State == LabState.Unlocked ? 0.7f : 1f };
        LabFrame(c, r, on);
        float x = r.Position.X + S3, w = r.Size.X - 2 * S3, y = r.Position.Y + S2, right = r.End.X - S3;
        // Name (≤ 2 lines, stepping down; never "…": F5), then the kind's own badge.
        Ui.Block name = Ui.Layout(e.Display, TLabel, w, 2 * Line(TLabel), Ui.Bold, 2);
        y += Ui.Draw(c, new Vector2(x, y), name, e.State == LabState.Challenge ? Ui.Txt2 : txt, w) + 2;
        float by = r.End.Y - S2 - Line(TNum), mid = by + (Line(TNum) - IconMin) / 2;
        switch (e.Kind)
        {
            case "character":
                if (content.CharacterList.FirstOrDefault(ch => ch.Id == e.Id) is CharacterDef cd)
                    Chip(c, new Vector2(x, y), ChipKind.Family, (content.Role(cd.Role)?.Display ?? "").ToUpperInvariant(), maxW: w);
                break;
            case "weapon":
                IReadOnlyCollection<string> tags = content.Weapon(e.Id).Tags;
                float cx = x + Chip(c, new Vector2(x, y), ChipKind.Family, Ui.ModeWord(tags).ToUpperInvariant(), maxW: w - IconMin - S1) + S1;
                Ui.Element(c, tags.FirstOrDefault(t => content.ElementForTag(t) != null), new Vector2(cx, y + (ChipH - IconMin) / 2), IconMin);
                break;
            case "mutation": Chip(c, new Vector2(x, y), ChipKind.Family, KindWord(content, e), maxW: w); break;
            case "item":
                int rarity = content.Item(e.Id).Rarity;
                for (int k = 0; k < rarity; k++) c.DrawCircle(new Vector2(x + 6 + k * 16, y + ChipH / 2), 5, txt);
                break;
        }
        y += ChipH + S1;
        // The picture fills what's left (96 px at 100%; smaller at 130%, §20.7.4).
        float ph = MathF.Min(96, by - S1 - y);
        if (ph > 24) Picture(c, e, new Rect2(r.GetCenter().X - ph / 2, y + (by - S1 - y - ph) / 2, ph, ph), txt);
        // Bottom row: the state in a glyph and words (never colour alone).
        void State(string glyph, string words, int size, Color col)
        {
            Ui.Draw(c, glyph, new Vector2(x, mid), IconMin, col);
            Ui.TextMid(c, new Vector2(x + IconMin + S1, by), Line(TNum), words, size, col, Ui.Bold, w - IconMin - S1);
        }
        switch (e.State)
        {
            case LabState.Affordable:
                Ui.Draw(c, G.Chip, new Vector2(x + IconMin + S1, mid), IconMin, Ui.Txt);
                Ui.Draw(c, G.Unlock, new Vector2(x, mid), IconMin, Ui.Txt);
                Ui.Text(c, new Vector2(x + 2 * (IconMin + S1), by), e.Cost.ToString(CultureInfo.InvariantCulture), TNum, Ui.Txt, Ui.Bold);
                break;
            case LabState.Short: State(G.Ban, $"need {e.Need.ToString(CultureInfo.InvariantCulture)}", TNum, Ui.Txt2); break;
            case LabState.Challenge:
                string by2 = (e.Challenge is string id ? ChallengeRules.Status(content, LabProfile, id)?.Display : null) ?? "Challenge";
                State(G.Lock, Ui.First(w - IconMin - S1, TMin, Ui.Bold, by2, "Challenge"), TLabel, Ui.Txt);
                break;
            default:
                State(G.Check, "UNLOCKED", TMin, txt);
                if (!e.IsNew && !_labSeenNow.Contains(e.Id)) break;
                float nw = ChipWidth("NEW"), used = IconMin + S1 + Ui.Width("UNLOCKED", TMin, Ui.Bold) + S1;
                Chip(c, new Vector2(right - nw, used + nw <= w ? by + (Line(TNum) - ChipH) / 2 : by - ChipH), ChipKind.Status, "NEW"); // over the row when it doesn't fit beside it
                break;
        }
    }

    private void Picture(UiCanvas c, LabEntry e, Rect2 r, Color col)
    {
        ContentSet content = Lab!.Content;
        switch (e.Kind)
        {
            case "character":
                if (content.CharacterList.FirstOrDefault(ch => ch.Id == e.Id) is CharacterDef cd)
                    SelectScreen.Figure(c, content, cd, r, e.State != LabState.Unlocked);
                break;
            case "weapon": Ui.Draw(c, Ui.ModeIcon(content.Weapon(e.Id).Tags), r.Position + r.Size * 0.15f, r.Size.X * 0.7f, col); break;
            case "mutation": Ui.Draw(c, Ui.PictureOf(content.Mutation(e.Id)), r.Position + r.Size * 0.15f, r.Size.X * 0.7f, col); break;
            case "item": Ui.Draw(c, Ui.PictureOf(content.Item(e.Id)), r.Position + r.Size * 0.15f, r.Size.X * 0.7f, col); break;
            default: Ui.Draw(c, G.Item, r.Position + r.Size * 0.15f, r.Size.X * 0.7f, col); break;
        }
    }

    /// <summary>A character's, weapon's, mutation's or item's words from data (the Lab's and the codex's pane; §20.5): never fusion partners.</summary>
    private static List<string> EntryBody(ContentSet content, string entry)
    {
        var lines = new List<string>();
        switch (LabRules.KindOf(entry))
        {
            case "character":
                CharacterDef cd = content.Character(entry);
                if (cd.Rule.Length > 0) lines.Add(cd.Rule);
                if (cd.Description.Length > 0) lines.Add(cd.Description);
                lines.Add("Starts with " + string.Join(", ", cd.StartingWeapons.Where(content.HasWeapon).Select(w => content.Weapon(w).Display))
                    + (cd.StartingAny ? ", or any weapon you've unlocked" : cd.StartingChoices.Length > 0 ? " or " + string.Join(", ", cd.StartingChoices.Where(content.HasWeapon).Select(w => content.Weapon(w).Display)) : ""));
                foreach (MutationDef m in content.MutationList.Where(m => m.Exclusive == entry)) lines.Add($"Own {(m.Kind == MutationKind.Serum ? "serum" : "implant")}: {m.Display}");
                break;
            case "weapon":
                WeaponDef wd = content.Weapon(entry);
                if (wd.Description.Length > 0) lines.Add(wd.Description);
                lines.Add($"{Ui.ModeWord(wd.Tags)} · {Ui.Reach(content, wd.Tags)} · {Ui.FamilyWord(content, wd.Tags)}");
                if (Ui.FamilyLine(content, wd.Tags) is { Length: > 0 } fl) lines.Add(fl);
                break;
            case "mutation":
                MutationDef md = content.Mutation(entry);
                if (md.Description.Length > 0) lines.Add(md.Description);
                string strain = content.StrainList.FirstOrDefault(s => s.Id == md.Strain || s.Tag == md.Strain)?.Display ?? "";
                lines.Add(md.Kind == MutationKind.Serum ? $"Serum · {strain} strain" : $"Implant ({Ui.SlotWord(md.Slot).ToLowerInvariant()}) · {strain} strain");
                break;
            case "item":
                ItemDef id = content.Item(entry);
                if (id.Description.Length > 0) lines.Add(id.Description);
                lines.Add($"Rarity {id.Rarity.ToString(CultureInfo.InvariantCulture)}");
                break;
        }
        return lines;
    }

    /// <summary>
    /// The pane's top: name, kind, an optional picture; then the wrapped body in the room above <paramref name="bottom"/>, paged by Ⓨ
    /// (dots by the name). <paramref name="big"/>: the picture's largest size. Returns the y under the body, the same on every page.
    /// </summary>
    private float PaneBody(UiCanvas c, Rect2 pane, string title, string kind, Action<Rect2>? picture, IEnumerable<string> paragraphs, float bottom, float big = 128)
    {
        float x = pane.Position.X + S4, w = pane.Size.X - 2 * S4, y = pane.Position.Y + S3;
        float nameY = y;
        y += Line(TNum);
        y += Caps(c, new Vector2(x, y), kind, w) + S2;
        var wrapped = paragraphs.SelectMany(p => Ui.Wrap(p, TBody, w)).ToList();
        if (picture != null)
        {
            float ps = MathF.Min(big, bottom - y - S2 - Math.Min(6, wrapped.Count) * Line(TBody));
            if (ps >= 64) { picture(new Rect2(x, y, ps, ps)); y += ps + S2; }
        }
        int perPage = Math.Max(1, (int)((bottom - y) / Line(TBody)));
        int pages = Math.Max(1, (wrapped.Count + perPage - 1) / perPage);
        if (_panePage >= pages) _panePage = 0; // Y cycles through the pane's pages
        float dots = pages > 1 ? pages * 16 + S2 : 0;
        Ui.Text(c, new Vector2(x, nameY), title.ToUpperInvariant(), TNum, Ui.Txt, Ui.Bold, w - dots);
        if (pages > 1)
        {
            PageDots(c, new Vector2(pane.End.X - S4 - dots + S2, nameY + (Line(TNum) - 12) / 2), _panePage, pages);
            _hits.Add((new Rect2(pane.End.X - 90, pane.Position.Y + 6, 84, 40), LabPaneHit, 0));
        }
        float ly = y;
        foreach (string line in wrapped.Skip(_panePage * perPage).Take(perPage))
        {
            Ui.Text(c, new Vector2(x, ly), line, TBody, Ui.Txt);
            ly += Line(TBody);
        }
        return y + Math.Min(perPage, wrapped.Count) * Line(TBody);
    }

    private void LabPane(UiCanvas c, Rect2 pane, LabEntry e, bool ro)
    {
        ContentSet content = Lab!.Content;
        ProfileData profile = LabProfile;
        float x = pane.Position.X + S4, w = pane.Size.X - 2 * S4, end = pane.End.Y - S4;
        string kind = KindWord(content, e);
        if (e.Kind == "character" && content.CharacterList.FirstOrDefault(ch => ch.Id == e.Id) is CharacterDef cd)
            kind += " · " + (content.Role(cd.Role)?.Display ?? "").ToUpperInvariant();
        float Body(float below) => PaneBody(c, pane, e.Display, kind, r => Picture(c, e, r, Ui.Txt), EntryBody(content, e.Id), end - below - S3) + S3;
        void Lead(float y, string glyph, string words)
        {
            Ui.Draw(c, glyph, new Vector2(x, y + (Line(TBody) - IconMin) / 2), IconMin, Ui.Txt);
            Ui.Text(c, new Vector2(x + IconMin + S1, y), words, TBody, Ui.Txt, Ui.Bold, w - IconMin - S1);
        }
        switch (e.State)
        {
            case LabState.Affordable or LabState.Short:
                float bh = MathF.Max(56, HoldH);
                var button = new Rect2(x, end - bh, w, bh);
                float y = Body(bh + S3 + Line(TBody));
                string cost = e.Cost.ToString(CultureInfo.InvariantCulture), have = profile.ResearchData.ToString(CultureInfo.InvariantCulture);
                Lead(y, G.Chip, $"{cost} · You have {have}" + (e.State == LabState.Affordable ? $" → {(profile.ResearchData - e.Cost).ToString(CultureInfo.InvariantCulture)}" : ""));
                if (ro) TankRow(c, button, LabRules.Reason(BuyStatus.ReadOnly, 0), disabled: true);
                else if (e.State == LabState.Short) TankRow(c, button, $"Need {e.Need.ToString(CultureInfo.InvariantCulture)} more research data", disabled: true);
                else
                {
                    HoldButton(c, button, Ui.First(w - 2 * (TankCap(bh) + S2) - 26 - S2 - S1 - Ui.Width("press again", TMin), TLabel, Ui.Bold, "Unlock " + e.Display, "Unlock"), _hold, _tapAt > 0, irreversible: false, focus: _time >= _labGuardUntil, Kb, glass: true);
                    _hits.Add((button, LabUnlockHit, 0));
                }
                break;
            case LabState.Challenge:
                ChallengeStatus? cs = e.Challenge is string ch ? ChallengeRules.Status(content, profile, ch) : null;
                Ui.Block what = Ui.Layout(cs?.Description ?? "", TBody, w, 3 * Line(TBody), null, 3);
                float ph = cs != null ? ProgressH(cs) : 0, cy = Body(Line(TBody) * 2 + S1 + what.Height + S2 + ph);
                Lead(cy, G.Star, "Unlocked by a challenge:");
                cy += Line(TBody);
                Ui.Text(c, new Vector2(x, cy), cs?.Display ?? e.Challenge ?? "?", TBody, Ui.Txt, Ui.Bold, w);
                cy += Line(TBody) + S1;
                if (cs == null) break;
                cy += Ui.Draw(c, new Vector2(x, cy), what, Ui.Txt2, w) + S2;
                ProgressLine(c, new Vector2(x, cy), w, cs);
                break;
            default:
                Ui.Block use = Ui.Layout(e.Kind == "character" ? "Pick it in character select" : "In shops and level-ups from your next run", TBody, w, 2 * Line(TBody), null, 2);
                float uy = Body(Line(TBody) + S1 + use.Height);
                Lead(uy, G.Check, "Unlocked");
                Ui.Draw(c, new Vector2(x, uy + Line(TBody) + S1), use, Ui.Txt2, w);
                break;
        }
    }

    private static bool HasMeter(ChallengeStatus cs) => !cs.Completed && cs.Attempted && cs.Evaluable;

    private static float ProgressH(ChallengeStatus cs) => Line(TMin) + (HasMeter(cs) ? 8 + S1 : 0);

    /// <summary>A challenge's progress: a meter over the plug-in's text ("Best: Cryo 1/2"), "Not attempted yet" with no meter, or ✔ Completed.</summary>
    private static void ProgressLine(CanvasItem c, Vector2 p, float w, ChallengeStatus cs)
    {
        if (cs.Completed)
        {
            Ui.Draw(c, G.Check, p + new Vector2(0, (Line(TMin) - IconMin) / 2), IconMin, Ui.Txt);
            Ui.Text(c, p + new Vector2(IconMin + S1, 0), "COMPLETED", TMin, Ui.Txt, Ui.Bold);
            return;
        }
        if (HasMeter(cs))
        {
            Meter(c, new Rect2(p, new Vector2(w, 8)), cs.Progress.Target > 0 ? cs.Progress.Current / (float)cs.Progress.Target : 0f, Ui.Txt);
            p.Y += 8 + S1;
        }
        Ui.Text(c, p, cs.Text, TMin, HasMeter(cs) ? Ui.Txt : Ui.Txt2, HasMeter(cs) ? Ui.Bold : null, w);
    }

    private void ChallengeCard(UiCanvas c, Rect2 r, ChallengeStatus cs, bool on)
    {
        ContentSet content = Lab!.Content;
        float a = cs.Completed ? 0.7f : 1f;
        LabFrame(c, r, on);
        float x = r.Position.X + S3, w = r.Size.X - 2 * S3, y = r.Position.Y + S2, by = r.End.Y - S2 - ProgressH(cs);
        y += Ui.Draw(c, new Vector2(x, y), Ui.Layout(cs.Display, TLabel, w, 2 * Line(TLabel), Ui.Bold, 2), Ui.Txt with { A = a }, w) + S1;
        // What it unlocks, wrapped into the room above the progress (F5).
        string[] rewards = [.. content.UnlockedBy(cs.Id).Select(id => UnlockRules.Display(content, id))];
        if (rewards.Length > 0) TextBlock(c, new Rect2(x, y, w, by - S1 - y), "Unlocks " + string.Join(", ", rewards), TMin, Ui.Txt2 with { A = a });
        ProgressLine(c, new Vector2(x, by), w, cs);
    }

    private void ChallengePane(UiCanvas c, Rect2 pane, ChallengeStatus cs)
    {
        ContentSet content = Lab!.Content;
        var body = new List<string> { cs.Description, "Checked at the end of each run, win or lose." };
        foreach (string id in content.UnlockedBy(cs.Id)) body.Add("Reward: " + UnlockRules.UnlockLine(content, id).Replace(" unlocked", "", StringComparison.Ordinal));
        float y = PaneBody(c, pane, cs.Display, "CHALLENGE", null, body, pane.End.Y - S4 - ProgressH(cs) - S3) + S3;
        ProgressLine(c, new Vector2(pane.Position.X + S4, y), pane.Size.X - 2 * S4, cs);
    }
}
