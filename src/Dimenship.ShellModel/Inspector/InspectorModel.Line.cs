using Dimenship.Core.Production;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.Shell;

namespace Dimenship.ShellModel.Inspector;

/// <summary>A transport line's rows.</summary>
public sealed partial class InspectorModel
{
    private InspectorView Line(WorldSnapshot snapshot, TransportExecutorState line)
    {
        var rows = new Rows();
        var (status, colour, glyph) = Status(line.Status, line.BlockReason);
        rows.Add("STATUS", status, colour, icon: new("status", glyph));
        rows.Add("ROUTE", $"{line.From} → {line.To} · {line.LengthTicks}T", icon: ArrowIcon);

        // What is actually on the belt, which is not the same as what the current haul is for: a
        // line takes the next transfer on as soon as the last one is aboard, so two items can be
        // travelling at once. A total of a bot and a tonne of ore has no unit, so the readings below use
        // the one item's unit when exactly one is aboard, and otherwise say only what has no unit to get
        // wrong: the belt's fill as a percentage, and the flow as a bare number.
        var single = line.Cargo.Count == 1 ? line.Cargo[0].Id : (ItemId?)null;
        string Flow(long amount) => single is { } only ? _words.Quantity(only, amount) : Units.FormatCompact(amount);

        // An empty belt gets no item glyph: one would name a cargo the line is not carrying.
        rows.Add("CARRYING",
            line.Cargo.Count switch
            {
                0 => "NOTHING",
                1 => $"{_words.Item(line.Cargo[0].Id)} {_words.Quantity(line.Cargo[0].Id, line.Cargo[0].Amount)}",
                _ => $"{line.Cargo.Count} ITEMS",
            },
            icon: single is { } cargo ? ItemIcon(cargo) : null);

        // How much of the belt is in flight, the reading that stays put when a line freezes. Capacity is
        // derived, one tick of throughput per tick of length, so it is shown rather than left for the
        // player to multiply out.
        rows.Add("IN FLIGHT",
            single is { } carried
                ? $"{_words.Quantity(carried, line.Cargo.Sum(c => c.Amount))} / {_words.Quantity(carried, line.Capacity)}"
                : Units.FormatPermille(line.CargoFillPermille),
            fill: line.CargoFillPermille / 1000f, icon: QueueIcon);
        rows.Add("POWER", $"{Units.Format(line.PowerDraw)} MW", icon: EnergyIcon);

        // Two readings, because a belt makes them differ: a line whose source has run dry is still
        // delivering, and one that has just started is loading without having arrived.
        rows.Add("LOADED", $"{Flow(line.LoadedLastTick)} / {Flow(line.ThroughputPerTick)}",
            fill: ShellMath.Fill(line.LoadedLastTick, line.ThroughputPerTick), icon: new("status", "rate"));
        rows.Add("DELIVERED", $"{Flow(line.DeliveredLastTick)} / {Flow(line.ThroughputPerTick)}",
            fill: ShellMath.Fill(line.DeliveredLastTick, line.ThroughputPerTick), icon: new("status", "rate"));

        rows.Heading("QUEUE", QueueIcon);
        var queued = snapshot.Tasks.Where(t => t.Action is Transfer && t.Executor == line.Id).ToList();
        if (queued.Count == 0)
        {
            rows.Add("—", "NOTHING QUEUED", RowColour.Faint);
        }

        foreach (var task in queued)
        {
            var (state, stateColour) = Haul(task.State, task.LastReason);
            var transfer = (Transfer)task.Action;

            // Arrived over picked up. A haul entirely aboard has moved nothing yet, and one
            // figure alone would either hide the progress or overstate it.
            var moved = transfer.Quantity is { } requested
                ? $"{_words.Quantity(transfer.Item, task.MovedQuantity)}+{_words.Quantity(transfer.Item, task.LoadedQuantity - task.MovedQuantity)}/{_words.Quantity(transfer.Item, requested)}"
                : $"{_words.Quantity(transfer.Item, task.MovedQuantity)} · STANDING";
            rows.Add($"{transfer.Item} {moved}", state, stateColour, icon: ItemIcon(transfer.Item));
        }

        return rows.View(InspectorSubject.Readings, line.Label, "TRANSPORT LINE", ArrowIcon);
    }

    /// <summary>
    /// A line's status. A production facility reads <see cref="Core.Presentation.ExecutorCondition"/>
    /// instead (U3); a line needs no such projection, because the engine already sets its blocked
    /// status only for cargo it cannot put down.
    /// </summary>
    private static (string Text, RowColour Colour, string Glyph) Status(ExecutorStatus status, PostponeReason? reason) =>
        status switch
        {
            ExecutorStatus.RunningTask => ("Production", RowColour.Good, "active"),
            ExecutorStatus.SwitchingOver => ("Reconfiguration", RowColour.Warn, "time"),
            ExecutorStatus.AllQueuedTasksBlocked => ($"Blocked — {StandingWords.Describe(reason)}", RowColour.Fault, "blocked"),

            // Not a fault. A line with an empty belt is stopping nothing, whatever its queued
            // transfers are waiting on — and each of those says so on its own row below.
            ExecutorStatus.NothingToCarry => ("Nothing to carry", RowColour.Dim, "idle"),
            _ => ("Idle", RowColour.Dim, "idle"),
        };

    private static (string Text, RowColour Colour) Haul(TaskState state, PostponeReason? reason) =>
        state switch
        {
            TaskState.Running => ("RUNNING", RowColour.Good),
            TaskState.Complete => ("COMPLETE", RowColour.Dim),
            TaskState.Postponed => ($"POSTPONED — {StandingWords.Describe(reason)}", ColourOf(Core.Presentation.Tones.Of(reason))),
            _ => ("NOT STARTED", RowColour.Faint),
        };
}
