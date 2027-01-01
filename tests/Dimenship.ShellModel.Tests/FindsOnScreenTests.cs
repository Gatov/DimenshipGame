using Dimenship.Core.Content;
using Dimenship.Core.Programs;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.Core.Trips;
using Dimenship.ShellModel.Missions;
using Dimenship.ShellModel.Programs;
using NUnit.Framework;

namespace Dimenship.ShellModel.Tests;

/// <summary>
/// What a fight teaches, as the player meets it (fighter programs spec, Decisions 9, 20 and 22): the blocks offered before and after a find, an <c>if any</c>'s lines in the
/// editor, a target let go in a replay, and the report that says what was found.
/// </summary>
public class FindsOnScreenTests
{
    private static readonly ContentCatalog Catalog = Vessel.Catalog;
    private static readonly ProgramFor Fighters = ProgramFor.OfPurpose(Fights.Fighting);
    private static readonly TargetKindId Enemy = new("enemy");
    private static readonly TargetKind EnemyKind = Catalog.TargetKind(Enemy)!;
    private static readonly FindId Circle = ProgramFinds.Of(new TacticId("circle"));

    /// <summary>A campaign's vessel that has found these, and of the player's programs keeps those.</summary>
    private static WorldSnapshot Campaign(IReadOnlyList<FindId> finds, params FacilityProgram[] written)
    {
        var snapshot = new Vessel().Engine.Snapshot;
        return snapshot with { StoryLocks = true, Finds = finds, Programs = snapshot.Programs.Where(p => !p.Id.IsWritten).Concat(written).ToList() };
    }

    private static string[] Offered(WorldSnapshot snapshot) =>
        ProgramBlocks.For(Fighters, snapshot, Catalog).Select(b => $"{b.Keyword} {b.Words}{(b.New.Length > 0 ? $" <{b.New}>" : "")}").ToArray();

    private static string[] Listed(WorldSnapshot snapshot, RuleStep step, int slot, TargetKind? within = null) =>
        ProgramBlocks.Slots(step, Fighters, snapshot, Catalog, within)[slot].Options.Select(o => o.Label).ToArray();

    [Test]
    public void WhatWasNotFound_IsOfferedNowhere()
    {
        var snapshot = Campaign(Array.Empty<FindId>());

        Assert.That(Offered(snapshot), Is.EqualTo(new[]
        {
            "IF this has no target", "IF this carries cargo", "IF this is at the craft", "IF cargo is [n] % full", "IF armour is [n] %", "IF this cannot fire",
            "TARGET = [kind]", "WHERE [property] [cmp] [n]", "SORT BY [property] [low|high] first", "TACTICS = [tactic]", "RETURN to craft", "EXIT ",
        }));
        Assert.That(Listed(snapshot, new SetTactics(new TacticId("head_on")), 0), Is.EqualTo(new[] { "head on", "retreat" }));
        Assert.That(Listed(snapshot, new WhereNumber("distance", Comparison.LessThan, 0), 0, EnemyKind), Is.EqualTo(new[] { "distance", "locks", "strength" }));
    }

    [Test]
    public void WhatWasFound_IsOffered_AndMarkedNew()
    {
        var snapshot = Campaign(ProgramFinds.All(Catalog));

        Assert.That(Offered(snapshot).Where(b => b.Contains('<')), Is.EqualTo(new[]
        {
            "IF any [kind] <NEW>", "IF target distance is [n] m <NEW>", "WHERE [property] [cmp] [n] <NEW: AIMS>", "DROP target <NEW>",
            "TACTICS = [tactic] <NEW: CIRCLE, BREAK DISTANCE, AT % OF BEST RANGE>",
        }));
        Assert.That(Listed(snapshot, new SetTactics(new TacticId("head_on")), 0), Is.EqualTo(new[] { "head on", "circle", "break distance", "retreat" }));
        Assert.That(Listed(snapshot, new WhereNumber("distance", Comparison.LessThan, 0), 0, EnemyKind), Does.Contain("aims"));
        Assert.That(ProgramBlocks.For(ProgramFor.OfPurpose(Runs.Mining), snapshot, Catalog).Select(b => b.New), Is.All.Empty, "a miner has no use for any of it");
    }

    /// <summary>
    /// No list before it is found, or the player would be shown a word to look for. A step that says a number already keeps its controls whatever was found, as any
    /// word a program names does.
    /// </summary>
    [Test]
    public void TheNumberOnATactic_IsOfferedOnceItIsFound()
    {
        IEnumerable<SlotUse> Controls(WorldSnapshot snapshot, int? percent = null) =>
            ProgramBlocks.Slots(new SetTactics(new TacticId("head_on"), percent), Fighters, snapshot, Catalog).Select(s => s.Use);

        Assert.That(Controls(Campaign(new[] { Circle })), Is.EqualTo(new[] { SlotUse.Tactic }));
        Assert.That(Controls(Campaign(new[] { Circle }), 70), Is.EqualTo(new[] { SlotUse.Tactic, SlotUse.Range, SlotUse.Percent }));
        Assert.That(Controls(Campaign(new[] { ProgramFinds.TacticRange })), Is.EqualTo(new[] { SlotUse.Tactic, SlotUse.Range }));
        Assert.That(Offered(Campaign(new[] { ProgramFinds.TacticRange })), Does.Contain("TACTICS = [tactic] <NEW: AT % OF BEST RANGE>"));
    }

    /// <summary>A shipped preset that says it is no try of the player's own, and Sandbox, where nothing was ever found, marks nothing.</summary>
    [Test]
    public void AFind_IsNewUntilAProgramOfThePlayersSaysIt()
    {
        var own = Fights.Fighter with { Id = new ProgramId("user:1"), Rules = new[] { new ProgramRule("Fly", new RuleStep[] { new SetTactics(new TacticId("circle")) }) } };

        Assert.That(Offered(Campaign(new[] { Circle })), Does.Contain("TACTICS = [tactic] <NEW: CIRCLE>"));
        Assert.That(Offered(Campaign(new[] { Circle }, own)), Does.Contain("TACTICS = [tactic]"));
        Assert.That(Offered(new Vessel().Engine.Snapshot).Where(b => b.Contains('<')), Is.Empty);
    }

    /// <summary>Each block as it is dropped runs, and its controls read as its line of the program does.</summary>
    [Test]
    public void TheThreeWords_CanBeDropped_AndTheirControlsReadAsTheirLines()
    {
        var snapshot = new Vessel().Engine.Snapshot;
        RuleStep Block(string words) => ProgramBlocks.For(Fighters, snapshot, Catalog).Single(b => b.Words == words).Step;
        var (any, far) = (Block("any [kind]"), Block("target distance is [n] m"));

        var kind = ProgramBlocks.Slots(any, Fighters, snapshot, Catalog).Single();
        Assert.That((kind.Use, kind.Lead, kind.Value, string.Join(",", kind.Options.Select(o => o.Label))), Is.EqualTo((SlotUse.Kind, "any", "enemy", "enemy,scrap")));
        var slots = ProgramBlocks.Slots(far, Fighters, snapshot, Catalog);
        Assert.That((slots[0].Lead, slots[0].Value, slots[1].Number, slots[1].Unit), Is.EqualTo(("target distance is", nameof(Comparison.GreaterThan), 90L, "m")));
        Assert.That(
            ((Branch)ProgramBlocks.With(far, 1, null, 120, Fighters, snapshot, Catalog)).If, Is.EqualTo(new TargetDistanceIs(Comparison.GreaterThan, 120_000)));
        Assert.That(ProgramBlocks.Slots(new DropTarget(), Fighters, snapshot, Catalog), Is.Empty);

        var editor = ProgramEditor.For(Fights.Fighter);
        Assert.That((editor.Insert("rules[0].body", 0, any), editor.Insert("rules[0].body[0].then", 0, far), editor.Insert("rules[0].body[0].then[0].then", 0, new DropTarget())),
            Is.EqualTo((true, true, true)));
        Assert.That(editor.Faults(Catalog), Is.Empty);
    }

    // An if any's lines in the editor.

    private const string AnyAt = "rules[0].body[0]";
    private const string Lines = AnyAt + ".stages";
    private static readonly WhereTag AimsHere = new("aims", Comparison.Equal, "this");
    private static readonly WhereNumber Near = new("distance", Comparison.LessThan, 60_000);
    private static readonly SortBy Nearest = new("distance", SortOrder.Low);

    private static ProgramEditor Asking(params TargetStage[] where) => ProgramEditor.For(Fights.Fighter with
    {
        Rules = new[]
        {
            new ProgramRule("Turn", new RuleStep[] { new Branch(new AnyMatches(Enemy, where), new RuleStep[] { new SetTactics(new TacticId("break_distance")) }, null) }),
            new ProgramRule("Fight", new RuleStep[] { new SetTarget(Enemy, new TargetStage[] { new WhereNumber("locks", Comparison.LessThan, 1), Nearest }) }),
        },
    });

    private static IReadOnlyList<TargetStage> LinesOf(ProgramEditor editor) => ((AnyMatches)((Branch)ProgramPath.Step(editor.Rules, AnyAt)!).If).Where;

    [Test]
    public void AWhere_IsDroppedMovedAndTakenOut_UnderAnIfAny()
    {
        var editor = Asking(Near);

        Assert.That(editor.Insert(Lines, 1, AimsHere), Is.True);
        Assert.That(editor.Move($"{Lines}[1]", Lines, 0), Is.True);
        Assert.That(LinesOf(editor), Is.EqualTo(new TargetStage[] { AimsHere, Near }));
        Assert.That(editor.Move("rules[1].body[0].stages[0]", Lines, 2), Is.True, "from a target's lines to an if any's");
        Assert.That(LinesOf(editor), Has.Count.EqualTo(3));
        Assert.That(ProgramBlocks.Within(editor.Rules, $"{Lines}[0]", Catalog)?.Id, Is.EqualTo(Enemy));
        editor.Remove($"{Lines}[0]");
        editor.Remove($"{Lines}[1]");
        Assert.That(LinesOf(editor), Is.EqualTo(new TargetStage[] { Near }));
        Assert.That(editor.Faults(Catalog), Is.Empty);
        while (editor.Undo())
        {
        }

        Assert.That(LinesOf(editor), Is.EqualTo(new TargetStage[] { Near }));
        Assert.That(editor.Changed, Is.False);
    }

    /// <summary>A sort has nothing to order where the question is whether there is one, and what stands in a rule is no line of it.</summary>
    [Test]
    public void NoSort_AndNoAction_StandsUnderAnIfAny()
    {
        var editor = Asking(Near);

        Assert.That(editor.CanInsert(Lines, 1, Nearest), Is.False);
        Assert.That(editor.CanMove("rules[1].body[0].stages[1]", Lines, 1), Is.False);
        Assert.That(editor.CanInsert(Lines, 0, new DropTarget()), Is.False);
        Assert.That(editor.CanInsert(AnyAt + ".then", 0, Near), Is.False);
        Assert.Throws<ArgumentException>(() => editor.Replace($"{Lines}[0]", Nearest));
        Assert.That(editor.CanMove("rules[1].body[0].stages[1]", "rules[1].body[0].stages", 1), Is.True, "a target's own stays");
    }

    [Test]
    public void AnotherKind_KeepsTheLinesItCanAnswer_AndUndoPutsTheRestBack()
    {
        var editor = Asking(AimsHere, Near);

        editor.SetKind(AnyAt, new TargetKindId("scrap"), Catalog);
        Assert.That(LinesOf(editor), Is.EqualTo(new TargetStage[] { Near }), "scrap aims at nobody");
        Assert.That(editor.Changed, Is.True);
        Assert.That(editor.Faults(Catalog), Is.Empty);

        editor.Undo();
        Assert.That(LinesOf(editor), Is.EqualTo(new TargetStage[] { AimsHere, Near }));
        Assert.That(editor.Changed, Is.False);
    }

    [Test]
    public void AnIfAny_CanBeAnElseIf_AndKeepsItsLinesWhenItsPlaceChanges()
    {
        var editor = Asking(Near);
        editor.AddElseIf(AnyAt);
        editor.SetCondition(AnyAt + ".else[0]", new AnyMatches(new TargetKindId("scrap"), Array.Empty<TargetStage>()));
        Assert.That(editor.Insert(AnyAt + ".else[0].stages", 0, Near), Is.True);

        Assert.That(editor.MoveChoiceUp(AnyAt + ".else[0]"), Is.True);

        var upper = (Branch)ProgramPath.Step(editor.Rules, AnyAt)!;
        Assert.That(((AnyMatches)upper.If).Kind.Value, Is.EqualTo("scrap"));
        Assert.That(((AnyMatches)upper.If).Where, Is.EqualTo(new TargetStage[] { Near }));
        Assert.That(((AnyMatches)upper.ElseIf!.If).Kind, Is.EqualTo(Enemy));
    }

    // A target let go, in the replay.

    private static readonly FacilityProgram LetsGo = Fights.ToTheEnd with
    {
        Rules = Fights.ToTheEnd.Rules.Prepend(new ProgramRule("Let go", new RuleStep[]
        {
            new Branch(new AnyMatches(Enemy, new TargetStage[] { AimsHere }), new RuleStep[]
            {
                new Branch(new TargetDistanceIs(Comparison.GreaterThan, 45_000), new RuleStep[] { new DropTarget() }, null),
            }, null),
        })).ToArray(),
    };

    /// <summary>At every tick of a dozen fights: the drone let go, by its number and the rule, as the kernel's trace has it, for as long as the pick that followed stands.</summary>
    [Test]
    public void ATargetLetGo_IsNamedWithItsRule_WhileThePickThatFollowedStands()
    {
        var crew = Fights.Crew(LetsGo);
        var (told, kept) = (0, 0);
        for (ulong seed = 1; seed <= 12; seed++)
        {
            var run = Fights.Fly(seed, crew);
            var (lanes, reasons) = (Fights.Lanes(run), Fights.Reasons(run, crew, seed));
            var trace = FieldTrace.Of(Fights.Site, Runs.Dock, crew, Catalog, seed);
            for (var tick = 0; tick < run.WorkTicks; tick++)
            {
                var entry = trace.At(0, tick);
                var pick = entry.Cause == TraceCause.Kept ? trace.At(0, entry.PickedAt!.Value) : entry;
                var said = reasons.Sentence(0, lanes.WorkStart + tick);
                Assert.That(said, pick.Dropped is { } dropped ? Does.EndWith($" · DROPPED DRONE {dropped.Number} BY LET GO") : Does.Not.Contain("DROPPED"));
                told += pick.Dropped is null ? 0 : 1;
                kept += pick.Dropped is not null && entry.Cause == TraceCause.Kept ? 1 : 0;
            }
        }

        Assert.That((told > 0, kept > 0), Is.EqualTo((true, true)), "fixture: it let nothing go");
    }

    /// <summary>A row refused for how its drone aims says how it aims, or the player could only guess at which of the other two it was.</summary>
    [Test]
    public void ARowOfAPickThatAsksHowADroneAims_SaysIt_AndNoOtherRowDoes()
    {
        var chivalrous = new WhereTag("aims", Comparison.NotEqual, "friend");
        var hunter = Fights.ToTheEnd with
        {
            Rules = new[] { new ProgramRule("Hunt", new RuleStep[] { new Branch(new FactHolds(Fact.HasNoTarget), new RuleStep[] { new SetTarget(Enemy, new TargetStage[] { chivalrous, Nearest }) }, null) }) },
        };
        var crew = Fights.Crew(hunter, hunter);
        var rows = Enumerable.Range(1, 12).SelectMany(seed =>
        {
            var run = Fights.Fly((ulong)seed, crew);
            var (lanes, reasons) = (Fights.Lanes(run), Fights.Reasons(run, crew, (ulong)seed));
            return Enumerable.Range(0, (int)run.WorkTicks).SelectMany(tick => reasons.Rows(1, lanes.WorkStart + tick).Where(r => r.StartsWith("DRONE", StringComparison.Ordinal)));
        }).ToList();

        Assert.That(rows, Is.Not.Empty.And.All.Contains(" · AIMS: "));
        Assert.That(rows.Where(r => r.Contains("REFUSED")), Is.Not.Empty.And.All.Contains(" · AIMS: FRIEND · REFUSED BY "));
        var (first, others, seed) = Fights.Trips[0];
        Assert.That(Fights.Reasons(first, others, seed).Rows(0, Fights.Lanes(first).WorkStart), Has.None.Contains("AIMS"));
    }

    // The report.

    [Test]
    public void ATripThatFoundSomething_SaysSo_BeforeItsBill_InTheFeedAndInItsReplay()
    {
        var run = Fights.Trips[0].Run;
        var trip = Fights.Over(run) with { Bots = new[] { new BotId(1) }, Builds = new[] { Fights.Build } };
        var found = trip with { Finds = new[] { Circle, ProgramFinds.Of(Enemy, "aims"), ProgramFinds.IfAny } };
        var vessel = new Vessel(Vessel.ReadyHull);
        vessel.PutInHangar(Fights.Build);
        vessel.Engine.Advance(1);
        var snapshot = vessel.Engine.Snapshot;
        const string Line = "FOUND IN THE DRONES' PROGRAM: CIRCLE, AIMS, IF ANY";

        var without = MissionMonitorModel.ReportOf(trip, snapshot, Catalog).ToList();
        var report = MissionMonitorModel.ReportOf(found, snapshot, Catalog).ToList();
        Assert.That(report.Where(l => l != Line), Is.EqualTo(without));
        Assert.That(report.IndexOf(Line), Is.EqualTo(1 + run.Report.Count), "after how it came out and what happened, before what it cost");
        Assert.That(MissionMonitorModel.LanesOf(found, Fights.Site, snapshot, Catalog)!.Report.Select(l => l.Text), Is.EqualTo(report));
        Assert.That(MissionMonitorModel.ReportOf(found with { Phase = MissionPhase.Working }, snapshot, Catalog), Is.Empty, "not before it is home");
    }
}
