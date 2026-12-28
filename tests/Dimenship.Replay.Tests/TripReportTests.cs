using Dimenship.Core.Content;
using NUnit.Framework;

namespace Dimenship.Replay.Tests;

/// <summary>
/// The trips <c>tools/replay-diff.sh</c> compares beside the scripts (simplification round, P1). A comparison of two reports proves
/// nothing about what neither has in it, so what is pinned here is mostly that the report is full.
/// </summary>
public class TripReportTests
{
    private const int Seeds = 3;

    private static readonly ContentCatalog Catalog =
        new JsonContentSource(new DirectoryContentFileSystem(Path.Combine(AppContext.BaseDirectory, "content"))).Load().Catalog
        ?? throw new InvalidOperationException("the shipped content does not load");

    private static readonly string Report = TripReport.Format(Catalog, Seeds);

    private static IEnumerable<string> Lines(string start) => Report.Split('\n').Where(l => l.StartsWith(start, StringComparison.Ordinal));

    [Test]
    public void TheReport_WrittenTwice_IsTheSameText()
    {
        Assert.That(TripReport.Format(Catalog, Seeds), Is.EqualTo(Report));
        Assert.That(Report, Does.Not.Contain("\r"), "a report must not take the platform's newline");
    }

    [Test]
    public void EveryShippedFieldSite_IsFlown_InEachBasicSet_ByOneBotAndByAFullCrew()
    {
        var sites = Catalog.Strata.Where(s => s.Field is not null).ToList();
        Assert.That(sites, Has.Count.GreaterThan(1), "fixture: the mine and the fight");
        foreach (var site in sites)
        {
            foreach (var set in Catalog.Purpose(site.Purpose!.Value)!.BasicSets)
            {
                foreach (var crew in new[] { 1, Math.Min(site.BotLimit, Catalog.Facilities.Max(f => f.CraftBays) ?? 0) })
                {
                    Assert.That(Lines($"## {site.Id}, {crew} x {set.Frame}, seed "), Has.Exactly(Seeds).Items, $"{site.Id}, {crew} x {set.Frame}");
                }
            }
        }
    }

    [Test]
    public void AMinersTrip_IsToldByItsCuts_ItsReasonsAndWhatItLanded()
    {
        Assert.That(Lines("- bot 1 Cut "), Is.Not.Empty);
        Assert.That(Lines("- bot 1 why Picked "), Is.Not.Empty);
        Assert.That(Lines("Landed ").Any(l => !l.StartsWith("Landed 0 ", StringComparison.Ordinal)), Is.True, "nothing was brought home");
    }

    /// <summary>Its numbers are placeholders and may be tuned until nobody is hit, and then the fight would be compared by nothing.</summary>
    [Test]
    public void AFight_IsToldByItsHits_AndByWhatTheyBroke()
    {
        Assert.That(Lines("- shot ").Any(l => !l.EndsWith(" for 0", StringComparison.Ordinal)), Is.True, "no shot did anything");
        Assert.That(Lines("- bot ").Any(l => l.Contains(" broken: ", StringComparison.Ordinal)), Is.True, "nothing was broken");
        Assert.That(Lines("- drone 1 path "), Is.Not.Empty);
    }
}
