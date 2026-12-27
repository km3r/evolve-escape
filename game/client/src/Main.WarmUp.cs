using System;
using System.Collections.Generic;
using Godot;

namespace Evolve.Client;

/// <summary>
/// Runs the launch warm-up (BUG-0012; <see cref="WorldView.WarmUp"/>) one step per frame under the loading screen, before
/// the menu, a run or a bench takes its first step. Off without a screen and with <c>--no-warm-up</c> (to measure a cold run).
/// </summary>
public partial class Main
{
    private IEnumerator<string>? _warmUp;
    private long _warmStart;
    private double _warmPipelines;
    private int _warmFrames;

    private void StartWarmUp(string[] args)
    {
        if (DisplayServer.GetName() == "headless" || Array.IndexOf(args, "--no-warm-up") >= 0) return;
        _warmUp = _view.WarmUp().GetEnumerator();
        _warmStart = System.Diagnostics.Stopwatch.GetTimestamp();
        _warmPipelines = FirstUse.Pipelines();
    }

    /// <summary>One warm-up step; true while it still holds the game (the frame after the last step has to draw too).</summary>
    private bool StepWarmUp(double delta)
    {
        if (_warmUp == null) return false;
        _warmFrames++;
        // The title and menu are opaque and need none of this: they show at once, and the warm-up runs behind them. Leaving
        // the menu before it's done puts the loading screen back until it is.
        bool behind = _mode == Mode.Menu && _menu is { Visible: true };
        ShowLoading(!behind, delta);
        if (_warmFrames <= 2) return !behind; // what covers it is drawn first
        long t0 = System.Diagnostics.Stopwatch.GetTimestamp();
        bool more = _warmUp.MoveNext();
        if (_firstUse != null) GD.Print(FormattableString.Invariant($"warm-up step {_warmFrames - 1} {_warmUp.Current}: built in {System.Diagnostics.Stopwatch.GetElapsedTime(t0).TotalMilliseconds:0} ms; the frame before took {delta * 1000:0} ms"));
        _firstUse?.Frame(this, 0, delta * 1000.0);
        if (more) return !behind;
        _warmUp = null;
        if (_loading != null) _loading.Visible = false;
        GD.Print(FormattableString.Invariant($"warm-up: {_warmFrames} frames, {FirstUse.Pipelines() - _warmPipelines:0} pipelines, {System.Diagnostics.Stopwatch.GetElapsedTime(_warmStart).TotalSeconds:0.00} s"));
        _firstUse?.Mark();
        return !behind; // this frame's delta covers the warm-up: play starts on the next one
    }

    /// <summary>The loading screen over a game that isn't ready yet: at launch it fills the bar's last part, after the menu it starts a new one.</summary>
    private void ShowLoading(bool on, double delta)
    {
        if (_loading == null) return;
        if (on && !_loading.Visible) _coverFrom = WarmShare;
        _loading.Visible = on;
        if (!on) return;
        _loading.At(_coverFrom < 0f ? 0.95f + 0.05f * WarmShare : (WarmShare - _coverFrom) / (1f - _coverFrom), "Preparing effects");
        _loading.Update(delta);
        if (_coverFrom >= 0f && _loading.Settled) LaunchShot("left the menu early");
    }

    private float _coverFrom = -1f;
    private const float WarmSteps = 12f, SceneSteps = 24f; // about how many steps each takes: only the bars read these
    private float WarmShare => _warmUp == null ? 1f : Math.Min(0.99f, _warmFrames / WarmSteps);

    /// <summary>0–1: how near the live scene behind the title is.</summary>
    private float MenuSceneProgress => !MenuSceneComing ? 1f : Math.Min(0.99f, (WarmShare * WarmSteps + _sceneFrames) / (WarmSteps + SceneSteps));
    private int _sceneFrames;

    /// <summary>The picture stands behind the title until the live scene has faded in over its own first frame.</summary>
    private void StepStill()
    {
        if (_loading == null) return;
        float left = MenuSceneComing ? 1f : _menuScene != null ? 1f - _menuScene.Shown : 0f;
        _loading.Behind = left;
        if (_sceneFrames > 2 && left >= 1f) LaunchShot("title over the picture");
        else if (left is > 0.05f and < 1f) LaunchShot("live scene, first frame");
        else if (left <= 0f && _menuScene != null) LaunchShot("live scene, faded in");
        if (left > 0f || _warmUp != null) return;
        _loading.Free(); // nothing loads after this: give the picture's memory back
        _loading = null;
    }

    /// <summary>The menu backdrop hasn't appeared yet but will.</summary>
    private bool MenuSceneComing => _menuPrepare != null || !_menuSceneTried && Array.IndexOf(OS.GetCmdlineUserArgs(), "--no-menu-scene") < 0;

    /// <summary>Builds the menu's backdrop behind the title, one step a frame once the warm-up is done, then fades it in.</summary>
    private void StepMenuScene()
    {
        if (_warmUp != null || !MenuSceneComing) return;
        _sceneFrames++;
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
        if (Arg(OS.GetCmdlineUserArgs(), "--menu-still") is string still) // the loading picture: this very frame (game/README.md)
        {
            _menuScene.Picture().SavePng(still);
            GD.Print($"menu still saved: {still}");
            _stopped = true;
            GetTree().Quit(0);
        }
        _menuScene.Show();
        LaunchMark("menu scene shown");
    }

    private readonly HashSet<string> _preloading = new(StringComparer.Ordinal);

    /// <summary>
    /// Starts reading every model on worker threads before anything else loads: the content check and the models then
    /// happen side by side, and the first use of a model only waits for what is left of its own read.
    /// </summary>
    private void PreloadModels()
    {
        foreach (Evolve.Ui.PresentationEntry e in Evolve.Ui.PresentationBook.Load(ContentPaths.ContentRoot()).Entries)
            foreach (string? path in new[] { e.Model, e.Hero?.Model })
                if (path != null && ResourceLoader.Exists(path) && _preloading.Add(path)) ResourceLoader.LoadThreadedRequest(path);
    }
}
