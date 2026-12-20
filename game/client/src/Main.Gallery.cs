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

    private Ui.Gallery EnsureGallery() => _gallery ??= new Ui.Gallery(this, Ui.UiHost.Screens.Get(ScreenIds.Gallery));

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
        if (Arg(args, "--gallery") is string g)
        {
            if (g != "ui") return StartContentGallery(args, g);
            screen = ScreenIds.Gallery;
        }
        if (screen == null) return false;
        if (screen == ScreenIds.Gallery)
        {
            Ui.Gallery gal = EnsureGallery();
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
            GD.PrintErr($"--gallery {kind}: unknown kind (ui, {string.Join(", ", Evolve.Ui.GalleryKinds.Names)})");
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
        bool shots = DisplayServer.GetName() != "headless" && Array.IndexOf(args, "--ui-matrix-fit-only") < 0;
        var tally = new FitTally();
        foreach (bool step in GalleryFit(MatrixResolutions(Arg(args, "--ui-matrix-res")), tally, shots ? dir : null)) yield return step;
        var report = new StringBuilder();
        report.AppendLine($"ui-matrix {(tally.Ok ? "PASS" : "FAIL")}: {tally.States} gallery states ({tally.Drawn} with text), {tally.Issues.Count} issues");
        foreach (string line in tally.PerRes) report.AppendLine(line);
        foreach (string i in tally.Issues.Take(400)) report.AppendLine("  " + i);
        if (tally.Issues.Count > 400) report.AppendLine($"  … {tally.Issues.Count - 400} more");
        report.AppendLine(shots ? "colour pass: contact sheets written (normal, deuteranopia, protanopia, tritanopia, greyscale)" : "colour pass: skipped (headless or --ui-matrix-fit-only)");
        File.WriteAllText(Path.Combine(dir, "report.txt"), report.ToString());
        GD.Print(report.ToString());
        _probeExit = tally.Ok ? 0 : 1;
    }

    /// <summary>Walk every gallery state at each resolution, player count and text size with the fit probe on (shared by the matrix and the self-test).</summary>
    private IEnumerable<bool> GalleryFit(List<Res> resolutions, FitTally tally, string? shotDir)
    {
        var vp = new SubViewport { RenderTargetUpdateMode = SubViewport.UpdateMode.Always, TransparentBg = false, Disable3D = true };
        AddChild(vp);
        var gal = new Ui.Gallery(vp, Ui.UiHost.Screens.Get(ScreenIds.Gallery));
        var probe = new Ui.FitProbe();
        float[] scales = [1f, 1.15f, 1.3f];
        foreach (Res r in resolutions)
        {
            vp.Size = new Vector2I(r.W, r.H);
            int before = tally.Issues.Count, statesBefore = tally.States;
            foreach (int players in r.Smoke ? new[] { 4 } : new[] { 1, 2, 3, 4 })
                foreach (float scale in r.Smoke ? new[] { 1f } : scales)
                {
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
