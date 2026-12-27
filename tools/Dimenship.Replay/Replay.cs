using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Dimenship.Core.Content;
using Dimenship.Core.Orders;
using Dimenship.Core.Presentation;
using Dimenship.Core.Programs;
using Dimenship.Core.Production;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.Core.State.Save;

namespace Dimenship.Replay;

/// <summary>What became of one scripted demand, or one order a controller placed.</summary>
/// <param name="PlacedAtTick">Null when planning or placing refused it.</param>
/// <param name="Refusal">The kernel's sentence when it was refused; null when it was placed.</param>
/// <param name="Shortfall">
/// What the plan lacked and nobody was making, summed over what it takes (tasks book their material spec,
/// Decision 8). The order is placed all the same, and its room waits for the material and says so.
/// </param>
/// <param name="ReadyAtTick">
/// The tick the order completed, or null when it had not by the end of the run. A storage order the
/// hold covered in full is complete the tick it was placed.
/// </param>
public sealed record DemandOutcome(
    ScriptedDemand Demand,
    long? PlacedAtTick,
    string? Refusal,
    long Shortfall,
    long? ReadyAtTick)
{
    /// <summary>Ticks from placing to completion, or null when either has not happened.</summary>
    public long? Readiness => ReadyAtTick - PlacedAtTick;

    /// <summary>
    /// The goal this demand delivered by the end of the run: all of it once its order is complete,
    /// and nothing before. An order completes only when its whole goal is where it was sent, so an
    /// order half done has delivered nothing it promised.
    /// </summary>
    public long Delivered => ReadyAtTick is null ? 0 : Demand.Goal.Quantity;
}

/// <summary>
/// One part of a demand's order still open when the run ended, as the engine last showed it: a job
/// with runs left in its room (<paramref name="Job"/> and <paramref name="Room"/> set), or the order's
/// delivery to a slot or the hangar (both null). <paramref name="State"/> is what the room or the
/// order said: the room's wait while the job is the room's own, what it lacks and whether anybody is
/// making that, and otherwise that the job waits its turn, or that the order is held. This is the
/// table that explains a "not ready", in the words the player would read.
/// </summary>
public sealed record UnfinishedTask(
    string Demand, TaskId? Job, ExecutorId? Room, string Work, string State);

/// <summary>
/// What became of one scripted command. <paramref name="Refusal"/> is null when the kernel
/// accepted it, and otherwise the kernel's sentence, or the harness's when the demand it named had
/// no order to act on.
/// </summary>
public sealed record CommandOutcome(ScriptedCommand Command, string? Refusal)
{
    public bool Accepted => Refusal is null;
}

/// <summary>Mean and peak of one reading, sampled once per tick.</summary>
public sealed record Reading(string Subject, long Mean, long Peak);

/// <summary>
/// The changeovers one facility made and the ticks it spent making them, read off its status each
/// tick: a run of switching ticks is one changeover. A changeover a call gave up for a third recipe
/// and started again is one run of ticks and so counts once (room programs spec, Decision 2).
/// </summary>
public sealed record Changeovers(ExecutorId Facility, long Count, long Ticks);

/// <summary>
/// One facility's ticks over the whole run, by the same categories as its utilization window,
/// counted only while it was built: a room's from its wait (<see cref="UtilizationWindow.CategoryOf(RoomWait)"/>),
/// which is what fills its window, and anything else's from its status.
/// </summary>
public sealed record FacilityTime(ExecutorId Facility, IReadOnlyList<long> TicksByCategory);

/// <summary>
/// The commands of one kind a controller issued (E2), counted rather than listed: a replenishment
/// controller can issue hundreds, and the report is for comparing policies, not replaying them.
/// </summary>
public sealed record ControllerCommands(string Kind, int Accepted, int Refused);

/// <summary>How much of one item the vessel's storages hold when the run ends.</summary>
public sealed record EndStock(ItemId Item, long Amount);

/// <summary>
/// An amount of one item that left or reached the vessel at a tick: an accepted eject, or a trip's
/// yield landing in its pad's hold. Kept with its tick so the report can count it up to any tick,
/// because a run goes on past its last slot to its <c>endTick</c> and whatever it did then is no part
/// of what finishing took (task 9 review, Important 1).
/// </summary>
public sealed record Flow(long Tick, ItemId Item, long Quantity);

/// <summary>
/// Everything a replay measured. Integers only, ratios in permille, and every list in the
/// declaration order of the content or script it came from.
/// <para>
/// <see cref="Built"/> is the script's build order with the tick each facility was finished, null
/// when it was not by the end of the run, and empty when the script names no build order. It is
/// the unfinished vessel's measure (spec, "How we know it works"): when each facility of one first
/// choice is finished, under one way of playing.
/// </para>
/// <para>
/// <see cref="Ejected"/> is every accepted eject, scripted or the controller's, and <see cref="Mined"/>
/// every trip's yield as it landed in its pad's hold, each in the order it happened.
/// </para>
/// </summary>
public sealed record ReplayResult(
    string Scenario,
    string ContentVersion,
    string Policy,
    long EndTick,
    ProgramId? Program,
    int? Batch,
    IReadOnlyList<(ExecutorId Facility, string Program)> Programs,
    int Interventions,
    int Assignments,
    IReadOnlyList<DemandOutcome> Demands,
    IReadOnlyList<CommandOutcome> Commands,
    IReadOnlyList<DemandOutcome> ControllerOrders,
    IReadOnlyList<ControllerCommands> ControllerCommands,
    IReadOnlyList<EndStock> EndStock,
    IReadOnlyList<Reading> MaterialTiedUp,
    IReadOnlyList<Reading> SpaceTiedUp,
    IReadOnlyList<Changeovers> Changeovers,
    IReadOnlyList<FacilityTime> FacilityTime,
    IReadOnlyList<UnfinishedTask> Unfinished,
    IReadOnlyList<(ExecutorId Facility, long? Tick)> Built,
    IReadOnlyList<Flow> Ejected,
    IReadOnlyList<Flow> Mined,
    string FinalStateSha256);

/// <summary>
/// Runs a script against a fresh campaign and integrates the scheduling design's §7 metrics, under
/// the room programs (<c>docs/superpowers/specs/2026-12-16-room-programs-design.md</c>).
/// <para>
/// Demands go through the path the player's order takes: <see cref="SimulationEngine.PlanOrder"/>,
/// then <see cref="PlaceOrder"/> through <see cref="SimulationEngine.Execute"/>. The plan is placed
/// as planned, the tick it was planned, so a harness number and a played session cannot diverge on
/// how an order was made. Every room runs its program, and nothing else makes work.
/// </para>
/// <para>
/// The engine is stepped one tick at a time, because completions have to be caught as they happen.
/// The journal retires into a bounded window, so reading it at the end of a long run would find most
/// of the run gone. Events are drained after every tick against
/// <see cref="WorldSnapshot.TotalEventsEmitted"/>. A tick that emitted more than the journal holds
/// throws rather than reporting from a partial record.
/// </para>
/// <para>
/// No wall clock is read and nothing is random, so one script on one content tree gives one
/// report. The report ends with a hash of the final save, which catches a divergence in state that
/// none of the metrics shows.
/// </para>
/// <para>
/// Every change goes through <see cref="SimulationEngine.Execute"/>, the command surface (C0): the
/// script's room settings, a demand's order, every scripted command, and everything a controller does.
/// </para>
/// <para>
/// The controller (E2) decides once per tick, after that tick's scripted demands and commands and
/// before the engine advances, so it sees what the script just did. With none given, the run is
/// <see cref="QueueOrder"/>, which decides nothing.
/// </para>
/// </summary>
public static class Replay
{
    public static ReplayResult Run(
        ContentCatalog catalog, Scenario scenario, ReplayScript script, IController? controller = null)
    {
        controller ??= new QueueOrder();
        if (scenario.Id != script.Scenario)
        {
            throw new ArgumentException(
                $"The script runs '{script.Scenario}', not '{scenario.Id}'.", nameof(scenario));
        }

        if (script.ReadyHull)
        {
            scenario = scenario.WithReadyHull();
        }

        if (script.Stock is { } stock)
        {
            scenario = scenario.WithHoldStock(stock);
        }

        var engine = SimulationEngine.NewGame(catalog, scenario);
        SetRooms(engine, script, catalog);
        var run = new Accumulators(engine, catalog, script.BuildOrder);
        var context = new ControllerContext(run, catalog, scenario, script.BuildOrder);

        for (var now = 0L; ; now++)
        {
            foreach (var demand in script.Demands)
            {
                if (demand.Tick == now)
                {
                    run.Apply(demand);
                }
            }

            foreach (var command in script.Commands)
            {
                if (command.Tick == now)
                {
                    run.Apply(command);
                }
            }

            controller.Decide(context);
            run.Drain();

            if (now == script.EndTick)
            {
                break;
            }

            engine.Advance(1);
            run.Drain();
            run.Sample();
        }

        var save = WorldSave.Write(catalog, engine.State);
        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(save))).ToLowerInvariant();

        return new ReplayResult(
            scenario.Id,
            catalog.ContentVersion,
            controller.Name,
            script.EndTick,
            script.Program,
            script.Batch,
            script.Programs ?? Array.Empty<(ExecutorId, string)>(),
            run.Interventions,
            run.Assignments,
            script.Demands.Select(run.Outcome).ToList(),
            run.CommandOutcomes,
            run.Orders.Select(run.Outcome).ToList(),
            run.ControllerCommandCounts(),
            run.Stock(catalog),
            run.Material(catalog),
            run.Space(),
            run.ChangeoverReadings(),
            run.Time(),
            run.Unfinished(script.Demands.Concat(run.Orders)),
            run.Built,
            run.Ejected,
            run.Mined,
            hash);
    }

    /// <summary>
    /// The script's <see cref="ReplayScript.Program"/>, <see cref="ReplayScript.Programs"/> and <see cref="ReplayScript.Batch"/>, set in declaration
    /// order before the first demand on every room, built or not, so a slot built later runs them too: the program
    /// on the rooms of the kind it is for, a facility's own over it, a program the tool holds written once, and the batch by writing, once for each program factories run, a copy
    /// that takes that much queued work at a time. The parser has already checked both, so a refusal here is the
    /// harness's bug, and reporting it as a refusal would hide it.
    /// </summary>
    private static void SetRooms(SimulationEngine engine, ReplayScript script, ContentCatalog catalog)
    {
        var copies = new Dictionary<ProgramId, ProgramId>();
        var held = new Dictionary<string, ProgramId>(StringComparer.Ordinal);
        foreach (var executor in engine.Snapshot.Executors)
        {
            if (executor.Room is not { } room)
            {
                continue;
            }

            var program = script.Program is { } chosen && catalog.Program(chosen)!.For == executor.Type ? chosen : room.Program;
            if (script.Programs?.FirstOrDefault(p => p.Facility == executor.Id).Program is { } name)
            {
                program = ScriptPrograms.Named(name) is { } written ? Held(name, written) : new ProgramId(name);
            }

            if (script.Batch is { } batch && executor.Type == FacilityType.Factory)
            {
                if (!copies.TryGetValue(program, out var copy))
                {
                    var own = engine.Snapshot.Program(program)!;
                    var rules = own.Rules.Select(r => r with { Body = TakingOrdered(r.Body, batch) }).ToList();
                    copies[program] = copy = Must(engine, new AddProgram(own.For, $"{own.Label} by {batch}", rules)).Program!.Value;
                }

                program = copy;
            }

            if (program != room.Program)
            {
                Must(engine, new SetRoomProgram(executor.Id, program));
            }
        }

        ProgramId Held(string name, FacilityProgram written)
        {
            if (!held.TryGetValue(name, out var id))
            {
                held[name] = id = Must(engine, new AddProgram(written.For, written.Label, written.Rules)).Program!.Value;
            }

            return id;
        }
    }

    private static CommandAccepted Must(SimulationEngine engine, Command command) => engine.Execute(command) switch
    {
        CommandAccepted accepted => accepted,
        CommandRefused refused => throw new InvalidOperationException($"The script's room setting was refused: {refused.Reason}"),
        _ => throw new InvalidOperationException("A command was neither accepted nor refused."),
    };

    /// <summary>The steps with every <c>job = next queued work</c> taking <paramref name="batches"/> full runs at a time.</summary>
    private static IReadOnlyList<RuleStep> TakingOrdered(IReadOnlyList<RuleStep> steps, int batches) =>
        steps.Select(step => step switch
        {
            TakeOrderedWork => new TakeOrderedWork(JobSize.FullRuns(batches)),
            Branch branch => branch with
            {
                Then = TakingOrdered(branch.Then, batches),
                Else = branch.Else is { } other ? TakingOrdered(other, batches) : null,
            },
            _ => step,
        }).ToList();

    /// <summary>The accumulators for one run. Dictionaries are lookups only; every list written out
    /// is rebuilt in declaration order from the catalog or the snapshot, or kept in the order it
    /// happened.</summary>
    internal sealed class Accumulators
    {
        private readonly SimulationEngine _engine;
        private readonly ContentCatalog _catalog;
        private readonly Dictionary<string, DemandState> _demands = new(StringComparer.Ordinal);
        private readonly Dictionary<OrderId, DemandState> _byOrder = new();
        private readonly Dictionary<ItemId, (long Sum, long Peak)> _material = new();
        private readonly Dictionary<StorageId, (long Sum, long Peak)> _space = new();
        private readonly Dictionary<ExecutorId, long> _changeovers = new();
        private readonly HashSet<ExecutorId> _switching = new();
        private readonly Dictionary<ExecutorId, long[]> _time = new();
        private readonly int _categories = Enum.GetValues<UtilizationCategory>().Length;
        private readonly List<KnownOrder> _known = new();
        private readonly List<(string Kind, int Accepted, int Refused)> _controllerCommands = new();
        private readonly List<(ExecutorId Facility, long? Tick)> _built;
        private long _seen;
        private long _samples;

        public Accumulators(SimulationEngine engine, ContentCatalog catalog, IReadOnlyList<ExecutorId> buildOrder)
        {
            _engine = engine;
            _catalog = catalog;
            _seen = engine.Snapshot.TotalEventsEmitted;
            _built = buildOrder.Select(f => (f, (long?)null)).ToList();
        }

        /// <summary>
        /// The build order, each with the tick its <see cref="EventCode.FacilityBuilt"/> was emitted,
        /// caught as events drain because a commissioning is in the journal only for a while.
        /// </summary>
        public IReadOnlyList<(ExecutorId Facility, long? Tick)> Built => _built;

        public int Interventions { get; private set; }

        /// <summary>Every accepted eject, in the order made.</summary>
        public List<Flow> Ejected { get; } = new();

        /// <summary>Every trip's yield, as it landed.</summary>
        public List<Flow> Mined { get; } = new();

        private void Record(Command command, CommandResult result)
        {
            if (command is EjectStock eject && result is not CommandRefused)
            {
                Ejected.Add(new Flow(_engine.Snapshot.Tick, eject.Item, eject.Quantity));
            }
        }

        /// <summary>Room picks that moved a job off the room the planner chose (E3). Each is also an
        /// intervention, because a player picking a room has made a decision.</summary>
        public int Assignments { get; private set; }

        public SimulationEngine Engine => _engine;

        /// <summary>Every order a demand or the controller placed, in placing order.</summary>
        public IReadOnlyList<KnownOrder> Known => _known;

        /// <summary>The controller's orders, in the order it placed them, placed or refused.</summary>
        public List<ScriptedDemand> Orders { get; } = new();

        public List<CommandOutcome> CommandOutcomes { get; } = new();

        public void Apply(ScriptedDemand demand) => Place(demand, byController: false);

        /// <summary>
        /// A controller's order, through the same path as a scripted demand, named
        /// <c>{item}#{n}</c> in the order placed. Null when planning or placing refused it.
        /// </summary>
        public OrderId? Order(
            ItemAmount goal, StorageId? destination, IReadOnlyList<ScriptedAssignment>? assign, ExecutorId? assemble,
            SchematicId? recipe, BotDesign? design)
        {
            var order = new ScriptedDemand(
                $"{goal.Item}#{Orders.Count + 1}", _engine.Snapshot.Tick, goal, destination, assemble,
                Assign: assign is { Count: > 0 } ? assign : null, Recipe: recipe, Design: design);
            Orders.Add(order);
            return Place(order, byController: true);
        }

        /// <summary>
        /// A controller's command. Accepted ones are interventions, as a scripted command's are; a
        /// refused one changed nothing and counts for nothing.
        /// </summary>
        public CommandResult Execute(Command command)
        {
            var result = _engine.Execute(command);
            Record(command, result);
            var kind = command.GetType().Name;
            var at = _controllerCommands.FindIndex(c => c.Kind == kind);
            if (at < 0)
            {
                _controllerCommands.Add((kind, 0, 0));
                at = _controllerCommands.Count - 1;
            }

            var (_, accepted, refused) = _controllerCommands[at];
            if (result is CommandRefused)
            {
                _controllerCommands[at] = (kind, accepted, refused + 1);
            }
            else
            {
                Interventions++;
                _controllerCommands[at] = (kind, accepted + 1, refused);
            }

            return result;
        }

        public IReadOnlyList<ControllerCommands> ControllerCommandCounts() =>
            _controllerCommands.Select(c => new ControllerCommands(c.Kind, c.Accepted, c.Refused)).ToList();

        /// <summary>
        /// Plans and places one demand. A construction demand with no destination of its own is sent
        /// into the slot's own buffer, which is where commissioning looks for the unit, as BUILD sends
        /// it, and a bot to the hangar ASSEMBLE names. A plan's own refusal and the kernel's refusal at placing are both
        /// recorded and count for nothing; an accepted order is one intervention, and one more per job a room pick moved.
        /// </summary>
        private OrderId? Place(ScriptedDemand demand, bool byController)
        {
            var state = new DemandState();
            _demands[demand.Id] = state;

            var destination = demand.Destination;
            if (destination is null && demand.Assemble is { } slot)
            {
                destination = _engine.State.Vessel.Facilities.Single(f => f.Id == slot).LocalStorage;
            }
            else if (destination is null && demand.Design is { } design)
            {
                destination = BotOrder.New(_engine.Snapshot, design).Destination;
            }

            var request = new OrderRequest(demand.Goal, destination, demand.Assemble, demand.Recipe, Design: demand.Design);
            var plan = _engine.PlanOrder(request with { Rooms = Picks(demand.Assign) });
            state.Shortfall = plan.Takes.Where(t => !t.BeingMade).Sum(t => t.Lacked);
            if (plan.Refusal is { } refusal)
            {
                state.Refusal = refusal;
                return null;
            }

            var moved = demand.Assign is null ? 0 : Moved(_engine.PlanOrder(request), plan);
            switch (_engine.Execute(new PlaceOrder(plan)))
            {
                case CommandRefused refused:
                    state.Refusal = refused.Reason;
                    return null;

                case CommandAccepted { Order: { } id }:
                    Interventions += 1 + moved;
                    Assignments += moved;
                    state.Order = id;
                    state.PlacedAtTick = _engine.Snapshot.Tick;

                    // An order the hold covers in full completes inside PlaceOrder; its event is
                    // drained after this tick's moves, by which time the order is known here.
                    _byOrder[id] = state;
                    _known.Add(new KnownOrder(demand.Id, demand.Goal, destination, demand.Assemble, id, byController));
                    return id;

                default:
                    throw new InvalidOperationException($"Demand '{demand.Id}' was placed and named no order.");
            }
        }

        private static IReadOnlyDictionary<SchematicId, ExecutorId>? Picks(IReadOnlyList<ScriptedAssignment>? assign) =>
            assign?.ToDictionary(a => a.Schematic, a => a.Facility);

        /// <summary>
        /// Whether a room pick moved the job, 1 or 0. A pick of the room the planner chose anyway moves nothing.
        /// </summary>
        private static int Moved(OrderPlan unpicked, OrderPlan picked) =>
            picked.Job is { } job && unpicked.Job is { } own && own.Schematic == job.Schematic && own.Room != job.Room ? 1 : 0;

        /// <summary>
        /// Applies one scripted command. Accepted commands are interventions; a refused one is
        /// reported with the kernel's reason and counts for nothing, because it changed nothing.
        /// </summary>
        public void Apply(ScriptedCommand scripted)
        {
            OrderId order = default;
            if (scripted.Demand is { } demand)
            {
                if (_demands[demand].Order is not { } placed)
                {
                    CommandOutcomes.Add(new CommandOutcome(scripted, $"demand '{demand}' has no order"));
                    return;
                }

                order = placed;
            }

            Command command = scripted.Kind switch
            {
                ScriptedCommandKind.Hold => new HoldOrder(order),
                ScriptedCommandKind.Release => new ReleaseOrder(order),
                ScriptedCommandKind.Cancel => new CancelOrder(order),
                ScriptedCommandKind.Rank => new RankOrder(order, scripted.Place!.Value),
                ScriptedCommandKind.Eject => new EjectStock(scripted.Item!.Value, scripted.Quantity!.Value),
                ScriptedCommandKind.Program => new SetRoomProgram(
                    scripted.Facility!.Value, scripted.Program!.Value),
                _ => throw new InvalidOperationException($"Unknown command kind {scripted.Kind}."),
            };

            var outcome = _engine.Execute(command);
            Record(command, outcome);
            switch (outcome)
            {
                case CommandRefused refused:
                    CommandOutcomes.Add(new CommandOutcome(scripted, refused.Reason));
                    break;
                default:
                    Interventions++;
                    CommandOutcomes.Add(new CommandOutcome(scripted, null));
                    break;
            }
        }

        public void Drain()
        {
            var snapshot = _engine.Snapshot;
            var fresh = snapshot.TotalEventsEmitted - _seen;
            if (fresh > snapshot.RecentEvents.Count)
            {
                throw new InvalidOperationException(
                    $"Tick {snapshot.Tick} emitted {fresh} events and the journal holds " +
                    $"{snapshot.RecentEvents.Count}; the replay would be reporting from a partial record.");
            }

            for (var i = snapshot.RecentEvents.Count - (int)fresh; i < snapshot.RecentEvents.Count; i++)
            {
                var e = snapshot.RecentEvents[i];
                switch (e.Code)
                {
                    case EventCode.OrderCompleted when _byOrder.TryGetValue(new OrderId(e.Data["order"]), out var demand):
                        demand.ReadyAtTick ??= e.Tick;
                        break;

                    case EventCode.ExpeditionReturned:
                        // What landed is what the crew's run brought home at a rock field, the one reading the
                        // kernel lands (SiteWork, from the run); a timed site lands its yields whole.
                        var mission = snapshot.Missions.Single(m => m.Id.Value == e.Data["mission"]);
                        if (mission.Work is { Item: { } mined } work)
                        {
                            Mined.Add(new Flow(e.Tick, mined, work.Amount));
                        }
                        else if (_catalog.Stratum(mission.Site) is { } site)
                        {
                            Mined.AddRange(site.Yields.Select(y => new Flow(e.Tick, y.Item, y.Quantity)));
                        }

                        break;

                    case EventCode.FacilityBuilt:
                        var finished = _built.FindIndex(b => b.Facility.Value == e.Subject && b.Tick is null);
                        if (finished >= 0)
                        {
                            _built[finished] = (_built[finished].Facility, e.Tick);
                        }

                        break;
                }
            }

            _seen = snapshot.TotalEventsEmitted;
        }

        public void Sample()
        {
            var snapshot = _engine.Snapshot;
            _samples++;

            foreach (var item in snapshot.InProcess)
            {
                Accumulate(_material, item.Id, item.InRuns + item.OnBelts);
            }

            foreach (var storage in snapshot.Storages)
            {
                Accumulate(_space, storage.Id, storage.FillPermille);
            }

            foreach (var executor in snapshot.Executors)
            {
                if (!executor.Built)
                {
                    continue;
                }

                var category = executor.Room is { } room
                    ? UtilizationWindow.CategoryOf(room.Wait)
                    : UtilizationWindow.CategoryOf(executor.Status, executor.BlockReason);
                if (category == UtilizationCategory.SwitchingOver)
                {
                    if (_switching.Add(executor.Id))
                    {
                        _changeovers[executor.Id] = _changeovers.GetValueOrDefault(executor.Id) + 1;
                    }
                }
                else
                {
                    _switching.Remove(executor.Id);
                }

                if (!_time.TryGetValue(executor.Id, out var ticks))
                {
                    ticks = new long[_categories];
                    _time[executor.Id] = ticks;
                }

                ticks[(int)category]++;
            }
        }

        public DemandOutcome Outcome(ScriptedDemand demand)
        {
            var state = _demands[demand.Id];
            return new DemandOutcome(demand, state.PlacedAtTick, state.Refusal, state.Shortfall, state.ReadyAtTick);
        }

        /// <summary>
        /// Every item a demand or an order asked for, in catalog order, and what the vessel's
        /// storages hold of it at the end. Over-production is what this shows.
        /// </summary>
        public IReadOnlyList<EndStock> Stock(ContentCatalog catalog)
        {
            var asked = _known.Select(k => k.Goal.Item).ToHashSet();
            var resources = _engine.Snapshot.Resources.ToDictionary(r => r.Id, r => r.Amount);
            return catalog.Items
                .Where(item => asked.Contains(item.Id))
                .Select(item => new EndStock(item.Id, resources.GetValueOrDefault(item.Id)))
                .ToList();
        }

        /// <summary>Per item, in catalog order; an item never in process is left out.</summary>
        public IReadOnlyList<Reading> Material(ContentCatalog catalog) =>
            catalog.Items
                .Where(item => _material.TryGetValue(item.Id, out var m) && m.Peak > 0)
                .Select(item => Mean(item.Id.Value, _material[item.Id]))
                .ToList();

        public IReadOnlyList<Reading> Space() =>
            _engine.Snapshot.Storages
                .Select(s => Mean(s.Id.Value, _space.GetValueOrDefault(s.Id)))
                .ToList();

        public IReadOnlyList<Changeovers> ChangeoverReadings() =>
            _engine.Snapshot.Executors
                .Select(e => new Changeovers(
                    e.Id,
                    _changeovers.GetValueOrDefault(e.Id),
                    _time.TryGetValue(e.Id, out var ticks) ? ticks[(int)UtilizationCategory.SwitchingOver] : 0))
                .ToList();

        public IReadOnlyList<FacilityTime> Time() =>
            _engine.Snapshot.Executors
                .Select(e => new FacilityTime(
                    e.Id, _time.TryGetValue(e.Id, out var ticks) ? ticks : new long[_categories]))
                .ToList();

        /// <summary>
        /// Every part of a not-ready demand's order still open at the end, in demand order (the
        /// script's, then the controller's orders), then in the order's job order, its delivery last.
        /// </summary>
        public IReadOnlyList<UnfinishedTask> Unfinished(IEnumerable<ScriptedDemand> demands)
        {
            var snapshot = _engine.Snapshot;
            var open = new List<UnfinishedTask>();
            foreach (var demand in demands)
            {
                var state = _demands[demand.Id];
                if (state.ReadyAtTick is not null || state.Order is not { } id
                    || snapshot.Orders.FirstOrDefault(o => o.Id == id) is not { } order)
                {
                    continue;
                }

                foreach (var job in order.Jobs)
                {
                    if (job.Made >= job.Lots)
                    {
                        continue;
                    }

                    var room = snapshot.Executors.Single(e => e.Id == job.Room).Room;
                    var says = order.State != OrderState.Active ? order.State.ToString()
                        : order.Held ? "held"
                        : room?.Job == job.Id ? Says(room) : "waits its turn";
                    open.Add(new UnfinishedTask(
                        demand.Id, job.Id, job.Room, $"{job.Schematic} {OutOf(job)}", says));
                }

                var sentOn = order.AssemblyTarget is not null
                    || (order.Destination is { } to && to != _engine.State.Vessel.Hold);
                if (sentOn && order.Delivered < order.Goal.Quantity)
                {
                    open.Add(new UnfinishedTask(
                        demand.Id, null, null,
                        $"{order.Goal.Item} to {order.Destination} {N(order.Delivered)}/{N(order.Goal.Quantity)}",
                        order.Held ? "held" : "delivering"));
                }
            }

            return open;
        }

        /// <summary>How much of a job is made, in pieces or kilograms.</summary>
        private string OutOf(JobState job)
        {
            var (product, made, asked) = JobRecipe.Progress(_engine.Catalog, job.Work, job.Made, job.Lots);
            return ItemQuantity.OutOf(_engine.Catalog.Item(product)!, made, asked);
        }

        /// <summary>A room's wait as one line: the wait, and what it lacks and whether help is coming.</summary>
        private static string Says(RoomState room) =>
            room.Missing is { } missing
                ? $"{room.Wait}: {missing.Item} {N(missing.Quantity)}, "
                    + (room.SomebodyIsMakingIt ? "somebody is making it" : "nobody is making it")
                : room.Wait.ToString();

        private static string N(long value) => value.ToString(CultureInfo.InvariantCulture);

        private Reading Mean(string subject, (long Sum, long Peak) sampled) =>
            new(subject, _samples == 0 ? 0 : sampled.Sum / _samples, sampled.Peak);

        private static void Accumulate<TKey>(Dictionary<TKey, (long Sum, long Peak)> into, TKey key, long value)
            where TKey : notnull
        {
            var (sum, peak) = into.GetValueOrDefault(key);
            into[key] = (sum + value, Math.Max(peak, value));
        }
    }

    private sealed class DemandState
    {
        public OrderId? Order { get; set; }

        public long? PlacedAtTick { get; set; }

        public string? Refusal { get; set; }

        public long Shortfall { get; set; }

        public long? ReadyAtTick { get; set; }
    }
}
