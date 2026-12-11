using Dimenship.Core.Simulation;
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

        var advanced = director.Observe(snapshot);

        Assert.That(advanced, Is.False);
        Assert.That(director.Index, Is.EqualTo(1));
        Assert.That(director.Stage, Is.EqualTo(DirectorStage.Briefing));
        Assert.That(director.Ticks, Is.EqualTo(new[] { true, true }), "a briefing still latches what the world did");

        director.Acknowledge();
        Assert.That(director.Stage, Is.EqualTo(DirectorStage.Tracking));
        Assert.That(director.Index, Is.EqualTo(1), "acknowledging must not skip a beat that is already done");

        Assert.That(director.Observe(snapshot), Is.True);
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
        director.Observe(snapshot);
        _first = false;
        var advanced = director.Observe(snapshot);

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
        Assert.That(director.Observe(snapshot), Is.False);
        _second = true;
        var advanced = director.Observe(snapshot);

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
        director.Observe(snapshot);
        director.Acknowledge();

        Assert.That(director.Stage, Is.EqualTo(DirectorStage.Finished));
        Assert.That(director.Current.Id, Is.EqualTo("close"));
        Assert.That(director.Index, Is.EqualTo(2));

        director.Acknowledge();
        director.ShowHint();
        var advanced = director.Observe(snapshot);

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
}
