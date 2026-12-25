using Dimenship.Core.Content;
using Dimenship.Core.Production;
using Dimenship.Core.Simulation;

namespace Dimenship.Core.Orders;

/// <summary>
/// Turns a request into one job and what it takes, read from storage as it stands (tasks book their material spec,
/// Decisions 1 and 8). Pure over <see cref="IOrderWorld"/>: it changes nothing, and the same world and request always
/// give the same plan.
/// <para>
/// <b>It looks no further than the job's own inputs.</b> A part storage lacks is listed as lacked and given no job: the
/// player queues it, or a program makes it. Planning the whole chain was rejected, because it put work in rooms the
/// player had not picked, for parts two orders could then both count on and nobody make. So a missing part is never a
/// refusal: the order is placed, asks for the part like every other task, and waits.
/// </para>
/// <para>
/// <b>Storage's unbooked stock of the goal counts first</b>, so a construction unit already aboard is delivered and not made
/// again, and one set aside for another task is not mistaken for it, unless the request names the recipe or the room, or a
/// reactor makes the goal: those make the whole amount whatever storage holds, because that is what asking for them means.
/// </para>
/// <para>
/// <b>A recipe is chosen as the kilogram economy decided</b> (its Decision 5): among the goal's
/// unlocked recipes in declaration order, never one that is <see cref="SchematicDefinition.ByRequestOnly"/>,
/// the first whose inputs unbooked stock can pay for in full;
/// else, on a vessel that cannot mine, the first fed only by passive sources; else the first.
/// </para>
/// <para>
/// <b>The job goes to the room expected to finish it soonest</b> (room programs spec, Decision 3): its listed work, one
/// changeover if it was last set up for another recipe, then the longer of the job's own work and
/// the longest any one line needs to carry the whole job in or home; a tie goes to the first room
/// declared. A room no built line reaches from storage,
/// or with no line home (a bot's home is its hangar), is not offered, and neither is one of another
/// type. One whose program has no line for queued work is chosen only when every other is the same, because
/// the job would wait there for ever; the plan then warns of it (<c>WaitText.Warnings</c>). The player's own pick is
/// checked the same way and refused, not corrected, except that a program is theirs to change after.
/// </para>
/// <para>
/// <b>A design is one job too, and it is always made</b> (bot equipment spec, Decision 8): what it takes is worked out from
/// its parts, and nothing aboard counts toward it, since a bot already there is somebody else. A bot that could not work is
/// planned like any other, because what is asked of it is the launch's to judge.
/// </para>
/// </summary>
public static class OrderPlanner
{
    /// <summary>What a bot order is refused with when the hangar is full (Decision 7).</summary>
    public const string NoHangarPlace = "The hangar has no place for another bot.";

    /// <summary>What a bot asked for as goods is refused with: no recipe makes one, so its order would wait for good.</summary>
    public const string NeedsDesign = "A bot is built from a design.";

    /// <summary>What a design's order is refused with when its goal is anything but one unit of the design's own frame.</summary>
    public const string OneBotOnly = "An order for a design builds one bot.";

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

    /// <summary>One planning pass. Built and thrown away per request.</summary>
    private sealed class Planning(IOrderWorld world, OrderRequest request)
    {
        public OrderPlan Run()
        {
            var goal = request.Goal;
            if (goal.Quantity <= 0)
            {
                return Refused("An order needs a quantity.");
            }

            if (request.Design is { } design)
            {
                return ForDesign(design);
            }

            if (world.IsBot(goal.Item))
            {
                return Refused(NeedsDesign);
            }

            SchematicDefinition? requested = null;
            if (request.Recipe is { } recipe)
            {
                if (!world.Schematics.TryGet(recipe, out var named))
                {
                    // An id the catalog lacks has no words to show; naming it would show an id.
                    return Refused("There is no such recipe.");
                }

                if (named.Output.Item != goal.Item)
                {
                    return Refused($"{RecipeWords(named)} does not make {world.LabelOf(goal.Item)}.");
                }

                if (!world.IsUnlocked(recipe))
                {
                    return Refused($"{RecipeWords(named)} is not unlocked.");
                }

                requested = named;
            }

            var schematic = requested ?? ChooseRecipe(Candidates(goal.Item), goal.Quantity);
            if (MadeInAReactor(schematic) && GoalLeavesStorage)
            {
                return Refused(ToStorageOnly(world.LabelOf(goal.Item)));
            }

            var whole = requested is not null || MadeInAReactor(schematic) || (schematic is not null && Picked(schematic) is not null);
            var used = whole ? 0 : Math.Min(Math.Max(0, world.Unbooked(goal.Item)), goal.Quantity);
            var deficit = goal.Quantity - used;
            var takes = new List<Ingredient>();

            // Nothing makes it, or it comes by itself: the order has no job, and waits for all of it.
            if (deficit > 0 && (schematic is null || (!whole && world.IsMadePassively(goal.Item))))
            {
                takes.Add(Taken(goal.Item, goal.Quantity, used, null));
                return new OrderPlan(request, null, takes, WillOverfill(null, 0), 0, null);
            }

            if (used > 0)
            {
                takes.Add(new Ingredient(goal.Item, used, used, false));
            }

            if (deficit == 0)
            {
                return new OrderPlan(request, null, takes, WillOverfill(null, 0), 0, null);
            }

            var runs = RunsFor(deficit, schematic!);
            if (runs > int.MaxValue)
            {
                return Refused($"{RecipeWords(schematic!)} would need more runs than one job can hold.");
            }

            return Made(schematic!, (int)runs, takes);
        }

        /// <summary>The one job that builds a new bot, or why it may not be built.</summary>
        private OrderPlan ForDesign(BotDesign design)
        {
            if (request.Goal != new ItemAmount(design.Build.Frame, Units.MilliPerUnit))
            {
                return Refused(OneBotOnly);
            }

            if (world.FaultOf(design.Build) is { } fault)
            {
                return Refused(fault);
            }

            var plan = Made(world.RecipeOf(design), 1, new List<Ingredient>());
            return plan.Refusal is null && world.HangarPlacesLeft < 1 ? plan with { Refusal = NoHangarPlace } : plan;
        }

        /// <summary>The plan that runs this recipe so many times, in the room that suits it, beside what the order <paramref name="takes"/> already.</summary>
        private OrderPlan Made(SchematicDefinition schematic, int runs, List<Ingredient> takes)
        {
            var job = Place(schematic, runs, out var refusal);
            foreach (var input in schematic.Inputs)
            {
                var asked = input.Quantity * runs;
                takes.Add(Taken(input.Item, asked, Math.Min(asked, Math.Max(0, world.Unbooked(input.Item))), job?.Room));
            }

            return new OrderPlan(request, job, takes, WillOverfill(schematic, runs), job?.EstimatedTicks ?? 0, refusal);
        }

        private Ingredient Taken(ItemId item, long asked, long inStorage, ExecutorId? room)
        {
            var supply = inStorage < asked ? world.SupplyOf(item, asked - inStorage, room) : Supply.Nobody;
            return new Ingredient(item, asked, inStorage, supply.BeingMade) { ReactorsNeed = supply.ReactorsNeed };
        }

        private static bool MadeInAReactor(SchematicDefinition? schematic) =>
            schematic?.RequiredFacilityType == FacilityType.MatterReactor;

        private bool GoalLeavesStorage =>
            (request.Destination is { } destination && destination != world.Storage) || request.AssemblyTarget is not null;

        private OrderPlan Refused(string refusal) =>
            new(request, null, Array.Empty<Ingredient>(), WillOverfillStorage: false, EstimatedTicks: 0, refusal);

        /// <summary>The room the player named for a recipe, or null when they left it to the planner.</summary>
        private ExecutorId? Picked(SchematicDefinition schematic) =>
            request.Rooms is { } picks && picks.TryGetValue(schematic.Id, out var picked) ? picked : null;

        /// <summary>A recipe in the player's words (<see cref="Orders.RecipeWords"/>), by this world's labels.</summary>
        private string RecipeWords(SchematicDefinition schematic) => Orders.RecipeWords.Of(schematic, world.LabelOf);

        /// <summary>
        /// The unlocked recipes making <paramref name="item"/>, in declaration order, less any the
        /// player must ask for by name (Decision 9). Left in, recycling Scrap would be a recipe for
        /// Basic Metals planning could choose by itself, spending Scrap nobody offered.
        /// </summary>
        private List<SchematicDefinition> Candidates(ItemId item)
        {
            var candidates = new List<SchematicDefinition>();
            foreach (var producer in world.Schematics.ForOutput(item))
            {
                if (!producer.ByRequestOnly && world.IsUnlocked(producer.Id))
                {
                    candidates.Add(producer);
                }
            }

            return candidates;
        }

        /// <summary>
        /// The recipe for a goal the request names none for, or null when nothing makes it (kilogram economy, Decision 5):
        /// the first whose every input unbooked stock can pay for, for all the runs;
        /// else, if the vessel cannot mine, the first fed only by passive sources; else the first.
        /// Without the second step a vessel with no miner and no Matter Mix would order Matter Mix
        /// that can never arrive; cover counts every run and not one, or storage with rock
        /// for one run of two would start separating and then wait on a trip.
        /// </summary>
        private SchematicDefinition? ChooseRecipe(IReadOnlyList<SchematicDefinition> candidates, long quantity)
        {
            if (candidates.Count <= 1)
            {
                return candidates.FirstOrDefault();
            }

            foreach (var candidate in candidates)
            {
                // A recipe that would need more runs than a job holds is refused whichever is chosen,
                // and its runs times an input would overflow the cover sum, so it is never cover.
                var runs = RunsFor(quantity, candidate);
                if (runs <= int.MaxValue && candidate.Inputs.All(input => world.Unbooked(input.Item) >= input.Quantity * runs))
                {
                    return candidate;
                }
            }

            return (world.CanMine ? null : candidates.FirstOrDefault(c => c.Inputs.All(input => world.IsMadePassively(input.Item))))
                ?? candidates[0];
        }

        /// <summary>
        /// The runs that make <paramref name="deficit"/>, rounded up, worked out by quotient and
        /// remainder. <see cref="IntMath.CeilDiv"/> adds before it divides, which wraps a goal near
        /// the largest long into negative runs: a job that would "make" a negative amount and take
        /// negative inputs rather than being refused.
        /// </summary>
        private static long RunsFor(long deficit, SchematicDefinition schematic)
        {
            var per = schematic.Output.Quantity;
            return deficit / per + (deficit % per == 0 ? 0 : 1);
        }

        /// <summary>The job in its room: the player's pick, checked, or the room expected to finish it soonest; null and why when none can run it.</summary>
        private PlannedJob? Place(SchematicDefinition schematic, int runs, out string? refusal)
        {
            refusal = null;
            RoomView? chosen = null;
            var finish = long.MaxValue;
            var picked = Picked(schematic);
            foreach (var room in world.Rooms)
            {
                if ((picked is { } pick && room.Id != pick) || Finish(room, schematic, runs) is not { } at)
                {
                    continue;
                }

                if (chosen is null || (room.TakesOrderedWork, chosen.TakesOrderedWork) switch
                    {
                        (true, false) => true,
                        (false, true) => false,
                        _ => at < finish,
                    })
                {
                    chosen = room;
                    finish = at;
                }
            }

            if (chosen is null)
            {
                refusal = picked is { } asked
                    ? $"{world.NameOf(asked)} cannot {Doing()}."
                    : $"No room can {Doing()}.";
                return null;
            }

            return new PlannedJob(schematic.Id, runs, chosen.Id, finish);

            string Doing() => request.Design is null ? $"run {RecipeWords(schematic)}" : "build a bot";
        }

        /// <summary>
        /// When <paramref name="room"/> would finish the job, or null when it is not offered: of
        /// another type, or with no built line from storage or none home.
        /// </summary>
        private long? Finish(RoomView room, SchematicDefinition schematic, long runs)
        {
            if (room.Type != schematic.RequiredFacilityType)
            {
                return null;
            }

            var buffer = world.BufferOf(room.Id);
            if (world.FastestLine(world.Storage, buffer) is not { } feed
                || world.FastestLine(buffer, world.HangarFor(schematic.Output.Item) ?? world.Storage) is not { } home)
            {
                return null;
            }

            var carriedIn = 0L;
            foreach (var input in schematic.Inputs)
            {
                carriedIn += input.Quantity * runs;
            }

            var paced = Math.Max(
                runs * IntMath.CeilDiv(schematic.EffortPerRun.Value, Math.Max(1, room.WorkRatePerTick)),
                Math.Max(
                    IntMath.CeilDiv(carriedIn, Math.Max(1, feed)),
                    IntMath.CeilDiv(schematic.Output.Quantity * runs, Math.Max(1, home))));
            var changeover = room.LastRecipe is { } setUp && setUp != schematic.Id ? room.SwitchOverTicks : 0;
            return room.ListedTicks + changeover + paced;
        }

        /// <summary>
        /// Whether storage would be over full once the job has run: its inputs called out of
        /// it and its output put back, less what goes to the hangar instead (Decision 5).
        /// A goal delivered to a slot passes through storage and leaves it, so it is taken off again:
        /// counted as staying, 300 bulkheads bound for a slot would warn of an overfill that never comes.
        /// </summary>
        private bool WillOverfill(SchematicDefinition? schematic, long runs)
        {
            var goal = request.Goal;
            var kept = 0L;
            if (world.HangarFor(goal.Item) is null)
            {
                kept = (schematic is null ? 0 : schematic.Output.Quantity * runs) - (GoalLeavesStorage ? goal.Quantity : 0);
            }

            var takenOut = schematic is null
                ? new List<ItemAmount>()
                : schematic.Inputs.Select(input => new ItemAmount(input.Item, input.Quantity * runs)).ToList();
            var putIn = new List<ItemAmount>();
            if (kept != 0)
            {
                (kept < 0 ? takenOut : putIn).Add(new ItemAmount(goal.Item, Math.Abs(kept)));
            }

            return world.StorageVolumeAfter(takenOut, putIn) > StorageArchetype.FullHold;
        }
    }
}
