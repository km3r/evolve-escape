using System.Text.Json;
using Evolve.Core.Content;
using Evolve.Core.Effects;
using Evolve.Core.Replay;
using Evolve.Core.Simulation;
using Xunit;

namespace Evolve.Core.Tests;

/// <summary>Q-220 batch 1: the Pyro and Toxin strains, Meltdown and Carrier, and the pieces they use.</summary>
public class PyroToxinTests
{
    private const string Burn = "status/burn", Corrode = "status/corrode";
    private static readonly PlayerCommand[] Idle = new PlayerCommand[SimConstants.MaxPlayers];
    private static readonly PlayerCommand[] Walk = [new PlayerCommand { MoveY = 1f }, default, default, default];
    private static ContentSet C => TestContent.Base;

    /// <summary>One player in the middle of an arena. The mine layer never hits anything here, so only the mutation acts.</summary>
    private static World Solo(string? mutation = null, string weapon = "weapon/cryo-mine-layer", string? character = null, int players = 1)
    {
        var w = new World(C, new WorldSetup
        {
            PlayerCount = players, PlayerWeapons = [.. Enumerable.Repeat(weapon, players)], Arena = "arena/cellblock-a", Seed = 9,
            PlayerCharacters = character == null ? [] : [character],
        });
        if (mutation != null) w.GiveMutation(0, mutation);
        w.SetPlayerPosition(0, 0f, 0f);
        for (int p = 1; p < players; p++) w.SetPlayerPosition(p, 0f, -8f);
        for (int p = 0; p < players; p++) w.SetGodMode(p, true);
        return w;
    }

    /// <summary>A running wave: pulses only run in one.</summary>
    private static World Wave(string? mutation = null, string? character = null, int players = 1)
    {
        var s = new RunSession(C, new WorldSetup
        {
            PlayerCount = players, PlayerWeapons = [.. Enumerable.Repeat("weapon/cryo-mine-layer", players)], Wave = "wave/cellblock-survive", Seed = 4,
            PlayerCharacters = character == null ? [] : [character],
        });
        if (mutation != null) s.World.GiveMutation(0, mutation);
        for (int p = 0; p < players; p++) s.World.SetGodMode(p, true);
        return s.World;
    }

    private static int Stacks(World w, int enemy, string status) =>
        w.FindEnemy(enemy) is EnemyState e && e.Statuses?[C.StatusIndex(status)] is { } s ? s.StackList.Count : 0;

    private static void Steps(World w, int n, PlayerCommand[]? cmd = null) { for (int t = 0; t < n; t++) w.Step(cmd ?? Idle); }

    /// <summary>An enemy with almost no HP and some stacks, killed by its own DoT with credit to P1.</summary>
    private static void KillWith(World w, int id, string status, int stacks)
    {
        w.ApplyStatus(id, status, 0, stacks);
        for (int t = 0; t < 600 && w.FindEnemy(id) != null; t++) w.Step(Idle);
        Assert.Null(w.FindEnemy(id));
    }

    private static void GiveSet(World w, string strain, int count)
    {
        foreach (MutationDef m in C.MutationList.Where(m => m.Strain == strain && m.Kind == MutationKind.Serum && m.Fill == null).Concat(C.MutationList.Where(m => m.Strain == strain && m.Fill != null)).Take(count)) w.GiveMutation(0, m.Id);
        Assert.Equal(count, w.StrainCount(0, strain));
    }

    // ---------------------------------------------------------------- sets

    [Fact]
    public void Pyro_2_hits_burning_enemies_20_percent_harder()
    {
        float Hit(bool set, bool burning)
        {
            World w = Solo(null, "weapon/railgun");
            if (set) { w.GiveMutation(0, "mutation/hot-soles"); w.GiveMutation(0, "mutation/cauterizer"); }
            int id = w.SpawnEnemy("enemy/brute", 4f, 0f, -1, 200f);
            for (int t = 0; t < 600; t++)
            {
                if (burning && t % 60 == 0) w.ApplyStatus(id, Burn, 0, 1);
                w.Step(Idle);
                foreach (SimEvent e in w.Events)
                    if (e.Type == SimEventType.Hit && e.EntityId == id && w.LastHit(0) is { Crit: false } h) return h.Steps[3].Value;
            }
            throw new InvalidOperationException("never hit");
        }
        float plain = Hit(false, true);
        Assert.Equal(plain, Hit(true, false), 2);
        Assert.Equal(plain * 1.2f, Hit(true, true), 2);
    }

    [Fact]
    public void Pyro_3_burning_kills_explode_and_the_fire_moves_on()
    {
        foreach (bool burning in new[] { true, false })
        {
            World w = Solo();
            GiveSet(w, "strain:pyro", 3);
            int victim = w.SpawnEnemy("enemy/crawler", 6f, 0f, -1, 0.05f), near = w.SpawnEnemy("enemy/brute", 7.5f, 0f), far = w.SpawnEnemy("enemy/brute", 12f, 0f);
            KillWith(w, victim, burning ? Burn : Corrode, 5);
            Steps(w, 2);
            Assert.Equal(burning, Stacks(w, near, Burn) > 0);
            Assert.Equal(0, Stacks(w, far, Burn));
        }
    }

    [Fact]
    public void Toxin_2_adds_one_corrode_to_toxic_hits_only()
    {
        World w = Solo();
        float Extra(string weapon)
        {
            var x = Solo(null, weapon);
            x.GiveMutation(0, "mutation/plague-eye");
            x.GiveMutation(0, "mutation/acid-jets");
            return x.PlayerStat(0, C.Stats.Get("stat/element-stacks")).Value;
        }
        Assert.Equal(1f, Extra("weapon/acid-sprayer"));
        Assert.Equal(0f, Extra("weapon/flare-pistol"));
    }

    [Fact]
    public void Toxin_3_corroded_kills_leave_a_pool_and_the_pools_are_capped()
    {
        World w = Solo();
        GiveSet(w, "strain:toxin", 3);
        int before = w.Zones.Length;
        for (int i = 0; i < 7; i++) KillWith(w, w.SpawnEnemy("enemy/crawler", 6f + i, 3f, -1, 0.05f), Corrode, 5);
        Assert.InRange(w.Zones.Length - before, 1, 4);
        int walker = w.SpawnEnemy("enemy/brute", 12f, 3f);
        bool hit = false;
        for (int t = 0; t < 90; t++) { w.Step(Idle); hit |= Stacks(w, walker, Corrode) > 0; }
        Assert.True(hit);
    }

    // ---------------------------------------------------------------- implants

    [Fact]
    public void Plague_Eye_corrodes_each_enemy_once()
    {
        World w = Solo("mutation/plague-eye", "weapon/railgun");
        int id = w.SpawnEnemy("enemy/brute", 4f, 0f, -1, 500f);
        int applied = 0, last = 0;
        for (int t = 0; t < 60 * 20; t++)
        {
            w.Step(Idle);
            int now = Stacks(w, id, Corrode);
            if (now > last) applied += now - last;
            last = now;
        }
        Assert.Equal(3, applied); // once, though it was hit many times and the stacks ran out in between
        Assert.Equal(0, last);
    }

    [Theory]
    [InlineData("mutation/contagion-grips", 3)]
    [InlineData("mutation/contagion-grips-mk2", 5)]
    public void Contagion_Grips_copies_the_stacks_to_the_nearest_few(string id, int count)
    {
        World w = Solo(id, "weapon/railgun");
        int first = w.SpawnEnemy("enemy/snare-vine", 3f, 0f, -1, 500f);
        int[] others = [.. Enumerable.Range(0, 7).Select(i => w.SpawnEnemy("enemy/snare-vine", 3f, 1f + i * 0.6f, -1, 500f))];
        w.ApplyStatus(first, Corrode, 0, 4);
        for (int t = 0; t < 230 && !others.Any(o => Stacks(w, o, Corrode) > 0); t++)
        {
            if (t % 60 == 0) w.ApplyStatus(first, Corrode, 0, 4);
            w.Step(Idle);
        }
        int[] got = [.. others.Select(o => Stacks(w, o, Corrode))];
        Assert.Equal(count, got.Count(n => n > 0));
        Assert.All(got.Take(count), n => Assert.Equal(Stacks(w, first, Corrode), n)); // nearest first, the same stacks
    }

    [Fact]
    public void Cauterizer_heals_on_burning_kills_only_and_never_past_full()
    {
        foreach ((string status, float hp, float want) in new[] { (Burn, 50f, 51f), (Corrode, 50f, 50f), (Burn, 100f, 100f) })
        {
            World w = Solo("mutation/cauterizer");
            w.SetHpForTest(0, hp);
            KillWith(w, w.SpawnEnemy("enemy/crawler", 6f, 0f, -1, 0.05f), status, 5);
            Steps(w, 1);
            Assert.Equal(want, w.Hp(0), 2);
        }
    }

    [Fact]
    public void Antivenom_Sac_counts_corroded_enemies_near_you_live()
    {
        World w = Solo("mutation/antivenom-sac", "weapon/bone-saw"); // too short to reach the vines: mines would react with the corrode
        StatDef dr = C.Stats.Get("stat/damage-reduction");
        int[] near = [.. Enumerable.Range(0, 3).Select(i => w.SpawnEnemy("enemy/snare-vine", 3f + i, 0f, -1, 500f))];
        int far = w.SpawnEnemy("enemy/snare-vine", 11f, 0f, -1, 500f);
        w.ApplyStatus(near[0], Corrode, 0, 1);
        w.ApplyStatus(near[1], Corrode, 0, 5); // stacks don't count, enemies do
        w.ApplyStatus(far, Corrode, 0, 5);
        Steps(w, 2);
        Assert.Equal(0.08f, w.PlayerStat(0, dr).Value, 3);
        Steps(w, 60 * 5); // corrode ran out
        Assert.Equal(0f, w.PlayerStat(0, dr).Value, 3);
        for (int i = 0; i < 14; i++) w.ApplyStatus(w.SpawnEnemy("enemy/snare-vine", -4f + i * 0.5f, 2f, -1, 500f), Corrode, 0, 1);
        Steps(w, 2);
        Assert.Equal(0.4f, w.PlayerStat(0, dr).Value, 3); // capped
    }

    [Fact]
    public void Hot_Soles_burns_only_where_you_run()
    {
        World w = Wave("mutation/hot-soles");
        Steps(w, 90);
        Assert.Equal(0, w.Zones.Length);
        Steps(w, 90, Walk);
        Assert.InRange(w.Zones.Length, 2, 5);
    }

    [Fact]
    public void Flashpoint_crits_burn_and_plain_hits_do_not()
    {
        World w = Solo("mutation/flashpoint", "weapon/railgun");
        int id = w.SpawnEnemy("enemy/brute", 4f, 0f, -1, 500f);
        int crits = 0, plain = 0;
        for (int t = 0; t < 60 * 60; t++)
        {
            int before = Stacks(w, id, Burn);
            w.Step(Idle);
            foreach (SimEvent e in w.Events)
                if (e.Type == SimEventType.Hit && e.EntityId == id && w.LastHit(0) is { } h)
                {
                    if (h.Crit) { crits++; Assert.True(Stacks(w, id, Burn) >= 1); }
                    else { plain++; Assert.True(Stacks(w, id, Burn) <= before); }
                }
        }
        Assert.True(crits > 0 && plain > 0);
    }

    // ---------------------------------------------------------------- characters

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public void Meltdown_ignites_what_is_close_at_any_player_count(int players)
    {
        World w = Wave(null, "character/meltdown", players);
        (float x, float y) = w.Position(0);
        int near = w.SpawnEnemy("enemy/snare-vine", x + 2f, y), far = w.SpawnEnemy("enemy/snare-vine", x + 6f, y);
        bool lit = false, farLit = false;
        for (int t = 0; t < 60; t++) { w.Step(Idle); lit |= Stacks(w, near, Burn) > 0; farLit |= Stacks(w, far, Burn) > 0; }
        Assert.True(lit);
        Assert.False(farLit);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(4)]
    public void Carrier_bursts_what_dies_corroded_and_passes_the_corrode_on(int players)
    {
        World w = Solo(null, character: "character/carrier", players: players);
        int victim = w.SpawnEnemy("enemy/crawler", 6f, 0f, -1, 0.05f);
        int[] others = [.. new[] { 1f, 2f, 5f }.Select(d => w.SpawnEnemy("enemy/snare-vine", 6f, d))];
        float[] hp = [.. others.Select(o => w.FindEnemy(o)!.Value.Hp)];
        KillWith(w, victim, Corrode, 5);
        Steps(w, 1);
        Assert.Equal([true, true, false], others.Select(o => Stacks(w, o, Corrode) > 0)); // the third is out of reach
        Assert.Equal([true, true, false], others.Select((o, i) => w.FindEnemy(o)!.Value.Hp < hp[i] - 5f));
    }

    [Fact]
    public void Each_new_character_leans_to_its_strain_and_has_one_exclusive_in_it()
    {
        foreach ((string id, string strain) in new[] { ("character/meltdown", "strain:pyro"), ("character/carrier", "strain:toxin") })
        {
            Assert.Equal([strain], C.Character(id).StrainLean);
            MutationDef own = Assert.Single(C.MutationList, m => m.Exclusive == id);
            Assert.Equal((strain, MutationKind.Implant), (own.Strain, own.Kind));
        }
    }

    /// <summary>A row of corroded, nearly dead enemies 2 u apart: one death does not run down it (no effect sets itself off).</summary>
    [Fact]
    public void A_carrier_burst_does_not_set_off_another_one()
    {
        World w = Solo(null, character: "character/carrier");
        int[] row = [.. Enumerable.Range(0, 6).Select(i => w.SpawnEnemy("enemy/snare-vine", 6f, i * 2f))];
        foreach (int id in row) w.ApplyStatus(id, Corrode, 0, 1);
        foreach (int id in row.Skip(1)) w.DamageEnemyForTest(id, w.FindEnemy(id)!.Value.Hp - 4f);
        w.DamageEnemyForTest(row[0], 1e6f);
        Steps(w, 3);
        Assert.Equal(2, row.Count(id => w.FindEnemy(id) == null)); // the first and the one its burst reached
    }

    [Fact]
    public void Burning_enemies_near_meltdown_give_it_armor_up_to_a_maximum()
    {
        World w = Solo(null, character: "character/meltdown");
        float Armor() => w.PlayerStat(0, C.Stats.Get("stat/armor")).Value;
        Steps(w, 5);
        float alone = Armor(), each = C.Character("character/meltdown").CountModifiers[0].ValuePer;
        int[] near = [.. Enumerable.Range(0, 8).Select(i => w.SpawnEnemy("enemy/snare-vine", 3.5f, i - 4f))];
        w.ApplyStatus(near[3], Burn, 0, 1);
        w.ApplyStatus(near[4], Burn, 0, 1);
        Steps(w, 5);
        Assert.Equal(alone + 2 * each, Armor(), 2);
        foreach (int id in near) w.ApplyStatus(id, Burn, 0, 1);
        Steps(w, 5);
        Assert.Equal(alone + 6 * each, Armor(), 2);
    }

    // ---------------------------------------------------------------- load errors

    [Fact]
    public void A_misspelt_status_in_a_condition_fails_the_load()
    {
        using var c = new TempContent().Pack("p", new()
        {
            ["weapons/w.json"] = TempContent.Weapon("w"),
            ["characters/a.json"] = """{"id":"character/a","display":"A","role":"any","startingWeapons":["weapon/w"],"effects":[{"on":"trigger:on-kill","if":{"targetStatus":"status/nope"},"do":[{"verb":"verb/heal","amount":1}]}]}""",
        });
        LoadResult r = c.Load();
        Assert.False(r.Ok);
        Assert.Contains("status/nope", r.Report.ToString());
    }

    [Fact]
    public void A_replay_of_a_burning_corroded_fight_ends_on_the_same_hash()
    {
        ulong Run()
        {
            World w = Solo("mutation/plague-eye", "weapon/incinerator", "character/meltdown");
            foreach (string m in new[] { "caustic-serum", "mutagen-serum" }) w.GiveMutation(0, "mutation/" + m);
            for (int i = 0; i < 12; i++) w.SpawnEnemy("enemy/crawler", 5f + i * 0.4f, i % 3);
            Steps(w, 600);
            return w.ComputeHash();
        }
        Assert.Equal(Run(), Run());
    }

    /// <summary>A character whose rule hurts everything near it shows its reach: a ground ring of the same radius (it once vanished with a model swap).</summary>
    [Fact]
    public void ACharacterThatPulsesDamageShowsItsReach()
    {
        int found = 0;
        foreach (string file in Directory.GetFiles(Path.Combine(TestContent.ContentRoot, "base", "characters"), "*.json"))
        {
            using JsonDocument c = JsonDocument.Parse(File.ReadAllText(file));
            if (!c.RootElement.TryGetProperty("effects", out JsonElement effects)) continue;
            foreach (JsonElement fx in effects.EnumerateArray().Where(e => e.GetProperty("on").GetString() == "trigger:on-pulse"))
                foreach (JsonElement verb in fx.GetProperty("do").EnumerateArray().Where(v => v.GetProperty("verb").GetString() == "verb/area-damage"))
                {
                    using JsonDocument look = JsonDocument.Parse(File.ReadAllText(Path.Combine(TestContent.ContentRoot, "base", "presentation", "characters", Path.GetFileName(file))));
                    Assert.True(look.RootElement.TryGetProperty("groundRing", out JsonElement ring), Path.GetFileName(file) + " has no groundRing");
                    Assert.Equal(verb.GetProperty("radius").GetSingle(), ring.GetProperty("radius").GetSingle());
                    found++;
                }
        }
        Assert.True(found > 0);
    }
}
