using Evolve.Core.Balance;

namespace Evolve.Core.Tests;

/// <summary>
/// N1 Issue 14 (QA 14-05): <c>evolve-runner odds</c> is the C# port of the retired <c>shop_odds_model.py</c>. The
/// expected rows below are copied from the Python model's output (<c>python shop_odds_model.py --section 1117</c>,
/// Python 3.12.10, seed 20261116, 2,000 trials) on the slice pool; the port uses CPython's RNG, so they match exactly.
/// </summary>
public class OddsModelTests
{
    [Fact]
    public void PyRandom_MatchesCPython()
    {
        // random.Random(20261116): random(), randrange(13), randrange(1000), then shuffle(list(range(6))).
        var rng = new PyRandom(20261116);
        Assert.Equal("0.21036753018335852", rng.Random().ToString("R", System.Globalization.CultureInfo.InvariantCulture));
        Assert.Equal(3, rng.RandBelow(13));
        Assert.Equal(650, rng.RandBelow(1000));
        var xs = new List<int> { 0, 1, 2, 3, 4, 5 };
        rng.Shuffle(xs);
        Assert.Equal([1, 0, 5, 4, 2, 3], xs);
    }

    [Theory]
    [InlineData(SetCountMode.Full, "today  repeats count fully (shipped)      |  100.0%  100.0%   87.9%   99.0%   98.0% |   54.3%  56.2%   5.2%   1.06")]
    [InlineData(SetCountMode.Once, "today  repeats count once (a)             |  100.0%  100.0%   70.7%   91.9%   88.8% |   53.9%  56.6%   5.3%   1.07")]
    [InlineData(SetCountMode.TwoDistinct, "today  3-set needs >= 2 distinct (b)      |  100.0%  100.0%   87.4%   98.8%   98.2% |   54.1%  55.9%   5.2%   1.06")]
    public void MutationOdds_MatchPython_OnTheSlicePool(SetCountMode mode, string python)
    {
        var shipped1117 = new MutationOddsConfig(Serums: 2, Implants: 1, Lean: 2.0, Exclusive: 1.5, Owned: 2.0, Pity: 3);
        string label = python[7..41].TrimEnd();
        Assert.Equal(python, ShopOddsModel.MutRow("today", label, ShopOddsModel.RunMutations(shipped1117, OddsPool.Slice, mode)));
    }

    [Fact]
    public void MutationSweep_MatchesPython_OnTheSlicePool()
    {
        var c = new MutationOddsConfig(2, 1, 2.0, 1.5, 2.0, 3);
        Assert.Equal("today  pre-Q-140 (owned 1, pity 0)        |  100.0%  100.0%   85.0%   98.6%   90.5% |   39.8%  34.6%   4.1%   1.09",
            ShopOddsModel.MutRow("today", "pre-Q-140 (owned 1, pity 0)", ShopOddsModel.RunMutations(c with { Owned = 1.0, Pity = 0 }, OddsPool.Slice)));
        Assert.Equal("today  owned 4, pity 2                    |  100.0%  100.0%   89.2%   98.6%   99.7% |   68.4%  77.8%   8.8%   0.99",
            ShopOddsModel.MutRow("today", "owned 4, pity 2", ShopOddsModel.RunMutations(c with { Owned = 4.0, Pity = 2 }, OddsPool.Slice)));
        Assert.Equal("today  lean 1.5, owned 3, pity 2          |  100.0%  100.0%   91.4%   99.0%   99.5% |   56.4%  60.0%   6.5%   0.97",
            ShopOddsModel.MutRow("today", "lean 1.5, owned 3, pity 2", ShopOddsModel.RunMutations(c with { Lean = 1.5, Owned = 3.0, Pity = 2 }, OddsPool.Slice)));
    }

    [Fact]
    public void FusionOdds_MatchPython_OnTheSlicePool()
    {
        var q140 = new ShopOddsConfig(); // the 1117 report's shop: share 0.33 ×1-4, explore, pity 3
        const string pool = "today 13w, 6 recipes";
        Assert.Equal("today 13w, 6 recipes             uniform      |  83.2% |          w9  71.3%  92.6% |      w8  80.5%  94.5% |   0.62",
            ShopOddsModel.FusionRow(pool, "uniform", ShopOddsModel.RunFusion(OddsPool.Slice, q140.Uniform())));
        Assert.Equal("today 13w, 6 recipes             Q-140        |  88.0% |          w8  78.1%  94.1% |      w8  82.1%  95.5% |   0.93",
            ShopOddsModel.FusionRow(pool, "Q-140", ShopOddsModel.RunFusion(OddsPool.Slice, q140)));
        Assert.Equal("today 13w, 6 recipes             Q-140 sh0.40 |  89.3% |          w9  77.5%  93.8% |      w7  84.9%  96.6% |   0.92",
            ShopOddsModel.FusionRow(pool, "Q-140 sh0.40", ShopOddsModel.RunFusion(OddsPool.Slice, q140 with { Share = 0.40 })));
    }

    [Fact]
    public void ContentRules_AreRead_FromTheData()
    {
        MutationOddsConfig m = MutationOddsConfig.From(TestContent.Base);
        ShopOddsConfig s = ShopOddsConfig.From(TestContent.Base);
        Assert.Equal(TestContent.Base.Progression.MutationOffers.PityOffers, m.Pity);
        Assert.Equal(TestContent.Base.Shop.OffersPerBreak, s.Cards);
        Assert.Equal((double)decimal.Parse(TestContent.Base.Shop.Affinity!.TargetShare.ToString(System.Globalization.CultureInfo.InvariantCulture), System.Globalization.CultureInfo.InvariantCulture), s.Share);
        string report = ShopOddsModel.ForContent(TestContent.Base, OddsPool.Slice, trials: 50);
        Assert.Contains("today  content", report);
        Assert.Contains("today                            content", report);
    }

    [Theory]
    [InlineData(70.65000000000001, 1, "70.7")] // not a tie in binary: rounds up, as Python does
    [InlineData(0.125, 2, "0.12")]             // an exact tie: half to even, as Python does
    [InlineData(99.95, 1, "100.0")]
    [InlineData(1.0, 2, "1.00")]
    public void Fixed_RoundsLikePython(double v, int d, string expected) => Assert.Equal(expected, ShopOddsModel.Fixed(v, d));
}
