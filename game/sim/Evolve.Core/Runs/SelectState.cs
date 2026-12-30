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

    /// <param name="unlocked">Characters the profile can play (<see cref="Profile.UnlockRules.Available(ContentSet, IEnumerable{string})"/>); null = those that start unlocked.</param>
    /// <param name="launchSeconds">Countdown from "all ready" to the run (ui-ux §6.1: 2–4 s, proposal 3).</param>
    /// <param name="openSteps">The ladder's open steps (<see cref="Profile.LadderRules.Open"/>); null = every difficulty.</param>
    public SelectState(ContentSet content, IEnumerable<string>? unlocked = null, float launchSeconds = 3f, int seed = 1, IReadOnlyCollection<string>? openSteps = null)
    {
        Roster = content.CharacterList;
        if (Roster.Count == 0) throw new InvalidOperationException("no characters in content");
        _unlocked = new HashSet<string>(unlocked ?? Roster.Where(c => content.StartsUnlocked(c.Id)).Select(c => c.Id), StringComparer.Ordinal);
        if (!Roster.Any(c => _unlocked.Contains(c.Id))) throw new InvalidOperationException("no unlocked characters");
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
        int[] playable = [.. Enumerable.Range(0, Roster.Count).Where(i => !IsLocked(Roster[i]))]; // never start on a locked one
        _cursor[slot] = playable[slot % playable.Length];
        Cancel($"P{slot + 1} joined");
        return slot;
    }

    /// <summary>A slot leaves; later slots move down one (live compaction, §6.9). Returns false if it wasn't joined.</summary>
    public bool Leave(int slot)
    {
        if (!_joined[slot]) return false;
        for (int p = slot; p < SimConstants.MaxPlayers - 1; p++)
        {
            _joined[p] = _joined[p + 1];
            _ready[p] = _ready[p + 1];
            _cursor[p] = _cursor[p + 1];
            _pick[p] = _pick[p + 1];
        }
        int last = SimConstants.MaxPlayers - 1;
        (_joined[last], _ready[last], _cursor[last], _pick[last]) = (false, false, 0, null);
        Cancel($"P{slot + 1} left");
        return true;
    }

    /// <summary>Move the roster cursor (wraps: the roster is a ring). Ignored while ready.</summary>
    public void Move(int slot, int direction)
    {
        if (!_joined[slot] || _ready[slot] || direction == 0) return;
        _cursor[slot] = ((_cursor[slot] + Math.Sign(direction)) % Entries + Entries) % Entries;
    }

    /// <summary>Ready on the hovered character (Random picks an unlocked one at once). Locked characters are refused.</summary>
    public ActionResult Confirm(int slot)
    {
        if (!_joined[slot]) return ActionResult.Fail("not joined");
        if (_ready[slot]) return ActionResult.Fail("already ready");
        string id;
        if (_cursor[slot] == RandomIndex)
        {
            var open = Roster.Where(c => !IsLocked(c)).ToList();
            id = open[_rng.Next(open.Count)].Id;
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

    private void Cancel(string? notice)
    {
        if (notice != null) Notice = notice;
        Countdown = AllReady ? LaunchSeconds : -1f; // a change restarts a running countdown; a not-ready team has none
    }
}
