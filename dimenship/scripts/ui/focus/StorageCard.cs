using System.Collections.Generic;
using System.Linq;
using Dimenship.Core.Content;
using Dimenship.Core.Simulation;
using Dimenship.Shell;
using Godot;

namespace Dimenship.Ui;

/// <summary>One storage: how full it is, and the first few things in it.</summary>
public sealed partial class StorageCard : NodeCard
{
    /// <summary>A card is a glance, not a manifest. The inspector lists every row.</summary>
    private const int VisibleItems = 3;

    private readonly StorageId _id;
    private readonly List<IconRow> _items = new(VisibleItems);

    private CardMeter _fill = null!;

    /// <summary>
    /// The catalog's name for an item, read through <see cref="ShellContent.Catalog"/>. An id the
    /// catalog lacks falls back to the id itself rather than to nothing: the snapshot only names
    /// catalog items, so the fallback is a guard, and a blank row would hide whatever went wrong.
    /// </summary>
    private static string LabelOf(ItemId id) =>
        ShellContent.Catalog.Items.FirstOrDefault(item => item.Id == id)?.Label ?? id.Value;

    private static bool IsBot(ItemId id) =>
        ShellContent.Catalog.Items.FirstOrDefault(item => item.Id == id)?.Bot ?? false;

    public StorageCard(StorageId id, string label, string badge)
        : base(new GraphSelection(GraphNodeKind.Storage, id.Value), label, badge, "storage") =>
        _id = id;

    protected override void BuildBody(VBoxContainer column)
    {
        // No percentage: the headline above says "80% FULL", and the meter said "80%" a line below.
        _fill = Meter(column, ShellPalette.Accent, percent: false);

        for (var i = 0; i < VisibleItems; i++)
        {
            // The icon is the item's, so the row is readable as a glance before the name is read
            // at all — which is the only thing three rows on a card can offer over the inspector.
            _items.Add(Row(column, "item", ShellPalette.TextDim, reading: true));
        }
    }

    public override void Refresh(WorldSnapshot snapshot)
    {
        var storage = snapshot.Storages.FirstOrDefault(s => s.Id == _id);
        if (storage is null)
        {
            Status(string.Empty, "ABSENT", ShellPalette.StateFault);
            return;
        }

        // A hangar is the storage a Launch Pad names, read off the snapshot rather than off the
        // storage's archetype id, so the card says HANGAR for exactly the storage a pad launches
        // from and a renamed archetype changes nothing here.
        var hangar = snapshot.Executors.Any(executor => executor.Hangar == _id);

        // The fraction the kernel enforces room against, rather than a sum over unlike items: a
        // hold a third full of metals and a half full of technical materials is five sixths full,
        // and the number saying so is the one the transport lines are blocked by.
        Status(
            hangar ? "HANGAR" : "HOLD",
            $"{Units.FormatPermille(storage.FillPermille)} FULL",
            storage.FillPermille > 0 ? ShellPalette.TextTitle : ShellPalette.TextDim);

        _fill.Set(ShellMath.Fill(storage.FillPermille, StorageArchetype.FullHold));

        // Items come in world item order and that order is stable, so row i is always the same
        // item and a row never changes what it is describing between snapshots. A hangar lists
        // its bots alone: the snapshot lists every item in every storage, and a hangar's first
        // three rows were matter mix, hydrogen and basic metals at nothing, which it can never hold.
        var items = hangar ? storage.Items.Where(item => IsBot(item.Id)).ToList() : storage.Items;

        for (var i = 0; i < _items.Count; i++)
        {
            if (i >= items.Count)
            {
                _items[i].Set(string.Empty, string.Empty);
                continue;
            }

            // The catalog's label rather than the id, and the compact quantity the resource strip
            // above reads in, so one stock is not written two ways a few hundred pixels apart.
            // A hangar holds bots, and a bot is counted, not measured: EXTRACTION BOT ×2. Compact
            // rather than divided, so a part-made bot, which nothing makes, would still show its
            // fraction instead of rounding to a bot that is not there.
            var item = items[i];
            _items[i].Set(
                item.Id.Value,
                hangar
                    ? $"{LabelOf(item.Id).ToUpperInvariant()} ×{Units.FormatCompact(item.Amount)}"
                    : $"{LabelOf(item.Id).ToUpperInvariant()}  {Units.FormatCompact(item.Amount)}");
        }
    }
}
