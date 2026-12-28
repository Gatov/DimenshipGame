using System.Collections.Generic;
using System.Linq;
using Dimenship.Core.Content;
using Dimenship.Core.Simulation;
using Dimenship.Shell;
using Dimenship.ShellModel.Robotics;
using Godot;

namespace Dimenship.Ui;

/// <summary>
/// Loads each frame's drawing and the sidecar that places its sockets (<see cref="BotArt"/>), and rasterises the drawing at
/// the size the stage shows it.
/// <para>
/// <see cref="FrameArtSerializer"/> checks what the sidecar can get wrong on its own, and this adds what needs the catalog and
/// the file system. Any warning means no art for that frame, and the stage says why in words. Each frame is read once a
/// process and its warnings pushed once, because a broken file does not mend itself.
/// </para>
/// </summary>
public static class FrameArtLibrary
{
    private const string Root = "res://assets/";

    private static readonly Dictionary<ItemId, FrameArtEntry> Entries = new();

    public static FrameArtEntry For(ItemId frame, IReadOnlyList<string> sockets)
    {
        if (!Entries.TryGetValue(frame, out var entry))
        {
            entry = Read(frame, sockets);
            Entries[frame] = entry;
        }

        return entry;
    }

    /// <summary>
    /// <paramref name="entry"/>'s drawing with <paramref name="tool"/> on it, at least as large as <paramref name="scalePermille"/> of its canvas, or null
    /// for one with no good art, at no scale, or that will not rasterise. Of a tool with no drawing the frame is shown alone.
    /// </summary>
    public static ImageTexture? Rasterise(ItemId frame, FittingId? tool, FrameArtEntry entry, int scalePermille)
    {
        if (entry.Svg is null)
        {
            return null;
        }

        // The library that reads a bot's picture for every thumbnail and briefing, so the card shows the same one.
        var picture = BotArt.Picture(frame, tool);
        return DemoArtLibrary.Load(picture).Svg is { } svg ? SvgRaster.Rasterise($"frame:{picture}", svg, scalePermille) : null;
    }

    private static FrameArtEntry Read(ItemId frame, IReadOnlyList<string> sockets)
    {
        var placement = Root + BotArt.Placement(frame);
        var drawing = Root + BotArt.Drawing(frame);
        var warnings = new List<string>();
        FrameArt? art = null;

        if (!FileAccess.FileExists(placement))
        {
            warnings.Add("no placement file");
        }
        else
        {
            var result = FrameArtSerializer.Load(FileAccess.GetFileAsString(placement));
            warnings.AddRange(result.Warnings);
            art = result.Art;
            if (art is not null)
            {
                warnings.AddRange(FrameArtSerializer.Check(art, frame.Value, sockets));
            }
        }

        if (!FileAccess.FileExists(drawing))
        {
            warnings.Add($"'{drawing}' is missing");
        }

        if (warnings.Count == 0)
        {
            return new FrameArtEntry(art, FileAccess.GetFileAsString(drawing), warnings);
        }

        var named = warnings.Select(warning => $"{frame}: {warning}").ToList();
        foreach (var warning in named)
        {
            GD.PushWarning($"Frame art: {warning}");
        }

        return new FrameArtEntry(null, null, named);
    }
}
