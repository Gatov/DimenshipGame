using System;
using Dimenship.Shell;
using Dimenship.ShellModel.Demo;
using Godot;

namespace Dimenship.Ui;

/// <summary>
/// A plate: a beat that is read and not done, such as the intro, the lawyer and the evidence. It
/// covers the whole shell in <see cref="ShellPalette.BgBase"/> and shows the beat's line art, its
/// body lines centred beneath it, and CONTINUE.
/// <para>
/// Opaque on purpose, unlike the briefing's scrim. A plate is a story beat between operations, and
/// a vessel ticking away behind it would pull the eye off the one thing the plate is for. It also
/// takes every click, because a click that reached a graph the player cannot see would select
/// something there.
/// </para>
/// <para>
/// The plate plays in steps (<see cref="PlateSequence"/>): drawing <c>i</c> of
/// <see cref="Beat.Art"/> is traced as a laser, then sentence <c>i</c> of <see cref="Beat.Body"/>
/// flickers on, which is the intro's "line-art silhouettes drawn on in sequence, one sentence at a
/// time" (D1). The drawings and sentences are a <see cref="PlateFrame"/>, which the campaign intro
/// draws on glass too, so the intro's four drawings, each in its own quarter of the canvas, build up
/// into one strip in both places. When is the caller's: <see cref="Advance"/> is handed elapsed frame time
/// (<see cref="FrameClock"/>), so a pause of the simulation does not stop a story, and
/// <see cref="Finish"/> ends it at once.
/// </para>
/// <para>
/// It scales with the window (<see cref="Fit"/>): the frame, the column and the type are laid out
/// for 1280x720 and grow with the window up to twice that, and the drawing gives up height before
/// the sentences or CONTINUE leave the screen. At a fixed 720x405 frame and 20-pixel type, the
/// lawyer and the evidence filled a third of a 1080p screen and read as a caption in an empty room.
/// </para>
/// <para>
/// CONTINUE is invisible and lets clicks through until the plate is done, so it cannot be clicked
/// past a sentence nobody has read, but it keeps the keyboard focus throughout, so the key that
/// presses it is the one already under the presenter's finger. A press before the end finishes the
/// plate instead (D3: any click or key finishes the animation at once).
/// </para>
/// </summary>
public sealed partial class StoryPlate : ColorRect
{
    /// <summary>The text column's width: a reading measure, not a share of the window, so a wide
    /// screen does not stretch a sentence into one line the eye has to travel across.</summary>
    private const int ColumnWidth = 720;

    /// <summary>The art's frame, at 16:9, the shape the plate art is drawn at (1280x720 canvases).</summary>
    private const int ArtWidth = 720;

    /// <inheritdoc cref="ArtWidth"/>
    private const int ArtHeight = 405;

    /// <summary>The window the sizes above are laid out for.</summary>
    private static readonly Vector2 DesignWindow = new(1280, 720);

    /// <summary>The most the plate grows: past twice its design size, a wider screen is margin.</summary>
    private const float MaxScale = 2f;

    /// <summary>The least the drawing shrinks to make room for its sentences, as a share of its scaled height.</summary>
    private const float MinArtShare = 0.5f;

    private readonly PlateFrame _body;
    private readonly Button _continue;

    public StoryPlate()
    {
        Color = ShellPalette.BgBase;
        MouseFilter = MouseFilterEnum.Stop;
        SetAnchorsPreset(LayoutPreset.FullRect);

        var centre = new CenterContainer();
        centre.SetAnchorsPreset(LayoutPreset.FullRect);
        AddChild(centre);

        var column = new VBoxContainer();
        column.AddThemeConstantOverride("separation", ShellPalette.Space2Xl);
        centre.AddChild(column);

        _body = new PlateFrame(new Vector2(ArtWidth, ArtHeight), ColumnWidth);
        column.AddChild(_body);

        // A command's size: the plate's one control, which at a toolbar button's size was easy to
        // miss under a full-width drawing.
        _continue = new Button { Text = "CONTINUE", SizeFlagsHorizontal = SizeFlags.ShrinkCenter };
        ShellTheme.ApplyCommand(_continue);
        _continue.Pressed += OnContinue;
        column.AddChild(_continue);

        Resized += Fit;
    }

    /// <summary>CONTINUE was pressed once the plate was done.</summary>
    public event Action? Continued;

    /// <summary>Whether every drawing is whole and every sentence on, which is when CONTINUE shows.</summary>
    public bool Done { get; private set; }

    /// <summary>
    /// Lays the plate out for <paramref name="beat"/>, at the start of its sequence. The art and the
    /// line counts differ from plate to plate, so both are rebuilt here, once per beat.
    /// </summary>
    public void Bind(Beat beat)
    {
        // The lead's plate says SUBMIT TO MARA (demo design, Decision 5): one button and no choice,
        // because the press confirms what the mission made certain. Every other plate says CONTINUE.
        _continue.Text = beat.CloseText ?? "CONTINUE";
        _body.Bind(beat.Art, beat.Body);
        Fit();
        Apply(PlateSequence.At(PlatePace.Default, _body.Arts, _body.Lines, 0));
    }

    /// <summary>
    /// Sizes the frame, the column and the type to the window: scaled by the lesser of its width and
    /// height over <see cref="DesignWindow"/>, never below 1 nor above <see cref="MaxScale"/>, then
    /// the drawing shortened (keeping 16:9, down to <see cref="MinArtShare"/> of its scaled height) if
    /// the sentences and CONTINUE would not otherwise fit, because the words are the beat and the
    /// drawing illustrates them. Run on each resize and each bind, since the sentences differ per beat.
    /// </summary>
    private void Fit()
    {
        if (Size.X <= 0 || Size.Y <= 0)
        {
            return;
        }

        var scale = Mathf.Clamp(Mathf.Min(Size.X / DesignWindow.X, Size.Y / DesignWindow.Y), 1f, MaxScale);
        var column = ColumnWidth * scale;
        var fontSize = Mathf.RoundToInt(ShellPalette.FontPlate * scale);

        var text = _body.TextHeight(column, fontSize);
        var chrome = _continue.GetCombinedMinimumSize().Y + (4 * ShellPalette.Space2Xl);
        var height = Mathf.Clamp(Size.Y - chrome - text, ArtHeight * scale * MinArtShare, ArtHeight * scale);

        _body.ColumnWidth = column;
        _body.FontSize = fontSize;
        _body.ArtSize = new Vector2(height * ArtWidth / ArtHeight, height);
    }

    /// <summary>
    /// The plate <paramref name="elapsedMs"/> of frame time (<see cref="FrameClock"/>) into its
    /// sequence. Once done it stays done, so a late frame cannot rewind a plate that a click has
    /// already finished.
    /// </summary>
    public void Advance(long elapsedMs)
    {
        if (Done)
        {
            return;
        }

        Apply(PlateSequence.At(PlatePace.Default, _body.Arts, _body.Lines, elapsedMs));
    }

    /// <summary>
    /// Every drawing whole and every sentence on, at once: the sequence's own moment past its end,
    /// so finishing a plate and letting it play out cannot disagree on what done looks like.
    /// </summary>
    public void Finish() =>
        Apply(PlateSequence.At(PlatePace.Default, _body.Arts, _body.Lines, long.MaxValue));

    /// <inheritdoc cref="BriefingPanel.FocusDefault"/>
    public void FocusDefault() => _continue.CallDeferred(Control.MethodName.GrabFocus);

    /// <summary>Draws one moment of the body, and shows CONTINUE once it is done.</summary>
    private void Apply(PlateMoment moment)
    {
        _body.Show(moment);

        Done = moment.Done;
        _continue.Modulate = Done ? Colors.White : Colors.Transparent;
        _continue.MouseFilter = Done ? MouseFilterEnum.Stop : MouseFilterEnum.Ignore;
    }

    private void OnContinue()
    {
        if (Done)
        {
            Continued?.Invoke();
        }
        else
        {
            Finish();
        }
    }
}
