using Dimenship.Core.Simulation;
using Dimenship.Shell;
using Godot;

namespace Dimenship.Ui;

/// <summary>
/// States plainly what a not-yet-built surface will become. Every registered focus view is real
/// now, so the one place this still renders is <see cref="Zone.Show"/>'s fault surface, for a
/// panel identifier a saved layout names that nothing in <see cref="PanelRegistry"/> builds.
/// </summary>
public sealed partial class PlaceholderPanel : PanelBase
{
    private readonly string _body;

    public PlaceholderPanel(PanelId id, string title, string body)
    {
        Id = id;
        Title = title;
        _body = body;
    }

    public override PanelId Id { get; }

    public override string Title { get; }

    public override void _Ready()
    {
        var centre = new CenterContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        AddChild(centre);

        var column = new VBoxContainer();
        centre.AddChild(column);

        var heading = ShellTheme.Text(Title.ToUpperInvariant(), ShellTheme.Heading);
        heading.HorizontalAlignment = HorizontalAlignment.Center;
        heading.AddThemeColorOverride("font_color", ShellPalette.StateFault);
        column.AddChild(heading);

        // No CustomMinimumSize here: a Label with autowrap enabled reports a minimal horizontal
        // minimum size on its own, so it wraps within whatever width the host zone actually has
        // instead of forcing that zone (and its siblings across a split) wide enough to fit one
        // unwrapped line.
        var body = ShellTheme.Wrapped(_body, ShellTheme.Prose);
        body.HorizontalAlignment = HorizontalAlignment.Center;
        body.AddThemeColorOverride("font_color", ShellPalette.TextFaint);
        column.AddChild(body);
    }

    public override void OnSnapshot(WorldSnapshot snapshot)
    {
        // Nothing to show yet. Overriding with an empty body is the honest implementation.
    }
}
