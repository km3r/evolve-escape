using System;
using System.Collections.Generic;
using System.Linq;
using Evolve.Core.Content;
using Evolve.Core.Simulation;

namespace Evolve.Core.Runs;

/// <summary>
/// Character select before a run (engine-free; the client feeds it menu input). Every joined player moves a cursor over
/// the unlocked characters and confirms; the run starts when all are ready. Duplicates are allowed (characters.md).
/// </summary>
public sealed class CharacterSelect
{
    private readonly int[] _cursor = new int[SimConstants.MaxPlayers];
    private readonly bool[] _ready = new bool[SimConstants.MaxPlayers];

    public CharacterSelect(ContentSet content, int players)
    {
        if (players is < 1 or > SimConstants.MaxPlayers) throw new ArgumentOutOfRangeException(nameof(players));
        Choices = content.CharacterList.Where(c => content.StartsUnlocked(c.Id)).ToArray();
        if (Choices.Count == 0) throw new InvalidOperationException("no unlocked characters in content");
        Players = players;
    }

    /// <summary>Unlocked characters, in content order (sorted by ID).</summary>
    public IReadOnlyList<CharacterDef> Choices { get; }
    public int Players { get; }

    public CharacterDef Current(int slot) => Choices[_cursor[slot]];
    public bool IsReady(int slot) => _ready[slot];
    public bool AllReady => Enumerable.Range(0, Players).All(p => _ready[p]);

    /// <summary>Move the cursor (wraps). Ignored once the player is ready.</summary>
    public void Move(int slot, int direction)
    {
        if (slot >= Players || _ready[slot] || direction == 0) return;
        _cursor[slot] = ((_cursor[slot] + Math.Sign(direction)) % Choices.Count + Choices.Count) % Choices.Count;
    }

    public void Confirm(int slot)
    {
        if (slot < Players) _ready[slot] = true;
    }

    /// <summary>Un-ready. Returns false when the player wasn't ready (the client may then go back to joining).</summary>
    public bool Back(int slot)
    {
        if (slot >= Players || !_ready[slot]) return false;
        _ready[slot] = false;
        return true;
    }

    /// <summary>The picked character IDs, one per player slot.</summary>
    public string[] Picks => Enumerable.Range(0, Players).Select(p => Current(p).Id).ToArray();
}
