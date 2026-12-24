using Dimenship.Core.Content;
using Dimenship.Core.Orders;
using Dimenship.Core.Presentation;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.Shell;

namespace Dimenship.ShellModel.Inspector;

/// <summary>
/// The rows of a slot nothing is built in, and the one thing there is to press: PREPARE SPACE on bare hull, which orders
/// nothing, ORDER for what a space being prepared still owes, and BUILD on a ready one
/// (<c>2026-12-15-unfinished-vessel-design.md</c>, What the player sees and Decisions 2 and 3).
/// </summary>
public sealed partial class InspectorModel
{
    private static readonly StageIcon IdleIcon = new("status", "idle");

    private (InspectorSubject, SlotAction?, OrderId?) Slot(Rows rows, WorldSnapshot snapshot, ExecutorState slot, bool verbose)
    {
        // A vessel with no preparation has no space to read, and is built in as a ready one is.
        var space = snapshot.Hold is { } hold ? SpacePreparation.For(snapshot, slot.Id, hold) : null;
        var (action, order) = space switch
        {
            { State: SpaceState.Bare } => (Bare(rows, slot, space), null),
            { State: SpaceState.Preparing } => Preparing(rows, slot, space),
            _ => Ready(rows, snapshot, slot, verbose),
        };
        return (InspectorSubject.Slot, action, order);
    }

    /// <summary>
    /// Bare hull, with the one line of what happened to it, which the scenario authors and the kernel never reads.
    /// PREPARE fixes a price that cannot be undone (Decision 2), so it takes a second press, as BUILD does.
    /// </summary>
    private SlotAction Bare(Rows rows, ExecutorState slot, SpacePreparation space)
    {
        rows.Add("STATUS", "BARE HULL", RowColour.Dim, icon: IdleIcon);
        Purpose(rows, slot);
        if (scenario.Unfinished?.Slots.FirstOrDefault(s => s.Facility == slot.Id) is { } authored)
        {
            rows.Add("HISTORY", authored.History, prose: true);
        }

        var price = _words.Pieces(space.Price, space.Material);
        rows.Add("PRICE", price, icon: ItemIcon(space.Material));
        rows.Add("IN STORAGE", _words.Pieces(space.InHold, space.Material),
            space.InHold > 0 ? RowColour.Primary : RowColour.Faint, icon: ItemIcon(space.Material));
        return new SlotAction($"PREPARE SPACE · {price}", "CONFIRM PREPARE", true, Prepare: new PrepareSpace(slot.Id));
    }

    /// <summary>
    /// A space being prepared: how much is fitted, then the order bringing the rest, or an order for
    /// everything the space still owes when none is under way (Decision 3). That one takes one press: it
    /// commits no more than the space still owes, which the kernel would refuse past anyway.
    /// </summary>
    private (SlotAction?, OrderId?) Preparing(Rows rows, ExecutorState slot, SpacePreparation space)
    {
        rows.Add("STATUS", "PREPARING", RowColour.Warn, icon: TimeIcon);
        Purpose(rows, slot);

        // Whole units, rounded down, as the card's PREPARING 4/6: the space is ready only at the
        // whole price, and a count rounded up would read 6 / 6 over a slot that cannot be built in.
        rows.Add("FITTED", $"{space.Fitted / Units.MilliPerUnit} / {space.Price / Units.MilliPerUnit}",
            fill: ShellMath.Fill(space.Fitted, space.Price), icon: ItemIcon(space.Material));

        // Neither an order nor a remainder means what is owed is already on the line, so there is nothing to press.
        return space.Order is null && space.Remainder is { } remainder
            ? (new SlotAction($"ORDER {_words.Plural(space.Material).ToUpperInvariant()}", null, true, Request: remainder), null)
            : (null, space.Order);
    }

    /// <summary>
    /// A slot that can be built in: what it is for and what it needs, read from content, then what it would take now,
    /// quoted from the plan BUILD would place (U4) and planned again on every snapshot.
    /// </summary>
    private (SlotAction?, OrderId?) Ready(Rows rows, WorldSnapshot snapshot, ExecutorState slot, bool verbose)
    {
        // Dim, as the card's Not built: an unbuilt slot is not waiting for anything until it is ordered.
        rows.Add("STATUS", "UNBUILT", RowColour.Dim, icon: IdleIcon);
        Purpose(rows, slot);

        // No construction unit named at all: never commissioned this way (FacilityArchetype.ConstructionUnit), so there
        // is nothing to plan, to show or to press.
        if (ConstructionOrder.For(catalog, slot) is not { } construction)
        {
            return (null, null);
        }

        // The first schematic in declaration order that makes the unit, by the planner's own rule for choosing among
        // the producers of one output.
        var unit = construction.Goal.Item;
        var schematic = catalog.Schematics.ForOutput(unit).FirstOrDefault();

        // The schematic's id at the verbose level only: it has no player-facing name, and the row names what is required.
        var note = verbose && schematic is not null ? $" · {schematic.Id.Value.ToUpperInvariant()}" : string.Empty;
        rows.Add("REQUIRES",
            schematic is not null
                ? $"{_words.Amount(unit, construction.Goal.Quantity)}{note}"
                : $"{_words.Item(unit)} · NO SCHEMATIC PRODUCES THIS",
            icon: ItemIcon(unit));

        // The active order only: a cancelled build is not the slot's any more, and showing it would
        // leave the player no way to order the slot again.
        if (ConstructionProgress.ActiveOrder(snapshot, slot.Id) is { } order)
        {
            return (null, order);
        }

        var quote = BuildQuote.For(plan(construction.Request), snapshot, catalog);
        Quote(rows, snapshot, quote);
        return (new SlotAction("BUILD", "CONFIRM BUILD", quote.Committable, Request: construction.Request), null);
    }

    /// <summary>
    /// The quote's rows. Cost is what leaves the hold, and for what reactors make, all of it and where it
    /// comes from: storage's share alone read as the price of a build that needs far more. A shortage reads as
    /// a wait, because it never blocks placing, and a warning as a note, because the order would be placed and might
    /// never deliver. What blocks is named in the fault colour.
    /// </summary>
    private void Quote(Rows rows, WorldSnapshot snapshot, BuildQuote quote)
    {
        if (quote.MadeAt is { } at)
        {
            rows.Add("MADE AT", snapshot.LabelOf(at).ToUpperInvariant(), icon: new("status", "active"));
        }

        // COST heads the first line of the list and the rest stand under it.
        var name = "COST";
        foreach (var cost in quote.FromHold.Where(c => quote.Raws.All(r => r.Item != c.Item)))
        {
            rows.Add(name, _words.Amount(cost.Item, cost.Quantity), icon: ItemIcon(cost.Item));
            name = string.Empty;
        }

        foreach (var (raw, from) in quote.Raws.Zip(quote.RawWords))
        {
            rows.Add(name, $"{_words.Amount(raw.Item, raw.Needed)} · {from}",
                raw.NeedsMining ? RowColour.Warn : RowColour.Primary, icon: ItemIcon(raw.Item));
            name = string.Empty;
        }

        foreach (var shortage in quote.Short)
        {
            rows.Add("SHORT", _words.WaitsFor(shortage.Item, shortage.Quantity), RowColour.Warn, icon: ItemIcon(shortage.Item));
        }

        // An order plan's warnings and refusal, in the kernel's words (WaitText.Warnings, ruling R26).
        foreach (var warning in quote.Notes)
        {
            rows.Add("NOTE", warning, RowColour.Warn);
        }

        if (quote.Refusal is { } refusal)
        {
            rows.Add("REFUSED", refusal, RowColour.Fault, icon: BlockedIcon);
        }

        rows.Add("EST", Units.FormatSimTime(quote.EstimatedTicks), icon: TimeIcon);
    }

    /// <summary>
    /// What the facility is for, in its authored sentence case: a full sentence in capitals reads as a shouted wall of
    /// text rather than a label.
    /// </summary>
    private void Purpose(Rows rows, ExecutorState slot)
    {
        if (catalog.Facility(slot.Archetype) is { } archetype)
        {
            rows.Add("PURPOSE", archetype.Purpose, prose: true);
        }
    }
}
