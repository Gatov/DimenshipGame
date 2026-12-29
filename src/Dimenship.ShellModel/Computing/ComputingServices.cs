using Dimenship.Core.Content;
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
/// Whether the vessel has the service. False is one it is drawn with before the story opens it: its button is
/// disabled and says so, since a live button that did nothing would teach the player that buttons here do nothing.
/// </param>
/// <param name="Hold">
/// Why an installed service cannot be pressed right now, or null. It is the vessel's standing and not the build's, so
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

    /// <summary>
    /// Whether it is a simulation that stands open, which its command then closes. Never a scan, which no press ends: one at work is
    /// <see cref="Works"/>.
    /// </summary>
    public bool Running { get; init; }

    /// <summary>
    /// Whether the service is drawn as something that is there: it can be pressed, or it is at work now. A view that went by
    /// <see cref="CanPress"/> alone would draw a scan under way, which no press stops, as faint as a service the vessel does not have.
    /// </summary>
    public bool IsLit => CanPress || Works;

    /// <summary>
    /// Whether it is a scan using its micro-cores now. Never a simulation: an open one is <see cref="Running"/> and can always be pressed, so
    /// nothing asks this of one.
    /// </summary>
    public bool Works { get; init; }

    /// <summary>
    /// How far what the service has under way is, or what it waits for, under its command on the panel: <c>5:42 LEFT</c>. Empty with nothing
    /// under way. A string, as the two below are: two reports hold equal services only while no service holds a list.
    /// </summary>
    public string Progress { get; init; } = string.Empty;

    /// <summary>What the service last found, <c>SHIP WRECK · COMBAT · 2 TO 4 DRONES</c>, or empty before it found anything.</summary>
    public string Find { get; init; } = string.Empty;

    /// <summary>What the <see cref="Find"/> is still worth, <c>EXPIRES IN 2:50:00</c>. Empty exactly when that is.</summary>
    public string FindState { get; init; } = string.Empty;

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
/// Why an installed service cannot be pressed now: <paramref name="State"/> for its chip and the card's line
/// (<c>NO FIELD YET</c>), <paramref name="Tip"/> for the disabled button's tooltip, which says why, and what would change it where the
/// player can.
/// </summary>
public sealed record ServiceHold(string State, string Tip);

/// <summary>
/// The one table of what Central Computing offers, read by its card and its panel alike, so the card can never list a
/// service the panel has no button for.
/// <para>
/// It is a table in the shell's model and not content, because a service is a screen and a command of this build: an
/// author who added a row would add a button nothing answers. A row is the service as a vessel with nothing to tell has it. Research is not
/// installed there, since a story opens it: <see cref="ResearchOf"/> says when.
/// </para>
/// </summary>
public static class ComputingServices
{
    /// <summary>The id the card is selected by. The vessel has one computer, so it names no instance.</summary>
    public const string NodeId = "computing";

    /// <summary>
    /// Research's word in the table, by which the panel knows whose box it is. Its button says it only until the story opens the scan.
    /// </summary>
    public const string Research = "RESEARCH";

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
            Research,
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

    /// <summary>
    /// Research as the vessel stands: a scan for a site
    /// (<c>docs/superpowers/specs/2026-12-29-computer-scans-for-sites-design.md</c>, Decisions 2 and 9). It is not installed until the story opens the
    /// scan, and on content with no site to find, where every press would be refused.
    /// <para>
    /// <b>Only a scan under way turns its button off.</b> Too few micro-cores free do not, unlike Simulation's: a scan may be started and waits by
    /// itself, and a button held for them would make the player watch for what the computer watches for. A location held does not either:
    /// starting a scan does not take the old location away, so both are shown.
    /// </para>
    /// </summary>
    public static ComputingService ResearchOf(WorldSnapshot snapshot, ComputerReading computer, ContentCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        ArgumentNullException.ThrowIfNull(computer);
        ArgumentNullException.ThrowIfNull(catalog);
        var service = All[1] with { Needs = NeedsOf(computer.ResearchNeeds) };
        if (catalog.SiteToFind is null
            || catalog.Computer(computer.Model) is not { } model
            || StoryLock.ClosedBy(model.Scan, snapshot.StoryLocks, snapshot.StoryFlags) is not null)
        {
            return service;
        }

        var found = snapshot.Location is { } location && catalog.Stratum(location.Site) is { } site
            ? (Site: ScanWords.Site(site), Worth: ScanWords.Worth(location, snapshot.Tick))
            : (Site: string.Empty, Worth: string.Empty);
        return service with
        {
            Installed = true,
            Does = ScanWords.Does,
            Command = ScanWords.Scan,
            Hold = computer.Scan is { } scan ? ScanWords.UnderWay(scan) : null,
            Works = computer.Scan is { Runs: true },
            Progress = computer.Scan is { } underWay ? ScanWords.Progress(underWay, computer) : string.Empty,
            Find = found.Site,
            FindState = found.Worth,
        };
    }

    private static string NeedsOf(long milliCores) => $"NEEDS {CoreText.Figure(milliCores)} MICRO-CORES";
}
