using Dimenship.Core.Programs;
using Dimenship.ShellModel.Demo;
using Dimenship.ShellModel.Missions;
using NUnit.Framework;

namespace Dimenship.ShellModel.Tests;

/// <summary>
/// What the presenter says, and the subtitles made of it (<c>docs/superpowers/specs/2026-12-30-pgc-demo-fights-design.md</c>). The words are the
/// owner's to change, so these hold what a change can break without anybody seeing it: a line that no longer fits its beat, a number the simulation
/// no longer gives, and a sheet that says other words than the video.
/// </summary>
public class PresenterLinesTests
{
    [Test]
    public void EveryLine_IsOfABeatOfTheDemo_AndTheyAreInItsOrder()
    {
        var beats = PublisherDemo.Beats.Take(PublisherDemo.DemoBeatCount).Select(b => b.Id).ToList();

        Assert.That(PresenterLines.All.Select(l => l.BeatId).Where(id => !beats.Contains(id)), Is.Empty);
        Assert.That(PresenterLines.All.Select(l => beats.IndexOf(l.BeatId)), Is.Ordered);
        Assert.That(PresenterLines.All.Select(l => l.BeatId), Has.No.Member("intro").And.No.Member("lawyer").And.No.Member("reply"), "the glass has those words to itself");
    }

    [Test]
    public void TheLinesOfARow_FitItsTarget()
    {
        foreach (var row in RehearsalTargets.D1)
        {
            Assert.That(PresenterLines.All.Where(l => row.BeatIds.Contains(l.BeatId)).Sum(l => l.Ms), Is.LessThanOrEqualTo(row.TargetMs), row.Name);
        }
    }

    [Test]
    public void EveryLine_IsInThePresentersSheet()
    {
        var sheet = string.Join(' ', File.ReadAllText(Path.Combine(TestContext.CurrentContext.TestDirectory, "publisher-demo-rehearsal-sheet.md")).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

        Assert.That(PresenterLines.All.Select(l => l.Words).Where(words => !sheet.Contains(words)), Is.Empty);
    }

    [Test]
    public void TheNumbersSaid_AreTheSimulations()
    {
        var engine = new Vessel(Vessel.Campaign).Engine;
        DemoPlaythrough.Run(engine, Vessel.Catalog, PublisherDemo.CreateDirector());
        var played = engine.Snapshot;
        var first = played.Missions.First(m => m.Run?.Swarm is not null);
        var written = played.Programs.Single(p => p.Id.IsWritten && p.For == ProgramFor.OfPurpose(Fights.Fighting));
        var field = PastFields.Of(played, Vessel.Catalog).Single(f => f.Trip.Id == first.Id);

        var twenty = SimulatedFights.Fly(field, SimulatedTrip.AsFlown(field).Select(c => c with { Program = written }).ToList(), Vessel.Catalog);

        Assert.That((twenty.Flown.Won, twenty.Totals.Won, twenty.Flown.Broken, twenty.Totals.Broken), Is.EqualTo((11, 18, 3, 10)));
        Assert.That(PresenterLines.All.Select(l => l.Words), Has.Some.Contains("Eleven wins of twenty as they were. Eighteen now. And ten broken parts where there were three"));
        var down = Enumerable.Range(0, first.Run!.Drones.Count).Count(drone => first.Run.DroneDownAt(drone) is not null);
        Assert.That((down, first.Run.Drones.Count), Is.EqualTo((2, 3)));
        Assert.That(PresenterLines.All.Select(l => l.Words), Has.Some.StartsWith("Two drones down, one left"));
    }

    [Test]
    public void ALine_TakesAsLongAsItsWordsDo_AndNeverLessThanAGlance()
    {
        Assert.That(new PresenterLine("rift", null, "One two three four five six seven eight nine ten").Ms, Is.EqualTo(4_000));
        Assert.That(new PresenterLine("rift", null, "Now").Ms, Is.EqualTo(1_500));
    }

    /// <summary>A step is found by how its move's words begin, so the numbers and names a move says after that may change.</summary>
    [Test]
    public void ALineIsFound_ByItsBeatAndHowTheMovesWordsBegin()
    {
        var lowered = PresenterLines.At("fix_fighters", "type 15 over the 30 in IF armour is < 30 %");

        Assert.That(lowered?.Words, Is.EqualTo("So I lower it. Fifteen."));
        Assert.That(PresenterLines.At("fix_fighters", null)?.Words, Does.StartWith("Two drones down"), "with no step, the glass's");
        Assert.That(PresenterLines.At("ship_wreck", "type 15 over the 30 in IF armour is < 30 %"), Is.Null);
        Assert.That(PresenterLines.At("fix_fighters", "open Programs"), Is.Null);
    }

    [Test]
    public void TwoLines_NeverOverlap()
    {
        var track = new SubtitleTrack();
        track.Say(new PresenterLine("rift", null, "One two three four five six."), 1_000);
        Assert.That(track.BusyUntilMs, Is.EqualTo(3_400));

        track.Say(new PresenterLine("rift", null, "Seven eight nine ten eleven."), 2_000);

        Assert.That(track.BusyUntilMs, Is.EqualTo(5_400), "it waits its turn");
        Assert.That(track.ToSrt(), Does.Contain("2\n00:00:03,400 --> 00:00:05,400\nSeven"));
    }

    [Test]
    public void ASubtitleFile_IsNumbered_AndTimedInItsOwnForm()
    {
        var track = new SubtitleTrack();
        track.Say(new PresenterLine("rift", null, "One two three four five six."), 1_000);

        Assert.That(track.ToSrt(), Is.EqualTo("1\n00:00:01,000 --> 00:00:03,400\nOne two three four five six.\n\n"));
    }

    /// <summary>A cue longer than two short rows does not fit the strip under the picture, and runs over the trip or the replay it is about.</summary>
    [Test]
    public void EveryCue_IsTwoShortRowsAtMost_AndNoWordIsLost()
    {
        var track = new SubtitleTrack();
        foreach (var line in PresenterLines.All)
            track.Say(line, track.BusyUntilMs);

        var cues = track.ToSrt().Split("\n\n", StringSplitOptions.RemoveEmptyEntries).Select(cue => cue.Split('\n')).ToList();

        Assert.That(cues.Select((cue, i) => cue[0] == $"{i + 1}"), Is.All.True);
        Assert.That(cues.Select(cue => cue.Length - 2), Is.All.InRange(1, 2));
        Assert.That(cues.SelectMany(cue => cue.Skip(2)).Select(row => row.Length), Is.All.LessThanOrEqualTo(SubtitleTrack.RowLength));
        Assert.That(string.Join(' ', cues.SelectMany(cue => cue.Skip(2))), Is.EqualTo(string.Join(' ', PresenterLines.All.Select(l => l.Words))));
        Assert.That(cues.Zip(cues.Skip(1)).All(pair => string.CompareOrdinal(pair.First[1][17..], pair.Second[1][..12]) <= 0), Is.True, "each ends before the next begins");
    }

    [Test]
    public void ThePaceToTalkAt_IsAskedForByName_AndIsTheOnlyOneThatSpeaks()
    {
        Assert.That(RehearsalArguments.Parse(new[] { "--rehearse", "--rehearse-pace", "talk" })!.Pace, Is.EqualTo(PresenterPace.Talk));
        Assert.That((PresenterPace.Talk.Speaks, PresenterPace.Calm.Speaks, PresenterPace.Video.Speaks), Is.EqualTo((true, false, false)));
        Assert.That(PresenterPace.Talk.WatchesWaits, Is.False, "a presenter presses F8");
    }
}
