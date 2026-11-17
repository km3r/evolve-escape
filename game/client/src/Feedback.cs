using System;
using System.Collections.Generic;
using System.IO;
using Evolve.Core.Content;
using Evolve.Core.Feedback;
using Evolve.Core.Simulation;
using Godot;

namespace Evolve.Client;

/// <summary>
/// Hit feedback and placeholder sounds (M1 Issue 23), presentation only: reads sim events after each step and drives
/// damage numbers, hit-stop, the player hurt flash, screen shake and sound cues. The rules and their limits live in the
/// engine-free <see cref="Evolve.Core.Feedback"/> classes and <c>presentation/feedback.json</c>; the sim never sees any of it.
/// </summary>
public sealed class Feedback
{
    private readonly Node3D _root;
    private readonly ContentSet _content;
    private readonly FeedbackDef _def;
    private readonly bool[] _aimedWeapon;
    private readonly DamageNumberMerger _merger;
    private readonly CueMixer _mixer;
    private readonly AudioStreamPlayer[] _voices;
    private readonly AudioStream[] _streams;
    private readonly int[] _cueFrames;
    private readonly List<(Label3D Label, double Born, float Rise)> _numbers = [];
    private readonly (Label3D? Label, double Until, float Total)[] _merged = new (Label3D?, double, float)[SimConstants.MaxPlayers];
    private double _time;

    public HitStopLimiter HitStop { get; }
    public Trauma Shake { get; }
    /// <summary>Shake setting 0–1 (Q-043 slider; <c>--shake</c>).</summary>
    public float ShakeSetting { get; set; } = 1f;
    public bool Muted { get; set; }

    /// <summary>A pause holds every playing game sound where it is and resumes it after (pause-menu §4).</summary>
    public bool Paused
    {
        get => _paused;
        set
        {
            if (value == _paused) return;
            _paused = value;
            foreach (AudioStreamPlayer v in _voices) v.StreamPaused = value;
        }
    }
    private bool _paused;
    /// <summary>Render time until which each player's hurt flash shows.</summary>
    public double[] HurtUntil { get; } = new double[SimConstants.MaxPlayers];

    public Feedback(Node3D root, ContentSet content)
    {
        _root = root;
        _content = content;
        _def = FeedbackDef.Load(Path.Combine(ContentPaths.ContentRoot(), "base", "presentation", "feedback.json"));
        HitStop = new HitStopLimiter(_def.HitStop);
        Shake = new Trauma(_def.Shake);
        _merger = new DamageNumberMerger(_def.DamageNumbersMergeAbovePerSecond);
        _mixer = new CueMixer(_def.Voices);
        _aimedWeapon = new bool[content.WeaponList.Count];
        for (int w = 0; w < _aimedWeapon.Length; w++) _aimedWeapon[w] = Array.IndexOf(content.WeaponList[w].Tags, EngineTags.ModeAimed) >= 0;

        _voices = new AudioStreamPlayer[Math.Max(1, _def.Voices)];
        for (int i = 0; i < _voices.Length; i++)
        {
            _voices[i] = new AudioStreamPlayer();
            root.AddChild(_voices[i]);
        }
        _streams = new AudioStream[_def.Cues.Length];
        _cueFrames = new int[_def.Cues.Length];
        for (int c = 0; c < _def.Cues.Length; c++)
        {
            CueDef cue = _def.Cues[c];
            // A real file when one exists; otherwise the greybox tone (missing files never break the mix).
            _streams[c] = cue.File != null && ResourceLoader.Exists(cue.File) ? GD.Load<AudioStream>(cue.File) : Synth(cue.Tone);
            _cueFrames[c] = Math.Max(1, (int)(_streams[c].GetLength() * SimConstants.TickRate));
        }
    }

    /// <summary>Call after every sim step.</summary>
    public void OnStep(World w)
    {
        foreach (SimEvent e in w.Events)
        {
            switch (e.Type)
            {
                case SimEventType.Hit when e.Amount > 0f:
                    Number(w, e);
                    // C10: hit-stop and the heavy shake reward hand aim only (fallback hits no longer feel the same).
                    if (e.Weapon >= 0 && _aimedWeapon[e.Weapon] && (e.Flags & SimEventFlags.ByHand) != 0 && e.Amount >= _def.HitStop.HeavyHitDamage)
                    {
                        HitStop.Request(e.EntityId, w.Tick, 2);
                        Shake.Add(_def.Shake.HeavyHit, playerCaused: true);
                    }
                    break;
                case SimEventType.Reaction:
                    ReactionName(w, e);
                    HitStop.Request(e.EntityId, w.Tick, 3);
                    Shake.Add(_def.Shake.Reaction, playerCaused: true);
                    break;
                case SimEventType.PlayerHurt when e.Amount > 0f && e.Owner >= 0:
                    HurtUntil[e.Owner] = _time + 0.12;
                    Shake.Add(_def.Shake.PlayerHurt, playerCaused: false);
                    break;
            }
            PlayCue(e, w.Tick);
        }
        if (w.Tick % 60 == 0) HitStop.Trim(w.Tick);
    }

    /// <summary>Call every render frame.</summary>
    public void Frame(double delta)
    {
        _time += delta;
        int frames = Math.Max(1, (int)Math.Round(delta * SimConstants.TickRate));
        for (int i = 0; i < frames; i++) Shake.Frame();
        for (int i = _numbers.Count - 1; i >= 0; i--)
        {
            (Label3D label, double born, float rise) = _numbers[i];
            float t = (float)((_time - born) / 0.6);
            if (t >= 1f)
            {
                label.QueueFree();
                _numbers.RemoveAt(i);
                continue;
            }
            // Reduced motion (§20.7.3): numbers appear in place and fade over 0.4 s; otherwise they rise.
            if (A11y.ReducedMotion) label.Modulate = label.Modulate with { A = Math.Clamp(1f - (t - 1f / 3f) * 1.5f, 0f, 1f) };
            else
            {
                label.Position += new Vector3(0f, rise * (float)delta, 0f);
                label.Modulate = label.Modulate with { A = 1f - t * t };
            }
        }
        for (int i = _reactionNames.Count - 1; i >= 0; i--)
        {
            var r = _reactionNames[i];
            float t = (float)((_time - r.Born) / 0.8);
            if (t >= 1f) { r.Label.QueueFree(); _reactionNames.RemoveAt(i); continue; }
            if (!A11y.ReducedMotion) r.Label.Position += new Vector3(0f, 1.0f * (float)delta, 0f);
            r.Label.Modulate = r.Label.Modulate with { A = t < 0.6f ? 1f : 1f - (t - 0.6f) / 0.4f };
        }
        for (int p = 0; p < _merged.Length; p++)
        {
            if (_merged[p].Label is not Label3D m || _time < _merged[p].Until) continue;
            m.QueueFree();
            _merged[p] = (null, 0, 0f);
        }
    }

    /// <summary>Camera offset for this frame (translation only, trauma model).</summary>
    public Vector3 ShakeOffset()
    {
        float o = Shake.Offset(ShakeSetting);
        if (o <= 0f) return Vector3.Zero;
        float t = (float)_time;
        return new Vector3(MathF.Sin(t * 47f) * o, 0f, MathF.Cos(t * 53f) * o);
    }

    private readonly List<(Label3D Label, double Born, int Reaction, float X, float Y, int Count)> _reactionNames = [];

    /// <summary>
    /// C13 (weapons.md "Element identity"): a reaction says its name where it fired, in the blend of its two elements'
    /// colours, rising 0.8 u; the same reaction within 4 u and 0.5 s merges into "×N"; at most 4 on screen.
    /// </summary>
    private void ReactionName(World w, in SimEvent e)
    {
        int id = (int)e.Amount;
        if (id < 0 || id >= _content.Reactions.Count) return;
        for (int i = 0; i < _reactionNames.Count; i++)
        {
            var r = _reactionNames[i];
            if (r.Reaction != id || _time - r.Born > 0.5 || MathF.Abs(r.X - e.X) > 4f || MathF.Abs(r.Y - e.Y) > 4f) continue;
            r.Count++;
            r.Label.Text = $"{_content.Reactions[id].Display.ToUpperInvariant()} ×{r.Count}";
            _reactionNames[i] = r;
            return;
        }
        if (_reactionNames.Count >= 4) { _reactionNames[0].Label.QueueFree(); _reactionNames.RemoveAt(0); }
        ReactionDef def = _content.Reactions[id];
        Color a = _content.ElementForTag(def.Elements[0]) is ElementDef ea ? new Color(ea.Color) : Colors.White;
        Color b = _content.ElementForTag(def.Elements[1]) is ElementDef eb ? new Color(eb.Color) : Colors.White;
        Label3D label = MakeLabel(30, a.Lerp(b, 0.5f));
        label.OutlineModulate = A11y.FlashReduction ? new Color(0.1f, 0.1f, 0.12f) : Colors.White; // flash reduction: no white pop (§20.7.2)
        label.OutlineSize = 8;
        label.Text = def.Display.ToUpperInvariant();
        label.Position = new Vector3(e.X, 2.2f, -e.Y);
        _reactionNames.Add((label, _time, id, e.X, e.Y, 1));
    }

    private void Number(World w, in SimEvent e)
    {
        var at = new Vector3(e.X, 1.6f, -e.Y);
        if ((e.Flags & SimEventFlags.ReactionHit) != 0)
        {
            // A reaction's damage stands out and never folds into the running total (C13).
            Label3D big = MakeLabel(34, new Color("#FFE08A"));
            big.Text = MathF.Round(e.Amount).ToString("0");
            big.Position = at;
            _numbers.Add((big, _time, 1.4f));
            return;
        }
        if (_merger.ShouldMerge(e.Owner, w.Tick))
        {
            // Over the rate: one running total per player, refreshed while it keeps coming.
            ref var m = ref _merged[e.Owner];
            m.Total += e.Amount;
            m.Until = _time + 0.5;
            m.Label ??= MakeLabel(36, WorldView.PlayerColors[e.Owner]);
            m.Label.Text = MathF.Round(m.Total).ToString("0");
            m.Label.Position = at + new Vector3(0f, 0.6f, 0f);
            return;
        }
        Label3D label = MakeLabel(26, Colors.White);
        label.Text = e.Amount >= 1f ? MathF.Round(e.Amount).ToString("0") : e.Amount.ToString("0.#");
        label.Position = at;
        _numbers.Add((label, _time, 1.4f));
    }

    private Label3D MakeLabel(int size, Color color)
    {
        var label = new Label3D
        {
            FontSize = (int)MathF.Round(size * Ui.Ui.TextScale), Modulate = color, OutlineSize = 6, Billboard = BaseMaterial3D.BillboardModeEnum.Enabled, // damage numbers follow the text size (§20.7.4)
            NoDepthTest = true, PixelSize = 0.02f, RenderPriority = 5,
        };
        _root.AddChild(label);
        return label;
    }

    private void PlayCue(in SimEvent e, int frame)
    {
        if (Muted) return;
        if (e.Type == SimEventType.PlayerHurt && e.Amount <= 0f) return;
        for (int c = 0; c < _def.Cues.Length; c++)
        {
            CueDef cue = _def.Cues[c];
            if (cue.Event != e.Type || (cue.Signal is int s && (int)e.Amount != s)) continue;
            bool busy = _mixer.Busy(frame) > _def.DuckAboveVoices; // before this cue takes a voice
            int voice = _mixer.Play(c, cue.Priority, cue.MaxVoices, cue.MinGapFrames, frame, _cueFrames[c], e.Owner, cue.PerOwnerMaxVoices);
            if (voice < 0) return;
            AudioStreamPlayer player = _voices[voice];
            player.Stream = _streams[c];
            player.VolumeDb = cue.VolumeDb + (cue.Duckable && busy ? _def.DuckDb : 0f); // a busy mix ducks player hits (C8)
            player.Play();
            return;
        }
    }

    /// <summary>A greybox tone: a sine sweep or a noise burst with a short attack and a linear fade.</summary>
    private static AudioStreamWav Synth(GreyboxToneDef tone)
    {
        const int rate = 22050;
        int n = Math.Max(1, rate * tone.Ms / 1000);
        byte[] data = new byte[n * 2];
        double phase = 0;
        uint noise = 0x9E3779B9u;
        for (int i = 0; i < n; i++)
        {
            double t = i / (double)n;
            double hz = tone.Hz + (tone.EndHz - tone.Hz) * t;
            phase += 2 * Math.PI * hz / rate;
            double v;
            if (tone.Noise)
            {
                noise ^= noise << 13; noise ^= noise >> 17; noise ^= noise << 5;
                v = ((noise & 0xFFFF) / 32768.0 - 1.0) * 0.6 + Math.Sin(phase) * 0.4;
            }
            else v = Math.Sin(phase);
            double env = Math.Min(1.0, i / (rate * 0.004)) * (1.0 - t);
            short s = (short)(v * env * 0.5 * short.MaxValue);
            data[2 * i] = (byte)(s & 0xFF);
            data[2 * i + 1] = (byte)((s >> 8) & 0xFF);
        }
        return new AudioStreamWav { Format = AudioStreamWav.FormatEnum.Format16Bits, MixRate = rate, Stereo = false, Data = data };
    }
}
