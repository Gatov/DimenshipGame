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

    private static Objective Hinted(string? hint, bool suggested = false) => new("step", _ => false, suggested, hint);

    private static Beat BeatOf(params Objective[] steps) => Tracked("b", steps);

    /// <summary>The button goes where the step now open is done, and is gone while the player can only wait.</summary>
    [Test]
    public void TheScreen_IsTheFirstOpenRequiredSteps_AndNoneWhileItIsWaitedFor()
    {
        var (pad, robotics, programs) = (new StepScreen(StepScreenKind.LaunchPad), new StepScreen(StepScreenKind.Robotics), new StepScreen(StepScreenKind.Programs));
        var beat = BeatOf(
            new Objective("a tool", _ => false, Suggested: true, Screen: programs),
            new Objective("a bot", _ => false, Screen: robotics),
            new Objective("home", _ => false),
            new Objective("unload", _ => false, Screen: pad));

        Assert.That(beat.ScreenFor(new[] { false, false, false, false }), Is.EqualTo(robotics), "a suggestion does not hide the work");
        Assert.That(beat.ScreenFor(new[] { false, true, false, false }), Is.Null, "nor does a later step stand in for the wait");
        Assert.That(beat.ScreenFor(new[] { false, true, true, false }), Is.EqualTo(pad));
        Assert.That(beat.ScreenFor(new[] { false, true, true, true }), Is.Null);
    }

    /// <summary>
    /// A suggested step never hides the hint of the step that must be done (demo shows why spec, Decision 2): a player
    /// offered a tool still reads how to do the work the beat waits for.
    /// </summary>
    [Test]
    public void ASuggestedStepBeforeARequiredOne_ShowsBothHints()
    {
        var beat = BeatOf(Hinted("why", suggested: true), Hinted("own"), Hinted("leaves"), Hinted("try", suggested: true), Hinted("fly"));

        Assert.That(beat.HintedObjectives(new[] { false, false, false, false, false }), Is.EqualTo(new[] { 0, 1 }));
        Assert.That(beat.HintedObjectives(new[] { true, false, false, false, false }), Is.EqualTo(new[] { 1 }), "the tool was used");
        Assert.That(beat.HintedObjectives(new[] { true, true, true, false, false }), Is.EqualTo(new[] { 3, 4 }));
        Assert.That(beat.HintedObjectives(new[] { true, true, true, true, false }), Is.EqualTo(new[] { 4 }));

        var two = BeatOf(Hinted("a", suggested: true), Hinted("b", suggested: true), Hinted("c"));
        Assert.That(two.HintedObjectives(new[] { false, false, false }), Is.EqualTo(new[] { 0, 1, 2 }), "every open suggested step before it, in the checklist's order");
        Assert.That(BeatOf(Hinted(null, suggested: true), Hinted("b")).HintedObjectives(new[] { false, false }), Is.EqualTo(new[] { 1 }),
            "a suggested step with no hint shows none");
    }

    /// <summary>The player went on without the tool. Its hint under a line they have passed would send them back.</summary>
    [Test]
    public void ASuggestedStepLeftOpenBehindATickedStep_ShowsNoHint()
    {
        var beat = BeatOf(Hinted("why", suggested: true), Hinted("own"), Hinted("leaves"), Hinted("try", suggested: true), Hinted("fly"));

        Assert.That(beat.HintedObjectives(new[] { false, true, false, false, false }), Is.EqualTo(new[] { 2 }));
        Assert.That(beat.HintedObjectives(new[] { false, true, true, false, false }), Is.EqualTo(new[] { 3, 4 }));
        Assert.That(beat.HintedObjectives(new[] { false, true, true, false, true }), Is.Empty, "both tools skipped and the work done");

        var behindASuggestion = BeatOf(Hinted("a", suggested: true), Hinted("b", suggested: true), Hinted("c"));
        Assert.That(behindASuggestion.HintedObjectives(new[] { false, true, false }), Is.EqualTo(new[] { 2 }), "a ticked suggestion is a step passed too");
    }

    /// <summary>A hint for a step further on would send the player past the one they are on.</summary>
    [Test]
    public void ARequiredStepWithNoHint_ShowsNone_AndNoLaterHintStandsIn()
    {
        Assert.That(BeatOf(Hinted(null), Hinted("two")).HintedObjectives(new[] { false, false }), Is.Empty, "the open step has no hint");
        Assert.That(BeatOf(Hinted(null), Hinted("try", suggested: true), Hinted("fly")).HintedObjectives(new[] { false, false, false }), Is.Empty,
            "nor does a suggestion after it");
        Assert.That(BeatOf(Hinted("why", suggested: true), Hinted(null), Hinted("two")).HintedObjectives(new[] { false, false, false }),
            Is.EqualTo(new[] { 0 }), "a suggestion before it keeps its own");
    }

    /// <summary>
    /// With no suggested step the rule is the one it was: one hint, under the first open step, if it has one. Asked of
    /// every shipped beat that has none, at every reading of its checklist.
    /// </summary>
    [Test]
    public void ABeatWithNoSuggestedStep_HintsItsFirstOpenStep()
    {
        var both = BeatOf(Hinted("one"), Hinted("two"));
        Assert.That(both.HintedObjectives(new[] { false, false }), Is.EqualTo(new[] { 0 }));
        Assert.That(both.HintedObjectives(new[] { true, false }), Is.EqualTo(new[] { 1 }));
        Assert.That(both.HintedObjectives(new[] { false, true }), Is.EqualTo(new[] { 0 }));
        Assert.That(BeatOf().HintedObjectives(Array.Empty<bool>()), Is.Empty);

        var plain = PublisherDemo.Beats.Where(b => !b.Objectives.Any(o => o.Suggested)).ToList();
        Assert.That(plain, Is.Not.Empty);
        foreach (var beat in plain)
        {
            for (var reading = 0; reading < 1 << beat.Objectives.Count; reading++)
            {
                var ticks = beat.Objectives.Select((_, i) => (reading & (1 << i)) != 0).ToArray();
                var open = Array.IndexOf(ticks, false);
                var expected = open >= 0 && beat.Objectives[open].Hint is not null ? new[] { open } : Array.Empty<int>();

                Assert.That(beat.HintedObjectives(ticks), Is.EqualTo(expected), $"{beat.Id}, reading {reading}");
            }
        }
    }

    [Test]
    public void WithEveryRequiredStepTicked_NoHintStands()
    {
        var beat = BeatOf(Hinted("why", suggested: true), Hinted("own"), Hinted("try", suggested: true));

        Assert.That(beat.HintedObjectives(new[] { false, true, false }), Is.Empty);
        Assert.That(beat.HintedObjectives(new[] { true, true, true }), Is.Empty);
        Assert.That(BeatOf(Hinted("only", suggested: true)).HintedObjectives(new[] { false }), Is.Empty, "nothing must be done, so nothing is hinted");
    }

    /// <summary>
    /// The demo's wait opens the scan and the fight with one press. A second recording is a refusal, which the shell would log and the playthrough
    /// would fail on, so a flag the world already holds is left out and the other still goes in.
    /// </summary>
    [Test]
    public void TwoFlagsOnOneBeat_AreRecordedInOrder_AndNeverTwice()
    {
        var beat = Tracked("work") with { RecordsFlags = new[] { "recon", "ship_wreck" } };
        var world = Snapshot();

        Assert.That(beat.FlagsToRecord(world), Is.EqualTo(new[] { "recon", "ship_wreck" }));
        Assert.That(beat.FlagsToRecord(world with { StoryFlags = new[] { "recon" } }), Is.EqualTo(new[] { "ship_wreck" }));
        Assert.That(beat.FlagsToRecord(world with { StoryFlags = new[] { "ship_wreck", "recon" } }), Is.Empty);
        Assert.That(Tracked("work").FlagsToRecord(world), Is.Empty, "a beat records none unless it says so");
    }

    /// <summary>What the player did decides which briefing is true, and only one of them is read.</summary>
    [Test]
    public void ABodyIsChosenByTheWorld_AndTheFirstThatHoldsWins()
    {
        var beat = Tracked("work") with
        {
            Body = new[] { "as written" },
            OtherBodies = new[] { new BodyWhen(_ => _first, new[] { "first" }), new BodyWhen(_ => _second, new[] { "second" }) },
        };

        Assert.That(beat.BodyOn(Snapshot()), Is.EqualTo(new[] { "as written" }));
        _second = true;
        Assert.That(beat.BodyOn(Snapshot()), Is.EqualTo(new[] { "second" }));
        _first = true;
        Assert.That(beat.BodyOn(Snapshot()), Is.EqualTo(new[] { "first" }));
    }

    private static DemoDirector OnAFact(Func<DemoState, bool> fact) => new(new[]
    {
        Tracked("work", new Objective("the shell's", fact, Suggested: true), new Objective("the world's", _ => false)),
    });

    /// <summary>
    /// What only the shell can say reaches an objective with the snapshot (demo shows why spec, Decision 3), and a tick
    /// it made is kept when the fact is no longer handed, as every tick is.
    /// </summary>
    [Test]
    public void AnObjectiveOnAShellFact_TicksWhenTheFactIsHanded_AndStaysTicked()
    {
        foreach (var (fact, facts) in new (Func<DemoState, bool>, ShellFacts)[]
        {
            (d => d.Facts.AskedWhy, new ShellFacts(AskedWhy: true)),
            (d => d.Facts.TriedLesson, new ShellFacts(TriedLesson: true)),
            (d => d.Facts.AskedFightWhy, new ShellFacts(AskedFightWhy: true)),
            (d => d.Facts.TriedFight, new ShellFacts(TriedFight: true)),
            (d => d.CameraFitted, new ShellFacts(CameraFitted: true)),
            (d => d.Facts.HoverEngineFitted, new ShellFacts(HoverEngineFitted: true)),
            (d => d.Facts.CamouflageFitted, new ShellFacts(CamouflageFitted: true)),
        })
        {
            var director = OnAFact(fact);
            director.Acknowledge();

            director.Observe(Snapshot());
            Assert.That(director.Ticks[0], Is.False, "default is nothing done");
            director.Observe(Snapshot(), new ShellFacts(
                !facts.CameraFitted, !facts.HoverEngineFitted, !facts.CamouflageFitted, !facts.AskedWhy, !facts.TriedLesson, !facts.AskedFightWhy, !facts.TriedFight));
            Assert.That(director.Ticks[0], Is.False, "the other facts are not this one");

            director.Observe(Snapshot(), facts);
            Assert.That(director.Ticks[0], Is.True);

            director.Observe(Snapshot());
            Assert.That(director.Ticks[0], Is.True, "a tick latches");
        }
    }

    [Test]
    public void WouldTick_ReadsTheFacts_AndLatchesNothing()
    {
        var director = OnAFact(d => d.Facts.TriedLesson);
        director.Acknowledge();
        var tried = new ShellFacts(TriedLesson: true);

        Assert.That(director.WouldTick(Snapshot()), Is.False);
        Assert.That(director.WouldTick(Snapshot(), new ShellFacts(AskedWhy: true)), Is.False);
        Assert.That(director.WouldTick(Snapshot(), tried), Is.True);
        Assert.That(director.Ticks[0], Is.False, "asking latched nothing");

        director.Observe(Snapshot(), tried);
        Assert.That(director.WouldTick(Snapshot(), tried), Is.False, "it is ticked, so nothing would tick");
    }
}
