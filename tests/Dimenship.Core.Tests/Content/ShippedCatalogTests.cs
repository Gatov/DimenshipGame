using Dimenship.Core.Content;
using Dimenship.Core.Simulation;
using NUnit.Framework;

namespace Dimenship.Core.Tests.Content;

/// <summary>
/// Invariants over the shipped catalog itself, as opposed to the loader's rejection rules — those
/// live in <see cref="ContentLoaderTests"/> against the minimal <see cref="ContentTree"/>. A rule
/// the loader enforces (every archetype has a <c>purpose</c>) is already proven; this is the
/// separate question of whether the vessel the game actually ships answers it with real sentences.
/// </summary>
public class ShippedCatalogTests
{
    [Test]
    public void EveryShippedFacilityArchetype_HasANonEmptyPurpose()
    {
        foreach (var facility in Shipped.Catalog.Facilities)
        {
            Assert.That(
                string.IsNullOrWhiteSpace(facility.Purpose), Is.False,
                $"'{facility.Id}' would show a blank PURPOSE row in the inspector and a blank " +
                "capability-gained line in the construction preview");
        }
    }

    /// <summary>MAKE offers no construction unit and a slot refuses a second one, both by this question.</summary>
    [Test]
    public void AConstructionUnit_IsWhatSomeFacilityIsCommissionedBy_AndNoOtherGood()
    {
        Assert.That(
            Shipped.Catalog.Items.Where(item => Shipped.Catalog.IsConstructionUnit(item.Id)).Select(item => item.Id),
            Is.EquivalentTo(Shipped.Catalog.Facilities.Select(f => f.ConstructionUnit).OfType<ItemId>().Distinct()));
        Assert.That(Shipped.Catalog.IsConstructionUnit(DefaultVessel.FactoryConstructionUnit), Is.True);
        Assert.That(Shipped.Catalog.IsConstructionUnit(DefaultVessel.BasicMetals), Is.False);
    }

    [Test]
    public void AnItemTheCatalogHasLost_IsNamedByItsId()
    {
        Assert.That(Shipped.Catalog.LabelOf(DefaultVessel.BasicMetals), Is.EqualTo("Basic Metals"));
        Assert.That(Shipped.Catalog.LabelOf(new ItemId("unobtanium")), Is.EqualTo("unobtanium"));
    }
}
