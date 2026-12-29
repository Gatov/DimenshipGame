using Dimenship.Core.Content;
using Dimenship.Core.Orders;
using Dimenship.Core.Production;
using Dimenship.Core.State;

namespace Dimenship.Core.Simulation;

/// <summary>
/// The live world as order planning reads it (<see cref="IOrderWorld"/>): storage as it stands, the
/// built rooms with the work their jobs have listed, the lines, the hangar and what the orders already
/// placed have booked (room programs spec, Decisions 1 to 7; tasks book their material spec, Decision 8). Built over the
/// state and the engine's stateless collaborators and never handed the engine, so a plan cannot depend on when in a tick it
/// was asked for. <paramref name="supplyOf"/> is <see cref="RoomHelp.WouldBeMade"/>, given as a question because that
/// reading is itself built over this one. The old planner's view of the world stood beside it until the plans went (room
/// programs plan, Task 12).
/// <para>
/// Every list is walked in declaration order, and the orders in rank order, because planning breaks
/// its ties by the order it is answered in.
/// </para>
/// </summary>
internal sealed class EngineOrderWorld(
    ContentCatalog catalog,
    WorldState state,
    Resolver resolve,
    StorageMath storages,
    ItemAcceptance acceptance,
    Bookings bookings,
    Func<ItemId, long, ExecutorId?, Supply> supplyOf)
    : IOrderWorld
{
    public SchematicCatalog Schematics => catalog.Schematics;

    public StorageId Storage => state.Vessel.Hold;

    /// <summary>
    /// The built factories and reactors that take commands, in declaration order. A pad runs no
    /// recipe and the extractor takes no order, so neither is a room.
    /// </summary>
    public IReadOnlyList<RoomView> Rooms
    {
        get
        {
            var rooms = new List<RoomView>();
            foreach (var facility in state.Vessel.Facilities)
            {
                if (!resolve.IsRoom(facility) || !facility.Built)
                {
                    continue;
                }

                rooms.Add(new RoomView(
                    facility.Id,
                    resolve.Archetype(facility).Type,
                    resolve.Run(facility),
                    ListedTicks(facility),
                    LastRecipe(facility),
                    resolve.SwitchOverTicks(facility))
                {
                    TakesOrderedWork = state.ProgramOf(catalog, facility) is { TakesOrderedWork: true },
                });
            }

            return rooms;
        }
    }

    /// <summary>
    /// Whether a facility is a room: a factory or a reactor that takes commands. One question, which
    /// placing an order and setting a room's program ask too.
    /// </summary>
    public static bool IsRoom(FacilityArchetype archetype) =>
        archetype.Commandable && archetype.Type is FacilityType.Factory or FacilityType.MatterReactor;

    /// <inheritdoc />
    public long Unbooked(ItemId item) => bookings.Walk().Unbooked(item);

    /// <inheritdoc />
    public Supply SupplyOf(ItemId item, long lacked, ExecutorId? room) => supplyOf(item, lacked, room);

    /// <summary>
    /// Whether a room may be set up for this. A frame's setup is no recipe and nothing locks it: a bot is built from its parts
    /// (bot equipment spec, Decision 8), and read as a locked recipe its order would wait for good.
    /// </summary>
    public bool IsUnlocked(SchematicId schematic) =>
        JobRecipe.FrameOf(schematic) is not null || state.Progress.UnlockedSchematics.Contains(schematic);

    /// <inheritdoc />
    /// <remarks>
    /// The miners are found by rule, never named: every bot built to do the work of some site with a yield, home or away, made
    /// and on its way, or still to be made by an unfinished job. One that cannot do it, short of power or with no thruster, is
    /// no miner: counted, it would have metal planned from Matter Mix it can never bring.
    /// <para>
    /// A bot whose refit is ordered counts as what the refit will make of it, on hold or not. No trip takes it until then, and
    /// a held refit lets go of it only by a cancel, which leaves no unfinished job to read.
    /// </para>
    /// <para>
    /// Story locks are not read (<see cref="StoryLock.ClosedBy"/>). That is harmless on shipped content,
    /// where the one story-locked site yields nothing and so names no miner. If a yielding site were
    /// story-locked and its miner the vessel's only one, this would answer true while no launch could
    /// reach the yield; the fix then is to skip a site <see cref="StoryLock.ClosedBy"/> names.
    /// </para>
    /// </remarks>
    public bool CanMine
    {
        get
        {
            var mining = catalog.Strata.Where(s => s.Brings.Any()).Select(s => s.Purpose).OfType<PurposeId>().ToHashSet();
            if (mining.Count == 0)
            {
                return false;
            }

            var refits = state.Tasks.All.Where(t => !t.IsFinished).Select(t => t.Script.Action).OfType<Refit>().ToList();
            return state.Bots.Bots.Select(b => refits.Find(r => r.Bot == b.Id)?.To ?? b.Build)
                .Concat(state.Bots.Homebound.Select(h => h.Design?.Build).OfType<BotBuild>())
                .Concat(DesignsToMake.Select(d => d.Build))
                .Any(Mines);

            bool Mines(BotBuild build) =>
                BotReading.Of(catalog, build) is { Purpose: { } purpose } can && mining.Contains(purpose) && can.Lack(atField: true) == BotLack.None;
        }
    }

    /// <summary>What unfinished jobs will still make bots of: an order's, and the run a cancel let finish.</summary>
    private IEnumerable<BotDesign> DesignsToMake =>
        state.Tasks.All.Where(t => !t.IsFinished).Select(t => t.Script.Action).OfType<Assemble>().Select(a => a.Design);

    /// <inheritdoc />
    /// <remarks>A built facility that takes no command, configured for a recipe that makes the item: the extractor and its void dust.</remarks>
    public bool IsMadePassively(ItemId item) => PassiveSources(item).Any();

    /// <summary>The facilities <see cref="IsMadePassively"/> speaks of, in declaration order.</summary>
    public IEnumerable<FacilityInstance> PassiveSources(ItemId item)
    {
        foreach (var facility in state.Vessel.Facilities)
        {
            if (facility.Built
                && !resolve.Archetype(facility).Commandable
                && facility.Configured is { } configured
                && catalog.Schematics.TryGet(configured, out var schematic)
                && schematic.Output.Item == item)
            {
                yield return facility;
            }
        }
    }

    /// <inheritdoc />
    /// <remarks>The rate of the line a haul takes (<see cref="LineBetween"/>).</remarks>
    public long? FastestLine(StorageId from, StorageId to) =>
        LineBetween(from, to) is { } line ? resolve.Throughput(line) : null;

    /// <summary>
    /// The fastest built line from <paramref name="from"/> to <paramref name="to"/>, and the first
    /// declared of equals (Decision 3), or null when no built line joins them. The player no longer
    /// chooses lines.
    /// </summary>
    public TransportInstance? LineBetween(StorageId from, StorageId to)
    {
        TransportInstance? fastest = null;
        foreach (var line in state.Vessel.Transports)
        {
            if (line.Built && line.From == from && line.To == to
                && (fastest is null || resolve.Throughput(line) > resolve.Throughput(fastest)))
            {
                fastest = line;
            }
        }

        return fastest;
    }

    public StorageId BufferOf(ExecutorId room) =>
        state.Vessel.Facilities.First(f => f.Id == room).LocalStorage;

    /// <inheritdoc />
    /// <remarks>
    /// The hangar the first dock in declaration order names, built or not, as the old ASSEMBLE chose
    /// it: a pad not built yet still names it, so a bot ordered on a new campaign has a place to go.
    /// </remarks>
    public StorageId? HangarFor(ItemId item) => acceptance.IsBot(item) ? Hangar : null;

    /// <inheritdoc />
    public bool IsBot(ItemId item) => acceptance.IsBot(item);

    /// <inheritdoc />
    /// <remarks>
    /// The story's lock is asked here (drone swarm spec, Decision 20), so a new bot and a refit are refused for it by one question, when
    /// planned and when placed. Held by a screen alone it would be a lock any other caller walks past.
    /// </remarks>
    public string? FaultOf(BotBuild build) =>
        BotBuilds.Fault(catalog, build)
        ?? (StoryLock.FirstClosed(build, catalog, state.StoryLocks, state.StoryFlags) is { } closed ? StoryLock.Refusal(closed.Label) : null);

    /// <inheritdoc />
    public SchematicDefinition RecipeOf(TaskAction job) => JobRecipe.Of(catalog, job);

    /// <inheritdoc />
    public BotView? BotOf(BotId id) =>
        state.Bots.Find(id) is { } bot ? new BotView(bot.Name, bot.Build, bot.Hangar, bot.Hangar is not null && state.RefitOf(bot) is not null) : null;

    public string LabelOf(ItemId item) => catalog.Item(item)?.Label ?? item.Value;

    public string NameOf(ExecutorId room) =>
        state.Vessel.Facilities.FirstOrDefault(f => f.Id == room) is { } facility
            ? WorldState.NameOf(catalog, facility)
            : room.Value;

    private StorageId? Hangar => HomeHangar(state.Vessel);

    /// <summary>
    /// The one hangar every bot a factory has made or refitted is sent to: the first dock's that names one. The save asks it
    /// too, so it cannot take for possible a bot on its way to a hangar no factory sends to.
    /// </summary>
    internal static StorageId? HomeHangar(VesselState vessel) => vessel.Facilities.FirstOrDefault(f => f.Hangar is not null)?.Hangar;

    /// <inheritdoc />
    /// <remarks>
    /// Counted by who each bot is and not by where its stock lies: a bot away on a trip lands here, one at a factory comes back
    /// here (<see cref="HangarFor"/>), and one made, in halves on a line, stands in no storage whole. Counted
    /// in whole bots, which is exact while every frame has one hold capacity, as
    /// both shipped frames do; frames of different sizes would need it counted in volume.
    /// </remarks>
    public long HangarPlacesLeft
    {
        get
        {
            if (Hangar is not { } hangar || catalog.Items.FirstOrDefault(i => i.Bot) is not { } bot)
            {
                return 0;
            }

            var away = state.Missions.Missions.Where(m => m.IsUnderWay && storages.HangarOf(m) == hangar).Select(m => m.Id).ToHashSet();
            var taken = state.Bots.Bots.Count(b => b.Hangar == hangar || b.Factory is not null || (b.Mission is { } trip && away.Contains(trip)))
                + state.Bots.Homebound.Count(h => h.Hangar == hangar && h.Design is not null)
                + DesignsToMake.Count();
            return Math.Max(0, storages.CapacityOf(hangar, bot.Id) / Units.MilliPerUnit - taken);
        }
    }

    /// <inheritdoc />
    /// <remarks>
    /// Storage's stock with <paramref name="takenOut"/> gone, never below nothing (an order may take
    /// out stock storage does not hold yet: a shortage, or void dust the extractor has still to make),
    /// and <paramref name="putIn"/> added, each item's volume floored as a holding's is. Summed in a
    /// 128-bit integer, because an amount times the full volume overflows a long past nine million
    /// units, and an order that large is exactly the one this must call over full.
    /// </remarks>
    public long StorageVolumeAfter(IReadOnlyList<ItemAmount> takenOut, IReadOnlyList<ItemAmount> putIn)
    {
        var after = new List<(ItemId Item, long Amount)>();
        foreach (var stored in state.Vessel.Storages.First(s => s.Id == Storage).Stock)
        {
            Add(stored.Item, stored.Amount);
        }

        foreach (var taken in takenOut)
        {
            Add(taken.Item, -taken.Quantity);
        }

        foreach (var put in putIn)
        {
            Add(put.Item, put.Quantity);
        }

        Int128 volume = 0;
        foreach (var (item, amount) in after)
        {
            var capacity = storages.CapacityOf(Storage, item);
            if (amount > 0 && capacity > 0)
            {
                volume += (Int128)amount * StorageArchetype.FullVolume / capacity;
            }
        }

        var permille = volume * StorageArchetype.FullHold / StorageArchetype.FullVolume;
        return permille > long.MaxValue ? long.MaxValue : (long)permille;

        void Add(ItemId item, long change)
        {
            var at = after.FindIndex(entry => entry.Item == item);
            if (at < 0)
            {
                after.Add((item, change));
            }
            else
            {
                after[at] = (item, after[at].Amount + change);
            }
        }
    }

    /// <summary>
    /// The ticks of work a room's unfinished jobs still have, by the runs their remaining lots take: the work listed for
    /// it, whatever their orders' rank, held orders included, because a room reaches every job in its
    /// list sooner or later.
    /// </summary>
    private long ListedTicks(FacilityInstance room)
    {
        var listed = 0L;
        foreach (var job in RoomJobs(room))
        {
            listed += resolve.Shape(room, job.Job).TicksFor(RoomList.LotsLeft(job));
        }

        return listed;
    }

    /// <summary>
    /// What a room will be set up for when it reaches a new job: the recipe of the last unfinished job
    /// in its list, or what it is set up for now when it has none.
    /// </summary>
    private SchematicId? LastRecipe(FacilityInstance room)
    {
        var last = room.Configured;
        foreach (var job in RoomJobs(room))
        {
            last = JobRecipe.SetupOf(job.Job);
        }

        return last;
    }

    /// <summary>A room's unfinished jobs, by its orders' rank and then their place in the order.</summary>
    private IEnumerable<TaskInstance> RoomJobs(FacilityInstance room)
    {
        foreach (var order in state.Orders.Ranked)
        {
            foreach (var job in RoomList.UnfinishedJobs(state, order))
            {
                if (job.ExecutorId == room.Id)
                {
                    yield return job;
                }
            }
        }
    }
}
