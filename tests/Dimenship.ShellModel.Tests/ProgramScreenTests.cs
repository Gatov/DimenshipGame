using Dimenship.Core.Programs;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.ShellModel.Programs;
using NUnit.Framework;

namespace Dimenship.ShellModel.Tests;

/// <summary>
/// What the Programs screen does with each press (facility programs spec, Decisions 8 and 9), over a running
/// engine, one press and then one snapshot as the view does it.
/// </summary>
public class ProgramScreenTests
{
    private static readonly ExecutorId Alpha = new("factory_a");
    private static readonly ProgramId Basic = new("basic");
    private static readonly ProgramId FullLoad = new("full_load");
    private static readonly SetJob Stock = new(new ItemId("bulkhead"), new JobSize(SizeKind.Batches, 2));

    private const string Jobs = "rules[0].body[0].then";

    private Vessel _vessel = null!;
    private ProgramScreen _screen = null!;

    [SetUp]
    public void OpenTheScreen()
    {
        _vessel = new Vessel(Vessel.Unfinished);
        _screen = new ProgramScreen(Vessel.Catalog, _vessel.Engine.Execute);
        See();
    }

    private WorldSnapshot See()
    {
        _screen.See(_vessel.Engine.Snapshot);
        return _vessel.Engine.Snapshot;
    }

    private ProgramId? Runs(ExecutorId facility) => _vessel.Engine.Snapshot.Executors.First(e => e.Id == facility).Program;

    private string Name(ProgramId id) => _vessel.Engine.Snapshot.Program(id)!.Label;

    [Test]
    public void ItOpensOnTheFirstFacilityBuilt_AndTheProgramItRuns()
    {
        Assert.That(_screen.Target, Is.EqualTo(Alpha));
        Assert.That(_screen.Type, Is.EqualTo(FacilityType.Factory));
        Assert.That(_screen.Shown, Is.EqualTo(Basic));
        Assert.That(_screen.BuiltIn, Is.True);
        Assert.That(_screen.Draft!.Rules, Is.EqualTo(Vessel.Catalog.Program(Basic)!.Rules));
    }

    [Test]
    public void ShowingAProgram_SetsNothing_UntilItIsRun()
    {
        _screen.Show(FullLoad);
        Assert.That(Runs(Alpha), Is.EqualTo(Basic));
        Assert.That(_screen.TargetRunsShown, Is.False);

        Assert.That(_screen.Run(), Is.True);
        See();
        Assert.That(Runs(Alpha), Is.EqualTo(FullLoad));
        Assert.That(_screen.TargetRunsShown, Is.True);
    }

    [Test]
    public void TheFirstEditOfABuiltIn_ClonesItForTheTarget_AndWaitsForApply()
    {
        Assert.That(_screen.Edit(e => e.Insert(Jobs, 1, Stock)), Is.True);
        See();

        var clone = _screen.Shown!.Value;
        Assert.That((clone.IsWritten, Name(clone), Runs(Alpha)), Is.EqualTo((true, "Basic v2", (ProgramId?)clone)));
        Assert.That(_vessel.Engine.Snapshot.Program(clone)!.Rules, Is.EqualTo(Vessel.Catalog.Program(Basic)!.Rules), "the edit is still a draft");
        Assert.That(_screen.Draft!.Changed, Is.True);
        Assert.That(_screen.IsEdited(clone), Is.True);

        Assert.That(_screen.Apply(), Is.True);
        See();
        Assert.That(ProgramPath.Step(_vessel.Engine.Snapshot.Program(clone)!.Rules, $"{Jobs}[1]"), Is.EqualTo(Stock));
        Assert.That(_screen.Draft!.Changed, Is.False);
        Assert.That(_screen.Draft.Undo(), Is.True, "applying does not take away the way back");
    }

    [Test]
    public void AnEditThatChangesNothing_ClonesNothing()
    {
        Assert.That(_screen.Edit(e => e.Insert(Jobs, 0, new UnloadThis())), Is.False);
        Assert.That(_screen.Edit(e => e.Undo()), Is.False);
        Assert.That(_vessel.Engine.Snapshot.Programs, Is.EqualTo(Vessel.Catalog.Programs));
    }

    [Test]
    public void EditingABuiltInTheTargetDoesNotRun_LeavesTheTargetAlone()
    {
        _screen.Show(FullLoad);
        _screen.Edit(e => e.Insert(Jobs, 1, Stock));
        See();
        Assert.That(Name(_screen.Shown!.Value), Is.EqualTo("Full Load v2"));
        Assert.That(Runs(Alpha), Is.EqualTo(Basic));
    }

    [Test]
    public void ADraft_IsStillThere_AfterLookingAtAnother()
    {
        _screen.Edit(e => e.Insert(Jobs, 1, Stock));
        See();
        var edited = _screen.Shown!.Value;
        _screen.Show(Basic);
        _screen.PickBot();
        _screen.Pick(Alpha);
        Assert.That(_screen.Shown, Is.EqualTo(edited));
        Assert.That(ProgramPath.Step(_screen.Draft!.Rules, $"{Jobs}[1]"), Is.EqualTo(Stock));
    }

    [Test]
    public void ANewProgram_IsTheVessels_OnlyOnceApplied()
    {
        _screen.New();
        Assert.That((_screen.Shown, _screen.Draft!.Name), Is.EqualTo(((ProgramId?)null, "Program 1")));
        Assert.That(_screen.NewName, Is.Not.Null);
        Assert.That(_screen.Rename("Stock up"), Is.True);
        _screen.Edit(e => e.Insert("rules[0].body", 0, Stock));
        Assert.That(_vessel.Engine.Snapshot.Programs, Has.Count.EqualTo(Vessel.Catalog.Programs.Count));

        Assert.That(_screen.Apply(), Is.True);
        See();
        Assert.That(Name(_screen.Shown!.Value), Is.EqualTo("Stock up"));
        Assert.That((_screen.NewName, _screen.Draft!.Changed, Runs(Alpha)), Is.EqualTo(((string?)null, false, (ProgramId?)Basic)));
    }

    [Test]
    public void ANewProgram_IsNotGivenANameThereIs_AndCanBeThrownAway()
    {
        _screen.New();
        Assert.That(_screen.Rename("basic"), Is.False);
        Assert.That(_screen.Refused!.Reason, Is.EqualTo("There is already a program named basic."));
        Assert.That(_screen.Draft!.Name, Is.EqualTo("Program 1"));

        Assert.That(_screen.Delete(), Is.True);
        Assert.That((_screen.NewName, _screen.Shown), Is.EqualTo(((string?)null, (ProgramId?)Basic)));
        Assert.That(_screen.Refused, Is.Null);
    }

    [Test]
    public void CloneRenameAndDelete_WorkOnTheOneShown()
    {
        _screen.Show(FullLoad);
        Assert.That(_screen.Clone(), Is.True);
        See();
        var copy = _screen.Shown!.Value;
        Assert.That(_screen.Rename(" F.B "), Is.True);
        See();
        Assert.That(Name(copy), Is.EqualTo("F.B"));

        Assert.That(_screen.Run(), Is.True);
        See();
        Assert.That(_screen.Delete(), Is.False);
        Assert.That(_screen.Refused!.Reason, Is.EqualTo("Factory Alpha runs F.B."));

        _screen.Show(Basic);
        _screen.Run();
        _screen.Show(copy);
        Assert.That(_screen.Delete(), Is.True);
        See();
        Assert.That(_vessel.Engine.Snapshot.Program(copy), Is.Null);
        Assert.That(_screen.Shown, Is.EqualTo(Basic), "back on what the target runs");
    }

    [Test]
    public void TheLineOfTheJob_IsMarkedOnlyOnWhatTheTargetRuns_Unchanged()
    {
        var stock = new ProgramRule[]
        {
            new(RuleKind.Job, new RuleStep[] { new SetJob(new ItemId("component"), new JobSize(SizeKind.Batches, 1)) }),
            new(RuleKind.Load, new RuleStep[] { new LoadJob(null) }),
        };
        var id = ((CommandAccepted)_vessel.Engine.Execute(new AddProgram(FacilityType.Factory, "Parts", stock))).Program!.Value;
        _vessel.Engine.Execute(new SetRoomProgram(Alpha, id));
        _vessel.Engine.Advance(1);
        See();
        _screen.Pick(Alpha);
        Assert.That(_screen.JobStep, Is.EqualTo("rules[0].body[0]"));

        _screen.Edit(e => e.Insert("rules[0].body", 0, Stock));
        Assert.That(_screen.JobStep, Is.Null, "the line may have moved, and the facility has not read this text");
        _screen.Show(Basic);
        Assert.That(_screen.JobStep, Is.Null);
    }

    [Test]
    public void TheBot_HasNoFacilitysProgram()
    {
        _screen.PickBot();
        Assert.That((_screen.OnBot, _screen.Target, _screen.Type, _screen.Draft), Is.EqualTo((true, (ExecutorId?)null, (FacilityType?)null, (ProgramEditor?)null)));
        See();
        Assert.That(_screen.OnBot, Is.True, "a snapshot does not take the player off it");
        Assert.That(_screen.Edit(e => e.AddRule(RuleKind.Job)), Is.False);
    }
}
