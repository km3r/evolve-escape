using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Evolve.Core.Content;

namespace Evolve.Ui;

/// <summary>What the music follows: a fight, a boss slot's fight, the break, or the end of a run.</summary>
public static class MusicStates
{
    public const string Wave = "wave", Boss = "boss", Break = "break", Results = "results";
    public static readonly string[] All = [Wave, Boss, Break, Results];
}

/// <summary>One file of a track. Stems of a track have the same length and play in step.</summary>
public sealed record MusicStemDef
{
    /// <summary>A sound file under the client (res://…). A missing one is silent.</summary>
    public required string File { get; init; }
    /// <summary>The states it sounds in (<see cref="MusicStates"/>); empty = all of them.</summary>
    public string[] In { get; init; } = [];
}

public sealed record MusicTrackDef
{
    public float VolumeDb { get; init; }
    public required MusicStemDef[] Stems { get; init; }
    public string? Notes { get; init; }
}

public sealed record MusicStateDef
{
    public float VolumeDb { get; init; }
}

/// <summary>How the music steps back under the sounds that must be heard (docs/audio/direction.md §3).</summary>
public sealed record MusicDuckDef
{
    public float Db { get; init; } = -7f;
    public float AttackSeconds { get; init; } = 0.05f;
    public float ReleaseSeconds { get; init; } = 0.6f;
}

/// <summary>
/// <c>presentation/music.json</c>, merged over the packs in order (an add-on's biome brings its track with a data edit). Bad
/// data is an issue in <see cref="Issues"/> and leaves the game without music; it never stops it.
/// </summary>
public sealed record MusicDef
{
    public const string FileName = "music.json", Rel = "presentation/" + FileName;

    public string? Notes { get; init; }
    public float FadeSeconds { get; init; } = 2f;
    public float StateFadeSeconds { get; init; } = 1.2f;
    public float PausedDb { get; init; } = -8f;
    public MusicDuckDef Duck { get; init; } = new();
    public Dictionary<string, MusicStateDef> States { get; init; } = [];
    public Dictionary<string, MusicTrackDef> Tracks { get; init; } = [];

    public static MusicDef Load(string contentRoot, out List<ValidationIssue> issues)
    {
        issues = [];
        try
        {
            return UiData.Merged(contentRoot, FileName) is { } merged ? merged.Json.Deserialize<MusicDef>(PresentationBook.Json) ?? new MusicDef() : new MusicDef();
        }
        catch (JsonException ex)
        {
            issues.Add(new(Severity.Error, Rel, ex.Path ?? "$", ex.Message));
            return new MusicDef();
        }
    }

    /// <summary>The key of the track that plays in a biome and state (<c>biome/x/boss</c>, else <c>biome/x</c>), or null for silence.</summary>
    public string? TrackFor(string? biome, string? state) =>
        biome == null || state == null ? null : Tracks.ContainsKey($"{biome}/{state}") ? $"{biome}/{state}" : Tracks.ContainsKey(biome) ? biome : null;

    /// <summary>The lint (<c>evolve-runner validate</c>). A missing file is only a warning: it plays as silence.</summary>
    /// <param name="clientDir">The Godot project folder (where <c>res://</c> points); null skips the file checks.</param>
    public List<ValidationIssue> Check(ContentSet content, string? clientDir = null)
    {
        var issues = new List<ValidationIssue>();
        void Error(string field, string msg) => issues.Add(new(Severity.Error, Rel, field, msg));
        if (!(FadeSeconds >= 0f) || !(StateFadeSeconds >= 0f) || !(Duck.AttackSeconds >= 0f) || !(Duck.ReleaseSeconds >= 0f)) Error("fadeSeconds", "fades must be 0 or longer");
        if (Duck.Db > 0f) Error("duck.db", "ducking turns the music down: 0 or below");
        foreach (string s in States.Keys)
            if (Array.IndexOf(MusicStates.All, s) < 0) Error($"states.{s}", $"unknown state (known: {string.Join(", ", MusicStates.All)})");
        foreach ((string key, MusicTrackDef t) in Tracks.OrderBy(t => t.Key, StringComparer.Ordinal))
        {
            string field = $"tracks.{key}";
            string? state = MusicStates.All.FirstOrDefault(s => key.EndsWith("/" + s, StringComparison.Ordinal));
            string biome = state == null ? key : key[..^(state.Length + 1)];
            if (!content.BiomeList.Any(b => b.Id == biome)) Error(field, $"'{biome}' is not a loaded biome (a key is a biome ID, or <biome ID>/<state>)");
            if (t.Stems.Length == 0) Error($"{field}.stems", "a track needs at least one stem");
            for (int i = 0; i < t.Stems.Length; i++)
            {
                MusicStemDef stem = t.Stems[i];
                foreach (string s in stem.In)
                    if (Array.IndexOf(MusicStates.All, s) < 0) Error($"{field}.stems[{i}].in", $"unknown state '{s}' (known: {string.Join(", ", MusicStates.All)})");
                if (!stem.File.StartsWith("res://", StringComparison.Ordinal)) Error($"{field}.stems[{i}].file", $"'{stem.File}' must be a res:// path under game/client");
                else if (clientDir != null && !File.Exists(Path.Combine(clientDir, stem.File["res://".Length..])))
                    issues.Add(new(Severity.Warning, Rel, $"{field}.stems[{i}].file", $"'{stem.File}' is not a file under the client folder; it plays as silence"));
            }
        }
        return issues;
    }
}

/// <summary>
/// The music's levels, engine-free: which tracks sound now and how loud each stem is, moved toward the wanted state a frame
/// at a time. The client only copies the numbers to its players (game/client/src/Music.cs).
/// </summary>
public sealed class MusicMixer(MusicDef def)
{
    public sealed class Voice
    {
        public required string Key { get; init; }
        public required MusicTrackDef Track { get; init; }
        /// <summary>0–1: in from silence, out to silence.</summary>
        public float Fade { get; internal set; }
        /// <summary>0–1 per stem: whether the state wants it.</summary>
        public required float[] Stems { get; init; }
        /// <summary>The whole track's level now (linear), without the stems' own.</summary>
        public float Gain { get; internal set; }
    }

    private readonly List<Voice> _voices = [];
    private float _state, _pause = 1f, _duck = 1f;

    /// <summary>The tracks sounding now: one, or two while one gives way to another.</summary>
    public IReadOnlyList<Voice> Voices => _voices;
    /// <summary>The track that is wanted now (null = silence).</summary>
    public string? Current { get; private set; }

    /// <summary>Move every level by <paramref name="delta"/> seconds. A null biome or state fades to silence.</summary>
    public void Update(string? biome, string? state, bool paused, bool duck, double delta)
    {
        float dt = (float)Math.Max(0.0, delta);
        Current = def.TrackFor(biome, state);
        bool fresh = _voices.Count == 0;
        if (Current != null && !_voices.Any(v => v.Key == Current))
        {
            MusicTrackDef t = def.Tracks[Current];
            _voices.Add(new Voice { Key = Current, Track = t, Stems = [.. t.Stems.Select(s => Wants(s, state) ? 1f : 0f)] });
        }
        if (state != null)
        {
            float level = def.States.TryGetValue(state, out MusicStateDef? s) ? Linear(s.VolumeDb) : 1f;
            _state = fresh ? level : Toward(_state, level, dt, def.StateFadeSeconds);
        }
        _pause = Toward(_pause, paused ? Linear(def.PausedDb) : 1f, dt, def.StateFadeSeconds);
        // Down fast, so the sound that must be heard has room from its first moment; back up slowly, so it never pumps.
        _duck = duck ? Toward(_duck, Linear(def.Duck.Db), dt, def.Duck.AttackSeconds) : Toward(_duck, 1f, dt, def.Duck.ReleaseSeconds);
        for (int i = _voices.Count - 1; i >= 0; i--)
        {
            Voice v = _voices[i];
            bool on = v.Key == Current;
            v.Fade = Toward(v.Fade, on ? 1f : 0f, dt, def.FadeSeconds);
            if (!on && v.Fade <= 0f) { _voices.RemoveAt(i); continue; }
            if (on) for (int k = 0; k < v.Stems.Length; k++) v.Stems[k] = Toward(v.Stems[k], Wants(v.Track.Stems[k], state) ? 1f : 0f, dt, def.StateFadeSeconds);
            v.Gain = v.Fade * _state * _pause * _duck * Linear(v.Track.VolumeDb);
        }
    }

    private static bool Wants(MusicStemDef s, string? state) => s.In.Length == 0 || Array.IndexOf(s.In, state) >= 0;

    private static float Linear(float db) => MathF.Pow(10f, db / 20f);

    /// <summary>A straight line: the whole 0–1 range takes <paramref name="seconds"/>.</summary>
    private static float Toward(float from, float to, float dt, float seconds) =>
        seconds <= 0f ? to : to > from ? MathF.Min(to, from + dt / seconds) : MathF.Max(to, from - dt / seconds);
}
