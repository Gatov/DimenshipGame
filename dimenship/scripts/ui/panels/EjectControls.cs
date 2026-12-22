using System.Collections.Generic;
using System.Linq;
using Dimenship.Core.Content;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.Shell;
using Dimenship.ShellModel;
using Godot;

namespace Dimenship.Ui;

/// <summary>
/// EJECT in the main hold's inspector (room programs spec, Decision 5; the owner, 2026-12-17): any item
/// in storage, Scrap included, an amount in whole units, and a two-press EJECT whose first press says
/// what the second costs (<c>500 kg MATTER MIX: GONE FOR GOOD</c>, under a red CONFIRM EJECT). One item picker over every item
/// the hold holds rather than a stepper per row, because the inspector is a fixed width and fourteen
/// steppers beside fourteen readings would not fit it.
/// <para>
/// It decides nothing the kernel decides. The stepper goes up to what the hold has, not to what is free,
/// so a player who asks for goods a room has called and not loaded is told why by the kernel's refusal
/// rather than finding the stepper stopped short for no reason it gives (task 11 addendum, item 6).
/// Built once and refreshed per snapshot, as <see cref="PadControls"/> is. The press is armed for an item
/// and an amount (<see cref="SubjectGate{T}"/>): any change of either disarms it, the player's or a
/// refresh's (stock falling below the amount clamps the stepper), and so do a change of selection and the
/// control being hidden, which the inspector reports through <see cref="Disarm"/> (task 11 fix round 1).
/// </para>
/// </summary>
public sealed partial class EjectControls : VBoxContainer
{
    private readonly ShellContext _context;
    private readonly OptionButton _item;
    private readonly AmountBox _amount;
    private readonly ConfirmRow _eject;
    private readonly Label _feedback;
    private readonly SubjectGate<(ItemId, long)> _gate = new();

    private List<ItemId> _items = new();
    private StorageState? _hold;
    private bool _syncing;

    public EjectControls(ShellContext context)
    {
        _context = context;
        AddThemeConstantOverride("separation", ShellPalette.SpaceXs);

        AddChild(ShellTheme.Text("EJECT", ShellTheme.Caption));

        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", ShellPalette.SpaceSm);
        AddChild(row);

        _item = new OptionButton { SizeFlagsHorizontal = SizeFlags.ExpandFill, ClipText = true, FocusMode = FocusModeEnum.None };
        _item.ItemSelected += _ =>
        {
            // Released first: an amount being typed was for the last item, and left in the box it would be taken for this.
            _syncing = true;
            _amount!.Release();
            _amount.Value = 1;
            _syncing = false;
            ApplyStock();
        };
        row.AddChild(_item);

        _amount = new AmountBox { MinValue = 1, Step = 1, CustomMinimumSize = new Vector2(110, 0) };
        _amount.ValueChanged += _ =>
        {
            if (!_syncing)
            {
                Seen();
            }
        };
        row.AddChild(_amount);

        _eject = new ConfirmRow();
        _eject.Pressed += OnEjectPressed;
        _eject.BackPressed += Disarm;
        AddChild(_eject);

        _feedback = ShellTheme.RefusalLine();
        AddChild(_feedback);
    }

    /// <summary>The item list is every item the hold has any of, in catalog order, rebuilt only when that set changes.</summary>
    public void Refresh(StorageState hold)
    {
        var present = hold.Items.Where(i => i.Amount > 0).ToList();
        var ids = present.Select(i => i.Id).ToList();
        if (!ids.SequenceEqual(_items))
        {
            var chosen = Chosen;
            _items = ids;
            _item.Clear();
            foreach (var id in ids)
            {
                _item.AddItem(Labels.Item(id));
            }

            var at = chosen is { } keep ? ids.IndexOf(keep) : -1;
            if (ids.Count > 0)
            {
                _item.Select(at >= 0 ? at : 0);
            }
        }

        Visible = ids.Count > 0;
        _hold = hold;
        ApplyStock();
    }

    /// <summary>
    /// The stepper's top and unit for the item chosen, from the last hold delivered. Run on a refresh and
    /// on a change of item, because a paused game delivers no snapshot: the stepper once kept the last
    /// item's top, and offered 8,500 kg of Scrap out of 50 (task 11 fix round 1, screen 26).
    /// </summary>
    private void ApplyStock()
    {
        if (Chosen is not { } item || _hold?.Items.FirstOrDefault(i => i.Id == item) is not { } stock)
        {
            Disarm();
            return;
        }

        _syncing = true;
        _amount.MaxValue = System.Math.Max(1, stock.Amount / Units.MilliPerUnit);
        _amount.Suffix = Labels.UnitSuffix(item);
        _syncing = false;
        Seen();
    }

    private ItemId? Chosen => _item.Selected >= 0 && _item.Selected < _items.Count ? _items[_item.Selected] : null;

    private long Quantity => (long)_amount.Value * Units.MilliPerUnit;

    /// <summary>
    /// An amount typed and not submitted is taken first, so EJECT arms for what the box shows; typed over an armed one,
    /// it disarms, and the press arms again and ejects nothing.
    /// </summary>
    private void OnEjectPressed()
    {
        _amount.Commit();
        if (Chosen is not { } item)
        {
            return;
        }

        if (!_gate.Press((item, Quantity)))
        {
            Relabel();
            return;
        }

        var refused = _context.Actions.Execute(new EjectStock(item, Quantity)) as CommandRefused;
        _feedback.Text = refused is null ? string.Empty : Labels.Refusal(refused);
        _feedback.Visible = refused is not null;
        Relabel();
    }

    /// <summary>
    /// The item and amount now on screen, after a refresh's clamp or the player's change: a different one
    /// from what EJECT was armed for disarms it, and the label follows either way.
    /// </summary>
    private void Seen()
    {
        if (Chosen is { } item && _gate.See((item, Quantity)))
        {
            _feedback.Visible = false;
        }

        Relabel();
    }

    /// <summary>The selection changed or the control was hidden: the next press arms again.</summary>
    public void Disarm()
    {
        _gate.Disarm();
        _feedback.Visible = false;
        Relabel();
    }

    /// <summary>
    /// <c>EJECT 500 kg MATTER MIX</c>, and once armed what goes and that it does not come back, under the confirming
    /// press. One of the two presses in the game that end in red (<see cref="ShellTheme.ApplyDestructive"/>).
    /// </summary>
    private void Relabel()
    {
        if (Chosen is not { } item)
        {
            _eject.RefreshPlain("EJECT", CommandLook.Secondary);
            return;
        }

        var what = Labels.Amount(item, Quantity);
        var armed = _gate.IsArmedFor((item, Quantity));
        _eject.Refresh(
            $"EJECT {what}",
            "CONFIRM EJECT",
            armed,
            cost: armed ? $"{what}: GONE FOR GOOD" : null,
            resting: CommandLook.Secondary,
            confirming: CommandLook.Destructive);
    }
}
