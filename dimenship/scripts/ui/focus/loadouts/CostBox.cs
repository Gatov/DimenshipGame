using System.Collections.Generic;
using System.Linq;
using Dimenship.Core.Presentation;
using Dimenship.Core.Simulation;
using Godot;

namespace Dimenship.Ui;

/// <summary>
/// What building the template would cost, against what the vessel actually holds.
/// <para>
/// This is the honest half of the mock. The frames, the fittings and their prices are invented, but
/// the held column comes from the shared <see cref="VesselStock"/>, which reads
/// <see cref="WorldSnapshot.Resources"/> and moves as the vessel produces and spends. An
/// affordability readout against a made-up stock would be the one part of a concept mock a
/// reviewer could not trust, and it would cost nothing to be wrong.
/// </para>
/// <para>
/// A recipe-bound bot is the exception to that comparison: its shortage is the order's, read off the
/// draft ASSEMBLE would commit (<see cref="RecipeSupply"/>), because the planner makes an input the
/// hold lacks from rock or from the extractor's void dust and the order finishes. Compared with the raw
/// hold, three demo screens read SHORT in warning colours over an ASSEMBLE that then worked. Such an
/// input reads where it comes from instead (<see cref="Labels.MadeFrom"/>), in the caption's colour,
/// and only an input the draft itself is short of reads SHORT. The held column stays the raw hold.
/// </para>
/// <para>
/// Nothing is reserved, queued or spent: the vessel does not know this template exists.
/// </para>
/// </summary>
public sealed partial class CostBox : VBoxContainer
{
    private readonly VesselStock _stock;

    private VBoxContainer _rows = null!;
    private IReadOnlyList<ItemCost> _cost = new List<ItemCost>();
    private IReadOnlyList<InputSupply>? _supply;

    public CostBox(VesselStock stock)
    {
        _stock = stock;
    }

    public override void _Ready()
    {
        AddThemeConstantOverride("separation", ShellPalette.SpaceMd);
        AddChild(BoxSection.Create("Build Cost", out _rows));
        Rebuild();
    }

    /// <param name="supply">Where each input of a recipe-bound template's order comes from, or null
    /// for a template only composed, whose lines compare with the hold as before.</param>
    public void Refresh(IReadOnlyList<ItemCost> cost, IReadOnlyList<InputSupply>? supply)
    {
        _cost = cost;
        _supply = supply;

        // Told before it is in the tree when the view builds its first template: _Ready does the
        // first draw, and IsNodeReady is what says which of the two happened first.
        if (IsNodeReady())
        {
            Rebuild();
        }
    }

    private void Rebuild()
    {
        foreach (var child in _rows.GetChildren())
        {
            child.QueueFree();
        }

        foreach (var line in _cost)
        {
            _rows.AddChild(Row(line));
        }
    }

    private Control Row(ItemCost line)
    {
        var held = _stock.Held(line.ItemId);
        var missing = line.Amount - held;

        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", ShellPalette.SpaceMd);

        // The icon by the item's id, the caption by its catalog label (Labels.Item), as every other
        // reading of an item names it. The raw id read ROBOT_FRAME, and the side zone cut it short.
        row.AddChild(new IconSlot("item", line.ItemId, IconSlot.RowSize, ShellPalette.TextPrimary));

        var label = Labels.Item(new ItemId(line.ItemId));
        var name = new Label
        {
            Text = label,
            TooltipText = label,
            // A label ignores the mouse by default, and the tooltip is where a name cut short is whole.
            MouseFilter = MouseFilterEnum.Pass,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis,
            ThemeTypeVariation = ShellTheme.Caption,
        };
        row.AddChild(name);

        var required = ShellTheme.Text(Labels.Quantity(new ItemId(line.ItemId), line.Amount), ShellTheme.Strong);
        row.AddChild(required);

        var stock = ShellTheme.Text($"/ {Labels.Quantity(new ItemId(line.ItemId), held)} HELD", ShellTheme.Caption);
        row.AddChild(stock);

        var source = _supply?.FirstOrDefault(s => s.Input.Item.Value == line.ItemId);

        if (source is { Source: InputSource.Made })
        {
            row.AddChild(ShellTheme.Text(Labels.MadeFrom(source.MadeFrom), ShellTheme.Caption));
            return row;
        }

        var isShort = source is null ? missing > 0 : source.Source == InputSource.Short;

        if (!isShort)
        {
            return row;
        }

        // The draft can be short of an input the raw hold seems to cover (stock some other plan
        // holds), so the quantity is shown only when there is one to show.
        var shortfall = new Label
        {
            Text = missing > 0 ? $"SHORT {Labels.Quantity(new ItemId(line.ItemId), missing)}" : "SHORT",
        };
        shortfall.AddThemeColorOverride("font_color", ShellPalette.StateWarn);
        shortfall.AddThemeFontSizeOverride("font_size", ShellPalette.FontMicro);
        row.AddChild(shortfall);

        return row;
    }
}
