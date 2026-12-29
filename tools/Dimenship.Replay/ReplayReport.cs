using System.Globalization;
using System.Text;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;

namespace Dimenship.Replay;

/// <summary>
/// Renders a <see cref="ReplayResult"/> as Markdown tables, so a baseline can be committed under
/// <c>docs/reviews/</c> as it stands and a before/after pair diffs line by line.
/// <para>
/// Byte-identical for one result on any machine: every number goes through the invariant culture,
/// lines end in <c>\n</c> whatever the platform's newline is, and nothing from the environment —
/// no path, no clock, no machine name — is written. A report that named its content directory
/// could not be compared with the same run from another checkout.
/// </para>
/// </summary>
public static class ReplayReport
{
    private static readonly string[] CategoryHeadings =
    {
        "Working", "Idle", "Waiting for delivery", "Missing material", "Storage full", "Throttled", "Switching", "Held",
    };

    /// <summary>The columns of a demand and of a controller's order after the first, whose name says which it is.</summary>
    private const string DemandColumns =
        "| Item | Goal | At | Placed | Ready | Readiness | Delivered | Shortfall |\n" +
        "| :--- | :--- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |";

    public static string Format(ReplayResult result)
    {
        var text = new StringBuilder();

        Line(text, "# Replay report");
        Line(text);
        Line(text, $"- Scenario: `{result.Scenario}`");
        Line(text, $"- Content version: `{result.ContentVersion}`");
        Line(text, $"- Policy: {result.Policy}");
        Line(text, $"- Ticks run: {N(result.EndTick)}");
        if (result.Program is not null || result.Batch is not null)
        {
            // Only a script that sets the rooms has the line, so a report on the vessel's own reads
            // without it.
            Line(text, $"- Every room: program {(result.Program is { } p ? $"{p} where it runs" : "its own")}{(result.Batch is { } b ? $", queued work {N(b)} full {(b == 1 ? "run" : "runs")} at a time in a factory" : "")}");
        }

        if (result.Programs.Count > 0)
        {
            Line(text, $"- Programs: {string.Join(", ", result.Programs.Select(p => $"{p.Facility} {p.Program}"))}");
        }

        Line(text, $"- Interventions (commands applied): {N(result.Interventions)}");
        if (result.Assignments > 0)
        {
            // Only a script that schedules by hand has the line, so every report before E3 reads
            // exactly as it did.
            Line(text, $"- Room picks that moved a job (counted in interventions): {N(result.Assignments)}");
        }

        Table(text, "Demands",
            "Quantities in milli-units. Readiness is ticks from placing the order to its completion. Shortfall is what the plan lacked and nobody was making.",
            $"| Demand {DemandColumns}",
            result.Demands.Select(DemandRow));

        if (result.Built.Count > 0)
        {
            // Only a script with a build order has the table, so every report before the unfinished
            // vessel reads exactly as it did.
            Table(text, "Facilities finished",
                "The script's build order, and the tick each facility was built.",
                "| Facility | Finished |\n| :--- | ---: |",
                result.Built.Select(b => $"| {b.Facility} | {(b.Tick is { } t ? N(t) : "not finished")} |"));

            // What finishing took, kept apart from what the run did after: a run goes on to its endTick
            // and the policy keeps mining and ejecting, so whole-run counts read as the cost of the
            // slots and are not (task 9 review, Important 1).
            var flows = new List<string>();
            if (result.Built.Max(b => b.Tick) is { } last)
            {
                flows.Add(FlowRow($"tick {N(last)}, the last facility built", result, last));
            }

            flows.Add(FlowRow($"tick {N(result.EndTick)}, the whole run", result, result.EndTick));
            Table(text, null,
                "Ejects and mining, in milli-units, up to the last facility built and over the whole run.",
                "| Up to | Ejects | Ejected | Mined |\n| :--- | ---: | :--- | :--- |",
                flows);
        }

        if (result.Commands.Count > 0)
        {
            Table(text, "Commands",
                "Scripted commands, in script order. A refused command changed nothing and is not an intervention.",
                "| At | Command | Demand | Detail | Outcome |\n| ---: | :--- | :--- | :--- | :--- |",
                result.Commands.Select(CommandRow));
        }

        if (result.ControllerOrders.Count > 0)
        {
            Table(text, "Controller orders",
                "What the policy ordered on its own account, in the order placed.",
                $"| Order {DemandColumns}",
                result.ControllerOrders.Select(DemandRow));
        }

        if (result.ControllerCommands.Count > 0)
        {
            Table(text, "Controller commands",
                "What the policy commanded, by kind, in the order each kind was first used.",
                "| Command | Accepted | Refused |\n| :--- | ---: | ---: |",
                result.ControllerCommands.Select(c => $"| {c.Kind} | {N(c.Accepted)} | {N(c.Refused)} |"));
        }

        if (result.Unfinished.Count > 0)
        {
            Table(text, "Unfinished work",
                "Every job with runs left, and every delivery not done, of a not-ready demand's order at the end, as its room or order last said.",
                "| Demand | Job | Room | Work | State |\n| :--- | ---: | :--- | :--- | :--- |",
                result.Unfinished.Select(u => $"| {u.Demand} | {u.Job?.ToString() ?? "—"} | {u.Room?.ToString() ?? "—"} | {u.Work} | {u.State} |"));
        }

        Table(text, "Material tied up",
            "Inputs held by unfinished runs plus cargo on belts, per item, in milli-units, sampled every tick.",
            result.MaterialTiedUp.Count == 0 ? "Nothing was ever in process." : "| Item | Mean | Peak |\n| :--- | ---: | ---: |",
            result.MaterialTiedUp.Select(ReadingRow));

        Table(text, "Space tied up",
            "Storage fill in permille of its shared volume, sampled every tick.",
            "| Storage | Mean | Peak |\n| :--- | ---: | ---: |",
            result.SpaceTiedUp.Select(ReadingRow));

        Table(text, "Stock at the end",
            "Every item a demand or an order asked for: what the vessel's storages hold of it when the run ends.",
            "| Item | Amount |\n| :--- | ---: |",
            result.EndStock.Select(e => $"| {e.Item} | {N(e.Amount)} |"));

        Table(text, "Changeovers",
            "A run of ticks spent changing over is one changeover.",
            "| Facility | Count | Ticks |\n| :--- | ---: | ---: |",
            result.Changeovers.Select(c => $"| {c.Facility} | {N(c.Count)} | {N(c.Ticks)} |"));

        Table(text, "Facility time",
            "Ticks under each utilization category over the whole run, counted while built; a room's from its wait.",
            $"| Facility | {string.Join(" | ", CategoryHeadings)} |\n| :--- |{string.Concat(Enumerable.Repeat(" ---: |", CategoryHeadings.Length))}",
            result.FacilityTime.Select(f => $"| {f.Facility} | {string.Join(" | ", f.TicksByCategory.Select(N))} |"));

        Line(text);
        Line(text, $"Final state SHA-256: `{result.FinalStateSha256}`");

        return text.ToString();
    }

    /// <summary>
    /// A sentence and the table it introduces, under a heading, or for null under the table before it. The two lines of
    /// <paramref name="columns"/> are joined by an escaped <c>\n</c>: a raw string would take the line ends of this file,
    /// which are the checkout's.
    /// </summary>
    private static void Table(StringBuilder text, string? heading, string says, string columns, IEnumerable<string> rows)
    {
        if (heading is not null)
        {
            Line(text);
            Line(text, $"## {heading}");
        }

        Line(text);
        Line(text, says);
        Line(text);
        Line(text, columns);
        foreach (var row in rows)
        {
            Line(text, row);
        }
    }

    /// <summary>The kind of a command says which of its fields are given, and no kind has two details.</summary>
    private static string CommandRow(CommandOutcome c)
    {
        var s = c.Command;
        var detail = s switch
        {
            { Place: { } place } => $"to place {N(place)}",
            { Item: { } item, Quantity: { } quantity } => new ItemAmount(item, quantity).ToString(),
            { Facility: { } facility } => $"{facility}: {s.Program}",
            _ => "—",
        };
        var outcome = c.Refusal is { } reason ? $"refused: {reason}" : "accepted";
        return $"| {N(s.Tick)} | {s.Kind.ToString().ToLowerInvariant()} | {s.Demand ?? "—"} | {detail} | {outcome} |";
    }

    private static string ReadingRow(Reading r) => $"| {r.Subject} | {N(r.Mean)} | {N(r.Peak)} |";

    private static string FlowRow(string upTo, ReplayResult result, long tick)
    {
        var ejected = result.Ejected.Where(f => f.Tick <= tick).ToList();
        return $"| {upTo} | {N(ejected.Count)} | {Totals(ejected)} | {Totals(result.Mined.Where(f => f.Tick <= tick))} |";
    }

    /// <summary>Each item's total, in the order its first amount came, or a dash for none.</summary>
    private static string Totals(IEnumerable<Flow> flows)
    {
        var totals = flows.GroupBy(f => f.Item).Select(g => new ItemAmount(g.Key, g.Sum(f => f.Quantity))).ToList();
        return totals.Count == 0 ? "—" : string.Join(", ", totals);
    }

    private static string DemandRow(DemandOutcome d)
    {
        var placed = d.PlacedAtTick is { } c ? N(c) : $"refused: {d.Refusal}";
        var ready = d.ReadyAtTick is { } r ? N(r) : d.PlacedAtTick is null ? "—" : "not ready";
        var readiness = d.Readiness is { } t ? N(t) : "—";
        return $"| {d.Demand.Id} | {d.Demand.Goal.Item} | {N(d.Demand.Goal.Quantity)} | {N(d.Demand.Tick)} " +
            $"| {placed} | {ready} | {readiness} | {N(d.Delivered)} | {N(d.Shortfall)} |";
    }

    internal static string N(long value) => value.ToString(CultureInfo.InvariantCulture);

    internal static void Line(StringBuilder text, string line = "") => text.Append(line).Append('\n');

    static ReplayReport()
    {
        // The headings are the window's categories in declaration order; a category appended there
        // without a heading here would shift every column after it.
        if (CategoryHeadings.Length != Enum.GetValues<UtilizationCategory>().Length)
        {
            throw new InvalidOperationException("ReplayReport's headings no longer match UtilizationCategory.");
        }
    }
}
