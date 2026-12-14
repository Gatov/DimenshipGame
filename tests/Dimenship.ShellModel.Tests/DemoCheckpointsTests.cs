using Dimenship.Core.Simulation;
using Dimenship.Core.State.Save;
using Dimenship.ShellModel.Demo;
using Dimenship.ShellModel.Story;
using NUnit.Framework;

namespace Dimenship.ShellModel.Tests;

/// <summary>
/// The shipped checkpoints: recorded by playing the demo, restorable to the same finish, and
/// failing the build when the content moves under them.
/// </summary>
public class DemoCheckpointsTests
{
    private const string Regenerate =
        "dotnet run --project tools/Dimenship.DemoCheckpoints -- dimenship/content dimenship/demo/checkpoints";

    /// <summary>
    /// One recording for every test that only reads it: a recording plays the whole demo. It holds
    /// only strings, so sharing it lets no test change another's. The byte-identity test records
    /// once more, fresh, to compare two independent runs.
    /// </summary>
    internal static IReadOnlyList<RecordedCheckpoint> Recorded() => Shared.Value;

    private static readonly Lazy<IReadOnlyList<RecordedCheckpoint>> Shared =
        new(() => DemoCheckpoints.Record(Vessel.Catalog, Vessel.Campaign));

    [Test]
    public void Recording_GivesOneCheckpointPerBeatEntered_NamedByVisitAndBeat()
    {
        Assert.That(Recorded().Select(c => c.Stem), Is.EqualTo(new[]
        {
            "00-intro", "01-build_pad", "02-extraction_bot", "03-rift", "04-lawyer", "05-evidence_bot",
            "06-program", "07-watch", "08-debrief", "09-fix", "10-debrief", "11-lead", "12-prepare", "13-reply",
        }));
    }

    /// <summary>
    /// The tick SUBMIT TO MARA was pressed is the director's to remember, because her reply is timed
    /// from it: a jump to the wait or the reply must restore it, or the presenter's F5 there would
    /// wait on a reply that never comes. The lead's own checkpoint is recorded as the plate rises,
    /// before the press, so it holds none.
    /// </summary>
    [Test]
    public void EveryCheckpointFrom_Lead_On_RemembersTheSubmitTick()
    {
        var submitted = Recorded().ToDictionary(c => c.Stem, c => DemoCheckpointFile.Read(c.Demo).Checkpoint!.Director.LeadSubmittedAt);

        Assert.That(submitted["12-prepare"], Is.Not.Null);
        Assert.That(submitted["13-reply"], Is.EqualTo(submitted["12-prepare"]));
        Assert.That(submitted.Where(s => s.Key is not ("12-prepare" or "13-reply")).Select(s => s.Value), Is.All.Null);
    }

    [Test]
    public void Recording_Twice_IsByteIdentical()
    {
        var fresh = DemoCheckpoints.Record(Vessel.Catalog, Vessel.Campaign);
        Assert.That(fresh, Is.EqualTo(Recorded()));
        Assert.That(fresh.All(c => !c.World.Contains('\r') && !c.Demo.Contains('\r')));
    }

    [Test]
    public void EveryCheckpoint_Restores_AndPlaysOnToTheSameFinish()
    {
        foreach (var recorded in Recorded())
        {
            var load = WorldSave.Read(recorded.World, Vessel.Catalog, new[] { Vessel.Campaign });
            Assert.That(load.Succeeded, Is.True, $"{recorded.Stem} world: {string.Join("; ", load.Errors)}");

            var read = DemoCheckpointFile.Read(recorded.Demo);
            Assert.That(read.Succeeded, Is.True, $"{recorded.Stem} demo: {string.Join("; ", read.Errors)}");
            var checkpoint = read.Checkpoint!;
            Assert.That(checkpoint.Check(PublisherDemo.Beats), Is.Empty, recorded.Stem);

            var director = PublisherDemo.CreateDirector();
            director.Restore(checkpoint.Director);
            var engine = new SimulationEngine(Vessel.Catalog, load.State!);

            var debriefs = new List<OutcomeKind>();
            DemoPlaythrough.Run(engine, Vessel.Catalog, Vessel.Campaign, director, checkpoint.Program,
                DemoPlaythrough.AuthoredFix,
                e =>
                {
                    if (e.BeatId == "debrief")
                        debriefs.Add(e.Director.LastDebrief!.Outcome.Kind);
                });

            Assert.That(director.Stage, Is.EqualTo(DirectorStage.Finished), $"{recorded.Stem} stuck on {director.Current.Id}");
            Assert.That(director.LastDebrief!.Outcome.Kind, Is.EqualTo(OutcomeKind.Recorded), recorded.Stem);
            if (checkpoint.Director.Visit < 8)
                Assert.That(debriefs[0], Is.EqualTo(OutcomeKind.Spotted), $"{recorded.Stem} first debrief");
        }
    }

    [Test]
    public void EveryCheckpoint_IsACampaign_AndTheLawyersRequestIsRecordedFromTheBeatAfterHers()
    {
        foreach (var recorded in Recorded())
        {
            var state = WorldSave.Read(recorded.World, Vessel.Catalog, new[] { Vessel.Campaign }).State!;
            var afterTheLawyer = string.CompareOrdinal(recorded.Stem, "05") >= 0;

            Assert.That(state.ScenarioId, Is.EqualTo("campaign"), recorded.Stem);
            Assert.That(state.StoryLocks, Is.True, recorded.Stem);
            Assert.That(state.StoryFlags, afterTheLawyer ? Is.EqualTo(new[] { LawyerRequest.Flag }) : Is.Empty, recorded.Stem);
        }
    }

    [Test]
    public void TheShippedCheckpoints_AreWhatRecordingGivesToday()
    {
        var directory = Path.Combine(AppContext.BaseDirectory, "checkpoints");
        var shipped = Directory.GetFiles(directory, "*.json").Select(Path.GetFileName).Order(StringComparer.Ordinal).ToList();
        var recorded = Recorded();
        var expected = recorded.SelectMany(c => new[] { DemoCheckpoints.WorldFile(c.Stem), DemoCheckpoints.DemoFile(c.Stem) })
            .Order(StringComparer.Ordinal).ToList();

        Assert.That(shipped, Is.EqualTo(expected), $"The shipped checkpoints name different stems. Regenerate them with: {Regenerate}");

        foreach (var c in recorded)
        {
            Assert.That(Normalised(Path.Combine(directory, DemoCheckpoints.WorldFile(c.Stem))), Is.EqualTo(c.World),
                $"{c.Stem} world is stale. Regenerate the checkpoints with: {Regenerate}");
            Assert.That(Normalised(Path.Combine(directory, DemoCheckpoints.DemoFile(c.Stem))), Is.EqualTo(c.Demo),
                $"{c.Stem} demo is stale. Regenerate the checkpoints with: {Regenerate}");
        }
    }

    private static string Normalised(string path) => File.ReadAllText(path).Replace("\r\n", "\n");
}
