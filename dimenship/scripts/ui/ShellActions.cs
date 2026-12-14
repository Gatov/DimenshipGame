using System;
using System.Collections.Generic;
using Dimenship.Core.Planning;
using Dimenship.Core.Planning.Draft;
using Dimenship.Core.Simulation;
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
    public required Action StepRequested { get; init; }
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
    /// The composer's draft was approved. Returns committed or refused in the same call so the
    /// composer can react before the next snapshot refresh — parking a refusal on
    /// <see cref="ShellContext"/> would show it after the view had already moved on. The flattened
    /// plan is not kept anywhere past a successful commit; what comes back afterwards is whatever
    /// the next snapshot's <c>Plans</c>/<c>Tasks</c> lists say happened.
    /// </summary>
    public required Func<PlanDraft, PlanApproval> PlanApproved { get; init; }

    /// <summary>
    /// Any kernel command: priority, hold, release, cancel, amend, and moving held stock (C0). Bound
    /// to <c>SimulationDriver.Execute</c>, the door a controller uses too, so a panel never reaches
    /// the engine by another route. A <c>Func</c>, like <see cref="PlanApproved"/>, because a
    /// refusal has to come back on the same press.
    /// </summary>
    public required Func<Command, CommandResult> Execute { get; init; }

    /// <summary>
    /// The inspector's construction action was pressed: open Operations with either a build target
    /// prefilled (an unbuilt slot with no plan yet) or an existing plan selected (one already targets
    /// it). One command rather than two, because the button that fires it already decided which case
    /// applies — see FacilityInspectorPanel.
    /// </summary>
    public required Action<PendingOperationsTarget> OperationsRequested { get; init; }

    /// <summary>
    /// A presenter key (F5 to F8) was pressed. Required like every handler, and bound to nothing in
    /// a shell that is not the demo, where the keys do nothing.
    /// </summary>
    public required Action<PresenterCommand> PresenterRequested { get; init; }

    /// <summary>
    /// Take the player to the Launch Pad to use: the base graph focused, the pad selected with its
    /// halo and framed, and the inspector open on it. It never opens the holoscreen. Which pad is
    /// <see cref="Dimenship.ShellModel.Launch.LaunchPadChoice"/>'s answer, so the Debug menu and the
    /// campaign's lawyer plate (<see cref="Labels.GoToLaunchPad"/>) reach one implementation. The demo's
    /// directives keep their ACKNOWLEDGE and do not carry it (spec Decision 3).
    /// </summary>
    public required Action GoToLaunchPadRequested { get; init; }

    /// <summary>
    /// Open the launch holoscreen on the given Launch Pad (launch holoscreen spec, Decisions 3 and
    /// 12): the pad's LAUNCH in the inspector, or a double-click on a built pad's card on the base
    /// graph. It does nothing while another modal
    /// surface is up or while the pad has a craft under way, because the screen launches from that
    /// pad and a pad with its craft away has nothing to launch.
    /// </summary>
    public required Action<ExecutorId> LaunchRequested { get; init; }

    /// <summary>Focus views selectable by Ctrl+1..Ctrl+N, in registration order.</summary>
    public IReadOnlyList<PanelId> FocusOrder { get; set; } = Array.Empty<PanelId>();

    /// <summary>
    /// Set while a modal surface owns the keyboard. Suspending here rather than in the shell's
    /// input override is what keeps the accelerator table in one place: a modal that had to know
    /// which keys to swallow would be a second copy of that table, and the two would drift.
    /// </summary>
    public bool Suspended { get; set; }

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
        if (@event is InputEventKey { Pressed: true, Echo: false } presenter
            && !presenter.CtrlPressed && !presenter.ShiftPressed && !presenter.AltPressed
            && PresenterCommandFor(presenter.Keycode) is { } command)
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

        if (@event is not InputEventKey { Pressed: true, Echo: false } key)
        {
            return;
        }

        switch (key.Keycode)
        {
            case Key.Space when !key.CtrlPressed:
                PauseToggled();
                break;
            case Key.Period when !key.CtrlPressed:
                StepRequested();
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
