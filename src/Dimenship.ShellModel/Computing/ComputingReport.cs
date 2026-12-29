using Dimenship.Core.Content;
using Dimenship.Core.Presentation;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.ShellModel.Missions;

namespace Dimenship.ShellModel.Computing;

/// <summary>
/// Everything the Central Computing card and its panel say, worded once
/// (<c>docs/superpowers/specs/2026-12-28-central-computing-micro-cores-design.md</c>, Decision 9, over
/// <c>docs/superpowers/specs/2026-12-26-central-computing-card-design.md</c>, Decisions 4 and 5): how busy it is and on what, the power that
/// draws, what the machine is for, and its services. The card and the panel both draw this, so the two cannot come apart.
/// <para>
/// Every figure is the snapshot's, which the kernel makes again after a command too, so a simulation opened while the game is
/// paused shows at once. Only the chart needs time to pass, and it is <see cref="BusyChart"/>'s.
/// </para>
/// </summary>
/// <param name="InUse">What is in use, always with a decimal: <c>12.4</c>.</param>
/// <param name="Capacity">What there is, without one where it is whole: <c>23</c>.</param>
/// <param name="Percent">The one of the other, rounded down, and never under 101 while more is in use than there is: <c>53%</c>.</param>
/// <param name="IsOver">Whether more is in use than there is. One room may always work, so it can be.</param>
/// <param name="Power">What the computer draws at this use, in <see cref="PowerUnit"/>, to the nearest tenth: <c>0.5</c>.</param>
/// <param name="Facilities">What the facilities use, their programs not counted.</param>
/// <param name="Programs">What their programs use.</param>
/// <param name="Simulation">What the open simulation uses, <c>0.0</c> while none is.</param>
/// <param name="Research">What the scan uses, <c>0.0</c> while it stands still or none is under way.</param>
/// <param name="ScanWorks">Whether it uses any. One that stands still for want of micro-cores does not.</param>
/// <param name="Simulating">The Simulation service as the vessel stands.</param>
/// <param name="Researching">The Research service.</param>
public sealed record ComputingReport(
    string InUse,
    string Capacity,
    string Percent,
    bool IsOver,
    string Power,
    string Facilities,
    string Programs,
    string Simulation,
    bool SimulationOpen,
    string Research,
    bool ScanWorks,
    ComputingService Simulating,
    ComputingService Researching)
{
    public const string Title = "Central Computing";

    public const string Subtitle = "VESSEL COMPUTER";

    /// <summary>The headline's caption on the card and the first tile's on the panel.</summary>
    public const string UseCaption = "IN USE";

    public const string PowerCaption = "POWER";

    public const string PowerUnit = "MW";

    /// <summary>The rows under the panel's chart, which say where the micro-cores go.</summary>
    public const string FacilitiesCaption = "FACILITIES";

    /// <inheritdoc cref="FacilitiesCaption"/>
    public const string ProgramsCaption = "PROGRAMS";

    /// <inheritdoc cref="FacilitiesCaption"/>
    public const string SimulationCaption = "SIMULATION";

    /// <inheritdoc cref="FacilitiesCaption"/>
    public const string ResearchCaption = "RESEARCH";

    /// <summary>The heading over the services on the panel.</summary>
    public const string ServicesHeading = "SERVICES";

    /// <summary>What the machine is for, on the panel.</summary>
    public const string Purpose =
        "Does the vessel's heavy calculation: simulations of a trip, and research when there is some.";

    /// <summary>
    /// The trip whose field SIMULATE opens on, the latest that offers one (trip simulation spec, Decision 11), or null
    /// while none does and the service is held. The button names it, so pressing SIMULATE after another trip has come
    /// home opens on that trip's field as flown, and never on an older setup the player left.
    /// </summary>
    public MissionId? Field { get; init; }

    /// <summary>
    /// Whether the scan has a row among where the micro-cores go: once it is open. Before that the panel is the one the publisher's demo shows.
    /// </summary>
    public bool ResearchShown => Researching.Installed;

    /// <summary>
    /// In the order the card and the panel list them, <see cref="ComputingServices.All"/>'s. Made on each read and not a member, because
    /// a list is equal to no other list of the same words: held as one, every report would be a new one.
    /// </summary>
    public IReadOnlyList<ComputingService> Services => new[] { Simulating, Researching };

    /// <summary>The card's headline value: <c>12.4 / 23</c>.</summary>
    public string CardUse => $"{InUse} / {Capacity}";

    /// <summary>What stands under the panel's figure, where the card has its chart's percentage: <c>MICRO-CORES · 53%</c>.</summary>
    public string PanelUse => $"MICRO-CORES · {Percent}";

    /// <summary>The card's one reading row: <c>POWER 0.5 MW</c>.</summary>
    public string CardPower => $"{PowerCaption} {Power} {PowerUnit}";

    /// <summary>
    /// The report of a scenario's computer as the vessel stands in <paramref name="snapshot"/>, or null for a vessel
    /// that has none.
    /// </summary>
    public static ComputingReport? For(Scenario scenario, WorldSnapshot snapshot, ContentCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(scenario);
        ArgumentNullException.ThrowIfNull(snapshot);
        ArgumentNullException.ThrowIfNull(catalog);
        if (scenario.Computing is null || snapshot.Computer is not { } computer)
        {
            return null;
        }

        var field = PastFields.Latest(snapshot, catalog);
        return new ComputingReport(
            CoreText.Reading(computer.InUse),
            CoreText.Figure(computer.Capacity),
            PercentOf(computer),
            IsOverfull(computer),
            CoreText.Reading(computer.PowerDraw + HalfATenth),
            CoreText.Reading(computer.Facilities),
            CoreText.Reading(computer.Programs),
            CoreText.Reading(computer.Simulation),
            computer.SimulationOpen,
            CoreText.Reading(computer.Research),
            computer.Research > 0,
            ComputingServices.SimulationOf(snapshot, computer, hasField: field is not null),
            ComputingServices.ResearchOf(snapshot, computer, catalog))
        {
            Field = field,
        };
    }

    private static bool IsOverfull(ComputerReading computer) => computer.InUse > computer.Capacity;

    /// <summary>A step over the capacity is less than a hundredth of it, and <c>100%</c> would then say full where only the colour says over.</summary>
    private static string PercentOf(ComputerReading computer)
    {
        var permille = computer.InUse * 1_000 / computer.Capacity;
        return Units.FormatPermille(IsOverfull(computer) ? Math.Max(permille, 1_010) : permille);
    }

    /// <summary>
    /// Added to a draw before <see cref="CoreText.Reading"/> cuts it, which rounds it to the nearest tenth of a megawatt. That formatter rounds down for
    /// what is free to wait on, and a draw is not.
    /// </summary>
    private const long HalfATenth = 50;
}
