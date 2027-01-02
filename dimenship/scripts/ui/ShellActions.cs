using System;
using System.Collections.Generic;
using Dimenship.Core.Content;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.Shell;
using Dimenship.ShellModel.Demo;
using Godot;

namespace Dimenship.Ui;

/// <summary>
/// Single dispatch point for everything the shell can be asked to do. Accelerators and buttons
/// both route through here rather than binding handlers directly, so a command palette can be
/// added later without rewiring every call site.
/// <para>
/// Every handler is required at construction and never null. They were public nullable fields,
/// assigned one by one after the table existed: a second <c>=</c> silently replaced the first
/// handler, every call site had to write <c>?.Invoke</c>, and a handler left unwired was a button
/// that did nothing, which nobody notices until they press it. Now a missing handler is a compile
/// error in <see cref="ShellRoot"/>, the one place the table is built.
/// </para>
/// </summary>
public sealed class ShellActions
{
    public required Action<PanelId> FocusRequested { get; init; }
    public required Action PauseToggled { get; init; }

    /// <summary>
    /// The status bar's SKIP, and its key: take the clock to the end of the first wait to end, asking first unless the
    /// player said not to (<c>docs/superpowers/specs/2027-01-02-skip-to-the-next-event-design.md</c>). The key does what
    /// the button does, the question included, so there is no second way to jump the clock that nothing explains.
    /// </summary>
    public required Action SkipRequested { get; init; }
    public required Action SpeedUpRequested { get; init; }
    public required Action SpeedDownRequested { get; init; }
    public required Action InspectorToggled { get; init; }
    public required Action ConsoleToggled { get; init; }
    public required Action FocusReleased { get; init; }

    /// <summary>Open the settings menu. Routed like everything else, so the Vessel menu, a future
    /// accelerator and a command palette all reach one implementation.</summary>
    public required Action SettingsRequested { get; init; }

    /// <summary>
    /// Show the running scenario's intro again, at the quicker pace. The Vessel menu's
    /// <i>Introduction</i>, present only while the scenario has one.
    /// </summary>
    public required Action IntroRequested { get; init; }

    /// <summary>
    /// A node or edge was selected in the focus view, or the selection was cleared. Routed
    /// through here rather than the focus view reaching for the inspector zone directly, so that
    /// what a selection does to the layout stays one decision in one place.
    /// </summary>
    public required Action<GraphSelection?> SelectionChanged { get; init; }

    /// <summary>Show the selected thing's detail, whatever the inspector zone is currently on.</summary>
    public required Action InspectRequested { get; init; }

    /// <summary>
    /// A centre view lends the side zone a panel of its own for as long as it is mounted (Robotics'
    /// parts panel, issue #93), and opens the zone if the player had collapsed it. Neither is written
    /// to the saved layout: a visit to one view must not change which panel, or whether any, the side
    /// zone shows everywhere else. The view gives it back with <see cref="SideReclaimed"/> as it
    /// unmounts.
    /// </summary>
    public required Action<PanelBase> SideLent { get; init; }

    /// <summary>Puts back the side zone's own panel, and its collapsed state, after <see cref="SideLent"/>.</summary>
    public required Action SideReclaimed { get; init; }

    /// <summary>
    /// Any kernel command: placing, ranking, holding and cancelling an order, a room's program, an
    /// eject, an unload, a launch (C0). Bound to <c>SimulationDriver.Execute</c>, the door a controller
    /// uses too, so a panel never reaches the engine by another route. A <c>Func</c> because a refusal
    /// has to come back on the same press.
    /// </summary>
    public required Func<Command, CommandResult> Execute { get; init; }

    /// <summary>
    /// A facility's <c>PROGRAM</c> button was pressed, on its card or in its inspector: open Programs on that facility
    /// and the program it runs, with whatever edits to it were not applied.
    /// </summary>
    public required Action<ExecutorId> ProgramRequested { get; init; }

    /// <summary>Open Programs on the bots of a purpose and the program a new one starts on: a directive about the miners' program.</summary>
    public required Action<PurposeId> BotProgramRequested { get; init; }

    /// <summary>
    /// A presenter key (F5 to F8) was pressed. Required like every handler, and bound to nothing in
    /// a shell that is not the demo, where the keys do nothing.
    /// </summary>
    public required Action<PresenterCommand> PresenterRequested { get; init; }

    /// <summary>
    /// Take the player to the Launch Pad to use: the base graph focused, the pad selected with its
    /// halo and framed, and the inspector open on it. It never opens the holoscreen. Which pad is
    /// <see cref="Dimenship.ShellModel.Launch.LaunchPadChoice"/>'s answer, so the Debug menu and the
    /// campaign's lawyer plate and the demo's directives (<see cref="Labels.GoToLaunchPad"/>) reach one implementation.
    /// </summary>
    public required Action GoToLaunchPadRequested { get; init; }

    /// <summary>
    /// Take the player to Central Computing, as <see cref="GoToLaunchPadRequested"/> does to the pad: the base graph focused, the
    /// computer selected with its halo and framed, and the inspector open on its services. It starts none of them. Nothing on a
    /// vessel with no computer, which has no card to point at.
    /// </summary>
    public required Action GoToCentralComputingRequested { get; init; }

    /// <summary>
    /// Open the launch holoscreen on the given Launch Pad (launch holoscreen spec, Decisions 3 and
    /// 12): the pad's LAUNCH in the inspector, or a double-click on a built pad's card on the base
    /// graph. It does nothing while another modal
    /// surface is up or while the pad has a craft under way, because the screen launches from that
    /// pad and a pad with its craft away has nothing to launch.
    /// </summary>
    public required Action<ExecutorId> LaunchRequested { get; init; }

    /// <summary>
    /// A trip's link in the event log was pressed (mission replay spec, Decisions 3 and 8): show that
    /// trip in the Missions panel, opening the console on it if it shows something else. A trip still
    /// away is its pad's live feed and one that is home is replayed. An action and not a call on the
    /// panel, because a log can stand in a zone the Missions panel is not in.
    /// </summary>
    public required Action<MissionId> MissionRequested { get; init; }

    /// <summary>
    /// Open the simulation's setup (trip simulation spec, Decision 11): on the field of the trip given, filled as that
    /// trip flew, or with null on the setup the player last left. A simulation's CHANGE CREW sends null; a past trip's
    /// SIMULATE names the trip, and the computer's names the latest trip with a field. It does
    /// nothing while another modal surface is up, while no trip has come home from a rock field or a fight, or while the computer has no
    /// micro-cores for it. The first one opened is told to the kernel, which keeps them for it until the player has closed
    /// it; nothing else aboard changes.
    /// </summary>
    public required Action<MissionId?> SimulationRequested { get; init; }

    /// <summary>
    /// The computer's CLOSE SIMULATION: whatever of the open simulation is up goes, its setup and its trip alike, and its
    /// micro-cores with them. The replay's own CLOSE and the setup's do as much for what each of them shows.
    /// </summary>
    public required Action SimulationClosed { get; init; }

    /// <summary>Focus views selectable by Ctrl+1..Ctrl+N, in the rail's order.</summary>
    public IReadOnlyList<PanelId> FocusOrder { get; set; } = Array.Empty<PanelId>();

    /// <summary>
    /// The modal surfaces that are up. Here beside the table their keys are held off, so a modal never has to know which
    /// keys to swallow: that would be a second copy of the table, and the two would drift.
    /// </summary>
    public ModalStack Modals { get; } = new();

    /// <summary>Whether a modal surface owns the keyboard. Nothing sets it: it is held while any surface is up.</summary>
    public bool Suspended => Modals.Any;

    /// <summary>
    /// Whether <paramref name="key"/> is one of the presenter kit's keys. The demo overlay asks this
    /// to let a jump through a reveal untouched, so the keys are listed once, here, and a fifth
    /// cannot be dispatched to the presenter and swallowed as a skip at the same time.
    /// </summary>
    public static bool IsPresenterKey(Key key) => PresenterCommandFor(key) is not null;

    private static PresenterCommand? PresenterCommandFor(Key key) => key switch
    {
        Key.F5 => PresenterCommand.Reset,
        Key.F6 => PresenterCommand.Previous,
        Key.F7 => PresenterCommand.Next,
        Key.F8 => PresenterCommand.FastForward,
        _ => null,
    };

    public void Handle(InputEvent @event)
    {
        if (@event is not InputEventKey { Pressed: true, Echo: false } key)
        {
            return;
        }

        if (!key.CtrlPressed && !key.ShiftPressed && !key.AltPressed && PresenterCommandFor(key.Keycode) is { } command)
        {
            // Before the Suspended check, and deliberately: a briefing holds Suspended, and a
            // presenter resets most often while one is up. Behind the gate, the keys would work
            // everywhere except where they are wanted.
            PresenterRequested(command);
            return;
        }

        if (Suspended)
        {
            return;
        }

        switch (key.Keycode)
        {
            case Key.Space when !key.CtrlPressed:
                PauseToggled();
                break;
            case Key.Period when !key.CtrlPressed:
                SkipRequested();
                break;
            case Key.Bracketright when !key.CtrlPressed:
                SpeedUpRequested();
                break;
            case Key.Bracketleft when !key.CtrlPressed:
                SpeedDownRequested();
                break;
            case Key.Escape:
                FocusReleased();
                break;
            case Key.I when key.CtrlPressed:
                InspectorToggled();
                break;
            case Key.Quoteleft when key.CtrlPressed:
                ConsoleToggled();
                break;
            case >= Key.Key1 and <= Key.Key9 when key.CtrlPressed:
                var index = (int)(key.Keycode - Key.Key1);
                if (index < FocusOrder.Count)
                {
                    FocusRequested(FocusOrder[index]);
                }

                break;
        }
    }
}
