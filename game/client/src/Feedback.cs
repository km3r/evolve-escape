using System;
using System.Collections.Generic;
using System.IO;
using Evolve.Core.Content;
using Evolve.Core.Feedback;
using Evolve.Core.Input;
using Evolve.Core.Runs;
using Evolve.Core.Simulation;
using Evolve.Client.Ui;
using Godot;

namespace Evolve.Client;

/// <summary>
/// Hit feedback and placeholder sounds (M1 Issue 23, M6 SFX pass), presentation only: reads sim events after each step and
/// drives damage numbers, hit-stop, the player hurt flash, screen shake and sound. Which sound plays for what, the mix
/// tiers and the voice limits live in the engine-free <see cref="SoundWatch"/> / <see cref="SoundMap"/> and
/// <c>presentation/feedback.json</c> (docs/audio/direction.md); the sim never sees any of it.
/// </summary>
public sealed class Feedback
{
    private readonly Node3D _root;
    private readonly ContentSet _content;
    private readonly FeedbackDef _def;
    private readonly bool[] _aimedWeapon;
    private readonly DamageNumberMerger _merger;
    private readonly SoundMap _map;
    private readonly SoundWatch _watch;
    private readonly List<SoundPlay> _plays = [];
    private readonly CueMixer _mixer, _uiMixer;
    private readonly AudioStreamPlayer[] _voices, _uiVoices;
    private readonly AudioStream?[] _streams;
    private readonly int[] _cueFrames;
    private readonly Random _jitter = new(); // presentation only: pitch spread, never the sim's RNG
    private readonly Dictionary<DeviceId, MenuEdges> _menuEdges = [];
    private readonly List<int> _uiPending = [];
    private double _uiTime;
    private bool _actionSounded, _wasPaused;
    private readonly List<(Label3D Label, double Born, float Rise)> _numbers = [];
    private readonly (Label3D? Label, double Until, float Total)[] _merged = new (Label3D?, double, float)[SimConstants.MaxPlayers];

    /// <summary>A live reaction name popup (§16.4): the name label, its ally pips, which reaction, how many merged.</summary>
    private sealed class Popup
    {
        public required Label3D Name;
        public List<Label3D> Pips = [];
        public int Reaction, Count = 1, Tick, Lane;
        public double Born;
        public Vector3 At;
    }
    private readonly List<Popup> _popups = [];

    /// <summary>Popups on screen now (self-test and probes).</summary>
    public int PopupCount => _popups.Count;
    private double _time;

    /// <summary>The loaded <c>feedback.json</c> (the client's aim-state cues read its <c>aimState</c> block).</summary>
    public FeedbackDef Def => _def;
    public HitStopLimiter HitStop { get; }
    public Trauma Shake { get; }
    /// <summary>Shake setting 0–1 (Q-043 slider; <c>--shake</c>).</summary>
    public float ShakeSetting { get; set; } = 1f;
    public bool Muted { get; set; }
    /// <summary>Damage numbers (off in the menu scene).</summary>
    public bool Numbers { get; set; } = true;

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

    /// <summary>Hits on players as direction marks and HP-lost numbers (H3), drawn by the wave HUD at <see cref="Now"/>.</summary>
    public HurtFeed Hurt { get; }
    public double Now => _time;

    public Feedback(Node3D root, ContentSet content)
    {
        _root = root;
        _content = content;
        (_def, byte[]?[] rendered) = Prepare().GetAwaiter().GetResult();
        HitStop = new HitStopLimiter(_def.HitStop);
        Shake = new Trauma(_def.Shake);
        _merger = new DamageNumberMerger(_def.DamageNumbersMergeAbovePerSecond);
        Hurt = new HurtFeed(_def.Hurt);
        _map = new SoundMap(_def);
        foreach (string problem in _map.Problems) GD.PushWarning($"feedback.json: {problem}");
        _watch = new SoundWatch(_map, content);
        _mixer = new CueMixer(_def.Voices);
        _uiMixer = new CueMixer(_def.UiVoices);
        _aimedWeapon = new bool[content.WeaponList.Count];
        for (int w = 0; w < _aimedWeapon.Length; w++) _aimedWeapon[w] = Array.IndexOf(content.WeaponList[w].Tags, EngineTags.ModeAimed) >= 0;

        AudioBuses.Ensure();
        _voices = Players(root, _def.Voices, AudioBuses.Effects);
        _uiVoices = Players(root, _def.UiVoices, AudioBuses.Interface);
        foreach (AudioStreamPlayer v in _uiVoices) v.ProcessMode = Node.ProcessModeEnum.Always; // menus sound while the game holds
        _streams = new AudioStream?[_def.Cues.Length];
        _cueFrames = new int[_def.Cues.Length];
        for (int c = 0; c < _def.Cues.Length; c++)
        {
            CueDef cue = _def.Cues[c];
            if (_map.Cues[c].Silent) { _cueFrames[c] = 1; continue; }
            // A real file when one exists; otherwise the synth recipe (missing files never break the mix).
            _streams[c] = cue.File != null && ResourceLoader.Exists(cue.File) ? GD.Load<AudioStream>(cue.File) : Synth(rendered[c] ?? Pcm(cue.Synth!));
            _cueFrames[c] = Math.Max(1, (int)(_streams[c]!.GetLength() * SimConstants.TickRate));
        }
    }

    private static AudioStreamPlayer[] Players(Node3D root, int n, string bus)
    {
        var players = new AudioStreamPlayer[Math.Max(1, n)];
        for (int i = 0; i < players.Length; i++)
        {
            players[i] = new AudioStreamPlayer { Bus = bus };
            root.AddChild(players[i]);
        }
        return players;
    }

    /// <summary>Cues that make a sound (the self-test's check that every recipe rendered).</summary>
    public int AudibleCues
    {
        get
        {
            int n = 0;
            foreach (AudioStream? s in _streams) if (s != null && s.GetLength() > 0) n++;
            return n;
        }
    }

    /// <summary>The coverage lint against this build's content (the self-test fails on errors).</summary>
    public (List<string> Errors, List<string> Warnings) Coverage() => SoundCoverage.Check(_map, _content);

    /// <summary>
    /// A break action through the session, with its sound: a refusal buzzes, a fusion or trade sounds through its sim
    /// event, anything else plays its own key (direction.md §2.6). Its menu confirm click is dropped (one sound per press).
    /// </summary>
    public ActionResult Act(World w, BreakCommand c, Func<BreakCommand, ActionResult> act)
    {
        string key = _watch.ActionKey(w, c);
        int before = w.Events.Count;
        ActionResult r = act(c);
        _plays.Clear();
        if (_watch.Action(w, key, r.Ok, c.Slot, before, _plays)) _actionSounded = true;
        Play(_plays, w.Tick);
        return r;
    }

    /// <summary>
    /// Menu sounds (direction.md §2.7), every frame with real time: navigate, confirm, back and tab from every connected
    /// device while a menu is open, and pause / resume. One frame late on purpose, so a break action's own sound can
    /// replace its confirm click.
    /// </summary>
    public void UiFrame(double delta, bool menuOpen, bool paused, IEnumerable<DeviceId> devices, bool keyboardSuppressed)
    {
        _uiTime += delta;
        int frame = (int)(_uiTime * SimConstants.TickRate);
        if (_actionSounded) _uiPending.Remove(_map.Resolve("ui/confirm"));
        foreach (int cue in _uiPending) PlayOne(new SoundPlay(cue, -1), frame);
        _uiPending.Clear();
        _actionSounded = false;
        if (paused != _wasPaused) Queue(paused ? "ui/pause" : "ui/resume");
        _wasPaused = paused;
        bool nav = false, confirm = false, back = false, tab = false;
        foreach (DeviceId d in devices)
        {
            if (!_menuEdges.TryGetValue(d, out MenuEdges? e)) _menuEdges[d] = e = new MenuEdges();
            if (!menuOpen) { e.Reset(); continue; } // re-primed: a button held when a menu opens doesn't click
            e.Update(MenuButtons.Read(d, keyboardSuppressed), (float)delta);
            nav |= e.StepX != 0 || e.StepY != 0;
            confirm |= e.Pressed(Btn.A);
            back |= e.Pressed(Btn.B);
            tab |= e.Pressed(Btn.LB) || e.Pressed(Btn.RB);
        }
        if (confirm) Queue("ui/confirm");
        else if (back) Queue("ui/back");
        else if (tab) Queue("ui/tab");
        else if (nav) Queue("ui/navigate");
    }

    private void Queue(string key)
    {
        int cue = _map.Resolve(key);
        if (_map.Audible(cue) && !_uiPending.Contains(cue)) _uiPending.Add(cue);
    }

    /// <summary>A sound that must be heard is playing (telegraph, player hurt, boss call): the music steps back too.</summary>
    public bool MustHear(int frame) => _mixer.HighestPriority(frame) >= _def.DuckUnderPriority;

    /// <summary>Call after every sim step.</summary>
    public void OnStep(World w)
    {
        foreach (SimEvent e in w.Events)
        {
            switch (e.Type)
            {
                case SimEventType.Hit when e.Amount > 0f:
                    if (Numbers) Number(w, e);
                    // C10: hit-stop and the heavy shake reward hand aim only (fallback hits no longer feel the same).
                    if (e.Weapon >= 0 && _aimedWeapon[e.Weapon] && (e.Flags & SimEventFlags.ByHand) != 0 && e.Amount >= _def.HitStop.HeavyHitDamage)
                    {
                        HitStop.Request(e.EntityId, w.Tick, 2);
                        Shake.Add(_def.Shake.HeavyHit, playerCaused: true);
                    }
                    break;
                case SimEventType.Reaction: // its burst (M6 B5 r2) + the name popup with ally pips (N1 Issue 24, interactions.md §16.4)
                    HitStop.Request(e.EntityId, w.Tick, 3);
                    Shake.Add(_def.Shake.Reaction, playerCaused: true);
                    ReactionPopup(w, e);
                    break;
                case SimEventType.PlayerHurt when e.Amount > 0f && e.Owner >= 0:
                    HurtUntil[e.Owner] = _time + _def.Hurt.FlashSeconds;
                    Hurt.Add(e.Owner, e.Amount, w.MaxHp(e.Owner), e.DX, e.DY, _time);
                    Shake.Add(_def.Shake.PlayerHurt, playerCaused: false);
                    break;
            }
        }
        if (w.Tick % 60 == 0) HitStop.Trim(w.Tick);
        _plays.Clear();
        _watch.Step(w, _plays); // events and state changes → sounds (also tracks state while muted, so unmuting is clean)
        Play(_plays, w.Tick);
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
        UpdatePopups(delta);
        for (int p = 0; p < _merged.Length; p++)
        {
            if (_merged[p].Label is not Label3D m || _time < _merged[p].Until) continue;
            m.QueueFree();
            _merged[p] = (null, 0, 0f);
        }
    }

    /// <summary>
    /// interactions.md §16.4 readout step 2 and 4: the reaction's name in white, outlined in the triggering player's colour;
    /// a repeat of the same reaction inside the merge window becomes "×N" on the live popup; at most a few on screen (the
    /// oldest goes). 2P+: pips in the colours of the allies whose stacks were consumed (Flags bitmask) follow the name.
    /// </summary>
    private void ReactionPopup(World w, in SimEvent e)
    {
        int r = (int)e.Amount;
        if (r < 0 || r >= _content.Reactions.Count) return;
        ReactionPopupDef def = _def.ReactionPopup;
        int allies = e.Owner >= 0 ? e.Flags & ~(1 << e.Owner) : 0;
        foreach (Popup p in _popups)
            if (p.Reaction == r && w.Tick - p.Tick <= def.MergeFrames)
            {
                p.Count++;
                p.Tick = w.Tick;
                p.Born = _time;
                p.Name.Text = $"{_content.Reactions[r].Display.ToUpperInvariant()} ×{p.Count}";
                if (allies != 0 && p.Pips.Count == 0) AddPips(p, allies, def.MaxPips);
                Place(p);
                return;
            }
        while (_popups.Count >= def.MaxOnScreen) Remove(_popups[0]);
        Color outline = e.Owner >= 0 && e.Owner < WorldView.PlayerColors.Length ? WorldView.PlayerColors[e.Owner] : Colors.Black;
        Label3D name = MakeLabel(def.FontSize, Colors.White);
        name.OutlineModulate = outline;
        name.OutlineSize = 12;
        name.Text = _content.Reactions[r].Display.ToUpperInvariant();
        int lane = 0; // stack live popups in lanes so 4 at once never overlap
        while (_popups.Exists(q => q.Lane == lane)) lane++;
        var popup = new Popup { Name = name, Reaction = r, Tick = w.Tick, Born = _time, At = new Vector3(e.X, 2.4f, -e.Y), Lane = lane };
        if (allies != 0) AddPips(popup, allies, def.MaxPips);
        _popups.Add(popup);
        Place(popup);
    }

    private void AddPips(Popup p, int allies, int max)
    {
        for (int slot = 0; slot < SimConstants.MaxPlayers && p.Pips.Count < max; slot++)
        {
            if ((allies & (1 << slot)) == 0) continue;
            Label3D pip = MakeLabel(_def.ReactionPopup.FontSize, WorldView.PlayerColors[slot]);
            pip.Text = "●";
            pip.OutlineModulate = Colors.Black;
            p.Pips.Add(pip);
        }
    }

    /// <summary>Lay the name and its pips out on one line, centred on the reaction (billboards: offset in camera space).</summary>
    private static void Place(Popup p)
    {
        p.Name.Position = p.At;
        float px = p.Name.PixelSize * p.Name.FontSize;
        float half = p.Name.Text.Length * px * 0.32f, lane = p.Lane * p.Name.FontSize * 1.25f;
        p.Name.Offset = new Vector2(0f, lane);
        for (int i = 0; i < p.Pips.Count; i++)
        {
            p.Pips[i].Position = p.At;
            p.Pips[i].Offset = new Vector2((half + px * 0.4f + i * px * 0.75f) / p.Pips[i].PixelSize, lane);
        }
    }

    private void Remove(Popup p)
    {
        p.Name.QueueFree();
        foreach (Label3D pip in p.Pips) pip.QueueFree();
        _popups.Remove(p);
    }

    private void UpdatePopups(double delta)
    {
        double life = _def.ReactionPopup.Frames / (double)SimConstants.TickRate;
        for (int i = _popups.Count - 1; i >= 0; i--)
        {
            Popup p = _popups[i];
            float t = (float)((_time - p.Born) / life);
            if (t >= 1f) { Remove(p); continue; }
            float a = t < 0.7f ? 1f : 1f - (t - 0.7f) / 0.3f;
            if (!A11y.ReducedMotion) p.At += new Vector3(0f, 0.6f * (float)delta, 0f);
            p.Name.Modulate = Colors.White with { A = a };
            p.Name.OutlineModulate = p.Name.OutlineModulate with { A = a };
            foreach (Label3D pip in p.Pips) pip.Modulate = pip.Modulate with { A = a };
            Place(p);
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

    internal Label3D MakeLabel(int size, Color color)
    {
        var label = new Label3D
        {
            FontSize = (int)MathF.Round(size * Ui.Ui.TextScale), Modulate = color, OutlineSize = 6, Billboard = BaseMaterial3D.BillboardModeEnum.Enabled, // damage numbers follow the text size (§20.7.4)
            NoDepthTest = true, PixelSize = 0.02f, RenderPriority = 5,
        };
        _root.AddChild(label);
        return label;
    }

    private void Play(List<SoundPlay> plays, int frame)
    {
        if (Muted) return;
        foreach (SoundPlay p in plays) PlayOne(p, frame);
    }

    private void PlayOne(in SoundPlay p, int frame)
    {
        if (Muted || _streams[p.Cue] is not AudioStream stream) return;
        CueMix m = _map.Cues[p.Cue];
        CueMixer mixer = m.Ui ? _uiMixer : _mixer;
        // A busy mix, or a telegraph / player-hurt playing, ducks player hits and kills (C8, direction.md §3).
        bool duck = m.Duckable && (mixer.Busy(frame) > _def.DuckAboveVoices || mixer.HighestPriority(frame) >= _def.DuckUnderPriority);
        int voice = mixer.Play(p.Cue, p.Owner, m, frame, _cueFrames[p.Cue], out float repeat);
        if (voice < 0) return;
        AudioStreamPlayer player = (m.Ui ? _uiVoices : _voices)[voice];
        player.Stream = stream;
        player.VolumeDb = m.VolumeDb + (duck ? _def.DuckDb : 0f) + repeat;
        player.PitchScale = m.PitchJitter > 0f ? 1f + (float)(_jitter.NextDouble() * 2 - 1) * m.PitchJitter : 1f;
        player.Play();
    }

    private static (string Path, System.Threading.Tasks.Task<(FeedbackDef Def, byte[]?[] Rendered)> Work)? _prepared;

    /// <summary>
    /// Reads the cues and renders every synth recipe on worker threads, once per launch: call it early and the first
    /// <see cref="Feedback"/> only waits for what is left (half a second of work, and the menu scene has its own Feedback).
    /// </summary>
    public static System.Threading.Tasks.Task<(FeedbackDef Def, byte[]?[] Rendered)> Prepare()
    {
        string path = Path.Combine(ContentPaths.ContentRoot(), "base", "presentation", "feedback.json");
        if (_prepared is { } p && p.Path == path) return p.Work;
        var work = System.Threading.Tasks.Task.Run(() =>
        {
            FeedbackDef def = FeedbackDef.Load(path);
            var rendered = new byte[]?[def.Cues.Length];
            System.Threading.Tasks.Parallel.For(0, rendered.Length, c => rendered[c] = def.Cues[c].Synth is SynthDef recipe ? Pcm(recipe) : null);
            return (def, rendered);
        });
        _prepared = (path, work);
        return work;
    }

    private static byte[] Pcm(SynthDef def) => SfxSynth.Pcm16(SfxSynth.Render(def));

    /// <summary>A rendered recipe as a Godot stream (<see cref="SfxSynth"/>).</summary>
    private static AudioStreamWav Synth(byte[] pcm) =>
        new() { Format = AudioStreamWav.FormatEnum.Format16Bits, MixRate = SfxSynth.SampleRate, Stereo = false, Data = pcm };
}
