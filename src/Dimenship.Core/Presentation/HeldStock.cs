using Dimenship.Core.Content;
using Dimenship.Core.Production;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;

namespace Dimenship.Core.Presentation;

/// <summary>Stock in one storage that is not free, how much, and who it is held for, in the player's words.</summary>
public sealed record HeldRow(ItemId Item, long Amount, string For);

/// <summary>
/// What a storage holds that is not free, by who holds it (task 11 addendum, item 11): stock set aside
/// for a room's call (<c>CALLED BY FACTORY ALPHA</c>) or for a delivery to a slot (<c>TO BE SENT TO LAUNCH
/// PAD 2</c>), as the kernel derives it (an unfinished call or delivery out of the storage, at its quantity
/// less what it has loaded), and an old plan's claim (<c>HELD FOR PLAN #3</c>, until Task 12 removes them).
/// <para>
/// Per item the rows sum to the snapshot's <see cref="ItemStock.Held"/>, which is the figure the inspector
/// shows beside the amount. The list once named old plans' claims alone while the figure counted calls
/// too, so a hold read <c>160 kg HELD</c> over an empty list of who held it. Rows are in task order, then
/// claims in the snapshot's order; one holder's several calls of one item are one row. A destination no
/// facility owns is named by the storage's own label, never its id (fix round 1, item 10).
/// </para>
/// </summary>
public static class HeldStock
{
    public static IReadOnlyList<HeldRow> For(WorldSnapshot snapshot, ContentCatalog catalog, StorageId storage)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        ArgumentNullException.ThrowIfNull(catalog);

        var rows = new List<HeldRow>();
        void Add(ItemId item, long amount, string holder)
        {
            if (amount <= 0)
            {
                return;
            }

            var at = rows.FindIndex(r => r.Item == item && r.For == holder);
            if (at >= 0)
            {
                rows[at] = rows[at] with { Amount = rows[at].Amount + amount };
            }
            else
            {
                rows.Add(new HeldRow(item, amount, holder));
            }
        }

        foreach (var task in snapshot.Tasks)
        {
            if (task.State != TaskState.Complete
                && task.Purpose is HaulPurpose.Call or HaulPurpose.Delivery
                && task.Action is Transfer { Quantity: { } quantity } transfer
                && transfer.From == storage)
            {
                var to = snapshot.Executors.FirstOrDefault(e => e.LocalStorage == transfer.To)?.Label.ToUpperInvariant()
                         ?? snapshot.Storages.FirstOrDefault(s => s.Id == transfer.To)?.Label.ToUpperInvariant()
                         ?? "ANOTHER STORAGE";
                Add(transfer.Item, Math.Max(0, quantity - task.LoadedQuantity),
                    task.Purpose == HaulPurpose.Call ? $"CALLED BY {to}" : $"TO BE SENT TO {to}");
            }
        }

        foreach (var claim in snapshot.Claims)
        {
            if (claim.Storage == storage)
            {
                Add(claim.Item, claim.Held, $"HELD FOR PLAN #{claim.Plan}");
            }
        }

        return rows;
    }
}
