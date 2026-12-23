using Dimenship.Core.Content;
using Dimenship.Core.State;
using NUnit.Framework;

namespace Dimenship.Core.Tests.Content;

/// <summary>
/// The numbers a seed gives. They are pinned because they are part of the save format: a trip stores its seed and not its
/// rocks, so a sequence that moves changes every trip already saved.
/// </summary>
public class SeededSequenceTests
{
    [Test]
    public void TheFirstNumbersOfASeed_AreThese()
    {
        var zero = new SeededSequence(0);
        Assert.That(new[] { zero.Next(), zero.Next(), zero.Next(), zero.Next() }, Is.EqualTo(new[]
        {
            0xAD53D5472392EDECUL, 0xBDBDF2EC8090B8F0UL, 0x71AB18368E1B2F07UL, 0xD2447A17DF434C09UL,
        }));

        var seven = new SeededSequence(7);
        Assert.That(
            Enumerable.Range(0, 8).Select(_ => seven.Below(100)),
            Is.EqualTo(new long[] { 50, 45, 25, 34, 93, 22, 48, 41 }));
    }

    [TestCase(0)]
    [TestCase(-1)]
    public void ACountUnderOne_IsRefused(long count)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new SeededSequence(7).Below(count));
    }

    [Test]
    public void ADomainsNextNumber_MovesOnlyItsOwnStream()
    {
        var random = RandomState.FromSeed(7);
        var before = random.Streams.ToArray();
        var expected = new SeededSequence(before[(int)RngDomain.Hazard]);

        var drawn = new[] { random.Next(RngDomain.Hazard), random.Next(RngDomain.Hazard) };

        Assert.That(drawn, Is.EqualTo(new[] { expected.Next(), expected.Next() }));
        foreach (var domain in Enum.GetValues<RngDomain>().Where(d => d != RngDomain.Hazard))
        {
            Assert.That(random.Streams[(int)domain], Is.EqualTo(before[(int)domain]), domain.ToString());
        }
    }

    [Test]
    public void TheDomainsSequences_AreNotEachOtherShifted()
    {
        var random = RandomState.FromSeed(ScenarioSeeder.DefaultSeed);
        var domains = Enum.GetValues<RngDomain>();

        var drawn = domains.SelectMany(d => Enumerable.Range(0, 100).Select(_ => random.Next(d))).ToList();

        Assert.That(drawn.Distinct().Count(), Is.EqualTo(domains.Length * 100));
    }
}
