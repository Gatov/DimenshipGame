using Dimenship.ShellModel.Demo;
using NUnit.Framework;

namespace Dimenship.ShellModel.Tests;

/// <summary>
/// Which checkpoint a presenter's key lands on, over the fourteen the shipped demo records. The
/// director's visit counts beats entered, and only on the scripted path does it equal a stem's
/// number, so a jump must be chosen by the beat on screen as well.
/// </summary>
public class CheckpointChoiceTests
{
    private static IReadOnlyList<CheckpointEntry> Entries() =>
        DemoCheckpointsTests.Recorded()
            .Select(recorded =>
            {
                var checkpoint = DemoCheckpointFile.Read(recorded.Demo).Checkpoint!;
                return new CheckpointEntry(
                    checkpoint.Director.Visit, checkpoint.BeatId, CheckpointChoice.Recorded(checkpoint.Director));
            })
            .ToList();

    [Test]
    public void OnThePresentersPath_EveryBeatResetsToItsOwnCheckpoint()
    {
        var entries = Entries();
        Assert.That(entries, Has.Count.EqualTo(14));

        foreach (var entry in entries)
        {
            var chosen = CheckpointChoice.For(entries, entry.BeatId, entry.Recorded, entry.Visit);
            Assert.That(chosen, Is.EqualTo(entry), $"visit {entry.Visit} ({entry.BeatId})");
        }
    }

    [Test]
    public void ASecondFailure_ResetsTheDebriefToTheSpottedOne_AndTheFixToTheFix()
    {
        var entries = Entries();

        Assert.That(CheckpointChoice.For(entries, "debrief", recorded: false, visit: 10)!.Visit, Is.EqualTo(8));
        Assert.That(CheckpointChoice.For(entries, "fix", recorded: false, visit: 11)!.Visit, Is.EqualTo(9));
    }

    [Test]
    public void AnEarlyFix_ResetsTheEvidencePlateToTheEvidenceCheckpoint()
    {
        Assert.That(CheckpointChoice.For(Entries(), "lead", recorded: true, visit: 9)!.Visit, Is.EqualTo(11));
    }

    [Test]
    public void AJumpToPrepare_LandsOnItsCheckpoint()
    {
        Assert.That(CheckpointChoice.For(Entries(), "prepare", recorded: true, visit: 12)!.Stem, Is.EqualTo("12-prepare"));
    }

    [Test]
    public void AJumpToReply_LandsOnItsCheckpoint()
    {
        Assert.That(CheckpointChoice.For(Entries(), "reply", recorded: true, visit: 13)!.Stem, Is.EqualTo("13-reply"));
    }

    [Test]
    public void SteppingFromAResolvedEntry_MovesOneVisitEitherWay()
    {
        var entries = Entries();
        var fix = CheckpointChoice.For(entries, "fix", recorded: false, visit: 11)!;

        Assert.That(CheckpointChoice.Step(entries, fix, -1)!.Visit, Is.EqualTo(8));
        Assert.That(CheckpointChoice.Step(entries, fix, +1)!.Visit, Is.EqualTo(10));
    }

    [Test]
    public void NextFromTheFinalBeat_HasNowhereToGo()
    {
        var entries = Entries();
        var last = entries[^1];

        Assert.That(CheckpointChoice.Step(entries, last, +1), Is.Null);
        Assert.That(CheckpointChoice.Step(entries, entries[0], -1), Is.Null);
    }

    [Test]
    public void ABeatWithNoCheckpoint_IsNull()
    {
        Assert.That(CheckpointChoice.For(Entries(), "no_such_beat", recorded: false, visit: 3), Is.Null);
        Assert.That(CheckpointChoice.For(Entries(), "intro", recorded: true, visit: 0), Is.Null);
    }
}
