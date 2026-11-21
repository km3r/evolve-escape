using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace Evolve.Client;

/// <summary>
/// Records per-frame timings during a benchmark run (after a warm-up) and summarizes them.
/// Main-thread CPU per frame = our _Process work (sim ticks + buffer upload) + the renderer's CPU time.
/// </summary>
public sealed class BenchRecorder
{
    private const int Capacity = 400_000;

    private readonly double _warmup, _duration;
    private double _elapsed;
    private int _n;
    private long _simTicks, _enemySum, _projSum;
    private double _simMsTotal;

    private readonly float[] _frameMs = new float[Capacity];
    private readonly float[] _processMs = new float[Capacity];
    private readonly float[] _uploadMs = new float[Capacity];
    private readonly float[] _renderCpuMs = new float[Capacity];
    private readonly float[] _gpuMs = new float[Capacity];

    /// <summary>Managed bytes allocated on the main thread while recording: the sim ticks, the world view's render, and the UI (overlay, panels, break, HUD).</summary>
    public long AllocSim, AllocView, AllocUi;

    private long _callsSum, _primsSum;
    private int _callsMax;
    private long _primsMax;

    /// <summary>Per frame while recording: the renderer's draw calls and triangles (budgets: pipeline.md §5, 300 calls and 1M visible triangles).</summary>
    public long[] Pass = new long[6]; // visible / shadow / canvas draw calls, summed over recorded frames, then objects

    public void RenderInfo(long drawCalls, long primitives, long vis, long shadow, long canvas, long objs)
    {
        if (!Recording || Done) return;
        Pass[0] += vis; Pass[1] += shadow; Pass[2] += canvas; Pass[3] += objs;
        _callsSum += drawCalls; _primsSum += primitives;
        _callsMax = (int)Math.Max(_callsMax, drawCalls); _primsMax = Math.Max(_primsMax, primitives);
    }

    public string RenderInfoSummary() => _n == 0 ? "no frames" :
        $"draw calls avg {_callsSum / (double)_n:0} max {_callsMax} (main pass {Pass[0] / (double)_n:0}, shadow {Pass[1] / (double)_n:0}, canvas {Pass[2] / (double)_n:0}; visible objects {Pass[3] / (double)_n:0}), triangles avg {_primsSum / (double)_n / 1000:0}k max {_primsMax / 1000.0:0}k";

    private (int G0, int G1, int G2, double PauseMs, long Bytes) _gc0;

    /// <summary>The .NET GC during the recording: collections by generation, total pause, and allocation per frame (M6 step 7: frame spikes).</summary>
    public string GcSummary()
    {
        if (_n == 0) return "no frames";
        long bytes = GC.GetTotalAllocatedBytes() - _gc0.Bytes;
        return $"GC gen0/1/2 {GC.CollectionCount(0) - _gc0.G0}/{GC.CollectionCount(1) - _gc0.G1}/{GC.CollectionCount(2) - _gc0.G2}, " +
               $"pause {GC.GetTotalPauseDuration().TotalMilliseconds - _gc0.PauseMs:0.0} ms, {bytes / _n / 1024.0:0.0} KiB allocated per frame (main thread: sim {AllocSim / _n / 1024.0:0.0}, view {AllocView / _n / 1024.0:0.0}, ui {AllocUi / _n / 1024.0:0.0})";
    }

    public BenchRecorder(double warmupSeconds, double durationSeconds)
    {
        _warmup = warmupSeconds;
        _duration = durationSeconds;
    }

    public bool Recording => _elapsed >= _warmup;
    public bool Done => _elapsed >= _warmup + _duration || _n >= Capacity;
    public double Elapsed => _elapsed;

    public void Record(double deltaSeconds, double processMs, double uploadMs, double simMs, int simSteps,
                       double renderCpuMs, double gpuMs, int enemies, int projectiles)
    {
        _elapsed += deltaSeconds;
        if (!Recording || Done) return;
        if (_n == 0) _gc0 = (GC.CollectionCount(0), GC.CollectionCount(1), GC.CollectionCount(2), GC.GetTotalPauseDuration().TotalMilliseconds, GC.GetTotalAllocatedBytes());
        int i = _n++;
        _frameMs[i] = (float)(deltaSeconds * 1000.0);
        _processMs[i] = (float)processMs;
        _uploadMs[i] = (float)uploadMs;
        _renderCpuMs[i] = (float)renderCpuMs;
        _gpuMs[i] = (float)gpuMs;
        _simTicks += simSteps;
        _simMsTotal += simMs;
        _enemySum += enemies;
        _projSum += projectiles;
    }

    public static string Header =>
        "| Label | Adapter | Resolution | Shadows | Enemies / proj (avg alive) | Avg FPS | 1% low FPS | Frame p50 / p99 ms | Main-thread CPU avg / p99 ms | Render CPU avg ms | GPU avg / p99 ms | Sim ms/tick | Upload ms/frame | Frames |\n" +
        "|---|---|---|---|---|---|---|---|---|---|---|---|---|---|";

    public string SummaryRow(string label, string adapter, string resolution, bool shadows)
    {
        if (_n == 0) return $"| {label} | {adapter} | {resolution} | no frames recorded |";
        var frame = Sorted(_frameMs);
        var mainCpu = new float[_n];
        for (int i = 0; i < _n; i++) mainCpu[i] = _processMs[i] + _renderCpuMs[i];
        Array.Sort(mainCpu);
        var gpu = Sorted(_gpuMs);

        double totalMs = frame.Sum(f => (double)f);
        double avgFps = _n / (totalMs / 1000.0);
        double lowFps = 1000.0 / P(frame, 0.99);
        string F(double v) => v.ToString("0.00", CultureInfo.InvariantCulture);

        return $"| {label} | {adapter} | {resolution} | {(shadows ? "on" : "off")} | {_enemySum / (double)_n:0} / {_projSum / (double)_n:0} | " +
               $"{avgFps:0} | {lowFps:0} | {F(P(frame, 0.5))} / {F(P(frame, 0.99))} | {F(mainCpu.Average(v => (double)v))} / {F(P(mainCpu, 0.99))} | " +
               $"{F(_renderCpuMs.Take(_n).Average(v => (double)v))} | {F(gpu.Average(v => (double)v))} / {F(P(gpu, 0.99))} | " +
               $"{(_simTicks > 0 ? _simMsTotal / _simTicks : 0):0.000} | {F(_uploadMs.Take(_n).Average(v => (double)v))} | {_n} |";
    }

    public void WriteCsv(string path)
    {
        var sb = new StringBuilder("frame_ms,process_ms,upload_ms,render_cpu_ms,gpu_ms\n");
        for (int i = 0; i < _n; i++)
            sb.Append(string.Create(CultureInfo.InvariantCulture, $"{_frameMs[i]:0.###},{_processMs[i]:0.###},{_uploadMs[i]:0.###},{_renderCpuMs[i]:0.###},{_gpuMs[i]:0.###}\n"));
        File.WriteAllText(path, sb.ToString());
    }

    private float[] Sorted(float[] src)
    {
        var a = new float[_n];
        Array.Copy(src, a, _n);
        Array.Sort(a);
        return a;
    }

    private static double P(float[] sorted, double p)
    {
        int i = (int)Math.Ceiling(p * sorted.Length) - 1;
        return sorted[Math.Clamp(i, 0, sorted.Length - 1)];
    }
}
