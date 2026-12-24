using NUnit.Framework;

namespace Dimenship.Shell.Tests;

public class ThrusterPuffsTests
{
    private static IEnumerable<Speck?> All(bool turning, int permille) =>
        Enumerable.Range(0, ThrusterPuffs.Count).Select(i => ThrusterPuffs.At(turning, permille, i));

    [Test]
    public void ABotThatIsNotTurning_PuffsNothing()
    {
        for (var permille = 0; permille <= 1000; permille += 50)
            Assert.That(All(turning: false, permille), Is.All.Null);
    }

    [Test]
    public void APuff_SwellsAndIsGone_WithinTheTurn()
    {
        Assert.That(All(turning: true, 0).Select(s => s!.Value.Alpha), Is.All.EqualTo(0f).Within(1e-4));
        Assert.That(All(turning: true, 500).Select(s => s!.Value.Alpha), Is.All.GreaterThan(0.1f));
        Assert.That(All(turning: true, 1000).Select(s => s!.Value.Alpha), Is.All.EqualTo(0f).Within(1e-4));
    }

    /// <summary>Two jets at opposite corners, which is what turns a bot about its middle and does not push it aside.</summary>
    [Test]
    public void TheJets_BlowFromOppositeCorners()
    {
        var specks = All(turning: true, 500).Select(s => s!.Value).ToList();
        var (nose, tail) = (specks.Take(ThrusterPuffs.Count / 2).ToList(), specks.Skip(ThrusterPuffs.Count / 2).ToList());

        Assert.That(nose, Has.All.Matches<Speck>(s => s.X > 0 && s.Y < -7f));
        Assert.That(tail, Has.All.Matches<Speck>(s => s.X < 0 && s.Y > 7f));
    }

    [Test]
    public void TheSameMoment_IsTheSamePuff() =>
        Assert.That(All(turning: true, 370).ToList(), Is.EqualTo(All(turning: true, 370).ToList()));
}
