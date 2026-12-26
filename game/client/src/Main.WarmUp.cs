using System;
using System.Collections.Generic;
using Godot;

namespace Evolve.Client;

/// <summary>
/// Runs the launch warm-up (BUG-0012; <see cref="WorldView.WarmUp"/>) one step per frame under an opaque cover, before
/// the menu, a run or a bench takes its first step. Off without a screen and with <c>--no-warm-up</c> (to measure a cold run).
/// </summary>
public partial class Main
{
    private IEnumerator<string>? _warmUp;
    private CanvasLayer? _warmCover;
    private long _warmStart;
    private double _warmPipelines;
    private int _warmFrames;

    private void StartWarmUp(string[] args)
    {
        if (DisplayServer.GetName() == "headless" || Array.IndexOf(args, "--no-warm-up") >= 0) return;
        _warmUp = _view.WarmUp().GetEnumerator();
        _warmStart = System.Diagnostics.Stopwatch.GetTimestamp();
        _warmPipelines = FirstUse.Pipelines();
        _warmCover = new CanvasLayer { Layer = 120 };
        AddChild(_warmCover);
        var back = new ColorRect { Color = Ui.Theme.C("surface.0") };
        back.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        _warmCover.AddChild(back);
        var text = new Label { Text = "Preparing…", HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        text.AddThemeFontOverride("font", Ui.Theme.Regular);
        text.AddThemeFontSizeOverride("font_size", 26);
        text.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        _warmCover.AddChild(text);
    }

    /// <summary>One warm-up step; true while it still holds the game (the frame after the last step has to draw too).</summary>
    private bool StepWarmUp(double delta)
    {
        if (_warmUp == null) return false;
        _warmFrames++;
        // The title and menu are opaque and need none of this: they show at once, and the warm-up runs behind them. Leaving
        // the menu before it's done puts the cover back until it is.
        bool behind = _mode == Mode.Menu && _menu is { Visible: true };
        _warmCover!.Visible = !behind;
        if (_warmFrames <= 2) return !behind; // what covers it is drawn first
        long t0 = System.Diagnostics.Stopwatch.GetTimestamp();
        bool more = _warmUp.MoveNext();
        if (_firstUse != null) GD.Print(FormattableString.Invariant($"warm-up step {_warmFrames - 1} {_warmUp.Current}: built in {System.Diagnostics.Stopwatch.GetElapsedTime(t0).TotalMilliseconds:0} ms; the frame before took {delta * 1000:0} ms"));
        _firstUse?.Frame(this, 0, delta * 1000.0);
        if (more) return !behind;
        _warmUp = null;
        _warmCover?.QueueFree();
        _warmCover = null;
        GD.Print(FormattableString.Invariant($"warm-up: {_warmFrames} frames, {FirstUse.Pipelines() - _warmPipelines:0} pipelines, {System.Diagnostics.Stopwatch.GetElapsedTime(_warmStart).TotalSeconds:0.00} s"));
        _firstUse?.Mark();
        return !behind; // this frame's delta covers the warm-up: play starts on the next one
    }

    /// <summary>The menu backdrop hasn't appeared yet but will.</summary>
    private bool MenuSceneComing => _menuPrepare != null || !_menuSceneTried && Array.IndexOf(OS.GetCmdlineUserArgs(), "--no-menu-scene") < 0;

    /// <summary>Builds the menu's backdrop behind the title, one step a frame once the warm-up is done, then fades it in.</summary>
    private void StepMenuScene()
    {
        if (_warmUp != null || !MenuSceneComing) return;
        if (_menuPrepare == null)
        {
            _menuSceneTried = true;
            _menuScene = MenuScene.Create(this, _content, MenuFile("menu-scene.json"));
            if (_menuScene == null) return;
            if (Arg(OS.GetCmdlineUserArgs(), "--menu-scene-at") is string at) _menuScene.Skip(double.Parse(at, System.Globalization.CultureInfo.InvariantCulture));
            _menuPrepare = (DisplayServer.GetName() == "headless" ? [] : _menuScene.Prepare()).GetEnumerator();
            LaunchMark("menu scene built");
            return;
        }
        _menuScene!.DrawHidden(); // again after leaving the menu halfway: Hide stopped it
        if (_menuPrepare.MoveNext()) return;
        _menuPrepare = null;
        _menuScene.Show();
        LaunchMark("menu scene shown");
    }

    /// <summary>
    /// Starts reading every model on worker threads before anything else loads: the content check and the models then
    /// happen side by side, and the first use of a model only waits for what is left of its own read.
    /// </summary>
    private static void PreloadModels()
    {
        var paths = new HashSet<string>(StringComparer.Ordinal);
        foreach (Evolve.Ui.PresentationEntry e in Evolve.Ui.PresentationBook.Load(ContentPaths.ContentRoot()).Entries)
            foreach (string? path in new[] { e.Model, e.Hero?.Model })
                if (path != null && paths.Add(path) && ResourceLoader.Exists(path)) ResourceLoader.LoadThreadedRequest(path);
    }
}
