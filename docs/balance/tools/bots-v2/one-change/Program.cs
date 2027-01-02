// One-off measurements behind docs/balance/2027-01-01-lockdown-and-stacking.md and 2027-01-01-broken-builds.md.
//   boss  <content> <step> <bot> <variants file> [runs] [jobs] [wave]   real runs up to a wave; then every build that got there fights that wave again, with one thing changed at a time
//   stack <content> <step> [builds] [jobs]                             how much of a good shopper's strength comes from several copies of the same item
//   given <content> <step> <character> <ids,comma separated> [builds] [jobs] [scale]  ordinary builds of one character (or any), handed these pieces at the end: how strong next to the step's ordinary build
//   caps  <content> <step> [runs] [jobs]                               whole runs by a good player who never buys more than N copies of an item
using System.Globalization;
using Evolve.Core.Balance;
using Evolve.Core.Bots;
using Evolve.Core.Content;
using Evolve.Core.Profile;
using Evolve.Core.Replay;
using Evolve.Core.Runs;
using Evolve.Core.Simulation;

CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
string root = args[1], step = "difficulty/" + args[2];
int Number(int at, int otherwise) => args.Length > at ? int.Parse(args[at]) : otherwise;
ContentSet shipped = Load([]);
string[] characters = [.. shipped.CharacterList.Select(c => c.Id)];
string run = shipped.Difficulty(step)!.Run!;
string[]? open = UnlockRules.EverythingOn(shipped, step);
switch (args[0])
{
    case "boss": Boss(BotProfile.ByName(args[3]), args[4], Number(5, 360), Number(6, 8), Number(7, 7) - 1); break;
    case "stack": Stack(Number(3, 130), Number(4, 8)); break;
    case "given": Given(args[3], args[4].Split(','), Number(5, 96), Number(6, 8), args.Length > 7 ? double.Parse(args[7]) : LastStand.RealScale); break;
    case "caps": Caps(Number(3, 390), Number(4, 8)); break;
}

ContentSet Load(string[] patches)
{
    LoadResult r = ContentLoader.Load(root, patches: [.. patches.Select(p => ContentPatch.Parse(p, out string? e) ?? throw new ArgumentException(e))]);
    return r.Content ?? throw new ArgumentException(r.Report.ToString());
}

RunSession New(ContentSet c, string character, ulong seed)
{
    var s = new RunSession(c, new WorldSetup { PlayerCount = 1, Seed = seed, Run = run, Difficulty = step, Available = open, PlayerCharacters = [character] });
    s.World.ExplainHits = false;
    return s;
}

static bool Going(World w) => w.Run is { Phase: RunPhase.Wave or RunPhase.Break };

static void All(int n, int jobs, Action<int> one) => Parallel.For(0, n, new ParallelOptions { MaxDegreeOfParallelism = jobs }, one);

void Boss(BotProfile own, string file, int runs, int jobs, int wave)
{
    var got = new (HeldBuild Build, int Charges)?[runs];
    IBotPolicy[] shopper = [.. Enumerable.Repeat(BotPolicies.Get("sensible"), 4)];
    All(runs, jobs, i =>
    {
        RunSession s = New(shipped, characters[i % characters.Length], (ulong)(91_000 + i));
        var commands = new PlayerCommand[4];
        while (Going(s.World))
        {
            if (s.World.Run is { Phase: RunPhase.Wave } r && r.WaveIndex == wave) { got[i] = (HeldBuild.Of(s.World, 0), s.World.ReviveCharges); return; }
            BotBreak.Act(s, policies: shopper, skill: _ => own);
            BotInput.Fill(s.World, commands, profile: own);
            s.Step(commands);
        }
    });
    (HeldBuild Build, int Charges)[] there = [.. got.Where(x => x != null).Select(x => x!.Value)];
    Console.WriteLine($"{args[2]}, {own.Id}: {there.Length} of {runs} runs got to wave {wave + 1}; {there.Count(x => x.Charges > 0)} with a spare life left");
    foreach (string line in File.ReadAllLines(file).Where(l => l.Trim().Length > 0 && !l.StartsWith('#')))
    {
        string[] v = [.. line.Split('|').Select(x => x.Trim())];
        BotProfile bot = BotProfile.With(v[1] == "own" ? own : BotProfile.ByName(v[1]), v[2]);
        ContentSet content = v[4].Length == 0 ? shipped : Load(v[4].Split(' ', StringSplitOptions.RemoveEmptyEntries));
        var won = new bool[there.Length];
        var ticks = new int[there.Length];
        All(there.Length, jobs, i =>
        {
            RunSession s = New(content, there[i].Build.Character, (ulong)(5_000 + i));
            if (!s.Console($"run goto {wave + 1}").Ok) throw new InvalidOperationException("goto");
            there[i].Build.Give(s.World, 0);
            s.Console($"charges {(v[3] == "-" ? there[i].Charges : int.Parse(v[3]))}");
            IBotPolicy[] ready = [.. Enumerable.Repeat<IBotPolicy>(new Ready(), 4)];
            var commands = new PlayerCommand[4];
            while (Going(s.World) && s.World.Run is RunView r && r.WaveIndex <= wave && !(r.Phase == RunPhase.Break && ticks[i] > 0))
            {
                if (r.Phase == RunPhase.Wave) ticks[i]++;
                else BotBreak.Act(s, policies: ready);
                BotInput.Fill(s.World, commands, profile: bot);
                s.Step(commands);
            }
            won[i] = s.World.Run is { Phase: not RunPhase.Lost };
        });
        double Seconds(bool w) => Enumerable.Range(0, won.Length).Where(i => won[i] == w).Select(i => ticks[i] / 60.0).DefaultIfEmpty(0).Average();
        Console.WriteLine($"{v[0],-46} won {100.0 * won.Count(x => x) / won.Length,5:0.0}%   (won in {Seconds(true):0} s, lost after {Seconds(false):0} s)");
    }
}

static int Extra(HeldBuild b) => b.Items.Length - b.Items.Distinct().Count();

IBotPolicy[] Shoppers(int cap) => [.. Enumerable.Repeat(cap >= 99 ? BotPolicies.Get("sensible") : new Capped(cap), 4)];

void Caps(int runs, int jobs)
{
    foreach (int cap in new[] { 99, 3, 2, 1 })
    {
        var won = new bool[runs];
        var extra = new int[runs];
        All(runs, jobs, i =>
        {
            RunSession s = New(shipped, characters[i % characters.Length], (ulong)(83_000 + i));
            var commands = new PlayerCommand[4];
            IBotPolicy[] team = Shoppers(cap);
            while (Going(s.World))
            {
                BotBreak.Act(s, policies: team, skill: _ => BotProfile.Skilled);
                BotInput.Fill(s.World, commands, profile: BotProfile.Skilled);
                s.Step(commands);
            }
            won[i] = s.World.Run is { Phase: RunPhase.Won };
            extra[i] = Extra(HeldBuild.Of(s.World, 0));
        });
        Console.WriteLine($"{args[2]}: {(cap >= 99 ? "any number of copies" : $"at most {cap}")}: won {100.0 * won.Count(x => x) / runs:0.0}% of {runs}; winners ended with {Enumerable.Range(0, runs).Where(i => won[i]).Select(i => extra[i]).DefaultIfEmpty(0).Average():0.0} extra copies");
    }
}

void Given(string who, string[] pieces, int n, int jobs, double scale)
{
    BotRunOptions o = Options(jobs);
    RunIncome income = RunIncome.Measure(shipped, o);
    var stand = new LastStand(shipped, step, BotProfile.Skilled);
    HeldBuild[] Shop(Func<int, string> character, int count, ulong first)
    {
        var b = new HeldBuild[count];
        All(count, jobs, i => b[i] = HeldBuild.Of(FastRun.Play(shipped, o with { Character = character(i) }, first + (ulong)i, Shoppers(99), income), 0));
        return b;
    }
    (double Mean, double Error) Climb(HeldBuild[] b)
    {
        var p = new double[b.Length];
        All(b.Length, jobs, i => p[i] = stand.Climb(b[i], (ulong)(300 + i)).Power * scale);
        double m = p.Average();
        return (m, Math.Sqrt(p.Sum(x => (x - m) * (x - m)) / (p.Length - 1) / p.Length));
    }
    (double usual, double e0) = Climb(Shop(i => characters[i % characters.Length], 195, 6_000));
    HeldBuild[] own = Shop(i => who == "any" ? characters[i % characters.Length] : who, n, 600_001);
    void Say(string what, HeldBuild[] b)
    {
        (double m, double e) = Climb(b);
        double w = 2 * Math.Sqrt(e * e + e0 * e0);
        Console.WriteLine($"{what,-60} x{Math.Exp(m - usual):0.00} ({Math.Exp(m - usual - w):0.00} to {Math.Exp(m - usual + w):0.00})");
    }
    Say($"{args[2]}: {who} as shopped", own);
    for (int k = 1; k <= pieces.Length; k++) Say("  + " + string.Join(", ", pieces[..k]), [.. own.Select(b => pieces[..k].Aggregate(b, Add))]);
}

// A piece the build lacks; a weapon takes the last slot (a fused one at tier 1, others at the tier it replaces).
HeldBuild Add(HeldBuild b, string id) =>
    b.Count(id) > 0 ? b
    : id.StartsWith("item/") ? b with { Items = [.. b.Items, id] }
    : id.StartsWith("mutation/") ? b with { Mutations = [.. b.Mutations, id] }
    : b with { Weapons = [.. b.Weapons[..^1], $"{id}@{(shipped.RecipeByResult(id) != null ? '1' : b.Weapons[^1][^1])}"] };

BotRunOptions Options(int jobs) => new() { Run = run, Difficulty = step, Available = open, Profile = BotProfile.Skilled, Policies = ["sensible"], Seeds = 12, FirstSeed = 40_001, Jobs = jobs, BudgetMsPerTick = 1e9 };

void Stack(int n, int jobs)
{
    BotRunOptions o = Options(jobs);
    RunIncome income = RunIncome.Measure(shipped, o);
    var stand = new LastStand(shipped, step, BotProfile.Skilled);
    HeldBuild[] Shop(int cap)
    {
        var b = new HeldBuild[n];
        All(n, jobs, i => b[i] = HeldBuild.Of(FastRun.Play(shipped, o with { Character = characters[i % characters.Length] }, (ulong)(6_000 + i), Shoppers(cap), income), 0));
        return b;
    }
    double[] Climb(HeldBuild[] b)
    {
        var p = new double[n];
        All(n, jobs, i => p[i] = stand.Climb(b[i], (ulong)(300 + i)).Power);
        return p;
    }
    HeldBuild[] full = Shop(99);
    double[] own = Climb(full);
    void Say(string what, HeldBuild[] builds)
    {
        double[] d = [.. Climb(builds).Zip(own, (x, y) => (x - y) * LastStand.RealScale)];
        double m = d.Average(), e = 2 * Math.Sqrt(d.Sum(x => (x - m) * (x - m)) / (n - 1) / n);
        Console.WriteLine($"{what,-46} {builds.Average(b => b.Items.Length),4:0} items, handles x{Math.Exp(m):0.00} ({Math.Exp(m - e):0.00} to {Math.Exp(m + e):0.00})");
    }
    Console.WriteLine($"{args[2]}: {full.Average(b => b.Items.Length):0} items, {full.Average(b => b.Items.Distinct().Count()):0} different");
    foreach (var g in full.SelectMany(b => b.Items.GroupBy(x => x).Select(x => (x.Key, More: x.Count() - 1))).GroupBy(x => x.Key).OrderByDescending(g => g.Sum(x => x.More)).Take(12))
        Console.WriteLine($"  {g.Key,-28} {g.Sum(x => x.More) / (double)n:0.0} extra copies a build");
    Say("one of each kept", [.. full.Select(b => b.Capped(1))]);
    Say("two of each kept", [.. full.Select(b => b.Capped(2))]);
    Say("as many taken away, picked at random", [.. full.Select((b, i) => { var r = new Random(i); return b with { Items = [.. b.Items.OrderBy(_ => r.Next()).Skip(Extra(b))] }; })]);
    Say("no items", [.. full.Select(b => b with { Items = [] })]);
    foreach (int cap in new[] { 1, 2, 3 }) Say($"shopped with at most {cap} of each", Shop(cap));
}

/// <summary>Ends breaks at once and votes for the first branch.</summary>
internal sealed class Ready : IBotPolicy
{
    public string Id => "ready";
    public bool Answers => false;
    public void Answer(BotTurn turn) { }
    public bool Act(BotTurn turn)
    {
        World w = turn.World;
        if (w.VoteSlot >= 0 && w.VoteOf(turn.Slot) == -1) turn.Session.Act(new BreakCommand(turn.Slot, "action/vote", Index: w.ValidBranches(w.VoteSlot)[0]));
        return true;
    }
}

/// <summary>The sensible shopper, but never more than a few copies of one item.</summary>
internal sealed class Capped(int copies) : SensiblePolicy
{
    protected override float? CardValue(BotTurn turn, int index, ShopOffer offer) =>
        offer.Kind == ShopOfferKind.Item && HeldBuild.Of(turn.World, turn.Slot).Count(offer.Id) >= copies ? null : base.CardValue(turn, index, offer);
}
