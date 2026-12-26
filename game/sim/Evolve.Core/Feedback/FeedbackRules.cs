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
    /// <summary>How a hit on a player shows (playtest 2026-12-22 H3): flash, direction and HP lost.</summary>
    public HurtDef Hurt { get; init; } = new();
    /// <summary>N1 Issue 23: the Live vs Idle aim-state cues (combat-and-controls.md "third pass"); presentation only.</summary>
    public AimStateDef AimState { get; init; } = new();
    /// <summary>N1 Issue 24 (interactions.md §16.4): the reaction name popup's budget.</summary>
    public ReactionPopupDef ReactionPopup { get; init; } = new();
    public CueGroupDef[] Groups { get; init; } = [];
    public CueDef[] Cues { get; init; } = [];
    /// <summary>How many gameplay sounds can play at once; when full, a cue steals the lowest-priority voice below its own.</summary>
    public int Voices { get; init; } = 16;
    /// <summary>Interface voices (menus, the break): their own small pool, so a pause never holds them.</summary>
    public int UiVoices { get; init; } = 4;
    /// <summary>While a cue of at least this priority plays (telegraphs, player hurt), duckable cues play quieter too.</summary>
    public int DuckUnderPriority { get; init; } = 90;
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

/// <summary>The reaction name popup (interactions.md §16.4; <c>feedback.json</c> <c>reactionPopup</c>). Presentation only.</summary>
public sealed record ReactionPopupDef
{
    /// <summary>How long a name popup stays (combat-and-controls.md feel budget: 36 f).</summary>
    public int Frames { get; init; } = 36;
    /// <summary>Most popups on screen at once; the oldest goes first.</summary>
    public int MaxOnScreen { get; init; } = 4;
    /// <summary>A repeat of the same reaction within this many frames merges into the live popup as "×N".</summary>
    public int MergeFrames { get; init; } = 36;
    /// <summary>Most ally pips after the name (allies whose stacks were consumed; up to 3 at 4P).</summary>
    public int MaxPips { get; init; } = 3;
    /// <summary>Name text size (px at 100%, before the text-size setting).</summary>
    public int FontSize { get; init; } = 30;
    public string? Notes { get; init; }
}

/// <summary>
/// Live (by hand) vs Idle (fallback) cue numbers (combat-and-controls.md "Aimed vs idle fallback, third pass" table).
/// Presentation only: the sim never reads them. Defaults are the spec's; <c>feedback.json</c> <c>aimState</c> tunes them.
/// </summary>
public sealed record AimStateDef
{
    /// <summary>Idle: the held weapon pitches down this much…</summary>
    public float FallbackHoldPitchDegrees { get; init; } = 20f;
    /// <summary>…and drops this far (u).</summary>
    public float FallbackHoldDrop { get; init; } = 0.12f;
    /// <summary>Live: the indicator draws out over this many frames on entry.</summary>
    public int IndicatorDrawFrames { get; init; } = 4;
    /// <summary>Live: the tip reticle's radius (u) where the shot will land.</summary>
    public float ReticleRadius { get; init; } = 0.35f;
    /// <summary>Grace: the indicator's alpha fades from <see cref="LiveAlpha"/> to this over the grace ticks.</summary>
    public float GraceAlphaEnd { get; init; } = 0.35f;
    public float LiveAlpha { get; init; } = 0.75f;
    /// <summary>Laser-sight weapons (Railgun): the sight fills dim → bright over the last this-many frames of the hand cooldown.</summary>
    public int ChargeFillFrames { get; init; } = 40;
    /// <summary>The charge read's dim end (alpha share while far from ready).</summary>
    public float ChargeDimAlpha { get; init; } = 0.3f;
    /// <summary>Idle shots: core size ×, alpha ×, owner trail length ×, trail saturation kept (0 = grey), beam/cone streak width ×.</summary>
    public float FallbackShotScale { get; init; } = 0.7f;
    public float FallbackShotAlpha { get; init; } = 0.6f;
    public float FallbackTrailLength { get; init; } = 0.5f;
    public float FallbackTrailSaturation { get; init; } = 0.35f;
    public float FallbackStreakWidth { get; init; } = 0.6f;
    /// <summary>Screen-space floors at 1280×800: indicator line width and reticle diameter (px).</summary>
    public float MinCuePx { get; init; } = 3f;
    public float MinReticlePx { get; init; } = 12f;
    /// <summary>The AUTO ring at the feet (Idle) and the lock brackets on the target.</summary>
    public float AutoRingRadius { get; init; } = 0.9f;
    public float AutoRingAlpha { get; init; } = 0.75f;
    public float AutoRingTurnDegreesPerSecond { get; init; } = 90f;
    public float BracketAlpha { get; init; } = 0.85f;
    public float BracketPad { get; init; } = 0.35f;
    /// <summary>The state flip's ring flash at the feet: radius (u) and seconds.</summary>
    public float EntryFlashRadius { get; init; } = 1.1f;
    public float EntryFlashSeconds { get; init; } = 0.13f;
    public string? Notes { get; init; }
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

/// <summary>
/// A mix tier (docs/audio/direction.md §3): the defaults its cues share. Priority decides who keeps a voice when the
/// mix is full; <see cref="MaxVoices"/> caps the whole group so one class of sound can't own the mix at 4P.
/// </summary>
public sealed record CueGroupDef
{
    public required string Id { get; init; }
    public int Priority { get; init; }
    public float VolumeDb { get; init; }
    /// <summary>At most this many voices for the whole group at once (0 = no group cap).</summary>
    public int MaxVoices { get; init; }
    /// <summary>Defaults for its cues (a cue may override each).</summary>
    public int CueMaxVoices { get; init; } = 4;
    public int MinGapFrames { get; init; }
    public int PerOwnerMaxVoices { get; init; }
    public bool Duckable { get; init; }
    /// <summary>Random pitch spread per play (0.05 = ±5%), so repeats don't machine-gun.</summary>
    public float PitchJitter { get; init; }
    /// <summary>
    /// The ear gets used to a sound: a cue that keeps repeating sinks by up to this many dB (negative; 0 = off), all the way
    /// after about <see cref="RepeatPlays"/> plays in a row, and is back at full after <see cref="RepeatRecoverFrames"/> of quiet.
    /// </summary>
    public float RepeatDb { get; init; }
    public int RepeatPlays { get; init; } = 4;
    public int RepeatRecoverFrames { get; init; } = 90;
    /// <summary>And it plays less often: at least this many frames apart (per owner) once it has sunk all the way.</summary>
    public int RepeatGapFrames { get; init; }
    /// <summary>Plays on the interface voices: never paused, never stolen by gameplay sounds.</summary>
    public bool Ui { get; init; }
}

/// <summary>
/// A sound cue: the event key it answers (docs/audio/direction.md §2; keys fall back by trimming their last
/// <c>/segment</c>), its sound (a file or a synth recipe) and how it competes in the mix (its group, plus overrides).
/// </summary>
public sealed record CueDef
{
    /// <summary>The event key, e.g. <c>shot/weapon/railgun</c>, <c>telegraph/enemy/brute</c>, <c>ui/confirm</c>.</summary>
    public required string On { get; init; }
    public required string Group { get; init; }
    /// <summary>A sound file under the client (res://…). Missing or null = the synth recipe below.</summary>
    public string? File { get; init; }
    /// <summary>Mapped on purpose to nothing (e.g. DoT ticks): counts as covered, plays nothing.</summary>
    public bool Silent { get; init; }
    public float VolumeDb { get; init; }
    public int? Priority { get; init; }
    public int? MaxVoices { get; init; }
    public int? MinGapFrames { get; init; }
    public int? PerOwnerMaxVoices { get; init; }
    public bool? Duckable { get; init; }
    public float? PitchJitter { get; init; }
    /// <summary>How far this one sinks when it repeats: a weapon you aim keeps more of its weight than one that fires itself.</summary>
    public float? RepeatDb { get; init; }
    public SynthDef? Synth { get; init; }
    public string? Notes { get; init; }
}

/// <summary>
/// A procedural placeholder sound (M6 SFX pass): an oscillator or noise with a pitch sweep and a short envelope, plus
/// optional layers mixed on top. Rendered once at load by <see cref="SfxSynth"/>; deterministic.
/// </summary>
public sealed record SynthDef
{
    /// <summary>sine, square, saw, triangle or noise.</summary>
    public string Wave { get; init; } = "sine";
    public float Hz { get; init; } = 440f;
    /// <summary>The pitch at the end (exponential sweep); 0 = no sweep.</summary>
    public float EndHz { get; init; }
    public int Ms { get; init; } = 80;
    public float AttackMs { get; init; } = 4f;
    /// <summary>Envelope shape: (1 - t)^decay; 1 = linear fade, higher = more percussive, below 1 = sustained.</summary>
    public float Decay { get; init; } = 1f;
    /// <summary>0-1 white noise mixed into the oscillator.</summary>
    public float Noise { get; init; }
    /// <summary>One-pole low-pass cutoff in Hz (0 = off): thuds, muffled hiss.</summary>
    public float Lowpass { get; init; }
    public float VibratoHz { get; init; }
    public float VibratoSemitones { get; init; }
    /// <summary>Play the note this many times (beeps), <see cref="GapMs"/> apart.</summary>
    public int Repeat { get; init; } = 1;
    public int GapMs { get; init; }
    /// <summary>Hold each sample this many times (1-16): the lab's cheap digital grit.</summary>
    public int Crush { get; init; }
    public float Gain { get; init; } = 1f;
    /// <summary>Start this late (layers).</summary>
    public int DelayMs { get; init; }
    public SynthDef[] Layers { get; init; } = [];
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
    private readonly int[] _groups;
    private readonly Dictionary<int, int> _lastPlay = [];

    public CueMixer(int voices)
    {
        _voices = new (int, int, int, int)[Math.Max(1, voices)];
        _groups = new int[_voices.Length];
        for (int i = 0; i < _voices.Length; i++) _voices[i] = (-1, int.MinValue, 0, -1);
    }

    /// <summary>Pick a voice for a cue lasting <paramref name="frames"/>; -1 = skipped.</summary>
    public int Play(int cue, int priority, int maxVoices, int minGapFrames, int frame, int frames, int owner = -1, int perOwnerMax = 0,
                    int group = -1, int groupMax = 0)
    {
        if (minGapFrames > 0 && _lastPlay.TryGetValue(cue, out int last) && frame - last < minGapFrames) return -1;
        int same = 0, sameOwner = 0, sameGroup = 0, free = -1, victim = -1;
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
            if (group >= 0 && _groups[i] == group) sameGroup++;
            if (v.Cue == cue && owner >= 0 && v.Owner == owner) sameOwner++;
            if (v.Priority < priority && (victim < 0 || v.Priority < _voices[victim].Priority || (v.Priority == _voices[victim].Priority && v.Until < _voices[victim].Until)))
                victim = i;
        }
        int slot = same >= maxVoices || (perOwnerMax > 0 && sameOwner >= perOwnerMax) || (groupMax > 0 && sameGroup >= groupMax) ? -1
            : free >= 0 ? free : victim;
        if (slot < 0) return -1;
        _voices[slot] = (cue, priority, frame + Math.Max(1, frames), owner);
        _groups[slot] = group;
        _lastPlay[cue] = frame;
        return slot;
    }

    private readonly Dictionary<(int Cue, int Owner), (float Tired, int Frame)> _tired = [];

    /// <summary>
    /// Pick a voice for a cue by its mix rules; -1 = skipped. <paramref name="repeatDb"/> is how far this play sinks because
    /// the same sound keeps coming from the same owner (0 or negative).
    /// </summary>
    public int Play(int cue, int owner, in CueMix m, int frame, int frames, out float repeatDb)
    {
        repeatDb = 0f;
        float tired = 0f;
        if (m.RepeatDb < 0f)
        {
            (tired, int last) = _tired.GetValueOrDefault((cue, owner), (0f, -100000));
            int since = Math.Max(0, frame - last);
            if (since < tired * m.RepeatGapFrames) return -1;
            tired = Math.Max(0f, tired - since / (float)m.RepeatRecoverFrames);
        }
        int voice = Play(cue, m.Priority, m.MaxVoices, m.MinGapFrames, frame, frames, owner, m.PerOwnerMaxVoices, m.Group, m.GroupMax);
        if (voice < 0 || m.RepeatDb >= 0f) return voice;
        repeatDb = tired * m.RepeatDb;
        _tired[(cue, owner)] = (Math.Min(1f, tired + 1f / m.RepeatPlays), frame);
        return voice;
    }

    /// <summary>The highest priority playing now (int.MinValue when silent): ducking under telegraphs and player hurt.</summary>
    public int HighestPriority(int frame)
    {
        int best = int.MinValue;
        foreach (var v in _voices) if (frame < v.Until && v.Priority > best) best = v.Priority;
        return best;
    }

    public int Busy(int frame)
    {
        int n = 0;
        foreach (var v in _voices) if (frame < v.Until) n++;
        return n;
    }
}
