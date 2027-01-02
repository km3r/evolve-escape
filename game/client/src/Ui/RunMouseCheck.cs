using System;
using System.Collections.Generic;
using System.Linq;
using Evolve.Core.Input;
using Evolve.Core.Replay;
using Evolve.Core.Runs;
using Evolve.Core.Simulation;
using Evolve.Ui.Router;
using Godot;

namespace Evolve.Client.Ui;

/// <summary>
/// Self-test: a solo keyboard player goes through the break, the vote, the pause menu, its confirm card, BUILDS and the results by mouse alone,
/// clicking what the last frame drew. Yields after each step so the caller can let a frame draw. Also checks that none of
/// it shows a controller's buttons.
/// </summary>
internal static class RunMouseCheck
{
    private const double Dt = 1.0 / 60.0;

    /// <summary>Moves to <paramref name="at"/>, presses for <paramref name="hold"/> seconds, lets go.</summary>
    private static void Click(MenuMouse m, Vector2 at, Action frame, bool right = false, double hold = 0)
    {
        m.Fake = (at + new Vector2(20, 0), false, false); frame();
        m.Fake = (at, false, false); frame();
        m.Fake = (at, !right, right); frame();
        for (double t = 0; t < hold; t += Dt) frame();
        m.Fake = (at, false, false); frame();
    }

    /// <summary>The break at 1–4P with P1 on the keyboard: every section and modal by mouse. <paramref name="s"/>: a break with money, two weapons that fuse and a pick waiting.</summary>
    public static IEnumerable<bool> Break(BreakScreen b, RunSession s, List<string> bad)
    {
        World w = s.World;
        int n = w.Setup.PlayerCount;
        void Frame() => b.Update(w, Dt, _ => default, c => s.Act(c));
        void Want(bool ok, string what) { if (!ok) bad.Add($"break {n}P: {what}"); }
        bool On(int spot, string what, string key = "", bool right = false, double hold = 0)
        {
            if (b.Mouse.Centre(spot, key) is not Vector2 at) { bad.Add($"break {n}P: nothing to click for {what}"); return false; }
            Click(b.Mouse, at, Frame, right, hold);
            return true;
        }
        void RestOn(int spot, string what)
        {
            if (b.Mouse.Centre(spot) is not Vector2 at) { bad.Add($"break {n}P: nothing to rest on for {what}"); return; }
            b.Mouse.Fake = (at + new Vector2(20, 0), false, false); Frame();
            b.Mouse.Fake = (at, false, false);
            for (int i = 0; i < 12; i++) Frame();
        }
        int Shop(int i) => BreakScreen.ItemSpot("ShopCard", 0, i);
        const int Section0 = 0, Shop1 = 1, Build2 = 2;

        // A click left over from the wave does nothing.
        Frame(); yield return true;
        int picks = w.PendingPicks(0).Count;
        On(BreakScreen.ItemSpot("PickCard", 0, 1), "a pick, too early"); yield return true;
        Want(w.PendingPicks(0).Count == picks, "the first click after a wave takes a pick");
        for (int i = 0; i < 60; i++) Frame();

        // PICKS.
        b.Mouse.Fake = (new Vector2(640, 5), false, false); Frame();
        RestOn(BreakScreen.ItemSpot("PickCard", 0, 1), "a pick"); yield return true;
        Want(b.SectionOf(0) == Section0 && b.CardOf(0) == 1, "resting on a pick doesn't look at it");
        Want(w.PendingPicks(0).Count == picks, "resting on a pick takes it");
        On(-1, "Take", "A"); yield return true;
        Want(w.PendingPicks(0).Count == picks - 1, "a click on Take doesn't take it");

        // SHOP: look, lock, buy from the box after crossing the other tiles, buy by clicking the tile, reroll.
        On(BreakScreen.TabSpotOf(Evolve.Ui.Break.SectionIds.Shop), "the SHOP tab"); yield return true;
        Want(b.SectionOf(0) == Shop1, "a click on the SHOP tab doesn't open it");
        int items = Enumerable.Range(0, w.ShopOffers(0).Length).First(i => w.ShopOffers(0)[i] is { Kind: ShopOfferKind.Item });
        int other = Enumerable.Range(0, w.ShopOffers(0).Length).First(i => i != items);
        RestOn(Shop(items), "an offer"); yield return true;
        Want(b.CardOf(0) == items && w.ShopOffers(0)[items] != null, "resting on an offer doesn't look at it (or buys it)");
        On(-1, "Lock", "X"); yield return true;
        Want(w.ShopOffers(0)[items] is { Locked: true }, "a click on Lock doesn't lock");
        On(-1, "Unlock", "X"); yield return true;
        if (b.Mouse.Centre(Shop(other)) is Vector2 cross && b.Mouse.Centre(-1, "A") is Vector2 buy)
        {
            b.Mouse.Fake = (cross, false, false); Frame();
            b.Mouse.Fake = (cross + new Vector2(0, 30), false, false); Frame();
            Click(b.Mouse, buy, Frame); yield return true;
            Want(w.ShopOffers(0)[items] == null && w.ShopOffers(0)[other] != null, "Buy after crossing another offer doesn't buy the one looked at");
        }
        else bad.Add($"break {n}P: no Buy to click");
        On(BreakScreen.ItemSpot("ShopReroll", 1, 0), "Reroll"); yield return true;
        Want(w.ShopOffers(0)[items] != null, "a click on Reroll doesn't reroll");
        items = Enumerable.Range(0, w.ShopOffers(0).Length).First(i => w.ShopOffers(0)[i] is { Kind: ShopOfferKind.Item });
        On(Shop(items), "an offer"); yield return true;
        Want(w.ShopOffers(0)[items] == null, "a click on an offer doesn't buy it");
        RestOn(Shop(Enumerable.Range(0, w.ShopOffers(0).Length).First(i => w.ShopOffers(0)[i] != null)), "an offer"); yield return true;
        On(-1, "Details", "Y"); yield return true;
        Want(b.ModalOf(0) == "Detail", "a click on Details doesn't open it");
        Want(b.Mouse.Centre(BreakScreen.TabSpotOf(Evolve.Ui.Break.SectionIds.Loadout)) == null, "the tabs can be clicked through a card");
        Click(b.Mouse, new Vector2(300, 300), Frame, right: true); yield return true;
        Want(b.ModalOf(0) == "None", "a right-click doesn't close a card");
        On(-1, "Full build", "View"); yield return true;
        Want(b.ModalOf(0) == "Sheet", "a click on Full build doesn't open it");
        On(-1, "Back", "B"); yield return true;
        Want(b.ModalOf(0) == "None", "a click on Back doesn't close the full build");

        // BUILD: a body slot, sell from the box, craft with the hold button.
        On(BreakScreen.TabSpotOf(Evolve.Ui.Break.SectionIds.Loadout), "the BUILD tab"); yield return true;
        RestOn(BreakScreen.ItemSpot("Slot", 1000, 0), "a body slot"); yield return true;
        Want(b.SectionOf(0) == Build2, "a click on the BUILD tab doesn't open it");
        int guns = w.WeaponCount(0);
        RestOn(BreakScreen.ItemSpot("Tile", 0, guns - 1), "the last weapon"); yield return true;
        On(-1, "Sell, a short click", "hold X"); yield return true;
        Want(w.WeaponCount(0) == guns, "a short click on Sell sells");
        On(-1, "Sell", "hold X", hold: 0.7); yield return true;
        Want(w.WeaponCount(0) == guns - 1, "holding Sell doesn't sell");
        On(BreakScreen.ItemSpot("Tile", 0, 1), "a weapon that can fuse"); yield return true;
        Want(b.ModalOf(0) == "Craft", $"a click on a weapon that can fuse doesn't show the craft ({b.ModalOf(0)})");
        On(BreakScreen.HoldButtonSpot, "the craft button, a short click"); yield return true;
        Want(w.WeaponCount(0) == guns - 1, "a short click on the craft button crafts");
        On(BreakScreen.HoldButtonSpot, "the craft button", hold: 0.7); yield return true;
        Want(w.WeaponCount(0) == guns - 2 && b.ModalOf(0) == "None", "holding the craft button doesn't craft");

        // READY: the checklist first, then ready, then not ready.
        On(BreakScreen.ReadyButtonSpot, "READY"); yield return true;
        Want(b.SectionOf(0) == 3 && !w.IsReady(0), "the first click on READY doesn't show what's left");
        On(BreakScreen.ReadyButtonSpot, "READY again"); yield return true;
        Want(w.IsReady(0), "the second click on READY doesn't ready up");
        if (n == 1) yield break; // the wave starts
        On(BreakScreen.ReadyButtonSpot, "READY off"); yield return true;
        Want(!w.IsReady(0), "a click on READY doesn't take it back");
        On(BreakScreen.ItemSpot("Check", 1, 0), "the checklist's first row"); yield return true;
        Want(b.SectionOf(0) != 3, "a click on the checklist goes nowhere");
    }

    /// <summary>The Exchange at 2P+: P1 sends a gift with the composer, then answers P2's by its banner.</summary>
    public static IEnumerable<bool> Trade(BreakScreen b, RunSession s, List<string> bad)
    {
        World w = s.World;
        int n = w.Setup.PlayerCount;
        void Frame() => b.Update(w, Dt, _ => default, c => s.Act(c));
        void Want(bool ok, string what) { if (!ok) bad.Add($"trade {n}P: {what}"); }
        void On(int spot, string what, string key = "")
        {
            if (b.Mouse.Centre(spot, key) is Vector2 at) Click(b.Mouse, at, Frame);
            else bad.Add($"trade {n}P: nothing to click for {what}");
        }
        for (int i = 0; i < 60; i++) Frame();
        yield return true;
        On(BreakScreen.TabSpotOf(Evolve.Ui.Break.SectionIds.Trade), "the TRADE tab"); yield return true;
        On(BreakScreen.ItemSpot("TradeCard", 0, 0), "GIFT"); yield return true;
        Want(b.ModalOf(0) == "Compose", "a click on GIFT doesn't open it");
        int was = b.AmountOf(0);
        On(BreakScreen.StepperSpot + 3 + 1, "the amount's words"); yield return true;
        Want(b.ComposeRowOf(0) == 1 && b.AmountOf(0) == was && w.Trades.Count == 0, "a click on a stepper's words does more than look at it");
        On(BreakScreen.StepperSpot + 3 + 2, "the amount's right arrow"); yield return true;
        Want(b.AmountOf(0) > was, "the right arrow doesn't raise the amount");
        On(BreakScreen.StepperSpot + 3, "the amount's left arrow"); yield return true;
        Want(b.AmountOf(0) == was, "the left arrow doesn't lower the amount");
        On(-1, "Send", "A"); yield return true;
        Want(w.Trades.Count == 1 && b.ModalOf(0) == "None", "a click on Send doesn't send");
        // Resting on the request first: at 3P the shared help line has a Cancel too, for what's looked at.
        if (w.Trades.Count == 1 && b.Mouse.Centre(BreakScreen.ItemSpot("TradeOut", 1, w.Trades[0].Id)) is Vector2 row)
        {
            b.Mouse.Fake = (row + new Vector2(20, 0), false, false); Frame();
            b.Mouse.Fake = (row, false, false);
            for (int i = 0; i < 12; i++) Frame();
            yield return true;
        }
        On(-1, "Cancel", "X"); yield return true;
        Want(w.Trades.Count == 0, "a click on Cancel doesn't take it back");
        int money = w.Currency(0);
        s.Act(new BreakCommand(1, "action/gift", "20", 0));
        Frame(); yield return true;
        On(BreakScreen.RequestSpot, "the request"); yield return true;
        Want(b.BannerOf(0) && w.Trades.Count == 1, "a click on the request doesn't go to it (or answers it)");
        On(-1, "Take", "A"); yield return true;
        Want(w.Trades.Count == 0 && w.Currency(0) > money, "a click on Take doesn't take the gift");
    }

    /// <summary>The vote board: a click on the second branch votes for it.</summary>
    public static IEnumerable<bool> Vote(BreakScreen b, RunSession s, List<string> bad)
    {
        World w = s.World;
        int n = w.Setup.PlayerCount;
        void Frame() => b.Update(w, Dt, _ => default, c => s.Act(c));
        for (int i = 0; i < 60; i++) Frame();
        yield return true;
        if (b.Mouse.Centre(BreakScreen.BranchCardSpot + 1) is not Vector2 at) { bad.Add($"vote {n}P: no branch to click"); yield break; }
        Click(b.Mouse, at, Frame); yield return true;
        if (w.VoteOf(0) != w.ValidBranches(w.VoteSlot)[1]) bad.Add($"vote {n}P: a click on the second branch votes {w.VoteOf(0)}");
        if (n == 1) yield break; // solo: that closed the board
        if (b.Mouse.Centre(-1, "B") is Vector2 clear) Click(b.Mouse, clear, Frame); else bad.Add($"vote {n}P: no Clear to click");
        yield return true;
        if (w.VoteOf(0) >= 0) bad.Add($"vote {n}P: a click on Clear keeps the vote");
    }

    public static IEnumerable<bool> Pause(PauseMenu pause, World w, List<string> bad)
    {
        var router = new SlotRouter();
        router.TryJoin(DeviceId.KeyboardMouse);
        router.Start();
        void Frame() => pause.Update(Dt, router, false, true, false, w, false);
        void Want(bool ok, string what) { if (!ok) bad.Add("pause: " + what); }
        bool On(int spot, string what, string key = "", bool right = false, double hold = 0)
        {
            if (pause.Mouse.Centre(spot, key) is not Vector2 at) { bad.Add($"pause: nothing to click for {what}"); return false; }
            Click(pause.Mouse, at, Frame, right, hold);
            return true;
        }

        Frame();
        pause.OpenBy(-1, null, "window lost focus"); // nobody pressed anything: still the keyboard's buttons
        Frame(); yield return true;
        Want(pause.Mouse.Centre(-1, "A") != null, "opened by the game, a keyboard player sees no keys");
        foreach (string id in new[] { CoreUi.Builds, ScreenIds.Help, ScreenIds.Settings })
        {
            On(pause.RowOf(id), id); yield return true;
            PauseAction got = pause.Take();
            Want(got != PauseAction.None && pause.SubPage, $"a click on {id} doesn't open it (got {got})");
            pause.SubPageClosed(false, false);
            Frame(); yield return true;
        }
        On(pause.RowOf(CoreUi.Abandon), "ABANDON"); yield return true;
        Want(pause.Card == CoreUi.Abandon, "a click on ABANDON doesn't ask");
        On(PauseMenu.CancelSpot, "CANCEL"); yield return true;
        Want(pause.Card == null && pause.IsOpen, "CANCEL doesn't go back to the menu");
        On(pause.RowOf(CoreUi.Abandon), "ABANDON"); yield return true;
        On(PauseMenu.ActSpot, "the abandon button"); yield return true;
        Want(pause.Take() == PauseAction.None, "one short click abandons the run");
        for (int i = 0; i < 120; i++) Frame(); // the press-twice window runs out
        On(PauseMenu.ActSpot, "the abandon button", hold: 0.7); yield return true;
        Want(pause.Take() == PauseAction.Abandon, "holding the abandon button doesn't abandon");
        pause.Hide();
        Frame();
        pause.OpenBy(0, DeviceId.KeyboardMouse);
        Frame(); yield return true;
        On(pause.RowOf(CoreUi.Restart), "RESTART"); yield return true;
        On(PauseMenu.CancelSpot, "a right-click", right: true); yield return true;
        Want(pause.Card == null && pause.IsOpen, "a right-click doesn't close the card");
        On(-1, "the Resume hint", "B"); yield return true;
        Want(!pause.IsOpen, "a click on the Resume hint doesn't resume");
        pause.OpenBy(0, DeviceId.KeyboardMouse);
        Frame(); yield return true;
        On(pause.RowOf(CoreUi.Resume), "RESUME"); yield return true;
        Want(!pause.IsOpen, "a click on RESUME doesn't resume");
        pause.Hide();
    }

    public static IEnumerable<bool> Builds(BuildsPage page, World w, List<string> bad)
    {
        int got = 0;
        void Frame() { if (page.Visible) got = page.Update(w, Dt, _ => default); }
        void Want(bool ok, string what) { if (!ok) bad.Add("builds: " + what); }
        page.Show(w);
        Frame(); yield return true;
        if (page.Mouse.Centre(-1, "RB") is Vector2 next)
        {
            Click(page.Mouse, next, Frame); yield return true;
            Want(page.PageIndex == 1, "a click on the page hint doesn't turn the page");
        }
        if (page.Mouse.Centre(-1, "B") is Vector2 back) Click(page.Mouse, back, Frame); else bad.Add("builds: no Back to click");
        yield return true;
        Want(got == 1 && !page.Visible, "a click on Back doesn't go back");
    }

    public static IEnumerable<bool> Results(ResultsScreen res, World w, List<string> bad)
    {
        ResultsAction got = ResultsAction.None;
        void Frame() { if (res.Update(Dt, _ => default) is var a and not ResultsAction.None) got = a; }
        void Want(bool ok, string what) { if (!ok) bad.Add("results: " + what); }
        bool On(int spot, string what, string key = "")
        {
            if (res.Mouse.Centre(spot, key) is not Vector2 at) { bad.Add($"results: nothing to click for {what}"); return false; }
            got = ResultsAction.None;
            Click(res.Mouse, at, Frame);
            return true;
        }
        res.ProbeState(card: false, research: false, details: false);
        Frame(); yield return true;
        On(-1, "Full build", "Y"); yield return true;
        Want(res.Mouse.Centre(0) == null, "the exits can be clicked through the open build");
        On(-1, "Back from the build", "B"); yield return true;
        Want(res.Mouse.Centre(0) != null, "Back doesn't close the build");
        ResultsAction[] exits = [ResultsAction.Retry, ResultsAction.SameTeam, ResultsAction.MainMenu];
        for (int i = 0; i < exits.Length; i++)
        {
            On(i, exits[i].ToString()); yield return true;
            Want(got == exits[i], $"a click on {exits[i]} gives {got}");
        }
    }
}
