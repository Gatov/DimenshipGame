using Dimenship.Core.Content;
using Dimenship.Core.Orders;
using Dimenship.Core.Presentation;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.Shell;
using Dimenship.ShellModel.Computing;

namespace Dimenship.ShellModel.Inspector;

/// <summary>
/// Which rows the inspector shows for a selection, and in which words. It resolves the selection against the snapshot it
/// is handed every time and keeps nothing between two calls, so it can never show a facility as it was.
/// <para>
/// It decides what is shown and never where a number comes from: every reading is a kernel projection's
/// (<see cref="ExecutorCondition"/>, <see cref="SpacePreparation"/>, <see cref="BuildQuote"/>, <see cref="StockLocations"/>),
/// so the inspector and a card cannot disagree about one. The card does not read this model: it shows a few of the same
/// projections in icons, and a card made of the inspector's rows would have to undo their words.
/// </para>
/// <para>
/// What a player can set (a program, a job's amount, a launch) is not a row and not here. Those are controls with their
/// own models, and <see cref="InspectorView.Subject"/> says which of them stand between the rows.
/// </para>
/// </summary>
/// <param name="plan">
/// Plans the order BUILD would place, as the shell plans it (<c>ShellContext.PlanOrder</c>), so the quote is of that order.
/// </param>
public sealed partial class InspectorModel(ContentCatalog catalog, Scenario scenario, Func<OrderRequest, OrderPlan> plan)
{
    private static readonly StageIcon StorageIcon = new("facility", "storage");
    private static readonly StageIcon EnergyIcon = new("status", "energy");
    private static readonly StageIcon TimeIcon = new("status", "time");
    private static readonly StageIcon BlockedIcon = new("status", "blocked");
    private static readonly StageIcon QueueIcon = new("status", "queue");
    private static readonly StageIcon ArrowIcon = new("control", "chevron_right");

    private readonly CatalogWords _words = new(catalog);

    /// <param name="verbose">Whether ids the player has no use for are shown too (<c>ShellContext.Verbose</c>).</param>
    public InspectorView For(WorldSnapshot snapshot, GraphSelection? selection, bool verbose = false)
    {
        if (selection is not { } selected)
        {
            return new InspectorView(InspectorSubject.Orders, "ORDERS", "TOP GETS MATERIAL FIRST", null,
                Array.Empty<InspectorRow>(), Array.Empty<InspectorRow>());
        }

        var view = selected.Kind switch
        {
            GraphNodeKind.Executor when snapshot.Executor(new ExecutorId(selected.Id)) is { } executor =>
                Facility(snapshot, executor, verbose),
            GraphNodeKind.Transport when snapshot.Transport(new ExecutorId(selected.Id)) is { } line => Line(snapshot, line),
            GraphNodeKind.Storage when snapshot.Storage(new StorageId(selected.Id)) is { } storage => Storage(snapshot, storage),
            GraphNodeKind.Power => Power(snapshot.Energy),

            // A vessel with no computer has nothing to show for a selection that names one, and says so below.
            GraphNodeKind.Computing when ComputingReport.For(scenario, snapshot, catalog) is { } report => Computer(report),
            _ => null,
        };
        return view ?? Gone(selected.Id);
    }

    /// <summary>
    /// The selected thing is not in this snapshot. Said plainly rather than falling back to the
    /// order list, which would read as "nothing is selected" and be a different, wrong answer.
    /// </summary>
    private static InspectorView Gone(string id)
    {
        var rows = new Rows();
        rows.Add("STATUS", "NO LONGER PRESENT", RowColour.Fault, icon: BlockedIcon);
        return rows.View(InspectorSubject.Readings, id, string.Empty, BlockedIcon);
    }

    private static InspectorView Power(EnergyState energy)
    {
        // Deliberately a subset of the Energy Budget panel, which keeps the per-consumer
        // breakdown. Two panels showing the same list would be one panel too many.
        var rows = new Rows();
        rows.Add("CAPACITY", $"{Units.Format(energy.Capacity)} MW", icon: new("status", "capacity"));

        // Readings, not warnings (UX-04): amber means waiting, and drawing power is what a working vessel
        // does. DRAW is in the accent because its row's bar takes the row's colour, and a storage's fill
        // already reads in the accent; only a reserve run dry takes a state colour, as on the power card.
        rows.Add("DRAW", $"{Units.Format(energy.Draw)} MW", RowColour.Accent, ShellMath.Fill(energy.Draw, energy.Capacity), EnergyIcon);
        rows.Add("RESERVE", $"{Units.Format(energy.Reserve)} MW",
            energy.Reserve == 0 ? RowColour.Fault : RowColour.Primary, icon: new("status", "durability"));
        rows.Add("CAP HITS", energy.CapHits.ToString(),
            energy.CapHits > 0 ? RowColour.Fault : RowColour.Faint, icon: new("status", "alert"));
        rows.Add("STARVED", energy.StarvedTicks.ToString(),
            energy.StarvedTicks > 0 ? RowColour.Fault : RowColour.Faint, icon: new("status", "alert"));
        return rows.View(InspectorSubject.Readings, "Power", "ENERGY POOL", new("facility", "power"));
    }

    /// <summary>
    /// The computer: its report, which the section draws as tiles, a chart and boxes, and under the chart the rows that say where the
    /// micro-cores go (micro-cores spec, Decision 9). A scan has its row from when the story opens it: with the row left out while one works, the
    /// others would not add up to what is in use, and before that it would be a line about nothing.
    /// </summary>
    private static InspectorView Computer(ComputingReport report)
    {
        var rows = new Rows();
        rows.Controls();
        rows.Add(ComputingReport.FacilitiesCaption, report.Facilities, icon: new("facility", "factory"));
        rows.Add(ComputingReport.ProgramsCaption, report.Programs, icon: QueueIcon);
        rows.Add(ComputingReport.SimulationCaption, report.Simulation, report.SimulationOpen ? RowColour.Primary : RowColour.Faint,
            icon: report.Simulating.Icon);
        if (report.ResearchShown)
        {
            rows.Add(ComputingReport.ResearchCaption, report.Research, report.ScanWorks ? RowColour.Primary : RowColour.Faint,
                icon: report.Researching.Icon);
        }

        return rows.View(InspectorSubject.Computing, ComputingReport.Title, ComputingReport.Subtitle, ComputingServices.Icon) with
        {
            Computing = report,
        };
    }

    private static StageIcon ItemIcon(ItemId item) => new("item", item.Value);

    /// <summary>The row colour a <see cref="Tone"/> reads in. <c>Conditions.Colour(Tone)</c> asks it too, for what is no row.</summary>
    public static RowColour ColourOf(Tone tone) => tone switch
    {
        Tone.Good => RowColour.Good,
        Tone.Attention => RowColour.Warn,
        Tone.Fault => RowColour.Fault,
        Tone.Quiet => RowColour.Dim,
        _ => RowColour.Primary,
    };

    /// <summary>The rows of one view as they are put together, and where the section's controls stand among them.</summary>
    private sealed class Rows
    {
        private readonly List<InspectorRow> _above = new();
        private readonly List<InspectorRow> _below = new();
        private bool _split;

        public void Add(
            string name, string value, RowColour colour = RowColour.Primary, float? fill = null, StageIcon? icon = null, bool prose = false) =>
            (_split ? _below : _above).Add(new InspectorRow(name.ToUpperInvariant(), value, colour, fill, icon, prose));

        public void Heading(string text, StageIcon icon) =>
            (_split ? _below : _above).Add(new InspectorRow(text, string.Empty, RowColour.Faint, Icon: icon, IsHeading: true));

        /// <summary>The section's controls stand here: the rows after this go under them.</summary>
        public void Controls() => _split = true;

        public InspectorView View(InspectorSubject subject, string title, string subtitle, StageIcon icon) =>
            new(subject, title, subtitle, icon, _above, _below);
    }
}
