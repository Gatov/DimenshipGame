using System;
using Dimenship.Core.Content;
using Dimenship.Core.Orders;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.Shell;
using Dimenship.ShellModel;
using Dimenship.ShellModel.Programs;
using Dimenship.ShellModel.Missions;
using Godot;

namespace Dimenship.Ui;

/// <summary>
/// The whole surface a panel is allowed to touch. Deliberately tiny: a panel that needs more
/// than this is reaching for state it should have been handed in its snapshot.
/// </summary>
public sealed class ShellContext
{
    public ShellContext(ShellActions actions) => Actions = actions;

    public ShellActions Actions { get; }

    /// <summary>
    /// The rulebook the world is played by. Here beside <see cref="Scenario"/>, so a panel is handed both by the one
    /// object it is mounted with and reads neither off a static: a static has to be told which scenario is being
    /// played, and three views that asked the wrong one drew the default vessel's (issue #102).
    /// </summary>
    public required ContentCatalog Catalog { get; init; }

    /// <summary>
    /// The scenario being played, for what only content holds: placements, the intro, a bare slot's history.
    /// Never the default vessel's in its place. What stands in a slot
    /// (<see cref="ExecutorState.Archetype"/>) and which storage is the hold (<see cref="WorldSnapshot.Hold"/>) are the
    /// world's to say, not this one's.
    /// </summary>
    public required Scenario Scenario { get; init; }

    /// <summary>
    /// What is selected in the focus view. Held here rather than passed with the selection event
    /// so that a panel mounted <em>after</em> the selection was made renders it, instead of
    /// showing an empty state until the player clicks again.
    /// </summary>
    public GraphSelection? CurrentSelection { get; set; }

    /// <summary>
    /// A live read into the kernel, bound to <see cref="SimulationDriver.PlanOrder"/>. It is the one
    /// exception to "a panel reaches for nothing but its snapshot": an order not yet placed is a
    /// hypothesis, and no snapshot carries one. The inspector's MAKE HERE, BUILD and
    /// ORDER, and the Loadouts' ASSEMBLE plan through it against however the vessel stands now, then
    /// place the plan with <see cref="ShellActions.Execute"/>. Required at construction, like every
    /// handler on <see cref="ShellActions"/>, so no panel ever finds it unbound.
    /// </summary>
    public required Func<OrderRequest, OrderPlan> PlanOrder { get; init; }

    /// <summary>
    /// Plans a request against the world now and places it: BUILD's and ASSEMBLE's second press and a preparing
    /// space's ORDER. The order placed, or why not in the kernel's words, the planner's or the one placing met. MAKE
    /// HERE does not come this way: it places only the plan it showed (<see cref="MakeHereModel.Place"/>).
    /// </summary>
    public (OrderId? Order, string? Refusal) Place(OrderRequest request)
    {
        var plan = PlanOrder(request);
        if (plan.Refusal is { } planned)
        {
            return (null, Labels.Refusal(planned));
        }

        return Actions.Execute(new PlaceOrder(plan)) switch
        {
            CommandRefused refused => (null, Labels.Refusal(refused)),
            CommandAccepted accepted => (accepted.Order, null),
            _ => (null, null),
        };
    }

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
    /// the speed it will resume at while paused. The featured feed times the craft's shift by it
    /// (<see cref="Dimenship.ShellModel.Missions.CraftShift.At"/>), so a shift lasts its real time whatever the
    /// transit's length. A pause keeps the speed, so a shift under way stands still where it was: the timing reads the
    /// kernel's clock, which a pause stops. It is 0 in a demo shell, which keeps its tick-locked timeline, and 0 is what
    /// tells the shift to take the transit's own share instead. A rock field's miners are drawn on the kernel's clock
    /// (mining bot programs spec, Decision 9), so nothing else is paced by it. Required, as
    /// every delegate here is.
    /// </summary>
    public required Func<int> MsPerTick { get; init; }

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
    /// What each kind of facility was last asked to make, and the two seconds of QUEUING after a press
    /// (<see cref="MakeHereModel"/>). Here because the inspector is freed when the side panel changes, never saved,
    /// and dropped by a demo jump, whose world has other orders. Null until the inspector has been opened.
    /// </summary>
    public MakeHereModel? MakeHere { get; set; }

    /// <summary>
    /// What is in the evidence bot's tool socket, by fitting id, null for nothing: what decides whether the bot may be
    /// ordered (<see cref="CameraFit"/>). Here because Robotics is freed on every view change and the demo
    /// asks the same question, and never saved: a world is opened with <see cref="CameraFit.OpensWith"/>, and a demo
    /// jump asks it again of the world it restored.
    /// </summary>
    public required string? EvidenceTool { get; set; }

    /// <summary>
    /// The base graph's camera: its zoom step index and its pan offset. Godot state rather than
    /// simulation state, parked here for exactly the reason <see cref="CurrentSelection"/> is —
    /// <see cref="Zone.Show"/> frees and rebuilds the panel on every view change, so a value that has
    /// to survive a trip to another view and back cannot live in the panel's own fields. The default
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
    /// reason <see cref="CurrentSelection"/> is parked. The camera keeps its step.
    /// </summary>
    public GraphSelection? PendingGraphFrame { get; set; }

    /// <summary>
    /// The Programs screen kept across a view change: whose program is picked, which is shown, and every edit not
    /// applied. Here for the reason the camera above is, never saved, and dropped with the world it speaks of, so a new
    /// campaign starts with none rather than inheriting ids from another. Null until Programs has been opened.
    /// </summary>
    public ProgramScreen? ProgramScreen { get; set; }

    /// <summary>
    /// The facility <see cref="ProgramsFocus"/> should open on, parked by <see cref="ShellActions.ProgramRequested"/>
    /// and consumed (read once, then cleared) because the view that reads it does not exist yet when the button is
    /// pressed.
    /// </summary>
    public ExecutorId? PendingProgramTarget { get; set; }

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
}
