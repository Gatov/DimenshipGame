using Dimenship.Shell;
using Dimenship.ShellModel.Demo;
using NUnit.Framework;

namespace Dimenship.ShellModel.Tests;

public class RehearsalTests
{
    private static DemoGlance Beat(string id, bool revealing = false, bool trip = false, bool briefing = false,
        bool plate = false, bool finished = false) =>
        new(id, finished, briefing, plate, revealing, trip);

    private static readonly DemoGlance Idle = Beat("b");

    private static RehearsalReport Judge(RehearsalLog log, RehearsalLimits? limits = null) =>
        RehearsalReport.Of(log, RehearsalTargets.D1, limits ?? RehearsalLimits.Spec);

    /// <summary>A finished log whose beats each last the given seconds, one frame per beat.</summary>
    private static RehearsalLog Finished(params (string Beat, long Ms)[] stays)
    {
        var log = new RehearsalLog();
        long at = 0;
        foreach (var (beat, ms) in stays)
        {
            log.Observe(at, Beat(beat), false);
            at += ms;
        }

        log.Observe(at, Beat(stays[^1].Beat, finished: true), false);
        return log;
    }

    [Test]
    public void D1_HasElevenRows_SummingToTenMinutes()
    {
        Assert.That(RehearsalTargets.D1.Select(t => t.Number), Is.EqualTo(Enumerable.Range(0, 11)));
        Assert.That(RehearsalTargets.D1.Select(t => t.Name), Is.EqualTo(new[]
        {
            "Intro", "Build the first Launch Pad", "Assemble the extraction bot", "Extraction mission",
            "Teach the pad to unload itself", "The lawyer", "Assemble the evidence bot", "Watch the night again", "While Mara checks",
            "Teach the miners", "Mara's reply",
        }));
        Assert.That(RehearsalTargets.D1.Select(t => t.TargetMs),
            Is.EqualTo(new long[] { 30_000, 30_000, 45_000, 75_000, 45_000, 30_000, 30_000, 105_000, 75_000, 90_000, 45_000 }));
        Assert.That(RehearsalTargets.D1.Sum(t => t.TargetMs), Is.EqualTo(600_000));
        Assert.That(RehearsalTargets.D1.Select(t => t.BeatIds), Is.EqualTo(new[]
        {
            new[] { "intro" }, new[] { "build_pad" }, new[] { "extraction_bot" }, new[] { "rift" }, new[] { "automate_pad" }, new[] { "lawyer" },
            new[] { "evidence_bot" }, new[] { "watch", "lead", "answer" }, new[] { "prepare" }, new[] { "tune_miners" }, new[] { "reply" },
        }));
    }

    /// <summary>Every beat the demo has is in exactly one row, so no stretch of a run goes uncounted.</summary>
    [Test]
    public void D1_CountsEveryBeatOnce()
    {
        Assert.That(RehearsalTargets.D1.SelectMany(t => t.BeatIds),
            Is.EquivalentTo(PublisherDemo.Beats.Take(PublisherDemo.DemoBeatCount).Select(b => b.Id).Distinct()),
            "the demo's beats, and not the campaign's lessons after the reply, which the rehearsal never plays");
    }

    [Test]
    public void EachFrame_IsCreditedToTheBeatOnScreenBeforeIt()
    {
        var log = new RehearsalLog();
        log.Observe(0, Beat("intro"), false);
        log.Observe(1000, Beat("intro"), false);
        log.Observe(1500, Beat("build_pad"), false);
        log.Observe(4000, Beat("build_pad", finished: true), false);

        Assert.That(log.Beats, Is.EqualTo(new[]
        {
            new BeatSpan("intro", 0, 1500, 0),
            new BeatSpan("build_pad", 1500, 4000, 0),
        }));
        Assert.That(log.Finished, Is.True);
        Assert.That(log.EndMs, Is.EqualTo(4000));
    }

    [Test]
    public void CallsAfterFinished_AreIgnored()
    {
        var log = Finished(("intro", 1000));
        log.Observe(9000, Beat("lawyer"), true);
        log.Stop("press X", "late");

        Assert.That(log.Beats, Has.Count.EqualTo(1));
        Assert.That(log.EndMs, Is.EqualTo(1000));
        Assert.That(log.Stopped, Is.Null);
    }

    [Test]
    public void WaitingTime_IsRevealingOrATripOnScreen_AndNothingElse()
    {
        var log = new RehearsalLog();
        log.Observe(0, Beat("rift", revealing: true), false);
        log.Observe(400, Beat("rift", trip: true), false);
        log.Observe(1400, Beat("rift"), false);
        log.Observe(2000, Beat("rift", finished: true), false);

        Assert.That(log.Beats.Single().WaitingMs, Is.EqualTo(1400));
    }

    [Test]
    public void AStillRun_IsThePresenterWaiting_WithNothingRevealingAndNoTrip()
    {
        var log = new RehearsalLog();
        log.Observe(0, Beat("b"), true);
        log.Observe(1000, Beat("b", revealing: true), true);
        log.Observe(1200, Beat("b"), true);
        log.Observe(3500, Beat("b"), false);
        log.Observe(4000, Beat("b", finished: true), false);

        Assert.That(log.Stills, Is.EqualTo(new[] { new StillRun("b", 0, 1000), new StillRun("b", 1200, 2300) }));
    }

    [Test]
    public void ATripOnScreen_IsNotStill_EvenWithThePresenterWaiting()
    {
        var log = new RehearsalLog();
        log.Observe(0, Beat("rift", trip: true), true);
        log.Observe(5000, Beat("rift", finished: true), true);

        Assert.That(log.Stills, Is.Empty);
    }

    [Test]
    public void AStillRun_EndsWhenTheLogIsStopped()
    {
        var log = new RehearsalLog();
        log.Observe(0, Idle, true);
        log.Observe(2000, Idle, true);
        log.Stop("press X", "gone");
        log.Observe(9000, Idle, true);

        Assert.That(log.Stills, Is.EqualTo(new[] { new StillRun("b", 0, 2000) }));
    }

    [Test]
    public void BriefingRevealTimes_AreRecordedInOrder_PlatesLeftOut()
    {
        var log = new RehearsalLog();
        log.Observe(0, Beat("a", briefing: true, revealing: true), false);
        log.Observe(1000, Beat("a", briefing: true), true);
        log.Observe(2000, Beat("a", plate: true, revealing: true), false);
        log.Observe(2300, Beat("a", plate: true), true);
        log.Observe(3000, Beat("b", briefing: true, revealing: true), false);
        log.Observe(3600, Beat("b", briefing: true), true);
        log.Observe(4000, Beat("b", finished: true), false);

        Assert.That(log.BriefingRevealMs, Is.EqualTo(new long[] { 1000, 600 }));
    }

    [Test]
    public void ACleanRun_ExitsZero_AndSaysClean()
    {
        var report = Judge(Finished(("intro", 25_000), ("lawyer", 20_000)));

        Assert.That(report.Findings, Is.Empty);
        Assert.That(report.Incomplete, Is.Null);
        Assert.That(report.ExitCode, Is.Zero);
        Assert.That(report.ToMarkdown("1920x1080", PresenterPace.Calm), Does.Contain("Result: CLEAN\n"));
    }

    [Test]
    public void ABeatOverItsTarget_IsAFinding_InTheSpecsWords()
    {
        var report = Judge(Finished(("lawyer", 31_000)));

        Assert.That(report.Findings, Is.EqualTo(new[] { "Beat 5 (The lawyer) ran 0:31 against a target of 0:30" }));
        Assert.That(report.ExitCode, Is.EqualTo(1));
        Assert.That(report.ToMarkdown("1920x1080", PresenterPace.Calm), Does.Contain("Result: FINDINGS (1)\n"));
    }

    [Test]
    public void AStretchOfSeveralBeats_SumsThem()
    {
        var report = Judge(Finished(("watch", 75_000), ("lead", 31_000)));

        Assert.That(report.Rows[7].RunMs, Is.EqualTo(106_000));
        Assert.That(report.Findings, Has.Member("Beat 7 (Watch the night again) ran 1:46 against a target of 1:45"));
    }

    [Test]
    public void ABeatSpendingMoreOfItsTargetWaitingOnTheGame_IsAFinding()
    {
        var log = new RehearsalLog();
        log.Observe(0, Beat("lawyer", revealing: true), false);
        log.Observe(31_000, Beat("lawyer", finished: true), false);
        var report = Judge(log);

        Assert.That(report.Findings, Has.Member(
            "Beat 5 (The lawyer) spent 0:31 waiting on the game, more than its target of 0:30"));
    }

    [Test]
    public void ATotalOverTenMinutes_IsAFinding_AndIsTheSumOfTheRows()
    {
        var report = Judge(Finished(("intro", 300_000), ("rift", 301_000)));

        Assert.That(report.TotalMs, Is.EqualTo(601_000));
        Assert.That(report.Findings[0], Is.EqualTo("Total 10:01 is over 10:00"));
    }

    [Test]
    public void ABeatNoTargetNames_DoesNotCountTowardTheTotal()
    {
        var report = Judge(Finished(("unlisted", 700_000)));

        Assert.That(report.TotalMs, Is.Zero);
        Assert.That(report.Findings, Is.Empty);
    }

    [Test]
    public void AStillRunOfThreeSeconds_IsAFinding_ButNotOfTwoPointNine()
    {
        var log = new RehearsalLog();
        log.Observe(0, Beat("watch", trip: true), false);
        log.Observe(65_000, Beat("watch"), true);
        log.Observe(68_000, Beat("watch", trip: true), false);
        log.Observe(70_000, Beat("watch"), true);
        log.Observe(72_900, Beat("watch", finished: true), false);

        Assert.That(log.Stills.Select(s => s.LengthMs), Is.EqualTo(new long[] { 3000, 2900 }));
        Assert.That(Judge(log).Findings, Is.EqualTo(new[] { "Nothing moved for 3.0 s at 1:05 in watch" }));
    }

    [Test]
    public void OnlyTheThirdBriefingOnward_IsHeldToTheLaterPace()
    {
        var budget = GlassMotion.Total(GlassPace.Later, true) + 200;
        var log = new RehearsalLog();
        long at = 0;
        foreach (var length in new[] { budget + 1, budget + 1, budget + 1 })
        {
            log.Observe(at, Beat("a", briefing: true, revealing: true), false);
            at += length;
            log.Observe(at, Beat("a", briefing: true), false);
            at += 10;
        }

        log.Observe(at, Beat("a", finished: true), false);
        var findings = Judge(log).Findings;

        Assert.That(findings, Has.Count.EqualTo(1));
        Assert.That(findings[0], Does.StartWith("Briefing 3 took ").And.Contain(" s to reveal, over ").And.EndWith(" s"));
    }

    [Test]
    public void ABeatOneMillisecondOverItsTarget_PrintsARunOverTheTarget_NeverEqualToIt()
    {
        var report = Judge(Finished(("lawyer", 30_001)));

        Assert.That(report.Findings, Is.EqualTo(new[] { "Beat 5 (The lawyer) ran 0:31 against a target of 0:30" }));
        Assert.That(report.ToMarkdown("1920x1080", PresenterPace.Calm), Does.Contain("| 5 | The lawyer | 0:30 | 0:30 | 0:00 |\n"));
    }

    [Test]
    public void ATotalOrAWaitOneMillisecondOver_PrintsOverItsLimit_NeverEqualToIt()
    {
        var log = new RehearsalLog();
        log.Observe(0, Beat("intro"), false);
        log.Observe(299_999, Beat("lawyer", revealing: true), false);
        log.Observe(330_000, Beat("rift"), false);
        log.Observe(600_001, Beat("rift", finished: true), false);
        var findings = Judge(log).Findings;

        Assert.That(findings, Has.Member("Total 10:01 is over 10:00"));
        Assert.That(findings, Has.Member("Beat 5 (The lawyer) spent 0:31 waiting on the game, more than its target of 0:30"));
    }

    [Test]
    public void ARevealOneMillisecondOverBudget_PrintsATenthOverTheBudget_NeverTheSameTenth()
    {
        var budget = GlassMotion.Total(GlassPace.Later, true) + 200;
        var log = new RehearsalLog();
        for (var i = 0; i < 2; i++)
        {
            log.Observe(i * 10_000, Beat("a", briefing: true, revealing: true), false);
            log.Observe(i * 10_000 + 1, Beat("a", briefing: true), false);
        }

        log.Observe(20_000, Beat("a", briefing: true, revealing: true), false);
        log.Observe(20_000 + budget + 1, Beat("a", briefing: true), false);
        log.Observe(30_000, Beat("a", finished: true), false);

        // The reveal's tenths rounded up, the budget's rounded down: one millisecond over must show.
        var over = (budget + 1 + 99) / 100;
        var under = budget / 100;
        Assert.That(Judge(log).Findings, Is.EqualTo(new[]
        {
            $"Briefing 3 took {over / 10}.{over % 10} s to reveal, over {under / 10}.{under % 10} s",
        }));
        Assert.That(over, Is.GreaterThan(under));
    }

    [Test]
    public void FindingTimes_CountFromTheFirstFrameTheLogTookIn_AsTheTableDoes()
    {
        var log = new RehearsalLog();
        log.Observe(2_000, Beat("intro"), false);
        log.Observe(5_000, Beat("rift"), true);
        log.Observe(9_000, Beat("rift"), false);
        log.Observe(12_000, Beat("rift"), false);
        log.Stop("press LAUNCH", "LAUNCH refused six times");
        var report = Judge(log);

        Assert.That(log.Stills, Is.EqualTo(new[] { new StillRun("rift", 3_000, 4_000) }));
        Assert.That(report.Findings, Is.EqualTo(new[] { "Nothing moved for 4.0 s at 0:03 in rift" }));
        Assert.That(report.Incomplete, Is.EqualTo("could not press LAUNCH (LAUNCH refused six times) in rift at 0:10"));
    }

    [Test]
    public void ARevealExactlyAtTheBudget_IsNotAFinding()
    {
        var budget = GlassMotion.Total(GlassPace.Later, true) + 200;
        var log = new RehearsalLog();
        for (var i = 0; i < 2; i++)
        {
            log.Observe(i * 10_000, Beat("a", briefing: true, revealing: true), false);
            log.Observe(i * 10_000 + 1, Beat("a", briefing: true), false);
        }

        log.Observe(20_000, Beat("a", briefing: true, revealing: true), false);
        log.Observe(20_000 + budget, Beat("a", briefing: true), false);
        log.Observe(30_000, Beat("a", finished: true), false);

        Assert.That(Judge(log).Findings, Is.Empty);
    }

    [Test]
    public void IncompleteLog_ExitsTwo_AndNamesTheStepAndBeat()
    {
        var log = new RehearsalLog();
        log.Observe(0, Beat("build_pad"), false);
        log.Observe(50_000, Beat("build_pad"), false);
        log.Stop("press CONFIRM BUILD", "not on screen");
        var report = Judge(log);

        Assert.That(report.Incomplete, Is.EqualTo("could not press CONFIRM BUILD (not on screen) in build_pad at 0:50"));
        Assert.That(report.ExitCode, Is.EqualTo(2));
        Assert.That(report.Rows[1].RunMs, Is.EqualTo(50_000));
        Assert.That(report.ToMarkdown("1920x1080", PresenterPace.Calm), Does.Contain("Result: INCOMPLETE — could not press CONFIRM BUILD"));
    }

    [Test]
    public void ALogThatNeverFinished_IsIncomplete_EvenWithoutAStop()
    {
        var log = new RehearsalLog();
        log.Observe(0, Idle, false);
        log.Observe(1000, Idle, false);

        Assert.That(Judge(log).Incomplete, Is.EqualTo("the demo did not finish"));
    }

    [Test]
    public void TheMarkdown_IsTheTableAndSections_WithUnixLineEndings()
    {
        var log = new RehearsalLog();
        log.Observe(0, Beat("intro", briefing: true, revealing: true), false);
        log.Observe(1000, Beat("intro", briefing: true), true);
        log.Observe(2000, Beat("intro", finished: true), false);

        var markdown = Judge(log).ToMarkdown("1920x1080", PresenterPace.Calm);

        Assert.That(markdown, Does.StartWith("# Demo rehearsal\n"));
        Assert.That(markdown, Does.Contain("Window: 1920x1080 · Presenter pace: briefing 6.0 s, plate 5.0 s\n"));
        Assert.That(markdown, Does.Contain("| # | Beat | Target | Run | Waiting |\n"));
        Assert.That(markdown, Does.Contain("| 0 | Intro | 0:30 | 0:02 | 0:01 |\n"));
        Assert.That(markdown, Does.Contain("| | Total | 10:00 | 0:02 | |\n"));
        Assert.That(markdown, Does.Contain("## Findings\n- none\n"));
        Assert.That(markdown, Does.Contain("## Briefings\n1. 1.0 s\n"));
        Assert.That(markdown, Does.EndWith("\n"));
        Assert.That(markdown, Does.Not.Contain("\r"));
    }

    [Test]
    public void Parse_WithoutTheSwitch_IsNull_EvenWithAnOutDirectory()
    {
        Assert.That(RehearsalArguments.Parse(new[] { "--rehearse-out", "C:/x" }), Is.Null);
        Assert.That(RehearsalArguments.Parse(Array.Empty<string>()), Is.Null);
    }

    [Test]
    public void Parse_TakesTheOutDirectory_OrFallsBackToUserData()
    {
        Assert.That(RehearsalArguments.Parse(new[] { "--rehearse" })!.OutDir, Is.EqualTo(RehearsalArguments.DefaultOut));
        Assert.That(RehearsalArguments.Parse(new[] { "--rehearse", "--rehearse-out", "C:/r" })!.OutDir, Is.EqualTo("C:/r"));
        Assert.That(RehearsalArguments.Parse(new[] { "--rehearse", "--rehearse-out", "--x" })!.OutDir, Is.EqualTo(RehearsalArguments.DefaultOut));
        Assert.That(RehearsalArguments.Parse(new[] { "--rehearse", "--rehearse-out" })!.OutDir, Is.EqualTo(RehearsalArguments.DefaultOut));
    }

    [Test]
    public void Parse_ReadsAtTheCalmPace_UnlessAskedForTheVideoOne()
    {
        Assert.That(RehearsalArguments.Parse(new[] { "--rehearse" })!.Pace, Is.EqualTo(PresenterPace.Calm));
        Assert.That(RehearsalArguments.Parse(new[] { "--rehearse", "--rehearse-pace", "fast" })!.Pace, Is.EqualTo(PresenterPace.Calm));
        Assert.That(RehearsalArguments.Parse(new[] { "--rehearse", "--rehearse-pace" })!.Pace, Is.EqualTo(PresenterPace.Calm));

        var video = RehearsalArguments.Parse(new[] { "--rehearse", "--rehearse-out", "C:/r", "--rehearse-pace", "video" })!;
        Assert.That(video.Pace, Is.EqualTo(PresenterPace.Video));
        Assert.That(video.OutDir, Is.EqualTo("C:/r"));
    }
}
