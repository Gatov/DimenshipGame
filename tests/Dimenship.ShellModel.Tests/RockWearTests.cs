using Dimenship.Core.Content;
using Dimenship.Core.State;
using Dimenship.ShellModel.Demo;
using Dimenship.ShellModel.Missions;
using NUnit.Framework;

namespace Dimenship.ShellModel.Tests;

/// <summary>Rift mining animation spec, Decision 5: a worked rock is cut apart and collected away.</summary>
public class RockWearTests
{
    private static SiteWork RiftWork => SiteWork.Of(
        Vessel.Catalog.Stratum(new StratumId("shallow_rift"))!,
        Vessel.Catalog.Facility(new FacilityArchetypeId("mission_dock"))!.CraftHold);

    private const int AtOne = 1000, AtTwo = 500, AtFive = 200, Demo = 0;

    /// <summary>The drawn moment and the wear at <paramref name="milliTicks"/> into the Rift's work, as the feed asks for them.</summary>
    private static (TripMoment Moment, RockWear Wear) Frame(long milliTicks, int msPerTick)
    {
        var work = RiftWork;
        var kernel = new TripMoment(MissionPhase.Working, (int)(milliTicks / work.WorkTicks), 500);
        return PacedSortie.Frame(kernel, work, DemoTimelines.Rift(work), milliTicks, msPerTick);
    }

    /// <summary>A wear as one number that only rises: the sortie, then the stage, then the share of it.</summary>
    private static long Rank(RockWear wear) => (wear.Sortie * 10_000L) + ((int)wear.Stage * 1001L) + wear.StagePermille;

    [TestCase(Demo)]
    [TestCase(AtOne)]
    [TestCase(AtTwo)]
    [TestCase(AtFive)]
    public void TheWear_NeverGoesBack_OverEveryMomentOfTheWork(int msPerTick)
    {
        var previous = long.MinValue;

        for (var milliTicks = 0L; milliTicks < RiftWork.WorkTicks * 1000; milliTicks += 50)
        {
            var rank = Rank(Frame(milliTicks, msPerTick).Wear);
            Assert.That(rank, Is.GreaterThanOrEqualTo(previous), $"{milliTicks} milli-ticks at {msPerTick} ms a tick");
            previous = rank;
        }
    }

    [TestCase(Demo)]
    [TestCase(AtOne)]
    [TestCase(AtFive)]
    public void EverySortie_ShowsItsRock_Whole_Split_Shards_ThenGone(int msPerTick)
    {
        var work = RiftWork;

        for (var sortie = 0; sortie < work.Sorties; sortie++)
        {
            var seen = new HashSet<WearStage>();
            for (var milliTicks = (long)work.SlotStart(sortie) * work.WorkTicks;
                 milliTicks < (long)work.SlotStart(sortie + 1) * work.WorkTicks; milliTicks += 50)
            {
                var wear = Frame(milliTicks, msPerTick).Wear;
                Assert.That(wear.Sortie, Is.EqualTo(sortie));
                seen.Add(wear.Stage);
            }

            Assert.That(seen, Is.EquivalentTo(Enum.GetValues<WearStage>()), $"sortie {sortie} at {msPerTick} ms a tick");
        }
    }

    [TestCase(Demo)]
    [TestCase(AtOne)]
    [TestCase(AtFive)]
    public void TheRock_IsGone_FromTheTurnForHome_AndWhole_UntilTheFirstCutEnds(int msPerTick)
    {
        var work = RiftWork;
        var cutEnded = new bool[work.Sorties];

        for (var milliTicks = 0L; milliTicks < work.WorkTicks * 1000; milliTicks += 50)
        {
            var (moment, wear) = Frame(milliTicks, msPerTick);
            var (where, doing) = DemoTimelines.Rift(work).BotAt(moment.PhasePermille);
            var homeward = doing == TimelineEventKind.Unload || (doing == TimelineEventKind.Fly && where.To == "dock");

            Assert.That(wear.Stage == WearStage.Gone, Is.EqualTo(homeward), $"{milliTicks} milli-ticks, {doing} to {where.To}");

            if (doing == TimelineEventKind.Collect)
            {
                cutEnded[wear.Sortie] = true;
            }

            if (!cutEnded[wear.Sortie] && doing != TimelineEventKind.Cut)
            {
                Assert.That(wear.Stage, Is.EqualTo(WearStage.Whole), $"{milliTicks} milli-ticks, before the first cut ends");
            }
        }
    }

    [Test]
    public void ASortieLoopingItsWork_FindsTheRockInPieces_OnItsSecondPass()
    {
        // At one tick a second a sortie is 40 s: three out, three back and 34 s of the four-second loop.
        var work = RiftWork;
        var secondCut = (long)work.SlotStart(1) * work.WorkTicks + PacedSortie.OutboundMs + PacedSortie.WorkLoopMs + 100;

        var (moment, wear) = Frame(secondCut, AtOne);

        Assert.That(DemoTimelines.Rift(work).BotAt(moment.PhasePermille).Doing, Is.EqualTo(TimelineEventKind.Cut));
        Assert.That(wear.Stage, Is.EqualTo(WearStage.Split));
    }

    [Test]
    public void EarlierSortiesRocks_AreGone_AndLaterOnesWhole()
    {
        var wear = new RockWear(2, WearStage.Split, 400);

        Assert.That(wear.Of(0).Stage, Is.EqualTo(WearStage.Gone));
        Assert.That(wear.Of(1).Stage, Is.EqualTo(WearStage.Gone));
        Assert.That(wear.Of(2), Is.EqualTo((WearStage.Split, 400)));
        Assert.That(wear.Of(3).Stage, Is.EqualTo(WearStage.Whole));
    }

    [TestCase(MissionPhase.Preparing, WearStage.Whole)]
    [TestCase(MissionPhase.Outbound, WearStage.Whole)]
    [TestCase(MissionPhase.Inbound, WearStage.Gone)]
    [TestCase(MissionPhase.Unloading, WearStage.Gone)]
    [TestCase(MissionPhase.Delivered, WearStage.Gone)]
    public void OutsideTheWork_EveryWorkedRock_IsWholeBeforeAndGoneAfter(MissionPhase phase, WearStage expected)
    {
        var work = RiftWork;
        var wear = RockWear.At(new TripMoment(phase, 500, 500), work, DemoTimelines.Rift(work));

        for (var sortie = 0; sortie < work.Sorties; sortie++)
        {
            Assert.That(wear.Of(sortie).Stage, Is.EqualTo(expected), $"sortie {sortie}");
        }
    }

    [Test]
    public void TheArchive_HasNoRocksToWear()
    {
        var work = SiteWork.Of(Vessel.Catalog.Stratum(new StratumId("native_archive"))!, craftHold: null);
        var timeline = DemoTimelines.Archive(ArchiveRetrieval.Walk(ArchiveRetrieval.Preset));

        Assert.That(RockWear.At(new TripMoment(MissionPhase.Working, 500, 500), work, timeline), Is.EqualTo(RockWear.Untouched));
        Assert.That(RockWear.Worked(timeline), Is.Empty);
    }

    [Test]
    public void TheRocksWorked_AreTheRiftsRockK_ForSortieK()
    {
        var work = RiftWork;
        var worked = RockWear.Worked(DemoTimelines.Rift(work));

        Assert.That(worked, Has.Count.EqualTo(work.Sorties));
        for (var k = 0; k < work.Sorties; k++)
        {
            Assert.That(worked[$"rock_{k + 1}"], Is.EqualTo(k));
        }
    }
}
