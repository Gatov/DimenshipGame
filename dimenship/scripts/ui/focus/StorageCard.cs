using System.Collections.Generic;
using System.Linq;
using Dimenship.Core.Content;
using Dimenship.Core.Presentation;
using Dimenship.Core.Simulation;
using Dimenship.Shell;
using Dimenship.ShellModel;
using Godot;

namespace Dimenship.Ui;

/// <summary>
/// One storage: how full it is, and the first few things in it. A hangar's are its bots, by name.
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

    /// <summary>
    /// A bot's picture in a cell of the hangar's wide card: twice an item's icon, which is what the card's height leaves over a
    /// name, since a silhouette at an icon's 16 is a smudge that says nothing of what the bot is for.
    /// </summary>
    private const int BotSize = 32;

    private readonly StorageId _id;
    private readonly ContentCatalog _catalog;
    private readonly int _span;
    private readonly List<IconRow> _items = new();

    // The wide form's cells, an item's icon over its quantity. Empty in the narrow form, whose rows
    // carry the icon and the quantity on one line.
    private readonly List<IconSlot> _icons = new();
    private readonly List<Label> _amounts = new();

    // The names the tooltip last listed, so it is set only when what the card shows changes.
    private string _names = string.Empty;

    private CardMeter _fill = null!;

    public StorageCard(StorageId id, ContentCatalog catalog, string label, string badge, int span = 1)
        : base(new GraphSelection(GraphNodeKind.Storage, id.Value), label, badge, "storage")
    {
        _id = id;
        _catalog = catalog;
        _span = span;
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

                // The icon over the amount, both centred, and no name (the base graph icons spec,
                // Decision 5): a name in a cell this narrow was cut on every card that had a long one.
                var icon = new IconSlot(IconSlot.RowSize, ShellPalette.TextDim);
                cell.AddChild(icon);
                _icons.Add(icon);

                var amount = Row(cell, ShellPalette.TextPrimary, reading: true);
                amount.HorizontalAlignment = HorizontalAlignment.Center;
                _amounts.Add(amount);
            }

            return;
        }

        for (var i = 0; i < VisibleItems; i++)
        {
            // The item's icon and its quantity, and no name: the icon reads at a glance, which is the
            // only thing three rows on a card can offer over the inspector, and the name is in the
            // tooltip and beside the same icon in the inspector, where the player learns it.
            _items.Add(Row(column, "item", ShellPalette.TextDim, reading: true));
        }
    }

    public override void Refresh(WorldSnapshot snapshot)
    {
        var storage = snapshot.Storage(_id);
        if (storage is null)
        {
            Status(string.Empty, "ABSENT", ShellPalette.StateFault);
            return;
        }

        // The card says HANGAR for exactly the storage a pad launches from.
        var bots = HangarBots.In(snapshot, _id);

        // The fraction the kernel enforces room against, rather than a sum over unlike items: a
        // hold a third full of metals and a half full of technical materials is five sixths full,
        // and the number saying so is the one the transport lines are blocked by.
        Status(
            bots is not null ? "HANGAR" : "HOLD",
            $"{Units.FormatPermille(storage.FillPermille)} FULL",
            storage.FillPermille > 0 ? ShellPalette.TextTitle : ShellPalette.TextDim);

        _fill.Set(ShellMath.Fill(storage.FillPermille, StorageArchetype.FullHold));

        // A hangar's wide card is a cell for every bot that keeps a place in it, and draws nothing else.
        if (Wide && HangarCells.Of(snapshot, _catalog, _id) is { } cells)
        {
            ShowBots(cells);
            return;
        }

        // A hangar lists its bots by name, in roster order (bots are individuals spec, Decision 5): a count of a kind says
        // nothing of who is home. Anything else lists its items, which come in world item order and that order is stable, so
        // row i is always the same item and a row never changes what it is describing between snapshots. An item's quantity
        // is the short one the resource strip above reads in, so one stock is not written two ways a few hundred pixels
        // apart.
        var rows = (bots is not null
            ? bots.Select(bot => (Item: bot.Kind.Value, Text: bot.Name, Tip: $"{bot.Name} · {Labels.Item(bot.Kind)}"))
            : storage.Items.Select(item => (Item: item.Id.Value, Text: Labels.ShortQuantity(item.Id, item.Amount), Tip: Labels.Item(item.Id))))
            .Take(VisibleItems)
            .ToList();

        // The names leave the card for its tooltip, in the order the cells show them and without an
        // amount: Godot does not redraw a tooltip already showing, so an amount there would stand
        // frozen beside the live one on the card.
        ListNames(string.Join("\n", rows.Select(row => row.Tip)));

        for (var i = 0; i < VisibleItems; i++)
        {
            // A place with nothing in it is emptied and keeps its space.
            var (item, text, _) = i < rows.Count ? rows[i] : (string.Empty, string.Empty, string.Empty);
            if (Wide)
            {
                _icons[i].SetIcon(item.Length > 0 ? new StageIcon("item", item) : null);
                _amounts[i].Text = text;
            }
            else
            {
                _items[i].Set(item, text);
            }
        }
    }

    /// <summary>
    /// The hangar's cells (<c>2027-01-02-craft-and-bots-on-the-base-graph-design.md</c>, Decisions 3 to 5): each bot's small picture
    /// over its name, lit while it is in the hangar and faint while it is not, in the cell it has whether it is home or away.
    /// Faint and never dashed, which on this graph means not built. The name of one that is out is dim and not faint: the card is
    /// there to say who is out, and a name at the faint colour cannot be read at the graph's resting size. Who has a cell and who
    /// is home is <see cref="HangarCells"/>'s.
    /// </summary>
    private void ShowBots(IReadOnlyList<HangarCell> cells)
    {
        ListNames(string.Join("\n", cells.Select(cell => cell.Tip)));
        for (var i = 0; i < VisibleItems; i++)
        {
            if (i >= cells.Count)
            {
                _icons[i].Clear();
                _amounts[i].Text = string.Empty;
                continue;
            }

            var cell = cells[i];
            _icons[i].Resize(BotSize);
            _icons[i].SetGlyph(cell.Glyph);
            _icons[i].SetTint(cell.Home ? ShellPalette.Projection : ShellPalette.TextFaint);
            _amounts[i].Text = cell.Name;
            _amounts[i].AddThemeColorOverride("font_color", cell.Home ? ShellPalette.TextPrimary : ShellPalette.TextDim);
        }
    }

    /// <summary>Sets the tooltip, and only when what it lists changes: Godot does not redraw one already showing.</summary>
    private void ListNames(string names)
    {
        if (names != _names)
        {
            _names = names;
            TooltipText = names;
        }
    }
}
