using System;
using System.Collections.Generic;
using System.Linq;
using Dimenship.Core.Orders;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.Shell;
using Dimenship.ShellModel;
using Dimenship.ShellModel.Programs;
using Dimenship.ShellModel.Demo;
using Dimenship.ShellModel.Missions;
using Godot;

namespace Dimenship.Ui;

/// <summary>
/// What the inspector's VIEW ORDER, a job row, or a double-click on an unbuilt card in the base
/// graph, asked Operations to open with — a build target (an unbuilt slot to prefill the Build
/// composer with) or an order to show in the list. Exactly one of the two is set, never both: the
/// control that creates this decided which case applies before firing
/// <see cref="ShellActions.OperationsRequested"/>.
/// </summary>
public readonly record struct PendingOperationsTarget(ExecutorId? BuildTarget = null, OrderId? Order = null);

/// <summary>
/// The whole surface a panel is allowed to touch. Deliberately tiny: a panel that needs more
/// than this is reaching for state it should have been handed in its snapshot.
/// </summary>
public sealed class ShellContext
{
    public ShellContext(ShellActions actions) => Actions = actions;

    public ShellActions Actions { get; }

    /// <summary>
    /// What is selected in the focus view. Held here rather than passed with the selection event
    /// so that a panel mounted <em>after</em> the selection was made renders it, instead of
    /// showing an empty state until the player clicks again.
    /// </summary>
    public GraphSelection? CurrentSelection { get; set; }

    /// <summary>
    /// A live read into the kernel, bound to <see cref="SimulationDriver.PlanOrder"/>. It is the one
    /// exception to "a panel reaches for nothing but its snapshot": an order not yet placed is a
    /// hypothesis, and no snapshot carries one. The Operations composer, the inspector's BUILD and
    /// ORDER, and the Loadouts' ASSEMBLE plan through it against however the vessel stands now, then
    /// place the plan with <see cref="ShellActions.Execute"/>. Required at construction, like every
    /// handler on <see cref="ShellActions"/>, so no panel ever finds it unbound.
    /// </summary>
    public required Func<OrderRequest, OrderPlan> PlanOrder { get; init; }

    /// <summary>
    /// The fraction of a tick the wall clock has run since the last one, bound to
    /// <see cref="SimulationDriver.TickPhase"/>. Read every frame by the base graph so cargo glides
    /// between belt slots instead of jumping a slot a second. It is not world state and no snapshot
    /// carries it: two frames of one tick share a snapshot and differ only in this.
    /// </summary>
    public required Func<float> TickPhase { get; init; }

    /// <summary>
    /// <see cref="TickPhase"/> as the integer the trip clock reads (<see cref="TripClock.Of"/>):
    /// permille, capped at 999 so a full accumulator never reads as the next tick. The one place the
    /// driver's float becomes the trip clock's integer, so the featured feed and the cards cannot
    /// draw one trip at two moments. Required, as every delegate here is, so a panel never finds it
    /// unbound.
    /// </summary>
    public required Func<int> TickPhasePermille { get; init; }

    /// <summary>
    /// How many real milliseconds one tick lasts at the driver's speed: <c>1000 / Speed</c>, and at
    /// the speed it will resume at while paused. The featured feed paces a sortie by it
    /// (<see cref="PacedSortie"/>), because a miner drawn by the kernel's permille alone crawls
    /// through a trip of minutes. A pause keeps the speed, so the paced picture stands still where it
    /// was: the pacing reads the kernel's clock, which a pause stops, and a pause that went back to
    /// the kernel's moment would jump the drone and mend a rock it had half mined (rift mining
    /// animation spec, Decided in building). It is 0 in a demo shell, which keeps its tick-locked
    /// timeline, and 0 is what tells the pacing to hand back the kernel's own moment. Required, as
    /// every delegate here is.
    /// </summary>
    public required Func<int> MsPerTick { get; init; }

    /// <summary>
    /// The program a trip is drawn by, for the Missions panel's feed and cards, which bind a trip's
    /// timeline (<see cref="DemoTimelines.For"/>) whenever it is featured or carded anew. In a demo
    /// shell it is the program the trip launched with (<see cref="DemoDirector.TripProgram"/>), the
    /// one the debrief judges, so a presenter who edits Corridor Watch mid-flight and then
    /// features the trip again does not see a walk the debrief contradicts. In a campaign there is no
    /// director and nothing judges a trip, so it is <see cref="WatchProgram"/>. Required, so the
    /// panel never binds a trip by a program nobody chose.
    /// </summary>
    public required Func<MissionId, MissionProgram> TripProgram { get; init; }

    /// <summary>
    /// The Mission Monitor's rules and memory (<see cref="MissionMonitorModel"/>): which feed is
    /// featured, whether the player chose it, and which landed missions have been seen. Parked here
    /// because <see cref="Zone.Show"/> frees the panel on every switch, and a monitor that forgot
    /// what it featured would reopen on the events feed and call every landing news again. Created
    /// by the panel on first mount and never saved (mission monitor spec, Decision 6); a demo jump
    /// clears it with the rest of the parked session, because its mission ids belong to the world it
    /// observed.
    /// </summary>
    public MissionMonitorModel? MissionMonitor { get; set; }

    /// <summary>
    /// Set by <see cref="ShellRoot"/> when the inspector's construction button fires
    /// <see cref="ShellActions.OperationsRequested"/>, and consumed — read once, then cleared — by
    /// <see cref="OperationsFocus.OnMount"/>. The same reason <see cref="CurrentSelection"/> is parked
    /// here rather than passed with the event: the <c>OperationsFocus</c> that will read this does not
    /// exist yet when the button is pressed.
    /// </summary>
    public PendingOperationsTarget? PendingOperationsTarget { get; set; }

    /// <summary>
    /// The base graph's camera: its zoom step index and its pan offset. Godot state rather than
    /// simulation state, parked here for exactly the reason <see cref="CurrentSelection"/> is —
    /// <see cref="Zone.Show"/> frees and rebuilds the panel on every view change, so a value that has
    /// to survive a trip to Operations and back cannot live in the panel's own fields. The default
    /// is <c>BaseGraphFocus</c>'s own resting step, so a session that never touches the wheel opens
    /// exactly where it always did.
    /// <para>
    /// Session-lifetime and deliberately not written to <c>user://layout.json</c>: that file is a
    /// seven-field record every existing player already has, and growing it would change a file on
    /// disk to promise something further than "coming back from another view keeps your place" —
    /// which is the whole of what was asked. See the design spec's Decision 10.
    /// </para>
    /// </summary>
    public int GraphZoom { get; set; } = BaseGraphFocus.RestingZoom;

    /// <summary>The pan half of the camera. See <see cref="GraphZoom"/>.</summary>
    public Vector2 GraphPan { get; set; }

    /// <summary>
    /// Whether the base graph has framed the whole vessel yet this session. The first time it has
    /// both a size and a layout it fits, as F does, and never again on its own: after that the
    /// camera is the player's, kept across views by <see cref="GraphZoom"/> and
    /// <see cref="GraphPan"/>. Opening at the resting zoom instead left the bottom row, both
    /// Launch Pads, under the event log on a 1080p window, so the demo's first directive asked
    /// the presenter to build a slot nobody could see.
    /// </summary>
    public bool GraphFramed { get; set; }

    /// <summary>
    /// Whether the base graph's camera is the fit (F, or the session's first view) and the player
    /// has not zoomed, panned or pointed it at a card since. While it is, a change of the view's size
    /// fits again, so the console rising for a demo trip, the inspector opening and a window resize
    /// keep the whole vessel in view; once the player moves the camera it is theirs and a resize
    /// keeps it. Before it, the console rising for a trip hid the Launch Pads under it, because the
    /// graph kept a camera fitted to a taller view. Kept here with <see cref="GraphZoom"/>, because
    /// a view change frees the graph and a fit forgotten on remount would stop following the view.
    /// </summary>
    public bool GraphFitted { get; set; }

    /// <summary>
    /// A node the base graph should centre when it can, parked by <see cref="ShellActions.GoToLaunchPadRequested"/>
    /// and consumed (read once, then cleared) by <see cref="BaseGraphFocus"/> as soon as its layout
    /// and viewport are both measured. Parked rather than applied because the command may switch to
    /// the base graph in the same breath, and a freshly mounted graph has neither yet: the same
    /// reason <see cref="PendingOperationsTarget"/> is parked. The camera keeps its step.
    /// </summary>
    public GraphSelection? PendingGraphFrame { get; set; }

    /// <summary>
    /// The Operations composer kept across a view change (UX-01). Session-lifetime, like the camera
    /// above, and for the same reason never written anywhere: an order not yet placed is a proposal,
    /// never saved, and a context belongs to one shell, so a new campaign starts with none rather than
    /// inheriting ids from another world. Null until Operations has been left once.
    /// </summary>
    public OrderComposerState? OperationsComposer { get; set; }

    /// <summary>
    /// The Programs screen kept across a view change: whose program is picked, which is shown, and every edit not
    /// applied. Here for the reason <see cref="OperationsComposer"/> is, never saved, and dropped with the world it
    /// speaks of. Null until Programs has been opened.
    /// </summary>
    public ProgramScreen? ProgramScreen { get; set; }

    /// <summary>
    /// The Evidence Bot's program as the Programs view has it, kept across a view change. Created on first use by
    /// <see cref="ProgramLibrary.Create"/>, and never saved: the kernel does not know it, and a context belongs to
    /// one shell, so a new campaign starts from the one shipped. Undo stays per view and is not parked.
    /// </summary>
    public List<ProgramDraft>? Programs { get; set; }

    /// <summary>
    /// The facility <see cref="ProgramsFocus"/> should open on, parked by <see cref="ShellActions.ProgramRequested"/>
    /// and consumed (read once, then cleared) for the reason <see cref="PendingOperationsTarget"/> is.
    /// </summary>
    public ExecutorId? PendingProgramTarget { get; set; }

    /// <summary>
    /// The key of the bot's program <see cref="ProgramsFocus.OnMount"/> should open, consumed by it:
    /// read once, then cleared, for the reason <see cref="PendingOperationsTarget"/> is. The view that
    /// reads it does not exist yet when whatever asks for it runs.
    /// </summary>
    public string? PendingProgramKey { get; set; }

    /// <summary>
    /// The key of the bot's program while the Programs view shows it, and null while it shows a facility's. It is
    /// what the demo director reads to know whether Corridor Watch is open, and what a jump of the presenter's sets
    /// for the view to open on.
    /// </summary>
    public string? SelectedProgramKey { get; set; }

    /// <summary>
    /// Whether the shell shows its developer's readings: the event log's every event in the kernel's
    /// own terms (<c>RUN FACTORY_A task=0.005</c>), the status bar's tick and stratum, and the
    /// schematic id beside an unbuilt slot's requirement. False is the <b>info</b> level and the
    /// default: the log then shows news alone, in words (<c>EventNews</c>), which is what a player
    /// and an audience read. True is <b>verbose</b>, set by the log's own VERBOSE button.
    /// <para>
    /// One flag for the whole shell and not one per surface, so the level cannot read verbose in the
    /// log and info on the bar under it. It is here for the reason every parked value is: the log is
    /// freed on each console switch and would forget it. Session-lifetime and not a setting: it is an
    /// engineer's switch, and a campaign should open at info whoever last looked at the log.
    /// </para>
    /// </summary>
    public bool Verbose { get; set; }

    /// <summary>
    /// The program the evidence bot flies to the corridor, as the Programs view has it: Corridor
    /// Watch's draft converted afresh (<see cref="MissionDraftBridge.ToMission"/>), else the
    /// preset while the view has never been opened. What the demo's director captures as a trip
    /// launches, and what <see cref="TripProgram"/> falls back to for a trip nobody captured. Converted on
    /// each call and never cached: a cached record would be the same object after the player edited
    /// the draft.
    /// </summary>
    public MissionProgram WatchProgram() =>
        Programs?.FirstOrDefault(one => one.Key == CorridorWatch.Key) is { } draft
            ? MissionDraftBridge.ToMission(draft)
            : CorridorWatch.Preset;
}
