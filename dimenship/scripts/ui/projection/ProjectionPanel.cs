using System;
using System.Collections.Generic;
using Dimenship.Shell;
using Godot;

namespace Dimenship.Ui;

/// <summary>
/// A rare, important message: a blank glass plate that lifts out of an origin on screen, rises
/// from flat to upright, and then has its content projected onto it
/// (<c>docs/superpowers/specs/2026-12-12-projection-panel-and-campaign-intro-design.md</c>).
/// <para>
/// Modal, on <see cref="SettingsOverlay"/>'s pattern and for its reasons: a <see cref="Control"/>
/// over the running scene rather than a <see cref="Window"/>, stopping the mouse so a click that
/// misses the panel never selects a card behind it, and handling Escape in <c>_Input</c> so it
/// never also means "release focus". The host suspends the accelerators while it is up; the panel
/// says when to give them back through <see cref="Released"/>, which fires as the fold begins,
/// not when it ends, so a player who dismissed it is not held for a third of a second.
/// </para>
/// <para>
/// The motion is <see cref="ProjectionTimeline"/>'s and the shape <see cref="ProjectionGeometry"/>'s,
/// both tested without an engine. This class only asks for a frame and draws it, so a skip is not a
/// code path: any press during the opening jumps to the last frame, and does not dismiss, because a
/// player clicking to hurry a panel along must not close it unread.
/// </para>
/// <para>
/// The content is an ordinary <see cref="Control"/> built by the caller, placed on the upright
/// rectangle from the first frame and revealed by a clip that grows from the bottom edge, as if the
/// emitter's light climbs the glass. Text fades in last, through the list the caller gives, and the
/// content takes no input until it is fully in, so nothing can be pressed half-seen.
/// </para>
/// </summary>
public sealed partial class ProjectionPanel : Control
{
    private readonly Control _content;
    private readonly IReadOnlyList<CanvasItem> _text;
    private readonly Vector2 _size;
    private readonly Rect2 _origin;
    private readonly ProjectionVariant _variant;

    private ColorRect _scrim = null!;
    private ProjectionPlate _plate = null!;
    private Control _clip = null!;
    private Control _blocker = null!;
    private Rect2 _rect;
    private double _elapsedMs;
    private bool _folding;
    private bool _settled;

    private ProjectionPanel(
        Control content, IReadOnlyList<CanvasItem> text, Vector2 size, Rect2 origin, ProjectionVariant variant)
    {
        _content = content;
        _text = text;
        _size = size;
        _origin = origin;
        _variant = variant;
    }

    /// <summary>Fires once, when the fold begins: the host gives the keyboard back here.</summary>
    public event Action? Released;

    /// <summary>Fires once, when the content is fully in and its buttons are live.</summary>
    public event Action? Settled;

    /// <summary>Fires once, when the fold has finished and the panel is about to free itself.</summary>
    public event Action? Closed;

    /// <summary>
    /// Opens a panel of <paramref name="size"/>, centred over <paramref name="host"/>, which must be
    /// the scene's root Control. <paramref name="origin"/> is where it rises from and folds back
    /// into, in the host's coordinates.
    /// </summary>
    public static ProjectionPanel Open(
        Node host,
        Control content,
        IReadOnlyList<CanvasItem> text,
        Vector2 size,
        Rect2 origin,
        ProjectionVariant variant)
    {
        var panel = new ProjectionPanel(content, text, size, origin, variant) { Name = "ProjectionPanel" };
        host.AddChild(panel);
        return panel;
    }

    public override void _Ready()
    {
        // Anchors and offsets both: anchors alone keep the offsets the node was created with, which
        // are zero, and leave a full-rect panel with no size, so a scrim inside it covers nothing.
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Stop;

        var view = GetViewportRect().Size;
        var size = new Vector2(Mathf.Min(_size.X, view.X * 0.8f), Mathf.Min(_size.Y, view.Y * 0.8f));
        _rect = new Rect2((view - size) / 2, size);

        _scrim = new ColorRect { Color = ShellPalette.BgScrimDeep, MouseFilter = MouseFilterEnum.Ignore };
        _scrim.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(_scrim);

        _plate = new ProjectionPlate();
        AddChild(_plate);

        _clip = new Control { ClipContents = true, MouseFilter = MouseFilterEnum.Ignore, Visible = false };
        AddChild(_clip);
        _clip.AddChild(_content);
        _content.Size = _rect.Size;

        // Over the content until the text is in. Disabling the buttons instead would grey them out
        // as they fade in, and the panel would arrive looking broken for a quarter of a second.
        _blocker = new Control { MouseFilter = MouseFilterEnum.Stop, Position = _rect.Position, Size = _rect.Size };
        AddChild(_blocker);

        Apply(Frame());
    }

    public override void _Process(double delta)
    {
        _elapsedMs += delta * 1000;
        var frame = Frame();
        Apply(frame);

        if (!_folding && frame.ButtonsLive && !_settled)
        {
            _settled = true;
            Settled?.Invoke();
        }

        if (_folding && frame.Done)
        {
            Closed?.Invoke();
            QueueFree();
        }
    }

    public override void _Input(InputEvent @event)
    {
        if (_folding)
        {
            return;
        }

        var press = @event is InputEventMouseButton { Pressed: true } or InputEventKey { Pressed: true, Echo: false };
        if (!press)
        {
            return;
        }

        if (!_settled)
        {
            // Skip to the settled frame. Handled, so the press does nothing else: a click aimed at
            // hurrying the panel must not land on a button that appears under it.
            _elapsedMs = ProjectionTimeline.Duration(_variant);
            GetViewport().SetInputAsHandled();
            return;
        }

        if (@event is InputEventKey { Keycode: Key.Escape })
        {
            GetViewport().SetInputAsHandled();
            Dismiss();
        }
    }

    /// <summary>Begins the fold. The shell is released at once; the panel frees itself when it ends.</summary>
    public void Dismiss()
    {
        if (_folding)
        {
            return;
        }

        _folding = true;
        _elapsedMs = 0;
        MouseFilter = MouseFilterEnum.Ignore;
        _blocker.MouseFilter = MouseFilterEnum.Ignore;
        Released?.Invoke();
    }

    private ProjectionFrame Frame()
    {
        var ms = (int)_elapsedMs;
        return _folding ? ProjectionTimeline.Folding(_variant, ms) : ProjectionTimeline.Opening(_variant, ms);
    }

    private void Apply(ProjectionFrame frame)
    {
        _scrim.Modulate = new Color(1, 1, 1, frame.ScrimPermille / 1000f);
        _plate.Show(ProjectionGeometry.At(Tuple(_origin), Tuple(_rect), frame), frame);

        var swept = _rect.Size.Y * frame.SweepPermille / 1000f;
        _clip.Visible = frame.TiltPermille == ProjectionGeometry.Upright && swept > 0;
        _clip.Position = new Vector2(_rect.Position.X, _rect.End.Y - swept);
        _clip.Size = new Vector2(_rect.Size.X, swept);
        _content.Position = new Vector2(0, swept - _rect.Size.Y);

        // Every frame, not once: wrapped text measures itself against the width it had, and on
        // the first layout that is none, so the content grows tall before it settles. A Control
        // never shrinks back of its own accord, and the footer would stay pushed off the plate.
        _content.Size = _rect.Size;
        _content.Modulate = new Color(1, 1, 1, frame.PlatePermille / 1000f);

        var text = new Color(1, 1, 1, frame.TextPermille / 1000f);
        foreach (var item in _text)
        {
            item.Modulate = text;
        }

        _blocker.Visible = !frame.ButtonsLive && !_folding;
    }

    private static (float X, float Y, float W, float H) Tuple(Rect2 rect) =>
        (rect.Position.X, rect.Position.Y, rect.Size.X, rect.Size.Y);
}
