using Godot;

namespace Dimenship.Ui;

/// <summary>
/// Builds the material line art is drawn through as projected light: <c>projection.gdshader</c> with
/// its tint set from <see cref="ShellPalette.Projection"/>. Optional in the way
/// <see cref="ShellBackdrop"/>'s frost is: a missing shader returns null, and the caller falls
/// back to a plain palette modulate rather than failing — the art still reads, only without its
/// glow.
/// </summary>
public static class ProjectionGlow
{
    private const string ShaderPath = "res://assets/projection.gdshader";

    private static bool _resolved;
    private static Shader? _shader;

    /// <summary>A fresh material per use: uniforms are per-material, and there is nothing to share.</summary>
    public static ShaderMaterial? Create()
    {
        if (!_resolved)
        {
            _resolved = true;

            if (ResourceLoader.Exists(ShaderPath))
            {
                _shader = GD.Load<Shader>(ShaderPath);
            }
            else
            {
                GD.PushWarning($"{ShaderPath} not found; frame art is drawn without its glow.");
            }
        }

        if (_shader is null)
        {
            return null;
        }

        var material = new ShaderMaterial { Shader = _shader };
        material.SetShaderParameter("tint", ShellPalette.Projection);
        return material;
    }

    /// <summary>
    /// Draws <paramref name="item"/> through <paramref name="glow"/>, or, with no shader, in the
    /// projection colour with no halo: the art still reads, only without its glow. One copy, so
    /// every stage that projects line art falls back the same way.
    /// </summary>
    public static void Apply(CanvasItem item, ShaderMaterial? glow)
    {
        if (glow is not null)
        {
            item.Material = glow;
        }
        else
        {
            item.SelfModulate = ShellPalette.Projection;
        }
    }

    /// <summary>
    /// Recolours what <see cref="Apply"/> set up, a fade's alpha included: through the material's tint,
    /// because the shader writes its colour from it and discards a modulate, or with no shader as the modulate.
    /// </summary>
    public static void Tint(CanvasItem item, ShaderMaterial? glow, Color tint)
    {
        if (glow is not null)
        {
            glow.SetShaderParameter("tint", tint);
        }
        else
        {
            item.SelfModulate = tint;
        }
    }
}
