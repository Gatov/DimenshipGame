using System.Collections.Generic;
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

    private static ArtEntry<FrameArt>? _entry;

    /// <summary>The sidecar, or the warnings saying why not. The drawing is the craft's glyph, which <see cref="MissionArtLibrary"/> reads.</summary>
    public static ArtEntry<FrameArt> Load() => _entry ??= Read();

    private static ArtEntry<FrameArt> Read()
    {
        var path = $"{Folder}/{SidecarFile}";
        var warnings = new List<string>();
        FrameArt? art = null;

        if (!FileAccess.FileExists(path))
        {
            warnings.Add("no placement file");
        }
        else
        {
            var result = FrameArtSerializer.Load(FileAccess.GetFileAsString(path));
            warnings.AddRange(result.Warnings);
            art = result.Art;
            if (art is not null && art.Frame != "craft")
            {
                warnings.Add($"placement is for frame '{art.Frame}', not 'craft'");
            }

            if (art is not null && !FileAccess.FileExists($"{Folder}/{art.Artwork}"))
            {
                warnings.Add($"artwork '{art.Artwork}' is missing");
            }
        }

        return ArtEntry<FrameArt>.Of(art, warnings, "Craft art", SidecarFile);
    }
}
