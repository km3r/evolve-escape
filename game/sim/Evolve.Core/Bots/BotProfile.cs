using System;

namespace Evolve.Core.Bots;

/// <summary>
/// How well a bot plays (difficulty.md "Human-strength baseline", playtest 2026-11-13 C1). <see cref="Perfect"/> is the
/// original bot: hand-aims every tick, dodges boss beams every time. The human profiles hand-aim in spells, aim with an
/// error, notice objectives late, dodge some telegraphs, keep a longer standoff and back off when hurt.
/// Every random draw is a hash of (run seed, slot, salt, time bucket), never a sim RNG stream, so bots stay a pure
/// function of the world state and runs stay replayable. Not modelled yet (difficulty.md v0 knobs): the objective notice
/// delay and the retarget delay (they need bot memory; the objective share stands in for both). Test tooling, not game content: values are tuned here against
/// the playtest bands in difficulty.md, then frozen as a version.
/// </summary>
public sealed record BotProfile
{
    public string Id { get; init; } = "perfect";

    /// <summary>Share of time the bot hand-aims at enemies (the rest is the aimed weapons' fallback).</summary>
    public float HandAimShare { get; init; } = 1f;
    /// <summary>Length of one hand-aim on/off draw. Long enough that the 12-tick aim grace doesn't hide the off spells.</summary>
    public int AimSpellTicks { get; init; } = 60;
    /// <summary>Share of time the bot hand-aims at an objective target (vents, terminals, the open core) once it has noticed it.</summary>
    public float ObjectiveAimShare { get; init; } = 1f;
    /// <summary>Aim error: a standard deviation in degrees, redrawn every <see cref="AimErrorTicks"/>, clamped at ±<see cref="AimErrorClampDeg"/>.</summary>
    public float AimErrorDeg { get; init; }
    public int AimErrorTicks { get; init; } = 12;
    public float AimErrorClampDeg { get; init; } = 20f;
    /// <summary>Chance to dash across a boss beam (one draw per beam).</summary>
    public float BeamDodgeChance { get; init; } = 1f;
    /// <summary>Chance to step out of any other telegraph that covers the bot (one draw per telegraph; 0 = never tries).</summary>
    public float TelegraphDodgeChance { get; init; }
    /// <summary>The bot reacts to a telegraph only this many ticks after it appears.</summary>
    public int ReactionTicks { get; init; }
    /// <summary>Standoff band as shares of the longest weapon range: closer than near backs off, farther than far walks in.</summary>
    public float StandoffNear { get; init; } = 0.35f;
    public float StandoffFar { get; init; } = 0.75f;
    /// <summary>Below this share of max HP the bot backs away from the nearest enemy (0 = never).</summary>
    public float RetreatBelowHp { get; init; }
    /// <summary>A hurt bot backs off only from what is inside its <see cref="KiteRadius"/>, and never from a Hold zone, nest or terminal
    /// that still needs it. False = it backs away for the rest of the wave, so an objective can stall for good: every bot
    /// before 2027-01 (docs/balance/2027-01-01-lockdown-and-stacking.md).</summary>
    public bool StaysInTheFight { get; init; }
    /// <summary>Kiting: enemies inside this radius push the bot away (weighted by closeness), with a pull back from the arena
    /// edge so it doesn't pin itself to a wall (0 = off: the original bots stand in the crowd and strafe).</summary>
    public float KiteRadius { get; init; }
    /// <summary>Chance (drawn every 15 ticks) to sidestep enemy bullets that would hit within 0.6 s (0 = never).</summary>
    public float BulletDodgeChance { get; init; }
    /// <summary>How strongly the bot keeps its planned move while kiting (0 = pure flight).</summary>
    public float KiteKeep { get; init; } = 0.4f;

    /// <summary>Chance (drawn every 30 ticks while the dash is ready) to dash out when enemies are within 3 u, as players do
    /// in a crowd (0 = only across boss beams: the bots before the item lab).</summary>
    public float DashChance { get; init; }

    /// <summary>Plans its steps ahead (<see cref="BotSteer"/>): where will I be when this lands? False = the bots before 2027-01.</summary>
    public bool LooksAhead { get; init; }
    /// <summary>With <see cref="LooksAhead"/>: chance (one draw every 30 ticks) to dash when no walk gets out of something in time.</summary>
    public float DashOutChance { get; init; }
    /// <summary>With <see cref="LooksAhead"/>: share of time (drawn every <see cref="AttentionTicks"/>) it minds its feet at all.
    /// The rest of the time it looks at its target or the crowd elsewhere and just walks on, as people do.</summary>
    public float Attention { get; init; } = 1f;
    public int AttentionTicks { get; init; } = 20;
    /// <summary>Share of enemies whose trick the bot knows (<see cref="BotMoves"/>): one draw per enemy.</summary>
    public float KnowsMoves { get; init; }

    /// <summary>Fight at arm's length when at least this share of the held weapons are melee strikes, as a melee player
    /// does: stay at the edge of their real reach and kite only what gets inside it (0 = never: every bot before the item lab
    /// keeps at least 4 u of range in mind and never uses a Bone Saw).</summary>
    public float BrawlShare { get; init; }

    /// <summary>How well it shops: the share of shop and pick decisions made at random (as the <c>random</c> policy makes
    /// them) instead of by its policy. Only the policies built on <see cref="BuildPolicy"/> read it. 0 = never slips. The
    /// values on the profiles are estimates (2027-01): nobody's shopping is on record yet.</summary>
    public float ShopSlips { get; init; }

    /// <summary>How far this bot's melee weapons reach when it should brawl; 0 = it doesn't.</summary>
    internal float BrawlReach(Simulation.World world, int p)
    {
        if (BrawlShare <= 0f || world.WeaponCount(p) == 0) return 0f;
        int melee = 0;
        float reach = 0f;
        for (int i = 0; i < world.WeaponCount(p); i++)
        {
            Content.WeaponDef w = world.Content.Weapon(world.WeaponId(p, i));
            // The tag registry says which deliveries are melee.
            if (!System.Array.Exists(w.Tags, t => world.Content.Tags.Def(t)?.Reach == "melee")) continue;
            melee++;
            reach = System.MathF.Max(reach, w.Stats.Range);
        }
        return melee >= BrawlShare * world.WeaponCount(p) ? reach : 0f;
    }

    /// <summary>True for the original bot: Fill keeps its exact old behaviour (golden hash, tests).</summary>
    public bool IsPerfect => Id == "perfect";

    public static readonly BotProfile Perfect = new();

    /// <summary>The <c>-v1</c> profiles are the bots every report before 2027-01 used. Kept to compare with; don't tune them.</summary>
    public static readonly BotProfile HumanNormalV1 = new()
    {
        Id = "human-normal-v1", HandAimShare = 0.35f, ObjectiveAimShare = 0.7f, AimErrorDeg = 7f,
        BeamDodgeChance = 0.6f, TelegraphDodgeChance = 0.5f, ReactionTicks = 18, StandoffNear = 0.5f, StandoffFar = 0.95f,
        RetreatBelowHp = 0.4f, KiteRadius = 5.0f, BulletDodgeChance = 0.6f,
    };
    public static readonly BotProfile NoviceV1 = new()
    {
        Id = "novice-v1", HandAimShare = 0.15f, ObjectiveAimShare = 0.5f, AimErrorDeg = 12f,
        BeamDodgeChance = 0.35f, TelegraphDodgeChance = 0.3f, ReactionTicks = 24, StandoffNear = 0.6f, StandoffFar = 1.0f,
        RetreatBelowHp = 0.5f, KiteRadius = 4.0f, BulletDodgeChance = 0.35f,
    };
    public static readonly BotProfile SkilledV1 = new()
    {
        Id = "skilled-v1", BeamDodgeChance = 1f, TelegraphDodgeChance = 0.95f, ReactionTicks = 8, RetreatBelowHp = 0.3f, KiteRadius = 5.5f, BulletDodgeChance = 0.9f,
    };

    /// <summary>A typical human on Normal (v0, difficulty.md): fitted against the 2026-11-13 playtest.</summary>
    public static readonly BotProfile HumanNormal = new()
    {
        Id = "human-normal", HandAimShare = 0.35f, ObjectiveAimShare = 0.7f, AimErrorDeg = 7f,
        BeamDodgeChance = 0.6f, TelegraphDodgeChance = 0.55f, ReactionTicks = 20, StandoffNear = 0.5f, StandoffFar = 0.95f,
        RetreatBelowHp = 0.4f, KiteRadius = 5.0f, BulletDodgeChance = 0.4f, LooksAhead = true, DashOutChance = 0.35f, Attention = 0.35f, KnowsMoves = 0.5f,
        StaysInTheFight = true, BrawlShare = 0.5f, ShopSlips = 0.15f,
    };

    /// <summary>A new player (the Easy anchor).</summary>
    public static readonly BotProfile Novice = new()
    {
        Id = "novice", HandAimShare = 0.15f, ObjectiveAimShare = 0.5f, AimErrorDeg = 12f,
        BeamDodgeChance = 0.35f, TelegraphDodgeChance = 0.35f, ReactionTicks = 26, StandoffNear = 0.6f, StandoffFar = 1.0f,
        RetreatBelowHp = 0.5f, KiteRadius = 4.0f, BulletDodgeChance = 0.25f, LooksAhead = true, DashOutChance = 0.15f, Attention = 0.2f, KnowsMoves = 0.2f,
        StaysInTheFight = true, BrawlShare = 0.5f, ShopSlips = 0.3f,
    };

    /// <summary>A strong player (the Hard anchor): aims by hand most of the time, a few degrees off, reacts in a quarter of a second.</summary>
    public static readonly BotProfile Skilled = new()
    {
        Id = "skilled", HandAimShare = 0.8f, AimErrorDeg = 5f, AimErrorClampDeg = 15f,
        BeamDodgeChance = 0.9f, TelegraphDodgeChance = 0.8f, ReactionTicks = 16, RetreatBelowHp = 0.3f, KiteRadius = 5.5f, BulletDodgeChance = 0.6f,
        LooksAhead = true, DashOutChance = 0.6f, Attention = 0.6f, KnowsMoves = 0.9f,
        StaysInTheFight = true, BrawlShare = 0.5f, ShopSlips = 0.05f,
    };

    /// <summary>An average player who aims more by hand and dashes out of a crowd: a melee specialist.</summary>
    public static readonly BotProfile Brawler = HumanNormal with { Id = "brawler", DashChance = 0.3f, HandAimShare = 0.7f };

    public static BotProfile ByName(string name) => name switch
    {
        "perfect" => Perfect,
        "human-normal" or "human" => HumanNormal,
        "novice" => Novice,
        "skilled" => Skilled,
        "brawler" => Brawler,
        "skilled-v1" => SkilledV1,
        "human-normal-v1" => HumanNormalV1,
        "novice-v1" => NoviceV1,
        _ => throw new ArgumentException($"unknown bot profile '{name}' (perfect, skilled, human-normal, novice, brawler, and the older skilled-v1, human-normal-v1, novice-v1)"),
    };

    /// <summary>A copy with some knobs changed ("HandAimShare=0.5,KiteRadius=3"): for fitting the profile from the runner.</summary>
    public static BotProfile With(BotProfile baseProfile, string knobs)
    {
        BotProfile copy = baseProfile with { Id = baseProfile.Id == "perfect" ? "custom" : baseProfile.Id };
        foreach (string kv in knobs.Split(',', StringSplitOptions.RemoveEmptyEntries))
        {
            string[] pair = kv.Split('=', 2);
            System.Reflection.PropertyInfo prop = typeof(BotProfile).GetProperty(pair[0])
                ?? throw new ArgumentException($"unknown bot knob '{pair[0]}'");
            object value = prop.PropertyType == typeof(bool) ? bool.Parse(pair[1]) : prop.PropertyType == typeof(int)
                ? (object)int.Parse(pair[1], System.Globalization.CultureInfo.InvariantCulture)
                : float.Parse(pair[1], System.Globalization.CultureInfo.InvariantCulture);
            prop.SetValue(copy, value);
        }
        return copy;
    }

    /// <summary>A uniform draw in [0, 1) from (seed, slot, salt, bucket).</summary>
    internal static float Draw(ulong seed, int slot, ulong salt, long bucket)
    {
        ulong z = seed * 0x9E3779B97F4A7C15UL ^ (ulong)slot * 0xBF58476D1CE4E5B9UL ^ salt * 0x94D049BB133111EBUL ^ (ulong)bucket;
        z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
        z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
        z ^= z >> 31;
        return (z >> 40) / (float)(1UL << 24);
    }
}
