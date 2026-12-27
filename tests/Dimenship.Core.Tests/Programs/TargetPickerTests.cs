using Dimenship.Core.Programs;
using NUnit.Framework;

namespace Dimenship.Core.Tests.Programs;

/// <summary>
/// The picker alone (target picker spec, Decision 1): filters, then sort keys read top to bottom, then the engine's own
/// tiebreak by number, and the first that remains. Candidates are written by hand, so a tag can be tested here although
/// no shipped kind has one.
/// </summary>
public class TargetPickerTests
{
    private static TargetCandidate Rock(int number, long locks = 0, long distance = 0, long load = 0) =>
        new(number, new Dictionary<string, long> { ["locks"] = locks, ["distance"] = distance, ["load"] = load },
            new Dictionary<string, string>());

    private static TargetCandidate Enemy(int number, string role) =>
        new(number, new Dictionary<string, long> { ["distance"] = number }, new Dictionary<string, string> { ["role"] = role });

    /// <summary>
    /// The pick, held on the way to what <see cref="TargetPicker.Weigh"/> chooses of the same: every case this file
    /// tests is then a case of the two agreeing, and one written later is too.
    /// </summary>
    private static int? Pick(IReadOnlyList<TargetCandidate> candidates, params TargetStage[] stages)
    {
        var picked = TargetPicker.Pick(stages, candidates);
        Assert.That(TargetPicker.Weigh(stages, candidates).Chosen, Is.EqualTo(picked), "Weigh chose another than Pick.");
        return picked;
    }

    private static Weighed Of(Weighing weighing, int number) => weighing.Candidates.Single(c => c.Number == number);

    [Test]
    public void NoStages_TakesTheLowestNumber() =>
        Assert.That(Pick(new[] { Rock(3), Rock(1), Rock(2) }), Is.EqualTo(1));

    [Test]
    public void SortLowFirst_TakesTheLeast() =>
        Assert.That(Pick(new[] { Rock(1, distance: 30), Rock(2, distance: 10), Rock(3, distance: 20) }, new SortBy("distance", SortOrder.Low)),
            Is.EqualTo(2));

    [Test]
    public void SortHighFirst_TakesTheMost() =>
        Assert.That(Pick(new[] { Rock(1, distance: 30), Rock(2, distance: 10), Rock(3, distance: 20) }, new SortBy("distance", SortOrder.High)),
            Is.EqualTo(1));

    [Test]
    public void ALaterSort_OnlyBreaksTheTiesOfTheOneAbove() =>
        Assert.That(
            Pick(new[] { Rock(1, locks: 1, distance: 10), Rock(2, locks: 0, distance: 50), Rock(3, locks: 0, distance: 20) },
                new SortBy("locks", SortOrder.Low), new SortBy("distance", SortOrder.Low)),
            Is.EqualTo(3));

    [Test]
    public void EqualKeys_TakeTheLowerNumber_WhateverOrderTheyCameIn() =>
        Assert.That(Pick(new[] { Rock(3, distance: 5), Rock(1, distance: 5), Rock(2, distance: 5) }, new SortBy("distance", SortOrder.Low)),
            Is.EqualTo(1));

    [Test]
    public void WhereNumber_KeepsOnlyThoseThatCompareTrue() =>
        Assert.That(
            Pick(new[] { Rock(1, locks: 1, distance: 10), Rock(2, locks: 0, distance: 50), Rock(3, locks: 2, distance: 20) },
                new WhereNumber("locks", Comparison.LessThan, 1), new SortBy("distance", SortOrder.Low)),
            Is.EqualTo(2));

    [Test]
    public void WhereTag_Equal_KeepsThatRole() =>
        Assert.That(Pick(new[] { Enemy(1, "cannon"), Enemy(2, "repair"), Enemy(3, "repair") }, new WhereTag("role", Comparison.Equal, "repair")),
            Is.EqualTo(2));

    [Test]
    public void WhereTag_NotEqual_LeavesThatRoleOut() =>
        Assert.That(Pick(new[] { Enemy(1, "repair"), Enemy(2, "cannon") }, new WhereTag("role", Comparison.NotEqual, "repair")),
            Is.EqualTo(2));

    [Test]
    public void NothingLeft_IsNull() =>
        Assert.That(Pick(new[] { Rock(1, locks: 1) }, new WhereNumber("locks", Comparison.LessThan, 1)), Is.Null);

    [Test]
    public void NoCandidates_IsNull() =>
        Assert.That(Pick(Array.Empty<TargetCandidate>()), Is.Null);

    [Test]
    public void ACandidateWithoutTheProperty_IsLeftOut()
    {
        Assert.That(Pick(new[] { Enemy(1, "repair"), Rock(2, load: 5) }, new WhereNumber("load", Comparison.GreaterThan, 0)), Is.EqualTo(2));
        Assert.That(Pick(new[] { Rock(1), Enemy(2, "repair") }, new SortBy("role", SortOrder.Low)), Is.Null);
        Assert.That(Pick(new[] { Rock(1), Enemy(2, "repair") }, new WhereTag("role", Comparison.Equal, "repair")), Is.EqualTo(2));
    }

    [Test]
    public void Weigh_ChoosesWhatPickChooses()
    {
        string[] numbers = ["locks", "distance", "load"];
        Comparison[] compares = Enum.GetValues<Comparison>();
        string[] roles = ["cannon", "repair"];
        for (var seed = 0; seed < 500; seed++)
        {
            var random = new Random(seed);
            var stages = new List<TargetStage>();
            for (var i = random.Next(7); i > 0; i--)
            {
                var property = numbers[random.Next(numbers.Length)];
                stages.Add(random.Next(4) switch
                {
                    0 => new WhereNumber(property, compares[random.Next(compares.Length)], random.Next(4)),
                    1 => new WhereTag("role", random.Next(2) == 0 ? Comparison.Equal : Comparison.NotEqual, roles[random.Next(2)]),
                    _ => new SortBy(property, random.Next(2) == 0 ? SortOrder.Low : SortOrder.High),
                });
            }

            var candidates = new List<TargetCandidate>();
            for (var number = random.Next(17); number > 0; number--)
            {
                // Some lack a number, some a tag: a candidate lacking what a stage asks is left out, by either reading.
                var has = numbers.Where(_ => random.Next(8) > 0).ToDictionary(n => n, _ => (long)random.Next(4));
                var tags = random.Next(4) > 0 ? new Dictionary<string, string> { ["role"] = roles[random.Next(2)] } : new Dictionary<string, string>();
                candidates.Add(new TargetCandidate(number, has, tags));
            }

            var weighing = TargetPicker.Weigh(stages, candidates);
            Assert.That(weighing.Chosen, Is.EqualTo(TargetPicker.Pick(stages, candidates)), $"seed {seed}");
            Assert.That(weighing.Candidates.Select(c => c.Number), Is.EqualTo(candidates.Select(c => c.Number).Order()), $"seed {seed}");
            Assert.That(weighing.Candidates.All(c => c.RefusedBy is null != c.Place is null), Is.True, $"seed {seed}: refused and placed, or neither");
        }
    }

    [Test]
    public void ACandidateAWhereRefuses_NamesThatStage()
    {
        var weighing = TargetPicker.Weigh(
            [new SortBy("distance", SortOrder.Low), new WhereNumber("locks", Comparison.LessThan, 1), new WhereNumber("load", Comparison.GreaterThan, 5)],
            [Rock(1, locks: 1, load: 9), Rock(2, locks: 0, load: 3), Rock(3, locks: 0, load: 9), Rock(4, locks: 2, load: 1)]);

        Assert.That(Of(weighing, 1).RefusedBy, Is.EqualTo(1));
        Assert.That(Of(weighing, 2).RefusedBy, Is.EqualTo(2));
        Assert.That(Of(weighing, 3).RefusedBy, Is.Null);

        // By the first stage that leaves it out, though the one below would too.
        Assert.That(Of(weighing, 4).RefusedBy, Is.EqualTo(1));
        Assert.That(Of(weighing, 1).Place, Is.Null);
    }

    [Test]
    public void ACandidateAWhereTagRefuses_OrThatLacksTheTag_NamesThatStage()
    {
        var weighing = TargetPicker.Weigh(
            [new WhereTag("role", Comparison.Equal, "repair")], [Enemy(1, "cannon"), Enemy(2, "repair"), Rock(3)]);

        Assert.That(Of(weighing, 1).RefusedBy, Is.EqualTo(0));
        Assert.That(Of(weighing, 2).Place, Is.EqualTo(1));
        Assert.That(Of(weighing, 3).RefusedBy, Is.EqualTo(0));
    }

    [Test]
    public void ACandidateLackingASortsProperty_IsRefusedByThatSort()
    {
        var weighing = TargetPicker.Weigh(
            [new WhereNumber("distance", Comparison.GreaterOrEqual, 0), new SortBy("load", SortOrder.High)], [Enemy(1, "repair"), Rock(2, load: 5)]);

        Assert.That(Of(weighing, 1).RefusedBy, Is.EqualTo(1));
        Assert.That(Of(weighing, 2).Place, Is.EqualTo(1));
        Assert.That(weighing.Chosen, Is.EqualTo(2));
    }

    [Test]
    public void ACandidateLackingAWheresProperty_IsRefusedByThatWhere() =>
        Assert.That(
            Of(TargetPicker.Weigh([new WhereNumber("load", Comparison.GreaterOrEqual, 0)], [Enemy(1, "repair")]), 1).RefusedBy, Is.EqualTo(0));

    [Test]
    public void ThoseLeft_ArePlacedAsTheSortsOrderThem_AndTiesByTheLowerNumber()
    {
        var weighing = TargetPicker.Weigh(
            [new WhereNumber("locks", Comparison.LessThan, 1), new SortBy("load", SortOrder.High), new SortBy("distance", SortOrder.Low)],
            [
                Rock(5, load: 9, distance: 40), Rock(1, load: 9, distance: 40), Rock(2, load: 9, distance: 10), Rock(3, locks: 1, load: 99),
                Rock(4, load: 2, distance: 1),
            ]);

        Assert.That(weighing.Candidates.Select(c => c.Number), Is.EqualTo(new[] { 1, 2, 3, 4, 5 }), "in number order, whatever order they came in");
        Assert.That(weighing.Candidates.Select(c => c.Place), Is.EqualTo(new int?[] { 2, 1, null, 4, 3 }));
        Assert.That(weighing.Chosen, Is.EqualTo(2), "place 1 is the one chosen");
    }

    [Test]
    public void ACandidateWeighed_KeepsTheNumbersItWasWeighedBy()
    {
        var rock = Rock(1, locks: 2, distance: 30, load: 7);

        Assert.That(Of(TargetPicker.Weigh([], [rock]), 1).Numbers, Is.EqualTo(rock.Numbers));
    }

    [Test]
    public void WithNoStages_EveryCandidateIsPlacedByItsNumber()
    {
        var weighing = TargetPicker.Weigh([], [Rock(3), Rock(1), Rock(2)]);

        Assert.That(weighing.Candidates.Select(c => (c.Number, c.Place)), Is.EqualTo(new (int, int?)[] { (1, 1), (2, 2), (3, 3) }));
        Assert.That(weighing.Chosen, Is.EqualTo(1));
    }

    [Test]
    public void WithNoCandidates_NothingIsChosenOrWeighed()
    {
        var weighing = TargetPicker.Weigh([new SortBy("distance", SortOrder.Low)], []);

        Assert.That(weighing.Chosen, Is.Null);
        Assert.That(weighing.Candidates, Is.Empty);
    }

    [Test]
    public void WithNothingLeft_NothingIsChosen_AndEveryCandidateSaysWhatRefusedIt()
    {
        var weighing = TargetPicker.Weigh([new WhereNumber("locks", Comparison.LessThan, 1)], [Rock(1, locks: 1), Rock(2, locks: 3)]);

        Assert.That(weighing.Chosen, Is.Null);
        Assert.That(weighing.Candidates.Select(c => c.RefusedBy), Is.All.EqualTo(0));
    }
}
