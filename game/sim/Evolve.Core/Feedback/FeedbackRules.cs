using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using Evolve.Core.Simulation;

namespace Evolve.Core.Feedback;

// Presentation-only rules (combat-and-controls.md "Combat feel budget", M1 Issue 23). Engine-free so the limits are
// testable; the client turns sim events into visuals and sounds through these. Nothing here ever touches the sim.

/// <summary><c>presentation/feedback.json</c>: hit-stop, damage numbers, shake and sound cues.</summary>
public sealed record FeedbackDef
{
    public HitStopDef HitStop { get; init; } = new();
    /// <summary>Above this many numbers per second per player, that player's numbers merge into one running total.</summary>
    public int DamageNumbersMergeAbovePerSecond { get; init; } = 10;
    public ShakeDef Shake { get; init; } = new();
    public CueDef[] Cues { get; init; } = [];
    /// <summary>How many sounds can play at once; when full, a cue steals the lowest-priority voice below its own.</summary>
    public int Voices { get; init; } = 16;
    /// <summary>Above this many busy voices, duckable cues (player hits and kills) play quieter (M1 playtest C8).</summary>
    public int DuckAboveVoices { get; init; } = 8;
    public float DuckDb { get; init; } = -3f;
    public string? Notes { get; init; }

    private static readonly JsonSerializerOptions Json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, allowIntegerValues: false) },
    };

    /// <summary>Read the file, or the defaults (no cues) when it doesn't exist.</summary>
    public static FeedbackDef Load(string path) =>
        File.Exists(path) ? JsonSerializer.Deserialize<FeedbackDef>(File.ReadAllText(path), Json) ?? new() : new();
}

public sealed record HitStopDef
{
    public int MaxFrames { get; init; } = 3;
    /// <summary>A hit from an aimed weapon at least this big is "heavy" (charge, Railgun).</summary>
    public float HeavyHitDamage { get; init; } = 20f;
    public int PerEntityCooldownFrames { get; init; } = 20;
    public int MaxConcurrent { get; init; } = 8;
}

public sealed record ShakeDef
{
    public float DecayPerFrame { get; init; } = 0.03f;
    public float MaxOffset { get; init; } = 0.3f;
    /// <summary>Trauma from players' own effects (reactions, heavy hits) never sums past this.</summary>
    public float PlayerCausedCap { get; init; } = 0.3f;
    public float PlayerHurt { get; init; } = 0.25f;
    public float Reaction { get; init; } = 0.12f;
    public float HeavyHit { get; init; } = 0.06f;
}

/// <summary>A sound cue: which sim event plays it, its file (optional), and how it competes in the mix.</summary>
public sealed record CueDef
{
    public required string Id { get; init; }
    /// <summary>The sim event that plays it (a <see cref="SimEventType"/> name, camel case).</summary>
    public required SimEventType Event { get; init; }
    /// <summary>Only for Mechanic events: the signal (Characters.MechanicSignal value) that plays it.</summary>
    public int? Signal { get; init; }
    /// <summary>A sound file under the client (res://…). Missing or null = the greybox tone below.</summary>
    public string? File { get; init; }
    /// <summary>Higher wins a voice. Telegraphs are the highest, so they're always audible.</summary>
    public int Priority { get; init; }
    public float VolumeDb { get; init; }
    /// <summary>At most this many of this cue at once (extras are skipped unless they outrank something).</summary>
    public int MaxVoices { get; init; } = 4;
    /// <summary>Minimum frames between two plays of this cue (hit spam).</summary>
    public int MinGapFrames { get; init; }
    /// <summary>At most this many of this cue at once per player (0 = no per-player cap; C8).</summary>
    public int PerOwnerMaxVoices { get; init; }
    /// <summary>Quieter by <c>duckDb</c> when the mix is busy (player hits and kills; never telegraphs).</summary>
    public bool Duckable { get; init; }
    public GreyboxToneDef Tone { get; init; } = new();
}

/// <summary>A synthesized placeholder: a short tone or noise burst with a pitch sweep.</summary>
public sealed record GreyboxToneDef
{
    public float Hz { get; init; } = 440f;
    public float EndHz { get; init; } = 440f;
    public int Ms { get; init; } = 80;
    public bool Noise { get; init; }
}

/// <summary>Hit-stop rules: 0–3 frames, once per entity per 20 frames, at most 8 entities frozen at once.</summary>
public sealed class HitStopLimiter(HitStopDef def)
{
    private readonly Dictionary<int, (int Until, int Last)> _stops = [];

    /// <summary>Ask to freeze an entity's visuals for <paramref name="frames"/>. Returns the frames granted (0 = skipped).</summary>
    public int Request(int entityId, int frame, int frames)
    {
        frames = Math.Clamp(frames, 0, def.MaxFrames);
        if (frames == 0) return 0;
        if (_stops.TryGetValue(entityId, out var s) && frame - s.Last < def.PerEntityCooldownFrames) return 0;
        if (Active(frame) >= def.MaxConcurrent) return 0;
        _stops[entityId] = (frame + frames, frame);
        return frames;
    }

    public bool IsStopped(int entityId, int frame) => _stops.TryGetValue(entityId, out var s) && frame < s.Until;

    /// <summary>Entities frozen now.</summary>
    public int Active(int frame)
    {
        int n = 0;
        foreach (var s in _stops.Values) if (frame < s.Until) n++;
        return n;
    }

    /// <summary>Forget old entries (call now and then; cheap).</summary>
    public void Trim(int frame)
    {
        List<int>? old = null;
        foreach ((int id, var s) in _stops)
            if (frame - s.Last >= def.PerEntityCooldownFrames && frame >= s.Until) (old ??= []).Add(id);
        if (old != null) foreach (int id in old) _stops.Remove(id);
    }
}

/// <summary>Damage numbers: separate below the rate limit; above it, a player's numbers merge into one running total.</summary>
public sealed class DamageNumberMerger(int maxPerSecond)
{
    private readonly Queue<int>[] _recent = [new(), new(), new(), new()];

    /// <summary>True when this number should merge into the player's running total instead of showing on its own.</summary>
    public bool ShouldMerge(int player, int frame)
    {
        if (player is < 0 or >= SimConstants.MaxPlayers) return false;
        Queue<int> q = _recent[player];
        while (q.Count > 0 && frame - q.Peek() >= SimConstants.TickRate) q.Dequeue();
        if (q.Count >= maxPerSecond) return true;
        q.Enqueue(frame);
        return false;
    }
}

/// <summary>Screen shake as trauma (0–1): offset = maxOffset × trauma², decaying every frame; player-caused trauma is capped.</summary>
public sealed class Trauma(ShakeDef def)
{
    public float Value { get; private set; }
    private float _playerCaused;

    public void Add(float amount, bool playerCaused)
    {
        if (playerCaused)
        {
            float room = MathF.Max(0f, def.PlayerCausedCap - _playerCaused);
            amount = MathF.Min(amount, room);
            _playerCaused += amount;
        }
        Value = MathF.Min(1f, Value + amount);
    }

    public void Frame()
    {
        Value = MathF.Max(0f, Value - def.DecayPerFrame);
        _playerCaused = MathF.Max(0f, _playerCaused - def.DecayPerFrame);
    }

    /// <summary>The camera offset scale this frame, times the player's shake setting (0–1).</summary>
    public float Offset(float setting) => def.MaxOffset * Value * Value * Math.Clamp(setting, 0f, 1f);
}

/// <summary>
/// Voice allocation with mix priority: a cue gets a free voice; when none is free it steals the lowest-priority voice
/// below its own (oldest first), so high-priority cues (telegraphs) are always audible.
/// </summary>
public sealed class CueMixer
{
    private readonly (int Cue, int Priority, int Until, int Owner)[] _voices;
    private readonly Dictionary<int, int> _lastPlay = [];

    public CueMixer(int voices)
    {
        _voices = new (int, int, int, int)[Math.Max(1, voices)];
        for (int i = 0; i < _voices.Length; i++) _voices[i] = (-1, int.MinValue, 0, -1);
    }

    /// <summary>Pick a voice for a cue lasting <paramref name="frames"/>; -1 = skipped.</summary>
    public int Play(int cue, int priority, int maxVoices, int minGapFrames, int frame, int frames, int owner = -1, int perOwnerMax = 0)
    {
        if (minGapFrames > 0 && _lastPlay.TryGetValue(cue, out int last) && frame - last < minGapFrames) return -1;
        int same = 0, sameOwner = 0, free = -1, victim = -1;
        for (int i = 0; i < _voices.Length; i++)
        {
            var v = _voices[i];
            bool busy = frame < v.Until;
            if (!busy)
            {
                if (free < 0) free = i;
                continue;
            }
            if (v.Cue == cue) same++;
            if (v.Cue == cue && owner >= 0 && v.Owner == owner) sameOwner++;
            if (v.Priority < priority && (victim < 0 || v.Priority < _voices[victim].Priority || (v.Priority == _voices[victim].Priority && v.Until < _voices[victim].Until)))
                victim = i;
        }
        int slot = same >= maxVoices || (perOwnerMax > 0 && sameOwner >= perOwnerMax) ? -1 : free >= 0 ? free : victim;
        if (slot < 0) return -1;
        _voices[slot] = (cue, priority, frame + Math.Max(1, frames), owner);
        _lastPlay[cue] = frame;
        return slot;
    }

    public int Busy(int frame)
    {
        int n = 0;
        foreach (var v in _voices) if (frame < v.Until) n++;
        return n;
    }
}
