using Dimenship.Core.Content;
using Dimenship.Core.Production;
using Dimenship.Core.Simulation;

namespace Dimenship.Core.Orders;

/// <summary>
/// Turns a request into a list of jobs, read from storage as it stands (room programs spec,
/// Decisions 1, 3, 6, 7 and 9). Pure over <see cref="IOrderWorld"/>: it changes nothing, and the same
/// world and request always give the same plan.
/// <para>
/// <b>Items are visited users first.</b> Starting at the goal, the next item visited is the first,
/// in the order it was first needed, that no item still to be visited could add need to through any
/// recipe it might choose. So an item's whole need is summed before its recipe is chosen, once:
/// Basic Metals needed by both the bulkheads and the press are one refining job, never two, which
/// keeps Decision 1's "one job per recipe". Jobs are listed in the reverse of the visit, so whatever a
/// job needs is made by a job above it. A depth-first walk, as the old planner made, chose a recipe
/// for each use separately and so could list one recipe twice.
/// </para>
/// <para>
/// <b>Storage is netted once per item</b>, at its visit: what it has is used and not made again, and
/// the rest is made, by a recipe, or is a <see cref="Shortage"/> when nothing aboard makes it, or is
/// left to the passive source that makes it. Only free stock counts, and all of it: another order's
/// counting on the same stock is named (<see cref="StockUse.AlsoCountedOnBy"/>) and never subtracted,
/// because Decision 6 makes double-booking the player's to see and resolve, not the planner's to hide.
/// With <see cref="OrderRequest.Recipe"/> the goal's own stock is not netted (that is what asking for
/// a recipe means), but its inputs' is.
/// </para>
/// <para>
/// <b>What a reactor makes is not planned</b> (reactor program spec, Decision 1). An item whose first recipe
/// runs in a reactor nets storage like any other and becomes a <see cref="RawNeed"/>, and the walk goes no
/// deeper: the reactors work from what every order needs together, so a job for it here would make it
/// twice. Only an order <b>for</b> such an item has a reactor job, one, for the whole quantity whatever
/// storage holds (Decision 5 there).
/// </para>
/// <para>
/// <b>A recipe is chosen as the kilogram economy decided</b> (its Decision 5): among the item's
/// unlocked recipes in declaration order, never one that is <see cref="SchematicDefinition.ByRequestOnly"/>,
/// the first whose inputs storage can pay for in full, beyond what this order already counts on;
/// else, on a vessel that cannot mine, the first fed only by passive sources; else the first.
/// </para>
/// <para>
/// <b>A job goes to the room expected to finish it soonest</b> (Decision 3): its listed work, one
/// changeover if it was last set up for another recipe, then the longer of the job's own work and
/// the longest any one line needs to carry the whole job in or home; a tie goes to the first room
/// declared. The order's own earlier jobs count as listed. A room no built line reaches from storage,
/// or with no line home (a bot's home is its hangar), is not offered, and neither is one of another
/// type. One whose program has no line for ordered work is chosen only when every other is the same, because
/// the job would wait there for ever; the plan then warns of it (<c>WaitText.Warnings</c>). The player's own pick is
/// checked the same way and refused, not corrected, except that a program is theirs to change after.
/// </para>
/// </summary>
public static class OrderPlanner
{
    /// <summary>What a bot order is refused with when the hangar is full (Decision 7).</summary>
    public const string NoHangarPlace = "The hangar has no place for another bot.";

    /// <summary>
    /// What an order for something a reactor makes is refused with when it sends it anywhere but storage
    /// (reactor program spec, Decision 5): what reactors make belongs to every order, and no slot takes it.
    /// </summary>
    public static string ToStorageOnly(string item) => $"{item} can be ordered to storage only.";

    public static OrderPlan Plan(IOrderWorld world, OrderRequest request)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(request);
        return new Planning(world, request).Run();
    }

    /// <summary>One planning pass, holding what it has summed so far. Built and thrown away per request.</summary>
    private sealed class Planning
    {
        private readonly IOrderWorld _world;
        private readonly OrderRequest _request;

        /// <summary>Every item the order needs, in the order it was first needed: the visit's tie-break.</summary>
        private readonly List<ItemId> _items = new();

        private readonly Dictionary<ItemId, long> _need = new();
        private readonly HashSet<ItemId> _visited = new();

        /// <summary>What the order makes, in visit order: users before makers.</summary>
        private readonly List<(SchematicDefinition Schematic, int Runs)> _made = new();

        /// <summary>What reactors will have to make of what is missing, by each item's first recipe, so storage's fill can count it.</summary>
        private readonly List<(SchematicDefinition Schematic, long Runs)> _byReactors = new();

        private readonly List<RawNeed> _raws = new();
        private readonly List<Shortage> _shortages = new();
        private readonly List<StockUse> _uses = new();
        private string? _refusal;

        public Planning(IOrderWorld world, OrderRequest request)
        {
            _world = world;
            _request = request;
        }

        public OrderPlan Run()
        {
            var goal = _request.Goal;
            if (goal.Quantity <= 0)
            {
                return Refused("An order needs a quantity.");
            }

            SchematicDefinition? requested = null;
            if (_request.Recipe is { } recipe)
            {
                if (!_world.Schematics.TryGet(recipe, out var schematic))
                {
                    // An id the catalog lacks has no words to show; naming it would show an id.
                    return Refused("There is no such recipe.");
                }

                if (schematic.Output.Item != goal.Item)
                {
                    return Refused($"{RecipeWords(schematic)} does not make {_world.LabelOf(goal.Item)}.");
                }

                if (!_world.IsUnlocked(recipe))
                {
                    return Refused($"{RecipeWords(schematic)} is not unlocked.");
                }

                requested = schematic;
            }

            if (MadeInAReactor(requested ?? Candidates(goal.Item).FirstOrDefault()) && GoalLeavesStorage)
            {
                return Refused(ToStorageOnly(_world.LabelOf(goal.Item)));
            }

            AddNeed(goal.Item, goal.Quantity);
            while (_refusal is null && NextItem() is { } item)
            {
                _visited.Add(item);
                Visit(item, item == goal.Item ? requested : null);
            }

            AddSources();

            var jobs = PlaceJobs();
            if (_refusal is null && BotsMade() > _world.HangarPlacesLeft)
            {
                _refusal = NoHangarPlace;
            }

            var estimate = 0L;
            foreach (var job in jobs)
            {
                estimate = Math.Max(estimate, job.EstimatedTicks);
            }

            return new OrderPlan(_request, jobs, _shortages, _uses, WillOverfill(), estimate, _refusal) { Raws = _raws };
        }

        private static bool MadeInAReactor(SchematicDefinition? schematic) =>
            schematic?.RequiredFacilityType == FacilityType.MatterReactor;

        private bool GoalLeavesStorage =>
            (_request.Destination is { } destination && destination != _world.Storage) || _request.AssemblyTarget is not null;

        private OrderPlan Refused(string refusal) =>
            new(_request, Array.Empty<PlannedJob>(), Array.Empty<Shortage>(), Array.Empty<StockUse>(),
                WillOverfillStorage: false, EstimatedTicks: 0, refusal);

        private void AddNeed(ItemId item, long quantity)
        {
            if (!_need.ContainsKey(item))
            {
                _items.Add(item);
                _need[item] = 0;
            }

            _need[item] += quantity;
        }

        /// <summary>
        /// The first item, in first-need order, not yet visited and not reachable from another item
        /// still to be visited, so nothing can add to its need after its recipe is chosen. When every
        /// item left is reachable from another, the recipes may go round in a loop, and the first is
        /// taken; <see cref="Visit"/> refuses if need does come back to a visited item.
        /// </summary>
        private ItemId? NextItem()
        {
            ItemId? first = null;
            foreach (var item in _items)
            {
                if (_visited.Contains(item))
                {
                    continue;
                }

                first ??= item;
                if (!ReachedByAnotherPending(item))
                {
                    return item;
                }
            }

            return first;
        }

        private bool ReachedByAnotherPending(ItemId target)
        {
            foreach (var item in _items)
            {
                if (item != target && !_visited.Contains(item) && Reaches(item, target))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>Whether any recipe <paramref name="from"/> might be made by consumes <paramref name="target"/>, directly or further down.</summary>
        private bool Reaches(ItemId from, ItemId target)
        {
            var seen = new HashSet<ItemId> { from };
            var frontier = new Stack<ItemId>();
            frontier.Push(from);
            while (frontier.Count > 0)
            {
                foreach (var candidate in Candidates(frontier.Pop()))
                {
                    foreach (var input in candidate.Inputs)
                    {
                        if (input.Item == target)
                        {
                            return true;
                        }

                        if (seen.Add(input.Item))
                        {
                            frontier.Push(input.Item);
                        }
                    }
                }
            }

            return false;
        }

        private void Visit(ItemId item, SchematicDefinition? requested)
        {
            var need = _need[item];
            long deficit;
            SchematicDefinition schematic;
            var first = requested is null ? Candidates(item).FirstOrDefault() : null;
            if (MadeInAReactor(first) && item != _request.Goal.Item)
            {
                VisitReactorGood(item, need, first!);
                return;
            }

            if (requested is not null)
            {
                deficit = need;
                schematic = requested;
            }
            else if (MadeInAReactor(first))
            {
                deficit = need;
                schematic = ChooseRecipe(Candidates(item), deficit);
            }
            else
            {
                var free = Math.Max(0, _world.Free(item));
                var used = Math.Min(free, need);
                if (used > 0)
                {
                    _uses.Add(Use(item, used, free));
                }

                deficit = need - used;
                if (deficit == 0 || _world.IsMadePassively(item))
                {
                    return;
                }

                var candidates = Candidates(item);
                if (candidates.Count == 0)
                {
                    _shortages.Add(new Shortage(item, deficit));
                    return;
                }

                schematic = ChooseRecipe(candidates, deficit);
            }

            var runs = RunsFor(deficit, schematic);
            if (runs > int.MaxValue)
            {
                _refusal = $"{RecipeWords(schematic)} would need more runs than one job can hold.";
                return;
            }

            _made.Add((schematic, (int)runs));
            foreach (var input in schematic.Inputs)
            {
                if (_visited.Contains(input.Item))
                {
                    _refusal = $"The recipes that make {_world.LabelOf(input.Item)} go round in a loop.";
                    return;
                }

                AddNeed(input.Item, input.Quantity * runs);
            }
        }

        /// <summary>
        /// Something a reactor makes: what storage has free is used, and the rest is the reactors' to make.
        /// No other order is named as counting on the same stock, because the reactors see both and make
        /// more, where a factory part two orders count on is made by nobody.
        /// </summary>
        private void VisitReactorGood(ItemId item, long need, SchematicDefinition first)
        {
            var inStorage = Math.Min(Math.Max(0, _world.Free(item)), need);
            if (inStorage > 0)
            {
                _uses.Add(new StockUse(item, inStorage, Array.Empty<OrderId>()));
            }

            _raws.Add(new RawNeed(item, need, inStorage, inStorage == need ? RawSource.InStorage : RawSource.Reactors));
            if (inStorage < need)
            {
                _byReactors.Add((first, RunsFor(need - inStorage, first)));
            }
        }

        /// <summary>
        /// What the reactors' share takes in its turn, one raw material per input, summed over everything
        /// missing: it is what says whether to mine. Mining is the only way while any missing item that takes
        /// it has no recipe fed only by what the vessel gathers by itself; else waiting is another.
        /// </summary>
        private void AddSources()
        {
            foreach (var item in _byReactors.SelectMany(m => m.Schematic.Inputs).Select(i => i.Item).Distinct())
            {
                if (_world.IsMadePassively(item))
                {
                    continue;
                }

                var needed = 0L;
                var mineOnly = false;
                foreach (var (schematic, runs) in _byReactors)
                {
                    foreach (var input in schematic.Inputs.Where(i => i.Item == item))
                    {
                        needed += runs * input.Quantity;
                        mineOnly |= !Candidates(schematic.Output.Item)
                            .Any(c => c.Inputs.All(i => _world.IsMadePassively(i.Item)));
                    }
                }

                var inStorage = Math.Min(Left(item), needed);
                _raws.Add(new RawNeed(item, needed, inStorage,
                    inStorage == needed ? RawSource.InStorage : mineOnly ? RawSource.MineOnly : RawSource.MineOrWait));
            }
        }

        /// <summary>A recipe in the player's words (<see cref="Orders.RecipeWords"/>), by this world's labels.</summary>
        private string RecipeWords(SchematicDefinition schematic) => Orders.RecipeWords.Of(schematic, _world.LabelOf);

        /// <summary>
        /// The stock this order uses, naming the other unfinished orders that count on it too when
        /// storage has less than all of them together (Decision 6). With enough for everyone the
        /// names would only be noise.
        /// </summary>
        private StockUse Use(ItemId item, long used, long free)
        {
            var others = _world.CountedOn(item);
            var counted = 0L;
            foreach (var other in others)
            {
                counted += Math.Max(0, other.Quantity);
            }

            var also = new List<OrderId>();
            if (free < used + counted)
            {
                foreach (var other in others)
                {
                    if (other.Quantity > 0)
                    {
                        also.Add(other.Order);
                    }
                }
            }

            return new StockUse(item, used, also);
        }

        /// <summary>
        /// The unlocked recipes making <paramref name="item"/>, in declaration order, less any the
        /// player must ask for by name (Decision 9). Left in, recycling Scrap would be a recipe for
        /// Basic Metals planning could choose by itself, spending Scrap nobody offered.
        /// </summary>
        private List<SchematicDefinition> Candidates(ItemId item)
        {
            var producers = _world.Schematics.ForOutput(item);
            var candidates = new List<SchematicDefinition>(producers.Count);
            foreach (var producer in producers)
            {
                if (!producer.ByRequestOnly && _world.IsUnlocked(producer.Id))
                {
                    candidates.Add(producer);
                }
            }

            return candidates;
        }

        /// <summary>
        /// Today's rule (kilogram economy, Decision 5): the first recipe whose every input storage
        /// can pay for, for the whole deficit's runs, beyond what this order already counts on of it;
        /// else, if the vessel cannot mine, the first fed only by passive sources; else the first.
        /// Without the second step a vessel with no miner and no Matter Mix would order Matter Mix
        /// that can never arrive; cover counts the whole deficit and not one run, or storage with rock
        /// for one run of two would start separating and then wait on a trip.
        /// </summary>
        private SchematicDefinition ChooseRecipe(IReadOnlyList<SchematicDefinition> candidates, long deficit)
        {
            if (candidates.Count == 1)
            {
                return candidates[0];
            }

            foreach (var candidate in candidates)
            {
                // A recipe that would need more runs than a job holds is refused whichever is chosen,
                // and its runs times an input would overflow the cover sum, so it is never cover.
                var runs = RunsFor(deficit, candidate);
                if (runs <= int.MaxValue && candidate.Inputs.All(input => Left(input.Item) >= input.Quantity * runs))
                {
                    return candidate;
                }
            }

            if (!_world.CanMine)
            {
                foreach (var candidate in candidates)
                {
                    if (candidate.Inputs.All(input => _world.IsMadePassively(input.Item)))
                    {
                        return candidate;
                    }
                }
            }

            return candidates[0];
        }

        /// <summary>
        /// The runs that make <paramref name="deficit"/>, rounded up, worked out by quotient and
        /// remainder. <see cref="IntMath.CeilDiv"/> adds before it divides, which wraps a goal near
        /// the largest long into negative runs: a job that would "make" a negative amount and plan
        /// negative inputs beneath it rather than being refused.
        /// </summary>
        private static long RunsFor(long deficit, SchematicDefinition schematic)
        {
            var per = schematic.Output.Quantity;
            return deficit / per + (deficit % per == 0 ? 0 : 1);
        }

        /// <summary>What storage has left of an item once this order's need of it so far is counted.</summary>
        private long Left(ItemId item) => Math.Max(0, _world.Free(item) - _need.GetValueOrDefault(item));

        /// <summary>
        /// Gives each job, makers first, its room: the player's pick, checked, or the room expected
        /// to finish it soonest, with this order's earlier jobs counted as listed work.
        /// </summary>
        private List<PlannedJob> PlaceJobs()
        {
            var rooms = _world.Rooms;
            var listed = new Dictionary<ExecutorId, long>();
            var last = new Dictionary<ExecutorId, SchematicId?>();
            foreach (var room in rooms)
            {
                listed[room.Id] = room.ListedTicks;
                last[room.Id] = room.LastRecipe;
            }

            var ends = new Dictionary<ItemId, long>();
            var jobs = new List<PlannedJob>(_made.Count);
            for (var i = _made.Count - 1; i >= 0; i--)
            {
                var (schematic, runs) = _made[i];
                RoomView? chosen = null;
                var finish = long.MaxValue;
                if (_request.Rooms is { } picks && picks.TryGetValue(schematic.Id, out var picked))
                {
                    foreach (var room in rooms)
                    {
                        if (room.Id == picked && Finish(room, schematic, runs, listed, last) is { } at)
                        {
                            chosen = room;
                            finish = at;
                            break;
                        }
                    }

                    if (chosen is null)
                    {
                        _refusal ??= $"{_world.NameOf(picked)} cannot run {RecipeWords(schematic)}.";
                        continue;
                    }
                }
                else
                {
                    foreach (var room in rooms)
                    {
                        if (Finish(room, schematic, runs, listed, last) is { } at
                            && (chosen is null || (room.TakesOrderedWork, chosen.TakesOrderedWork) switch
                            {
                                (true, false) => true,
                                (false, true) => false,
                                _ => at < finish,
                            }))
                        {
                            chosen = room;
                            finish = at;
                        }
                    }

                    if (chosen is null)
                    {
                        _refusal ??= $"No room can run {RecipeWords(schematic)}.";
                        continue;
                    }
                }

                listed[chosen.Id] = finish;
                last[chosen.Id] = schematic.Id;

                // A job cannot end before the jobs making its inputs, and then its last run.
                var end = finish;
                foreach (var input in schematic.Inputs)
                {
                    if (ends.TryGetValue(input.Item, out var madeBy))
                    {
                        end = Math.Max(end, madeBy + RunTicks(chosen, schematic));
                    }
                }

                ends[schematic.Output.Item] = end;
                jobs.Add(new PlannedJob(schematic.Id, runs, chosen.Id, end));
            }

            return jobs;
        }

        /// <summary>
        /// When <paramref name="room"/> would finish the job, or null when it is not offered: of
        /// another type, or with no built line from storage or none home.
        /// </summary>
        private long? Finish(
            RoomView room,
            SchematicDefinition schematic,
            long runs,
            IReadOnlyDictionary<ExecutorId, long> listed,
            IReadOnlyDictionary<ExecutorId, SchematicId?> last)
        {
            if (room.Type != schematic.RequiredFacilityType)
            {
                return null;
            }

            var buffer = _world.BufferOf(room.Id);
            if (_world.FastestLine(_world.Storage, buffer) is not { } feed
                || _world.FastestLine(buffer, HomeOf(schematic.Output.Item)) is not { } home)
            {
                return null;
            }

            var carriedIn = 0L;
            foreach (var input in schematic.Inputs)
            {
                carriedIn += input.Quantity * runs;
            }

            var paced = Math.Max(
                runs * RunTicks(room, schematic),
                Math.Max(
                    IntMath.CeilDiv(carriedIn, Math.Max(1, feed)),
                    IntMath.CeilDiv(schematic.Output.Quantity * runs, Math.Max(1, home))));
            var changeover = last[room.Id] is { } setUp && setUp != schematic.Id ? room.SwitchOverTicks : 0;
            return listed[room.Id] + changeover + paced;
        }

        private static long RunTicks(RoomView room, SchematicDefinition schematic) =>
            IntMath.CeilDiv(schematic.EffortPerRun.Value, Math.Max(1, room.WorkRatePerTick));

        private StorageId HomeOf(ItemId item) => _world.HangarFor(item) ?? _world.Storage;

        /// <summary>The milli-units of bots this order's jobs make, every one of which needs a place in the hangar.</summary>
        private long BotsMade()
        {
            var bots = 0L;
            foreach (var (schematic, runs) in _made)
            {
                if (_world.HangarFor(schematic.Output.Item) is not null)
                {
                    bots += schematic.Output.Quantity * runs;
                }
            }

            return bots;
        }

        /// <summary>
        /// Whether storage would be over full once every job has run: each job's inputs called out of
        /// it and its output put back, less what goes to the hangar instead (Decision 5). Netted per
        /// item, so an intermediate the order makes and uses again counts only for what is left over.
        /// A goal delivered to a slot passes through storage and leaves it, so it is taken off again:
        /// counted as staying, 300 bulkheads bound for a slot would warn of an overfill that never comes.
        /// </summary>
        private bool WillOverfill()
        {
            var change = new Dictionary<ItemId, long>();
            var goal = _request.Goal;
            if (GoalLeavesStorage && _world.HangarFor(goal.Item) is null)
            {
                change[goal.Item] = -goal.Quantity;
            }

            foreach (var (schematic, runs) in _made.Select(m => (m.Schematic, (long)m.Runs)).Concat(_byReactors))
            {
                foreach (var input in schematic.Inputs)
                {
                    change[input.Item] = change.GetValueOrDefault(input.Item) - input.Quantity * runs;
                }

                if (_world.HangarFor(schematic.Output.Item) is null)
                {
                    var output = schematic.Output;
                    change[output.Item] = change.GetValueOrDefault(output.Item) + output.Quantity * runs;
                }
            }

            var takenOut = new List<ItemAmount>();
            var putIn = new List<ItemAmount>();
            foreach (var item in _items.Concat(_raws.Select(r => r.Item)).Distinct())
            {
                var net = change.GetValueOrDefault(item);
                if (net < 0)
                {
                    takenOut.Add(new ItemAmount(item, -net));
                }
                else if (net > 0)
                {
                    putIn.Add(new ItemAmount(item, net));
                }
            }

            return _world.StorageVolumeAfter(takenOut, putIn) > StorageArchetype.FullHold;
        }
    }
}
