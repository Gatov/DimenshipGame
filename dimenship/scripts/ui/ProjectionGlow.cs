using Dimenship.Shell;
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

    private static readonly Shader? Light =
        ShellBackdrop.Load<Shader>(ShaderPath, "frame art is drawn without its glow");

    // Made once: a string handed to Godot is a new name on every call, and a mission scene tints its actors on every frame.
    private static readonly StringName TintName = "tint", RowName = "scan_row", TailName = "scan_tail", HeatName = "scan_heat", HotName = "hot";

    /// <summary>A row no drawing reaches, which is where the shader's stands while nothing is scanned.</summary>
    private const float NoRow = -1_000_000f;

    /// <summary>A fresh material per use: uniforms are per-material, and there is nothing to share.</summary>
    public static ShaderMaterial? Create()
    {
        if (Light is null)
        {
            return null;
        }

        var material = new ShaderMaterial { Shader = Light };
        material.SetShaderParameter(TintName, ShellPalette.Projection);
        material.SetShaderParameter(HotName, ShellPalette.ScanHot);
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
            glow.SetShaderParameter(TintName, tint);
        }
        else
        {
            item.SelfModulate = tint;
        }
    }

    /// <summary>
    /// Cuts what is drawn through <paramref name="glow"/> at a scan's row and heats what is just under it, down to its tail, both in
    /// canvas pixels (a control's row through its global transform); null puts that away, and the drawing is whole and cold.
    /// With no shader there is nothing to cut with, and the caller brings its art up some other way or whole.
    /// </summary>
    public static void Scan(ShaderMaterial? glow, (float Row, float Tail)? scan)
    {
        glow?.SetShaderParameter(RowName, scan?.Row ?? NoRow);
        glow?.SetShaderParameter(TailName, scan?.Tail ?? 1f);
        glow?.SetShaderParameter(HeatName, scan is null ? 0f : ScanReveal.HeatPermille / 1000f);
    }
}
