using NUnit.Framework;

namespace Dimenship.Shell.Tests;

public class CuttingDustTests
{
    /// <summary>A rock of 14 units with a miner's mouth 20 units to port of its centre, as a miner that came from the craft has it.</summary>
    private static readonly (float X, float Y) Rock = (400f, 150f), Mouth = (380f, 150f);

    private const float Radius = 14f;

    private static Speck? At(int index, float ticks, int bot = 0) => CuttingDust.At(index, bot, ticks, Rock, Radius, Mouth);

    private static float Distance(float x, float y, (float X, float Y) to) => MathF.Sqrt(((x - to.X) * (x - to.X)) + ((y - to.Y) * (y - to.Y)));

    /// <summary>Every moment of a cut of forty ticks, a twentieth of a tick apart.</summary>
    private static IEnumerable<float> Moments => Enumerable.Range(0, 801).Select(i => i / 20f);

    /// <summary>
    /// A feed scrubbed backwards asks for the moments in the other order, and a pause asks for one over and over. Anything
    /// kept from the last asking would draw another picture of the same moment.
    /// </summary>
    [Test]
    public void TheSameMoment_HasTheSameSpecks_InAnyOrderOfAsking()
    {
        var asked = (from ticks in Moments from index in Enumerable.Range(0, CuttingDust.Count) select (ticks, index)).ToList();
        var forward = asked.Select(a => At(a.index, a.ticks)).ToList();

        var backward = Enumerable.Reverse(asked).Select(a => At(a.index, a.ticks)).Reverse().ToList();

        Assert.That(backward, Is.EqualTo(forward));
    }

    [Test]
    public void NoSpeckFlies_BeforeItsCutBegan()
    {
        for (var index = 0; index < CuttingDust.Count; index++)
        {
            Assert.That(At(index, 0f), Is.Null, $"speck {index} as the laser is lit");
            Assert.That(At(index, -3f), Is.Null, $"speck {index} before it");
        }

        Assert.That(Enumerable.Range(0, CuttingDust.Count).Count(i => At(i, 1f) is not null), Is.InRange(1, CuttingDust.Count - 1),
            "the dust starts a speck at a time, and not as a cloud that was there already");
        Assert.That(Enumerable.Range(0, CuttingDust.Count).Select(i => At(i, CuttingDust.LongestLife)), Has.None.Null, "and all of them fly within a life");
    }

    /// <summary>One flight of a speck, from the moment it breaks off to the last before the next one's.</summary>
    private static List<List<(float Ticks, Speck Speck)>> Flights(int index)
    {
        var flights = new List<List<(float, Speck)>>();
        var last = float.MaxValue;   // how far from the rock it was: a speck back inside the outline is the next one
        foreach (var ticks in Moments)
        {
            if (At(index, ticks) is not { } speck)
                continue;

            var toRock = Distance(speck.X, speck.Y, Rock);
            if (toRock < Radius && last >= Radius)
                flights.Add(new List<(float, Speck)>());

            flights[^1].Add((ticks, speck));
            last = toRock;
        }

        // The first and the last may be cut short by the forty ticks.
        return flights.Skip(1).SkipLast(1).ToList();
    }

    [Test]
    public void ASpeck_BreaksOffTheRock_AndEndsAtTheMouth_UnlessItIsLost()
    {
        var (kept, lost) = (0, 0);
        foreach (var flight in Enumerable.Range(0, CuttingDust.Count).SelectMany(Flights))
        {
            var (first, last) = (flight[0].Speck, flight[^1].Speck);
            Assert.That(Distance(first.X, first.Y, Rock), Is.LessThan(Radius), "it starts at the rock's edge");

            if (Distance(last.X, last.Y, Mouth) < 5f)
            {
                kept++;
            }
            else
            {
                lost++;
                Assert.That(Distance(last.X, last.Y, Rock), Is.GreaterThan(Radius + 10f), "what is not caught flies off");
            }
        }

        Assert.That(kept + lost, Is.GreaterThan(150), "fixture: enough flights to count");
        Assert.That(lost * 100 / (kept + lost), Is.InRange(9, 19), "about 14 in a hundred are lost");
    }

    [Test]
    public void ASpeckLives_FourToEightTicks()
    {
        foreach (var flight in Enumerable.Range(0, CuttingDust.Count).SelectMany(Flights))
            Assert.That(flight[^1].Ticks - flight[0].Ticks, Is.InRange(CuttingDust.ShortestLife - 0.2f, CuttingDust.LongestLife));
    }

    /// <summary>Two miners at one rock have dust of their own: drawn from the same numbers, the two streams would move as one.</summary>
    [Test]
    public void TwoBots_HaveDustOfTheirOwn() =>
        Assert.That(
            Enumerable.Range(0, CuttingDust.Count).Select(i => At(i, 20f, bot: 1)),
            Is.Not.EqualTo(Enumerable.Range(0, CuttingDust.Count).Select(i => At(i, 20f, bot: 0))));

    [Test]
    public void APuff_IsOverInFourteenTicks_ThinningAsItSpreads()
    {
        Speck? Puff(int index, float ticks) => CuttingDust.Puff(index, ticks, rock: 3, Rock, Radius);

        for (var index = 0; index < CuttingDust.PuffCount; index++)
        {
            Assert.That(Puff(index, -0.1f), Is.Null, "the rock is still there");
            Assert.That(Puff(index, CuttingDust.PuffTicks), Is.Null);
            var (early, late) = (Puff(index, 1f)!.Value, Puff(index, 12f)!.Value);
            Assert.That(Distance(late.X, late.Y, Rock), Is.GreaterThan(Distance(early.X, early.Y, Rock)));
            Assert.That(late.Alpha, Is.LessThan(early.Alpha));
        }
    }
}
