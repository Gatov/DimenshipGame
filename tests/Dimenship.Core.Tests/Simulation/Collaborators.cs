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
    ContentCatalog Catalog, WorldState State, Resolver Resolve, ItemAcceptance Acceptance, StorageMath Storage,
    RoomBudget Budget)
{
    public static Collaborators Over(WorldBuilder world)
    {
        var catalog = world.Catalog();
        return Over(catalog, ScenarioSeeder.Seed(catalog, world.Scenario()));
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
        return new Collaborators(catalog, state, resolve, acceptance, storage, new RoomBudget(catalog, state, resolve, storage));
    }

    public SnapshotBuilder Snapshots() => new(Catalog, State, Resolve, Storage);

    public EngineWorldView View() => new(Catalog, State, Resolve, Storage, Budget, Acceptance);
}
