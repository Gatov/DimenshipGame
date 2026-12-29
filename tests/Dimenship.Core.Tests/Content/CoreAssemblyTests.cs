using System.Reflection;
using Dimenship.Core.Simulation;
using Dimenship.Core.Trips;
using NUnit.Framework;

namespace Dimenship.Core.Tests.Content;

/// <summary>
/// What <c>Dimenship.Core</c> is allowed to contain, asserted rather than remembered. Both rules
/// here fail quietly if left to discipline: a float creeps in through one convenient average, and
/// a Godot reference through one convenient type, and neither is noticed until the day it has to
/// come out again.
/// </summary>
public class CoreAssemblyTests
{
    private static Assembly Core => typeof(SimulationEngine).Assembly;

    [Test]
    public void TheKernel_ReferencesNeitherGodotNorTheShell()
    {
        var forbidden = Core.GetReferencedAssemblies()
            .Select(a => a.Name ?? string.Empty)
            .Where(name =>
                name.StartsWith("Godot", StringComparison.OrdinalIgnoreCase)
                || name.StartsWith("Dimenship.Shell", StringComparison.OrdinalIgnoreCase))
            .ToList();

        Assert.That(forbidden, Is.Empty);
    }

    [Test]
    public void TheKernel_ContainsNoFloatDoubleOrDecimal()
    {
        // Ratios are permille integers, and every quantity is in milli-units. A float in the
        // kernel is a determinism bug waiting for a platform difference: two machines replaying
        // the same tick have to reach the same number, and floating point does not promise that.
        // Decimal is held out too (integers only, decimal included): it is deterministic, but a
        // fractional quantity in the kernel is a second number system beside milli-units, rounded
        // where the integers are exact, and the guard let one through until the final fix wave.
        var offenders = new List<string>();

        foreach (var type in Core.GetTypes())
        {
            foreach (var field in type.GetFields(
                BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static))
            {
                if (IsFloating(field.FieldType))
                {
                    offenders.Add($"{type.FullName}.{field.Name}");
                }
            }

            foreach (var property in type.GetProperties(
                BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static))
            {
                if (IsFloating(property.PropertyType))
                {
                    offenders.Add($"{type.FullName}.{property.Name}");
                }
            }

            foreach (var method in type.GetMethods(
                BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static
                | BindingFlags.DeclaredOnly))
            {
                if (IsFloating(method.ReturnType))
                {
                    offenders.Add($"{type.FullName}.{method.Name} returns {method.ReturnType.Name}");
                }

                foreach (var parameter in method.GetParameters())
                {
                    if (IsFloating(parameter.ParameterType))
                    {
                        offenders.Add($"{type.FullName}.{method.Name}({parameter.Name})");
                    }
                }
            }
        }

        Assert.That(offenders, Is.Empty);
    }

    [Test]
    public void NothingLeft_KnowsPlansClaimsOrPriorities()
    {
        // The room programs replaced plans, claims, priority levels and room budgets (room programs
        // spec, "What goes away"). A type of one of these names left in the kernel is the old rules
        // kept alive under the new ones, which is the mixed world Task 12 exists to end.
        var gone = new[] { "ProductionPlan", "CommittedPlan", "ClaimLedger", "RoomBudget", "Admission", "PlanDraft", "Priority" };

        var left = Core.GetTypes().Select(t => t.Name).Where(gone.Contains).ToList();

        Assert.That(left, Is.Empty);
    }

    [Test]
    public void TheRulebook_NamesNothingOfATrip()
    {
        // A trip is flown by the rules, so it reads the rulebook. A rulebook that read a trip as well could not be opened, changed or
        // tested without the whole flight, which is how the two once stood in one folder and one circle.
        Assert.That(NamesInCode.From(Core, "Dimenship.Core.Content", "Dimenship.Core.Trips"), Is.Empty);
    }

    [Test]
    public void ContentAndPrograms_NameNothingInPresentation()
    {
        // Presentation words what the kernel says, so it reads both. A type that both sides need, such as a quantity in its item's
        // unit, belongs down here, and a sentence about a result belongs up there.
        Assert.That(
            new[] { "Dimenship.Core.Content", "Dimenship.Core.Programs" }.SelectMany(s => NamesInCode.From(Core, s, "Dimenship.Core.Presentation")),
            Is.Empty);
    }

    [Test]
    public void ASearchForNames_FindsThoseInABodyToo()
    {
        // The rules above pass when nothing is found, so a search gone blind would pass them for ever.
        Assert.That(NamesInCode.From(Core, "Dimenship.Core.Trips", "Dimenship.Core.Content"), Is.Not.Empty);
        var body = typeof(CoreAssemblyTests).GetMethod(nameof(CallsTheFlight), BindingFlags.NonPublic | BindingFlags.Static)!;
        Assert.That(NamesInCode.InBody(body), Has.Member(typeof(Flight)));
    }

    /// <summary>Names a trip's type in its body and in nothing it declares.</summary>
    private static long CallsTheFlight() => Flight.Ticks(1_000, 1_000, 0);

    private static bool IsFloating(Type type)
    {
        var bare = Nullable.GetUnderlyingType(type) ?? type;
        if (bare.IsArray)
        {
            bare = bare.GetElementType()!;
        }

        return bare == typeof(float) || bare == typeof(double) || bare == typeof(decimal);
    }
}
