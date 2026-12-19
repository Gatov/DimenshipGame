using System;
using Godot;

namespace Dimenship.Ui;

/// <summary>
/// The tail of a statement body: a place to drop a block that appends it, and — when the body is
/// empty — the only thing standing where its blocks would be.
/// <para>
/// Every body carries one, whether or not it is empty. Without it, an empty branch would be a
/// target the player can see and cannot hit, and appending to a full body would mean aiming at the
/// bottom half of the last block, which is a smaller target than the thing it does deserves.
/// </para>
/// </summary>
public sealed partial class BlockDropStrip : PanelContainer
{
    /// <summary>An empty body reads as a row; a filled one only needs a landing edge.</summary>
    private const int FilledHeight = 10;

    private const int IndicatorWidth = 2;

    private readonly Func<BlockDragData, Action?> _drops;
    private readonly bool _empty;

    private bool _hinted;

    /// <param name="drops">What letting go of a drag here does, or null to refuse it.</param>
    /// <param name="empty">Whether the body has nothing in it, and so is drawn as a row that says so.</param>
    public BlockDropStrip(Func<BlockDragData, Action?> drops, bool empty)
    {
        _drops = drops;
        _empty = empty;

        MouseFilter = MouseFilterEnum.Stop;
        CustomMinimumSize = new Vector2(0, empty ? BlockView.RowHeight : FilledHeight);
    }

    public override void _Ready()
    {
        if (!_empty)
        {
            AddThemeStyleboxOverride("panel", new StyleBoxEmpty());
            return;
        }

        AddThemeStyleboxOverride("panel", ShellTheme.Block(ShellPalette.BgBase, highlighted: false));

        // Said in words, not implied by an empty space: a branch with nothing in it commands
        // nothing, and the player should be able to tell that from the canvas alone.
        var label = new Label
        {
            Text = "EMPTY — DROP A BLOCK HERE",
            MouseFilter = MouseFilterEnum.Ignore,
            VerticalAlignment = VerticalAlignment.Center,
            ThemeTypeVariation = ShellTheme.Note,
        };
        AddChild(label);
    }

    public override bool _CanDropData(Vector2 atPosition, Variant data)
    {
        var accepts = Drop(data) is not null;

        if (accepts != _hinted)
        {
            _hinted = accepts;
            QueueRedraw();
        }

        return accepts;
    }

    public override void _DropData(Vector2 atPosition, Variant data)
    {
        var drop = Drop(data);
        _hinted = false;
        QueueRedraw();
        drop?.Invoke();
    }

    public override void _Notification(int what)
    {
        // The landing edge of a filled body is drawn only while something is being carried: a bar after every list
        // is most of what a program at rest would show.
        if (!_empty && what is (int)NotificationDragBegin or (int)NotificationDragEnd)
        {
            AddThemeStyleboxOverride("panel", what == NotificationDragBegin
                ? ShellTheme.Block(ShellPalette.BgBase, highlighted: false)
                : new StyleBoxEmpty());
        }

        if ((what != NotificationDragEnd && what != NotificationMouseExit) || !_hinted)
        {
            return;
        }

        _hinted = false;
        QueueRedraw();
    }

    public override void _Draw()
    {
        if (_hinted)
        {
            DrawRect(
                new Rect2(Vector2.Zero, Size), ShellPalette.Accent,
                filled: false, width: IndicatorWidth);
        }
    }

    private Action? Drop(Variant data) =>
        data.VariantType == Variant.Type.Object && data.AsGodotObject() is BlockDragData payload ? _drops(payload) : null;
}
