using Dimenship.Core.Content;
using Dimenship.Core.Tests.Simulation;
using NUnit.Framework;

namespace Dimenship.Core.Tests.Content;

/// <summary>A swarm grown from a trip's seed (drone swarm spec, Decisions 1 and 9), on the test site's numbers.</summary>
public class SwarmRulesTests
{
    private const long BotWidth = 16_000;

    private static readonly FieldPoint Dock = new(0, 0);

    private static readonly SwarmRules Swarm = SwarmVessel.Swarm;

    [Test]
    public void ASwarm_IsTheSameForASeed_AndAnotherForTheNext()
    {
        Assert.That(Swarm.Grow(7), Is.EqualTo(Swarm.Grow(7)));
        Assert.That(Swarm.Grow(8), Is.Not.EqualTo(Swarm.Grow(7)));
    }

    /// <summary>
    /// The draws are part of the save format: a trip saves its seed and not its drones. Worked out apart from this code, by the
    /// order <see cref="SwarmRules.Grow"/> says they are drawn in.
    /// </summary>
    [Test]
    public void SeedSeven_GrowsThisSwarm() => Assert.That(Swarm.Grow(7), Is.EqualTo(new FieldPoint[]
    {
        new(219_718, -11_848), new(227_936, -31_207), new(262_256, -17_929), new(267_978, 16_191),
    }));

    /// <summary>
    /// The place is cut to whole millimetres on each axis, so a drone may stand two nearer than the least, and never
    /// further than the most, which is what keeps it inside the ring it guards.
    /// </summary>
    [Test]
    public void EverySwarm_HasTheDronesTheSiteSays_AroundItsShip()
    {
        for (ulong seed = 1; seed <= 2000; seed++)
        {
            var drones = Swarm.Grow(seed);
            var at = $"seed {seed}";

            Assert.That(drones.Count, Is.InRange(Swarm.Fewest, Swarm.Most), at);
            Assert.That(drones.Select(d => d.DistanceTo(Swarm.Ship)), Is.All.InRange(Swarm.Near - 2, Swarm.Far), at);
            Assert.That(NarrowestGap(drones), Is.GreaterThanOrEqualTo(BotWidth), at);
            Assert.That(drones.Select(d => d.DistanceTo(Dock)), Is.Ordered, $"{at}: numbered from the craft, as rocks are");
        }
    }

    [Test]
    public void EveryCount_AndEverySideOfTheShip_ComesUp()
    {
        var swarms = Enumerable.Range(1, 200).Select(seed => Swarm.Grow((ulong)seed)).ToList();

        Assert.That(swarms.Select(s => s.Count).Distinct().Order(), Is.EqualTo(Enumerable.Range(Swarm.Fewest, Swarm.Most - Swarm.Fewest + 1)));
        var sides = swarms.SelectMany(s => s).GroupBy(d => (d.X > Swarm.Ship.X, d.Y > 0)).ToDictionary(g => g.Key, g => g.Count());
        Assert.That(sides, Has.Count.EqualTo(4));
        Assert.That(sides.Values.Min() * 2, Is.GreaterThan(sides.Values.Max()), "no quarter has twice another's");
    }

    /// <summary>Thirty-two drones cannot all be a bot's width apart within ten metres of a ship, and a launch must not hang trying.</summary>
    [Test]
    public void ASwarmTooCrowdedForItsWidth_StillGrows()
    {
        var crowded = Swarm with { Fewest = SwarmRules.MostDrones, Most = SwarmRules.MostDrones, Near = 1, Far = 10_000 };

        for (ulong seed = 1; seed <= 50; seed++)
        {
            Assert.That(crowded.Grow(seed), Has.Count.EqualTo(SwarmRules.MostDrones), $"seed {seed}");
        }
    }

    /// <summary>
    /// The two draw from sequences of their own, so a field's rocks are not moved by a swarm put among them, nor a swarm by
    /// the rocks.
    /// </summary>
    [Test]
    public void ARockField_GrowsTheSameRocks_WithASwarmAndWithout()
    {
        var both = FieldVessel.Field with { Swarm = Swarm };

        Assert.That(both.Grow(7), Is.EqualTo(FieldVessel.Field.Grow(7)));
        Assert.That(both.Swarm!.Grow(7), Is.EqualTo(Swarm.Grow(7)));
    }

    [Test]
    public void AFieldWithoutRocks_GrowsNone()
    {
        var field = FieldRules.WithoutRocks(2, 600, Swarm);

        Assert.That(field.HasRocks, Is.False);
        Assert.That(FieldVessel.Field.HasRocks, Is.True);
        Assert.That(field.Grow(7), Is.Empty);
        Assert.That((field.LeastTotal, field.UnloadTicks, field.WorkLimit, field.Swarm), Is.EqualTo((0L, 2L, 600L, Swarm)));
    }

    /// <summary>What the ring shuts out is what a drone cannot see, so its edge belongs to it and the craft never does.</summary>
    [Test]
    public void ARing_HoldsItsEdge_AndNotTheCraft()
    {
        Assert.That(Swarm.Guards(Swarm.Ship), Is.True);
        Assert.That(Swarm.Guards(new FieldPoint(Swarm.Ship.X, Swarm.Ring)), Is.True);
        Assert.That(Swarm.Guards(new FieldPoint(Swarm.Ship.X, Swarm.Ring + 1)), Is.False);
        Assert.That(Swarm.Guards(Dock), Is.False);
    }

    private static long NarrowestGap(IReadOnlyList<FieldPoint> drones) =>
        drones.SelectMany((a, i) => drones.Skip(i + 1).Select(b => a.DistanceTo(b))).Min();
}
