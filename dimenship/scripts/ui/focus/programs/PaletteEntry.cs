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
    private readonly string _fresh;
    private readonly Func<BlockDragData> _drag;

    private bool _hovered;

    /// <param name="means">What the block does, in a sentence, said under the pointer.</param>
    public PaletteEntry(BlockKind kind, string keyword, string summary, string fresh, string means, Func<BlockDragData> drag)
    {
        _kind = kind;
        _keyword = keyword;
        _summary = summary;
        _fresh = fresh;
        _drag = drag;
        TooltipText = means;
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
        var head = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        head.AddThemeConstantOverride("separation", ShellPalette.SpaceSm);
        head.AddChild(cap);

        // What the vessel found and no program says yet (ProgramBlock.New).
        if (_fresh.Length > 0)
        {
            var fresh = ShellTheme.Text(_fresh, ShellTheme.Caption);
            fresh.MouseFilter = MouseFilterEnum.Ignore;
            fresh.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            fresh.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
            fresh.TooltipText = _fresh;
            fresh.AddThemeColorOverride("font_color", ShellPalette.Accent);
            head.AddChild(fresh);
        }

        column.AddChild(head);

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

    public override Control _MakeCustomTooltip(string forText) => ShellTheme.Tip(forText);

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
