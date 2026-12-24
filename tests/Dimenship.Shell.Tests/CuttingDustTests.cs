using NUnit.Framework;

namespace Dimenship.Shell.Tests;

public class CuttingDustTests
{
    /// <summary>A rock of 14 units with a miner's mouth 20 units to port of its centre, as a miner that came from the craft has it.</summary>
    private static readonly (float X, float Y) Rock = (400f, 150f), Mouth = (380f, 150f);

    private const float Radius = 14f;

    private static Speck? At(int index, float ticks, int cut = 8, int bot = 1) =>
        CuttingDust.At(index, bot, ticks, cut, Rock, Radius, Mouth);

    private static float Distance(float x, float y, (float X, float Y) to) => MathF.Sqrt(((x - to.X) * (x - to.X)) + ((y - to.Y) * (y - to.Y)));

    /// <summary>The moments of a cut from its start to its end, both included, a two-hundredth of a tick apart.</summary>
    private static IEnumerable<float> Moments(int cut) => Enumerable.Range(0, (cut * 200) + 1).Select(i => i / 200f);

    /// <summary>
    /// A feed scrubbed backwards asks for the moments in the other order, and a pause asks for one over and over. Anything
    /// kept from the last asking would draw another picture of the same moment.
    /// </summary>
    [Test]
    public void TheSameMoment_HasTheSameSpecks_InAnyOrderOfAsking()
    {
        var asked = (from ticks in Moments(8) from index in Enumerable.Range(0, CuttingDust.Count) select (ticks, index)).ToList();
        var forward = asked.Select(a => At(a.index, a.ticks)).ToList();

        var backward = Enumerable.Reverse(asked).Select(a => At(a.index, a.ticks)).Reverse().ToList();

        Assert.That(backward, Is.EqualTo(forward));
    }

    /// <summary>
    /// The laser goes out as the cut ends, and whatever flew at that moment would vanish with it in one frame: up to forty
    /// specks a miner did, when their flights did not mind the end.
    /// </summary>
    [Test]
    public void NoSpeckFlies_BeforeItsCutBegan_OrOnceItEnds([Range(1, 8)] int cut)
    {
        for (var index = 0; index < CuttingDust.Count; index++)
        {
            Assert.That(At(index, 0f, cut), Is.Null, $"speck {index} as the laser is lit");
            Assert.That(At(index, -3f, cut), Is.Null, $"speck {index} before it");
            Assert.That(At(index, cut, cut), Is.Null, $"speck {index} as the laser goes out");
            Assert.That(At(index, cut + 1f, cut), Is.Null, $"speck {index} after it");
        }
    }

    [Test]
    public void TheDust_StartsASpeckAtATime()
    {
        int Flying(float ticks) => Enumerable.Range(0, CuttingDust.Count).Count(i => At(i, ticks) is not null);

        Assert.That(Flying(0.5f), Is.InRange(1, CuttingDust.Count / 2), "and not as a cloud that was there already");
        Assert.That(Flying(CuttingDust.LongestLife), Is.EqualTo(CuttingDust.Count), "and all of them fly within a life");
    }

    /// <summary>The flights of one speck over a whole cut: a speck back inside the outline, from outside it or from none, is the next flight.</summary>
    private static List<List<(float Ticks, Speck Speck)>> Flights(int index, int cut, int bot)
    {
        var flights = new List<List<(float, Speck)>>();
        var last = float.MaxValue;   // how far from the rock it was
        foreach (var ticks in Moments(cut))
        {
            if (At(index, ticks, cut, bot) is not { } speck)
            {
                last = float.MaxValue;
                continue;
            }

            var toRock = Distance(speck.X, speck.Y, Rock);
            if (toRock < Radius && last >= Radius)
                flights.Add(new List<(float, Speck)>());

            flights[^1].Add((ticks, speck));
            last = toRock;
        }

        return flights;
    }

    private static List<List<(float Ticks, Speck Speck)>> Flights(int cut) =>
        (from bot in Enumerable.Range(1, 4) from index in Enumerable.Range(0, CuttingDust.Count) from flight in Flights(index, cut, bot) select flight).ToList();

    /// <summary>
    /// A bot collects the dust it cuts, and most cuts of the game last one to four ticks: what is still on its way when the
    /// laser goes out is dust nobody collected. So a flight is asked for over a whole cut of every length there is.
    /// </summary>
    [Test]
    public void EverySpeckThatIsKept_IsAtTheMouth_ByTheCutsEnd([Range(1, 8)] int cut)
    {
        var flights = Flights(cut);
        Assert.That(flights, Is.Not.Empty, "a cut of one tick shows some dust too");

        foreach (var flight in flights)
        {
            var (first, last) = (flight[0].Speck, flight[^1].Speck);
            Assert.That(Distance(first.X, first.Y, Rock), Is.LessThan(Radius), "it starts at the rock's edge");
            Assert.That(last.Alpha, Is.LessThan(0.1f), "it is gone before it is taken away");

            if (Distance(last.X, last.Y, Mouth) >= 5f)
                Assert.That(Distance(last.X, last.Y, Rock), Is.GreaterThan(Radius + 10f), "what is not caught flies off");
        }
    }

    [Test]
    public void AboutFourteenSpecksInAHundred_AreLost()
    {
        var flights = Enumerable.Range(1, 8).SelectMany(Flights).ToList();
        var lost = flights.Count(f => Distance(f[^1].Speck.X, f[^1].Speck.Y, Mouth) >= 5f);

        Assert.That(flights, Has.Count.GreaterThan(500), "fixture: enough flights to count");
        Assert.That(lost * 100 / flights.Count, Is.InRange(10, 18));
    }

    /// <summary>Two to four ticks, but for one the end of the cut hurries, which still has long enough to be seen to fly.</summary>
    [Test]
    public void ASpeckLives_TwoToFourTicks_UnlessTheCutEndsSooner([Range(1, 8)] int cut)
    {
        foreach (var flight in Flights(cut))
        {
            var (from, to) = (flight[0].Ticks, flight[^1].Ticks);
            Assert.That(to - from, Is.InRange(CuttingDust.LeastFlight - 0.02f, 4f));
            if (to < cut - 0.02f)
                Assert.That(to - from, Is.GreaterThan(2f - 0.02f));
        }
    }

    /// <summary>
    /// The numbers themselves, not the constants: a range read from them would pass with lives of any length. Lives are
    /// spread over the whole of two to four ticks, so the stream is not a row of specks all flying alike.
    /// </summary>
    [Test]
    public void ALife_IsSpread_FromTwoTicksToFour()
    {
        var lives = Flights(8).Where(f => f[^1].Ticks < 8 - 0.02f).Select(f => f[^1].Ticks - f[0].Ticks).ToList();

        Assert.That(lives.Min(), Is.InRange(1.98f, 2.2f));
        Assert.That(lives.Max(), Is.InRange(3.8f, 4f));
    }

    /// <summary>Two miners at one rock have dust of their own: drawn from the same numbers, the two streams would move as one.</summary>
    [Test]
    public void TwoBots_HaveDustOfTheirOwn() =>
        Assert.That(
            Enumerable.Range(0, CuttingDust.Count).Select(i => At(i, 5f, bot: 2)),
            Is.Not.EqualTo(Enumerable.Range(0, CuttingDust.Count).Select(i => At(i, 5f, bot: 1))));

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
