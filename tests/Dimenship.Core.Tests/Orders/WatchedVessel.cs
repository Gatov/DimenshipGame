using System.Text;
using Dimenship.Core.Content;
using Dimenship.Core.Orders;
using Dimenship.Core.Production;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.Core.State.Save;
using Dimenship.Core.Tests.Simulation;

namespace Dimenship.Core.Tests.Orders;

/// <summary>
/// A vessel that random play acts on, with everything that watches it. Every tick and every command goes through here, so none is unwatched,
/// and a fault is answered as text: a failure can then name its seed, its tick and its actions.
/// <para>
/// <b>After every tick</b> (<see cref="Tick"/>) nothing appeared or vanished (<see cref="MaterialLedger"/>); no storage is over full, by its stock
/// and by its stock with every cargo bound for it; the rooms did what they may and say what is true (<see cref="RoomWitness"/>); the roster of
/// bots agrees with every hangar's stock (<see cref="Roster.Fault"/>), and with who left, was made and came home by what moved
/// (<see cref="BotWitness.Follow"/>); and the computer's line was kept (<see cref="CoreWitness.Judge"/>).
/// </para>
/// <para>
/// <b>At every command</b> (<see cref="Do"/>) the material moves by exactly what the command is to move, worked out here before it: an eject's
/// stock, a cancel's scrap. One that has to be refused is (<see cref="MustBeRefused"/>), and a refusal changes nothing. Test support.
/// </para>
/// </summary>
internal sealed class WatchedVessel
{
    /// <summary>
    /// How many refusals foreseen at one stage are held to leaving the save as it was, and of all other commands how many go
    /// by for one that is, should it be refused. A save is written before and after, too much for every one.
    /// </summary>
    private const int ForeseenCompared = 2, OneInSo = 25;

    private readonly List<string> _actions = new();
    private readonly Dictionary<string, int> _botMoves = new();
    private readonly Dictionary<OrderId, OrderRequest> _requests = new();
    private readonly Dictionary<string, int> _compared = new();
    private int _commands;
    private MaterialLedger _ledger;

    public WatchedVessel(SimulationEngine engine)
    {
        BotWitness = new BotWitness(engine);
        Sums = new RoomSums(engine, BotWitness);
        _ledger = new MaterialLedger(engine);
    }

    /// <summary>What was done and what came of it, a line each.</summary>
    public IReadOnlyList<string> Actions => _actions;

    /// <summary>What <see cref="RandomPlayResult.BotMoves"/> is to say.</summary>
    public IReadOnlyDictionary<string, int> BotMoves => _botMoves;

    public BotWitness BotWitness { get; }

    public CoreWitness CoreWitness { get; } = new();

    public RoomWitness RoomWitness { get; } = new();

    /// <summary>The world as it stands, by random play's own sums. Another one after <see cref="SaveAndLoad"/>.</summary>
    public RoomSums Sums { get; private set; }

    public SimulationEngine Engine => Sums.Engine;

    private ContentCatalog Catalog => Sums.Catalog;

    private WorldState State => Sums.State;

    /// <summary>What an order was placed as, so an order cancelled and placed again keeps its recipe and rooms.</summary>
    public OrderRequest? PlacedAs(OrderId order) => _requests.GetValueOrDefault(order);

    /// <summary>Advances one tick and answers what was wrong with it, or null.</summary>
    public string? Tick()
    {
        RoomWitness.Look(Sums);
        CoreWitness.Look(Engine);
        var home = BotWitness.CameHome;
        var fault = _ledger.StepAndCheck() ?? BotWitness.Follow(Engine, RoomWitness.MadeThisTick(Sums).Select(j => j.Task)) ?? NoStorageIsOverFull()
            ?? RoomWitness.Judge(Sums) ?? Roster.Fault(Engine) ?? CoreWitness.Judge(Engine);
        for (; home < BotWitness.CameHome; home++)
        {
            CountBotMove("home from a refit");
        }

        return fault;
    }

    /// <summary>Every storage's stock fits it, and so does its stock with every cargo bound for it.</summary>
    private string? NoStorageIsOverFull()
    {
        var aboard = new Dictionary<(StorageId, ItemId), long>();
        foreach (var line in State.Vessel.Transports)
        {
            foreach (var slot in line.Belt)
            {
                if (slot is not null)
                {
                    aboard[(line.To, slot.Item)] = aboard.GetValueOrDefault((line.To, slot.Item)) + slot.Quantity;
                }
            }
        }

        foreach (var storage in State.Vessel.Storages)
        {
            long held = 0, booked = 0;
            foreach (var stored in storage.Stock)
            {
                if (stored.Amount > Sums.Storage.CapacityOf(storage.Id, stored.Item) && stored.Amount > 0)
                {
                    return $"{storage.Id} holds {stored.Amount} of {stored.Item}, past its capacity {Sums.Storage.CapacityOf(storage.Id, stored.Item)}";
                }

                held += Volume(storage.Id, stored.Item, stored.Amount);
                booked += Volume(storage.Id, stored.Item, stored.Amount + aboard.GetValueOrDefault((storage.Id, stored.Item)));
                aboard.Remove((storage.Id, stored.Item));
            }

            foreach (var ((to, item), quantity) in aboard)
            {
                if (to == storage.Id)
                {
                    booked += Volume(to, item, quantity);
                }
            }

            if (held > StorageArchetype.FullVolume)
            {
                return $"{storage.Id} is over full: {held} of {StorageArchetype.FullVolume}";
            }

            if (booked > StorageArchetype.FullVolume)
            {
                return $"{storage.Id} is over full with its cargo aboard counted: {booked} of {StorageArchetype.FullVolume}";
            }
        }

        return null;
    }

    private long Volume(StorageId storage, ItemId item, long amount)
    {
        var capacity = Sums.Storage.CapacityOf(storage, item);
        return amount <= 0 || capacity <= 0 ? 0 : amount * StorageArchetype.FullVolume / capacity;
    }

    public void Note(string what) => _actions.Add($"t{State.Clock.Tick} {what}");

    public static string Words(ItemAmount goal, StorageId? to) => $"{goal} to {to?.ToString() ?? "storage"}";

    public void CountBotMove(string move) => _botMoves.CountUp(move);

    /// <summary>Runs a command that may as well be refused: a fault, or null.</summary>
    public string? Try(Command command)
    {
        Do(command, out var fault);
        return fault;
    }

    /// <summary>
    /// Runs a command and checks what it moved: an accepted command changes the material tally by
    /// exactly what it is to (<see cref="ChangeOf"/>), and a refused one changes nothing.
    /// Answers whether it was accepted, and a fault in <paramref name="fault"/>.
    /// </summary>
    public bool Do(Command command, out string? fault)
    {
        var change = ChangeOf(command);
        var foreseen = MustBeRefused(command);
        var refit = TriedOnARefit(command);
        var world = Compares(foreseen == true ? $"{command.GetType().Name} {refit.Stage}" : null) ? WorldSave.Write(Catalog, State) : null;
        var before = MaterialLedger.Weigh(Engine);
        var result = Engine.Execute(command);
        var after = MaterialLedger.Weigh(Engine);
        var moved = MaterialLedger.Change(before, after);
        var accepted = result is CommandAccepted;
        var expected = accepted ? change : new Dictionary<ItemId, long>();
        var said = command is PlaceOrder { Plan: var plan }
            ? $"place {Words(plan.Request.Goal, plan.Request.Destination)}, job [{(plan.Job is { } j ? $"{j.Schematic}x{j.Lots}@{j.Room}" : "none")}]"
              + (plan.Takes.Any(t => t.Lacked > 0) ? $", lacks [{string.Join(", ", plan.Takes.Where(t => t.Lacked > 0).Select(t => $"{t.Item} {t.Lacked}"))}]" : "")
            : command.ToString();
        Note($"{said} -> {(accepted ? "accepted" + (result is CommandAccepted { Order: { } o } ? $" #{o}" : "") : "refused: " + ((CommandRefused)result).Reason)}");
        if (accepted && command is HoldOrder or CancelOrder or UnloadPad)
        {
            RoomWitness.ForgetWhatWasSaid();
        }

        if (command is PlaceOrder { Plan: var placed } && result is CommandAccepted { Order: { } placedId })
        {
            _requests[placedId] = placed.Request;
        }

        fault = null;
        if (!expected.OrderBy(e => e.Key.Value).SequenceEqual(moved.OrderBy(e => e.Key.Value)))
        {
            fault = $"{command} changed the material by {Show(moved)}, expected {Show(expected)}";
        }
        else if (foreseen == accepted)
        {
            fault = $"{command} had to be {(accepted ? "refused" : "accepted")}, by where its order and its bots stood{(refit.Stage is { } at ? $" ({at})" : "")}, and came to: {Actions[^1]}";
        }
        else if (!accepted && world is not null && WorldSave.Write(Catalog, State) != world)
        {
            fault = $"{command} was refused and changed the world: {Actions[^1]}";
        }

        if (refit.Stage is { } stage)
        {
            CountBotMove(RandomPlayResult.Tried(refit.What, stage, accepted));
        }

        if (accepted && command is PlaceOrder { Plan.Request: { Design: not null } or { Refit: not null } })
        {
            CountBotMove(command is PlaceOrder { Plan.Request.Refit: null } ? "new bot ordered" : "refit ordered");
        }

        _ledger.Rebase();
        return accepted;
    }

    /// <summary>What a command that is accepted does to the material: an eject takes its stock and a cancel makes Scrap, and no other moves any.</summary>
    private Dictionary<ItemId, long> ChangeOf(Command command) => command switch
    {
        EjectStock eject => new Dictionary<ItemId, long> { [eject.Item] = -eject.Quantity },
        CancelOrder cancel when State.Orders.Find(cancel.Order) is { } order => ScrapOf(order),
        _ => new Dictionary<ItemId, long>(),
    };

    /// <summary>What a cancel turns into Scrap: each factory's run of the order being made, its inputs out and their weight in.</summary>
    private Dictionary<ItemId, long> ScrapOf(Order order)
    {
        var change = new Dictionary<ItemId, long>();
        if (Catalog.Scrap is not { } scrap)
        {
            return change;
        }

        foreach (var id in order.Jobs)
        {
            if (State.Tasks.Task(id) is not { RunActive: true, RunAwaitingDeposit: false } job)
            {
                continue;
            }

            var room = State.Vessel.Facilities.First(f => f.Id == job.ExecutorId);
            if (Sums.KindOf(room).Type != FacilityType.Factory)
            {
                continue;
            }

            foreach (var input in Sums.RecipeOf(job).Inputs)
            {
                var taken = job.RunLots * input.Quantity;
                change[input.Item] = change.GetValueOrDefault(input.Item) - taken;
                change[scrap] = change.GetValueOrDefault(scrap) + Catalog.Item(input.Item)!.WeightOf(taken);
            }
        }

        return change;
    }

    /// <summary>
    /// Whether a command holds or cancels a refit, and where its order stands. Holding one already held is not counted: it is
    /// refused for that, wherever the bot is.
    /// </summary>
    private (string What, RefitStage? Stage) TriedOnARefit(Command command) => command switch
    {
        HoldOrder hold when State.Orders.Find(hold.Order) is { Held: false } order => ("hold", BotWitness.StageOf(Engine, order)),
        CancelOrder cancel when State.Orders.Find(cancel.Order) is { } order => ("cancel", BotWitness.StageOf(Engine, order)),
        _ => ("", null),
    };

    /// <summary>
    /// Whether a command has to be refused, by what the witnesses saw happen, or null for one it does not judge. A
    /// simulation is refused by <see cref="CoreWitness"/>'s own sum of what is in use. A hold and a
    /// cancel of an unfinished order are refused while the order's bot is away for it, a hold of one held already and a release
    /// of one that is not; a launch is refused that names a bot whose refit is ordered or that is away for one.
    /// </summary>
    private bool? MustBeRefused(Command command) => command switch
    {
        HoldOrder hold when State.Orders.Find(hold.Order) is { IsFinished: false } order => order.Held || BotWitness.HasLeftFor(Engine, order),
        CancelOrder cancel when State.Orders.Find(cancel.Order) is { IsFinished: false } order => BotWitness.HasLeftFor(Engine, order),
        ReleaseOrder release when State.Orders.Find(release.Order) is { IsFinished: false } order => !order.Held,
        OpenSimulation => !CoreWitness.MayOpen(Engine),
        CloseSimulation => State.Vessel.Computer is not { SimulationOpen: true },
        LaunchExpedition launch when launch.Bots.Any(b => BotWitness.IsAwayAtAFactory(b) || WaitsForARefit(b)) => true,
        _ => null,
    };

    /// <summary>Whether a refit of a bot is ordered that no factory has loaded.</summary>
    public bool WaitsForARefit(BotId bot) => State.Orders.Ranked.Any(o =>
        BotWitness.StageOf(Engine, o) == RefitStage.InTheHangar && ((Refit)BotWitness.RefitOf(Engine, o)!.Job).Bot == bot);

    /// <summary>Whether to hold this command to leaving the world as it was if it is refused; <paramref name="foreseen"/> names a refusal that is certain.</summary>
    private bool Compares(string? foreseen)
    {
        if (foreseen is null)
        {
            return ++_commands % OneInSo == 0;
        }

        return _compared.CountUp(foreseen) <= ForeseenCompared;
    }

    private static string Show(IReadOnlyDictionary<ItemId, long> change) => change.Count == 0 ? "nothing" : MaterialLedger.Show(change);

    /// <summary>Plans and places a request: its order, or null when the plan or the command was refused.</summary>
    public Order? Place(OrderRequest request, out string? fault)
    {
        var plan = Engine.PlanOrder(request);
        if (plan.Refusal is { } refusal)
        {
            Note($"plan {Words(request.Goal, request.Destination)} -> refused: {refusal}");
            fault = null;
            return null;
        }

        return Do(new PlaceOrder(plan), out fault) ? State.Orders.All[^1] : null;
    }

    /// <summary>
    /// The way out the screen names: orders the part a room lacks, in whole pieces, and moves it to <paramref name="place"/>.
    /// The recipe is named, as MAKE HERE names it: an order that names none counts what storage has to spare of its goal
    /// first, and the parts are lacked whatever that is. A refusal is a fault, since a player who did what the screen says would meet it.
    /// </summary>
    public string? QueueParts(FacilityInstance room, ItemAmount missing, int place)
    {
        var recipe = Sums.PartRecipe(missing.Item)!;
        var made = recipe.Output.Quantity;
        var goal = new ItemAmount(missing.Item, (missing.Quantity + made - 1) / made * made);
        Note($"{room.Id} lacks {missing.Item}: the player queues {goal.Quantity} above it");
        var parts = Place(new OrderRequest(goal, Recipe: recipe.Id), out var fault);
        if (fault is not null)
        {
            return fault;
        }

        if (parts is null)
        {
            return $"the {missing.Item} {room.Id} lacks could not be queued: {Actions[^1]}";
        }

        return Do(new RankOrder(parts.Id, place), out fault) ? fault : fault ?? $"order #{parts.Id} could not be moved up";
    }

    /// <summary>Puts goods in storage by hand, as a mission would bring them.</summary>
    public void Supply(ItemId item, long amount)
    {
        OrderEngine.Deposit(Engine, item, amount);
        _ledger.Rebase();
        RoomWitness.ForgetWhatWasSaid(); // goods put in storage by hand could be read as arriving (ruling R30)
        Note($"supplied {amount} of {item}");
    }

    /// <summary>Goes on from its own save, under the same witnesses.</summary>
    public void SaveAndLoad(IReadOnlyList<Scenario> scenarios)
    {
        var loaded = WorldSave.Read(WorldSave.Write(Catalog, State), Catalog, scenarios);
        if (!loaded.Succeeded)
        {
            throw new InvalidOperationException("the save did not load: " + string.Join("\n", loaded.Errors));
        }

        Sums = new RoomSums(new SimulationEngine(Catalog, loaded.State!), BotWitness);
        _ledger = new MaterialLedger(Engine);
        Note("saved and loaded");
    }

    /// <summary>Where the rooms, the orders, the hauls, the slots and storage stand, as a failure prints it.</summary>
    public string Describe()
    {
        var text = new StringBuilder();
        foreach (var room in Sums.Rooms)
        {
            text.AppendLine($"  room {room.Id}: {room.Wait} missing {room.Missing?.ToString() ?? "-"} somebody {room.SomebodyIsMakingIt}"
                + $" batch {(room.Batch is { } b ? $"job {b.Job} {b.StartedLots}/{b.Lots}" : "-")} scrap {room.PendingScrap}"
                + $" current {room.Current?.ToString() ?? "-"} changeover {room.SwitchOverRemaining} program {room.Program}"
                + $" holds [{Holds(room.LocalStorage)}]");
        }

        foreach (var order in State.Orders.Ranked)
        {
            text.AppendLine($"  order #{order.Id} {Words(order.Goal, order.Destination)} held {order.Held} delivered {order.Delivered} jobs ["
                + string.Join(", ", order.Jobs.Select(j => State.Tasks.Task(j) is { } t ? $"{t.Id} {Sums.RecipeOf(t).Id}@{t.ExecutorId} {t.LotsDone}/{t.Lots}{(t.IsFinished ? " done" : "")}" : $"{j} gone")) + "]");
        }

        foreach (var haul in State.Tasks.All.Where(t => t.Purpose != HaulPurpose.None && !t.IsFinished))
        {
            text.AppendLine($"  haul {haul.Id} {haul.Purpose} {haul.Transfer.Item} {haul.Transfer.From}->{haul.Transfer.To} {haul.LoadedQuantity}/{haul.MovedQuantity}/{haul.Transfer.Quantity} on {haul.ExecutorId} last {haul.LastReason} room there {Sums.Storage.RoomForHaul(haul.Transfer.To, haul.Transfer.Item)}");
        }

        foreach (var slot in State.Vessel.Facilities.Where(f => !f.Built || f.Space.State != SpaceState.Ready))
        {
            text.AppendLine($"  slot {slot.Id}: built {slot.Built} space {slot.Space.State} owed {Engine.Owed(slot.Id)}"
                + $" buffer [{Holds(slot.LocalStorage)}]");
        }

        text.Append($"  hold [{Holds(Sums.Hold)}] fill {Sums.Storage.FillPermille(Sums.Hold)}");
        return text.ToString();

        string Holds(StorageId storage) => string.Join(", ", Sums.StockOf(storage).Where(s => s.Amount > 0).Select(s => $"{s.Item} {s.Amount}"));
    }
}
