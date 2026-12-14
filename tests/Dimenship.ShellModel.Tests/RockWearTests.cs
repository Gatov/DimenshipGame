using Dimenship.Core.Content;
using Dimenship.Core.State;
using Dimenship.ShellModel.Demo;
using Dimenship.ShellModel.Missions;
using NUnit.Framework;

namespace Dimenship.ShellModel.Tests;

/// <summary>Rift mining animation spec, Decision 5: a worked rock is cut apart and collected away.</summary>
public class RockWearTests
{
    private static SiteWork RiftWork => RiftWorkFor(bots: 1);

    private static SiteWork RiftWorkFor(int bots) => SiteWork.Of(
        Vessel.Catalog.Stratum(new StratumId("shallow_rift"))!,
        Vessel.Catalog.Facility(new FacilityArchetypeId("mission_dock"))!.CraftHold,
        bots);

    private const int AtOne = 1000, AtTwo = 500, AtFive = 200, Demo = 0;

    /// <summary>The drawn moment and the wear at <paramref name="milliTicks"/> into the Rift's work, as the feed asks for them.</summary>
    private static (TripMoment Moment, RockWear Wear) Frame(long milliTicks, int msPerTick)
    {
        var work = RiftWork;
        var kernel = new TripMoment(MissionPhase.Working, (int)(milliTicks / work.WorkTicks), 500);
        return PacedSortie.Frame(kernel, work, DemoTimelines.Rift(work), milliTicks, msPerTick);
    }

    /// <summary>A wear as one number that only rises: the round (one bot's sortie), then the stage, then the share of it.</summary>
    private static long Rank(RockWear wear) => (wear.Round * 10_000L) + ((int)wear.Stage * 1001L) + wear.StagePermille;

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
            for (var milliTicks = (long)work.RoundStart(sortie) * work.WorkTicks;
                 milliTicks < (long)work.RoundStart(sortie + 1) * work.WorkTicks; milliTicks += 50)
            {
                var wear = Frame(milliTicks, msPerTick).Wear;
                Assert.That(wear.Round, Is.EqualTo(sortie));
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
                cutEnded[wear.Round] = true;
            }

            if (!cutEnded[wear.Round] && doing != TimelineEventKind.Cut)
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
        var secondCut = (long)work.RoundStart(1) * work.WorkTicks + PacedSortie.OutboundMs + PacedSortie.WorkLoopMs + 100;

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
    public void TheDayBehind_HasNoRocksToWear()
    {
        var work = SiteWork.Of(Vessel.Catalog.Stratum(new StratumId("native_day_behind"))!, craftHold: null);
        var timeline = DemoTimelines.DayBehind(CorridorWatch.Walk(CorridorWatch.Preset));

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
    /// <summary>
    /// A crew's lanes are on one step at once, so a round's rocks wear together: two miners collecting
    /// side by side see both their rocks in pieces, the next round's still whole, and once the next
    /// round is under way both of the first round's gone.
    /// </summary>
    [Test]
    public void ACrewsRound_WearsItsRocksTogether()
    {
        var work = RiftWorkFor(bots: 2);
        var timeline = DemoTimelines.Rift(work);
        var collecting = timeline.Bot.First(e => e.Kind == TimelineEventKind.Collect);

        var during = RockWear.At(new TripMoment(MissionPhase.Working, collecting.Start + 1, 500), work, timeline);

        Assert.That(during.Of(0), Is.EqualTo(during.Of(1)));
        Assert.That(during.Of(0).Stage, Is.Not.EqualTo(WearStage.Whole));
        Assert.That(during.Of(2).Stage, Is.EqualTo(WearStage.Whole));

        var next = RockWear.At(new TripMoment(MissionPhase.Working, work.RoundStart(1), 500), work, timeline);

        Assert.That(next.Of(0).Stage, Is.EqualTo(WearStage.Gone));
        Assert.That(next.Of(1).Stage, Is.EqualTo(WearStage.Gone));
        Assert.That(next.Of(2).Stage, Is.EqualTo(WearStage.Whole));
    }

    /// <summary>
    /// A crew's rocks are numbered across its lanes as one bot's would be: the second miner's first
    /// rock is sortie 1's, not a second sortie 0, so its wear is read from the round it is cut in.
    /// </summary>
    [Test]
    public void TheRocksACrewWorks_AreNumberedAcrossItsLanes()
    {
        var work = RiftWorkFor(bots: 2);
        var worked = RockWear.Worked(DemoTimelines.Rift(work));

        Assert.That(worked, Has.Count.EqualTo(work.Sorties));
        for (var k = 0; k < work.Sorties; k++)
        {
            Assert.That(worked[$"rock_{k + 1}"], Is.EqualTo(k));
        }
    }
}
