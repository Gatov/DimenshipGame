using System.Collections.Generic;
using Dimenship.ShellModel.Demo;
using Godot;

namespace Dimenship.Ui;

/// <summary>
/// What an acknowledged directive still asks, kept in the top-right corner of the centre view while
/// the player does it: a compact glass box with the beat's title and its checklist.
/// <para>
/// It takes no input, and neither does anything in it. Tracking is the stage in which the player
/// works the vessel, and a box that caught clicks would be a patch of shell that stopped
/// answering for the length of every beat. The keyboard is not suspended while it is up either,
/// for the same reason.
/// </para>
/// </summary>
public sealed partial class ObjectiveTracker : PanelContainer
{
    /// <summary>Wide enough for the longest shipped objective on two lines at most.</summary>
    private const int Width = 280;

    private readonly Label _title;
    private readonly ObjectiveChecklist _checklist;

    public ObjectiveTracker()
    {
        MouseFilter = MouseFilterEnum.Ignore;

        if (ShellBackdrop.CreateFrostMaterial() is { } frost)
        {
            AddChild(new FrostPane(this) { Name = "FrostPane", Material = frost });
        }

        AddThemeStyleboxOverride("panel", ShellTheme.Briefing(compact: true));
        CustomMinimumSize = new Vector2(Width, 0);

        // Placed by the overlay, against the top-right corner of the centre view (see
        // DemoOverlay.PlaceTracker), never against the window's: the window's corner is the
        // inspector's header, which is exactly what a player reads while tracking a beat.

        var column = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        column.AddThemeConstantOverride("separation", ShellPalette.SpaceSm);
        AddChild(column);

        _title = ShellTheme.Text("", ShellTheme.Strong);
        _title.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        column.AddChild(_title);

        _checklist = new ObjectiveChecklist();
        column.AddChild(_checklist);
    }

    /// <summary>Lays the tracker out for <paramref name="beat"/>. Called when the beat changes only.</summary>
    public void Bind(Beat beat)
    {
        _title.Text = beat.Title;
        _checklist.Bind(beat);
    }

    /// <summary>Marks the checklist from the director's latch. The one thing that moves while tracking.</summary>
    public void Refresh(IReadOnlyList<bool> ticks) => _checklist.Refresh(ticks);
}
