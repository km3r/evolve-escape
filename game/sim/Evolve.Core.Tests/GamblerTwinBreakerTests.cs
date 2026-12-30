using System.Text.Json.Nodes;
using Evolve.Core.Content;
using Evolve.Core.Effects;
using Evolve.Core.Profile;
using Evolve.Core.Replay;
using Evolve.Core.Runs;
using Evolve.Core.Simulation;
using Xunit;

namespace Evolve.Core.Tests;

/// <summary>Q-220 batch 3: The Gambler (swinging prices), Twin (shared base stats), Breaker (melee only) and their implants and challenges.</summary>
public class GamblerTwinBreakerTests
{
    private const string Gambler = "character/the-gambler", Twin = "character/twin", Breaker = "character/breaker", Baseline = "character/baseline", Bulwark = "character/bulwark";
    private static readonly PlayerCommand[] Idle = new PlayerCommand[SimConstants.MaxPlayers];
    private static ContentSet C => TestContent.Base;

    private static World Room(params string[] characters)
    {
        var w = new World(C, new WorldSetup { PlayerCount = characters.Length, Arena = "arena/cellblock-a", Seed = 9, PlayerCharacters = characters });
        for (int p = 0; p < characters.Length; p++)
        {
            w.SetPlayerPosition(p, 0f, p * -2f);
            w.SetGodMode(p, true);
        }
        return w;
    }

    private static PlayerLinkDef Link => C.Character(Twin).Link!;

    private static void Steps(World w, int n) { for (int t = 0; t < n; t++) w.Step(Idle); }
    private static float Stat(World w, string id, int p = 0) => w.PlayerStat(p, C.Stats.Get(id)).Value;

    // ---------------------------------------------------------------- The Gambler

    private static World Shop(string character, ulong seed, int players = 1)
    {
        var s = new RunSession(C, new WorldSetup { PlayerCount = players, PlayerCharacters = [.. Enumerable.Repeat(character, players)], Run = "run/biome-1", Seed = seed });
        for (int p = 0; p < players; p++) s.World.SetGodMode(p, true);
        s.World.EndWaveNow(true);
        for (int t = 0; t < 10 && !s.World.InBreak; t++) s.Step(Idle);
        Assert.True(s.World.InBreak);
        return s.World;
    }

    [Fact]
    public void Gambler_prices_swing_both_ways_and_stay_within_30_percent()
    {
        bool below = false, above = false;
        for (ulong seed = 1; seed <= 12; seed++)
            foreach (ShopOffer? card in Shop(Gambler, seed).ShopOffers(0))
            {
                ShopOffer o = card!.Value;
                Assert.True(o.Normal > 0);
                Assert.InRange(o.Price, MathF.Floor(o.Normal * 0.7f), MathF.Ceiling(o.Normal * 1.3f));
                below |= o.Price < o.Normal;
                above |= o.Price > o.Normal;
            }
        Assert.True(below && above);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(4)]
    public void Everyone_else_pays_the_normal_price(int players)
    {
        World w = Shop(Baseline, 3, players);
        for (int p = 0; p < players; p++)
            foreach (ShopOffer? card in w.ShopOffers(p)) Assert.Equal(0, card!.Value.Normal);
    }

    [Fact]
    public void A_locked_card_keeps_its_price_through_a_reroll()
    {
        World w = Shop(Gambler, 5);
        ShopOffer first = w.ShopOffers(0)[0]!.Value;
        w.AddCurrency(0, 500);
        Assert.True(w.ToggleLock(0, 0).Ok);
        Assert.True(w.RerollShop(0).Ok);
        Assert.Equal(first with { Locked = true }, w.ShopOffers(0)[0]!.Value);
    }

    private static RunSession Fight(ulong seed, params string[] characters)
    {
        var s = new RunSession(C, new WorldSetup { PlayerCount = characters.Length, PlayerCharacters = characters, Run = "run/biome-1", Seed = seed });
        StartNextWave(s);
        for (int p = 0; p < characters.Length; p++) s.World.SetPlayerPosition(p, 0f, p * -2f);
        s.Step(Idle);
        return s;
    }

    /// <summary>Out of a break (the starting picks too) and into the first tick of the wave.</summary>
    private static void StartNextWave(RunSession s)
    {
        for (int t = 0; t < 1200 && s.World.InBreak; t++)
        {
            Evolve.Core.Bots.BotBreak.Act(s);
            s.Step(Idle);
        }
        Assert.False(s.World.InBreak);
    }

    [Fact]
    public void The_gambler_rolls_one_bonus_for_each_wave_and_loses_it_at_its_end()
    {
        var seen = new HashSet<string>();
        for (ulong seed = 1; seed <= 24; seed++)
        {
            RunSession s = Fight(seed, Gambler, Baseline);
            s.World.SetGodMode(0, true);
            s.World.SetGodMode(1, true);
            ModifierDef roll = s.World.WaveRoll(0)!;
            Assert.Null(s.World.WaveRoll(1)); // only the Gambler's
            seen.Add(roll.Stat);
            float with = roll.Op == ModifierOp.Flat ? Stat(s.World, roll.Stat) : s.World.DamageModifiers(0).Increased;
            s.World.EndWaveNow(true);
            for (int t = 0; t < 10 && !s.World.InBreak; t++) s.Step(Idle);
            Assert.True(s.World.InBreak);
            Assert.Null(s.World.WaveRoll(0));
            float without = roll.Op == ModifierOp.Flat ? Stat(s.World, roll.Stat) : s.World.DamageModifiers(0).Increased;
            Assert.Equal(roll.Value, with - without, 3);
        }
        Assert.Equal(C.Character(Gambler).WaveRolls.Length, seen.Count);
    }

    // ---------------------------------------------------------------- Twin

    [Theory]
    [InlineData(0)] // the Twin itself
    [InlineData(1)] // the ally it holds
    public void The_link_breaks_once_a_wave_to_keep_either_of_the_two_up(int hurt)
    {
        RunSession s = Fight(3, Twin, Baseline);
        World w = s.World;
        Assert.Equal(1, w.LinkedTo(0));
        w.DamagePlayer(hurt, 9999f);
        Assert.False(w.IsOut(hurt));
        Assert.InRange(w.Hp(hurt), 0.25f * w.MaxHp(hurt), 0.35f * w.MaxHp(hurt));
        Assert.True(w.IsInvulnerable(hurt) && w.LinkBroken(0));
        Assert.Contains(w.Events, e => e.Type == SimEventType.Cue && e.Owner == hurt && e.EntityId == 1 - hurt && e.Flags == C.CueIndex(EngineCues.LinkSaved));
        s.Step(Idle);
        Assert.Equal(-1, w.LinkedTo(0)); // still in reach, but broken
        for (int t = 0; t < 180 && w.IsInvulnerable(hurt); t++) s.Step(Idle);
        w.DamagePlayer(hurt, 9999f);
        Assert.True(w.IsOut(hurt));
        for (int p = 0; p < 2; p++) w.SetGodMode(p, true);
        w.EndWaveNow(true);
        for (int t = 0; t < 10 && !w.InBreak; t++) s.Step(Idle);
        Assert.True(w.InBreak);
        StartNextWave(s);
        s.Step(Idle);
        Assert.False(w.LinkBroken(0));
    }

    [Fact]
    public void A_twin_with_nobody_in_reach_is_not_saved()
    {
        RunSession s = Fight(3, Twin, Baseline);
        s.World.SetPlayerPosition(1, 0f, -12f);
        s.Step(Idle);
        Assert.Equal(-1, s.World.LinkedTo(0));
        s.World.DamagePlayer(0, 9999f);
        Assert.True(s.World.IsOut(0));
        s.World.DamagePlayer(1, 9999f);
        Assert.True(s.World.IsOut(1));
    }


    [Fact]
    public void Alone_a_twin_gets_a_little_of_its_own_base()
    {
        World w = Room(Twin);
        Steps(w, 5);
        Assert.Equal(-1, w.LinkedTo(0));
        Assert.Equal(100f * (1f + Link.Self), w.MaxHp(0), 2);
        Assert.Equal(Link.Self, w.DamageModifiers(0).Increased, 3);
    }

    [Fact]
    public void Linked_each_gets_a_share_of_the_others_base()
    {
        World w = Room(Twin, "character/meltdown"); // 125 base HP
        Steps(w, 5);
        Assert.Equal(1, w.LinkedTo(0));
        Assert.Equal(100f + 125f * Link.Share, w.MaxHp(0), 1);
        Assert.Equal((100f + 100f * Link.Share) * 1.25f, w.MaxHp(1), 1); // its own +25% counts on top
        Assert.Equal(Link.Share, Stat(w, "stat/attack-speed"), 3);
        Assert.Equal(Link.Share, Stat(w, "stat/attack-speed", 1), 3);
    }

    [Fact]
    public void Items_and_mutations_are_not_shared()
    {
        World w = Room(Twin, Baseline);
        Steps(w, 5);
        float before = w.MaxHp(0);
        w.GiveMutation(1, "mutation/hypertrophy-serum"); // more max HP for the ally only
        Steps(w, 5);
        Assert.Equal(before, w.MaxHp(0), 3);
    }

    [Theory]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public void Several_twins_never_add_up_or_loop(int players)
    {
        World w = Room([.. Enumerable.Repeat(Twin, players)]);
        Steps(w, 120);
        for (int p = 0; p < players; p++)
        {
            Assert.Equal(100f * (1f + Link.Share), w.MaxHp(p), 2);
            Assert.Equal(Link.Share, w.DamageModifiers(p).Increased, 3);
        }
    }

    [Fact]
    public void The_link_ends_out_of_range_or_when_the_ally_goes_out()
    {
        World w = Room(Twin, Baseline);
        Steps(w, 5);
        w.SetPlayerPosition(1, 0f, -9f);
        Steps(w, 2);
        Assert.Equal(-1, w.LinkedTo(0));
        Assert.Equal(100f, w.MaxHp(1), 2);
        w.SetPlayerPosition(1, 0f, -2f);
        Steps(w, 2);
        Assert.Equal(1, w.LinkedTo(0));
        w.SetPlayerOut(1, true);
        Steps(w, 2);
        Assert.Equal(-1, w.LinkedTo(0));
        Assert.Equal(100f * (1f + Link.Self), w.MaxHp(0), 2);
    }

    [Fact]
    public void Linking_and_unlinking_keeps_the_share_of_hp()
    {
        World w = Room(Twin, Baseline);
        Steps(w, 5);
        float full = 100f * (1f + Link.Share);
        Assert.Equal(full, w.Hp(0), 3);
        Assert.Equal(full, w.Hp(1), 3);
        w.SetHpForTest(1, full / 2f);
        for (int i = 0; i < 20; i++)
        {
            w.SetPlayerPosition(1, 0f, -9f);
            Steps(w, 2);
            Assert.Equal(50f, w.Hp(1), 1);
            w.SetPlayerPosition(1, 0f, -2f);
            Steps(w, 2);
            Assert.Equal(full / 2f, w.Hp(1), 1);
        }
    }

    [Fact]
    public void Synced_cortex_raises_both_shares_and_half_of_it_alone()
    {
        World solo = Room(Twin), pair = Room(Twin, Baseline);
        solo.GiveMutation(0, "mutation/synced-cortex");
        pair.GiveMutation(0, "mutation/synced-cortex");
        Steps(solo, 5);
        Steps(pair, 5);
        Assert.Equal(Link.Self + 0.025f, Stat(solo, "stat/attack-speed"), 3);
        Assert.Equal(Link.Share + 0.05f, Stat(pair, "stat/attack-speed"), 3);
        Assert.Equal(Link.Share + 0.05f, Stat(pair, "stat/attack-speed", 1), 3);
    }

    // ---------------------------------------------------------------- Breaker

    [Fact]
    public void Breaker_holds_melee_only_and_its_shop_shows_nothing_else()
    {
        World w = Room(Breaker);
        foreach (WeaponDef wd in C.WeaponList)
            Assert.Equal(wd.Tags.Contains("family:melee"), w.WhyCannotHold(0, wd.Id) == null);
        for (ulong seed = 1; seed <= 6; seed++)
            foreach (ShopOffer? card in Shop(Breaker, seed).ShopOffers(0))
                if (card is ShopOffer { Kind: ShopOfferKind.Weapon } o) Assert.Contains("family:melee", C.Weapon(o.Id).Tags);
    }

    [Fact]
    public void Kills_make_breaker_faster_up_to_six_times()
    {
        World w = Room(Breaker);
        float start = Stat(w, "stat/move-speed");
        for (int i = 0; i < 9; i++)
        {
            int id = w.SpawnEnemy("enemy/crawler", 1.5f, 0f);
            w.KillEnemy(id, 0);
            Steps(w, 1);
        }
        Assert.Equal(start + 0.24f, Stat(w, "stat/move-speed"), 3);
        Steps(w, 260);
        Assert.Equal(start, Stat(w, "stat/move-speed"), 3);
    }

    [Fact]
    public void Wrecking_knuckles_slams_on_every_5th_melee_hit_and_never_on_its_own_slam()
    {
        float Lost(bool implant)
        {
            World w = Room(Breaker);
            if (implant) w.GiveMutation(0, "mutation/wrecking-knuckles");
            float dealt = 0f;
            var ids = new int[4];
            for (int t = 0; t < 900; t++)
            {
                for (int i = 0; i < 4; i++)
                    if (w.FindEnemy(ids[i]) == null || t == 0) ids[i] = w.SpawnEnemy("enemy/snare-vine", 1.6f + 0.3f * i, 0.4f * i);
                w.Step(Idle);
                foreach (SimEvent e in w.Events)
                    if (e.Type == SimEventType.Hit) dealt += e.Amount;
            }
            Assert.Equal(0, w.EffectQueue.DroppedByDepth + w.EffectQueue.DroppedByCap); // a slam that counted as a hit would chain
            return dealt;
        }
        Assert.InRange(Lost(true) / Lost(false), 1.02f, 2.5f);
    }

    [Fact]
    public void Jackpot_gland_pays_some_kills_and_only_its_owner()
    {
        World w = Room(Gambler, Baseline);
        w.GiveMutation(0, "mutation/jackpot-gland");
        int paid = 0;
        for (int i = 0; i < 400; i++)
        {
            w.KillEnemy(w.SpawnEnemy("enemy/crawler", 6f, 6f), 0);
            w.Step(Idle);
            foreach (SimEvent e in w.Events)
                if (e.Type == SimEventType.Cue && e.Flags == C.CueIndex(EngineCues.Jackpot)) { paid++; Assert.Equal((0, 5f), (e.Owner, e.Amount)); }
        }
        Assert.InRange(paid, 6, 30); // 4% of 400
    }

    // ---------------------------------------------------------------- unlocks

    private static RunResult Result(SlotResult boss, params PlayerBuild[] builds) => new()
    {
        Run = "run/biome-1", Seed = 1, PlayerCount = builds.Length, Outcome = RunOutcome.Lost, Ticks = 9000, Characters = [.. builds.Select(b => b.Character)],
        Slots = [new SlotRecord("wave/warden-unit", "mini-boss", boss, -1, 3000, builds)],
    };

    private static PlayerBuild Build(int slot, int money, params string[] tags) =>
        new(slot, Baseline, true, new SortedDictionary<string, int>(), []) { Currency = money, SharedWeaponTags = tags };

    [Fact]
    public void Bare_hands_needs_one_player_with_only_melee_weapons_and_a_dead_warden()
    {
        ApplyResult no = ProfileRules.Apply(new ProfileData(), Result(SlotResult.Failed, Build(0, 0, "family:melee")), "2026-12-29", C);
        Assert.DoesNotContain(Breaker, no.Profile.Unlocks);
        ApplyResult yes = ProfileRules.Apply(new ProfileData(), Result(SlotResult.Cleared, Build(0, 0, "mode:auto"), Build(1, 0, "family:melee")), "2026-12-29", C);
        Assert.Contains(Breaker, yes.Profile.Unlocks);
        Assert.Equal(1, yes.Challenges.Single(c => c.Id == "challenge/bare-hands").Slot);
    }

    [Fact]
    public void High_roller_keeps_the_best_amount_and_unlocks_at_150()
    {
        ApplyResult near = ProfileRules.Apply(new ProfileData(), Result(SlotResult.Cleared, Build(0, 149)), "2026-12-29", C);
        Assert.DoesNotContain(Gambler, near.Profile.Unlocks);
        Assert.Equal("Best: 149/150", near.Challenges.Single(c => c.Id == "challenge/high-roller").Text);
        Assert.Contains(Gambler, ProfileRules.Apply(near.Profile, Result(SlotResult.Cleared, Build(0, 150)), "2026-12-29", C).Profile.Unlocks);
    }

    [Fact]
    public void A_real_run_records_shared_tags_and_the_money_the_break_opens_with()
    {
        World w = Shop(Breaker, 2);
        PlayerBuild b = w.BuildRunResult().Slots[0].Players.Single();
        Assert.Contains("family:melee", b.SharedWeaponTags);
        Assert.Equal(w.Currency(0), b.Currency);
    }
}
