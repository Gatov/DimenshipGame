using Dimenship.Core.Content;
using Dimenship.Core.Simulation;
using Dimenship.Core.State.Save;

namespace Dimenship.ShellModel.Demo;

/// <summary>
/// One recorded checkpoint: the kernel's save of the world and the shell's file for the director,
/// the two halves a restore needs and neither can stand in for the other.
/// </summary>
/// <param name="Stem">The file name without its kind, <see cref="DemoCheckpoint.Stem"/>.</param>
/// <param name="World">The world file's text, <c>\n</c> newlines only, ending in one.</param>
/// <param name="Demo">The demo file's text, <c>\n</c> newlines only.</param>
public sealed record RecordedCheckpoint(string Stem, string World, string Demo);

/// <summary>
/// The demo's checkpoints, made by playing the demo through and keeping the world and the director
/// at every beat it enters. Recording is a function of the content tree and the play-through
/// alone, so the shipped files can be compared with a fresh recording: a content edit that moves
/// the world (a recipe, a route length) makes them stale, and a test says so rather than letting a
/// presenter reset to a world that no longer matches the demo.
/// </summary>
public static class DemoCheckpoints
{
    /// <summary>The world file's name for a stem.</summary>
    public static string WorldFile(string stem) => stem + ".world.json";

    /// <summary>The demo file's name for a stem.</summary>
    public static string DemoFile(string stem) => stem + ".demo.json";

    /// <summary>
    /// Play the demo from a new game with the preset program, then the authored fix, and record a
    /// checkpoint at every beat entered, the starting beat included. The save writes platform
    /// newlines, so they are normalised here: the files in a checkout are LF, and a recording made
    /// on Windows must still compare equal to them.
    /// </summary>
    public static IReadOnlyList<RecordedCheckpoint> Record(ContentCatalog catalog, Scenario scenario)
    {
        var recorded = new List<RecordedCheckpoint>();
        DemoPlaythrough.Run(
            SimulationEngine.NewGame(catalog, scenario), catalog, scenario, PublisherDemo.CreateDirector(),
            ArchiveRetrieval.Preset, DemoPlaythrough.AuthoredFix,
            entered =>
            {
                var checkpoint = new DemoCheckpoint(entered.BeatId, entered.Director.Remember(), entered.Program);
                recorded.Add(new RecordedCheckpoint(
                    checkpoint.Stem,
                    WorldSave.Write(catalog, entered.Engine.State).Replace("\r\n", "\n") + "\n",
                    DemoCheckpointFile.Write(checkpoint).Replace("\r\n", "\n")));
            });
        return recorded;
    }
}
