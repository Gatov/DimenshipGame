using Dimenship.Core.Content;
using Dimenship.Core.Orders;
using Dimenship.Core.Presentation;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.Core.Tests.Content;
using Dimenship.Core.Tests.Simulation;
using Dimenship.Core.Trips;
using Dimenship.ShellModel.Demo;
using Dimenship.ShellModel.Launch;
using Dimenship.ShellModel.Missions;
using Dimenship.ShellModel.Robotics;
using NUnit.Framework;
using static Dimenship.Core.Tests.Content.DefaultVessel;
using static Dimenship.Core.Tests.Simulation.ShippedFight;

namespace Dimenship.ShellModel.Tests;

/// <summary>
/// What the shell's models make of a trip that lost its crew, of a bot that is gone and of one with something broken (drone swarm spec,
/// Decisions 6, 7 and 18): each is a thing no screen met before, and a model that looked for the bot on the roster would throw. No screen
/// is made for any of it yet; these hold the ones there are to telling the truth.
/// </summary>
public class AftermathTests
{
    private static readonly BotId First = new(1);

    /// <summary>One fighter lost at the nest, and a miner that never went. The snapshot before it docked is the last with the craft away.</summary>
    private static (SimulationEngine Engine, MissionState Trip, WorldSnapshot Before) Lost()
    {
        var engine = Engine(Fighter, Miner);
        var trip = Send(engine, Nest, First);
        var before = engine.Snapshot;
        while (trip.IsUnderWay)
        {
            before = engine.Snapshot;
            engine.Advance(1);
        }

        Assert.That(trip.Phase, Is.EqualTo(MissionPhase.Lost), "fixture: it got away");
        return (engine, engine.Snapshot.Missions.Single(), before);
    }

    private static StratumDefinition Site(MissionState trip) => Catalog.Stratum(trip.Site)!;

    private static SimulationEngine Damaged()
    {
        var engine = Engine(Fighter);
        engine.State.Bots.Bots[0].Build = Fighter.WithBroken("defense").WithBroken("tool");
        engine.Advance(1);
        return engine;
    }

    [Test]
    public void ALostTrip_HasItsReport_ItsLogAndItsLanes_UnderItsBotsNames()
    {
        var (engine, trip, _) = Lost();
        var name = trip.Names.Single();

        var report = MissionMonitorModel.ReportOf(trip, engine.Snapshot, Catalog);
        Assert.That(report, Has.Some.Contains(name));
        Assert.That(report.TakeLast(2), Is.EqualTo(new[] { "LANDED NOTHING", "LOST 1 BOT" }), "it ends with its bill");
        var lanes = MissionMonitorModel.LanesOf(trip, Site(trip), engine.Snapshot, Catalog)!;
        Assert.That(lanes.Report.Select(l => l.Text), Is.EqualTo(report));
        Assert.That(lanes.Report.TakeLast(2).Select(l => l.At), Is.All.Null, "a bill is about no moment");
        Assert.That(MissionLog.Of(trip, Site(trip), engine.Snapshot)[^1].Step, Is.EqualTo(MissionLogStep.Docked));
        Assert.That(MissionMonitorModel.Compared(trip, Site(trip), engine.Snapshot.Missions), Is.Null, "its length is not one to beat");
    }

    [Test]
    public void ALostTrip_IsReplayed_AndStandsAtItsEndWithACraftAndNobodyOut()
    {
        var (_, trip, _) = Lost();
        var replay = new MissionReplay(trip, Site(trip));
        replay.Seek(1000);
        Assert.That(replay.Mission.Phase, Is.EqualTo(MissionPhase.Lost));

        var moment = TripClock.Of(trip, Site(trip), trip.DepartedAtTick, 0)!;
        Assert.That((moment.Phase, moment.PhasePermille, moment.TripPermille), Is.EqualTo((MissionPhase.Lost, 1000, (int?)1000)));
        Assert.That(TripClock.Countdown(trip, Site(trip), trip.DepartedAtTick), Is.Null);
        Assert.That(MissionProgress.Of(trip, 1000)!.Landed, Is.Zero);
    }

    [Test]
    public void TheLogAndTheNews_SayTheCrewWasLost_AndOpenTheTrip()
    {
        var (engine, trip, before) = Lost();
        var told = engine.Snapshot.RecentEvents.Single(e => e.Code == EventCode.ExpeditionLost);

        Assert.That(EventNews.IsNews(told), Is.True);
        Assert.That(EventNews.Sentence(told, engine.Snapshot, Catalog), Does.EndWith("'s crew was lost at the nest"));
        Assert.That(EventNews.Sentence(told, engine.Snapshot, Catalog, DockA), Is.EqualTo("Crew lost at the nest"));
        Assert.That(TripLog.LinkOf(told, engine.Snapshot, Catalog)?.Id, Is.EqualTo(trip.Id));
        Assert.That(TripLog.Of(engine.Snapshot, Catalog).Single().Sentence, Does.EndWith(", lost"));
        Assert.That(FastForward.WaitEnded(before, engine.Snapshot), Is.True, "the wait for a craft ends when it docks, crew or none");
    }

    /// <summary>The event carries an id, and the roster has nobody of it any more.</summary>
    [Test]
    public void TheNewsOfABotsEnrolment_NamesIt_AfterItIsLost()
    {
        var (engine, trip, _) = Lost();
        var joined = new SimEvent(0, EventCategory.Planning, EventCode.BotEnrolled, First.ToString(), SimEvent.NoData);

        Assert.That(EventNews.Sentence(joined, engine.Snapshot, Catalog), Is.EqualTo($"{trip.Names.Single()} JOINED THE HANGAR"));
    }

    [Test]
    public void ALaunchScreenOpenWhileABotIsLost_EmptiesItsBay()
    {
        var engine = Engine(Fighter);
        var composer = new LaunchComposer(Catalog, engine.Snapshot, new ExecutorId("dock_b"));
        composer.ChooseSite(Nest);
        Assert.That(composer.Crew, Is.EqualTo(1), "fixture: the bot is not aboard");
        var trip = Send(engine, Nest, First);
        while (trip.IsUnderWay)
        {
            engine.Advance(1);
            composer.Refresh(engine.Snapshot);
            _ = composer.Bays;
        }

        Assert.That((composer.Crew, composer.Command), Is.EqualTo((0, (LaunchExpedition?)null)));
        Assert.That(composer.Bays[0].Bot, Is.Null, "the bay remembers who flew it last, who is gone");
    }

    /// <summary>Both screens keep what they have flown, and a repaired bot is not the bot that was flown.</summary>
    [Test]
    public void ABotRepairedWhileTheLaunchScreenIsUp_IsFlownAgain()
    {
        var engine = Engine(Miner.WithBroken("tool"));
        var composer = new LaunchComposer(Catalog, engine.Snapshot, DockA);
        composer.ChooseSite(ShallowRift);
        var broken = composer.Estimate;

        engine.State.Bots.Bots[0].Build = Miner;
        engine.Advance(1);
        composer.Refresh(engine.Snapshot);

        var fresh = new LaunchComposer(Catalog, engine.Snapshot, DockA);
        fresh.ChooseSite(ShallowRift);
        Assert.That(composer.Estimate, Is.EqualTo(fresh.Estimate).And.Not.EqualTo(broken));
    }

    [Test]
    public void ABotRepairedWhileTheSimulationIsUp_IsFlownAgain()
    {
        var engine = Engine(Miner);
        var trip = Send(engine, ShallowRift, First);
        Missions.AdvanceUntilAllHome(engine);

        engine.State.Bots.Bots[0].Build = Miner.WithBroken("tool");
        engine.Advance(1);
        var composer = new SimulationComposer(Catalog, engine.Snapshot, new SimulationSetup(), trip.Id);
        composer.Fill(1, First);
        Assert.That(composer.Trip!.Run.Landed, Is.Zero, "fixture: it cut something");

        engine.State.Bots.Bots[0].Build = Miner;
        engine.Advance(1);
        composer.Refresh(engine.Snapshot);
        Assert.That(composer.Trip!.Run.Landed, Is.Positive);
    }

    /// <summary>A crew that is gone brings nothing home, its field included (the owner, 2026-12-29), so no list, link or button offers it.</summary>
    [Test]
    public void ALostCrewsField_IsNotOfferedToASimulation()
    {
        var (engine, trip, _) = Lost();

        Assert.That(PastFields.Offers(trip, Catalog), Is.False);
        Assert.That(TripLog.CanSimulate(trip, engine.Snapshot, Catalog), Is.False);
        Assert.That(PastFields.Of(engine.Snapshot, Catalog), Is.Empty);
        Assert.That(PastFields.Latest(engine.Snapshot, Catalog), Is.Null);
    }

    /// <summary>
    /// The first anti-goal of the drone swarm spec, on the site that ships: a trip launched, flown and over is replayed with a line of its report, and
    /// a mark on the lane of whom it is about, for everything that broke or fell, and the rule our bot was on.
    /// </summary>
    [Test]
    public void AFightAtTheShipWreck_IsReplayedWithWhatBroke_WhenAndToWhom_AndTheRule()
    {
        static bool Hurt(RunNote note) => note.Kind is RunNoteKind.ArmourLost or RunNoteKind.PartBroken or RunNoteKind.BotDown;

        var engine = Enumerable.Range(0, 12).Select(draws => AtTheShipWreck(draws)).FirstOrDefault(e => e.Snapshot.Missions.Single().Run!.Report.Any(Hurt))
            ?? throw new AssertionException("fixture: nothing broke in twelve fights");
        var trip = engine.Snapshot.Missions.Single();
        Assert.That(TripLog.CanSimulate(trip, engine.Snapshot, Shipped.Catalog), Is.EqualTo(trip.Phase == MissionPhase.Delivered));
        var model = new MissionMonitorModel(LaunchPads.Of(engine.Snapshot));
        model.Open(trip, Shipped.Catalog, engine.Snapshot);
        var lanes = model.Lanes!;
        foreach (var note in trip.Run!.Report.Where(Hurt))
        {
            Assert.That(lanes.MarkTip(0, lanes.WorkStart + note.At!.Value), Does.Contain(trip.Names.Single()));
        }

        var said = model.Said(followed: 0, lanes.WorkStart, lanesShown: true, verbose: true);
        Assert.That(said.Sentence, Does.StartWith($"{trip.Names.Single()} · FLYING").Or.StartWith($"{trip.Names.Single()} · FIGHTING"));
        Assert.That(said.Sentence, Does.Contain(" · FIGHT: "));

        model.PickLane(lanes.Bots.Count);
        Assert.That(model.PickedLane, Is.EqualTo(1), "a drone's lane is picked as a bot's is");
        Assert.That(model.Said(0, lanes.WorkStart, true, true).Sentence, Does.StartWith("DRONE 1 · "));
    }

    /// <summary>
    /// One shipped fighter sent to the shipped site and its trip over, on the world's field after <paramref name="draws"/> others. It never leaves a fight, or
    /// keeps the program it was made with.
    /// </summary>
    internal static SimulationEngine AtTheShipWreck(int draws, bool toTheEnd = true)
    {
        var state = ScenarioSeeder.Seed(Shipped.Catalog, Shipped.StockedVessel);
        for (var i = 0; i < draws; i++)
        {
            state.Random.Next(RngDomain.Mission);
        }

        state.Vessel.Facilities.Single(f => f.Id == DefaultVessel.DockA).Built = true;
        state.Vessel.Computer!.Found = new FoundSite(Fights.ShipWreck, state.Clock.Tick);
        Roster.Put(state, Shipped.Catalog, DefaultVessel.Hangar, Fights.Build);
        var engine = new SimulationEngine(Shipped.Catalog, state);
        if (toTheEnd)
        {
            var added = (CommandAccepted)engine.Execute(new AddProgram(Fights.ToTheEnd.For, Fights.ToTheEnd.Label, Fights.ToTheEnd.Rules));
            Assert.That(engine.Execute(new SetBotProgram(state.Bots.Bots[^1].Id, added.Program!.Value)), Is.InstanceOf<CommandAccepted>());
        }

        var sent = Send(engine, Fights.ShipWreck, state.Bots.Bots[^1].Id);
        while (sent.IsUnderWay)
        {
            engine.Advance(1);
        }

        return engine;
    }

    [Test]
    public void TheBotOnTheCard_IsLost_AndTheCardTurnsToAnother_AndItsPlanIsGone()
    {
        var engine = Engine(Fighter, Miner);
        var screen = new RoboticsScreen(Catalog, engine.Execute, engine.PlanOrder);
        screen.See(engine.Snapshot);
        screen.Pick(First);
        screen.PickSocket("tool");
        Assert.That(screen.Take(null), Is.True);
        Assert.That(screen.Card!.Bot, Is.EqualTo(First));

        var trip = Send(engine, Nest, First);
        while (trip.IsUnderWay)
        {
            engine.Advance(1);
            screen.See(engine.Snapshot);
            _ = screen.Card;
        }

        Assert.That(screen.Card!.Bot, Is.EqualTo(new BotId(2)));
        Assert.That(screen.Roster.Select(r => r.Bot), Is.EqualTo(new BotId?[] { new BotId(2) }));
    }

    [Test]
    public void ABrokenPart_IsCalledBroken_AndItsRepairIsAChange()
    {
        var engine = Damaged();
        var broken = engine.Snapshot.Bots.Single().Build;
        var boxes = SocketBoxes.Of(Catalog, Catalog.Fittings, broken, broken, SocketBoxes.Planned, null);

        Assert.That(boxes.Where(b => b.Content.EndsWith(SocketBoxes.Broken)).Select(b => b.Socket), Is.EquivalentTo(new[] { "defense", "tool" }));
        Assert.That(boxes.Select(b => b.Mark), Is.All.Null);
        Assert.That(boxes.Where(b => b.Broken).Select(b => (b.Socket, b.Tag)), Is.EquivalentTo(new[] { ("defense", (string?)"BROKEN"), ("tool", "BROKEN") }));
        Assert.That(SocketBoxes.Changes(Catalog, broken, broken.Repaired()),
            Does.Contain("TOOL: GUN, BROKEN → GUN").And.Contain("DEFENSE: PLATE, BROKEN → PLATE"));
    }

    /// <summary>A copy is an order for a new bot, and no factory makes a broken part.</summary>
    [Test]
    public void ACopyOfABrokenBot_IsWhole_AndCanBeOrdered()
    {
        var engine = Damaged();
        var screen = new RoboticsScreen(Catalog, engine.Execute, engine.PlanOrder);
        screen.See(engine.Snapshot);

        screen.CopyOf(First);

        Assert.That(screen.Draft!.Build, Is.EqualTo(Fighter));
        Assert.That(screen.Card!.Strip.Button, Is.Not.Null.And.Property("Enabled").True);
    }

    [Test]
    public void ABotThatStayedAboardALostTrip_HasItOnItsRecord()
    {
        var engine = Engine(Fighter, Fighter.With("thruster", null));
        var trip = Send(engine, Nest, First, new BotId(2));
        Missions.AdvanceUntilAllHome(engine);

        Assert.That((trip.Phase, engine.Snapshot.Bots.Single().Id), Is.EqualTo((MissionPhase.Lost, new BotId(2))));
        Assert.That(BotRecord.Of(engine.Snapshot, Catalog, new BotId(2)), Is.EqualTo(new BotRecord(1, 0)));
    }
}
