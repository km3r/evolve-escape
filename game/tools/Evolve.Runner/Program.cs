using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using Evolve.Core.Content;
using Evolve.Core.Replay;
using Evolve.Core.Runs;
using Evolve.Core.Scenes;
using Evolve.Core.Simulation;

// evolve-runner: headless entry point for agents.
//   evolve-runner validate [--content <dir>]          list every content error and warning (exit 1 on errors)
//   evolve-runner smoke  [--content <dir>]            load content, run the crawler-ring scene, verify its replay
//   evolve-runner replay <file> [--content <dir>]     re-simulate a replay and check every checkpoint hash
//   evolve-runner run [--seeds N] [--players 1..4] [--first-seed S] [--wave <id> | --run <id>] [--character <id>[,..per slot] [--keep-weapons]] [--difficulty <id>] [--unlocks all|fresh] [--profile perfect|skilled|human-normal|novice[,..per slot]] [--policy <id>[,..per slot]] [--jobs N] [--set <key>=<value>]... [--jsonl <file|->] [--replay-out <dir>] [--god] [--profile-set <knob=value,..>] [--force-branch N] [--hashes] [--budget-ms X] [--report <md>]
//                                                    bots play the wave once per seed; per-run table + summary (JSONL: one record per run)
//   evolve-runner sweep --cells <file|-> --out <dir> [--seeds N] [--first-seed S] [--jobs N] [--only <regex>] [--stop-at <win %>]
//                                                    many bot-run cells in one process, one JSONL file each; finished cells are skipped (SweepCommand.cs)
//   evolve-runner broken --step <easy..a5> [--hunt <dir>]   how often runs end in a broken build, by accident and on purpose (BrokenCommand.cs)
//   evolve-runner interest --step <easy..a5> [...]   is it interesting: shop choice, builds that win, pairs, play styles, piece values, likely duplicates (InterestCommand.cs)
//   evolve-runner hunt --step <easy..a5> [--long] [--seed N] [--jobs N] [--out <dir>]   the strongest builds of a ladder step (HuntCommand.cs)
//   evolve-runner odds [--pool <name>] [--strains 6x3+4] [--seed S] [--trials N] [--report 1117]
//                                                    Q-140 offer odds (mutation sets, fusion) under the content's rules
//   evolve-runner golden [--update]                  compare the fixed scenario's hash with game/tools/golden-hash.txt
//   evolve-runner goldens [--update [--note <text>]] [--only <id prefix>] [--fixture <dir>]
//                                                    per wave type and boss at 1P/4P, hash sequences on the frozen fixture pack
//                                                    (game/fixtures/m6, goldens in its goldens.json; N1 Issue 3)
//   evolve-runner sfx [--out <dir>] [--only <prefix>] | sfx --mix [--run <id>] [--players N] [--seeds N] [--feedback <file>] [--wav <file> [--wav-wave N] [--wav-seconds S]] write every placeholder sound to .wav for listening (docs/audio/direction.md)
//   evolve-runner interactions-rows [--check] [--doc <interactions.md>] [--out <md>]
//                                                    write docs/design/interactions-rows.md from the content and interactions.md §12
//                                                    (N1 Issue 12); --check exits 1 if the file on disk is out of date
//   evolve-runner new <kind> <name> [--display "Name"] [--pack <dir|name>] [--docs <dir>] [--dry-run] [--remove]
//                                                    scaffold a weapon/enemy/character/item/mutation/arena/boss (N1 Issue 13):
//                                                    data + greybox presentation + spec stub, then interactions-rows + validate
//   evolve-runner playtest-report <session-dir | playtests-root>   rebuild report.md/.html (a root also gets digest.md)
//   every command takes --tune <files>:<path>=<v> or --tune knob:<id>=<v> (repeatable): content patches (playtest tuning)
// Exit codes: 0 ok, 1 check failed (or budget breach), 2 bad content or arguments, 3 sim crash (bundle written).

try
{
    string command = args.Length > 0 ? args[0] : "help";
    return command switch
    {
        "validate" => Validate(args),
        "smoke" => Smoke(args),
        "replay" => Replay(args),
        "run" => RunBots(args),
        "golden" => Golden(args),
        "goldens" => Goldens(args),
        "sweep" => TryLoad(args, out ContentSet sweepContent, out string sweepRoot) ? SweepCommand.Run(args, sweepContent, CrashDir(sweepRoot)) : 2,
        "interest" => TryLoad(args, out ContentSet interestContent, out string interestRoot) ? Plain(() => InterestCommand.Run(args, interestContent, interestRoot)) : 2,
        "broken" => TryLoad(args, out ContentSet brokenContent, out string brokenRoot) ? Plain(() => BrokenCommand.Run(args, brokenContent, brokenRoot)) : 2,
        "hunt" => TryLoad(args, out ContentSet huntContent, out string huntRoot) ? Plain(() => HuntCommand.Run(args, huntContent, huntRoot)) : 2,
        "economy" => Economy(args),
        "odds" => Odds(args),
        "lab" => LabCommand.Run(args, ContentRoot(args)),
        "sfx" => Sfx(args),
        "migrate" => Migrate(args),
        "interactions-rows" => InteractionsRows(args),
        "new" => New(args),
        "playtest-report" => PlaytestReportCmd(args),
        _ => Usage(command == "help" ? 0 : 2),
    };
}

catch (SimCrashException crash)
{
    Console.Error.WriteLine($"CRASH at tick {crash.Tick}: {crash.InnerException?.Message}");
    Console.Error.WriteLine($"crash bundle: {crash.BundlePath}");
    return 3;
}

// N1 Issue 13: scaffold a kind (NewCommand.cs), then regenerate interactions-rows.md (when the repo's docs sit next to this
// content) and validate. Exit 0 = written and valid, 1 = written but validate failed, 2 = bad arguments or nothing written.
static int New(string[] args)
{
    NewCommand.Outcome o = NewCommand.Run(args, ContentRoot(args));
    if (o.Code != 0 || !o.Wrote || o.ContentRoot == null) return o.Code;
    string root = o.ContentRoot;
    if (RepoPath(root, Path.Combine("..", "docs", "design"), "interactions.md") != null)
    {
        int rows = InteractionsRows(["interactions-rows", "--content", root]);
        if (rows != 0) Console.WriteLine($"interactions-rows exited {rows}");
    }
    else Console.WriteLine("note: no docs/design/interactions.md next to this content; interactions-rows.md not regenerated");
    if (args.Contains("--remove")) return 0;
    Console.WriteLine();
    int code = Validate(["validate", "--content", root]);
    Console.WriteLine(code == 0 ? "new: validate PASS" : "new: validate FAILED (the files above stay; fix them, or undo with --remove)");
    return code == 0 ? 0 : 1;
}
// A mistyped number, bot or step is the caller's mistake: one line and exit 2, no stack trace.
static int Plain(Func<int> command)
{
    try { return command(); }
    catch (Exception ex) when (ex is ArgumentException or FormatException or OverflowException) { Console.Error.WriteLine(ex.Message); return 2; }
}
static int Usage(int code)
{
    Console.WriteLine("usage: evolve-runner validate | smoke | replay <file> | run [--seeds N] [--players 1..4] [--first-seed S] [--wave <id> | --run <id>] [--character <id>[,..per slot] [--keep-weapons]] [--difficulty <id>] [--unlocks all|fresh] [--profile p | --profile p1,p2,..] [--policy id | --policy id1,id2,..] [--jobs N] [--set <key>=<value>]... [--jsonl <file|->] [--replay-out <dir>] [--god] [--profile-set <knob=value,..>] [--force-branch N] [--hashes] [--budget-ms X] [--console <line>]... [--telemetry <dir>] [--report <md>] | " + SweepCommand.Usage + " | " + HuntCommand.Usage + " | " + BrokenCommand.Usage + " | " + InterestCommand.Usage + " | odds [--pool today|3x|3x-2p|q141|30|30-q141] [--seed S] [--trials N] [--report 1117] | golden [--update] | playtest-report <dir> | goldens [--update [--note <text>]] [--only <id prefix>] [--fixture <dir>] | sfx [--out <dir>] [--only <prefix>] | sfx --mix [--run <id>] [--players N] [--seeds N] [--feedback <file>] [--wav <file> [--wav-wave N] [--wav-seconds S]] | interactions-rows [--check] [--doc <md>] [--out <md>] | " + NewCommand.Usage + " | migrate [--content <root>] [--pack <dir>] | economy [--run <id>] [--seeds N] [--players 1,4] [--difficulty <id>] [--set <registry.field>=a,b,c | --set <file.json>:<json.path>=a,b] [--profile perfect|skilled|human-normal|novice [--god]] [--profile-set Knob=v,Knob=v] [--character <id>] [--console <line>]... [--no-god] [--csv f] [--report f]   (all take --content <dir> and --tune ...)");
    return code;
}

// Lists every content problem (errors and warnings) in one run. Exit 0 = no errors, 1 = errors, 2 = folder not found.
static int Validate(string[] args)
{
    string? root = ContentRoot(args);
    if (root == null)
    {
        Console.Error.WriteLine("content folder not found (pass --content <dir>)");
        return 2;
    }
    LoadResult result = ContentLoader.Load(root);
    Console.WriteLine($"validating {Path.GetFullPath(root)}");
    Console.WriteLine(result.Report);
    if (result.Ok)
        Console.WriteLine($"OK: {result.Content!.WeaponList.Count} weapons, {result.Content.EnemyList.Count} enemies, fingerprint {result.Content.Fingerprint}");
    // Difficulty lint rule 7: anchor bot profiles are tooling, so the runner checks them, not the loader.
    int badAnchors = 0;
    foreach (DifficultyDef d in result.Content?.Difficulties ?? [])
    {
        if (d.AnchorBotProfile == null) continue;
        try { Evolve.Core.Bots.BotProfile.ByName(d.AnchorBotProfile); }
        catch (ArgumentException ex) { Console.WriteLine($"ERROR registries/difficulties.json [{d.Id}.anchorBotProfile]: {ex.Message}"); badAnchors++; }
    }
    // Palette lint (ui-ux §20.7.5, M4 Issue 9): presentation data, so the runner checks it, not the loader.
    string palette = Path.Combine(root, "base", "presentation", "palette.json");
    int badPalette = 0;
    if (File.Exists(palette))
        foreach (string issue in Evolve.Core.Feedback.PaletteLint.Check(Evolve.Core.Feedback.PaletteDef.Load(palette)))
        {
            Console.WriteLine($"ERROR presentation/palette.json: {issue}");
            badPalette++;
        }
    // UI data (ADR-0006, N1 Issue 20): the theme lint (contrast in 4 views + greyscale, ΔE of caution tokens, the
    // 22 px floor, required tokens), the glyph index, the settings rows.
    var theme = Evolve.Ui.UiTheme.Load(root);
    var glyphs = Evolve.Ui.GlyphIndex.Load(root, theme);
    var settingsBook = Evolve.Ui.SettingsBook.Load(root);
    List<string> themeIssues = Evolve.Ui.UiThemeLint.Check(theme, out List<string> waived);
    foreach (string issue in themeIssues.Concat(glyphs.Errors).Concat(settingsBook.Errors))
    {
        Console.WriteLine($"ERROR {issue}");
        badPalette++;
    }
    foreach (string w in settingsBook.Warnings) Console.WriteLine($"WARNING {w}");
    // N1 Issue 21: the router data (screens.json, break-sections.json, menu.json, pause.json).
    (List<string> routerErrors, List<string> routerWarnings) = Evolve.Ui.Router.CoreUi.Validate(root, theme, glyphs);
    foreach (string e in routerErrors) { Console.WriteLine($"ERROR {e}"); badPalette++; }
    foreach (string w in routerWarnings) Console.WriteLine($"WARNING {w}");
    foreach (string w in waived) Console.WriteLine($"WARNING presentation/ui-theme.json [lint]: {w}");
    // Build-icon colours (ui-ux §21, F14): element and strain colours live with their content, thresholds in palette.json.
    if (result.Content is ContentSet built)
    {
        foreach (string w in Evolve.Ui.CodexBook.Load(root).Gaps(built, Evolve.Core.Profile.LadderRules.Runs(built))) Console.WriteLine($"WARNING {w}");
        var bl = Evolve.Core.Feedback.PaletteDef.Load(palette).BuildLint;
        var groups = new[]
        {
            ("elements", built.Elements.Select(e => (e.Display, e.Color, e.Glyph)).ToList()),
            ("strains", built.StrainList.Select(s => (s.Display, s.Color ?? "", s.Glyph)).ToList()),
        };
        foreach (var (name, members) in groups)
            foreach (string issue in Evolve.Core.Feedback.PaletteLint.CheckGroup(name, members, bl))
            {
                Console.WriteLine($"ERROR presentation/palette.json [buildLint]: {issue}");
                badPalette++;
            }
        // N1 Issue 11: presentation records, coverage and the tag doc, all as file › field › message.
        var lint = new List<ValidationIssue>();
        // Sound coverage (M6 SFX, docs/audio/direction.md §6): an event nothing answers plays nothing (error); a generic
        // fallback or an unreachable cue is a warning.
        var sounds = new Evolve.Core.Feedback.SoundMap(Evolve.Core.Feedback.FeedbackDef.Load(Path.Combine(root, "base", "presentation", "feedback.json")));
        (List<string> noSound, List<string> soundWarnings) = Evolve.Core.Feedback.SoundCoverage.Check(sounds, built);
        lint.AddRange(noSound.Select(m => new ValidationIssue(Severity.Error, "presentation/feedback.json", "cues", m)));
        lint.AddRange(soundWarnings.Select(m => new ValidationIssue(Severity.Warning, "presentation/feedback.json", "cues", m)));
        // Icon coverage (ui-ux §21): what the build strip and cards draw has a glyph (else a letter or a dot; a warning).
        lint.AddRange(Evolve.Ui.IconCoverage.Check(glyphs, built));
        // N1 Issue 24 (interactions.md §16.10): every element has a verb and a blurb; hints.json rows name known triggers and fields.
        lint.AddRange(Evolve.Ui.ElementTextLint.Check(built));
        lint.AddRange(Evolve.Ui.HintBook.Load(root).Errors.Select(m => new ValidationIssue(Severity.Error, "presentation/hints.json", "hints", m)));
        // Presentation records: strict parse (unknown fields fail), model coverage (G9), references, res:// files.
        string? client = RepoPath(root, "client", "project.godot");
        lint.AddRange(Evolve.Ui.PresentationLint.Check(Evolve.Ui.PresentationBook.Load(root), built, client == null ? null : Path.GetDirectoryName(client)));
        // Music (Q-171): known biomes and states; a missing file is a warning (it plays as silence).
        Evolve.Ui.MusicDef music = Evolve.Ui.MusicDef.Load(root, out List<ValidationIssue> musicIssues);
        lint.AddRange(musicIssues);
        lint.AddRange(music.Check(built, client == null ? null : Path.GetDirectoryName(client)));
        if (client == null) Console.WriteLine("note: no game/client next to this content folder; res:// model files not checked");
        // tags.json ↔ interactions.md §1 (rule 4), with the reasoned gaps in game/tools/lint-allow.json.
        if (RepoPath(root, Path.Combine("..", "docs", "design"), "interactions.md") is string doc)
        {
            Dictionary<string, string> allow = Evolve.Ui.TagDocLint.LoadAllowList(RepoPath(root, "tools", "lint-allow.json"), lint);
            lint.AddRange(Evolve.Ui.TagDocLint.Check(built.Tags, File.ReadAllText(doc), allow));
            // N1 Issue 12 (§12.1): the per-content rows' Checks, and a stale interactions-rows.md, as warnings
            // (check.ps1's rows step is the one that fails on a stale file).
            var rows = Evolve.Ui.InteractionRows.Generate(root, built, File.ReadAllText(doc));
            string rowsFile = Path.Combine(Path.GetDirectoryName(doc)!, Evolve.Ui.InteractionRows.FileName);
            lint.AddRange(rows.Errors.Select(m => new ValidationIssue(Severity.Warning, Evolve.Ui.InteractionRows.FileName, "generator", m)));
            lint.AddRange(rows.Checks.Select(m => new ValidationIssue(Severity.Warning, Evolve.Ui.InteractionRows.FileName, "checks", m)));
            if (!Evolve.Ui.InteractionRows.IsCurrent(rowsFile, rows.Text))
                lint.Add(new ValidationIssue(Severity.Warning, Evolve.Ui.InteractionRows.FileName, "stale", $"out of date with the content or interactions.md §12; run {Evolve.Ui.InteractionRows.Command}"));
        }
        else Console.WriteLine($"note: {Evolve.Ui.TagDocLint.DocName} not found next to this content folder; tag doc check skipped");
        foreach (ValidationIssue issue in lint.OrderBy(i => i.Severity)) Console.WriteLine(issue);
        int lintErrors = lint.Count(i => i.Severity == Severity.Error);
        Console.WriteLine($"presentation, sound, icon and tag lints: {lintErrors} error(s), {lint.Count - lintErrors} warning(s)");
        badPalette += lintErrors;
    }
    return result.Report.HasErrors || badAnchors > 0 || badPalette > 0 ? 1 : 0;
}

// N1 Issue 12: docs/design/interactions-rows.md from the content and interactions.md §12 (spec §12.1).
// Exit 0 = written (or current with --check), 1 = stale with --check, 2 = content, doc or generator error.
static int InteractionsRows(string[] args)
{
    bool check = args.Contains("--check");
    string? root = ContentRoot(args);
    if (root == null)
    {
        Console.Error.WriteLine("content folder not found (pass --content <dir>)");
        return 2;
    }
    string? doc = Opt(args, "--doc") ?? RepoPath(root, Path.Combine("..", "docs", "design"), "interactions.md");
    if (doc == null || !File.Exists(doc))
    {
        Console.Error.WriteLine($"{Evolve.Ui.TagDocLint.DocName} not found next to this content folder (pass --doc <file>)");
        return 2;
    }
    string output = Opt(args, "--out") ?? Path.Combine(Path.GetDirectoryName(Path.GetFullPath(doc))!, Evolve.Ui.InteractionRows.FileName);
    LoadResult result = ContentLoader.Load(root);
    if (!result.Ok)
    {
        Console.Error.WriteLine(result.Report);
        return 2;
    }
    var rows = Evolve.Ui.InteractionRows.Generate(root, result.Content!, File.ReadAllText(doc));
    foreach (string e in rows.Errors) Console.Error.WriteLine($"ERROR {e}");
    if (rows.Errors.Count > 0) return 2;
    if (check)
    {
        if (!Evolve.Ui.InteractionRows.IsCurrent(output, rows.Text))
        {
            Console.WriteLine($"STALE: {output} is out of date with the content or interactions.md §12; run {Evolve.Ui.InteractionRows.Command} and commit the file");
            return 1;
        }
        Console.WriteLine($"OK: {output} is current ({rows.RowCount} rows, {rows.Checks.Count} check(s))");
        return 0;
    }
    Evolve.Ui.InteractionRows.Write(output, rows.Text);
    Console.WriteLine($"wrote {output}: {rows.RowCount} rows, {rows.Checks.Count} check(s)");
    foreach (string c in rows.Checks) Console.WriteLine($"  check: {c}");
    return 0;
}

// A file in the repo next to the content folder (game/<dir>/<file>), or null (exported builds, temp copies).
static string? RepoPath(string contentRoot, string dir, string file)
{
    string game = Path.GetDirectoryName(Path.GetFullPath(contentRoot).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)) ?? ".";
    string path = Path.GetFullPath(Path.Combine(game, dir, file));
    return File.Exists(path) ? path : null;
}

// Writes every cue's synth recipe as a .wav (presentation/feedback.json), so the placeholder sounds can be auditioned
// in any player without the game. Silent and file-backed cues are skipped.
static int Sfx(string[] args)
{
    string? root = ContentRoot(args);
    if (root == null)
    {
        Console.Error.WriteLine("content folder not found (pass --content <dir>)");
        return 2;
    }
    if (args.Contains("--mix")) return TryLoad(args, out ContentSet content, out _) ? SfxMix.Run(content, root, n => Opt(args, n)) : 2;
    string outDir = Opt(args, "--out") ?? Path.Combine(Path.GetTempPath(), "evolve-sfx");
    string only = Opt(args, "--only") ?? "";
    Directory.CreateDirectory(outDir);
    var def = Evolve.Core.Feedback.FeedbackDef.Load(Path.Combine(root, "base", "presentation", "feedback.json"));
    int n = 0;
    foreach (Evolve.Core.Feedback.CueDef c in def.Cues)
    {
        if (c.Synth == null || c.Silent || !c.On.StartsWith(only, StringComparison.Ordinal)) continue;
        string file = Path.Combine(outDir, $"{c.Group}__{c.On.Replace('/', '_')}.wav");
        Evolve.Core.Feedback.SfxSynth.WriteWav(file, Evolve.Core.Feedback.SfxSynth.Render(c.Synth));
        n++;
    }
    Console.WriteLine($"wrote {n} sound(s) to {Path.GetFullPath(outDir)}");
    return 0;
}

static int UnknownDifficulty(ContentSet content, string id)
{
    Console.Error.WriteLine($"unknown difficulty '{id}' (known: {string.Join(", ", content.Difficulties.Select(d => d.Id))})");
    return 2;
}

static int Smoke(string[] args)
{
    Console.WriteLine($"runtime: {RuntimeInformation.FrameworkDescription}");
    if (!TryLoad(args, out ContentSet content, out string contentRoot)) return 2;

    WorldSetup setup = DemoScenes.CrawlerRing(content);
    var session = new RunSession(content, setup, new RunSessionOptions { CrashDirectory = CrashDir(contentRoot), Build = RunnerBuild.Version });
    session.Console("god on"); // the smoke check is about content and replays, not survival (recorded, so it replays)
    var commands = new PlayerCommand[SimConstants.MaxPlayers];
    int kills = 0, creditedToP1 = 0;
    for (int t = 0; t < 20 * SimConstants.TickRate; t++)
    {
        SkeletonInput.Fill(session.World.Tick, commands);
        session.Step(commands);
        foreach (SimEvent e in session.World.Events)
            if (e.Type == SimEventType.Kill)
            {
                kills++;
                if (e.Owner == 0) creditedToP1++;
            }
    }

    ReplayVerifyResult verify = ReplayVerifier.Verify(content, session.BuildReplay(), RunnerBuild.Version);
    Console.WriteLine($"content: {content.WeaponList.Count} weapons, {content.EnemyList.Count} enemies (fingerprint {content.Fingerprint})");
    Console.WriteLine($"scene: {setup.Enemies.Length} crawlers; killed {kills} (P1 credited {creditedToP1}); left {session.World.Enemies.Length}");
    Console.WriteLine(verify);

    bool ok = kills == setup.Enemies.Length && creditedToP1 == kills && session.World.Enemies.Length == 0 && verify.Ok;
    Console.WriteLine(ok ? "SMOKE PASS" : "SMOKE FAIL");
    return ok ? 0 : 1;
}

static int Replay(string[] args)
{
    if (args.Length < 2 || args[1].StartsWith("--", StringComparison.Ordinal)) return Usage(2);
    ReplayData replay = ReplayFile.Load(args[1]);
    if (replay.Tuning.Count > 0) Console.WriteLine($"replay was tuned: {string.Join("; ", replay.Tuning)}");
    if (!TryLoad(args, out ContentSet content, out _, replay.Tuning)) return 2;
    ReplayVerifyResult result = ReplayVerifier.Verify(content, replay, RunnerBuild.Version);
    Console.WriteLine(result);
    return result.Ok ? 0 : 1;
}

static int RunBots(string[] args)
{
    if (!TryLoad(args, out ContentSet content, out string contentRoot)) return 2;
    var o = new BotRunOptions { CrashDirectory = CrashDir(contentRoot), Build = RunnerBuild.Version };
    // N1 Issue 14: run --set <key>=<value> (repeatable). <registry>.<path> is registries/<registry>.json, or any file as
    // <file.json>:<json.path> (as economy --set). The content is reloaded from a patched temp copy; data files never change.
    string[] sets = [.. args.Select((a, i) => (a, i)).Where(x => x.a == "--set" && x.i + 1 < args.Length).Select(x => args[x.i + 1])];
    if (sets.Length > 0)
    {
        string? patched = null;
        try
        {
            string root = contentRoot;
            foreach (string set in sets)
            {
                string[] kv = set.Split('=', 2);
                if (kv.Length != 2 || !double.TryParse(kv[1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double value))
                {
                    Console.Error.WriteLine($"--set takes <key>=<number>, not '{set}'");
                    return 2;
                }
                string spec = kv[0].Contains(':') ? kv[0] : kv[0].Split('.', 2) is [string reg, string path] ? $"registries/{reg}.json:{path}" : kv[0];
                if (!spec.Contains(':')) { Console.Error.WriteLine($"--set key '{kv[0]}': use <registry>.<field> or <file.json>:<json.path>"); return 2; }
                string next = EconomySim.PatchedCopy(root, spec, value);
                if (patched != null) Directory.Delete(patched, true);
                root = patched = next;
            }
            LoadResult loaded = ContentLoader.Load(root);
            if (!loaded.Ok) { Console.Error.WriteLine($"content with {string.Join(" ", sets)} failed to load:\n{loaded.Report}"); return 2; }
            content = loaded.Content!;
        }
        catch (ArgumentException ex)
        {
            Console.Error.WriteLine(ex.Message);
            return 2;
        }
        finally
        {
            if (patched != null) Directory.Delete(patched, true);
        }
        o = o with { Overrides = sets };
    }
    try
    {
        if (Opt(args, "--jobs") is string jobs) o = o with { Jobs = int.Parse(jobs, System.Globalization.CultureInfo.InvariantCulture) };
        if (Opt(args, "--policy") is string policy)
        {
            string[] ids = policy.Split(',');
            foreach (string id in ids) Evolve.Core.Bots.BotPolicies.Get(id); // unknown IDs: ArgumentException, exit 2
            o = o with { Policies = ids };
        }
        if (Opt(args, "--seeds") is string seeds) o = o with { Seeds = int.Parse(seeds, System.Globalization.CultureInfo.InvariantCulture) };
        if (Opt(args, "--players") is string players) o = o with { Players = int.Parse(players, System.Globalization.CultureInfo.InvariantCulture) };
        if (Opt(args, "--first-seed") is string first) o = o with { FirstSeed = ulong.Parse(first, System.Globalization.CultureInfo.InvariantCulture) };
        if (Opt(args, "--budget-ms") is string budget) o = o with { BudgetMsPerTick = double.Parse(budget, System.Globalization.CultureInfo.InvariantCulture) };
        if (Opt(args, "--wave") is string wave) o = o with { Wave = wave };
        if (Opt(args, "--run") is string run) o = o with { Run = run };
        if (Array.IndexOf(args, "--god") >= 0) o = o with { God = true };
        if (Opt(args, "--replay-out") is string replayOut) o = o with { ReplayDirectory = Path.GetFullPath(replayOut) };
        if (Opt(args, "--profile") is string profile) // M5: human bots go down; N1 Issue 14: one per slot, a,b,c,d
        {
            string[] names = profile.Split(',');
            o = names.Length == 1
                ? o with { Profile = Evolve.Core.Bots.BotProfile.ByName(profile) }
                : o with { Profiles = [.. names.Select(Evolve.Core.Bots.BotProfile.ByName)] };
        }
        if (Opt(args, "--profile-set") is string knobs) o = o with { Profile = Evolve.Core.Bots.BotProfile.With(o.Profile, knobs) }; // fitting: "ReactionTicks=14,Attention=0.8"
        if (Opt(args, "--force-branch") is string fb) o = o with { ForceBranch = int.Parse(fb, System.Globalization.CultureInfo.InvariantCulture) };
        o = o with { Console = Multi(args, "--console"), Tuning = RunnerState.Patches };
        if (Opt(args, "--telemetry") is string tdir) // playtest tools: each seed becomes a run of a session folder (same report as human sessions)
            o = o with { TelemetrySession = Evolve.Core.Telemetry.PlaytestSession.Start(tdir, "evolve-runner", content.Fingerprint) };
        if (Opt(args, "--difficulty") is string difficulty)
        {
            if (content.Difficulty(difficulty) == null) return UnknownDifficulty(content, difficulty);
            // A step of the ladder (Q-230): its own run and its own systems, unless --run / --wave or --unlocks all say otherwise.
            o = o with { Difficulty = difficulty, Available = Evolve.Core.Profile.UnlockRules.EverythingOn(content, difficulty) };
            if (Opt(args, "--run") == null && Opt(args, "--wave") == null && content.Difficulty(difficulty)!.Run is string stepRun) o = o with { Run = stepRun };
        }
        if (Opt(args, "--unlocks") is string unlocks) // M4 Issue 6 (QA G05): all (no snapshot, the default) or fresh (a new profile's snapshot)
        {
            if (unlocks is not ("all" or "fresh"))
            {
                Console.Error.WriteLine($"--unlocks takes all or fresh, not '{unlocks}'");
                return 2;
            }
            o = o with { Available = unlocks == "fresh" ? Evolve.Core.Profile.UnlockRules.Available(content, [], o.Difficulty) : null };
        }
        if (Opt(args, "--character") is string character)
        {
            foreach (string one in character.Split(',')) // one for everyone, or one per slot (the last repeats)
                if (!content.HasCharacter(one))
                {
                    Console.Error.WriteLine($"unknown character '{one}'");
                    return 2;
                }
            o = o with { Character = character, Weapons = Array.IndexOf(args, "--keep-weapons") >= 0 ? content.Defaults.BotWeapons : null };
        }
    }
    catch (FormatException)
    {
        return Usage(2);
    }
    catch (ArgumentException ex)
    {
        Console.Error.WriteLine(ex.Message);
        return 2;
    }
    if (o.Seeds < 1 || o.Players is < 1 or > SimConstants.MaxPlayers || o.ForceBranch is < 1 || o.Jobs < 1) return Usage(2);
    if (o.Profiles != null && o.Profiles.Length != o.Players)
    {
        Console.Error.WriteLine($"--profile lists {o.Profiles.Length} profiles for {o.Players} players (give one, or one per player)");
        return 2;
    }
    if (o.Policies != null && o.Policies.Length != 1 && o.Policies.Length != o.Players)
    {
        Console.Error.WriteLine($"--policy lists {o.Policies.Length} policies for {o.Players} players (give one, or one per player)");
        return 2;
    }
    if (o.Policies is [string onlyPolicy]) o = o with { Policies = [.. Enumerable.Repeat(onlyPolicy, SimConstants.MaxPlayers)] };
    o = o with { Wave = BotRunner.WaveFor(content, o) }; // presentation/defaults.json (N1 Issue 10)
    if (!content.HasWave(o.Wave))
    {
        Console.Error.WriteLine($"unknown wave '{o.Wave}'");
        return 2;
    }
    if (o.Run != null && !content.HasRun(o.Run))
    {
        Console.Error.WriteLine($"unknown run '{o.Run}'");
        return 2;
    }

    // --by-wave: one row per wave (length, health lost, downs, how guarding went); --god-until <biome>: nobody is hurt before that biome.
    var probe = Array.IndexOf(args, "--by-wave") >= 0 || Opt(args, "--god-until") != null ? new WaveProbe(Opt(args, "--god-until")) : null;
    if (probe != null) o = o with { Observer = probe.Watch };
    var runWatch = System.Diagnostics.Stopwatch.StartNew();
    BotRunSummary summary;
    try { summary = BotRunner.Run(content, o); }
    catch (ArgumentException ex) { Console.Error.WriteLine(ex.Message); return 2; }
    if (o.TelemetrySession != null) (Opt(args, "--jsonl") == "-" ? Console.Error : Console.Out).WriteLine($"telemetry session: {o.TelemetrySession.Dir} (report.html, report.md)");
    if (Opt(args, "--jsonl") is string jsonl) // N1 Issue 14: one JSON record per run ("-" = stdout only)
    {
        if (jsonl == "-")
        {
            foreach (string line in summary.ToJsonLines()) Console.WriteLine(line);
            return summary.ExitCode;
        }
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(jsonl))!);
        File.WriteAllLines(jsonl, summary.ToJsonLines());
        Console.Error.WriteLine($"jsonl written: {jsonl} ({summary.Runs.Count} runs, {runWatch.Elapsed.TotalSeconds:0.0} s, {o.Jobs} jobs)");
    }
    if (Array.IndexOf(args, "--hashes") >= 0)
    {
        // One "seed hash" line per run, for diffing a sweep before and after a refactor (a pure move must not change any).
        foreach (BotRunResult r in summary.Runs) Console.WriteLine($"{r.Seed} {(r.Crashed ? "crash" : r.FinalHash)}");
        return summary.ExitCode;
    }
    if (probe != null)
    {
        Console.WriteLine(probe.ToMarkdown());
        foreach (string problem in summary.Problems) Console.WriteLine($"- PROBLEM: {problem}");
        if (Array.IndexOf(args, "--loadouts") >= 0) foreach (BotRunResult r in summary.Runs) Console.WriteLine($"{r.Seed} {r.Outcome} L{r.AvgLevel:0} {r.Mutations}m {r.Loadout}");
        return summary.ExitCode;
    }
    string md = summary.ToMarkdown();
    Console.WriteLine(md);
    if (Opt(args, "--report") is string report)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(report))!);
        File.WriteAllText(report, md);
        Console.WriteLine($"report written: {report}");
    }
    return summary.ExitCode;
}

// M2 Issue 18: evolve-runner economy [--run <id>] [--seeds N] [--players 1,4] [--set progression.currencyPerThreat=0.4,0.5,0.6]
//            [--no-god] [--csv <file>] [--report <md>]
static int Economy(string[] args)
{
    if (!TryLoad(args, out ContentSet content, out string contentRoot)) return 2;
    var inv = System.Globalization.CultureInfo.InvariantCulture;
    var o = new EconomyOptions();
    try
    {
        if (Opt(args, "--run") is string run) o = o with { Run = run };
        if (Opt(args, "--seeds") is string seeds) o = o with { Seeds = int.Parse(seeds, inv) };
        if (Opt(args, "--first-seed") is string first) o = o with { FirstSeed = ulong.Parse(first, inv) };
        if (Opt(args, "--players") is string players) o = o with { Players = players.Split(',').Select(x => int.Parse(x, inv)).ToArray() };
        if (Array.IndexOf(args, "--no-god") >= 0) o = o with { God = false };
        if (Opt(args, "--profile") is string profile) o = o with { Profile = Evolve.Core.Bots.BotProfile.ByName(profile), God = Array.IndexOf(args, "--god") >= 0 };
        if (Opt(args, "--profile-set") is string ps) o = o with { Profile = Evolve.Core.Bots.BotProfile.With(o.Profile, ps) };
        if (Opt(args, "--character") is string ch) o = o with { Character = ch };
        if (Opt(args, "--difficulty") is string difficulty)
        {
            if (content.Difficulty(difficulty) == null) return UnknownDifficulty(content, difficulty);
            o = o with { Difficulty = difficulty };
        }
        o = o with { Console = args.Select((a, i) => (a, i)).Where(x => x.a == "--console" && x.i + 1 < args.Length).Select(x => args[x.i + 1]).ToArray() };
        if (Opt(args, "--set") is string set)
        {
            string[] kv = set.Split('=', 2);
            if (kv.Length != 2) return Usage(2);
            o = o with { Sweep = new EconomySweep(kv[0], kv[1].Split(',').Select(x => double.Parse(x, inv)).ToArray()) };
        }
    }
    catch (FormatException)
    {
        return Usage(2);
    }
    o = o with { Run = o.Run ?? content.Defaults.EconomyRun }; // presentation/defaults.json (N1 Issue 10)
    if (!content.HasRun(o.Run))
    {
        Console.Error.WriteLine($"unknown run '{o.Run}'");
        return 2;
    }
    if (o.Players.Any(p => p is < 1 or > SimConstants.MaxPlayers) || o.Seeds < 1) return Usage(2);
    IReadOnlyList<EconomyRow> rows;
    try
    {
        rows = EconomySim.Run(contentRoot, o);
    }
    catch (ArgumentException ex)
    {
        Console.Error.WriteLine(ex.Message);
        return 2;
    }
    string md = EconomySim.ToMarkdown(rows, o);
    Console.WriteLine(md);
    if (Opt(args, "--csv") is string csv)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(csv))!);
        File.WriteAllText(csv, EconomySim.ToCsv(rows));
        Console.WriteLine($"csv written: {csv} ({rows.Count} rows)");
    }
    if (Opt(args, "--report") is string report)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(report))!);
        File.WriteAllText(report, md);
        Console.WriteLine($"report written: {report}");
    }
    return 0;
}

// N1 Issue 14: the Q-140 offer-odds model (was docs/balance/tools/shop_odds_model.py). Default: the pool with today's
// content rules; --report 1117 reprints the 2026-11-17 report tables (its own configs, all pools).
static int Odds(string[] args)
{
    var inv = System.Globalization.CultureInfo.InvariantCulture;
    ulong seed = Evolve.Core.Balance.ShopOddsModel.DefaultSeed;
    int trials = Evolve.Core.Balance.ShopOddsModel.DefaultTrials;
    Evolve.Core.Balance.OddsPool pool = Evolve.Core.Balance.OddsPool.Slice;
    try
    {
        if (Opt(args, "--seed") is string s) seed = ulong.Parse(s, inv);
        if (Opt(args, "--trials") is string t) trials = int.Parse(t, inv);
        if (Opt(args, "--pool") is string p) pool = Evolve.Core.Balance.OddsPool.ByName(p);
        if (Opt(args, "--strains") is string st) // the pool with another mutation set: <strains>x<serums each>+<implants each>, e.g. 6x3+4
        {
            int[] n = [.. st.Split('x', '+').Select(x => int.Parse(x, inv))];
            if (n.Length != 3 || n.Min() < 1) throw new FormatException("--strains takes <strains>x<serums each>+<implants each>, e.g. 6x3+4");
            pool = pool with { Name = $"{pool.Name}, {st}", Strains = n[0], Serums = n[1], Implants = n[2] };
        }
    }
    catch (Exception ex) when (ex is FormatException or OverflowException or ArgumentException)
    {
        Console.Error.WriteLine(ex.Message);
        return 2;
    }
    if (trials < 1) return Usage(2);
    var watch = System.Diagnostics.Stopwatch.StartNew();
    if (Opt(args, "--report") is string report)
    {
        if (report != "1117") { Console.Error.WriteLine($"unknown report '{report}' (1117)"); return 2; }
        Console.Write(Evolve.Core.Balance.ShopOddsModel.Report1117(seed, trials));
    }
    else
    {
        if (!TryLoad(args, out ContentSet content, out _)) return 2;
        Console.Write(Evolve.Core.Balance.ShopOddsModel.ForContent(content, pool, seed, trials));
    }
    Console.Error.WriteLine($"odds: {watch.Elapsed.TotalSeconds:0.0} s");
    return 0;
}

// N1 Issue 9: migrate a content root's packs to the latest content format, in place (manifest order). Exit 0 = done.
static int Migrate(string[] args)
{
    if (Opt(args, "--pack") is string packDir) // one pack folder (an add-on fixture); references outside it come from --content
    {
        string? baseRoot = ContentRoot(args);
        List<string> pn = ContentMigrations.Migrate(packDir, rel => baseRoot == null ? null : Directory.GetDirectories(baseRoot).Select(d => Path.Combine(d, rel)).LastOrDefault(File.Exists));
        Console.WriteLine(pn.Count == 0 ? $"{packDir}: nothing to do" : $"{packDir}:");
        foreach (string n in pn) Console.WriteLine($"  {n}");
        return 0;
    }
    string? root = Opt(args, "--content") ?? ContentRoot(args);
    if (root == null || !File.Exists(Path.Combine(root, "manifest.json"))) { Console.Error.WriteLine("content root not found (pass --content <dir>)"); return 2; }
    using var doc = System.Text.Json.JsonDocument.Parse(File.ReadAllText(Path.Combine(root, "manifest.json")));
    var done = new List<string>();
    foreach (System.Text.Json.JsonElement pk in doc.RootElement.GetProperty("packs").EnumerateArray())
    {
        string name = pk.GetString()!, dir = Path.Combine(root, name);
        int before = ContentMigrations.FormatOf(dir);
        List<string> notes = ContentMigrations.Migrate(dir, rel => done.Select(d => Path.Combine(root, d, rel)).LastOrDefault(File.Exists));
        Console.WriteLine(notes.Count == 0 ? $"{name}: format {before}, nothing to do" : $"{name}: format {before} -> {ContentMigrations.FormatOf(dir)}");
        foreach (string n in notes) Console.WriteLine($"  {n}");
        done.Add(name);
    }
    return 0;
}

static int Golden(string[] args)
{
    if (!TryLoad(args, out ContentSet content, out string contentRoot)) return 2;
    string file = GoldenFile(contentRoot);
    string actual = GoldenScenario.Hash(content);
    if (Array.IndexOf(args, "--update") >= 0)
    {
        File.WriteAllText(file, actual + "\n");
        Console.WriteLine($"golden hash updated: {actual} ({file})");
        return 0;
    }
    string expected = File.Exists(file) ? File.ReadAllText(file).Trim() : "(missing)";
    bool ok = expected == actual;
    Console.WriteLine($"golden scenario: expected {expected}, actual {actual}");
    Console.WriteLine(ok ? "GOLDEN PASS" : "GOLDEN FAIL (if the change is intended: bump SimConstants.SimVersion, then run evolve-runner golden --update)");
    return ok ? 0 : 1;
}

// N1 Issue 3: the golden suite on the frozen fixture pack. Exit 0 = every case matches, 1 = a case differs, 2 = no fixture.
static int Goldens(string[] args)
{
    string? fixture = Opt(args, "--fixture");
    if (fixture == null)
    {
        string? content = ContentRoot(args);
        if (content == null) { Console.Error.WriteLine("game/content not found (pass --fixture <dir>)"); return 2; }
        fixture = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(content).TrimEnd(Path.DirectorySeparatorChar)) ?? ".", "fixtures", "m6");
    }
    LoadResult loaded = ContentLoader.Load(fixture);
    if (!loaded.Ok) { Console.Error.WriteLine($"fixture pack {fixture} failed to load:\n{loaded.Report}"); return 2; }
    ContentSet fx = loaded.Content!;
    string file = Path.Combine(fixture, "goldens.json");
    string? only = Opt(args, "--only");
    var watch = System.Diagnostics.Stopwatch.StartNew();
    if (Array.IndexOf(args, "--update") >= 0)
    {
        List<GoldenCase> cases = File.Exists(file) ? [.. GoldenSuite.Load(file).Cases.Select(r => r.Case)] : GoldenSuite.DefaultCases(fx);
        // QA G04 (N1 Issue 9): boss 2P/3P and per-phase cases join an older file's list.
        foreach (GoldenCase c in GoldenSuite.BossCases(fx, cases)) if (!cases.Exists(x => x.Id == c.Id)) cases.Add(c);
        GoldenSet set = only != null && File.Exists(file)
            ? GoldenSuite.RecordOnly(fx, GoldenSuite.Load(file), cases, only, Opt(args, "--note")) // only the matching cases are re-recorded
            : GoldenSuite.Record(fx, cases, Opt(args, "--note"));
        GoldenSuite.Save(file, set);
        foreach (GoldenRecord r in set.Cases) Console.WriteLine($"recorded {r.Id}: {r.Wave} {r.Players}P{(r.God ? " god" : "")}, {r.Hashes.Length} hashes");
        Console.WriteLine($"goldens updated: {set.Cases.Count} cases ({file}, {watch.Elapsed.TotalSeconds:0.0} s)");
        return 0;
    }
    if (!File.Exists(file)) { Console.Error.WriteLine($"no goldens at {file} (run goldens --update)"); return 2; }
    GoldenSet expected = GoldenSuite.Load(file);
    if (only != null) expected = expected with { Cases = [.. expected.Cases.Where(c => c.Id.StartsWith(only, StringComparison.Ordinal))] };
    if (fx.Fingerprint != expected.ContentFingerprint)
        Console.WriteLine($"note: fixture fingerprint {fx.Fingerprint} differs from the recorded {expected.ContentFingerprint} (the fixture pack itself changed)");
    List<GoldenResult> results = GoldenSuite.Compare(fx, expected);
    foreach (GoldenResult r in results) Console.WriteLine(r);
    int bad = results.Count(r => !r.Ok);
    Console.WriteLine(bad == 0
        ? $"GOLDENS PASS ({results.Count} cases, {watch.Elapsed.TotalSeconds:0.0} s)"
        : $"GOLDENS FAIL: {bad} of {results.Count} cases differ (a pure refactor must keep them; for a deliberate change run goldens --update --note \"why\")");
    return bad == 0 ? 0 : 1;
}

static string GoldenFile(string contentRoot) =>
    Path.Combine(Path.GetDirectoryName(Path.GetFullPath(contentRoot).TrimEnd(Path.DirectorySeparatorChar)) ?? ".", "tools", "golden-hash.txt");

static string[] Multi(string[] args, string name) =>
    [.. args.Select((a, i) => (a, i)).Where(x => x.a == name && x.i + 1 < args.Length).Select(x => args[x.i + 1])];

// Playtest tools: rebuild a session folder's reports, or every session under a root plus a digest of their notes.
static int PlaytestReportCmd(string[] args)
{
    if (args.Length < 2 || !Directory.Exists(args[1])) { Console.Error.WriteLine("playtest-report <session-dir | playtests-root>"); return 2; }
    string dir = args[1];
    if (File.Exists(Path.Combine(dir, "session.json")))
    {
        Evolve.Core.Telemetry.PlaytestReport.Write(dir);
        Console.WriteLine($"report written: {Path.Combine(dir, "report.html")} (+ report.md)");
        return 0;
    }
    int n = 0;
    foreach (string s in Directory.GetDirectories(dir).Where(d => File.Exists(Path.Combine(d, "session.json"))))
    {
        Evolve.Core.Telemetry.PlaytestReport.Write(s);
        n++;
    }
    File.WriteAllText(Path.Combine(dir, "digest.md"), Evolve.Core.Telemetry.PlaytestReport.Digest(dir));
    Console.WriteLine($"{n} session report(s) rebuilt; digest: {Path.Combine(dir, "digest.md")}");
    return n > 0 ? 0 : 1;
}

/// <summary>Parse --tune specs: raw patches, or knob:&lt;id&gt;=&lt;value&gt; from presentation/tuning.json.</summary>
static bool ParseTune(string[] args, string root, ContentSet? untuned, out List<ContentPatch> patches)
{
    patches = [];
    foreach (string spec in Multi(args, "--tune"))
    {
        if (spec.StartsWith("knob:", StringComparison.Ordinal))
        {
            int eq = spec.IndexOf('=');
            if (eq < 0 || !double.TryParse(spec[(eq + 1)..], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double v))
            {
                Console.Error.WriteLine($"--tune {spec}: expected knob:<id>=<value>");
                return false;
            }
            var doc = Evolve.Core.Menus.TuningDoc.Load(Path.Combine(root, "base", "presentation", "tuning.json"));
            try { patches.AddRange(new Evolve.Core.Menus.PlaytestTuneDef { Knob = spec[5..eq], Value = v }.Resolve(doc, untuned)); }
            catch (ArgumentException ex) { Console.Error.WriteLine($"--tune {spec}: {ex.Message}"); return false; }
            continue;
        }
        if (ContentPatch.Parse(spec, out string? error) is not ContentPatch p) { Console.Error.WriteLine($"--tune: {error}"); return false; }
        patches.Add(p);
    }
    return true;
}

static string? Opt(string[] args, string name)
{
    int i = Array.IndexOf(args, name);
    return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
}

static bool TryLoad(string[] args, out ContentSet content, out string root, IReadOnlyList<ContentPatch>? forced = null)
{
    root = ContentRoot(args) ?? "";
    content = null!;
    if (root == "")
    {
        Console.Error.WriteLine("content folder not found (pass --content <dir>)");
        return false;
    }
    LoadResult result = ContentLoader.Load(root);
    foreach (ValidationIssue w in result.Report.Warnings) Console.WriteLine(w);
    if (!result.Ok)
    {
        Console.Error.WriteLine(result.Report);
        return false;
    }
    content = result.Content!;
    // Playtest tuning (--tune, or a replay's recorded patches): reload with the patches; the files never change.
    List<ContentPatch> patches;
    if (forced != null) patches = [.. forced];
    else if (!ParseTune(args, root, content, out patches)) return false;
    RunnerState.Patches = patches;
    if (patches.Count == 0) return true;
    LoadResult tuned = ContentLoader.Load(root, null, patches);
    if (!tuned.Ok)
    {
        Console.Error.WriteLine(tuned.Report);
        return false;
    }
    Console.WriteLine($"tuning: {string.Join("; ", patches)} (fingerprint {tuned.Content!.Fingerprint})");
    content = tuned.Content!;
    return true;
}

static string? ContentRoot(string[] args)
{
    int i = Array.IndexOf(args, "--content");
    if (i >= 0 && i + 1 < args.Length) return args[i + 1];

    // Next to the executable (shipped tools), else search upward from the working directory for game/content.
    string beside = Path.Combine(AppContext.BaseDirectory, "content");
    if (File.Exists(Path.Combine(beside, "manifest.json"))) return beside;
    var dir = new DirectoryInfo(Directory.GetCurrentDirectory());
    while (dir != null)
    {
        foreach (string candidate in new[] { Path.Combine(dir.FullName, "game", "content"), Path.Combine(dir.FullName, "content") })
            if (File.Exists(Path.Combine(candidate, "manifest.json"))) return candidate;
        dir = dir.Parent;
    }
    return null;
}

static string CrashDir(string contentRoot) =>
    Path.Combine(Path.GetDirectoryName(Path.GetFullPath(contentRoot).TrimEnd(Path.DirectorySeparatorChar)) ?? ".", "build", "crashes");

/// <summary>What the last <c>TryLoad</c> resolved (top-level statements can't hold static fields).</summary>
static class RunnerState
{
    public static List<ContentPatch> Patches { get; set; } = [];
}
