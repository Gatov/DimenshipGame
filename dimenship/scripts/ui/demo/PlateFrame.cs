using System.Collections.Generic;
using System.Linq;
using Dimenship.Shell;
using Godot;

namespace Dimenship.Ui;

/// <summary>
/// The body of a story plate: its drawings stacked in one frame, each a <see cref="LaserArt"/>, and
/// its sentences centred beneath them, or beside them and left-aligned (<see cref="Beside"/>), drawn
/// at one <see cref="PlateMoment"/>. The demo's
/// <see cref="StoryPlate"/> shows one on an opaque page between beats, and the campaign intro shows
/// one on glass over the paused vessel; both draw it from here, so a story told in both places is
/// drawn the same way in both.
/// <para>
/// It draws and keeps no clock. Its owner works out the moment (<see cref="PlateSequence"/>, or
/// <see cref="GlassPlateMotion"/> when the plate rides rising glass) and hands it to
/// <see cref="Show"/>, which is what lets a press finish the whole thing at once.
/// </para>
/// <para>
/// Every drawing shares the frame rather than each having its own: the story art is drawn as
/// panels of one canvas (the intro's four, each in its own quarter), so stacked they build up into
/// one picture instead of replacing each other. A drawing that cannot be shown is left out, and only
/// when none can does the frame say why, naming the first problem so whoever is in front of it knows
/// which file to look at.
/// </para>
/// </summary>
public sealed partial class PlateFrame : BoxContainer
{
    private readonly Control _frame;
    private readonly Label _unavailable;
    private readonly VBoxContainer _lines;

    private readonly List<LaserArt> _arts = new();
    private readonly List<Label> _sentences = new();

    /// <summary>Whether the sentences stand beside the drawings rather than beneath them.</summary>
    private readonly bool _beside;

    /// <summary>The sentences' type size: <see cref="ShellPalette.FontPlate"/> unless the owner scales it.</summary>
    private int _fontSize = ShellPalette.FontPlate;

    /// <param name="art">The frame's size: the plate art is drawn at 16:9, so keep that shape.</param>
    /// <param name="columnWidth">
    /// The sentences' width: a reading measure, not a share of the window, so a wide screen does not
    /// stretch a sentence into one line the eye has to travel across.
    /// </param>
    /// <param name="beside">
    /// The sentences beside the drawings, left-aligned and centred on the frame's height, rather than
    /// centred beneath it. The campaign intro's glass is 16:9, and stacked its four drawings over four
    /// sentences made a portrait pane; the demo's opaque plate fills the window and keeps the stack.
    /// </param>
    public PlateFrame(Vector2 art, float columnWidth, bool beside = false)
    {
        _beside = beside;
        Vertical = !beside;
        Alignment = AlignmentMode.Center;
        AddThemeConstantOverride("separation", ShellPalette.Space2Xl);
        MouseFilter = MouseFilterEnum.Ignore;

        _frame = new Control
        {
            CustomMinimumSize = art,
            SizeFlagsHorizontal = SizeFlags.ShrinkCenter,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        AddChild(_frame);

        _unavailable = ShellTheme.Text("", ShellTheme.Note);
        _unavailable.SetAnchorsPreset(LayoutPreset.FullRect);
        _unavailable.HorizontalAlignment = HorizontalAlignment.Center;
        _unavailable.VerticalAlignment = VerticalAlignment.Center;
        _unavailable.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _unavailable.Visible = false;
        _frame.AddChild(_unavailable);

        _lines = new VBoxContainer
        {
            CustomMinimumSize = new Vector2(columnWidth, 0),
            SizeFlagsHorizontal = SizeFlags.ShrinkCenter,
            SizeFlagsVertical = SizeFlags.ShrinkCenter,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        _lines.AddThemeConstantOverride("separation", ShellPalette.SpaceMd);
        AddChild(_lines);
    }

    /// <summary>
    /// The drawings' frame. Settable, because the campaign intro fits the frame to the window it
    /// is opened in, where the demo's opaque plate always has the room it asks for.
    /// </summary>
    public Vector2 ArtSize
    {
        get => _frame.CustomMinimumSize;
        set => _frame.CustomMinimumSize = value;
    }

    /// <summary>The sentences' width; settable for <see cref="ArtSize"/>'s reason.</summary>
    public float ColumnWidth
    {
        get => _lines.CustomMinimumSize.X;
        set => _lines.CustomMinimumSize = new Vector2(value, 0);
    }

    /// <summary>
    /// The sentences' type size. Settable, because the demo's opaque plate scales with the window
    /// (<see cref="StoryPlate"/>), where a plate at <see cref="ShellPalette.FontPlate"/> on a 1080p
    /// screen read as a caption in an empty room. Left at the plate size, no override is set, so the
    /// theme's <see cref="ShellTheme.Plate"/> style is what draws it.
    /// </summary>
    public int FontSize
    {
        get => _fontSize;
        set
        {
            _fontSize = value;
            foreach (var sentence in _sentences)
            {
                ApplyFontSize(sentence);
            }
        }
    }

    /// <summary>
    /// How tall the sentences stand at <paramref name="width"/> and <paramref name="fontSize"/>,
    /// separations included, worked out from the font rather than read off the labels, because an
    /// owner fitting the plate to a new window needs the answer before the layout that would give it.
    /// </summary>
    public float TextHeight(float width, int fontSize)
    {
        if (_sentences.Count == 0)
        {
            return 0;
        }

        var font = _sentences[0].GetThemeFont("font", ShellTheme.Plate);
        var lines = _sentences.Sum(sentence =>
            font.GetMultilineStringSize(sentence.Text, HorizontalAlignment.Left, width, fontSize).Y);
        return lines + ((_sentences.Count - 1) * ShellPalette.SpaceMd);
    }

    /// <summary>Whether the sentences stand beside the drawings (see the constructor).</summary>
    public bool Beside => _beside;

    /// <summary>How many drawings are bound, shown or not: the sequence's step count reads it.</summary>
    public int Arts => _arts.Count;

    /// <summary>How many sentences are bound.</summary>
    public int Lines => _sentences.Count;

    /// <summary>
    /// Lays the frame out for <paramref name="art"/> (paths relative to <c>res://assets/</c>, through
    /// <see cref="DemoArtLibrary"/>) and <paramref name="body"/>, at the start of its sequence. Both
    /// differ from plate to plate, so both are rebuilt here, once per plate.
    /// </summary>
    public void Bind(IReadOnlyList<string> art, IReadOnlyList<string> body)
    {
        foreach (var old in _arts)
        {
            _frame.RemoveChild(old);
            old.QueueFree();
        }

        _arts.Clear();

        foreach (var path in art)
        {
            var drawing = new LaserArt();
            drawing.SetAnchorsPreset(LayoutPreset.FullRect);
            drawing.Bind(DemoArtLibrary.Load(path));
            drawing.ProblemFound += ShowProblems;
            _frame.AddChild(drawing);
            _arts.Add(drawing);
        }

        foreach (var sentence in _sentences)
        {
            _lines.RemoveChild(sentence);
            sentence.QueueFree();
        }

        _sentences.Clear();

        foreach (var line in body)
        {
            var label = ShellTheme.Text(line, ShellTheme.Plate);
            label.HorizontalAlignment = _beside ? HorizontalAlignment.Left : HorizontalAlignment.Center;
            label.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            ApplyFontSize(label);
            _lines.AddChild(label);
            _sentences.Add(label);
        }

        _frame.Visible = _arts.Count > 0;
        ShowProblems();
        Show(new PlateMoment(0, 0, 0, false));
    }

    /// <summary>
    /// Draws one moment: steps before <see cref="PlateMoment.Step"/> whole, the step under way as
    /// far as it has got, and later steps not yet begun. A sentence not yet on is transparent
    /// rather than hidden, so it keeps its place and the lines above it do not move as it arrives.
    /// A drawing with a shift layer lets it go in its step's hold (<see cref="PlateShift"/>), so a
    /// plate finished at a press ends with the layer gone, as one played through does.
    /// </summary>
    public void Show(PlateMoment moment)
    {
        for (var i = 0; i < _arts.Count; i++)
        {
            _arts[i].Trace(i < moment.Step ? 1000 : i == moment.Step ? moment.TracePermille : 0);
            _arts[i].Shift(PlateShift.Permille(moment, i));
        }

        for (var i = 0; i < _sentences.Count; i++)
        {
            var on = i < moment.Step
                || (i == moment.Step && GlassMotion.FlickerOn(moment.FlickerPermille, 0, 1));
            _sentences[i].Modulate = on ? Colors.White : Colors.Transparent;
        }
    }

    private void ApplyFontSize(Label sentence)
    {
        if (_fontSize == ShellPalette.FontPlate)
        {
            sentence.RemoveThemeFontSizeOverride("font_size");
        }
        else
        {
            sentence.AddThemeFontSizeOverride("font_size", _fontSize);
        }
    }

    /// <summary>
    /// Leaves out each drawing that cannot be shown, and when none can, says why in the frame. A
    /// plate missing one of four drawings still tells its story; a plate missing all of them would
    /// be an empty box, and the line names the first problem.
    /// </summary>
    private void ShowProblems()
    {
        foreach (var drawing in _arts)
        {
            drawing.Visible = drawing.Problem is null;
        }

        var first = _arts.Select(drawing => drawing.Problem).FirstOrDefault(problem => problem is not null);
        var none = _arts.Count > 0 && _arts.All(drawing => drawing.Problem is not null);

        _unavailable.Visible = none;
        _unavailable.Text = none ? $"ART UNAVAILABLE — {first}" : "";
    }
}
