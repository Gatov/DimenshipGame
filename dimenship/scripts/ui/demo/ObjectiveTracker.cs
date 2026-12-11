using System.Collections.Generic;
using Dimenship.ShellModel.Demo;
using Godot;

namespace Dimenship.Ui;

/// <summary>
/// What an acknowledged directive still asks, kept in the top-right corner while the player does
/// it: a compact glass box with the beat's title and its checklist.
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

    /// <summary>
    /// Clears the menu bar and the rail, which share the top of the shell with the corner this box
    /// sits in. The tracker is placed by the overlay, which does not know the shell's layout, so the
    /// clearance is a measure of that layout and has to move if the rail grows.
    /// </summary>
    private const int TopClearance = 72;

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

        // Anchored to the top-right corner and grown leftward and down, so the box keeps its
        // corner however many rows a beat gives it.
        AnchorLeft = 1f;
        AnchorRight = 1f;
        AnchorTop = 0f;
        AnchorBottom = 0f;
        OffsetLeft = -ShellPalette.Space2Xl;
        OffsetRight = -ShellPalette.Space2Xl;
        OffsetTop = TopClearance;
        OffsetBottom = TopClearance;
        GrowHorizontal = GrowDirection.Begin;
        GrowVertical = GrowDirection.End;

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
