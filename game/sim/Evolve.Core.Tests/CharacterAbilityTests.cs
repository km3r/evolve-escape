using Evolve.Core.Content;
using Evolve.Core.Runs;
using Evolve.Core.Replay;
using Evolve.Core.Simulation;
using Xunit;

namespace Evolve.Core.Tests;

/// <summary>The abilities of Q-236: Bulwark's shield charge, Swarm Host's pointing, Triage's heal and faster revives, Twin's break and its drone when alone.</summary>
public class CharacterAbilityTests
{
    private const string Baseline = "character/baseline", Bulwark = "character/bulwark", Swarm = "character/swarm-host", Triage = "character/triage", Twin = "character/twin";
    private static readonly PlayerCommand[] Idle = new PlayerCommand[SimConstants.MaxPlayers];
    private static ContentSet C => TestContent.Base;

    private static World Room(params string[] characters)
    {
        var w = new World(C, new WorldSetup { PlayerCount = characters.Length, Arena = "arena/warden-yard", Seed = 9, PlayerCharacters = characters });
        for (int p = 0; p < characters.Length; p++) w.SetPlayerPosition(p, 0f, p * -2f);
        return w;
    }

    private static void Steps(World w, int n, PlayerCommand[]? c = null) { for (int t = 0; t < n; t++) w.Step(c ?? Idle); }
    private static PlayerCommand[] Dash => [new PlayerCommand(1f, 0f, 0f, 0f, (uint)Input.CommandButtons.Dash), default, default, default];
    private static PlayerCommand[] Aim(float x, float y) => [new PlayerCommand(0f, 0f, x, y, 0u), default, default, default];
    private static float Stat(World w, int p, string id) => w.PlayerStat(p, C.Stats.Get(id)).Value;

    // ---------------------------------------------------------------- Bulwark

    [Fact]
    public void The_shield_charge_shoves_enemies_and_covers_the_team_near_it()
    {
        World w = Room(Bulwark, Baseline, Baseline);
        w.SetPlayerPosition(2, 0f, -11f); // too far away
        float land = C.Combat.DashDistance;
        int brute = w.SpawnEnemy("enemy/brute", land + 1.2f, 0f);
        float x = w.FindEnemy(brute)!.Value.X;
        Assert.Equal(0, w.CharacterEffectReadyIn(0));
        w.Step(Dash);
        Steps(w, C.Combat.DashTicks + 1);
        Assert.True(w.FindEnemy(brute)!.Value.X > x + 1f, "shoved away");
        Assert.Equal((0.25f, 0.25f, 0f), (Stat(w, 0, "stat/damage-reduction"), Stat(w, 1, "stat/damage-reduction"), Stat(w, 2, "stat/damage-reduction")));
        Assert.InRange(w.CharacterEffectReadyIn(0), 160, 180);
        Steps(w, 121);
        Assert.Equal((0f, 0f), (Stat(w, 0, "stat/damage-reduction"), Stat(w, 1, "stat/damage-reduction")));
    }

    [Fact]
    public void A_dash_before_the_shield_is_ready_is_only_a_dash()
    {
        World w = Room(Bulwark);
        w.Step(Dash);
        Steps(w, 130); // the cover has run out, the shield isn't back
        Assert.True(w.DashCooldown(0) == 0 && w.CharacterEffectReadyIn(0) > 0);
        w.Step(Dash);
        Steps(w, C.Combat.DashTicks + 1);
        Assert.Equal(0f, Stat(w, 0, "stat/damage-reduction"));
        Steps(w, 100);
        w.Step(Dash);
        Steps(w, C.Combat.DashTicks + 1);
        Assert.Equal(0.25f, Stat(w, 0, "stat/damage-reduction"));
    }

    [Fact]
    public void Two_shield_charges_never_add_up()
    {
        World w = Room(Bulwark, Bulwark, Baseline);
        w.Step([Dash[0], Dash[0], default, default]);
        Steps(w, C.Combat.DashTicks + 1);
        Assert.Equal((0.25f, 0.25f), (Stat(w, 0, "stat/damage-reduction"), Stat(w, 1, "stat/damage-reduction")));
    }

    [Fact]
    public void The_console_sets_a_players_hp()
    {
        World w = Room(Baseline, Baseline);
        Assert.True(Debug.DebugConsole.Execute(w, "hp 2 30").Ok);
        Assert.Equal((w.MaxHp(0), 30f), (w.Hp(0), w.Hp(1)));
        Assert.True(Debug.DebugConsole.Execute(w, "hp 2 9999").Ok);
        Assert.Equal(w.MaxHp(1), w.Hp(1));
        foreach (string bad in (string[])["hp", "hp 2", "hp 2 0", "hp 2 x", "hp 7 5", "hp 2 5 5"]) Assert.False(Debug.DebugConsole.Execute(w, bad).Ok, bad);
    }

    // ---------------------------------------------------------------- Swarm Host

    private static float DronesFrom(World w, float x, float y)
    {
        float far = 0f;
        for (int k = 0; k < w.Deployables.KindCount; k++)
            if (C.DeployableKinds[k].Behaviour.IsDrone)
                foreach (DeployableState d in w.Deployables.Of(k)) far = MathF.Max(far, SimMath.Sqrt((d.X - x) * (d.X - x) + (d.Y - y) * (d.Y - y)));
        return far;
    }

    [Fact]
    public void Drones_fly_to_the_enemy_pointed_at_and_come_back_when_the_aim_is_let_go()
    {
        World w = Room(Swarm);
        w.SetGodMode(0, true);
        int near = w.SpawnEnemy("enemy/sentry", -4f, 0f), far = w.SpawnEnemy("enemy/sentry", 7f, 1f);
        Steps(w, 30);
        Assert.Null(w.DronesSentTo(0));
        Assert.True(DronesFrom(w, 0f, 0f) < 3f);
        Steps(w, 90, Aim(1f, 0f));
        Assert.Equal(far, w.DronesSentTo(0)!.Value.Enemy); // not the nearer one behind
        EnemyState e = w.FindEnemy(far)!.Value;
        Assert.True(DronesFrom(w, e.X, e.Y) < 3.5f, $"{DronesFrom(w, e.X, e.Y)}");
        float hp = e.Hp, other = w.FindEnemy(near)!.Value.Hp;
        Steps(w, 60, Aim(1f, 0f));
        Assert.True(w.FindEnemy(far) is not { } now || now.Hp < hp);
        Assert.Equal(other, w.FindEnemy(near)!.Value.Hp); // every drone, the Attack Drone too, is on the other one
        Steps(w, 120);
        Assert.Null(w.DronesSentTo(0));
        Assert.True(DronesFrom(w, 0f, 0f) < 3f);
    }

    [Fact]
    public void Pointing_at_nothing_sends_them_out_and_never_past_their_reach()
    {
        World w = Room(Swarm);
        Steps(w, 90, Aim(0f, 1f));
        (float x, float y, int enemy) = w.DronesSentTo(0)!.Value;
        float reach = C.Character(Swarm).DronePoint!.Reach;
        Assert.Equal(-1, enemy);
        Assert.InRange(y, 2f, reach);
        Assert.Equal(0f, x, 2);
        w.SpawnEnemy("enemy/sentry", 0f, reach + 3f);
        Steps(w, 30, Aim(0f, 1f));
        Assert.Equal(-1, w.DronesSentTo(0)!.Value.Enemy);
    }

    [Fact]
    public void Nobody_elses_drones_are_sent()
    {
        World w = Room(Baseline);
        w.AddModifiers(0, [new ModifierDef { Stat = "stat/drones", Op = ModifierOp.Flat, Value = 2 }]);
        w.SpawnEnemy("enemy/sentry", 7f, 0f);
        Steps(w, 60, Aim(1f, 0f));
        Assert.Null(w.DronesSentTo(0));
        Assert.True(DronesFrom(w, 0f, 0f) < 3f);
    }

    // ---------------------------------------------------------------- Triage

    [Fact]
    public void Every_4_s_the_mist_heals_only_whoever_is_hurt_most_in_reach()
    {
        RunSession s = Fight(Triage, Baseline, Baseline);
        World w = s.World;
        w.SetPlayerPosition(2, 0f, -11f); // hurt worse, but out of reach
        w.SetHpForTest(0, 80f);
        w.SetHpForTest(1, 40f);
        w.SetHpForTest(2, 10f);
        var mended = new List<(int By, int Who, float Hp)>();
        for (int t = 0; t < 8 * 60; t++)
        {
            for (int p = 0; p < 3; p++) w.SetGodMode(p, true);
            s.Step(Idle);
            foreach (SimEvent e in w.Events)
                if (e.Type == SimEventType.Cue && e.Flags == C.CueIndex(EngineCues.Mended)) mended.Add((e.Owner, e.EntityId, e.Amount));
        }
        Assert.Equal(2, mended.Count);
        Assert.All(mended, m => Assert.Equal((0, 1), (m.By, m.Who)));
        Assert.True(mended[0].Hp >= 4f, "one heal you can see");
        Assert.Equal((80f, 10f), (w.Hp(0), w.Hp(2)));
    }

    [Fact]
    public void Two_mists_never_heal_the_same_player_in_one_beat()
    {
        RunSession s = Fight(Triage, Triage, Baseline);
        World w = s.World;
        (float hurt, float less) = (20f, 70f);
        w.SetHpForTest(2, hurt);
        w.SetHpForTest(0, less);
        var mended = new List<(int By, int Who)>();
        for (int t = 0; t < 8 * 60; t++)
        {
            for (int p = 0; p < 3; p++) w.SetGodMode(p, true);
            s.Step(Idle);
            foreach (SimEvent e in w.Events)
                if (e.Type == SimEventType.Cue && e.Flags == C.CueIndex(EngineCues.Mended)) mended.Add((e.Owner, e.EntityId));
        }
        Assert.Equal(4, mended.Count); // two beats, two mists
        Assert.Equal((2, 2), (mended.Count(m => m.Who == 2), mended.Count(m => m.Who == 0)));
    }

    [Fact]
    public void Alone_the_mist_heals_Triage_and_it_never_heals_past_full()
    {
        RunSession s = Fight(Triage);
        World w = s.World;
        w.SetGodMode(0, true);
        w.SetHpForTest(0, w.MaxHp(0) - 0.5f);
        for (int t = 0; t < 4 * 60; t++) s.Step(Idle);
        Assert.Equal(w.MaxHp(0), w.Hp(0), 3);
    }

    [Theory]
    [InlineData(Baseline, 1f)]
    [InlineData(Triage, 2f)]
    public void Triage_revives_twice_as_fast(string who, float speed)
    {
        RunSession s = Fight(who, Baseline);
        World w = s.World;
        w.DamagePlayer(1, 9999f);
        Assert.True(w.HasReviveMarker(1));
        int ticks = 0;
        for (; ticks < 400 && w.IsOut(1); ticks++)
        {
            w.SetGodMode(0, true);
            (float x, float y) = w.Position(1);
            w.SetPlayerPosition(0, x, y);
            s.Step(Idle);
        }
        Assert.InRange(ticks, C.Combat.Revive.ChannelSeconds * 60f / speed - 2f, C.Combat.Revive.ChannelSeconds * 60f / speed + 3f);
    }

    // ---------------------------------------------------------------- Twin

    [Fact]
    public void When_the_link_breaks_both_hit_harder_for_a_while()
    {
        RunSession s = Fight(Twin, Baseline, Baseline);
        World w = s.World;
        PlayerLinkDef link = C.Character(Twin).Link!;
        int ally = w.LinkedTo(0), third = 3 - ally;
        w.DamagePlayer(ally, 9999f);
        Assert.False(w.IsOut(ally));
        Assert.Equal(w.MaxHp(ally) * link.Save, w.Hp(ally), 2);
        s.Step(Idle);
        Assert.Equal(link.Self + link.BreakBuff!.Value, w.DamageModifiers(0).Increased, 3);
        Assert.Equal((link.BreakBuff.Value, 0f), (w.DamageModifiers(ally).Increased, w.DamageModifiers(third).Increased));
        Assert.True(w.LinkBreakTicksLeft(0) > 0 && w.LinkBreakTicksLeft(ally) > 0 && w.LinkBreakTicksLeft(third) == 0);
        for (int p = 0; p < 3; p++) w.SetGodMode(p, true);
        for (int t = 0; t < link.BreakFrames; t++) s.Step(Idle);
        Assert.Equal(0f, w.DamageModifiers(ally).Increased);
    }

    [Fact]
    public void Alone_a_drone_is_the_other_half_saves_it_once_a_wave()
    {
        RunSession s = Fight(Twin);
        World w = s.World;
        s.Step(Idle);
        s.Step(Idle);
        Assert.True(w.LinkedToDrones(0));
        Assert.Equal(1, w.DroneCount(0));
        w.DamagePlayer(0, 9999f);
        Assert.False(w.IsOut(0));
        Assert.Equal(w.MaxHp(0) * C.Character(Twin).Link!.SaveAlone, w.Hp(0), 2); // less than with a partner
        s.Step(Idle);
        s.Step(Idle);
        Assert.Equal((false, 0), (w.LinkedToDrones(0), w.DroneCount(0)));
        w.SetGodMode(0, true);
        w.EndWaveNow(true);
        for (int t = 0; t < 10 && !w.InBreak; t++) s.Step(Idle);
        Next(s);
        for (int t = 0; t < 4; t++) s.Step(Idle);
        Assert.Equal((true, 1), (w.LinkedToDrones(0), w.DroneCount(0)));
    }

    [Fact]
    public void With_a_team_the_drone_never_comes()
    {
        World w = Room(Twin, Baseline);
        w.SetPlayerPosition(1, 0f, -11f);
        Steps(w, 10);
        Assert.Equal((-1, 0, false), (w.LinkedTo(0), w.DroneCount(0), w.LinkedToDrones(0)));
    }

    [Fact]
    public void When_the_partner_leaves_the_run_a_drone_takes_their_place()
    {
        RunSession s = Fight(Twin, Baseline);
        World w = s.World;
        for (int t = 0; t < 4; t++) s.Step(Idle);
        Assert.Equal((1, 0), (w.LinkedTo(0), w.DroneCount(0)));
        Assert.True(w.LeaveRun(1));
        for (int t = 0; t < 4; t++) s.Step(Idle);
        Assert.Equal((-1, 1, true), (w.LinkedTo(0), w.DroneCount(0), w.LinkedToDrones(0)));
    }

    private static RunSession Fight(params string[] characters)
    {
        var s = new RunSession(C, new WorldSetup { PlayerCount = characters.Length, PlayerCharacters = characters, Run = "run/biome-1", Seed = 5 });
        Next(s);
        for (int p = 0; p < characters.Length; p++) s.World.SetPlayerPosition(p, 0f, p * -2f);
        s.Step(Idle);
        return s;
    }

    private static void Next(RunSession s)
    {
        for (int t = 0; t < 600 && s.World.InBreak; t++)
        {
            for (int p = 0; p < SimConstants.MaxPlayers; p++) if (s.World.IsActive(p)) s.Act(new BreakCommand(p, "action/ready"));
            s.Step(Idle);
        }
        Assert.False(s.World.InBreak);
    }
}
