using Evolve.Core.Content;
using Evolve.Core.Input;
using Evolve.Core.Profile;
using Evolve.Core.Runs;
using Evolve.Core.Simulation;

namespace Evolve.Core.Tests;

/// <summary>The ladder (Q-230): steps, the systems they close, free items (Q-231), and the small rules decided with it.</summary>
public class LadderTests
{
    private static readonly ContentSet C = TestContent.Base;
    private static string[] Ids => [.. C.Difficulties.Select(d => d.Id)];

    private static World Start(string step, int players = 1) => new(C, new WorldSetup
    {
        PlayerCount = players, Seed = 5, Difficulty = step, Run = C.Difficulty(step)!.Run,
        PlayerWeapons = [.. Enumerable.Repeat("weapon/security-smg", players)], Available = UnlockRules.EverythingOn(C, step),
    });

    private static RunResult Won(string step, RunOutcome outcome = RunOutcome.Cleared, string? run = null) => new()
    {
        Run = run ?? C.Difficulty(step)!.Run!, Seed = 1, PlayerCount = 1, Difficulty = step, Outcome = outcome, Ticks = 100, Characters = [null], Slots = [],
    };

    [Fact]
    public void Only_the_first_step_is_open_and_beating_one_opens_the_next()
    {
        var profile = new ProfileData();
        Assert.Equal([Ids[0]], LadderRules.Open(C, profile));
        for (int i = 0; i < Ids.Length; i++)
        {
            ApplyResult r = ProfileRules.Apply(profile, Won(Ids[i]), "2026-12-29", C);
            Assert.Equal(i + 1 < Ids.Length ? Ids[i + 1] : null, r.OpenedStep?.Id);
            profile = r.Profile;
            Assert.Equal(Ids.Take(i + 2), LadderRules.Open(C, profile));
            Assert.Null(ProfileRules.Apply(profile, Won(Ids[i]), "2026-12-29", C).OpenedStep); // a second win opens nothing
        }
    }

    [Fact]
    public void Only_a_real_win_of_the_steps_own_run_counts()
    {
        var p = new ProfileData();
        foreach (RunResult r in new[]
                 {
                     Won(Ids[0], RunOutcome.Lost), Won(Ids[0], RunOutcome.Survived), Won(Ids[0], run: "run/two-biomes"),
                     Won(Ids[0]) with { Abandoned = true }, Won(Ids[0]) with { Scenario = true }, Won(Ids[0]) with { Tainted = true },
                 })
        {
            ApplyResult a = ProfileRules.Apply(p, r, "2026-12-29", C);
            Assert.Null(a.OpenedStep);
            Assert.Empty(a.Profile.StepsBeaten);
        }
    }

    [Fact]
    public void Each_character_keeps_its_highest_win()
    {
        RunResult By(int step, params string[] team) => Won(Ids[step]) with
        {
            Characters = team, PlayerCount = team.Length,
            Slots = [.. C.Run(C.Difficulty(Ids[step])!.Run!).Biomes.SelectMany(b => C.Biome(b).Slots).Select(s => new SlotRecord("", s.Role, SlotResult.Cleared, 0, 0, []))],
        };
        string? Best(ProfileData p, string c) => LadderRules.BestOf(C, p, c)?.Id;
        ProfileData p = ProfileRules.Apply(new ProfileData(), By(1, "character/bulwark", "character/twin"), "2026-12-30", C).Profile;
        p = ProfileRules.Apply(p, By(0, "character/bulwark"), "2026-12-30", C).Profile; // a lower win later changes nothing
        p = ProfileRules.Apply(p, By(2, "character/twin"), "2026-12-30", C).Profile;
        p = ProfileRules.Apply(p, By(2, "character/breaker") with { Tainted = true }, "2026-12-30", C).Profile;
        Assert.Equal(Ids[1], Best(p, "character/bulwark"));
        Assert.Equal(Ids[2], Best(p, "character/twin"));
        Assert.Null(Best(p, "character/breaker"));
        Assert.Equal(Ids[1], Best(p with { RunHistory = [] }, "character/bulwark")); // it outlives the run history
        // Before the ladder every difficulty was one biome long: such a win on "Normal" is worth today's Easy.
        var old1 = new RunSummary { Difficulty = Ids[1], Outcome = "cleared", Characters = ["character/baseline"], SlotsCleared = 7 };
        Assert.Equal(Ids[0], Best(new ProfileData { RunHistory = [old1] }, "character/baseline"));
        Assert.Null(Best(new ProfileData { RunHistory = [old1 with { Outcome = "lost" }] }, "character/baseline"));
        // A save from before this was tracked: the history still proves it, and the next run writes it down.
        ProfileData old = p with { CharacterBest = [] };
        Assert.Equal(Ids[2], Best(old, "character/twin"));
        Assert.Equal(Ids[2], ProfileRules.Apply(old, By(0, "character/bulwark"), "2026-12-30", C).Profile.CharacterBest["character/twin"]);
    }

    [Fact]
    public void An_old_win_counts_as_the_first_step_and_the_setting_opens_all()
    {
        Assert.Equal(Ids.Take(2), LadderRules.Open(C, new ProfileData { RunsCleared = 3 }));
        Assert.Equal(Ids, LadderRules.Open(C, new ProfileData(), openAll: true));
        Assert.Equal(Ids[0], LadderRules.Start(C, new ProfileData()));
    }

    [Fact]
    public void Select_cannot_step_past_the_last_open_step()
    {
        var s = new SelectState(C, openSteps: [Ids[0], Ids[1]]);
        Assert.True(s.SetDifficulty(Ids[0]));
        Assert.True(s.StepDifficulty(+1, 0));
        Assert.False(s.StepDifficulty(+1, 0));
        Assert.False(s.SetDifficulty(Ids[2]));
        Assert.Equal(Ids[2], s.NextClosed?.Id);
    }

    [Theory]
    [InlineData("difficulty/easy", false, false, false, 1)]
    [InlineData("difficulty/normal", false, false, false, 2)]
    [InlineData("difficulty/hard", false, false, false, 3)]
    [InlineData("difficulty/a1", true, false, false, 3)]
    [InlineData("difficulty/a2", true, true, false, 3)]
    [InlineData("difficulty/a3", true, true, true, 3)]
    public void Each_step_has_its_own_length_and_systems(string step, bool serums, bool implants, bool fusion, int biomes)
    {
        World w = Start(step);
        Assert.Equal((serums, implants, fusion), (w.HasSerums, w.HasImplants, w.HasFusion));
        Assert.Equal(biomes, C.Run(C.Difficulty(step)!.Run!).Biomes.Length);
        Assert.Equal(implants, w.IsAvailable("item/rejection-meds"));
        Assert.Equal(fusion, w.IsAvailable("item/recipe-scanner"));
        // The pick before wave 1, then ten levels: every offer has cards, and no closed system shows up.
        Assert.Equal(implants ? 2 : 1, w.PendingPicks(0).Count);
        while (w.Level(0) < 10) w.GiveXp(0, 100f);
        for (int k = 0; k < 40 && w.CurrentOffer(0) is { } offer; k++)
        {
            Assert.NotEmpty(offer.Cards);
            if (offer.Kind == PickKind.Mutation) Assert.True(serums);
            if (offer.Kind == PickKind.Item) Assert.False(serums);
            foreach (PickCard c in offer.Cards) if (offer.Kind != PickKind.Stat) Assert.True(w.IsAvailable(c.Id), c.Id);
            Assert.True(w.TakeOffer(0, 0, true).Ok);
        }
        Assert.Empty(w.PendingPicks(0));
    }

    [Fact]
    public void Without_a_step_everything_is_open()
    {
        Assert.Null(UnlockRules.EverythingOn(C, null));
        Assert.Null(UnlockRules.EverythingOn(C, "difficulty/a3"));
        var w = new World(C, new WorldSetup { PlayerCount = 1, PlayerWeapons = ["weapon/security-smg"], Run = "run/three-biomes" });
        Assert.True(w.HasSerums && w.HasImplants && w.HasFusion);
        Assert.Equal(2, w.PendingPicks(0).Count);
    }

    [Theory]
    [InlineData("challenge/steady-hand")]
    [InlineData("challenge/outbreak")]
    [InlineData("challenge/bare-hands")]
    public void Weapon_challenges_need_no_closed_system(string id) =>
        Assert.Equal("challenge/boss-kill-with-weapons", C.ChallengesInOrder.Single(c => c.Def.Id == id).Def.Use);

    [Fact]
    public void Blast_Casing_is_never_offered_past_three()
    {
        ItemDef casing = C.Item("item/blast-casing");
        Assert.Equal(3, casing.MaxHeld);
        World With(int n) => new(C, new WorldSetup { PlayerCount = 1, Seed = 3, PlayerWeapons = ["weapon/security-smg"], PlayerItems = [[.. Enumerable.Repeat(casing.Id, n)]], Run = "run/biome-1", Difficulty = "difficulty/easy", Available = [casing.Id, "weapon/security-smg"] });
        Assert.Contains(With(2).CurrentOffer(0)!.Cards, c => c.Id == casing.Id);
        Assert.DoesNotContain(With(3).CurrentOffer(0)?.Cards ?? [], c => c.Id == casing.Id);
    }

    [Theory]
    [InlineData("enemy/brute", 1.0f, false)]
    [InlineData("enemy/brute", 1.2f, true)]
    [InlineData("enemy/slammer", 1.0f, false)]
    [InlineData("enemy/guard", 0.6f, true)]
    public void Big_enemies_attack_through_small_pushes(string enemy, float push, bool interrupts)
    {
        var w = new World(C, new WorldSetup { PlayerCount = 1, PlayerWeapons = ["weapon/railgun"], Arena = "arena/cellblock-a", Seed = 3 });
        w.SetGodMode(0, true);
        w.SetPlayerPosition(0, 0f, 0f);
        int id = w.SpawnEnemy(enemy, 2.5f, 0f, -1, 5000f);
        var idle = new PlayerCommand[SimConstants.MaxPlayers];
        for (int t = 0; t < 600 && w.Telegraphs.Length == 0; t++) { w.Step(idle); w.SetPlayerPosition(0, 0f, 0f); }
        Assert.True(w.Telegraphs.Length > 0, "it never wound up");
        w.PushEnemyAt(w.Enemies.ToArray().ToList().FindIndex(e => e.Id == id), 0f, 0f, push);
        Assert.Equal(interrupts, w.Telegraphs.Length == 0);
    }

    [Fact]
    public void A_steps_shares_change_the_crowd_but_not_the_income()
    {
        DifficultyDef d = C.Difficulty("difficulty/a3")! with { BudgetByPlayers = [0.5f, 1f, 1f, 1f] };
        RunScaling half = RunScaling.Neutral.With(d), whole = RunScaling.Neutral.With(d with { BudgetByPlayers = [1f, 1f, 1f, 1f] });
        float[] one = [1f, 1f, 1f, 1f];
        Assert.Equal(whole.Budget(one) * 0.5f, half.Budget(one), 4);
        Assert.Equal(whole.Budget(one) * whole.CurrencyPerKill(one), half.Budget(one) * half.CurrencyPerKill(one), 4);
    }

    [Fact]
    public void Alone_every_step_hits_softer()
    {
        Assert.All(C.Difficulties, d => Assert.True(RunScaling.Resolve(C, 1, d.Id).EnemyDamage(10f) < RunScaling.Resolve(C, 2, d.Id).EnemyDamage(10f), d.Id));
    }

    [Fact]
    public void Every_step_says_what_it_brings_and_names_its_new_enemies()
    {
        foreach (DifficultyDef d in TestContent.Base.Difficulties)
        {
            Assert.InRange(d.Brings.Length, 2, 4);
            string words = string.Join(" ", d.Brings.Select(n => n.Title + " " + n.Text));
            foreach (EnemyDef e in TestContent.Base.EnemyList)
                if (e.Variant is { } v && v.Share.Keys.OrderBy(k => TestContent.Base.Difficulty(k)!.Order).First() == d.Id)
                    Assert.True(words.Contains(e.Display, StringComparison.Ordinal), $"{d.Display} doesn't name {e.Display}");
        }
    }

    [Fact]
    public void Later_lists_the_closed_systems_and_Beside_stops_at_the_ends()
    {
        ContentSet c = TestContent.Base;
        Assert.Equal(["Serums", "Implants", "Fusion"], LadderRules.Later(c, c.Difficulties[0]));
        Assert.Empty(LadderRules.Later(c, c.Difficulties[^1]));
        Assert.Null(LadderRules.Beside(c, c.Difficulties[0], -1));
        Assert.Equal(c.Difficulties[1], LadderRules.Beside(c, c.Difficulties[0], +1));
        Assert.Null(LadderRules.Beside(c, c.Difficulties[^1], +1));
    }
}
