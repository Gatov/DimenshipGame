using System.Linq;
using Dimenship.Core.Orders;
using Dimenship.Core.Presentation;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.ShellModel;
using Dimenship.ShellModel.Inspector;

namespace Dimenship.Ui;

/// <summary>
/// Nothing selected: every unfinished order in the vessel's one ranking, which decides who gets scarce material first
/// (facility queues spec, Decision 4).
/// </summary>
public sealed partial class OrdersSection : InspectorSection
{
    private readonly ShellContext _context;
    private readonly OrderCards _orders;

    public OrdersSection(ShellContext context)
    {
        _context = context;
        _orders = new OrderCards(context, OrderCardRest.Status, "NO ORDERS YET. SELECT A FACTORY OR A REACTOR TO MAKE SOMETHING.");
        AddChild(_orders);
    }

    public override void Refresh(WorldSnapshot snapshot, InspectorView view)
    {
        base.Refresh(snapshot, view);
        _orders.Refresh(snapshot, OrderList.For(snapshot, _context.Catalog));
    }

    public override void Reset() => _orders.Reset();
}

/// <summary>
/// A slot nothing is built in: its one button, or its order's card in the button's place, since a slot with an order has
/// nothing to press but the order's own controls.
/// </summary>
public sealed partial class SlotSection : InspectorSection
{
    private readonly ShellContext _context;
    private readonly ConfirmRow _command = new() { Visible = false };
    private readonly Godot.Label _refusal = ShellTheme.RefusalLine();
    private readonly OrderCards _order;

    /// <summary>PREPARE and BUILD commit material, so each takes a second press, as an order's cancel does (U1).</summary>
    private readonly ConfirmGate _gate = new();

    /// <summary>What a press does now, from the latest snapshot.</summary>
    private SlotAction? _action;

    public SlotSection(ShellContext context)
    {
        _context = context;
        _order = new OrderCards(context, OrderCardRest.AlwaysOpen) { Visible = false };
        AddChild(_command);
        AddChild(_refusal);
        AddChild(_order);
        _command.Pressed += OnPressed;
        _command.BackPressed += _gate.Disarm;
    }

    public override void Refresh(WorldSnapshot snapshot, InspectorView view)
    {
        base.Refresh(snapshot, view);
        _action = view.Action;
        if (_action is not { Enabled: true, Confirm: not null })
        {
            _gate.Disarm();
        }

        if (_action is { } action)
        {
            _command.Refresh(action.Text, action.Confirm ?? action.Text, _gate.Armed, disabled: !action.Enabled);
        }

        _command.Visible = _action is not null;

        // UP and DOWN move the card in the vessel's whole ranking, because a slot's list is one card long.
        if (view.Order is { } id)
        {
            ShellTheme.Say(_refusal, null);
            var all = OrderList.For(snapshot, _context.Catalog);
            _order.Refresh(snapshot, all.Where(r => r.Id == id).ToList(), among: all);
        }
        else if (_order.Visible)
        {
            _order.Reset();
        }

        _order.Visible = view.Order is not null;
    }

    public override void Reset()
    {
        _gate.Disarm();
        _order.Reset();
        ShellTheme.Say(_refusal, null);
    }

    /// <summary>
    /// A press that needs confirming arms on the first, and draws the row for it at once, because a paused game delivers
    /// no snapshot to draw it from. An order is planned afresh as it is placed, so anything ordered or built since the
    /// quote is accounted for. A refusal is shown at once too: a refused command changes nothing, so no new snapshot comes
    /// to show it. Acceptance needs no words: the engine rebuilt its snapshot inside the command, so the next
    /// frame shows the slot as it now stands, paused or not.
    /// </summary>
    private void OnPressed()
    {
        if (_action is not { } action)
        {
            return;
        }

        if (action.Confirm is not null)
        {
            var confirmed = _gate.Press();
            _command.SetArmed(!confirmed);
            if (!confirmed)
            {
                return;
            }
        }

        ShellTheme.Say(_refusal, action.Request is { } order
            ? _context.Place(order).Refusal
            : _context.Actions.Execute(action.Prepare!) is CommandRefused refused ? Labels.Refusal(refused) : null);
    }
}

/// <summary>A built Launch Pad: its hold, then its controls.</summary>
public sealed partial class PadSection : InspectorSection
{
    private readonly ShellContext _context;
    private readonly PadControls _pad;

    public PadSection(ShellContext context)
    {
        _context = context;
        _pad = Between(new PadControls(context));
    }

    public override void Refresh(WorldSnapshot snapshot, InspectorView view)
    {
        base.Refresh(snapshot, view);
        _pad.Refresh(snapshot, new ExecutorId(_context.CurrentSelection!.Value.Id));
    }
}

/// <summary>
/// A room: what it is asked to make and the orders with work in it, then the program that takes them, its wait and its
/// time, and its storage under them all.
/// </summary>
public sealed partial class RoomSection : InspectorSection
{
    private readonly ShellContext _context;
    private readonly MakeControls _make;
    private readonly RoomControls _room;

    public RoomSection(ShellContext context)
    {
        _context = context;
        _make = Between(new MakeControls(context));
        _room = Between(new RoomControls(context));
    }

    public override void Refresh(WorldSnapshot snapshot, InspectorView view)
    {
        base.Refresh(snapshot, view);
        var executor = snapshot.Executor(new ExecutorId(_context.CurrentSelection!.Value.Id))!;
        _make.Visible = _make.Refresh(snapshot, executor, view.Queue);

        // The WAIT line takes the colour of STATUS, the first row: both word one wait.
        _room.Refresh(snapshot, executor.Id, RoomReport.For(snapshot, _context.Catalog, executor.Id)!, Conditions.Colour(view.Rows[0].Colour), view.WayOut);
    }

    public override void Reset() => _make.Reset();
}

/// <summary>The main hold: its contents, EJECT, and where else aboard each item is.</summary>
public sealed partial class MainHoldSection : InspectorSection
{
    private readonly EjectControls _eject;

    public MainHoldSection(ShellContext context) => _eject = Between(new EjectControls(context));

    public override void Refresh(WorldSnapshot snapshot, InspectorView view)
    {
        base.Refresh(snapshot, view);
        _eject.Refresh(snapshot.Storage(snapshot.Hold!.Value)!);
    }

    public override void Reset() => _eject.Disarm();
}
