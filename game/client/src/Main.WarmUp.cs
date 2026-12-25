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
        if (_warmFrames == 1) return true; // the cover goes up first
        long t0 = System.Diagnostics.Stopwatch.GetTimestamp();
        bool more = _warmUp.MoveNext();
        if (_firstUse != null) GD.Print(FormattableString.Invariant($"warm-up step {_warmFrames - 1} {_warmUp.Current}: built in {System.Diagnostics.Stopwatch.GetElapsedTime(t0).TotalMilliseconds:0} ms; the frame before took {delta * 1000:0} ms"));
        _firstUse?.Frame(this, 0, delta * 1000.0);
        if (more) return true;
        _warmUp = null;
        _warmCover?.QueueFree();
        _warmCover = null;
        GD.Print(FormattableString.Invariant($"warm-up: {_warmFrames} frames, {FirstUse.Pipelines() - _warmPipelines:0} pipelines, {System.Diagnostics.Stopwatch.GetElapsedTime(_warmStart).TotalSeconds:0.00} s"));
        _firstUse?.Mark();
        return true; // this frame's delta covers the warm-up: play starts on the next one
    }
}
