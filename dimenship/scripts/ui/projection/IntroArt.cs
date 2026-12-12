using System.Collections.Generic;
using Godot;

namespace Dimenship.Ui;

/// <summary>
/// The pictures a scenario's intro names, found by convention at
/// <c>res://assets/intro/{name}.svg</c>, rasterised at runtime and drawn through
/// <c>silhouette.gdshader</c>.
/// <para>
/// Content names a drawing and never a path, the way the loadout composer finds a fitting's image,
/// so the content tree does not know the shell's folders. A missing drawing is a warning and an
/// empty space of the same size, never a failure: the words still say what the picture would
/// have, and a panel that refused to open over a missing picture would lose them too.
/// </para>
/// <para>
/// The SVGs are imported as Keep File, like the loadout frames, because this reads their source.
/// They are rasterised once per name at twice the size they are drawn, so the rims stay sharp on
/// a dense display, and cached for the process.
/// </para>
/// </summary>
public static class IntroArt
{
    private const string Root = "res://assets/intro";
    private const string ShaderPath = "res://assets/silhouette.gdshader";

    private static readonly Dictionary<string, Texture2D?> Textures = new();
    private static Shader? _shader;
    private static bool _shaderResolved;

    /// <summary>The drawing named <paramref name="name"/>, at least <paramref name="height"/> tall, or null.</summary>
    public static Texture2D? Load(string name, int height)
    {
        if (Textures.TryGetValue(name, out var cached))
        {
            return cached;
        }

        var path = $"{Root}/{name}.svg";
        Texture2D? texture = null;

        if (!FileAccess.FileExists(path))
        {
            GD.PushWarning($"Intro art '{name}' has no drawing at {path}; its space is left empty.");
        }
        else
        {
            var source = FileAccess.GetFileAsString(path);
            var probe = new Image();
            var image = new Image();

            // Rasterise once at unit scale to learn the canvas, then at the scale that gives the
            // height wanted, doubled.
            if (probe.LoadSvgFromString(source) == Error.Ok
                && image.LoadSvgFromString(source, 2f * height / probe.GetHeight()) == Error.Ok)
            {
                texture = ImageTexture.CreateFromImage(image);
            }
            else
            {
                GD.PushWarning($"Intro art '{name}' could not be rasterised; its space is left empty.");
            }
        }

        Textures[name] = texture;
        return texture;
    }

    /// <summary>
    /// A fresh material per picture, tinted from the palette, or null when the shader is missing,
    /// in which case the drawing shows in its own grays: still legible, only not in the console's
    /// colours.
    /// </summary>
    public static ShaderMaterial? Material()
    {
        if (!_shaderResolved)
        {
            _shaderResolved = true;
            if (ResourceLoader.Exists(ShaderPath))
            {
                _shader = GD.Load<Shader>(ShaderPath);
            }
            else
            {
                GD.PushWarning($"{ShaderPath} not found; intro art is drawn untinted.");
            }
        }

        if (_shader is null)
        {
            return null;
        }

        var material = new ShaderMaterial { Shader = _shader };
        material.SetShaderParameter("tint", ShellPalette.Projection);
        material.SetShaderParameter("shade", ShellPalette.SilhouetteShade);
        return material;
    }
}
