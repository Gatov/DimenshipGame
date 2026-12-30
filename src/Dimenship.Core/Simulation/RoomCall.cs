using Dimenship.Core.Content;
using Dimenship.Core.Production;
using Dimenship.Core.Programs;
using Dimenship.Core.State;

namespace Dimenship.Core.Simulation;

/// <summary>Why a room calls nothing now, or <see cref="None"/> when it calls something.</summary>
internal enum CallRefusal
{
    None,

    /// <summary>Its program came to no job, or to one of nothing: what a <c>min(need, n)</c> is while nothing is needed.</summary>
    NothingToDo,

    /// <summary>The recipe is one the campaign has not unlocked. The lines after it are not tried.</summary>
    Locked,

    /// <summary>There is a job, and no load line was reached that loads for it.</summary>
    NoLoadRule,

    /// <summary><c>load what job needs</c> for a product made from several things, which names none of them.</summary>
    SourceNotNamed,

    /// <summary>There is a job, and storage, the room or its line cannot take the first run of it now.</summary>
    CannotCall,
}

/// <summary>
/// What a room's program came to: the product, the recipe and the lots to call for, the ordered job when it is
/// one, and why nothing is called when nothing is.
/// <para>
/// <paramref name="Product"/> is null when no job was chosen, and <paramref name="Recipe"/> while the source is
/// not known. <paramref name="Standing"/> is every task the program's lines made this time that nothing is called for
/// (<see cref="ProgramTask"/>): the room's whole list once the call is made, so one whose line was not reached is gone.
/// <see cref="Made"/> has the one that is loaded for as well, which stands until then.
/// <paramref name="Unmet"/> is what one load from each source the load lines looked for would take, in the order
/// they looked, when none was found: any one would do. <paramref name="Missing"/> is the first input storage is
/// short of, and by how much, for what is asked of the others: the first run of queued work, or all of a job the
/// program chose. Null when nothing is short.
/// </para>
/// </summary>
internal sealed record RoomDecision(
    ItemId? Product, SchematicDefinition? Recipe, int Lots, TaskInstance? Ordered,
    IReadOnlyList<ProgramTask> Standing, IReadOnlyList<ItemAmount> Unmet, CallRefusal Refusal,
    ItemAmount? Missing = null)
{
    public IReadOnlyList<ProgramTask> Made { get; init; } = Standing;
}

/// <summary>
/// One empty room as the snapshot is told of it: what its program comes to in the next call, and, for a reactor that
/// lacked material when it was asked and will now call, what it will read once it has (<paramref name="OnceCalled"/>).
/// Worked out by the engine because the snapshot's builder cannot run a call.
/// <para>
/// Reactors are asked at the head of the tick, and void dust the extractor lands later in it ends the wait they were
/// given. The sources it named are read from storage as it stands now, so the two together said
/// <c>NEEDS 250 kg MATTER MIX · BEING MADE</c>, of rock nothing aboard makes, for as long as a game paused there.
/// </para>
/// </summary>
internal sealed record RoomReading(RoomDecision Decision, RoomWait? OnceCalled);

/// <summary>
/// What a call has decided so far, so that each later room and delivery is decided in the world the ones before leave:
/// what each room came to, what goes from the hold, and where that is bound.
/// <para>
/// The call is decided whole against this and then made, and a reading while paused is the same deciding with nothing
/// made. It keeps the decisions and not what follows from them: <see cref="Needs"/> reads a decided batch by the rules
/// it reads a real one by, where sums kept here would say those rules a second time.
/// </para>
/// <para>
/// <b>Not counted</b>: what a call or a delivery makes a room send home. A room's own kits need no entry, adding as much to what it
/// still needs as to what is on its way in. A delivery to a built room would, and is read a tick late, but no screen
/// can place such an order (<c>docs/known-issues.md</c>).
/// </para>
/// </summary>
internal sealed class CallTally
{
    private readonly Dictionary<ExecutorId, RoomDecision> _decided = new();
    private readonly Dictionary<ItemId, long> _taken = new();
    private readonly Dictionary<StorageId, List<ItemAmount>> _bound = new();

    /// <summary>What a room came to, or null for one not asked yet, or not empty.</summary>
    public RoomDecision? Of(ExecutorId room) => _decided.GetValueOrDefault(room);

    /// <summary>The tasks a room's program came to, or null for a room not asked yet, whose own still stand.</summary>
    public IReadOnlyList<ProgramTask>? StandingOf(ExecutorId room) => Of(room)?.Standing;

    /// <summary>Stock that would be taken from the hold.</summary>
    public long Taken(ItemId item) => _taken.GetValueOrDefault(item);

    /// <summary>What would be on its way into a storage, beside the hauls there are (<see cref="StorageMath.StillToLoadInto"/>).</summary>
    public IReadOnlyList<ItemAmount> BoundFor(StorageId storage) =>
        _bound.TryGetValue(storage, out var bound) ? bound : Array.Empty<ItemAmount>();

    public void Call(FacilityInstance room, RoomDecision decision)
    {
        _decided[room.Id] = decision;
        if (decision is { Lots: > 0 and var lots, Recipe: { } recipe })
        {
            foreach (var input in recipe.Inputs)
            {
                Send(room.LocalStorage, input.Item, (long)lots * input.Quantity);
            }

            // It comes out of the hangar and not out of the hold, so it takes nothing another room could be handed.
            if (decision.Ordered is { } ordered && JobRecipe.Bot(ordered.Job) is { } bot)
            {
                Bind(room.LocalStorage, bot, lots * Units.MilliPerUnit);
            }
        }
    }

    /// <summary>A haul out of the hold, counted at both its ends at once: with either forgotten, stock or room is given out twice.</summary>
    public void Send(StorageId to, ItemId item, long quantity)
    {
        _taken[item] = Taken(item) + quantity;
        Bind(to, item, quantity);
    }

    private void Bind(StorageId to, ItemId item, long quantity)
    {
        if (!_bound.TryGetValue(to, out var bound))
        {
            _bound[to] = bound = new List<ItemAmount>();
        }

        StorageMath.AddTo(bound, item, quantity);
    }
}

/// <summary>
/// Runs an empty room's program (facility programs spec, Decisions 1 to 5) and answers what it would call,
/// changing nothing. The call makes the batch from the answer, and the reading after a command and the snapshot
/// take the same answers, so the room a player reads while paused is the one the next tick runs.
/// <para>
/// Nothing about priority, amount or source is decided here: each is a line of the program, which is the point
/// of the design. What is here is the kernel's own two limits, which no line can lift: never a run shorter than
/// was asked for (<see cref="RunShape.Load"/>), and never more than fit.
/// </para>
/// </summary>
internal sealed class RoomCall(ContentCatalog catalog, WorldState state, Resolver resolve, StorageMath storages, EngineOrderWorld orders, Needs needs, Bookings bookings)
{
    /// <summary>Decision 4's <c>room is empty</c>: no batch, and no scrap waiting to be put down. Only an empty room calls.</summary>
    public static bool IsEmpty(FacilityInstance room) => room.Batch is null && room.PendingScrap == 0;

    /// <summary>
    /// What <paramref name="room"/> would call now. <paramref name="firstOrdered"/> is the first unfinished job
    /// orders have for it by rank, or null, and <paramref name="tally"/> what the rooms and deliveries decided
    /// before it would change. <paramref name="supposing"/> is a need to answer it by on top of what there is, for a plan
    /// that asks what the room would do once its order lacked that much.
    /// </summary>
    public RoomDecision Decide(FacilityInstance room, TaskInstance? firstOrdered, CallTally tally, ItemAmount? supposing = null)
    {
        var readings = new Readings(this, room, firstOrdered, tally, supposing);
        var end = RuleRunner.Run(ProgramOf(room), readings);
        if (readings.Job is not { } job)
        {
            return new(null, null, 0, null, readings.Tasks, Array.Empty<ItemAmount>(), CallRefusal.NothingToDo);
        }

        var recipe = job.Recipe;
        if (readings.Load is not { } loading)
        {
            var sources = end.Unmet
                .Select(u => Covering(job, u.Item, u.Runs))
                .OfType<ItemAmount>()
                .ToList();
            return sources.Count == 0
                ? Refuse(CallRefusal.NoLoadRule)
                : Refuse(CallRefusal.CannotCall, sources[0] with { Quantity = sources[0].Quantity - readings.Stock(sources[0].Item) }, sources);
        }

        if (loading.Item is { } source)
        {
            if (RecipeTaking(job, source) is not { } named)
            {
                return Refuse(CallRefusal.NoLoadRule);
            }

            recipe = named;
        }
        else if (recipe is null)
        {
            return Refuse(CallRefusal.SourceNotNamed);
        }

        if (!orders.IsUnlocked(recipe.Id))
        {
            return Refuse(CallRefusal.Locked);
        }

        var shape = ShapeOf(room, recipe);
        var asked = job.Wanted(recipe, shape);
        var covered = (long)asked;
        foreach (var input in recipe.Inputs)
        {
            covered = Math.Min(covered, Math.Max(0, readings.Stock(input.Item)) / input.Quantity);
        }

        var reached = orders.LineBetween(state.Vessel.Hold, room.LocalStorage) is not null;
        var called = reached
            ? RoomFit.MostThatFit(storages, room, recipe, shape, shape.Load(asked, covered), tally.BoundFor(room.LocalStorage),
                job.Ordered is { } ordered ? JobRecipe.Bot(ordered.Job) : null)
            : 0;
        return called == 0
            ? Refuse(CallRefusal.CannotCall, FirstShort(recipe))
            : new RoomDecision(job.Product, recipe, called, job.Ordered, Unstarted(), Array.Empty<ItemAmount>(), CallRefusal.None) { Made = readings.Tasks };

        // The loaded task goes whole, however little it brought: what the rest would have made is need again (Decision 5).
        // It is the job line's, whatever recipe the load named.
        IReadOnlyList<ProgramTask> Unstarted() =>
            job.Ordered is null ? readings.Tasks.Where(t => t.Recipe != job.Recipe?.Id).ToList() : readings.Tasks;

        // A room no built line reaches, which content gives no planned room, lacks all of its first input: none can arrive.
        ItemAmount? FirstShort(SchematicDefinition made)
        {
            var firstRun = shape.NextRun(asked);
            foreach (var input in made.Inputs)
            {
                var free = reached ? readings.Stock(input.Item) : 0;
                if (free < firstRun * input.Quantity)
                {
                    return input with { Quantity = (job.Ordered is null ? asked : firstRun) * input.Quantity - free };
                }
            }

            return null;
        }

        RoomDecision Refuse(CallRefusal why, ItemAmount? missing = null, IReadOnlyList<ItemAmount>? unmet = null) => new(
            job.Product, recipe, 0, job.Ordered, readings.Tasks, unmet ?? Array.Empty<ItemAmount>(), why, missing);
    }

    /// <summary>
    /// Whether a facility is a Launch Pad whose program unloads it now: the rule says to, and the player's press would be
    /// accepted. The call and what a waiting room is told of the cargo both ask it, so neither can answer without the other.
    /// </summary>
    public bool Unloads(FacilityInstance pad)
    {
        // The kind first: every facility is asked on every tick, and the refusal for a room is words nobody reads.
        if (resolve.Archetype(pad).Type != FacilityType.MissionDock || WhyNotUnload(pad) is not null)
        {
            return false;
        }

        var readings = new Readings(this, pad, null, new CallTally(), null);
        RuleRunner.Run(ProgramOf(pad), readings);
        return readings.Unloading;
    }

    /// <summary>
    /// Why a pad cannot be unloaded now, or null when it can. The player's press is refused in these words and a
    /// pad's program acts only on null, so a rule can never do what the press could not.
    /// </summary>
    public string? WhyNotUnload(FacilityInstance pad)
    {
        var name = WorldState.NameOf(catalog, pad);
        if (resolve.Archetype(pad).Type != FacilityType.MissionDock)
        {
            return $"'{name}' is not a launch pad.";
        }

        if (!pad.Built)
        {
            return $"'{name}' is not built yet.";
        }

        if (state.Tasks.All.Any(t => !t.IsFinished && t.Purpose == HaulPurpose.Unload && t.Transfer.From == pad.LocalStorage))
        {
            return $"'{name}' is being unloaded already.";
        }

        return CargoOf(pad).Count == 0 ? $"'{name}' has nothing in its hold to unload."
            : orders.LineBetween(pad.LocalStorage, state.Vessel.Hold) is null ? $"'{name}' has no built line home to storage."
            : null;
    }

    /// <summary>What unloading a pad would send home: the free stock in its hold.</summary>
    public IReadOnlyList<ItemAmount> CargoOf(FacilityInstance pad) => storages.FreeStock(pad.LocalStorage);

    /// <summary>
    /// Whether the room's program has a line that sets a job making this item and one that loads for it, by a
    /// recipe the campaign has unlocked: whether it will be any help to a room short of it, whatever it is doing
    /// now. A recipe made only by request counts when a line names what it takes, as the load itself has it.
    /// </summary>
    public bool Answers(FacilityInstance room, ItemId item)
    {
        var rules = ProgramOf(room).Rules;
        return HasJobLineFor(room, item)
            && RecipesFor(room, item).Any(r => orders.IsUnlocked(r.Id) && ProgramPath.Any(rules, step =>
                step is LoadJob load && (load.Item is { } source ? InputOf(r, source) is not null : !r.ByRequestOnly)));
    }

    /// <summary>
    /// Whether the room's program has a line that sets a job making this item, whether or not it could load for one:
    /// a room stopped by a locked recipe has one, and it is that room the player must be told of.
    /// </summary>
    public bool HasJobLineFor(FacilityInstance room, ItemId item) =>
        ProgramPath.Any(ProgramOf(room).Rules, step => step is SetJob job && job.Product == item);

    /// <summary>
    /// A job chosen and not loaded for: what, how much, and the recipe when there is no choice of one. <paramref name="Need"/>
    /// is what was still to be made when its line was reached, read once: its own task books material from then on.
    /// </summary>
    private sealed record Chosen(
        ItemId Product, JobSize Size, long Need, TaskInstance? Ordered, SchematicDefinition? Recipe, FacilityInstance Room)
    {
        /// <summary>The lots its line asks for, by one of the recipes that make it on this machine.</summary>
        public int Wanted(SchematicDefinition made, RunShape shape) =>
            Size.Lots(made, shape, Need, Ordered is { } ordered ? RoomList.LotsLeft(ordered) : null);
    }

    /// <summary>
    /// What one job line comes to, or null for nothing, which the cycle sets as the job, overwriting the one before
    /// (named rules spec, Decision 3). A <c>min(need, n)</c> of something not needed is nothing to do and is settled
    /// here: left to the load, a room with no source would say it lacked one for a job nobody wants.
    /// </summary>
    private Chosen? Choose(FacilityInstance room, RuleStep line, Readings readings)
    {
        switch (line)
        {
            case TakeOrderedWork take:
                if (readings.Ordered is not { } ordered)
                {
                    return null;
                }

                var asked = JobRecipe.Of(catalog, ordered.Job);
                return new Chosen(asked.Output.Item, take.Size, 0, ordered, asked, room);
            case SetJob set:
                var need = set.Size.Kind == SizeKind.UpToNeed ? readings.Need(set.Product) : 0;
                if (set.Size.Kind == SizeKind.UpToNeed && need <= 0)
                {
                    return null;
                }

                var ways = RecipesFor(room, set.Product).Where(r => !r.ByRequestOnly).ToList();
                return new Chosen(set.Product, set.Size, need, null, ways.Count == 1 ? ways[0] : null, room);
            default:
                throw new InvalidOperationException($"A {line.GetType().Name} sets no job.");
        }
    }

    private IEnumerable<SchematicDefinition> RecipesFor(FacilityInstance room, ItemId product)
    {
        var type = resolve.Archetype(room).Type;
        return catalog.Schematics.ForOutput(product).Where(r => r.RequiredFacilityType == type);
    }

    /// <summary>
    /// The recipe that makes the job's product from this item, or null. Queued work has its recipe already, and
    /// no line of a program changes it (Decision 4). One made only by request counts: the player's line asked.
    /// </summary>
    private SchematicDefinition? RecipeTaking(Chosen job, ItemId item) =>
        job.Ordered is not null
            ? InputOf(job.Recipe, item) is null ? null : job.Recipe
            : RecipesFor(job.Room, job.Product).FirstOrDefault(r => InputOf(r, item) is not null);

    /// <summary>
    /// What <c>storage has item for n runs</c> asks for: what so many full runs of the job take, or all of the job when it is
    /// smaller (Decision 6). Asked for whole runs whatever the job, a need of 10 kg would not be met from a stock that makes
    /// 50. Null when no recipe for the job takes the item.
    /// </summary>
    private ItemAmount? Covering(Chosen job, ItemId item, int runs) =>
        RecipeTaking(job, item) is { } made && ShapeOf(job.Room, made) is var shape && InputOf(made, item) is { } input
            ? input with { Quantity = Math.Min((long)runs * shape.FullRun, job.Wanted(made, shape)) * input.Quantity }
            : null;

    private RunShape ShapeOf(FacilityInstance room, SchematicDefinition recipe) => resolve.Run(room).Of(recipe);

    private static ItemAmount? InputOf(SchematicDefinition? recipe, ItemId item)
    {
        foreach (var input in recipe?.Inputs ?? Array.Empty<ItemAmount>())
        {
            if (input.Item == item)
            {
                return input;
            }
        }

        return null;
    }

    // Never another program in its place: the player would be shown one and run another.
    private FacilityProgram ProgramOf(FacilityInstance room) =>
        state.ProgramOf(catalog, room)
        ?? throw new InvalidOperationException(
            $"Room '{room.Id}' runs program '{room.Program}', which neither the catalog nor the campaign holds.");

    /// <summary>
    /// An empty room's cycle: its readings, the tasks its lines have made, and what the actions reached have set so far (named rules spec, Decision 3).
    /// Each action overwrites what it sets, so what stands at the end of the run is what the last one reached said; a
    /// question about the job reads the job set so far, so <c>job needs material</c> above every job line is false. The
    /// load is only recorded, and applies to the job that stands at the end: a load line above the job line loads for it.
    /// It lives for one decision and changes nothing, which is what lets a whole call be decided before any of it is made.
    /// </summary>
    private sealed class Readings(RoomCall call, FacilityInstance room, TaskInstance? ordered, CallTally tally, ItemAmount? supposing) : IProgramCycle
    {
        private (ItemId Item, long Amount)? _need;
        private Handout? _handout;
        private readonly List<ProgramTask> _tasks = new();

        public Chosen? Job { get; private set; }

        /// <summary>
        /// The tasks this cycle's job lines made, in the order they were reached. A job line further down overwrites
        /// <see cref="Job"/> and leaves the earlier line's task here, which is how a factory holds Modules it cannot start
        /// while it works on their Components.
        /// </summary>
        public IReadOnlyList<ProgramTask> Tasks => _tasks;

        public LoadJob? Load { get; private set; }

        public bool Unloading { get; private set; }

        public TaskInstance? Ordered => ordered;

        public void Do(RuleStep action)
        {
            switch (action)
            {
                case SetJob or TakeOrderedWork:
                    Job = call.Choose(room, action, this);
                    if (Job is { Ordered: null, Recipe: { } recipe })
                    {
                        Keep(new ProgramTask(recipe.Id, Job.Wanted(recipe, call.ShapeOf(room, recipe))));
                    }

                    break;
                case LoadJob load:
                    Load = load;
                    break;
                case UnloadThis:
                    Unloading = true;
                    break;
                default:
                    throw new InvalidOperationException($"A {action.GetType().Name} is no action of a facility.");
            }
        }

        // One task a recipe: a second line for the same product resizes the task the first made.
        private void Keep(ProgramTask task)
        {
            var at = _tasks.FindIndex(t => t.Recipe == task.Recipe);
            if (at < 0)
            {
                _tasks.Add(task);
            }
            else
            {
                _tasks[at] = task;
            }

            _handout = null;
            _need = null;
        }

        public bool Holds(Fact fact) => fact switch
        {
            Fact.HasNoJob => IsEmpty(room) && Job is null,
            Fact.HasOrderedWork => ordered is not null,
            Fact.JobNeedsMaterial => Job is not null,
            Fact.JobLacksMaterial => OfJob is { } job && job.LotsCovered < call.ShapeOf(room, job.Recipe).NextRun(job.Lots),
            Fact.JobIsOrderedWork => Job?.Ordered is not null,
            Fact.CarriesCargo => call.CargoOf(room).Count > 0,
            _ => throw new ArgumentOutOfRangeException(nameof(fact), fact, "A fact no room answers."),
        };

        /// <summary>
        /// The last one asked is kept, since a line that sets a job for what is needed asks it three times over: in
        /// its <c>if</c>, for the job and for its size. Safe only here: this lives for one decision, which changes
        /// nothing, and the next room asked must see what this one took.
        /// </summary>
        public long Need(ItemId item)
        {
            if (_need is not { } last || last.Item != item)
            {
                var lacked = supposing is { } more && more.Item == item ? more.Quantity : 0;
                _need = last = (item, Bookings.Sum(call.StillToMake(item, room.Id, tally, Handout), lacked));
            }

            return last.Amount;
        }

        /// <summary>
        /// The stock as handed out now, with the tasks this cycle's job lines made in place of those the room had. One walk for
        /// all that is asked between two job lines: every empty room asks it several times a tick.
        /// </summary>
        private Handout Handout => _handout ??= call.Walk(tally, (room.Id, _tasks));

        /// <summary>
        /// What this room could be given of an item (Decision 2): what no task booked, and what its job's own task did. What
        /// a load brings is counted from it, so no load takes what is set aside for another.
        /// </summary>
        public long Stock(ItemId item) => Handout.Unbooked(item) + (OfJob?.Handed(item) ?? 0);

        /// <summary>What was set aside for the job's task, or null with no job or none booked: its source is not named yet.</summary>
        private TaskBooking? OfJob => Job switch
        {
            { Ordered: { } ordered } => Handout.Of(ordered),
            { Recipe: { } recipe } => Handout.Of(room.Id, recipe.Id),
            _ => null,
        };

        public int StoragePercentFull => call.PercentFull;

        public int CargoPercentFull => 0;

        public int ArmourPercent => 0;

        public long? TargetDistance => null;

        public bool Any(TargetKindId kind, IReadOnlyList<TargetStage> where) => false;

        public bool? StockCovers(ItemId item, int runs) =>
            Job is not { } job ? null
            : call.Covering(job, item, runs) is { } takes && Stock(item) >= takes.Quantity;
    }

    private long StillToMake(ItemId item, ExecutorId asking, CallTally tally, Handout handout) =>
        needs.StillToMake(item, asking, tally, handout);

    private Handout Walk(CallTally tally, (ExecutorId, IReadOnlyList<ProgramTask>) standing) => bookings.Walk(tally, standing);

    private int PercentFull => (int)(storages.FillPermille(state.Vessel.Hold) / 10);
}
