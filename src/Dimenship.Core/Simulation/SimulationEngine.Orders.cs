using Dimenship.Core.Content;
using Dimenship.Core.Orders;
using Dimenship.Core.Production;
using Dimenship.Core.Programs;
using Dimenship.Core.State;

namespace Dimenship.Core.Simulation;

public sealed partial class SimulationEngine
{
    /// <summary>
    /// Plans a request against the world as it stands (<see cref="OrderPlanner.Plan"/> over
    /// <see cref="EngineOrderWorld"/>). Changes nothing: the plan is what the player reads and approves,
    /// and <see cref="PlaceOrder"/> is what places it.
    /// </summary>
    public OrderPlan PlanOrder(OrderRequest request) => OrderPlanner.Plan(_orders, request);

    /// <summary>
    /// Places an approved plan (<see cref="Simulation.PlaceOrder"/>): checks it against the world as it
    /// is now, then makes its job, in the room it names, and ranks the order last. A storage order
    /// with no job is complete at once only when storage's unbooked stock covers the whole goal as it is
    /// at placing. Having no job is not being covered: the planner makes none for an item no recipe
    /// makes (Matter Mix beyond stock) or one a passive source makes (void dust), and
    /// such an order is approvable, so it stays active and ranked until storage covers it. An order
    /// that sends its goods on to a slot is checked for being deliverable there (<see cref="RequireDeliverable"/>):
    /// a line that reaches it, and no more of the preparation material than the slot is still owed.
    /// <para>
    /// A refusal is worded for the player, with no parameter name after it, as a launch's is: the
    /// shell shows it as it stands, and a plan's own refusal is shown in the plan's own words.
    /// </para>
    /// <para>
    /// The plan is checked and never planned again: the player approved that job in that room, and
    /// replanning would quietly place a different order. Every check runs before the first write, so a
    /// refusal leaves the world and its snapshot as they were. The job goes into the task registry and
    /// into no executor's queue: a room finds its jobs through the orders (<see cref="RoomList"/>), and
    /// a queue is left only to the standing order of a facility that takes no command.
    /// </para>
    /// </summary>
    internal Order PlaceOrder(OrderPlan plan)
    {
        ArgumentNullException.ThrowIfNull(plan);
        if (plan.Refusal is { } refusal)
        {
            throw new ArgumentException(refusal);
        }

        var request = plan.Request;
        if (request.Goal.Quantity <= 0)
        {
            throw new ArgumentException("An order needs a quantity.");
        }

        if (Catalog.Item(request.Goal.Item) is null)
        {
            throw new ArgumentException($"There is no item {request.Goal.Item}.");
        }

        if (request.Destination is { } destination && State.Vessel.Storages.All(s => s.Id != destination))
        {
            throw new ArgumentException($"There is no storage {destination}.");
        }

        if (request.AssemblyTarget is { } target && !_facilitiesById.ContainsKey(target))
        {
            throw new ArgumentException($"There is no facility {target}.");
        }

        var sentTo = request.Destination
            ?? (request.AssemblyTarget is { } slot ? _facilitiesById[slot].LocalStorage : null);
        if (sentTo is { } to && to != State.Vessel.Hold && _orders.HangarFor(request.Goal.Item) is null)
        {
            if (_needs.ReactorGoods.Contains(request.Goal.Item))
            {
                throw new ArgumentException(OrderPlanner.ToStorageOnly(_orders.LabelOf(request.Goal.Item)));
            }

            RequireDeliverable(request.Goal, to);
        }

        if (request.Refit is { } refit)
        {
            RequireRefittable(refit, plan);
        }
        else if (request.Design is { } design)
        {
            RequireBuildable(design, request, plan.Job);
        }
        else if (Acceptance.IsBot(request.Goal.Item))
        {
            throw new ArgumentException(OrderPlanner.NeedsDesign);
        }
        else if (plan.Job is { } planned)
        {
            RequirePlaceable(planned);
        }

        // Read before the first write, as every check is: storage as it is at placing.
        var toStorage = (request.Destination is null || request.Destination == State.Vessel.Hold)
            && request.AssemblyTarget is null;
        var coveredAtOnce = plan.Job is null && toStorage && _orders.Unbooked(request.Goal.Item) >= request.Goal.Quantity;

        var jobs = new List<TaskId>();
        if (plan is { Job: { } job, Work: { } work })
        {
            var task = new TaskInstance
            {
                Id = State.Tasks.Mint(),
                Script = new TaskScript(work),
                ExecutorId = job.Room,
                EnqueuedAtTick = State.Clock.Tick,
            };

            State.Tasks.Add(task);
            jobs.Add(task.Id);
        }

        var order = new Order
        {
            Id = State.Orders.Mint(),
            Goal = request.Goal,
            Destination = request.Destination,
            AssemblyTarget = request.AssemblyTarget,
            PlacedAtTick = State.Clock.Tick,
            Jobs = jobs,
        };
        State.Orders.Place(order);

        if (coveredAtOnce)
        {
            FinishOrder(order, OrderState.Complete);
        }

        Snapshot = AfterCommand();
        return order;
    }

    /// <summary>
    /// Checks that an order's goods could be delivered where it sends them when that is not storage
    /// (Decision 7), before anything is placed. The destination must take the item; a line from
    /// storage must reach it, built or one the unfinished vessel lays itself (a slot's supply line when
    /// its space is started, its other lines when it is ready, <see cref="LayLines"/>), because a
    /// delivery waits for a line and one no line will ever reach would wait for ever with the order
    /// still ranked; and a slot is never sent more of the preparation material than it is still owed
    /// (<see cref="RefuseSurplus"/>, which counts every unfinished order sending it there), so a bare
    /// slot is sent none. A construction unit for a slot
    /// whose space is not ready is accepted: it waits in the slot's buffer and commissions once the
    /// space is ready, as it did under the old rules.
    /// </summary>
    private void RequireDeliverable(ItemAmount goal, StorageId to)
    {
        var name = _storage.Find(to) is { } storage ? WorldState.NameOf(Catalog, storage) : to.Value;
        if (!Acceptance.Accepts(to, goal.Item))
        {
            throw new ArgumentException($"{name} does not take {Catalog.Item(goal.Item)?.Label ?? goal.Item.Value}.");
        }

        var hold = State.Vessel.Hold;
        var reached = State.Vessel.Transports.Any(line => line.From == hold && line.To == to
            && (line.Built
                || (State.Vessel.Preparation is { } preparation
                    && !preparation.LinesLeftUnbuilt.Contains(line.Id)
                    && State.Vessel.Facilities.Any(f => f.LocalStorage == to && f.Space.State != SpaceState.Ready))));
        if (!reached)
        {
            throw new ArgumentException($"No line from storage reaches {name}, so nothing could be delivered there.");
        }

        RefuseSurplus(goal, to);
    }

    /// <summary>
    /// Checks a design's order against the world as it is now: what planning refuses is refused again, since what a running
    /// game can change under a plan is the hangar, and a plan is a record anybody may write.
    /// </summary>
    private void RequireBuildable(BotDesign design, OrderRequest request, PlannedJob? job)
    {
        if (job is null || job.Lots != 1 || request.Goal != new ItemAmount(design.Build.Frame, Units.MilliPerUnit))
        {
            throw new ArgumentException(OrderPlanner.OneBotOnly);
        }

        if (OrderPlanner.SentElsewhere(_orders, request))
        {
            throw new ArgumentException(OrderPlanner.ToHangarOnly);
        }

        if (OrderPlanner.DesignFault(_orders, design) is { } fault)
        {
            throw new ArgumentException(fault);
        }

        RequireRoom(job.Room, JobRecipe.MadeIn, "build a bot");
        if (_orders.HangarPlacesLeft < 1)
        {
            throw new ArgumentException(OrderPlanner.NoHangarPlace);
        }
    }

    /// <summary>
    /// Checks a refit's order against the world as it is now, by what planning refuses it for
    /// (<see cref="OrderPlanner.RefitFault"/>): the bot may have been launched, or refitted, since the plan was made. A plan
    /// made from another build is refused and not planned again, since the player approved what it took.
    /// </summary>
    private void RequireRefittable(BotRefit refit, OrderPlan plan)
    {
        if (OrderPlanner.RefitFault(_orders, plan.Request, refit) is { } fault)
        {
            throw new ArgumentException(fault);
        }

        if (plan.Job is not { Lots: 1 } job)
        {
            throw new ArgumentException(OrderPlanner.OneRefitOnly);
        }

        var bot = State.Bots.Find(refit.Bot)!;
        if (plan.From != bot.Build)
        {
            var damaged = bot.Build.IsBroken() && bot.Build.Repaired() == plan.From?.Repaired();
            throw new ArgumentException($"{bot.Name} has been {(damaged ? "damaged" : "refitted")} since this was planned.");
        }

        RequireRoom(job.Room, JobRecipe.MadeIn, "refit a bot");
        if (!OrderPlanner.CanGoAndReturn(_orders, bot.Hangar!.Value, _orders.BufferOf(job.Room), bot.Kind))
        {
            throw new ArgumentException(OrderPlanner.NoWayThereAndBack);
        }
    }

    /// <summary>
    /// Checks the planned job against the world as it is now. A plan is a few ticks old at most, but a recipe can be locked
    /// or a room unbuilt by then only through content a test wrote.
    /// </summary>
    private void RequirePlaceable(PlannedJob job)
    {
        if (!Catalog.Schematics.TryGet(job.Schematic, out var schematic))
        {
            throw new ArgumentException($"There is no recipe {job.Schematic}.");
        }

        // The shell shows these as they are worded (ruling R26), so rooms and recipes go by their labels.
        var recipe = RecipeWords.Of(schematic, item => Catalog.Item(item)?.Label ?? item.Value);
        if (!IsUnlocked(job.Schematic))
        {
            throw new ArgumentException($"{recipe} is not unlocked.");
        }

        RequireRoom(job.Room, schematic.RequiredFacilityType, $"run {recipe}");
        if (job.Lots <= 0)
        {
            throw new ArgumentException($"A job of {recipe} needs an amount.");
        }
    }

    /// <summary>The room a job was planned in: built, taking commands, and of the type that can <paramref name="what"/>.</summary>
    private void RequireRoom(ExecutorId id, FacilityType type, string what)
    {
        if (!_facilitiesById.TryGetValue(id, out var room))
        {
            throw new ArgumentException($"There is no room {id}.");
        }

        var name = WorldState.NameOf(Catalog, room);
        if (!room.Built)
        {
            throw new ArgumentException($"{name} is not built.");
        }

        if (!EngineOrderWorld.IsRoom(Archetype(room)) || Archetype(room).Type != type)
        {
            throw new ArgumentException($"{name} cannot {what}.");
        }
    }

    /// <summary>
    /// Moves one unfinished order to <paramref name="place"/> in the rank, 0 the top, and keeps every
    /// other order in its order (<see cref="Simulation.RankOrder"/>). A room answers it at its next
    /// call: the batch in hand finishes first (Decision 2).
    /// </summary>
    internal void RankOrder(OrderId id, int place)
    {
        var order = State.Orders.Find(id)
            ?? throw new ArgumentException($"No order '{id}'.");
        if (order.IsFinished)
        {
            throw new ArgumentException($"Order '{id}' is {order.State}, and only an unfinished order has a rank.");
        }

        var last = State.Orders.Ranked.Count - 1;
        if (place < 0 || place > last)
        {
            throw new ArgumentException($"Order '{id}' can be ranked from 0 to {last}, not {place}.");
        }

        State.Orders.Rank(order, place);
        Snapshot = AfterCommand();
    }

    /// <summary>
    /// Sets the program a facility runs (<see cref="Simulation.SetRoomProgram"/>): one
    /// written for its kind and no other (reactor program spec, Decision 8). Built or not, because setting
    /// one up before the room is finished schedules nothing. It reaches a room at its next call (Decision 9).
    /// </summary>
    internal void SetRoomProgram(ExecutorId room, ProgramId program)
    {
        if (!_facilitiesById.TryGetValue(room, out var facility))
        {
            throw new ArgumentException($"No facility '{room}'.");
        }

        if (facility.Program is null)
        {
            throw new ArgumentException($"'{room}' runs no program.");
        }

        var chosen = RequireProgram(program);
        if (chosen.For != Archetype(facility).Type)
        {
            throw new ArgumentException(
                $"{chosen.Label} is for {RuleText.Kind(chosen.For)}, not for {WorldState.NameOf(Catalog, facility)}.");
        }

        facility.Program = program;
        Snapshot = AfterCommand();
    }

    /// <summary>
    /// Holds an unfinished order (<see cref="Simulation.HoldOrder"/>; Decisions 2 and 9): every room
    /// passes it over from its next call, and a room making a batch for it stops calling the rest of it
    /// (<see cref="LetGoOfBatches"/>), which is the routine a cancel shares. The run in progress finishes and what the batch no longer needs
    /// goes home, so a hold loses nothing. Its deliveries are cut to what they have loaded
    /// (<see cref="CutDeliveries"/>): what is aboard reaches the slot and counts, and what is still in
    /// storage is free again. An order no room has called for yet is held as well, since
    /// holding is one of the three answers Decision 2 gives a room that waits for material; holding one
    /// already held is refused, because it would change nothing the player asked to change. So is a refit whose bot
    /// has left (<see cref="RequireBotNotAway"/>).
    /// </summary>
    internal void HoldOrder(OrderId id)
    {
        var order = Unfinished(id);
        RequireBotNotAway(order, "held");
        if (order.Held)
        {
            throw new ArgumentException($"Order '{id}' is already held.");
        }

        order.Held = true;
        LetGoOfBatches(order, scrapRuns: false);
        CutDeliveries(order.Id);
        Snapshot = AfterCommand();
    }

    /// <summary>
    /// Releases a held order (<see cref="Simulation.ReleaseOrder"/>): its rooms call for it again at
    /// their next call, by its rank, which a release can put above the job a room is on (Decision 2).
    /// </summary>
    internal void ReleaseOrder(OrderId id)
    {
        var order = Unfinished(id);
        if (!order.Held)
        {
            throw new ArgumentException($"Order '{id}' is not held.");
        }

        order.Held = false;
        Snapshot = AfterCommand();
    }

    /// <summary>
    /// Cancels an unfinished order (<see cref="Simulation.CancelOrder"/>; Decision 9), the only way an
    /// order is changed. Its rooms let go of their batches as a hold does (<see cref="LetGoOfBatches"/>), so every material not yet
    /// used goes home; finished goods, a run waiting to be put down among them, go home too (a bot to
    /// the hangar); a factory's run being made stops and becomes Scrap (<see cref="ScrapRun"/>); a
    /// reactor's run finishes. Its deliveries are cut as a hold cuts them, so bulkheads already on the
    /// line still reach their slot and are fitted, and the slot is owed only the rest. A job with nothing left in hand is finished at once, and one with a run
    /// still in hand when that run is put down (<see cref="PutDown"/>). The order leaves the rank now,
    /// and the book keeps it while a haul or a batch still names it.
    /// <para>
    /// Nothing softens it beyond Decision 9: the run being made is not finished as a courtesy, and its
    /// inputs are not given back, because changing your mind is meant to cost something.
    /// </para>
    /// <para>
    /// A refit is cancelled only while its bot is in the hangar (<see cref="RequireBotNotAway"/>), so no batch, haul or run
    /// that has a bot in it is ever let go here.
    /// </para>
    /// </summary>
    internal void CancelOrder(OrderId id)
    {
        var order = Unfinished(id);
        RequireBotNotAway(order, "cancelled");
        LetGoOfBatches(order, scrapRuns: true);
        CutDeliveries(order.Id);
        foreach (var jobId in order.Jobs)
        {
            if (State.Tasks.Task(jobId) is { IsFinished: false, RunActive: false } job)
            {
                job.State = TaskState.Complete;
                job.CompletedAtTick = State.Clock.Tick;
            }
        }

        FinishOrder(order, OrderState.Cancelled);
        Snapshot = AfterCommand();
    }

    /// <summary>
    /// Throws stock out of the main storage for good (<see cref="Simulation.EjectStock"/>; Decision 5).
    /// Any item (the owner, 2026-12-17: a storage full of made goods, with the raw materials gone, left the
    /// player no way out, random play's finding 7), but only free stock: what is present less what a room has
    /// called, or a delivery is sending, and its line has not loaded (<see cref="StorageMath.Free"/>),
    /// since that is already promised to work under way and an eject that took it would leave that
    /// work short with nothing on any card to say why. It touches no other storage: a room's own stock goes home by the
    /// room's rules, never out of the vessel.
    /// </summary>
    internal void EjectStock(ItemId item, long quantity)
    {
        if (Catalog.Item(item) is not { } definition)
        {
            throw new ArgumentException($"There is no item {item}.");
        }

        if (quantity <= 0)
        {
            throw new ArgumentException($"An eject needs a quantity, not {quantity}.");
        }

        var hold = State.Vessel.Hold;
        var free = _storage.Free(hold, item);
        if (quantity > free)
        {
            throw new ArgumentException(
                $"Only {Presentation.ItemQuantity.Short(definition, free)} {definition.Label} is free in storage; "
                + "the rest is called by rooms and not yet loaded.");
        }

        _storage.Withdraw(hold, item, quantity);
        Snapshot = AfterCommand();
    }

    /// <summary>An order a hold, release or cancel may act on: known, and not finished.</summary>
    private Order Unfinished(OrderId id)
    {
        var order = State.Orders.Find(id)
            ?? throw new ArgumentException($"No order '{id}'.");
        if (order.IsFinished)
        {
            throw new ArgumentException($"Order '{id}' is {order.State}; only an unfinished order can be held, released or cancelled.");
        }

        return order;
    }

    /// <summary>
    /// Refuses to stop a refit whose bot has left the hangar for it (bot equipment spec, Decision 9). Let through, it would
    /// leave the bot half way down a line, or in a factory whose job has let go of it, and nothing turns a bot back.
    /// </summary>
    private void RequireBotNotAway(Order order, string done)
    {
        if (State.BotAwayFor(order) is { } bot)
        {
            throw new ArgumentException($"{bot.Name} has left for its refit, which can no longer be {done}.");
        }
    }

    /// <summary>
    /// The one place an order finishes, complete or cancelled: it leaves the rank, and the jobs of any
    /// finished order the book drops past its capacity are forgotten from the task registry. Never
    /// earlier: a job is retired only when its order is, so a long order never loses its first jobs to
    /// the work of other orders. An order a haul still names is not dropped (<see cref="OrderBook.Finish"/>),
    /// and neither is one whose job a room's batch is for, or a changeover is toward: a cancel lets the
    /// changeover finish, and it reads its job's recipe when it does. A complete order emits
    /// <see cref="EventCode.OrderCompleted"/>.
    /// </summary>
    internal void FinishOrder(Order order, OrderState state)
    {
        if (state == OrderState.Complete)
        {
            Emit(EventCategory.Planning, EventCode.OrderCompleted, "order",
                new Dictionary<string, long> { ["order"] = order.Id.Value });
        }

        foreach (var dropped in State.Orders.Finish(order, state, NothingNamesIt))
        {
            foreach (var job in dropped.Jobs)
            {
                State.Tasks.Forget(job);
            }
        }

        bool NothingNamesIt(Order finished)
        {
            foreach (var task in State.Tasks.All)
            {
                if (task.ForOrder == finished.Id)
                {
                    return false;
                }
            }

            foreach (var facility in State.Vessel.Facilities)
            {
                if ((facility.Batch is { } batch && finished.Jobs.Contains(batch.Job))
                    || (facility.SwitchTarget is { } target && finished.Jobs.Contains(target)))
                {
                    return false;
                }
            }

            return true;
        }
    }
}
