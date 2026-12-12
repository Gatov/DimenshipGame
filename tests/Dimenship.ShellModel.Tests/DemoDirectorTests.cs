using Dimenship.Core.Content;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.ShellModel.Demo;
using NUnit.Framework;

namespace Dimenship.ShellModel.Tests;

public class DemoDirectorTests
{
    private bool _first;
    private bool _second;

    /// <summary>NUnit reuses one fixture instance, so a flag one test raised would be up for the next.</summary>
    [SetUp]
    public void LowerTheFlags() => _first = _second = false;

    /// <summary>
    /// A plate, a directive with two objectives over flags the test flips, and a closing plate. The
    /// predicates read the captured flags and never the snapshot, so a test controls exactly what
    /// the world "did".
    /// </summary>
    private DemoDirector Director() => new(new[]
    {
        new Beat("open", BeatKind.Plate, "K", "Open", new[] { "a" }, Array.Empty<Objective>(), null, null),
        new Beat("work", BeatKind.Directive, "K", "Work", new[] { "b" },
            new[]
            {
                new Objective("first", _ => _first),
                new Objective("second", _ => _second),
            },
            "try the pad", null),
        new Beat("close", BeatKind.Plate, "K", "Close", new[] { "c" }, Array.Empty<Objective>(), null, null),
    });

    private static WorldSnapshot Snapshot() => new Vessel().Engine.Snapshot;

    [Test]
    public void ADirector_OpensOnTheFirstBeat_Briefing()
    {
        var director = Director();

        Assert.That(director.Index, Is.EqualTo(0));
        Assert.That(director.Current.Id, Is.EqualTo("open"));
        Assert.That(director.Stage, Is.EqualTo(DirectorStage.Briefing));
        Assert.That(director.HintShown, Is.False);
        Assert.That(director.Ticks, Is.Empty);
    }

    [Test]
    public void AcknowledgingAPlate_MovesToTheNextBeatsBriefing()
    {
        var director = Director();

        director.Acknowledge();

        Assert.That(director.Index, Is.EqualTo(1));
        Assert.That(director.Stage, Is.EqualTo(DirectorStage.Briefing));
        Assert.That(director.Ticks, Is.EqualTo(new[] { false, false }));
    }

    [Test]
    public void AcknowledgingADirective_StartsTrackingIt_AndDoesNotAdvance()
    {
        var director = Director();
        director.Acknowledge();

        director.Acknowledge();

        Assert.That(director.Index, Is.EqualTo(1));
        Assert.That(director.Stage, Is.EqualTo(DirectorStage.Tracking));
    }

    [Test]
    public void ObjectivesMet_WhileBriefing_DoNotAdvance_UntilAcknowledged()
    {
        var director = Director();
        director.Acknowledge();
        _first = _second = true;
        var snapshot = Snapshot();

        var advanced = director.Observe(snapshot, ArchiveRetrieval.Preset, false);

        Assert.That(advanced, Is.False);
        Assert.That(director.Index, Is.EqualTo(1));
        Assert.That(director.Stage, Is.EqualTo(DirectorStage.Briefing));
        Assert.That(director.Ticks, Is.EqualTo(new[] { true, true }), "a briefing still latches what the world did");

        director.Acknowledge();
        Assert.That(director.Stage, Is.EqualTo(DirectorStage.Tracking));
        Assert.That(director.Index, Is.EqualTo(1), "acknowledging must not skip a beat that is already done");

        Assert.That(director.Observe(snapshot, ArchiveRetrieval.Preset, false), Is.True);
        Assert.That(director.Index, Is.EqualTo(2));
    }

    [Test]
    public void AnObjective_OnceSeenDone_StaysTicked_EvenWhenItTurnsFalse()
    {
        var director = Director();
        director.Acknowledge();
        director.Acknowledge();
        var snapshot = Snapshot();

        _first = true;
        director.Observe(snapshot, ArchiveRetrieval.Preset, false);
        _first = false;
        var advanced = director.Observe(snapshot, ArchiveRetrieval.Preset, false);

        Assert.That(advanced, Is.False);
        Assert.That(director.Ticks, Is.EqualTo(new[] { true, false }));
    }

    [Test]
    public void TheLastObjectiveTicking_AdvancesToTheNextBeat_AndClearsTheTicksAndTheHint()
    {
        var director = Director();
        director.Acknowledge();
        director.Acknowledge();
        director.ShowHint();
        Assert.That(director.HintShown, Is.True);
        var snapshot = Snapshot();

        _first = true;
        Assert.That(director.Observe(snapshot, ArchiveRetrieval.Preset, false), Is.False);
        _second = true;
        var advanced = director.Observe(snapshot, ArchiveRetrieval.Preset, false);

        Assert.That(advanced, Is.True);
        Assert.That(director.Index, Is.EqualTo(2));
        Assert.That(director.Stage, Is.EqualTo(DirectorStage.Briefing));
        Assert.That(director.HintShown, Is.False);
        Assert.That(director.Ticks, Is.Empty);
    }

    [Test]
    public void AcknowledgingTheLastBeat_Finishes_AndFurtherCallsChangeNothing()
    {
        var director = Director();
        director.Acknowledge();
        director.Acknowledge();
        _first = _second = true;
        var snapshot = Snapshot();
        director.Observe(snapshot, ArchiveRetrieval.Preset, false);
        director.Acknowledge();

        Assert.That(director.Stage, Is.EqualTo(DirectorStage.Finished));
        Assert.That(director.Current.Id, Is.EqualTo("close"));
        Assert.That(director.Index, Is.EqualTo(2));

        director.Acknowledge();
        director.ShowHint();
        var advanced = director.Observe(snapshot, ArchiveRetrieval.Preset, false);

        Assert.That(advanced, Is.False);
        Assert.That(director.Stage, Is.EqualTo(DirectorStage.Finished));
        Assert.That(director.Index, Is.EqualTo(2));
        Assert.That(director.Current.Id, Is.EqualTo("close"));
    }

    [Test]
    public void AnEmptyBeatList_IsRefusedAtConstruction()
    {
        Assert.Throws<ArgumentException>(() => new DemoDirector(Array.Empty<Beat>()));
    }

    // The jump, the program the objectives see, and the debrief.

    private static Beat Plate(string id, Func<DemoState, string?>? next = null) =>
        new(id, BeatKind.Plate, "", id, new[] { id }, Array.Empty<Objective>(), null, null, next);

    [Test]
    public void Next_JumpsToTheNamedBeat()
    {
        var director = new DemoDirector(new[] { Plate("a", _ => "c"), Plate("b"), Plate("c") });
        director.Observe(Snapshot(), ArchiveRetrieval.Preset, false);

        director.Acknowledge();

        Assert.That(director.Current.Id, Is.EqualTo("c"));
        Assert.That(director.Stage, Is.EqualTo(DirectorStage.Briefing));
    }

    [Test]
    public void Next_CanJumpBack_SoTheDemoCanLoop()
    {
        var director = new DemoDirector(new[] { Plate("a"), Plate("b", _ => "a") });
        director.Observe(Snapshot(), ArchiveRetrieval.Preset, false);
        director.Acknowledge();

        director.Acknowledge();

        Assert.That(director.Current.Id, Is.EqualTo("a"));
        Assert.That(director.Stage, Is.EqualTo(DirectorStage.Briefing));
    }

    [Test]
    public void Next_ReturningNull_TakesTheFollowingBeat()
    {
        var director = new DemoDirector(new[] { Plate("a", _ => null), Plate("b"), Plate("c") });
        director.Observe(Snapshot(), ArchiveRetrieval.Preset, false);

        director.Acknowledge();

        Assert.That(director.Current.Id, Is.EqualTo("b"));
    }

    [Test]
    public void Next_BeforeAnythingWasObserved_IsNotConsulted()
    {
        var consulted = false;
        var director = new DemoDirector(new[] { Plate("a", _ => { consulted = true; return "c"; }), Plate("b"), Plate("c") });

        director.Acknowledge();

        Assert.That(consulted, Is.False);
        Assert.That(director.Current.Id, Is.EqualTo("b"));
    }

    [Test]
    public void Next_NamingNoBeat_Throws()
    {
        var director = new DemoDirector(new[] { Plate("a", _ => "nowhere"), Plate("b") });
        director.Observe(Snapshot(), ArchiveRetrieval.Preset, false);

        var thrown = Assert.Throws<InvalidOperationException>(() => director.Acknowledge());

        Assert.That(thrown!.Message, Does.Contain("nowhere"));
    }

    [Test]
    public void AnObjective_SeesTheProgramAndWhetherItIsOpen()
    {
        var director = new DemoDirector(new[]
        {
            new Beat("open", BeatKind.Directive, "K", "Open", new[] { "a" },
                new[] { new Objective("the program is on screen", d => d.ProgramOpen && d.Program == ArchiveRetrieval.Preset) },
                null, null),
            Plate("after"),
        });
        director.Acknowledge();
        var snapshot = Snapshot();

        Assert.That(director.Observe(snapshot, ArchiveRetrieval.Preset, false), Is.False);
        Assert.That(director.Ticks, Is.EqualTo(new[] { false }));

        Assert.That(director.Observe(snapshot, ArchiveRetrieval.Preset, true), Is.True);
        Assert.That(director.Current.Id, Is.EqualTo("after"));
    }

    private static readonly ExecutorId Pad = new("dock_a");
    private static readonly StorageId PadHold = new("dock_a_hold");
    private static readonly StratumId Archive = new("native_archive");
    private static readonly ItemId EvidenceBot = new("evidence_bot");

    private static MissionProgram Recovering() => new(ArchiveRetrieval.Preset.Rules
        .Select((rule, i) => i != 2
            ? rule
            : new MissionRule(rule.When, new MissionStatement[]
            {
                new MissionAction(MissionActionKind.WaitForPatrol), new MissionAction(MissionActionKind.TakeSample),
            }))
        .ToList());

    /// <summary>Sends an evidence bot to the archive from a pad built and stocked directly, then reports the launch as the director would see it.</summary>
    private static void Launch(Vessel vessel)
    {
        vessel.Commission(Pad);
        var hold = vessel.Engine.State.Vessel.Storages.Single(s => s.Id == PadHold);
        if (hold.Stock.All(i => i.Item != EvidenceBot))
            hold.Stock.Add(new StoredItem(EvidenceBot, 1_000));

        var result = vessel.Engine.Execute(new LaunchExpedition(Pad, Archive));
        Assert.That(result, Is.InstanceOf<CommandAccepted>(), (result as CommandRefused)?.Reason);
    }

    private static bool AllHome(WorldSnapshot snapshot) =>
        snapshot.Missions.All(m => m.Phase == MissionPhase.Delivered);

    /// <summary>One tick at a time, observed each tick with the program the player has open now, until every craft is home or the bound.</summary>
    private static void FlyHome(Vessel vessel, DemoDirector director, MissionProgram program)
    {
        for (var i = 0; i < 1_000 && !AllHome(vessel.Engine.Snapshot); i++)
        {
            vessel.Engine.Advance(1);
            director.Observe(vessel.Engine.Snapshot, program, false);
        }

        Assert.That(AllHome(vessel.Engine.Snapshot), Is.True, "the craft never came home");
    }

    private static Beat TheTrip() => new("trip", BeatKind.Directive, "K", "Trip", new[] { "go" },
        new[] { new Objective("a trip is home and unjudged", d => d.Snapshot.Missions.Any(m => m.Phase == MissionPhase.Delivered && !d.Debriefed.Contains(m.Id))) },
        null, null);

    private static Beat Debrief(string id = "debrief") => new(id, BeatKind.Debrief, "", id, new[] { id }, Array.Empty<Objective>(), null, null);

    private static DebriefSource Source => new(Archive, ArchiveRetrieval.Resolve);

    [Test]
    public void TheDebrief_JudgesTheProgramTheCraftLaunchedWith()
    {
        var vessel = new Vessel();
        var director = new DemoDirector(new[] { TheTrip(), Debrief(), Plate("end") }, Source);
        director.Acknowledge();
        Launch(vessel);
        director.Observe(vessel.Engine.Snapshot, ArchiveRetrieval.Preset, false);

        // The player fixes the program while the craft is away; the craft flew the preset.
        FlyHome(vessel, director, Recovering());

        Assert.That(director.Current.Id, Is.EqualTo("debrief"));
        Assert.That(director.LastDebrief, Is.Not.Null);
        Assert.That(director.LastDebrief!.Outcome.Kind, Is.EqualTo(OutcomeKind.Scorched));
        Assert.That(director.LastDebrief.Outcome, Is.EqualTo(ArchiveRetrieval.Resolve(ArchiveRetrieval.Preset)));
        Assert.That(director.LastDebrief.Attempt, Is.EqualTo(1));
        Assert.That(director.LastDebrief.Failures, Is.EqualTo(1));
        Assert.That(director.LastDebrief.Mission, Is.EqualTo(vessel.Engine.Snapshot.Missions.Single().Id));
    }

    [Test]
    public void ADebrief_TakesTheLatestDeliveredTrip_AndRetiresTheEarlierOnes()
    {
        var vessel = new Vessel();
        // The directive wants two trips home, so both are delivered before the debrief is entered.
        var twoHome = new Beat("trips", BeatKind.Directive, "K", "Trips", new[] { "go" },
            new[] { new Objective("two trips are home", d => d.Snapshot.Missions.Count(m => m.Phase == MissionPhase.Delivered) >= 2) },
            null, null);
        DemoState? seen = null;
        var spy = new Beat("spy", BeatKind.Directive, "K", "Spy", new[] { "s" },
            new[] { new Objective("never", d => { seen = d; return false; }) }, null, null);
        var director = new DemoDirector(new[] { twoHome, Debrief(), spy }, Source);
        director.Acknowledge();

        Launch(vessel);
        director.Observe(vessel.Engine.Snapshot, ArchiveRetrieval.Preset, false);
        FlyHome(vessel, director, ArchiveRetrieval.Preset);
        Launch(vessel);
        director.Observe(vessel.Engine.Snapshot, Recovering(), false);
        FlyHome(vessel, director, Recovering());

        var missions = vessel.Engine.Snapshot.Missions;
        Assert.That(director.Current.Id, Is.EqualTo("debrief"));
        Assert.That(missions, Has.Count.EqualTo(2));
        Assert.That(director.LastDebrief!.Mission, Is.EqualTo(missions.MaxBy(m => m.Id.Value)!.Id));
        Assert.That(director.LastDebrief.Outcome.Kind, Is.EqualTo(OutcomeKind.Recovered));
        Assert.That(director.LastDebrief.Attempt, Is.EqualTo(1));
        Assert.That(director.LastDebrief.Failures, Is.EqualTo(0), "the earlier scorched trip was retired, not judged");

        director.Acknowledge();
        director.Acknowledge();
        director.Observe(vessel.Engine.Snapshot, Recovering(), false);
        Assert.That(seen!.Debriefed, Is.EquivalentTo(missions.Select(m => m.Id)), "both trips are retired");
    }

    [Test]
    public void ADebriefedTrip_IsInTheStateTheObjectivesSee()
    {
        var vessel = new Vessel();
        DemoState? seen = null;
        var spy = new Beat("spy", BeatKind.Directive, "K", "Spy", new[] { "s" },
            new[] { new Objective("never", d => { seen = d; return false; }) }, null, null);
        var director = new DemoDirector(new[] { TheTrip(), Debrief(), spy }, Source);
        director.Acknowledge();
        Launch(vessel);
        director.Observe(vessel.Engine.Snapshot, ArchiveRetrieval.Preset, false);
        FlyHome(vessel, director, ArchiveRetrieval.Preset);

        director.Acknowledge();
        director.Acknowledge();
        director.Observe(vessel.Engine.Snapshot, ArchiveRetrieval.Preset, false);

        Assert.That(seen!.Debriefed, Is.EqualTo(new[] { vessel.Engine.Snapshot.Missions.Single().Id }));
        Assert.That(seen.LastDebrief, Is.SameAs(director.LastDebrief));
    }

    [Test]
    public void TheFixHint_IsOfferedFromTheSecondFailure()
    {
        var vessel = new Vessel();
        var director = new DemoDirector(new[]
        {
            TheTrip(),
            Debrief(),
            Plate("again", _ => "trip"),
        }, Source);

        void Round(MissionProgram program)
        {
            director.Acknowledge();
            Assert.That(director.Current.Id, Is.EqualTo("trip"));
            director.Acknowledge();
            Launch(vessel);
            director.Observe(vessel.Engine.Snapshot, program, false);
            FlyHome(vessel, director, program);
            Assert.That(director.Current.Id, Is.EqualTo("debrief"));
            director.Acknowledge();
            Assert.That(director.Current.Id, Is.EqualTo("again"));
        }

        Round(ArchiveRetrieval.Preset);
        Assert.That(director.LastDebrief!.Failures, Is.EqualTo(1));
        Assert.That(director.DebriefHintAvailable, Is.False, "one failure is not yet worth a hint");

        Round(ArchiveRetrieval.Preset);
        Assert.That(director.LastDebrief!.Failures, Is.EqualTo(2));
        Assert.That(director.LastDebrief.Attempt, Is.EqualTo(2));
        Assert.That(director.DebriefHintAvailable, Is.True);

        Round(Recovering());
        Assert.That(director.LastDebrief!.Outcome.Kind, Is.EqualTo(OutcomeKind.Recovered));
        Assert.That(director.LastDebrief.Attempt, Is.EqualTo(3));
        Assert.That(director.LastDebrief.Failures, Is.EqualTo(2));
        Assert.That(director.DebriefHintAvailable, Is.False, "a recovered trip needs no fix");
    }

    [Test]
    public void ADebrief_WithNothingDelivered_LeavesTheLastOneAsItWas()
    {
        var director = new DemoDirector(new[] { Plate("a"), Debrief(), Plate("end") }, Source);
        director.Observe(Snapshot(), ArchiveRetrieval.Preset, false);

        director.Acknowledge();

        Assert.That(director.Current.Id, Is.EqualTo("debrief"));
        Assert.That(director.LastDebrief, Is.Null);
        Assert.That(director.DebriefHintAvailable, Is.False);
    }
}
