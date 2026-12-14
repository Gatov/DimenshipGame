using Dimenship.Core.Content;
using Dimenship.Core.Simulation;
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

    private static SiteWork DayBehindWork => SiteWork.Of(Vessel.Catalog.Stratum(new StratumId("native_day_behind"))!, craftHold: null);

    private const int AtOne = 1000, AtFive = 200, AtThirty = 33;

    private static TripMoment Working(int permille) => new(MissionPhase.Working, permille, 500);

    /// <summary>
    /// The kernel's moment <paramref name="milliTicks"/> into the Rift's work, and the reading it is
    /// rounded from, as <see cref="TripClock"/> gives the pair. At one tick a second a milli-tick is a
    /// real millisecond.
    /// </summary>
    private static (TripMoment Kernel, long MilliTicks) At(long milliTicks) =>
        (Working((int)(milliTicks / RiftWork.WorkTicks)), milliTicks);

    private static TripMoment Drawn(long milliTicks, int msPerTick)
    {
        var (kernel, at) = At(milliTicks);
        return PacedSortie.Moment(kernel, RiftWork, DemoTimelines.Rift(RiftWork), at, msPerTick);
    }

    private static TimelineEvent Sortie0(MissionTimeline timeline, TimelineEventKind kind, int nth = 0) =>
        InSortie(timeline, 0, kind, nth);

    private static TimelineEvent InSortie(MissionTimeline timeline, int sortie, TimelineEventKind kind, int nth = 0) =>
        timeline.Bot.Where(e => e.Kind == kind && e.Start >= RiftWork.RoundStart(sortie) && e.End <= RiftWork.RoundStart(sortie + 1)).ElementAt(nth);

    private static void AssertInside(TripMoment drawn, int start, int end) =>
        Assert.That(drawn.PhasePermille, Is.InRange(start, end - 1));

    [TestCase(MissionPhase.Outbound)]
    [TestCase(MissionPhase.Inbound)]
    [TestCase(MissionPhase.Preparing)]
    public void OutsideWorking_TheKernelsMomentIsDrawn(MissionPhase phase)
    {
        var work = RiftWork;
        var kernel = new TripMoment(phase, 400, 300);

        var drawn = PacedSortie.Moment(kernel, work, DemoTimelines.Rift(work), 64000, AtOne);

        Assert.That(drawn, Is.EqualTo(kernel));
    }

    [Test]
    public void AtTheDayBehind_TheKernelsMomentIsDrawn()
    {
        var work = DayBehindWork;
        var kernel = Working(400);

        var drawn = PacedSortie.Moment(kernel, work, DemoTimelines.DayBehind(CorridorWatch.Walk(CorridorWatch.Preset)), 1500, AtOne);

        Assert.That(work.Sorties, Is.Zero);
        Assert.That(drawn, Is.EqualTo(kernel));
    }

    [Test]
    public void WithNoRealTimeATick_AsInADemoShell_TheKernelsMomentIsDrawn()
    {
        var (kernel, at) = At(16000);

        Assert.That(PacedSortie.Moment(kernel, RiftWork, DemoTimelines.Rift(RiftWork), at, msPerTick: 0), Is.EqualTo(kernel));
    }

    [Test]
    public void AtTheStartOfASortie_TheDroneFliesOut()
    {
        var work = RiftWork;
        var timeline = DemoTimelines.Rift(work);
        var fly = Sortie0(timeline, TimelineEventKind.Fly);

        var drawn = Drawn(1500, AtOne);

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

        // Ten and fourteen seconds into the sortie are one loop apart.
        var first = Drawn(10000, AtOne);
        var second = Drawn(14000, AtOne);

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

        // 1440 ms from the end of the first 40-tick slot, at one tick a second.
        var drawn = Drawn((work.RoundStart(1) * work.WorkTicks) - 1440, AtOne);

        AssertInside(drawn, back.Start, unload.End);
    }

    /// <summary>
    /// The drone's real time in a sortie is the kernel's time in its slot at the clock's speed, read
    /// off a real trip through <see cref="TripClock"/>: so a moment first seen mid-sortie (a feed
    /// featured again, a clock resumed, a speed changed) is drawn where a viewer who watched the
    /// sortie from its start would have it by then, three seconds out, then a four-second loop, then
    /// home in the slot's last three seconds.
    /// </summary>
    [TestCase(AtOne)]
    [TestCase(AtFive)]
    public void AMomentMidSortie_IsDrawnWhereWatchingTheSortieFromItsStartWouldHaveIt(int msPerTick)
    {
        var vessel = new Vessel();
        Missions.LaunchFromDockB(vessel);
        var site = Vessel.Catalog.Stratum(Missions.Rift)!;
        while (vessel.Engine.Snapshot.Missions.Single().Phase != MissionPhase.Working)
            vessel.Engine.Advance(1);

        var mission = vessel.Engine.Snapshot.Missions.Single();
        var work = mission.Work;
        var timeline = DemoTimelines.Rift(work);
        var workStart = mission.PhaseEndsAtTick!.Value - work.WorkTicks;
        const int Sortie = 1;
        var slotMs = (work.RoundStart(Sortie + 1) - work.RoundStart(Sortie)) * work.WorkTicks * msPerTick / 1000;

        // What the viewer sees after watching the sortie for watchedMs, a frame at a time.
        TripMoment Seen(long watchedMs)
        {
            var milliTicks = (work.RoundStart(Sortie) * work.WorkTicks) + (watchedMs * 1000 / msPerTick);
            var (tick, sub) = (workStart + (milliTicks / 1000), (int)(milliTicks % 1000));
            var kernel = TripClock.Of(mission, site, tick, sub)!;
            return PacedSortie.Moment(kernel, work, timeline, TripClock.PhaseMilliTicks(mission, site, tick, sub)!.Value, msPerTick);
        }

        static int Halfway(TimelineEvent from, TimelineEvent to) => from.Start + ((to.End - from.Start) / 2);

        var fly = InSortie(timeline, Sortie, TimelineEventKind.Fly);
        var cut = InSortie(timeline, Sortie, TimelineEventKind.Cut);
        var collect = InSortie(timeline, Sortie, TimelineEventKind.Collect);
        var back = InSortie(timeline, Sortie, TimelineEventKind.Fly, nth: 1);
        var unload = InSortie(timeline, Sortie, TimelineEventKind.Unload);

        Assert.That(Seen(PacedSortie.OutboundMs / 2).PhasePermille, Is.EqualTo(Halfway(fly, fly)).Within(1));
        // Halfway through the last loop that ends before the way home.
        var loops = Math.Max(1, (slotMs - PacedSortie.OutboundMs - PacedSortie.ReturnMs) / PacedSortie.WorkLoopMs);
        Assert.That(Seen(PacedSortie.OutboundMs + ((loops - 1) * PacedSortie.WorkLoopMs) + (PacedSortie.WorkLoopMs / 2)).PhasePermille,
            Is.EqualTo(Halfway(cut, collect)).Within(1));
        Assert.That(Seen(slotMs - (PacedSortie.ReturnMs / 2)).PhasePermille, Is.EqualTo(Halfway(back, unload)).Within(1));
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

    /// <summary>
    /// A crew of two on the shipped Rift: two rounds of 40 ticks. The round is paced, not a lane, and
    /// every lane shares its shares, so one drawn permille stays in the kernel's round and moves both
    /// miners through the same step. At ×5 a round is eight real seconds and is paced; at ×30 it is
    /// not, and the kernel's moment is drawn.
    /// </summary>
    [TestCase(AtFive)]
    [TestCase(AtThirty)]
    public void PacedTwoBots_StayInTheirRoundSlot(int msPerTick)
    {
        var work = SiteWork.Of(
            Vessel.Catalog.Stratum(new StratumId("shallow_rift"))!,
            Vessel.Catalog.Facility(new FacilityArchetypeId("mission_dock"))!.CraftHold,
            bots: 2);
        var timeline = DemoTimelines.Rift(work);
        Assert.That(work.Rounds, Is.EqualTo(2));
        Assert.That(timeline.Lanes, Has.Count.EqualTo(2));

        var paced = 0;
        for (var milliTicks = 0L; milliTicks < work.WorkTicks * 1000; milliTicks += 100)
        {
            var kernel = Working((int)(milliTicks / work.WorkTicks));
            var drawn = PacedSortie.Moment(kernel, work, timeline, milliTicks, msPerTick);
            var name = $"{milliTicks} milli-ticks, {msPerTick} ms a tick";

            Assert.That(work.RoundAt(drawn.PhasePermille), Is.EqualTo(work.RoundAt(kernel.PhasePermille)), name);
            var lead = timeline.LaneAt(0, drawn.PhasePermille)!.Value;
            Assert.That(timeline.LaneAt(1, drawn.PhasePermille)!.Value.Doing, Is.EqualTo(lead.Doing), $"{name}: both miners on one step");
            if (drawn != kernel)
                paced++;
        }

        Assert.That(paced > 0, Is.EqualTo(msPerTick == AtFive), "paced at ×5, the kernel's moment at ×30");
    }

    /// <summary>
    /// Three sorties for two bots: two rounds of 40 ticks, the second flown by the first bot alone.
    /// Paced at ×5, the first lane is drawn inside the last round's slot and the second lane is
    /// aboard throughout it, so pacing never brings a bot out for a round it does not fly.
    /// </summary>
    [Test]
    public void PacedThreeSortiesTwoBots_TheSecondLaneIsAboardInTheLastRound_WhileTheFirstIsPaced()
    {
        var work = new SiteWork(80, 3, 20000, new ItemId("matter_mix"), 60000, Bots: 2);
        var timeline = DemoTimelines.Rift(work);
        Assert.That(work.Rounds, Is.EqualTo(2));
        var (lastStart, lastEnd) = (work.RoundStart(1), work.RoundStart(2));

        var paced = 0;
        for (var milliTicks = lastStart * work.WorkTicks; milliTicks < work.WorkTicks * 1000; milliTicks += 100)
        {
            var kernel = Working((int)(milliTicks / work.WorkTicks));
            var drawn = PacedSortie.Moment(kernel, work, timeline, milliTicks, AtFive);
            var name = $"{milliTicks} milli-ticks";

            Assert.That(drawn.PhasePermille, Is.InRange(lastStart, lastEnd - 1), $"{name}: inside the last round's slot");
            Assert.That(timeline.LaneAt(0, drawn.PhasePermille), Is.Not.Null, $"{name}: the first bot flies the last round");
            Assert.That(timeline.LaneAt(1, drawn.PhasePermille), Is.Null, $"{name}: the second bot is aboard");
            if (drawn != kernel)
                paced++;
        }

        Assert.That(paced, Is.GreaterThan(0), "the last round is paced at ×5");
    }

    [Test]
    public void TheDrawnMoment_NeverLeavesTheKernelsSortie()
    {
        var work = RiftWork;
        var timeline = DemoTimelines.Rift(work);

        foreach (var msPerTick in new[] { AtOne, AtFive })
        {
            // Every milli-tick of the work, in steps of a tenth of a tick: each lies in the permille the
            // kernel rounds it to, so the pair is one the trip clock gives.
            for (var milliTicks = 0L; milliTicks <= work.WorkTicks * 1000; milliTicks += 100)
            {
                var (kernel, at) = At(milliTicks);
                var drawn = PacedSortie.Moment(kernel, work, timeline, at, msPerTick);
                Assert.That(work.RoundAt(drawn.PhasePermille), Is.EqualTo(work.RoundAt(kernel.PhasePermille)),
                    $"{milliTicks} milli-ticks, {msPerTick} ms a tick");
            }
        }
    }
}
