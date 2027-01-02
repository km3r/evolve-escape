using System;
using System.Collections.Generic;
using System.Linq;
using Evolve.Core.Content;
using Evolve.Core.Input;
using Evolve.Core.Profile;
using Evolve.Core.Simulation;
using Evolve.Core.Scenes;
using Evolve.Core.Replay;
using Godot;
using GS = Evolve.Ui.GameSettings;

namespace Evolve.Client;

/// <summary>
/// The self-test's frame-based checks (M4 Issue 9, QA G14), run after the synchronous self-test because drawing needs
/// frames: the text-fit probe draws every screen (menu pages, the Lab, Settings, select, the break, results and the wave
/// HUD) at 1–4 players and at each text size (100 / 115 / 130%) and fails on text that runs off the screen, overlaps other
/// text, trims a number or ends any text in "…"; then the flash log checks the flash rules with flash reduction off and on.
/// </summary>
public partial class Main
{
    private IEnumerator<bool>? _probeRun;
    private int _probeExit;

    /// <summary>Starts the frame-based self-test checks; <paramref name="exit"/> is the synchronous part's result.</summary>
    private void StartFrameChecks(int exit)
    {
        _probeExit = exit;
        _probeRun = FrameChecks();
    }

    /// <summary>Per frame while the frame checks run; quits with the combined exit code when they're done.</summary>
    private bool StepFrameChecks()
    {
        if (_probeRun == null) return false;
        if (!_probeRun.MoveNext())
        {
            _probeRun = null;
            string what = _matrixDir != null ? "UI-MATRIX" : _shotsDir != null ? "GALLERY-SHOTS" : Arg(OS.GetCmdlineUserArgs(), "--probe-only") != null ? "PROBE" : "SELFTEST";
            GD.Print(_probeExit == 0 ? $"{what} PASS" : $"{what} FAIL");
            // Run the managed finalizers while the engine is still alive: the probe leaves many unreferenced meshes,
            // materials and streams, and finalizing them after engine teardown crashed the process (0xC000001D) at random.
            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();
            GetTree().Quit(_probeExit);
        }
        return true;
    }

    /// <param name="Must">Text the state has to show, in any case (null: only that it fits).</param>
    private sealed record Shot(string Name, Action Show, Action? Hide = null, string? Must = null);

    private IEnumerator<bool> FrameChecks()
    {
        ContentSet content = _content;
        var probe = new Ui.FitProbe();
        var issues = new List<string>();
        var perScale = new Dictionary<float, int>();
        var trims = new SortedSet<string>(StringComparer.Ordinal);
        int shots = 0, drawn = 0;
        float[] scales = [.. GS.TextScales.Select(v => int.Parse(v, System.Globalization.CultureInfo.InvariantCulture) / 100f)];
        // --probe-only <text> with --probe-shots <dir>: just the screen states with that in their name, each saved as a picture (agents).
        string? only = Arg(OS.GetCmdlineUserArgs(), "--probe-only"), pictures = Arg(OS.GetCmdlineUserArgs(), "--probe-shots");
        foreach (float scale in scales)
        {
            Ui.Ui.TextScale = scale;
            int before = issues.Count;
            foreach (Shot shot in Shots(content))
            {
                if (only != null && !shot.Name.Contains(only, StringComparison.OrdinalIgnoreCase)) continue;
                Ui.Ui.Probe = probe;
                shot.Show();
                probe.Clear();
                yield return true; // drawn at the end of this frame
                yield return true;
                shots++;
                if (probe.Count > 0) drawn++;
                issues.AddRange(probe.Issues($"{scale * 100:0}% {shot.Name}"));
                if (shot.Must is string must && !probe.Shows(must)) issues.Add($"{scale * 100:0}% {shot.Name}: nothing says '{must}'");
                foreach (string t in probe.Trimmed()) trims.Add($"{scale * 100:0}% {shot.Name}: '{t}'");
                if (pictures != null && only != null)
                {
                    DirAccess.MakeDirRecursiveAbsolute(pictures);
                    GetViewport().GetTexture().GetImage().SavePng($"{pictures}/{scale * 100:0}-{string.Join('-', shot.Name.ToLowerInvariant().Split([' ', '.', ','], StringSplitOptions.RemoveEmptyEntries))}.png");
                }
                Ui.Ui.Probe = null;
                shot.Hide?.Invoke();
            }
            perScale[scale] = issues.Count - before;
        }
        Ui.Ui.TextScale = 1f;
        bool fitOk = issues.Count == 0 && drawn == shots && shots > 0;
        GD.Print($"{(fitOk ? "PASS" : "FAIL")}  ui text fit: {shots} screen states drawn ({drawn} with text) at {string.Join(" / ", scales.Select(s => $"{s * 100:0}%"))}; issues {string.Join(" / ", scales.Select(s => perScale[s]))}");
        foreach (string i in issues.Take(60)) GD.Print("        " + i);
        if (issues.Count > 60) GD.Print($"        … {issues.Count - 60} more");
        // Playtest 2026-11-16 F5: no visible text may end in "…" (labels wrap, step down to Ui.MinPx, page or move to a
        // modal instead). No allow-list: the UI draws no player-typed text yet; add one here, with its reason, when it does.
        bool trimOk = trims.Count == 0;
        GD.Print($"{(trimOk ? "PASS" : "FAIL")}  ui text trims: {trims.Count} texts end in '…' at {string.Join(" / ", scales.Select(s => $"{s * 100:0}%"))}");
        foreach (string t in trims.Take(60)) GD.Print("        " + t);
        if (trims.Count > 60) GD.Print($"        … {trims.Count - 60} more");
        fitOk &= trimOk;
        if (only != null) { _probeExit = fitOk ? 0 : 1; yield break; }

        // The main menu by mouse alone (N2): every click lands on what the last frame drew.
        var mouseProfile = new ProfileData { ResearchData = 500 };
        var mouseMenu = new Ui.MainMenu(this, new GS())
        {
            Topics = Evolve.Core.Menus.HelpBook.Build(Evolve.Core.Menus.HelpDoc.Load(MenuFile("help.json")), content),
            Playtest = Evolve.Core.Menus.PlaytestDoc.Load(MenuFile("playtest.json")),
            Unavailable = sc => sc.Unavailable(content),
            Lab = new Ui.LabHost
            {
                Content = content,
                Profile = () => mouseProfile,
                Buy = id =>
                {
                    var r = LabRules.Purchase(content, mouseProfile, id, _ => true);
                    if (r.Ok) mouseProfile = r.Profile;
                    return r;
                },
            },
            Codex = NewCodex(content, () => mouseProfile),
        };
        var mouseBad = new List<string>();
        int mouseSteps = 0;
        foreach (bool _ in mouseMenu.MouseWalk(mouseBad))
        {
            mouseSteps++;
            yield return true;
            yield return true;
        }
        GD.Print($"{(mouseBad.Count == 0 ? "PASS" : "FAIL")}  ui: main menu by mouse: {mouseSteps} clicks, {mouseBad.Count} problems");
        foreach (string b in mouseBad.Take(30)) GD.Print("        " + b);
        fitOk &= mouseBad.Count == 0;

        // The break, the Exchange and the vote by mouse alone: P1 on the keyboard, everyone else on a controller.
        {
            var bad = new List<string>();
            int steps = 0;
            for (int n = 1; n <= 4; n++)
                foreach (string part in n == 1 ? new[] { "break", "vote" } : ["break", "vote", "trade"])
                {
                    var s = new RunSession(content, new WorldSetup { Seed = 1, PlayerCount = n, PlayerWeapons = Enumerable.Repeat(content.Defaults.Weapon, n).ToArray(), Run = part == "break" ? "run/test-3" : "run/biome-1" });
                    string[] lines = part switch
                    {
                        "break" => ["give weapon railgun 1 2", "give weapon tesla-coil 1 2", "give weapon flare-pistol 1 1", "level", "wave win"],
                        "vote" => ["god all on", "wave win"],
                        _ => ["run goto 5", "wave win", "branch force 3", "run goto 6", "wave win"],
                    };
                    foreach (string line in lines) s.Console(line);
                    if (part == "vote")
                    {
                        for (int p = 0; p < n; p++) s.Act(new Evolve.Core.Runs.BreakCommand(p, "action/ready"));
                        s.Step(new PlayerCommand[SimConstants.MaxPlayers]);
                        s.Console("wave win"); // the break before Choice 1
                    }
                    for (int p = 1; p <= n; p++) s.Console($"give currency 400 {p}");
                    var screen = new Ui.BreakScreen(this) { OpenDelay = 0, DeviceOf = p => p == 0 ? DeviceId.KeyboardMouse : DeviceId.Pad(p) };
                    foreach (bool _ in part switch { "break" => Ui.RunMouseCheck.Break(screen, s, bad), "vote" => Ui.RunMouseCheck.Vote(screen, s, bad), _ => Ui.RunMouseCheck.Trade(screen, s, bad) }) { steps++; yield return true; yield return true; }
                    screen.Close();
                }
            GD.Print($"{(bad.Count == 0 ? "PASS" : "FAIL")}  ui: the break, trade and vote by mouse at 1-4P: {steps} steps, {bad.Count} problems");
            foreach (string b in bad) GD.Print("        " + b);
            fitOk &= bad.Count == 0;
        }

        // Pause, its confirm card, BUILDS and the results by mouse alone, as a solo keyboard player.
        {
            var bad = new List<string>();
            int steps = 0;
            var s = new RunSession(content, new WorldSetup { PlayerCount = 1, PlayerWeapons = [content.Defaults.Weapon], Run = "run/test-3" });
            foreach (string line in new[] { "give weapon railgun 1 2", "give mutation hydra-gland 1", "wave win" }) s.Console(line);
            var pause = new Ui.PauseMenu(this);
            var builds = new Ui.BuildsPage(this) { DeviceOf = _ => DeviceId.KeyboardMouse };
            foreach (bool _ in Ui.RunMouseCheck.Pause(pause, s.World, bad).Concat(Ui.RunMouseCheck.Builds(builds, s.World, bad))) { steps++; yield return true; yield return true; }
            s.Act(new Evolve.Core.Runs.BreakCommand(0, "action/ready"));
            s.Step(new PlayerCommand[SimConstants.MaxPlayers]);
            s.Console("wave lose");
            var res = new Ui.ResultsScreen(this) { DeviceOf = _ => DeviceId.KeyboardMouse };
            res.Open(s.World);
            foreach (bool _ in Ui.RunMouseCheck.Results(res, s.World, bad)) { steps++; yield return true; yield return true; }
            res.Close();
            GD.Print($"{(bad.Count == 0 ? "PASS" : "FAIL")}  ui: pause, builds and results by mouse: {steps} steps, {bad.Count} problems");
            foreach (string b in bad) GD.Print("        " + b);
            fitOk &= bad.Count == 0;
        }

        // N1 Issue 21: the gallery passes the ui-matrix fit pass (every component state, 1–4P, 100/115/130%) at the Deck's
        // 16:10 and at 16:9; the full matrix (4K, 720p, 21:9 and 4:3 smoke, colour sheets) is game/tools/ui-matrix.ps1.
        var gallery = new FitTally();
        foreach (bool step in GalleryFit(MatrixResolutions("1280x800,1920x1080"), gallery, null)) yield return step;
        GD.Print($"{(gallery.Ok ? "PASS" : "FAIL")}  ui gallery fit: {gallery.States} gallery states ({gallery.Drawn} with text) at 1280x800 and 1920x1080, 1-4P, 100/115/130%; {gallery.Issues.Count} issues");
        foreach (string i in gallery.Issues.Take(40)) GD.Print("        " + i);
        if (gallery.Issues.Count > 40) GD.Print($"        … {gallery.Issues.Count - 40} more");
        fitOk &= gallery.Ok;

        // Flash rules (§20.7.2): the crowd scene with every flash routed through A11y.Flash, off and on.
        bool flashOk = true;
        foreach (bool reduce in new[] { false, true })
        {
            A11y.FlashReduction = reduce;
            A11y.Log = [];
            var world = new World(content, CrowdScene.Setup(content));
            var holder = new Node3D();
            AddChild(holder);
            var view = new WorldView(holder, content);
            var commands = new PlayerCommand[SimConstants.MaxPlayers];
            for (int t = 0; t < 240; t++)
            {
                CrowdScene.TopUp(world);
                world.Step(commands);
                view.OnStep(world);
                view.Render(world, 1f, (float)SimConstants.TickSeconds);
                if (t % 4 == 0) yield return true;
            }
            List<string> bad = A11y.Violations(A11y.Log, reduce);
            bool ok = bad.Count == 0 && A11y.Log.Count > 0;
            flashOk &= ok;
            GD.Print($"{(ok ? "PASS" : "FAIL")}  flash rules (flash reduction {(reduce ? "on" : "off")}): {A11y.Log.Count} kinds logged ({string.Join(", ", A11y.Log.Keys.Order())}){(bad.Count > 0 ? "; " + string.Join("; ", bad) : "")}");
            holder.QueueFree();
        }
        A11y.FlashReduction = false;
        A11y.Log = null;
        if (!fitOk || !flashOk) _probeExit = 1;
    }

    /// <summary>Every screen state the probe draws (built fresh per text size, so layouts that cache sizes rebuild).</summary>
    private IEnumerable<Shot> Shots(ContentSet content)
    {
        // Main menu pages, Settings and the Lab (a scratch profile with research to spend and one NEW unlock).
        var labProfile = new ProfileData { ResearchData = 129, Unlocks = ["item/minimalist-kit"], NewUnlocks = ["item/minimalist-kit"] };
        var menu = new Ui.MainMenu(this, new GS())
        {
            Topics = Evolve.Core.Menus.HelpBook.Build(Evolve.Core.Menus.HelpDoc.Load(MenuFile("help.json")), content),
            Playtest = Evolve.Core.Menus.PlaytestDoc.Load(MenuFile("playtest.json")),
            Unavailable = sc => sc.Unavailable(content),
            BuildLine = "v0.0.0-beta.10+999.0000000 · content 00000000",
            Lab = new Ui.LabHost { Content = content, Profile = () => labProfile, Buy = id => LabRules.Purchase(content, labProfile, id, _ => true) },
            Codex = NewCodex(content, () => labProfile),
        };
        DeviceId[] pads = [.. Enumerable.Range(0, 4).Select(i => DeviceId.Pad(90 + i)), DeviceId.KeyboardMouse];
        foreach ((string name, Action show) in menu.ProbeStates(pads))
            yield return new Shot("menu " + name, () => { show(); menu.Redraw(); });
        // HELP / SETTINGS opened from a 4-player pause: 130% stops at 115% there (Q-182).
        yield return new Shot("menu settings from pause 4P", () => { menu.OpenPage(settings: true, 4); menu.Redraw(); });
        yield return new Shot("menu help from pause 4P", () => { menu.OpenPage(settings: false, 4); menu.Redraw(); });
        menu.Close();
        // The codex again with everything found: every entry's own text.
        ProfileData full = EverythingFound(content);
        var found = new Ui.MainMenu(this, new GS()) { Codex = NewCodex(content, () => full) };
        foreach ((string name, Action show) in found.CodexProbeStates()) yield return new Shot("menu full " + name, () => { show(); found.Redraw(); });
        found.Close();

        // Select at 1–4 joined, P1 on a locked subject (its unlock box).
        for (int n = 1; n <= 4; n++)
        {
            int count = n;
            Ui.SelectScreen? sel = null;
            yield return new Shot($"select {n}P", () =>
            {
                sel = new Ui.SelectScreen(this, content, new SlotRouter(), new ProfileData { ResearchData = 30 });
                for (int i = 0; i < count; i++) sel.Join(DeviceId.Pad(90 + i));
                int locked = Enumerable.Range(0, sel.State.Entries).FirstOrDefault(k => sel.State.Roster.Count > k && sel.State.IsLocked(sel.State.Roster[k]));
                for (int k = 0; k < locked; k++) sel.State.Move(0, +1);
                sel.Update(1.0 / 60.0, []);
            }, () => sel?.Close());
            // Run setup open on the last run, every subject shown in turn, and the Info / Controls sheets (N2).
            for (int k = 0; k <= content.CharacterList.Count + 3; k++)
            {
                int kk = k;
                yield return new Shot($"select {n}P state {k}", () =>
                {
                    sel = new Ui.SelectScreen(this, content, new SlotRouter(), new ProfileData { ResearchData = 30 }, content.Difficulties.Take(3).Select(d => d.Id).ToArray());
                    for (int i = 0; i < count; i++) sel.Join(DeviceId.Pad(90 + i));
                    for (int i = 0; i < kk; i++) sel.State.Move(count - 1, +1);
                    if (kk % 2 == 0) sel.Script(0, "Start RB right");
                    else sel.Script(count - 1, kk % 4 == 1 ? "Y RB" : "X");
                    if (kk == content.CharacterList.Count + 3) for (int i = 0; i < count; i++) { sel.State.Confirm(i); sel.State.Move(i, 1); }
                    for (int f = 0; f < 150; f++) sel.Update(1.0 / 60.0, []);
                }, () => sel?.Close());
            }
        }

        // The starting weapons: the picker open on the first and the last one of every subject that has a choice.
        for (int n = 1; n <= 4; n += 3)
            for (int k = 0; k < content.CharacterList.Count; k++)
                foreach (bool last in new[] { false, true })
                {
                    int count = n, kk = k;
                    bool end = last;
                    Ui.SelectScreen? sel = null;
                    yield return new Shot($"select {n}P weapons {k}{(last ? " last" : "")}", () =>
                    {
                        sel = new Ui.SelectScreen(this, content, new SlotRouter(), full);
                        for (int i = 0; i < count; i++) { sel.Join(DeviceId.Pad(90 + i)); for (int m = 0; m < kk; m++) sel.State.Move(i, +1); if (end) sel.State.StepStart(i, -1); sel.Script(i, "RB"); }
                        for (int f = 0; f < 60; f++) sel.Update(1.0 / 60.0, []);
                    }, () => sel?.Close());
                }

        // The break at 1–4P (two seeds, so different shop cards): every section, then the build sheet.
        for (int k = 0; k < 8; k++)
        {
            int n = k % 4 + 1;
            var s = new RunSession(content, new WorldSetup { Seed = (ulong)(k + 1), PlayerCount = n, PlayerWeapons = Enumerable.Repeat(content.Defaults.Weapon, n).ToArray(), Run = "run/test-3" });
            // Seeds 5–8 hold long names with elements, and an Evolved tier (2P tile "Cryo Gre…", 2026-11-17).
            string[] guns = k < 4 ? ["give weapon railgun 1 2", "give weapon tesla-coil 1 2"] : ["give weapon cryo-grenade 1 2", "give weapon cryoflare-beacon 1 1", "give weapon cattle-prod 1 2"];
            string[] lines = ["give currency 300", .. guns, "give mutation hydra-gland 1", "level", "level", "wave win"];
            foreach (string line in lines)
                s.Console(line);
            // Seeds 5–8 take P1's stat pick, so PICKS shows a mutation pick (its strain row and set line, G5 2026-11-17).
            if (k >= 4 && s.World.CurrentOffer(0) is { Kind: PickKind.Stat }) s.Act(new Evolve.Core.Runs.BreakCommand(0, "action/pick", null, 0));
            var screen = new Ui.BreakScreen(this) { OpenDelay = 0 };
            screen.Update(s.World, 1.0 / 60.0, _ => default, c => s.Act(c));
            for (int section = 0; section <= 4; section++)
            {
                int sec = section;
                yield return new Shot($"break {n}P seed {k + 1} {(sec < 4 ? "section " + sec : "build sheet")}", () =>
                {
                    screen.ProbeState(Math.Min(sec, 3), sec == 4);
                    screen.Update(s.World, 1.0 / 60.0, _ => default, c => s.Act(c));
                });
            }
            for (int modal = 0; modal <= 1; modal++)
            {
                int m = modal;
                yield return new Shot($"break {n}P seed {k + 1} {(m == 0 ? "shop details" : "craft preview")}", () => { screen.ProbeModal(s.World, m); screen.Update(s.World, 1.0 / 60.0, _ => default, c => s.Act(c)); });
            }
            for (int at = 0; at < 5; at++) // the shop's box explains one thing at a time: every offer, then its buttons
                {
                    (int row, int col) = at < 4 ? (0, at) : (1, 0);
                    yield return new Shot($"break {n}P seed {k + 1} shop {row}.{col}", () => { screen.ProbeShop(row, col); screen.Update(s.World, 1.0 / 60.0, _ => default, c => s.Act(c)); });
                }
            screen.ProbeHide();
        }

        // The special shop: five offers and the team's revive, then with that revive asked for (a banner in the other panels), Tips on.
        for (int n = 1; n <= 4; n++)
        {
            var s = new RunSession(content, new WorldSetup { Seed = (ulong)n, PlayerCount = n, PlayerWeapons = Enumerable.Repeat(content.Defaults.Weapon, n).ToArray(), Run = "run/biome-1" });
            foreach (string line in new[] { "god all on", "run goto 5", "wave win", "branch force 2", "run goto 6", "give weapon cryo-grenade all 2", "give weapon sledge all 2", "wave win", "give currency 400 all" }) s.Console(line);
            if (!s.World.ChargeOfferNow.Offered) throw new InvalidOperationException("the shop probe did not reach the special shop");
            var screen = new Ui.BreakScreen(this) { OpenDelay = 0, Tips = TipTexts, TipsOn = _ => true };
            void Step() => screen.Update(s.World, 1.0 / 60.0, _ => default, c => s.Act(c));
            Step();
            foreach (bool asked in n > 1 ? new[] { false, true } : [false])
                for (int at = 0; at < 7; at++)
                {
                    (int row, int col) = at < 5 ? (0, at) : (1, at - 5);
                    bool ask = asked;
                    yield return new Shot($"special shop {n}P{(ask ? ", revive asked" : "")} {row}.{col}", () =>
                    {
                        if (ask && s.World.PendingChargeBuy == null) s.Act(new Evolve.Core.Runs.BreakCommand(0, "action/charge-buy"));
                        screen.ProbeShop(row, col);
                        Step();
                    });
                }
            screen.ProbeHide();
        }

        // PICKS, Tips on: every card and the reroll button, through enough rerolls to see most cards. A stat pick, then a
        // mutation with free slots, then one with every slot full (swaps, sets won and lost), then with the others READY (the banner).
        for (int n = 1; n <= 4; n++)
            foreach (string stage in new[] { "stat", "mutation", "swap", "banner" })
            {
                int count = n;
                var s = new RunSession(content, new WorldSetup { Seed = (ulong)n, PlayerCount = n, PlayerWeapons = Enumerable.Repeat(content.Defaults.Weapon, n).ToArray(), Run = "run/test-3" });
                foreach (string line in new[] { "give currency 9000 all", "give weapon cryo-grenade all", "give weapon sledge all" }) s.Console(line);
                if (stage is "swap" or "banner") foreach (string id in new[] { "targeting-eye", "hydra-gland", "cold-core", "frost-treads" }) s.Console($"give mutation {id} all");
                for (int p = 1; p <= n; p++) for (int k = 0; k < 3; k++) s.Console($"level {p}");
                s.Console("wave win");
                var screen = new Ui.BreakScreen(this) { OpenDelay = 0, Tips = TipTexts, TipsOn = _ => true };
                void Step() => screen.Update(s.World, 1.0 / 60.0, _ => default, c => s.Act(c));
                Step();
                if (stage != "stat") for (int p = 0; p < n; p++) s.Act(new Evolve.Core.Runs.BreakCommand(p, "action/pick", null, 0));
                if (stage == "banner") for (int p = 1; p < n; p++) s.Act(new Evolve.Core.Runs.BreakCommand(p, "action/ready"));
                PickKind want = stage == "stat" ? PickKind.Stat : PickKind.Mutation;
                if (s.World.CurrentOffer(0)?.Kind != want) throw new InvalidOperationException($"the picks probe did not reach a {want} pick");
                for (int roll = 0; roll < 6; roll++)
                    for (int at = 0; at < (roll == 0 ? 4 : 3); at++)
                    {
                        (int row, int col) = at < 3 ? (0, at) : (1, 0);
                        bool again = roll > 0 && at == 0;
                        yield return new Shot($"picks {n}P {stage} roll {roll} {row}.{col}", () =>
                        {
                            if (again) for (int p = 0; p < count; p++) s.Act(new Evolve.Core.Runs.BreakCommand(p, "action/reroll-pick"));
                            screen.ProbePicks(row, col);
                            Step();
                        });
                    }
                screen.ProbeHide();
            }

        // A bonus item pick (no reroll, so no bottom row): the starting picks go first.
        for (int n = 1; n <= 4; n++)
        {
            var s = new RunSession(content, new WorldSetup { Seed = (ulong)n, PlayerCount = n, PlayerWeapons = Enumerable.Repeat(content.Defaults.Weapon, n).ToArray(), Run = "run/biome-1" });
            foreach (string line in new[] { "god all on", "run goto 5", "wave win", "branch force 1", "run goto 6", "wave win" }) s.Console(line);
            for (int p = 0; p < n; p++)
                for (int k = 0; k < 20 && s.World.CurrentOffer(p) is { Kind: not PickKind.Item }; k++) s.Act(new Evolve.Core.Runs.BreakCommand(p, "action/pick", "replace", 0));
            if (s.World.CurrentOffer(0)?.Kind != PickKind.Item) throw new InvalidOperationException("the picks probe did not reach a bonus item");
            var screen = new Ui.BreakScreen(this) { OpenDelay = 0 };
            void Step() => screen.Update(s.World, 1.0 / 60.0, _ => default, c => s.Act(c));
            Step();
            for (int at = 0; at < 3; at++)
            {
                int col = at;
                yield return new Shot($"picks {n}P item {col}", () => { screen.ProbePicks(0, col); Step(); });
            }
            screen.ProbeHide();
        }

        // BUILD with serums and items owned (none, two each, all of them twice) under no crafts, two and four, with Tips on.
        string[] serums = [.. content.MutationList.Where(m => m.Kind == MutationKind.Serum).Select(m => m.Id)], owned = [.. content.ItemList.Select(i => i.Id)];
        for (int n = 1; n <= 4; n++)
            foreach ((string crafts, string[] guns) in new[] { ("no crafts", Array.Empty<string>()), ("2 crafts", ["cryo-grenade {0} 2", "tesla-coil {0} 2", "tesla-coil {0} 2"]), ("4 crafts", ["railgun {0} 2", "tesla-coil {0} 2", "tesla-coil {0} 2"]) })
                foreach (int kinds in new[] { 0, 2, 99 })
                {
                    var s = new RunSession(content, new WorldSetup { Seed = 1, PlayerCount = n, PlayerWeapons = Enumerable.Repeat(content.Defaults.Weapon, n).ToArray(), Run = "run/test-3" });
                    for (int p = 1; p <= n; p++)
                    {
                        foreach (string gun in guns) s.Console("give weapon " + string.Format(System.Globalization.CultureInfo.InvariantCulture, gun, p));
                        for (int copy = 0; copy < (kinds > 2 ? 2 : 1); copy++)
                        {
                            foreach (string id in serums.Take(kinds)) s.Console($"give mutation {id} {p}");
                            foreach (string id in owned.Take(kinds)) s.Console($"give item {id} {p}");
                        }
                    }
                    s.Console("wave win");
                    var screen = new Ui.BreakScreen(this) { OpenDelay = 0, Tips = TipTexts, TipsOn = _ => true };
                    yield return new Shot($"build {n}P {crafts}, {kinds} owned", () => { screen.Update(s.World, 1.0 / 60.0, _ => default, c => s.Act(c)); screen.ProbeState(2, false); },
                        Must: kinds > 0 ? "serum" : null); // the names, or at least how many
                    // The box explains one thing at a time: a body slot, a weapon, a quarter's list buttons, the first and last box of each list.
                    if (kinds != 2)
                        foreach ((string kind, int index) in new[] { ("slot", 0), ("slot", 2), ("tile", 0), ("tile", -1), ("serums", 0), ("items", 0), ("serum", 0), ("serum", -1), ("item", 0), ("item", -1) })
                            yield return new Shot($"build {n}P {crafts}, {kinds} owned, {kind} {index}", () => { screen.ProbeBuild(s.World, kind, index); screen.Update(s.World, 1.0 / 60.0, _ => default, c => s.Act(c)); });
                    screen.ProbeHide();
                }

        // 2P BUILD writes each weapon's name under its picture: every weapon in the game, four at a time.
        foreach (WeaponDef[] four in content.WeaponList.Chunk(4))
        {
            var s = new RunSession(content, new WorldSetup { Seed = 1, PlayerCount = 2, PlayerWeapons = Enumerable.Repeat(four[0].Id, 2).ToArray(), Run = "run/test-3" });
            foreach (WeaponDef gun in four.Skip(1)) s.Console($"give weapon {gun.Id} all");
            s.Console("wave win");
            var screen = new Ui.BreakScreen(this) { OpenDelay = 0 };
            // Focus stays on another tile, so the box doesn't say the name for it.
            for (int k = 0; k < four.Length; k++)
            {
                int other = k == 0 ? 1 : 0;
                yield return new Shot($"build 2P names {four[k].Id}", () => { screen.Update(s.World, 1.0 / 60.0, _ => default, c => s.Act(c)); screen.ProbeBuild(s.World, "tile", other); screen.Update(s.World, 1.0 / 60.0, _ => default, c => s.Act(c)); },
                    Must: four[k].ShortDisplay.Split(' ')[0][..Math.Min(5, four[k].ShortDisplay.Split(' ')[0].Length)]);
            }
            screen.ProbeHide();
        }

        // The prep break (starting picks) and a pick that replaces an implant, then the Exchange: TRADE and its three composers.
        for (int n = 1; n <= 4; n++)
        {
            var s = new RunSession(content, new WorldSetup { Seed = 1, PlayerCount = n, PlayerWeapons = Enumerable.Repeat(content.Defaults.Weapon, n).ToArray(), Run = "run/biome-1" });
            for (int p = 1; p <= n; p++)
                foreach (string implant in new[] { "hydra-gland", "reactive-plating" }) s.Console($"give mutation {implant} {p}");
            var screen = new Ui.BreakScreen(this) { OpenDelay = 0 };
            void Step() => screen.Update(s.World, 1.0 / 60.0, _ => default, c => s.Act(c));
            Step();
            yield return new Shot($"prep {n}P", () => { screen.ProbeState(0, false); Step(); });
            for (int at = 0; at < 3; at++)
            {
                int col = at;
                yield return new Shot($"prep {n}P card {col}", () => { screen.ProbePicks(0, col); Step(); });
            }
            yield return new Shot($"prep {n}P replace", () => { screen.ProbeModal(s.World, 2); Step(); });
            screen.ProbeHide();
            if (n == 1) continue;
            foreach (string line in new[] { "run goto 5", "wave win", "branch force 3", "run goto 6", "wave win", "give weapon flare-pistol 1 2" }) s.Console(line);
            for (int p = 1; p <= n; p++) s.Console($"give currency 400 {p}");
            screen = new Ui.BreakScreen(this) { OpenDelay = 0 };
            Step();
            yield return new Shot($"exchange {n}P", () => { screen.ProbeState(4, false); Step(); });
            for (int modal = 3; modal <= 5; modal++)
            {
                int m = modal;
                yield return new Shot($"exchange {n}P composer {m - 2}", () => { screen.ProbeModal(s.World, m); Step(); });
            }
            // P1 asks P2: the outgoing row and the request banner.
            s.Act(new Evolve.Core.Runs.BreakCommand(0, "action/gift", "20", 1));
            yield return new Shot($"exchange {n}P request", () => { screen.ProbeState(4, false); Step(); });
            screen.ProbeHide();
        }

        // The pause card (design/ui/pause-menu.md §2): opened by P1 and by P4 in a 4P run, an auto-pause reason, and READY.
        {
            var s = new RunSession(content, new WorldSetup { PlayerCount = 4, PlayerWeapons = Enumerable.Repeat(content.Defaults.Weapon, 4).ToArray(), Run = content.Defaults.Run });
            var pause = new Ui.PauseMenu(this);
            yield return new Shot("pause by P1", () => pause.ProbeShow(s.World, 0), pause.Hide);
            yield return new Shot("pause by P4", () => pause.ProbeShow(s.World, 3), pause.Hide);
            yield return new Shot("pause auto", () => pause.ProbeShow(s.World, -1, "window lost focus"), pause.Hide);
            yield return new Shot("pause ready", () => pause.ProbeShow(s.World, 0, ready: true), pause.Hide);
            yield return new Shot("pause tips toggled", () => pause.ProbeShow(s.World, 3, tipsOff: true), pause.Hide);
            pause.Preview = () => ("Research data +14", "Fights cleared · 2 +10 · Fights failed · 2 +4 · Hard ×1.4 +6", true);
            yield return new Shot("pause abandon card", () => pause.ProbeShow(s.World, 1, abandon: true), pause.Hide);
            yield return new Shot("pause restart countdown", () => pause.ProbeShow(s.World, 2, restart: true, countdown: true), pause.Hide);
            pause.Preview = () => ("No fight finished · no research data", "", false);
            yield return new Shot("pause abandon, no research", () => pause.ProbeShow(s.World, 0, abandon: true), pause.Hide);
        }

        // Results at 1–4P after a lost run: research + a completed challenge (the NEW UNLOCK card), the card docked,
        // the 2P+ research modal and build details.
        for (int n = 1; n <= 4; n++)
        {
            var s = new RunSession(content, new WorldSetup { PlayerCount = n, PlayerWeapons = Enumerable.Repeat(content.Defaults.Weapon, n).ToArray(), Run = content.Defaults.Run });
            s.Console("god all on");
            s.Console("wave win");
            for (int p = 0; p < n; p++) s.Act(new Evolve.Core.Runs.BreakCommand(p, "action/ready"));
            s.Step(new PlayerCommand[SimConstants.MaxPlayers]);
            for (int p = 1; p <= n; p++) // a full build each: long names, evolved, every body slot, several strains
                foreach (string give in new[] { "weapon security-smg {0} 3", "weapon tesla-coil {0} 2", "weapon railgun {0} 2", "mutation cryo-lattice-implant {0}", "mutation frost-treads {0}", "mutation shard-spine {0}", "mutation coolant-serum {0}", "mutation adrenal-serum {0}", "item ballistics-chip {0}" })
                    s.Console("give " + string.Format(System.Globalization.CultureInfo.InvariantCulture, give, p));
            s.Console("wave lose");
            var counted = new Evolve.Core.Telemetry.RunTelemetry(s.World);
            var res = new Ui.ResultsScreen(this) { StatsOf = counted.LivePlayer };
            res.Open(s.World);
            ApplyResult applied = ProfileRules.Apply(new ProfileData(), s.BuildRunResult() with { Tainted = false }, "2026-11-14", content);
            var done = new ChallengeOutcome("challenge/steady-hand", "Steady Hand", true, n - 1, ["character/sightline"],
                [UnlockRules.UnlockLine(content, "character/sightline")], new(1, 2), new(2, 2), "2/2");
            res.Research = new Ui.ResearchView(applied with { Challenges = [done], OpenedStep = content.Difficulties[^1] }, 64, 64 + applied.Research, true, false, LabRules.Next(content, applied.Profile));
            foreach (DifficultyDef opened in content.Difficulties.Skip(1))
                yield return new Shot($"results {n}P opens {opened.Display}", () =>
                {
                    res.Research = new Ui.ResearchView(applied with { Challenges = [done], OpenedStep = opened }, 64, 64 + applied.Research, true, false, LabRules.Next(content, applied.Profile));
                    res.ProbeState(card: false, research: false, details: false, step: true);
                });
            yield return new Shot($"results {n}P card", () => res.ProbeState(card: true, research: false, details: false));
            yield return new Shot($"results {n}P", () => res.ProbeState(card: false, research: false, details: false));
            yield return new Shot($"results {n}P research", () => res.ProbeState(card: false, research: true, details: false));
            for (int page = 0; page < 4; page++) // the build sheet's pages, RUN STATS last (fewer pages: the last one again)
            {
                int pg = page;
                yield return new Shot($"results {n}P build {page + 1}", () => res.ProbeState(card: false, research: false, details: true, page: pg));
            }
            res.Close();
            var builds = new Ui.BuildsPage(this);
            yield return new Shot($"pause builds {n}P", () => builds.Show(s.World), builds.Hide);
        }

        // The wave HUD at 1–4P (corner panels, objective, in-world HP bars).
        for (int n = 1; n <= 4; n++)
        {
            var s = new RunSession(content, new WorldSetup { PlayerCount = n, PlayerWeapons = Enumerable.Repeat(content.Defaults.Weapon, n).ToArray(), Run = content.Defaults.Run });
            s.Console("god all on");
            var holder = new Node3D();
            AddChild(holder);
            var view = new WorldView(holder, content);
            var hud = new Ui.WaveHud(this, view) { Visible = true };
            for (int t = 0; t < 120; t++) s.Step(new PlayerCommand[SimConstants.MaxPlayers]);
            yield return new Shot($"wave HUD {n}P", () =>
            {
                view.Render(s.World, 1f, 1f / 60f);
                hud.Update(s.World, 1.0 / 60.0);
            }, () => { hud.Update(null, 0); holder.QueueFree(); });
        }
    }
}
