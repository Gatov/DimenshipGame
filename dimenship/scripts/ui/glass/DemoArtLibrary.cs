using System.Collections.Generic;
using Dimenship.Shell;
using Godot;

namespace Dimenship.Ui;

/// <summary>
/// One piece of the demo's line art as loaded. <see cref="Svg"/> is the source, null exactly when
/// the file is missing, and then <see cref="Problem"/> names the path. <see cref="Drawing"/> is the
/// art read as strokes, whose ink a scan runs over (<see cref="InkBox"/>), null when the file is missing or reaches outside the
/// traceable subset; art outside the subset is not a problem, because its picture is
/// still whole, and it is scanned over its whole canvas. <see cref="Shift"/> is the drawing split at
/// its shift layer (<see cref="SvgShiftLayer"/>), null for a drawing with none, which is every one
/// but the intro's vessel; a plate lets that layer go once its sentence is read.
/// </summary>
public sealed record DemoArtEntry(string Path, string? Svg, SvgDrawing? Drawing, string? Problem, SvgShiftLayer? Shift = null);

/// <summary>
/// Loads the line art a demo plate or briefing draws (<see cref="Dimenship.ShellModel.Demo.Beat.Art"/>),
/// by its path relative to <c>res://assets/</c>, a bot's with its tool on it included (<see cref="MountedArt.Join"/>), and reads it once as strokes for
/// <see cref="LaserArt"/>.
/// <para>
/// Files are read through <see cref="FileAccess"/>, as <see cref="MissionArtLibrary"/> reads a
/// scene, never <c>System.IO</c>: an export packs <c>res://</c>, and a path on disk would find
/// nothing on the presenter's laptop. The SVGs import as Keep File so that their source is there
/// to read.
/// </para>
/// <para>
/// Each path is loaded once per process and its problem warned once. A broken file does not mend
/// itself, and the intro is shown again on every F6 back to it; a library that read per plate
/// would log the same warning on each jump and parse the same drawing each time.
/// </para>
/// </summary>
public static class DemoArtLibrary
{
    private const string Root = "res://assets";

    private static readonly Dictionary<string, DemoArtEntry> Entries = new();

    /// <summary>The art at <paramref name="path"/> (relative to <c>res://assets/</c>), loaded on first use.</summary>
    public static DemoArtEntry Load(string path)
    {
        if (!Entries.TryGetValue(path, out var entry))
        {
            entry = Read(path);
            Entries[path] = entry;
        }

        return entry;
    }

    private static string? Source(string path) =>
        FileAccess.FileExists($"{Root}/{path}") ? FileAccess.GetFileAsString($"{Root}/{path}") : null;

    private static DemoArtEntry Read(string path)
    {
        var (svg, problem) = MountedArt.Read(path, Source);
        if (problem is not null)
        {
            GD.PushWarning($"Demo art: {problem}.");
        }

        if (svg is null)
        {
            return new DemoArtEntry(path, null, null, problem);
        }

        var parsed = SvgStrokes.Parse(svg);

        // Only the first warning: the rest are the same author's same file, and one is enough to
        // send them to it. The art still shows, so this is a note and not a fault.
        if (parsed.Drawing is null && parsed.Warnings.Count > 0)
        {
            GD.PushWarning(
                $"Demo art: '{path}' is outside the traceable subset ({parsed.Warnings[0]}); its reveal runs over its whole canvas.");
        }

        // A shift layer only for a drawing whose strokes can be read: the same reader has to say what the layer holds.
        var shift = parsed.Drawing is null ? null : SvgShiftLayer.Split(svg);
        return new DemoArtEntry(path, svg, parsed.Drawing, null, shift);
    }
}
