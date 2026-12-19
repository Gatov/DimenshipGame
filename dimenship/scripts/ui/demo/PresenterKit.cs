using System;
using System.Collections.Generic;
using System.Linq;
using Dimenship.Core.State;
using Dimenship.Core.State.Save;
using Dimenship.ShellModel.Demo;
using Godot;

namespace Dimenship.Ui;

/// <summary>
/// What the presenter's keys do in a demo shell: jump to a recorded checkpoint (reset the beat,
/// step back or forward) and fast-forward through a wait. A plain class that <see cref="ShellRoot"/>
/// builds only for a demo, so a shell that is not one has no kit and the keys do nothing there.
/// <para>
/// The kit reads the checkpoint directory once, at construction, through <see cref="DirAccess"/>
/// and <see cref="FileAccess"/>: an export packs <c>res://</c> into an archive that
/// <c>System.IO</c> cannot see, which is the reason the content loader goes the same way.
/// Checkpoints are indexed by the visit number in their stem, because the debrief beat is visited
/// twice (once before the fix, once after) and two files carry its id. A jump is chosen by
/// <see cref="CheckpointChoice"/> from the beat on screen and whether the night has been
/// recorded, and not from the director's visit count: that count equals a stem's number only on
/// the scripted path, and a second failure or an early fix moves it off.
/// </para>
/// <para>
/// A jump reads both files and checks them before it changes anything, and collects every error it
/// finds into one <see cref="GD.PushError(string)"/>. A refused checkpoint therefore leaves the
/// running game exactly as it was: a presenter who pressed F7 on a stale recording is told so in
/// the log and stays where they were, never half-moved into a world the director disagrees with.
/// Only a whole, checked pair is handed to the restart <see cref="ShellRoot"/> owns, because that is
/// where the overlay, the parked views and the camera are, and the kit knows none of them.
/// </para>
/// </summary>
public sealed class PresenterKit
{
    /// <summary>Where the recorded checkpoints live, inside the project so an export packs them.</summary>
    public const string Directory = "res://demo/checkpoints/";

    private const string DemoSuffix = ".demo.json";

    private readonly SimulationDriver _driver;
    private readonly Func<DemoDirector> _director;
    private readonly DemoPorts _ports;
    private readonly Func<bool> _holdsInput;
    private readonly Action<WorldState, MissionProgram, DirectorMemory> _restart;
    private readonly List<CheckpointEntry> _entries = new();

    /// <param name="driver">The driver whose world is replaced and whose time is advanced.</param>
    /// <param name="director">
    /// The director now in use, read per press: a jump replaces it, and the kit must never hold the
    /// one a previous jump retired.
    /// </param>
    /// <param name="ports">The Programs mock as far as the director reads it, for fast-forward.</param>
    /// <param name="holdsInput">Whether a briefing or plate is up, which makes fast-forward a no-op.</param>
    /// <param name="restart">
    /// Puts a checked world, program and director memory in play: the shell's whole restart.
    /// </param>
    public PresenterKit(
        SimulationDriver driver,
        Func<DemoDirector> director,
        DemoPorts ports,
        Func<bool> holdsInput,
        Action<WorldState, MissionProgram, DirectorMemory> restart)
    {
        _driver = driver;
        _director = director;
        _ports = ports;
        _holdsInput = holdsInput;
        _restart = restart;
        Index();
    }

    public void Handle(PresenterCommand command)
    {
        switch (command)
        {
            case PresenterCommand.Reset:
                Jump(0);
                break;
            case PresenterCommand.Previous:
                Jump(-1);
                break;
            case PresenterCommand.Next:
                Jump(+1);
                break;
            case PresenterCommand.FastForward:
                FastForwardWait();
                break;
        }
    }

    /// <summary>
    /// Ignored while a briefing or plate is up: the world is meant to be standing still under one,
    /// and running an hour of it from behind a panel the presenter is reading aloud would move the
    /// vessel past what the panel describes.
    /// </summary>
    private void FastForwardWait()
    {
        if (_holdsInput())
        {
            return;
        }

        // Read once: nothing can edit the program or change the view inside this one loop, and the
        // program port converts the whole draft on every call.
        var director = _director();
        var program = _ports.Program();
        var open = _ports.ProgramOpen();
        FastForward.Run(
            () => _driver.Snapshot,
            () => _driver.AdvanceTicks(1),
            snapshot => director.WouldTick(snapshot, program, open),
            storyPending: director.ReplyPending);
    }

    /// <summary>
    /// Reads the checkpoint directory into visit order. Static, with the warnings handed back as
    /// text, so the jump keys and <see cref="VerifyAll"/> index the directory by one rule and a
    /// build cannot pass the verify switch on a file the keys would then skip.
    /// </summary>
    private static SortedDictionary<int, string> ReadStems(List<string> warnings)
    {
        var stems = new SortedDictionary<int, string>();
        var files = DirAccess.GetFilesAt(Directory);
        foreach (var file in files.Order(StringComparer.Ordinal))
        {
            if (!file.EndsWith(DemoSuffix, StringComparison.Ordinal))
            {
                continue;
            }

            var stem = file[..^DemoSuffix.Length];
            var dash = stem.IndexOf('-');
            if (dash <= 0 || !int.TryParse(stem[..dash], out var visit))
            {
                warnings.Add($"'{file}' does not start with a visit number, and is ignored.");
                continue;
            }

            if (!stems.TryAdd(visit, stem))
            {
                warnings.Add($"visit {visit} has two checkpoints ('{stems[visit]}' and '{stem}'); the first is kept.");
            }
        }

        return stems;
    }

    private void Index()
    {
        var warnings = new List<string>();
        foreach (var (visit, stem) in ReadStems(warnings))
        {
            var errors = new List<string>();
            var demo = ReadFile(Directory + DemoCheckpoints.DemoFile(stem), errors);
            var read = demo is null ? null : DemoCheckpointFile.Read(demo);
            if (read?.Checkpoint is { } checkpoint)
            {
                // An entry's stem is derived, so one whose file says otherwise would point a jump
                // at files that are not there. Load refuses it too; this says so up front.
                var entry = new CheckpointEntry(visit, checkpoint.BeatId, CheckpointChoice.Recorded(checkpoint.Director));
                if (entry.Stem == stem)
                {
                    _entries.Add(entry);
                }
                else
                {
                    warnings.Add($"{stem}.demo.json records '{checkpoint.Stem}', which is not the file's own stem, and is not offered to a jump; re-record the checkpoints.");
                }
            }
            else
            {
                warnings.Add($"{stem} cannot be read as a checkpoint ({string.Join("; ", errors.Concat(read?.Errors ?? Array.Empty<string>()))}) and is not offered to a jump.");
            }
        }

        foreach (var warning in warnings)
        {
            GD.PushWarning($"Presenter kit: {warning}");
        }

        if (_entries.Count == 0)
        {
            GD.PushWarning($"Presenter kit: no checkpoints under {Directory}; the jump keys will do nothing.");
        }
    }

    /// <summary>
    /// Reads and checks every shipped checkpoint the way a jump does, without moving anywhere, and
    /// answers one line per checkpoint: <c>"00-intro ok"</c>, or the stem followed by that
    /// checkpoint's errors, each with whether it passed, so the caller never reads a verdict back
    /// out of the wording. A warning about the directory counts as a failure. The jump path calls the same <see cref="Load"/>, so the two read and check
    /// by one rule. They are not the same test: a jump also restores the director, which can refuse
    /// a memory this does not look at, and builds an engine over the world, which this does not
    /// either. An ok line says the files read and agree with the content and the beat list, not that
    /// a jump to them has been tried.
    /// An empty directory answers one failed line saying so, never an empty list, because a build
    /// that lost its checkpoints would otherwise read as nothing wrong.
    /// </summary>
    public static IReadOnlyList<(string Line, bool Ok)> VerifyAll()
    {
        var warnings = new List<string>();
        var stems = ReadStems(warnings);
        var lines = warnings.Select(warning => ($"warning: {warning}", false)).ToList();

        if (stems.Count == 0)
        {
            lines.Add(($"no checkpoints under {Directory}", false));
            return lines;
        }

        foreach (var stem in stems.Values)
        {
            var errors = new List<string>();
            Load(stem, errors);
            lines.Add(errors.Count == 0
                ? ($"{stem} ok", true)
                : ($"{stem} FAILED:\n  " + string.Join("\n  ", errors), false));
        }

        return lines;
    }

    /// <summary>
    /// Resolves the checkpoint for the beat on screen, steps from it by <paramref name="delta"/> (0
    /// is a reset), and puts it in play. The recorded flag is read from the live director's memory
    /// by the rule that reads it from a file's, so the two cannot disagree.
    /// </summary>
    private void Jump(int delta)
    {
        var director = _director();
        var recorded = CheckpointChoice.Recorded(director.Remember());
        var here = CheckpointChoice.For(_entries, director.Current.Id, recorded, director.Visit);
        var target = here is null || delta == 0 ? here : CheckpointChoice.Step(_entries, here, delta);
        if (target is null)
        {
            GD.PushWarning(
                $"Presenter kit: there is no checkpoint {(delta == 0 ? "for" : delta < 0 ? "before" : "after")} " +
                $"the beat '{director.Current.Id}' (visit {director.Visit}).");
            return;
        }

        var stem = target.Stem;
        var errors = new List<string>();
        var loaded = Load(stem, errors);
        if (loaded is null)
        {
            Refuse(stem, errors);
            return;
        }

        _restart(loaded.Value.World, loaded.Value.Checkpoint.Program, loaded.Value.Checkpoint.Director);
    }

    /// <summary>
    /// Reads both files of a checkpoint and checks them against the catalog, the scenarios and the
    /// beat list, collecting every error. Null, with the errors filled, when anything is wrong.
    /// </summary>
    private static (WorldState World, DemoCheckpoint Checkpoint)? Load(string stem, List<string> errors)
    {
        var world = ReadFile(Directory + DemoCheckpoints.WorldFile(stem), errors);
        var demo = ReadFile(Directory + DemoCheckpoints.DemoFile(stem), errors);
        if (world is null || demo is null)
        {
            return null;
        }

        var save = WorldSave.Read(world, ShellContent.Catalog, ShellContent.Scenarios);
        errors.AddRange(save.Errors.Select(e => $"{stem}.world.json: {e}"));

        var read = DemoCheckpointFile.Read(demo);
        errors.AddRange(read.Errors.Select(e => $"{stem}.demo.json: {e}"));

        if (read.Checkpoint is { } checkpoint)
        {
            errors.AddRange(checkpoint.Check(PublisherDemo.Beats));
            if (checkpoint.Stem != stem)
            {
                errors.Add($"{stem}.demo.json: records '{checkpoint.Stem}', which is not the file's own stem; re-record the checkpoints");
            }
        }

        if (errors.Count > 0 || !save.Succeeded || !read.Succeeded)
        {
            return null;
        }

        return (save.State!, read.Checkpoint!);
    }

    private static string? ReadFile(string path, List<string> errors)
    {
        using var file = FileAccess.Open(path, FileAccess.ModeFlags.Read);
        if (file is null)
        {
            errors.Add($"{path}: cannot be read ({FileAccess.GetOpenError()})");
            return null;
        }

        return file.GetAsText();
    }

    private static void Refuse(string stem, IReadOnlyList<string> errors) =>
        GD.PushError($"Presenter kit: checkpoint {stem} refused, and nothing was changed:\n  " + string.Join("\n  ", errors));

    /// <summary>
    /// Lands a checkpoint's program in the Programs mock's Corridor Watch entry. The library is
    /// built through the view's own factory if it has not been yet, and the entry replaced, which
    /// also drops an edit the presenter had made, so a jump back to before the fix opens the preset
    /// and a jump to the fix beat opens the fix. Building it early for the preset changes nothing
    /// the view or the director can see: the factory's own entry is the same builder over the same
    /// preset.
    /// </summary>
    public static void PlaceProgram(ShellContext context, MissionProgram program)
    {
        var library = context.Programs ??= ProgramLibrary.Create();
        var entry = ProgramLibrary.CorridorWatchProgram(program);

        // A jump drops what was picked in Programs, and the view would then open on the first facility, where the
        // presenter expects the program the jump just placed.
        context.SelectedProgramKey = CorridorWatch.Key;
        var index = library.FindIndex(one => one.Key == CorridorWatch.Key);
        if (index >= 0)
        {
            library[index] = entry;
        }
        else
        {
            library.Insert(0, entry);
        }
    }
}
