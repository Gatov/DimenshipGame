using Dimenship.Core.Content;
using Dimenship.Core.Programs;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.Core.Tests.Simulation;
using Dimenship.Core.Trips;
using Dimenship.ShellModel.Missions;
using NUnit.Framework;

namespace Dimenship.ShellModel.Tests;

/// <summary>
/// A trip flown by copies of a crew over a field a real trip found (trip simulation spec, Decisions 1 to 3 and 9),
/// against fields the shipped vessel's own trips found.
/// </summary>
[TestFixture]
public sealed class SimulatedTripTests
{
    private static readonly ExecutorId DockA = new("dock_a");

    /// <summary>A miner on the other frame, which carries less: two copies that are not alike.</summary>
    private static BotBuild SmallMiner => Runs.Set(Runs.Mining, new ItemId("surveyor"));

    private static PastField FieldOf(Vessel vessel) => PastFields.Of(vessel.Engine.Snapshot, Vessel.Catalog)[0];

    /// <summary>The shipped vessel with a trip of these bots home from the Rift.</summary>
    private static Vessel HomeWith(params BotBuild[] bots)
    {
        var vessel = new Vessel();
        vessel.Commission(DockA);
        foreach (var bot in bots)
        {
            vessel.PutInHangar(bot);
        }

        vessel.Engine.Advance(1);
        Launches.Send(vessel.Engine, DockA, Runs.RiftId, bots.Length);
        Missions.AdvanceUntilAllHome(vessel.Engine);
        return vessel;
    }

    private static void FlyTheRiftAgain(Vessel vessel)
    {
        var engine = vessel.Engine;
        Assert.That(engine.Execute(new UnloadPad(DockA)), Is.InstanceOf<CommandAccepted>());
        engine.Advance(1_000);
        Launches.Send(engine, DockA, Runs.RiftId);
        Missions.AdvanceUntilAllHome(engine);
    }

    private static SimulatedTrip Fly(PastField field, IEnumerable<CopyCrew> crew) => SimulatedTrip.Fly(field, crew.ToList(), Vessel.Catalog);

    [Test]
    public void TheCrewATripFlewWith_OnItsOwnField_FliesThatTripsRun()
    {
        var one = FieldOf(HomeWith(Runs.MinerBuild));
        var two = FieldOf(HomeWith(Runs.MinerBuild, SmallMiner));

        Assert.That(SimulatedTrip.AsFlown(one), Has.Count.EqualTo(1));
        Assert.That(SimulatedTrip.AsFlown(two).Select(c => c.Bay), Is.EqualTo(new[] { 1, 2 }));
        Assert.That(Fly(one, SimulatedTrip.AsFlown(one)).Run, Is.EqualTo(one.Flown));
        Assert.That(Fly(two, SimulatedTrip.AsFlown(two)).Run, Is.EqualTo(two.Flown));
    }

    [Test]
    public void AnotherProgram_FliesAnotherTrip_OnTheSameRocks()
    {
        var field = FieldOf(HomeWith(Runs.MinerBuild, Runs.MinerBuild));

        var trip = Fly(field, SimulatedTrip.AsFlown(field).Select(c => c with { Program = Runs.SpreadOut }));

        Assert.That(trip.Run.Rocks, Is.EqualTo(field.Flown.Rocks));
        Assert.That(trip.Run.Bots, Is.Not.EqualTo(field.Flown.Bots));
        Assert.That(trip.Mission.Crew, Is.All.SameAs(Runs.SpreadOut), "the copies' programs, not the bots'");
    }

    [Test]
    public void ACrewGivenOutOfBayOrder_IsFlownInBayOrder()
    {
        var field = FieldOf(HomeWith(Runs.MinerBuild, SmallMiner));
        var crew = SimulatedTrip.AsFlown(field);
        Assert.That(crew[0].Build, Is.Not.EqualTo(crew[1].Build), "fixture: which bot is in which bay can be told");

        var trip = Fly(field, crew.Reverse());

        Assert.That(trip.Crew.Select(c => c.Bay), Is.EqualTo(new[] { 1, 2 }));
        Assert.That(trip.Run, Is.EqualTo(Fly(field, crew).Run));
        Assert.That(trip.Mission.Bays, Is.EqualTo(new[] { 1, 2 }));
        Assert.That(trip.Mission.Bots, Is.EqualTo(crew.Select(c => c.Bot)));
        Assert.That(trip.Mission.Builds, Is.EqualTo(crew.Select(c => c.Build)));
    }

    [Test]
    public void ACrewOfNobody_IsNotFlown()
    {
        var field = FieldOf(HomeWith(Runs.MinerBuild));

        Assert.That(() => Fly(field, Array.Empty<CopyCrew>()), Throws.ArgumentException);
    }

    [Test]
    public void ASimulatedTrip_ReplaysToItsEnd()
    {
        var field = FieldOf(HomeWith(Runs.MinerBuild, Runs.MinerBuild));
        var trip = Fly(field, SimulatedTrip.AsFlown(field).Select(c => c with { Program = Runs.SpreadOut }));

        var replay = new MissionReplay(trip.Mission, field.Site);
        Assert.That(replay.Tick, Is.EqualTo(0), "the replay's clock reads the simulation's own time");
        Assert.That(replay.Mission.Phase, Is.EqualTo(MissionPhase.Preparing));
        replay.Seek(1000);

        Assert.That(replay.AtEnd, Is.True);
        Assert.That(replay.Mission.Phase, Is.EqualTo(MissionPhase.Delivered));
        Assert.That(replay.Tick, Is.EqualTo(trip.Ticks));
        Assert.That(trip.Ticks, Is.EqualTo(TripClock.TripLength(field.Site, trip.Mission.Work!)));
        Assert.That(trip.Mission.Work, Is.EqualTo(SiteWork.Of(field.Site, trip.Run)));
    }

    [Test]
    public void ItsId_IsNoRealMissions()
    {
        var vessel = HomeWith(Runs.MinerBuild);
        FlyTheRiftAgain(vessel);
        FlyTheRiftAgain(vessel);
        var missions = vessel.Engine.Snapshot.Missions;
        Assert.That(missions, Has.Count.EqualTo(3), "fixture");

        Assert.That(SimulatedTrip.Id.Value, Is.LessThan(0));
        Assert.That(missions.Select(m => m.Id.Value), Is.All.GreaterThan(0));
        Assert.That(Fly(FieldOf(vessel), SimulatedTrip.AsFlown(FieldOf(vessel))).Mission.Id, Is.EqualTo(SimulatedTrip.Id));
    }

    [Test]
    public void ItsReport_OpensWithTheComparison()
    {
        var vessel = HomeWith(Runs.MinerBuild, Runs.MinerBuild);
        var field = FieldOf(vessel);
        var trip = Fly(field, SimulatedTrip.AsFlown(field).Select(c => c with { Program = Runs.SpreadOut }));

        var compared = SimulationWords.Compared(trip.Ticks, field.FlownTicks, trip.Run.Landed, field.Flown.Landed);
        Assert.That(trip.Compared, Is.EqualTo(compared));
        Assert.That(trip.Report(vessel.Engine.Snapshot)[0], Is.EqualTo(compared));
        Assert.That(compared, Does.StartWith($"SIMULATED {TripClock.Text(trip.Ticks)} · AS FLOWN {TripClock.Text(field.FlownTicks)} · LANDED "));
    }

    [Test]
    public void ItsReport_NamesCopies()
    {
        var vessel = HomeWith(Runs.MinerBuild, Runs.MinerBuild);
        var snapshot = vessel.Engine.Snapshot;
        var field = FieldOf(vessel);
        var names = snapshot.Bots.Select(b => b.Name).ToList();
        var flown = MissionMonitorModel.ReportOf(field.Trip, snapshot, Vessel.Catalog);
        Assert.That(flown.Any(line => names.Any(line.Contains)), Is.True, "fixture: the trip's report names a bot");

        var report = Fly(field, SimulatedTrip.AsFlown(field)).Report(snapshot);

        // The same crew on the same field flies the same run, so the lines are the trip's own with every bot a copy.
        var asCopies = flown.Select(line => names.Aggregate(line, (l, name) => l.Replace(name, SimulationWords.Copy(name))));
        Assert.That(report.Skip(1), Is.EqualTo(asCopies));
    }

    [Test]
    public void ASimulationsLanes_OpenWithTheComparison_AndNameVirtualBots()
    {
        var vessel = HomeWith(Runs.MinerBuild, Runs.MinerBuild);
        var snapshot = vessel.Engine.Snapshot;
        var field = FieldOf(vessel);
        var trip = Fly(field, SimulatedTrip.AsFlown(field).Select(c => c with { Program = Runs.SpreadOut }));

        var lanes = trip.Lanes(snapshot, Vessel.Catalog);

        Assert.That(lanes.Report.Select(line => line.Text), Is.EqualTo(trip.Report(snapshot)));
        Assert.That(lanes.Report[0], Is.EqualTo(new ReportLine(trip.Compared, null)), "the comparison is about no moment");
        Assert.That(lanes.Bots.Select(lane => lane.Name),
            Is.EqualTo(trip.Crew.Select(c => SimulationWords.Copy(snapshot.Bots.Single(b => b.Id == c.Bot).Name))), "every lane is a virtual bot's");
        Assert.That(lanes.Bots.SelectMany(lane => lane.Marks).All(mark => lanes.Report[mark.Line].Text == mark.Text), Is.True,
            "a mark names its own line, the comparison counted");
        Assert.That(lanes.Length, Is.EqualTo(trip.Ticks));
    }

    [Test]
    public void ASimulationOfCopiesThatStayAboard_StillHasLanes()
    {
        var vessel = HomeWith(Runs.MinerBuild, Runs.MinerBuild);
        var field = FieldOf(vessel);
        var trip = Fly(field, SimulatedTrip.AsFlown(field).Select(c => c with { Build = Vessel.Bare(Runs.Miner) }));

        var lanes = trip.Lanes(vessel.Engine.Snapshot, Vessel.Catalog);

        Assert.That(lanes.Bots, Has.Count.EqualTo(2));
        Assert.That(lanes.WorkEnd, Is.EqualTo(lanes.WorkStart));
        Assert.That(lanes.Report.Select(line => line.Text), Is.EqualTo(trip.Report(vessel.Engine.Snapshot)));
    }

    /// <summary>No copy can leave the craft: the work has no length, and nothing may divide by it.</summary>
    [Test]
    public void ACrewThatAllStaysAboard_RunsAndReplays()
    {
        var vessel = HomeWith(Runs.MinerBuild, Runs.MinerBuild);
        var field = FieldOf(vessel);

        var trip = Fly(field, SimulatedTrip.AsFlown(field).Select(c => c with { Build = Vessel.Bare(Runs.Miner) }));

        Assert.That(trip.Run.Landed, Is.EqualTo(0));
        var replay = new MissionReplay(trip.Mission, field.Site);
        while (!replay.AtEnd)
        {
            Assert.That(TripClock.Of(replay.Mission, field.Site, replay.Tick, replay.SubTickPermille), Is.Not.Null);
            replay.Step(500);
        }

        Assert.That(replay.Mission.Phase, Is.EqualTo(MissionPhase.Delivered));
        Assert.That(replay.Tick, Is.EqualTo(trip.Ticks));
        Assert.That(trip.Report(vessel.Engine.Snapshot).Count(line => line.Contains("STAYED ABOARD")), Is.EqualTo(2), "one line a bay");
    }

    /// <summary>
    /// A simulation's reasons are traced from the copies that flew it, so the rule a sentence names is in the program a
    /// copy flew, which the bot it copies may never have kept.
    /// </summary>
    [Test]
    public void ItsReasons_ReadTheProgramsItsCopiesFlew_AndNameThemAsItsLanesDo()
    {
        var vessel = HomeWith(Runs.MinerBuild, Runs.MinerBuild);
        var field = FieldOf(vessel);
        var own = new FacilityProgram(
            new ProgramId("user:9"), "Mine", ProgramFor.OfPurpose(Runs.Mining),
            new[]
            {
                new ProgramRule("Zanzibar", new RuleStep[]
                {
                    new Branch(new FactHolds(Fact.HasNoTarget), new RuleStep[] { new SetTarget(new TargetKindId("rock"), new TargetStage[] { new SortBy("load", SortOrder.High) }) }, null),
                }),
            });
        var crew = SimulatedTrip.AsFlown(field);
        var trip = Fly(field, new[] { crew[1], crew[0] with { Program = own } });
        var lanes = trip.Lanes(vessel.Engine.Snapshot, Vessel.Catalog)!;

        var reasons = trip.Reasons(lanes, Vessel.Catalog);

        Assert.That(reasons, Is.Not.Null);
        Assert.That(reasons!.Sentence(0, lanes.WorkStart), Does.StartWith(lanes.Bots[0].Name + ReasonWords.Dot).And.Contain("ZANZIBAR: sort by load high first"));
        Assert.That(reasons.Sentence(1, lanes.WorkStart), Does.StartWith(lanes.Bots[1].Name + ReasonWords.Dot).And.Not.Contain("ZANZIBAR"));
    }

    [Test]
    public void AnotherTripsLanes_HaveNoReasonsOfThisOne()
    {
        var field = FieldOf(HomeWith(Runs.MinerBuild, Runs.MinerBuild));
        var vessel = HomeWith(Runs.MinerBuild);
        var alone = Fly(FieldOf(vessel), SimulatedTrip.AsFlown(FieldOf(vessel)));
        var two = Fly(field, SimulatedTrip.AsFlown(field));

        Assert.That(two.Reasons(alone.Lanes(vessel.Engine.Snapshot, Vessel.Catalog)!, Vessel.Catalog), Is.Null, "a lane for one bot, and two flew");
    }
}
