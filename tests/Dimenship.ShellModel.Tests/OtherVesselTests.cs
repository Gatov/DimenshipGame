using Dimenship.Core.Content;
using Dimenship.Core.Presentation;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using NUnit.Framework;

namespace Dimenship.ShellModel.Tests;

/// <summary>
/// A scenario whose facilities are not the default vessel's, read the way the base graph's card and the
/// inspector read it. Every shipped scenario a player can open is based on the default vessel, so a view that
/// asks that one instead of the one being played is right by accident; the views did exactly that until
/// issue #102, and this vessel is where they would have quoted a reactor's build for a factory's slot.
/// </summary>
[TestFixture]
public sealed class OtherVesselTests
{
    private static readonly ExecutorId ReactorB = new("reactor_b");
    private static readonly ExecutorId FactoryA = new("factory_a");
    private static readonly ExecutorId FactoryD = new("factory_d");
    private static readonly StorageId FactoryDBuffer = new("factory_d_buffer");
    private static readonly NodePlacement FactoryDCell = new(3, 0, "4D");

    /// <summary>
    /// The shipped vessel with a factory's slot where Reactor Beta's was, under the same id and in another cell,
    /// and a fourth factory's slot the default vessel has no facility for.
    /// </summary>
    private static Scenario Other()
    {
        var shipped = Vessel.ReadyHull;
        var factory = shipped.Facilities.Single(f => f.Id == FactoryA);
        var buffer = shipped.Storages.Single(s => s.Id == factory.LocalStorage);

        var facilities = shipped.Facilities
            .Select(f => f.Id == ReactorB
                ? f with
                {
                    Archetype = factory.Archetype,
                    InitialSchematic = factory.InitialSchematic,
                    Placement = f.Placement with { Column = 4 },
                }
                : f)
            .Append(factory with
            {
                Id = FactoryD, LocalStorage = FactoryDBuffer, BuiltAtStart = false, Placement = FactoryDCell,
            })
            .ToList();

        return shipped with
        {
            Facilities = facilities,
            Storages = shipped.Storages.Append(buffer with { Id = FactoryDBuffer }).ToList(),
        };
    }

    [Test]
    public void EveryFacilityTheSnapshotShows_CarriesItsOwnScenariosArchetype()
    {
        var other = Other();

        Assert.That(
            new Vessel(other).Engine.Snapshot.Executors.Select(e => (e.Id, e.Archetype)),
            Is.EqualTo(other.Facilities.Select(f => (f.Id, f.Archetype))));
    }

    [Test]
    public void ASlotsBuild_IsForWhatThisScenarioPutsThere_NotWhatTheDefaultVesselDoes()
    {
        var snapshot = new Vessel(Other()).Engine.Snapshot;
        var changed = snapshot.Executors.Single(e => e.Id == ReactorB);
        var added = snapshot.Executors.Single(e => e.Id == FactoryD);
        var factoryUnit = new ItemId("factory_construction_unit");

        Assert.Multiple(() =>
        {
            Assert.That(ConstructionOrder.For(Vessel.Catalog, changed)?.Goal.Item, Is.EqualTo(factoryUnit));
            Assert.That(ConstructionOrder.For(Vessel.Catalog, added)?.Goal.Item, Is.EqualTo(factoryUnit));
            Assert.That(ConstructionOrder.For(Vessel.Catalog, added)?.Destination, Is.EqualTo(FactoryDBuffer));
            Assert.That(
                Vessel.Catalog.Facility(changed.Archetype)?.Type, Is.EqualTo(FacilityType.Factory),
                "PURPOSE is read off this archetype");
        });

        // The default vessel's own slot still builds a reactor, so the two readings above are the scenario's doing.
        var shipped = new Vessel().Engine.Snapshot.Executors.Single(e => e.Id == ReactorB);
        Assert.That(
            ConstructionOrder.For(Vessel.Catalog, shipped)?.Goal.Item,
            Is.EqualTo(new ItemId("matter_reactor_construction_unit")));
    }

    [Test]
    public void AFacilityWithNoConstructionUnit_HasNoBuild()
    {
        var extractor = new Vessel(Other()).Engine.Snapshot.Executors.Single(e => e.Type == FacilityType.Extractor);

        Assert.That(ConstructionOrder.For(Vessel.Catalog, extractor), Is.Null);
    }

    [Test]
    public void TheGraph_DrawsThisScenariosCells()
    {
        var layout = BaseGraphLayout.For(Other());

        Assert.Multiple(() =>
        {
            Assert.That(layout.Producers[ReactorB].Column, Is.EqualTo(4));
            Assert.That(layout.Producers[FactoryD], Is.EqualTo(FactoryDCell));
        });
    }
}
