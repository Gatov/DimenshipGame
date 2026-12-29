using Dimenship.Core.Content;
using Dimenship.Core.Orders;
using Dimenship.Core.Production;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.Core.Tests.Content;

namespace Dimenship.Core.Tests.Orders;

/// <summary>
/// A vessel the order planner can read, written by hand: the planner is pure over
/// <see cref="IOrderWorld"/>, so its rules are tested without an engine, and nothing a tick does can
/// move a number under a test. The engine's own answer comes in Task 4 and is tested there.
/// <para>
/// Its recipes are the shipped ones unless a test hands it others. <see cref="With"/> puts stock in,
/// and <see cref="Unbooked"/> is that less what a test says is booked; void dust is the one item made passively, as
/// on the shipped vessel; a bot's hangar is <see cref="Hangar"/>. The volume of storage is the shipped
/// items' hold capacities over the stock the test put in, which is what the shipped hold measures.
/// </para>
/// </summary>
internal sealed class FakeOrderWorld : IOrderWorld
{
    public static readonly StorageId Hold = DefaultVessel.ResourceStorage;
    public static readonly StorageId Hangar = DefaultVessel.Hangar;

    private readonly Dictionary<ItemId, long> _stock = new();
    private readonly List<RoomView> _rooms = new();
    private readonly Dictionary<ExecutorId, StorageId> _buffers = new();
    private readonly Dictionary<(StorageId From, StorageId To), long> _lines = new();
    private readonly HashSet<SchematicId> _locked = new();
    private readonly Dictionary<ItemId, long> _booked = new();
    private readonly HashSet<ItemId> _made = new();
    private readonly Dictionary<BotId, BotView> _bots = new();

    public FakeOrderWorld(SchematicCatalog? schematics = null)
    {
        Schematics = schematics ?? Shipped.Catalog.Schematics;
    }

    public SchematicCatalog Schematics { get; }

    /// <summary>The shipped label, or the id for an item a test made up.</summary>
    public string LabelOf(ItemId item) => Shipped.Catalog.Item(item)?.Label ?? item.Value;

    /// <summary>The shipped vessel's name for a room it has, or the id for a room a test made up.</summary>
    public string NameOf(ExecutorId room) =>
        Shipped.DefaultVessel.Facilities.FirstOrDefault(f => f.Id == room) is { } facility
            ? facility.NameOverride ?? Shipped.Catalog.Facility(facility.Archetype)!.Label
            : room.Value;

    public StorageId Storage => Hold;

    public IReadOnlyList<RoomView> Rooms => _rooms;

    public bool CanMine { get; private set; } = true;

    public long HangarPlacesLeft { get; private set; } = 6;

    /// <summary>
    /// Sandbox's two built rooms as they open: Reactor Alpha set up to separate Basic Metals and
    /// Factory Alpha to press Components, each with the shipped lines to and from storage, and
    /// Factory Alpha's line to the hangar.
    /// </summary>
    public static FakeOrderWorld AsTheVesselOpens() =>
        new FakeOrderWorld()
            .Reactor(DefaultVessel.ReactorA, last: DefaultVessel.SeparateBasic)
            .Factory(DefaultVessel.FactoryA, last: DefaultVessel.PressComponents, hangarLine: 500);

    public FakeOrderWorld With(ItemId item, long quantity)
    {
        _stock[item] = _stock.GetValueOrDefault(item) + quantity;
        return this;
    }

    /// <summary>A built reactor with the shipped feed (33 kg a tick) and return (7 kg a tick), unless told otherwise.</summary>
    public FakeOrderWorld Reactor(
        ExecutorId id,
        long listed = 0,
        SchematicId? last = null,
        long feed = 33_000,
        long? home = 7_000) =>
        Room(id, FacilityType.MatterReactor, listed, last, feed, home, hangarLine: null);

    /// <summary>A built factory with the shipped feed and return (50 kg a tick each), unless told otherwise.</summary>
    public FakeOrderWorld Factory(
        ExecutorId id,
        long listed = 0,
        SchematicId? last = null,
        long feed = 50_000,
        long? home = 50_000,
        long? hangarLine = null) =>
        Room(id, FacilityType.Factory, listed, last, feed, home, hangarLine);

    public FakeOrderWorld Room(
        ExecutorId id,
        FacilityType type,
        long listed,
        SchematicId? last,
        long? feed,
        long? home,
        long? hangarLine)
    {
        var buffer = new StorageId(id.Value + "_buffer");
        _rooms.Add(new RoomView(id, type, new MachineRun(8, 2_400), listed, last, SwitchOverTicks: 60));
        _buffers[id] = buffer;
        if (feed is { } feedRate)
        {
            _lines[(Hold, buffer)] = feedRate;
        }

        if (home is { } homeRate)
        {
            _lines[(buffer, Hold)] = homeRate;
        }

        if (hangarLine is { } hangarRate)
        {
            _lines[(buffer, Hangar)] = hangarRate;
        }

        return this;
    }

    public FakeOrderWorld CannotMine()
    {
        CanMine = false;
        return this;
    }

    public FakeOrderWorld HangarPlaces(long left)
    {
        HangarPlacesLeft = left;
        return this;
    }

    public FakeOrderWorld Locked(SchematicId schematic)
    {
        _locked.Add(schematic);
        return this;
    }

    /// <summary>Tasks above a new order have booked <paramref name="quantity"/> of the stock.</summary>
    public FakeOrderWorld Booked(ItemId item, long quantity)
    {
        _booked[item] = _booked.GetValueOrDefault(item) + quantity;
        return this;
    }

    /// <summary>Somebody aboard makes more of the item.</summary>
    public FakeOrderWorld Making(ItemId item)
    {
        _made.Add(item);
        return this;
    }

    public long Unbooked(ItemId item) => Math.Max(0, _stock.GetValueOrDefault(item) - _booked.GetValueOrDefault(item));

    public Supply SupplyOf(ItemId item, long lacked, ExecutorId? room) =>
        _made.Contains(item) || IsMadePassively(item) ? Supply.Made : Supply.Nobody;

    public bool IsUnlocked(SchematicId schematic) => !_locked.Contains(schematic);

    public bool IsMadePassively(ItemId item) => item == DefaultVessel.Hydrogen;

    public long? FastestLine(StorageId from, StorageId to) =>
        _lines.TryGetValue((from, to), out var rate) ? rate : null;

    public StorageId BufferOf(ExecutorId room) => _buffers[room];

    public bool IsBot(ItemId item) => Shipped.Catalog.Item(item)?.Bot == true;

    public string? FaultOf(BotBuild build) => BotBuilds.Fault(Shipped.Catalog, build);

    public SchematicDefinition RecipeOf(TaskAction job) => JobRecipe.Of(Shipped.Catalog, job);

    public BotView? BotOf(BotId bot) => _bots.GetValueOrDefault(bot);

    /// <summary>A bot on the roster, in the hangar unless the view says otherwise.</summary>
    public FakeOrderWorld Bot(BotId id, BotView bot)
    {
        _bots[id] = bot;
        return this;
    }

    /// <summary>A built line from the hangar to a factory, by which a bot goes to its refit.</summary>
    public FakeOrderWorld HangarFeeds(ExecutorId factory, long rate = 500)
    {
        _lines[(Hangar, _buffers[factory])] = rate;
        return this;
    }

    public StorageId? HangarFor(ItemId item) => Shipped.Catalog.Item(item)?.Bot == true ? Hangar : null;

    public long StorageVolumeAfter(IReadOnlyList<ItemAmount> takenOut, IReadOnlyList<ItemAmount> putIn)
    {
        var after = new Dictionary<ItemId, long>(_stock);
        foreach (var taken in takenOut)
        {
            after[taken.Item] = after.GetValueOrDefault(taken.Item) - taken.Quantity;
        }

        foreach (var put in putIn)
        {
            after[put.Item] = after.GetValueOrDefault(put.Item) + put.Quantity;
        }

        var volume = 0L;
        foreach (var (item, amount) in after)
        {
            if (amount > 0 && Shipped.Catalog.Item(item) is { HoldCapacity: > 0 } known)
            {
                volume += amount * StorageArchetype.FullVolume / known.HoldCapacity;
            }
        }

        return volume * StorageArchetype.FullHold / StorageArchetype.FullVolume;
    }
}
