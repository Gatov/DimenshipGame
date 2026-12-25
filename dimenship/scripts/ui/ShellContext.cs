using System;
using Dimenship.Core.Content;
using Dimenship.Core.Orders;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.Shell;
using Dimenship.ShellModel;

namespace Dimenship.Ui;

/// <summary>
/// The whole surface a panel is allowed to touch: the actions, the rulebook and scenario, the selection, the planner, the
/// clock's readings and what the views have parked. A panel that needs more than this is reaching for state it should have
/// been handed in its snapshot.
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
    /// ORDER, and the Robotics screen plan through it against however the vessel stands now, then
    /// place the plan with <see cref="ShellActions.Execute"/>. Required at construction, like every
    /// handler on <see cref="ShellActions"/>, so no panel ever finds it unbound.
    /// </summary>
    public required Func<OrderRequest, OrderPlan> PlanOrder { get; init; }

    /// <summary>
    /// The world as the last tick or the last command left it. For a view whose model draws what a press just did, since
    /// the snapshot the view was last handed is from before it. A view is drawn from the snapshots delivered to it otherwise.
    /// </summary>
    public required Func<WorldSnapshot> Snapshot { get; init; }

    /// <summary>
    /// Plans a request against the world now and places it: BUILD's second press and a preparing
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
    /// What the views have left behind, since <see cref="Zone.Show"/> frees a view when another takes its zone. Each kind
    /// states whether it speaks of the world or is the player's own, and lives beside the view that parks it. Nothing
    /// here is saved, and a property added to this class instead would outlive the world it speaks of.
    /// </summary>
    public ParkedState Parked { get; } = new();

    /// <summary>Whether the shell shows its developer's readings (<see cref="LogLevel"/>).</summary>
    public bool Verbose => Parked.Get<LogLevel>().Verbose;

    /// <summary>
    /// A world is in play: what was parked about the last one is dropped, and what one opens with is parked. Called as the
    /// shell opens and whenever the world is replaced under it.
    /// </summary>
    public void BeginWorld(WorldSnapshot snapshot)
    {
        Parked.DropWorld();
        Parked.Park(new EvidenceSocket(CameraFit.OpensWith(snapshot)));
    }
}
