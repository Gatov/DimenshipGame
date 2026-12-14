using Dimenship.Core.Planning.Draft;
using Dimenship.Core.Presentation;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using NUnit.Framework;

namespace Dimenship.ShellModel.Tests;

/// <summary>
/// Ruling F-1 on the shipped vessel: the hangar holds six bots and has no way out but a launch,
/// which holds its own return's room. A seventh bot, counting any away, is refused at the order,
/// as ASSEMBLE places it, and is never made to wait at the head of the factory's line, where it
/// froze every later bot of either kind behind it for good.
/// </summary>
public class HangarFullTests
{
    private static readonly ItemId ExtractionBot = new("extraction_bot");
    private static readonly ItemId EvidenceBot = new("evidence_bot");
    private static readonly ExecutorId FactoryAHangar = new("factory_a_hangar");

    private static CommandResult Assemble(Vessel vessel, ItemId bot) =>
        vessel.Engine.Execute(RecipeOrder.For(Vessel.Catalog, Vessel.Scenario, bot)!.Order);

    [Test]
    public void TheSeventhBot_CountingOneAway_IsRefusedAtTheOrder_AndNoBeltFreezes()
    {
        var vessel = new Vessel();
        vessel.LaunchToTheArchive();
        for (var i = 0; i < 4; i++)
        {
            vessel.PutInHangar(ExtractionBot);
        }

        // One away and four aboard: the sixth fits, which is an order that fits going through as
        // it always did.
        Assert.That(Assemble(vessel, ExtractionBot), Is.InstanceOf<CommandAccepted>(), "the sixth bot");

        // The seventh, of either kind, is refused while the sixth is still being made.
        foreach (var bot in new[] { ExtractionBot, EvidenceBot })
        {
            var refused = Assemble(vessel, bot);
            Assert.That(refused, Is.InstanceOf<CommandRefused>(), bot.Value);
            Assert.That(((CommandRefused)refused).Issues.Select(i => i.Kind), Does.Contain(DraftIssueKind.HangarFull));
        }

        Assert.That(vessel.PlanCount, Is.EqualTo(1), "a refused order places no plan");

        // The sixth bot lands and the craft comes home: six bots in the hangar, nothing waiting on
        // the line at any tick, and the seventh still refused.
        for (var i = 0; i < 3_000 && !(vessel.Engine.Available(Vessel.Hangar, ExtractionBot) == 5_000
                 && vessel.Engine.Snapshot.Missions.All(m => m.Phase == MissionPhase.Delivered)); i++)
        {
            vessel.Engine.Advance(1);
            Assert.That(
                vessel.Engine.Snapshot.Transports.Single(t => t.Id == FactoryAHangar).Status,
                Is.Not.EqualTo(ExecutorStatus.AllQueuedTasksBlocked), $"tick {vessel.Engine.Snapshot.Tick}");
        }

        Assert.That(vessel.Engine.Available(Vessel.Hangar, ExtractionBot), Is.EqualTo(5_000));
        Assert.That(vessel.Engine.Available(Vessel.Hangar, EvidenceBot), Is.EqualTo(1_000), "the craft's bot came home");
        Assert.That(Assemble(vessel, EvidenceBot), Is.InstanceOf<CommandRefused>());
        Assert.That(vessel.PlanCount, Is.EqualTo(1));
    }
}
