using Dimenship.Core.Content;
using Dimenship.Core.Planning.Draft;
using Dimenship.Core.Production;
using Dimenship.Core.Simulation;
using NUnit.Framework;

namespace Dimenship.Core.Tests.Planning;

/// <summary>
/// Launch holoscreen spec Decision 2, as the planner meets it: a bot goal with a destination is
/// made in a factory and carried straight to that destination, as K5b-w carries a workpiece, and
/// never through the main hold, which refuses it. An ordinary goal with a destination still goes
/// home to the hold first.
/// </summary>
public class BotPlanningTests
{
    private static readonly ItemId Ore = WorldBuilder.Ore;
    private static readonly ItemId Alloy = WorldBuilder.Alloy;
    private static readonly ItemId Bot = new("bot");
    private static readonly StorageId Hold = WorldBuilder.Hold;
    private static readonly StorageId FactoryBuffer = new("factory_buffer");
    private static readonly StorageId OtherBuffer = new("other_buffer");
    private static readonly StorageId Hangar = new("hangar");
    private static readonly StorageId PadHold = new("pad_hold");
    private static readonly ExecutorId Factory = new("factory");
    private static readonly ExecutorId Other = new("other");
    private static readonly ExecutorId Pad = new("pad");
    private static readonly ExecutorId HangarLine = new("factory_hangar");
    private static readonly SchematicId MakeBot = new("make_bot");
    private static readonly SchematicId Smelt = new("smelt");

    /// <summary>
    /// A factory that makes a bot from ore and alloy from ore, a pad naming the hangar, and the
    /// factory's line to the hangar. <paramref name="unlinked"/> declares a second factory first,
    /// on the hold-star but with no line to the hangar, so declaration order alone would pick it.
    /// <paramref name="holdToHangar"/> adds a line from the hold to the hangar, which nothing
    /// aboard should ever use, so that a draft can be asked to send ordinary stock down it.
    /// <paramref name="hangarBots"/> is how many whole bots the hangar holds, which every storage
    /// here, a full-sized one, holds as much of as the bot's own capacity.
    /// </summary>
    private static WorldBuilder Vessel(bool unlinked = false, bool holdToHangar = false, long hangarBots = 1_000)
    {
        var builder = new WorldBuilder()
            .Item(Ore)
            .Item(Alloy)
            .Item(Bot, holdCapacity: hangarBots * 1_000, bot: true)
            .Storage(Hold, StorageArchetype.FullHold, new ItemAmount(Ore, 100_000))
            .Storage(FactoryBuffer)
            .Storage(Hangar)
            .Storage(PadHold)
            .Schematic(MakeBot, new ItemAmount(Bot, 1_000), FacilityType.Factory, inputs: new ItemAmount(Ore, 10_000))
            .Schematic(Smelt, new ItemAmount(Alloy, 1_000), FacilityType.Factory, inputs: new ItemAmount(Ore, 2_000));

        if (unlinked)
        {
            builder
                .Storage(OtherBuffer)
                .Producer(Other, FacilityType.Factory, MakeBot, storage: OtherBuffer)
                .Transport(new ExecutorId("other_feed"), Hold, OtherBuffer, throughputPerTick: 10_000)
                .Transport(new ExecutorId("other_return"), OtherBuffer, Hold, throughputPerTick: 10_000);
        }

        if (holdToHangar)
        {
            builder.Transport(new ExecutorId("hold_hangar"), Hold, Hangar, throughputPerTick: 10_000);
        }

        return builder
            .Producer(Factory, FacilityType.Factory, MakeBot, storage: FactoryBuffer)
            .Producer(Pad, FacilityType.MissionDock, null, storage: PadHold, craftHold: 1_000, hangar: Hangar)
            .Transport(new ExecutorId("feed"), Hold, FactoryBuffer, throughputPerTick: 10_000)
            .Transport(new ExecutorId("factory_return"), FactoryBuffer, Hold, throughputPerTick: 10_000)
            .Transport(HangarLine, FactoryBuffer, Hangar, throughputPerTick: 10_000)
            .Transport(new ExecutorId("pad_feed"), Hold, PadHold, throughputPerTick: 10_000);
    }

    private static IEnumerable<DraftStep> MovesOf(PlanDraft draft, ItemId item) =>
        draft.Steps.Where(s => s.Work is DraftMove move && move.Item == item);

    [Test]
    public void ABotGoalToTheHangar_IsMadeInTheFactory_AndCarriedStraightThere()
    {
        var engine = Vessel().Engine();

        var draft = PlanDraftEditor.Create(new ItemAmount(Bot, 1_000), engine, destination: Hangar);

        Assert.That(draft.IsCommittable, Is.True, string.Join("; ", draft.Issues));
        var leg = MovesOf(draft, Bot).Single();
        Assert.That(leg.Work, Is.EqualTo(new DraftMove(Bot, 1_000, FactoryBuffer, Hangar)));
        Assert.That(leg.Executor, Is.EqualTo(HangarLine));
        Assert.That(
            MovesOf(draft, Bot).Any(s => s.Work is DraftMove move && (move.From == Hold || move.To == Hold)),
            Is.False, "a bot never visits the hold");
        Assert.That(
            draft.Steps.Single(s => s.Work is DraftProduce).Executor, Is.EqualTo(Factory));
    }

    [Test]
    public void ABotGoalToTheHold_IsAStructuralIssue_AndApprovalRefuses()
    {
        var engine = Vessel().Engine();

        var draft = PlanDraftEditor.Create(new ItemAmount(Bot, 1_000), engine);

        Assert.That(
            draft.Issues.Count(i => i.Kind == DraftIssueKind.BotNotAccepted && i.Item == Bot && i.Step is null),
            Is.EqualTo(1), "the goal itself");
        Assert.That(DraftIssueKind.BotNotAccepted.IsStructural(), Is.True);
        Assert.That(PlanDraftEditor.Approve(draft, engine), Is.InstanceOf<PlanApprovalRefused>());
    }

    [Test]
    public void AFactoryWithNoLineToTheHangar_IsSkipped_NotRankedLast()
    {
        // The unlinked factory is declared first and unoccupied, and the linked one is occupied by
        // a standing order. Selection prefers an unoccupied facility before it compares estimated
        // finishes, so a factory merely ranked last (an estimate of long.MaxValue) would still be
        // chosen here. It is skipped instead, because a bot made there could never reach the hangar.
        var engine = Vessel(unlinked: true).Engine();
        engine.Enqueue(new TaskScript(Array.Empty<Condition>(), new Produce(MakeBot, null)), Factory);

        var draft = PlanDraftEditor.Create(new ItemAmount(Bot, 1_000), engine, destination: Hangar);

        Assert.That(draft.Steps.Single(s => s.Work is DraftProduce).Executor, Is.EqualTo(Factory));
        Assert.That(draft.IsCommittable, Is.True, string.Join("; ", draft.Issues));
    }

    [Test]
    public void ADraftMovingAnOrdinaryItemIntoTheHangar_IsABotIssue_AndCannotCommit()
    {
        // Ruling T3-1: the hangar's refusal is worded as the hangar's in the draft too, as it is at
        // Enqueue and in a save, and never as a workpiece's, which the ore is not.
        var engine = Vessel(holdToHangar: true).Engine();

        var draft = PlanDraftEditor.Create(new ItemAmount(Ore, 1_000), engine, destination: Hangar);

        var leg = draft.Steps.Single(s => s.Work is DraftMove { Item: var item, To: var to } && item == Ore && to == Hangar);
        Assert.That(
            draft.Issues.Where(i => i.Kind == DraftIssueKind.BotNotAccepted && i.Item == Ore).Select(i => i.Step),
            Is.EquivalentTo(new DraftStepId?[] { leg.Id, null }), "the leg and the goal");
        Assert.That(draft.Issues.Any(i => i.Kind == DraftIssueKind.WorkpieceNotAccepted), Is.False);
        Assert.That(draft.IsCommittable, Is.False);
    }

    [Test]
    public void ABotGoal_TheHangarHasNoRoomLeftFor_IsHangarFull_AndCannotCommit()
    {
        // Ruling F-1: a hangar has no way out, so a bot ordered past its room would freeze at the
        // factory line's head for good. The hangar holds two; two orders bound for it speak for
        // both, though neither bot is made yet, and a third is refused at the order.
        var engine = Vessel(hangarBots: 2).Engine();
        var order = new OrderGoal(new ItemAmount(Bot, 1_000), Hangar);

        Assert.That(engine.Execute(order), Is.InstanceOf<CommandAccepted>(), "the first bot fits");
        Assert.That(engine.Execute(order), Is.InstanceOf<CommandAccepted>(), "the second fills the room exactly");

        var draft = PlanDraftEditor.Create(new ItemAmount(Bot, 1_000), engine, destination: Hangar);

        Assert.That(
            draft.Issues.Count(i => i.Kind == DraftIssueKind.HangarFull && i.Item == Bot && i.Step is null),
            Is.EqualTo(1), "the goal itself");
        Assert.That(DraftIssueKind.HangarFull.IsStructural(), Is.True);
        Assert.That(draft.IsCommittable, Is.False);
        Assert.That(PlanDraftEditor.Approve(draft, engine), Is.InstanceOf<PlanApprovalRefused>());
        Assert.That(engine.Execute(order), Is.InstanceOf<CommandRefused>());
        Assert.That(engine.Snapshot.Plans, Has.Count.EqualTo(2), "the refused order places no plan");
    }

    [Test]
    public void ABotsRoom_StaysSpokenFor_OnceItHasLanded()
    {
        // The two bots land and the room they were bound for becomes stock: the third is refused
        // the same, and nothing waits on the hangar line meanwhile.
        var engine = Vessel(hangarBots: 2).Engine();
        var order = new OrderGoal(new ItemAmount(Bot, 1_000), Hangar);
        engine.Execute(order);
        engine.Execute(order);

        for (var i = 0; i < 2_000 && engine.Available(Hangar, Bot) < 2_000; i++)
        {
            engine.Advance(1);
            Assert.That(
                engine.Snapshot.Transports.Single(t => t.Id == HangarLine).Status,
                Is.Not.EqualTo(ExecutorStatus.AllQueuedTasksBlocked), $"tick {engine.Snapshot.Tick}");
        }

        Assert.That(engine.Available(Hangar, Bot), Is.EqualTo(2_000), "both bots landed");
        var draft = PlanDraftEditor.Create(new ItemAmount(Bot, 1_000), engine, destination: Hangar);
        Assert.That(draft.Issues.Select(i => i.Kind), Does.Contain(DraftIssueKind.HangarFull));
    }

    [Test]
    public void AnAmendedBotOrder_IsNotToldItsOwnDeliveryHasTakenItsRoom()
    {
        // An amend plans against its old work as cut, and the cut takes back a delivery not yet
        // loaded. Read uncut, the plan's own bot would fill the room its replan is asking for.
        var engine = Vessel(hangarBots: 2).Engine();
        var order = new OrderGoal(new ItemAmount(Bot, 1_000), Hangar);
        engine.Execute(order);
        var second = (CommandAccepted)engine.Execute(order);

        Assert.That(engine.Execute(new AmendPlan(second.Plan!.Value, 1_000)), Is.InstanceOf<CommandAccepted>());
        Assert.That(engine.Execute(new AmendPlan(second.Plan!.Value, 2_000)), Is.InstanceOf<CommandRefused>(),
            "past the room is refused all the same");
    }

    [Test]
    public void ABotGoalWithRoomToSpare_CarriesNoHangarIssue()
    {
        var engine = Vessel(hangarBots: 2).Engine();

        var draft = PlanDraftEditor.Create(new ItemAmount(Bot, 2_000), engine, destination: Hangar);

        Assert.That(draft.IsCommittable, Is.True, string.Join("; ", draft.Issues));
        Assert.That(draft.Issues.Any(i => i.Kind == DraftIssueKind.HangarFull), Is.False);
        Assert.That(
            PlanDraftEditor.Create(new ItemAmount(Bot, 3_000), engine, destination: Hangar).Issues.Select(i => i.Kind),
            Does.Contain(DraftIssueKind.HangarFull), "one goal larger than the hangar is refused whole");
    }

    [Test]
    public void AnOrdinaryGoalWithADestination_StillGoesByTheHold()
    {
        var engine = Vessel().Engine();

        var draft = PlanDraftEditor.Create(new ItemAmount(Alloy, 1_000), engine, destination: PadHold);

        Assert.That(draft.IsCommittable, Is.True, string.Join("; ", draft.Issues));
        Assert.That(
            MovesOf(draft, Alloy).Select(s => s.Work),
            Is.EqualTo(new DraftWork[]
            {
                new DraftMove(Alloy, 1_000, FactoryBuffer, Hold),
                new DraftMove(Alloy, 1_000, Hold, PadHold),
            }));
    }
}
