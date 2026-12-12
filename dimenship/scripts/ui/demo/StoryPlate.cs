using System;
using Dimenship.ShellModel.Demo;
using Godot;

namespace Dimenship.Ui;

/// <summary>
/// A plate: a beat that is read and not done, such as the intro, the lawyer and the evidence. It
/// covers the whole shell in <see cref="ShellPalette.BgBase"/> and shows the body lines centred,
/// a framed box naming the art that will hang there, and CONTINUE.
/// <para>
/// Opaque on purpose, unlike the briefing's scrim. A plate is a story beat between operations, and
/// a vessel ticking away behind it would pull the eye off the one thing the plate is for. It also
/// takes every click, because a click that reached a graph the player cannot see would select
/// something there.
/// </para>
/// <para>
/// The art is a placeholder until Plan 6 draws it: the frame is the size the art will be, and the
/// note in it is the beat's <see cref="Beat.Art"/>, so the presenter and whoever draws it both
/// see what belongs there. The note is a brief to an artist, which is why it reads <c>ART:</c>.
/// </para>
/// </summary>
public sealed partial class StoryPlate : ColorRect
{
    /// <summary>The text column's width: a reading measure, not a share of the window, so a wide
    /// screen does not stretch a sentence into one line the eye has to travel across.</summary>
    private const int ColumnWidth = 560;

    /// <summary>The art's frame, at 16:9, the shape the plate art is briefed at.</summary>
    private const int ArtWidth = 480;

    /// <inheritdoc cref="ArtWidth"/>
    private const int ArtHeight = 270;

    private readonly VBoxContainer _lines;
    private readonly Label _art;
    private readonly Button _continue;

    public StoryPlate()
    {
        Color = ShellPalette.BgBase;
        MouseFilter = MouseFilterEnum.Stop;
        SetAnchorsPreset(LayoutPreset.FullRect);

        var centre = new CenterContainer();
        centre.SetAnchorsPreset(LayoutPreset.FullRect);
        AddChild(centre);

        var column = new VBoxContainer { CustomMinimumSize = new Vector2(ColumnWidth, 0) };
        column.AddThemeConstantOverride("separation", ShellPalette.Space2Xl);
        centre.AddChild(column);

        _lines = new VBoxContainer();
        _lines.AddThemeConstantOverride("separation", ShellPalette.SpaceMd);
        column.AddChild(_lines);

        var frame = new PanelContainer
        {
            CustomMinimumSize = new Vector2(ArtWidth, ArtHeight),
            SizeFlagsHorizontal = SizeFlags.ShrinkCenter,
        };
        frame.AddThemeStyleboxOverride("panel", ShellTheme.ArtPlaceholder());
        column.AddChild(frame);

        _art = ShellTheme.Text("", ShellTheme.Caption);
        _art.AddThemeColorOverride("font_color", ShellPalette.Projection);
        _art.HorizontalAlignment = HorizontalAlignment.Center;
        _art.VerticalAlignment = VerticalAlignment.Center;
        _art.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        frame.AddChild(_art);

        _continue = new Button { Text = "CONTINUE", SizeFlagsHorizontal = SizeFlags.ShrinkCenter };
        _continue.Pressed += () => Continued?.Invoke();
        column.AddChild(_continue);
    }

    /// <summary>CONTINUE was pressed.</summary>
    public event Action? Continued;

    /// <summary>
    /// Lays the plate out for <paramref name="beat"/>. The line count differs from plate to plate,
    /// so the lines are rebuilt here, once per beat, and nothing on a plate changes between.
    /// </summary>
    public void Bind(Beat beat)
    {
        _art.Text = $"ART: {string.Join(", ", beat.Art)}";

        foreach (var child in _lines.GetChildren())
        {
            _lines.RemoveChild(child);
            child.QueueFree();
        }

        foreach (var line in beat.Body)
        {
            var label = ShellTheme.Text(line, ShellTheme.Prose);
            label.HorizontalAlignment = HorizontalAlignment.Center;
            label.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            _lines.AddChild(label);
        }
    }

    /// <inheritdoc cref="BriefingPanel.FocusDefault"/>
    public void FocusDefault() => _continue.CallDeferred(Control.MethodName.GrabFocus);
}
