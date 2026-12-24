using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Dimenship.Ui;

/// <summary>Where a drop lands on a block: before it, after it, or in its question's place.</summary>
public enum DropHint
{
    None,
    Before,
    After,
    Replace,
}

/// <summary>What a block is, which is the only thing its fill colour encodes.</summary>
public enum BlockKind
{
    /// <summary>A rule's own header, and the <c>IF</c> that leads a rule.</summary>
    Control,

    /// <summary>A predicate. Never a statement: a condition is always something's gate.</summary>
    Condition,

    /// <summary>A bounded command. The leaf of every path.</summary>
    Action,

    /// <summary>An <c>IF</c> / <c>ELSE IF</c> / <c>ELSE</c> arm's header.</summary>
    Branch,
}

/// <summary>A drop a block would take: the mark to draw while the pointer is over it, and what letting go does.</summary>
public sealed record BlockDrop(DropHint Hint, Action Land);

/// <summary>
/// One row of the rule ladder: a keyword cap, the slots its kind declares, and the drag and drop
/// behaviour that makes the row authorable.
/// <para>
/// A block is dragged <b>by its keyword cap or its padding</b>, never by a slot — a slot's own
/// control takes the press so that clicking a dropdown opens it instead of starting a drag.
/// </para>
/// <para>
/// It knows no program. The canvas that builds it hands over its controls and answers what may be dropped on it.
/// </para>
/// <para>
/// Selection and focus are both a border colour change, following <see cref="NodeCard"/>: no glow,
/// no growth, because growth would shift the row's hit area and reflow every row beneath it.
/// </para>
/// </summary>
public sealed partial class BlockView : PanelContainer
{
    /// <summary>The spec's row height. A block is one row, always.</summary>
    public const int RowHeight = 28;

    /// <summary>The drop line, and the border of a condition slot about to be replaced.</summary>
    private const int IndicatorWidth = 2;

    private readonly BlockKind _kind;
    private readonly string _keyword;
    private readonly IReadOnlyList<Control> _slots;
    private readonly string? _words;

    private StyleBoxFlat? _resting;
    private StyleBoxFlat? _highlighted;
    private StyleBoxFlat? _faulted;
    private StyleBoxFlat? _waiting;
    private Label? _mark;
    private string? _fault;
    private bool _unfinished;
    private bool _marked;
    private DropHint _hint;
    private bool _selected;
    private bool _focused;

    public BlockView(
        BlockKind kind,
        string keyword,
        IReadOnlyList<Control> slots,
        string? words = null)
    {
        _kind = kind;
        _keyword = keyword;
        _slots = slots;
        _words = words;

        MouseFilter = MouseFilterEnum.Stop;
        FocusMode = FocusModeEnum.All;
        CustomMinimumSize = new Vector2(0, RowHeight);
    }

    /// <summary>What picking this row up carries. Null on a row that cannot be picked up, such as an <c>ELSE</c>.</summary>
    public Func<BlockDragData>? Drag { get; init; }

    /// <summary>
    /// What a drag would do here, given how far down the row the pointer is, 0 at the top and 1 at the bottom. Null
    /// refuses it: a drop that lands somewhere other than where the player aimed is worse than one that does not land.
    /// </summary>
    public Func<BlockDragData, float, BlockDrop?>? Drops { get; init; }

    public Action? OnSelected { get; init; }

    public override void _Ready()
    {
        _resting = ShellTheme.Block(ShellPalette.BgPanel, highlighted: false);
        _highlighted = ShellTheme.Block(ShellPalette.BgPanel, highlighted: true);
        _faulted = ShellTheme.Block(ShellPalette.BgPanel, highlighted: false);
        _faulted.BorderColor = ShellPalette.StateFault;
        _waiting = ShellTheme.Block(ShellPalette.BgPanel, highlighted: false);
        _waiting.BorderColor = ShellPalette.StateWarn;

        // Applied rather than assumed resting: a block may already have been marked selected by the
        // canvas that built it, before it ever entered the tree.
        ApplyChrome();

        var row = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        row.AddThemeConstantOverride("separation", ShellPalette.SpaceMd);
        AddChild(row);

        row.AddChild(Cap(_kind, _keyword));

        foreach (var slot in _slots)
        {
            row.AddChild(slot);
            TakeDropsFrom(slot);
        }

        // A block with no slots has nothing else to say which block it is, so its sentence is its
        // text. Primary-coloured, not a note's faint: it is the block's meaning, not an aside.
        if (_words is not null)
        {
            row.AddChild(Words(_words));
        }

        _mark = ShellTheme.Text("← LAST CHOICE", ShellTheme.Note);
        _mark.MouseFilter = MouseFilterEnum.Ignore;
        _mark.VerticalAlignment = VerticalAlignment.Center;
        _mark.AddThemeColorOverride("font_color", ShellPalette.Accent);
        _mark.Visible = _marked;
        row.AddChild(_mark);

        FocusEntered += () => SetFocused(true);
        FocusExited += () => SetFocused(false);
    }

    public void SetSelected(bool selected)
    {
        if (_selected == selected)
        {
            return;
        }

        _selected = selected;
        ApplyChrome();
    }

    /// <summary>
    /// Marks the block the program cannot run with, or clears it on null. The reason is its tooltip and stands beside
    /// APPLY too, so the colour is never the only thing that says it. An <paramref name="unfinished"/> one, a list left
    /// empty (<c>ProgramFault.IsEmptyList</c>), is outlined in the warning colour and not the fault's: a rule
    /// + ADD RULE has just made is waiting for its first block, and is no mistake.
    /// </summary>
    public void SetFault(string? reason, bool unfinished = false)
    {
        if (_fault == reason && _unfinished == unfinished)
        {
            return;
        }

        _fault = reason;
        _unfinished = unfinished;
        TooltipText = reason ?? string.Empty;
        ApplyChrome();
    }

    /// <summary>Marks the line the facility's present job came from, in the words its inspector uses.</summary>
    public void SetMarked(bool marked)
    {
        _marked = marked;
        if (_mark is not null)
        {
            _mark.Visible = marked;
        }
    }

    public override void _GuiInput(InputEvent @event)
    {
        switch (@event)
        {
            case InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left }:
                GrabFocus();
                OnSelected?.Invoke();
                AcceptEvent();
                break;

            case InputEventKey { Pressed: true, Echo: false, Keycode: Key.Enter or Key.KpEnter }:
                OnSelected?.Invoke();
                AcceptEvent();
                break;
        }
    }

    public override Variant _GetDragData(Vector2 atPosition)
    {
        if (Drag is null)
        {
            return default;
        }

        SetDragPreview(Preview(_keyword, ShellPalette.BgPanel));

        // Through the implicit GodotObject conversion. Variant.From carries a generic constraint
        // the payload has no reason to satisfy.
        return Drag();
    }

    /// <summary>
    /// Hands this block whatever is dropped on a control inside it. A list or a number box stops the mouse, and the engine
    /// asks nothing behind one that does, so a WHERE let go on the lists in the middle of SORT BY fell to nobody and the
    /// drop did nothing. Letting the mouse through instead would have every press on a list select the block and take the
    /// focus from what is being typed.
    /// </summary>
    private void TakeDropsFrom(Control inside)
    {
        if (inside.MouseFilter == MouseFilterEnum.Stop)
        {
            inside.SetDragForwarding(
                default,
                Callable.From((Vector2 at, Variant data) => _CanDropData(Here(inside, at), data)),
                Callable.From((Vector2 at, Variant data) => _DropData(Here(inside, at), data)));
        }

        // The internal children too: a number box's text is one, and it is what lies under the pointer.
        foreach (var child in inside.GetChildren(includeInternal: true).OfType<Control>())
        {
            TakeDropsFrom(child);
        }
    }

    private Vector2 Here(Control inside, Vector2 at) => GetGlobalTransform().AffineInverse() * (inside.GetGlobalTransform() * at);

    public override bool _CanDropData(Vector2 atPosition, Variant data)
    {
        var hint = Resolve(data, atPosition)?.Hint ?? DropHint.None;

        if (hint != _hint)
        {
            _hint = hint;
            QueueRedraw();
        }

        return hint != DropHint.None;
    }

    public override void _DropData(Vector2 atPosition, Variant data)
    {
        var drop = Resolve(data, atPosition);
        ClearHint();
        drop?.Land();
    }

    /// <summary>
    /// Godot broadcasts the end of a drag to every control, which is the only reliable moment to
    /// drop a hint that was left painted on a row the pointer never returned to.
    /// </summary>
    public override void _Notification(int what)
    {
        if (what == NotificationDragEnd || what == NotificationMouseExit)
        {
            ClearHint();
        }
    }

    public override void _Draw()
    {
        switch (_hint)
        {
            case DropHint.Replace:
                DrawRect(
                    new Rect2(Vector2.Zero, Size), ShellPalette.Accent,
                    filled: false, width: IndicatorWidth);
                break;

            case DropHint.Before:
                DrawRect(
                    new Rect2(0, 0, Size.X, IndicatorWidth), ShellPalette.Accent);
                break;

            case DropHint.After:
                DrawRect(
                    new Rect2(0, Size.Y - IndicatorWidth, Size.X, IndicatorWidth),
                    ShellPalette.Accent);
                break;
        }
    }

    /// <summary>
    /// The category colour, and the word that says the same thing. The colour is redundant by
    /// construction — a player who cannot tell <c>BlockAction</c> from <c>BlockBranch</c> still
    /// reads <c>JOB</c> and <c>ELSE IF</c> — which is what the no-colour-alone rule requires. The
    /// palette's entries wear the same one, so a block is dragged in the colour it lands in.
    /// </summary>
    internal static Control Cap(BlockKind kind, string keyword)
    {
        var cap = new PanelContainer { MouseFilter = MouseFilterEnum.Ignore };
        cap.AddThemeStyleboxOverride("panel", ShellTheme.Block(Fill(kind), highlighted: false));

        var label = new Label
        {
            Text = keyword.ToUpperInvariant(),
            MouseFilter = MouseFilterEnum.Ignore,
            VerticalAlignment = VerticalAlignment.Center,
            ThemeTypeVariation = ShellTheme.Tag,
        };
        cap.AddChild(label);

        return cap;
    }

    internal static Color Fill(BlockKind kind) => kind switch
    {
        BlockKind.Control => ShellPalette.BlockControl,
        BlockKind.Branch => ShellPalette.BlockBranch,
        BlockKind.Action => ShellPalette.BlockAction,
        _ => ShellPalette.BlockCondition,
    };

    private static Label Words(string text)
    {
        var label = new Label
        {
            Text = text,
            MouseFilter = MouseFilterEnum.Ignore,
            VerticalAlignment = VerticalAlignment.Center,
            ThemeTypeVariation = ShellTheme.Micro,
        };
        return label;
    }

    /// <summary>What follows the pointer while a block is dragged.</summary>
    internal static Control Preview(string label, Color fill)
    {
        var preview = new PanelContainer { Modulate = new Color(1, 1, 1, 0.8f) };
        preview.AddThemeStyleboxOverride(
            "panel", ShellTheme.Block(fill, highlighted: true));

        var text = ShellTheme.Text(label.ToUpperInvariant(), ShellTheme.Tag);
        preview.AddChild(text);

        return preview;
    }

    private BlockDrop? Resolve(Variant data, Vector2 atPosition) =>
        BlockDragData.From(data) is { } payload
            ? Drops?.Invoke(payload, Size.Y > 0 ? atPosition.Y / Size.Y : 0)
            : null;

    private void ClearHint()
    {
        if (_hint == DropHint.None)
        {
            return;
        }

        _hint = DropHint.None;
        QueueRedraw();
    }

    private void SetFocused(bool focused)
    {
        if (_focused == focused)
        {
            return;
        }

        _focused = focused;
        ApplyChrome();
    }

    /// <summary>
    /// The override, not the stylebox, is what has to be deduped: it allocates. Silent before
    /// <see cref="_Ready"/>, which builds the styleboxes — the state is kept and applied there.
    /// </summary>
    private void ApplyChrome()
    {
        if (_resting is null || _highlighted is null || _faulted is null || _waiting is null)
        {
            return;
        }

        AddThemeStyleboxOverride("panel", _selected || _focused ? _highlighted
            : _fault is null ? _resting
            : _unfinished ? _waiting
            : _faulted);
    }
}
