using Godot;

namespace Dimenship.Ui;

/// <summary>
/// Owns the backdrop image and the frosted-glass material panels lay over it. Both are optional:
/// if either asset is missing the shell degrades to flat fills rather than failing, so a checkout
/// without the image still runs.
/// </summary>
public static class ShellBackdrop
{
    // JPEG rather than PNG: the source is a photographic nebula with no alpha, and lossless cost
    // 5.9 MB against 0.5 MB for a quality-92 encode that is indistinguishable at 2x zoom.
    private const string TexturePath = "res://assets/shell_background.jpg";
    private const string ShaderPath = "res://assets/frosted_glass.gdshader";

    private const string Fallback = "the shell falls back to flat fills";

    /// <summary>The nebula, loaded once a process, or null on a checkout without it.</summary>
    public static Texture2D? Texture { get; } = Load<Texture2D>(TexturePath, Fallback);

    private static readonly Shader? Frost = Load<Shader>(ShaderPath, Fallback);

    /// <summary>
    /// A fresh material per pane. Uniforms are per-material, and panels are created and freed as
    /// the user switches them, so there is nothing to gain from sharing one. <paramref name="tint"/>
    /// is the glass mixed over the blur, <see cref="ShellPalette.BgGlass"/> unless a pane asks for
    /// another palette weight.
    /// </summary>
    public static ShaderMaterial? CreateFrostMaterial(Color? tint = null)
    {
        if (Texture is null || Frost is null)
        {
            return null;
        }

        var material = new ShaderMaterial { Shader = Frost };
        material.SetShaderParameter("backdrop", Texture);
        material.SetShaderParameter("scrim", ShellPalette.BgScrim);
        material.SetShaderParameter("tint", tint ?? ShellPalette.BgGlass);
        return material;
    }

    /// <summary>
    /// A resource the shell looks better with and runs without, or null with a warning that says what is drawn instead
    /// (<paramref name="fallback"/>, the end of its sentence).
    /// </summary>
    public static T? Load<T>(string path, string fallback)
        where T : Resource
    {
        // Exists() first: GD.Load on a missing path logs an engine error, and a missing backdrop is
        // a cosmetic problem, not an error worth that noise.
        if (ResourceLoader.Exists(path))
        {
            return GD.Load<T>(path);
        }

        GD.PushWarning($"{path} not found; {fallback}.");
        return null;
    }
}
