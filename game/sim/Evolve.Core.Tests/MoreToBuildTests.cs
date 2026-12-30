using Evolve.Core.Bots;
using Evolve.Core.Content;
using Evolve.Core.Effects;
using Evolve.Core.Runs;
using Evolve.Core.Simulation;
using Xunit;

namespace Evolve.Core.Tests;

/// <summary>Piece 5 of the 2026-12-29 review: Docking Bay, Autopilot, Patient Zero, Crash Cart, and the rules they brought.</summary>
public class MoreToBuildTests
{
    private const string Burn = "status/burn", Chill = "status/chill";
    private static readonly PlayerCommand[] Idle = new PlayerCommand[SimConstants.MaxPlayers];
    private static readonly PlayerCommand[] Aiming = [new PlayerCommand(0f, 0f, 1f, 0f, 0u), default, default, default];
    private static ContentSet C => TestContent.Base;

    private static World Room(string item, int players = 1, string weapon = "weapon/cryo-mine-layer")
    {
        var w = new World(C, new WorldSetup { PlayerCount = players, PlayerWeapons = [.. Enumerable.Repeat(weapon, players)], Arena = "arena/cellblock-a", Seed = 9 });
        w.GiveItem(0, item);
        for (int p = 0; p < players; p++) w.SetPlayerPosition(p, p, 0f);
        return w;
    }

    private static void Steps(World w, int n, PlayerCommand[]? cmd = null) { for (int t = 0; t < n; t++) w.Step(cmd ?? Idle); }

    private static StatusSlot? Status(World w, int enemy, string status) => w.FindEnemy(enemy) is EnemyState e ? e.Statuses?[C.StatusIndex(status)] : null;

    private static float Damage(World w, int p, string weapon) => w.EstimateDps(p, weapon, 1);

    [Fact]
    public void Docking_Bay_adds_a_drone_and_helps_only_machines()
    {
        World none = Room("item/magnet-glove"), w = Room("item/docking-bay");
        Steps(w, 2);
        Assert.Equal(1, w.DroneCount(0));
        foreach (string id in new[] { "weapon/attack-drone", "weapon/auto-turret", "weapon/cryo-mine-layer" }) Assert.True(Damage(w, 0, id) > Damage(none, 0, id) * 1.3f, id);
        foreach (string id in new[] { "weapon/tesla-coil", "weapon/leech-swarm", "weapon/security-smg" }) Assert.Equal(Damage(none, 0, id), Damage(w, 0, id), 3);
    }

    [Fact]
    public void Autopilot_helps_auto_weapons_only_while_the_player_isnt_aiming()
    {
        World w = Room("item/autopilot");
        float smg = Damage(w, 0, "weapon/security-smg"), gun = Damage(w, 0, "weapon/railgun");
        Steps(w, 2, Aiming);
        Assert.Equal(1.25f, smg / Damage(w, 0, "weapon/security-smg"), 3);
        Assert.Equal(gun, Damage(w, 0, "weapon/railgun"), 3);
        Steps(w, 30); // the grace after letting go runs out
        Assert.Equal(smg, Damage(w, 0, "weapon/security-smg"), 3);
    }

    [Fact]
    public void Bots_with_only_auto_weapons_leave_the_aim_alone_for_Autopilot_and_nobody_else_changes()
    {
        foreach ((string item, string weapon, bool aims) in new[] { ("item/autopilot", "weapon/security-smg", false), ("item/autopilot", "weapon/railgun", true), ("item/magnet-glove", "weapon/security-smg", true) })
        {
            World w = Room(item, 1, weapon);
            w.SpawnEnemy("enemy/brute", 4f, 0f, -1, 500f);
            var cmd = new PlayerCommand[SimConstants.MaxPlayers];
            BotInput.Fill(w, cmd);
            Assert.Equal(aims, cmd[0].AimX != 0f || cmd[0].AimY != 0f);
        }
    }

    [Fact]
    public void Patient_Zero_passes_an_element_on_at_full_stacks_and_as_strong_as_it_was()
    {
        World w = Room("item/patient-zero");
        w.SetPlayerPosition(0, -8f, 0f);
        int dying = w.SpawnEnemy("enemy/brute", 4f, 0f, -1, 500f), near = w.SpawnEnemy("enemy/brute", 6f, 0f, -1, 500f), far = w.SpawnEnemy("enemy/brute", 4f, 8f, -1, 500f);
        w.ApplyStatus(dying, Burn, 0, 2);
        float dps = Status(w, dying, Burn)!.StackList[0].DamagePerSecond;
        w.GiveItem(0, "item/cracked-ampoule"); // a new burn would be stronger than the copied one
        w.SetEnemyForTest(dying, hp: 0.01f); // its own burn kills it, inside a tick, as in play
        for (int t = 0; t < 30 && w.FindEnemy(dying) != null; t++) w.Step(Idle);
        Assert.Equal(5, Status(w, near, Burn)!.StackList.Count);
        Assert.All(Status(w, near, Burn)!.StackList, s => Assert.Equal(dps, s.DamagePerSecond, 3));
        Assert.Null(Status(w, near, Chill)); // it had none
        Assert.Null(Status(w, far, Burn));
    }

    [Fact]
    public void Crash_Cart_heals_the_most_hurt_every_tenth_kill_and_they_hit_harder()
    {
        World w = Room("item/crash-cart", 2);
        w.SetHpForTest(0, 80f); w.SetHpForTest(1, 40f);
        float before = Damage(w, 1, "weapon/security-smg"), mine = Damage(w, 0, "weapon/security-smg");
        for (int i = 0; i < 9; i++) w.KillEnemy(w.SpawnEnemy("enemy/crawler", 9f, 0f), 0);
        Steps(w, 1);
        Assert.Equal(40f, w.Hp(1), 2);
        w.KillEnemy(w.SpawnEnemy("enemy/crawler", 9f, 0f), 0);
        Steps(w, 2);
        Assert.Equal(43f, w.Hp(1), 2);
        Assert.Equal(1.2f, Damage(w, 1, "weapon/security-smg") / before, 3);
        Assert.Equal(mine, Damage(w, 0, "weapon/security-smg"), 3); // the healer isn't the one who was healed
        w.SetPlayerPosition(1, 0f, 9f);
        Steps(w, 5 * SimConstants.TickRate + 5);
        Assert.Equal(before, Damage(w, 1, "weapon/security-smg"), 3);
    }

    [Fact]
    public void A_heal_pickup_counts_as_the_collectors_heal_and_nobody_hurt_means_no_heal()
    {
        World w = Room("item/crash-cart");
        float before = Damage(w, 0, "weapon/security-smg");
        for (int i = 0; i < 10; i++) w.KillEnemy(w.SpawnEnemy("enemy/crawler", 9f, 0f), 0);
        Steps(w, 2);
        Assert.Equal(before, Damage(w, 0, "weapon/security-smg"), 3);
        w.SetHpForTest(0, 50f);
        (float x, float y) = w.Position(0);
        w.DropHealForTest(x, y);
        Steps(w, 2);
        Assert.True(w.Hp(0) > 50f);
        Assert.Equal(1.2f, Damage(w, 0, "weapon/security-smg") / before, 3);
    }

    [Fact]
    public void A_heal_that_answers_heals_cannot_answer_itself()
    {
        var w = new World(TestContent.HealEcho, new WorldSetup { PlayerCount = 1, PlayerWeapons = ["weapon/cryo-mine-layer"], Arena = "arena/cellblock-a", Seed = 9 });
        w.GiveItem(0, "item/echo");
        w.SetHpForTest(0, 20f);
        (float x, float y) = w.Position(0);
        w.DropHealForTest(x, y);
        Steps(w, 1);
        float pickup = w.Hp(0);
        Steps(w, 5);
        Assert.InRange(w.Hp(0) - pickup, 0f, 1.01f);
    }

    // ------------------------------------------------------------------ two starting weapons

    private static SelectState Select(int players, IEnumerable<string>? weapons = null)
    {
        var s = new SelectState(C, C.CharacterList.Select(c => c.Id), weapons: weapons);
        for (int p = 0; p < players; p++) s.Join();
        return s;
    }

    private static void GoTo(SelectState s, int slot, string character)
    {
        for (int k = 0; k < s.Entries && s.Shown(slot)?.Id != character; k++) s.Move(slot, +1);
        Assert.Equal(character, s.Shown(slot)?.Id);
    }

    [Fact]
    public void Every_character_has_a_choice_and_each_choice_starts_a_run()
    {
        foreach (CharacterDef c in C.CharacterList)
        {
            IReadOnlyList<string> o = StartRules.Options(C, c);
            Assert.True(o.Count >= 2, c.Id);
            Assert.Equal(c.StartingWeapons[0], o[0]);
            foreach (string id in o)
                Assert.Equal(id, new World(C, new WorldSetup { PlayerCount = 1, PlayerCharacters = [c.Id], PlayerWeapons = [id], Arena = "arena/cellblock-a" }).WeaponId(0, 0));
        }
        CharacterDef baseline = C.Character("character/baseline");
        Assert.Equal(C.WeaponList.Count(w => w.Tags.Contains("tier:1")), StartRules.Options(C, baseline).Count);
    }

    [Fact]
    public void Only_unlocked_weapons_are_offered()
    {
        SelectState s = Select(1);
        GoTo(s, 0, "character/baseline");
        Assert.DoesNotContain("weapon/auto-shotgun", s.StartOptions(0)); // research
        Assert.Contains("weapon/auto-shotgun", StartRules.Options(C, C.Character("character/baseline")));
        s = Select(1, ["weapon/bone-saw"]);
        GoTo(s, 0, "character/bulwark");
        Assert.Equal(["weapon/bone-saw"], s.StartOptions(0));
        Assert.False(s.StepStart(0, +1));
    }

    [Fact]
    public void The_start_wraps_is_kept_per_character_and_locks_with_ready()
    {
        SelectState s = Select(1);
        GoTo(s, 0, "character/bulwark");
        Assert.True(s.StepStart(0, -1));
        Assert.Equal(1, s.StartIndex(0));
        s.Move(0, +1);
        Assert.Equal(0, s.StartIndex(0));
        s.Move(0, -1);
        Assert.Equal(1, s.StartIndex(0));
        Assert.True(s.Confirm(0).Ok);
        Assert.False(s.StepStart(0, +1));
        Assert.Equal(["weapon/riot-shield"], s.StartPicks);
        s.Back(0);
        Assert.True(s.StepStart(0, +1));
        s.Confirm(0);
        Assert.Equal([""], s.StartPicks); // the character's own
    }

    [Fact]
    public void Leaving_moves_the_later_players_starts_down_and_a_new_player_starts_fresh()
    {
        SelectState s = Select(3);
        for (int p = 0; p < 3; p++) GoTo(s, p, "character/baseline");
        s.StepStart(1, +1);
        s.StepStart(2, +1); s.StepStart(2, +1);
        s.Leave(0);
        Assert.Equal([1, 2], new[] { s.StartIndex(0), s.StartIndex(1) });
        Assert.Equal(2, s.Join());
        GoTo(s, 2, "character/baseline");
        Assert.Equal(0, s.StartIndex(2));
        s.StepStart(2, +1);
        Assert.Equal([1, 2, 1], Enumerable.Range(0, 3).Select(s.StartIndex));
    }

    [Fact]
    public void Random_rolls_a_start_the_character_can_have_and_the_same_team_gets_theirs_back()
    {
        var seen = new HashSet<string>();
        for (int seed = 1; seed <= 40; seed++)
        {
            var s = new SelectState(C, C.CharacterList.Select(c => c.Id), seed: seed);
            s.Join();
            while (s.Cursor(0) != s.RandomIndex) s.Move(0, +1);
            Assert.Empty(s.StartOptions(0));
            Assert.True(s.Confirm(0).Ok);
            string start = s.StartPicks[0];
            seen.Add(start);
            Assert.True(start == "" || s.StartOptions(0).Contains(start));
            _ = new World(C, new WorldSetup { PlayerCount = 1, PlayerCharacters = s.Picks, PlayerWeapons = s.StartPicks, Arena = "arena/cellblock-a" });
        }
        Assert.True(seen.Count > 5 && seen.Contains(""));
        SelectState again = Select(1);
        GoTo(again, 0, "character/twin");
        Assert.True(again.SetStart(0, "weapon/cryo-grenade"));
        Assert.False(again.SetStart(0, "weapon/railgun"));
        Assert.Equal(["weapon/cryo-grenade"], again.StartPicks);
    }

    [Fact]
    public void A_choice_the_character_cannot_hold_is_an_error()
    {
        LoadResult r = TestContent.LoadBaseWith("characters/breaker.json", j => j["startingChoices"] = new System.Text.Json.Nodes.JsonArray("weapon/railgun"));
        Assert.False(r.Ok);
        Assert.Contains("startingChoices[0]", r.Report.ToString());
    }
}
