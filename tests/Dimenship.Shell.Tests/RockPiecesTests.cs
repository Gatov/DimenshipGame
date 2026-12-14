using NUnit.Framework;

namespace Dimenship.Shell.Tests;

public class RockPiecesTests
{
    private static readonly (int X, int Y) Rock = (100, 100);
    private static readonly (int X, int Y) Stand = (60, 100);
    private static readonly (float X, float Y) Mouth = (70f, 100f);

    private static float Distance((float X, float Y) a, (float X, float Y) b) =>
        MathF.Sqrt(((a.X - b.X) * (a.X - b.X)) + ((a.Y - b.Y) * (a.Y - b.Y)));

    [Test]
    public void TheHalves_PartAcrossTheCut_AndDriftApart()
    {
        var early = RockPieces.Halves(Rock, 20, Stand, 0);
        var late = RockPieces.Halves(Rock, 20, Stand, 1000);

        // The cut runs left to right here, so the halves part up and down and stay on its line.
        Assert.That(early.Select(p => p.At.X), Is.All.EqualTo(100f).Within(0.001f));
        Assert.That(early[0].At.Y, Is.Not.EqualTo(early[1].At.Y));
        Assert.That(Distance(late[0].At, late[1].At), Is.GreaterThan(Distance(early[0].At, early[1].At)));
        Assert.That(early.Select(p => p.Size), Is.All.EqualTo(12f));
    }

    [Test]
    public void TheShards_ReachTheMouth_InTurn_AndAreGoneWhenTheyArrive()
    {
        Assert.That(RockPieces.Shards(Rock, 20, Mouth, 0), Has.Count.EqualTo(RockPieces.ShardCount));
        Assert.That(RockPieces.Shards(Rock, 20, Mouth, 999), Has.Count.EqualTo(1));
        Assert.That(RockPieces.Shards(Rock, 20, Mouth, 1000), Is.Empty);

        var counts = Enumerable.Range(0, 1001).Select(p => RockPieces.Shards(Rock, 20, Mouth, p).Count).ToList();
        Assert.That(counts, Is.Ordered.Descending);
    }

    [Test]
    public void EveryShard_OnlyEverNearsTheMouth()
    {
        for (var i = 0; i < RockPieces.ShardCount; i++)
        {
            var previous = float.MaxValue;
            for (var p = 0; p <= 1000; p += 10)
            {
                if (RockPieces.Shards(Rock, 20, Mouth, p).Where(s => s.Number == i).Select(s => (float?)Distance(s.At, Mouth)).SingleOrDefault() is not { } d)
                {
                    break;
                }

                Assert.That(d, Is.LessThanOrEqualTo(previous + 0.001f), $"shard {i} at {p}");
                previous = d;
            }
        }
    }

    [Test]
    public void EveryShard_StartsOnTheFaceTheMouthLooksAt()
    {
        foreach (var shard in RockPieces.Shards(Rock, 20, Mouth, 0))
        {
            Assert.That(shard.At.X, Is.LessThanOrEqualTo(Rock.X), $"shard {shard.Number}");
        }
    }

    [Test]
    public void APiecesFace_IsOnItsOutline_TowardThePointAsked()
    {
        var piece = new RockPieces.Piece((100f, 100f), 10f, 0);

        var face = RockPieces.Face(piece, (80f, 100f));

        Assert.That(face.X, Is.EqualTo(95f).Within(0.001f));
        Assert.That(face.Y, Is.EqualTo(100f).Within(0.001f));
    }

    [Test]
    public void TheNearestPiece_IsTheOneTheLaserCuts()
    {
        var pieces = RockPieces.Halves(Rock, 20, Stand, 500);
        var below = (X: 100f, Y: 140f);

        Assert.That(RockPieces.Nearest(pieces, below)!.Value.At.Y, Is.GreaterThan(Rock.Y));
        Assert.That(RockPieces.Nearest(Array.Empty<RockPieces.Piece>(), below), Is.Null);
    }
}
