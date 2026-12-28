using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using Evolve.Ui.Break;

namespace Evolve.Ui.Router;

/// <summary>Screen IDs the core registers (design-system §9). Strings, not an enum: an add-on registers its own (rule 9).</summary>
public static class ScreenIds
{
    public const string Title = "screen/title", Menu = "screen/menu", Help = "screen/help", Settings = "screen/settings",
        Lab = "screen/lab", Codex = "screen/codex", Playtest = "screen/playtest", Select = "screen/select", Run = "screen/run", Prep = "screen/prep",
        Break = "screen/break", Vote = "screen/vote", Pause = "screen/pause", Results = "screen/results",
        Disconnect = "screen/disconnect", Gallery = "screen/gallery";
}

/// <summary>Input scopes (design-system §9): who drives a screen.</summary>
public static class InputScopes
{
    public const string AnyDevice = "any-device", PerPlayer = "per-player", JoinedOnly = "joined-only", None = "none";
    public static readonly string[] All = [AnyDevice, PerPlayer, JoinedOnly, None];
}

/// <summary>
/// Per-screen data from <c>presentation/screens.json</c> (ADR-0006 §6): canvas layer band, input scope, whether it holds
/// the sim, backdrop token, ambience cue and transition token. A registered screen with no entry gets these defaults.
/// </summary>
public sealed record ScreenDef(string Id)
{
    public int Layer { get; init; } = 6;
    public string Input { get; init; } = InputScopes.AnyDevice;
    public bool HoldsSim { get; init; }
    public string Backdrop { get; init; } = "";
    public string Ambience { get; init; } = "";
    public string Transition { get; init; } = "";
}

/// <summary>The screens.json book: definitions by ID, merged across packs, with load errors and warnings.</summary>
public sealed class ScreenBook
{
    private readonly Dictionary<string, ScreenDef> _defs = new(StringComparer.Ordinal);

    public List<string> Errors { get; } = [];
    public List<string> Warnings { get; } = [];
    public IEnumerable<ScreenDef> All => _defs.Values;

    public ScreenDef Get(string id) => _defs.TryGetValue(id, out ScreenDef? d) ? d : new ScreenDef(id);

    public bool Has(string id) => _defs.ContainsKey(id);

    /// <summary>Load <c>presentation/screens.json</c> from every pack. <paramref name="theme"/> checks backdrop tokens when given.</summary>
    public static ScreenBook Load(string contentRoot, UiTheme? theme = null)
    {
        var book = new ScreenBook();
        var merged = UiData.Merged(contentRoot, "screens.json");
        if (merged == null) { book.Errors.Add("presentation/screens.json: missing"); return book; }
        if (merged.Value.Json["screens"] is not JsonObject screens) { book.Errors.Add("presentation/screens.json: no 'screens' object"); return book; }
        foreach ((string id, JsonNode? node) in screens)
        {
            string where = $"presentation/screens.json [{id}]";
            if (!id.StartsWith("screen/", StringComparison.Ordinal)) { book.Errors.Add($"{where}: a screen ID starts with 'screen/'"); continue; }
            if (node is not JsonObject o) { book.Errors.Add($"{where}: must be an object"); continue; }
            foreach ((string key, _) in o)
                if (key is not ("layer" or "input" or "holdsSim" or "backdrop" or "ambience" or "transition" or "notes"))
                    book.Errors.Add($"{where}.{key}: unknown field");
            var def = new ScreenDef(id)
            {
                Layer = (int)UiData.Num(o["layer"], 6),
                Input = UiData.Str(o["input"], InputScopes.AnyDevice),
                HoldsSim = o["holdsSim"] is JsonValue v && v.TryGetValue(out bool b) && b,
                Backdrop = UiData.Str(o["backdrop"]),
                Ambience = UiData.Str(o["ambience"]),
                Transition = UiData.Str(o["transition"]),
            };
            if (!InputScopes.All.Contains(def.Input)) book.Errors.Add($"{where}.input: '{def.Input}' is not one of {string.Join(", ", InputScopes.All)}");
            if (theme != null && def.Backdrop.Length > 0 && !theme.Colors.ContainsKey(def.Backdrop)) book.Errors.Add($"{where}.backdrop: no colour token '{def.Backdrop}'");
            if (theme != null && def.Transition.Length > 0 && !theme.Motion.ContainsKey(def.Transition)) book.Errors.Add($"{where}.transition: no motion token '{def.Transition}'");
            book._defs[id] = def;
        }
        return book;
    }
}

/// <summary>Arguments a screen opens with (a topic, a page, a player): string pairs, so data and flags can pass them.</summary>
public sealed class ScreenArgs : Dictionary<string, string>
{
    public ScreenArgs() : base(StringComparer.Ordinal) { }

    public string Get(string key, string fallback = "") => TryGetValue(key, out string? v) ? v : fallback;
}

/// <summary>
/// The screen router state (design-system §9, ADR-0006 §6): one base screen and a stack of overlays. <see cref="Go"/>
/// replaces the base; <see cref="Push"/> / <see cref="Pop"/> work the overlays. Cover before swap: when the base changes,
/// the outgoing base stays in <see cref="DrawOrder"/> until the incoming one reports its first frame
/// (<see cref="FirstFrame"/>), so no frame shows neither. Unknown IDs are refused and reported, never a crash. Pure: the
/// client's screens hear <see cref="Entered"/> / <see cref="Exited"/>.
/// </summary>
public sealed class UiRouter(Func<string, bool> isRegistered)
{
    private readonly List<string> _overlays = [];

    public string? Base { get; private set; }
    public IReadOnlyList<string> Overlays => _overlays;

    /// <summary>The previous base, still drawn until the new base's first frame (cover before swap).</summary>
    public string? Outgoing { get; private set; }

    /// <summary>The top screen: the last overlay, else the base.</summary>
    public string? Top => _overlays.Count > 0 ? _overlays[^1] : Base;

    public List<string> Problems { get; } = [];

    public event Action<string, ScreenArgs>? Entered;
    public event Action<string>? Exited;

    public bool Has(string id) => Base == id || _overlays.Contains(id);

    /// <summary>Back to to nothing on screen (the router's owner closed). Every screen hears <see cref="Exited"/>.</summary>
    public void Clear()
    {
        for (int i = _overlays.Count - 1; i >= 0; i--) Exited?.Invoke(_overlays[i]);
        _overlays.Clear();
        if (Base != null) Exited?.Invoke(Base);
        Base = null;
        Outgoing = null;
    }

    /// <summary>Replace the base (and close every overlay). False, and a problem noted, for an unregistered ID.</summary>
    public bool Go(string id, ScreenArgs? args = null)
    {
        if (!Known(id)) return false;
        for (int i = _overlays.Count - 1; i >= 0; i--) Exited?.Invoke(_overlays[i]);
        _overlays.Clear();
        if (Base != null && Base != id)
        {
            Exited?.Invoke(Base);
            Outgoing = Base;
        }
        Base = id;
        Entered?.Invoke(id, args ?? new ScreenArgs());
        return true;
    }

    /// <summary>Open <paramref name="id"/> over everything. Pushing a screen already open brings it to the top.</summary>
    public bool Push(string id, ScreenArgs? args = null)
    {
        if (!Known(id)) return false;
        _overlays.Remove(id);
        _overlays.Add(id);
        Entered?.Invoke(id, args ?? new ScreenArgs());
        return true;
    }

    /// <summary>Close the top overlay; false when there is none (the base is never popped: use <see cref="Go"/>).</summary>
    public bool Pop()
    {
        if (_overlays.Count == 0) return false;
        string id = _overlays[^1];
        _overlays.RemoveAt(_overlays.Count - 1);
        Exited?.Invoke(id);
        return true;
    }

    /// <summary>Close one overlay wherever it is in the stack.</summary>
    public bool Remove(string id)
    {
        if (!_overlays.Remove(id)) return false;
        Exited?.Invoke(id);
        return true;
    }

    /// <summary>A screen drew its first frame: if it's the new base, the outgoing one stops drawing.</summary>
    public void FirstFrame(string id)
    {
        if (id == Base) Outgoing = null;
    }

    /// <summary>What to draw this frame, back to front: the outgoing base (while covering), the base, the overlays.</summary>
    public IEnumerable<string> DrawOrder()
    {
        if (Outgoing != null) yield return Outgoing;
        if (Base != null) yield return Base;
        foreach (string o in _overlays) yield return o;
    }

    /// <summary>The screen that takes input: the topmost whose scope isn't <c>none</c> (toasts and banners never take input).</summary>
    public string? InputTarget(ScreenBook book)
    {
        for (int i = _overlays.Count - 1; i >= 0; i--)
            if (book.Get(_overlays[i]).Input != InputScopes.None) return _overlays[i];
        return Base != null && book.Get(Base).Input != InputScopes.None ? Base : null;
    }

    private bool Known(string id)
    {
        if (isRegistered(id)) return true;
        Problems.Add($"router: no screen '{id}' is registered; ignored");
        return false;
    }
}

/// <summary>
/// A module registers its plug-ins (ADR-0006 §6 <c>IUiModule.Register(UiRegistry)</c>, mirroring ADR-0003 §5): the core
/// client is one module, an add-on another. Nothing is found by reflection.
/// </summary>
public interface IUiModule
{
    void Register(UiRegistry registry);
}

/// <summary>Every UI registry a module can add to: screens, break sections, conditions for each, and actions.</summary>
public sealed class UiRegistry
{
    /// <summary>Screens by ID (the client's plug-in objects; the pure side only needs the IDs).</summary>
    public Registry<object> Screens { get; } = new();

    /// <summary>Break section plug-ins by ID (the client's drawing objects).</summary>
    public Registry<object> BreakSections { get; } = new();

    /// <summary>Conditions for break sections (<c>shownWhen</c>, <c>enabledWhen</c>, <c>openFirst.when</c>).</summary>
    public Conditions<IBreakView> BreakConditions { get; } = Break.BreakConditions.Core();

    /// <summary>Conditions for menu and pause rows (<c>shownWhen</c>).</summary>
    public Conditions<IRowView> RowConditions { get; } = RowConds.Core();

    /// <summary>Row actions by ID (<c>action/play</c>): a row whose ID is neither a screen nor an action is skipped and reported.</summary>
    public Registry<object> Actions { get; } = new();

    public void Add(IUiModule module) => module.Register(this);
}

/// <summary>What row conditions may read (main menu, pause): named flags the host sets each frame.</summary>
public interface IRowView
{
    bool Flag(string name);
}
