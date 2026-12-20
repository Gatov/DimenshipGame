using Dimenship.Core.Programs;
using Dimenship.Core.Simulation;
using Dimenship.ShellModel.Programs;
using Godot;

namespace Dimenship.Ui;

/// <summary>
/// The blocks a kind of facility has, questions first, each a drag source (facility programs spec, Decision 9). All
/// in one list: there are a dozen at most, and a block behind a tab is one the player has to know about to find.
/// </summary>
public sealed partial class FacilityPalette : VBoxContainer
{
    private Label _title = null!;
    private VBoxContainer _rows = null!;

    public override void _Ready()
    {
        AddThemeConstantOverride("separation", ShellPalette.SpaceMd);
        CustomMinimumSize = new Vector2(240, 0);
        _title = ShellTheme.Text(string.Empty, ShellTheme.Caption);
        AddChild(_title);
        AddChild(ShellTheme.Text("Drag a block into a rule.", ShellTheme.Note));

        var scroll = new ScrollContainer
        {
            SizeFlagsVertical = SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
        };
        AddChild(scroll);
        _rows = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _rows.AddThemeConstantOverride("separation", ShellPalette.SpaceXs);
        scroll.AddChild(_rows);
    }

    public void Refresh(FacilityType type, WorldSnapshot snapshot)
    {
        _title.Text = $"BLOCKS FOR {RuleText.Kind(type).ToUpperInvariant()}";
        ShellTheme.Clear(_rows);

        foreach (var block in ProgramBlocks.For(type, snapshot, ShellContent.Catalog))
        {
            _rows.AddChild(new PaletteEntry(
                block.Step is Branch ? BlockKind.Condition : BlockKind.Action,
                block.Keyword,
                block.Kind is { } kind ? $"{RuleText.Word(kind)} RULE" : string.Empty,
                block.Words,
                () => new BlockDragData { Block = block }));
        }
    }
}
