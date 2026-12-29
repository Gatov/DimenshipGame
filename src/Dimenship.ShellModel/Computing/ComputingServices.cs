using Dimenship.Core.Presentation;
using Dimenship.Core.Simulation;
using Dimenship.ShellModel.Missions;

namespace Dimenship.ShellModel.Computing;

/// <summary>
/// One thing Central Computing does for the player, as its card and its panel word it
/// (<c>docs/superpowers/specs/2026-12-26-central-computing-card-design.md</c>, Decision 6).
/// </summary>
/// <param name="Label">The service's name, upper-cased where it is drawn.</param>
/// <param name="Does">One sentence on what a press does, or on why there is nothing to press yet.</param>
/// <param name="Command">The words on its button.</param>
/// <param name="Installed">
/// Whether the service exists in this build. False is a service the vessel is drawn with before it exists: its button is
/// disabled and says so, since a live button that did nothing would teach the player that buttons here do nothing.
/// </param>
/// <param name="Hold">
/// Why an installed service has nothing to do right now, or null. It is the vessel's standing and not the build's, so
/// it is not in the table: <see cref="ComputingReport.For"/> gives it from the snapshot, as it does the two below.
/// </param>
public sealed record ComputingService(string Label, StageIcon Icon, string Does, string Command, bool Installed, ServiceHold? Hold = null)
{
    public const string Ready = "READY";

    public const string NotInstalled = "NOT INSTALLED";

    /// <summary>Why a button that is not installed cannot be pressed, for its tooltip.</summary>
    public const string NotInstalledTip = "Not installed yet.";

    /// <summary>
    /// What it needs of the computer, <c>NEEDS 8 MICRO-CORES</c>, under its sentence on the panel. Empty in the table, since it is the
    /// vessel's own computer that says.
    /// </summary>
    public string Needs { get; init; } = string.Empty;

    /// <summary>Whether it is keeping the computer busy now. Its command then ends it.</summary>
    public bool Running { get; init; }

    /// <summary>Whether a press does anything, which is when the button is enabled: no control is pressed to no effect.</summary>
    public bool CanPress => Installed && Hold is null;

    /// <summary>The chip beside the service's name.</summary>
    public string State => !Installed ? NotInstalled : Running ? SimulationWords.Running : Hold?.State ?? Ready;

    /// <summary>Why the button cannot be pressed, for its tooltip, or null when it can.</summary>
    public string? Tip => !Installed ? NotInstalledTip : Hold?.Tip;

    /// <summary>The service's row on the card: <c>SIMULATION · NOT INSTALLED</c>.</summary>
    public string CardLine => $"{Label.ToUpperInvariant()} · {State}";
}

/// <summary>
/// Why an installed service cannot be used yet: <paramref name="State"/> for its chip and the card's line
/// (<c>NO FIELD YET</c>), <paramref name="Tip"/> for the disabled button's tooltip, which says what would change it.
/// </summary>
public sealed record ServiceHold(string State, string Tip);

/// <summary>
/// The one table of what Central Computing offers, read by its card and its panel alike, so the card can never list a
/// service the panel has no button for.
/// <para>
/// It is a table in the shell's model and not content, because a service is a screen and a command of this build: an
/// author who added a row would add a button nothing answers. The change that builds a service marks it installed
/// here and wires its button in the same commit; a test holds that Research is not installed without that edit.
/// </para>
/// </summary>
public static class ComputingServices
{
    /// <summary>The id the card is selected by. The vessel has one computer, so it names no instance.</summary>
    public const string NodeId = "computing";

    public static readonly StageIcon Icon = new("facility", "computing");

    /// <summary>In the order the card and the panel list them.</summary>
    public static IReadOnlyList<ComputingService> All { get; } = new ComputingService[]
    {
        new(
            "Simulation",
            new StageIcon("status", "active"),
            "Fly virtual copies of your bots over a field a past trip found. Nothing aboard changes.",
            SimulationWords.Simulate,
            Installed: true),
        new(
            "Research",
            new StageIcon("control", "search"),
            "Nothing to research yet.",
            "RESEARCH",
            Installed: false),
    };

    /// <summary>Simulation's hold until a trip has come home from a rock field (trip simulation spec, Decision 11).</summary>
    public static readonly ServiceHold NoFieldYet = new(SimulationWords.NoFieldYet, SimulationWords.NoFieldYetTip);

    /// <summary>
    /// Simulation as the vessel stands (micro-cores spec, Decision 6). An open one can always be closed. Else it is held for the first
    /// thing it lacks, a field before the micro-cores: a player who freed some and had nothing to fly would have held an order for nothing.
    /// </summary>
    public static ComputingService SimulationOf(WorldSnapshot snapshot, ComputerReading computer, bool hasField)
    {
        var service = All[0] with { Needs = NeedsOf(computer.SimulationNeeds) };
        return computer.SimulationOpen
            ? service with { Running = true, Command = SimulationWords.Close }
            : service with { Hold = hasField ? SimulationGate.Hold(snapshot) : NoFieldYet };
    }

    /// <summary>Research, which does not exist yet and says what it will need (micro-cores spec, Decision 7).</summary>
    public static ComputingService ResearchOf(ComputerReading computer) => All[1] with { Needs = NeedsOf(computer.ResearchNeeds) };

    private static string NeedsOf(long milliCores) => $"NEEDS {CoreText.Figure(milliCores)} MICRO-CORES";
}
