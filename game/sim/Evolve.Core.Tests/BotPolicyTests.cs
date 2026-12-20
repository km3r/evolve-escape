using System.Text.Json;
using Evolve.Core.Bots;
using Evolve.Core.Replay;
using Evolve.Core.Runs;
using Evolve.Core.Simulation;

namespace Evolve.Core.Tests;

/// <summary>
/// N1 Issue 14 (QA 14-01..14-04, 14-07): break policies as plug-ins by ID, per-slot profiles, <c>--jobs</c> and JSONL.
/// Each policy's contract: deterministic, replays, legal commands only (nothing rejected), and it rerolls, sells,
/// locks, buys revive charges and trades.
/// </summary>
public class BotPolicyTests
{
    public static readonly TheoryData<string> BuildPolicies = new() { "greedy-dps", "tag-focused", "fusion-seeking", "random" };
    private static readonly PlayerCommand[] Idle = new PlayerCommand[SimConstants.MaxPlayers];

    private static IBotPolicy[] Team(params string[] ids) =>
        [.. Enumerable.Range(0, SimConstants.MaxPlayers).Select(p => BotPolicies.Get(p < ids.Length ? ids[p] : ids[^1]))];

    [Fact]
    public void Registry_HasTheBuiltIns_AndRejectsUnknownAndDuplicateIds()
    {
        foreach (string id in new[] { "default", "greedy-dps", "tag-focused", "fusion-seeking", "random" })
            Assert.Contains(id, BotPolicies.Ids);
        Assert.Throws<ArgumentException>(() => BotPolicies.Get("nope"));
        Assert.Throws<ArgumentException>(() => BotPolicies.Register(new DefaultPolicy()));
    }

    [Fact]
    public void DefaultPolicy_ByName_IsTheOriginalBot()
    {
        var o = new BotRunOptions { Seeds = 2, Players = 2, Run = "run/test-3", God = true, BudgetMsPerTick = TestBudget.Ms };
        BotRunSummary plain = BotRunner.Run(TestContent.Base, o);
        BotRunSummary named = BotRunner.Run(TestContent.Base, o with { Policies = ["default", "default"] });
        Assert.Equal(plain.Runs.Select(r => r.FinalHash), named.Runs.Select(r => r.FinalHash));
    }

    /// <summary>A plug-in registered by ID is picked up by the runner with no other change (CLAUDE.md rule 9).</summary>
    [Fact]
    public void ACustomPolicy_RegisteredById_IsUsed()
    {
        if (!BotPolicies.Ids.Contains("test/ready-only")) BotPolicies.Register(new ReadyOnly());
        BotRunSummary s = BotRunner.Run(TestContent.Base, new BotRunOptions
        {
            Seeds = 1, Players = 1, Run = "run/test-3", God = true, BudgetMsPerTick = TestBudget.Ms, Policies = ["test/ready-only"],
        });
        Assert.DoesNotContain(s.Runs[0].Choices.Keys, k => k.StartsWith("buy ", StringComparison.Ordinal));
        Assert.True(s.Runs[0].Choices.GetValueOrDefault("ready-only") > 0);
    }

    private sealed class ReadyOnly : IBotPolicy
    {
        public string Id => "test/ready-only";
        public bool Answers => false;
        public void Answer(BotTurn turn) { }

        public bool Act(BotTurn turn)
        {
            turn.Count("ready-only");
            BotBreak.Picks(turn.Session, turn.Slot, turn.Log);
            return true;
        }
    }

    /// <summary>Contract: the same seed gives the same run, the replay verifies, and no command is ever rejected.</summary>
    [Theory]
    [MemberData(nameof(BuildPolicies))]
    public void Policy_IsDeterministic_Replays_AndOnlySendsLegalCommands(string id)
    {
        (string hash, ReplayData replay, Dictionary<string, int> log) Play()
        {
            var s = new RunSession(TestContent.Base, new WorldSetup
            {
                PlayerCount = 2, Run = "run/biome-1", Seed = 11,
                PlayerLoadouts = [["weapon/flare-pistol", "weapon/security-smg"], ["weapon/flare-pistol", "weapon/security-smg"]],
            });
            Assert.True(s.Console("god all on").Ok);
            int forced = -1;
            var log = new Dictionary<string, int>();
            var commands = new PlayerCommand[SimConstants.MaxPlayers];
            IBotPolicy[] team = Team(id);
            while (s.World.Tick < 9000 && s.World.Run is RunView r && r.Phase is RunPhase.Wave or RunPhase.Break)
            {
                if (s.World.VoteSlot >= 0 && s.World.VoteSlot != forced) // the Exchange at every choice point: trades
                {
                    forced = s.World.VoteSlot;
                    s.Console("branch force 3");
                }
                BotBreak.Act(s, log: log, policies: team);
                BotInput.Fill(s.World, commands);
                s.Step(commands);
            }
            return (s.World.ComputeHash().ToString("X16"), s.BuildReplay(), log);
        }
        var a = Play();
        var b = Play();
        Assert.Equal(a.hash, b.hash);
        Assert.Equal(a.log, b.log);
        Assert.True(ReplayVerifier.Verify(TestContent.Base, a.replay).Ok);
        Assert.DoesNotContain(a.log.Keys, k => k.StartsWith("rejected", StringComparison.Ordinal));
        Assert.Contains(a.log.Keys, k => k.StartsWith("buy ", StringComparison.Ordinal));
        Assert.Contains(a.log.Keys, k => k.StartsWith("mutation ", StringComparison.Ordinal));
    }

    /// <summary>Contract: across a small sweep the policy rerolls, sells and locks, and never sends a rejected command.</summary>
    [Theory]
    [MemberData(nameof(BuildPolicies))]
    public void Policy_Rerolls_Sells_AndLocks(string id)
    {
        BotRunSummary s = BotRunner.Run(TestContent.Base, new BotRunOptions
        {
            Seeds = 8, Players = 3, Run = "run/biome-1", Profile = BotProfile.HumanNormal, ForceBranch = 3, BudgetMsPerTick = TestBudget.Ms,
            Policies = [id, id, id], Jobs = 8,
        });
        var all = s.Runs.SelectMany(r => r.Choices).GroupBy(kv => kv.Key.Split(' ')[0] + (kv.Key.StartsWith("reroll", StringComparison.Ordinal) ? " shop" : ""))
                       .ToDictionary(g => g.Key, g => g.Sum(kv => kv.Value));
        Assert.Equal(0, s.Runs.Count(r => r.Crashed));
        Assert.False(all.ContainsKey("rejected"), string.Join(", ", all.Keys));
        Assert.True(all.GetValueOrDefault("reroll shop") > 0, "no reroll: " + string.Join(", ", all.Keys));
        Assert.True(all.GetValueOrDefault("sell") > 0, "no sell");
        Assert.True(all.GetValueOrDefault("lock") > 0, "no lock");
    }

    /// <summary>The Special shop break after slot 6 (branch 2), the team pool empty, money for everything.</summary>
    private static RunSession AtSpecialShop(int players, ulong seed)
    {
        var s = new RunSession(TestContent.Base, new WorldSetup
        {
            PlayerCount = players, Run = "run/biome-1", Seed = seed,
            PlayerWeapons = Enumerable.Repeat("weapon/security-smg", players).ToArray(),
        }).SkipPrep();
        Assert.True(s.Console("run goto 5").Ok);
        Assert.True(s.Console("wave win").Ok);
        Assert.True(s.Console("branch force 2").Ok);
        Assert.True(s.Console("run goto 6").Ok);
        Assert.True(s.Console("wave win").Ok);
        Assert.True(s.Console("charges 0").Ok);
        for (int p = 0; p < players; p++) Assert.True(s.Console($"give currency 3000 {p + 1}").Ok);
        Assert.True(s.World.ChargeOfferNow.Offered);
        return s;
    }

    /// <summary>Contract: with the pool empty and a charge for sale, the team buys one (teammates confirm the split).</summary>
    [Theory]
    [MemberData(nameof(BuildPolicies))]
    public void Policy_BuysAReviveCharge_WhenThePoolIsEmpty(string id)
    {
        bool bought = false;
        for (ulong seed = 1; seed <= 12 && !bought; seed++) // random buys half the time
        {
            RunSession s = AtSpecialShop(2, seed);
            var log = new Dictionary<string, int>();
            for (int tick = 0; tick < 5 && s.World.InBreak; tick++)
            {
                BotBreak.Act(s, log: log, policies: Team(id));
                if (s.World.InBreak) s.Step(Idle);
            }
            Assert.DoesNotContain(log.Keys, k => k.StartsWith("rejected", StringComparison.Ordinal));
            bought = log.GetValueOrDefault("charge buy") > 0 && s.World.ReviveCharges >= 1;
            if (bought) Assert.True(log.GetValueOrDefault("charge accept") > 0); // 2P: the teammate confirmed
        }
        Assert.True(bought);
    }

    /// <summary>Contract: at the Exchange a rich bot gifts the poorer teammate, who accepts.</summary>
    [Theory]
    [MemberData(nameof(BuildPolicies))]
    public void Policy_Trades_AtTheExchange(string id)
    {
        bool traded = false;
        for (ulong seed = 1; seed <= 12 && !traded; seed++)
        {
            var s = new RunSession(TestContent.Base, new WorldSetup
            {
                PlayerCount = 2, Run = "run/biome-1", Seed = seed,
                PlayerWeapons = ["weapon/security-smg", "weapon/security-smg"],
            }).SkipPrep();
            Assert.True(s.Console("run goto 5").Ok);
            Assert.True(s.Console("wave win").Ok);
            Assert.True(s.Console("branch force 3").Ok);
            for (int p = 0; p < 2; p++) s.Act(new BreakCommand(p, "action/ready"));
            s.Step(Idle);
            Assert.True(s.Console("wave win").Ok);
            Assert.True(s.World.ExchangeOpen);
            s.World.AddCurrency(0, 3000);
            s.World.AddCurrency(1, -s.World.Currency(1));
            var log = new Dictionary<string, int>();
            for (int tick = 0; tick < 5 && s.World.InBreak; tick++)
            {
                BotBreak.Act(s, log: log, policies: Team(id));
                if (s.World.InBreak) s.Step(Idle);
            }
            Assert.DoesNotContain(log.Keys, k => k.StartsWith("rejected", StringComparison.Ordinal));
            traded = log.GetValueOrDefault("trade gift") > 0 && log.GetValueOrDefault("trade accept gift") > 0;
        }
        Assert.True(traded);
    }

    /// <summary>fusion-seeking passes a weapon to the teammate who holds its recipe partner.</summary>
    [Fact]
    public void FusionSeeking_PassesARecipePartner_ToTheTeammateWhoNeedsIt()
    {
        var recipe = TestContent.Base.RecipeList[0];
        string other = TestContent.Base.WeaponList.Select(w => w.Id).First(w => w != recipe.Parents[0] && w != recipe.Parents[1]
            && !TestContent.Base.RecipeList.Any(r => r.Parents.Contains(w)) && !w.Contains("evolved", StringComparison.Ordinal)
            && TestContent.Base.Weapon(w).Tags.All(t => t != Content.EngineTags.TierEvolved));
        var s = new RunSession(TestContent.Base, new WorldSetup
        {
            PlayerCount = 2, Run = "run/biome-1", Seed = 4, // seed 3 until N1 Issue 24: element-complement affinity reshuffled its P1 shop into a Tesla twin
            PlayerLoadouts = [[other, other, recipe.Parents[1]], [recipe.Parents[0]]],
        }).SkipPrep();
        Assert.True(s.Console("run goto 5").Ok);
        Assert.True(s.Console("wave win").Ok);
        Assert.True(s.Console("branch force 3").Ok);
        for (int p = 0; p < 2; p++) s.Act(new BreakCommand(p, "action/ready"));
        s.Step(Idle);
        Assert.True(s.Console("wave win").Ok);
        s.World.AddCurrency(0, 50 - s.World.Currency(0)); // enough for the fee, too little to shop much
        var log = new Dictionary<string, int>();
        for (int tick = 0; tick < 5 && s.World.InBreak; tick++)
        {
            BotBreak.Act(s, log: log, policies: Team("fusion-seeking"));
            if (s.World.InBreak) s.Step(Idle);
        }
        Assert.Equal(1, log.GetValueOrDefault("trade pass " + recipe.Parents[1]));
        Assert.Equal(1, log.GetValueOrDefault("trade accept pass"));
    }

    // ------------------------------------------------------------------ runner: jobs, per-slot profiles, JSONL

    [Fact]
    public void Jobs_GiveTheSameResults_AsOneJob()
    {
        var o = new BotRunOptions
        {
            Seeds = 4, Players = 2, Run = "run/biome-1", BudgetMsPerTick = TestBudget.Ms, Policies = ["random", "fusion-seeking"],
            Profiles = [BotProfile.HumanNormal, BotProfile.Novice], ForceBranch = 3,
        };
        BotRunSummary one = BotRunner.Run(TestContent.Base, o);
        BotRunSummary many = BotRunner.Run(TestContent.Base, o with { Jobs = 4 });
        Assert.Equal(one.Runs.Select(r => (r.Seed, r.FinalHash, r.Outcome, r.Kills)), many.Runs.Select(r => (r.Seed, r.FinalHash, r.Outcome, r.Kills)));
        Assert.Equal(one.Runs.Select(r => r.Choices.OrderBy(kv => kv.Key).ToList()), many.Runs.Select(r => r.Choices.OrderBy(kv => kv.Key).ToList()));
    }

    [Fact]
    public void PerSlotProfiles_MatchOneProfile_WhenAllTheSame_AndChangeTheRun_WhenMixed()
    {
        var o = new BotRunOptions { Seeds = 1, Players = 2, Run = "run/test-3", BudgetMsPerTick = TestBudget.Ms, Profile = BotProfile.HumanNormal };
        string same = BotRunner.Run(TestContent.Base, o).Runs[0].FinalHash;
        Assert.Equal(same, BotRunner.Run(TestContent.Base, o with { Profiles = [BotProfile.HumanNormal, BotProfile.HumanNormal] }).Runs[0].FinalHash);
        Assert.NotEqual(same, BotRunner.Run(TestContent.Base, o with { Profiles = [BotProfile.HumanNormal, BotProfile.Perfect] }).Runs[0].FinalHash);
    }

    [Fact]
    public void Jsonl_IsOneParsableRecordPerRun_WithTheDocumentedFields()
    {
        BotRunSummary s = BotRunner.Run(TestContent.Base, new BotRunOptions
        {
            Seeds = 3, Players = 2, Run = "run/test-3", God = true, BudgetMsPerTick = TestBudget.Ms, Jobs = 3, Policies = ["greedy-dps", "random"],
            Overrides = ["shop.inflation=0.1"],
        });
        string[] lines = [.. s.ToJsonLines()];
        Assert.Equal(3, lines.Length);
        string[] fields =
        [
            "schema", "seed", "target", "kind", "players", "difficulty", "character", "profiles", "policies", "god", "overrides",
            "outcome", "game_s", "waves_cleared", "branches", "kills", "spawned", "downs", "first_down_s", "downs_by_slot",
            "revives", "charges_spent", "charges_bought", "charges_left", "wiped", "avg_level", "avg_xp", "currency_left",
            "mutations", "loadout_p1", "choices", "final_hash", "sim_ms_avg", "sim_ms_p99", "sim_ms_max", "queue_peak",
            "dropped", "wall_s", "error", "crash_bundle", "boss_phase_s",
        ];
        for (int i = 0; i < lines.Length; i++)
        {
            Assert.DoesNotContain('\n', lines[i]);
            using JsonDocument d = JsonDocument.Parse(lines[i]);
            Assert.Equal(fields, d.RootElement.EnumerateObject().Select(p => p.Name));
            Assert.Equal((ulong)(i + 1), d.RootElement.GetProperty("seed").GetUInt64());
            Assert.Equal(["greedy-dps", "random"], d.RootElement.GetProperty("policies").EnumerateArray().Select(x => x.GetString()));
            Assert.True(d.RootElement.GetProperty("avg_xp").GetDouble() > 0);
            Assert.Equal(2, d.RootElement.GetProperty("downs_by_slot").GetArrayLength());
        }
        Assert.Contains("| XP |", s.ToMarkdown());
    }

    [Fact]
    public void OneJobCrashing_WritesItsBundle_AndTheOthersFinish()
    {
        string dir = Path.Combine(Path.GetTempPath(), "evolve-tests", "jobs-crash-" + Guid.NewGuid().ToString("N"));
        try
        {
            BotRunSummary s = BotRunner.Run(TestContent.Base, new BotRunOptions
            {
                Seeds = 6, Players = 2, BudgetMsPerTick = TestBudget.Ms, Jobs = 4, CrashDirectory = dir,
                BeforeStep = (seed, tick) => { if (seed == 4 && tick == 50) throw new InvalidOperationException("injected fault"); },
            });
            Assert.Equal(3, s.ExitCode);
            BotRunResult crashed = Assert.Single(s.Runs, r => r.Crashed);
            Assert.Equal(4UL, crashed.Seed);
            Assert.True(Directory.Exists(crashed.CrashBundle));
            Assert.Contains("seed4", crashed.CrashBundle);
            Assert.Equal(5, s.Runs.Count(r => !r.Crashed && r.GameSeconds > 0));
        }
        finally
        {
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
        }
    }
}
