using Dimenship.Core.Content;
using Dimenship.Core.Simulation;

namespace Dimenship.ShellModel.Computing;

/// <summary>
/// Everything the Central Computing card and its panel say, worded once
/// (<c>docs/superpowers/specs/2026-12-26-central-computing-card-design.md</c>, Decisions 4 and 5): the two figures
/// the scenario authors, what the machine is for, and its services. The card and the panel both draw this, so the
/// card's <c>64 PFLOPS</c> and the panel's <c>64</c> over <c>PFLOPS</c> cannot come apart.
/// <para>
/// It is read off the scenario and never off a snapshot: nothing about the computer changes during play yet, and no
/// tick knows it is there. The day its power figure is a real sink, that reading comes from
/// <c>WorldSnapshot.Sinks</c> instead.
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

    /// <summary>The card's headline value: <c>64 PFLOPS</c>.</summary>
    public string CardCompute => $"{Compute} {ComputeUnit}";

    /// <summary>The card's one reading row: <c>POWER 0.5 MW</c>.</summary>
    public string CardPower => $"{PowerCaption} {Power} {PowerUnit}";

    /// <summary>The report of a scenario's computer, or null for a vessel that has none.</summary>
    public static ComputingReport? For(Scenario scenario) =>
        scenario.Computing is { } computer
            ? new ComputingReport(
                Units.FormatCompact(computer.Compute),
                "PFLOPS",
                Units.FormatCompact(computer.PowerDraw),
                "MW",
                PurposeText,
                ComputingServices.All)
            : null;
}
