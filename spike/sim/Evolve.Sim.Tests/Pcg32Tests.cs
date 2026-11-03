namespace Evolve.Sim.Tests;

public class Pcg32Tests
{
    [Fact]
    public void SameSeedAndStream_GiveSameSequence()
    {
        var a = new Pcg32(42, 7);
        var b = new Pcg32(42, 7);
        for (int i = 0; i < 1000; i++) Assert.Equal(a.NextUInt(), b.NextUInt());
    }

    [Fact]
    public void DifferentStreams_GiveDifferentSequences()
    {
        var a = new Pcg32(42, 1);
        var b = new Pcg32(42, 2);
        int same = 0;
        for (int i = 0; i < 100; i++) if (a.NextUInt() == b.NextUInt()) same++;
        Assert.True(same < 3);
    }

    [Fact]
    public void NextFloat_IsInUnitRange()
    {
        var r = new Pcg32(1, 1);
        for (int i = 0; i < 100_000; i++)
        {
            float f = r.NextFloat();
            Assert.InRange(f, 0f, 0.99999994f);
        }
    }

    [Fact]
    public void NextInt_CoversRangeEvenly()
    {
        var r = new Pcg32(3, 3);
        var counts = new int[4];
        for (int i = 0; i < 40_000; i++) counts[r.NextInt(4)]++;
        foreach (int c in counts) Assert.InRange(c, 9_000, 11_000);
    }
}
