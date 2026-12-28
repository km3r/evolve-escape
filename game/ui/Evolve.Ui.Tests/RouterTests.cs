using Evolve.Ui.Break;
using Evolve.Ui.Router;

namespace Evolve.Ui.Tests;

/// <summary>
/// The screen router, rows as data and the break section registry (N1 Issue 21, design-system §9–§10, ADR-0006 §6–§7),
/// including the add-on fixture: a pack adds a screen and a break section with zero core edits (rule 9).
/// </summary>
public class RouterTests
{
    private sealed class View(bool prep = false, bool exchange = false, bool offer = false, params string[] flags) : IBreakView
    {
        public bool IsPrepBreak => prep;
        public bool ExchangeOpen => exchange;
        public bool HasOffer(int slot) => offer;
        public bool Flag(string name) => flags.Contains(name);
    }

    [Fact]
    public void Router_keeps_a_base_and_an_overlay_stack_and_covers_before_swapping()
    {
        var known = new HashSet<string> { ScreenIds.Menu, ScreenIds.Help, ScreenIds.Select, ScreenIds.Pause, ScreenIds.Disconnect };
        var router = new UiRouter(known.Contains);
        var log = new List<string>();
        router.Entered += (id, _) => log.Add("+" + id);
        router.Exited += id => log.Add("-" + id);

        Assert.True(router.Go(ScreenIds.Menu));
        router.FirstFrame(ScreenIds.Menu);
        Assert.True(router.Go(ScreenIds.Select));
        Assert.Equal([ScreenIds.Menu, ScreenIds.Select], router.DrawOrder()); // the menu covers until select draws
        router.FirstFrame(ScreenIds.Select);
        Assert.Equal([ScreenIds.Select], router.DrawOrder());

        Assert.True(router.Push(ScreenIds.Pause));
        Assert.True(router.Push(ScreenIds.Disconnect));
        Assert.Equal(ScreenIds.Disconnect, router.Top);
        Assert.True(router.Has(ScreenIds.Pause));
        Assert.True(router.Pop());
        Assert.Equal(ScreenIds.Pause, router.Top);
        Assert.True(router.Pop());
        Assert.False(router.Pop()); // the base is never popped
        Assert.Equal(ScreenIds.Select, router.Top);

        Assert.False(router.Go("screen/nope"));
        Assert.Single(router.Problems);
        Assert.Equal(ScreenIds.Select, router.Base);
        Assert.Equal(["+screen/menu", "-screen/menu", "+screen/select", "+screen/pause", "+screen/disconnect", "-screen/disconnect", "-screen/pause"], log);
    }

    [Fact]
    public void Input_goes_to_the_topmost_screen_that_takes_input()
    {
        ScreenBook book = ScreenBook.Load(TestData.ContentRoot, UiTheme.Load(TestData.ContentRoot));
        Assert.Empty(book.Errors);
        Assert.Equal(InputScopes.JoinedOnly, book.Get(ScreenIds.Pause).Input);
        Assert.Equal(InputScopes.PerPlayer, book.Get(ScreenIds.Break).Input);
        Assert.Equal(InputScopes.AnyDevice, book.Get("screen/unlisted").Input); // defaults
        var router = new UiRouter(_ => true);
        router.Go(ScreenIds.Run);
        router.Push(ScreenIds.Break);
        Assert.Equal(ScreenIds.Break, router.InputTarget(book));
    }

    [Fact]
    public void Base_data_files_load_clean_and_every_core_screen_is_listed()
    {
        UiTheme theme = UiTheme.Load(TestData.ContentRoot);
        ScreenBook screens = ScreenBook.Load(TestData.ContentRoot, theme);
        Assert.Empty(screens.Errors);
        foreach (string id in typeof(ScreenIds).GetFields().Select(f => (string)f.GetValue(null)!))
            Assert.True(screens.Has(id), id);

        BreakSectionBook sections = BreakSectionBook.Load(TestData.ContentRoot, glyphs: GlyphIndex.Load(TestData.ContentRoot, theme));
        Assert.Empty(sections.Errors);
        Assert.Equal([SectionIds.Picks, SectionIds.Shop, SectionIds.Loadout, SectionIds.Trade, SectionIds.Ready], sections.All.Select(d => d.Id));

        var conds = RowConds.Core();
        RowBook menu = RowBook.Load(TestData.ContentRoot, "menu.json", conditions: conds);
        RowBook pause = RowBook.Load(TestData.ContentRoot, "pause.json", conditions: conds);
        Assert.Empty(menu.Errors);
        Assert.Empty(pause.Errors);
        Assert.Equal(["action/play", "screen/help", "screen/settings", "action/quit"], menu.Shown(conds, new FlagView()).Select(r => r.Id));
        Assert.Equal(["action/play", "screen/lab", "screen/codex", "screen/playtest", "screen/help", "screen/settings", "action/quit"],
            menu.Shown(conds, new FlagView().Set(RowConds.LabHost, true).Set(RowConds.CodexHost, true).Set(RowConds.PlaytestScenarios, true)).Select(r => r.Id));
        Assert.True(menu.Get("action/quit")!.Hold);
        Assert.Equal("TEMP", menu.Get("screen/playtest")!.Badge);
        Assert.Equal(6, pause.Shown(conds, new FlagView()).Count);
        Assert.Equal(7, pause.Shown(conds, new FlagView().Set(RowConds.InWave, true).Set(RowConds.Multiplayer, true)).Count);
    }

    [Fact]
    public void Break_sections_resolve_order_opening_focus_and_lb_rb_like_today()
    {
        BreakSectionBook book = BreakSectionBook.Load(TestData.ContentRoot);
        // A normal break: picks · shop · loadout · ready; TRADE only at the Exchange, between loadout and ready.
        Assert.Equal([SectionIds.Picks, SectionIds.Shop, SectionIds.Loadout, SectionIds.Ready], book.Shown(new View(), 0).Select(d => d.Id));
        Assert.Equal([SectionIds.Picks, SectionIds.Shop, SectionIds.Loadout, SectionIds.Trade, SectionIds.Ready], book.Shown(new View(exchange: true), 0).Select(d => d.Id));
        // Opening focus (§5.3, §19.7): picks if an offer waits, else the shop; in the prep break, READY.
        Assert.Equal(SectionIds.Picks, book.OpenFirst(new View(offer: true), 0));
        Assert.Equal(SectionIds.Shop, book.OpenFirst(new View(), 0));
        Assert.Equal(SectionIds.Ready, book.OpenFirst(new View(prep: true), 0));
        Assert.Equal(SectionIds.Picks, book.OpenFirst(new View(prep: true, offer: true), 0));
        // LB/RB: no wrap, and the prep break skips the dimmed shop and loadout.
        var normal = new View();
        Assert.Equal(SectionIds.Ready, book.Step(SectionIds.Ready, +1, normal, 0));
        Assert.Equal(SectionIds.Picks, book.Step(SectionIds.Picks, -1, normal, 0));
        Assert.Equal(SectionIds.Loadout, book.Step(SectionIds.Shop, +1, normal, 0));
        var prep = new View(prep: true);
        Assert.Equal(SectionIds.Ready, book.Step(SectionIds.Picks, +1, prep, 0));
        Assert.Equal(SectionIds.Picks, book.Step(SectionIds.Ready, -1, prep, 0));
        Assert.False(book.Enabled(book.Get(SectionIds.Shop)!, prep, 0));
    }

    [Fact]
    public void An_add_on_pack_adds_a_screen_and_a_break_section_with_no_core_edit()
    {
        using var copy = new TestData.Copy();
        // The add-on pack: a manifest entry, one screens.json entry, one break-sections.json entry, one menu row.
        string addon = copy.Path_("atlas-addon");
        Directory.CreateDirectory(Path.Combine(addon, "presentation"));
        File.WriteAllText(copy.Path_("manifest.json"), """{ "format": 1, "packs": ["base", "atlas-addon"] }""");
        File.WriteAllText(Path.Combine(addon, "presentation", "screens.json"), """{ "screens": { "screen/atlas": { "layer": 6, "input": "per-player", "backdrop": "surface.0" } } }""");
        File.WriteAllText(Path.Combine(addon, "presentation", "break-sections.json"),
            """{ "sections": { "section/atlas": { "order": 45, "label": "ATLAS", "glyph": "flag", "shownWhen": "cond/atlas-unlocked", "enabledWhen": "cond/not-prep-break" } } }""");
        File.WriteAllText(Path.Combine(addon, "presentation", "menu.json"), """{ "rows": { "screen/atlas": { "order": 45, "label": "ATLAS", "help": "Everything you've found." } } }""");

        // The add-on's code: one module registering its plug-ins and its condition. Core code is untouched.
        var registry = new UiRegistry();
        registry.Add(new CoreModule());
        registry.Add(new AtlasModule());

        ScreenBook screens = ScreenBook.Load(copy.Root, UiTheme.Load(copy.Root));
        Assert.Empty(screens.Errors);
        Assert.Equal(InputScopes.PerPlayer, screens.Get("screen/atlas").Input);
        var router = new UiRouter(registry.Screens.Has);
        Assert.True(router.Go(ScreenIds.Menu));
        Assert.True(router.Go("screen/atlas"));
        Assert.Equal("screen/atlas", router.Top);

        BreakSectionBook sections = BreakSectionBook.Load(copy.Root, registry.BreakConditions, registry.BreakSections.Has);
        Assert.Empty(sections.Errors);
        Assert.Empty(sections.Warnings);
        Assert.Equal([SectionIds.Picks, SectionIds.Shop, SectionIds.Loadout, "section/atlas", SectionIds.Ready],
            sections.Shown(new View(flags: "atlas"), 0).Select(d => d.Id));
        Assert.DoesNotContain(sections.Shown(new View(), 0), d => d.Id == "section/atlas");
        Assert.Equal("section/atlas", sections.Step(SectionIds.Loadout, +1, new View(flags: "atlas"), 0));

        RowBook menu = RowBook.Load(copy.Root, "menu.json", id => registry.Screens.Has(id) || registry.Actions.Has(id), registry.RowConditions);
        Assert.Empty(menu.Errors);
        Assert.Contains(menu.Shown(registry.RowConditions, new FlagView()), r => r.Id == "screen/atlas");
    }

    [Fact]
    public void Unknown_ids_are_skipped_and_reported_never_a_crash()
    {
        using var copy = new TestData.Copy();
        File.WriteAllText(copy.Path_("base/presentation/break-sections.json"),
            """{ "sections": { "section/picks": { "order": 1, "label": "PICKS" }, "section/ghost": { "order": 2, "label": "GHOST", "shownWhen": "cond/what" }, "bad": { "label": "X" } } }""");
        BreakSectionBook book = BreakSectionBook.Load(copy.Root, plugins: id => id != "section/ghost");
        Assert.Contains(book.Errors, e => e.Contains("cond/what"));
        Assert.Contains(book.Errors, e => e.Contains("[bad]"));
        Assert.Contains(book.Warnings, w => w.Contains("section/ghost"));
        Assert.Equal([SectionIds.Picks], book.All.Select(d => d.Id));

        RowBook rows = RowBook.Load(TestData.ContentRoot, "pause.json", id => id != "action/players");
        Assert.Contains(rows.Warnings, w => w.Contains("action/players"));
        Assert.DoesNotContain(rows.All, r => r.Id == "action/players");

        var conds = new Conditions<IRowView>();
        Assert.False(conds.Eval("cond/missing", new FlagView()));
        Assert.Contains("cond/missing", conds.Unknown);
    }

    [Fact]
    public void Run_choices_come_from_menu_json_and_name_real_runs()
    {
        RunBook runs = RunBook.Load(TestData.ContentRoot);
        Assert.Empty(runs.Errors);
        Assert.Contains(runs.All, r => r.Id == TestData.Base.Defaults.Run);
        Assert.All(runs.All, r => Assert.True(TestData.Base.HasRun(r.Id)));
        Assert.DoesNotContain(runs.All, r => r.Id is "run/labs" or "run/test-3" or "run/lift-test"); // prototypes and test runs belong in PLAYTEST

        using var copy = new TestData.Copy();
        string file = Path.Combine(copy.Root, "base", "presentation", "menu.json");
        File.WriteAllText(file, """{ "rows": {}, "runs": { "run/nope": { "order": 1 }, "run/biome-1": { "order": 2 } } }""");
        RunBook bad = RunBook.Load(copy.Root);
        Assert.Contains(bad.Errors, e => e.Contains("run/nope"));
        Assert.Equal("run/biome-1", Assert.Single(bad.All).Id);
    }

    private sealed class CoreModule : IUiModule
    {
        public void Register(UiRegistry r)
        {
            foreach (string id in new[] { ScreenIds.Title, ScreenIds.Menu, ScreenIds.Help, ScreenIds.Settings }) r.Screens.Register(id, new object());
            foreach (string id in new[] { SectionIds.Picks, SectionIds.Shop, SectionIds.Loadout, SectionIds.Trade, SectionIds.Ready }) r.BreakSections.Register(id, new object());
            foreach (string id in new[] { "action/play", "action/quit" }) r.Actions.Register(id, new object());
        }
    }

    private sealed class AtlasModule : IUiModule
    {
        public void Register(UiRegistry r)
        {
            r.Screens.Register("screen/atlas", new object());
            r.BreakSections.Register("section/atlas", new object());
            r.BreakConditions.Register("cond/atlas-unlocked", v => v.Flag("atlas"));
        }
    }
}
