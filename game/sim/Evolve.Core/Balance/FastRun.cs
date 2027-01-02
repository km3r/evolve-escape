using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Evolve.Core.Bots;
using Evolve.Core.Content;
using Evolve.Core.Replay;
using Evolve.Core.Runs;
using Evolve.Core.Simulation;

namespace Evolve.Core.Balance;

/// <summary>What one player earns in each wave of a step (run slot by run slot), averaged over real bot runs.</summary>
public sealed record RunIncome(double[] Currency, double[] Xp)
{
    /// <summary>Play real runs in god mode, so every run reaches the end, and write down what each wave pays.</summary>
    public static RunIncome Measure(ContentSet content, BotRunOptions o)
    {
        int slots = content.RunSlotCount(o.Run!);
        double[] money = new double[slots], xp = new double[slots];
        var times = new int[slots];
        BotRunner.Run(content, o with
        {
            God = true, BudgetMsPerTick = 1e9,
            Observer = session =>
            {
                World w = session.World;
                int open = -1;
                double money0 = 0, xp0 = 0;
                double Money() => Enumerable.Range(0, o.Players).Average(w.CurrencyEarned);
                double Xp() => Enumerable.Range(0, o.Players).Average(p => w.XpEarned(p));
                return () =>
                {
                    if (w.Run is not RunView r) return;
                    if (r.Phase == RunPhase.Wave && open != r.WaveIndex) (open, money0, xp0) = (r.WaveIndex, Money(), Xp());
                    else if (r.Phase != RunPhase.Wave && open >= 0)
                    {
                        // The wave's own end is in this tick (its bonus counts); the break's sales are not yet.
                        lock (times) { money[open] += Money() - money0; xp[open] += Xp() - xp0; times[open]++; }
                        open = -1;
                    }
                };
            },
        });
        for (int i = 0; i < slots; i++) { money[i] /= Math.Max(1, times[i]); xp[i] /= Math.Max(1, times[i]); }
        return new RunIncome(money, xp);
    }
}

/// <summary>
/// A run without the fights: every wave is won at once and pays what it pays on average, and every break is played for real,
/// with the game's own shop, level-up offers, locks, rerolls, prices and fusions. Tens of times faster than a run, and
/// a build that comes out of it is by definition one the game really offered.
/// Left out: items that pay money for fighting, a run that ends early, and trades.
/// </summary>
public static class FastRun
{
    /// <summary>Play one seed up to the start of wave <paramref name="until"/> (0-based; the shops before it are done). Null: the last wave.</summary>
    public static World Play(ContentSet content, BotRunOptions o, ulong seed, IReadOnlyList<IBotPolicy> team, RunIncome income, Dictionary<string, int>? log = null, int? until = null)
    {
        var session = new RunSession(content, BotRunner.SetupFor(content, o, seed));
        World w = session.World;
        w.ExplainHits = false;
        int last = until ?? content.RunSlotCount(o.Run!) - 1;
        var idle = new PlayerCommand[SimConstants.MaxPlayers];
        for (int guard = 0; guard < 200_000 && w.Run is RunView r && r.Phase is RunPhase.Wave or RunPhase.Break; guard++)
        {
            if (w.InBreak)
            {
                BotBreak.Act(session, log: log, policies: team, skill: o.ProfileOf);
                w.Step(idle);
                continue;
            }
            int at = w.Run!.Value.WaveIndex;
            if (at >= last) return w;
            int[] before = [.. Enumerable.Range(0, o.Players).Select(w.CurrencyEarned)];
            for (int p = 0; p < o.Players; p++) w.GiveXp(p, (float)income.Xp[at]);
            if (!w.EndWaveNow(true)) throw new InvalidOperationException($"wave {at + 1} can't be won");
            for (int p = 0; p < o.Players; p++) w.AddCurrency(p, Math.Max(0, (int)Math.Round(income.Currency[at]) - (w.CurrencyEarned(p) - before[p])));
        }
        throw new InvalidOperationException($"seed {seed}: the run without fights never reached its last wave");
    }
}

/// <summary>Everything one player holds: what it takes to put the same build into another world.</summary>
public sealed record HeldBuild(string Character, string[] Weapons, string[] Items, string[] Mutations, ModifierDef[] Stats, int Level, int Money)
{
    public static HeldBuild Of(World w, int p) => new(w.Character(p)!.Id, [.. Enumerable.Range(0, w.WeaponCount(p)).Select(i => $"{w.WeaponId(p, i)}@{w.WeaponAt(p, i).Tier}")],
        [.. w.Items(p)], [.. w.Mutations(p)], [.. w.StatPicks(p).Select(x => x.Modifier)], w.Level(p), w.Currency(p));

    /// <summary>How many of a piece it holds (a weapon counts at any tier; a stat by its picks).</summary>
    public int Count(string id) => id.StartsWith("weapon/", StringComparison.Ordinal) ? Weapons.Count(x => x.Split('@')[0] == id)
        : id.StartsWith("stat/", StringComparison.Ordinal) ? Stats.Count(x => x.Stat == id) : Items.Count(x => x == id) + Mutations.Count(x => x == id);

    public HeldBuild Without(string id) => this with
    {
        Weapons = [.. Weapons.Where(x => x.Split('@')[0] != id)], Items = [.. Items.Where(x => x != id)], Mutations = [.. Mutations.Where(x => x != id)], Stats = [.. Stats.Where(x => x.Stat != id)],
    };

    /// <summary>At most <paramref name="copies"/> of every item.</summary>
    public HeldBuild Capped(int copies)
    {
        var n = new Dictionary<string, int>(StringComparer.Ordinal);
        return this with { Items = [.. Items.Where(x => (n[x] = n.GetValueOrDefault(x) + 1) <= copies)] };
    }

    public void Give(World w, int p)
    {
        while (w.WeaponCount(p) > 0) w.RemoveWeapon(p, 0);
        while (w.Level(p) < Level) w.GiveXp(p, w.XpToNext(p) - w.Xp(p) + 1e-3f); // some pieces count levels and money; the picks stay untaken
        w.AddCurrency(p, Money - w.Currency(p));
        foreach (string m in Mutations) w.GiveMutation(p, m); // first: an implant can open what weapons need
        foreach (string i in Items) w.GiveItem(p, i);
        foreach (string x in Weapons)
        {
            string[] at = x.Split('@');
            if (!w.AddWeapon(p, at[0], int.Parse(at[1], CultureInfo.InvariantCulture))) throw new ArgumentException($"{Character} can't hold {x}");
        }
        w.AddModifiers(p, Stats);
        w.SetHpForTest(p, w.MaxHp(p));
    }
}

/// <summary>How far a build got: <paramref name="Power"/> is ln of how tough the enemies were when it fell (0 = as tough as the step makes them).</summary>
public readonly record struct StandScore(double Power, int QueuePeak, long Dropped);

/// <summary>
/// The yardstick for complete builds (0.2 Issue 6): the step's real last biome, from its second wave to the final boss, with
/// the build as it is (no more shopping) and enemies that keep getting tougher until it falls. Health grows by the strength,
/// attacks by its square root. Checked against plain runs of the same waves at fixed strengths: r = 0.76 on Hard and 0.84 on
/// Ascension 5, where the item lab's gauntlet reaches 0.47 and 0.56 (docs/balance/2027-01-01-build-hunter.md). It compares builds; the
/// number itself is about three times what a build takes when the strength is fixed from the start.
/// </summary>
public sealed class LastStand
{
    /// <summary>Real strength for each unit of climb (both ln): 0.64 on Hard, 0.70 on Ascension 5 (78 builds each, 2027-01-01).</summary>
    public const double RealScale = 0.67;

    private const double Growth = 1.12;
    private const int StepTicks = 10 * SimConstants.TickRate, Rounds = 4;
    private static readonly IBotPolicy[] Team = [.. Enumerable.Repeat<IBotPolicy>(new ReadyOnly(), SimConstants.MaxPlayers)];

    private readonly ContentSet _content;
    private readonly string _step;
    private readonly BotProfile _pilot;
    private readonly string _run;
    private readonly string[]? _open;
    private readonly int _from;

    /// <param name="from">The wave it starts in (0-based) and how tough that is; null = the last biome's second wave, and a start that suits it.</param>
    public LastStand(ContentSet content, string step, BotProfile pilot, int? from = null, double? start = null)
    {
        (_content, _step, _pilot, _run) = (content, step, pilot, content.Difficulty(step)!.Run!);
        _open = Profile.UnlockRules.EverythingOn(content, step);
        int slots = content.RunSlotCount(_run);
        _from = from ?? Math.Max(1, slots - content.Biome(content.Run(_run).Biomes[^1]).Slots.Length + 1);
        // Builds that saw more biomes outgrow their step further: start their climb higher, so it says something sooner.
        Start = start ?? content.Run(_run).Biomes.Length switch { >= 3 => 3, 2 => 1.5, _ => 1 };
    }

    public double Start { get; }

    /// <summary>Climb from <see cref="Start"/> until the build falls.</summary>
    public StandScore Climb(HeldBuild b, ulong seed)
    {
        int fought = 0, peak = 0;
        long dropped = 0;
        for (int round = 0; round < Rounds; round++) // a build that beats the run goes round again, with enemies still getting tougher
        {
            bool fresh = true;
            World w = Fight(b, seed + (ulong)round * 7_000_003, w =>
            {
                if (fresh || fought % StepTicks == 0) Tune(w, Start * SimMath.Pow(Growth, fought / StepTicks));
                fresh = false;
                fought++;
            });
            peak = Math.Max(peak, w.EffectQueue.PeakPending);
            dropped += w.EffectQueue.DroppedByCap;
            if (w.Run!.Value.Phase != RunPhase.Won) break;
        }
        return new StandScore(SimMath.Log(Start) + fought / (double)StepTicks * SimMath.Log(Growth), peak, dropped);
    }

    /// <summary>The same waves at one fixed strength: does the build win the run?</summary>
    public bool Wins(HeldBuild b, ulong seed, double strength)
    {
        bool set = false;
        return Fight(b, seed, w => { if (!set) { Tune(w, strength); set = true; } }).Run!.Value.Phase == RunPhase.Won;
    }

    private static void Tune(World w, double strength)
    {
        float hp = (float)strength;
        w.TuneFreely(("enemyHp", hp), ("bossHp", hp), ("enemyDamage", (float)SimMath.Sqrt(strength)));
    }

    private World Fight(HeldBuild b, ulong seed, Action<World> beforeStep)
    {
        var session = new RunSession(_content, new WorldSetup { PlayerCount = 1, Seed = seed, Run = _run, Difficulty = _step, Available = _open, PlayerCharacters = [b.Character] });
        World w = session.World;
        w.ExplainHits = false;
        if (!w.DebugGotoSlot(_from)) throw new InvalidOperationException($"{_run} has no slot {_from + 1}");
        b.Give(w, 0);
        var commands = new PlayerCommand[SimConstants.MaxPlayers];
        int limit = w.Tick + 30 * 60 * SimConstants.TickRate;
        while (w.Tick < limit && w.Run is RunView r && r.Phase is RunPhase.Wave or RunPhase.Break)
        {
            if (r.Phase == RunPhase.Wave) beforeStep(w);
            else BotBreak.Act(session, policies: Team);
            BotInput.Fill(w, commands, profile: _pilot);
            session.Step(commands);
        }
        return w;
    }

    /// <summary>Votes and readies; buys and picks nothing, so the build stays what it was.</summary>
    private sealed class ReadyOnly : IBotPolicy
    {
        public string Id => "ready-only";
        public bool Answers => false;
        public void Answer(BotTurn turn) { }
        public bool Act(BotTurn turn)
        {
            BotBreak.Vote(turn.Session, turn.Slot, null);
            return true;
        }
    }
}
