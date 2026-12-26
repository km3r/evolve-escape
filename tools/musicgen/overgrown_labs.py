"""Overgrown Labs stand-in music: writes the loop from scratch (no samples, no AI model). Own work.

    python tools/musicgen/overgrown_labs.py                 # writes both stems and prints the checks (exit 1 on a failed one)
    python tools/musicgen/overgrown_labs.py --check-only    # checks the .ogg files that are there

Needs Python 3 + numpy, and ffmpeg (libvorbis) on the PATH for the .ogg step.

Mood: humid overgrown lab, tense, steady pulse. 96 BPM, 32 bars of 4/4 = 80 s, D minor with a flat second (D, Eb).
Two stems of the same length, played in step by the client (game/client/src/Music.cs):
  overgrown-labs-calm.ogg   the bed: drone, damp air, drips. Always playing; on its own in breaks and results.
  overgrown-labs.ogg        the drive: bass pulse, percussion, plucks. On top of the bed in waves and boss fights.

Kept quiet on purpose: 200-2000 Hz, where the telegraph and player-hurt cues have most of their energy (feedback.json).
The bed and pulse sit under 200 Hz (only the bass's faint overtones go higher, so small speakers have something to play),
the drips, plucks and shakers above 2 kHz. Every sound wraps round the end of the loop
(its tail is added to the start), so the loop point is an ordinary moment.
"""

import argparse
import math
import subprocess
import sys
import tempfile
import wave
from pathlib import Path

import numpy as np

SR = 44100
BPM = 96
BARS = 32
BEAT = 60 / BPM
N = round(BARS * 4 * BEAT * SR)
OUT = Path(__file__).resolve().parents[2] / "game/client/audio/music"
RNG = np.random.default_rng(20261225)
T = np.arange(N) / SR


def hz(midi):
    return 440.0 * 2 ** ((midi - 69) / 12)


def whole(f):
    """The nearest frequency with a whole number of cycles in the loop, so a held tone meets itself."""
    return max(1, round(f * N / SR)) * SR / N


def shape(x, lo=None, hi=None, order=4):
    """A circular band filter (FFT over the whole loop): it never adds a seam."""
    X = np.fft.rfft(x, axis=0)
    f = np.fft.rfftfreq(len(x), 1 / SR)
    g = np.ones_like(f)
    if lo:
        g *= 1 / np.sqrt(1 + (lo / np.maximum(f, 1e-3)) ** (2 * order))
    if hi:
        g *= 1 / np.sqrt(1 + (f / hi) ** (2 * order))
    return np.fft.irfft(X * (g[:, None] if x.ndim == 2 else g), n=len(x), axis=0)


def put(buf, at_beat, sound, gain=1.0, pan=0.0):
    """Add a mono sound at a beat, wrapping past the end; pan -1..1 at equal power."""
    i = (round(at_beat * BEAT * SR) + np.arange(len(sound))) % N
    a = (pan + 1) * math.pi / 4
    buf[i, 0] += sound * gain * math.cos(a)
    buf[i, 1] += sound * gain * math.sin(a)


def swell(period_bars, phase=0.0, low=0.4):
    """A slow breath between low and 1, a whole number of them per loop."""
    return low + (1 - low) * (0.5 - 0.5 * np.cos(2 * np.pi * (T / (period_bars * 4 * BEAT) + phase)))


def note(f, seconds, attack=0.004, decay=5.0, partials=((1, 1.0),)):
    t = np.arange(int(seconds * SR)) / SR
    env = np.minimum(1, t / attack) * np.exp(-decay * t) * np.minimum(1, (seconds - t) / 0.01)
    return env * sum(a * np.sin(2 * np.pi * f * k * t) for k, a in partials)


def echo(buf, beats, feedback, taps, lo, hi):
    """Repeats that cross sides and lose their edges, wrapped round the loop."""
    out, step = buf.copy(), round(beats * BEAT * SR)
    wet = buf
    for k in range(1, taps + 1):
        wet = shape(np.roll(wet, step, axis=0)[:, ::-1] * feedback, lo, hi, 2)
        out += wet
    return out


# Four-bar roots: D D Eb D | D C Bb D ... as MIDI notes. The flat second is the "something is wrong" chord.
ROOTS = [26, 26, 27, 26, 26, 24, 22, 26]


def bed():
    b = np.zeros((N, 2))
    # Drone: D1 and its octave, two detuned voices a side, always beating slowly.
    for side, cents in ((0, -4), (1, 5)):
        for midi, gain, period in ((26, 0.16, 8), (38, 0.13, 16), (45, 0.05, 32 / 3)):
            f = whole(hz(midi) * 2 ** (cents / 1200))
            b[:, side] += gain * np.sin(2 * np.pi * f * T + side) * swell(period, 0.13 * side)
            b[:, side] += gain * 0.25 * np.sin(2 * np.pi * whole(2 * f) * T) * swell(period / 2, 0.3)
    b = shape(b, 28, 200, 2)
    # Damp air: a high hiss that breathes, no middle.
    air = RNG.standard_normal((N, 2))
    b += shape(air, 3200, 7500, 2) * 0.016 * swell(4, 0.25, 0.25)[:, None]
    # Drips: a rising blip in a wet room, off the grid, about one a bar.
    drips = np.zeros((N, 2))
    for bar in range(BARS):
        for _ in range(RNG.integers(0, 3)):
            t = np.arange(int(0.09 * SR)) / SR
            f0 = RNG.uniform(2300, 3300)
            blip = np.sin(2 * np.pi * (f0 * t + f0 * 2.2 * t**2)) * np.exp(-55 * t) * np.minimum(1, t / 0.002)
            put(drips, bar * 4 + RNG.uniform(0, 4), blip, RNG.uniform(0.05, 0.12), RNG.uniform(-0.8, 0.8))
    b += echo(drips, 0.75, 0.42, 5, 2100, 6000)
    return b


def drive():
    d = np.zeros((N, 2))
    pulse, perc, pluck = np.zeros((N, 2)), np.zeros((N, 2)), np.zeros((N, 2))
    for bar in range(BARS):
        root = ROOTS[bar // 4]
        part = bar // 8  # 0 settle in, 1 plucks, 2 thinner, 3 full
        # Bass pulse: steady eighths, the accents moving 3+3+2 against the beat.
        for e in range(8):
            accent = 1.0 if e in (0, 3, 6) else 0.55
            up = 12 if (e == 7 and bar % 4 == 3) else 0
            f = hz(root + 12 + up)
            put(pulse, bar * 4 + e / 2, note(f, 0.30, 0.006, 9, ((1, 1.0), (2, 0.42), (3, 0.20), (4, 0.08))), 0.50 * accent)
        # A heartbeat under it: a soft double thump.
        for at, g in ((0, 0.75), (0.5, 0.4), (2.5, 0.35 if part in (1, 3) else 0)):
            t = np.arange(int(0.28 * SR)) / SR
            thump = np.sin(2 * np.pi * (44 * t + 1.6 * (1 - np.exp(-38 * t)))) * np.exp(-13 * t) * np.minimum(1, t / 0.003)
            put(perc, bar * 4 + at, thump, 0.55 * g)
        # Dry seed-pod shakers and a tick, up high.
        for s in range(16):
            if part == 2 and s % 4 != 2:
                continue
            t = np.arange(int(0.05 * SR)) / SR
            hiss = RNG.standard_normal(len(t)) * np.exp(-(95 if s % 4 else 60) * t) * np.minimum(1, t / 0.004)
            put(perc, bar * 4 + s / 4 + (0.02 if s % 2 else 0), hiss, 0.085 * (1.0 if s % 4 == 2 else 0.5) * RNG.uniform(0.7, 1), 0.35)
        # Sparse plucks: three or four glassy notes a phrase, never on the downbeat.
        if part != 0:
            for at, degree in (((0.75, 12), (2.5, 13)) if bar % 4 == 1 else ((1.75, 7),) if bar % 4 == 2 else ((3.25, 15),) if part == 3 and bar % 4 == 3 else ()):
                f = hz(root + 72 + degree)
                while f < 2100:
                    f *= 2
                put(pluck, bar * 4 + at, note(f, 0.7, 0.002, 9, ((1, 1.0), (2.76, 0.18))), 0.085, -0.45 if bar % 2 else 0.45)
    d += shape(pulse, 34, 300, 2) + shape(perc, 30, 130, 3) + shape(perc, 3500, 9000, 3) + echo(shape(pluck, 2000, 6500, 3), 0.75, 0.45, 5, 2000, 5000)
    return d


def write_ogg(x, name):
    pcm = np.round(np.clip(x, -1, 1) * 32767).astype("<i2")
    with tempfile.TemporaryDirectory() as tmp:
        wav = Path(tmp) / "x.wav"
        with wave.open(str(wav), "wb") as w:
            w.setnchannels(2), w.setsampwidth(2), w.setframerate(SR)
            w.writeframes(pcm.tobytes())
        OUT.mkdir(parents=True, exist_ok=True)
        subprocess.run(["ffmpeg", "-y", "-v", "error", "-i", str(wav), "-map_metadata", "-1", "-fflags", "+bitexact", "-flags:a", "+bitexact",
                        "-c:a", "libvorbis", "-q:a", "5", str(OUT / name)], check=True)


def read_ogg(name):
    raw = subprocess.run(["ffmpeg", "-v", "error", "-i", str(OUT / name), "-f", "f32le", "-ac", "2", "-ar", str(SR), "-"], check=True, capture_output=True).stdout
    return np.frombuffer(raw, "<f4").reshape(-1, 2).astype(float)


def db(v):
    return 20 * math.log10(max(v, 1e-9))


def check(names):
    """Peak, loudness, the loop point and the band the cues need, on the decoded .ogg files."""
    ok = True
    stems = [read_ogg(n) for n in names]
    for name, x in [*zip(names, stems), ("both stems together", stems[0][:N] + stems[1][:N])]:
        peak, rms = db(np.abs(x).max()), db(np.sqrt((x**2).mean()))
        # The loop point: the step from the last sample to the first against the steps anywhere, and the sharpest edge
        # within 16 samples of the seam against the same measure at the other bar lines (the loop starts on a downbeat).
        step = np.abs(x[0] - x[-1]).max()
        steps = np.abs(np.diff(x, axis=0)).max(axis=1)
        edge = np.abs(np.diff(np.concatenate([x[-16:], x[:16]]), n=2, axis=0)).max()
        bars = [np.abs(np.diff(x[i - 16 : i + 16], n=2, axis=0)).max() for i in (round(b * 4 * BEAT * SR) for b in range(1, BARS))]
        P = (np.abs(np.fft.rfft(x, axis=0)) ** 2).sum(axis=1)
        f = np.fft.rfftfreq(len(x), 1 / SR)
        mid = rms + 10 * math.log10(P[(f >= 200) & (f < 2000)].sum() / P.sum())
        good = len(x) == N and peak < -6 and rms < -20 and step <= np.percentile(steps, 99.9) and edge <= max(bars) and mid < -35
        ok &= good
        print(f"{'ok  ' if good else 'FAIL'} {name}: {len(x)} samples ({len(x) / SR:.3f} s), peak {peak:.1f} dBFS, RMS {rms:.1f} dBFS, "
              f"loop step {step:.5f} (99.9% of steps < {np.percentile(steps, 99.9):.5f}), seam edge {edge:.5f} (other bar lines up to {max(bars):.5f}), "
              f"200-2000 Hz at {mid:.1f} dBFS")
    return ok


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--check-only", action="store_true")
    a = ap.parse_args()
    names = ["overgrown-labs.ogg", "overgrown-labs-calm.ogg"]
    if not a.check_only:
        d, b = drive(), bed()
        k = 10 ** (-9 / 20) / np.abs(d + b).max()  # together they peak at -9 dBFS
        write_ogg(d * k, names[0])
        write_ogg(b * k, names[1])
    sys.exit(0 if check(names) else 1)


if __name__ == "__main__":
    main()
