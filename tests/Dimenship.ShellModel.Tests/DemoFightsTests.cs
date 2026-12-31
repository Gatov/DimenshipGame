using Dimenship.Core.Content;
using Dimenship.Core.Programs;
using Dimenship.Core.Simulation;
using Dimenship.ShellModel.Demo;
using Dimenship.ShellModel.Missions;
using NUnit.Framework;

namespace Dimenship.ShellModel.Tests;

/// <summary>
/// The two fights the demo is told around (<c>docs/superpowers/specs/2026-12-30-pgc-demo-fights-design.md</c>, Decision 6). A swarm is drawn from the
/// campaign's seed, and nothing else in the demo fails when a retune turns the lost fight into a won one: it would play to its end and tell a story that
/// did not happen, in front of a publisher.
/// </summary>
public class DemoFightsTests
{
    private const string Moved = "the campaign's startSeed no longer gives the demo its fights; try another (513 of 3,000 did on content 0.12.0)";

    [Test]
    public void TheDemosFights_AreTheOnesItTells()
    {
        var engine = new Vessel(Vessel.Campaign).Engine;
        var director = PublisherDemo.CreateDirector();
        DemoPlaythrough.Run(engine, Vessel.Catalog, director);
        var played = engine.Snapshot;
        var fights = played.Missions.Where(m => m.Run?.Swarm is not null).ToList();
        Assert.That(fights, Has.Count.EqualTo(2), "fixture: one fight before the lesson and one after it");
        var (first, second) = (fights[0], fights[1]);

        // Run from with one drone left, and nothing to mend: the presenter says all of it.
        var ran = FightTotals.Of(new[] { first.Run! });
        Assert.That((ran.Won, ran.Broken, ran.BotsLost, ran.Landed), Is.EqualTo((0, 0, 0, 0L)), Moved);
        Assert.That(Enumerable.Range(0, first.Run!.Drones.Count).Count(drone => first.Run.DroneDownAt(drone) is null), Is.EqualTo(1), Moved);

        // It is the line and not the swarm: the same field and crew without it.
        var field = PastFields.Of(played, Vessel.Catalog).Single(f => f.Trip.Id == first.Id);
        var taught = SimulatedTrip.AsFlown(field).Select(c => c with { Program = WithoutTheLine(c.Program) }).ToList();
        Assert.That(taught.Select(c => c.Program), Is.All.Matches<FacilityProgram>(HurtFighter.StaysInTheFight), "fixture");
        var twenty = SimulatedFights.Fly(field, taught, Vessel.Catalog);
        Assert.That(FightTotals.Of(new[] { twenty.Trips[0].Run }).Won, Is.EqualTo(1), Moved);
        Assert.That((twenty.Flown.Won, twenty.Flown.Broken, twenty.Totals.Won, twenty.Totals.Broken), Is.EqualTo((12, 0, 20, 10)),
            "the presenter says these numbers: change the line in PresenterLines, the sheet and the story with them");

        var won = FightTotals.Of(new[] { second.Run! });
        Assert.That((won.Won, won.BotsLost), Is.EqualTo((1, 0)), Moved);
        Assert.That(won.Landed, Is.Positive, Moved);
        Assert.That(second.Finds.Select(f => f.Value), Does.Contain("tactic:circle"), Moved);
    }

    private static FacilityProgram WithoutTheLine(FacilityProgram program) =>
        program with { Rules = program.Rules.Select(r => r with { Body = r.Body.Where(s => s is not Branch { If: ArmourIs }).ToArray() }).ToArray() };
}
