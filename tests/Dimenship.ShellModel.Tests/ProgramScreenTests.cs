using Dimenship.Core.Content;
using Dimenship.Core.Presentation;
using Dimenship.Core.Programs;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.Core.Tests.Simulation;
using Dimenship.ShellModel.Programs;
using NUnit.Framework;
using TripRuns = Dimenship.ShellModel.Tests.Runs;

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
    private static readonly SetJob Stock = new(new ItemId("bulkhead"), JobSize.FullRuns(2));

    private const string Jobs = "rules[0].body[0].then";

    private static readonly ItemId Surveyor = new("surveyor");
    private static readonly ItemId Miner = new("hauler");
    private static readonly PurposeId Mining = TripRuns.Mining;
    private static readonly PurposeId Evidence = TripRuns.Evidence;
    private static readonly ProgramId NearestRock = new("nearest_rock");

    /// <summary>Find's <c>if this has no target</c>, whose step the filter goes on.</summary>
    private const string TargetStep = "rules[1].body[0].then[0]";

    private Vessel _vessel = null!;
    private ProgramScreen _screen = null!;

    [SetUp]
    public void OpenTheScreen()
    {
        _vessel = new Vessel();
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
        Assert.That(_screen.Type, Is.EqualTo((ProgramFor?)FacilityType.Factory));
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
        _screen.PickPurpose(Evidence);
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
            new("Choose a job", new RuleStep[] { new SetJob(new ItemId("component"), JobSize.FullRuns(1)) }),
            new("Load for it", new RuleStep[] { new LoadJob(null) }),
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
        _screen.PickPurpose(Evidence);
        Assert.That((_screen.OnBot, _screen.Target, _screen.Type, _screen.Draft), Is.EqualTo((true, (ExecutorId?)null, (ProgramFor?)null, (ProgramEditor?)null)));
        See();
        Assert.That(_screen.OnBot, Is.True, "a snapshot does not take the player off it");
        Assert.That(_screen.Edit(e => e.AddRule()), Is.False);
    }

    // The programs of the bots that mine (mining bot programs spec, Decision 7; bot equipment spec, Decision 4).

    [Test]
    public void PickingThePurpose_ShowsTheProgramItsNewBotsStartOn()
    {
        _screen.PickPurpose(Mining);

        Assert.That((_screen.OnBot, _screen.Purpose, _screen.Target, _screen.Type),
            Is.EqualTo((false, (PurposeId?)Mining, (ExecutorId?)null, (ProgramFor?)ProgramFor.OfPurpose(Mining))));
        Assert.That((_screen.Shown, _screen.BuiltIn, _screen.TargetRunsShown), Is.EqualTo(((ProgramId?)NearestRock, true, true)));
        See();
        Assert.That(_screen.Purpose, Is.EqualTo(Mining), "a snapshot does not take the player off it");
        Assert.That(_screen.JobStep, Is.Null);
    }

    [Test]
    public void EditingNearestRock_MakesACopy_AndLaunchesWithIt()
    {
        _screen.PickPurpose(Mining);
        Assert.That(_screen.Edit(e => e.Replace(TargetStep, new SetTarget(new TargetKindId("rock"), new TargetStage[] { new WhereNumber("locks", Comparison.LessThan, 1), new SortBy("distance", SortOrder.Low) }))), Is.True);
        Assert.That(_screen.Apply(), Is.True);
        See();

        var copy = _screen.Shown!.Value;
        Assert.That((copy.IsWritten, Name(copy)), Is.EqualTo((true, "Nearest Rock v2")));
        Assert.That(_vessel.Engine.Snapshot.NewBotPrograms[Mining], Is.EqualTo(copy));
        Assert.That(ProgramPath.Step(_vessel.Engine.Snapshot.Program(copy)!.Rules, TargetStep),
            Is.EqualTo(new SetTarget(new TargetKindId("rock"), new TargetStage[] { new WhereNumber("locks", Comparison.LessThan, 1), new SortBy("distance", SortOrder.Low) })));
        Assert.That(_screen.TargetRunsShown, Is.True);
    }

    private ProgramId?[] Kept() => _vessel.Engine.Snapshot.Bots.Select(b => b.Program).ToArray();

    /// <summary>
    /// A bay flies what its bot keeps, so a copy that reached new bots alone would leave the player's edit flown by nobody.
    /// </summary>
    [Test]
    public void EditingAShippedProgram_MovesEveryBotThatKeptIt_AndNewBots_ToTheCopy()
    {
        _vessel.PutInHangar(Miner);
        _vessel.PutInHangar(Surveyor);
        _vessel.PutInHangar(Miner);
        _vessel.Engine.Advance(1);
        See();
        _screen.PickPurpose(Mining);

        Assert.That(_screen.Edit(e => e.AddRule()), Is.True);
        See();

        var copy = _screen.Shown!.Value;
        Assert.That(copy.IsWritten, Is.True);
        Assert.That(Kept(), Is.EqualTo(new ProgramId?[] { copy, null, copy }));
        Assert.That(_vessel.Engine.Snapshot.NewBotPrograms[Mining], Is.EqualTo(copy));
    }

    [Test]
    public void ABotOnAnotherProgram_IsNotMoved_ByThatEdit()
    {
        _vessel.PutInHangar(Miner);
        _vessel.PutInHangar(Miner);
        var own = ((CommandAccepted)_vessel.Engine.Execute(new CloneProgram(NearestRock, null))).Program!.Value;
        _vessel.Engine.Advance(1);
        Assert.That(_vessel.Engine.Execute(new SetBotProgram(new BotId(2), own)), Is.InstanceOf<CommandAccepted>());
        See();
        _screen.PickPurpose(Mining);

        Assert.That(_screen.Edit(e => e.AddRule()), Is.True);

        Assert.That(Kept(), Is.EqualTo(new ProgramId?[] { _screen.Shown, own }));
    }

    /// <summary>The owner, 2026-12-25: a bot that is away keeps what it left with until it is home, so the copy passes it by.</summary>
    [Test]
    public void ABotThatIsAway_StaysOnTheOriginal_WhenItIsEdited()
    {
        _vessel.Commission(new ExecutorId("dock_a"));
        _vessel.PutInHangar(Miner);
        _vessel.PutInHangar(Miner);
        _vessel.Engine.Advance(1);
        Launches.Send(_vessel.Engine, new ExecutorId("dock_a"), new StratumId("shallow_rift"));
        See();
        _screen.PickPurpose(Mining);

        Assert.That(_screen.Edit(e => e.AddRule()), Is.True);

        Assert.That(_screen.Refused, Is.Null, "nothing was asked that is refused");
        Assert.That(Kept(), Is.EqualTo(new ProgramId?[] { NearestRock, _screen.Shown }));
    }

    /// <summary>Two miners and an Evidence Bot at home, the first miner on a copy of its own, and the bots' programs on screen.</summary>
    private ProgramId MinersOnTwoPrograms()
    {
        _vessel.Commission(new ExecutorId("dock_a"));
        _vessel.PutInHangar(Miner);
        _vessel.PutInHangar(Miner);
        _vessel.PutInHangar(Surveyor);
        _vessel.Engine.Advance(1);
        var own = ((CommandAccepted)_vessel.Engine.Execute(new CloneProgram(NearestRock, null))).Program!.Value;
        Assert.That(_vessel.Engine.Execute(new SetBotProgram(new BotId(1), own)), Is.InstanceOf<CommandAccepted>());
        See();
        _screen.PickPurpose(Mining);
        return own;
    }

    [Test]
    public void RunOnABotProgram_GivesItToEveryBotOfThePurposeAtHome_AndToNewOnes()
    {
        var own = MinersOnTwoPrograms();
        Assert.That(_screen.TargetRunsShown, Is.False, "new bots start on it, and HM-K8 keeps another");

        _screen.Show(own);
        Assert.That(_screen.TargetRunsShown, Is.False);
        Assert.That(_screen.Run(), Is.True);
        See();

        Assert.That(Kept(), Is.EqualTo(new ProgramId?[] { own, own, null }), "the Evidence Bot keeps none");
        Assert.That(_vessel.Engine.Snapshot.NewBotPrograms[Mining], Is.EqualTo(own));
        Assert.That(_screen.TargetRunsShown, Is.True);
        Assert.That(_screen.KeptAway, Is.Empty);
    }

    [Test]
    public void ABotThatIsAway_KeepsItsProgram_WhenOneIsGivenToItsPurpose_AndTheScreenSaysSo()
    {
        var own = MinersOnTwoPrograms();
        Assert.That(_vessel.Engine.Execute(new LaunchExpedition(new ExecutorId("dock_a"), new StratumId("shallow_rift"), new[] { new BotId(2) })),
            Is.InstanceOf<CommandAccepted>());
        See();
        _screen.Show(own);

        Assert.That(_screen.Run(), Is.True);
        See();

        Assert.That(_screen.Refused, Is.Null, "nothing was asked that is refused");
        Assert.That(Kept(), Is.EqualTo(new ProgramId?[] { own, NearestRock, null }));
        Assert.That(_screen.KeptAway, Is.EqualTo(new[] { "HM-B3 IS AWAY · PAD 1 AND KEEPS NEAREST ROCK" }));
        Assert.That(_screen.TargetRunsShown, Is.True, "nobody is left to give it to");

        _screen.Show(NearestRock);
        Assert.That(_screen.KeptAway, Is.Empty, "it keeps this one");
    }

    /// <summary>Where a bot is reads as it does on Robotics: one at a factory is on no trip.</summary>
    [Test]
    public void ABotAtAFactory_IsSaidToBeThere_AndToKeepItsProgram()
    {
        var own = MinersOnTwoPrograms();
        var engine = _vessel.Engine;
        _vessel.Put(engine.State.Vessel.Hold, new ItemId("basic_metals"), 1_000_000);
        var second = new BotId(2);
        var to = engine.State.Bots.Find(second)!.Build.With("thruster", new FittingId("compact_thruster"));
        Assert.That(engine.Execute(new PlaceOrder(engine.PlanOrder(BotOrder.Refit(engine.Snapshot, second, to)))), Is.InstanceOf<CommandAccepted>());
        _screen.Show(own);
        for (var tick = 0; engine.State.Bots.Find(second)!.Factory is null; tick++)
        {
            Assert.That(tick, Is.LessThan(1_000), "fixture: it never left");
            See();
            Assert.That(_screen.KeptAway, Is.Empty, "it waits in the hangar, and can still be given one");
            engine.Advance(1);
        }

        See();
        Assert.That(_screen.KeptAway, Is.EqualTo(new[] { "HM-B3 IS AT FACTORY AND KEEPS NEAREST ROCK" }));
    }

    /// <summary>What a bot is for is its tool's, so a surveyor with a gun is given the fighters' program and a hauler with a laser keeps its own.</summary>
    [Test]
    public void GiveToAll_GivesAProgramToEveryBotOfThePurposeAtHome_OfEitherFrame()
    {
        _vessel.PutInHangar(TripRuns.Set(Fights.Fighting, Miner));
        _vessel.PutInHangar(TripRuns.Set(Mining, Miner));
        _vessel.PutInHangar(TripRuns.Set(Fights.Fighting, Surveyor));
        _vessel.PutInHangar(Vessel.Bare(Surveyor));
        _vessel.Engine.Advance(1);
        var own = ((CommandAccepted)_vessel.Engine.Execute(new CloneProgram(Fights.Fighter.Id, null))).Program!.Value;
        See();
        _screen.PickPurpose(Fights.Fighting);
        _screen.Show(own);

        Assert.That(_screen.Run(), Is.True);
        See();

        Assert.That(_screen.Refused, Is.Null);
        Assert.That(Kept(), Is.EqualTo(new ProgramId?[] { own, NearestRock, own, null }));
        Assert.That(_vessel.Engine.Snapshot.NewBotPrograms[Fights.Fighting], Is.EqualTo(own));
    }

    [Test]
    public void Delete_IsOff_ForAProgramABotKeeps()
    {
        var own = MinersOnTwoPrograms();
        _screen.Show(own);
        Assert.That(_screen.Held, Is.True);

        _screen.Show(NearestRock);
        Assert.That(_screen.Run(), Is.True);
        See();
        _screen.Show(own);

        Assert.That(_screen.Held, Is.False);
        Assert.That(_screen.Delete(), Is.True);
    }

    [Test]
    public void GivingAProgram_WithNoBotOfThePurpose_SetsWhatANewBotStartsOn()
    {
        _screen.PickPurpose(Mining);
        Assert.That(_screen.Clone(), Is.True);
        See();
        var copy = _screen.Shown!.Value;
        Assert.That(_vessel.Engine.Snapshot.NewBotPrograms[Mining], Is.EqualTo(copy), "a copy of what it launches with is what it launches with, as a facility's is");

        _screen.Show(NearestRock);
        Assert.That(_screen.TargetRunsShown, Is.False);
        Assert.That(_screen.Run(), Is.True);
        See();
        Assert.That(_vessel.Engine.Snapshot.NewBotPrograms[Mining], Is.EqualTo(NearestRock));
        Assert.That(_screen.TargetRunsShown, Is.True);
    }

    [Test]
    public void ANewBotProgram_StartsReturningWithCargo_AndCanBeThrownAway()
    {
        _screen.PickPurpose(Mining);
        _screen.New();

        Assert.That(_screen.Draft!.Type, Is.EqualTo(ProgramFor.OfPurpose(Mining)));
        Assert.That(_screen.Draft.Rules.Select(r => r.Name), Is.EqualTo(new[] { "Go home", "Find" }));
        Assert.That(_screen.Delete(), Is.True);
        Assert.That((_screen.Purpose, _screen.Shown), Is.EqualTo(((PurposeId?)Mining, (ProgramId?)NearestRock)));
    }

    [Test]
    public void TheEvidenceBot_StillHasNothingToEdit()
    {
        _screen.PickPurpose(Evidence);

        Assert.That((_screen.OnBot, _screen.Draft, _screen.Type), Is.EqualTo((true, (ProgramEditor?)null, (ProgramFor?)null)));
        Assert.That((_screen.Run(), _screen.Clone(), _screen.Apply()), Is.EqualTo((false, false, false)));
    }

    /// <summary>What a bot does with no rule for it stands in no line, so the screen says it, and to nobody whose bots fly at no enemy.</summary>
    [Test]
    public void AFightersProgram_SaysHowABotFliesWithNoTactic_AndNoOtherDoes()
    {
        _screen.PickPurpose(new PurposeId("combat"));
        Assert.That(_screen.TacticsNote, Is.EqualTo("A tactic lasts while a rule sets it. With none set, a bot flies head on."));
        _screen.PickPurpose(Mining);
        Assert.That(_screen.TacticsNote, Is.Empty);
        _screen.Pick(Alpha);
        Assert.That(_screen.TacticsNote, Is.Empty);
    }
}
