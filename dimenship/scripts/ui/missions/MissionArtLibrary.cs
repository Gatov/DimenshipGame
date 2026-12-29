using System;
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
/// One pebble's lines, about its own centre and at a radius of about 1, for the stage to stroke at whatever size and angle
/// a rock has: its closed outline, whose first point is repeated last, and the edges of its facets.
/// </summary>
public sealed record RockDrawing(Vector2[] Outline, Vector2[][] Facets);

/// <summary>
/// Loads each site's scene (the placement sidecar, and a check that its artwork exists) from
/// <c>res://assets/missions/scenes/</c>, named by site id, and the actors' glyphs from
/// <c>res://assets/missions/glyphs/</c>, named by what they draw.
/// <para>
/// The Godot half of the scene's validation:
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
    private const string GlyphsRoot = "res://assets/missions/glyphs";
    private const string RocksRoot = "res://assets/missions/rocks";

    /// <summary>The centre of the 32-unit square a pebble is drawn on, and how far its outline reaches from it, about.</summary>
    private const float RockCentre = 16f, RockReach = 12.5f;

    private static readonly Dictionary<StratumId, SceneArtEntry> Scenes = new();
    private static readonly Dictionary<string, string?> Glyphs = new();
    private static readonly Dictionary<string, RockDrawing?> Rocks = new();
    private static readonly Dictionary<string, RigArt?> Rigs = new();

    /// <summary>
    /// A scene's artwork as <see cref="DemoArtLibrary"/> names it, relative to <c>res://assets/</c>.
    /// Built here beside <see cref="ScenesRoot"/>, so the folder the sidecar's artwork is checked in
    /// and the one it is drawn from cannot part.
    /// </summary>
    public static string ScenePath(string artwork) => $"{ScenesFolder}/{artwork}";

    /// <summary>The scene of <paramref name="site"/>, loaded on first use.</summary>
    public static SceneArtEntry Scene(StratumId site) => Once(Scenes, site, ReadScene);

    /// <summary>
    /// The SVG source of the glyph called <paramref name="name"/> (<c>craft</c>,
    /// <c>miner</c>), or null when there is no such file, which is warned once. A missing glyph
    /// costs that actor and not the scene: the craft still lands on a drawing with no bot on it.
    /// </summary>
    public static string? Glyph(string name) => Once(Glyphs, name, ReadGlyph);

    /// <summary>The glyph called <paramref name="name"/> as a texture for a stage at <paramref name="scalePermille"/>, or null with none to draw.</summary>
    public static ImageTexture? GlyphTexture(string name, int scalePermille) =>
        Glyph(name) is { } svg ? SvgRaster.Rasterise($"glyph:{name}", svg, scalePermille) : null;

    /// <summary>
    /// The actor drawn in jointed pieces called <paramref name="name"/> (<c>cleaner</c>), or null when its file is missing or
    /// wrong, or a piece has no drawing, each warned once. As with a glyph, that costs the actor and not the scene.
    /// </summary>
    public static RigArt? Rig(string name) => Once(Rigs, name, ReadRig);

    /// <summary>The SVG source of a rig's piece.</summary>
    public static string? Piece(RigPiece piece) => Glyph(piece.Artwork.Replace(".svg", ""));

    /// <summary>
    /// The lines of the pebble called <paramref name="shape"/> (<c>pebble_1</c>, one of
    /// <see cref="RockLook.Shape"/>'s), or null when there is no such file or none that can be traced, which is warned once.
    /// Its first path is its outline and every other an edge of a facet, as the files are drawn.
    /// </summary>
    public static RockDrawing? Rock(string shape) => Once(Rocks, shape, ReadRock);

    /// <summary>What <paramref name="kept"/> has under <paramref name="key"/>, read the first time it is asked for. A null is kept as well, or its warning would be said again.</summary>
    private static T Once<TKey, T>(Dictionary<TKey, T> kept, TKey key, Func<TKey, T> read)
        where TKey : notnull
    {
        if (!kept.TryGetValue(key, out var found))
        {
            kept[key] = found = read(key);
        }

        return found;
    }

    /// <summary>The text of the file at <paramref name="path"/>, or null when there is none.</summary>
    private static string? Source(string path) => FileAccess.FileExists(path) ? FileAccess.GetFileAsString(path) : null;

    private static string? ReadGlyph(string name)
    {
        var svg = Source($"{GlyphsRoot}/{name}.svg");
        if (svg is null)
        {
            GD.PushWarning($"Mission art: glyph '{name}.svg' is missing.");
        }

        return svg;
    }

    private static RigArt? ReadRig(string name)
    {
        var result = RigSerializer.Load(Source($"{GlyphsRoot}/{name}.json"));
        foreach (var warning in result.Warnings)
        {
            GD.PushWarning($"Mission art: {name}.json: {warning}");
        }

        return result.Art is { } art && art.Pieces.All(piece => Piece(piece) is not null) ? art : null;
    }

    private static RockDrawing? ReadRock(string shape)
    {
        if (Source($"{RocksRoot}/{shape}.svg") is not { } svg)
        {
            GD.PushWarning($"Mission art: rock '{shape}.svg' is missing.");
            return null;
        }

        var traced = SvgStrokes.Parse(svg);
        if (traced.Drawing is not { Strokes.Count: > 0 } drawing)
        {
            GD.PushWarning($"Mission art: rock '{shape}.svg' cannot be traced: {string.Join("; ", traced.Warnings)}.");
            return null;
        }

        return new RockDrawing(Centred(drawing.Strokes[0]), drawing.Strokes.Skip(1).Select(Centred).ToArray());
    }

    private static Vector2[] Centred(SvgStroke stroke) =>
        stroke.Points.Select(point => new Vector2(point.X - RockCentre, point.Y - RockCentre) / RockReach).ToArray();

    private static SceneArtEntry ReadScene(StratumId site)
    {
        var file = $"{site}.json";
        var warnings = new List<string>();
        SceneArt? art = null;

        if (Source($"{ScenesRoot}/{file}") is not { } json)
        {
            warnings.Add("no placement file");
        }
        else
        {
            var result = SceneArtSerializer.Load(json);
            warnings.AddRange(result.Warnings);
            art = result.Art;

            // A sidecar copied from another site and not renamed inside would place this
            // site's actors on that site's landmarks, and nothing on screen would say so.
            if (art is not null && art.Scene != site.ToString())
            {
                warnings.Add($"placement is for scene '{art.Scene}', not '{site}'");
            }

            if (art is not null && !FileAccess.FileExists($"{ScenesRoot}/{art.Artwork}"))
            {
                warnings.Add($"artwork '{art.Artwork}' is missing");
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
