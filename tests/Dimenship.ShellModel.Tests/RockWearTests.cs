using Dimenship.Core.Content;
using Dimenship.Core.State;
using Dimenship.ShellModel.Demo;
using Dimenship.ShellModel.Missions;
using NUnit.Framework;

namespace Dimenship.ShellModel.Tests;

/// <summary>
/// Rift mining animation spec, Decision 5, and mining bot programs spec, Decision 9: a rock is cut apart and collected
/// away when the run cuts it, whichever bot and whenever.
/// </summary>
public class RockWearTests
{
    /// <summary>The least permille at which tick <paramref name="tick"/> of <paramref name="run"/>'s work is reached.</summary>
    private static int PermilleOf(SiteRun run, long tick) => (int)(((tick * 1000) + run.WorkTicks - 1) / run.WorkTicks);

    [Test]
    public void RockWear_FollowsTheRunsCuts()
    {
        // Two bots on Nearest Rock: bot 1 cuts rock 1 from tick 6 to 22 while bot 2 waits by it.
        var run = Runs.Of(2);
        var cut = run.Bots[0].First(l => l.Kind == LegKind.Cut);
        Assert.That((cut.To, cut.Start, cut.End), Is.EqualTo((1, 6L, 22L)), "fixture: the run as the kernel pins it");

        Assert.That(RockWear.Of(run, PermilleOf(run, 6) - 1).Of(1).Stage, Is.EqualTo(WearStage.Whole));
        Assert.That(RockWear.Of(run, PermilleOf(run, 6)).Of(1).Stage, Is.EqualTo(WearStage.Split), "the cut has started");
        Assert.That(RockWear.Of(run, PermilleOf(run, 14)).Of(1).Stage, Is.EqualTo(WearStage.Shards), "the second half of the cut");
        Assert.That(RockWear.Of(run, PermilleOf(run, 22) - 1).Of(1).Stage, Is.EqualTo(WearStage.Shards));
        Assert.That(RockWear.Of(run, PermilleOf(run, 22)).Of(1), Is.EqualTo(new RockStage(WearStage.Gone, 1000)));

        for (var p = 0; p <= 1000; p++)
        {
            Assert.That(RockWear.Of(run, p).Of(5), Is.EqualTo(new RockStage(WearStage.Whole, 0)), $"p={p}: rock 5 is never cut");
        }
    }

    [TestCase(1, false)]
    [TestCase(2, false)]
    [TestCase(2, true)]
    public void TheWear_NeverGoesBack_OverEveryMomentOfTheWork(int bots, bool spread)
    {
        var run = Runs.Of(bots, spread);
        var last = new RockStage[DemoTimelines.RiftRocks + 1];
        for (var p = 0; p <= 1000; p++)
        {
            var wear = RockWear.Of(run, p);
            for (var k = 1; k <= DemoTimelines.RiftRocks; k++)
            {
                var now = wear.Of(k);
                Assert.That((now.Stage, now.Permille), Is.GreaterThanOrEqualTo((last[k].Stage, last[k].Permille)), $"p={p} rock {k}");
                last[k] = now;
            }
        }

        for (var k = 1; k <= DemoTimelines.RiftRocks; k++)
        {
            Assert.That(last[k].Stage, Is.EqualTo(run.CutOrder.Contains(k) ? WearStage.Gone : WearStage.Whole), $"rock {k} at the end");
        }
    }

    [TestCase(MissionPhase.Preparing, WearStage.Whole)]
    [TestCase(MissionPhase.Outbound, WearStage.Whole)]
    [TestCase(MissionPhase.Inbound, WearStage.Gone)]
    [TestCase(MissionPhase.Unloading, WearStage.Gone)]
    [TestCase(MissionPhase.Delivered, WearStage.Gone)]
    [TestCase(MissionPhase.Cancelled, WearStage.Whole)]
    public void OutsideTheWork_EveryRockCut_IsWholeBeforeAndGoneAfter(MissionPhase phase, WearStage expected)
    {
        var run = Runs.Of(1);
        var wear = RockWear.At(new TripMoment(phase, 500, 500), run);

        foreach (var k in run.CutOrder)
        {
            Assert.That(wear.Of(k).Stage, Is.EqualTo(expected), $"rock {k}");
        }

        Assert.That(wear.Of(8).Stage, Is.EqualTo(WearStage.Whole), "a rock never cut is never worn");
    }

    [Test]
    public void ATripWithNoRun_HasNoRocksToWear()
    {
        Assert.That(RockWear.At(new TripMoment(MissionPhase.Working, 500, 500), null), Is.EqualTo(RockWear.Untouched));
        Assert.That(RockWear.Untouched.Of(1), Is.EqualTo(new RockStage(WearStage.Whole, 0)));
    }

    [Test]
    public void TheRocksWorked_AreTheFieldsRocks_ByTheirNumbers()
    {
        var run = Runs.Of(2, spread: true);

        Assert.That(RockWear.Worked(DemoTimelines.Rift(run)),
            Is.EquivalentTo(run.CutOrder.Select(k => new KeyValuePair<string, int>($"rock_{k}", k))));
    }

    [Test]
    public void TwoWearsOfOneMoment_AreEqual_SoTheSceneDrawsItOnce()
    {
        var run = Runs.Of(2);

        Assert.That(RockWear.Of(run, 300), Is.EqualTo(RockWear.Of(run, 300)));
        Assert.That(RockWear.Of(run, 300) == RockWear.Of(run, 300), Is.True);
        Assert.That(RockWear.Of(run, 300), Is.Not.EqualTo(RockWear.Of(run, 700)));
    }
}
