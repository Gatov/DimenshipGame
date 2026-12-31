using Godot;

namespace Dimenship.Ui;

/// <summary>A list on a block, which says under the pointer what is picked in it. Its own class only because the engine asks a control's class for a tooltip that wraps (<see cref="ShellTheme.Tip"/>).</summary>
public sealed partial class SlotList : OptionButton
{
    public override Control _MakeCustomTooltip(string forText) => ShellTheme.Tip(forText);
}
