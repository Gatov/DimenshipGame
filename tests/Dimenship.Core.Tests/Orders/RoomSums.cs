using Dimenship.Core.Content;
using Dimenship.Core.Production;
using Dimenship.Core.Programs;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.Core.Tests.Simulation;

namespace Dimenship.Core.Tests.Orders;

/// <summary>
/// What random play works out for itself of a world as it stands: what each room's program comes to, what the tasks ask for and are given, what
/// is still to be made of an item, what of it is on its way, and who would make it. <see cref="RoomWitness"/> holds the rooms to these sums, and
/// the players act on them.
/// <para>
/// They are taken from the orders, the storages and the programs' own rules, and never from the kernel's sum (<c>Needs</c>), its dealing
/// (<c>Bookings</c>), its call (<c>RoomCall</c>) or its list of what a room is on (<c>RoomList</c>), which the checks are there to hold: a sum
/// that asked one of those would agree with whatever it forgot. Test support.
/// </para>
/// </summary>
internal sealed class RoomSums(SimulationEngine engine, BotWitness bots)
{
    private HashSet<ItemId> _passive = new();
    private long _passiveAt = -1;

    public SimulationEngine Engine => engine;

    public ContentCatalog Catalog => engine.Catalog;

    public WorldState State => engine.State;

    public StorageId Hold => State.Vessel.Hold;

    /// <summary>What a storage has room for, which these sums take as the kernel says it.</summary>
    public StorageMath Storage { get; } = Collaborators.Over(engine.Catalog, engine.State).Storage;

    private FacilityProgram ProgramOf(FacilityInstance room) => State.ProgramOf(Catalog, room.Program!.Value)!;

    public IEnumerable<RuleStep> StepsOf(FacilityInstance room) => ProgramPath.All(ProgramOf(room).Rules).Select(s => s.Step);

    /// <summary>The built facilities that run a program and take orders.</summary>
    public IEnumerable<FacilityInstance> Rooms => State.Vessel.Facilities.Where(f => f.Built && KindOf(f).IsRoom());

    public FacilityArchetype KindOf(FacilityInstance facility) => Catalog.Facility(facility.Archetype)!;

    public List<FacilityInstance> Docks() =>
        State.Vessel.Facilities.Where(f => KindOf(f).Type == FacilityType.MissionDock).ToList();

    public bool IsReactor(FacilityInstance room) => KindOf(room).IsRoom() && KindOf(room).Type == FacilityType.MatterReactor;

    public List<StoredItem> StockOf(StorageId storage) => State.Vessel.Storages.First(s => s.Id == storage).Stock;

    private StorageId HomeOf(ItemId item) =>
        Catalog.Item(item)!.Bot ? State.Vessel.Facilities.First(f => f.Hangar is not null).Hangar!.Value : Hold;

    public long FreeInHold(ItemId item) => Math.Max(0, engine.Available(Hold, item) - Storage.SetAside(Hold, item));

    /// <summary>The free stock left once every task has what it asks for: all an order may count of its own goal.</summary>
    public long NobodyAsksFor(ItemId item) => Math.Max(0, FreeInHold(item) - AskedFor(item));

    public IEnumerable<TaskInstance> Hauls(HaulPurpose purpose) =>
        State.Tasks.All.Where(t => t.Purpose == purpose && !t.IsFinished);

    /// <summary>How much of what a haul is to bring has not been put down yet.</summary>
    public static long NotLanded(TaskInstance haul) => (haul.Transfer.Quantity ?? 0) - haul.MovedQuantity;

    /// <summary>What a room is to send home of an item and has not loaded.</summary>
    private long Leaving(FacilityInstance room, ItemId item) =>
        Hauls(HaulPurpose.Return).Where(h => h.Transfer.From == room.LocalStorage && h.Transfer.Item == item)
            .Sum(h => (h.Transfer.Quantity ?? 0) - h.LoadedQuantity);

    /// <summary>What is on its way to where an order sends its goods.</summary>
    public long OnItsWayFor(Order order) => Hauls(HaulPurpose.Delivery).Where(h => h.ForOrder == order.Id).Sum(NotLanded);

    /// <summary>What a job takes and makes: the catalog's recipe, or what a bot's parts come to by the ledger's own sum.</summary>
    public SchematicDefinition RecipeOf(TaskInstance job) => MaterialLedger.Recipe(Catalog, job.Job);

    /// <summary>The Scrap a run will leave beside what it makes, which only a refit's does.</summary>
    private long ScrapLeftBy(TaskInstance job) => job.Job is Refit refit && Catalog.Scrap is not null ? MaterialLedger.ScrapOf(Catalog, refit) : 0;

    /// <summary>What a lot puts in its room of an item, a refit's Scrap included.</summary>
    public long MadeByARun(TaskInstance job, ItemId item) =>
        (RecipeOf(job).Output is var output && output.Item == item ? output.Quantity : 0) + (item == Catalog.Scrap ? ScrapLeftBy(job) : 0);

    /// <summary>The most lots a machine makes of a recipe in a run, by the ledger's sum.</summary>
    public long FullRun(FacilityInstance room, SchematicDefinition recipe) => MaterialLedger.FullRun(engine, room, recipe);

    /// <summary>What a lot of a recipe takes of an item.</summary>
    public static long Takes(SchematicDefinition recipe, ItemId item) => recipe.Inputs.Where(i => i.Item == item).Sum(i => i.Quantity);

    /// <summary>The recipes a room of this kind has for an item.</summary>
    public IEnumerable<SchematicDefinition> Recipes(FacilityInstance room, ItemId item) =>
        Catalog.Schematics.All.Where(r => r.Output.Item == item && r.RequiredFacilityType == KindOf(room).Type);

    /// <summary>The recipe a factory makes a part by, or null for what no factory makes unasked.</summary>
    public SchematicDefinition? PartRecipe(ItemId item) => Catalog.Schematics.All.FirstOrDefault(s =>
        s.Output.Item == item && !s.ByRequestOnly && s.RequiredFacilityType == FacilityType.Factory);

    public bool MadeByReactors(ItemId item) =>
        Catalog.Schematics.All.Any(s => s.Output.Item == item && !s.ByRequestOnly && s.RequiredFacilityType == FacilityType.MatterReactor);

    /// <summary>Whether a site yields the item: material only a mission brings.</summary>
    public bool IsMined(ItemId item) => Catalog.Strata.Any(s => s.Brings.Any(y => y.Item == item));

    public bool MadePassively(ItemId item)
    {
        if (_passiveAt != State.Clock.Tick)
        {
            _passiveAt = State.Clock.Tick;
            _passive = State.Vessel.Facilities.Where(f => f.Built && !KindOf(f).Commandable).SelectMany(f => f.Queue)
                .Select(State.Tasks.Task).OfType<TaskInstance>().Where(t => t.IsJob).Select(t => RecipeOf(t).Output.Item).ToHashSet();
        }

        return _passive.Contains(item);
    }

    /// <summary>Whether nothing aboard makes an item: not mined, not made passively, and no recipe's output (Scrap).</summary>
    public bool NothingMakes(ItemId item) =>
        !IsMined(item) && !MadePassively(item) && !Catalog.Schematics.All.Any(s => s.Output.Item == item);

    /// <summary>The unfinished jobs of the orders, down the ranking, held orders' among them.</summary>
    public IEnumerable<(Order Order, TaskInstance Job)> OpenJobs() =>
        from order in State.Orders.Ranked
        from id in order.Jobs
        let job = State.Tasks.Task(id)
        where job is { IsFinished: false }
        select (order, job);

    public bool HasWorkLeft(Order order) => order.Jobs.Any(id => State.Tasks.Task(id) is { IsFinished: false });

    /// <summary>The ordered job a room is on and its order, or neither when it has none that is not held, and whether it has held ones only.</summary>
    public readonly record struct OrderedWork(TaskInstance? Job, Order? Order, bool OnlyHeld);

    /// <summary>
    /// What the orders have for a room: the first job of its own down the ranking, a held order passed over (room programs spec, Decision 2).
    /// Taken from the ranking here, and never from the kernel's list of it (<c>RoomList</c>), or a room on the wrong job would be judged by the
    /// same wrong job.
    /// </summary>
    public OrderedWork WorkOrderedOf(FacilityInstance room)
    {
        var its = OpenJobs().Where(open => open.Job.ExecutorId == room.Id).ToList();
        var (order, job) = its.FirstOrDefault(open => !open.Order.Held);
        return new OrderedWork(job, order, job is null && its.Count > 0);
    }

    /// <summary>A task asking for material: an order's job at the lots nothing has been called for, or one a program made.</summary>
    public sealed record Ask(ExecutorId Room, SchematicDefinition Recipe, long Lots, TaskInstance? Job)
    {
        public long Of(ItemId item) => Lots * Takes(Recipe, item);
    }

    /// <summary>The orders' jobs that ask for material, top first; a held order asks for nothing.</summary>
    private IEnumerable<Ask> AskedByOrders()
    {
        foreach (var (_, job) in OpenJobs().Where(open => !open.Order.Held))
        {
            var batch = State.Vessel.Facilities.FirstOrDefault(f => f.Batch?.Job == job.Id)?.Batch;
            var called = (batch is null ? 0 : batch.Lots - batch.StartedLots) + (job.RunActive || job.RunAwaitingDeposit ? job.RunLots : 0);
            var lots = job.Lots!.Value - job.LotsDone - called;
            if (lots > 0)
            {
                yield return new Ask(job.ExecutorId, RecipeOf(job), lots, job);
            }
        }
    }

    /// <summary>The tasks programs made that have not begun, with <paramref name="its"/> for what one room's cycle has made so far.</summary>
    private IEnumerable<Ask> AskedByPrograms(ExecutorId? cycling = null, IReadOnlyList<ProgramTask>? its = null) =>
        State.Vessel.Facilities.Where(f => f.Built).SelectMany(f => (its is not null && f.Id == cycling ? its : f.Standing)
            .Select(t => new Ask(f.Id, Catalog.Schematics.Get(t.Recipe), t.Lots, null)));

    /// <summary>What every task together asks for of an item, <paramref name="its"/> standing in for what one room's program had made.</summary>
    private long AskedFor(ItemId item, ExecutorId? cycling = null, IReadOnlyList<ProgramTask>? its = null) =>
        AskedByOrders().Concat(AskedByPrograms(cycling, its)).Sum(a => a.Of(item));

    /// <summary>
    /// How much of an item is still to be made, as <paramref name="asking"/> reads it (tasks book their material spec,
    /// Decision 3): what tasks lack, which is what they ask for beyond storage's free stock whoever is dealt it, less what
    /// is on the way.
    /// </summary>
    public long StillToMake(ItemId item, ExecutorId? asking, IReadOnlyList<ProgramTask>? its = null)
    {
        var lacked = AskedFor(item, asking, its) - FreeInHold(item);
        return lacked <= 0 ? 0 : Math.Max(0, lacked - OnTheWay(item, asking));
    }

    /// <summary>The same sum left below nothing when there is more than enough, for a check that adds back what a tick changed.</summary>
    public long AskedLessWhatThereIs(ItemId item, ExecutorId asking) => AskedFor(item) - FreeInHold(item) - OnTheWay(item, asking);

    /// <summary>
    /// What will reach storage of an item for whoever lacks it: the runs of batches called, what rooms will send home,
    /// returns and unloadings, and the tasks other rooms' programs have made and not begun. An order's runs not called for
    /// are not on the way, and neither are the goods of one that sends them on.
    /// </summary>
    private long OnTheWay(ItemId item, ExecutorId? asking)
    {
        var sum = AskedByPrograms().Where(a => a.Room != asking && a.Recipe.Output.Item == item).Sum(a => a.Lots * a.Recipe.Output.Quantity);
        foreach (var room in Rooms)
        {
            var job = room.Batch is { } held ? State.Tasks.Task(held.Job) : null;
            if (job is not null && SentElsewhere(State.Orders.Owning(job.Id), item))
            {
                continue;
            }

            sum += WillGoHome(room, item, landed: false);
            if (job is not null && RecipeOf(job).Output is { } output && output.Item == item)
            {
                sum += (room.Batch!.Lots - room.Batch.StartedLots + (IsRunning(room, job) ? job.RunLots : 0)) * output.Quantity;
            }
        }

        return sum + State.Tasks.All
            .Where(t => !t.IsFinished && t.Purpose is HaulPurpose.Return or HaulPurpose.Unload && t.Transfer.Item == item && t.Transfer.To == Hold
                && !(t.ForOrder is { } order && SentElsewhere(State.Orders.Find(order), item)))
            .Sum(NotLanded);
    }

    /// <summary>Whether an item is what an unfinished order sends on to a slot or the hangar, and so nobody else's.</summary>
    public bool SentElsewhere(Order? order, ItemId item) =>
        order is { IsFinished: false } && order.Goal.Item == item
        && (order.AssemblyTarget is not null || (order.Destination is { } to && to != Hold) || Catalog.Item(item)!.Bot);

    /// <summary>
    /// Storage's free stock dealt out from the top order down (tasks book their material spec, Decision 2), a program's task
    /// just before the first task that is short of what it makes, and the rest of them last. Answers what each was given.
    /// </summary>
    private List<(Ask Ask, Dictionary<ItemId, long> Given)> Deal(ExecutorId cycling, IReadOnlyList<ProgramTask> its)
    {
        var left = Catalog.Items.ToDictionary(i => i.Id, i => FreeInHold(i.Id));
        var parts = AskedByPrograms(cycling, its).ToList();
        var dealt = new List<(Ask, Dictionary<ItemId, long>)>();
        foreach (var ask in AskedByOrders().ToList())
        {
            Give(ask);
        }

        while (parts.Count > 0)
        {
            Give(Next(0));
        }

        return dealt;

        Ask Next(int at)
        {
            var part = parts[at];
            parts.RemoveAt(at);
            return part;
        }

        void Give(Ask ask)
        {
            while (ask.Recipe.Inputs.Where(i => ask.Of(i.Item) > left[i.Item])
                       .Select(i => parts.FindIndex(p => p.Recipe.Output.Item == i.Item)).Where(at => at >= 0).ToList() is { Count: > 0 } first)
            {
                Give(Next(first[0]));
            }

            var given = new Dictionary<ItemId, long>();
            foreach (var input in ask.Recipe.Inputs)
            {
                given[input.Item] = Math.Min(ask.Of(input.Item), left[input.Item]);
                left[input.Item] -= given[input.Item];
            }

            dealt.Add((ask, given));
        }
    }

    /// <summary>
    /// A job a room's program comes to: what it makes, how much its line says with the need it read, the order's job when it
    /// is one, and the recipe when there is no choice of one.
    /// </summary>
    public sealed record Comes(ItemId Item, JobSize Size, long Need, TaskInstance? Ordered, SchematicDefinition? Recipe);

    /// <summary>The lots a line's number comes to.</summary>
    public long Most(FacilityInstance room, JobSize size, SchematicDefinition recipe) =>
        size.Unit == SizeUnit.FullRuns ? size.Number * FullRun(room, recipe) : LotsOf(size.Number, recipe);

    private static long LotsOf(long amount, SchematicDefinition recipe) => (amount + recipe.Output.Quantity - 1) / recipe.Output.Quantity;

    /// <summary>The lots a job is for by one recipe: what its line says, what is needed, and what is left of the order's.</summary>
    private long Wanted(FacilityInstance room, Comes job, SchematicDefinition recipe)
    {
        var lots = job.Size.Kind == SizeKind.All ? long.MaxValue : Most(room, job.Size, recipe);
        lots = job.Size.Kind == SizeKind.UpToNeed ? Math.Min(lots, LotsOf(job.Need, recipe)) : lots;
        return job.Ordered is { } ordered ? Math.Min(lots, ordered.Lots!.Value - ordered.LotsDone) : lots;
    }

    /// <summary>
    /// A room's cycle by these sums: each job line reached sets the job, nothing included, and the last load
    /// line reached is the load (named rules spec, Decision 3), written here again rather than read off the kernel.
    /// </summary>
    public sealed class Eyes(RoomSums sums, FacilityInstance room, TaskInstance? ordered) : IProgramCycle
    {
        private readonly List<ProgramTask> _made = new();

        public Comes? Job { get; private set; }

        public LoadJob? Load { get; private set; }

        /// <summary>What was set aside for the job's own task, or null when it has none: a product made several ways is no task yet.</summary>
        private (Ask Ask, Dictionary<ItemId, long> Given)? Own => Job is not { Recipe: { } recipe } job ? null
            : sums.Deal(room.Id, _made)
                .Where(d => job.Ordered is { } mine ? d.Ask.Job == mine : d.Ask.Job is null && d.Ask.Room == room.Id && d.Ask.Recipe.Id == recipe.Id)
                .Select(d => ((Ask, Dictionary<ItemId, long>)?)d).FirstOrDefault();

        public void Do(RuleStep action)
        {
            switch (action)
            {
                case TakeOrderedWork take:
                    Job = ordered is null ? null : new Comes(sums.RecipeOf(ordered).Output.Item, take.Size, 0, ordered, sums.RecipeOf(ordered));
                    break;
                case SetJob set:
                    var need = Need(set.Product);
                    if (set.Size.Kind == SizeKind.UpToNeed && need <= 0)
                    {
                        Job = null;
                        break;
                    }

                    var ways = sums.Recipes(room, set.Product).Where(r => !r.ByRequestOnly).ToList();
                    Job = new Comes(set.Product, set.Size, need, null, ways.Count == 1 ? ways[0] : null);
                    if (Job.Recipe is { } recipe)
                    {
                        // One task a recipe, resized where it stands by a second line for the same product.
                        var at = _made.FindIndex(t => t.Recipe == recipe.Id);
                        _made.Insert(at < 0 ? _made.Count : at, new ProgramTask(recipe.Id, (int)sums.Wanted(room, Job, recipe)));
                        if (at >= 0)
                        {
                            _made.RemoveAt(at + 1);
                        }
                    }

                    break;
                case LoadJob load:
                    Load = load;
                    break;
            }
        }

        public bool Holds(Fact fact) => fact switch
        {
            Fact.HasNoJob => room.Batch is null && room.PendingScrap == 0 && Job is null,
            Fact.HasOrderedWork => ordered is not null,
            Fact.JobNeedsMaterial => Job is not null,
            Fact.JobIsOrderedWork => Job?.Ordered is not null,
            Fact.JobLacksMaterial => Own is { } own
                && own.Ask.Recipe.Inputs.Any(i => own.Given[i.Item] < Math.Min(sums.FullRun(room, own.Ask.Recipe), own.Ask.Lots) * i.Quantity),
            _ => throw new ArgumentOutOfRangeException(nameof(fact), fact, null),
        };

        public long Need(ItemId item) => sums.StillToMake(item, room.Id, _made);

        /// <summary>What no task booked, and what the job's own did.</summary>
        public long Stock(ItemId item) =>
            Math.Max(0, sums.FreeInHold(item) - sums.AskedFor(item, room.Id, _made)) + (Own?.Given.GetValueOrDefault(item) ?? 0);

        public int StoragePercentFull => (int)(sums.Storage.FillPermille(sums.Hold) / 10);

        public int CargoPercentFull => 0;

        public int ArmourPercent => 0;

        public long? TargetDistance => null;

        public bool Any(TargetKindId kind, IReadOnlyList<TargetStage> where) => false;

        public bool? StockCovers(ItemId item, int runs) =>
            Job is not { } job ? null
            : sums.TakenBy(room, job, item, runs) is > 0 and var takes && Stock(item) >= takes;
    }

    /// <summary>What an empty room's program comes to this cycle: its job, or null for nothing, its load, and what read short.</summary>
    public (Comes? Job, LoadJob? Load, IReadOnlyList<StockCovers> Unmet, Eyes Eyes) CycleOf(FacilityInstance room)
    {
        var eyes = new Eyes(this, room, WorkOrderedOf(room).Job);
        var end = RuleRunner.Run(ProgramOf(room), eyes);
        return (eyes.Job, eyes.Load, end.Unmet, eyes);
    }

    /// <summary>What an empty room's program comes to, or null for nothing: a <c>min(need, n)</c> of nothing needed is nothing.</summary>
    public Comes? JobOf(FacilityInstance room) => CycleOf(room).Job;

    public bool TakesOrders(FacilityInstance room) => StepsOf(room).OfType<TakeOrderedWork>().Any();

    /// <summary>What so many full runs of a job take of an item, or all of the job when it is smaller; 0 when it takes none.</summary>
    public long TakenBy(FacilityInstance room, Comes job, ItemId item, int runs) =>
        (job.Ordered is { } ordered ? new[] { RecipeOf(ordered) } : Recipes(room, job.Item))
        .SelectMany(r => r.Inputs.Where(i => i.Item == item).Select(i => Math.Min(runs * FullRun(room, r), Wanted(room, job, r)) * i.Quantity))
        .DefaultIfEmpty(0).Min();

    private bool IsRunning(FacilityInstance room, TaskInstance job) => room.Current == job.Id && (job.RunActive || job.RunAwaitingDeposit);

    public bool IsReachedFromHold(FacilityInstance room) =>
        State.Vessel.Transports.Any(l => l.Built && l.From == Hold && l.To == room.LocalStorage);

    public RoomState ReadingOf(FacilityInstance room) => engine.Snapshot.Executors.First(e => e.Id == room.Id).Room!;

    /// <summary>What a room's program has a line for, whatever asks for it, by a recipe one of its load lines loads and the campaign has.</summary>
    public List<SchematicDefinition> RecipesOf(FacilityInstance room)
    {
        var steps = StepsOf(room).ToList();
        var loads = steps.OfType<LoadJob>().ToList();
        return steps.OfType<SetJob>().Select(j => j.Product).Distinct()
            .SelectMany(item => Recipes(room, item))
            .Where(r => loads.Any(l => l.Item is { } source ? r.Inputs.Any(i => i.Item == source) : !r.ByRequestOnly))
            .ToList();
    }

    /// <summary>
    /// Whether some of an item is already made and will reach storage by itself (finding 8's fix, spec
    /// Decision 6's "help is coming"), worked out here from the world: Scrap waiting in a room, a return or
    /// unloading to storage not fully landed, a room's run in hand or waiting to be put down, the Scrap a refit will leave once
    /// its bot was seen to go, cargo aboard a call that its room will send home as it lands (<see cref="WillSendHome"/>), or goods
    /// in a room that it will send home at the end of the tick, before any return carries them
    /// (<see cref="SendsHomeNow"/>, fix round 3).
    /// With <see cref="SomebodyMakes"/> it is what the room check holds a room's reading to; the remedies
    /// still read <see cref="SomebodyMakes"/> alone, as before.
    /// </summary>
    public bool OnItsWayToStorage(ItemId item) =>
        (item == Catalog.Scrap && State.Vessel.Facilities.Any(f => f.PendingScrap > 0))
        || State.Tasks.All.Any(t => !t.IsFinished
            && (((t.Purpose == HaulPurpose.Return || t.Purpose == HaulPurpose.Unload)
                 && t.Transfer.Item == item && t.Transfer.To == Hold && t.MovedQuantity < (t.Transfer.Quantity ?? 0))
                || (t.IsJob && (t.RunActive || t.RunAwaitingDeposit) && t.Lots is not null && MadeByARun(t, item) > 0)
                || (t is { IsJob: true, Job: Refit { Bot: var bot } } && bots.IsAwayAtAFactory(bot) && item == Catalog.Scrap && ScrapLeftBy(t) > 0)
                || (t.Purpose == HaulPurpose.Call && t.Transfer.Item == item && t.LoadedQuantity > t.MovedQuantity
                    && WillSendHome(t))))
        || Rooms.Any(f => SendsHomeNow(f, item));

    /// <summary>
    /// Whether a room holds some of an item, not already leaving, beyond what everything bound for it and
    /// its batch's kits not started leave it needing, with a built line home to storage (fix round 3),
    /// worked out here from the room: what it will send home at the end of the tick, which no return
    /// carries yet when the rooms are read at the call or after a command.
    /// </summary>
    private bool SendsHomeNow(FacilityInstance room, ItemId item) => WillGoHome(room, item, landed: true) > 0;

    /// <summary>
    /// How much of an item a room will send home, of what is in it and what is still to land there, or
    /// none when nothing in it is (<paramref name="landed"/>).
    /// </summary>
    private long WillGoHome(FacilityInstance room, ItemId item, bool landed)
    {
        var buffer = room.LocalStorage;
        var here = (StockOf(buffer).FirstOrDefault(s => s.Item == item)?.Amount ?? 0) - Leaving(room, item);
        if ((landed && here <= 0) || HomeOf(item) != Hold || !State.Vessel.Transports.Any(l => l.Built && l.From == buffer && l.To == Hold))
        {
            return 0;
        }

        return Math.Max(0, here + BoundBeyondItsBatch(room, item));
    }

    /// <summary>
    /// What is bound for a room of an item and has yet to land, less what its batch will still take, which is the kits it has not started, each a
    /// run of the batch's recipe: less than nothing where the batch waits for more than is bound.
    /// </summary>
    private long BoundBeyondItsBatch(FacilityInstance room, ItemId item)
    {
        var bound = State.Tasks.All
            .Where(t => !t.IsFinished && t.Purpose is HaulPurpose.Call or HaulPurpose.Delivery
                && t.Transfer.To == room.LocalStorage && t.Transfer.Item == item)
            .Sum(NotLanded);
        return room.Batch is { } batch && State.Tasks.Task(batch.Job) is { } job
            ? bound - (batch.Lots - batch.StartedLots) * Takes(RecipeOf(job), item)
            : bound;
    }

    /// <summary>
    /// Whether a call's room will send some of its cargo home as it lands (Task 12, C; fix round 1,
    /// item 2), worked out here from the room (<see cref="BoundBeyondItsBatch"/>): what is bound for it
    /// beyond its batch is more than the room will use, and a room keeps nothing it will
    /// not use. Asking why the call was cut instead (no batch, a batch for another job, no kit left) missed
    /// a hold, a release and the same job called again.
    /// </summary>
    private bool WillSendHome(TaskInstance call) =>
        State.Vessel.Facilities.FirstOrDefault(f => f.LocalStorage == call.Transfer.To) is { } room && BoundBeyondItsBatch(room, call.Transfer.Item) > 0;

    /// <summary>An item in the room on its way home (a return not yet loaded) whose home has no room a haul could load into.</summary>
    public bool GoodsCannotGoHome(FacilityInstance room) => StockOf(room.LocalStorage)
        .Any(s => s.Amount > 0 && Leaving(room, s.Item) > 0 && Storage.RoomForHaul(HomeOf(s.Item), s.Item) == 0);

    /// <summary>
    /// Whether somebody makes what a room lacks: a built passive source, another room with it in work
    /// (<see cref="HasInWork"/>), or another room's program that would come to it (<see cref="AnswersTheNeed"/>) and that
    /// waits on nothing the player must bring, and not on a room that waits on it (<see cref="WaitsOnlyOn"/>).
    /// </summary>
    public bool SomebodyMakes(ExecutorId? waiting, ItemId item)
    {
        var asking = State.Vessel.Facilities.FirstOrDefault(f => f.Id == waiting);
        return MadePassively(item) || Rooms.Any(f => HasInWork(f, asking, item)
            || (AnswersTheNeed(f, asking, item) && (f.Wait != RoomWait.MissingMaterial || f.SomebodyIsMakingIt)
                && !WaitsOnlyOn(f, new[] { asking! })));
    }

    /// <summary>
    /// Whether a room short of material can have it from nobody but the rooms that wait on it, <paramref name="behind"/> being
    /// those, each waiting on the next and the last on this one (#114). Read off what the rooms say they lack, where the
    /// kernel asks their programs.
    /// </summary>
    private bool WaitsOnlyOn(FacilityInstance room, IReadOnlyList<FacilityInstance> behind)
    {
        if (room.Wait != RoomWait.MissingMaterial || room.Missing is not { } missing)
        {
            return false;
        }

        var waiting = behind.Append(room).ToList();
        var others = Rooms.Where(f => !waiting.Contains(f)).ToList();
        var looked = ReadingOf(room).AnyOf is { Count: > 0 } anyOf ? anyOf : new[] { missing.Item };
        return !looked.Any(i => MadePassively(i) || OnItsWayToStorage(i)
            || waiting.Any(f => f.Batch is { } batch && State.Orders.Owning(batch.Job) is null && RecipeOf(State.Tasks.Task(batch.Job)!).Output.Item == i)
            || others.Any(f => HasInWork(f, room, i)
                || (AnswersTheNeed(f, room, i) && (f.Wait != RoomWait.MissingMaterial || f.SomebodyIsMakingIt) && !WaitsOnlyOn(f, waiting))));
    }

    /// <summary>
    /// Whether a room has runs left of a job making the item, of an order not held that its program takes, or a batch of
    /// it no order owns. A job behind the asking room's own first job is no help to it.
    /// </summary>
    public bool HasInWork(FacilityInstance maker, FacilityInstance? asking, ItemId item)
    {
        bool Makes(TaskInstance job) => RecipeOf(job).Output.Item == item;

        return (maker.Batch is { } batch && State.Orders.Owning(batch.Job) is null && Makes(State.Tasks.Task(batch.Job)!))
            || (maker != asking && TakesOrders(maker) && OpenJobs().Any(open => !open.Order.Held && open.Job.ExecutorId == maker.Id
                && (open.Job.Lots ?? 0) > open.Job.LotsDone && Makes(open.Job)));
    }

    /// <summary>
    /// Whether a room's program has a line making the item that <paramref name="asking"/> lacks, whoever lacks it: an
    /// order's job or a program's (tasks book their material spec, Decision 3). An empty room whose program comes to nothing
    /// answers none, whatever lines it has, unless a task for the item stands in it.
    /// </summary>
    public bool AnswersTheNeed(FacilityInstance maker, FacilityInstance? asking, ItemId item) =>
        asking is not null && maker != asking
        && maker.Wait is not (RoomWait.RecipeLocked or RoomWait.NoLoadRule or RoomWait.SourceNotNamed)
        && (maker.Batch is not null || maker.PendingScrap > 0 || JobOf(maker) is not null
            || maker.Standing.Any(t => Catalog.Schematics.Get(t.Recipe).Output.Item == item))
        && RecipesOf(maker).Any(r => r.Output.Item == item && State.Progress.UnlockedSchematics.Contains(r.Id));
}
