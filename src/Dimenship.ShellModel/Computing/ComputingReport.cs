using Dimenship.Core.Content;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.ShellModel.Missions;

namespace Dimenship.ShellModel.Computing;

/// <summary>
/// Everything the Central Computing card and its panel say, worded once
/// (<c>docs/superpowers/specs/2026-12-26-central-computing-card-design.md</c>, Decisions 4 and 5): the two figures
/// the scenario authors, what the machine is for, and its services. The card and the panel both draw this, so the
/// card's <c>64 PFLOPS</c> and the panel's <c>64</c> over <c>PFLOPS</c> cannot come apart.
/// <para>
/// The figures are read off the scenario: no tick knows the computer is there, and the day its power figure is a real
/// sink, that reading comes from <c>WorldSnapshot.Sinks</c> instead. What a service can do now is read off the
/// snapshot (trip simulation spec, Decision 11): Simulation is held until a trip has come home from a rock field.
/// </para>
/// </summary>
/// <param name="Compute">The compute figure without its unit, trailing zeros dropped: <c>64</c>.</param>
/// <param name="Power">The power figure without its unit: <c>0.5</c>, never <c>0</c> for a figure under one whole unit.</param>
public sealed record ComputingReport(
    string Compute,
    string ComputeUnit,
    string Power,
    string PowerUnit,
    string Purpose,
    IReadOnlyList<ComputingService> Services)
{
    public const string Title = "Central Computing";

    public const string Subtitle = "VESSEL COMPUTER";

    /// <summary>The headline's caption on the card and the first tile's on the panel.</summary>
    public const string ComputeCaption = "COMPUTE";

    public const string PowerCaption = "POWER";

    /// <summary>The heading over the services on the panel.</summary>
    public const string ServicesHeading = "SERVICES";

    private const string PurposeText =
        "Does the vessel's heavy calculation: simulations of a trip, and research when there is some.";

    /// <summary>
    /// The trip whose field SIMULATE opens on, the latest that offers one (trip simulation spec, Decision 11), or null
    /// while none does and the service is held. The button names it, so pressing SIMULATE after another trip has come
    /// home opens on that trip's field as flown, and never on an older setup the player left.
    /// </summary>
    public MissionId? Field { get; init; }

    /// <summary>The card's headline value: <c>64 PFLOPS</c>.</summary>
    public string CardCompute => $"{Compute} {ComputeUnit}";

    /// <summary>The card's one reading row: <c>POWER 0.5 MW</c>.</summary>
    public string CardPower => $"{PowerCaption} {Power} {PowerUnit}";

    /// <summary>
    /// The report of a scenario's computer as the vessel stands in <paramref name="snapshot"/>, or null for a vessel
    /// that has none. The services are one of the two lists <see cref="ComputingServices"/> holds and never a new one.
    /// </summary>
    public static ComputingReport? For(Scenario scenario, WorldSnapshot snapshot, ContentCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(scenario);
        ArgumentNullException.ThrowIfNull(snapshot);
        ArgumentNullException.ThrowIfNull(catalog);
        if (scenario.Computing is not { } computer)
        {
            return null;
        }

        var field = PastFields.Latest(snapshot, catalog);
        return new ComputingReport(
            Units.FormatCompact(computer.Compute),
            "PFLOPS",
            Units.FormatCompact(computer.PowerDraw),
            "MW",
            PurposeText,
            field is null ? ComputingServices.BeforeAnyField : ComputingServices.All)
        {
            Field = field,
        };
    }
}
