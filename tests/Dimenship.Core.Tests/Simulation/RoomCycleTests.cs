using Dimenship.Core.Programs;
using Dimenship.Core.State;
using Dimenship.Core.Simulation;
using Dimenship.Core.State.Save;
using Dimenship.Core.Tests.Content;
using Dimenship.Core.Tests.Programs;
using NUnit.Framework;
using static Dimenship.Core.Tests.Content.DefaultVessel;
using static Dimenship.Core.Tests.Orders.OrderEngine;

namespace Dimenship.Core.Tests.Simulation;

/// <summary>
/// A room's program runs once a cycle as statements (named rules spec, Decisions 2 to 4): a later job overwrites an
/// earlier one, a job of nothing leaves none, an exit ends the run, and a load applies to the job that stands at the end.
/// </summary>
[TestFixture]
public class RoomCycleTests
{
    private const long Kg = 1_000;

    private static readonly RuleStep[] Nothing = Array.Empty<RuleStep>();

    private static ProgramRule Rule(string name, params RuleStep[] body) => new(name, body);

    private static SetJob Component(int batches) => new(DefaultVessel.Component, SpecPrograms.FullRuns(batches));

    private static ProgramRule LoadForIt => Rule("Load for it", new LoadJob(null));

    /// <summary>A world with metal and both factories, Factory A running these rules, and one tick played.</summary>
    private static SimulationEngine Running(params ProgramRule[] rules)
    {
        var engine = WithFactoryBeta(new ItemAmount(BasicMetals, 20_000 * Kg));
        var program = Accepted(engine, new AddProgram(FacilityType.Factory, "Test", rules));
        Accepted(engine, new SetRoomProgram(FactoryA, program));
        engine.Advance(1);
        return engine;
    }

    private static ProgramId Accepted(SimulationEngine engine, Command command)
    {
        var result = engine.Execute(command);
        Assert.That(result, Is.TypeOf<CommandAccepted>(), (result as CommandRefused)?.Reason);
        return ((CommandAccepted)result).Program ?? default;
    }

    [Test]
    public void ALaterJob_OverwritesTheEarlier()
    {
        var engine = Running(Rule("A", Component(1)), Rule("B", Component(3)), LoadForIt);

        Assert.That(Room(engine, FactoryA).Batch?.Lots, Is.EqualTo(48));
    }

    [Test]
    public void AJobOfNothing_LeavesNoJob_EvenAfterOneAbove()
    {
        var engine = Running(
            Rule("A", Component(1)),
            Rule("B", new SetJob(DefaultVessel.Component, SpecPrograms.UpToNeed(5))),
            LoadForIt);

        Assert.That((Room(engine, FactoryA).Batch, Room(engine, FactoryA).Wait), Is.EqualTo(((Batch?)null, RoomWait.NoOrders)));
    }

    [Test]
    public void AnExitAboveEveryJob_LeavesNothingToDo()
    {
        var engine = Running(
            Rule("Hold", SpecPrograms.If(new FactHolds(Fact.HasNoJob), new RuleStep[] { new ExitProgram() })),
            Rule("Choose a job", Component(3)),
            LoadForIt);

        Assert.That((Room(engine, FactoryA).Batch, Room(engine, FactoryA).Wait), Is.EqualTo(((Batch?)null, RoomWait.NoOrders)));
    }

    [Test]
    public void AnExitNotReached_LeavesTheRulesBelowToRun()
    {
        var engine = Running(
            Rule("Hold", SpecPrograms.If(new FactHolds(Fact.HasOrderedWork), new RuleStep[] { new ExitProgram() })),
            Rule("Choose a job", Component(3)),
            LoadForIt);

        Assert.That(Room(engine, FactoryA).Batch?.Lots, Is.EqualTo(48));
    }

    [Test]
    public void ALoadAboveTheJob_LoadsForTheJobThatStands()
    {
        var engine = Running(LoadForIt, Rule("Choose a job", Component(3)));

        Assert.That(Room(engine, FactoryA).Batch?.Lots, Is.EqualTo(48));
    }

    [Test]
    public void JobNeedsMaterial_ReadsTheJobSetAbove()
    {
        var engine = Running(
            Rule("A", Component(1)),
            Rule("B", SpecPrograms.If(new FactHolds(Fact.JobNeedsMaterial), new RuleStep[] { Component(3) })),
            LoadForIt);

        Assert.That(Room(engine, FactoryA).Batch?.Lots, Is.EqualTo(48));
    }

    [Test]
    public void ALoadUnderAJobQuestion_AboveEveryJob_ReadsNoJob_AndLoadsNothing()
    {
        var engine = Running(
            Rule("Load", SpecPrograms.If(new FactHolds(Fact.JobNeedsMaterial), new RuleStep[] { new LoadJob(null) })),
            Rule("Choose a job", Component(3)));

        Assert.That((Room(engine, FactoryA).Batch, Room(engine, FactoryA).Wait), Is.EqualTo(((Batch?)null, RoomWait.NoLoadRule)));
    }

    [Test]
    public void ACallDecidedAndNotMade_ChangesNothing()
    {
        var engine = WithFactoryBeta(new ItemAmount(BasicMetals, 20_000 * Kg));
        var program = Accepted(engine, new AddProgram(FacilityType.Factory, "X",
            new[] { Rule("A", Component(1)), Rule("B", Component(3)), LoadForIt }));
        Accepted(engine, new SetRoomProgram(FactoryA, program));
        var before = WorldSave.Write(engine.Catalog, engine.State);

        Accepted(engine, new RenameProgram(program, "Y"));

        Assert.That(WorldSave.Write(engine.Catalog, engine.State).Replace("\"Y\"", "\"X\""), Is.EqualTo(before));
    }
}
