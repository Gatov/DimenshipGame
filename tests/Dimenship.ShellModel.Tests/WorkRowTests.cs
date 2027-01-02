using Dimenship.Core.Content;
using Dimenship.Core.Simulation;
using Dimenship.Core.Tests.Content;
using NUnit.Framework;

namespace Dimenship.ShellModel.Tests;

/// <summary>Which facility's card has a chart of its work, and what the row beside it reads.</summary>
public class WorkRowTests
{
    private const string Makes = "MAKES VOID DUST";

    private static ExecutorState Of(WorldSnapshot snapshot, ExecutorId id) => snapshot.Executor(id)!;

    private static WorkRow Row(WorldSnapshot snapshot, ExecutorId id) =>
        WorkRow.Of(snapshot, Of(snapshot, id), id == DefaultVessel.Extractor01 ? Makes : string.Empty);

    [Test]
    public void AReactorAFactoryAndTheCollector_HaveTheKernelsBars_AndARowThatSaysNothingWithNoOrders()
    {
        var vessel = new Vessel();
        vessel.Engine.Advance(25);
        var snapshot = vessel.Engine.Snapshot;

        foreach (var id in new[] { DefaultVessel.Extractor01, DefaultVessel.ReactorA, DefaultVessel.FactoryA })
        {
            var row = Row(snapshot, id);

            Assert.That(row.Bars, Is.SameAs(Of(snapshot, id).History.Bars), $"{id}: the bars are the kernel's and nothing is worked out again");
            Assert.That(row.Bars, Has.Count.EqualTo(3), $"{id}: twenty-five ticks are three buckets");
            Assert.That(row.Words, Is.Empty, $"{id}: the buffer's percent and what a source makes gave way to the chart");
        }

        Assert.That(Row(snapshot, DefaultVessel.Extractor01).Bars, Is.All.EqualTo(new WorkBar(1000, 0)), "the collector never stops");
    }

    [Test]
    public void ARoomWithAnOrder_SaysHowManyBesideItsChart()
    {
        var vessel = new Vessel();
        Assert.That(vessel.Engine.Execute(new PlaceOrder(Vessel.PlanABot(vessel.Engine, new ItemId("hauler")))), Is.InstanceOf<CommandAccepted>());
        var snapshot = vessel.Engine.Snapshot;

        var row = Row(snapshot, DefaultVessel.FactoryA);

        Assert.That(row.Words, Is.EqualTo("1 ORDERED"));
        Assert.That(row.Bars, Is.Not.Null);
    }

    [Test]
    public void ALaunchPad_AndASlotNotBuiltYet_HaveNoChart_AndReadTheirBuffer()
    {
        var vessel = new Vessel();
        vessel.Commission(DefaultVessel.DockA);
        vessel.Engine.Advance(25);
        var snapshot = vessel.Engine.Snapshot;

        Assert.That(Of(snapshot, DefaultVessel.DockA).Built, Is.True);
        Assert.That(Row(snapshot, DefaultVessel.DockA), Is.EqualTo(new WorkRow("BUF 0%", null)), "a pad's usage is its trips");
        Assert.That(Of(snapshot, DefaultVessel.FactoryB).Built, Is.False);
        Assert.That(Row(snapshot, DefaultVessel.FactoryB), Is.EqualTo(new WorkRow("BUF 0%", null)), "nothing is recorded of a facility before it is built");
    }

    [Test]
    public void ASourceWithNoChart_StillSaysWhatItMakes()
    {
        var snapshot = new Vessel().Engine.Snapshot;
        var unbuilt = Of(snapshot, DefaultVessel.Extractor01) with { Built = false };

        Assert.That(WorkRow.Of(snapshot, unbuilt, Makes), Is.EqualTo(new WorkRow("MAKES VOID DUST · BUF 0%", null)));
    }

    [Test]
    public void ABufferTheSnapshotDoesNotCarry_IsSaid_AndNoChartIsDrawnOverIt()
    {
        var vessel = new Vessel();
        Assert.That(vessel.Engine.Execute(new PlaceOrder(Vessel.PlanABot(vessel.Engine, new ItemId("hauler")))), Is.InstanceOf<CommandAccepted>());
        var snapshot = vessel.Engine.Snapshot;
        var without = snapshot with { Storages = snapshot.Storages.Where(s => s.Id != DefaultVessel.FactoryABuffer && s.Id != DefaultVessel.ExtractorBuffer).ToList() };

        Assert.That(Row(without, DefaultVessel.FactoryA), Is.EqualTo(new WorkRow("1 ORDERED · BUFFER ABSENT", null)));
        Assert.That(Row(without, DefaultVessel.Extractor01), Is.EqualTo(new WorkRow("MAKES VOID DUST · BUFFER ABSENT", null)));
    }

    [Test]
    public void EveryKindOfFacility_IsDecided_AndAFullChartIsSixtyBars()
    {
        var built = new Vessel().Engine.Snapshot.Executors.First(e => e.Built);
        var charted = Enum.GetValues<FacilityType>().Where(type => WorkRow.HasChart(built with { Type = type }));

        Assert.That(charted, Is.EqualTo(new[] { FacilityType.Extractor, FacilityType.MatterReactor, FacilityType.Factory }));
        Assert.That(Enum.GetValues<FacilityType>(), Has.Length.EqualTo(4), "a new kind of facility is given a chart or refused one here");
        Assert.That(WorkRow.FullChart, Is.EqualTo(60));
    }
}
