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
    private readonly string _summary;
    private readonly Func<BlockDragData> _drag;

    private bool _hovered;

    public PaletteEntry(BlockKind kind, string keyword, string summary, Func<BlockDragData> drag)
    {
        _kind = kind;
        _keyword = keyword;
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

        // At its own width: a cap across the whole palette would read as a bar and not as a block's keyword.
        var cap = BlockView.Cap(_kind, _keyword);
        cap.SizeFlagsHorizontal = SizeFlags.ShrinkBegin;
        column.AddChild(cap);

        column.AddChild(new Label
        {
            Text = _summary,
            MouseFilter = MouseFilterEnum.Ignore,
            TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis,
        });

        MouseEntered += () => Hover(true);
        MouseExited += () => Hover(false);
        FocusEntered += Apply;
        FocusExited += Apply;

        Apply();
    }

    public override Variant _GetDragData(Vector2 atPosition)
    {
        SetDragPreview(BlockView.Preview(_keyword, BlockView.Fill(_kind)));
        return _drag();
    }

    private void Hover(bool hovered)
    {
        _hovered = hovered;
        Apply();
    }

    private void Apply() => AddThemeStyleboxOverride("panel", ShellTheme.Block(
        _hovered ? ShellPalette.BgGlassHover : ShellPalette.BgPanel,
        highlighted: HasFocus()));
}
