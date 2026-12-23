using System.Collections.Generic;
using System.Linq;
using Dimenship.Core.Content;
using Dimenship.Shell;
using Godot;

namespace Dimenship.Ui;

/// <summary>
/// One mission scene as loaded: its placement when it and its artwork file are good, or the warnings
/// saying why not. <see cref="Art"/> is null exactly when there are warnings. The artwork itself is
/// read by <see cref="DemoArtLibrary"/>, which <see cref="MissionScene"/> hands to a <see cref="LaserArt"/>.
/// </summary>
public sealed record SceneArtEntry(SceneArt? Art, IReadOnlyList<string> Warnings);

/// <summary>
/// Loads each site's scene (the placement sidecar, and a check that its artwork exists) from
/// <c>res://assets/missions/scenes/</c>, named by site id, and the actors' glyphs from
/// <c>res://assets/missions/glyphs/</c>, named by what they draw.
/// <para>
/// The Godot half of the scene's validation, as <see cref="FrameArtLibrary"/> is for a frame:
/// <see cref="SceneArtSerializer"/> checks what the file can get wrong on its own, and this adds
/// what needs the file system and the site, whether the artwork exists and whether the sidecar is
/// the site's. Any warning means no scene; the Missions feed names the problem over its readings,
/// a card keeps its words, and the trip goes on (publisher demo spec D11). Files are read through <see cref="FileAccess"/>,
/// never <c>System.IO</c>, because an export packs <c>res://</c> and a path on disk would find
/// nothing on the presenter's laptop. The SVGs import as Keep File so that their source is there
/// to read.
/// </para>
/// <para>
/// Results are cached and each problem is warned once per process: a broken file does not mend
/// itself, and a panel that asked per trip would log the same warning every launch.
/// </para>
/// </summary>
public static class MissionArtLibrary
{
    private const string ScenesFolder = "missions/scenes";
    private const string ScenesRoot = "res://assets/" + ScenesFolder;

    /// <summary>
    /// A scene's artwork as <see cref="DemoArtLibrary"/> names it, relative to <c>res://assets/</c>.
    /// Built here beside <see cref="ScenesRoot"/>, so the folder the sidecar's artwork is checked in
    /// and the one it is drawn from cannot part.
    /// </summary>
    public static string ScenePath(string artwork) => $"{ScenesFolder}/{artwork}";
    private const string GlyphsRoot = "res://assets/missions/glyphs";
    private const string RocksRoot = "res://assets/missions/rocks";

    private static readonly Dictionary<StratumId, SceneArtEntry> Scenes = new();
    private static readonly Dictionary<string, string?> Glyphs = new();
    private static readonly Dictionary<string, string?> Rocks = new();
    private static readonly Dictionary<string, RigArt?> Rigs = new();

    /// <summary>The scene of <paramref name="site"/>, loaded on first use.</summary>
    public static SceneArtEntry Scene(StratumId site)
    {
        if (!Scenes.TryGetValue(site, out var entry))
        {
            entry = Load(site);
            Scenes[site] = entry;
        }

        return entry;
    }

    /// <summary>
    /// The SVG source of the glyph called <paramref name="name"/> (<c>craft</c>,
    /// <c>miner</c>), or null when there is no such file, which is warned once. A missing glyph
    /// costs that actor and not the scene: the craft still lands on a drawing with no bot on it.
    /// </summary>
    public static string? Glyph(string name)
    {
        if (Glyphs.TryGetValue(name, out var svg))
        {
            return svg;
        }

        var path = $"{GlyphsRoot}/{name}.svg";

        if (FileAccess.FileExists(path))
        {
            svg = FileAccess.GetFileAsString(path);
        }
        else
        {
            GD.PushWarning($"Mission art: glyph '{name}.svg' is missing.");
        }

        Glyphs[name] = svg;
        return svg;
    }

    /// <summary>
    /// The actor drawn in jointed pieces called <paramref name="name"/> (<c>cleaner</c>), or null when its file is missing or
    /// wrong, or a piece has no drawing, each warned once. As with a glyph, that costs the actor and not the scene.
    /// </summary>
    public static RigArt? Rig(string name)
    {
        if (Rigs.TryGetValue(name, out var rig))
        {
            return rig;
        }

        var path = $"{GlyphsRoot}/{name}.json";
        var result = RigSerializer.Load(FileAccess.FileExists(path) ? FileAccess.GetFileAsString(path) : null);
        foreach (var warning in result.Warnings)
        {
            GD.PushWarning($"Mission art: {name}.json: {warning}");
        }

        rig = result.Art is { } art && art.Pieces.All(piece => Piece(piece) is not null) ? art : null;
        Rigs[name] = rig;
        return rig;
    }

    /// <summary>The SVG source of a rig's piece.</summary>
    public static string? Piece(RigPiece piece) => Glyph(piece.Artwork.Replace(".svg", ""));

    /// <summary>
    /// The SVG source of the pebble called <paramref name="shape"/> (<c>pebble_1</c>), or null when
    /// there is no such file. A scene naming a missing pebble is refused when it loads, so this is
    /// read only for pebbles that are there.
    /// </summary>
    public static string? Rock(string shape)
    {
        if (!Rocks.TryGetValue(shape, out var svg))
        {
            var path = $"{RocksRoot}/{shape}.svg";
            svg = FileAccess.FileExists(path) ? FileAccess.GetFileAsString(path) : null;
            Rocks[shape] = svg;
        }

        return svg;
    }

    private static SceneArtEntry Load(StratumId site)
    {
        var file = $"{site}.json";
        var path = $"{ScenesRoot}/{file}";
        var warnings = new List<string>();
        SceneArt? art = null;

        if (!FileAccess.FileExists(path))
        {
            warnings.Add("no placement file");
        }
        else
        {
            var result = SceneArtSerializer.Load(FileAccess.GetFileAsString(path));
            warnings.AddRange(result.Warnings);

            if (result.Art is { } parsed)
            {
                // A sidecar copied from another site and not renamed inside would place this
                // site's actors on that site's landmarks, and nothing on screen would say so.
                if (parsed.Scene != site.ToString())
                {
                    warnings.Add($"placement is for scene '{parsed.Scene}', not '{site}'");
                }

                var artwork = $"{ScenesRoot}/{parsed.Artwork}";

                if (!FileAccess.FileExists(artwork))
                {
                    warnings.Add($"artwork '{parsed.Artwork}' is missing");
                }

                // A rock with no pebble would leave a miner cutting empty space, and nothing on
                // screen would say why, so it refuses the scene as a missing artwork does.
                foreach (var shape in parsed.Rocks.Select(rock => rock.Shape).Distinct())
                {
                    if (!FileAccess.FileExists($"{RocksRoot}/{shape}.svg"))
                    {
                        warnings.Add($"rock shape '{shape}' is missing");
                    }
                }

                art = parsed;
            }
        }

        if (warnings.Count == 0)
        {
            return new SceneArtEntry(art, warnings);
        }

        var named = warnings.Select(warning => $"{file}: {warning}").ToList();

        foreach (var warning in named)
        {
            GD.PushWarning($"Mission art: {warning}");
        }

        return new SceneArtEntry(null, named);
    }
}
