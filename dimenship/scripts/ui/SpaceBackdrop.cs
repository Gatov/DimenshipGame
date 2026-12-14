using Dimenship.Shell;
using Godot;

namespace Dimenship.Ui;

/// <summary>
/// The start screen's backdrop: the shell's nebula drifting very slowly, three depths of twinkling
/// stars, and a dimensional-shift ripple now and then
/// (<c>docs/superpowers/specs/2026-12-14-start-screen-design.md</c>, Decision 3). One full-window
/// rect under <c>space_backdrop.gdshader</c>, so the whole sky is one draw and costs the meeting
/// laptop nothing it would notice. A particle simulation was the alternative, and it would have been
/// CPU work every frame for a screen that should be calm.
/// <para>
/// It keeps no clock of its own beyond the sum of <see cref="FrameClock.StepMs"/>, and what the
/// shader is told comes from <see cref="BackdropMotion"/>, so the timing is tested in
/// <c>Dimenship.Shell</c>. Under <see cref="GraphicsSettings.ReduceMotion"/> the sum is held at zero,
/// which is the centred, rippleless still frame; with <see cref="GraphicsSettings.Backdrop"/> off the
/// nebula gives way to the shell's flat floor and the stars stay. Both are read again whenever the
/// settings change, because the start screen's own Settings button changes them under it.
/// </para>
/// <para>
/// A missing shader or nebula costs the art and not the screen: the rect falls back to the floor
/// colour, as the shell's backdrop does.
/// </para>
/// </summary>
public sealed partial class SpaceBackdrop : ColorRect
{
    private const string ShaderPath = "res://assets/space_backdrop.gdshader";

    private ShaderMaterial? _material;
    private long _elapsedMs;
    private bool _still;

    public SpaceBackdrop()
    {
        Name = "SpaceBackdrop";
        Color = ShellPalette.BgBase;
        MouseFilter = MouseFilterEnum.Ignore;
    }

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

        if (!ResourceLoader.Exists(ShaderPath))
        {
            GD.PushWarning($"{ShaderPath} not found; the start screen falls back to a flat floor.");
            SetProcess(false);
            return;
        }

        _material = new ShaderMaterial { Shader = GD.Load<Shader>(ShaderPath) };
        _material.SetShaderParameter("floor_colour", ShellPalette.BgBase);
        _material.SetShaderParameter("scrim", ShellPalette.BgScrim);
        _material.SetShaderParameter("star_colour", ShellPalette.BackdropStar);
        _material.SetShaderParameter("star_tint", ShellPalette.BackdropStarTint);
        _material.SetShaderParameter("ripple_colour", ShellPalette.Projection);
        if (ShellBackdrop.Texture is { } nebula)
        {
            _material.SetShaderParameter("nebula", nebula);
        }

        Material = _material;
        Settings.Changed += OnSettingsChanged;
        OnSettingsChanged(Settings.Current);
        Drive();
    }

    public override void _ExitTree() => Settings.Changed -= OnSettingsChanged;

    public override void _Process(double delta)
    {
        if (_still)
        {
            return;
        }

        _elapsedMs += FrameClock.StepMs(delta);
        Drive();
    }

    private void OnSettingsChanged(SettingsState state)
    {
        _material?.SetShaderParameter(
            "nebula_shown", state.Graphics.Backdrop && ShellBackdrop.Texture is not null ? 1f : 0f);

        _still = state.Graphics.ReduceMotion;
        if (_still)
        {
            _elapsedMs = 0;
            Drive();
        }
    }

    private void Drive()
    {
        if (_material is null)
        {
            return;
        }

        var (x, y) = BackdropMotion.Drift(_elapsedMs);
        _material.SetShaderParameter("drift", new Vector2(x / 1000f, y / 1000f));
        _material.SetShaderParameter("elapsed", _elapsedMs / 1000f);

        if (BackdropMotion.Ripple(_elapsedMs) is { } ripple)
        {
            _material.SetShaderParameter("ripple_progress", ripple.ProgressPermille / 1000f);
            _material.SetShaderParameter(
                "ripple_origin", new Vector2(ripple.OriginXPermille / 1000f, ripple.OriginYPermille / 1000f));
        }
        else
        {
            _material.SetShaderParameter("ripple_progress", -1f);
        }
    }
}
