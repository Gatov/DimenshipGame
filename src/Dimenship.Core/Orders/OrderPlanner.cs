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
/// <para>
/// <b>A refit is planned from the bot as it stands</b> (Decision 9): what goes in is the difference from what it has, and the
/// bot's own way to the factory is counted with the material's, so a factory that could build a new bot and not be sent one
/// is not offered.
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

    /// <summary>What a refit's order is refused with when its goal is anything but one unit of its bot's frame.</summary>
    public const string OneRefitOnly = "An order for a refit changes one bot.";

    /// <summary>What a refit to another frame is refused with. A bot of another frame is another bot.</summary>
    public const string FrameIsFixed = "A bot's frame cannot be changed.";

    /// <summary>What a bot or a refit designed with a part broken that is not broken now is refused with (<see cref="BotBuilds.BreaksAt"/>).</summary>
    public const string NothingBrokenIsMade = "No factory makes a broken part.";

    /// <summary>
    /// What a refit is refused with when no factory has a built line from the bot's hangar and one back to it: the bot would
    /// wait for good, or be made over and never come home.
    /// </summary>
    public const string NoWayThereAndBack = "No factory can be reached from the hangar and send a bot back.";

    /// <summary>What a bot's order is refused with when it sends the bot anywhere but home (<see cref="SentElsewhere"/>).</summary>
    public const string ToHangarOnly = "A bot can be sent to the hangar only.";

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

    /// <summary>
    /// Whether a request for a bot, new or refitted, sends it anywhere but where every bot goes: its hangar, or storage, which
    /// is where an order that names no place goes and reads for a bot as its hangar. A factory sends its bots to that hangar
    /// whatever the order says, so an order naming another place would count no arrival and stay unfinished for good.
    /// </summary>
    internal static bool SentElsewhere(IOrderWorld world, OrderRequest request) =>
        request.AssemblyTarget is not null
        || (request.Destination is { } to && to != world.Storage && to != world.HangarFor(request.Goal.Item));

    /// <summary>
    /// Why a bot may not be refitted so, whichever factory does it, in the player's words, or null when it may. Planning and
    /// placing ask this one question, since a plan is a record anybody may write and the bot may have left under it.
    /// </summary>
    internal static string? RefitFault(IOrderWorld world, OrderRequest request, BotRefit refit)
    {
        if (world.BotOf(refit.Bot) is not { } bot)
        {
            return $"There is no bot {refit.Bot}.";
        }

        return request.Goal != new ItemAmount(refit.To.Frame, Units.MilliPerUnit) ? OneRefitOnly
            : SentElsewhere(world, request) ? ToHangarOnly
            : bot.Hangar is null ? $"{bot.Name} is not in the hangar."
            : bot.RefitOrdered ? $"{bot.Name} already has a refit ordered."
            : bot.Build.Frame != refit.To.Frame ? FrameIsFixed
            : world.FaultOf(refit.To) ?? BrokenFault(bot.Build, refit.To)
                ?? (bot.Build == refit.To ? $"{bot.Name} is already built so." : null);
    }

    /// <summary>
    /// Why a new bot may not be built so, in the player's words, or null when it may. Asked by planning and placing alike, for the
    /// reason <see cref="RefitFault"/> is.
    /// </summary>
    internal static string? DesignFault(IOrderWorld world, BotDesign design) =>
        world.FaultOf(design.Build) ?? BrokenFault(null, design.Build);

    /// <summary>Why a factory may not make <paramref name="to"/> of <paramref name="from"/> for a broken part in it (<see cref="BotBuilds.BreaksAt"/>), or null.</summary>
    private static string? BrokenFault(BotBuild? from, BotBuild to) => BotBuilds.BreaksAt(from, to) is null ? null : NothingBrokenIsMade;

    /// <summary>
    /// Whether a bot can go from <paramref name="hangar"/> to a factory working out of <paramref name="buffer"/> and come back:
    /// a built line each way, and the hangar the one every bot is sent home to.
    /// </summary>
    internal static bool CanGoAndReturn(IOrderWorld world, StorageId hangar, StorageId buffer, ItemId frame) =>
        world.HangarFor(frame) == hangar
        && world.FastestLine(hangar, buffer) is not null
        && world.FastestLine(buffer, hangar) is not null;

    /// <summary>One planning pass. Built and thrown away per request.</summary>
    private sealed class Planning(IOrderWorld world, OrderRequest request)
    {
        /// <summary>The hangar the bot of a refit leaves from, or null for any other order.</summary>
        private StorageId? _leaves;

        public OrderPlan Run()
        {
            var goal = request.Goal;
            if (goal.Quantity <= 0)
            {
                return Refused("An order needs a quantity.");
            }

            if (request.Refit is { } refit)
            {
                return ForRefit(refit);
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

            var lots = schematic!.LotsFor(deficit);
            if (lots > int.MaxValue)
            {
                return Refused($"{RecipeWords(schematic!)} is more than one job can hold.");
            }

            return Made(schematic!, (int)lots, takes);
        }

        /// <summary>The one job that builds a new bot, or why it may not be built.</summary>
        private OrderPlan ForDesign(BotDesign design)
        {
            if (request.Goal != new ItemAmount(design.Build.Frame, Units.MilliPerUnit))
            {
                return Refused(OneBotOnly);
            }

            if (SentElsewhere(world, request))
            {
                return Refused(ToHangarOnly);
            }

            if (DesignFault(world, design) is { } fault)
            {
                return Refused(fault);
            }

            var plan = Made(world.RecipeOf(new Assemble(design)), 1, new List<Ingredient>());
            return plan.Refusal is null && world.HangarPlacesLeft < 1 ? plan with { Refusal = NoHangarPlace } : plan;
        }

        /// <summary>The one job that refits a bot, or why it may not be. It asks no place in the hangar, since the bot keeps its own.</summary>
        private OrderPlan ForRefit(BotRefit refit)
        {
            if (RefitFault(world, request, refit) is { } fault)
            {
                return Refused(fault);
            }

            var bot = world.BotOf(refit.Bot)!;
            _leaves = bot.Hangar;
            return Made(world.RecipeOf(new Refit(refit.Bot, bot.Build, refit.To)), 1, new List<Ingredient>()) with { From = bot.Build };
        }

        /// <summary>The plan that makes so many lots of this recipe, in the room that suits it, beside what the order <paramref name="takes"/> already.</summary>
        private OrderPlan Made(SchematicDefinition schematic, int lots, List<Ingredient> takes)
        {
            var job = Place(schematic, lots, out var refusal);
            foreach (var input in schematic.Inputs)
            {
                var asked = input.Quantity * lots;
                takes.Add(Taken(input.Item, asked, Math.Min(asked, Math.Max(0, world.Unbooked(input.Item))), job?.Room));
            }

            return new OrderPlan(request, job, takes, WillOverfill(schematic, lots), job?.EstimatedTicks ?? 0, refusal);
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
        /// the first whose every input unbooked stock can pay for, for all of it;
        /// else, if the vessel cannot mine, the first fed only by passive sources; else the first.
        /// Without the second step a vessel with no miner and no Matter Mix would order Matter Mix
        /// that can never arrive; cover counts every lot and not one, or storage with rock
        /// for half of it would start separating and then wait on a trip.
        /// </summary>
        private SchematicDefinition? ChooseRecipe(IReadOnlyList<SchematicDefinition> candidates, long quantity)
        {
            if (candidates.Count <= 1)
            {
                return candidates.FirstOrDefault();
            }

            foreach (var candidate in candidates)
            {
                // A recipe that would need more lots than a job holds is refused whichever is chosen,
                // and its lots times an input would overflow the cover sum, so it is never cover.
                var lots = candidate.LotsFor(quantity);
                if (lots <= int.MaxValue && candidate.Inputs.All(input => world.Unbooked(input.Item) >= input.Quantity * lots))
                {
                    return candidate;
                }
            }

            return (world.CanMine ? null : candidates.FirstOrDefault(c => c.Inputs.All(input => world.IsMadePassively(input.Item))))
                ?? candidates[0];
        }

        /// <summary>The job in its room: the player's pick, checked, or the room expected to finish it soonest; null and why when none can run it.</summary>
        private PlannedJob? Place(SchematicDefinition schematic, int lots, out string? refusal)
        {
            refusal = null;
            RoomView? chosen = null;
            var finish = long.MaxValue;
            var picked = Picked(schematic);
            foreach (var room in world.Rooms)
            {
                if ((picked is { } pick && room.Id != pick) || Finish(room, schematic, lots) is not { } at)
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
                    : request.Refit is not null ? NoWayThereAndBack : $"No room can {Doing()}.";
                return null;
            }

            return new PlannedJob(schematic.Id, lots, chosen.Id, finish);

            string Doing() =>
                request.Refit is not null ? "refit a bot" : request.Design is not null ? "build a bot" : $"run {RecipeWords(schematic)}";
        }

        /// <summary>
        /// When <paramref name="room"/> would finish the job, or null when it is not offered: of
        /// another type, or with no built line from storage or none home, or none for the bot of a refit to come by.
        /// </summary>
        private long? Finish(RoomView room, SchematicDefinition schematic, long lots)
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

            var botIn = 0L;
            if (_leaves is { } hangar)
            {
                if (!CanGoAndReturn(world, hangar, buffer, schematic.Output.Item))
                {
                    return null;
                }

                botIn = IntMath.CeilDiv(Units.MilliPerUnit, Math.Max(1, world.FastestLine(hangar, buffer)!.Value));
            }

            var carriedIn = 0L;
            foreach (var input in schematic.Inputs)
            {
                carriedIn += input.Quantity * lots;
            }

            var paced = Math.Max(
                room.Run.Of(schematic).TicksFor(lots),
                Math.Max(
                    Math.Max(botIn, IntMath.CeilDiv(carriedIn, Math.Max(1, feed))),
                    IntMath.CeilDiv(schematic.Output.Quantity * lots, Math.Max(1, home))));
            var changeover = room.LastRecipe is { } setUp && setUp != schematic.Id ? room.SwitchOverTicks : 0;
            return room.ListedTicks + changeover + paced;
        }

        /// <summary>
        /// Whether storage would be over full once the job has run: its inputs called out of
        /// it and its output put back, less what goes to the hangar instead (Decision 5).
        /// A goal delivered to a slot passes through storage and leaves it, so it is taken off again:
        /// counted as staying, 300 bulkheads bound for a slot would warn of an overfill that never comes.
        /// </summary>
        private bool WillOverfill(SchematicDefinition? schematic, long lots)
        {
            var goal = request.Goal;
            var kept = 0L;
            if (world.HangarFor(goal.Item) is null)
            {
                kept = (schematic is null ? 0 : schematic.Output.Quantity * lots) - (GoalLeavesStorage ? goal.Quantity : 0);
            }

            var takenOut = schematic is null
                ? new List<ItemAmount>()
                : schematic.Inputs.Select(input => new ItemAmount(input.Item, input.Quantity * lots)).ToList();
            var putIn = new List<ItemAmount>();
            if (kept != 0)
            {
                (kept < 0 ? takenOut : putIn).Add(new ItemAmount(goal.Item, Math.Abs(kept)));
            }

            return world.StorageVolumeAfter(takenOut, putIn) > StorageArchetype.FullHold;
        }
    }
}
