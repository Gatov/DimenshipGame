using System.Collections.Generic;
using Dimenship.ShellModel.Programs;
using Godot;

namespace Dimenship.Ui;

/// <summary>
/// What each word a program of this kind may say means, with a few lines that use it (program words spec). Read and never dragged from: a word is not
/// always a block, as <c>min(need, n)</c> is a choice in a list on one, and a row that could sometimes be dragged would be tried on the ones that cannot.
/// </summary>
public sealed partial class WordList : ScrollContainer
{
    private VBoxContainer _rows = null!;

    public override void _Ready()
    {
        SizeFlagsVertical = SizeFlags.ExpandFill;
        HorizontalScrollMode = ScrollMode.Disabled;
        _rows = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _rows.AddThemeConstantOverride("separation", ShellPalette.SpaceMd);
        AddChild(_rows);
    }

    public void Refresh(IReadOnlyList<ProgramWordGroup> groups)
    {
        ShellTheme.Clear(_rows);
        foreach (var group in groups)
        {
            _rows.AddChild(ShellTheme.Text(group.Title, ShellTheme.Caption));
            foreach (var word in group.Words)
            {
                _rows.AddChild(Row(word));
            }
        }
    }

    private static Control Row(ProgramWord word)
    {
        var box = new PanelContainer();
        box.AddThemeStyleboxOverride("panel", ShellTheme.Block(ShellPalette.BgPanel, highlighted: false));
        var column = new VBoxContainer();
        column.AddThemeConstantOverride("separation", ShellPalette.SpaceXs);
        box.AddChild(column);

        // Wrapped, all three: a line that asked for its whole width would widen the column past the splitter.
        var name = ShellTheme.Wrapped(word.Word, ShellTheme.Value);
        name.AddThemeColorOverride("font_color", ShellPalette.Accent);
        column.AddChild(name);
        column.AddChild(ShellTheme.Wrapped(word.Means, ShellTheme.Prose));

        // In the face whose characters are all one width, or a step in is hardly seen.
        var example = ShellTheme.Wrapped(string.Join("\n", word.Example), ShellTheme.Value);
        example.AddThemeFontSizeOverride("font_size", ShellPalette.FontMicro);
        column.AddChild(example);
        return box;
    }
}
