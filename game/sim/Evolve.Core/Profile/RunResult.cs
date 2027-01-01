using System.Collections.Generic;
using Evolve.Core.Simulation;

namespace Evolve.Core.Profile;

/// <summary>
/// What a run produced, for the profile (M4 Issue 3; meta-unlocks.md §4): built by the sim at the run's end
/// (<see cref="World.BuildRunResult"/>), then the client sets the flags only it knows (<see cref="Scenario"/>,
/// <see cref="Abandoned"/>). <see cref="ProfileRules.Apply"/> turns it into profile changes; it never reads the world.
/// </summary>
public sealed record RunResult
{
    public required string Run { get; init; }
    public required ulong Seed { get; init; }
    public required int PlayerCount { get; init; }
    /// <summary>The difficulty ID; null until the <c>difficulties</c> registry arrives (M4 Issue 4).</summary>
    public string? Difficulty { get; init; }
    public required RunOutcome Outcome { get; init; }
    /// <summary>Run time in ticks (breaks included).</summary>
    public required int Ticks { get; init; }
    /// <summary>Each player's character ID (null: no character), by slot.</summary>
    public required string?[] Characters { get; init; }
    /// <summary>Every slot of the run in order, reached or not.</summary>
    public required SlotRecord[] Slots { get; init; }
    /// <summary>The sim version that played it (<see cref="SimConstants.SimVersion"/>), for the run history.</summary>
    public int SimVersion { get; init; } = SimConstants.SimVersion;
    /// <summary>The build that played it, set by the session (<see cref="Replay.RunSession.BuildRunResult"/>); null = unknown.</summary>
    public string? Build { get; init; }

    /// <summary>A playtest scenario (Q-107 (a)): the profile doesn't change.</summary>
    public bool Scenario { get; init; }
    /// <summary>A debug console line ran during the run (god, give, set …): the profile doesn't change.</summary>
    public bool Tainted { get; init; }
    /// <summary>The team quit before the run ended: no outcome bonus and no lost-run floor (meta-unlocks.md §2).</summary>
    public bool Abandoned { get; init; }
}

/// <summary>One slot of the run: what it played and how it ended, plus each player's build when it ended. <see cref="Boss"/>:
/// its slot role's <c>boss</c> flag (<c>registries/roles.json</c>, N1 Issue 10), written when the result is built.</summary>
public sealed record SlotRecord(string Wave, string? Role, SlotResult Result, int Branch, int Ticks, PlayerBuild[] Players, bool Boss = false);

/// <summary>A player's build at a slot's wave end (the build can't change during a fight). Empty before the slot ends.</summary>
public sealed record PlayerBuild(int Slot, string? Character, bool Up, IReadOnlyDictionary<string, int> StrainCounts, WeaponRecord[] Weapons)
{
    /// <summary>
    /// The set bonuses the player held, as <c>&lt;strain tag&gt;#&lt;count&gt;</c> (<c>strain:neural#2</c>), written from the
    /// same sim state that grants the bonus (G09, G20), so a challenge's text and its check can't drift. Sorted.
    /// </summary>
    public string[] ActiveSets { get; init; } = [];
    /// <summary>Unspent currency when the wave had ended and paid its bonuses (0 for a lost run's last wave).</summary>
    public int Currency { get; init; }
    /// <summary>The tags every weapon they held has (<c>family:melee</c> = melee only). Sorted.</summary>
    public string[] SharedWeaponTags { get; init; } = [];
}

public sealed record WeaponRecord(string Id, int Tier);
