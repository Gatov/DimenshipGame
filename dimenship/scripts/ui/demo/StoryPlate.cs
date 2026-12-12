using System;
using System.Collections.Generic;
using System.Linq;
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
/// time" (D1). Every drawing is a <see cref="LaserArt"/> stacked in one frame, so the intro's four
/// drawings, each in its own quarter of the canvas, build up into one strip rather than replacing
/// each other. When is the caller's: <see cref="Advance"/> is handed elapsed frame time
/// (<see cref="FrameClock"/>), so a pause of the simulation does not stop a story, and
/// <see cref="Finish"/> ends it at once.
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
    private const int ColumnWidth = 560;

    /// <summary>The art's frame, at 16:9, the shape the plate art is drawn at (1280x720 canvases).</summary>
    private const int ArtWidth = 720;

    /// <inheritdoc cref="ArtWidth"/>
    private const int ArtHeight = 405;

    private readonly Control _frame;
    private readonly Label _unavailable;
    private readonly VBoxContainer _lines;
    private readonly Button _continue;

    private readonly List<LaserArt> _arts = new();
    private readonly List<Label> _sentences = new();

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

        _frame = new Control
        {
            CustomMinimumSize = new Vector2(ArtWidth, ArtHeight),
            SizeFlagsHorizontal = SizeFlags.ShrinkCenter,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        column.AddChild(_frame);

        _unavailable = ShellTheme.Text("", ShellTheme.Note);
        _unavailable.SetAnchorsPreset(LayoutPreset.FullRect);
        _unavailable.HorizontalAlignment = HorizontalAlignment.Center;
        _unavailable.VerticalAlignment = VerticalAlignment.Center;
        _unavailable.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _unavailable.Visible = false;
        _frame.AddChild(_unavailable);

        _lines = new VBoxContainer
        {
            CustomMinimumSize = new Vector2(ColumnWidth, 0),
            SizeFlagsHorizontal = SizeFlags.ShrinkCenter,
        };
        _lines.AddThemeConstantOverride("separation", ShellPalette.SpaceMd);
        column.AddChild(_lines);

        _continue = new Button { Text = "CONTINUE", SizeFlagsHorizontal = SizeFlags.ShrinkCenter };
        _continue.Pressed += OnContinue;
        column.AddChild(_continue);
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
        foreach (var art in _arts)
        {
            _frame.RemoveChild(art);
            art.QueueFree();
        }

        _arts.Clear();

        foreach (var path in beat.Art)
        {
            var art = new LaserArt();
            art.SetAnchorsPreset(LayoutPreset.FullRect);
            art.Bind(DemoArtLibrary.Load(path));
            art.ProblemFound += ShowProblems;
            _frame.AddChild(art);
            _arts.Add(art);
        }

        foreach (var sentence in _sentences)
        {
            _lines.RemoveChild(sentence);
            sentence.QueueFree();
        }

        _sentences.Clear();

        foreach (var line in beat.Body)
        {
            var label = ShellTheme.Text(line, ShellTheme.Prose);
            label.HorizontalAlignment = HorizontalAlignment.Center;
            label.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            _lines.AddChild(label);
            _sentences.Add(label);
        }

        _frame.Visible = _arts.Count > 0;
        ShowProblems();
        Apply(PlateSequence.At(PlatePace.Default, _arts.Count, _sentences.Count, 0));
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

        Apply(PlateSequence.At(PlatePace.Default, _arts.Count, _sentences.Count, elapsedMs));
    }

    /// <summary>
    /// Every drawing whole and every sentence on, at once: the sequence's own moment past its end,
    /// so finishing a plate and letting it play out cannot disagree on what done looks like.
    /// </summary>
    public void Finish() =>
        Apply(PlateSequence.At(PlatePace.Default, _arts.Count, _sentences.Count, long.MaxValue));

    /// <inheritdoc cref="BriefingPanel.FocusDefault"/>
    public void FocusDefault() => _continue.CallDeferred(Control.MethodName.GrabFocus);

    /// <summary>
    /// Draws one moment: steps before <see cref="PlateMoment.Step"/> whole, the step under way as
    /// far as it has got, and later steps not yet begun. A sentence not yet on is transparent
    /// rather than hidden, so it keeps its place and the lines above it do not move as it arrives.
    /// </summary>
    private void Apply(PlateMoment moment)
    {
        for (var i = 0; i < _arts.Count; i++)
        {
            _arts[i].Trace(i < moment.Step ? 1000 : i == moment.Step ? moment.TracePermille : 0);
        }

        for (var i = 0; i < _sentences.Count; i++)
        {
            var on = i < moment.Step
                || (i == moment.Step && GlassMotion.FlickerOn(moment.FlickerPermille, 0, 1));
            _sentences[i].Modulate = on ? Colors.White : Colors.Transparent;
        }

        Done = moment.Done;
        _continue.Modulate = Done ? Colors.White : Colors.Transparent;
        _continue.MouseFilter = Done ? MouseFilterEnum.Stop : MouseFilterEnum.Ignore;
    }

    /// <summary>
    /// Leaves out each drawing that cannot be shown, and when none can, says why in the frame. A
    /// plate missing one of four drawings still tells its story; a plate missing all of them would
    /// be an empty box in front of an audience, and the line names the first problem so the
    /// presenter knows which file to look at.
    /// </summary>
    private void ShowProblems()
    {
        foreach (var art in _arts)
        {
            art.Visible = art.Problem is null;
        }

        var first = _arts.Select(art => art.Problem).FirstOrDefault(problem => problem is not null);
        var none = _arts.Count > 0 && _arts.All(art => art.Problem is not null);

        _unavailable.Visible = none;
        _unavailable.Text = none ? $"ART UNAVAILABLE — {first}" : "";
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
