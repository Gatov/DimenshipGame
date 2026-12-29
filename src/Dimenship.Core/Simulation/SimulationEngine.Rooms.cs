using Dimenship.Core.Content;
using Dimenship.Core.Orders;
using Dimenship.Core.Production;
using Dimenship.Core.Programs;
using Dimenship.Core.State;

namespace Dimenship.Core.Simulation;

/// <summary>
/// The room programs at work (room programs spec, Decisions 2, 4, 5, 6, 10 and 11): a room calls a
/// batch from storage when it is empty, makes it one run at a time as each run's material lands,
/// and sends home whatever its batch no longer needs. Three phases of the tick, each written here and
/// placed in <see cref="Tick"/>: the call after expeditions and before transport, the room's own step
/// in production's place, and sending home once every room has worked.
/// <para>
/// <b>Every room runs its program, always.</b> A room is a commandable factory or reactor
/// (<see cref="EngineOrderWorld.IsRoom(Content.FacilityArchetype)"/>), with orders or without: one
/// with no order reads <see cref="RoomWait.NoOrders"/> and sends home whatever it holds. The old rules
/// ran a room from a queue of tasks and ran it only in a world with no order; they went, with that
/// switch, in Task 12 of the room programs plan.
/// </para>
/// <para>
/// <b>Everything the kernel does to a room is readable.</b> Each phase leaves the room's
/// <see cref="FacilityInstance.Wait"/> naming why it is not working, whenever it is not, and the
/// utilization window is filled from that same answer, so the share of time a room shows and the cause
/// it names cannot disagree. The kernel never repairs an order, moves a job, or skips a room's first job:
/// a room whose first job lacks material waits and says what is missing (Decision 2).
/// </para>
/// </summary>
public sealed partial class SimulationEngine
{
    /// <summary>
    /// Whether a facility is a room, and so runs its program: a commandable factory or reactor. Built
    /// or not; the phases ask only of built rooms.
    /// </summary>
    private bool IsRoom(FacilityInstance facility) => _resolve.IsRoom(facility);

    /// <summary>Decision 4's <c>room is empty</c>: no batch, and no scrap waiting to be put down.</summary>
    private static bool IsEmpty(FacilityInstance room) => room.Batch is null && room.PendingScrap == 0;

    /// <summary>One turn in a call as decided: a room asked, or an order's delivery (<see cref="OrderSends"/>).</summary>
    private abstract record CallStep;

    /// <summary>An empty room and what its program came to; <paramref name="First"/> is the queued work it had.</summary>
    private sealed record RoomAsked(FacilityInstance Room, RoomDecision Decision, RoomList.First First) : CallStep;

    /// <summary>
    /// The call (facility programs spec, Decisions 1 to 5): every empty room runs its program, and each order's delivery sends what is free on to its slot
    /// (<see cref="Deliver"/>) after its factories have called, so a delivery and a room wanting the same stock
    /// are ranked by their orders. It is decided whole (<see cref="DecideCall"/>) and then made in the same order, so a
    /// reading while paused is this call with nothing made. Launch Pads run theirs last, in declaration order: an
    /// unloading sets nothing in storage aside, so no room's call depends on it. What a room says does, so
    /// <see cref="RoomHelp"/> counts a pad about to unload.
    /// </summary>
    private void CallBatches()
    {
        foreach (var step in DecideCall())
        {
            switch (step)
            {
                case RoomAsked asked:
                    Call(asked);
                    break;
                case OrderSends { Quantity: > 0, Line: { } line } sends:
                    Deliver(sends.Order, line, sends.Quantity);
                    break;
            }
        }

        foreach (var pad in State.Vessel.Facilities)
        {
            if (_calls.Unloads(pad))
            {
                Unload(pad);
            }
        }
    }

    /// <summary>
    /// Makes what one empty room's program came to. A called batch is one haul per
    /// input per run, in the order the runs will be made, on the fastest built line from storage, and one of the bot for a refit;
    /// its stock is set aside at once. A room set up for another recipe
    /// starts its changeover here, the tick of the call, so the kits travel while it re-tools. With nothing
    /// to call the room says why, and keeps the tasks its program made for the others to read (<see cref="ProgramTask"/>). Why is
    /// read here and not while the call is decided, so a factory sees the batch a reactor before it has just called.
    /// <para>
    /// A job its program chose is <b>no order's</b>: one is minted for the batch alone, in the registry
    /// and in no queue, its hauls name no order, and it is forgotten when the batch is let go
    /// (<see cref="SendHome"/>). Giving it to the order that needed it most would tie the goods to an order
    /// again, and a cancel of that order would scrap what three others wait for.
    /// </para>
    /// </summary>
    private void Call(RoomAsked asked)
    {
        var (room, decision, first) = asked;
        Stand(room, decision.Standing);
        Read(room, _waits.Asked(room, decision, first));
        if (decision.Refusal != CallRefusal.None)
        {
            return;
        }

        var recipe = decision.Recipe!;
        var job = decision.Ordered;
        if (job is null)
        {
            job = new TaskInstance
            {
                Id = State.Tasks.Mint(),
                Script = new TaskScript(new Produce(recipe.Id, decision.Lots)),
                ExecutorId = room.Id,
                EnqueuedAtTick = State.Clock.Tick,
            };
            State.Tasks.Add(job);
        }

        var line = HaulLine(State.Vessel.Hold, room.LocalStorage)!;
        var order = State.Orders.Owning(job.Id)?.Id;
        room.Batch = new Batch { Job = job.Id, Lots = decision.Lots };

        // A haul an input a run, so a run's material lands together and the first starts while the rest travels. One a lot
        // would do the same and be hundreds of hauls.
        var shape = _resolve.Shape(room, job.Job);
        for (int left = decision.Lots, run; left > 0; left -= run)
        {
            run = shape.NextRun(left);
            foreach (var input in recipe.Inputs)
            {
                Haul(line, HaulPurpose.Call, input with { Quantity = run * input.Quantity }, State.Vessel.Hold, room.LocalStorage, job.Id, order);
            }
        }

        if (job.Job is Refit refit)
        {
            Send(refit, room, job.Id, order);
        }

        SetUp(room, job, recipe);
    }

    /// <summary>
    /// Sends the bot of a refit to the factory that has just loaded the job (bot equipment spec, Decision 9), and writes that it
    /// is there in the same step: its unit is set aside at once, so left in the hangar by name for one tick it would be a bot
    /// with no stock. It always stands in the hangar until now, since nothing else may take a bot whose refit is ordered.
    /// </summary>
    private void Send(Refit refit, FacilityInstance room, TaskId job, OrderId? order)
    {
        if (State.Bots.Find(refit.Bot) is not { Hangar: { } hangar } bot)
        {
            throw new InvalidOperationException($"'{room.Id}' has loaded the refit of bot {refit.Bot}, which stands in no hangar.");
        }

        Haul(HaulLine(hangar, room.LocalStorage)!, HaulPurpose.Call, new ItemAmount(bot.Kind, Units.MilliPerUnit), hangar, room.LocalStorage, job, order);
        bot.Hangar = null;
        bot.Factory = room.Id;
    }

    /// <summary>The tasks a room's program has just made, in place of all it had (<see cref="FacilityInstance.Standing"/>).</summary>
    private static void Stand(FacilityInstance room, IReadOnlyList<ProgramTask> tasks)
    {
        room.Standing.Clear();
        room.Standing.AddRange(tasks);
    }

    /// <summary>
    /// What each empty room would call as the world stands, for the snapshot: what its program came
    /// to, what it looked for and did not find, and, for a reactor whose source has landed since it was asked, what it
    /// will read once it has called (<see cref="RoomReading"/>).
    /// </summary>
    private IReadOnlyDictionary<ExecutorId, RoomReading> RoomReadings(IReadOnlyList<CallStep> call) =>
        call.OfType<RoomAsked>().ToDictionary(asked => asked.Room.Id, asked => new RoomReading(
            asked.Decision,
            asked is { Decision.Refusal: CallRefusal.None, Room.Wait: RoomWait.MissingMaterial } && _resolve.IsReactor(asked.Room)
                ? _waits.OnceCalled(asked.Room, asked.Decision.Recipe!)
                : null));

    /// <summary>
    /// Reads every room as it stands, after an accepted command and before its snapshot (Task 12, D),
    /// changing nothing but the readings and each empty room's standing tasks. Only a tick set a reading before, so a cancel pressed while
    /// the game was paused left a room reading WORKING beside no jobs and the Scrap of the run it had
    /// just lost, and an order placed then left NO ORDERS beside the job, until time ran again.
    /// <para>
    /// It answers the call it read them by, which the snapshot reads too: no reading changes what a room would call.
    /// </para>
    /// <para>
    /// The rooms are read at the tick's own two moments and in its order: every empty room as the next call asks it
    /// (<see cref="DecideCall"/>, decided and not made), and then every room as having stood. So a room asked later
    /// reads what the ones before it answered the call. A room the call would serve keeps what it was told when asked: its
    /// call may give up a changeover that still stands in the state.
    /// </para>
    /// <para>
    /// The call is decided once more before that, to drop or take up each room's standing tasks as the changed program or
    /// order has it. Read by the same one, a room asked early answered a job that the same command had just taken off
    /// a later one. The task a room is about to load stands with the rest: only the call that makes the batch takes it off, and
    /// without it a paused player is told that parts are lacked which the next tick begins, and that their metal is free.
    /// </para>
    /// <para>
    /// No time share is counted: utilization is recorded once a tick, after the room's step, which sets
    /// every room's reading again before it is counted, so a reading made here never reaches a share or
    /// moves the simulation.
    /// </para>
    /// </summary>
    private IReadOnlyList<CallStep> ReadRooms()
    {
        foreach (var asked in DecideCall().OfType<RoomAsked>())
        {
            Stand(asked.Room, asked.Decision.Made);
        }

        var call = DecideCall();
        var served = new HashSet<ExecutorId>();
        foreach (var (room, decision, first) in call.OfType<RoomAsked>())
        {
            Read(room, _waits.Asked(room, decision, first));
            if (decision.Refusal == CallRefusal.None)
            {
                served.Add(room.Id);
            }
        }

        foreach (var room in State.Vessel.Facilities)
        {
            if (room.Built && IsRoom(room) && !served.Contains(room.Id))
            {
                Read(room, _waits.Stood(room));
            }
        }

        return call;
    }

    /// <summary>
    /// Decides the next call whole and in order, changing nothing: what each empty room would call, and what each order's delivery
    /// would send, beside what the rooms and deliveries before it would take and make (<see cref="CallTally"/>).
    /// <see cref="CallBatches"/> makes what it comes to; <see cref="ReadRooms"/> and <see cref="RoomReadings"/> read the
    /// rooms by it and <see cref="DeliveryReadings"/> the deliveries, so what they say a room would call or an order
    /// would send is what the call does.
    /// <para>
    /// Reactors first, because no factory makes anything a reactor loads and what a factory says it waits for then reads
    /// what they are doing now; then factories. Within each, those with queued work by their orders' rank, so of two
    /// wanting the last kit the higher-ranked order's gets all of it, and then the rest; equals go in declaration order.
    /// </para>
    /// </summary>
    private IReadOnlyList<CallStep> DecideCall()
    {
        var firsts = RoomList.Of(State);
        var tally = new CallTally();
        var call = new List<CallStep>();
        foreach (var reactors in new[] { true, false })
        {
            foreach (var order in State.Orders.Ranked)
            {
                Ask(reactors, order);
                if (!reactors && DeliveryToSend(order, tally) is { } sends)
                {
                    call.Add(sends);
                    if (sends is { Quantity: > 0, Line: { } line })
                    {
                        tally.Send(line.To, order.Goal.Item, sends.Quantity);
                    }
                }
            }

            Ask(reactors, null);
        }

        return call;

        void Ask(bool reactors, Order? order)
        {
            foreach (var facility in State.Vessel.Facilities)
            {
                if (facility.Built && IsRoom(facility) && _resolve.IsReactor(facility) == reactors && IsEmpty(facility)
                    && firsts.GetValueOrDefault(facility.Id) is var first && first.Order == order)
                {
                    var decision = _calls.Decide(facility, first.Job, tally);
                    call.Add(new RoomAsked(facility, decision, first));
                    tally.Call(facility, decision);
                }
            }
        }
    }

    /// <summary>
    /// The snapshot an accepted command leaves: every room read as it then is (<see cref="ReadRooms"/>),
    /// then the snapshot built. Every command method ends with it, and <see cref="Execute"/>'s net too.
    /// </summary>
    private WorldSnapshot AfterCommand() => BuildSnapshot(ReadRooms());

    /// <summary>
    /// Sets a room up for the recipe of the job it has just called for. A room already set up for it
    /// starts at once; one set up for another starts its changeover now, so the kits travel while it
    /// re-tools.
    /// <para>
    /// A hold or a cancel can let a batch go while its changeover is under way (Decision 9), and the
    /// changeover goes on, since a room half re-tooled is a fact. A call that finds one under way toward
    /// the same recipe takes it over and does not start it again, or a hold released a few ticks later
    /// would charge the full 60 ticks twice. One toward another recipe is given up for the call's: back
    /// toward the recipe the room is still set up for costs nothing, because <see cref="FacilityInstance.Configured"/>
    /// moves only when a changeover ends, and toward a third starts afresh.
    /// </para>
    /// </summary>
    private void SetUp(FacilityInstance room, TaskInstance job, SchematicDefinition schematic)
    {
        if (_waits.TakesOverChangeover(room, schematic))
        {
            room.SwitchTarget = job.Id;
            return;
        }

        if (_waits.NeedsChangeover(room, schematic))
        {
            room.SwitchOverRemaining = SwitchOverTicks(room);
            room.SwitchTarget = job.Id;
            return;
        }

        room.SwitchOverRemaining = 0;
        room.SwitchTarget = null;
        room.Configured = schematic.Id;
    }

    /// <summary>
    /// Every room making a batch for one of <paramref name="order"/>'s jobs stops calling the rest of it
    /// (Decision 9's hold and cancel share this): the batch drops to the lots started, those of the run in
    /// progress included, and each of its calls is cut to what it has loaded (<see cref="CutCalls"/>).
    /// A cancel then scraps a factory's run being made (<see cref="ScrapRun"/>). A batch with no run left
    /// in hand is let go at once, so the room is empty from the next call and never reads as waiting
    /// for a delivery it no longer wants; one with a run in hand is let go when that run is down, as
    /// any batch is.
    /// <para>
    /// Nothing is moved here. Sending home takes it from there by its one rule, since what the batch no
    /// longer needs is everything not used by a run started: kits in the room, and cargo still on the
    /// line once it lands.
    /// </para>
    /// </summary>
    private void LetGoOfBatches(Order order, bool scrapRuns)
    {
        foreach (var room in State.Vessel.Facilities)
        {
            if (room.Batch is not { } batch || !order.Jobs.Contains(batch.Job))
            {
                continue;
            }

            batch.Lots = batch.StartedLots;
            CutCalls(batch.Job);
            if (scrapRuns)
            {
                ScrapRun(room);
            }

            if (CurrentOf(room) is not { RunActive: true })
            {
                room.Batch = null;
            }
        }
    }

    /// <summary>
    /// Stops a factory's run being made and turns its inputs into Scrap of their weight, waiting in the
    /// room until it can be put down (Decision 9). Only a factory's run: a reactor's product is a raw
    /// material storage always takes, so it finishes; and a run already made and waiting to be put down
    /// is finished goods, not work in progress, so it stays. A vessel whose content names no Scrap item
    /// has nothing to turn the run into, and the run finishes too rather than its inputs vanishing.
    /// The energy the run drew is spent.
    /// </summary>
    private void ScrapRun(FacilityInstance room)
    {
        if (Archetype(room).Type != FacilityType.Factory
            || Catalog.Scrap is null
            || CurrentOf(room) is not { RunActive: true, RunAwaitingDeposit: false } run)
        {
            return;
        }

        foreach (var input in JobRecipe.Of(Catalog, run.Job).Inputs)
        {
            room.PendingScrap += Catalog.Item(input.Item)!.WeightOf(run.RunLots * input.Quantity);
        }

        run.DropRun();
        room.Current = null;
    }

    /// <summary>
    /// Puts the Scrap a cancel left in a room down in it, when it fits with every cargo aboard counted,
    /// for the room to send home by its ordinary rule (Decision 9: Scrap travels through storage). Until
    /// it fits the room is not empty and calls nothing. Null while it does not fit.
    /// </summary>
    private RoomWait? PutDownScrap(FacilityInstance room)
    {
        var scrap = new ItemAmount(Catalog.Scrap!.Value, room.PendingScrap);
        if (_storage.Fits(room.LocalStorage, new[] { scrap }, countAboard: true))
        {
            _storage.Deposit(room.LocalStorage, scrap.Item, scrap.Quantity);
            room.PendingScrap = 0;
            return RoomWait.GoodsLeaving;
        }

        return null;
    }

    /// <summary>
    /// A room's own step, in production's place: a changeover counts down; Scrap a cancel left is put
    /// down (<see cref="PutDownScrap"/>); a run whose output would not fit tries again to put it down; a run in progress works; and otherwise the next run of its batch
    /// starts once all it takes is in the room, not counting what is already sent home, and, for the batch's first, once the
    /// computer has the micro-cores for it (<see cref="MayStart"/>), and is worked the same tick. It answers the wait only the step can know, since a run that
    /// finished or had no power leaves nothing in the state to know it by, or null when it did nothing and why is read
    /// off the room as it stands (<see cref="RoomWaits.Stood"/>).
    /// </summary>
    private RoomWait? StepRoom(FacilityInstance room)
    {
        if (room.SwitchOverRemaining > 0)
        {
            room.SwitchOverRemaining--;
            if (room.SwitchOverRemaining == 0)
            {
                if (room.SwitchTarget is { } target && State.Tasks.Task(target) is { } job)
                {
                    room.Configured = JobRecipe.SetupOf(job.Job);
                }

                room.SwitchTarget = null;
            }

            // With no batch it holds nothing up, and the room reads why it called nothing (RoomWaits.Stood).
            return room.Batch is null ? null : RoomWait.ChangingOver;
        }

        if (room.PendingScrap > 0)
        {
            return PutDownScrap(room);
        }

        if (CurrentOf(room) is { RunAwaitingDeposit: true } holding)
        {
            return PutDown(room, holding) ? RoomWait.None : RoomWait.StorageFull;
        }

        if (CurrentOf(room) is { RunActive: true } running)
        {
            return WorkRun(room, running);
        }

        room.Current = null;
        if (room.Batch is not { Unstarted: > 0 } batch || State.Tasks.Task(batch.Job) is not { } next)
        {
            return null;
        }

        var lots = _resolve.Shape(room, next.Job).NextRun(batch.Unstarted);
        if (!IsInRoom(room, next, lots))
        {
            return null;
        }

        if (!MayStart(room, batch))
        {
            // What a cancel left here may be enough for the run and still go home as this tick ends. A place in the line got with
            // that would be held with nothing to run, and nobody behind it could start, so the batch asks again with its own.
            if (!IsInRoom(room, next, lots, staying: true))
            {
                batch.AskedAtTick = null;
                return null;
            }

            PostponeTask(room.Id, next, PostponeReason.ComputeDeferred, EventCategory.Production);
            return RoomWait.NoCores;
        }

        return StartRun(room, next, batch, lots);
    }

    /// <summary>
    /// Whether the inputs of a run of so many lots are all in the room, and the bot of a refit whole, not counting what is already on its way home,
    /// nor, for what is <paramref name="staying"/>, what this tick will send there as it ends.
    /// </summary>
    private bool IsInRoom(FacilityInstance room, TaskInstance job, int lots, bool staying = false)
    {
        long Here(ItemId item) =>
            Available(room.LocalStorage, item) - _storage.Leaving(room.LocalStorage, item) - (staying ? _storage.ToSendHome(room, item) : 0);

        if (JobRecipe.Bot(job.Job) is { } bot && Here(bot) < Units.MilliPerUnit)
        {
            return false;
        }

        foreach (var input in JobRecipe.Of(Catalog, job.Job).Inputs)
        {
            if (Here(input.Item) < lots * input.Quantity)
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// Starts a run of so many lots of a room's job from what is in the room, and works it this tick. The first run of
    /// an order's job is the one event a job's start writes; a batch no order owns writes none, here
    /// or when it is made, because it is no job the player gave anyone and one would come every few minutes.
    /// </summary>
    private RoomWait? StartRun(FacilityInstance room, TaskInstance job, Batch batch, int lots)
    {
        foreach (var input in JobRecipe.Of(Catalog, job.Job).Inputs)
        {
            _storage.Withdraw(room.LocalStorage, input.Item, lots * input.Quantity);
        }

        if (JobRecipe.Bot(job.Job) is { } bot)
        {
            _storage.Withdraw(room.LocalStorage, bot, Units.MilliPerUnit);
        }

        room.Current = job.Id;
        job.BeginRun(lots);
        job.RecordAttempt(State.Clock.Tick, TaskAttemptOutcome.Started, null);
        batch.StartedLots += lots;
        batch.AskedAtTick = null;

        if (job.FirstStartedAtTick is null)
        {
            job.FirstStartedAtTick = State.Clock.Tick;
            if (State.Orders.Owning(job.Id) is not null)
            {
                Emit(EventCategory.Production, EventCode.JobStarted, room.Id.Value, new Dictionary<string, long>
                {
                    ["task"] = job.Id.Value,
                    ["amount"] = (job.Lots ?? 0) * JobRecipe.Of(Catalog, job.Job).Output.Quantity,
                });
            }
        }

        return WorkRun(room, job);
    }

    /// <summary>
    /// One tick of a room's run, powered by the same rule as every run (<see cref="PowerRefused"/>), and
    /// its output put down when its last tick is done.
    /// </summary>
    private RoomWait? WorkRun(FacilityInstance room, TaskInstance job)
    {
        var shape = _resolve.Shape(room, job.Job);
        var charge = RunCharge(shape, job);
        if (PowerRefused(job, charge) is not null)
        {
            _starvedThisTick = true;
            PostponeTask(room.Id, job, PostponeReason.InsufficientEnergy, EventCategory.Power);
            return RoomWait.NoPower;
        }

        Work(room, job, charge);
        return !RunIsWorked(shape, job) || PutDown(room, job) ? RoomWait.None : RoomWait.StorageFull;
    }

    /// <summary>
    /// Puts a finished run's output down in the room, when it fits with every cargo aboard counted, and
    /// finishes the job with its last run. The call kept room for one output, so this fits in play;
    /// until it does, the room waits on a full room. A job is never retired: it is forgotten only with
    /// its order (<see cref="OrderBook"/>).
    /// </summary>
    private bool PutDown(FacilityInstance room, TaskInstance job)
    {
        var output = JobRecipe.Made(Catalog, job);
        if (!_storage.Fits(room.LocalStorage, new[] { output }, countAboard: true))
        {
            job.RunAwaitingDeposit = true;
            PostponeTask(room.Id, job, PostponeReason.DestinationFull, EventCategory.Production);
            return false;
        }

        _storage.Deposit(room.LocalStorage, output.Item, output.Quantity);
        if (job.Job is Assemble { Design: var design })
        {
            // The unit is made, whatever becomes of its order, and it is stock from here on: who it is goes with it.
            State.Bots.Homebound.Add(new Homebound(_orders.HangarFor(output.Item)!.Value, output.Item, design, null));
        }
        else if (job.Job is Refit refit)
        {
            Refitted(room, refit);
        }

        job.PutDownRun();
        job.RecordAttempt(State.Clock.Tick, TaskAttemptOutcome.RunCompleted, null);
        room.Current = null;

        if (job.Lots is { } lots && job.LotsDone >= lots)
        {
            job.State = TaskState.Complete;
            job.CompletedAtTick = State.Clock.Tick;
            job.RecordAttempt(State.Clock.Tick, TaskAttemptOutcome.Completed, null);
            if (State.Orders.Owning(job.Id) is not null)
            {
                Emit(EventCategory.Production, EventCode.JobFinished, room.Id.Value,
                    new Dictionary<string, long> { ["task"] = job.Id.Value });
            }
        }
        else if (State.Orders.Owning(job.Id) is { State: OrderState.Cancelled })
        {
            // The run a cancel let finish (Decision 9) was the job's last. Quietly: JobFinished says a
            // job was made in full, and a cancelled one only stopped.
            job.State = TaskState.Complete;
            job.CompletedAtTick = State.Clock.Tick;
        }

        return true;
    }

    /// <summary>
    /// Changes a bot whose refit has just been put down (bot equipment spec, Decision 9), at once and whole: its build, the
    /// program it keeps, what came out of it, and that its unit is on the way home to it. What came out leaves as Scrap as
    /// heavy as the material it was built from, by the way a cancelled run's does (<see cref="PutDownScrap"/>); a vessel whose
    /// content names no Scrap has nothing to turn it into.
    /// </summary>
    private void Refitted(FacilityInstance room, Refit refit)
    {
        var bot = State.Bots.Find(refit.Bot) ?? throw new InvalidOperationException($"'{room.Id}' has refitted bot {refit.Bot}, which is not on the roster.");
        bot.Build = refit.To;
        bot.Program = State.ProgramToKeep(Catalog, refit.To, bot.Program);
        State.Bots.Homebound.Add(new Homebound(_orders.HangarFor(bot.Kind)!.Value, bot.Kind, null, bot.Id));
        room.PendingScrap += JobRecipe.ScrapOf(Catalog, refit);
    }

    /// <summary>
    /// Sends home what each room no longer needs (Decision 5, rule 2), then lets go of a batch whose
    /// runs are all made. Per item, in the room's stock order: what is in the room and not already
    /// leaving, plus what is on its way in, less what the batch's runs not yet started still need,
    /// never more than what is in the room and not already leaving. A bot goes to its hangar and
    /// everything else to storage, each on the fastest built line, carrying the batch's job and order
    /// so a bot's arrival counts as its order's delivery.
    /// <para>
    /// A batch the room's own program chose is no order's, and its job is forgotten here, as the batch is let go:
    /// nothing else names it, and a registry that kept one for every load of metal would grow without end.
    /// Its returns name no job, because they are still on their way when it goes.
    /// </para>
    /// </summary>
    private void SendHome()
    {
        foreach (var room in State.Vessel.Facilities)
        {
            if (!room.Built || !IsRoom(room))
            {
                continue;
            }

            var buffer = room.LocalStorage;
            var batch = room.Batch;
            var order = batch is null ? null : State.Orders.Owning(batch.Job);

            foreach (var stored in State.Vessel.Storages.First(s => s.Id == buffer).Stock.ToList())
            {
                var send = _storage.ToSendHome(room, stored.Item);
                var home = _orders.HangarFor(stored.Item) ?? State.Vessel.Hold;
                if (send > 0 && HaulLine(buffer, home) is { } line)
                {
                    Haul(line, HaulPurpose.Return, new ItemAmount(stored.Item, send), buffer, home, order is null ? null : batch?.Job, order?.Id);
                }
            }

            if (batch is not null && batch.Unstarted <= 0
                && CurrentOf(room) is not { RunActive: true })
            {
                room.Batch = null;
                if (order is null)
                {
                    State.Tasks.Forget(batch.Job);
                }
            }
        }
    }

    /// <summary>
    /// Completes every unfinished order whose work is done (Decisions 1 and 7): its jobs finished, no
    /// room's batch for them, and no haul still carrying for it. A storage order with jobs is then done,
    /// its goods home; one with none, which planning left for mined or passively made material, is done
    /// once storage's unbooked stock covers its goal: what another task holds is not this order's to count. An order
    /// delivering elsewhere is done once what has arrived there covers its goal.
    /// </summary>
    private void CompleteOrders()
    {
        foreach (var order in State.Orders.Ranked.ToList())
        {
            if (IsDone(order))
            {
                FinishOrder(order, OrderState.Complete);
            }
        }
    }

    private bool IsDone(Order order)
    {
        foreach (var id in order.Jobs)
        {
            if (State.Tasks.Task(id) is { IsFinished: false })
            {
                return false;
            }
        }

        foreach (var room in State.Vessel.Facilities)
        {
            if (room.Batch is { } batch && order.Jobs.Contains(batch.Job))
            {
                return false;
            }
        }

        foreach (var task in State.Tasks.All)
        {
            if (!task.IsFinished && task.ForOrder == order.Id)
            {
                return false;
            }
        }

        return DeliversTo(order) is null
            ? order.Jobs.Count > 0 || _orders.Unbooked(order.Goal.Item) >= order.Goal.Quantity
            : order.Delivered >= order.Goal.Quantity;
    }

    /// <summary>
    /// Writes what a room reads (<see cref="RoomWaits"/>, or its own step) to it, with the status and reason nearest to it
    /// (<see cref="RoomWaitTable"/>): the one place either is written for a room. A room waiting for a delivery or for
    /// goods to leave is stopped for no reason a postponement names, so its status is AllQueuedTasksBlocked with none.
    /// Nothing reads that status by its reason: the card reads the room's wait (<c>ExecutorCondition</c>) and utilization
    /// counts it by its wait (<see cref="UtilizationWindow.CategoryOf(RoomWait)"/>).
    /// </summary>
    private void Read(FacilityInstance room, RoomSays says)
    {
        var row = RoomWaitTable.Of(says.Wait);
        room.Wait = says.Wait;
        room.Missing = says.Missing;
        room.SomebodyIsMakingIt = says.HelpComing;
        room.BlockReason = row.Reason;
        room.Status = row.Category switch
        {
            UtilizationCategory.Working => ExecutorStatus.RunningTask,
            UtilizationCategory.Idle => ExecutorStatus.NoTasksQueued,
            UtilizationCategory.SwitchingOver => ExecutorStatus.SwitchingOver,
            _ => ExecutorStatus.AllQueuedTasksBlocked,
        };
    }
}
