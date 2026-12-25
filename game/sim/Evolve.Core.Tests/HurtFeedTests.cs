using Evolve.Core.Feedback;
using Evolve.Core.Input;
using Evolve.Core.Simulation;

namespace Evolve.Core.Tests;

/// <summary>Playtest 2026-12-22 H3: a hit on a player says where it came from and how much it cost.</summary>
public class HurtFeedTests
{
    private static readonly HurtDef Def = new();

    private static World Alone()
    {
        var w = new World(TestContent.Base, new WorldSetup { PlayerCount = 1, Seed = 1, PlayerWeapons = ["weapon/security-smg"] });
        w.Step(new PlayerCommand[SimConstants.MaxPlayers]);
        return w;
    }

    private static SimEvent Hurt(World w) => w.Events.Last(e => e.Type == SimEventType.PlayerHurt);

    [Fact]
    public void TheHurtEvent_PointsTowardTheSource()
    {
        World w = Alone();
        (float x, float y) = w.Position(0);
        w.DamagePlayer(0, 5f, from: (x + 3f, y));
        Assert.Equal((1f, 0f), (Hurt(w).DX, Hurt(w).DY));
        w.DamagePlayer(0, 5f, from: (x, y - 4f));
        Assert.Equal((0f, -1f), (Hurt(w).DX, Hurt(w).DY));
    }

    [Fact]
    public void AHazardUnderfoot_HasNoDirection()
    {
        World w = Alone();
        w.DamagePlayer(0, 5f, kind: DamageKind.Zone);
        Assert.Equal((0f, 0f), (Hurt(w).DX, Hurt(w).DY));
    }

    [Fact]
    public void AnEnemyHit_PointsAtTheEnemy_WithoutBeingTold()
    {
        World w = Alone();
        (float x, float y) = w.Position(0);
        int id = w.SpawnEnemy("enemy/crawler", x - 2f, y);
        w.DamagePlayer(0, 5f, id);
        Assert.True(Hurt(w).DX < -0.9f, $"points left, got {Hurt(w).DX}");
    }

    [Fact]
    public void HitsFromOneSide_ShareAMark_AndOtherSidesAddOne()
    {
        var f = new HurtFeed(Def);
        f.Add(0, 5f, 100f, 1f, 0f, 1.0);
        f.Add(0, 5f, 100f, 0.95f, 0.2f, 1.1);
        Assert.Single(f.Marks(0, 1.2));
        f.Add(0, 5f, 100f, -1f, 0f, 1.2);
        f.Add(0, 5f, 100f, 0f, 0f, 1.2); // a hazard: the ring
        Assert.Equal(3, f.Marks(0, 1.25).Count());
        Assert.Empty(f.Marks(1, 1.25)); // each player has their own
        Assert.Empty(f.Marks(0, 1.2 + Def.MarkSeconds));
    }

    [Fact]
    public void ARunOfHits_IsOneNumber_AndALaterHitStartsANewOne()
    {
        var f = new HurtFeed(Def);
        for (int i = 0; i < 6; i++) f.Add(0, 2f, 100f, 0f, 0f, 1.0 + i * 0.1); // hazard ticks
        Assert.Equal(12f, f.Number(0, 1.6)!.Value.Number.Total);
        f.Add(0, 7f, 100f, 1f, 0f, 1.5 + Def.MergeSeconds + 0.01);
        Assert.Equal(7f, f.Number(0, 2.0)!.Value.Number.Total);
        Assert.Null(f.Number(0, 9.0));
    }

    [Fact]
    public void BiggerHits_ShowStronger()
    {
        var f = new HurtFeed(Def);
        f.Add(0, 1f, 100f, 1f, 0f, 0.0);
        f.Add(1, 30f, 100f, 1f, 0f, 0.0);
        Assert.Equal(Def.MinStrength, f.Marks(0, 0.05).Single().Alpha, 3);
        Assert.Equal(1f, f.Marks(1, 0.05).Single().Alpha, 3);
    }
}
