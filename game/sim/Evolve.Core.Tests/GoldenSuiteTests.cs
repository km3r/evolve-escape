using Evolve.Core.Content;
using Evolve.Core.Runs;

namespace Evolve.Core.Tests;

/// <summary>N1 Issue 3: the golden suite runs on a frozen fixture pack (game/fixtures/m6), not on the live base pack.</summary>
public class GoldenSuiteTests
{
    private static string FixtureRoot => Path.GetFullPath(Path.Combine(TestContent.ContentRoot, "..", "fixtures", "m6"));

    private static readonly Lazy<ContentSet> Fixture = new(() =>
    {
        LoadResult r = ContentLoader.Load(FixtureRoot);
        if (!r.Ok) throw new InvalidOperationException("fixture pack failed to load:\n" + r.Report);
        return r.Content!;
    });

    [Fact]
    public void FixturePack_IsTheOneTheGoldensWereRecordedOn()
    {
        GoldenSet set = GoldenSuite.Load(Path.Combine(FixtureRoot, "goldens.json"));
        Assert.Equal(set.ContentFingerprint, Fixture.Value.Fingerprint);
    }

    [Fact]
    public void Goldens_CoverEveryWaveTypeOfTheFixture_At1PAnd4P()
    {
        GoldenSet set = GoldenSuite.Load(Path.Combine(FixtureRoot, "goldens.json"));
        foreach (var type in Fixture.Value.WaveTypes.Where(t => Fixture.Value.WaveList.Any(w => w.Type.Id == t.Id)))
            foreach (int players in new[] { 1, 4 })
                Assert.Contains(set.Cases, c => c.Players == players && Fixture.Value.Wave(c.Wave).Type.Id == type.Id);
    }

    [Fact]
    public void OneCase_StillMatches()
    {
        // The whole suite runs in check.ps1 (evolve-runner goldens); one short case here keeps dotnet test honest too.
        GoldenSet set = GoldenSuite.Load(Path.Combine(FixtureRoot, "goldens.json"));
        GoldenRecord survive = set.Cases.First(c => c.Id == "survive-4p");
        Assert.Equal(survive.Hashes, GoldenSuite.Hashes(Fixture.Value, survive.Case));
    }

    [Fact]
    public void ChangingABasePackNumber_DoesNotTouchTheFixtureGoldens()
    {
        // A copy of the live base pack with one number changed loads with a different fingerprint, while the fixture
        // (and so every golden) is untouched: content edits never churn goldens.
        string tmp = Path.Combine(Path.GetTempPath(), "evolve-tests", "base-edit-" + Guid.NewGuid().ToString("N"));
        try
        {
            CopyDir(TestContent.ContentRoot, tmp);
            string weapon = Path.Combine(tmp, "base", "weapons", "security-smg.json");
            string json = File.ReadAllText(weapon);
            Assert.Contains("\"damage\":", json);
            File.WriteAllText(weapon, System.Text.RegularExpressions.Regex.Replace(json, "\"damage\":\\s*([0-9.]+)", m => $"\"damage\": {double.Parse(m.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture) + 1}", System.Text.RegularExpressions.RegexOptions.None, TimeSpan.FromSeconds(1)));
            LoadResult edited = ContentLoader.Load(tmp);
            Assert.True(edited.Ok, edited.Report.ToString());
            Assert.NotEqual(TestContent.Base.Fingerprint, edited.Content!.Fingerprint);
            GoldenSet set = GoldenSuite.Load(Path.Combine(FixtureRoot, "goldens.json"));
            Assert.Equal(set.ContentFingerprint, Fixture.Value.Fingerprint);
        }
        finally
        {
            if (Directory.Exists(tmp)) Directory.Delete(tmp, recursive: true);
        }
    }

    private static void CopyDir(string from, string to)
    {
        foreach (string dir in Directory.EnumerateDirectories(from, "*", SearchOption.AllDirectories))
            Directory.CreateDirectory(Path.Combine(to, Path.GetRelativePath(from, dir)));
        Directory.CreateDirectory(to);
        foreach (string file in Directory.EnumerateFiles(from, "*", SearchOption.AllDirectories))
            File.Copy(file, Path.Combine(to, Path.GetRelativePath(from, file)));
    }
}
