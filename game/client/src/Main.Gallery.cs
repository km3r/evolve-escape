using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Evolve.Core.Input;
using Evolve.Ui.Kit;
using Evolve.Ui.Router;
using Godot;

namespace Evolve.Client;

/// <summary>
/// The UI gallery and the router flags (N1 Issue 21, design-system §9, §11, §12):
///   --gallery weapons|enemies|bosses|characters|implants [--gallery-page n]   every ID of a kind, model or greybox (N1 Issue 13)
///   --gallery ui [--gallery-page cards[:2]] [--gallery-players 4] [--gallery-text 130] [--gallery-view deutan] [--gallery-keys "RB Y"]
///   --screen &lt;id&gt;            open a screen on the router directly (screen/gallery, screen/title, screen/menu, screen/help,
///                                screen/settings, screen/lab, screen/playtest; others aren't on the router until N2)
///   --ui-matrix &lt;dir&gt; [--ui-matrix-res 1280x800,...] [--ui-matrix-fit-only]
///                                the ui-matrix: every gallery state × 1–4P × resolutions × text sizes with the fit probe,
///                                plus 1080p/100% shots at 1P and 4P post-processed into the colour views (contact sheets);
///                                writes report.txt, exit 0 = no fit issue (game/tools/ui-matrix.ps1 runs it)
/// </summary>
public partial class Main
{
    private Ui.Gallery? _gallery;
    private string? _matrixDir;

    private string? _shotsDir;

    private Ui.Gallery EnsureGallery(string set = Ui.Gallery.SetUi)
    {
        if (_gallery != null && _gallery.Set != set) _gallery = null;
        return _gallery ??= new Ui.Gallery(this, Ui.UiHost.Screens.Get(ScreenIds.Gallery), set);
    }

    /// <summary>Handle --gallery / --screen / --ui-matrix at start-up; true when one of them took over the session.</summary>
    private bool StartScreenFlags(string[] args)
    {
        foreach (string p in Ui.UiHost.Problems()) GD.PrintErr("ui: " + p);
        if (Arg(args, "--ui-matrix") is string dir)
        {
            _matrixDir = dir;
            _stopped = true;
            _probeRun = MatrixRun(args);
            return true;
        }
        string? screen = Arg(args, "--screen");
        string set = Ui.Gallery.SetUi;
        if (Arg(args, "--gallery") is string g)
        {
            if (g != Ui.Gallery.SetUi && g != Ui.Gallery.SetMockups) return StartContentGallery(args, g);
            set = g;
            screen = ScreenIds.Gallery;
            if (Arg(args, "--gallery-shots") is string shots) // N1 Issue 22: every full-screen page to PNGs + manifest.json
            {
                _shotsDir = shots;
                _stopped = true;
                _probeRun = ShotsRun(set, args);
                return true;
            }
        }
        if (screen == null) return false;
        if (screen == ScreenIds.Gallery)
        {
            Ui.Gallery gal = EnsureGallery(set);
            if (Arg(args, "--gallery-page") is string page && !gal.GoTo(page)) GD.PrintErr($"--gallery-page {page}: no such page ({string.Join(", ", gal.PageIds)})");
            if (Arg(args, "--gallery-players") is string n) gal.Players = Math.Clamp(int.Parse(n, CultureInfo.InvariantCulture), 1, 4);
            if (Arg(args, "--gallery-text") is string t) Ui.Ui.TextScale = int.Parse(t, CultureInfo.InvariantCulture) / 100f;
            gal.Open();
            if (Arg(args, "--gallery-view") is string v) gal.SetView(Math.Max(0, CvdFilter.IndexOf(v)));
            foreach (string keys in Args(args, "--gallery-keys")) gal.Script(keys);
            _mode = Mode.Menu;
            return true;
        }
        if (EnsureMenu().HasPage(screen))
        {
            _mode = Mode.Menu;
            _menu!.OpenScreen(screen);
            foreach (string keys in _menuKeys) _menu.Script(keys);
            _menuKeys = [];
            return true;
        }
        GD.PrintErr($"--screen {screen}: {(Ui.UiHost.Registry.Screens.Has(screen) ? "not on the router yet (N2 moves it)" : "no screen with this ID is registered")}; opening the menu");
        return false;
    }

    /// <summary>N1 Issue 13: <c>--gallery &lt;kind&gt;</c> (weapons, enemies, bosses, characters, implants) with <c>--gallery-page n</c> (1-based).</summary>
    private bool StartContentGallery(string[] args, string kind)
    {
        if (Evolve.Ui.GalleryKinds.Normalize(kind) == null)
        {
            GD.PrintErr($"--gallery {kind}: unknown kind (ui, mockups, {string.Join(", ", Evolve.Ui.GalleryKinds.Names)})");
            _stopped = true;
            GetTree().Quit(2);
            return true;
        }
        _contentGallery = new ContentGallery(this, _content, _view.Presentation, kind);
        int page = Arg(args, "--gallery-page") is string p && int.TryParse(p, NumberStyles.Integer, CultureInfo.InvariantCulture, out int n) ? n - 1 : 0;
        _contentGallery.Open(page);
        _mode = Mode.Menu;
        return true;
    }

    private ContentGallery? _contentGallery;

    /// <summary>Per frame while the gallery is up (it replaces the menu; B goes back to the menu).</summary>
    private bool UpdateGallery(double delta)
    {
        if (_contentGallery is { Visible: true } cg)
        {
            cg.Update(_console.IsOpen);
            if (cg.BackPressed)
            {
                cg.Close();
                OpenMenu();
            }
            MaybeScreenshot();
            return true;
        }
        if (_gallery is not { Visible: true } gal) return false;
        _input.ManualJoin = true;
        _input.Poll();
        gal.Update(delta, _input.Devices, _input.KeyboardSuppressed);
        if (gal.BackPressed)
        {
            gal.Close();
            OpenMenu();
        }
        MaybeScreenshot();
        return true;
    }

    // ================================================================== ui-matrix

    private sealed record Res(int W, int H, bool Smoke);

    private static List<Res> MatrixResolutions(string? list)
    {
        list ??= "1280x800,1280x720,1920x1080,3840x2160,2560x1080:smoke,1024x768:smoke";
        var res = new List<Res>();
        foreach (string item in list.Split(',', StringSplitOptions.RemoveEmptyEntries))
        {
            bool smoke = item.EndsWith(":smoke", StringComparison.Ordinal);
            string[] wh = item.Replace(":smoke", "").Split('x');
            res.Add(new Res(int.Parse(wh[0], CultureInfo.InvariantCulture), int.Parse(wh[1], CultureInfo.InvariantCulture), smoke));
        }
        return res;
    }

    /// <summary>The fit pass's running totals.</summary>
    private sealed class FitTally
    {
        public int States, Drawn;
        public readonly List<string> Issues = [];
        public readonly List<string> PerRes = [];
        public bool Ok => Issues.Count == 0 && States > 0 && Drawn == States;
    }

    /// <summary>
    /// The ui-matrix (design-system §11): the gallery drawn into a SubViewport of each resolution, at 1–4P and 100/115/130%
    /// text (smoke resolutions: 4P, 100% only), every page and sub-page with the fit probe on. The 1920×1080 / 100% frames
    /// at 1P and 4P are saved and turned into one contact sheet per page: normal + deuteranopia, protanopia, tritanopia,
    /// greyscale side by side (no extra renders). Headless runs (or --ui-matrix-fit-only) skip the shots.
    /// </summary>
    private IEnumerator<bool> MatrixRun(string[] args)
    {
        string dir = Path.GetFullPath(_matrixDir!);
        Directory.CreateDirectory(dir);
        // --ui-matrix-gallery mockups: the fit pass over the mock-up pages (1280×800 unless --ui-matrix-res; their contact
        // sheets come from game/tools/mockup-sheets.ps1, so no colour sheets here).
        string set = Arg(args, "--ui-matrix-gallery") ?? Ui.Gallery.SetUi;
        bool mock = set == Ui.Gallery.SetMockups;
        bool shots = !mock && DisplayServer.GetName() != "headless" && Array.IndexOf(args, "--ui-matrix-fit-only") < 0;
        var tally = new FitTally();
        foreach (bool step in GalleryFit(MatrixResolutions(Arg(args, "--ui-matrix-res") ?? (mock ? "1280x800" : null)), tally, shots ? dir : null, set)) yield return step;
        var report = new StringBuilder();
        report.AppendLine($"ui-matrix {(tally.Ok ? "PASS" : "FAIL")}: {tally.States} {set} gallery states ({tally.Drawn} with text), {tally.Issues.Count} issues");
        foreach (string line in tally.PerRes) report.AppendLine(line);
        foreach (string i in tally.Issues.Take(400)) report.AppendLine("  " + i);
        if (tally.Issues.Count > 400) report.AppendLine($"  … {tally.Issues.Count - 400} more");
        report.AppendLine(shots ? "colour pass: contact sheets written (normal, deuteranopia, protanopia, tritanopia, greyscale)" : mock ? "colour pass: mock-up sheets come from game/tools/mockup-sheets.ps1" : "colour pass: skipped (headless or --ui-matrix-fit-only)");
        File.WriteAllText(Path.Combine(dir, "report.txt"), report.ToString());
        GD.Print(report.ToString());
        _probeExit = tally.Ok ? 0 : 1;
    }

    /// <summary>Walk every gallery state at each resolution, player count and text size with the fit probe on (shared by the matrix and the self-test).</summary>
    private IEnumerable<bool> GalleryFit(List<Res> resolutions, FitTally tally, string? shotDir, string set = Ui.Gallery.SetUi)
    {
        var vp = new SubViewport { RenderTargetUpdateMode = SubViewport.UpdateMode.Always, TransparentBg = false, Disable3D = true };
        AddChild(vp);
        var gal = new Ui.Gallery(vp, Ui.UiHost.Screens.Get(ScreenIds.Gallery), set);
        var probe = new Ui.FitProbe();
        float[] scales = [1f, 1.15f, 1.3f];
        foreach (Res r in resolutions)
        {
            vp.Size = new Vector2I(r.W, r.H);
            int before = tally.Issues.Count, statesBefore = tally.States;
            foreach (int players in r.Smoke ? new[] { 4 } : new[] { 1, 2, 3, 4 })
                foreach (float scale in r.Smoke ? new[] { 1f } : scales)
                {
                    // Q-182: 3–4P never draw above 115%, so those states aren't requirements.
                    if (Evolve.Ui.GameSettings.EffectiveTextScale(scale, players) < scale) continue;
                    Ui.Ui.TextScale = scale;
                    gal.Players = players;
                    gal.Open();
                    yield return true; // one frame at this size so the sub-page counts see it
                    foreach ((string name, Action show) in gal.States().ToList())
                    {
                        Ui.Ui.Probe = probe;
                        show();
                        probe.Clear();
                        yield return true;
                        yield return true;
                        tally.States++;
                        if (probe.Count > 0) tally.Drawn++;
                        string tag = $"{r.W}x{r.H} {players}P {scale * 100:0}% {name}";
                        tally.Issues.AddRange(probe.Issues(tag));
                        tally.Issues.AddRange(probe.Trimmed().Select(t => $"{tag}: '{t}' ends in '…'"));
                        Ui.Ui.Probe = null;
                        if (shotDir != null && r.W == 1920 && r.H == 1080 && scale == 1f && players is 1 or 4)
                        {
                            yield return true; // drawn without the probe (same pixels)
                            string[] parts = name.Split(' ');
                            ContactSheet(vp.GetTexture().GetImage(), Path.Combine(shotDir, $"{parts[0]}-{parts[1].Replace("/", "of")}-{players}p.png"));
                        }
                    }
                }
            tally.PerRes.Add($"{r.W}x{r.H}{(r.Smoke ? " (smoke: 4P, 100%)" : "")}: {tally.States - statesBefore} states, {tally.Issues.Count - before} issues");
        }
        gal.Close();
        vp.QueueFree();
        Ui.Ui.TextScale = 1f;
    }

    /// <summary>
    /// <c>--gallery mockups --gallery-shots &lt;dir&gt;</c> (N1 Issue 22; game/tools/mockup-sheets.ps1 runs it): every full-screen
    /// page and sub-page at each player count it lists at 100% text, plus its largest count at each extra text size
    /// (<c>--gallery-shots-text 100,130</c>), drawn into a SubViewport (<c>--gallery-shots-res</c>, default 1280x800) with the fit
    /// probe on. Writes one PNG per shot and <c>manifest.json</c> (page, caption, players, text size, file, fit issues).
    /// <c>--gallery-page &lt;prefix&gt;</c> limits it to pages whose ID starts with the prefix.
    /// </summary>
    private IEnumerator<bool> ShotsRun(string set, string[] args)
    {
        string dir = Path.GetFullPath(_shotsDir!);
        Directory.CreateDirectory(dir);
        Res res = MatrixResolutions(Arg(args, "--gallery-shots-res") ?? "1280x800")[0];
        int[] texts = [.. (Arg(args, "--gallery-shots-text") ?? "100,130").Split(',', StringSplitOptions.RemoveEmptyEntries).Select(t => int.Parse(t, CultureInfo.InvariantCulture))];
        string only = Arg(args, "--gallery-page") ?? "";
        var vp = new SubViewport { RenderTargetUpdateMode = SubViewport.UpdateMode.Always, TransparentBg = false, Disable3D = true, Size = new Vector2I(res.W, res.H) };
        AddChild(vp);
        var gal = new Ui.Gallery(vp, Ui.UiHost.Screens.Get(ScreenIds.Gallery), set);
        var probe = new Ui.FitProbe();
        var manifest = new List<Dictionary<string, object>>();
        int shots = 0, withIssues = 0;
        foreach (Ui.Gallery.FullPage f in gal.FullPages)
        {
            if (!f.Id.StartsWith(only, StringComparison.Ordinal)) continue;
            for (int s = 0; s < f.Subs.Length; s++)
            {
                Ui.Gallery.SubPage sp = f.Subs[s];
                var combos = sp.Counts.Select(n => (N: n, Text: texts[0])).ToList();
                combos.AddRange(texts.Skip(1).Select(t => (N: sp.Counts.Max(), Text: t)));
                foreach ((int n, int text) in combos)
                {
                    Ui.Ui.TextScale = text / 100f;
                    gal.Players = n;
                    gal.GoTo($"{f.Id}:{s + 1}");
                    gal.Open();
                    Ui.Ui.Probe = probe;
                    probe.Clear();
                    yield return true;
                    yield return true;
                    string tag = $"{f.Id}:{s + 1} {n}P {text}%";
                    var issues = probe.Issues(tag).Concat(probe.Trimmed().Select(t => $"{tag}: '{t}' ends in '…'")).ToList();
                    Ui.Ui.Probe = null;
                    yield return true; // drawn without the probe (same pixels)
                    string file = $"{f.Id[(f.Id.IndexOf('/') + 1)..]}_{s + 1}_{n}p_{text}.png";
                    Error err = vp.GetTexture().GetImage().SavePng(Path.Combine(dir, file));
                    if (err != Error.Ok) GD.PrintErr($"gallery-shots: could not save {file}: {err}");
                    shots++;
                    if (issues.Count > 0) withIssues++;
                    manifest.Add(new Dictionary<string, object>
                    {
                        ["id"] = f.Id, ["title"] = f.Title, ["sub"] = s + 1, ["subs"] = f.Subs.Length, ["caption"] = sp.Caption,
                        ["players"] = n, ["text"] = text, ["file"] = file, ["issues"] = issues,
                    });
                    GD.Print($"shot {file}: {issues.Count} fit issues");
                }
            }
        }
        gal.Close();
        vp.QueueFree();
        Ui.Ui.TextScale = 1f;
        File.WriteAllText(Path.Combine(dir, "manifest.json"), System.Text.Json.JsonSerializer.Serialize(manifest, new System.Text.Json.JsonSerializerOptions { WriteIndented = true }));
        GD.Print($"gallery-shots: {shots} shots, {withIssues} with fit issues, in {dir}");
        _probeExit = shots > 0 ? 0 : 1;
    }

    /// <summary>One contact sheet: the shot in normal vision and the four colour views side by side, each at half size.</summary>
    private static void ContactSheet(Image shot, string path)
    {
        shot.Convert(Image.Format.Rgba8);
        int w = shot.GetWidth() / 2, h = shot.GetHeight() / 2;
        var small = (Image)shot.Duplicate();
        small.Resize(w, h, Image.Interpolation.Bilinear);
        byte[] baseBytes = small.GetData();
        Image sheet = Image.CreateEmpty(w * CvdFilter.Views.Length, h, false, Image.Format.Rgba8);
        for (int v = 0; v < CvdFilter.Views.Length; v++)
        {
            byte[] px = (byte[])baseBytes.Clone();
            CvdFilter.Apply(px, v);
            Image view = Image.CreateFromData(w, h, false, Image.Format.Rgba8, px);
            sheet.BlitRect(view, new Rect2I(0, 0, w, h), new Vector2I(v * w, 0));
        }
        Error err = sheet.SavePng(path);
        if (err != Error.Ok) GD.PrintErr($"ui-matrix: could not save {path}: {err}");
    }
}
