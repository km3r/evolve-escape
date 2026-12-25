using System;
using System.Linq;
using Evolve.Ui;
using Evolve.Ui.Break;
using Evolve.Ui.Router;
using Godot;

namespace Evolve.Client.Ui;

/// <summary>
/// The client's UI registries and router data (ADR-0006 §6–§7, N1 Issue 21): one <see cref="UiRegistry"/> that the core
/// module (and any add-on module, before first use) registers into, and the data books resolved against it: screens.json,
/// break-sections.json, menu.json and pause.json. Load problems print once; unknown IDs are skipped, never a crash.
/// </summary>
public static class UiHost
{
    private static UiRegistry? _registry;
    private static ScreenBook? _screens;
    private static BreakSectionBook? _sections;
    private static RowBook? _menu, _pause;

    /// <summary>Add-on modules to register after the core one (set before the first UI is built).</summary>
    public static IUiModule[] AddOns { get; set; } = [];

    public static UiRegistry Registry
    {
        get
        {
            if (_registry != null) return _registry;
            _registry = new UiRegistry();
            _registry.Add(new CoreUiModule());
            foreach (IUiModule m in AddOns) _registry.Add(m);
            return _registry;
        }
    }

    public static ScreenBook Screens => _screens ??= Report(ScreenBook.Load(ContentPaths.ContentRoot(), Theme.Data), b => b.Errors, b => b.Warnings);

    public static BreakSectionBook Sections => _sections ??= Report(
        BreakSectionBook.Load(ContentPaths.ContentRoot(), Registry.BreakConditions, Registry.BreakSections.Has, Theme.Glyphs), b => b.Errors, b => b.Warnings);

    public static RowBook MenuRows => _menu ??= Rows("menu.json");
    public static RowBook PauseRows => _pause ??= Rows("pause.json");

    private static RunBook? _runs;

    /// <summary>The runs select's run setup offers (menu.json <c>runs</c>).</summary>
    public static RunBook Runs => _runs ??= Report(RunBook.Load(ContentPaths.ContentRoot()), b => b.Errors, _ => []);

    private static RowBook Rows(string file) => Report(RowBook.Load(ContentPaths.ContentRoot(), file, id => Registry.Screens.Has(id) || Registry.Actions.Has(id), Registry.RowConditions), b => b.Errors, b => b.Warnings);

    private static T Report<T>(T book, Func<T, System.Collections.Generic.List<string>> errors, Func<T, System.Collections.Generic.List<string>> warnings)
    {
        foreach (string e in errors(book)) GD.PrintErr(e);
        foreach (string w in warnings(book)) GD.Print("WARNING " + w);
        return book;
    }

    /// <summary>Problems for the self-test: every core ID is registered and every data book loaded clean.</summary>
    public static System.Collections.Generic.List<string> Problems()
    {
        var list = new System.Collections.Generic.List<string>();
        foreach (string id in CoreUi.Screens.Where(id => !Registry.Screens.Has(id))) list.Add($"screen {id} not registered");
        foreach (string id in CoreUi.Actions.Where(id => !Registry.Actions.Has(id))) list.Add($"action {id} not registered");
        foreach (string id in CoreUi.Sections.Where(id => !Registry.BreakSections.Has(id))) list.Add($"section {id} not registered");
        list.AddRange(Screens.Errors);
        list.AddRange(Sections.Errors);
        list.AddRange(MenuRows.Errors);
        list.AddRange(PauseRows.Errors);
        list.AddRange(Runs.Errors);
        return list;
    }
}

/// <summary>
/// The core client module (ADR-0006 §6 <c>IUiModule</c>): the screens, actions and break sections today's client answers.
/// Screen and section objects here are markers; the screens that draw them (MainMenu, PauseMenu, BreakScreen, Gallery)
/// dispatch on the IDs. N2 moves each screen's drawing into its plug-in object as it's rebuilt.
/// </summary>
public sealed class CoreUiModule : IUiModule
{
    public void Register(UiRegistry r)
    {
        foreach (string id in CoreUi.Screens) r.Screens.Register(id, id);
        foreach (string id in CoreUi.Actions) r.Actions.Register(id, id);
        foreach (string id in CoreUi.Sections) r.BreakSections.Register(id, id);
    }
}
