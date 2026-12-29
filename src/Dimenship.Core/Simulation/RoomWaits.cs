using Dimenship.Core.Content;
using Dimenship.Core.Production;
using Dimenship.Core.State;

namespace Dimenship.Core.Simulation;

/// <summary>Why a room is not working: the wait, and for missing material how much of what, and whether any is coming.</summary>
internal sealed record RoomSays(RoomWait Wait, ItemAmount? Missing = null, bool HelpComing = false);

/// <summary>
/// The one reading of why a room is not working. The tick takes it when the call asks a room (<see cref="Asked"/>) and
/// again after a step in which the room did nothing (<see cref="Stood"/>), and a command takes the two in the same order,
/// so they cannot name different causes for one state. What a room that did something reads is its step's to say. It
/// changes nothing.
/// <para>
/// <b>What a room last said is read in three places</b>, which is why it is saved: a run in hand after a command, since
/// only a tick knows whether it had power; an empty room after transport, since only the call knows why it called
/// nothing; and whether another room is stuck (<see cref="RoomHelp"/>). No room <b>does</b> anything by it.
/// </para>
/// <para>
/// It is about rooms only. A transport line and a passive source have no program, call or batch, and keep
/// <see cref="ExecutorStatus"/> and <see cref="PostponeReason"/>.
/// </para>
/// </summary>
internal sealed class RoomWaits(WorldState state, Resolver resolve, StorageMath storages, EngineOrderWorld orders, RoomHelp help)
{
    /// <summary>What a room reads when the call asks it: what the call will leave it, or why it called nothing.</summary>
    public RoomSays Asked(FacilityInstance room, RoomDecision decision, RoomList.First first) =>
        decision.Refusal == CallRefusal.None ? new(OnceCalled(room, decision.Recipe!)) : Refused(room, decision, first);

    /// <summary>
    /// What a room reads once it has called for this recipe: a changeover taken over or started, or a kit to wait for. Not
    /// the changeover that still stands in the state when the call goes back to the recipe the room is set up for, which
    /// gives it up.
    /// </summary>
    public RoomWait OnceCalled(FacilityInstance room, SchematicDefinition schematic) =>
        TakesOverChangeover(room, schematic) || NeedsChangeover(room, schematic) ? RoomWait.ChangingOver : RoomWait.WaitingForDelivery;

    /// <summary>A changeover under way toward the recipe a call is for, which the call takes over.</summary>
    public bool TakesOverChangeover(FacilityInstance room, SchematicDefinition schematic) =>
        room.SwitchOverRemaining > 0
        && room.SwitchTarget is { } target
        && state.Tasks.Task(target) is { } job
        && JobRecipe.SetupOf(job.Job) == schematic.Id;

    /// <summary>A room set up for another recipe, which a call for this one starts a changeover in.</summary>
    public bool NeedsChangeover(FacilityInstance room, SchematicDefinition schematic) =>
        room.Configured is { } configured && configured != schematic.Id && resolve.SwitchOverTicks(room) > 0;

    /// <summary>
    /// Why a room called nothing (facility programs spec, Decision 10). One that looked for several sources and
    /// found none lacks the first, and help is coming when any of them is, because any one would do. One with
    /// nothing to do says so unless goods in it cannot go home, which an order may be waiting on, its only ordered
    /// work is held, or it has some and its program takes none.
    /// <para>
    /// One short of nothing that still cannot call has no space for a kit beside what is in it, which is goods that
    /// must leave first (<see cref="Clearing"/>).
    /// </para>
    /// </summary>
    private RoomSays Refused(FacilityInstance room, RoomDecision decision, RoomList.First first) => decision.Refusal switch
    {
        CallRefusal.NothingToDo => new(GoodsCannotGoHome(room) ? RoomWait.StorageFull
            : first.OnlyHeld ? RoomWait.OrdersHeld
            : first.Job is not null && !orders.TakesOrderedWork(room) ? RoomWait.NoOrderedWorkRule
            : resolve.IsReactor(room) ? RoomWait.NothingNeeded : RoomWait.NoOrders),
        CallRefusal.Locked => new(RoomWait.RecipeLocked),
        CallRefusal.NoLoadRule => new(RoomWait.NoLoadRule),
        CallRefusal.SourceNotNamed => new(RoomWait.SourceNotNamed),
        CallRefusal.CannotCall when decision.Missing is { } missing => new(
            RoomWait.MissingMaterial, missing,
            decision.Unmet.Count > 0 ? decision.Unmet.Any(u => help.SomebodyMakes(room, u.Item)) : help.SomebodyMakes(room, missing.Item)),
        CallRefusal.CannotCall => Clearing(room),
        _ => throw new InvalidOperationException($"Room '{room.Id}' called nothing and gives no reason ({decision.Refusal})."),
    };

    /// <summary>
    /// Why a room that did nothing did nothing. A changeover is why only while a batch waits for it. One a hold or a
    /// cancel left running stops nothing, since the room is asked every tick and what it calls takes the changeover over
    /// or gives it up; said over the answer, it hid what the room lacks and passed a stuck room off as help (issue #118).
    /// A kit not yet in the room is waiting for delivery, unless its call cannot load for want of room in the room while
    /// goods there cannot go home for want of room at theirs: then nothing is on its way, and the room is stopped by
    /// storage being full.
    /// <para>
    /// A room with no batch keeps what the call said, which it said before any line loaded. Room in storage it saw for
    /// goods going home can be taken the same tick by a line declared before theirs (the extractor's void dust, into room
    /// an eject opened), and the goods then do not leave. What the player reads is what the tick left, so a room that said
    /// it had nothing to do, or goods leaving, says storage is full when they now cannot go home. A
    /// <see cref="RoomWait.StorageFull"/> the call read stays so for the tick, even if transport has since made room.
    /// </para>
    /// </summary>
    public RoomSays Stood(FacilityInstance room)
    {
        if (room is { SwitchOverRemaining: > 0, Batch: not null })
        {
            return new(RoomWait.ChangingOver);
        }

        if (room.PendingScrap > 0)
        {
            return Clearing(room);
        }

        // Only after a command: in a tick a run in hand always has another turn.
        if (resolve.CurrentOf(room) is { RunActive: true })
        {
            return Said(room);
        }

        // Only after a command, as above: in a tick a batch that has asked either starts or says so itself.
        if (room.Batch is { AskedAtTick: not null })
        {
            return new(RoomWait.NoCores);
        }

        if (room.Batch is { } batch)
        {
            return new(CallCannotLoad(room, batch) && GoodsCannotGoHome(room) ? RoomWait.StorageFull : RoomWait.WaitingForDelivery);
        }

        var hadNothingToDoButClear = room.Wait is RoomWait.NoOrders or RoomWait.OrdersHeld or RoomWait.NothingNeeded
            or RoomWait.NoOrderedWorkRule or RoomWait.GoodsLeaving;
        return hadNothingToDoButClear && GoodsCannotGoHome(room) ? new(RoomWait.StorageFull) : Said(room);
    }

    private static RoomSays Said(FacilityInstance room) => new(room.Wait, room.Missing, room.SomebodyIsMakingIt);

    /// <summary>
    /// A room stopped by goods that must leave it first: storage full when one of them cannot go home now
    /// (<see cref="GoodsCannotGoHome"/>), and goods leaving otherwise, because a room making room in the ordinary way is
    /// not at fault and a player told storage is full would look for a fault and not find one.
    /// </summary>
    private RoomSays Clearing(FacilityInstance room) => new(GoodsCannotGoHome(room) ? RoomWait.StorageFull : RoomWait.GoodsLeaving);

    /// <summary>
    /// Whether goods a room has sent home cannot go now for want of room at their home: an item with
    /// some of it still in the room and leaving (<see cref="StorageMath.Leaving"/>), whose home (its
    /// hangar for a bot, else storage) has no room a haul may load into. That, and nothing weaker, is
    /// what <see cref="RoomWait.StorageFull"/> names. A home with room left, however little, takes some
    /// of them this tick, so the room is still making room and storage is not what stops it.
    /// </summary>
    private bool GoodsCannotGoHome(FacilityInstance room)
    {
        var buffer = room.LocalStorage;
        foreach (var stored in state.Vessel.Storages.First(s => s.Id == buffer).Stock)
        {
            if (stored.Amount > 0
                && storages.Leaving(buffer, stored.Item) > 0
                && storages.RoomForHaul(orders.HangarFor(stored.Item) ?? state.Vessel.Hold, stored.Item) == 0)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Whether a batch's own call has a kit still to load and no room in the room to load it into
    /// (<see cref="StorageMath.RoomForHaul"/>, the measure its line loads by).
    /// </summary>
    private bool CallCannotLoad(FacilityInstance room, Batch batch)
    {
        foreach (var task in state.Tasks.All)
        {
            if (!task.IsFinished
                && task.Purpose == HaulPurpose.Call
                && task.ForJob == batch.Job
                && task.Script.Action is Transfer { Quantity: { } quantity } transfer
                && transfer.To == room.LocalStorage
                && task.LoadedQuantity < quantity
                && storages.RoomForHaul(transfer.To, transfer.Item) == 0)
            {
                return true;
            }
        }

        return false;
    }
}
