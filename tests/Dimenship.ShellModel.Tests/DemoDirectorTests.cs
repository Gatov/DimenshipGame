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
        new Beat("open", BeatKind.Plate, "K", "Open", new[] { "a" }, Array.Empty<Objective>(), null, Array.Empty<string>()),
        new Beat("work", BeatKind.Directive, "K", "Work", new[] { "b" },
            new[]
            {
                new Objective("first", _ => _first),
                new Objective("second", _ => _second),
            },
            "try the pad", Array.Empty<string>()),
        new Beat("close", BeatKind.Plate, "K", "Close", new[] { "c" }, Array.Empty<Objective>(), null, Array.Empty<string>()),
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

        var advanced = director.Observe(snapshot, CorridorWatch.Preset, false);

        Assert.That(advanced, Is.False);
        Assert.That(director.Index, Is.EqualTo(1));
        Assert.That(director.Stage, Is.EqualTo(DirectorStage.Briefing));
        Assert.That(director.Ticks, Is.EqualTo(new[] { true, true }), "a briefing still latches what the world did");

        director.Acknowledge();
        Assert.That(director.Stage, Is.EqualTo(DirectorStage.Tracking));
        Assert.That(director.Index, Is.EqualTo(1), "acknowledging must not skip a beat that is already done");

        Assert.That(director.Observe(snapshot, CorridorWatch.Preset, false), Is.True);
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
        director.Observe(snapshot, CorridorWatch.Preset, false);
        _first = false;
        var advanced = director.Observe(snapshot, CorridorWatch.Preset, false);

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
        Assert.That(director.Observe(snapshot, CorridorWatch.Preset, false), Is.False);
        _second = true;
        var advanced = director.Observe(snapshot, CorridorWatch.Preset, false);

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
        director.Observe(snapshot, CorridorWatch.Preset, false);
        director.Acknowledge();

        Assert.That(director.Stage, Is.EqualTo(DirectorStage.Finished));
        Assert.That(director.Current.Id, Is.EqualTo("close"));
        Assert.That(director.Index, Is.EqualTo(2));

        director.Acknowledge();
        director.ShowHint();
        var advanced = director.Observe(snapshot, CorridorWatch.Preset, false);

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
        new(id, BeatKind.Plate, "", id, new[] { id }, Array.Empty<Objective>(), null, Array.Empty<string>(), next);

    [Test]
    public void Next_JumpsToTheNamedBeat()
    {
        var director = new DemoDirector(new[] { Plate("a", _ => "c"), Plate("b"), Plate("c") });
        director.Observe(Snapshot(), CorridorWatch.Preset, false);

        director.Acknowledge();

        Assert.That(director.Current.Id, Is.EqualTo("c"));
        Assert.That(director.Stage, Is.EqualTo(DirectorStage.Briefing));
    }

    [Test]
    public void Next_CanJumpBack_SoTheDemoCanLoop()
    {
        var director = new DemoDirector(new[] { Plate("a"), Plate("b", _ => "a") });
        director.Observe(Snapshot(), CorridorWatch.Preset, false);
        director.Acknowledge();

        director.Acknowledge();

        Assert.That(director.Current.Id, Is.EqualTo("a"));
        Assert.That(director.Stage, Is.EqualTo(DirectorStage.Briefing));
    }

    [Test]
    public void Next_ReturningNull_TakesTheFollowingBeat()
    {
        var director = new DemoDirector(new[] { Plate("a", _ => null), Plate("b"), Plate("c") });
        director.Observe(Snapshot(), CorridorWatch.Preset, false);

        director.Acknowledge();

        Assert.That(director.Current.Id, Is.EqualTo("b"));
    }

    [Test]
    public void Next_BeforeAnythingWasObserved_IsNotConsulted_AndTheBeatIsNotLeft()
    {
        var consulted = false;
        var director = new DemoDirector(new[] { Plate("a", _ => { consulted = true; return "c"; }), Plate("b"), Plate("c") });

        Assert.Throws<InvalidOperationException>(() => director.Acknowledge());

        Assert.That(consulted, Is.False);
        Assert.That(director.Current.Id, Is.EqualTo("a"), "a jump decided blind is refused, not replaced by the following beat");
    }

    [Test]
    public void Next_NamingNoBeat_Throws()
    {
        var director = new DemoDirector(new[] { Plate("a", _ => "nowhere"), Plate("b") });
        director.Observe(Snapshot(), CorridorWatch.Preset, false);

        var thrown = Assert.Throws<InvalidOperationException>(() => director.Acknowledge());

        Assert.That(thrown!.Message, Does.Contain("nowhere"));
    }

    [Test]
    public void AnObjective_SeesTheProgramAndWhetherItIsOpen()
    {
        var director = new DemoDirector(new[]
        {
            new Beat("open", BeatKind.Directive, "K", "Open", new[] { "a" },
                new[] { new Objective("the program is on screen", d => d.ProgramOpen && d.Program == CorridorWatch.Preset) },
                null, Array.Empty<string>()),
            Plate("after"),
        });
        director.Acknowledge();
        var snapshot = Snapshot();

        Assert.That(director.Observe(snapshot, CorridorWatch.Preset, false), Is.False);
        Assert.That(director.Ticks, Is.EqualTo(new[] { false }));

        Assert.That(director.Observe(snapshot, CorridorWatch.Preset, true), Is.True);
        Assert.That(director.Current.Id, Is.EqualTo("after"));
    }

    private static readonly StratumId DayBehind = new("native_day_behind");

    private static MissionProgram Recovering() => new(CorridorWatch.Preset.Rules
        .Select((rule, i) => i != 2
            ? rule
            : new MissionRule(rule.When, new MissionStatement[]
            {
                new MissionAction(MissionActionKind.WaitForPatrol), new MissionAction(MissionActionKind.Record),
            }))
        .ToList());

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
        null, Array.Empty<string>());

    private static Beat Debrief(string id = "debrief") => new(id, BeatKind.Debrief, "", id, new[] { id }, Array.Empty<Objective>(), null, Array.Empty<string>());

    private static DebriefSource Source => new(DayBehind, CorridorWatch.Resolve);

    [Test]
    public void TheDebrief_JudgesTheProgramTheCraftLaunchedWith()
    {
        var vessel = new Vessel();
        var director = new DemoDirector(new[] { TheTrip(), Debrief(), Plate("end") }, Source);
        director.Acknowledge();
        vessel.LaunchToTheDayBehind();
        director.Observe(vessel.Engine.Snapshot, CorridorWatch.Preset, false);

        // The player fixes the program while the craft is away; the craft flew the preset.
        FlyHome(vessel, director, Recovering());

        Assert.That(director.Current.Id, Is.EqualTo("debrief"));
        Assert.That(director.LastDebrief, Is.Not.Null);
        Assert.That(director.LastDebrief!.Outcome.Kind, Is.EqualTo(OutcomeKind.Spotted));
        Assert.That(director.LastDebrief.Outcome, Is.EqualTo(CorridorWatch.Resolve(CorridorWatch.Preset)));
        Assert.That(director.LastDebrief.Attempt, Is.EqualTo(1));
        Assert.That(director.LastDebrief.Failures, Is.EqualTo(1));
        Assert.That(director.LastDebrief.Mission, Is.EqualTo(vessel.Engine.Snapshot.Missions.Single().Id));
    }

    [Test]
    public void TheDirector_KnowsTheProgramATripLaunchedWith()
    {
        var vessel = new Vessel();
        var director = new DemoDirector(new[] { TheTrip(), Debrief(), Plate("end") }, Source);
        director.Acknowledge();
        vessel.LaunchToTheDayBehind();
        director.Observe(vessel.Engine.Snapshot, CorridorWatch.Preset, false);
        var mission = vessel.Engine.Snapshot.Missions.Single().Id;

        // The program on screen changes after the launch; the trip keeps the one it flew.
        director.Observe(vessel.Engine.Snapshot, Recovering(), false);

        Assert.That(director.ProgramOf(mission), Is.SameAs(CorridorWatch.Preset));
        Assert.That(director.ProgramOf(new MissionId(mission.Value + 99)), Is.Null);
    }

    [Test]
    public void ATripIsDrawnByTheProgramItLaunchedWith_NotAnEditMadeWhileItIsAway()
    {
        var vessel = new Vessel();
        var director = new DemoDirector(new[] { TheTrip(), Debrief(), Plate("end") }, Source);
        director.Acknowledge();
        vessel.LaunchToTheDayBehind();
        var mission = vessel.Engine.Snapshot.Missions.Single().Id;

        // The shell hands the launch to the Missions panel before the director sees it: until the
        // capture there is no program of the trip's, and the shell draws it by the program on screen,
        // which is the one about to be captured.
        Assert.That(director.ProgramOf(mission), Is.Null);

        director.Observe(vessel.Engine.Snapshot, CorridorWatch.Preset, false);

        // The presenter adds the fix mid-flight and features the trip again: the feed rebinds, and
        // must still walk the preset the debrief will judge.
        var edited = Recovering();
        director.Observe(vessel.Engine.Snapshot, edited, false);

        Assert.That(director.ProgramOf(mission), Is.SameAs(CorridorWatch.Preset));
        Assert.That(CorridorWatch.Resolve(director.ProgramOf(mission)!).Kind, Is.EqualTo(OutcomeKind.Spotted));
        Assert.That(CorridorWatch.Resolve(edited).Kind, Is.EqualTo(OutcomeKind.Recorded));
    }

    [Test]
    public void ADebrief_TakesTheLatestDeliveredTrip_AndRetiresTheEarlierOnes()
    {
        var vessel = new Vessel();
        // The directive wants two trips home, so both are delivered before the debrief is entered.
        var twoHome = new Beat("trips", BeatKind.Directive, "K", "Trips", new[] { "go" },
            new[] { new Objective("two trips are home", d => d.Snapshot.Missions.Count(m => m.Phase == MissionPhase.Delivered) >= 2) },
            null, Array.Empty<string>());
        DemoState? seen = null;
        var spy = new Beat("spy", BeatKind.Directive, "K", "Spy", new[] { "s" },
            new[] { new Objective("never", d => { seen = d; return false; }) }, null, Array.Empty<string>());
        var director = new DemoDirector(new[] { twoHome, Debrief(), spy }, Source);
        director.Acknowledge();

        vessel.LaunchToTheDayBehind();
        director.Observe(vessel.Engine.Snapshot, CorridorWatch.Preset, false);
        FlyHome(vessel, director, CorridorWatch.Preset);
        vessel.LaunchToTheDayBehind();
        director.Observe(vessel.Engine.Snapshot, Recovering(), false);
        FlyHome(vessel, director, Recovering());

        var missions = vessel.Engine.Snapshot.Missions;
        Assert.That(director.Current.Id, Is.EqualTo("debrief"));
        Assert.That(missions, Has.Count.EqualTo(2));
        Assert.That(director.LastDebrief!.Mission, Is.EqualTo(missions.MaxBy(m => m.Id.Value)!.Id));
        Assert.That(director.LastDebrief.Outcome.Kind, Is.EqualTo(OutcomeKind.Recorded));
        Assert.That(director.LastDebrief.Attempt, Is.EqualTo(1));
        Assert.That(director.LastDebrief.Failures, Is.EqualTo(0), "the earlier spotted trip was retired, not judged");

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
            new[] { new Objective("never", d => { seen = d; return false; }) }, null, Array.Empty<string>());
        var director = new DemoDirector(new[] { TheTrip(), Debrief(), spy }, Source);
        director.Acknowledge();
        vessel.LaunchToTheDayBehind();
        director.Observe(vessel.Engine.Snapshot, CorridorWatch.Preset, false);
        FlyHome(vessel, director, CorridorWatch.Preset);

        director.Acknowledge();
        director.Acknowledge();
        director.Observe(vessel.Engine.Snapshot, CorridorWatch.Preset, false);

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
            vessel.LaunchToTheDayBehind();
            director.Observe(vessel.Engine.Snapshot, program, false);
            FlyHome(vessel, director, program);
            Assert.That(director.Current.Id, Is.EqualTo("debrief"));
            director.Acknowledge();
            Assert.That(director.Current.Id, Is.EqualTo("again"));
        }

        Round(CorridorWatch.Preset);
        Assert.That(director.LastDebrief!.Failures, Is.EqualTo(1));
        Assert.That(director.DebriefHintAvailable, Is.False, "one failure is not yet worth a hint");

        Round(CorridorWatch.Preset);
        Assert.That(director.LastDebrief!.Failures, Is.EqualTo(2));
        Assert.That(director.LastDebrief.Attempt, Is.EqualTo(2));
        Assert.That(director.DebriefHintAvailable, Is.True);

        Round(Recovering());
        Assert.That(director.LastDebrief!.Outcome.Kind, Is.EqualTo(OutcomeKind.Recorded));
        Assert.That(director.LastDebrief.Attempt, Is.EqualTo(3));
        Assert.That(director.LastDebrief.Failures, Is.EqualTo(2));
        Assert.That(director.DebriefHintAvailable, Is.False, "a recorded trip needs no fix");
    }

    [Test]
    public void ADebrief_WithNothingDelivered_LeavesTheLastOneAsItWas()
    {
        var director = new DemoDirector(new[] { Plate("a"), Debrief(), Plate("end") }, Source);
        director.Observe(Snapshot(), CorridorWatch.Preset, false);

        director.Acknowledge();

        Assert.That(director.Current.Id, Is.EqualTo("debrief"));
        Assert.That(director.LastDebrief, Is.Null);
        Assert.That(director.DebriefHintAvailable, Is.False);
    }

    /// <summary>A trip, its debrief and a plate that sends the demo back to the trip: the fix loop in small.</summary>
    private static DemoDirector LoopDirector() =>
        new(new[] { TheTrip(), Debrief(), Plate("again", _ => "trip") }, Source);

    /// <summary>One spotted trip flown, landed and judged, the director standing on the debrief beat.</summary>
    private static (Vessel Vessel, DemoDirector Director) AfterOneSpottedTrip(IReadOnlyList<Beat>? beats = null)
    {
        var vessel = new Vessel();
        var director = beats is null ? LoopDirector() : new DemoDirector(beats, Source);
        director.Acknowledge();
        vessel.LaunchToTheDayBehind();
        director.Observe(vessel.Engine.Snapshot, CorridorWatch.Preset, false);
        FlyHome(vessel, director, CorridorWatch.Preset);
        Assert.That(director.Current.Id, Is.EqualTo("debrief"));
        return (vessel, director);
    }

    [Test]
    public void AFreshDirector_IsOnVisitZero_AndEveryBeatEnteredCountsOne_ALoopIncluded()
    {
        var director = new DemoDirector(new[] { Plate("a"), Plate("b", _ => "a"), Plate("c") });
        Assert.That(director.Visit, Is.EqualTo(0));

        director.Observe(Snapshot(), CorridorWatch.Preset, false);
        director.Acknowledge();
        Assert.That(director.Current.Id, Is.EqualTo("b"));
        Assert.That(director.Visit, Is.EqualTo(1));

        director.Acknowledge();
        Assert.That(director.Current.Id, Is.EqualTo("a"), "b jumps back to a");
        Assert.That(director.Visit, Is.EqualTo(2));

        director.Acknowledge();
        Assert.That(director.Visit, Is.EqualTo(3));
    }

    [Test]
    public void Remember_ThenRestore_IntoAFreshDirector_GivesTheSameBeat_TheSameVisit_AndTheSameDebrief()
    {
        var (_, director) = AfterOneSpottedTrip();
        var memory = director.Remember();
        var fresh = LoopDirector();

        fresh.Restore(memory);

        Assert.That(fresh.Index, Is.EqualTo(director.Index));
        Assert.That(fresh.Visit, Is.EqualTo(director.Visit));
        Assert.That(fresh.Stage, Is.EqualTo(DirectorStage.Briefing));
        Assert.That(fresh.LastDebrief, Is.Not.Null);
        Assert.That(fresh.LastDebrief!.Outcome, Is.EqualTo(director.LastDebrief!.Outcome));
        Assert.That(fresh.LastDebrief.Mission, Is.EqualTo(director.LastDebrief.Mission));
        Assert.That(fresh.LastDebrief.Attempt, Is.EqualTo(director.LastDebrief.Attempt));
        Assert.That(fresh.LastDebrief.Failures, Is.EqualTo(director.LastDebrief.Failures));
        Assert.That(fresh.Remember().Debriefed, Is.EqualTo(memory.Debriefed));
    }

    [Test]
    public void ARestoredDirector_CountsTheNextTripAsTheFollowingAttempt()
    {
        var (vessel, director) = AfterOneSpottedTrip();
        var restored = LoopDirector();
        restored.Restore(director.Remember());
        restored.Observe(vessel.Engine.Snapshot, CorridorWatch.Preset, false);

        restored.Acknowledge();
        Assert.That(restored.Current.Id, Is.EqualTo("again"));
        restored.Acknowledge();
        Assert.That(restored.Current.Id, Is.EqualTo("trip"));
        restored.Acknowledge();
        vessel.LaunchToTheDayBehind();
        restored.Observe(vessel.Engine.Snapshot, CorridorWatch.Preset, false);
        FlyHome(vessel, restored, CorridorWatch.Preset);

        Assert.That(restored.Current.Id, Is.EqualTo("debrief"));
        Assert.That(restored.LastDebrief!.Attempt, Is.EqualTo(2));
        Assert.That(restored.LastDebrief.Failures, Is.EqualTo(2));
    }

    [Test]
    public void ARestoredBeat_OpensOnItsBriefing_WithNothingTicked_AndNoHint()
    {
        var director = Director();
        director.Acknowledge();
        director.Acknowledge();
        director.ShowHint();
        _first = true;
        director.Observe(Snapshot(), CorridorWatch.Preset, false);
        Assert.That(director.Stage, Is.EqualTo(DirectorStage.Tracking));
        var memory = director.Remember();

        director.Restore(memory);

        Assert.That(director.Index, Is.EqualTo(1));
        Assert.That(director.Stage, Is.EqualTo(DirectorStage.Briefing));
        Assert.That(director.Ticks, Is.EqualTo(new[] { false, false }));
        Assert.That(director.HintShown, Is.False);
    }

    [Test]
    public void Restore_RefusesAnIndexOutsideTheBeats()
    {
        var director = Director();
        director.Acknowledge();
        var memory = director.Remember();

        Assert.Throws<ArgumentException>(() => director.Restore(memory with { Index = 3, Visit = 9 }));
        Assert.Throws<ArgumentException>(() => director.Restore(memory with { Index = -1, Visit = 9 }));

        Assert.That(director.Index, Is.EqualTo(1));
        Assert.That(director.Visit, Is.EqualTo(1));
    }

    [Test]
    public void Restore_RefusesADebriefThatNamesNoCapturedTrip()
    {
        var (_, director) = AfterOneSpottedTrip();
        var memory = director.Remember();
        var index = director.Index;
        var visit = director.Visit;

        Assert.Throws<ArgumentException>(() => director.Restore(memory with { LastDebrief = 999, Index = 0, Visit = 9 }));
        Assert.Throws<ArgumentException>(() => director.Restore(memory with { Debriefed = new long[] { 999 }, Index = 0, Visit = 9 }));
        Assert.Throws<ArgumentException>(() => Director().Restore(memory with { Index = 0 }),
            "a director with no debrief source cannot judge a last debrief");

        Assert.That(director.Index, Is.EqualTo(index));
        Assert.That(director.Visit, Is.EqualTo(visit));
        Assert.That(director.LastDebrief, Is.Not.Null, "a refused restore leaves the debrief alone");
    }

    [Test]
    public void TwoBeatsWithOneId_AreRefusedAtConstruction()
    {
        var thrown = Assert.Throws<ArgumentException>(() => new DemoDirector(new[] { Plate("a"), Plate("b"), Plate("a") }));

        Assert.That(thrown!.Message, Does.Contain("'a'"));
    }

    /// <summary>The demo's shape: a trip, a debrief that sends a recording to the evidence and a failure to the fix.</summary>
    private static Beat[] DebriefFixEvidence() => new[]
    {
        TheTrip(),
        new Beat("debrief", BeatKind.Debrief, "", "debrief", new[] { "debrief" }, Array.Empty<Objective>(), null, Array.Empty<string>(),
            d => d.LastDebrief!.Outcome.Kind == OutcomeKind.Recorded ? "lead" : "fix"),
        Plate("fix", _ => "trip"),
        Plate("lead"),
    };

    private static DirectorMemory MemoryAfterOneTripFlownWith(MissionProgram program)
    {
        var vessel = new Vessel();
        var director = new DemoDirector(DebriefFixEvidence(), Source);
        director.Acknowledge();
        vessel.LaunchToTheDayBehind();
        director.Observe(vessel.Engine.Snapshot, program, false);
        FlyHome(vessel, director, program);
        Assert.That(director.Current.Id, Is.EqualTo("debrief"));
        return director.Remember();
    }

    [Test]
    public void ARestoredDebrief_AfterARecording_GoesToTheLead_OnceObserved()
    {
        var memory = MemoryAfterOneTripFlownWith(Recovering());
        var restored = new DemoDirector(DebriefFixEvidence(), Source);
        restored.Restore(memory);
        Assert.That(restored.LastDebrief!.Outcome.Kind, Is.EqualTo(OutcomeKind.Recorded));

        restored.Observe(Snapshot(), Recovering(), false);
        restored.Acknowledge();

        Assert.That(restored.Current.Id, Is.EqualTo("lead"));
    }

    [Test]
    public void ARestoredDebrief_AfterASpotting_GoesToTheFix_OnceObserved()
    {
        var memory = MemoryAfterOneTripFlownWith(CorridorWatch.Preset);
        var restored = new DemoDirector(DebriefFixEvidence(), Source);
        restored.Restore(memory);
        Assert.That(restored.LastDebrief!.Outcome.Kind, Is.EqualTo(OutcomeKind.Spotted));

        restored.Observe(Snapshot(), CorridorWatch.Preset, false);
        restored.Acknowledge();

        Assert.That(restored.Current.Id, Is.EqualTo("fix"));
    }

    [Test]
    public void ARestoredBeatThatChoosesItsSuccessor_RefusesToMoveOnBeforeAnyObservation()
    {
        var memory = MemoryAfterOneTripFlownWith(Recovering());
        var restored = new DemoDirector(DebriefFixEvidence(), Source);
        restored.Restore(memory);
        var visit = restored.Visit;

        var thrown = Assert.Throws<InvalidOperationException>(() => restored.Acknowledge());

        Assert.That(thrown!.Message, Does.Contain("Observe"));
        Assert.That(restored.Index, Is.EqualTo(memory.Index));
        Assert.That(restored.Visit, Is.EqualTo(visit));
        Assert.That(restored.Stage, Is.EqualTo(DirectorStage.Briefing));
    }

    // Suggested objectives, and the lead submitted to Mara.

    private static Beat Tracked(string id, params Objective[] objectives) =>
        new(id, BeatKind.Directive, "K", id, new[] { id }, objectives, null, Array.Empty<string>());

    private static Beat SubmitsTheLead(string id = "lead") =>
        new(id, BeatKind.Plate, "", id, new[] { id }, Array.Empty<Objective>(), null, Array.Empty<string>(),
            CloseText: "SUBMIT TO MARA", SubmitsLead: true);

    private static WorldSnapshot At(long tick) => Snapshot() with { Tick = tick };

    [Test]
    public void ASuggestedObjective_NeverHoldsTheBeat()
    {
        var director = new DemoDirector(new[]
        {
            Tracked("wait", new Objective("required", _ => true), new Objective("suggested", _ => false, Suggested: true)),
            Plate("after"),
        });
        director.Acknowledge();

        Assert.That(director.Observe(Snapshot(), CorridorWatch.Preset, false), Is.True);
        Assert.That(director.Current.Id, Is.EqualTo("after"));
    }

    [Test]
    public void ASuggestedObjective_StillTicks()
    {
        var director = new DemoDirector(new[]
        {
            Tracked("wait", new Objective("required", _ => false), new Objective("suggested", _ => true, Suggested: true)),
            Plate("after"),
        });
        director.Acknowledge();

        Assert.That(director.Observe(Snapshot(), CorridorWatch.Preset, false), Is.False);
        Assert.That(director.Ticks, Is.EqualTo(new[] { false, true }));
    }

    [Test]
    public void AcknowledgingABeatThatSubmitsTheLead_RemembersTheTick()
    {
        var director = new DemoDirector(new[] { SubmitsTheLead(), Plate("after") });
        director.Observe(At(400), CorridorWatch.Preset, false);
        director.Acknowledge();

        Assert.That(director.LeadSubmittedAt, Is.EqualTo(400));
        Assert.That(director.Remember().LeadSubmittedAt, Is.EqualTo(400));
    }

    [Test]
    public void AcknowledgingAnyOtherPlate_SubmitsNoLead()
    {
        var director = new DemoDirector(new[] { Plate("plate"), Plate("after") });
        director.Observe(At(400), CorridorWatch.Preset, false);
        director.Acknowledge();

        Assert.That(director.LeadSubmittedAt, Is.Null);
    }

    [Test]
    public void Restore_KeepsTheTickTheLeadWasSubmitted()
    {
        long? seen = null;
        var beats = new[] { SubmitsTheLead(), Tracked("wait", new Objective("reply", d => { seen = d.LeadSubmittedAt; return false; })) };
        var director = new DemoDirector(beats);
        director.Restore(new DirectorMemory(3, 1, Array.Empty<CapturedTrip>(), Array.Empty<long>(), 0, 0, null, 400));
        director.Acknowledge();
        director.Observe(At(500), CorridorWatch.Preset, false);

        Assert.That(director.LeadSubmittedAt, Is.EqualTo(400));
        Assert.That(seen, Is.EqualTo(400));
    }

    [Test]
    public void TheReplyIsPending_OnlyWhileTrackingAfterTheLead_WithARequiredObjectiveOpen()
    {
        var director = new DemoDirector(new[] { SubmitsTheLead(), Tracked("wait", new Objective("reply", d => d.Snapshot.Tick >= 600)) });
        director.Observe(At(400), CorridorWatch.Preset, false);
        Assert.That(director.ReplyPending, Is.False, "before the lead");

        director.Acknowledge();
        Assert.That(director.ReplyPending, Is.False, "the wait's briefing is up");

        director.Acknowledge();
        director.Observe(At(450), CorridorWatch.Preset, false);
        Assert.That(director.ReplyPending, Is.True);

        director.Observe(At(600), CorridorWatch.Preset, false);
        Assert.That(director.ReplyPending, Is.False, "the reply has come");
    }
}
