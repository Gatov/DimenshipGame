using System;
using Dimenship.Shell;
using Godot;

namespace Dimenship.Ui;

/// <summary>
/// One box beside a drawing on a stage: a craft bay on the launch holoscreen, a socket in Robotics. It says what
/// the place is, what is in it, and shows that thing's image. A visual element, not an inventory object: nothing is
/// stored in it.
/// <para>
/// Its size is fixed in pixels and never scales with the drawing, because it carries text and
/// text stays at the palette's sizes. Only its centre moves with the drawing.
/// </para>
/// <para>
/// An empty box says <c>EMPTY</c> in words over a dashed <c>+</c>, drawn with
/// <see cref="ShellTheme.DrawDashedPolyline"/> — the base graph's vocabulary for "nothing is here
/// yet", so the two views say one thing one way. Selection is the card's border colour and nothing
/// else, the shell's one selection signal.
/// </para>
/// <para>
/// <b>It draws what it is handed and knows no bot</b>: a title, then on each refresh a name, a
/// subline, an art path and whether it is open (launch holoscreen spec, Decision 3), so a bay and a socket are one look and not two copies that drift. A box that is not
/// open (a bay the trip cannot use) is drawn as an unbuilt slot is, a dashed outline over a recessed
/// fill (on glass, over no fill at all), with a crossed plate where the <c>+</c> would be, and takes
/// no press.
/// </para>
/// </summary>
public sealed partial class FittingBox : PanelContainer
{
    public const int Width = StageGeometry.BoxWidth;

    /// <summary>Kind line, name line, a 64px image, the card's padding, and nothing to spare.</summary>
    public const int Height = StageGeometry.BoxHeight;

    public const int ImageSize = 64;

    /// <summary>
    /// What a subline under the image adds to the height a stage allows for the box. A filled launch bay draws about 4 px more
    /// than this comes to. It is not given them, because at the smallest window its two bays have no more room between them.
    /// </summary>
    private const int SublineHeight = 14;

    /// <summary>How far inside the frame a closed box's dashed outline runs, in pixels.</summary>
    private const float OutlineInset = 1f;

    private readonly int _index;
    private readonly string _title;
    private readonly bool _subline;
    private readonly bool _glass;
    private readonly Vector2 _artArea;

    private string? _name;
    private string? _sublineText;
    private string? _art;
    private bool _enabled = true;
    private bool _selected;
    private string? _mark;
    private string? _nothing;
    private bool _faulty;

    private Label _kind = null!;
    private Label _nameLabel = null!;
    private PanelContainer? _chip;
    private string? _chipText;
    private string? _chipShown;
    private Label _sublineLabel = null!;
    private HBoxContainer _nameRow = null!;
    private CenterContainer _artHolder = null!;
    private Control? _image;
    private string? _imagePath;
    private EmptyMark _empty = null!;

    /// <param name="index">What <see cref="Chosen"/> and <see cref="Focused"/> report.</param>
    /// <param name="title">The line across the top: a socket's kind, a bay's number.</param>
    /// <param name="subline">Whether the box has a line under its image (see <see cref="HeightFor"/>).</param>
    /// <param name="glass">
    /// Drawn as glass (<see cref="ShellTheme.GlassCard"/>), for the launch holoscreen's lit pane, where
    /// the console's opaque card read as a slab laid on it.
    /// </param>
    /// <param name="artArea">
    /// The area the image fills, by default a <see cref="ImageSize"/> square. A launch bay's is as wide
    /// as the box, because a bot's frame drawing is wide, and in a square it was a third of the box.
    /// </param>
    public FittingBox(int index, string title, bool subline = false, bool glass = false, Vector2? artArea = null)
    {
        _index = index;
        _title = title;
        _subline = subline;
        _glass = glass;
        _artArea = artArea ?? new Vector2(ImageSize, ImageSize);

        FocusMode = FocusModeEnum.All;
        MouseFilter = MouseFilterEnum.Stop;
        CustomMinimumSize = new Vector2(Width, HeightFor(subline, (int)_artArea.Y));
        ClipContents = true;
    }

    /// <summary>
    /// A box's height for an image <paramref name="artHeight"/> tall, with or without a subline: the
    /// kind line, the name line, the image, the card's padding, and nothing to spare. The stage places
    /// boxes by this, so one with no subline never grows past the rect its collisions were checked for, and a
    /// filled one with a subline does by the few pixels <see cref="SublineHeight"/> leaves out.
    /// </summary>
    public static int HeightFor(bool subline, int artHeight) =>
        Height - ImageSize + artHeight + (subline ? SublineHeight : 0);

    /// <summary>
    /// Raised with this box's socket index on <c>ui_accept</c> only, after <see cref="Chosen"/>: a
    /// keyboard player's choice, which Robotics answers by moving the focus into its side panel's list.
    /// </summary>
    public Action<int>? KeyChosen { get; set; }

    /// <summary>
    /// Whether <c>Space</c> is left to the shell, which pauses by it. For a box on a screen the game runs behind, where one
    /// clicked keeps the focus and would take the pause as a press.
    /// </summary>
    public bool LeavesSpace { get; init; }

    /// <summary>
    /// Set on the stage's last box only: <c>Tab</c> from it calls this instead of moving on in the
    /// tree's order, which reached the console before Robotics' side panel.
    /// </summary>
    public Action? TabbedOut { get; set; }

    /// <summary>Raised with this box's socket index on a click or <c>ui_accept</c>.</summary>
    public Action<int>? Chosen { get; set; }

    /// <summary>Raised when keyboard focus lands here, so focus and selection are one thing.</summary>
    public Action<int>? Focused { get; set; }

    public override void _Ready()
    {
        var column = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        column.AddThemeConstantOverride("separation", ShellPalette.SpaceXs);
        AddChild(column);

        _kind = new Label
        {
            Text = _title,
            MouseFilter = MouseFilterEnum.Ignore,
            ThemeTypeVariation = ShellTheme.Caption,
        };
        column.AddChild(_kind);

        // The name and, on a box that marks what it holds, a chip straight after it.
        _nameRow = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        _nameRow.AddThemeConstantOverride("separation", ShellPalette.SpaceSm);
        column.AddChild(_nameRow);

        _nameLabel = new Label
        {
            MouseFilter = MouseFilterEnum.Ignore,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis,
        };
        _nameRow.AddChild(_nameLabel);

        _artHolder = new CenterContainer
        {
            MouseFilter = MouseFilterEnum.Ignore,
            SizeFlagsVertical = SizeFlags.ExpandFill,
        };
        column.AddChild(_artHolder);

        _empty = new EmptyMark { Colour = _glass ? ShellPalette.ProjectionLine : ShellPalette.TextDim };
        _artHolder.AddChild(_empty);

        _sublineLabel = new Label
        {
            MouseFilter = MouseFilterEnum.Ignore,
            TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis,
            ThemeTypeVariation = ShellTheme.Note,
            Visible = _subline,
        };
        column.AddChild(_sublineLabel);

        FocusEntered += () => Focused?.Invoke(_index);
        ApplyChrome();
    }

    /// <summary>
    /// Draws <paramref name="name"/> over the art at <paramref name="art"/> (a <c>res://</c> path,
    /// <see cref="LineArtThumb.Create"/>), or <c>EMPTY</c> over a dashed <c>+</c> when the name is
    /// null, with <paramref name="subline"/> under it on a box that has one. A box that is not
    /// <paramref name="enabled"/> is closed: dashed, dim, and deaf to presses. <paramref name="mark"/> is a word
    /// after the title in the waiting colour, for a box whose content is planned and not yet so. <paramref name="nothing"/>
    /// is what stands in the name's place without one, for a screen whose model has its own words for it.
    /// <paramref name="chip"/> is a lit word straight after the name (<see cref="ShellTheme.LitChip"/>), for a box that
    /// must say what kind of thing it holds; it is drawn only beside a name. <paramref name="faulty"/> draws the name in the warning colour, for a
    /// thing that is there and does nothing.
    /// </summary>
    public void Refresh(
        string? name, string? subline, string? art, bool enabled, bool selected, string? mark = null, string? nothing = null,
        string? chip = null, bool faulty = false)
    {
        _faulty = faulty;
        _chipText = chip;
        _name = name;
        _sublineText = subline;
        _art = art;
        _enabled = enabled;
        _selected = selected;
        _mark = mark;
        _nothing = nothing;

        FocusMode = enabled ? FocusModeEnum.All : FocusModeEnum.None;

        if (IsNodeReady())
        {
            ApplyChrome();
        }
    }

    public override void _GuiInput(InputEvent @event)
    {
        if (!_enabled || (LeavesSpace && @event is InputEventKey { Keycode: Key.Space }))
        {
            return;
        }

        if (@event is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left })
        {
            GrabFocus();
            Chosen?.Invoke(_index);
            AcceptEvent();
        }
        else if (TabbedOut is not null && @event.IsActionPressed("ui_focus_next"))
        {
            TabbedOut();
            AcceptEvent();
        }
        else if (@event.IsActionPressed("ui_accept"))
        {
            Chosen?.Invoke(_index);
            KeyChosen?.Invoke(_index);
            AcceptEvent();
        }
    }

    /// <summary>A closed box's dashed outline, over the frame whose stylebox gave its border up.</summary>
    public override void _Draw()
    {
        if (_enabled)
        {
            return;
        }

        var (near, far) = (OutlineInset, Size - new Vector2(OutlineInset, OutlineInset));
        ShellTheme.DrawDashedPolyline(
            this,
            new[] { near * Vector2.One, new Vector2(far.X, near), far, new Vector2(near, far.Y), near * Vector2.One },
            _glass ? ShellPalette.ProjectionLine : ShellPalette.SlotOutline,
            1f);
    }

    private void ApplyChrome()
    {
        AddThemeStyleboxOverride(
            "panel", _glass ? ShellTheme.GlassCard(_selected, open: _enabled) : ShellTheme.Card(_selected, built: _enabled));

        _kind.Text = _mark is null ? _title : $"{_title} · {_mark}";
        ShellTheme.Tint(_kind, _mark is null ? ShellPalette.TextDim : ShellPalette.StateWarn);

        _nameLabel.Text = _name ?? _nothing ?? (_enabled ? "EMPTY" : "CLOSED");
        _nameLabel.AddThemeColorOverride(
            "font_color", _name is null || !_enabled ? ShellPalette.TextDim : _faulty ? ShellPalette.StateWarn : ShellPalette.TextTitle);

        _sublineLabel.Text = _sublineText ?? "";

        // A name with a chip keeps its own width, so the chip stands after it and not at the box's far edge; a bot's
        // name is short, and the box clips what is not.
        var chip = _name is null ? null : _chipText;
        if (chip != _chipShown)
        {
            _chipShown = chip;
            _chip?.QueueFree();
            _chip = null;
            if (chip is not null)
            {
                _chip = ShellTheme.LitChip(chip);
                _nameRow.AddChild(_chip);
            }

            _nameLabel.SizeFlagsHorizontal = chip is null ? SizeFlags.ExpandFill : SizeFlags.ShrinkBegin;
            _nameLabel.TextOverrunBehavior =
                chip is null ? TextServer.OverrunBehavior.TrimEllipsis : TextServer.OverrunBehavior.NoTrimming;
        }

        _empty.Closed = !_enabled;
        _empty.Visible = _name is null || _art is null;
        _empty.QueueRedraw();
        ShowImage(_name is null ? null : _art);
        QueueRedraw();
    }

    /// <summary>Swaps the image only when its path changes, so a refresh per snapshot rasterises nothing.</summary>
    private void ShowImage(string? path)
    {
        if (path == _imagePath)
        {
            return;
        }

        _image?.QueueFree();
        _image = null;
        _imagePath = path;

        if (path is not null)
        {
            _image = LineArtThumb.Create(path, _artArea, ShellPalette.Projection);
            _artHolder.AddChild(_image);
        }
    }

    /// <summary>
    /// The empty state's dashed square and plus, the size of the image it stands in for; a closed
    /// box crosses the square instead, a plate that will not open.
    /// </summary>
    private sealed partial class EmptyMark : Control
    {
        public EmptyMark()
        {
            CustomMinimumSize = new Vector2(ImageSize, ImageSize);
            MouseFilter = MouseFilterEnum.Ignore;
        }

        public bool Closed { get; set; }

        public Color Colour { get; init; } = ShellPalette.TextDim;

        public override void _Draw()
        {
            const float inset = ShellPalette.SpaceMd;
            const float far = ImageSize - ShellPalette.SpaceMd;
            const float mid = ImageSize / 2f;
            const float arm = ShellPalette.SpaceMd;

            ShellTheme.DrawDashedPolyline(
                this,
                new[]
                {
                    new Vector2(inset, inset), new Vector2(far, inset), new Vector2(far, far),
                    new Vector2(inset, far), new Vector2(inset, inset),
                },
                Colour,
                1f);

            if (Closed)
            {
                DrawLine(new Vector2(inset, inset), new Vector2(far, far), Colour, 1f, true);
                DrawLine(new Vector2(far, inset), new Vector2(inset, far), Colour, 1f, true);
                return;
            }

            DrawLine(new Vector2(mid - arm, mid), new Vector2(mid + arm, mid), Colour, 1f, true);
            DrawLine(new Vector2(mid, mid - arm), new Vector2(mid, mid + arm), Colour, 1f, true);
        }
    }
}
