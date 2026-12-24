using System.Collections.Generic;
using System.Linq;
using Dimenship.Shell;
using Godot;

namespace Dimenship.Ui;

/// <summary>
/// The craft's drawing and where its bays sit on it, for the launch holoscreen (launch holoscreen
/// spec, Decision 6): <c>missions/glyphs/craft.json</c>, read by <see cref="FrameArtSerializer"/> as a
/// loadout frame's sockets are, beside the <c>craft.svg</c> the Missions feed stands on a scene. One
/// drawing for both, so the craft the player crews is the craft they then watch fly.
/// <para>
/// The Godot half of the sidecar's check, as <see cref="MissionArtLibrary"/> is for a scene: that the
/// placement is the craft's and that the artwork exists. Whether every bay the screen draws has an
/// anchor is <see cref="BayLayout"/>'s question, because it depends on how many bays the pad's craft
/// has and which of them stand on leaders (a bay in the strip past four needs none), and the screen
/// asks it there. Any warning means no art: the screen stacks the bay boxes in a column and names the
/// first problem, and the launch still works, because nothing in the composer depends on the drawing.
/// Read once per process and warned once, as a broken file does not mend itself.
/// </para>
/// </summary>
public static class CraftBayArt
{
    private const string Folder = "res://assets/missions/glyphs";
    private const string SidecarFile = "craft.json";

    private static FrameArtEntry? _entry;

    /// <summary>The sidecar and the drawing's source, or the warnings saying why not.</summary>
    public static FrameArtEntry Load() => _entry ??= Read();

    private static FrameArtEntry Read()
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
                if (parsed.Frame != "craft")
                {
                    warnings.Add($"placement is for frame '{parsed.Frame}', not 'craft'");
                }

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
