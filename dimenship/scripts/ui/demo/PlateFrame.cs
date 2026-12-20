using System.Collections.Generic;
using System.Linq;
using Dimenship.Shell;
using Dimenship.ShellModel;
using Dimenship.ShellModel.Story;
using Godot;

namespace Dimenship.Ui;

/// <summary>
/// The body of a story plate: its drawings stacked in one frame, each a <see cref="LaserArt"/>, and
/// its sentences centred beneath them, or beside them and left-aligned, drawn
/// at one <see cref="PlateMoment"/>. A chat (<see cref="BindChat"/>) is the same thing with who speaks and when over
/// each line, so it arrives, waits and finishes at a press by the one rule. The demo's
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
    private readonly List<Line> _sentences = new();

    /// <summary>Whether the sentences stand beside the drawings rather than beneath them.</summary>
    private readonly bool _beside;

    /// <summary>The sentences' type size: <see cref="ShellPalette.FontPlate"/> unless the owner scales it.</summary>
    private int _fontSize = ShellPalette.FontPlate;

    /// <summary>A message's name and time, as a share of its words' size: they label it, and the words are what is read.</summary>
    private const float HeadShare = 0.7f;

    /// <summary>Between two lines. Wider in a chat, so a name stands nearer its own words than the message before it.</summary>
    private int _gap = ShellPalette.SpaceMd;

    /// <summary>
    /// One line of the plate: its words, and the labels that head them, which for a message are who says it and when,
    /// and for a sentence are none.
    /// </summary>
    private sealed record Line(Control Root, Label Words, IReadOnlyList<Label> Head);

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

        var tall = (_sentences.Count - 1) * _gap;
        foreach (var sentence in _sentences)
        {
            tall += Mathf.CeilToInt(sentence.Words.GetThemeFont("font", ShellTheme.Plate)
                .GetMultilineStringSize(sentence.Words.Text, HorizontalAlignment.Left, width, fontSize).Y);
            if (sentence.Head.Count > 0)
            {
                tall += Mathf.CeilToInt(sentence.Head.Max(label => label.GetThemeFont("font").GetHeight(HeadSize(fontSize))))
                    + ShellPalette.SpaceXs;
            }
        }

        return tall;
    }

    /// <summary>How many drawings are bound, shown or not: the sequence's step count reads it.</summary>
    public int Arts => _arts.Count;

    /// <summary>How many sentences are bound.</summary>
    public int Lines => _sentences.Count;

    /// <summary>
    /// How long each message stays, or null on a plate, whose sentences share the pace's one hold. Kept with what is
    /// bound and not by the owner, because an owner that forgot to hand it on would play a chat at a plate's hold.
    /// </summary>
    public IReadOnlyList<int>? HoldsMs { get; private set; }

    /// <summary>
    /// Lays the frame out for <paramref name="art"/> (paths relative to <c>res://assets/</c>, through
    /// <see cref="DemoArtLibrary"/>) and <paramref name="body"/>, at the start of its sequence. Both
    /// differ from plate to plate, so both are rebuilt here, once per plate.
    /// </summary>
    public void Bind(IReadOnlyList<string> art, IReadOnlyList<string> body) =>
        Bind(art, body.Select(Sentence).ToList(), ShellPalette.SpaceMd, holdsMs: null);

    /// <summary>
    /// Lays the frame out for a chat, its one drawing and its messages: each message is who says it and, at the column's right edge, the time at home,
    /// over the words. The two speakers take a colour each, so a run of short messages reads as two people without
    /// finding the names.
    /// </summary>
    public void BindChat(StoryChat chat) =>
        Bind(new[] { StoryArt.PathOf(chat.Art) }, chat.Lines.Select(Message).ToList(), ShellPalette.SpaceLg, chat.HoldsMs);

    private void Bind(IReadOnlyList<string> art, IReadOnlyList<Line> lines, int gap, IReadOnlyList<int>? holdsMs)
    {
        HoldsMs = holdsMs;
        _gap = gap;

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
            _lines.RemoveChild(sentence.Root);
            sentence.Root.QueueFree();
        }

        _sentences.Clear();

        _lines.AddThemeConstantOverride("separation", _gap);
        foreach (var line in lines)
        {
            ApplyFontSize(line);
            _lines.AddChild(line.Root);
            _sentences.Add(line);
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
            _sentences[i].Root.Modulate = on ? Colors.White : Colors.Transparent;
        }
    }

    private Line Sentence(string words)
    {
        var label = Words(words);
        return new Line(label, label, System.Array.Empty<Label>());
    }

    private Line Message(ChatLine line)
    {
        var root = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        root.AddThemeConstantOverride("separation", ShellPalette.SpaceXs);

        var head = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        root.AddChild(head);

        var who = new Label { Text = line.Who, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        who.AddThemeColorOverride("font_color", line.Who == StoryChats.Me ? ShellPalette.Accent : ShellPalette.Projection);
        head.AddChild(who);

        var time = ShellTheme.Text($"HOME {line.HomeTime}", ShellTheme.Value);
        time.AddThemeColorOverride("font_color", ShellPalette.TextDim);
        head.AddChild(time);

        var words = Words(line.Words);
        root.AddChild(words);
        return new Line(root, words, new[] { who, time });
    }

    private Label Words(string text)
    {
        var label = ShellTheme.Text(text, ShellTheme.Plate);
        label.HorizontalAlignment = _beside ? HorizontalAlignment.Left : HorizontalAlignment.Center;
        label.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        return label;
    }

    private static int HeadSize(int fontSize) => Mathf.RoundToInt(fontSize * HeadShare);

    private void ApplyFontSize(Line line)
    {
        foreach (var label in line.Head)
        {
            label.AddThemeFontSizeOverride("font_size", HeadSize(_fontSize));
        }

        if (_fontSize == ShellPalette.FontPlate)
        {
            line.Words.RemoveThemeFontSizeOverride("font_size");
        }
        else
        {
            line.Words.AddThemeFontSizeOverride("font_size", _fontSize);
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
