using Evolve.Core.Content;
using Evolve.Core.Replay;
using Evolve.Core.Simulation;
using Xunit;

namespace Evolve.Core.Tests;

/// <summary>Implant cards (docs/design/content/implant-expansion.md).</summary>
public class ImplantOfferTests
{
    [Fact]
    public void An_installed_implant_is_never_offered_again()
    {
        int seen = 0;
        for (ulong seed = 1; seed <= 12; seed++)
        {
            var s = new RunSession(TestContent.Base, new WorldSetup { PlayerCount = 1, PlayerWeapons = ["weapon/security-smg"], Run = "run/biome-1", Seed = seed }).SkipPrep();
            foreach (string id in new[] { "mutation/spring-tendons", "mutation/reactive-plating", "mutation/hydra-gland", "mutation/targeting-eye" }) Assert.True(s.Console($"give mutation {id} 1").Ok);
            for (int i = 0; i < 12; i++) Assert.True(s.Console("level").Ok);
            Assert.True(s.Console("wave win").Ok);
            while (s.World.CurrentOffer(0) is { } offer)
            {
                foreach (PickCard c in offer.Cards.Where(_ => offer.Kind == PickKind.Mutation))
                {
                    if (TestContent.Base.Mutation(c.Id).Kind != MutationKind.Implant) continue;
                    seen++;
                    Assert.DoesNotContain(c.Id, s.World.Mutations(0));
                }
                if (!s.Act(new Runs.BreakCommand(0, "action/pick", null, 0)).Ok) break;
            }
        }
        Assert.True(seen > 20);
    }
}
