using System;
using System.Collections.Generic;
using Dimenship.Core.Simulation;
using Dimenship.Shell;
using Dimenship.ShellModel;
using Godot;

namespace Dimenship.Ui;

/// <summary>
/// The chrome every graph node shares: a bordered frame, an identifier badge over its corner, an
/// icon, a title, a caption-and-value line, a selection highlight and a hit area. Subclasses supply
/// the body and say how to read themselves out of a snapshot.
/// <para>
/// A plain <see cref="Control"/> holding a <see cref="PanelContainer"/> rather than being one. A
/// container lays out every <see cref="Control"/> child to fill it, badge included, and the badge
/// has to hang off the frame's top-left corner and overlap its border. A non-container parent lays
/// out nothing, so the frame can fill it and the badge can sit where it belongs.
/// </para>
/// <para>
/// Cards are focusable, so the shell's existing Tab traversal reaches them and Enter selects.
/// There is no graph-specific key.
/// </para>
/// </summary>
public abstract partial class NodeCard : Control
{
    /// <summary>Inline card meters are 4px, which is below the height a rounded fill is legible at.</summary>
    protected const int MeterHeight = 4;

    /// <summary>
    /// The dashed outline an unbuilt card wears in place of the border its frame gives up. A
    /// hairline, because it stands exactly where that border stood.
    /// </summary>
    private const float OutlineWidth = 1f;

    /// <summary>
    /// How far outside the frame the outline stands, beyond its own half-stroke. A
    /// <see cref="StyleBoxFlat"/> anti-aliases by feathering about a pixel past its rect, and once
    /// the slot's fill went opaque that feather painted straight over a hairline laid flush against
    /// it — the dash disappeared exactly when the slot stopped being see-through.
    /// </summary>
    private const float OutlineClearance = 1f;

    /// <summary>
    /// The clear space between an unbuilt card's dashed outline and the selection halo around it,
    /// so a selected slot reads as a dashed outline inside a ring of light and not as one blur.
    /// </summary>
    private const float HaloGap = 2f;

    /// <summary>Segments per rounded corner of the halo, as the graph's elbow arcs use.</summary>
    private const int HaloCornerSegments = 8;

    private static readonly StyleBoxFlat Resting = ShellTheme.Card(selected: false);
    private static readonly StyleBoxFlat Selected = ShellTheme.Card(selected: true);

    // The same two boxes without their border, for a card whose outline is drawn dashed instead.
    // Four styleboxes built once rather than one built per chrome change: the override allocates,
    // the box does not have to.
    private static readonly StyleBoxFlat RestingUnbuilt = ShellTheme.Card(selected: false, built: false);
    private static readonly StyleBoxFlat SelectedUnbuilt = ShellTheme.Card(selected: true, built: false);

    // A bare-hull slot's plate, at rest and selected. See SetBare.
    private static readonly StyleBoxFlat RestingPlate = ShellTheme.BareSlot(selected: false);
    private static readonly StyleBoxFlat SelectedPlate = ShellTheme.BareSlot(selected: true);

    private readonly string _badge;
    private readonly string _icon;

    private PanelContainer _frame = null!;
    private HBoxContainer _body = null!;
    private VBoxContainer _column = null!;
    private Control _header = null!;

    /// <summary>The rows of the column that stay at full strength on an unbuilt card, besides the header; see <see cref="KeepLegible"/>.</summary>
    private readonly HashSet<Control> _legible = new();
    private Control _badgeChip = null!;
    private IconSlot _bareMark = null!;
    private Label _caption = null!;
    private Label _value = null!;
    private IconSlot _stage = null!;
    private IconSlot _item = null!;
    private Color? _lastValueColor;
    private bool _selected;
    private bool _focused;
    private bool _built = true;
    private bool _bare;

    // Frame time since this card was selected, summed from FrameClock.StepMs and read through
    // SelectionHalo. Starts settled, so a card is never drawn mid-pulse it was not selected for.
    private long _sinceSelectedMs = SelectionHalo.PulseMs;

    protected NodeCard(GraphSelection selection, string title, string badge, string icon)
    {
        Selection = selection;
        CardTitle = title;
        _badge = badge;
        _icon = icon;
        MouseFilter = MouseFilterEnum.Stop;
        FocusMode = FocusModeEnum.All;

        // No minimum size here: the graph gives a card its rectangle and its minimum with it. A
        // whole-cell minimum set here and lowered afterwards left a wide card standing a cell
        // tall over the facilities under it.
    }

    /// <summary>Raised when the player picks this card, by click or by Enter while focused.</summary>
    public event Action<GraphSelection>? Chosen;

    /// <summary>
    /// Raised on a double-click. The card says only that it was activated; what activating it
    /// means belongs to the view that holds the snapshot, which is the one that can tell.
    /// </summary>
    public event Action<GraphSelection>? Activated;

    public GraphSelection Selection { get; }

    protected string CardTitle { get; }

    /// <summary>Reads this card's own subject out of the snapshot. A card no longer in the world says so.</summary>
    public abstract void Refresh(WorldSnapshot snapshot);

    public sealed override void _Ready()
    {
        _frame = new PanelContainer { MouseFilter = MouseFilterEnum.Ignore };
        _frame.SetAnchorsPreset(LayoutPreset.FullRect);

        // Through ApplyChrome rather than seeded with Resting directly, so which of the four boxes
        // a card wears is decided in exactly one place and a card built before it was ever shown
        // cannot open wearing the wrong one.
        ApplyChrome();
        AddChild(_frame);

        // The frame's one child is a row, not the text column, so a card can hang a full-height
        // gauge down its right edge beside every row at once. A card without one is unaffected:
        // the column expands into the whole frame exactly as it did when it was the only child.
        _body = new HBoxContainer();
        _body.AddThemeConstantOverride("separation", ShellPalette.SpaceMd);
        _frame.AddChild(_body);

        var column = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        column.AddThemeConstantOverride("separation", ShellPalette.SpaceSm);
        _body.AddChild(column);

        _column = column;
        _header = Header();
        column.AddChild(_header);
        BuildBody(column);

        // Added after the frame so it draws over the frame's border, and positioned outward by
        // SpaceSm so it overlaps that border rather than sitting inside the padding.
        _badgeChip = Badge();
        AddChild(_badgeChip);

        // All a bare slot shows (SetBare). On the card and not in the body, which a bare slot hides.
        _bareMark = new IconSlot("facility", _icon, IconSlot.CardSize, ShellPalette.BareMark);
        // Grown both ways from the centre point: an offset preset reads the icon's size, which is still
        // nothing here, and left it half an icon low and to the right.
        _bareMark.SetAnchorsPreset(LayoutPreset.Center);
        _bareMark.GrowHorizontal = GrowDirection.Both;
        _bareMark.GrowVertical = GrowDirection.Both;
        AddChild(_bareMark);

        ApplyDimming();
        ApplyBare();

        // Focus is drawn the same way selection is, because a card has no chrome to spare for a
        // second indicator and a ring around it would grow its hit area.
        FocusEntered += () => SetFocused(true);
        FocusExited += () => SetFocused(false);

        // Here and not in the constructor: Godot turns processing on at READY for any node that
        // overrides _Process, and every card would then redraw every frame for nothing.
        SetProcess(_selected && _sinceSelectedMs < SelectionHalo.PulseMs);
    }

    /// <summary>
    /// Selecting a card starts its halo's one pulse (<see cref="SelectionHalo"/>); the card
    /// processes frames only until the pulse settles, so a steady halo costs nothing per frame.
    /// Under <see cref="GraphicsSettings.ReduceMotion"/> it starts settled, as the campaign intro
    /// opens whole: the halo is still the selection's signal, only without the motion.
    /// <paramref name="pulse"/> false draws it settled at once, for a selection the card is told of
    /// rather than one just made: a remount of the base graph builds fresh cards for a selection
    /// that has already pulsed, and pulsing it again on every view change says "selected" twice.
    /// </summary>
    public void SetSelected(bool selected, bool pulse = true)
    {
        if (_selected == selected)
        {
            return;
        }

        _selected = selected;
        _sinceSelectedMs = selected && pulse && !Settings.Current.Graphics.ReduceMotion ? 0 : SelectionHalo.PulseMs;
        SetProcess(_selected && _sinceSelectedMs < SelectionHalo.PulseMs);
        ApplyChrome();
    }

    public override void _Process(double delta)
    {
        _sinceSelectedMs += FrameClock.StepMs(delta);
        QueueRedraw();

        if (_sinceSelectedMs >= SelectionHalo.PulseMs)
        {
            SetProcess(false);
        }
    }

    /// <summary>
    /// Dims the card's readings through <see cref="ShellPalette.UnbuiltModulate"/> rather than a
    /// second set of text colours, all but its name and what <see cref="KeepLegible"/> names (see
    /// <see cref="ApplyDimming"/>): only an executor card ever calls this — a storage or power card
    /// has nothing that is ever unbuilt. <c>Built</c> only ever moves false to true, on
    /// commissioning, and never back, but the toggle is symmetric anyway rather than a one-shot: a
    /// card is torn down and rebuilt when its snapshot delivery starts, not reused across a whole
    /// session. Defaulting to built is what lets every other card kind never call this at all and
    /// still draw correctly.
    /// </summary>
    public void SetBuilt(bool built)
    {
        if (_built == built)
        {
            return;
        }

        _built = built;
        ApplyDimming();

        // The frame's fill and border and the dashed outline that stands in for that border all
        // follow this flag, and ApplyChrome is what moves them together.
        ApplyChrome();
    }

    /// <summary>
    /// Draws the card as a bare-hull plate, or as itself again (unfinished vessel spec, Decision 8).
    /// A bare slot is hull nobody has made fit for a facility, and the owner's point is that the
    /// opening diagram should not spend the player's attention on it: the body, with its name and
    /// every reading, and the badge are hidden, the dashed outline that marks a place to build is not
    /// drawn, and what is left is a <see cref="ShellTheme.BareSlot"/> plate in the slot's authored place with
    /// the facility's icon alone at its centre, in <see cref="ShellPalette.BareMark"/>. The plate was empty
    /// at first, and an empty plate said nothing of what the place is for. The
    /// card keeps its rectangle and its hit area, so it is still selected by a click, wears the halo,
    /// and keeps its place for the day its space is prepared, when nothing on the graph moves.
    /// <para>
    /// Hidden rather than dimmed further, because a name at a lower alpha is still a name to read,
    /// and a plate with text on it is the unbuilt slot it is not yet. Like <see cref="SetBuilt"/> it
    /// must be called after the card is in the tree: <c>ApplyChrome</c> dereferences the frame
    /// <see cref="_Ready"/> makes, unguarded.
    /// </para>
    /// </summary>
    public void SetBare(bool bare)
    {
        if (_bare == bare)
        {
            return;
        }

        _bare = bare;
        ApplyBare();
        ApplyChrome();
    }

    private void ApplyBare()
    {
        if (_body is null || _badgeChip is null)
        {
            return;
        }

        _body.Visible = !_bare;
        _badgeChip.Visible = !_bare;
        _bareMark.Visible = _bare;
    }

    /// <summary>
    /// A row of the card's column that stays at full strength while the card is unbuilt, as the header does. The
    /// unbuilt executor card keeps its phase line this way, because its name and that line are what a player
    /// choosing the next build reads (issue #80, UX-07). Called from <see cref="BuildBody"/>, before the first dimming.
    /// </summary>
    protected void KeepLegible(Control control) => _legible.Add(control);

    /// <summary>
    /// The modulate goes on the readings and the badge, never on the card or its frame. Modulating the
    /// card dimmed the fill with the text, so an unbuilt slot was a 40% window onto the routes and
    /// nebula behind it and its own dashed outline drew at 40% of a hairline: on the backdrop it
    /// read as a glitch, not as a place to build. The frame stays opaque
    /// (<see cref="ShellPalette.BgSlot"/>) and the outline full strength, and only what is written
    /// inside recedes.
    /// <para>
    /// And not on all of that either (issue #80, UX-07, the owner's decision of 2026-12-23, reversing the
    /// construction-interface spec's whole-card fade): the header, with the card's name and its Not built
    /// headline, and the rows passed to <see cref="KeepLegible"/> stay at full strength, and only the readings an
    /// unbuilt slot does not have yet (its queue, meters, gauge) and the badge fade. Faded whole, the name was the
    /// hardest thing on the card to read at the moment the player most needed it. The slot still reads as unbuilt
    /// by its dashed outline, its faded readings and its phase word.
    /// </para>
    /// <para>
    /// Called from <see cref="_Ready"/> as well, because a card can be told it is unbuilt before
    /// its body exists. Every row is made in <see cref="BuildBody"/>, so none is added after.
    /// </para>
    /// </summary>
    private void ApplyDimming()
    {
        if (_body is null || _badgeChip is null)
        {
            return;
        }

        var modulate = _built ? Colors.White : ShellPalette.UnbuiltModulate;
        _badgeChip.Modulate = modulate;
        foreach (var child in _body.GetChildren())
        {
            if (child is CanvasItem item && child != _column)
            {
                item.Modulate = modulate;
            }
        }

        foreach (var child in _column.GetChildren())
        {
            if (child is Control row)
            {
                row.Modulate = row == _header || _legible.Contains(row) ? Colors.White : modulate;
            }
        }
    }

    /// <summary>
    /// The unbuilt card's own border, dashed, because its frame's stylebox has given one up — see
    /// <see cref="ShellTheme.Card"/>. A built card draws nothing here and pays for nothing.
    /// <para>
    /// Half a stroke proud of the frame rather than laid on its edge: the frame is a child, so it
    /// paints its opaque <see cref="ShellPalette.BgSlot"/> fill after this, and a hairline centred
    /// on the boundary would lose its inner half to it — half a mark reads as a smear rather than
    /// as a dash. Nothing clips it; the badge already hangs outside this rect.
    /// </para>
    /// <para>
    /// The colour is the one the frame's border would have carried, so the two signals compose
    /// rather than compete for the same channel: a selected slot is a dashed outline in the accent
    /// colour, and neither reading has to give the other its turn.
    /// </para>
    /// </summary>
    public override void _Draw()
    {
        if (_selected)
        {
            DrawHalo();
        }

        if (_built || _bare)
        {
            return;
        }

        ShellTheme.DrawDashedPolyline(
            this,
            Outline(Size, (OutlineWidth / 2f) + OutlineClearance),
            _selected || _focused ? ShellPalette.Accent : ShellPalette.SlotOutline,
            OutlineWidth);
    }

    /// <summary>
    /// The selection halo: a ring of projected light around the frame, outside an unbuilt card's
    /// dashed outline (launch holoscreen spec, Decision 3). A selection used to be the frame's
    /// accent border and nothing else, which a player could miss; the halo is the same signal made
    /// visible, never a second one, so the border still turns accent beneath it. The projection
    /// colour rather than the accent, because the halo is light thrown on the graph, as the glass
    /// and the line art are, and the accent is already the border's. A soft pass three times as
    /// wide goes under the core stroke, as under a laser trace, and both are scaled by the pulse.
    /// </summary>
    private void DrawHalo()
    {
        var strength = SelectionHalo.StrengthPermille(_sinceSelectedMs) / 1000f;
        var core = ShellPalette.Projection;
        core.A *= strength;
        var soft = ShellPalette.ProjectionHalo;
        soft.A *= strength;

        var bleed = OutlineClearance + OutlineWidth + HaloGap + (ShellPalette.HaloWidth / 2f);
        var ring = RoundedOutline(Size, bleed, ShellPalette.RadiusLg + bleed);

        DrawPolyline(ring, soft, ShellPalette.HaloWidth * 3f, antialiased: true);
        DrawPolyline(ring, core, ShellPalette.HaloWidth, antialiased: true);
    }

    /// <summary>
    /// A rounded rectangle <paramref name="bleed"/> outside the card, as a closed polyline. The
    /// corners follow the frame's own radius grown by the bleed, so the ring keeps an even distance
    /// from the frame all the way round rather than pinching in at the corners.
    /// </summary>
    private static Vector2[] RoundedOutline(Vector2 size, float bleed, float radius)
    {
        var min = new Vector2(-bleed, -bleed);
        var max = size + new Vector2(bleed, bleed);
        var centres = new[]
        {
            new Vector2(max.X - radius, min.Y + radius),
            new Vector2(max.X - radius, max.Y - radius),
            new Vector2(min.X + radius, max.Y - radius),
            new Vector2(min.X + radius, min.Y + radius),
        };

        var points = new Vector2[(4 * (HaloCornerSegments + 1)) + 1];
        var n = 0;

        for (var corner = 0; corner < 4; corner++)
        {
            // Top-right first, sweeping clockwise from straight up, each corner a quarter turn on.
            var start = (corner - 1) * (Mathf.Pi / 2f);
            for (var step = 0; step <= HaloCornerSegments; step++)
            {
                var angle = start + (step * (Mathf.Pi / 2f) / HaloCornerSegments);
                points[n++] = centres[corner] + (new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius);
            }
        }

        points[n] = points[0];
        return points;
    }

    /// <summary>
    /// A rectangle as a closed five-point polyline, the last point being the first. One shape
    /// through the one dashed-stroke helper rather than a rectangle-specific second helper — and
    /// closing it is what carries the mark-and-space pattern around all four corners instead of
    /// restarting it at each of them.
    /// </summary>
    private static Vector2[] Outline(Vector2 size, float bleed)
    {
        var min = new Vector2(-bleed, -bleed);
        var max = size + new Vector2(bleed, bleed);

        return new[]
        {
            min,
            new Vector2(max.X, min.Y),
            max,
            new Vector2(min.X, max.Y),
            min,
        };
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
    /// The override, not the stylebox itself, is what has to be deduped: it allocates.
    /// <para>
    /// The redraw goes with it rather than beside each caller, because <see cref="_Draw"/> reads the
    /// same three flags this does. Godot repaints a canvas item only when asked, so without it an
    /// unbuilt card's outline would keep whatever colour it had the first time the card happened to
    /// be painted, and would still be there the tick after commissioning cleared it.
    /// </para>
    /// </summary>
    private void ApplyChrome()
    {
        var highlighted = _selected || _focused;

        _frame.AddThemeStyleboxOverride(
            "panel",
            _bare
                ? highlighted ? SelectedPlate : RestingPlate
                : _built
                    ? highlighted ? Selected : Resting
                    : highlighted ? SelectedUnbuilt : RestingUnbuilt);

        QueueRedraw();
    }

    public override void _GuiInput(InputEvent @event)
    {
        switch (@event)
        {
            // Ahead of the single press, which would also match it. The first press of the pair has
            // already selected the card, so this one only asks for its action.
            case InputEventMouseButton { Pressed: true, DoubleClick: true, ButtonIndex: MouseButton.Left }:
                Activated?.Invoke(Selection);
                AcceptEvent();
                break;

            case InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left }:
                GrabFocus();
                Chosen?.Invoke(Selection);
                AcceptEvent();
                break;

            // Enter on a focused card, which is how the shell's Tab traversal reaches a node.
            case InputEventKey { Pressed: true, Echo: false, Keycode: Key.Enter or Key.KpEnter }:
                Chosen?.Invoke(Selection);
                AcceptEvent();
                break;
        }
    }

    /// <summary>Adds the per-kind rows beneath the shared header.</summary>
    protected abstract void BuildBody(VBoxContainer column);

    /// <summary>
    /// Sets the card's headline reading: a caption saying what is being reported, and the value
    /// itself. Colour never travels alone — the value is always a word or a quantity that says the
    /// same thing the colour does.
    /// </summary>
    protected void Status(string caption, string value, Color color) => Status(caption, value, color, null);

    /// <summary>
    /// The headline with a stage icon before the value, and an item icon between them when the
    /// value is an amount of that item (the base graph icons spec, Decisions 1 and 2). The icons
    /// carry what the words used to, so the value can be a reading alone (<c>800 kg</c>) where a
    /// sentence was cut to an ellipsis. The stage icon takes the value's colour, so the colour still
    /// never travels alone: the icon is a shape that says the same thing.
    /// </summary>
    protected void Status(string caption, string value, Color color, StageIcon? stage, ItemId? item = null)
    {
        if (stage is { } icon)
        {
            _stage.SetIcon(icon.Domain, icon.Name);
            _stage.SetTint(color);
        }
        else
        {
            _stage.Clear();
        }

        _stage.Visible = stage is not null;

        if (item is { } shown)
        {
            _item.SetIcon("item", shown.Value);
        }
        else
        {
            _item.Clear();
        }

        _item.Visible = item is not null;

        // An empty caption hides its label, so the value starts where the caption would have: a
        // facility's standing needs no "STATUS" in front of it.
        _caption.Text = caption;
        _caption.Visible = caption.Length > 0;
        _value.Text = value;

        // Text dedupes internally; the colour override does not.
        if (_lastValueColor != color)
        {
            _lastValueColor = color;
            _value.AddThemeColorOverride("font_color", color);
        }
    }

    /// <summary>
    /// A plain text row. <paramref name="reading"/> marks a row of readings, such as counts,
    /// quantities and percentages, which draws in <see cref="ShellTheme.Value"/>'s fixed-width
    /// face. Leave it unset for a row that names something, such as a setup or a phase.
    /// </summary>
    protected static Label Row(VBoxContainer column, Color color, bool reading = false)
    {
        // Ellipsised rather than allowed to run: a card is a fixed cell on a grid, and a row that
        // overflowed would print across the card beside it.
        var label = new Label { TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis };
        if (reading)
        {
            label.ThemeTypeVariation = ShellTheme.Value;
        }

        label.AddThemeColorOverride("font_color", color);
        label.AddThemeFontSizeOverride("font_size", ShellPalette.FontMicro);
        column.AddChild(label);
        return label;
    }

    /// <summary>
    /// A row whose subject has an icon of its own: the glyph, then the same text an ordinary
    /// <see cref="Row(VBoxContainer, Color)"/> would carry. The domain is fixed per row because a
    /// row lists one kind of thing — a storage's contents are items, and stay items.
    /// </summary>
    protected static IconRow Row(VBoxContainer column, string domain, Color color, bool reading = false)
    {
        var row = new IconRow(domain, color, reading);
        column.AddChild(row);
        return row;
    }

    /// <summary>A bar and its percentage. The percentage sits in a fixed-width slot, so the bar's
    /// length does not change when the value crosses from 9% to 10%. <paramref name="percent"/>
    /// false leaves the number off for a card whose headline already states it, and the bar
    /// takes the slot's width.</summary>
    protected static CardMeter Meter(VBoxContainer column, Color fill, bool percent = true)
    {
        var meter = new CardMeter(fill, percent);
        column.AddChild(meter);
        return meter;
    }

    /// <summary>
    /// A vertical bar down the card's right edge, full card height rather than one row's. It is for
    /// the reading a facility has to be watched on continuously — the fullness of its own local
    /// storage — which an inline meter competing with the status rows for width cannot carry.
    /// It never travels alone: the card still prints the same number as text, because a bar is a
    /// length and a length is not a value.
    /// </summary>
    protected CardGauge Gauge(Color fill)
    {
        var gauge = new CardGauge(fill);
        _body.AddChild(gauge);
        return gauge;
    }

    /// <summary>
    /// A row beside the card's text column, taking the rest of the frame's width: where a card
    /// wider than a cell lays its contents across. The column is the frame row's first child and
    /// expands by default, so a card that asks for this also says how wide its column stays.
    /// </summary>
    protected HBoxContainer Aside()
    {
        var row = new HBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        row.AddThemeConstantOverride("separation", ShellPalette.SpaceMd);
        _body.AddChild(row);
        return row;
    }

    /// <summary>The icon, then the title and the headline reading beside it.</summary>
    private Control Header()
    {
        var header = new HBoxContainer();
        header.AddThemeConstantOverride("separation", ShellPalette.SpaceMd);

        header.AddChild(
            new IconSlot("facility", _icon, IconSlot.CardSize, ShellPalette.TextDim));

        var text = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        text.AddThemeConstantOverride("separation", 0);
        header.AddChild(text);

        var title = new Label
        {
            Text = CardTitle.ToUpperInvariant(),
            TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis,
            ThemeTypeVariation = ShellTheme.Heading,
        };
        text.AddChild(title);

        var line = new HBoxContainer();
        line.AddThemeConstantOverride("separation", ShellPalette.SpaceSm);
        text.AddChild(line);

        _caption = new Label();
        _caption.ThemeTypeVariation = ShellTheme.Caption;
        line.AddChild(_caption);

        // Hidden until a card sets them, so a card that never does (storage, power) reads as before.
        _stage = new IconSlot(IconSlot.RowSize, ShellPalette.TextDim) { Visible = false };
        line.AddChild(_stage);
        _item = new IconSlot(IconSlot.RowSize, ShellPalette.TextPrimary) { Visible = false };
        line.AddChild(_item);

        // The card's one coloured word, so it is a step up from every micro row beneath it, at body
        // size, which is the theme default and so is never set here.
        //
        // ExpandFill is not optional. A label that may ellipsise reports a minimum width of next to
        // nothing, and an HBox gives a child without an expand flag exactly its minimum, so for as
        // long as this line had no flag every card's headline was cut to nothing: each card read
        // STATUS, DRAW or HOLD with no reading after it.
        _value = new Label
        {
            TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
        };
        line.AddChild(_value);

        return header;
    }

    private Control Badge()
    {
        var chip = new PanelContainer
        {
            MouseFilter = MouseFilterEnum.Ignore,
            Position = new Vector2(-ShellPalette.SpaceSm, -ShellPalette.SpaceSm),
        };
        chip.AddThemeStyleboxOverride("panel", ShellTheme.Chip(active: false));

        var label = ShellTheme.Text(_badge.ToUpperInvariant(), ShellTheme.Micro);
        chip.AddChild(label);

        return chip;
    }

    /// <summary>
    /// An icon and a line of text, sized and spaced like the plain rows beside it. The slot keeps
    /// its width whether or not it has anything in it, so the text of every row on a card starts
    /// at the same x however many of them currently have icons.
    /// </summary>
    protected sealed partial class IconRow : HBoxContainer
    {
        private readonly string _domain;
        private Color _color;
        private readonly bool _reading;

        private IconSlot _icon = null!;
        private Label _text = null!;

        public IconRow(string domain, Color color, bool reading)
        {
            _domain = domain;
            _color = color;
            _reading = reading;
        }

        public override void _Ready()
        {
            AddThemeConstantOverride("separation", ShellPalette.SpaceSm);
            MouseFilter = MouseFilterEnum.Ignore;

            _icon = new IconSlot(IconSlot.RowSize, _color);
            AddChild(_icon);

            // Ellipsised for the reason every card row is: a card is a fixed cell on a grid.
            _text = new Label
            {
                TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis,
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                VerticalAlignment = VerticalAlignment.Center,
            };
            if (_reading)
            {
                _text.ThemeTypeVariation = ShellTheme.Value;
            }

            _text.AddThemeColorOverride("font_color", _color);
            _text.AddThemeFontSizeOverride("font_size", ShellPalette.FontMicro);
            AddChild(_text);
        }

        /// <summary>The row in another colour, icon and text alike, for a row whose standing can change.</summary>
        public void Tint(Color color)
        {
            if (color == _color)
            {
                return;
            }

            _color = color;
            _icon.SetTint(color);
            _text.AddThemeColorOverride("font_color", color);
        }

        /// <summary>
        /// Sets both halves at once, because they describe the same thing and a row that updated
        /// its text without its icon would be captioning the previous subject. An empty name
        /// empties the slot, which is what a row with nothing in it needs.
        /// </summary>
        public void Set(string name, string text)
        {
            if (string.IsNullOrEmpty(name))
            {
                _icon.Clear();
            }
            else
            {
                _icon.SetIcon(_domain, name);
            }

            _text.Text = text;
        }

        /// <summary>
        /// Sets both halves with an icon from any domain: a line whose subject changes kind with the
        /// card's state (an unbuilt slot's phase is a status glyph, its preparing space the material's
        /// item) cannot keep one domain. A null icon hides the slot, unlike the other overload's empty
        /// name: this is one line, with no rows beside it to align with, and an empty slot kept its
        /// 20 pixels out of words that never have an icon (a pad's SITE · PHASE · LANDED 2,400 kg).
        /// </summary>
        public void Set(StageIcon? icon, string text)
        {
            if (icon is { } shown)
            {
                _icon.SetIcon(shown.Domain, shown.Name);
            }
            else
            {
                _icon.Clear();
            }

            _icon.Visible = icon is not null;

            _text.Text = text;
        }

        /// <summary>
        /// Colours both halves, for a line whose colour says something that changes (an unbuilt slot's verdict).
        /// The colour given at construction is the row's until this is called.
        /// </summary>
        public void SetTint(Color color)
        {
            _icon.SetTint(color);
            _text.AddThemeColorOverride("font_color", color);
        }
    }

    /// <summary>A 4px bar with a right-aligned percentage in a fixed-width slot.</summary>
    protected sealed partial class CardMeter : HBoxContainer
    {
        /// <summary>Wide enough for "100%" at <see cref="ShellPalette.FontMicro"/>.</summary>
        private const int PercentWidth = 30;

        private readonly Color _fill;
        private readonly bool _showPercent;

        private ProgressBar _bar = null!;
        private Label _percent = null!;

        public CardMeter(Color fill, bool percent)
        {
            _fill = fill;
            _showPercent = percent;
        }

        public override void _Ready()
        {
            AddThemeConstantOverride("separation", ShellPalette.SpaceSm);

            _bar = new ProgressBar
            {
                MinValue = 0,
                MaxValue = 1,
                ShowPercentage = false,
                CustomMinimumSize = new Vector2(0, MeterHeight),
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                SizeFlagsVertical = SizeFlags.ShrinkCenter,
            };
            _bar.AddThemeStyleboxOverride("fill", ShellTheme.MeterFill(_fill, MeterHeight));
            _bar.AddThemeStyleboxOverride("background", ShellTheme.MeterTrough(MeterHeight));
            AddChild(_bar);

            _percent = new Label
            {
                CustomMinimumSize = new Vector2(PercentWidth, 0),
                HorizontalAlignment = HorizontalAlignment.Right,
                ThemeTypeVariation = ShellTheme.Value,
                Visible = _showPercent,
            };
            _percent.AddThemeColorOverride("font_color", ShellPalette.TextPrimary);
            _percent.AddThemeFontSizeOverride("font_size", ShellPalette.FontMicro);
            AddChild(_percent);
        }

        public void Set(float fill)
        {
            var clamped = Mathf.Clamp(fill, 0f, 1f);
            _bar.Value = clamped;

            // Floored rather than rounded: a bar that has not filled must not read 100%.
            _percent.Text = $"{Mathf.FloorToInt(clamped * 100f)}%";
        }

        /// <summary>
        /// An empty trough with no percentage, for a meter measuring nothing right now — a
        /// facility between runs. A bare <c>0%</c> there sat unlabelled at the corner of every idle
        /// card, a percentage of no named quantity. The slot keeps its width, so the bar does not
        /// lengthen when a run starts.
        /// </summary>
        public void Clear()
        {
            _bar.Value = 0;
            _percent.Text = string.Empty;
        }
    }

    /// <summary>
    /// A <see cref="MeterHeight"/>-wide bar filling from the bottom, sized by anchors rather than
    /// by a <see cref="ProgressBar"/>: Godot's bar fills left to right, and a rotated control would
    /// carry a rotated hit area across the card behind it.
    /// <para>
    /// Two panels rather than one panel and a draw call, so the trough and the fill are the same
    /// <see cref="ShellTheme.MeterTrough"/> and <see cref="ShellTheme.MeterFill"/> styleboxes every
    /// other bar in the shell uses — a gauge that drew its own rectangle would be a colour outside
    /// the palette the first time either changed.
    /// </para>
    /// </summary>
    protected sealed partial class CardGauge : Control
    {
        private readonly Color _fill;

        private Panel _level = null!;

        public CardGauge(Color fill)
        {
            _fill = fill;
            MouseFilter = MouseFilterEnum.Ignore;

            // Width is fixed and height is taken from the row, so the gauge is as tall as the card
            // whatever the card's body turns out to hold.
            CustomMinimumSize = new Vector2(MeterHeight, 0);
            SizeFlagsVertical = SizeFlags.ExpandFill;
        }

        public override void _Ready()
        {
            var trough = new Panel { MouseFilter = MouseFilterEnum.Ignore };
            trough.SetAnchorsPreset(LayoutPreset.FullRect);
            trough.AddThemeStyleboxOverride("panel", ShellTheme.MeterTrough(MeterHeight));
            AddChild(trough);

            _level = new Panel { MouseFilter = MouseFilterEnum.Ignore };
            _level.AddThemeStyleboxOverride("panel", ShellTheme.MeterFill(_fill, MeterHeight));
            AddChild(_level);

            // An empty gauge until a snapshot says otherwise, rather than a full one for a frame.
            Set(0f);
        }

        /// <summary>
        /// Anchors the fill to the bottom of the track and to the given fraction of its height.
        /// The offsets are rewritten every call because Godot keeps them when an anchor moves,
        /// which would leave the bar a few pixels off its own track.
        /// </summary>
        public void Set(float fill)
        {
            var clamped = Mathf.Clamp(fill, 0f, 1f);

            _level.AnchorLeft = 0f;
            _level.AnchorRight = 1f;
            _level.AnchorTop = 1f - clamped;
            _level.AnchorBottom = 1f;
            _level.OffsetLeft = 0f;
            _level.OffsetRight = 0f;
            _level.OffsetTop = 0f;
            _level.OffsetBottom = 0f;
        }
    }
}
