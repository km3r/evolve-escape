using Evolve.Core.Content;
using Evolve.Core.Encounters.Patterns;
using Evolve.Core.Runs;
using Evolve.Core.Simulation;
using Xunit;

namespace Evolve.Core.Tests;

/// <summary>What each step of the ladder adds to the fight (Q-239): boss moves, enemy variants, elite traits, shorter warnings.</summary>
public class LadderThreatTests
{
    private static readonly PlayerCommand[] Idle = new PlayerCommand[SimConstants.MaxPlayers];
    private static readonly string[] Steps = ["easy", "normal", "hard", "a1", "a2", "a3", "a4", "a5"];
    private static ContentSet C => TestContent.Base;

    private static World Room(string? step, int players = 1, string arena = "arena/cellblock-a", string weapon = "weapon/cattle-prod", ulong seed = 3)
    {
        var w = new World(C, new WorldSetup { PlayerCount = players, PlayerWeapons = [.. Enumerable.Repeat(weapon, players)], Arena = arena, Seed = seed, Difficulty = step == null ? null : "difficulty/" + step });
        w.SetPlayerPosition(0, 0f, 0f);
        return w;
    }

    private static World Boss(string wave, string? step, int players = 1, ulong seed = 5)
    {
        var w = new World(C, new WorldSetup
        {
            PlayerCount = players, Wave = wave, Arena = C.Wave(wave).Def.Arena, Seed = seed, Difficulty = step == null ? null : "difficulty/" + step,
            PlayerWeapons = [.. Enumerable.Repeat("weapon/cattle-prod", players)],
        });
        w.Step(Idle);
        for (int p = 0; p < players; p++) w.SetGodMode(p, true);
        return w;
    }

    private static PlayerCommand[] Move(float x, float y) => [new PlayerCommand { MoveX = x, MoveY = y }, default, default, default];

    /// <summary>The attacks a boss starts in this many ticks, players standing still (or somewhere else every 1.5 s).</summary>
    private static HashSet<string> Attacks(World w, string boss, int ticks, bool roam = false)
    {
        var seen = new HashSet<string>();
        CompiledPattern p = C.EnemyPattern(C.EnemyIndex(boss))!;
        for (int t = 0; t < ticks; t++)
        {
            if (roam && t % 90 == 0) w.SetPlayerPosition(0, t % 180 == 0 ? -12f : 12f, -10f);
            w.Step(Idle);
            foreach (EnemyState e in w.Enemies)
                if (C.EnemyList[e.Def].Id == boss && e.Pattern!.Attack >= 0) seen.Add(p.AttackNames[e.Pattern.Attack]);
        }
        return seen;
    }

    // ---------------------------------------------------------------- the switch

    [Fact]
    public void A_step_reaches_itself_and_every_step_before_it_and_no_step_reaches_none()
    {
        for (int i = 0; i < Steps.Length; i++)
        {
            World w = Room(Steps[i]);
            for (int k = 0; k < Steps.Length; k++) Assert.Equal(k <= i, w.StepReached("difficulty/" + Steps[k]));
        }
        Assert.All(Steps, s => Assert.False(Room(null).StepReached("difficulty/" + s)));
    }

    [Fact]
    public void An_adaptive_number_takes_the_last_step_reached()
    {
        var a = System.Text.Json.JsonSerializer.Deserialize<Adaptive>("""{ "value": 1, "from": { "difficulty/normal": { "byPhase": [1, 2] }, "difficulty/a2": 5 } }""")!;
        float At(string? step, int phase) => a.On(Room(step).StepReached).Resolve(1, 1, phase);
        Assert.Equal([1f, 1f, 2f, 2f, 5f], new[] { At(null, 1), At("easy", 1), At("normal", 1), At("a1", 1), At("a5", 1) });
    }

    // ---------------------------------------------------------------- bosses

    [Theory]
    [InlineData("easy", 1)] [InlineData("normal", 2)] [InlineData("a5", 2)] [InlineData(null, 1)]
    public void The_Warden_chains_two_charges_in_phase_2_from_Normal_on(string? step, int links)
    {
        World w = Boss("wave/warden-unit", step);
        Assert.True(w.ForceBossPhase(1));
        w.SetPlayerPosition(0, 0f, -8f);
        int lanes = 0, last = -1, most = 0;
        for (int t = 0; t < 1500; t++)
        {
            w.Step(Idle);
            EnemyState e = w.Enemies.ToArray().First(x => C.EnemyList[x.Def].Id == "enemy/warden-unit");
            bool charging = e.Pattern!.Attack >= 0 && C.EnemyPattern(e.Def)!.AttackNames[e.Pattern.Attack] == "charge";
            if (!charging) { (lanes, last) = (0, -1); continue; }
            foreach (TelegraphState x in w.Telegraphs)
                if (x.EnemyId == e.Id && x.Shape == TelegraphShape.Line && x.Id != last) { last = x.Id; lanes++; }
            most = Math.Max(most, lanes);
        }
        Assert.Equal(links, most);
    }

    [Theory]
    [InlineData("wave/lockdown-ai", "enemy/lockdown-core", "diagonal", 1, "a2")]
    [InlineData("wave/specimen-zero", "enemy/specimen-zero", "undertow", 1, "a3")]
    [InlineData("wave/foreman", "enemy/foreman", "load", 1, "a4")]
    [InlineData("wave/retriever", "enemy/retriever-claw", "drag", 0, "a1")]
    public void A_learned_move_comes_from_its_step_on_and_never_before(string wave, string boss, string move, int phase, string from)
    {
        int at = Array.IndexOf(Steps, from);
        foreach ((string? step, bool comes) in new[] { (null, false), (Steps[at - 1], false), (from, true), ("a5", true) })
        {
            World w = Boss(wave, step);
            if (phase > 0) Assert.True(w.ForceBossPhase(phase));
            Assert.Equal(comes, Attacks(w, boss, 60 * 50).Contains(move));
        }
    }

    [Theory]
    [InlineData(1, "enemy/brood-maw", "charge")] [InlineData(2, "enemy/brood-claw", "spit-fan")]
    public void The_Brood_that_is_left_takes_the_other_ones_move_from_Ascension_3_on(int dies, string left, string move)
    {
        foreach ((string step, bool comes) in new[] { ("a2", false), ("a3", true) })
        {
            World w = Boss("wave/brood", step);
            w.SetPlayerPosition(0, 0f, -10f);
            Assert.DoesNotContain(move, Attacks(w, left, 60 * 12)); // both alive: each its own
            Assert.True(w.ForceBossDeath(dies));
            Assert.Equal(comes, Attacks(w, left, 60 * 25, roam: true).Contains(move));
        }
    }

    [Fact]
    public void The_live_fence_hurts_players_at_the_edge_and_nobody_in_the_middle()
    {
        World w = Boss("wave/warden-unit", "a2");
        w.SetGodMode(0, false);
        Assert.True(w.ForceBossPhase(1));
        w.SetPlayerPosition(0, 17f, 11f);
        bool Hot(float x, float y) => w.Zones.ToArray().Any(z => z.Hostile && z.Contains(x, y, 0f));
        for (int t = 0; t < 110; t++) w.Step(Idle);
        Assert.False(Hot(17f, 11f), "the whole breather is the warning");
        for (int t = 0; t < 30; t++) w.Step(Idle);
        Assert.True(Hot(17f, 11f) && Hot(-17f, 0f) && Hot(0f, -11f));
        Assert.False(Hot(0f, 0f) || Hot(15f, 9f));
        Assert.All(w.Zones.ToArray().Where(z => z.Hostile), z => Assert.False(z.HurtsEnemies));
        Assert.False(Boss("wave/warden-unit", "a1") is { } b && b.ForceBossPhase(1) && Run(b, 140).Zones.Length > 0, "not before Ascension 2");
    }

    private static World Run(World w, int ticks) { for (int t = 0; t < ticks; t++) w.Step(Idle); return w; }

    [Fact]
    public void Both_claws_stay_in_for_the_Retrievers_second_stage_from_Ascension_4_on()
    {
        int In(string step)
        {
            World w = Boss("wave/retriever", step, 2);
            Assert.True(w.ForceBossPhase(1));
            int most = 0;
            for (int t = 0; t < 60 * 20; t++)
            {
                w.Step(Idle);
                most = Math.Max(most, w.Enemies.ToArray().Count(e => C.EnemyList[e.Def].Id == "enemy/retriever-claw" && !e.Under));
            }
            return most;
        }
        Assert.Equal((1, 2), (In("a3"), In("a4")));
    }

    [Fact]
    public void Health_waits_at_the_threshold_until_the_phase_has_shown_its_main_move()
    {
        World w = Boss("wave/warden-unit", null);
        int id = w.BossBar!.Value.EnemyId;
        w.DamageEnemyForTest(id, 1e6f, mayOwe: true); // far past the threshold in the first second
        w.Step(Idle);
        Assert.Equal(0, w.FindEnemy(id)!.Value.BossPhase);
        Assert.Equal(0.65f, w.BossBar!.Value.Hp / w.BossBar.Value.MaxHp, 3);
        bool charged = false;
        for (int t = 0; t < 480 && w.FindEnemy(id)!.Value.BossPhase == 0; t++)
        {
            w.Step(Idle);
            EnemyState e = w.FindEnemy(id)!.Value;
            charged |= e.Pattern!.Attack >= 0 && C.EnemyPattern(e.Def)!.AttackNames[e.Pattern.Attack] == "charge";
            Assert.True(e.Hp >= 0.65f * e.MaxHp - 1f, "it can't fall past it meanwhile");
            w.DamageEnemyForTest(id, 100f, mayOwe: true);
        }
        Assert.True(charged);
        Assert.Equal(1, w.FindEnemy(id)!.Value.BossPhase);
    }

    [Fact]
    public void Breaking_the_Foremans_sits_in_a_row_makes_the_next_harder_and_a_missed_one_resets_it()
    {
        float[] hits = [0.065f, 0.065f * 1.25f, 0.065f * 1.5f, 0.065f * 1.75f, 0.065f * 1.75f];
        World w = Boss("wave/foreman", null);
        int id = w.BossBar!.Value.EnemyId;
        int broken = 0;
        for (int t = 0; t < 60 * 90 && broken < 3; t++)
        {
            w.Step(Idle);
            EnemyState e = w.FindEnemy(id)!.Value;
            if (w.ChannelForTest(id, "channel/winding") <= 0f) continue;
            float hp = e.Hp;
            w.DamageEnemyForTest(id, e.MaxHp * hits[broken] * 0.97f); // just short
            w.Step(Idle);
            Assert.True(w.ChannelForTest(id, "channel/winding") > 0f, $"sit {broken + 1} held");
            w.DamageEnemyForTest(id, e.MaxHp * hits[broken] * 0.05f);
            for (int k = 0; k < 4; k++) w.Step(Idle);
            Assert.True(w.ChannelForTest(id, "channel/winding") <= 0f, $"sit {broken + 1} broke");
            w.SetEnemyForTest(id, hp: e.MaxHp);
            broken++;
        }
        Assert.Equal(3, broken);
    }

    /// <summary>Every boss at every step and team size: no crash, no step that hangs, and the run of it replays the same.</summary>
    [Theory]
    [InlineData("wave/warden-unit")] [InlineData("wave/lockdown-ai")] [InlineData("wave/brood")]
    [InlineData("wave/specimen-zero")] [InlineData("wave/foreman")] [InlineData("wave/retriever")]
    public void Every_boss_plays_through_its_phases_on_every_step(string wave)
    {
        Parallel.ForEach(Steps.SelectMany(s => new[] { 1, 4 }.Select(n => (s, n))), x =>
        {
            ulong Play()
            {
                World w = Boss(wave, x.s, x.n);
                for (int phase = 0; phase < 4; phase++)
                {
                    if (phase > 0) w.ForceBossPhase(phase);
                    Run(w, 60 * 12);
                }
                return w.ComputeHash();
            }
            Assert.Equal(Play(), Play());
        });
    }

    // ---------------------------------------------------------------- variants

    private static readonly string[] Variants = [.. C.EnemyList.Where(e => e.Variant != null).Select(e => e.Id)];

    [Fact]
    public void Variants_come_on_their_steps_by_their_share_and_never_without_a_step()
    {
        Dictionary<string, int> Seen(string? step, string wave, string biomeRun = "run/three-biomes")
        {
            var seen = new Dictionary<string, int>();
            for (ulong seed = 1; seed <= 6; seed++)
            {
                var w = new World(C, new WorldSetup { PlayerCount = 4, Wave = wave, Arena = C.Wave(wave).Def.Arena, Seed = seed, Difficulty = step == null ? null : "difficulty/" + step, PlayerWeapons = ["weapon/cattle-prod", "weapon/cattle-prod", "weapon/cattle-prod", "weapon/cattle-prod"] });
                var ids = new HashSet<int>();
                for (int p = 0; p < 4; p++) w.SetGodMode(p, true);
                for (int t = 0; t < 60 * 40; t++)
                {
                    w.Step(Idle);
                    foreach (EnemyState e in w.Enemies.ToArray())
                    {
                        if (ids.Add(e.Id)) seen[C.EnemyList[e.Def].Id] = seen.GetValueOrDefault(C.EnemyList[e.Def].Id) + 1;
                        if (t % 60 == 0) w.KillEnemy(e.Id);
                    }
                }
            }
            return seen;
        }
        const string wave = "wave/cellblock-purge";
        Assert.DoesNotContain(Seen(null, wave).Keys, Variants.Contains);
        Assert.DoesNotContain(Seen("easy", wave).Keys, Variants.Contains);
        Dictionary<string, int> hard = Seen("hard", wave);
        int plain = hard.GetValueOrDefault("enemy/guard"), tracker = hard.GetValueOrDefault("enemy/tracker-guard");
        Assert.True(tracker > 20 && MathF.Abs(tracker / (float)(plain + tracker) - 0.5f) < 0.15f, $"half of the Guards: {tracker} of {plain + tracker}");
        Assert.DoesNotContain("enemy/twin-spitter", hard.Keys);
        Assert.False(Seen("a4", wave).ContainsKey("enemy/guard"), "all of them from Ascension 4 on");
    }

    [Fact]
    public void A_variant_shares_its_base_ones_place_and_no_pool_lists_it()
    {
        foreach (string id in Variants)
        {
            int v = C.EnemyIndex(id), b = C.EnemyIndex(C.Enemy(id).Variant!.Of);
            Assert.Equal(b, C.BaseOf(v));
            Assert.Contains(v, C.VariantsOf(b));
            Assert.NotEqual(C.Enemy(id).Display, C.EnemyList[b].Display);
        }
        foreach (string step in Steps) // shares of one enemy never add up past all of it
            for (int e = 0; e < C.EnemyList.Count; e++)
                Assert.True(C.VariantsOf(e).Sum(v => Room(step).VariantShare(C.EnemyList[v].Variant!)) <= 1f, $"{C.EnemyList[e].Id} on {step}");
    }

    [Fact]
    public void A_Double_Lunger_rushes_twice_then_rests_longer()
    {
        World w = Room(null);
        w.SetGodMode(0, true);
        w.SpawnEnemy("enemy/double-lunger", 5f, 0f);
        var lines = new List<(int Start, int Impact)>();
        for (int t = 0; t < 180; t++)
        {
            w.Step(Idle);
            foreach (TelegraphState x in w.Telegraphs)
                if (x.EnemyId >= 0 && !lines.Contains((x.StartTick, x.ImpactTick))) lines.Add((x.StartTick, x.ImpactTick));
        }
        Assert.Equal(2, lines.Count);
        Assert.Equal((36, 30), (lines[0].Impact - lines[0].Start, lines[1].Impact - lines[1].Start));
    }

    [Theory]
    [InlineData("enemy/guard", 1f, false)] [InlineData("enemy/tracker-guard", 1f, true)] [InlineData("enemy/tracker-guard", 0f, false)]
    public void A_Tracker_Guard_hits_whoever_keeps_walking_and_misses_whoever_stops(string enemy, float keep, bool hit)
    {
        World w = Room(null);
        w.SpawnEnemy(enemy, 0f, 7f);
        w.SetPlayerPosition(0, -7f, 0f);
        float full = w.Hp(0);
        bool line = false;
        for (int t = 0; t < 110; t++)
        {
            line |= w.Telegraphs.Length > 0;
            w.Step(Move(line ? keep : 1f, 0f));
        }
        Assert.True(line);
        Assert.Equal(hit, w.Hp(0) < full);
    }

    [Fact]
    public void A_Twin_Spitter_lobs_twice_and_leaves_one_pool()
    {
        World w = Room(null);
        w.SetGodMode(0, true);
        w.SpawnEnemy("enemy/twin-spitter", 7f, 0f);
        var circles = new HashSet<int>();
        int pools = 0;
        for (int t = 0; t < 170; t++)
        {
            w.Step(Idle);
            foreach (TelegraphState x in w.Telegraphs) if (x.EnemyId < 0) circles.Add(x.Id);
            pools = Math.Max(pools, w.Zones.Length);
        }
        Assert.Equal((2, 1), (circles.Count, pools));
    }

    [Fact]
    public void A_Cut_off_Stalker_gets_ahead_of_a_walker_where_a_Stalker_gets_behind()
    {
        float Ahead(string enemy)
        {
            World w = Room(null, arena: "arena/warden-yard");
            w.SetGodMode(0, true);
            w.SetPlayerPosition(0, -14f, 0f);
            w.SpawnEnemy(enemy, -9f, 5f);
            for (int t = 0; t < 400 && w.Telegraphs.Length == 0; t++) w.Step(Move(t < 40 ? 0.7f : 0.5f, 0f));
            return w.Enemies[0].X - w.Position(0).X; // when it shows its line
        }
        Assert.True(Ahead("enemy/cutoff-stalker") > 0.5f);
        Assert.True(Ahead("enemy/cutoff-stalker") > Ahead("enemy/stalker") + 0.5f);
    }

    [Fact]
    public void A_Riot_Guards_shield_stops_shots_from_the_front_only()
    {
        float Lost(float fromX, bool stun = false)
        {
            World w = Room(null, weapon: "weapon/cattle-prod");
            int id = w.SpawnEnemy("enemy/riot-guard", 5f, 0f);
            for (int t = 0; t < 5; t++) w.Step(Idle);
            EnemyState e = w.FindEnemy(id)!.Value;
            Assert.True(e.ShieldX < -0.9f, "it faces its target");
            if (stun) w.SetEnemyForTest(id, stunTicks: 60);
            float hp = e.Hp;
            float vx = MathF.Sign(e.X - fromX) * 20f;
            w.SpawnProjectile(0, "weapon/revolver", fromX, e.Y, vx, 0f, 30);
            for (int t = 0; t < 30; t++) w.Step(Idle);
            return hp - w.FindEnemy(id)!.Value.Hp;
        }
        float front = Lost(2.5f), back = Lost(8f), stunned = Lost(2.5f, stun: true);
        Assert.True(front > 0f && back > front * 4f, $"front {front}, back {back}");
        Assert.True(stunned > front * 4f, "a stunned one covers nothing");
    }

    [Fact]
    public void A_Riot_Guard_stands_between_you_and_the_one_behind_it()
    {
        World w = Room(null, arena: "arena/warden-yard");
        w.SetGodMode(0, true);
        w.SetPlayerPosition(0, 0f, 0f);
        w.SpawnEnemy("enemy/sentry", 0f, 9f);
        int id = w.SpawnEnemy("enemy/riot-guard", 6f, 5f);
        for (int t = 0; t < 240; t++) w.Step(Idle);
        EnemyState e = w.FindEnemy(id)!.Value;
        Assert.InRange(MathF.Abs(e.X), 0f, 0.8f);
        Assert.InRange(e.Y, 1.5f, 4.5f);
    }

    [Theory]
    [InlineData("enemy/brute", 1.3f, true)] [InlineData("enemy/braced-brute", 1.3f, false)] [InlineData("enemy/braced-brute", 1.6f, true)]
    public void A_Braced_Brute_only_yields_to_a_big_push(string enemy, float push, bool cancelled)
    {
        World w = Room(null);
        w.SetGodMode(0, true);
        int id = w.SpawnEnemy(enemy, 2.5f, 0f);
        for (int t = 0; t < 60 && w.Telegraphs.Length == 0; t++) w.Step(Idle);
        Assert.Equal(1, w.Telegraphs.Length);
        w.PushEnemyAt(0, 0f, 0f, push);
        Assert.Equal(cancelled, w.Telegraphs.Length == 0);
    }

    [Fact]
    public void A_Mortar_Sentry_reaches_far_and_never_close()
    {
        bool Lobs(float distance)
        {
            World w = Room(null, arena: "arena/warden-yard");
            w.SetGodMode(0, true);
            w.SetPlayerPosition(0, 0f, 0f);
            w.SpawnEnemy("enemy/mortar-sentry", distance, 0f);
            for (int t = 0; t < 200; t++) { w.Step(Idle); if (w.Telegraphs.ToArray().Any(x => x.EnemyId < 0)) return true; }
            return false;
        }
        Assert.True(Lobs(9f));
        Assert.False(Lobs(3.5f));
        Assert.True(C.Enemy("enemy/mortar-sentry").FloorSpawn != null, "it grows out of the floor like the vine whose place it takes");
    }

    [Fact]
    public void A_Crowd_Slammer_lands_between_two_and_ahead_of_one()
    {
        World two = Room(null, 2);
        two.SetPlayerPosition(0, 0f, 0f);
        two.SetPlayerPosition(1, 0f, 3f);
        two.SpawnEnemy("enemy/crowd-slammer", 6f, 0f);
        for (int t = 0; t < 60 && two.Telegraphs.Length == 0; t++) two.Step(Idle);
        Assert.Equal((0f, 1.5f), (MathF.Round(two.Telegraphs[0].X, 1), MathF.Round(two.Telegraphs[0].Y, 1)));

        World one = Room(null, arena: "arena/warden-yard");
        one.SetPlayerPosition(0, 0f, 0f);
        one.SpawnEnemy("enemy/crowd-slammer", 6f, 0f);
        float lead = 0f;
        for (int t = 0; t < 60 && lead == 0f; t++) { one.Step(Move(0f, 1f)); if (one.Telegraphs.Length > 0) lead = one.Telegraphs[0].Y - one.Position(0).Y; }
        Assert.InRange(lead, 2f, 4f);
    }

    [Fact]
    public void A_Sapper_never_turns_from_the_engine()
    {
        Assert.Equal(0, C.Enemy("enemy/sapper").Behaviours[0].Params.GetProperty("angerTicks").GetInt32());
        Assert.Equal(2f * C.Enemy("enemy/cutter").Stats.Hp, C.Enemy("enemy/sapper").Stats.Hp);
    }

    // ---------------------------------------------------------------- elites

    [Fact]
    public void Elites_carry_one_trait_until_Ascension_4_and_two_from_there()
    {
        HashSet<string> Rolled(string? step)
        {
            World w = Room(step);
            return [.. Enumerable.Range(0, 200).Select(_ => w.RollEliteTrait("enemy/lunger")!)];
        }
        Assert.DoesNotContain("elite-trait/rallying", Rolled(null));
        Assert.DoesNotContain("elite-trait/rallying", Rolled("hard"));
        Assert.Contains("elite-trait/rallying", Rolled("a1"));
        Assert.All(Rolled("a3"), t => Assert.DoesNotContain('+', t));
        Assert.All(Rolled("a4"), t => Assert.Equal(2, C.EliteTraits[C.EliteTraitIndex(t)].Parts.Length));
        Assert.Contains("elite-trait/armored+hasted", Rolled("a4"));
    }

    [Fact]
    public void A_pair_does_what_both_of_its_traits_do()
    {
        EliteTraitDef pair = C.EliteTraits[C.EliteTraitIndex("elite-trait/armored+explosive")];
        Assert.Equal(8f, pair.Armor);
        Assert.NotNull(pair.DeathBurst);
        World w = Room("a4");
        Assert.Same(pair, w.EnemyElite(w.SpawnElite("enemy/lunger", pair.Id, 5f, 0f)));
    }

    [Fact]
    public void Enemies_near_a_rallying_elite_walk_faster_and_it_does_not()
    {
        float Walked(bool rally, bool self)
        {
            World w = Room(null, arena: "arena/warden-yard");
            w.SetGodMode(0, true);
            w.SetPlayerPosition(0, -14f, 0f);
            int follower = w.SpawnEnemy("enemy/brute", 6f, 0f);
            int elite = w.SpawnElite("enemy/brute", rally ? "elite-trait/rallying" : "elite-trait/explosive", 8f, 1f);
            int id = self ? elite : follower;
            float x = w.FindEnemy(id)!.Value.X;
            for (int t = 0; t < 60; t++) w.Step(Idle);
            return x - w.FindEnemy(id)!.Value.X;
        }
        Assert.Equal(1.25, Walked(true, false) / Walked(false, false), 0.03);
        Assert.Equal(1f, Walked(true, true) / Walked(false, true), 2);
    }

    [Fact]
    public void A_trait_kept_off_an_enemy_is_kept_off_its_variants_too()
    {
        World w = Room("a4");
        foreach (EnemyDef v in C.EnemyList.Where(e => e.Variant != null))
            foreach (EliteTraitDef t in C.EliteTraits.Where(t => t.ExcludeEnemies.Contains(v.Variant!.Of)))
                Assert.ThrowsAny<ArgumentException>(() => w.SpawnElite(v.Id, t.Id, 5f, 0f));
        Assert.Contains(C.EliteTraits, t => t.ExcludeEnemies.Contains("enemy/cutter")); // so the Sapper really was asked
    }

    // ---------------------------------------------------------------- Ascension 5

    [Fact]
    public void Warnings_are_shorter_on_Ascension_5_and_never_under_the_floor()
    {
        int Windup(string step, string enemy)
        {
            World w = Room(step);
            w.SetGodMode(0, true);
            w.SpawnEnemy(enemy, 5f, 0f);
            for (int t = 0; t < 90 && w.Telegraphs.Length == 0; t++) w.Step(Idle);
            return w.Telegraphs[0].ImpactTick - w.Telegraphs[0].StartTick;
        }
        Assert.Equal((36, 31), (Windup("a4", "enemy/lunger"), Windup("a5", "enemy/lunger")));
        Assert.True(Windup("a5", "enemy/tracker-guard") >= 24);
    }
}
