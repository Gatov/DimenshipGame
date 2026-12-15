using System.Collections.Generic;
using System.Linq;
using Dimenship.Core.Content;
using Dimenship.Core.Simulation;
using Dimenship.Shell;
using Godot;

namespace Dimenship.Ui;

/// <summary>
/// One storage: how full it is, and the first few things in it.
/// <para>
/// A storage that spans columns is a hub the facilities using it stand against, and it draws in a
/// wide form: its header and fill at the left, in the width one cell's card has, and its contents
/// across the rest as cells, a name over a quantity. Stacked rows there would need the height of a
/// facility card for a card whose whole point is to be a low bar, and would leave four fifths of
/// its width empty.
/// </para>
/// </summary>
public sealed partial class StorageCard : NodeCard
{
    /// <summary>A card is a glance, not a manifest. The inspector lists every row.</summary>
    private const int NarrowItems = 3;

    /// <summary>
    /// The wide form's header column: a cell's width less the frame's padding either side, so the
    /// header reads as the one-cell card it would have been and the cells start at a fixed x.
    /// </summary>
    private const int HeadWidth = GraphGeometry.CellWidth - (2 * ShellPalette.SpaceMd);

    private readonly StorageId _id;
    private readonly int _span;
    private readonly List<IconRow> _items = new();

    // The wide form's quantities, one under each name. Empty in the narrow form, whose rows carry
    // the name and the quantity on one line.
    private readonly List<Label> _amounts = new();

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

    public StorageCard(StorageId id, string label, string badge, int span = 1)
        : base(new GraphSelection(GraphNodeKind.Storage, id.Value), label, badge, "storage")
    {
        _id = id;
        _span = span;

        // A control is never smaller than its minimum, and a card's is a whole cell: left alone,
        // a wide card told to be 72 tall would stand 128 and cover the stubs under it.
        if (Wide)
        {
            CustomMinimumSize = new Vector2(GraphGeometry.CellWidth, GraphGrid.WideHeight);
        }
    }

    private bool Wide => _span > 1;

    /// <summary>
    /// Two cells a column across the columns the header does not take: eight on the shipped
    /// vessel's five, where a narrow card has room for three rows.
    /// </summary>
    private int VisibleItems => Wide ? (2 * _span) - 2 : NarrowItems;

    protected override void BuildBody(VBoxContainer column)
    {
        // No percentage: the headline above says "80% FULL", and the meter said "80%" a line below.
        _fill = Meter(column, ShellPalette.Accent, percent: false);

        if (Wide)
        {
            column.SizeFlagsHorizontal = SizeFlags.Fill;
            column.CustomMinimumSize = new Vector2(HeadWidth, 0);

            var cells = Aside();
            for (var i = 0; i < VisibleItems; i++)
            {
                // Every cell takes an equal share whether or not it holds anything, so an item
                // keeps its place across the card as the stock around it comes and goes.
                var cell = new VBoxContainer
                {
                    SizeFlagsHorizontal = SizeFlags.ExpandFill,
                    Alignment = BoxContainer.AlignmentMode.Center,
                    MouseFilter = MouseFilterEnum.Ignore,
                };
                cell.AddThemeConstantOverride("separation", 0);
                cells.AddChild(cell);

                _items.Add(Row(cell, "item", ShellPalette.TextDim));
                _amounts.Add(Row(cell, ShellPalette.TextPrimary, reading: true));
            }

            return;
        }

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
                if (Wide)
                {
                    _amounts[i].Text = string.Empty;
                }

                continue;
            }

            // The catalog's label rather than the id, and the compact quantity the resource strip
            // above reads in, so one stock is not written two ways a few hundred pixels apart.
            // A hangar holds bots, and a bot is counted, not measured: EXTRACTION BOT ×2. Compact
            // rather than divided, so a part-made bot, which nothing makes, would still show its
            // fraction instead of rounding to a bot that is not there.
            var item = items[i];
            if (Wide)
            {
                // The same two readings, the name over the quantity instead of beside it.
                _items[i].Set(item.Id.Value, LabelOf(item.Id).ToUpperInvariant());
                _amounts[i].Text = hangar
                    ? $"×{Units.FormatCompact(item.Amount)}"
                    : Units.FormatCompact(item.Amount);
                continue;
            }

            _items[i].Set(
                item.Id.Value,
                hangar
                    ? $"{LabelOf(item.Id).ToUpperInvariant()} ×{Units.FormatCompact(item.Amount)}"
                    : $"{LabelOf(item.Id).ToUpperInvariant()}  {Units.FormatCompact(item.Amount)}");
        }
    }
}
