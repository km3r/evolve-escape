using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Evolve.Core.Content;
using Evolve.Core.Profile;
using Godot;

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

    private int _labTab, _labCard, _labPane;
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
        _page = Page.Lab;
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
        _labPane = 0;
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

    /// <summary>✥ on the 3 × 2 grid; past the right / left edge of a row = the next / previous page (no wrap at the ends).</summary>
    private void MoveLabCard(int dx, int dy)
    {
        if (LabCount == 0) return;
        int page = LabPageOf, local = _labCard % LabPerPage, col = local % 3, row = local / 3;
        int onPage = Math.Min(LabPerPage, LabCount - page * LabPerPage);
        if (dy != 0)
        {
            int target = (row + dy) * 3 + col;
            if (row + dy is >= 0 and <= 1 && target < onPage) FocusLabCard(page * LabPerPage + target);
            else if (row + dy == 1 && onPage > 3) FocusLabCard(page * LabPerPage + onPage - 1); // the lower row is shorter
            return;
        }
        if (dx > 0 && (col == 2 || local + 1 >= onPage))
        {
            if (page + 1 < LabPages) FocusLabCard(Math.Min(LabCount - 1, (page + 1) * LabPerPage + row * 3));
            return;
        }
        if (dx < 0 && col == 0)
        {
            if (page > 0) FocusLabCard((page - 1) * LabPerPage + row * 3 + 2);
            return;
        }
        FocusLabCard(_labCard + dx);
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

    private bool LabHoldTarget => _page == Page.Lab && !LabReadOnly && _time >= _labGuardUntil && FocusedEntry is { State: LabState.Affordable };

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
        else if (e.Pressed(Btn.Y)) _labPane++;
        else if (e.Pressed(Btn.A)) LabConfirm(e);
        else if (back) Back();
    }

    private void LabMouse(int item, int dir, bool click)
    {
        if (item >= 0 && item < LabTabHit && item != _labCard) FocusLabCard(item); // hover focuses a card
        if (!click) return;
        if (item >= LabTabHit && item < LabUnlockHit) { _labTab = item - LabTabHit; _labCard = -1; FocusLabCard(0); }
        else if (item == LabUnlockHit) { LabConfirm(null); _mouseHoldItem = LabUnlockHit; }
        else if (item == LabPaneHit) _labPane++;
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
        Check(Shown.Contains(ItemLab) && Array.IndexOf(Shown, ItemLab) == 1); // PLAY · LAB · …
        Run("down A");
        Check(_page == Page.Lab && _labTab == 0 && _labOrder.Length == LabTabs);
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
        Check(_page == Page.Main && _focus == ItemLab);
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

    private static readonly Vector2[] CardPos = [new(38, 160), new(282, 160), new(526, 160), new(38, 408), new(282, 408), new(526, 408)];
    private const float CardW = 232, CardH = 236, PaneLX = 782, PaneLW = 460;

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
        Ui.Draw(c, Icon.Chip, pos + new Vector2(0, (Ui.Body.GetHeight(Ui.Scaled(size)) - s) * 0.5f), s, col);
        return s + 6 + Ui.Text(c, pos + new Vector2(s + 6, 0), text, size, col, f);
    }

    private void PaintLab(UiCanvas c)
    {
        ContentSet content = Lab!.Content;
        ProfileData profile = LabProfile;
        bool ro = LabReadOnly;
        Ui.Text(c, new Vector2(38, 24), "THE LAB", 36, Ui.Txt, Ui.Bold);
        string total = $"{LabTotalShown().ToString(CultureInfo.InvariantCulture)} research data" + (ro ? " (read-only)" : "");
        float tw = Ui.Width(total, 30, Ui.Bold) + 33;
        Research(c, new Vector2(1242 - tw, 28), total, 30, Ui.Txt, Ui.Bold);
        c.DrawLine(new Vector2(38, 88), new Vector2(1242, 88), Ui.Rule, 1);

        // Tabs, x 38–758: label + locked count, or ✔ when everything in it is unlocked.
        IReadOnlyList<LabTab> catalog = LabRules.Catalog(content, profile);
        var labels = new List<(string Text, bool Done)>();
        for (int t = 0; t < LabTabs; t++)
        {
            int locked = t < LabRules.Kinds.Count ? catalog[t].Locked : _labOrder[t].Count(id => ChallengeRules.Status(content, profile, id) is { Completed: false });
            labels.Add(((t < LabRules.Kinds.Count ? TabWord(LabRules.Kinds[t]) : "CHALLENGES") + (locked > 0 ? " " + locked.ToString(CultureInfo.InvariantCulture) : ""), locked == 0));
        }
        // The tab row has 720 px: gaps tighten first, then the labels keep their 100% size (Ui.Text steps back to fit).
        float pad = 14, gap = 8, x = 38;
        Func<string, int, Font, float> width = Ui.Width;
        float Need() => labels.Sum(l => width(l.Text, 22, Ui.Bold) + 2 * pad + (l.Done ? 22 : 0)) + gap * (labels.Count - 1);
        if (Need() > 720) { pad = 8; gap = 4; }
        if (Need() > 720) width = Ui.BaseWidth;
        for (int t = 0; t < LabTabs; t++)
        {
            float w = width(labels[t].Text, 22, Ui.Bold) + 2 * pad + (labels[t].Done ? 22 : 0);
            var r = new Rect2(x, 100, w, 44);
            bool on = t == _labTab;
            if (on) Ui.Box(c, r, Ui.Card, Ui.Txt, 2, 6);
            else Ui.Frame(c, r, Ui.Rule, 1, 6);
            float tx = x + pad + Ui.TextMid(c, new Vector2(x + pad, 100), 44, labels[t].Text, 22, on ? Ui.Txt : Ui.Txt2, Ui.Bold, w - 2 * pad - (labels[t].Done ? 22 : 0) + 1);
            if (labels[t].Done) Ui.Draw(c, Icon.Check, new Vector2(tx + 4, 112), 18, on ? Ui.Txt : Ui.Txt2);
            _hits.Add((r, LabTabHit + t, 0));
            x += w + gap;
        }

        // Cards, 6 a page.
        int page = LabPageOf;
        for (int k = 0; k < LabPerPage; k++)
        {
            int i = page * LabPerPage + k;
            if (i >= LabCount) break;
            var r = new Rect2(CardPos[k], new Vector2(CardW, CardH));
            _hits.Add((r, i, 0));
            if (OnChallenges) ChallengeCard(c, r, ChallengeAt(i)!, i == _labCard);
            else if (LabEntryAt(_labTab, i) is LabEntry e) LabCard(c, r, e, i == _labCard);
        }
        if (LabCount == 0) Ui.Text(c, new Vector2(38, 260), "Nothing to unlock here.", 24, Ui.Off, null, 720, HorizontalAlignment.Center);
        // Pager "◀ 1 / 2 ▶" at y 652 (one page: "1 / 1" in Off).
        string pg = $"{page + 1} / {LabPages}";
        float pw = Ui.Width(pg, 22);
        float px = 398 - pw / 2;
        Color pc = LabPages > 1 ? Ui.Txt2 : Ui.Off;
        Ui.Text(c, new Vector2(px, 652), pg, 22, pc);
        float my = 652 + Ui.Body.GetHeight(Ui.Scaled(22)) / 2;
        Arrow(c, new Vector2(px - 26, my), -1, page > 0 ? Ui.Txt : Ui.Off);
        Arrow(c, new Vector2(px + pw + 26, my), +1, page + 1 < LabPages ? Ui.Txt : Ui.Off);
        _hits.Add((new Rect2(px - 48, 644, 44, 36), -1, -1));
        _hits.Add((new Rect2(px + pw + 4, 644, 44, 36), -1, +1));

        // The detail pane.
        var pane = new Rect2(PaneLX, 100, PaneLW, 600);
        Ui.Box(c, pane, Ui.Panel, Ui.Rule, 1, 6);
        if (OnChallenges) { if (ChallengeAt(_labCard) is ChallengeStatus cs) ChallengePane(c, pane, cs); }
        else if (FocusedEntry is LabEntry fe) LabPane(c, pane, fe, ro);

        Ui.Text(c, new Vector2(38, 708), profile.ResearchData == 0 && profile.ResearchEarnedTotal == 0
            ? "Every run earns research data, win or lose: fights cleared, bosses down, and the outcome."
            : "Every run earns research data, win or lose. Unlocks add options, never power.", 22, Ui.Txt2, null, 1204);
        bool canBuy = !ro && FocusedEntry is { State: LabState.Affordable };
        var hints = new List<(string, string)>();
        if (canBuy) hints.Add(("hold A", "Unlock"));
        hints.AddRange([("↑↓◀▶", "Move"), ("LB", ""), ("RB", "Tab"), ("Y", "More"), ("B", "Back")]);
        float chipsX = LabDeviceChips(c, 744);
        Ui.Hints(c, new Vector2(38, 744), 32, hints, Kb, 24, chipsX - 16);
        _hits.Add((new Rect2(38, 744, 400, 32), -2, 0));
    }

    /// <summary>The connected devices, small, right of the hint bar (any of them drives the Lab, Q-105). Returns the left x.</summary>
    private float LabDeviceChips(UiCanvas c, float y)
    {
        float x = 1242;
        foreach (Evolve.Core.Input.DeviceId d in _devices.OrderBy(d => d.Kind == Evolve.Core.Input.DeviceKind.KeyboardMouse ? 99 : d.Index).Reverse())
        {
            x -= 40;
            Ui.Box(c, new Rect2(x, y, 34, 32), Ui.Card, Ui.CardLine, 1, 5);
            DeviceIcon(c, new Vector2(x + 4, y + 6), d.Kind == Evolve.Core.Input.DeviceKind.KeyboardMouse);
        }
        return x;
    }

    private void LabCard(UiCanvas c, Rect2 r, LabEntry e, bool on)
    {
        ContentSet content = Lab!.Content;
        float a = e.State == LabState.Unlocked ? 0.7f : 1f;
        Color txt = Ui.Txt with { A = a }, txt2 = Ui.Txt2 with { A = a };
        Ui.Box(c, r, on ? Ui.Card : Ui.Tile, on ? Ui.Txt : Ui.CardLine, on ? 2 : 1, 8);
        Vector2 p = r.Position;
        // Top-left: the kind's own badge.
        switch (e.Kind)
        {
            case "character":
                if (content.CharacterList.FirstOrDefault(ch => ch.Id == e.Id) is CharacterDef cd)
                    Ui.Text(c, p + new Vector2(12, 10), (content.Role(cd.Role)?.Display ?? "").ToUpperInvariant(), 22, txt2, Ui.Bold, 140);
                break;
            case "weapon":
                WeaponDef wd = content.Weapon(e.Id);
                Ui.Draw(c, Ui.ModeIcon(wd.Tags), p + new Vector2(12, 12), 24, txt);
                Ui.Element(c, wd.Tags.FirstOrDefault(t => content.ElementForTag(t) != null), p + new Vector2(42, 12), 24);
                break;
            case "mutation":
                Ui.Draw(c, content.Mutation(e.Id).Kind == MutationKind.Serum ? Icon.Serum : Icon.Implant, p + new Vector2(12, 12), 24, txt);
                break;
            case "item":
                int rarity = content.Item(e.Id).Rarity;
                for (int k = 0; k < rarity; k++) c.DrawCircle(p + new Vector2(20 + k * 14, 24), 5, txt);
                break;
        }
        // Top-right: the state glyph; NEW chip under it.
        Icon glyph = e.State switch { LabState.Affordable => Icon.Unlock, LabState.Unlocked => Icon.Check, LabState.Challenge => Icon.Flag, _ => Icon.Lock };
        Ui.Draw(c, glyph, p + new Vector2(CardW - 38, 10), 26, e.State == LabState.Short ? Ui.Txt2 : txt);
        if (e.IsNew || _labSeenNow.Contains(e.Id)) NewChip(c, new Vector2(p.X + CardW - 12, p.Y + 42));
        // Bottom row, name (≤ 2 lines) above it, the picture fills what's left (96 px at 100%; smaller at 130%, §20.7.4).
        float by = r.End.Y - 8 - Ui.LineH(24);
        List<string> name = Ui.Wrap(e.Display, 26, CardW - 24, 2, Ui.Bold);
        float ny = by - 4 - name.Count * Ui.LineH(26);
        float picH = Math.Clamp(ny - 4 - (p.Y + 40), 40, 96);
        Picture(c, e, new Rect2(p + new Vector2(CardW / 2 - picH / 2, 40), new Vector2(picH, picH)), txt);
        foreach (string line in name)
        {
            Ui.Text(c, new Vector2(p.X + 12, ny), line, 26, txt, Ui.Bold, CardW - 24);
            ny += Ui.LineH(26);
        }
        // Bottom row: price + state, in words and glyphs (never colour alone).
        switch (e.State)
        {
            case LabState.Affordable:
                Research(c, new Vector2(p.X + 12, by), e.Cost.ToString(CultureInfo.InvariantCulture), 24, Ui.Txt, Ui.Bold);
                Ui.Draw(c, Icon.Unlock, new Vector2(r.End.X - 34, by + 2), 22, Ui.Txt);
                break;
            case LabState.Short:
                Research(c, new Vector2(p.X + 12, by), e.Cost.ToString(CultureInfo.InvariantCulture), 24, Ui.Txt2, Ui.Bold);
                string need = $"need {e.Need.ToString(CultureInfo.InvariantCulture)}";
                Ui.Text(c, new Vector2(r.End.X - 12 - Ui.Width(need, 22), by + 2), need, 22, Ui.Off);
                break;
            case LabState.Challenge:
                Ui.Draw(c, Icon.Flag, new Vector2(p.X + 12, by + 2), 22, Ui.Txt2);
                Ui.Text(c, new Vector2(p.X + 40, by), "Challenge", 24, Ui.Txt2);
                break;
            default:
                Ui.Draw(c, Icon.Check, new Vector2(p.X + 12, by + 3), 22, txt2);
                Ui.Text(c, new Vector2(p.X + 40, by), "UNLOCKED", 24, txt2, Ui.Bold);
                break;
        }
    }

    private static void NewChip(CanvasItem c, Vector2 topRight)
    {
        float w = Ui.Width("NEW", 22, Ui.Bold) + 14, h = Ui.LineH(22) + 2;
        var r = new Rect2(topRight.X - w, topRight.Y, w, h);
        Ui.Box(c, r, Ui.Card, Ui.Txt, 1, 4);
        Ui.TextMid(c, r.Position, h, "NEW", 22, Ui.Txt, Ui.Bold, w, HorizontalAlignment.Center);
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
            case "mutation": Ui.Draw(c, content.Mutation(e.Id).Kind == MutationKind.Serum ? Icon.Serum : Icon.Implant, r.Position + r.Size * 0.15f, r.Size.X * 0.7f, col); break;
            default: Ui.Draw(c, Icon.Item, r.Position + r.Size * 0.15f, r.Size.X * 0.7f, col); break;
        }
    }

    /// <summary>The pane body from data (§20.5): never fusion partners (recipes stay discovered, not listed).</summary>
    private List<string> LabBody(LabEntry e)
    {
        ContentSet content = Lab!.Content;
        var lines = new List<string>();
        switch (e.Kind)
        {
            case "character":
                CharacterDef cd = content.CharacterList.First(ch => ch.Id == e.Id);
                if (cd.Rule.Length > 0) lines.Add(cd.Rule);
                if (cd.Description.Length > 0) lines.Add(cd.Description);
                lines.Add("Starts with " + string.Join(", ", cd.StartingWeapons.Where(content.HasWeapon).Select(w => content.Weapon(w).Display)));
                foreach (MutationDef m in content.MutationList.Where(m => m.Exclusive == e.Id)) lines.Add($"Own implant: {m.Display}");
                break;
            case "weapon":
                WeaponDef wd = content.Weapon(e.Id);
                if (wd.Description.Length > 0) lines.Add(wd.Description);
                lines.Add($"{Ui.ModeWord(wd.Tags)} · {Ui.Reach(content, wd.Tags)} · {Ui.FamilyWord(content, wd.Tags)}");
                if (Ui.FamilyLine(content, wd.Tags) is { Length: > 0 } fl) lines.Add(fl);
                break;
            case "mutation":
                MutationDef md = content.Mutation(e.Id);
                if (md.Description.Length > 0) lines.Add(md.Description);
                string strain = content.StrainList.FirstOrDefault(s => s.Id == md.Strain || s.Tag == md.Strain)?.Display ?? "";
                lines.Add(md.Kind == MutationKind.Serum ? $"Serum · {strain} strain" : $"Implant ({Ui.SlotWord(md.Slot).ToLowerInvariant()}) · {strain} strain");
                break;
            case "item":
                ItemDef id = content.Item(e.Id);
                if (id.Description.Length > 0) lines.Add(id.Description);
                lines.Add($"Rarity {id.Rarity.ToString(CultureInfo.InvariantCulture)}");
                break;
        }
        return lines;
    }

    /// <summary>Wrapped body lines paged at <paramref name="perPage"/>; the Y page count is drawn top-right of the pane.</summary>
    private float PaneBody(UiCanvas c, Rect2 pane, IEnumerable<string> paragraphs, float y, int perPage)
    {
        var wrapped = paragraphs.SelectMany(p => Ui.Wrap(p, 24, pane.Size.X - 32)).ToList();
        int pages = Math.Max(1, (wrapped.Count + perPage - 1) / perPage);
        if (_labPane >= pages) _labPane = 0; // Y cycles through the pane's pages
        if (pages > 1)
        {
            string n = $"{_labPane + 1} / {pages}";
            Ui.Text(c, new Vector2(pane.End.X - 16 - Ui.Width(n, 22), pane.Position.Y + 14), n, 22, Ui.Txt2);
            _hits.Add((new Rect2(pane.End.X - 90, pane.Position.Y + 6, 84, 40), LabPaneHit, 0));
        }
        foreach (string line in wrapped.Skip(_labPane * perPage).Take(perPage))
        {
            Ui.Text(c, new Vector2(pane.Position.X + 16, y), line, 24, Ui.Txt2);
            y += Ui.LineH(24);
        }
        return y;
    }

    private void LabPane(UiCanvas c, Rect2 pane, LabEntry e, bool ro)
    {
        ContentSet content = Lab!.Content;
        ProfileData profile = LabProfile;
        float x = pane.Position.X + 16, w = pane.Size.X - 32;
        Ui.Text(c, new Vector2(x, pane.Position.Y + 12), e.Display.ToUpperInvariant(), 30, Ui.Txt, Ui.Bold, w - 70);
        string kind = KindWord(content, e);
        if (e.Kind == "character" && content.CharacterList.FirstOrDefault(ch => ch.Id == e.Id) is CharacterDef cd)
            kind += " · " + (content.Role(cd.Role)?.Display ?? "").ToUpperInvariant();
        Ui.Text(c, new Vector2(x, pane.Position.Y + 12 + Ui.LineH(30)), kind, 22, Ui.Txt2, null, w);
        Picture(c, e, new Rect2(pane.GetCenter().X - 56, pane.Position.Y + 92, 112, 112), Ui.Txt);
        // Body: 6 lines at 100%, 4 at 130% (§20.7.4), Y pages the rest.
        PaneBody(c, pane, LabBody(e), pane.Position.Y + 216, Ui.TextScale > 1.2f ? 4 : 6);
        // The cost block (y 540 / 576 / button 620).
        float cy = 540;
        var button = new Rect2(pane.Position.X + 24, 620, 412, 56);
        switch (e.State)
        {
            case LabState.Affordable or LabState.Short:
                float cx = x + Ui.Text(c, new Vector2(x, cy), "Cost ", 26, Ui.Txt, Ui.Bold);
                Research(c, new Vector2(cx, cy), e.Cost.ToString(CultureInfo.InvariantCulture), 26, Ui.Txt, Ui.Bold);
                string have = e.State == LabState.Affordable
                    ? $"You have {profile.ResearchData.ToString(CultureInfo.InvariantCulture)} → {(profile.ResearchData - e.Cost).ToString(CultureInfo.InvariantCulture)}"
                    : $"You have {profile.ResearchData.ToString(CultureInfo.InvariantCulture)}";
                Ui.Text(c, new Vector2(x, 576), have, 24, Ui.Txt2, null, w);
                if (ro) DisabledButton(c, button, LabRules.Reason(BuyStatus.ReadOnly, 0));
                else if (e.State == LabState.Short) DisabledButton(c, button, $"Need {e.Need.ToString(CultureInfo.InvariantCulture)} more research data");
                else
                {
                    bool live = _time >= _labGuardUntil;
                    Ui.Box(c, button, Ui.Card, live ? Ui.Txt : Ui.Rule, 2, 6);
                    bool again = _tapAt > 0;
                    float bx = button.Position.X + 16;
                    if (again)
                    {
                        bx += Ui.TextMid(c, new Vector2(bx, button.Position.Y), 56, "Press ", 24, Ui.Txt) + 4;
                        bx += Ui.Button(c, new Vector2(bx, button.Position.Y + 14), "A", Kb, 28) + 6;
                        Ui.TextMid(c, new Vector2(bx, button.Position.Y), 56, "again to unlock", 24, Ui.Txt);
                    }
                    else
                    {
                        bx += Ui.TextMid(c, new Vector2(bx, button.Position.Y), 56, "UNLOCK", 26, Ui.Txt, Ui.Bold) + 16;
                        bx += Ui.TextMid(c, new Vector2(bx, button.Position.Y), 56, "hold", 22, Ui.Txt2) + 6;
                        Ui.Button(c, new Vector2(bx, button.Position.Y + 14), "A", Kb, 28);
                    }
                    RingAt(c, new Vector2(button.End.X - 28, button.Position.Y + 28), Ring);
                    _hits.Add((button, LabUnlockHit, 0));
                }
                break;
            case LabState.Challenge:
                ChallengeStatus? cs = e.Challenge is string ch ? ChallengeRules.Status(content, profile, ch) : null;
                Ui.Draw(c, Icon.Flag, new Vector2(x, cy + 4), 22, Ui.Txt);
                Ui.Text(c, new Vector2(x + 30, cy), "Unlocked by a challenge: " + (cs?.Display ?? e.Challenge ?? "?"), 24, Ui.Txt, Ui.Bold, w - 30);
                float y = cy + Ui.LineH(24) + 4;
                if (cs != null)
                {
                    foreach (string line in Ui.Wrap(cs.Description, 22, w, 2)) { Ui.Text(c, new Vector2(x, y), line, 22, Ui.Txt2); y += Ui.LineH(22); }
                    ProgressLine(c, new Vector2(x, Math.Max(y + 6, 650)), w, cs);
                }
                break;
            default:
                Ui.Draw(c, Icon.Check, new Vector2(x, cy + 4), 24, Ui.Txt);
                Ui.Text(c, new Vector2(x + 32, cy), "Unlocked", 26, Ui.Txt, Ui.Bold);
                float uy = 576;
                foreach (string line in Ui.Wrap(e.Kind == "character" ? "Pick it in character select" : "In shops and level-ups from your next run", 24, w, 2))
                { Ui.Text(c, new Vector2(x, uy), line, 24, Ui.Txt2); uy += Ui.LineH(24); }
                break;
        }
    }

    private static void DisabledButton(CanvasItem c, Rect2 b, string text)
    {
        Ui.Box(c, b, Colors.Transparent, Ui.Rule, 1, 6);
        Ui.TextMid(c, b.Position + new Vector2(16, 0), b.Size.Y, text, 24, Ui.Off, null, b.Size.X - 32);
    }

    /// <summary>A challenge's progress: bar + the plug-in's text ("Best: Cryo 1/2"), or "Not attempted yet" with no bar.</summary>
    private static void ProgressLine(CanvasItem c, Vector2 p, float w, ChallengeStatus cs)
    {
        if (cs.Completed)
        {
            Ui.Draw(c, Icon.Check, p + new Vector2(0, 3), 22, Ui.Txt);
            Ui.Text(c, p + new Vector2(28, 0), "Completed", 24, Ui.Txt, Ui.Bold);
            return;
        }
        if (!cs.Attempted || !cs.Evaluable) { Ui.Text(c, p, cs.Text, 22, Ui.Txt2, null, w); return; }
        float share = cs.Progress.Target > 0 ? cs.Progress.Current / (float)cs.Progress.Target : 0f;
        Ui.Bar(c, new Rect2(p + new Vector2(0, 8), new Vector2(Math.Min(180, w * 0.45f), 8)), share, Ui.Txt);
        Ui.Text(c, p + new Vector2(Math.Min(180, w * 0.45f) + 12, 0), cs.Text, 22, Ui.Txt2, null, w - Math.Min(180, w * 0.45f) - 12);
    }

    private void ChallengeCard(UiCanvas c, Rect2 r, ChallengeStatus cs, bool on)
    {
        ContentSet content = Lab!.Content;
        float a = cs.Completed ? 0.7f : 1f;
        Color txt = Ui.Txt with { A = a };
        Ui.Box(c, r, on ? Ui.Card : Ui.Tile, on ? Ui.Txt : Ui.CardLine, on ? 2 : 1, 8);
        Vector2 p = r.Position;
        Ui.Draw(c, Icon.Flag, p + new Vector2(12, 10), 26, txt);
        Ui.Draw(c, cs.Completed ? Icon.Check : Icon.Lock, p + new Vector2(CardW - 38, 10), 26, txt);
        float ny = p.Y + 48;
        foreach (string line in Ui.Wrap(cs.Display, 26, CardW - 24, 2, Ui.Bold)) { Ui.Text(c, new Vector2(p.X + 12, ny), line, 26, txt, Ui.Bold, CardW - 24); ny += Ui.LineH(26); }
        // Reward thumbnails: names of what it unlocks.
        string[] rewards = [.. content.UnlockedBy(cs.Id).Select(id => UnlockRules.Display(content, id))];
        float ry = p.Y + 120;
        if (rewards.Length > 0)
            foreach (string line in Ui.Wrap("Unlocks " + string.Join(", ", rewards), 22, CardW - 24, 2)) { Ui.Text(c, new Vector2(p.X + 12, ry), line, 22, Ui.Txt2 with { A = a }); ry += Ui.LineH(22); }
        ProgressLine(c, new Vector2(p.X + 12, r.End.Y - 8 - Ui.LineH(24)), CardW - 24, cs);
    }

    private void ChallengePane(UiCanvas c, Rect2 pane, ChallengeStatus cs)
    {
        ContentSet content = Lab!.Content;
        float x = pane.Position.X + 16, w = pane.Size.X - 32;
        Ui.Text(c, new Vector2(x, pane.Position.Y + 12), cs.Display.ToUpperInvariant(), 30, Ui.Txt, Ui.Bold, w - 70);
        Ui.Text(c, new Vector2(x, pane.Position.Y + 12 + Ui.LineH(30)), "CHALLENGE", 22, Ui.Txt2);
        var body = new List<string> { cs.Description, "Checked at the end of each run, win or lose." };
        foreach (string id in content.UnlockedBy(cs.Id)) body.Add("Reward: " + UnlockRules.UnlockLine(content, id).Replace(" unlocked", "", StringComparison.Ordinal));
        PaneBody(c, pane, body, pane.Position.Y + 92, Ui.TextScale > 1.2f ? 6 : 9);
        ProgressLine(c, new Vector2(x, 576), w, cs);
    }
}
