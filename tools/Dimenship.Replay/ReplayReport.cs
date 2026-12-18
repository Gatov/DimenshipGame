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
            Line(text, $"- Every room: program {(result.Program is { } p ? $"{p} where it runs" : "its own")}, batch {(result.Batch is { } b ? N(b) : "its own")}");
        }

        Line(text, $"- Interventions (commands applied): {N(result.Interventions)}");
        if (result.Assignments > 0)
        {
            // Only a script that schedules by hand has the line, so every report before E3 reads
            // exactly as it did.
            Line(text, $"- Room picks that moved a job (counted in interventions): {N(result.Assignments)}");
        }

        Line(text);

        Line(text, "## Demands");
        Line(text);
        Line(text, "Quantities in milli-units. Readiness is ticks from placing the order to its completion. Shortfall is what the plan said only mining could bring.");
        Line(text);
        Line(text, "| Demand | Item | Goal | At | Placed | Ready | Readiness | Delivered | Shortfall |");
        Line(text, "| :--- | :--- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |");
        foreach (var d in result.Demands)
        {
            DemandRow(text, d);
        }

        if (result.Built.Count > 0)
        {
            // Only a script with a build order has the table, so every report before the unfinished
            // vessel reads exactly as it did.
            Line(text);
            Line(text, "## Facilities finished");
            Line(text);
            Line(text, "The script's build order, and the tick each facility was built.");
            Line(text);
            Line(text, "| Facility | Finished |");
            Line(text, "| :--- | ---: |");
            foreach (var (facility, tick) in result.Built)
            {
                Line(text, $"| {facility} | {(tick is { } t ? N(t) : "not finished")} |");
            }

            // What finishing took, kept apart from what the run did after: a run goes on to its endTick
            // and the policy keeps mining and ejecting, so whole-run counts read as the cost of the
            // slots and are not (task 9 review, Important 1).
            Line(text);
            Line(text, "Ejects and mining, in milli-units, up to the last facility built and over the whole run.");
            Line(text);
            Line(text, "| Up to | Ejects | Ejected | Mined |");
            Line(text, "| :--- | ---: | :--- | :--- |");
            var built = result.Built.Where(b => b.Tick is not null).Select(b => b.Tick!.Value).ToList();
            if (built.Count > 0)
            {
                var last = built.Max();
                FlowRow(text, $"tick {N(last)}, the last facility built", result, last);
            }

            FlowRow(text, $"tick {N(result.EndTick)}, the whole run", result, result.EndTick);
        }

        if (result.Commands.Count > 0)
        {
            Line(text);
            Line(text, "## Commands");
            Line(text);
            Line(text, "Scripted commands, in script order. A refused command changed nothing and is not an intervention.");
            Line(text);
            Line(text, "| At | Command | Demand | Detail | Outcome |");
            Line(text, "| ---: | :--- | :--- | :--- | :--- |");
            foreach (var c in result.Commands)
            {
                var s = c.Command;
                var detail = new List<string>();
                if (s.Place is { } place)
                {
                    detail.Add($"to place {N(place)}");
                }

                if (s.Item is { } item)
                {
                    detail.Add($"{N(s.Quantity!.Value)} {item}");
                }

                if (s.Facility is { } facility)
                {
                    detail.Add($"{facility}: {s.Program}, batch {N(s.Batch!.Value)}");
                }

                var outcome = c.Refusal is { } reason ? $"refused: {reason}" : "accepted";
                Line(text,
                    $"| {N(s.Tick)} | {s.Kind.ToString().ToLowerInvariant()} | {s.Demand ?? "—"} " +
                    $"| {(detail.Count == 0 ? "—" : string.Join(", ", detail))} | {outcome} |");
            }
        }

        if (result.ControllerOrders.Count > 0)
        {
            Line(text);
            Line(text, "## Controller orders");
            Line(text);
            Line(text, "What the policy ordered on its own account, in the order placed.");
            Line(text);
            Line(text, "| Order | Item | Goal | At | Placed | Ready | Readiness | Delivered | Shortfall |");
            Line(text, "| :--- | :--- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |");
            foreach (var o in result.ControllerOrders)
            {
                DemandRow(text, o);
            }
        }

        if (result.ControllerCommands.Count > 0)
        {
            Line(text);
            Line(text, "## Controller commands");
            Line(text);
            Line(text, "What the policy commanded, by kind, in the order each kind was first used.");
            Line(text);
            Line(text, "| Command | Accepted | Refused |");
            Line(text, "| :--- | ---: | ---: |");
            foreach (var c in result.ControllerCommands)
            {
                Line(text, $"| {c.Kind} | {N(c.Accepted)} | {N(c.Refused)} |");
            }
        }

        if (result.NotOrdered.Count > 0)
        {
            Line(text);
            Line(text, "## Not ordered by the controller");
            Line(text);
            Line(text, "Goals the policy read a plan for and did not place, by goal and reason: the ticks it held each back, and the first.");
            Line(text);
            Line(text, "| Goal | Why | Ticks | First tick |");
            Line(text, "| :--- | :--- | ---: | ---: |");
            foreach (var n in result.NotOrdered)
            {
                Line(text, $"| {n.Item} | {n.Why} | {N(n.Times)} | {N(n.FirstTick)} |");
            }
        }

        if (result.Unfinished.Count > 0)
        {
            Line(text);
            Line(text, "## Unfinished work");
            Line(text);
            Line(text, "Every job with runs left, and every delivery not done, of a not-ready demand's order at the end, as its room or order last said.");
            Line(text);
            Line(text, "| Demand | Job | Room | Work | State |");
            Line(text, "| :--- | ---: | :--- | :--- | :--- |");
            foreach (var u in result.Unfinished)
            {
                Line(text,
                    $"| {u.Demand} | {u.Job?.ToString() ?? "—"} | {u.Room?.ToString() ?? "—"} | {u.Work} | {u.State} |");
            }
        }

        Line(text);
        Line(text, "## Material tied up");
        Line(text);
        Line(text, "Inputs held by unfinished runs plus cargo on belts, per item, in milli-units, sampled every tick.");
        Line(text);
        if (result.MaterialTiedUp.Count == 0)
        {
            Line(text, "Nothing was ever in process.");
        }
        else
        {
            Line(text, "| Item | Mean | Peak |");
            Line(text, "| :--- | ---: | ---: |");
            foreach (var m in result.MaterialTiedUp)
            {
                Line(text, $"| {m.Subject} | {N(m.Mean)} | {N(m.Peak)} |");
            }
        }

        Line(text);
        Line(text, "## Space tied up");
        Line(text);
        Line(text, "Storage fill in permille of its shared volume, sampled every tick.");
        Line(text);
        Line(text, "| Storage | Mean | Peak |");
        Line(text, "| :--- | ---: | ---: |");
        foreach (var s in result.SpaceTiedUp)
        {
            Line(text, $"| {s.Subject} | {N(s.Mean)} | {N(s.Peak)} |");
        }

        Line(text);
        Line(text, "## Stock at the end");
        Line(text);
        Line(text, "Every item a demand or an order asked for: what the vessel's storages hold of it when the run ends.");
        Line(text);
        Line(text, "| Item | Amount |");
        Line(text, "| :--- | ---: |");
        foreach (var e in result.EndStock)
        {
            Line(text, $"| {e.Item} | {N(e.Amount)} |");
        }

        Line(text);
        Line(text, "## Changeovers");
        Line(text);
        Line(text, "A run of ticks spent changing over is one changeover.");
        Line(text);
        Line(text, "| Facility | Count | Ticks |");
        Line(text, "| :--- | ---: | ---: |");
        foreach (var c in result.Changeovers)
        {
            Line(text, $"| {c.Facility} | {N(c.Count)} | {N(c.Ticks)} |");
        }

        Line(text);
        Line(text, "## Facility time");
        Line(text);
        Line(text, "Ticks under each utilization category over the whole run, counted while built; a room's from its wait.");
        Line(text);
        Line(text, "| Facility | " + string.Join(" | ", CategoryHeadings) + " |");
        Line(text, "| :--- |" + string.Concat(Enumerable.Repeat(" ---: |", CategoryHeadings.Length)));
        foreach (var f in result.FacilityTime)
        {
            Line(text, $"| {f.Facility} | " + string.Join(" | ", f.TicksByCategory.Select(N)) + " |");
        }

        Line(text);
        Line(text, $"Final state SHA-256: `{result.FinalStateSha256}`");

        return text.ToString();
    }

    private static void FlowRow(StringBuilder text, string upTo, ReplayResult result, long tick)
    {
        var ejected = result.Ejected.Where(f => f.Tick <= tick).ToList();
        Line(text, $"| {upTo} | {N(ejected.Count)} | {Totals(ejected)} | {Totals(result.Mined.Where(f => f.Tick <= tick))} |");
    }

    /// <summary>Each item's total, in the order its first amount came, or a dash for none.</summary>
    private static string Totals(IEnumerable<Flow> flows)
    {
        var totals = new List<(ItemId Item, long Quantity)>();
        foreach (var flow in flows)
        {
            var at = totals.FindIndex(t => t.Item == flow.Item);
            if (at < 0)
            {
                totals.Add((flow.Item, flow.Quantity));
            }
            else
            {
                totals[at] = (flow.Item, totals[at].Quantity + flow.Quantity);
            }
        }

        return totals.Count == 0 ? "—" : string.Join(", ", totals.Select(t => $"{N(t.Quantity)} {t.Item}"));
    }

    private static void DemandRow(StringBuilder text, DemandOutcome d)
    {
        var placed = d.PlacedAtTick is { } c ? N(c) : $"refused: {d.Refusal}";
        var ready = d.ReadyAtTick is { } r ? N(r) : d.PlacedAtTick is null ? "—" : "not ready";
        var readiness = d.Readiness is { } t ? N(t) : "—";
        Line(text,
            $"| {d.Demand.Id} | {d.Demand.Goal.Item} | {N(d.Demand.Goal.Quantity)} | {N(d.Demand.Tick)} " +
            $"| {placed} | {ready} | {readiness} | {N(d.Delivered)} | {N(d.Shortfall)} |");
    }

    private static string N(long value) => value.ToString(CultureInfo.InvariantCulture);

    private static void Line(StringBuilder text, string line = "") => text.Append(line).Append('\n');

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
