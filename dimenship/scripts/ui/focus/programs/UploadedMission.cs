using Dimenship.ShellModel.Missions;
using Dimenship.ShellModel.Programs;
using Godot;

namespace Dimenship.Ui;

/// <summary>
/// What the Programs view shows for the Evidence Bot, where a facility's editor stands: its name and that its mission
/// is uploaded (demo wins Mara over spec, Decision 1). It has no button and takes no key, because there is nothing to
/// write: the mission is pre-coded, and an editor that changed nothing would promise a control the game does not have.
/// </summary>
public sealed partial class UploadedMission : CenterContainer
{
    public override void _Ready()
    {
        SizeFlagsHorizontal = SizeFlags.ExpandFill;
        SizeFlagsVertical = SizeFlags.ExpandFill;

        var column = new VBoxContainer();
        column.AddThemeConstantOverride("separation", ShellPalette.SpaceSm);
        AddChild(column);

        var name = ShellTheme.Text(Labels.Item(ProgramTargets.EvidenceBot), ShellTheme.Caption);
        name.HorizontalAlignment = HorizontalAlignment.Center;
        column.AddChild(name);

        var uploaded = ShellTheme.Text(EvidenceMission.Uploaded, ShellTheme.Heading);
        uploaded.HorizontalAlignment = HorizontalAlignment.Center;
        column.AddChild(uploaded);
    }
}
