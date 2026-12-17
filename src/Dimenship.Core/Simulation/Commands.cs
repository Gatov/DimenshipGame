using Dimenship.Core.Content;
using Dimenship.Core.Orders;
using Dimenship.Core.Planning;
using Dimenship.Core.Planning.Draft;
using Dimenship.Core.Production;
using Dimenship.Core.State;

namespace Dimenship.Core.Simulation;

/// <summary>
/// One change to the world other than the passage of time, as a value. The shell, the replay
/// harness and every future controller change the world by handing one of these to
/// <see cref="SimulationEngine.Execute"/> and by nothing else, which is what keeps a player from
/// having a command a program can never have (C0;
/// <c>docs/superpowers/specs/2026-10-09-kernel-command-surface-design.md</c>).
/// <para>
/// A record rather than a method on an interface, because a record can be put in a script, logged
/// and compared. A string verb with an argument bag was rejected: it defers every type error to run
/// time, and the parser belongs to whichever of the console or the program language lands first.
/// </para>
/// <para>
/// There is no recovery command, by the project owner's decision (2026-10-11). Clearing unwanted
/// intermediates is a program the player writes from the commands here (#79), not a kernel
/// operation. Protecting a reserve is absent until a ticket builds it; so is pre-emptive setup,
/// which D1 makes a command but nothing yet asks for.
/// </para>
/// </summary>
public abstract record Command;

/// <summary>
/// Plans a goal against the live world through the draft path and commits it. A controller's way
/// to add demand: it has no draft to edit.
/// </summary>
public sealed record OrderGoal(ItemAmount Goal, StorageId? Destination = null, ExecutorId? AssemblyTarget = null)
    : Command;

/// <summary>
/// Commits a plan already approved. The composer's way to add demand, because a player's draft can
/// carry edits that planning the goal again would lose.
/// </summary>
public sealed record CommitPlan(ProductionPlan Plan) : Command;

/// <summary>Queues one task by hand, with no plan.</summary>
public sealed record QueueTask(TaskScript Script, ExecutorId Executor) : Command;

/// <summary>Sets a plan's priority, which every task it spawned reads live (K6a).</summary>
public sealed record SetPlanPriority(PlanId Plan, Priority Priority) : Command;

/// <summary>Sets a hand-queued task's priority. A plan's task is refused, naming the plan.</summary>
public sealed record SetTaskPriority(TaskId Task, Priority Priority) : Command;

/// <summary>Holds a plan: its unstarted work stops, and what is physically committed finishes (K6c).</summary>
public sealed record HoldPlan(PlanId Plan) : Command;

/// <summary>Releases a held plan, which is offered free stock at once.</summary>
public sealed record ReleasePlan(PlanId Plan) : Command;

/// <summary>Cancels a plan by cutting its work back to what has started; its holdings go back to allocation.</summary>
public sealed record CancelPlan(PlanId Plan) : Command;

/// <summary>Replans a plan for a new goal quantity under the same id, priority and held flag.</summary>
public sealed record AmendPlan(PlanId Plan, long Quantity) : Command;

/// <summary>Holds a task queued by hand.</summary>
public sealed record HoldTask(TaskId Task) : Command;

/// <summary>Releases a held task queued by hand.</summary>
public sealed record ReleaseTask(TaskId Task) : Command;

/// <summary>Cancels a task queued by hand, cutting it back to what has started.</summary>
public sealed record CancelTask(TaskId Task) : Command;

/// <summary>Gives up some of a plan's holding, which goes back through the allocation order (K6b).</summary>
public sealed record RelinquishStock(PlanId Plan, StorageId Storage, ItemId Item, long Quantity) : Command;

/// <summary>Moves held stock between plans, up to what the receiver is short (K6b).</summary>
public sealed record ReassignStock(PlanId From, PlanId To, StorageId Storage, ItemId Item, long Quantity) : Command;

/// <summary>
/// Moves a plan's unstarted runs of one schematic to another facility, with their legs (K6d). Only
/// runs whose material has not left its source move; the old tasks are cut and new ones appended.
/// </summary>
public sealed record MoveWork(PlanId Plan, SchematicId Schematic, ExecutorId To) : Command;

/// <summary>
/// Sends an expedition from a launch pad to a site: the site's bot leaves the pad's hangar now,
/// and once the craft has prepared, flown out, worked and flown home it comes back to the hangar
/// and the site's yields to the pad's hold (launch holoscreen spec Decision 7). Each part's room is
/// held at its own destination from the launch on, so a bot assembled while its brother is away
/// cannot take the room the returning one needs. Refused, changing nothing, for a facility that is
/// not a built pad, a site the catalog lacks, a site the story has not reached yet in a campaign
/// with story locks (<see cref="StoryLock"/>), a pad with a mission still under way, a pad with no
/// hangar, a crew of <paramref name="Bots"/> outside what the pad and the site allow, a hangar short
/// of free bots for the whole crew, or a pad's hold without room for what the site sends back.
/// <para>
/// <paramref name="Bots"/> is the crew (launch holoscreen spec, step B): each bay holds one bot of
/// the site's <c>requires</c>, and the count allowed is 1 up to the least of the site's
/// <c>botLimit</c> and the pad's <c>craftBays</c>, or exactly 1 at a site that requires no bot. It
/// defaults to one, so every launch issued before crews existed, the demo's included, is the same
/// command it was.
/// </para>
/// </summary>
public sealed record LaunchExpedition(ExecutorId Dock, StratumId Site, int Bots = 1) : Command;

/// <summary>
/// Calls a launch back while its craft is still preparing on the pad: the bots go back into the
/// pad's hangar and the mission is kept as cancelled. Refused, changing nothing, for a mission the
/// ledger does not hold, for one past <see cref="MissionPhase.Preparing"/> (a craft that has left
/// cannot be recalled, and a finished one has nothing to recall), or for a hangar with no room to
/// take the bots back.
/// </summary>
public sealed record CancelExpedition(MissionId Mission) : Command;

/// <summary>
/// Records that the story has reached <paramref name="Flag"/> (launch holoscreen spec, step C): the
/// shell sends it when the player closes the story plate that carries the beat, and a site whose
/// <c>unlock</c> names the flag opens in a campaign with story locks. The kernel never decides when
/// a beat happens; this is how it is told that one did.
/// <para>
/// Refused, changing nothing, for a flag no site's <c>unlock</c> names (an id outside the catalog's
/// pattern is one) and for a flag already recorded, because a second record would be a second
/// event for one beat. It is checked against the catalog and not the campaign's locks, so a
/// campaign without them may still record a flag; nothing in the shell sends one there.
/// </para>
/// </summary>
public sealed record RecordStoryFlag(string Flag) : Command;

/// <summary>
/// Starts preparing a bare slot's space (unfinished vessel spec, Decision 2): the price is fixed at
/// the next on the vessel's list, indexed by how many spaces have been started whichever they were,
/// and the slot's supply line is built. No material moves; the bulkheads are an ordinary order the
/// shell commits next, and are fitted as they reach the slot's buffer.
/// <para>
/// Refused, changing nothing, for a facility the vessel does not have, on a vessel with no bare hull,
/// for a space that is ready or already being prepared, and when no price is left. There is no undo:
/// starts fix the price order, which an undo would make something to game, and nothing is spent until
/// bulkheads arrive.
/// </para>
/// </summary>
public sealed record PrepareSpace(ExecutorId Facility) : Command;

/// <summary>
/// Places an order the player approved (room programs spec, Decisions 1 to 3): its jobs are made, in
/// the rooms the plan names and never moved after, and it joins the bottom of the rank. A storage
/// order the plan covers in full has no jobs and is complete at once.
/// <para>
/// The plan is placed as it was planned and never planned again, because the player approved those
/// jobs and those rooms. It may be a few ticks old, so it is checked against the world as it is now,
/// and refused, changing nothing, for a refusal the plan already carries, a room that is not built or
/// cannot run its job's recipe, a recipe no longer unlocked, or bots the hangar no longer has places
/// for. A refused plan is planned again by the player, who reads why.
/// </para>
/// </summary>
public sealed record PlaceOrder(OrderPlan Plan) : Command;

/// <summary>
/// Moves one unfinished order to <paramref name="Place"/> in the rank, 0 being the top, and keeps
/// every other order in its order (Decision 2). Refused for an order that is not ranked (unknown or
/// finished) and for a place outside the list.
/// </summary>
public sealed record RankOrder(OrderId Order, int Place) : Command;

/// <summary>
/// Sets the program a room runs and the number in its <c>batch(n)</c> (Decision 10). It takes
/// effect at the room's next call; the batch in hand finishes as it was called. Refused for a
/// facility that is not a factory or a reactor, a program the catalog lacks, and a batch outside 1
/// to <see cref="SimulationEngine.MostBatchRuns"/>.
/// </summary>
public sealed record SetRoomProgram(ExecutorId Room, ProgramId Program, int Batch) : Command;

/// <summary>
/// Holds an unfinished order (room programs spec, Decision 2): every room passes it over. A run in
/// progress finishes, the rest of its batch goes back to storage, and nothing is lost (Decision 9).
/// An order that no room has called for yet is held all the same, which is how a player passes over an
/// order that waits for material (Decision 2). Refused for an order that is unknown, finished or
/// already held.
/// </summary>
public sealed record HoldOrder(OrderId Order) : Command;

/// <summary>
/// Releases a held order: its rooms take it up at their next call, by its rank. Refused for an order
/// that is unknown, finished or not held.
/// </summary>
public sealed record ReleaseOrder(OrderId Order) : Command;

/// <summary>
/// Cancels an unfinished order, which is how an order is changed: it is never edited (Decision 9).
/// Materials not yet used go back to storage, finished goods go home (a bot to the hangar), and a
/// factory's run being made stops and becomes Scrap weighing its inputs; a reactor's run finishes.
/// Refused for an order that is unknown or already finished, a cancelled one included.
/// </summary>
public sealed record CancelOrder(OrderId Order) : Command;

/// <summary>
/// Throws <paramref name="Quantity"/> milli-units of an item out of the main storage for good (Decision
/// 5): the way out of a full storage that always works, because it needs no room anywhere. Only an item
/// content marks ejectable, and only storage's free stock, never what a room has called and its line
/// has not loaded yet. Refused, changing nothing, for an unknown item, one not marked ejectable, an
/// amount that is not positive, and more than is free.
/// </summary>
public sealed record EjectStock(ItemId Item, long Quantity) : Command;

/// <summary>
/// Hauls everything in a Launch Pad's hold home to storage (room programs spec, Decision 7: UNLOAD
/// stays the player's press). One haul per item, on the fastest built line home, each loading only
/// what storage can take, so a full storage makes it wait and nothing is lost. Refused, changing
/// nothing, for a facility that is not a pad, a pad not built, a hold with nothing in it, a pad with no
/// built line home, and a pad whose hold is already being unloaded.
/// </summary>
public sealed record UnloadPad(ExecutorId Pad) : Command;

/// <summary>What became of a command.</summary>
public abstract record CommandResult(Command Command)
{
    public bool Accepted => this is CommandAccepted;
}

/// <summary>
/// The command was applied. <paramref name="Plan"/> is the plan it committed or acted on,
/// <paramref name="Tasks"/> the tasks it queued or the jobs it made, empty when there are none, and
/// <paramref name="Order"/> the order it placed or acted on.
/// </summary>
public sealed record CommandAccepted(Command Command, PlanId? Plan, IReadOnlyList<TaskId> Tasks, OrderId? Order = null)
    : CommandResult(Command);

/// <summary>
/// What <c>SimulationEngine.Commit</c> made: the plan and its tasks, in queue order. The plan's id
/// is returned rather than left for the caller to find, because the only way to find it was to
/// assume the last plan in the registry is the one just committed, which holds only until
/// something else records a plan in between.
/// </summary>
public sealed record Committed(PlanId Plan, IReadOnlyList<TaskId> Tasks);

/// <summary>
/// The command made no sense against this world, and changed nothing. <paramref name="Reason"/> is
/// the kernel's sentence; <paramref name="Issues"/> are a refused draft's, empty otherwise. A
/// refusal is an answer, not a fault: a controller acting on a world one tick stale is ordinary.
/// </summary>
public sealed record CommandRefused(Command Command, string Reason, IReadOnlyList<DraftIssue> Issues)
    : CommandResult(Command);
