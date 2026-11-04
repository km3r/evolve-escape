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
