using Dimenship.ShellModel.Computing;
using NUnit.Framework;

namespace Dimenship.ShellModel.Tests;

/// <summary>
/// The computer's chart: ten game minutes in sixty bars
/// (<c>docs/superpowers/specs/2026-12-28-central-computing-micro-cores-design.md</c>, Decision 9).
/// </summary>
public class BusyChartTests
{
    private const long Capacity = 20_000;

    /// <summary>A chart that has seen a world open at <paramref name="tick"/>.</summary>
    private static BusyChart Opened(long tick = 0)
    {
        var chart = new BusyChart();
        chart.Observe(tick, 0, Capacity);
        return chart;
    }

    [Test]
    public void ItOpensEmpty_WhateverTheWorldsTick()
    {
        Assert.That(Opened().Heights, Is.Empty);
        Assert.That(Opened(5_003).Heights, Is.Empty, "a loaded world's past is not known here");
    }

    [Test]
    public void ABar_IsTheAverageOfItsTenTicks()
    {
        var chart = Opened();
        for (var tick = 1; tick <= 10; tick++)
        {
            chart.Observe(tick, tick <= 4 ? 10_000 : 0, Capacity);
        }

        Assert.That(chart.Heights, Is.EqualTo(new[] { 200 }), "half the computer for four ticks of ten");
    }

    /// <summary>The newest bar is drawn before its ten ticks are over, and is the average of those it has.</summary>
    [Test]
    public void ABarStillFilling_IsTheAverageOfTheTicksItHas()
    {
        var chart = Opened();
        chart.Observe(10, 5_000, Capacity);
        chart.Observe(12, 10_000, Capacity);

        Assert.That(chart.Heights, Is.EqualTo(new[] { 250, 500 }));
    }

    /// <summary>At thirty times the speed, or after a stall, one frame brings many ticks.</summary>
    [Test]
    public void AJumpOfManyTicks_LeavesNoGap()
    {
        var chart = Opened();
        chart.Observe(3, 20_000, Capacity);
        chart.Observe(98, 10_000, Capacity);

        Assert.That(chart.Heights, Has.Count.EqualTo(10));
        Assert.That(chart.Heights[0], Is.EqualTo(650), "three ticks full and seven half");
        Assert.That(chart.Heights.Skip(1), Is.All.EqualTo(500));
    }

    [Test]
    public void ALongJump_FillsTheWholeWindow_AndKeepsItsPlaceInTheBar()
    {
        var chart = Opened();
        chart.Observe(1_000_000_007, 10_000, Capacity);
        Assert.That(chart.Heights, Is.EqualTo(Enumerable.Repeat(500, BusyChart.Bars)));

        for (var tick = 1_000_000_008; tick <= 1_000_000_010; tick++)
        {
            chart.Observe(tick, 0, Capacity);
        }

        Assert.That(chart.Heights[^1], Is.EqualTo(350), "seven ticks at half and three at nothing are one bar");
    }

    /// <summary>It stands still while the game is paused, and a simulation opened then shows from the next tick on.</summary>
    [Test]
    public void APausedTickSeenAgain_ChangesNothing()
    {
        var chart = Opened();
        chart.Observe(10, 5_000, Capacity);
        var revision = chart.Revision;

        chart.Observe(10, 13_000, Capacity);

        Assert.That(chart.Heights, Is.EqualTo(new[] { 250 }));
        Assert.That(chart.Revision, Is.EqualTo(revision), "a view redraws when this moves");
        chart.Observe(11, 13_000, Capacity);
        Assert.That(chart.Revision, Is.Not.EqualTo(revision));
    }

    [Test]
    public void AnEarlierTick_StartsItAfresh()
    {
        var chart = Opened();
        chart.Observe(100, 5_000, Capacity);
        var revision = chart.Revision;

        chart.Observe(40, 20_000, Capacity);
        Assert.That(chart.Heights, Is.Empty, "another world, or this one at an earlier moment");
        Assert.That(chart.Revision, Is.Not.EqualTo(revision));

        chart.Observe(50, 20_000, Capacity);
        Assert.That(chart.Heights, Is.EqualTo(new[] { 1_000 }));
    }

    [Test]
    public void ItKeepsSixtyBars_TheOldestGoingFirst()
    {
        var chart = Opened();
        chart.Observe(10, 20_000, Capacity);
        for (var bar = 2; bar <= BusyChart.Bars; bar++)
        {
            chart.Observe(bar * BusyChart.TicksPerBar, 5_000, Capacity);
        }

        Assert.That(chart.Heights, Has.Count.EqualTo(60));
        Assert.That(chart.Heights[0], Is.EqualTo(1_000));

        chart.Observe(601, 5_000, Capacity);
        Assert.That(chart.Heights, Is.EqualTo(Enumerable.Repeat(250, 60)));
    }

    /// <summary>One room may always work, so more than all of it may be in use. The bar is drawn full, and says it was over.</summary>
    [Test]
    public void NoBarIsHigherThanTheChart_AndOneThatWouldBeSaysSo()
    {
        var chart = Opened();
        chart.Observe(10, 20_000, Capacity);
        chart.Observe(20, 25_000, Capacity);

        Assert.That(chart.Heights, Is.EqualTo(new[] { 1_000, 1_000 }));
        Assert.That((chart.IsOver(0), chart.IsOver(1)), Is.EqualTo((false, true)));
    }
}
