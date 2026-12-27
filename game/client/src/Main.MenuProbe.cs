using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Evolve.Core.Simulation;
using Godot;

namespace Evolve.Client;

/// <summary>
/// <c>--menu-probe &lt;seconds&gt;</c>: times the launch step by step, then the menu's frames for that long, prints both and
/// quits. Run it at the player's own resolution (<c>--profile</c> with a copy of theirs): a small window hides GPU costs.
/// </summary>
public partial class Main
{
    private readonly double _menuProbe = Arg(OS.GetCmdlineUserArgs(), "--menu-probe") is string s ? double.Parse(s, CultureInfo.InvariantCulture) : 0;
    private readonly List<(double At, double Ms, double Gpu, double RootGpu, double Pipelines, int Gc)> _menuFrames = [];
    private ulong _launchMark;
    private bool _menuDrawn;
    private IEnumerator<string>? _menuCosts;

    /// <summary>One launch step's time (since the last mark, and since the engine started). Silent without the probe.</summary>
    private void LaunchMark(string step)
    {
        if (_menuProbe <= 0) return;
        ulong now = Time.GetTicksMsec();
        GD.Print($"launch: {step,-28} +{now - _launchMark,5} ms  (at {now} ms)");
        _launchMark = now;
    }

    /// <summary><c>--hitch-log &lt;ms&gt;</c>: prints every frame longer than that, with what was on screen (loads that need a cover).</summary>
    private readonly double _hitchLog = Arg(OS.GetCmdlineUserArgs(), "--hitch-log") is string h ? double.Parse(h, CultureInfo.InvariantCulture) : 0;
    private string _hitchWas = "";

    private long _hitchAt;

    private void HitchLogFrame()
    {
        if (_hitchLog <= 0) return;
        double ms = _hitchAt == 0 ? 0 : System.Diagnostics.Stopwatch.GetElapsedTime(_hitchAt).TotalMilliseconds; // the clock: the engine caps the delta it reports
        _hitchAt = System.Diagnostics.Stopwatch.GetTimestamp();
        if (ms > _hitchLog) GD.Print(FormattableString.Invariant($"hitch: {ms:0} ms at {Time.GetTicksMsec()} ms, in {_hitchWas}"));
        World? w = _session?.World;
        _hitchWas = w == null ? _mode.ToString() : $"{_mode}, {w.Setup.Arena ?? "run"}, {(w.Run is RunView r ? $"slot {r.WaveIndex + 1} {r.Phase}" : "wave")}, tick {w.Tick}";
    }

    private void MenuProbeFrame(double delta)
    {
        if (_menuProbe <= 0) return;
        if (!_menuDrawn) { _menuDrawn = true; LaunchMark("title on screen"); }
        if (MenuSceneComing) return; // the scene's own frames are measured once it shows
        if (_menuScene != null && Array.IndexOf(OS.GetCmdlineUserArgs(), "--menu-cost") >= 0)
        {
            if ((_menuCosts ??= _menuScene.MeasureCosts(Arg(OS.GetCmdlineUserArgs(), "--menu-cost-shots")).GetEnumerator()).MoveNext()) return;
            _stopped = true;
            GetTree().Quit(0);
            return;
        }
        _menuFrames.Add((_menuFrames.Count == 0 ? 0 : _menuFrames[^1].At + delta, delta * 1000.0, _menuScene?.GpuMs ?? 0,
            RenderingServer.ViewportGetMeasuredRenderTimeGpu(_viewportRid), FirstUse.Pipelines(), GC.CollectionCount(0)));
        if (_menuFrames[^1].At < _menuProbe) return;
        var frames = _menuFrames.Skip(1).ToList();
        double[] ms = [.. frames.Select(f => f.Ms).Order()];
        double At(double q) => ms[(int)(q * (ms.Length - 1))];
        Vector2I size = GetWindow().Size;
        GD.Print(FormattableString.Invariant($"menu-probe: {size.X}x{size.Y}, {frames.Count} frames, p50 {At(0.5):0.0} p95 {At(0.95):0.0} p99 {At(0.99):0.0} max {ms[^1]:0.0} ms; over 20 ms: {ms.Count(m => m > 20)}, over 34 ms: {ms.Count(m => m > 34)}"));
        GD.Print(FormattableString.Invariant($"menu-probe: gpu scene {frames.Average(f => f.Gpu):0.00} ms (max {frames.Max(f => f.Gpu):0.00}), gpu window {frames.Average(f => f.RootGpu):0.00} ms, video memory {Performance.GetMonitor(Performance.Monitor.RenderVideoMemUsed) / 1048576:0} MB, pipelines built while showing {frames[^1].Pipelines - _menuFrames[0].Pipelines:0}, GCs {frames[^1].Gc - _menuFrames[0].Gc}"));
        foreach (int i in Enumerable.Range(1, frames.Count - 1).Where(i => frames[i].Ms > Math.Max(8, 1.6 * At(0.5))).OrderByDescending(i => frames[i].Ms).Take(12).Order()) // the worst dozen
            GD.Print(FormattableString.Invariant($"  hitch at {frames[i].At:0.00} s: {frames[i].Ms:0} ms, +{frames[i].Pipelines - frames[i - 1].Pipelines:0} pipelines, +{frames[i].Gc - frames[i - 1].Gc} GCs, gpu {frames[i].Gpu:0.0} ms"));
        if (_menuScene != null) GD.Print(_menuScene.Cost());
        _stopped = true;
        GetTree().Quit(0);
    }
}
