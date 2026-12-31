using System.Collections.Generic;
using Dimenship.Core.Programs;
using Dimenship.Core.Simulation;
using Dimenship.ShellModel.Programs;
using Godot;

namespace Dimenship.Ui;

/// <summary>
/// The column beside a program's rules, which shows one of two things. BLOCKS is what a kind of facility has, questions first, each a drag source (facility
/// programs spec, Decision 9), all in one list: they are few, and a block behind a tab is one the player has to know about to find. WORDS is
/// what every word of the language means (<see cref="WordList"/>; program words spec), beside the blocks and not among them, because sentences
/// between them would put the block wanted off the screen.
/// </summary>
public sealed partial class FacilityPalette : VBoxContainer
{
    private const int BlocksWidth = 240;

    /// <summary>Room for the longest line of an example, <c>job = Basic Metals, min(need, 10 full runs)</c>: what was left over of one reads as a step of its own.</summary>
    private const int WordsWidth = 340;

    private readonly ProgramScreen _screen;

    private Label _title = null!;
    private Label _hint = null!;
    private ChoiceButtons _choice = null!;
    private ScrollContainer _blocks = null!;
    private VBoxContainer _rows = null!;
    private WordList _words = null!;

    /// <summary>The words not drawn yet, or null. Drawn once they are looked at, since most of what this column holds would otherwise be made for nobody.</summary>
    private IReadOnlyList<ProgramWordGroup>? _undrawn;

    public FacilityPalette(ProgramScreen screen)
    {
        _screen = screen;
    }

    public override void _Ready()
    {
        AddThemeConstantOverride("separation", ShellPalette.SpaceMd);
        _choice = new ChoiceButtons(caption: null, marks: true)
        {
            Chosen = i =>
            {
                _screen.ShowsWords = i == 1;
                Show();
            },
        };
        AddChild(_choice);

        _title = ShellTheme.Text(string.Empty, ShellTheme.Caption);
        AddChild(_title);
        _hint = ShellTheme.Wrapped(string.Empty, ShellTheme.Note);
        AddChild(_hint);

        _blocks = new ScrollContainer
        {
            SizeFlagsVertical = SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
        };
        AddChild(_blocks);
        _rows = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _rows.AddThemeConstantOverride("separation", ShellPalette.SpaceXs);
        _blocks.AddChild(_rows);

        _words = new WordList();
        AddChild(_words);
    }

    /// <summary>Draws the column for the kind of program on screen.</summary>
    public void Refresh(WorldSnapshot snapshot)
    {
        var type = _screen.Type!.Value;
        ShellTheme.Clear(_rows);

        foreach (var block in ProgramBlocks.For(type, snapshot, _screen.Catalog))
        {
            _rows.AddChild(new PaletteEntry(
                block.Step is Branch ? BlockKind.Condition : BlockKind.Action,
                block.Keyword,
                block.Words,
                block.New,
                ProgramWords.Means(block.Step, type),
                () => new BlockDragData { Block = block }));
        }

        _undrawn = ProgramWords.For(type, snapshot, _screen.Catalog);
        Show();
    }

    private void Show()
    {
        var words = _screen.ShowsWords;
        if (words && _undrawn is { } groups)
        {
            _words.Refresh(groups);
            _undrawn = null;
        }

        CustomMinimumSize = new Vector2(words ? WordsWidth : BlocksWidth, 0);
        _blocks.Visible = !words;
        _words.Visible = words;
        _title.Text = $"{(words ? "WORDS" : "BLOCKS")} FOR {RuleText.Kind(_screen.Type!.Value).ToUpperInvariant()}";
        _hint.Text = words ? "What each word means, and a few lines that use it." : "Drag a block into a rule. Point at one to read what it does.";
        _choice.Refresh(new[] { ("BLOCKS", !words), ("WORDS", words) });
    }
}
