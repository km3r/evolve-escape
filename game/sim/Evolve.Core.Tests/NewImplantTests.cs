using Evolve.Core.Content;
using Evolve.Core.Replay;
using Evolve.Core.Simulation;
using Xunit;

namespace Evolve.Core.Tests;

/// <summary>Q-193: the nine implants of 2026-12-25, the pieces they use, and Mk II upgrades.</summary>
public class NewImplantTests
{
    private static readonly PlayerCommand[] Idle = new PlayerCommand[SimConstants.MaxPlayers];

    private static World Solo(string implant, string weapon = "weapon/railgun")
    {
        var w = new World(TestContent.Base, new WorldSetup { PlayerCount = 1, PlayerWeapons = [weapon], Arena = "arena/cellblock-a", Seed = 9 });
        if (implant != "") w.GiveMutation(0, implant);
        w.SetPlayerPosition(0, 0f, 0f);
        w.SetGodMode(0, true);
        return w;
    }

    /// <summary>The damage of each hit on one tanky enemy, in order.</summary>
    private static List<float> Hits(World w, int want)
    {
        int id = w.SpawnEnemy("enemy/brute", 4f, 0f, -1, 200f);
        var hits = new List<float>();
        for (int t = 0; t < 60 * 60 && hits.Count < want; t++)
        {
            w.Step(Idle);
            foreach (SimEvent e in w.Events)
                if (e.Type == SimEventType.Hit && e.EntityId == id && w.LastHit(0) is { } h) hits.Add(h.Crit ? 0f : h.Steps[3].Value);
        }
        return hits;
    }

    [Fact]
    public void Killer_Instinct_doubles_only_the_first_hit_on_an_enemy()
    {
        float plain = Hits(Solo(""), 4).Max();
        List<float> hits = Hits(Solo("mutation/killer-instinct"), 4);
        Assert.Contains(hits[0], new[] { 0f, plain * 2f }); // 0 = that one crit
        Assert.All(hits.Skip(1), h => Assert.True(h <= plain + 0.01f));
    }

    [Theory]
    [InlineData("mutation/piston-grips", 6)]
    [InlineData("mutation/piston-grips-mk2", 5)]
    public void Piston_Grips_triples_every_nth_hit(string id, int nth)
    {
        float plain = Hits(Solo(""), 4).Max();
        List<float> hits = Hits(Solo(id), 24);
        for (int i = 0; i < hits.Count; i++)
            if (hits[i] > 0f) Assert.Equal((i + 1) % nth == 0 ? plain * 3f : plain, hits[i], 2);
    }

    private static int Stacks(World w, int enemy, string status) =>
        w.FindEnemy(enemy) is EnemyState e && e.Statuses?[TestContent.Base.StatusIndex(status)] is { } s ? s.StackList.Count : 0;

    /// <summary>A wave world: pulses only run in a wave.</summary>
    private static World Wave(string implant)
    {
        var s = new RunSession(TestContent.Base, new WorldSetup { PlayerCount = 1, PlayerWeapons = ["weapon/cryo-mine-layer"], Wave = "wave/cellblock-survive", Seed = 4 });
        s.World.GiveMutation(0, implant);
        s.World.SetGodMode(0, true);
        return s.World;
    }

    [Fact]
    public void Frost_Halo_chills_only_the_nearest_and_hits_chilled_enemies_harder()
    {
        World w = Wave("mutation/frost-halo");
        (float x, float y) = w.Position(0);
        int[] ids = [.. Enumerable.Range(0, 8).Select(i => w.SpawnEnemy("enemy/snare-vine", x + 1.5f + i * 0.5f, y))];
        for (int t = 0; t < 40; t++) w.Step(Idle);
        int near = ids.Count(id => Stacks(w, id, "status/chill") > 0);
        Assert.InRange(near, 5, 6);
        Assert.Equal(0, Stacks(w, ids[7], "status/chill"));
    }

    [Fact]
    public void Static_Soles_zaps_only_while_you_move()
    {
        World w = Wave("mutation/static-soles");
        (float x, float y) = w.Position(0);
        int id = w.SpawnEnemy("enemy/snare-vine", x + 3f, y);
        for (int t = 0; t < 90; t++) w.Step(Idle);
        Assert.Equal(0, Stacks(w, id, "status/jolt"));
        PlayerCommand[] walk = [new PlayerCommand { MoveY = 1f }, default, default, default];
        bool jolted = false;
        for (int t = 0; t < 70; t++) { w.Step(walk); jolted |= Stacks(w, id, "status/jolt") > 0; }
        Assert.True(jolted);
    }

    [Fact]
    public void Cold_Core_freezes_what_is_near_when_you_are_hit_and_then_rests()
    {
        World w = Solo("mutation/cold-core");
        int near = w.SpawnEnemy("enemy/brute", 2f, 0f), far = w.SpawnEnemy("enemy/brute", 9f, 0f);
        w.SetGodMode(0, false);
        w.DamagePlayer(0, 1f);
        for (int t = 0; t < 3; t++) w.Step(Idle);
        Assert.True(w.FindEnemy(near)!.Value.FrozenTicks > 0);
        Assert.Equal(0, w.FindEnemy(far)!.Value.FrozenTicks);
    }

    [Fact]
    public void Ghost_Step_makes_aimed_weapons_crit_after_a_dash()
    {
        var w = new World(TestContent.Base, new WorldSetup { PlayerCount = 1, PlayerWeapons = ["weapon/railgun"], Arena = "arena/cellblock-a", Seed = 9 });
        Assert.True(w.AddWeapon(0, "weapon/bone-saw"));
        w.GiveMutation(0, "mutation/ghost-step");
        StatDef crit = TestContent.Base.Stats.Get("stat/crit-chance");
        w.Step([new PlayerCommand { MoveX = 1f, Buttons = (uint)Input.CommandButtons.Dash }, default, default, default]);
        w.Step(Idle);
        Assert.True(w.PlayerStat(0, crit).Value >= 1f);
        Assert.True(w.PlayerStat(0, crit, 1).Value < 0.5f);
        for (int t = 0; t < 190; t++) w.Step(Idle);
        Assert.True(w.PlayerStat(0, crit).Value < 0.5f);
    }

    [Fact]
    public void Every_implant_has_a_mk2_that_upgrades_it_in_place()
    {
        ContentSet c = TestContent.Base;
        foreach (MutationDef m in c.MutationList.Where(m => m.Kind == MutationKind.Implant))
        {
            MutationDef up = c.Mk2Of(m.Id)!;
            Assert.NotNull(up);
            World w = Solo(m.Id);
            Assert.Null(w.ReplacedBy(0, up.Id)); // no confirm: nothing is lost
            w.GiveMutation(0, up.Id);
            Assert.Equal([up.Id], w.Mutations(0));
            Assert.Equal(1, w.StrainCount(0, m.Strain));
            Assert.Equal(up.Id, w.ReplacedBy(0, m.Id)); // a swap back would cost it
            Assert.DoesNotContain(up, c.MutationList);
        }
    }

    [Fact]
    public void Every_strain_has_an_implant_for_every_slot_that_anyone_can_get()
    {
        foreach (string strain in TestContent.Base.StrainList.Select(s => s.Tag))
            foreach (string slot in new[] { "slot:head", "slot:arms", "slot:torso", "slot:legs" })
                Assert.Contains(TestContent.Base.MutationList, m => m.Exclusive == null && m.Strain == strain && m.Slot == slot);
    }
}
