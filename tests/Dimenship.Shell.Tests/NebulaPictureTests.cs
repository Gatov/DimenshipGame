using NUnit.Framework;

namespace Dimenship.Shell.Tests;

/// <summary>The picture behind a field: the trip's own, dark enough to draw on, and made once however many views ask.</summary>
public class NebulaPictureTests
{
    private static readonly (byte R, byte G, byte B) First = (24, 92, 120), Second = (38, 64, 120);

    [Test]
    public void TheSameSeed_GivesTheSameBytes()
    {
        var picture = NebulaPicture.Render(7, First, Second);

        Assert.That(picture, Has.Length.EqualTo(420 * 130 * 3));
        Assert.That(NebulaPicture.Render(7, First, Second), Is.EqualTo(picture));
        Assert.That(NebulaPicture.Render(8, First, Second), Is.Not.EqualTo(picture));
    }

    [Test]
    public void EveryBitOfTheSeed_Counts()
    {
        var picture = NebulaPicture.Render(7, First, Second);

        Assert.That(NebulaPicture.Render(7 | (1UL << 63), First, Second), Is.Not.EqualTo(picture));
        Assert.That(NebulaPicture.Render(7 | (1UL << 32), First, Second), Is.Not.EqualTo(picture));
    }

    [Test]
    public void AllFourHues_OccurInTheFirstFortySeeds()
    {
        var hues = Enumerable.Range(1, 40).Select(seed => NebulaPicture.Hue((ulong)seed)).ToList();

        Assert.That(hues.Distinct().Order(), Is.EqualTo(new[] { 0, 1, 2, 3 }));
        Assert.That(NebulaPicture.Hue(12), Is.EqualTo(NebulaPicture.Hue(12)));
    }

    /// <summary>A rock's line stays the brightest thing on the stage, whatever the colours the picture is made of.</summary>
    [Test]
    public void NoChannel_IsOver200()
    {
        for (ulong seed = 1; seed <= 6; seed++)
        {
            Assert.That(NebulaPicture.Render(seed, (120, 120, 120), (255, 120, 60)).Max(), Is.LessThanOrEqualTo(200), $"seed {seed}");
        }
    }

    /// <summary>A flat wash would pass every other test here.</summary>
    [Test]
    public void ThePicture_HasBothCloudsAndDarkness()
    {
        for (ulong seed = 1; seed <= 6; seed++)
        {
            var blue = NebulaPicture.Render(seed, First, Second).Where((_, i) => i % 3 == 2).ToList();
            Assert.That(blue.Count(b => b < 20), Is.GreaterThan(blue.Count / 50), $"seed {seed}: darkness");
            Assert.That(blue.Count(b => b > 60), Is.GreaterThan(blue.Count / 50), $"seed {seed}: cloud");
        }
    }

    private static T Wait<T>(NebulaShelf<T>.Print print) where T : class
    {
        Assert.That(() => print.Picture, Is.Not.Null.After(5000, 5));
        return print.Picture!;
    }

    [Test]
    public void TwoViewsOfOneTrip_HaveItsPictureMadeOnce()
    {
        var (made, developed) = (0, 0);
        using var gate = new ManualResetEventSlim();
        var shelf = new NebulaShelf<string>(
            seed =>
            {
                Interlocked.Increment(ref made);
                gate.Wait();
                return [(byte)seed];
            },
            bytes => $"{bytes[0]} #{++developed}");

        var feed = shelf.Ask(5);
        var card = shelf.Ask(5);
        Assert.That(feed.Picture, Is.Null, "it is still being made");
        Assert.That(feed.IsWaiting, Is.True);

        gate.Set();
        Assert.That(Wait(feed), Is.EqualTo("5 #1"));
        Assert.That(Wait(card), Is.SameAs(feed.Picture));
        Assert.That(feed.IsWaiting, Is.False);
        Assert.That(made, Is.EqualTo(1));
    }

    [Test]
    public void TheLastFourAskedFor_AreKept()
    {
        var made = 0;
        var shelf = new NebulaShelf<string>(seed => [(byte)Interlocked.Increment(ref made)], bytes => $"{bytes[0]}");

        foreach (var seed in new ulong[] { 1, 2, 3, 4 })
        {
            Wait(shelf.Ask(seed));
        }

        Wait(shelf.Ask(1));
        Assert.That(made, Is.EqualTo(4), "a kept one is not made again");

        Wait(shelf.Ask(5));
        Wait(shelf.Ask(1));
        Assert.That(made, Is.EqualTo(5), "1 was asked for lately, so 2 went for 5");

        Wait(shelf.Ask(2));
        Assert.That(made, Is.EqualTo(6));
    }

    /// <summary>More views than places on the shelf would otherwise push each other's pictures off for ever, unfinished.</summary>
    [Test]
    public void AViewWaiting_GetsItsPicture_ThoughOthersPushedItOffTheShelf()
    {
        using var gate = new ManualResetEventSlim();
        var shelf = new NebulaShelf<string>(
            seed =>
            {
                gate.Wait();
                return [(byte)seed];
            },
            bytes => $"{bytes[0]}");

        var waiting = Enumerable.Range(1, 6).Select(seed => shelf.Ask((ulong)seed)).ToList();
        gate.Set();

        Assert.That(waiting.Select(Wait), Is.EqualTo(new[] { "1", "2", "3", "4", "5", "6" }));
    }

    /// <summary>A view asks every frame while it waits, so a failure told every time would flood the log.</summary>
    [Test]
    public void APictureThatFails_SaysSoOnce_AndIsWaitedForNoLonger()
    {
        var shelf = new NebulaShelf<string>(_ => throw new InvalidOperationException("no"), _ => "");
        var print = shelf.Ask(1);

        Assert.That(() => { try { return print.Picture is not null; } catch (InvalidOperationException) { return true; } }, Is.True.After(5000, 5));
        Assert.That(print.IsWaiting, Is.False);
        Assert.That(print.Picture, Is.Null);
    }

    [Test]
    public void AClearedShelf_LetsGoOfWhatItMade()
    {
        var shelf = new NebulaShelf<MemoryStream>(_ => [], _ => new MemoryStream());
        var made = Wait(shelf.Ask(1));

        shelf.Clear();

        Assert.That(made.CanRead, Is.False, "disposed");
        Assert.That(Wait(shelf.Ask(1)), Is.Not.SameAs(made));
    }
}
