using System;
using System.IO;
using System.Text;
using Evolve.Core.Simulation;

namespace Evolve.Core.Feedback;

/// <summary>
/// Renders a <see cref="SynthDef"/> to mono samples (M6 SFX pass, docs/audio/direction.md §5). Presentation only and
/// deterministic: the same recipe always gives the same samples (a fixed-seed noise source, no clock, no RNG state
/// shared with the sim). The client wraps the samples in a Godot stream; the runner's <c>sfx</c> command writes WAVs.
/// </summary>
public static class SfxSynth
{
    public const int SampleRate = 22050;
    /// <summary>The longest sound a recipe may make (placeholders stay short; a typo can't allocate minutes).</summary>
    public const int MaxMs = 3000;

    public static float[] Render(SynthDef def)
    {
        int n = Math.Clamp(LengthMs(def), 1, MaxMs) * SampleRate / 1000;
        var buf = new float[Math.Max(1, n)];
        Add(def, buf, 0);
        for (int i = 0; i < buf.Length; i++) buf[i] = SimMath.Tanh(buf[i] * 1.2f) * 0.9f; // soft clip: layers never wrap
        return buf;
    }

    /// <summary>The recipe's full length with repeats and layers.</summary>
    public static int LengthMs(SynthDef d)
    {
        int len = d.DelayMs + Math.Max(1, d.Repeat) * Math.Max(1, d.Ms) + (Math.Max(1, d.Repeat) - 1) * Math.Max(0, d.GapMs);
        foreach (SynthDef l in d.Layers) len = Math.Max(len, d.DelayMs + LengthMs(l));
        return len;
    }

    private static void Add(SynthDef d, float[] buf, int offset)
    {
        int start = offset + d.DelayMs * SampleRate / 1000;
        int noteN = Math.Max(1, d.Ms) * SampleRate / 1000;
        int stride = noteN + Math.Max(0, d.GapMs) * SampleRate / 1000;
        int attack = Math.Max(1, (int)(d.AttackMs * SampleRate / 1000f));
        float endHz = d.EndHz > 0f ? d.EndHz : d.Hz;
        float lpA = d.Lowpass > 0f ? 1f - SimMath.Exp(-2f * MathF.PI * d.Lowpass / SampleRate) : 1f;
        int crush = Math.Clamp(d.Crush, 1, 16);
        uint seed = 0x9E3779B9u ^ (uint)(d.Hz * 131f) ^ (uint)(d.Ms * 7919);
        for (int r = 0; r < Math.Max(1, d.Repeat); r++)
        {
            int s0 = start + r * stride;
            double phase = 0;
            float lp = 0f, held = 0f;
            for (int i = 0; i < noteN; i++)
            {
                int at = s0 + i;
                if (at < 0 || at >= buf.Length) break;
                float t = i / (float)noteN;
                float hz = d.Hz * SimMath.Pow(endHz / MathF.Max(1f, d.Hz), t); // exponential sweep: drops sound natural
                if (d.VibratoHz > 0f) hz *= SimMath.Pow(2f, d.VibratoSemitones / 12f * SimMath.Sin(2f * MathF.PI * d.VibratoHz * i / SampleRate));
                phase += hz / SampleRate;
                phase -= Math.Floor(phase);
                seed ^= seed << 13; seed ^= seed >> 17; seed ^= seed << 5;
                float white = (seed & 0xFFFF) / 32768f - 1f;
                float osc = d.Wave switch
                {
                    "square" => phase < 0.5 ? 1f : -1f,
                    "saw" => (float)(phase * 2 - 1),
                    "triangle" => (float)(phase < 0.5 ? phase * 4 - 1 : 3 - phase * 4),
                    "noise" => white,
                    _ => SimMath.Sin((float)(phase * 2 * Math.PI)),
                };
                float v = osc * (1f - d.Noise) + white * d.Noise;
                lp += lpA * (v - lp);
                v = lp;
                if (i % crush == 0) held = v;
                float env = MathF.Min(1f, i / (float)attack) * SimMath.Pow(1f - t, MathF.Max(0.05f, d.Decay));
                buf[at] += held * env * 0.5f * d.Gain;
            }
        }
        foreach (SynthDef l in d.Layers) Add(l, buf, start);
    }

    /// <summary>16-bit little-endian PCM bytes (Godot's AudioStreamWav data).</summary>
    public static byte[] Pcm16(float[] samples)
    {
        var data = new byte[samples.Length * 2];
        for (int i = 0; i < samples.Length; i++)
        {
            short s = (short)Math.Clamp(samples[i] * short.MaxValue, short.MinValue, short.MaxValue);
            data[2 * i] = (byte)(s & 0xFF);
            data[2 * i + 1] = (byte)((s >> 8) & 0xFF);
        }
        return data;
    }

    /// <summary>A playable .wav file (auditioning outside the game: <c>evolve-runner sfx</c>).</summary>
    public static void WriteWav(string path, float[] samples)
    {
        byte[] pcm = Pcm16(samples);
        using var w = new BinaryWriter(File.Create(path));
        w.Write(Encoding.ASCII.GetBytes("RIFF"));
        w.Write(36 + pcm.Length);
        w.Write(Encoding.ASCII.GetBytes("WAVEfmt "));
        w.Write(16);
        w.Write((short)1); // PCM
        w.Write((short)1); // mono
        w.Write(SampleRate);
        w.Write(SampleRate * 2);
        w.Write((short)2);
        w.Write((short)16);
        w.Write(Encoding.ASCII.GetBytes("data"));
        w.Write(pcm.Length);
        w.Write(pcm);
    }
}
