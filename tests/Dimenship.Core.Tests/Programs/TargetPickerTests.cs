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

    private static int? Pick(IReadOnlyList<TargetCandidate> candidates, params TargetStage[] stages) => TargetPicker.Pick(stages, candidates);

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
}
