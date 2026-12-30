using System.Collections.Generic;
using System.Linq;
using Evolve.Core.Input;
using Evolve.Core.Runs;
using Evolve.Core.Simulation;
using Godot;

namespace Evolve.Client.Ui;

/// <summary>
/// The mouse in the break, for whoever plays on the keyboard; it does nothing in anyone else's panel. Resting on something
/// moves the focus there and a click is Enter on it. The words beside a key can be clicked (Buy, Lock, Sell, every hint),
/// so can the tabs, READY, the request banner, page arrows and steppers. The right button is Back.
/// </summary>
public sealed partial class BreakScreen
{
    // Spots that aren't items of the focus grid. A click on most of them is handled here, not passed on as Enter.
    private const int FrameSpots = 1 << 28, ReadySpot = FrameSpots, BannerSpot = FrameSpots + 1, HoldSpot = FrameSpots + 2, TabSpot = FrameSpots + 100, StepSpot = FrameSpots + 200, PageSpot = FrameSpots + 300, BranchSpot = FrameSpots + 400;

    /// <summary>After a wave the first clicks are still aimed at enemies.</summary>
    private const double MouseGuard = 0.5;

    private readonly MenuMouse _mouse = new();
    private double _mouseFrom;

    // For the self-test (RunMouseCheck).
    internal MenuMouse Mouse => _mouse;
    internal int SectionOf(int p) => _p[p].Section;
    internal string ModalOf(int p) => _p[p].Modal.ToString();
    internal bool BannerOf(int p) => _p[p].Banner;
    internal int ComposeRowOf(int p) => _p[p].ComposeRow;
    internal int AmountOf(int p) => _p[p].GiftAmount;
    internal int CardOf(int p) => _p[p].Focus[_p[p].Section].Col;
    internal static int TabSpotOf(string id) => TabSpot + SectionIndex(id);
    internal const int ReadyButtonSpot = ReadySpot, HoldButtonSpot = HoldSpot, BranchCardSpot = BranchSpot, RequestSpot = BannerSpot, StepperSpot = StepSpot;
    internal static int ItemSpot(string kind, int row, int index) => SpotOf(new Item(System.Enum.Parse<Kind>(kind), index, row, 0, default));

    /// <summary>An item's own number: it means the same thing next frame, whatever was bought or taken in between.</summary>
    private static int SpotOf(Item it) => (int)it.Kind << 22 | (it.Row & 0x7FF) << 11 | it.Index & 0x7FF;

    /// <summary>The slot that plays on the keyboard and mouse, or −1.</summary>
    private int MouseSlot(World w)
    {
        for (int p = 0; p < SimConstants.MaxPlayers; p++)
            if (w.IsActive(p) && DeviceOf(p) is { Kind: DeviceKind.KeyboardMouse }) return p;
        return -1;
    }

    /// <summary>Words that say what a key does, drawn for a keyboard player: a click on them is that key.</summary>
    private static void Tap(bool kb, Rect2 r, string key)
    {
        if (kb) MenuMouse.Painting?.Key(r, key);
    }

    private static void Tap(bool kb, float x0, float x1, float y, float h, string key) => Tap(kb, new Rect2(x0 - 4, y, x1 - x0 + 8, h), key);

    private static void Spot(bool kb, Rect2 r, int spot)
    {
        if (kb) MenuMouse.Painting?.Spot(r, spot);
    }

    /// <summary>The focus grid's places. Body slots are noted where they're drawn (an arm slot is two boxes).</summary>
    private static void ItemSpots(bool kb, List<Item> items)
    {
        foreach (Item it in items)
            if (it.Kind is not Kind.Ready and not Kind.Slot && it.Rect.HasArea()) Spot(kb, it.Rect, SpotOf(it));
    }

    /// <summary>The mouse came to rest or clicked: the focus goes there. Clicks that aren't Enter are done here.</summary>
    private void Point(World w, int p, Panel s)
    {
        bool click = _mouse.Clicked;
        if (!click && !_mouse.Settled) return;
        using var cap = new TextCap(w.Setup.PlayerCount);
        int at = _mouse.Under;
        switch (s.Modal)
        {
            case Modal.Sheet: s.Sheet.Point(_mouse.At); return;
            case Modal.Compose when at is >= StepSpot and < PageSpot:
                (s.ComposeRow, int side) = ((at - StepSpot) / 3, (at - StepSpot) % 3);
                if (!click) return;
                if (side == 1) _mouse.Drop();
                else _mouse.Grab(side == 0 ? "Left" : "Right"); // held, it repeats like the key
                return;
            case not Modal.None: return;
        }
        if (at < 0) return;
        if (at < FrameSpots)
        {
            if (Items(w, p, s.Section, LayoutFor(w, p)).Where(i => SpotOf(i) == at).Cast<Item?>().FirstOrDefault() is not Item to) return;
            s.Banner = false;
            s.Moved = true;
            s.Focus[s.Section] = (to.Row, to.Col);
            return;
        }
        if (!click) return;
        _mouse.Drop();
        s.Moved = true;
        switch (at)
        {
            case ReadySpot: ClickReady(w, p, s); break;
            case BannerSpot: s.Banner = true; break;
            case >= PageSpot and < BranchSpot: TurnPage(w, p, s, (at - PageSpot) / 2, (at - PageSpot) % 2 * 2 - 1); break;
            case >= TabSpot and < StepSpot:
                s.Section = at - TabSpot;
                s.Banner = s.Section == TradeSection && RequestFor(w, p) != null;
                break;
        }
    }

    /// <summary>With something left to do the first click shows the checklist, as RB past the last tab does; the next one is ready.</summary>
    private void ClickReady(World w, int p, Panel s)
    {
        if (w.IsReady(p)) { Send(p, new BreakCommand(p, Ready, Index: 0)); return; }
        bool there = s.Section == ReadySection;
        s.Banner = false;
        GoReady(s);
        if (there || Checks(w, p).Count == 0) Confirm(w, p, s, new Item(Kind.Ready, 0, 0, 0, default));
    }

    /// <summary>BUILD: the next or last page of a list, with the focus on its first box.</summary>
    private void TurnPage(World w, int p, Panel s, int list, int dir)
    {
        if (PageFor(w, p, LayoutFor(w, p)).Lists[list] is not OwnList own || own.Page + dir < 0 || own.Page + dir >= own.Pages) return;
        s.Focus[2] = (FirstRow(list) + (own.Page + dir) * own.PerPage, 0);
    }

    /// <summary>The vote: resting on a branch looks at it, a click votes.</summary>
    private void PointBoard(World w, int p)
    {
        if ((_mouse.Clicked || _mouse.Settled) && _mouse.Under - BranchSpot is var i and >= 0 && i < w.ValidBranches(w.VoteSlot).Count) _boardFocus[p] = i;
    }
}
