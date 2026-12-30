using Dimenship.Core.Programs;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.ShellModel.Programs;
using NUnit.Framework;

namespace Dimenship.ShellModel.Tests;

/// <summary>
/// One draft of a program changed block by block (facility programs spec, Decisions 8 and 9), against the
/// shipped programs and a running engine, so what the editor builds is what the kernel accepts.
/// </summary>
public class ProgramEditorTests
{
    private static readonly ItemId Component = new("component");
    private static readonly RuleCondition NoJob = new FactHolds(Fact.HasNoJob);
    private static readonly RuleCondition Laden = new FactHolds(Fact.CarriesCargo);

    private const string Body = "rules[0].body";
    private const string Load = "rules[1].body";

    private static FacilityProgram Shipped(string id) => Vessel.Catalog.Program(new ProgramId(id))!;

    private static string[] Text(ProgramEditor editor) =>
        RuleText.Lines(new FacilityProgram(new("draft"), editor.Name, editor.Type, editor.Rules), Vessel.Catalog).Select(l => l.Text).ToArray();

    private static string[] Text(FacilityProgram program) => RuleText.Lines(program, Vessel.Catalog).Select(l => l.Text).ToArray();

    private static Branch If(RuleCondition condition, params RuleStep[] then) => new(condition, then, null);

    /// <summary>A pad's program of one rule.</summary>
    private static ProgramEditor Pad(params RuleStep[] steps) => ProgramEditor.For(
        new FacilityProgram(new("user:1"), "T", FacilityType.MissionDock, new[] { new ProgramRule("Unload", steps) }));

    /// <summary>Basic, one block at a time, from a new factory program.</summary>
    private static ProgramEditor BasicByHand()
    {
        var editor = ProgramEditor.New(FacilityType.Factory, Array.Empty<string>());
        Assert.That(editor.Insert(Body, 0, If(NoJob)), Is.True);
        Assert.That(editor.Insert($"{Body}[0].then", 0, If(new FactHolds(Fact.HasOrderedWork))), Is.True);
        Assert.That(editor.Insert($"{Body}[0].then[0].then", 0, new TakeOrderedWork(JobSize.FullRuns(1))), Is.True);
        Assert.That(editor.Insert(Load, 0, If(new FactHolds(Fact.JobNeedsMaterial))), Is.True);
        Assert.That(editor.Move($"{Load}[1]", $"{Load}[0].then", 0), Is.True);
        return editor;
    }

    [Test]
    public void Basic_BuiltBlockByBlock_ReadsAsTheShippedOne_AndTheVesselTakesIt()
    {
        var editor = BasicByHand();
        Assert.That(Text(editor), Is.EqualTo(Text(Shipped("basic"))));
        Assert.That(editor.Faults(Vessel.Catalog), Is.Empty);
        Assert.That(editor.Name, Is.EqualTo("Program 1"));

        var vessel = new Vessel();
        var result = vessel.Engine.Execute(editor.Apply()!);
        Assert.That(result, Is.TypeOf<CommandAccepted>(), (result as CommandRefused)?.Reason);
        var kept = vessel.Engine.Snapshot.Program(((CommandAccepted)result).Program!.Value)!;
        Assert.That(Text(kept), Is.EqualTo(Text(Shipped("basic"))));
        Assert.That(ProgramEditor.New(FacilityType.Factory, new[] { "program 1" }).Name, Is.EqualTo("Program 2"));
    }

    [Test]
    public void ThePadsProgram_BuiltBlockByBlock_IsTakenByTheVessel()
    {
        var editor = ProgramEditor.New(FacilityType.MissionDock, Array.Empty<string>());
        Assert.That(Text(editor), Is.EqualTo(new[] { "UNLOAD" }));
        editor.Insert(Body, 0, If(new StorageFillIs(Comparison.LessThan, 80)));
        editor.Insert($"{Body}[0].then", 0, new UnloadThis());

        Assert.That(Text(editor), Is.EqualTo(new[] { "UNLOAD", "if storage is < 80 % full", "  unload this" }));
        Assert.That(new Vessel().Engine.Execute(editor.Apply()!).Accepted, Is.True);
    }

    [Test]
    public void AnActionTheTypeHasNot_AndAnIfInsideItself_AreRefused_AndChangeNothing()
    {
        var editor = ProgramEditor.For(Shipped("basic"));
        var before = Text(editor);

        Assert.That(editor.Insert(Body, 0, new UnloadThis()), Is.False, "an UNLOAD action in a factory's program");
        Assert.That(editor.Insert(Body, 0, If(new FactHolds(Fact.HasNoTarget))), Is.False, "a question a factory cannot ask");
        Assert.That(editor.Insert(Body, 0, If(NoJob, new ReturnToCraft())), Is.False, "a bot's action under an if");
        Assert.That(editor.Insert(Body, 9, If(NoJob)), Is.False, "past the end");
        Assert.That(editor.Insert("rules[7].body", 0, If(NoJob)), Is.False, "nowhere");
        Assert.That(editor.Move($"{Body}[0]", $"{Body}[0].then", 0), Is.False, "into its own then");
        Assert.That(editor.Move($"{Body}[0]", $"{Body}[0].then[0].then", 0), Is.False, "deeper into itself");
        Assert.That(Text(editor), Is.EqualTo(before));
        Assert.That(editor.Changed, Is.False);
        Assert.That(editor.Undo(), Is.False);
    }

    [Test]
    public void WhatADropWouldDo_IsWhatItDoes()
    {
        var editor = ProgramEditor.For(Shipped("basic"));
        Assert.That(editor.CanInsert(Body, 0, new LoadJob(null)), Is.True, "a rule has no kind: any action of the type lands in any rule");
        Assert.That(editor.CanInsert(Body, 0, If(NoJob)), Is.True);
        Assert.That(editor.CanInsert(Body, 9, If(NoJob)), Is.False, "past the end");
        Assert.That(editor.CanMove($"{Body}[0]", $"{Body}[0].then", 0), Is.False, "into its own then");
        Assert.That(editor.CanMove($"{Body}[0]", Load, 0), Is.True, "into another rule");
        Assert.That(editor.CanMove($"{Body}[0]", Body, 1), Is.True);
        Assert.That(editor.CanAsk($"{Body}[0]", new FactHolds(Fact.HasOrderedWork)), Is.True);
        Assert.That(editor.CanAsk($"{Body}[0]", new FactHolds(Fact.JobNeedsMaterial)), Is.True, "a room may ask about the job anywhere");
        Assert.That(editor.CanAsk($"{Body}[0]", new FactHolds(Fact.HasNoTarget)), Is.False, "a bot's question");
        Assert.That(editor.Changed, Is.False);

        editor.Remove("rules[0]");
        Assert.That(editor.Rules.Select(r => r.Name), Is.EqualTo(new[] { "Load for it" }), "a rule is taken out by its own path");
    }

    [TestCase(0, 2, "MLH")]
    [TestCase(0, 3, "MHL")]
    [TestCase(2, 0, "HLM")]
    [TestCase(1, 1, "LMH")]
    public void AStepMovedAlongItsOwnList_LandsWhereItWasDropped(int from, int to, string order)
    {
        // Three loads told apart by their material; the index is the gap the player dropped into, counted
        // before the step was lifted out.
        var items = new Dictionary<char, ItemId> { ['L'] = new("matter_mix"), ['M'] = new("hydrogen"), ['H'] = new("scrap") };
        var editor = ProgramEditor.For(new FacilityProgram(new("user:1"), "T", FacilityType.MatterReactor, new[]
        {
            new ProgramRule("Load for it", items.Values.Select(i => (RuleStep)new LoadJob(i)).ToList()),
        }));

        editor.Move($"{Body}[{from}]", Body, to);

        Assert.That(editor.Rules[0].Body.Cast<LoadJob>().Select(l => l.Item!.Value), Is.EqualTo(order.Select(c => items[c])));
    }

    [Test]
    public void AnElseIfTakenOut_LeavesTheChoicesAfterIt()
    {
        var editor = ProgramEditor.For(Shipped("basic_reactor"));
        editor.Remove($"{Body}[0].then[0].else[0]");

        Assert.That(Text(editor).Take(6), Is.EqualTo(new[]
        {
            "CHOOSE A JOB",
            "if this has no job",
            "  if this has queued work",
            "    job = next queued work, 10 full runs",
            "  else if need Technical Materials > 0",
            "    job = Technical Materials, min(need, 10 full runs)",
        }));

        editor.Remove($"{Body}[0].then[0].else");
        Assert.That(Text(editor), Has.None.Contains("Technical Materials"), "and an else can be taken out whole");
    }

    [Test]
    public void ElseAndElseIf_AreAddedAtTheEndOfTheChoices()
    {
        var editor = ProgramEditor.For(Shipped("basic"));
        editor.AddElseIf($"{Body}[0].then[0]");
        editor.AddElse($"{Body}[0].then[0]");
        editor.AddElseIf($"{Body}[0].then[0]");
        editor.AddElse($"{Body}[0].then[0]");

        var choices = Text(editor).Where(l => l.StartsWith("  if", StringComparison.Ordinal) || l.StartsWith("  else", StringComparison.Ordinal)).ToList();
        Assert.That(choices, Has.Count.EqualTo(4));
        Assert.That(choices[2], Does.StartWith("  else if "));
        Assert.That(choices[3], Is.EqualTo("  else"), "one else, and it stays last");
    }

    [Test]
    public void UndoAndRedo_WalkEveryKindOfEdit()
    {
        var editor = ProgramEditor.For(Shipped("basic") with { Id = new ProgramId("user:1") });
        var edits = new Action[]
        {
            () => editor.Insert(Body, 1, If(NoJob)),
            () => editor.Move($"{Body}[1]", Body, 0),
            () => editor.SetCondition($"{Body}[0]", new StorageFillIs(Comparison.LessThan, 50)),
            () => editor.Replace($"{Body}[1].then[0].then[0]", new TakeOrderedWork(JobSize.All)),
            () => editor.AddElse($"{Body}[0]"),
            () => editor.AddElseIf($"{Body}[0]"),
            () => editor.Remove($"{Body}[0]"),
            () => editor.AddRule(),
            () => editor.MoveRule(2, 0),
            () => editor.RemoveRule(0),
            () => editor.Revert(),
        };
        var seen = new List<string> { string.Join("\n", Text(editor)) };
        foreach (var edit in edits)
        {
            edit();
            seen.Add(string.Join("\n", Text(editor)));
            Assert.That(seen[^1], Is.Not.EqualTo(seen[^2]), $"edit {seen.Count - 1} changed nothing");
        }

        Assert.That(seen[^1], Is.EqualTo(seen[0]), "revert is what it was given");
        Assert.That(editor.Changed, Is.False);
        Assert.That(editor.Apply(), Is.Null, "nothing to apply");
        for (var i = seen.Count - 2; i >= 0; i--)
        {
            Assert.That(editor.Undo(), Is.True);
            Assert.That(string.Join("\n", Text(editor)), Is.EqualTo(seen[i]), $"undo to {i}");
        }

        Assert.That(editor.Undo(), Is.False);
        for (var i = 1; i < seen.Count; i++)
        {
            Assert.That(editor.Redo(), Is.True);
            Assert.That(string.Join("\n", Text(editor)), Is.EqualTo(seen[i]), $"redo to {i}");
        }

        Assert.That(editor.Redo(), Is.False);
    }

    [Test]
    public void AProgramOfThePlayers_IsChanged_AndAnIfWithNothingUnderIt_IsAFaultAtThatIf()
    {
        var editor = ProgramEditor.For(Shipped("basic") with { Id = new ProgramId("user:1") });
        editor.Insert(Body, 1, If(NoJob));
        Assert.That(editor.Faults(Vessel.Catalog).Select(f => (f.Step, f.Field)), Is.EqualTo(new[] { ($"{Body}[1]", (string?)"then") }));

        editor.Insert($"{Body}[1].then", 0, new SetJob(Component, JobSize.FullRuns(2)));
        Assert.That(editor.Faults(Vessel.Catalog), Is.Empty);
        Assert.That(editor.Apply(), Is.TypeOf<ChangeProgram>().With.Property(nameof(ChangeProgram.Program)).EqualTo(new ProgramId("user:1")));
    }

    [Test]
    public void NoShippedProgram_HasAFault()
    {
        foreach (var program in Vessel.Catalog.Programs)
        {
            Assert.That(ProgramEditor.For(program).Faults(Vessel.Catalog), Is.Empty, program.Label);
        }
    }

    [Test]
    public void AnElseIfMovedUp_ChangesPlacesWithTheChoiceAboveIt()
    {
        var editor = ProgramEditor.For(Shipped("basic_reactor"));
        const string first = "rules[0].body[0].then[0]";
        var before = Text(editor);

        Assert.That(editor.MoveChoiceUp($"{first}.else[0]"), Is.True);
        Assert.That(((Branch)ProgramPath.Step(editor.Rules, first)!).If, Is.EqualTo(new NeedIs(new ItemId("basic_metals"), Comparison.GreaterThan, 0)));
        Assert.That(((Branch)ProgramPath.Step(editor.Rules, $"{first}.else[0]")!).If, Is.EqualTo(new FactHolds(Fact.HasOrderedWork)));
        Assert.That(Text(editor), Has.Length.EqualTo(before.Length).And.EquivalentTo(before.Select(Swapped)), "each with what it does, and the third choice where it was");
        Assert.That(editor.Faults(Vessel.Catalog), Is.Empty);

        Assert.That(editor.MoveChoiceUp(first), Is.False, "an if has nothing above it to change places with");

        // The first line of a chain is written "if" whichever question it asks.
        static string Swapped(string line) =>
            line == "  if this has queued work" ? "  if need Basic Metals > 0"
            : line == "  else if need Basic Metals > 0" ? "  else if this has queued work" : line;
    }

    [Test]
    public void ANewBotProgram_GoesHomeLaden_AndExits()
    {
        var editor = ProgramEditor.New(ProgramFor.OfPurpose(Runs.Mining), Array.Empty<string>());

        Assert.That(editor.Rules.Select(r => r.Name), Is.EqualTo(new[] { "Go home", "Find" }));
        Assert.That(RuleText.Words(editor.Rules[0].Body.Single(), Vessel.Catalog), Is.EqualTo("if this carries cargo"));
        Assert.That(((Branch)editor.Rules[0].Body.Single()).Then, Is.EqualTo(new RuleStep[] { new ReturnToCraft(), new ExitProgram() }));
        Assert.That(editor.Rules[1].Body, Is.Empty);
        Assert.That(editor.Faults(Vessel.Catalog).Select(f => f.Path), Is.EqualTo(new[] { "rules[1].body" }), "only the empty FIND, left to the player");
    }

    [Test]
    public void AnElseIf_InABotRule_AsksABotsQuestion()
    {
        var editor = ProgramEditor.New(ProgramFor.OfPurpose(Runs.Mining), Array.Empty<string>());
        editor.AddElseIf("rules[0].body[0]");

        Assert.That(editor.Faults(Vessel.Catalog).Select(f => f.Path), Is.EqualTo(new[] { "rules[0].body[0].else[0].then", "rules[1].body" }),
            "the question fits; only what is still to write is a fault");
    }

    // Named rules (named rules spec, Decisions 1, 4 and 6).

    [Test]
    public void AddRule_NamesItRuleN_TheFirstFree()
    {
        var editor = ProgramEditor.For(Shipped("basic") with
        {
            Rules = new[] { new ProgramRule("RULE 1", Array.Empty<RuleStep>()), new ProgramRule("Rule 3", Array.Empty<RuleStep>()) },
        });

        editor.AddRule();

        Assert.That(editor.Rules.Select(r => r.Name), Is.EqualTo(new[] { "RULE 1", "Rule 3", "RULE 2" }));
        Assert.That(editor.Rules[2].Body, Is.Empty);
    }

    [Test]
    public void RenameRule_RefusesATakenNameInAnyCase_AndUndoes()
    {
        var editor = ProgramEditor.For(Shipped("basic"));

        Assert.That(editor.RenameRule(1, "choose a job"), Is.EqualTo("There is already a rule named choose a job."));
        Assert.That(editor.RenameRule(1, "a/b"), Is.Not.Null);
        Assert.That(editor.Changed, Is.False);
        Assert.That(editor.RenameRule(1, "Hold"), Is.Null);
        Assert.That((editor.Rules[1].Name, editor.Changed), Is.EqualTo(("Hold", true)), "a rename alone is a change to apply");
        Assert.That(editor.Undo(), Is.True);
        Assert.That(editor.Rules[1].Name, Is.EqualTo("Load for it"));
    }

    [Test]
    public void AnyBlockOfTheType_LandsInAnyRule()
    {
        var editor = ProgramEditor.For(Shipped("basic"));

        Assert.That(editor.Insert(Load, 0, new SetJob(Component, JobSize.FullRuns(1))), Is.True, "a job in Load for it");
        Assert.That(ProgramEditor.New(ProgramFor.OfPurpose(Runs.Mining), Array.Empty<string>())
            .CanInsert("rules[1].body", 0, new SetJob(Component, JobSize.FullRuns(1))), Is.False, "no job for a bot");
    }

    [Test]
    public void NothingLandsAfterAnExit()
    {
        var editor = ProgramEditor.For(Shipped("basic"));
        Assert.That(editor.Insert(Load, 1, new ExitProgram()), Is.True, "at the end of a list");

        Assert.That(editor.CanInsert(Load, 2, If(NoJob)), Is.False, "below the exit");
        Assert.That(editor.CanInsert(Load, 0, new ExitProgram()), Is.False, "an exit above a step");
        Assert.That(editor.CanMove($"{Body}[0]", Load, 2), Is.False, "moved below the exit");
        Assert.That(editor.CanMove($"{Body}[0]", Load, 1), Is.True, "above it");
    }

    [Test]
    public void AStepAboveAnIf_IsMovedIntoIt_WithNothingBelowThatIf()
    {
        // The pad's lesson with UNLOAD put down first: taking it out of the rule moves the if up to where it stood.
        var editor = Pad(new UnloadThis(), If(Laden));

        Assert.That(editor.CanMove($"{Body}[0]", $"{Body}[1].then", 0), Is.True);
        Assert.That(editor.Move($"{Body}[0]", $"{Body}[1].then", 0), Is.True);

        Assert.That(Text(editor), Is.EqualTo(Text(Pad(If(Laden, new UnloadThis())))));
    }

    [Test]
    public void AStepAboveAnIf_IsJudgedByThatIf_AndNotByTheOneBelowIt()
    {
        var editor = Pad(new UnloadThis(), If(Laden, new ExitProgram()), If(Laden));

        Assert.That(editor.CanMove($"{Body}[0]", $"{Body}[1].then", 1), Is.False, "under its exit, though the if below has none");
        Assert.That(editor.CanMove($"{Body}[0]", $"{Body}[1].then", 0), Is.True, "above its exit");
        Assert.That(editor.CanMove($"{Body}[0]", $"{Body}[2].then", 0), Is.True, "into the last one");
    }

    [Test]
    public void AddElseIf_StartsWithTheTypesFirstQuestion()
    {
        var factory = ProgramEditor.For(Shipped("basic"));
        factory.AddElseIf($"{Load}[0]");
        var pad = ProgramEditor.New(FacilityType.MissionDock, Array.Empty<string>());
        pad.Insert(Body, 0, If(new StorageFillIs(Comparison.GreaterThan, 50), new UnloadThis()));
        pad.AddElseIf($"{Body}[0]");

        Assert.That(((Branch)factory.Rules[1].Body[0]).ElseIf!.If, Is.EqualTo(new FactHolds(Fact.HasOrderedWork)));
        Assert.That(((Branch)pad.Rules[0].Body[0]).ElseIf!.If, Is.EqualTo(new StorageFillIs(Comparison.LessThan, 80)));
    }
}
