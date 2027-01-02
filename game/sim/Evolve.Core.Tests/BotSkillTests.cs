using Evolve.Core.Bots;
using Evolve.Core.Content;
using Evolve.Core.Runs;
using Evolve.Core.Simulation;
using Xunit;
using Xunit.Abstractions;

namespace Evolve.Core.Tests;

/// <summary>
/// 0.2 Issue 4: bots that play today's game. Each test gives the old bot only what the new one knows (same reactions, same aim),
/// so it measures the knowledge and not the numbers of a profile.
/// </summary>
public class BotSkillTests(ITestOutputHelper output)
{
    private static ContentSet C => TestContent.Base;
    private static readonly BotProfile Old = BotProfile.SkilledV1;
    private static readonly BotProfile New = BotProfile.SkilledV1 with { Id = "test", LooksAhead = true, DashOutChance = 0.9f, KnowsMoves = 1f };

    /// <summary>Damage per player-minute these enemies do when this many are always about.</summary>
    private static float Taken(BotProfile profile, string enemy, int alive, int players = 1, string weapon = "weapon/security-smg", int seeds = 6, int seconds = 40)
    {
        float sum = 0f;
        for (ulong seed = 1; seed <= (ulong)seeds; seed++)
        {
            var w = new World(C, new WorldSetup { PlayerCount = players, PlayerWeapons = [.. Enumerable.Repeat(weapon, players)], Arena = "arena/warden-yard", Seed = seed });
            for (int p = 0; p < players; p++) w.SetPlayerPosition(p, p * 2f, 0f);
            var commands = new PlayerCommand[SimConstants.MaxPlayers];
            int next = 0;
            for (int t = 0; t < seconds * SimConstants.TickRate; t++)
            {
                if (t % 20 == 0 && w.Enemies.Length < alive)
                {
                    float a = BotProfile.Draw(seed, 0, 991, next++) * MathF.Tau;
                    w.SpawnEnemy(enemy, SimMath.Cos(a) * 12f, SimMath.Sin(a) * 9f);
                }
                BotInput.Fill(w, commands, profile: profile);
                w.Step(commands);
                for (int p = 0; p < players; p++)
                {
                    sum += MathF.Max(0f, w.MaxHp(p) - w.Hp(p));
                    w.SetHpForTest(p, w.MaxHp(p));
                }
            }
        }
        return sum / (seeds * players * seconds / 60f);
    }

    [Theory]
    [InlineData("enemy/double-lunger", 4, 1)]
    [InlineData("enemy/tracker-guard", 3, 1)]
    [InlineData("enemy/twin-spitter", 3, 1)]
    [InlineData("enemy/cutoff-stalker", 4, 1)]
    [InlineData("enemy/suppressing-gunner", 2, 1)]
    [InlineData("enemy/riot-guard", 2, 1)]
    [InlineData("enemy/braced-brute", 2, 1)]
    [InlineData("enemy/mortar-sentry", 2, 1)]
    [InlineData("enemy/crowd-slammer", 2, 2)]
    public void A_bot_that_looks_ahead_takes_much_less_from_each_new_enemy(string enemy, int alive, int players)
    {
        float old = Taken(Old, enemy, alive, players), now = Taken(New, enemy, alive, players);
        output.WriteLine($"{enemy}: {old:0} -> {now:0} damage a minute");
        Assert.True(now < old * 0.75f || now <= 12f, $"{enemy}: {old:0} -> {now:0}"); // a Riot Guard or Brute alone hardly hurts either
    }

    /// <summary>Damage per player-minute in a boss fight on Ascension 5, from the phase its new move belongs to.</summary>
    private static float TakenAtTheBoss(BotProfile profile, string wave, int phase, int players, int seeds = 6, int seconds = 45)
    {
        float sum = 0f;
        for (ulong seed = 1; seed <= (ulong)seeds; seed++)
        {
            var w = new World(C, new WorldSetup
            {
                PlayerCount = players, Wave = wave, Arena = C.Wave(wave).Def.Arena, Seed = seed, Difficulty = "difficulty/a5",
                PlayerWeapons = [.. Enumerable.Repeat("weapon/security-smg", players)],
            });
            var commands = new PlayerCommand[SimConstants.MaxPlayers];
            w.Step(commands);
            if (phase > 0) Assert.True(w.ForceBossPhase(phase));
            for (int t = 0; t < seconds * SimConstants.TickRate; t++)
            {
                BotInput.Fill(w, commands, profile: profile);
                w.Step(commands);
                for (int p = 0; p < players; p++)
                {
                    sum += MathF.Max(0f, w.MaxHp(p) - w.Hp(p));
                    w.SetHpForTest(p, w.MaxHp(p));
                }
            }
        }
        return sum / (seeds * players * seconds / 60f);
    }

    [Theory]
    [InlineData("wave/warden-unit", 1, 1)] [InlineData("wave/warden-unit", 2, 2)]
    [InlineData("wave/lockdown-ai", 1, 1)] [InlineData("wave/lockdown-ai", 2, 2)]
    [InlineData("wave/brood", 0, 1)] [InlineData("wave/brood", 0, 2)]
    [InlineData("wave/specimen-zero", 1, 1)] [InlineData("wave/specimen-zero", 1, 2)]
    [InlineData("wave/foreman", 1, 1)] [InlineData("wave/foreman", 2, 2)]
    [InlineData("wave/retriever", 1, 1)] [InlineData("wave/retriever", 1, 2)]
    public void A_bot_that_looks_ahead_takes_less_from_each_boss_on_Ascension_5(string wave, int phase, int players)
    {
        int seeds = wave == "wave/brood" ? 12 : 6; // its crowd makes single fights differ a lot
        float old = TakenAtTheBoss(Old, wave, phase, players, seeds), now = TakenAtTheBoss(New, wave, phase, players, seeds);
        output.WriteLine($"{wave} phase {phase + 1}, {players}P: {old:0} -> {now:0} damage a minute");
        Assert.True(now < old * 0.9f, $"{wave} {players}P: {old:0} -> {now:0}");
    }

    [Fact]
    public void A_bot_that_knows_a_shield_shoots_what_stands_behind_it()
    {
        float Hurt(BotProfile profile)
        {
            float sum = 0f;
            for (ulong seed = 1; seed <= 6; seed++)
            {
                var w = new World(C, new WorldSetup { PlayerCount = 1, PlayerWeapons = ["weapon/security-smg"], Arena = "arena/warden-yard", Seed = seed });
                w.SetPlayerPosition(0, 0f, 0f);
                var commands = new PlayerCommand[SimConstants.MaxPlayers];
                int[] behind = [w.SpawnEnemy("enemy/twin-spitter", 9f, 0f), w.SpawnEnemy("enemy/twin-spitter", 9f, 2f)];
                w.SpawnEnemy("enemy/riot-guard", 4f, 0f);
                float hp = behind.Sum(id => w.FindEnemy(id)!.Value.Hp);
                for (int t = 0; t < 10 * SimConstants.TickRate; t++)
                {
                    BotInput.Fill(w, commands, profile: profile);
                    w.Step(commands);
                    w.SetHpForTest(0, w.MaxHp(0));
                    sum += behind.Sum(id => MathF.Max(0f, w.FindEnemy(id)?.Hp ?? 0f)) / hp; // how long they last
                }
            }
            return sum / 6 / SimConstants.TickRate;
        }
        float old = Hurt(Old), now = Hurt(New);
        output.WriteLine($"two spitters behind a riot guard last {old:0.0} -> {now:0.0} s");
        Assert.True(now < old * 0.85f, $"{old:0.0} -> {now:0.0} s");
    }

    [Fact]
    public void A_bot_that_knows_the_Sapper_goes_for_it_first_at_the_engine()
    {
        string wave = "wave/lift-ascend";
        var w = new World(C, new WorldSetup { PlayerCount = 1, Wave = wave, Arena = C.Wave(wave).Def.Arena, Seed = 4, PlayerWeapons = ["weapon/security-smg"] });
        var idle = new PlayerCommand[SimConstants.MaxPlayers];
        w.Step(idle);
        w.SetGodMode(0, true);
        GuardedState g = w.Guarded[0];
        for (int i = 0; i < 6; i++) w.SpawnEnemy("enemy/cutter", g.X - 1.5f + i * 0.6f, g.Y + g.HalfD + 1f);
        for (int t = 0; t < 2400 && w.Guarded[0].Hp > w.Guarded[0].MaxHp * 0.84f; t++)
        {
            w.SetPlayerPosition(0, -g.X, -g.Y - 6f); // out of the way: its gun would shoot them
            w.Step(idle);
        }
        Assert.True(w.Guarded[0].Running && w.Guarded[0].Hp <= w.Guarded[0].MaxHp * 0.85f, "somebody has to be cutting it");
        int sapper = w.SpawnEnemy("enemy/sapper", g.X - 2f, g.Y + g.HalfD + 1f);
        EnemyState s = w.FindEnemy(sapper)!.Value;
        string Target(BotProfile profile)
        {
            float best = float.MaxValue, x = 0f, y = 0f;
            Assert.True(BotGuard.AtTheEngine(w, 0, s.X + 4f, s.Y, ref best, ref x, ref y, profile));
            foreach (EnemyState e in w.Enemies) if (e.X == x && e.Y == y) return C.EnemyList[e.Def].Id;
            return "nothing";
        }
        Assert.Equal("enemy/sapper", Target(New));
        Assert.Equal("enemy/cutter", Target(Old)); // the nearest
    }

    [Theory]
    [InlineData("skilled", "skilled-v1")] [InlineData("human-normal", "human-normal-v1")] [InlineData("novice", "novice-v1")]
    public void The_old_bots_stay_as_they_were(string now, string old)
    {
        BotProfile v1 = BotProfile.ByName(old), v2 = BotProfile.ByName(now);
        Assert.False(v1.LooksAhead);
        Assert.Equal((0f, 0f, 1f), (v1.DashOutChance, v1.KnowsMoves, v1.Attention));
        Assert.True(v2.LooksAhead && v2.AimErrorDeg > 0f && v2.HandAimShare < 1f, "nobody aims perfectly");
        Assert.True(v2.ReactionTicks >= 15, "a quarter of a second is quick for a person");
    }

    /// <summary>Nobody can die, but everyone stays at a fifth of their health: does a hurt bot still do the objective?</summary>
    [Theory]
    [InlineData("wave/checkpoint-hold")] [InlineData("wave/labs-nest")] [InlineData("wave/lockdown-ai")]
    public void A_hurt_bot_still_goes_to_the_objective(string wave)
    {
        (int Done, float Seconds) Play(bool stays)
        {
            int done = 0, ticks = 0;
            for (ulong seed = 1; seed <= 6; seed++)
            {
                var w = new World(C, new WorldSetup { PlayerCount = 1, Wave = wave, Arena = C.Wave(wave).Def.Arena, Seed = seed, Difficulty = "difficulty/hard", PlayerWeapons = ["weapon/security-smg"] });
                w.SetGodMode(0, true);
                foreach (string gun in new[] { "weapon/security-smg", "weapon/railgun", "weapon/revolver" }) w.AddWeapon(0, gun, 3);
                var commands = new PlayerCommand[SimConstants.MaxPlayers];
                BotProfile bot = BotProfile.HumanNormal with { StaysInTheFight = stays };
                while (w.Wave is { Status: Encounters.ObjectiveStatus.Running } && w.Tick < 240 * SimConstants.TickRate)
                {
                    w.SetHpForTest(0, w.MaxHp(0) * 0.2f);
                    BotInput.Fill(w, commands, profile: bot);
                    w.Step(commands);
                }
                if (w.Wave is { Status: Encounters.ObjectiveStatus.Success }) done++;
                ticks += w.Tick;
            }
            return (done, ticks / 6f / SimConstants.TickRate);
        }
        (int Done, float Seconds) old = Play(false), now = Play(true);
        output.WriteLine($"{wave}: done {old.Done} -> {now.Done} of 6, {old.Seconds:0} -> {now.Seconds:0} s");
        Assert.True(now.Done > old.Done || now.Done == old.Done && now.Seconds < old.Seconds * 0.8f, $"{wave}: {old} -> {now}");
        foreach (string id in new[] { "perfect", "skilled-v1", "human-normal-v1", "novice-v1" }) Assert.False(BotProfile.ByName(id).StaysInTheFight);
    }

    [Theory]
    [InlineData("fusion-seeking")] [InlineData("sensible")]
    public void A_fusion_is_kept_and_money_is_spent(string policy)
    {
        var fused = C.RecipeList.Select(r => "sell " + r.Result).ToHashSet();
        BotRunSummary runs = BotRunner.Run(C, new BotRunOptions
        {
            Seeds = 6, Players = 1, Run = "run/two-biomes", Difficulty = "difficulty/a3", God = true, Profile = BotProfile.Skilled,
            Policies = [policy], BudgetMsPerTick = TestBudget.Ms, Jobs = 3,
        });
        Assert.DoesNotContain(runs.Runs.SelectMany(r => r.Choices.Keys), fused.Contains);
        Assert.Contains(runs.Runs.SelectMany(r => r.Choices.Keys), k => k.StartsWith("fuse", StringComparison.Ordinal));
        output.WriteLine($"{policy}: money left {string.Join(", ", runs.Runs.Select(r => r.CurrencyLeft))}; items bought {string.Join(", ", runs.Runs.Select(r => r.Choices.Where(k => k.Key.StartsWith("buy item/", StringComparison.Ordinal)).Sum(k => k.Value)))}");
        Assert.All(runs.Runs, r => Assert.True(r.Choices.Where(k => k.Key.StartsWith("buy item/", StringComparison.Ordinal)).Sum(k => k.Value) >= 5, "a full loadout still leaves items to buy"));
    }
}
