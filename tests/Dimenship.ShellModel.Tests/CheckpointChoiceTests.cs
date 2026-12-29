using Dimenship.ShellModel.Demo;
using NUnit.Framework;

namespace Dimenship.ShellModel.Tests;

/// <summary>
/// Which checkpoint a presenter's key lands on, over the ones the shipped demo records: one a beat,
/// so the beat on screen names it and nothing else is needed.
/// </summary>
public class CheckpointChoiceTests
{
    private static IReadOnlyList<CheckpointEntry> Entries() =>
        DemoCheckpointsTests.Recorded()
            .Select(recorded => DemoCheckpointFile.Read(recorded.Demo).Checkpoint!)
            .Select(checkpoint => new CheckpointEntry(checkpoint.Director.Index, checkpoint.BeatId))
            .ToList();

    [Test]
    public void EveryBeat_ResetsToItsOwnCheckpoint()
    {
        var entries = Entries();

        foreach (var (beat, index) in PublisherDemo.Beats.Take(PublisherDemo.DemoBeatCount).Select((b, i) => (b, i)))
            Assert.That(CheckpointChoice.For(entries, beat.Id), Is.EqualTo(new CheckpointEntry(index, beat.Id)));
        Assert.That(entries, Has.Count.EqualTo(PublisherDemo.DemoBeatCount), "the campaign's lessons after the reply have none");
    }

    [Test]
    public void Stepping_MovesOneBeatEitherWay()
    {
        var entries = Entries();
        var lead = CheckpointChoice.For(entries, "lead")!;

        Assert.That(CheckpointChoice.Step(entries, lead, -1)!.BeatId, Is.EqualTo("watch"));
        Assert.That(CheckpointChoice.Step(entries, lead, +1)!.Index, Is.EqualTo(lead.Index + 1));
    }

    [Test]
    public void SteppingPastEitherEnd_HasNowhereToGo()
    {
        var entries = Entries();

        Assert.That(CheckpointChoice.Step(entries, entries[^1], +1), Is.Null);
        Assert.That(CheckpointChoice.Step(entries, entries[0], -1), Is.Null);
    }

    [Test]
    public void ABeatWithNoCheckpoint_IsNull()
    {
        Assert.That(CheckpointChoice.For(Entries(), "no_such_beat"), Is.Null);
    }
}
