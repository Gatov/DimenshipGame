using Godot;

namespace Dimenship.Ui;

/// <summary>
/// The box vocabulary's second primitive, assembled: a bordered, unfrosted sub-container with a
/// dim uppercase header and a body to fill. The Robotics side panel wants two, and a second copy of
/// the same six lines is how a vocabulary stops being one.
/// </summary>
public static class BoxSection
{
    public static PanelContainer Create(string header, out VBoxContainer body)
    {
        var box = new PanelContainer { SizeFlagsVertical = Control.SizeFlags.ExpandFill };
        box.AddThemeStyleboxOverride("panel", ShellTheme.Box());

        var column = new VBoxContainer();
        column.AddThemeConstantOverride("separation", ShellPalette.SpaceMd);
        box.AddChild(column);

        var title = ShellTheme.Text(header.ToUpperInvariant(), ShellTheme.Caption);
        column.AddChild(title);

        body = new VBoxContainer { SizeFlagsVertical = Control.SizeFlags.ExpandFill };
        body.AddThemeConstantOverride("separation", ShellPalette.SpaceSm);
        column.AddChild(body);

        return box;
    }
}
