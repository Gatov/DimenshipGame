using Dimenship.Core.Content;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;

namespace Dimenship.Core.Tests.Simulation;

/// <summary>
/// The engine's stateless collaborators, built over a world the way the engine builds them and
/// with no engine anywhere. That is the point of testing them directly: each answers from the
/// catalog and the state alone, and a test that needed an engine to get one would not show it.
/// </summary>
internal sealed record Collaborators(
    ContentCatalog Catalog, WorldState State, Resolver Resolve, ItemAcceptance Acceptance, StorageMath Storage)
{
    public static Collaborators Over(WorldBuilder world)
    {
        return Over(world.Catalog(), world.State());
    }

    /// <summary>
    /// The collaborators over a world someone else holds, so a test can ask a running engine's own
    /// state a question the engine does not expose, such as a storage's exact occupancy.
    /// </summary>
    public static Collaborators Over(ContentCatalog catalog, WorldState state)
    {
        var resolve = new Resolver(catalog, state);
        var acceptance = ItemAcceptance.For(
            catalog, state.Vessel.Facilities.Select(f => (f.LocalStorage, resolve.Archetype(f).Type, f.Hangar)));
        var storage = new StorageMath(catalog, state, resolve, acceptance);
        return new Collaborators(catalog, state, resolve, acceptance, storage);
    }

    public SnapshotBuilder Snapshots() => new(Catalog, State, Resolve, Storage, Needs, Bookings(), new CoreUse(Catalog, State, Resolve));

    /// <summary>What every order together still needs made.</summary>
    public Needs Needs { get; } = new(Catalog, State, Storage, new Bookings(Catalog, State, Storage));

    /// <summary>Who gets which stock, in the order tasks get it.</summary>
    public Bookings Bookings() => new(Catalog, State, Storage);

    /// <summary>What planning reads of the world, as the engine builds it for the main storage.</summary>
    public EngineOrderWorld Orders() =>
        new(Catalog, State, Resolve, Storage, Acceptance, Bookings(), (item, lacked, room) => Help().WouldBeMade(item, lacked, room));

    /// <summary>Why a room is not working, as the engine reads it.</summary>
    public RoomWaits Waits() => new(State, Resolve, Storage, Orders(), Help());

    /// <summary>Whether anything will bring what a room lacks, and who, as the engine reads it.</summary>
    public RoomHelp Help()
    {
        var orders = Orders();
        return new RoomHelp(Catalog, State, Resolve, Storage, orders, new RoomCall(Catalog, State, Resolve, Storage, orders, Needs, Bookings()));
    }
}
