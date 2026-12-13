using Dimenship.Core.Content;
using Dimenship.Core.State;
using Dimenship.ShellModel.Demo;
using Dimenship.ShellModel.Missions;
using NUnit.Framework;

namespace Dimenship.ShellModel.Tests;

public class PacedSortieTests
{
    /// <summary>The shipped Rift's work under the shipped dock's hold: four sorties of 40 ticks.</summary>
    private static SiteWork RiftWork => SiteWork.Of(
        Vessel.Catalog.Stratum(new StratumId("shallow_rift"))!,
        Vessel.Catalog.Facility(new FacilityArchetypeId("mission_dock"))!.CraftHold);

    private static SiteWork ArchiveWork => SiteWork.Of(Vessel.Catalog.Stratum(new StratumId("native_archive"))!, craftHold: null);

    private const int AtOne = 1000, AtFive = 200, AtThirty = 33;

    private static TripMoment Working(int permille) => new(MissionPhase.Working, permille, 500);

    private static TimelineEvent Sortie0(MissionTimeline timeline, TimelineEventKind kind, int nth = 0) =>
        timeline.Bot.Where(e => e.Kind == kind && e.End <= RiftWork.SlotStart(1)).ElementAt(nth);

    private static void AssertInside(TripMoment drawn, int start, int end) =>
        Assert.That(drawn.PhasePermille, Is.InRange(start, end - 1));

    [TestCase(MissionPhase.Outbound)]
    [TestCase(MissionPhase.Inbound)]
    [TestCase(MissionPhase.Preparing)]
    public void OutsideWorking_TheKernelsMomentIsDrawn(MissionPhase phase)
    {
        var work = RiftWork;
        var kernel = new TripMoment(phase, 400, 300);

        var drawn = PacedSortie.Moment(kernel, work, DemoTimelines.Rift(work), 1500, AtOne);

        Assert.That(drawn, Is.EqualTo(kernel));
    }

    [Test]
    public void AtTheArchive_TheKernelsMomentIsDrawn()
    {
        var work = ArchiveWork;
        var kernel = Working(400);

        var drawn = PacedSortie.Moment(kernel, work, DemoTimelines.Archive(ArchiveRetrieval.Walk(ArchiveRetrieval.Preset)), 1500, AtOne);

        Assert.That(work.Sorties, Is.Zero);
        Assert.That(drawn, Is.EqualTo(kernel));
    }

    [Test]
    public void WhilePaused_TheKernelsMomentIsDrawn()
    {
        var work = RiftWork;
        var kernel = Working(100);

        Assert.That(PacedSortie.Moment(kernel, work, DemoTimelines.Rift(work), 1500, msPerTick: 0), Is.EqualTo(kernel));
    }

    [Test]
    public void AtTheStartOfASortie_TheDroneFliesOut()
    {
        var work = RiftWork;
        var timeline = DemoTimelines.Rift(work);
        var fly = Sortie0(timeline, TimelineEventKind.Fly);

        var drawn = PacedSortie.Moment(Working(5), work, timeline, 1500, AtOne);

        AssertInside(drawn, fly.Start, fly.End);
        // Half the three seconds out is half the flight.
        Assert.That(drawn.PhasePermille, Is.EqualTo(fly.Start + ((fly.End - fly.Start) / 2)).Within(1));
        Assert.That(drawn.Phase, Is.EqualTo(MissionPhase.Working));
        Assert.That(drawn.TripPermille, Is.EqualTo(500));
    }

    [Test]
    public void MidSortie_TheDroneLoopsOverItsWork()
    {
        var work = RiftWork;
        var timeline = DemoTimelines.Rift(work);
        var cut = Sortie0(timeline, TimelineEventKind.Cut);
        var collect = Sortie0(timeline, TimelineEventKind.Collect);

        var first = PacedSortie.Moment(Working(125), work, timeline, 10000, AtOne);
        var second = PacedSortie.Moment(Working(125), work, timeline, 14000, AtOne);

        AssertInside(first, cut.Start, collect.End);
        Assert.That(second, Is.EqualTo(first));
    }

    [Test]
    public void InTheLastSecondsOfASortie_TheDroneReturnsAndUnloads()
    {
        var work = RiftWork;
        var timeline = DemoTimelines.Rift(work);
        var back = Sortie0(timeline, TimelineEventKind.Fly, nth: 1);
        var unload = Sortie0(timeline, TimelineEventKind.Unload);

        // Nine permille from the slot's end is 1440 ms of the 160-tick work at one tick a second.
        var drawn = PacedSortie.Moment(Working(work.SlotStart(1) - 9), work, timeline, 30000, AtOne);

        AssertInside(drawn, back.Start, unload.End);
    }

    [Test]
    public void AFeedShownInTheLastSecondsOfASortie_ReturnsAtOnce_AndNeverFliesOutFromTheDock()
    {
        var work = RiftWork;
        var timeline = DemoTimelines.Rift(work);
        var back = Sortie0(timeline, TimelineEventKind.Fly, nth: 1);
        var unload = Sortie0(timeline, TimelineEventKind.Unload);

        // The caller's milliseconds are zero (first sight of the sortie) with 1440 ms left in the slot.
        var drawn = PacedSortie.Moment(Working(work.SlotStart(1) - 9), work, DemoTimelines.Rift(work), msInSortie: 0, AtOne);

        AssertInside(drawn, back.Start, unload.End);
    }

    [Test]
    public void AtThirtyTimes_ASortieTooShortToPace_IsTheKernelsMoment()
    {
        var work = RiftWork;

        foreach (var permille in new[] { 5, 125, 240 })
        {
            var kernel = Working(permille);
            Assert.That(PacedSortie.Moment(kernel, work, DemoTimelines.Rift(work), 1500, AtThirty), Is.EqualTo(kernel));
        }
    }

    [Test]
    public void TheDrawnMoment_NeverLeavesTheKernelsSortie()
    {
        var work = RiftWork;
        var timeline = DemoTimelines.Rift(work);

        foreach (var msPerTick in new[] { AtOne, AtFive })
        {
            for (var permille = 0; permille <= 1000; permille++)
            {
                for (var ms = 0L; ms <= 60000; ms += 500)
                {
                    var drawn = PacedSortie.Moment(Working(permille), work, timeline, ms, msPerTick);
                    Assert.That(work.SortieAt(drawn.PhasePermille), Is.EqualTo(work.SortieAt(permille)),
                        $"permille {permille}, {ms} ms, {msPerTick} ms a tick");
                }
            }
        }
    }
}
