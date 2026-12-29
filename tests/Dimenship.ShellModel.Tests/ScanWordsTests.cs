using Dimenship.Core.Content;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.ShellModel.Computing;
using Dimenship.ShellModel.Missions;
using NUnit.Framework;

namespace Dimenship.ShellModel.Tests;

/// <summary>
/// The words of a scan and of what it finds (<c>docs/superpowers/specs/2026-12-29-computer-scans-for-sites-design.md</c>, Decisions 7, 9
/// and 10), which the computer's panel and the launch screen share.
/// </summary>
public class ScanWordsTests
{
    private static StratumDefinition ShipWreck => Vessel.Catalog.Stratum(Fights.ShipWreck)!;

    [TestCase(1, "0:00:01")]
    [TestCase(9, "0:00:09")]
    [TestCase(600, "0:10:00")]
    [TestCase(10_200, "2:50:00")]
    [TestCase(14_399, "3:59:59")]
    [TestCase(360_000, "100:00:00")]
    public void TheTimeLeft_IsHoursMinutesAndSeconds(long ticks, string words)
    {
        Assert.That(ScanWords.TimeLeft(ticks), Is.EqualTo(words));
        Assert.That(ScanWords.Expires(ticks), Is.EqualTo("EXPIRES IN " + words));
    }

    /// <summary>The last tick a location is good on still has time on it: at 0:00:00 it would be good and out of date at once.</summary>
    [Test]
    public void ALocationWithOneTickLeft_ExpiresInOneSecond()
    {
        var location = new LocationReading(Fights.ShipWreck, 0, 10_200, LocationStanding.Good);

        Assert.That(ScanWords.Worth(location, 10_199), Is.EqualTo("EXPIRES IN 0:00:01"));
    }

    [Test]
    public void AScanJustStarted_ReadsNoneDone()
    {
        Assert.That(ScanWords.UnderWay(new ScanReading(0, 600, Runs: true)).State, Is.EqualTo("SCANNING 0%"));
    }

    [TestCase(2, 4, "2 TO 4 DRONES")]
    [TestCase(3, 3, "3 DRONES")]
    [TestCase(1, 1, "1 DRONE")]
    public void ASwarm_IsNamedByItsRange_AndByOneNumberWhereItHasOne(int fewest, int most, string words)
    {
        Assert.That(ScanWords.Drones(ShipWreck.Field!.Swarm! with { Fewest = fewest, Most = most }), Is.EqualTo(words));
    }

    /// <summary>A site with nobody guarding it is found by its name and its kind alone.</summary>
    [Test]
    public void ASite_IsItsNameItsKindAndItsDrones()
    {
        Assert.That(ScanWords.Site(ShipWreck), Is.EqualTo("SHIP WRECK · COMBAT · 2 TO 4 DRONES"));
        Assert.That(ScanWords.Site(Vessel.Catalog.Stratum(Runs.RiftId)!), Is.EqualTo("SHALLOW RIFT · MINING"));
        Assert.That(ScanWords.NoCoordinates, Is.EqualTo("NO COORDINATES"));
    }

    /// <summary>
    /// The story's danger, its limit and the coordinates' precision are on no screen: a figure that looks like a risk and is none would make a
    /// careful player wait for nothing.
    /// </summary>
    [Test]
    public void NoWordOfAScan_SpeaksOfDangerOrPrecision()
    {
        var words = new List<string> { ScanWords.NoCoordinates };
        foreach (var simulation in new[] { false, true })
        {
            foreach (var scan in new[] { null, new ScanReading(258, 600, Runs: true), new ScanReading(258, 600, Runs: false) })
            {
                foreach (var standing in Enum.GetValues<LocationStanding>())
                {
                    var snapshot = Computers.With(20_900, simulation, scan: scan) with
                    {
                        Location = new LocationReading(Fights.ShipWreck, 0, 10_200, standing),
                    };
                    var research = ComputingReport.For(Vessel.Scenario, snapshot, Vessel.Catalog)!.Researching;
                    words.AddRange(new[]
                    {
                        research.Label, research.Does, research.Command, research.Needs, research.State, research.Tip ?? "", research.CardLine,
                        research.Progress ?? "", research.Find ?? "", research.FindState ?? "",
                    });
                }
            }
        }

        foreach (var code in new[] { EventCode.SiteFound, EventCode.LocationObsolete })
        {
            var told = new SimEvent(1, EventCategory.Planning, code, Fights.ShipWreck.Value, SimEvent.NoData);
            words.Add(EventNews.Sentence(told, new Vessel().Engine.Snapshot, Vessel.Catalog)!);
        }

        foreach (var hidden in new[] { "99.7", "DANGER", "PRECIS" })
        {
            Assert.That(words.Where(w => w.Contains(hidden, StringComparison.OrdinalIgnoreCase)), Is.Empty, hidden);
        }
    }
}
