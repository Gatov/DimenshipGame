using Dimenship.Core.Content;
using Dimenship.Core.Orders;
using Dimenship.Core.Production;
using Dimenship.Core.Programs;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.Core.Tests.Content;
using Dimenship.Core.Tests.Programs;

namespace Dimenship.Core.Tests.Orders;

/// <summary>
/// The player who finishes what random play began (room programs spec, "How we know it works", item 1), with only the remedies the design
/// allows ("Why it cannot stall by itself"): release every held order; supply mined material when it is what a room or an order lacks and nobody
/// is making it (a deposit standing in for a mission), or when the reactors would otherwise wait on the
/// extractor for a long while; queue at the top the factory part a room waits for and nobody is making, which is the way out
/// the screen names (never what a reactor makes: that comes by itself); eject something while something waits on full storage, as a person would choose
/// (the raw materials, then Scrap, then goods no order counts on, then any good, never what a waiting
/// room needs); unload a pad with cargo. Where the design's remedies are not enough it uses a named one
/// a player would have to find (a finding of the measurements review): <c>parts (promised)</c>, <c>cycle</c>, <c>prepare</c> and <c>program</c>
/// (a reactor told to make Technical Materials first, when the screen says metal comes before them); an order it could not order again is <c>dropped</c>.
/// <para>
/// Nothing is given up on: an order that still cannot finish is a failure. Every order must finish within <see cref="FinishLimit"/> ticks; one that
/// makes no progress anywhere for <see cref="StallTicks"/> ticks is a stall and is reported at once. An <c>optimized</c> player puts the reactors on a
/// better program than the shipped one first (<see cref="OptimizedReactor"/>). Test support.
/// </para>
/// </summary>
internal sealed class FinishingPlayer(WatchedVessel vessel, bool optimized)
{
    public const long FinishLimit = 200_000;
    public const long StallTicks = 20_000;

    /// <summary>How long after its last order a session may take to bring every bot home, a trip's flight included.</summary>
    private const long HomeLimit = 5_000;

    private const long MinedDeposit = 8_000_000;
    private const long EjectPortion = 20_000_000;

    /// <summary>What a person ejects of a counted good at once: five pieces.</summary>
    private const long CountedEjectPortion = 5_000;

    /// <summary>The raw materials, which a trip or the extractor brings back: what a person ejects first.</summary>
    public static readonly IReadOnlyList<ItemId> RawMaterials = new[] { DefaultVessel.MatterMix, DefaultVessel.Hydrogen, DefaultVessel.BasicMetals };

    private const int MostReorders = 500;

    /// <summary>More of what reactors make than they make from the extractor's void dust in about fifteen thousand ticks.</summary>
    private const long PassiveBacklogLimit = 1_000_000;

    /// <summary>
    /// How long rooms wait on each other before the player breaks the wait, and how long one is told the reactors
    /// make something else first before the player changes a program: ten game minutes.
    /// </summary>
    private const int CycleTicks = 600;

    /// <summary>How long an order with no job left waits for stock before the player does something for it.</summary>
    private const int StarvedTicks = 5;

    /// <summary>How long a slot order's goods may wait unsent for a bare slot before the player prepares its space.</summary>
    private const int UnsendableTicks = 2_000;

    private readonly Dictionary<ExecutorId, int> _blockedFor = new();
    private readonly Dictionary<ExecutorId, int> _cycleFor = new();
    private readonly Dictionary<ExecutorId, int> _behindFor = new();
    private readonly Dictionary<OrderId, int> _unsendableFor = new();
    private readonly Dictionary<OrderId, int> _starvedFor = new();
    private readonly Dictionary<string, int> _remedies = new();
    private readonly Dictionary<string, HashSet<OrderId>> _remedyOrders = new();

    /// <summary>Orders the player has waited on once for their unmade input to come home (ruling R19, 1), logged once each.</summary>
    private readonly HashSet<OrderId> _waitedOn = new();

    private readonly HashSet<ExecutorId> _optimized = new();
    private int _reorders;

    /// <summary>What <see cref="RandomPlayResult.Remedies"/> is to say.</summary>
    public IReadOnlyDictionary<string, int> Remedies => _remedies;

    /// <summary>On how many orders each remedy was used that is used on one.</summary>
    public IReadOnlyDictionary<string, int> RemedyOrders => _remedyOrders.ToDictionary(r => r.Key, r => r.Value.Count);

    private RoomSums Sums => vessel.Sums;

    private SimulationEngine Engine => vessel.Engine;

    private ContentCatalog Catalog => Sums.Catalog;

    private WorldState State => Sums.State;

    /// <summary>
    /// Technical Materials before metal: the known answer to a reactor that never comes to them, because the open orders
    /// take more metal than storage can hold (<c>docs/known-issues.md</c>).
    /// </summary>
    public static readonly IReadOnlyList<ProgramRule> TechnicalFirst = new[]
    {
        SpecPrograms.Job(SpecPrograms.If(new FactHolds(Fact.HasNoJob), new RuleStep[]
        {
            SpecPrograms.If(SpecPrograms.Needed(DefaultVessel.TechnicalMaterials), new RuleStep[] { new SetJob(DefaultVessel.TechnicalMaterials, SpecPrograms.UpToNeed(10)) },
                new RuleStep[]
                {
                    SpecPrograms.If(SpecPrograms.Needed(DefaultVessel.BasicMetals), new RuleStep[] { new SetJob(DefaultVessel.BasicMetals, SpecPrograms.UpToNeed(10)) },
                        new RuleStep[] { SpecPrograms.If(new FactHolds(Fact.HasOrderedWork), new RuleStep[] { new TakeOrderedWork(SpecPrograms.FullRuns(10)) }) }),
                }),
        })),
        SpecPrograms.BasicReactor.Rules[1],
    };

    /// <summary>
    /// The load rule of <see cref="OptimizedReactor"/>. A reactor out of Matter Mix waits for the next trip and does
    /// not spend two changeovers on a little void dust, until storage is all but full. Then it burns the dust: the collector
    /// goes on filling the last of the room with it, and the player, throwing things out to make room, throws out the
    /// Technical Materials the reactor has just made, round and round with no order any nearer.
    /// </summary>
    private static readonly ProgramRule LoadDustOnlyWhenFull = SpecPrograms.Load(SpecPrograms.If(new FactHolds(Fact.JobNeedsMaterial), new RuleStep[]
    {
        SpecPrograms.If(new FactHolds(Fact.JobIsOrderedWork), new RuleStep[] { new LoadJob(null) }, new RuleStep[]
        {
            SpecPrograms.If(new StockCovers(DefaultVessel.MatterMix, 1), new RuleStep[] { new LoadJob(DefaultVessel.MatterMix) }, new RuleStep[]
            {
                SpecPrograms.If(new StorageFillIs(Comparison.GreaterThan, 97), new RuleStep[]
                {
                    SpecPrograms.If(new StockCovers(DefaultVessel.Hydrogen, 1), new RuleStep[] { new LoadJob(DefaultVessel.Hydrogen) }),
                }),
            }),
        }),
    }));

    /// <summary>
    /// The reactor program of an optimized player. Metal still comes before Technical Materials: asked for
    /// first, they stopped the metal over and over beside a full storage the player was throwing them out of.
    /// </summary>
    private static readonly IReadOnlyList<ProgramRule> OptimizedReactor = new[] { SpecPrograms.BasicReactor.Rules[0], LoadDustOnlyWhenFull };

    /// <summary>The finishing part on a world a test built: what it would fail a session with, or null once every order has finished.</summary>
    internal static string? FinishOrders(SimulationEngine engine) => new FinishingPlayer(new WatchedVessel(engine), optimized: false).Finish();

    /// <summary>
    /// Plays on with the allowed remedies only until no order is unfinished, checking every tick as
    /// before. Answers a fault, or null once every order has finished.
    /// </summary>
    public string? Finish()
    {
        vessel.Note("--- finishing ---");
        var start = State.Clock.Tick;
        var lastProgress = State.Clock.Tick;
        var signature = Progress();
        while (State.Orders.Ranked.Count > 0)
        {
            if (State.Clock.Tick - start >= FinishLimit)
            {
                return $"orders still unfinished after {FinishLimit} ticks of finishing";
            }

            if (Remedy() is { } fault)
            {
                return fault;
            }

            if (vessel.Tick() is { } tickFault)
            {
                return tickFault;
            }

            var now = Progress();
            if (now != signature)
            {
                signature = now;
                lastProgress = State.Clock.Tick;
            }
            else if (State.Clock.Tick - lastProgress >= StallTicks)
            {
                return $"stalled: nothing moved for {StallTicks} ticks";
            }
        }

        return null;
    }

    /// <summary>
    /// The end of a session that sent the bots out: every order that is not a bot's is called off, the bots' are finished as
    /// any are, and time runs until everybody who left is home. What is left behind then is a bot that was lost. Answers a
    /// fault, or null.
    /// </summary>
    public string? BringTheBotsHome()
    {
        vessel.Note("--- bringing the bots home ---");
        foreach (var order in State.Orders.Ranked.Where(o => !Catalog.Item(o.Goal.Item)!.Bot).ToList())
        {
            if (vessel.Try(new CancelOrder(order.Id)) is { } fault)
            {
                return fault;
            }
        }

        if (Finish() is { } stall)
        {
            return stall;
        }

        for (var tick = 0L; !vessel.BotWitness.NobodyIsAwayAtAFactory || State.Missions.Missions.Any(m => m.IsUnderWay); tick++)
        {
            if (tick == HomeLimit)
            {
                return $"not every bot is home {HomeLimit} ticks after the last order";
            }

            if (vessel.Tick() is { } fault)
            {
                return fault;
            }
        }

        return null;
    }

    /// <summary>A number that changes whenever anything is made, carried, delivered or finished.</summary>
    private long Progress()
    {
        long sum = State.Orders.All.Count(o => o.IsFinished) * 1_000_003L + State.Orders.NextOrderId * 7;
        foreach (var task in State.Tasks.All)
        {
            sum += task.LotsDone * 31L + task.MovedQuantity + task.LoadedQuantity + task.TicksDoneThisRun;
        }

        foreach (var order in State.Orders.Ranked)
        {
            sum += order.Delivered;
        }

        foreach (var mission in State.Missions.Missions)
        {
            sum += (long)mission.Phase * 13;
        }

        foreach (var room in State.Vessel.Facilities)
        {
            sum += room.SwitchOverRemaining + room.Space.Fitted + (room.Built ? 17 : 0);
        }

        return sum;
    }

    private void Count(string remedy) => _remedies.CountUp(remedy);

    /// <summary>Counts a remedy used on an order, and the order it was used on.</summary>
    private void Count(string remedy, OrderId order)
    {
        Count(remedy);
        if (!_remedyOrders.TryGetValue(remedy, out var orders))
        {
            _remedyOrders[remedy] = orders = new HashSet<OrderId>();
        }

        orders.Add(order);
    }

    /// <summary>The allowed remedies, as a player who reads the rooms would apply them this tick.</summary>
    private string? Remedy() =>
        ReleaseTheHeld() ?? UnloadThePads() ?? (optimized ? OptimizeReactors() : null) ?? (StorageIsFull() ? Eject() : null) ?? HelpTheRoomsThatLack()
        ?? PutTechnicalMaterialsFirst() ?? MineForTheReactors() ?? PrepareTheBareSlots() ?? HelpTheOrdersThatWaitForStock();

    private string? ReleaseTheHeld()
    {
        foreach (var order in State.Orders.Ranked.Where(o => o.Held).ToList())
        {
            var fault = vessel.Try(new ReleaseOrder(order.Id));
            Count("release", order.Id);
            if (fault is not null)
            {
                return fault;
            }
        }

        return null;
    }

    private string? UnloadThePads()
    {
        foreach (var dock in Sums.Docks().Where(d => d.Built && Sums.StockOf(d.LocalStorage).Any(s => s.Amount > 0)))
        {
            if (Sums.Hauls(HaulPurpose.Unload).Any(h => h.Transfer.From == dock.LocalStorage))
            {
                continue;
            }

            if (vessel.Do(new UnloadPad(dock.Id), out var fault))
            {
                Count("unload");
            }

            if (fault is not null)
            {
                return fault;
            }
        }

        return null;
    }

    /// <summary>
    /// Puts every built reactor, one built while finishing included, on <see cref="OptimizedReactor"/>, once: a later remedy
    /// may have good reason to give it another.
    /// </summary>
    private string? OptimizeReactors()
    {
        foreach (var reactor in Sums.Rooms.Where(Sums.IsReactor).Select(f => f.Id).ToList())
        {
            if (_optimized.Add(reactor) && PutOn(reactor, "Optimized", OptimizedReactor, "program (optimized)") is { } fault)
            {
                return fault;
            }
        }

        return null;
    }

    private string? HelpTheRoomsThatLack()
    {
        // As they stand before any help: what is ordered for one room is no reason yet to do something for the next.
        var firsts = Sums.Rooms.ToDictionary(room => room.Id, room => Sums.WorkOrderedOf(room).Order);
        return BringWhatNobodyMakes(firsts) ?? BreakARing(firsts);
    }

    /// <summary>
    /// For a room waiting for material nobody is making: mined material is supplied, a part is queued at the top, and
    /// what is left, Scrap, has its order cancelled and ordered again.
    /// </summary>
    private string? BringWhatNobodyMakes(IReadOnlyDictionary<ExecutorId, Order?> firsts)
    {
        foreach (var room in Sums.Rooms)
        {
            if (room.Wait != RoomWait.MissingMaterial || room.SomebodyIsMakingIt || room.Missing is not { } missing)
            {
                _blockedFor.Remove(room.Id);
                continue;
            }

            // Only a reading the room check accepts as true, held as long as the check takes to fail a
            // false one: a remedy any sooner would cancel the order of a room that says "nobody is
            // making it" beside a kit free in storage, and hide that stall as an ordinary re-order.
            if (_blockedFor.CountUp(room.Id) < RoomWitness.FalseCauseTicks || vessel.RoomWitness.FalseCause(Sums, room) is not null)
            {
                continue;
            }

            _blockedFor.Remove(room.Id);
            string? fault = null;
            if (Sums.IsMined(missing.Item))
            {
                fault = Supply(missing.Item, missing.Quantity);
            }
            else if (Sums.MadeByReactors(missing.Item))
            {
                // Never cancelled for: the reactor that would make it says what it lacks itself, and is
                // supplied above. A factory left waiting for what a reactor makes is a stall, and fails.
            }
            else if (firsts[room.Id] is not { } order)
            {
                // A task its program made for itself: no order waits for it.
            }
            else if (Sums.PartRecipe(missing.Item) is not null)
            {
                // One at a time: what it takes may be what the next room lacks.
                return QueuePartsFor(order, room, missing, "parts", "lacks");
            }
            else
            {
                fault = CancelAndOrderAgain(order, $"{room.Id} lacks {missing.Item} and nobody is making it", "reorder");
            }

            if (fault is not null)
            {
                return fault;
            }
        }

        return null;
    }

    /// <summary>
    /// For a room told somebody is making what it lacks, when every job that makes it sits behind a room's
    /// first job that waits too: the rooms wait on each other, and only the player can break it. The
    /// reading is the kernel's documented one (<see cref="RoomSums.SomebodyMakes"/> counts a job in another room even when
    /// that room is stuck), so this is a finding the measurements review reports, not a false cause
    /// the check fails on. So is a promise nobody keeps: a factory whose program has a line for the part and
    /// stands idle, because the question over the line is about its own work. The player queues the part at the top,
    /// or for what no factory makes cancels the waiting room's first order and orders it again.
    /// </summary>
    private string? BreakARing(IReadOnlyDictionary<ExecutorId, Order?> firsts)
    {
        var moving = RoomsThatWillMove();
        foreach (var room in Sums.Rooms)
        {
            if (room.Wait != RoomWait.MissingMaterial || !room.SomebodyIsMakingIt || room.Missing is not { } missing || moving.Contains(room))
            {
                _cycleFor.Remove(room.Id);
                continue;
            }

            if (_cycleFor.CountUp(room.Id) < CycleTicks)
            {
                continue;
            }

            _cycleFor.Clear();
            return firsts[room.Id] is not { } order ? null
                : Sums.PartRecipe(missing.Item) is not null ? QueuePartsFor(order, room, missing, "parts (promised)", "was promised")
                : CancelAndOrderAgain(order, $"{room.Id} lacks {missing.Item}, told somebody is making it, and every maker waits behind a room's first job that waits too", "cycle");
        }

        return null;
    }

    /// <summary>
    /// The rooms that will move without the player: every room not waiting for material, one whose missing material a
    /// passive source makes or the player mines (supplying it is a remedy), and, until nothing changes, one whose missing
    /// material another room that will move has in work or would come to, a factory only once it is done with what it is on:
    /// a free one that meant to would have begun. Those are the two <see cref="RoomSums.SomebodyMakes"/> asks by: counting every line of every program here, the player took an idle third factory for help and never broke
    /// a ring of two (issue #116). A room on <c>MissingMaterial</c> outside the set waits on rooms that wait on it, or on
    /// rooms that do.
    /// </summary>
    private HashSet<FacilityInstance> RoomsThatWillMove()
    {
        var rooms = Sums.Rooms.ToList();
        var moving = rooms.Where(r => r.Wait != RoomWait.MissingMaterial || r.Missing is null
                || Sums.MadePassively(r.Missing.Value.Item) || Sums.IsMined(r.Missing.Value.Item))
            .ToHashSet();
        for (var changed = true; changed;)
        {
            changed = false;
            foreach (var room in rooms.Where(r => !moving.Contains(r)))
            {
                var item = room.Missing!.Value.Item;
                changed |= (Sums.OnItsWayToStorage(item)
                    || moving.Any(m => Sums.HasInWork(m, room, item) || ((Sums.IsReactor(m) || m.Batch is not null) && Sums.AnswersTheNeed(m, room, item)))) && moving.Add(room);
            }
        }

        return moving;
    }

    /// <summary>Queues a part at the top for a room's order, counted under <paramref name="remedy"/>.</summary>
    private string? QueuePartsFor(Order order, FacilityInstance room, ItemAmount missing, string remedy, string why)
    {
        if (++_reorders > MostReorders)
        {
            return $"more than {MostReorders} parts queued and new orders; the last because {room.Id} {why} {missing.Item}";
        }

        Count(remedy, order.Id);
        return vessel.QueueParts(room, missing, 0);
    }

    /// <summary>
    /// For a room told the reactors are making something else first. While the open orders take more metal than
    /// storage can hold the need for it never ends, and a program that asks for metal first never comes to
    /// Technical Materials. The player reads that on the screen and nothing else here, so a session that
    /// finishes by it also shows that the sentence is enough to get out by.
    /// </summary>
    private string? PutTechnicalMaterialsFirst()
    {
        foreach (var room in Sums.Rooms)
        {
            if (room.Wait != RoomWait.MissingMaterial || room.Missing?.Item != DefaultVessel.TechnicalMaterials)
            {
                _behindFor.Remove(room.Id);
                continue;
            }

            // Not started again when it is told something else for a moment: a lone reactor between two batches of
            // metal is making nothing.
            if (Engine.Snapshot.Executor(room.Id)?.Room?.Help is { Kind: HelpKind.Behind, Facilities: var named } && _behindFor.CountUp(room.Id) >= CycleTicks)
            {
                _behindFor.Clear();
                return MakeTechnicalFirst(named[0], room.Id);
            }
        }

        return null;
    }

    /// <summary>Gives a reactor <see cref="TechnicalFirst"/>, written the first time.</summary>
    private string? MakeTechnicalFirst(ExecutorId reactor, ExecutorId waiting)
    {
        vessel.Note($"remedy: {waiting} waits for Technical Materials and is told {reactor} makes something else first");
        return PutOn(reactor, "Technical first", optimized ? new[] { TechnicalFirst[0], LoadDustOnlyWhenFull } : TechnicalFirst, "program");
    }

    /// <summary>Puts a reactor on a program of the player's, written the first time, and counts it under <paramref name="remedy"/>.</summary>
    private string? PutOn(ExecutorId reactor, string name, IReadOnlyList<ProgramRule> rules, string remedy)
    {
        if (State.Programs.Written.All(p => p.Label != name)
            && (!vessel.Do(new AddProgram(FacilityType.MatterReactor, name, rules), out var fault) || fault is not null))
        {
            return fault;
        }

        if (vessel.Do(new SetRoomProgram(reactor, State.Programs.Written.Single(p => p.Label == name).Id), out fault))
        {
            Count(remedy);
        }

        return fault;
    }

    /// <summary>
    /// For reactors waiting on the extractor for more than it gathers in a long while: the player mines, as
    /// the plan's warning said to, and they turn to the mined material by themselves.
    /// </summary>
    private string? MineForTheReactors()
    {
        foreach (var room in Sums.Rooms.Where(f => Sums.IsReactor(f) && f.Wait == RoomWait.MissingMaterial))
        {
            var mined = Sums.ReadingOf(room).AnyOf.Where(Sums.IsMined).ToList();
            if (mined.Count > 0 && Sums.RecipesOf(room).Select(r => r.Output.Item).Distinct().Sum(i => Math.Max(0, Sums.StillToMake(i, room.Id))) > PassiveBacklogLimit)
            {
                return Supply(mined[0], MinedDeposit);
            }
        }

        return null;
    }

    /// <summary>
    /// For an order whose goods are made and free in storage, with nothing on its way, for a slot that is bare
    /// (finding 6 of the measurements review): a bare slot's supply line is laid only when its space is prepared, and an
    /// order for it is accepted before then, so the player prepares the space. Nothing else is done for
    /// an order that cannot be sent; one that never finishes is a failure.
    /// </summary>
    private string? PrepareTheBareSlots()
    {
        foreach (var order in State.Orders.Ranked.ToList())
        {
            if (!CannotBeSent(order))
            {
                _unsendableFor.Remove(order.Id);
                continue;
            }

            if (_unsendableFor.CountUp(order.Id) < UnsendableTicks)
            {
                continue;
            }

            _unsendableFor.Remove(order.Id);
            if (BareSlotOf(order) is not { } bare)
            {
                continue;
            }

            vessel.Note($"remedy: order #{order.Id} waits on {bare.Id}, which is bare");
            if (vessel.Do(new PrepareSpace(bare.Id), out var fault))
            {
                Count("prepare", order.Id);
            }

            if (fault is not null)
            {
                return fault;
            }
        }

        return null;
    }

    /// <summary>The bare slot a slot order sends to, if its slot is bare.</summary>
    private FacilityInstance? BareSlotOf(Order order) =>
        Sums.Storage.DestinationOf(order) is { } to
            ? State.Vessel.Facilities.FirstOrDefault(f => f.LocalStorage == to && !f.Built && f.Space.State == SpaceState.Bare)
            : null;

    /// <summary>
    /// Whether a slot order's goods are all made and free in storage, nothing of it is on its way, and its
    /// slot has no room for them.
    /// </summary>
    private bool CannotBeSent(Order order)
    {
        if (order.Held || Sums.Storage.DestinationOf(order) is not { } to || to == Sums.Hold
            || Catalog.Item(order.Goal.Item)!.Bot
            || Sums.HasWorkLeft(order)
            || Sums.Hauls(HaulPurpose.Delivery).Any(h => h.ForOrder == order.Id))
        {
            return false;
        }

        return Sums.FreeInHold(order.Goal.Item) > 0 && (BareSlotOf(order) is not null || Sums.Storage.RoomToSend(to, order.Goal.Item, Array.Empty<ItemAmount>()) == 0);
    }

    /// <summary>
    /// For an order with no job left that waits for stock: the free stock no task asks for, for a storage order,
    /// stock free to send for a slot's. Mined material is supplied, passively made material comes by
    /// itself, and anything else nobody is making is cancelled and ordered again.
    /// </summary>
    private string? HelpTheOrdersThatWaitForStock()
    {
        foreach (var order in State.Orders.Ranked.ToList())
        {
            if (!WaitsForStock(order, out var short_))
            {
                _starvedFor.Remove(order.Id);
                continue;
            }

            if (_starvedFor.CountUp(order.Id) < StarvedTicks)
            {
                continue;
            }

            _starvedFor.Remove(order.Id);
            var item = order.Goal.Item;
            var fault = Sums.IsMined(item) ? Supply(item, short_)
                : Sums.MadePassively(item) || Sums.SomebodyMakes(null, item) ? null
                : CancelAndOrderAgain(order, $"order #{order.Id} waits for {short_} of {item} and nobody is making it", "reorder (stock gone)");
            if (fault is not null)
            {
                return fault;
            }
        }

        return null;
    }

    /// <summary>
    /// Whether an order has no job left and waits for stock it is short of, and how much: for a storage
    /// order its goal less the free stock no task asks for, for a slot's its undelivered goal when nothing of it is free. A
    /// stock order of what a reactor makes is done when its runs are home, whatever storage then holds.
    /// </summary>
    private bool WaitsForStock(Order order, out long short_)
    {
        short_ = 0;
        var item = order.Goal.Item;
        if (order.Held || Sums.HasWorkLeft(order) || Sums.MadeByReactors(item) || Catalog.Item(item)!.Bot)
        {
            return false;
        }

        if (order.Destination is null && order.AssemblyTarget is null)
        {
            short_ = order.Goal.Quantity - Sums.NobodyAsksFor(item);
            return short_ > 0;
        }

        short_ = order.Goal.Quantity - order.Delivered - Sums.OnItsWayFor(order);
        return short_ > 0 && Sums.FreeInHold(item) == 0;
    }

    /// <summary>Supplies mined material, as a mission would bring it: at least a trip's worth, as much as storage takes.</summary>
    private string? Supply(ItemId item, long quantity)
    {
        // Too little room for what is lacking: make room by ejecting something else first, never the
        // material being supplied, or a sliver supplied and then ejected again would go round for ever.
        var room = Engine.Room(Sums.Hold, item);
        if (room < quantity || room <= 0)
        {
            return Eject(except: item);
        }

        vessel.Supply(item, Math.Min(Math.Max(quantity, MinedDeposit), room));
        Count("supply");
        return null;
    }

    /// <summary>
    /// Whether something waits on full storage: a line into the hold or a passive source stopped for room
    /// (finding 2), a room reading it, an unload or a return that cannot load for room at home, or a hold
    /// full to the permille.
    /// </summary>
    private bool StorageIsFull() =>
        State.Tasks.All.Any(t => !t.IsFinished && t.Script.Action is Transfer { To: var to } && to == Sums.Hold && t.LastReason == PostponeReason.DestinationFull)
        || State.Vessel.Facilities.Any(f => f.Built && f.BlockReason == PostponeReason.DestinationFull)
        || State.Vessel.Facilities.Any(f => f.Built && f.Wait == RoomWait.StorageFull)
        || Sums.Hauls(HaulPurpose.Unload).Any(h => h.LastReason == PostponeReason.DestinationFull)
        || State.Missions.Missions.Any(m => m.Phase == MissionPhase.Unloading)
        || Sums.Storage.FillPermille(Sums.Hold) >= StorageArchetype.FullHold;

    /// <summary>
    /// Ejects a portion of something in storage, chosen as a person would: the raw materials first (Matter
    /// Mix, then void dust, then metal), which a trip or the extractor brings back; then Scrap; then a good no
    /// unfinished order counts on (its goal, or an input of a job it still has to run) and no program keeps in storage;
    /// then any good. What a program keeps it makes again: thrown out first, a written program's bulkheads took the metal
    /// the last order waited for, over and over, beside ten units nobody wanted (Stocked seed 1849, issue #116).
    /// Never what a waiting room is missing: ejecting the void dust a reactor waits on, as the extractor
    /// brings it, went round for ever (Unfinished seed 10). A counted good goes five pieces at a time.
    /// </summary>
    private string? Eject(ItemId? except = null)
    {
        var waitedFor = State.Vessel.Facilities.Where(f => f.Built && f.Wait == RoomWait.MissingMaterial && f.Missing is not null)
            .Select(f => f.Missing!.Value.Item).ToHashSet();
        var countedOn = State.Orders.Ranked.Select(o => o.Goal.Item)
            .Concat(Sums.OpenJobs().SelectMany(open => Sums.RecipeOf(open.Job).Inputs).Select(i => i.Item))
            .Concat(Sums.Rooms.SelectMany(Sums.StepsOf).OfType<SetJob>().Where(j => j.Size.Kind != SizeKind.UpToNeed).Select(j => j.Product))
            .ToHashSet();

        var goods = Catalog.Items.Where(i => !i.Bot).Select(i => i.Id).ToList();
        var choices = RawMaterials
            .Concat(Catalog.Scrap is { } scrap ? new[] { scrap } : Array.Empty<ItemId>())
            .Concat(goods.Where(i => !countedOn.Contains(i)))
            .Concat(goods)
            .Distinct()
            .Where(i => i != except && !waitedFor.Contains(i));
        foreach (var item in choices)
        {
            var free = Sums.FreeInHold(item);
            if (free > 0)
            {
                var portion = Math.Min(free, Catalog.Item(item)!.Unit == ItemUnit.Count ? CountedEjectPortion : EjectPortion);
                if (vessel.Do(new EjectStock(item, portion), out var fault))
                {
                    Count("eject");
                }

                return fault;
            }
        }

        return null;
    }

    /// <summary>
    /// Cancels an order and orders it again (<see cref="RequestAgain"/>), planned from what storage holds
    /// now, counting it under <paramref name="remedy"/>. A recycling is not cancelled while its Scrap is
    /// still coming, and is ordered again without its recipe when none is (<c>reorder (other recipe)</c>);
    /// only an order for what nothing aboard makes is not ordered again (<c>dropped (nothing makes it)</c>);
    /// a new plan refused fails the session with the refusal, because giving up on it in silence would
    /// hide a refusal a player meets (ruling R19).
    /// </summary>
    private string? CancelAndOrderAgain(Order order, string why, string remedy)
    {
        // Ruling R19, 1: an order placed on a recipe whose input nothing aboard makes (a recycling, on
        // Scrap) is not cancelled while some of that input is still coming: Scrap a cancel left in a room,
        // or on its way home. The player waits for it.
        if (UnmadeInput(order) is { } input && Coming(input) > 0)
        {
            if (_waitedOn.Add(order.Id))
            {
                vessel.Note($"waits: {why}, and {Coming(input)} of {input} is on its way");
            }

            return null;
        }

        if (++_reorders > MostReorders)
        {
            return $"more than {MostReorders} cancels and new orders; the last because {why}";
        }

        vessel.Note($"remedy: {why}");
        if (!vessel.Do(new CancelOrder(order.Id), out var fault))
        {
            return fault ?? $"the cancel of #{order.Id} was refused";
        }

        if (fault is not null)
        {
            return fault;
        }

        if (RequestAgain(order) is not { } request)
        {
            Count(remedy, order.Id);
            return null;
        }

        // A new plan refused is not given up on: the session fails with the refusal's reason, so a
        // refusal a player would meet is reported, not excused.
        var plan = Engine.PlanOrder(request);
        var goal = request.Goal;
        if (plan.Refusal is { } refusal)
        {
            return $"order #{order.Id} was cancelled to be ordered again ({remedy}: {why}), and its new plan, {WatchedVessel.Words(request.Goal, request.Destination)}, was refused: {refusal}";
        }

        // Ruling R19, 3: only an order whose goal nothing aboard makes (Scrap itself, finding 5) is
        // dropped; there is nothing to order again.
        if (request is { Design: null, Refit: null } && Sums.NothingMakes(goal.Item) && Sums.NobodyAsksFor(goal.Item) < goal.Quantity)
        {
            vessel.Note($"not ordered again: nothing aboard makes {goal.Item}");
            Count(remedy, order.Id);
            Count("dropped (nothing makes it)", order.Id);
            return null;
        }

        // Ruling R19, 2: an order whose recipe is short of what nothing aboard makes, with none of it
        // coming (above), is ordered again without the recipe, an ordinary plan, keeping its rooms where
        // the new plan can use them. It must then finish like any order.
        var counted = remedy;
        if (request.Recipe is not null && plan.Takes.Any(t => t.Lacked > 0 && Sums.NothingMakes(t.Item)))
        {
            request = request with { Recipe = null };
            plan = Engine.PlanOrder(request);
            if (plan.Refusal is { } other)
            {
                return $"order #{order.Id} was cancelled to be ordered again ({remedy}: {why}) without its recipe, and its new plan, {WatchedVessel.Words(request.Goal, request.Destination)}, was refused: {other}";
            }

            counted = "reorder (other recipe)";
        }

        Count(counted, order.Id);
        vessel.Do(new PlaceOrder(plan), out fault);
        return fault;
    }

    /// <summary>The first input nothing aboard makes of the recipe an order was placed with, or null.</summary>
    private ItemId? UnmadeInput(Order order) =>
        vessel.PlacedAs(order.Id)?.Recipe is { } recipe
            ? Catalog.Schematics.Get(recipe).Inputs.Select(i => (ItemId?)i.Item).FirstOrDefault(i => Sums.NothingMakes(i!.Value))
            : null;

    /// <summary>
    /// How much of an item is on its way to storage without the player: Scrap a cancel left waiting in a
    /// room, and what returns home still carry, unloaded or aboard.
    /// </summary>
    private long Coming(ItemId item) =>
        (item == Catalog.Scrap ? State.Vessel.Facilities.Sum(f => f.PendingScrap) : 0)
        + Sums.Hauls(HaulPurpose.Return).Where(h => h.Transfer.Item == item).Sum(RoomSums.NotLanded);

    /// <summary>
    /// What a cancelled order is ordered again as: the same goal for a storage order, the same refit unless its bot has it
    /// already, the same design for a bot not made yet, and for a slot's what is not delivered or on its way, no more than
    /// the slot is still owed; null when nothing is left to order.
    /// </summary>
    private OrderRequest? RequestAgain(Order order)
    {
        var goal = order.Goal;
        if (vessel.PlacedAs(order.Id) is { Refit: { } wanted } refit)
        {
            return State.Bots.Bots.Any(b => b.Id == wanted.Bot && b.Build == wanted.To) ? null : refit;
        }

        if (vessel.PlacedAs(order.Id) is { Design: not null } bot)
        {
            // A bot made, on its way or waiting to be put down, lands in the hangar after the cancel too, so it is not
            // ordered again: the second would be refused for want of the place the first one has.
            var job = State.Tasks.Task(order.Jobs.Single());
            return job is null || job.LotsDone > 0 || job.RunAwaitingDeposit ? null : bot;
        }

        if (order.Destination is not null || order.AssemblyTarget is not null)
        {
            var unsent = goal.Quantity - order.Delivered - Sums.OnItsWayFor(order);
            var left = unsent;
            if (State.Vessel.Preparation is { } preparation && preparation.Material == goal.Item && order.AssemblyTarget is { } slot)
            {
                left = Math.Min(left, Engine.Owed(slot) + (order.IsFinished ? 0 : unsent));
            }

            goal = goal with { Quantity = left };
        }

        // The recipe and rooms the order was placed with are kept, so the order placed again is the one
        // cancelled, planned from what storage holds now.
        var asked = vessel.PlacedAs(order.Id);
        return goal.Quantity > 0 ? new OrderRequest(goal, order.Destination, order.AssemblyTarget, asked?.Recipe, asked?.Rooms) : null;
    }
}
