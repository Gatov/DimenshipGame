using System;
using System.Collections.Generic;
using Dimenship.ShellModel.Demo;
using Godot;

namespace Dimenship.Ui;

/// <summary>
/// What an acknowledged directive still asks, kept at the foot of the side column, under the
/// inspector, while the player does it: a compact glass box with the beat's title and its checklist, with
/// the open step's hint under it and a button to the screen the step is done on.
/// <para>
/// Nothing in it takes input but that button. Tracking is the stage in which the player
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
    private readonly Button _goTo;
    private Beat? _bound;

    public ObjectiveTracker()
    {
        MouseFilter = MouseFilterEnum.Ignore;

        if (ShellBackdrop.CreateFrostMaterial() is { } frost)
        {
            AddChild(new FrostPane(this) { Name = "FrostPane", Material = frost });
        }

        AddThemeStyleboxOverride("panel", ShellTheme.Briefing(compact: true));
        CustomMinimumSize = new Vector2(Width, 0);

        // Placed by the overlay over a slot under the inspector that holds its height (see
        // DemoOverlay.PlaceTracker), so it covers neither the centre view nor the inspector's rows.

        var column = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        column.AddThemeConstantOverride("separation", ShellPalette.SpaceSm);
        AddChild(column);

        _title = ShellTheme.Text("", ShellTheme.Strong);
        _title.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        column.AddChild(_title);

        _checklist = new ObjectiveChecklist(hints: true);
        column.AddChild(_checklist);

        // It lets go of the focus as it is pressed, or Space, which pauses the game, would press it again.
        _goTo = new Button { Visible = false };
        ShellTheme.ApplySecondary(_goTo);
        Ladder.OnPress(_goTo, () => ScreenRequested?.Invoke());
        column.AddChild(_goTo);
    }

    /// <summary>The button to the open step's screen was pressed.</summary>
    public event Action? ScreenRequested;

    /// <summary>Lays the tracker out for <paramref name="beat"/>. Called when the beat changes only.</summary>
    public void Bind(Beat beat)
    {
        _title.Text = beat.Title;
        _checklist.Bind(beat);
        _bound = beat;
    }

    /// <summary>Marks the checklist from the director's latch, and points the button at the step now open. All that moves while tracking.</summary>
    public void Refresh(IReadOnlyList<bool> ticks)
    {
        _checklist.Refresh(ticks);
        ShowGoTo(_goTo, _bound?.ScreenFor(ticks));
    }

    /// <summary>The button's words for <paramref name="screen"/>, or no button. Shared with the briefing, so the two never name one step's screen differently.</summary>
    internal static void ShowGoTo(Button button, StepScreen? screen)
    {
        DemoOverlay.SetShown(button, screen is not null);
        if (screen is not null && Labels.GoTo(screen) is var words && button.Text != words)
        {
            button.Text = words;
        }
    }
}
