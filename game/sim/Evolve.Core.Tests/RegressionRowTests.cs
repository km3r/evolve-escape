using Evolve.Core.Bots;
using Evolve.Core.Content;
using Evolve.Core.Encounters;
using Evolve.Core.Replay;
using Evolve.Core.Runs;
using Evolve.Core.Simulation;

namespace Evolve.Core.Tests;

/// <summary>Rows of <c>docs/qa/regression.md</c> that were "partial", "weak" or "no" until the 0.2 QA pass (0.2 Issue 3). Each test names its row.</summary>
public class RegressionRowTests
{
    private static readonly PlayerCommand[] Idle = new PlayerCommand[SimConstants.MaxPlayers];

    private static RunSession Session(int players = 1, string run = "run/biome-1", ulong seed = 3)
    {
        var s = new RunSession(TestContent.Base, new WorldSetup { PlayerCount = players, Run = run, Seed = seed,
                                                              PlayerWeapons = Enumerable.Repeat("weapon/security-smg", players).ToArray() });
        s.Console("god all on");
        return s;
    }

    private static void Win(RunSession s)
    {
        Assert.True(s.Console("wave win").Ok);
        Assert.True(s.World.InBreak);
    }

    private static void ReadyAll(RunSession s)
    {
        for (int p = 0; p < s.World.Setup.PlayerCount; p++) Assert.True(s.Act(new BreakCommand(p, "action/ready")).Ok);
        for (int t = 0; t < 20 * SimConstants.TickRate && s.World.InBreak; t++) s.Step(Idle); // a vote's grace at 2P+
        Assert.False(s.World.InBreak);
    }

    // ---------------------------------------------------------------- TP-M2-03/04

    /// <summary>At least one command per break action that can't apply in a solo break after wave 1 with no money.</summary>
    private static readonly BreakCommand[] Impossible =
    [
        new(0, "action/pick", Index: 99), new(0, "action/reroll-pick"), new(0, "action/buy", Index: 99), new(0, "action/buy", Index: 0),
        new(0, "action/buy-fuse", Index: 0), new(0, "action/buy-fuse", "99", 0), new(0, "action/sell", Index: 99), new(0, "action/reroll-shop"),
        new(0, "action/lock", Index: 99), new(0, "action/combine", Index: 99), new(0, "action/combine", Index: 0), new(0, "action/fuse", Index: 0),
        new(0, "action/fuse", "0", 0), new(0, "action/ready", Index: 0), new(0, "action/gift", Index: 1), new(0, "action/gift", "5", 1),
        new(0, "action/pass", Index: 1), new(0, "action/pass", "0", 1), new(0, "action/pool", "1,2", 0), new(0, "action/pool", "a,b,c,d", 0),
        new(0, "action/pool", "0,5,0,0", 0), new(0, "action/pool-answer"), new(0, "action/pool-answer", "accept"), new(0, "action/pool-cancel"),
        new(0, "action/trade-answer", "accept", 7), new(0, "action/trade-answer", "decline", 7), new(0, "action/trade-answer", "maybe", 7), new(0, "action/trade-cancel", Index: 7),
        new(0, "action/charge-buy"), new(0, "action/charge-answer", "accept"), new(0, "action/charge-answer"), new(0, "action/charge-cancel"),
        new(0, "action/vote", Index: 0),
    ];

    [Fact]
    public void EveryBreakAction_RejectsWhatItCantDo_WithAReason_AndChangesNothing()
    {
        RunSession s = Session();
        s.Console("level"); // a pick is waiting, so "no such card" and "can't afford" are reached
        Win(s);
        World w = s.World;
        Assert.Equal(-1, w.VoteSlot);
        Assert.Equal(0, w.Currency(0));
        // A new action has to add its row here.
        Assert.Empty(w.Content.Plugins.BreakActions.Select(a => a.Id).Except(Impossible.Select(c => c.Action)));
        foreach (BreakCommand c in Impossible)
        {
            ulong before = w.ComputeHash();
            ActionResult r = s.Act(c);
            Assert.False(r.Ok, $"{c} was accepted");
            Assert.False(string.IsNullOrWhiteSpace(r.Reason), $"{c} gave no reason");
            Assert.True(before == w.ComputeHash(), $"{c} changed the world");
        }
        Assert.Empty(s.BuildReplay().Actions); // rejected commands aren't recorded
    }

    // ---------------------------------------------------------------- TP-M2-05

    /// <summary>A 4-player run to the break after slot 6, with <paramref name="branch"/> (1-based) at the second choice; every wallet holds 2000.</summary>
    private static RunSession AtSlotSixBreak(int branch)
    {
        RunSession s = Session(4);
        s.Console("run goto 5");
        Win(s);
        for (int p = 0; p < 4; p++) Assert.True(s.Act(new BreakCommand(p, "action/vote", Index: branch - 1)).Ok);
        ReadyAll(s);
        Win(s);
        for (int p = 1; p <= 4; p++) Assert.True(s.Console($"give currency 2000 {p}").Ok);
        return s;
    }

    [Fact]
    public void FourPlayerRuns_WithEveryBreakAction_ReplayExactly()
    {
        var used = new HashSet<string>();
        void Do(RunSession s, int slot, string action, string? target = null, int index = -1)
        {
            ActionResult r = s.Act(new BreakCommand(slot, action, target, index));
            Assert.True(r.Ok, $"{action}: {r.Reason}");
        }
        void Done(RunSession s)
        {
            ReadyAll(s);
            for (int t = 0; t < 300; t++) s.Step(Idle);
            ReplayData replay = s.BuildReplay();
            Assert.True(ReplayVerifier.Verify(TestContent.Base, replay).Ok);
            foreach (ActionRecord a in replay.Actions) used.Add(a.Action);
        }

        // The Special shop: revive charges, and everything a player does alone.
        RunSession shop = AtSlotSixBreak(2);
        World w = shop.World;
        Do(shop, 0, "action/charge-buy");
        Do(shop, 0, "action/charge-cancel");
        Do(shop, 1, "action/charge-buy");
        foreach (int p in new[] { 0, 2, 3 }) Do(shop, p, "action/charge-answer", "accept");
        shop.Console("level 1");
        while (w.CurrentOffer(0)!.Kind == PickKind.Item) Do(shop, 0, "action/pick", "replace", 0);
        Do(shop, 0, "action/reroll-pick");
        Do(shop, 0, "action/pick", "replace", 0);
        Do(shop, 1, "action/lock", index: 0);
        Do(shop, 1, "action/reroll-shop");
        Do(shop, 1, "action/buy", index: 0);
        shop.Console("give weapon security-smg 3");
        Do(shop, 2, "action/combine", index: 0);
        shop.Console("give weapon railgun 3 2");
        shop.Console("give weapon tesla-coil 3 2");
        Do(shop, 2, "action/fuse", "2", 1);
        shop.Console("give weapon flare-pistol 3");
        Do(shop, 2, "action/sell", index: w.WeaponCount(2) - 1);
        // A card that fuses into a held weapon: give P4 the partner of something the shop really stocks.
        var held = w.ShopOffers(3).ToArray().Select((o, i) => (o, i)).Where(x => x.o is { Kind: ShopOfferKind.Weapon } && TestContent.Base.RecipeList.Any(k => k.Parents.Contains(x.o!.Value.Id))).ToList();
        for (int k = 0; k < 40 && !held.Any(x => x.o!.Value.Tier >= 2); k++)
        {
            Do(shop, 3, "action/reroll-shop");
            shop.Console("give currency 200 4");
            held = [.. w.ShopOffers(3).ToArray().Select((o, i) => (o, i)).Where(x => x.o is { Kind: ShopOfferKind.Weapon } && TestContent.Base.RecipeList.Any(k2 => k2.Parents.Contains(x.o!.Value.Id)))];
        }
        (ShopOffer? card, int at) = held.First(x => x.o!.Value.Tier >= 2);
        string partner = TestContent.Base.RecipeList.First(k => k.Parents.Contains(card!.Value.Id)).Parents.First(x => x != card!.Value.Id);
        shop.Console($"give weapon {partner[7..]} 4 2");
        Do(shop, 3, "action/buy-fuse", (w.WeaponCount(3) - 1).ToString(System.Globalization.CultureInfo.InvariantCulture), at);
        // No ReadyAll replay step beyond the boss slot: it runs for 5 s.
        Done(shop);

        // The Exchange: gifts, passes and pools.
        RunSession market = AtSlotSixBreak(3);
        w = market.World;
        Assert.True(w.ExchangeOpen);
        Do(market, 0, "action/gift", "20", 1);
        Do(market, 1, "action/trade-answer", "accept", w.Trades[0].Id);
        Do(market, 2, "action/gift", "20", 3);
        Do(market, 2, "action/trade-cancel", index: w.Trades[0].Id);
        market.Console("give weapon flare-pistol 1");
        Do(market, 0, "action/pass", "1", 1);
        Do(market, 1, "action/trade-answer", "decline", w.Trades[0].Id);
        int buy = Array.FindIndex(w.ShopOffers(0).ToArray(), o => o != null);
        string ask = $"0,{Math.Max(5, w.ShopOffers(0)[buy]!.Value.Price / 3)},0,0";
        Do(market, 0, "action/pool", ask, buy);
        Do(market, 0, "action/pool-cancel");
        Do(market, 0, "action/pool", ask, buy);
        Do(market, 1, "action/pool-answer", "accept");
        Done(market);

        Assert.Empty(TestContent.Base.Plugins.BreakActions.Select(a => a.Id).Except(used));
    }

    // ---------------------------------------------------------------- TP-M2-13

    [Fact]
    public void MutationRerolls_HaveTheirOwnCounter_WhichStartsOverNextBreak()
    {
        RunSession s = Session(run: "run/test-3");
        s.Console("level 1");
        s.Console("level 1"); // P1 twice: level 1 is a stat pick, level 2 a mutation
        Win(s);
        World w = s.World;
        while (w.CurrentOffer(0)!.Kind == PickKind.Stat) Assert.True(s.Act(new BreakCommand(0, "action/pick", Index: 0)).Ok);
        Assert.Equal(PickKind.Mutation, w.CurrentOffer(0)!.Kind);
        int stat = w.RerollCost(0, PickKind.Stat), first = w.RerollCost(0, PickKind.Mutation);
        s.Console("give currency 200");
        int paid = 0;
        for (int k = 0; k < 3; k++)
        {
            int cost = w.RerollCost(0, PickKind.Mutation), money = w.Currency(0);
            Assert.True(s.Act(new BreakCommand(0, "action/reroll-pick")).Ok);
            Assert.Equal(money - cost, w.Currency(0));
            paid += cost;
        }
        Assert.True(paid > 3 * first && w.RerollCost(0, PickKind.Mutation) > first);
        Assert.Equal(stat, w.RerollCost(0, PickKind.Stat)); // the stat counter didn't move
        ReadyAll(s);
        Win(s);
        RerollRulesDef r = TestContent.Base.Progression.Rerolls;
        Assert.Equal(Math.Max(r.Min, (int)MathF.Round(r.MutationPickFactor * (r.Base + r.PerWave * (w.PriceWave - 1)))), w.RerollCost(0, PickKind.Mutation));
    }

    // ---------------------------------------------------------------- TP-M2-36

    public static TheoryData<string> Evolved()
    {
        var d = new TheoryData<string>();
        foreach (RecipeDef r in TestContent.Base.RecipeList) d.Add(r.Result);
        return d;
    }

    /// <summary>No Evolved weapon is dead weight in either mode: it hurts a Brute beside you with the stick idle and with it aimed.</summary>
    [Theory]
    [MemberData(nameof(Evolved))]
    public void EveryEvolvedWeapon_HurtsIdle_AndByHand(string weapon)
    {
        foreach (bool byHand in new[] { false, true })
        {
            var w = new World(TestContent.Base, new WorldSetup { PlayerCount = 1, PlayerLoadouts = [[weapon]] });
            w.SetGodMode(0, true);
            (float x, float y) = w.Position(0);
            int id = w.SpawnEnemy("enemy/brute", x + 2.5f, y);
            float hp = w.Enemies[0].Hp;
            var aim = new PlayerCommand[SimConstants.MaxPlayers];
            bool hurt = false;
            for (int t = 0; t < 10 * SimConstants.TickRate && !hurt; t++)
            {
                if (byHand && w.Enemies.Length > 0)
                {
                    float dx = w.Enemies[0].X - w.Position(0).X, dy = w.Enemies[0].Y - w.Position(0).Y, d = MathF.Max(0.01f, MathF.Sqrt(dx * dx + dy * dy));
                    aim[0] = new PlayerCommand(0f, 0f, dx / d, dy / d, 0);
                }
                w.Step(byHand ? aim : Idle);
                hurt = !w.Enemies.ToArray().Any(e => e.Id == id && e.Hp >= hp);
            }
            Assert.True(hurt, $"{weapon} {(byHand ? "by hand" : "idle")}: no damage in 10 s");
        }
    }

    // ---------------------------------------------------------------- C1 (S-4, interactions.md §8)

    /// <summary>Three Galvanic Bone Saws with Volt 3 and a Cryo Failure in a 300 Crawler crowd: the chain Shatters stay in their budget.</summary>
    [Fact]
    public void ChainShatters_InACrowd_StayInBudget()
    {
        string[] volt = ["galvanic-serum", "overclock-serum", "ionized-serum", "synapse-relay"];
        var s = new RunSession(TestContent.Base, new WorldSetup
        {
            PlayerCount = 4, Seed = 4, PlayerCharacters = ["character/baseline", "character/baseline", "character/baseline", "character/cryo-failure"],
            PlayerLoadouts = [["weapon/bone-saw"], ["weapon/bone-saw"], ["weapon/coilgun"], ["weapon/railgun", "weapon/security-smg"]],
        });
        World w = s.World;
        s.Console("god all on");
        Assert.True(s.Console("tune enemyHp 8").Ok); // they live long enough to be frozen: the harder case for a per-target limit
        for (int p = 1; p <= 3; p++) foreach (string m in volt) Assert.True(s.Console($"give mutation {m} {p}").Ok);
        int shatter = TestContent.Base.Reactions.ToList().FindIndex(r => r.Id == "reaction/shatter");
        var at = new Dictionary<int, List<int>>();
        var commands = new PlayerCommand[SimConstants.MaxPlayers];
        int waiting = 0, total = 0;
        for (int t = 0; t < 20 * SimConstants.TickRate; t++)
        {
            while (w.Enemies.Length < 300) w.SpawnEnemy("enemy/crawler", ((t * 7 + w.Enemies.Length * 13) % 240 - 120) / 10f, ((t * 11 + w.Enemies.Length * 17) % 160 - 80) / 10f);
            // The Cryo ally at their very best: everything near the team is chilled again and again.
            if (t % 10 == 0)
                foreach (EnemyState e in w.Enemies.ToArray())
                    if (MathF.Abs(e.X) < 5f && MathF.Abs(e.Y) < 5f) w.ApplyStatusFromHit(e.Id, "status/chill", owner: 3, stacks: 5, hitDamage: 10f);
            BotInput.Fill(w, commands);
            for (int p = 0; p < 4; p++) commands[p] = new PlayerCommand(0f, 0f, commands[p].AimX, commands[p].AimY, 0); // back to back, so chill and jolt meet
            s.Step(commands);
            waiting = w.EffectQueue.Pending > 0 ? waiting + 1 : 0;
            Assert.True(waiting <= 1, $"effects carried over {waiting} ticks in a row at tick {w.Tick}");
            foreach (SimEvent e in w.Events)
            {
                if (e.Type != SimEventType.Reaction || (int)e.Amount != shatter) continue;
                total++;
                if (!at.TryGetValue(e.EntityId, out List<int>? ticks)) at[e.EntityId] = ticks = [];
                ticks.Add(w.Tick);
            }
        }
        Assert.True(total > 20, $"only {total} Shatters: the scene doesn't test the budget");
        foreach ((int id, List<int> ticks) in at)
            for (int i = 2; i < ticks.Count; i++) Assert.True(ticks[i] - ticks[i - 2] >= SimConstants.TickRate, $"enemy {id}: 3 Shatters within a second");
        Assert.Equal(0, w.EffectQueue.DroppedByCap);
    }

    // ---------------------------------------------------------------- TP-M3-24

    [Fact]
    public void AShutVent_SpawnsNothing()
    {
        var w = new World(TestContent.Base, new WorldSetup { PlayerCount = 1, Wave = "wave/cellblock-lockdown", Seed = 9, PlayerWeapons = ["weapon/security-smg"] });
        w.SetGodMode(0, true);
        for (int t = 0; t < 3 * SimConstants.TickRate; t++) w.Step(Idle);
        EnemyState vent = w.Enemies.ToArray().First(e => e.Id == w.MarkedTargets[0]);
        float Distance(SpawnMarker m, EnemyState v) => MathF.Sqrt((m.X - v.X) * (m.X - v.X) + (m.Y - v.Y) * (m.Y - v.Y));
        (int AtIt, int Elsewhere) Count(int seconds)
        {
            int at = 0, away = 0;
            for (int t = 0; t < seconds * SimConstants.TickRate; t++)
            {
                w.Step(Idle);
                foreach (SpawnMarker m in w.SpawnMarkers) if (Distance(m, vent) < 3f) at++; else away++;
            }
            return (at, away);
        }
        Assert.True(Count(20).AtIt > 0, "an open vent spawns");
        Assert.True(w.KillEnemy(vent.Id, 0));
        Count(3); // markers already on the floor still hatch
        (int atShut, int elsewhere) = Count(20);
        Assert.Equal(0, atShut);
        Assert.True(elsewhere > 0, "the others go on");
    }

    // ---------------------------------------------------------------- TP-M3-37

    [Theory]
    [InlineData(1, "", 2, VoteReason.NoVotes)]          // nobody votes: the default (Survive)
    [InlineData(1, "0", 0, VoteReason.Majority)]
    [InlineData(2, "1,1", 1, VoteReason.Majority)]
    [InlineData(2, "-2,-2", 2, VoteReason.NoVotes)]     // "no vote" counts for nothing
    [InlineData(3, "0,1,1", 1, VoteReason.Majority)]
    [InlineData(3, "-2,0,-2", 0, VoteReason.Majority)]  // one vote is enough
    [InlineData(4, "0,1,2,1", 1, VoteReason.Majority)]
    [InlineData(4, "0,0,1,1", -1, VoteReason.Tie)]
    [InlineData(4, "0,1,2,-2", -1, VoteReason.Tie)]
    public void Votes_ResolveByTheTable_AndReplay(int players, string votes, int expected, VoteReason reason)
    {
        RunSession s = Session(players);
        Win(s);
        ReadyAll(s);
        Win(s);
        Assert.Equal(2, s.World.VoteSlot);
        int[] cast = [.. votes.Split(',', StringSplitOptions.RemoveEmptyEntries).Select(v => int.Parse(v, System.Globalization.CultureInfo.InvariantCulture))];
        for (int p = 0; p < cast.Length; p++) Assert.True(s.Act(new BreakCommand(p, "action/vote", Index: cast[p])).Ok);
        ReadyAll(s);
        int chosen = s.World.ChosenBranch(2);
        if (expected >= 0) Assert.Equal(expected, chosen);
        else Assert.Contains(chosen, cast); // a tie picks one of the tied
        Assert.Equal(reason, s.World.VoteResultAt(2).Reason);
        Assert.True(ReplayVerifier.Verify(TestContent.Base, s.BuildReplay()).Ok);
    }

    // ---------------------------------------------------------------- TP-M3-39/40

    [Theory]
    [InlineData(1)]
    [InlineData(4)]
    public void ABonusItem_IsGivenOnceToEveryone_AndLostWhenTheWaveFails(int players)
    {
        foreach (bool won in new[] { true, false })
        {
            RunSession s = Session(players);
            s.Console("run goto 2");
            Win(s);
            for (int p = 0; p < players; p++) s.Act(new BreakCommand(p, "action/vote", Index: 0)); // Hunt + Bonus item
            ReadyAll(s);
            int[] before = [.. Enumerable.Range(0, players).Select(p => s.World.PendingPicks(p).Count(k => k.Kind == PickKind.Item))]; // the starting pick, skipped here
            if (won) Win(s);
            else
            {
                s.Console("wave time 1000"); // past the hard limit
                s.Step(Idle);
                Assert.True(s.World.InBreak && s.World.WaveTimedOut);
            }
            Assert.Equal(won, s.World.SlotOutcomes[2].RewardPaid);
            for (int p = 0; p < players; p++) Assert.Equal(before[p] + (won ? 1 : 0), s.World.PendingPicks(p).Count(k => k.Kind == PickKind.Item));
            if (!won) continue;
            ReadyAll(s);
            Win(s);
            Assert.Equal("branch-reward/bonus-item", s.World.SlotAt(3).Reward); // the Warden pays one of its own
            for (int p = 0; p < players; p++) Assert.Equal(before[p] + 2, s.World.PendingPicks(p).Count(k => k.Kind == PickKind.Item)); // so the Hunt's came once
        }
    }

    // ---------------------------------------------------------------- TP-M3-44

    [Fact]
    public void TheSpecialShop_IsGoneInTheNextBreak()
    {
        RunSession s = Session(run: "run/two-biomes"); // the boss isn't the last fight here, so there is a next break
        s.Console("run goto 5");
        Win(s);
        Assert.Equal(5, s.World.VoteSlot);
        int cards = s.World.ShopOffers(0).Length, fee = s.World.FusionFee(0);
        Assert.True(s.Act(new BreakCommand(0, "action/vote", Index: 1)).Ok); // Lockdown (hardened) + Special shop
        ReadyAll(s);
        Win(s);
        Assert.True(s.World.SpecialShopOpen);
        Assert.Equal(cards + 1, s.World.ShopOffers(0).Length);
        ReadyAll(s);
        Win(s);
        Assert.False(s.World.SpecialShopOpen);
        Assert.Equal(cards, s.World.ShopOffers(0).Length);
        Assert.True(s.World.FusionFee(0) >= fee, "the discount is gone too");
    }

    // ---------------------------------------------------------------- TP-M3-87

    [Theory]
    [InlineData(1, 1)]
    [InlineData(1, 0)]
    [InlineData(2, 2)]
    [InlineData(4, 0)]
    public void TheLastKill_BeatsAWipeOnTheSameTick_AndSpendsNoCharge(int players, int charges)
    {
        // The same run twice: first to learn the tick the quota falls on, then with everyone dropped just before that tick.
        // Their last shots are in the air, so the kill is a real one.
        RunSession Play(int until)
        {
            RunSession s = Session(players);
            s.Console("run goto 2"); // Purge
            s.Console($"charges {charges}");
            Assert.Equal("wave-type/purge", s.World.Wave!.Value.Type);
            var commands = new PlayerCommand[SimConstants.MaxPlayers];
            while (!s.World.InBreak && s.World.Tick < until)
            {
                BotInput.Fill(s.World, commands);
                s.Step(commands);
            }
            return s;
        }
        int last = Play(int.MaxValue).World.Tick;
        RunSession run = Play(last - 1);
        World w = run.World;
        Assert.False(w.InBreak);
        run.Console("god all off");
        for (int p = 0; p < players; p++) w.DamagePlayer(p, 100000f);
        Assert.All(Enumerable.Range(0, players), p => Assert.True(w.IsOut(p)));
        run.Step(Idle);
        Assert.True(w.InBreak, "the team wins the wave");
        Assert.Equal(SlotResult.Cleared, w.SlotOutcomes[1].Result);
        Assert.Equal(charges, w.ReviveCharges);
        Assert.All(Enumerable.Range(0, players), p => Assert.False(w.IsOut(p)));
    }
}
