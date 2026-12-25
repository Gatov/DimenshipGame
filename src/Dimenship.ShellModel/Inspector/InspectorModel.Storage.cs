using Dimenship.Core.Presentation;
using Dimenship.Core.Production;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.Shell;

namespace Dimenship.ShellModel.Inspector;

/// <summary>A storage's rows, and what a facility's own storage lists, and a line's.</summary>
public sealed partial class InspectorModel
{
    private InspectorView Storage(WorldSnapshot snapshot, StorageState storage)
    {
        var rows = new Rows();
        rows.Add("FILL", $"{Units.FormatPermille(storage.FillPermille)} OF ONE HOLD",
            fill: ShellMath.Fill(storage.FillPermille, Core.Content.StorageArchetype.FullHold), icon: new("status", "capacity"));
        if (HangarBots.In(snapshot, storage.Id) is { } bots)
        {
            Bots(rows, snapshot, storage.Id, bots);
        }
        else
        {
            rows.Heading("CONTENTS", QueueIcon);
            Contents(rows, snapshot, storage.Id);
        }

        // Only the main hold ejects (EjectStock withdraws from it alone), any item it has.
        var main = storage.Id == snapshot.Hold;
        if (main)
        {
            rows.Controls();
        }

        Elsewhere(rows, snapshot, storage);
        return rows.View(main ? InspectorSubject.MainHold : InspectorSubject.Readings, storage.Label, "STORAGE", StorageIcon);
    }

    /// <summary>
    /// A hangar's contents: a row a bot, by name and kind (bots are individuals spec, Decision 5). It takes nothing else, so
    /// the catalog's other items at nothing are not listed, and a count beside the names would say nothing they do not.
    /// </summary>
    private void Bots(Rows rows, WorldSnapshot snapshot, StorageId id, IReadOnlyList<BotState> bots)
    {
        rows.Heading("BOTS", QueueIcon);
        if (bots.Count == 0)
        {
            rows.Add("—", "EMPTY", RowColour.Faint);
        }

        foreach (var bot in bots)
        {
            rows.Add(bot.Name, _words.Item(bot.Kind), RowColour.Primary, icon: ItemIcon(bot.Kind));
        }

        Held(rows, snapshot, id);
        Incoming(rows, snapshot, id);
    }

    /// <summary>
    /// For each item this storage lists, how much of it is anywhere else aboard (U2, over
    /// <see cref="StockLocations.For"/>): in other storages, on belts and in runs. Summed by kind
    /// of place rather than listed place by place, which on the main hold would be a row per item
    /// per buffer; each storage it names can be selected for its own breakdown.
    /// </summary>
    private void Elsewhere(Rows rows, WorldSnapshot snapshot, StorageState storage)
    {
        var headed = false;
        foreach (var item in storage.Items)
        {
            var places = StockLocations.For(snapshot, item.Id).Where(p => p.Storage != storage.Id).ToList();
            if (places.Count == 0)
            {
                continue;
            }

            if (!headed)
            {
                rows.Heading("ELSEWHERE ABOARD", StorageIcon);
                headed = true;
            }

            var parts = new[] { (StockPlace.Storage, "STORED"), (StockPlace.Belt, "ON BELTS"), (StockPlace.Run, "IN RUNS") }
                .Select(kind => (Word: kind.Item2, Amount: places.Where(p => p.Place == kind.Item1).Sum(p => p.Amount)))
                .Where(part => part.Amount > 0)
                .Select(part => $"{part.Word} {_words.Quantity(item.Id, part.Amount)}");
            rows.Add(_words.Item(item.Id), string.Join(" · ", parts), RowColour.Dim, icon: ItemIcon(item.Id));
        }
    }

    /// <summary>
    /// A storage's items, one row each with its fill. With <paramref name="presentOnly"/>, only what
    /// is there or held there, and EMPTY when nothing is: a pad's hold is listed against every item in
    /// the catalog, and fourteen rows at nothing, bots among them though a pad's hold can take none,
    /// buried the one line a returning craft adds.
    /// </summary>
    private void Contents(Rows rows, WorldSnapshot snapshot, StorageId id, bool presentOnly = false)
    {
        var storage = snapshot.Storage(id);
        if (storage is null)
        {
            rows.Add("—", "NO SUCH STORAGE", RowColour.Fault);
            return;
        }

        var items = storage.Items.Where(item => !presentOnly || item.Amount > 0 || item.Held > 0).ToList();
        if (items.Count == 0)
        {
            rows.Add("—", "EMPTY", RowColour.Faint);
        }

        foreach (var item in items)
        {
            // The held part is said beside the amount (U2), because it is the part no other
            // task gets; the HELD list under the contents says who holds it.
            var held = item.Held > 0 ? $" · {_words.Quantity(item.Id, item.Held)} HELD" : string.Empty;
            rows.Add(_words.Item(item.Id),
                $"{_words.Quantity(item.Id, item.Amount)} / {_words.Quantity(item.Id, item.Capacity)}{held}",
                item.Amount > 0 ? RowColour.Primary : RowColour.Faint,
                ShellMath.Fill(item.Amount, item.Capacity),
                ItemIcon(item.Id));
        }

        Held(rows, snapshot, id);
        Incoming(rows, snapshot, id);
    }

    /// <summary>
    /// Who holds what here, as <see cref="HeldStock"/> lists it: a room's call, a delivery to a slot, or the task that booked it.
    /// Per item it sums to the HELD figure beside the amount above it.
    /// </summary>
    private void Held(Rows rows, WorldSnapshot snapshot, StorageId id)
    {
        var held = HeldStock.For(snapshot, catalog, id);
        if (held.Count == 0)
        {
            return;
        }

        rows.Heading("HELD", new("status", "durability"));
        foreach (var row in held)
        {
            rows.Add(_words.Item(row.Item), $"{_words.Quantity(row.Item, row.Amount)} · {row.For}", icon: ItemIcon(row.Item));
        }
    }

    /// <summary>
    /// What is on its way here (U2): belt cargo bound for this storage, then runs that will deposit
    /// into it, read off <see cref="StockLocations.BoundFor"/> so the inspector and anything else
    /// asking cannot disagree about what counts as coming.
    /// </summary>
    private void Incoming(Rows rows, WorldSnapshot snapshot, StorageId id)
    {
        var incoming = StockLocations.BoundFor(snapshot, id);
        if (incoming.Count == 0)
        {
            return;
        }

        rows.Heading("INCOMING", ArrowIcon);
        foreach (var arriving in incoming)
        {
            var (from, how) = arriving.Place == StockPlace.Belt
                ? (snapshot.Transport(arriving.From)?.Label, "ON BELT")
                : (snapshot.Executor(arriving.From)?.Label, "IN RUN");
            rows.Add(from ?? arriving.From.Value,
                $"{_words.Item(arriving.Item)} {_words.Quantity(arriving.Item, arriving.Amount)} · {how}",
                icon: ItemIcon(arriving.Item));
        }
    }
}
