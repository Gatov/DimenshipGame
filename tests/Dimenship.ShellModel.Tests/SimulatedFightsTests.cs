using Dimenship.Core.Content;
using Dimenship.Core.Programs;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.Core.Trips;
using Dimenship.ShellModel.Missions;
using NUnit.Framework;
using static Dimenship.Core.Tests.Simulation.ShippedFight;

namespace Dimenship.ShellModel.Tests;

/// <summary>
/// A crew flown against twenty swarms (<c>2026-12-29-fighter-programs-worth-writing-design.md</c>, Decision 6), on a fight made for the tests. Nothing here
/// says who wins: what is asked is that the twenty are the same for every crew, that each is the kernel's own fight and that the sums are theirs.
/// </summary>
[TestFixture]
public sealed class SimulatedFightsTests
{
    /// <summary>The snapshot after a trip of these bots to the skirmish, home, and the field it brought.</summary>
    internal static (SimulationEngine Engine, PastField Field) Home(params BotBuild[] bots)
    {
        var engine = WithABadDayAhead(bots);
        Send(engine, Skirmish, engine.Snapshot.Bots.Select(b => b.Id).ToArray());
        Missions.AdvanceUntilAllHome(engine);
        return (engine, PastFields.Of(engine.Snapshot, Catalog).Single());
    }

    private static SimulatedFights Fly(PastField field, IReadOnlyList<CopyCrew> crew) => SimulatedFights.Fly(field, crew, Catalog);

    [Test]
    public void TheTwentySwarms_AreTheTripsOwn_AndTheSameNineteenEveryTime()
    {
        var field = Home(Fighter, Fighter).Field;
        var seeds = SimulatedFights.SeedsOf(field);

        Assert.That(seeds, Has.Count.EqualTo(20).And.Unique);
        Assert.That(seeds[0], Is.EqualTo(field.Seed));
        Assert.That(seeds.Skip(1), Is.EqualTo(Enumerable.Range(1, 19).Select(s => (ulong)s)), "fixture: the trip's own seed is none of these");
        Assert.That(SimulatedFights.SeedsOf(field), Is.EqualTo(seeds));
    }

    /// <summary>A seed that is one of the samples would otherwise be flown twice, and count twice.</summary>
    [Test]
    public void ATripWhoseSeedIsOneOfTheSamples_StillMeetsTwentySwarms()
    {
        var field = Home(Fighter).Field;
        var seven = field with { Trip = field.Trip with { FieldSeed = 7 } };

        var seeds = SimulatedFights.SeedsOf(seven);

        Assert.That(seeds, Has.Count.EqualTo(20).And.Unique);
        Assert.That(seeds[0], Is.EqualTo(7));
        Assert.That(seeds, Does.Contain(20UL));
    }

    [Test]
    public void TheCrewAsFlown_FliesTheTripsOwnFightFirst_AndTotalsAsTheCrewAsFlown()
    {
        var field = Home(Fighter, Fighter).Field;

        var fights = Fly(field, SimulatedTrip.AsFlown(field));

        Assert.That(fights.Trips[0].Run, Is.EqualTo(field.Flown), "a simulated fight is the real one on its seed");
        Assert.That(fights.Totals, Is.EqualTo(fights.Flown));
        Assert.That(fights.Totals.Fights, Is.EqualTo(20));
    }

    [Test]
    public void EachFight_IsTheKernelsOwnOnItsSeed()
    {
        var field = Home(Fighter, Fighter).Field;
        var crew = SimulatedTrip.AsFlown(field);
        var fights = Fly(field, crew);
        var seeds = SimulatedFights.SeedsOf(field);

        for (var i = 0; i < SimulatedFights.Count; i++)
        {
            var trip = fights.Trips[i];
            Assert.That(trip.Run, Is.EqualTo(FieldRun.Of(field.Site, field.Dock, crew.Select(c => new CrewMember(c.Build, c.Program, c.Bay)).ToList(), Catalog, seeds[i])));
            Assert.That((trip.Seed, trip.Mission.FieldSeed, trip.Swarm), Is.EqualTo((seeds[i], (ulong?)seeds[i], i)));
            Assert.That(trip.Fights, Is.SameAs(fights));
        }
    }

    [Test]
    public void TheTotals_AddUpTheTwenty()
    {
        var field = Home(Fighter, Fighter).Field;
        var fights = Fly(field, SimulatedTrip.AsFlown(field));
        var (won, broken, lost, landed) = (0, 0, 0, 0L);
        foreach (var run in fights.Trips.Select(t => t.Run))
        {
            won += !run.Lost && run.Report.Count(n => n.Kind == RunNoteKind.DroneDown) == run.Drones.Count ? 1 : 0;
            broken += run.Outcomes.Sum(o => o.Broken.Count);
            lost += run.Lost ? run.Outcomes.Count(o => o.Left) : 0;
            landed += run.Lost ? 0 : run.Landed;
        }

        Assert.That(broken, Is.Positive, "fixture: something broke in twenty fights");
        Assert.That(fights.Totals, Is.EqualTo(new FightTotals(20, won, broken, lost, landed)));
    }

    /// <summary>One crew's fights are read beside the crew as flown, over the very same swarms.</summary>
    [Test]
    public void AnotherCrew_MeetsTheSameTwenty_AndIsReadBesideTheCrewAsFlown()
    {
        var field = Home(Fighter, Fighter).Field;
        var flown = Fly(field, SimulatedTrip.AsFlown(field));

        var alone = Fly(field, SimulatedTrip.AsFlown(field).Take(1).ToList());

        Assert.That(alone.Trips.Select(t => t.Run.Drones.Count), Is.EqualTo(flown.Trips.Select(t => t.Run.Drones.Count)));
        Assert.That(alone.Flown, Is.EqualTo(flown.Totals));
        Assert.That(alone.AsFlown, Is.EqualTo(flown.Trips.Select(t => t.Run)));
        Assert.That(alone.Words, Is.EqualTo(SimulationWords.Totals(alone.Totals, alone.Flown)));
    }

    /// <summary>Nobody left the craft, so nobody fought: twenty quiet trips are no twenty wins.</summary>
    [Test]
    public void ACrewThatCannotLeaveTheCraft_WinsNothing()
    {
        var field = Home(Fighter).Field;
        var stuck = SimulatedTrip.AsFlown(field).Select(c => c with { Build = c.Build.WithBroken("thruster") }).ToList();

        Assert.That(Fly(field, stuck).Totals, Is.EqualTo(new FightTotals(20, 0, 0, 0, 0)));
    }

    [Test]
    public void AFightsReport_OpensWithWhichSwarmItIs_AndEndsWithItsBill()
    {
        var (engine, field) = Home(Fighter, Fighter);
        var trip = Fly(field, SimulatedTrip.AsFlown(field)).Trips[3];

        var report = trip.Lanes(engine.Snapshot, Catalog).Report.Select(l => l.Text).ToList();

        Assert.That(report[0], Is.EqualTo(trip.Compared));
        Assert.That(trip.Compared, Does.StartWith($"SWARM 4 OF 20 · {trip.Run.Drones.Count} DRONE"));
        var bill = FightBill.Of(trip.Mission, Catalog)!.Lines(Catalog);
        Assert.That(report.TakeLast(bill.Count), Is.EqualTo(bill));
    }

    /// <summary>The swarm's program is not the player's to read, on a virtual trip as little as on a real one.</summary>
    [Test]
    public void ADronesSentence_StillGivesNoReason()
    {
        var (engine, field) = Home(Fighter);
        var trip = Fly(field, SimulatedTrip.AsFlown(field)).Trips[1];
        var lanes = trip.Lanes(engine.Snapshot, Catalog);
        var reasons = trip.Reasons(lanes, Catalog)!;
        var rules = Catalog.SwarmPrograms.Single().Rules.Select(r => r.Name.ToUpperInvariant()).ToList();

        for (var tick = lanes.WorkStart; tick < lanes.WorkStart + trip.Run.WorkTicks; tick++)
        {
            var sentence = reasons.Sentence(lanes.Bots.Count, tick);
            Assert.That(rules.Where(rule => sentence.Contains($"BY {rule}") || sentence.Contains($"{rule}:")), Is.Empty, sentence);
            Assert.That(reasons.Rows(lanes.Bots.Count, tick), Is.Empty);
        }
    }

    [Test]
    public void AMiningTrip_IsOneFlight_AsItWas()
    {
        var vessel = new Vessel();
        Missions.HomeFromTheRift(vessel);
        var field = PastFields.Of(vessel.Engine.Snapshot, Vessel.Catalog).Single();

        var trip = SimulatedTrip.Fly(field, SimulatedTrip.AsFlown(field), Vessel.Catalog);

        Assert.That(trip.Fights, Is.Null);
        Assert.That(trip.Seed, Is.EqualTo(field.Seed));
    }

    /// <summary>Whoever flies a crew over a field with a swarm is given the first of its twenty, so no door leads to a fight flown once.</summary>
    [Test]
    public void ACrewFlownOverAFightsField_IsTheFirstOfItsTwenty()
    {
        var field = Home(Fighter).Field;

        var trip = SimulatedTrip.Fly(field, SimulatedTrip.AsFlown(field), Catalog);

        Assert.That(trip.Fights!.Trips, Has.Count.EqualTo(20));
        Assert.That(trip, Is.SameAs(trip.Fights.Trips[0]));
        Assert.That(() => SimulatedTrip.Fly(field, Array.Empty<CopyCrew>(), Catalog), Throws.ArgumentException);
    }

    [Test]
    public void AFightsWords_SayItsDronesAndHowItCameOut()
    {
        var (engine, field) = Home(Fighter, Fighter);
        var drones = field.Flown.Drones.Count;

        Assert.That(field.Drones, Is.EqualTo(drones));
        Assert.That(field.Found, Is.EqualTo(
            $"{drones} DRONE{(drones == 1 ? "" : "S")} · {SimulationWords.Outcome(field.Flown)} · FLOWN IN {TripClock.Text(field.FlownTicks)}"));
        Assert.That(TripLog.CanSimulate(field.Trip, engine.Snapshot, Catalog), Is.True, "and its line in the log leads there");
        Assert.That(PastFields.Latest(engine.Snapshot, Catalog), Is.EqualTo(field.Trip.Id), "and the computer's button");
    }

    /// <summary>The owner's rule of 2026-12-29: a fight somebody comes home from can be simulated, and one of which nobody does cannot.</summary>
    [Test]
    public void ALostTrip_OffersItsField_OnlyWhenABotOfItCameHome()
    {
        Assert.That(PastFields.Offers(LostWith(Fighter), Catalog), Is.False, "nobody came home to tell of it");
        Assert.That(PastFields.Offers(LostWith(Fighter, Fighter.WithBroken("thruster")), Catalog), Is.True, "one never left the craft");

        static MissionState LostWith(params BotBuild[] bots)
        {
            var engine = Engine(bots);
            var trip = Send(engine, Nest, engine.Snapshot.Bots.Select(b => b.Id).ToArray());
            while (trip.IsUnderWay)
            {
                engine.Advance(1);
            }

            Assert.That(trip.Phase, Is.EqualTo(MissionPhase.Lost), "fixture");
            return engine.Snapshot.Missions.Single();
        }
    }
}
