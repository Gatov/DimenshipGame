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
    /// </summary>
    private static WorldBuilder Vessel(bool unlinked = false)
    {
        var builder = new WorldBuilder()
            .Item(Ore)
            .Item(Alloy)
            .Item(Bot, bot: true)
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
        // The unlinked factory is declared first and free, and the linked one has work queued, so
        // ranking by estimated finish alone would pick the unlinked one. It is skipped instead,
        // because a bot made there could never reach the hangar.
        var engine = Vessel(unlinked: true).Engine();
        engine.Enqueue(new TaskScript(Array.Empty<Condition>(), new Produce(MakeBot, 5)), Factory);

        var draft = PlanDraftEditor.Create(new ItemAmount(Bot, 1_000), engine, destination: Hangar);

        Assert.That(draft.Steps.Single(s => s.Work is DraftProduce).Executor, Is.EqualTo(Factory));
        Assert.That(draft.IsCommittable, Is.True, string.Join("; ", draft.Issues));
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
