using System.Collections.Generic;
using System.Linq;
using Dimenship.Shell;
using Dimenship.ShellModel.Launch;
using Godot;

namespace Dimenship.Ui;

/// <summary>
/// The craft's drawing and where its bays sit on it, for the launch holoscreen (launch holoscreen
/// spec, Decision 6): <c>missions/glyphs/craft.json</c>, read by <see cref="FrameArtSerializer"/> as a
/// loadout frame's sockets are, beside the <c>craft.svg</c> the Missions feed stands on a scene. One
/// drawing for both, so the craft the player crews is the craft they then watch fly.
/// <para>
/// The Godot half of the sidecar's check, as <see cref="FrameArtLibrary"/> is for a frame: the bay
/// ids against the bays the screen draws, and whether the artwork exists. Any warning means no art:
/// the screen stacks the bay boxes in a column and names the first problem, and the launch still
/// works, because nothing in the composer depends on the drawing. Read once per process and warned
/// once, as a broken file does not mend itself.
/// </para>
/// </summary>
public static class CraftBayArt
{
    private const string Folder = "res://assets/missions/glyphs";
    private const string SidecarFile = "craft.json";

    private static readonly Dictionary<int, FrameArtEntry> Entries = new();

    /// <summary>The bay sockets the screen draws, in bay order: <c>bay_1</c>, <c>bay_2</c>.</summary>
    public static IReadOnlyList<string> BayIds(int bays) =>
        Enumerable.Range(1, bays).Select(bay => $"bay_{bay}").ToList();

    /// <summary>
    /// The sidecar and the drawing's source, or the warnings saying why not, checked against the
    /// <paramref name="bays"/> bays the screen draws (<see cref="LaunchComposer.Bays"/>, one per bay of
    /// the pad's craft). Cached by that count, because a cache keyed on nothing would answer a second
    /// count with the first one's check.
    /// </summary>
    public static FrameArtEntry Load(int bays)
    {
        if (!Entries.TryGetValue(bays, out var entry))
        {
            entry = Read(bays);
            Entries[bays] = entry;
        }

        return entry;
    }

    private static FrameArtEntry Read(int bays)
    {
        var path = $"{Folder}/{SidecarFile}";
        var warnings = new List<string>();
        FrameArt? art = null;
        string? svg = null;

        if (!FileAccess.FileExists(path))
        {
            warnings.Add("no placement file");
        }
        else
        {
            var result = FrameArtSerializer.Load(FileAccess.GetFileAsString(path));
            warnings.AddRange(result.Warnings);

            if (result.Art is { } parsed)
            {
                warnings.AddRange(FrameArtSerializer.Check(parsed, "craft", BayIds(bays)));

                var artwork = $"{Folder}/{parsed.Artwork}";
                if (FileAccess.FileExists(artwork))
                {
                    svg = FileAccess.GetFileAsString(artwork);
                }
                else
                {
                    warnings.Add($"artwork '{parsed.Artwork}' is missing");
                }

                art = parsed;
            }
        }

        if (warnings.Count == 0)
        {
            return new FrameArtEntry(art, svg, warnings);
        }

        var named = warnings.Select(warning => $"{SidecarFile}: {warning}").ToList();
        foreach (var warning in named)
        {
            GD.PushWarning($"Craft art: {warning}");
        }

        return new FrameArtEntry(null, null, named);
    }
}
