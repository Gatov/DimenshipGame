using System;
using Godot;

namespace Dimenship.Ui;

/// <summary>
/// One template row of a palette, and the source of every drag that adds a block. It is not itself
/// droppable and holds no draft: dragging it off the palette is what mints one.
/// </summary>
public sealed partial class PaletteEntry : PanelContainer
{
    private readonly BlockKind _kind;
    private readonly string _keyword;
    private readonly string _corner;
    private readonly string _summary;
    private readonly Func<BlockDragData> _drag;

    private bool _hovered;
    private bool _focused;

    public PaletteEntry(BlockKind kind, string keyword, string corner, string summary, Func<BlockDragData> drag)
    {
        _kind = kind;
        _keyword = keyword;
        _corner = corner;
        _summary = summary;
        _drag = drag;
        MouseFilter = MouseFilterEnum.Stop;
        FocusMode = FocusModeEnum.All;
    }

    public override void _Ready()
    {
        var column = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        column.AddThemeConstantOverride("separation", ShellPalette.SpaceXs);
        AddChild(column);

        var top = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        top.AddThemeConstantOverride("separation", ShellPalette.SpaceMd);
        column.AddChild(top);

        var cap = new PanelContainer { MouseFilter = MouseFilterEnum.Ignore };
        cap.AddThemeStyleboxOverride("panel", ShellTheme.Block(Fill(), highlighted: false));
        top.AddChild(cap);
        cap.AddChild(new Label
        {
            Text = _keyword,
            MouseFilter = MouseFilterEnum.Ignore,
            ThemeTypeVariation = ShellTheme.Tag,
        });

        top.AddChild(new Label
        {
            Text = _corner.ToUpperInvariant(),
            HorizontalAlignment = HorizontalAlignment.Right,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            MouseFilter = MouseFilterEnum.Ignore,
            ThemeTypeVariation = ShellTheme.Note,
        });

        var summary = new Label
        {
            Text = _summary,
            MouseFilter = MouseFilterEnum.Ignore,
            TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis,
        };
        summary.AddThemeColorOverride("font_color", ShellPalette.TextPrimary);
        column.AddChild(summary);

        MouseEntered += () => Set(ref _hovered, true);
        MouseExited += () => Set(ref _hovered, false);
        FocusEntered += () => Set(ref _focused, true);
        FocusExited += () => Set(ref _focused, false);

        Apply();
    }

    public override Variant _GetDragData(Vector2 atPosition)
    {
        var preview = new PanelContainer { Modulate = new Color(1, 1, 1, 0.8f) };
        preview.AddThemeStyleboxOverride("panel", ShellTheme.Block(Fill(), highlighted: true));
        preview.AddChild(ShellTheme.Text(_keyword, ShellTheme.Tag));
        SetDragPreview(preview);
        return _drag();
    }

    private Color Fill() => _kind == BlockKind.Action ? ShellPalette.BlockAction : ShellPalette.BlockCondition;

    private void Set(ref bool state, bool value)
    {
        if (state == value)
        {
            return;
        }

        state = value;
        Apply();
    }

    private void Apply() => AddThemeStyleboxOverride("panel", ShellTheme.Block(
        _hovered ? ShellPalette.BgGlassHover : ShellPalette.BgPanel,
        highlighted: _focused));
}
