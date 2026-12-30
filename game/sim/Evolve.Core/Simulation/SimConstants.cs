namespace Evolve.Core.Simulation;

/// <summary>Fixed simulation constants. Everything tunable lives in content data instead (ADR-0003).</summary>
public static class SimConstants
{
    /// <summary>
    /// The sim's behaviour version, stored in every replay (M4 Issue 2). Bump it in the commit that changes the golden hash
    /// on purpose, so an older replay reports "the sim changed" instead of a bare mismatch. A pure refactor keeps it.
    /// 2 (M4 Issue 12): every aimed condition reads the hit's origin flag (G16), so older replays with hand-aimed
    /// projectiles, lobs, zones or mines in flight while the stick went idle can differ (the golden hash didn't change).
    /// 3 (Q-140, 2026-11-16): shop affinity / explore / pity and mutation-offer weighting / pity change offer rolls.
    /// 4 (N1 Issue 23, Q-165 (b)): aimed cones fire a narrow jet on fallback (fallbackHalfAngleDegrees / fallbackTargets) and
    /// fallback lobs follow the lock with the line-of-sight rule (fallbackNeedsSight).
    /// 5 (Q-180 (a), 2026-12-14): SimMath is a deterministic software implementation (same bits on Windows and Linux);
    /// trig and the other covered functions differ from the old MathF/Math results in the last bit, so every hash moved.
    /// 6 (N1 Issue 24): elements pass 1: the reaction base floor, corrode's per-stack Weaken and the element-complement
    /// shop affinity (base data turns them on; the frozen M6 fixture goldens are unchanged).
    /// 7 (N1 Issue 9): both bosses are data patterns (the Lockdown AI with a director); their state lives in the pattern, so
    /// the boss goldens moved once (the fights play the same, seed for seed, as the frozen legacy baselines).
    /// 8 (2026-12-22 melee pass): lifesteal works (it was a stat nothing read), and weapons can change stats while held.
    /// 9 (2026-12-23): Luck changes offer rolls and heal drops (it was a stat nothing read); stat/lifesteal-rate lifts the lifesteal cap.
    /// 10 (2026-12-23): weapon knockback (Sledge, Riot Shield), and elites with the first trait resist pushes like the rest.
    /// 11 (2026-12-23): weapon effects can grow with the weapon's level, and an auto weapon can have a second auto part (Rot Grinder).
    /// 12 (2026-12-23): Spitter, Slammer and Stalker in the Biome 1 waves; enemy pools share one damage timer per player.
    /// 13 (2026-12-23): Biome 2: underground enemies, enemy healing, regenerating elites, attack-token groups.
    /// 14 (2026-12-23): Biome 2 step 2: arena features on a timetable, pits, revive markers off arena hazards, enemies that split.
    /// 15 (2026-12-23): Specimen Zero and the Hive Node: spawners that own their children, floor that floods and sinks, dry-floor markers.
    /// 16 (2026-12-23): the Snare Vine's leash, plants that grow on open floor, and the heal and revive charge on arriving in Biome 2.
    /// 17 (2026-12-23): bosses that share a fight (The Brood): a kill window, a rage, one big attack at a time. One-boss fights are unchanged.
    /// 18 (2026-12-25): a leash ends the moment its player goes out or leaves. An implant you have installed isn't offered again.
    /// 19 (2026-12-25): Q-193: hit-time bonuses, pulses, implants that fit your weapons, Mk II upgrades.
    /// 20 (2026-12-29): the Long Lift's engine waves: enemies that slow the lift, leaps over low things, two sides at once for teams; open edges and the girder; enemies that sit on an objective's spot; bosses that dock (the Foreman), bosses in shared stages and their hook (the Retriever). Other waves are unchanged.
    /// </summary>
    public const int SimVersion = 20;

    /// <summary>Gameplay ticks per second. The client renders at any rate and interpolates.</summary>
    public const int TickRate = 60;

    /// <summary>Seconds per tick.</summary>
    public const float TickSeconds = 1f / TickRate;

    /// <summary>Player slots. The sim always has four, filled by people or bots (PRD: four slots from M0).</summary>
    public const int MaxPlayers = 4;
}
