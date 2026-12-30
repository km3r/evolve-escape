using System;
using System.Collections.Generic;
using System.Linq;
using Evolve.Core.Content;
using Evolve.Core.Simulation;

namespace Evolve.Core.Runs;

/// <summary>
/// The live character select screen (ui-ux.md §6, Q-089/Q-090 decided): one shared roster (every character, locked ones
/// included, then Random), up to four joined slots that join and leave live and stay compact (the colour you see is the
/// colour you play), and a launch countdown that starts once every joined player is ready. Any change cancels it.
/// Engine-free so it can be tested; the client maps devices to slots.
/// </summary>
public sealed class SelectState
{
    private readonly bool[] _joined = new bool[SimConstants.MaxPlayers];
    private readonly bool[] _ready = new bool[SimConstants.MaxPlayers];
    private readonly int[] _cursor = new int[SimConstants.MaxPlayers];
    private readonly string?[] _pick = new string?[SimConstants.MaxPlayers];
    private readonly Random _rng;
    private readonly HashSet<string> _unlocked;
    private readonly ContentSet _content;
    private readonly HashSet<string> _weapons;
    /// <summary>Each slot's chosen start per character (an option index), so browsing away and back keeps it.</summary>
    private readonly Dictionary<string, int>[] _start = [new(), new(), new(), new()];
    private readonly Dictionary<string, IReadOnlyList<string>> _options = new(StringComparer.Ordinal);

    /// <param name="weapons">Weapons the profile has, for the choice of a start (<see cref="StartRules"/>); null = all that start unlocked.</param>
    /// <param name="unlocked">Characters the profile can play (<see cref="Profile.UnlockRules.Available(ContentSet, IEnumerable{string})"/>); null = those that start unlocked.</param>
    /// <param name="launchSeconds">Countdown from "all ready" to the run (ui-ux §6.1: 2–4 s, proposal 3).</param>
    /// <param name="openSteps">The ladder's open steps (<see cref="Profile.LadderRules.Open"/>); null = every difficulty.</param>
    public SelectState(ContentSet content, IEnumerable<string>? unlocked = null, float launchSeconds = 3f, int seed = 1, IReadOnlyCollection<string>? openSteps = null, IEnumerable<string>? weapons = null)
    {
        Roster = content.CharacterList;
        if (Roster.Count == 0) throw new InvalidOperationException("no characters in content");
        _unlocked = new HashSet<string>(unlocked ?? Roster.Where(c => content.StartsUnlocked(c.Id)).Select(c => c.Id), StringComparer.Ordinal);
        if (!Roster.Any(c => _unlocked.Contains(c.Id))) throw new InvalidOperationException("no unlocked characters");
        _content = content;
        _weapons = new HashSet<string>(weapons ?? content.WeaponList.Where(w => content.StartsUnlocked(w.Id)).Select(w => w.Id), StringComparer.Ordinal);
        LaunchSeconds = launchSeconds;
        _rng = new Random(seed);
        Difficulties = content.Difficulties;
        _openSteps = openSteps;
        _difficulty = Math.Max(0, Array.IndexOf([.. Difficulties], content.DefaultDifficulty));
        while (_difficulty > 0 && !IsStepOpen(Difficulties[_difficulty])) _difficulty--; // the first step is always open
    }

    /// <summary>Every character, in content order. The roster has one more entry after these: Random (<see cref="RandomIndex"/>).</summary>
    public IReadOnlyList<CharacterDef> Roster { get; }
    public int RandomIndex => Roster.Count;
    public int Entries => Roster.Count + 1;
    public float LaunchSeconds { get; }

    private int _difficulty;
    private readonly IReadOnlyCollection<string>? _openSteps;

    /// <summary>Whether the team may play this step of the ladder yet (Q-230).</summary>
    public bool IsStepOpen(DifficultyDef d) => _openSteps == null || _openSteps.Contains(d.Id);

    /// <summary>The first closed step, or null when all are open: beat the one before it.</summary>
    public DifficultyDef? NextClosed => Difficulties.FirstOrDefault(d => !IsStepOpen(d));

    /// <summary>The difficulties to pick from (registry order: <c>order</c>, ties by ID; add-on entries included).</summary>
    public IReadOnlyList<DifficultyDef> Difficulties { get; }

    /// <summary>The shared run setting (ui-ux §20.2): the picked difficulty, or null when no registry is loaded.</summary>
    public DifficultyDef? CurrentDifficulty => Difficulties.Count > 0 ? Difficulties[_difficulty] : null;

    /// <summary>The picked difficulty's ID for <see cref="WorldSetup.Difficulty"/> (null = the default / none).</summary>
    public string? DifficultyId => CurrentDifficulty?.Id;

    /// <summary>The picked difficulty's name in caps, as select shows it ("NORMAL").</summary>
    public string Difficulty => (CurrentDifficulty?.Display ?? "Normal").ToUpperInvariant();

    /// <summary>The picked difficulty's one line (data).</summary>
    public string DifficultyDescription => CurrentDifficulty?.Description ?? "";

    /// <summary>True when the difficulty can step that way (the list doesn't wrap).</summary>
    public bool CanStepDifficulty(int direction) =>
        Difficulties.Count > 0 && _difficulty + Math.Sign(direction) is int i && i >= 0 && i < Difficulties.Count && direction != 0 && IsStepOpen(Difficulties[i]);

    /// <summary>Seconds left in the launch countdown, or a negative number when not counting.</summary>
    public float Countdown { get; private set; } = -1f;
    public bool Launching => Countdown >= 0f;

    /// <summary>The last thing that happened, for a toast ("■ P3 joined", "Locked"); cleared by the client.</summary>
    public string? Notice { get; set; }

    public int Players => _joined.Count(j => j);
    public bool IsJoined(int slot) => _joined[slot];
    public bool IsReady(int slot) => _ready[slot];
    public int Cursor(int slot) => _cursor[slot];
    public bool IsLocked(CharacterDef c) => !_unlocked.Contains(c.Id);
    public bool AllReady => Players > 0 && Enumerable.Range(0, SimConstants.MaxPlayers).All(p => !_joined[p] || _ready[p]);

    /// <summary>The character a slot shows: its pick once ready, else the hovered one (null while hovering Random).</summary>
    public CharacterDef? Shown(int slot) =>
        _pick[slot] is string id ? Roster.First(c => c.Id == id) : _cursor[slot] < Roster.Count ? Roster[_cursor[slot]] : null;

    /// <summary>The weapons the slot's shown character can start with, its own first (empty: Random or a locked character).</summary>
    public IReadOnlyList<string> StartOptions(int slot) => Shown(slot) is CharacterDef c && !IsLocked(c) ? OptionsFor(c) : [];

    /// <summary>The start the slot has now, as an index into <see cref="StartOptions"/> (0 = the character's own).</summary>
    public int StartIndex(int slot) => Shown(slot) is CharacterDef c ? _start[slot].GetValueOrDefault(c.Id) : 0;

    private IReadOnlyList<string> OptionsFor(CharacterDef c) =>
        _options.TryGetValue(c.Id, out IReadOnlyList<string>? o) ? o : _options[c.Id] = StartRules.Options(_content, c, _weapons);

    /// <summary>Next or previous starting weapon (wraps). False while ready, or when there is nothing to choose.</summary>
    public bool StepStart(int slot, int direction)
    {
        if (!_joined[slot] || _ready[slot] || direction == 0 || StartOptions(slot) is not { Count: > 1 } o) return false;
        _start[slot][Shown(slot)!.Id] = (StartIndex(slot) + Math.Sign(direction) + o.Count) % o.Count;
        return true;
    }

    /// <summary>Choose a start by weapon ID for the shown character (the same team again). False when it isn't one of its options.</summary>
    public bool SetStart(int slot, string weapon)
    {
        IReadOnlyList<string> o = StartOptions(slot);
        for (int i = 0; i < o.Count; i++)
            if (o[i] == weapon && !_ready[slot]) { _start[slot][Shown(slot)!.Id] = i; return true; }
        return false;
    }

    /// <summary>Join the lowest free slot. Returns the slot, or -1 when four have joined.</summary>
    public int Join()
    {
        int slot = Array.IndexOf(_joined, false);
        if (slot < 0)
        {
            Notice = "4 players max";
            return -1;
        }
        _joined[slot] = true;
        _ready[slot] = false;
        _pick[slot] = null;
        _start[slot].Clear();
        int[] playable = [.. Enumerable.Range(0, Roster.Count).Where(i => !IsLocked(Roster[i]))]; // never start on a locked one
        _cursor[slot] = playable[slot % playable.Length];
        Cancel($"P{slot + 1} joined");
        return slot;
    }

    /// <summary>A slot leaves; later slots move down one (live compaction, §6.9). Returns false if it wasn't joined.</summary>
    public bool Leave(int slot)
    {
        if (!_joined[slot]) return false;
        Dictionary<string, int> freed = _start[slot];
        for (int p = slot; p < SimConstants.MaxPlayers - 1; p++)
        {
            _start[p] = _start[p + 1];
            _joined[p] = _joined[p + 1];
            _ready[p] = _ready[p + 1];
            _cursor[p] = _cursor[p + 1];
            _pick[p] = _pick[p + 1];
        }
        int last = SimConstants.MaxPlayers - 1;
        (_joined[last], _ready[last], _cursor[last], _pick[last]) = (false, false, 0, null);
        (_start[last] = freed).Clear();
        Cancel($"P{slot + 1} left");
        return true;
    }

    /// <summary>Move the roster cursor (wraps: the roster is a ring). Ignored while ready.</summary>
    public void Move(int slot, int direction)
    {
        if (!_joined[slot] || _ready[slot] || direction == 0) return;
        _cursor[slot] = ((_cursor[slot] + Math.Sign(direction)) % Entries + Entries) % Entries;
    }

    /// <summary>Ready on the hovered character (Random picks an unlocked one and one of its starts at once). Locked characters are refused.</summary>
    public ActionResult Confirm(int slot)
    {
        if (!_joined[slot]) return ActionResult.Fail("not joined");
        if (_ready[slot]) return ActionResult.Fail("already ready");
        string id;
        if (_cursor[slot] == RandomIndex)
        {
            var open = Roster.Where(c => !IsLocked(c)).ToList();
            CharacterDef c = open[_rng.Next(open.Count)];
            id = c.Id;
            _start[slot][id] = _rng.Next(OptionsFor(c).Count);
        }
        else
        {
            CharacterDef c = Roster[_cursor[slot]];
            if (IsLocked(c)) return ActionResult.Fail("Locked");
            id = c.Id;
        }
        _pick[slot] = id;
        _ready[slot] = true;
        if (AllReady) Countdown = LaunchSeconds;
        return ActionResult.Done;
    }

    /// <summary>Un-ready. Returns false when the slot wasn't ready (Back then means "close" or "leave" to the client).</summary>
    public bool Back(int slot)
    {
        if (!_joined[slot] || !_ready[slot]) return false;
        _ready[slot] = false;
        _pick[slot] = null;
        Cancel(null);
        return true;
    }

    /// <summary>Step the shared difficulty left or right (no wrap). Any change is named and restarts a countdown.</summary>
    public bool StepDifficulty(int direction, int bySlot)
    {
        if (!CanStepDifficulty(direction)) return false;
        _difficulty += Math.Sign(direction);
        Cancel($"P{bySlot + 1} set {Difficulty}");
        return true;
    }

    /// <summary>Set the shared difficulty by ID (the last one used, retry). False when it isn't loaded (an add-on was removed).</summary>
    public bool SetDifficulty(string id, int bySlot = -1)
    {
        int i = -1;
        for (int k = 0; k < Difficulties.Count; k++) if (Difficulties[k].Id == id) i = k;
        if (i < 0 || !IsStepOpen(Difficulties[i])) return false;
        if (i == _difficulty) return true;
        _difficulty = i;
        Cancel(bySlot >= 0 ? $"P{bySlot + 1} set {Difficulty}" : null);
        return true;
    }

    /// <summary>1P only: skip the countdown (A again).</summary>
    public bool SkipCountdown()
    {
        if (!Launching || Players != 1) return false;
        Countdown = 0f;
        return true;
    }

    /// <summary>Advance the countdown. Returns true on the frame the run should start.</summary>
    public bool Tick(float seconds)
    {
        if (!Launching) return false;
        if (!AllReady)
        {
            Countdown = -1f;
            return false;
        }
        Countdown = MathF.Max(0f, Countdown - seconds);
        return Countdown <= 0f;
    }

    /// <summary>The picked character IDs for joined slots 0..n-1 (call once <see cref="AllReady"/>).</summary>
    public string[] Picks => Enumerable.Range(0, Players).Select(p => _pick[p] ?? Shown(p)?.Id ?? Roster[0].Id).ToArray();

    /// <summary>The chosen starting weapons for joined slots 0..n-1, for <see cref="WorldSetup.PlayerWeapons"/>: "" = the character's own start.</summary>
    public string[] StartPicks => Enumerable.Range(0, Players).Select(p => StartIndex(p) is > 0 and int i ? StartOptions(p)[i] : "").ToArray();

    private void Cancel(string? notice)
    {
        if (notice != null) Notice = notice;
        Countdown = AllReady ? LaunchSeconds : -1f; // a change restarts a running countdown; a not-ready team has none
    }
}
