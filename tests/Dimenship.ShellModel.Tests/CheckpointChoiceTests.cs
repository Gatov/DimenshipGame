using Dimenship.ShellModel.Demo;
using NUnit.Framework;

namespace Dimenship.ShellModel.Tests;

/// <summary>
/// Which checkpoint a presenter's key lands on, over the twelve the shipped demo records. The
/// director's visit counts beats entered, and only on the scripted path does it equal a stem's
/// number, so a jump must be chosen by the beat on screen as well.
/// </summary>
public class CheckpointChoiceTests
{
    private static IReadOnlyList<CheckpointEntry> Entries() =>
        DemoCheckpoints.Record(Vessel.Catalog, Vessel.Scenario)
            .Select(recorded =>
            {
                var checkpoint = DemoCheckpointFile.Read(recorded.Demo).Checkpoint!;
                return new CheckpointEntry(
                    checkpoint.Director.Visit, checkpoint.BeatId, CheckpointChoice.Recovered(checkpoint.Director));
            })
            .ToList();

    [Test]
    public void OnThePresentersPath_EveryBeatResetsToItsOwnCheckpoint()
    {
        var entries = Entries();
        Assert.That(entries, Has.Count.EqualTo(12));

        foreach (var entry in entries)
        {
            var chosen = CheckpointChoice.For(entries, entry.BeatId, entry.Recovered, entry.Visit);
            Assert.That(chosen, Is.EqualTo(entry), $"visit {entry.Visit} ({entry.BeatId})");
        }
    }

    [Test]
    public void ASecondFailure_ResetsTheDebriefToTheScorchedOne_AndTheFixToTheFix()
    {
        var entries = Entries();

        Assert.That(CheckpointChoice.For(entries, "debrief", recovered: false, visit: 10)!.Visit, Is.EqualTo(8));
        Assert.That(CheckpointChoice.For(entries, "fix", recovered: false, visit: 11)!.Visit, Is.EqualTo(9));
    }

    [Test]
    public void AnEarlyFix_ResetsTheEvidencePlateToTheEvidenceCheckpoint()
    {
        Assert.That(CheckpointChoice.For(Entries(), "evidence", recovered: true, visit: 9)!.Visit, Is.EqualTo(11));
    }

    [Test]
    public void SteppingFromAResolvedEntry_MovesOneVisitEitherWay()
    {
        var entries = Entries();
        var fix = CheckpointChoice.For(entries, "fix", recovered: false, visit: 11)!;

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
        Assert.That(CheckpointChoice.For(Entries(), "no_such_beat", recovered: false, visit: 3), Is.Null);
        Assert.That(CheckpointChoice.For(Entries(), "intro", recovered: true, visit: 0), Is.Null);
    }
}
