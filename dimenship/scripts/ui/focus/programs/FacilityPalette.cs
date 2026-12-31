using Dimenship.Core.Content;
using Dimenship.Core.Programs;
using Dimenship.Core.Simulation;
using Dimenship.ShellModel.Programs;
using Godot;

namespace Dimenship.Ui;

/// <summary>
/// The column beside a program's rules, which shows one of two things. BLOCKS is what a kind of facility has, questions first, each a drag source (facility
/// programs spec, Decision 9), all in one list: there are a dozen at most, and a block behind a tab is one the player has to know about to find. WORDS is
/// what every word of the language means (<see cref="WordList"/>; program words spec), beside the blocks and not among them, because a dozen
/// sentences between them would put the block wanted off the screen.
/// </summary>
public sealed partial class FacilityPalette : VBoxContainer
{
    private const int BlocksWidth = 240;

    /// <summary>Room for the longest line of an example, <c>job = Basic Metals, min(need, 10 full runs)</c>: what was left over of one reads as a step of its own.</summary>
    private const int WordsWidth = 340;

    private readonly ProgramScreen _screen;

    private Label _title = null!;
    private Label _hint = null!;
    private Button _showBlocks = null!;
    private Button _showWords = null!;
    private ScrollContainer _blocks = null!;
    private VBoxContainer _rows = null!;
    private WordList _words = null!;

    private string _for = string.Empty;

    public FacilityPalette(ProgramScreen screen)
    {
        _screen = screen;
    }

    public override void _Ready()
    {
        AddThemeConstantOverride("separation", ShellPalette.SpaceMd);
        var choice = new HBoxContainer();
        choice.AddThemeConstantOverride("separation", ShellPalette.SpaceXs);
        _showBlocks = Choice("BLOCKS", words: false);
        choice.AddChild(_showBlocks);
        _showWords = Choice("WORDS", words: true);
        choice.AddChild(_showWords);
        AddChild(choice);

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
        Show(_screen.ShowsWords);
    }

    public void Refresh(ProgramFor type, WorldSnapshot snapshot, ContentCatalog catalog)
    {
        _for = RuleText.Kind(type).ToUpperInvariant();
        ShellTheme.Clear(_rows);

        foreach (var block in ProgramBlocks.For(type, snapshot, catalog))
        {
            _rows.AddChild(new PaletteEntry(
                block.Step is Branch ? BlockKind.Condition : BlockKind.Action,
                block.Keyword,
                block.Words,
                block.New,
                ProgramWords.Means(block.Step, type),
                () => new BlockDragData { Block = block }));
        }

        _words.Refresh(ProgramWords.For(type, snapshot, catalog));
        Show(_screen.ShowsWords);
    }

    private void Show(bool words)
    {
        _screen.ShowsWords = words;
        CustomMinimumSize = new Vector2(words ? WordsWidth : BlocksWidth, 0);
        _blocks.Visible = !words;
        _words.Visible = words;
        _title.Text = $"{(words ? "WORDS" : "BLOCKS")} FOR {_for}";
        _hint.Text = words ? "What each word means, and a few lines that use it." : "Drag a block into a rule. Point at one to read what it does.";

        // A press on the one shown lifts it, and nothing else would press it again.
        _showBlocks.SetPressedNoSignal(!words);
        _showWords.SetPressedNoSignal(words);
    }

    private Button Choice(string text, bool words)
    {
        var button = Ladder.Button(text, () => Show(words));
        button.ToggleMode = true;
        return button;
    }
}
