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

    // Beats with no objectives, and putting a director back.

    private static Beat Plate(string id) =>
        new(id, BeatKind.Plate, "", id, new[] { id }, Array.Empty<Objective>(), null, Array.Empty<string>());

    [Test]
    public void ARestoredBeat_OpensOnItsBriefing_WithNothingTicked_AndNoHint()
    {
        var director = Director();
        director.Acknowledge();
        director.Acknowledge();
        director.ShowHint();
        _first = true;
        director.Observe(Snapshot());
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

        Assert.Throws<ArgumentException>(() => director.Restore(memory with { Index = 3 }));
        Assert.Throws<ArgumentException>(() => director.Restore(memory with { Index = -1 }));

        Assert.That(director.Index, Is.EqualTo(1));
    }

    [Test]
    public void TwoBeatsWithOneId_AreRefusedAtConstruction()
    {
        var thrown = Assert.Throws<ArgumentException>(() => new DemoDirector(new[] { Plate("a"), Plate("b"), Plate("a") }));

        Assert.That(thrown!.Message, Does.Contain("'a'"));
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

        Assert.That(director.Observe(Snapshot()), Is.True);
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

        Assert.That(director.Observe(Snapshot()), Is.False);
        Assert.That(director.Ticks, Is.EqualTo(new[] { false, true }));
    }

    [Test]
    public void AcknowledgingABeatThatSubmitsTheLead_RemembersTheTick()
    {
        var director = new DemoDirector(new[] { SubmitsTheLead(), Plate("after") });
        director.Observe(At(400));
        director.Acknowledge();

        Assert.That(director.LeadSubmittedAt, Is.EqualTo(400));
        Assert.That(director.Remember().LeadSubmittedAt, Is.EqualTo(400));
    }

    [Test]
    public void AcknowledgingAnyOtherPlate_SubmitsNoLead()
    {
        var director = new DemoDirector(new[] { Plate("plate"), Plate("after") });
        director.Observe(At(400));
        director.Acknowledge();

        Assert.That(director.LeadSubmittedAt, Is.Null);
    }

    [Test]
    public void Restore_KeepsTheTickTheLeadWasSubmitted()
    {
        long? seen = null;
        var beats = new[] { SubmitsTheLead(), Tracked("wait", new Objective("reply", d => { seen = d.LeadSubmittedAt; return false; })) };
        var director = new DemoDirector(beats);
        director.Restore(new DirectorMemory(1, 400));
        director.Acknowledge();
        director.Observe(At(500));

        Assert.That(director.LeadSubmittedAt, Is.EqualTo(400));
        Assert.That(seen, Is.EqualTo(400));
    }

    [Test]
    public void TheReplyIsPending_OnlyWhileTrackingAfterTheLead_WithTheAwaitedObjectiveOpen()
    {
        var director = new DemoDirector(new[]
        {
            SubmitsTheLead(), Tracked("wait", new Objective("reply", d => d.Snapshot.Tick >= 600, Awaited: true), new Objective("the player's", _ => false)),
        });
        director.Observe(At(400));
        Assert.That(director.ReplyPending, Is.False, "before the lead");

        director.Acknowledge();
        Assert.That(director.ReplyPending, Is.False, "the wait's briefing is up");

        director.Acknowledge();
        director.Observe(At(450));
        Assert.That(director.ReplyPending, Is.True);

        director.Observe(At(600));
        Assert.That(director.ReplyPending, Is.False, "the reply has come, and the player's own step is nothing to run to");
    }

    /// <summary>A hint for a step further on would send the player past the one they are on.</summary>
    [Test]
    public void OnlyTheFirstOpenStepsHint_IsShown()
    {
        Objective Step(string? hint) => new("step", _ => false, Hint: hint);
        Beat Of(params Objective[] steps) =>
            new("b", BeatKind.Directive, "K", "T", new[] { "a" }, steps, null, Array.Empty<string>());

        var both = Of(Step("one"), Step("two"));
        Assert.That(both.HintedObjective(new[] { false, false }), Is.EqualTo(0));
        Assert.That(both.HintedObjective(new[] { true, false }), Is.EqualTo(1));
        Assert.That(both.HintedObjective(new[] { false, true }), Is.EqualTo(0));
        Assert.That(both.HintedObjective(new[] { true, true }), Is.Null);
        Assert.That(Of(Step(null), Step("two")).HintedObjective(new[] { false, false }), Is.Null, "the open step has no hint");
        Assert.That(Of().HintedObjective(Array.Empty<bool>()), Is.Null);
    }
}
