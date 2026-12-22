using System.Collections.Generic;
using System.Linq;
using Dimenship.Core.Content;
using Dimenship.Core.Orders;
using Dimenship.Core.Presentation;
using Dimenship.Core.Production;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.Shell;
using Dimenship.ShellModel;
using Godot;

namespace Dimenship.Ui;

/// <summary>
/// Everything about whatever is selected in the focus view. It reads the selection from the shell
/// context and resolves the identifier against the current snapshot every time, so it holds no
/// reference to the graph and cannot go stale with it.
/// </summary>
public sealed partial class FacilityInspectorPanel : PanelBase
{
    private readonly List<Line> _lines = new();

    private ShellContext? _context;
    private IconSlot _icon = null!;
    private Label _title = null!;
    private Label _subtitle = null!;
    private VBoxContainer _rows = null!;

    /// <summary>
    /// The construction action, outside the recycled <see cref="DetailRow"/>s: nothing in that
    /// index-reconciled mechanism can be clicked, so the one row that needs to be is a real
    /// persistent child instead. BUILD on an unbuilt slot, and PREPARE SPACE and ORDER
    /// on an unprepared one (the <c>FacilityInspectorPanel.Space.cs</c> part) — see <see cref="OnSnapshot"/> and
    /// <see cref="Executor"/> — and hidden by default so every other selection leaves it alone.
    /// </summary>
    private ConfirmRow _action = null!;

    /// <summary>
    /// What pressing <see cref="_action"/> does right now — set fresh on every snapshot alongside the
    /// button's text, never left over from a previous selection. Null is no command, and hides the row,
    /// so a button on screen always does something. The row is hidden and shown once, at the end of a
    /// delivery, as <see cref="_showPad"/> is and for its reason: BUILD was hidden and shown again on every
    /// snapshot, so a click held across one was lost.
    /// </summary>
    private System.Action? _pendingActionCommand;

    /// <summary>
    /// BUILD commits a plan that takes material from the hold, so it takes a second press, as the
    /// plan controls' cancel does (U1). It is disarmed by any other selection, by the slot being
    /// ordered, by its draft stopping being committable, and by the row's BACK.
    /// </summary>
    private readonly ConfirmGate _buildGate = new();

    /// <summary>The selection the armed states and the refusal belong to; a different one resets them.</summary>
    private string? _actionFor;

    /// <summary>
    /// The refusal of the last action pressed here (BUILD, PREPARE, ORDER),
    /// worded by <see cref="Labels.Refusal(CommandRefused)"/>, and shown until the selection changes.
    /// </summary>
    private string? _refusal;

    private Label _actionFeedback = null!;

    private VBoxContainer _column = null!;

    /// <summary>
    /// A built Launch Pad's controls, placed below the rows. Built once, in <see cref="OnMount"/>
    /// rather than <see cref="_Ready"/>, because they send commands and the context they send
    /// through arrives after <c>_Ready</c> (<c>Zone.Show</c> adds the panel, then mounts it). Like
    /// <see cref="_action"/>, hidden by default and shown by <see cref="Executor"/> for a
    /// built dock alone, and never rebuilt: a site picker rebuilt per snapshot would forget the
    /// player's choice every tick.
    /// </summary>
    private PadControls? _padControls;

    /// <summary>
    /// Whether this delivery shows <see cref="_padControls"/>: cleared at the top of
    /// <see cref="OnSnapshot"/>, set by <see cref="Executor"/> for a built dock, and applied once
    /// at the end. Not reset through <c>Visible</c>: every
    /// change of <c>Visible</c> notifies the children, and an <see cref="OptionButton"/> closes
    /// its popup and a <see cref="BaseButton"/> drops a press in progress when hidden, so a pad
    /// hidden and re-shown on every snapshot closed its site list every tick and lost a click
    /// whose release fell on the next one.
    /// </summary>
    private bool _showPad;

    /// <summary>
    /// A room's program, batch, wait, time and jobs (<see cref="RoomControls"/>), and the main hold's EJECT
    /// (<see cref="EjectControls"/>): persistent controls like <see cref="_padControls"/>, built in
    /// <see cref="OnMount"/>, refreshed per snapshot and shown only when their visibility changes, for the
    /// same reason.
    /// </summary>
    private RoomControls? _roomControls;

    /// <summary>MAKE HERE and the queue of a facility that makes to order, above its program; persistent as <see cref="_roomControls"/> is.</summary>
    private MakeControls? _makeControls;
    private bool _showMake;

    private EjectControls? _ejectControls;
    private bool _showRoom;
    private bool _showEject;

    /// <summary>
    /// Orders as cards (facility queues spec, Decisions 4 and 5): every unfinished one with nothing selected,
    /// and an unbuilt slot's own in place of its command, since a slot with an order has nothing to press but
    /// the order's own controls. Persistent and shown once per delivery, as <see cref="_padControls"/> is.
    /// </summary>
    private OrderCards? _orders;

    private OrderCards? _slotOrder;
    private bool _showOrders;
    private bool _showSlotOrder;

    /// <summary>What ORDERS says with none to list, which is a new player's first sight of the panel.</summary>
    private Label _noOrders = null!;

    /// <summary>
    /// The rows after the persistent controls: a room's LOCAL STORAGE under its jobs, and a storage's
    /// ELSEWHERE ABOARD under its EJECT. <see cref="Split"/> marks where the rows above end.
    /// </summary>
    private VBoxContainer _tail = null!;

    private int? _splitAt;

    public override PanelId Id => ShellRoot.FacilityInspectorId;

    public override string Title => "Facility Inspector";

    /// <summary>
    /// The schematic that makes a slot's unit, after the unit's name, at the verbose level only
    /// (<see cref="ShellContext.Verbose"/>): it is an id (<c>ASSEMBLE_DOCK_UNIT</c>), which a
    /// schematic has no player-facing name to replace, and the row already names what is required.
    /// </summary>
    private string SchematicNote(SchematicId schematic) =>
        _context?.Verbose == true ? $" · {schematic.Value.ToUpperInvariant()}" : string.Empty;

    public override void OnMount(ShellContext context)
    {
        _context = context;
        if (_padControls is null)
        {
            _padControls = new PadControls(context) { Visible = false };
            _column.AddChild(_padControls);
            _column.MoveChild(_padControls, _rows.GetIndex() + 1);

            _roomControls = new RoomControls(context) { Visible = false };
            _column.AddChild(_roomControls);
            _column.MoveChild(_roomControls, _padControls.GetIndex() + 1);

            _makeControls = new MakeControls(context) { Visible = false };
            _column.AddChild(_makeControls);
            _column.MoveChild(_makeControls, _roomControls.GetIndex());

            _ejectControls = new EjectControls(context) { Visible = false };
            _column.AddChild(_ejectControls);
            _column.MoveChild(_ejectControls, _roomControls.GetIndex() + 1);

            _orders = new OrderCards(context, OrderCardRest.Status) { Visible = false };
            _column.AddChild(_orders);
            _slotOrder = new OrderCards(context, OrderCardRest.AlwaysOpen) { Visible = false };
            _column.AddChild(_slotOrder);
        }
    }

    public override void _Ready()
    {
        // A room's program, time and jobs above its storage stand taller than a 1080-line screen, and
        // a panel as tall as its content pushed the console under it off the window. The column
        // scrolls instead, vertically only, so nothing here may still ask for width.
        var scroll = new ScrollContainer
        {
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
            VerticalScrollMode = ScrollContainer.ScrollMode.Auto,
            SizeFlagsVertical = SizeFlags.ExpandFill,
        };
        AddChild(scroll);

        // A gutter for the scroll bar, so a reading flush right is never drawn under it.
        var gutter = new MarginContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        gutter.AddThemeConstantOverride("margin_right", ShellPalette.SpaceMd);
        scroll.AddChild(gutter);

        var column = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        column.AddThemeConstantOverride("separation", ShellPalette.SpaceSm);
        gutter.AddChild(column);
        _column = column;

        // The header is built like a node card's: the same icon at the same size beside the same
        // title, so the selected thing looks like the thing that was clicked on the graph.
        var head = new HBoxContainer();
        head.AddThemeConstantOverride("separation", ShellPalette.SpaceMd);
        column.AddChild(head);

        _icon = new IconSlot(IconSlot.CardSize, ShellPalette.TextDim);
        head.AddChild(_icon);

        var heading = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        heading.AddThemeConstantOverride("separation", 0);
        head.AddChild(heading);

        // Every label here wraps rather than widening the panel: the side zone is as wide as its
        // content's minimum, so a long name or reading made it jump wider as the player clicked from
        // one card to the next (ShellRoot.InspectorWidth).
        _title = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart };
        _title.AddThemeColorOverride("font_color", ShellPalette.TextPrimary);
        _title.AddThemeFontSizeOverride("font_size", ShellPalette.FontHeading);
        heading.AddChild(_title);

        _subtitle = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart };
        _subtitle.ThemeTypeVariation = ShellTheme.Note;
        heading.AddChild(_subtitle);

        _rows = new VBoxContainer();
        _rows.AddThemeConstantOverride("separation", ShellPalette.SpaceXs);
        column.AddChild(_rows);

        _tail = new VBoxContainer();
        _tail.AddThemeConstantOverride("separation", ShellPalette.SpaceXs);
        column.AddChild(_tail);

        // A third child beside head and _rows, not a row inside either — the precedent is
        // EventLogPanel's filter row above its output, built the same way.
        _action = new ConfirmRow { Visible = false };
        _action.Pressed += () => _pendingActionCommand?.Invoke();
        _action.BackPressed += () =>
        {
            _buildGate.Disarm();
            _prepareGate.Disarm();
        };
        column.AddChild(_action);

        _noOrders = ShellTheme.Text("NO ORDERS YET. SELECT A FACTORY OR A REACTOR TO MAKE SOMETHING.", ShellTheme.Note);
        _noOrders.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _noOrders.Visible = false;
        column.AddChild(_noOrders);

        _actionFeedback = new Label
        {
            Visible = false,
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            ThemeTypeVariation = ShellTheme.Prose,
        };
        _actionFeedback.AddThemeFontSizeOverride("font_size", ShellPalette.FontMicro);
        _actionFeedback.AddThemeColorOverride("font_color", ShellPalette.StateFault);
        column.AddChild(_actionFeedback);
    }

    public override void OnSnapshot(WorldSnapshot snapshot)
    {
        _lines.Clear();

        // Reset here, once, rather than in every branch below: this is what makes "hidden
        // otherwise" true for every selection kind that isn't an unbuilt executor with a
        // construction unit, without repeating the reset at each of those other call sites.
        _pendingActionCommand = null;
        _showPad = false;
        _showRoom = false;
        _showMake = false;
        _showEject = false;
        _showOrders = false;
        _showSlotOrder = false;
        _noOrders.Visible = false;
        _splitAt = null;

        var selectedId = _context?.CurrentSelection?.Id;
        if (selectedId != _actionFor)
        {
            _actionFor = selectedId;
            _buildGate.Disarm();
            _prepareGate.Disarm();
            _ejectControls?.Disarm();
            _orders?.Reset();
            _slotOrder?.Reset();
            _makeControls?.Reset();
            _refusal = null;
        }

        _actionFeedback.Text = _refusal ?? string.Empty;
        _actionFeedback.Visible = _refusal is not null;

        var selection = _context?.CurrentSelection;
        if (selection is not { } selected)
        {
            Orders(snapshot);
            Sync();
            ApplyVisibility();
            return;
        }

        switch (selected.Kind)
        {
            case GraphNodeKind.Executor:
                Executor(snapshot, selected.Id);
                break;
            case GraphNodeKind.Transport:
                Transport(snapshot, selected.Id);
                break;
            case GraphNodeKind.Storage:
                Storage(snapshot, selected.Id);
                break;
            case GraphNodeKind.Power:
                Power(snapshot);
                break;
        }

        Sync();
        ApplyVisibility();
    }

    /// <summary>
    /// Sets each persistent control's visibility once per delivery, and only when it changes, so a pad that
    /// stays selected never toggles (see <see cref="_showPad"/>).
    /// </summary>
    private void ApplyVisibility()
    {
        var showAction = _pendingActionCommand is not null;
        if (_action.Visible != showAction)
        {
            _action.Visible = showAction;
        }

        if (_padControls is not null && _padControls.Visible != _showPad)
        {
            _padControls.Visible = _showPad;
        }

        if (_roomControls is not null && _roomControls.Visible != _showRoom)
        {
            _roomControls.Visible = _showRoom;
        }

        if (_makeControls is not null && _makeControls.Visible != _showMake)
        {
            _makeControls.Visible = _showMake;
        }

        if (_orders is not null && _orders.Visible != _showOrders)
        {
            _orders.Visible = _showOrders;
        }

        if (_slotOrder is not null && _slotOrder.Visible != _showSlotOrder)
        {
            _slotOrder.Visible = _showSlotOrder;
            _slotOrder.Reset();
        }

        if (_ejectControls is not null && _ejectControls.Visible != _showEject)
        {
            _ejectControls.Visible = _showEject;
            if (!_showEject)
            {
                // Hidden is disarmed: an EJECT armed on the hold must not be waiting, armed, when the hold is
                // selected again (task 11 fix round 1, item 3).
                _ejectControls.Disarm();
            }
        }
    }

    /// <summary>
    /// The panel with nothing selected: every unfinished order in the vessel's one ranking, which decides who
    /// gets scarce material first (facility queues spec, Decision 4). It said NO SELECTION, and the ranking stood
    /// on a tab of its own.
    /// </summary>
    private void Orders(WorldSnapshot snapshot)
    {
        Head("ORDERS", "TOP GETS MATERIAL FIRST", null);
        var rows = OrderList.For(snapshot, ShellContent.Catalog);
        _noOrders.Visible = rows.Count == 0;
        _showOrders = rows.Count > 0;
        _orders?.Refresh(snapshot, rows, rows);
    }

    /// <summary>
    /// A slot's own order, open, where its command stood. UP and DOWN move it in the vessel's whole ranking,
    /// because a slot's list is one card long.
    /// </summary>
    private void SlotOrder(WorldSnapshot snapshot, OrderId order)
    {
        var all = OrderList.For(snapshot, ShellContent.Catalog);
        _slotOrder?.Refresh(snapshot, all.Where(r => r.Id == order).ToList(), all);
        _showSlotOrder = true;
    }

    private void Executor(WorldSnapshot snapshot, string id)
    {
        var executor = snapshot.Executors.FirstOrDefault(e => e.Id.Value == id);
        if (executor is null)
        {
            Gone(id);
            return;
        }

        // The icon name is the facility kind lowercased, exactly as ExecutorCard derives it: the
        // inspector and the card it was opened from must not name the same kind two ways.
        Head(
            executor.Label,
            $"FACILITY · {Labels.FacilityKind(executor.Type)}",
            new IconRef("facility", executor.Type.ToString().ToLowerInvariant()));

        // An unbuilt facility has no run history, no queue and no configured schematic, and every row
        // below this branch assumes a working one. What it needs (PURPOSE, REQUIRES) is read from
        // content; what it would take now is quoted from the composer's own draft, and BUILD commits
        // it from here (U4), which reverses construction-interface Decision 3.
        if (!executor.Built)
        {
            // ExecutorState carries no FacilityArchetypeId of its own — the same scenario lookup
            // OperationsFocus.ResolveBuildTargets() already uses to get from a placed facility back
            // to the archetype that defines it.
            var archetypeId = ShellContent.DefaultVessel.Facilities
                .FirstOrDefault(f => f.Id == executor.Id)?.Archetype;
            var archetype = archetypeId is { } resolvedId ? ShellContent.Catalog.Facility(resolvedId) : null;

            // A slot whose hull is not there yet is prepared before it is built (unfinished vessel
            // spec, What the player sees); a ready one falls through to BUILD, unchanged.
            if (Space(snapshot, executor, archetype))
            {
                return;
            }

            Row("STATUS", "UNBUILT", ShellPalette.StateWarn, null, new IconRef("status", "idle"));
            if (archetype is null)
            {
                return;
            }

            // Shown in its authored sentence case, not upper-cased like every other row's value in
            // this panel — Purpose is the one piece of actual prose here, and a full sentence in
            // all caps reads as a shouted wall of text rather than a label.
            Row("PURPOSE", archetype.Purpose, prose: true);

            if (ConstructionOrder.For(archetype, executor.Id, executor.LocalStorage) is not { } order)
            {
                // No construction unit named at all: never commissioned this way (already built,
                // or not a buildable slot — see FacilityArchetype.ConstructionUnit). Nothing to
                // plan and nothing to show, so REQUIRES and the action button both stay off.
                return;
            }

            // The first schematic in declaration order that produces this unit — the same
            // first-in-declaration-order rule ProductionPlanner.ChooseFacility's neighbour Require
            // already uses to pick among producers of one output. Commissioning itself withdraws
            // exactly one whole unit (SimulationEngine.WholeConstructionUnit), never a fraction and
            // never more, which is the quantity the order asks for.
            var unit = order.Goal.Item;
            var schematic = ShellContent.Catalog.Schematics.ForOutput(unit).FirstOrDefault();
            Row(
                "REQUIRES",
                schematic is not null
                    ? $"{Labels.Quantity(unit, order.Goal.Quantity)} {Labels.Item(unit)}{SchematicNote(schematic.Id)}"
                    : $"{Labels.Item(unit)} · NO SCHEMATIC PRODUCES THIS",
                ShellPalette.TextPrimary,
                null,
                new IconRef("item", unit.Value));

            // The active order only: a cancelled build is not the slot's any more, and showing it would
            // leave the player no way to order the slot again.
            if (ConstructionProgress.ActiveOrder(snapshot, executor.Id) is { } orderId)
            {
                _buildGate.Disarm();
                _refusal = null;
                _actionFeedback.Visible = false;
                SlotOrder(snapshot, orderId);
                return;
            }

            // Planned through the composer's own door, so the quote is of the order BUILD would place
            // (U4), and planned again per snapshot while the slot is selected and unordered.
            if (_context is null)
            {
                return;
            }

            var quote = BuildQuote.For(_context.PlanOrder(order.Request), snapshot, ShellContent.Catalog);
            Quote(snapshot, quote);

            if (!quote.Committable)
            {
                _buildGate.Disarm();
            }

            _action.Refresh("BUILD", "CONFIRM BUILD", _buildGate.Armed, disabled: !quote.Committable);
            _pendingActionCommand = () => OnBuildPressed(order);
            return;
        }

        // The card's reading, from the same projection (U3), so the two never disagree about
        // whether a facility is waiting or blocked.
        var condition = ExecutorCondition.For(snapshot, ShellContent.Catalog, executor.Id);
        var underWay = executor.Type == FacilityType.MissionDock
            ? PadMissions.For(snapshot, executor.Id).UnderWay
            : null;
        // The icon from StageIcons with the room's own wait, so a room waiting for a delivery and one
        // missing material, both Waiting by standing, each show the icon its card shows.
        var (status, color, _) = Conditions.Standing(condition, underWay);
        var stage = StageIcons.For(condition, underWay, executor.Room);
        Row("STATUS", status, color, null, new IconRef(stage.Domain, stage.Name));

        // A pad runs no schematic and is never queued work, so a factory's SETUP, RUN and QUEUE would
        // read UNCONFIGURED, a dash and NOTHING QUEUED for ever. What a pad has is its hold, the
        // cargo a trip lands, and its controls, which say where its craft is.
        if (executor.Type == FacilityType.MissionDock)
        {
            Power(executor);
            Heading("PAD HOLD", new IconRef("facility", "storage"));
            Contents(snapshot, executor.LocalStorage, presentOnly: true);

            if (_padControls is not null)
            {
                _showPad = true;
                _padControls.Refresh(snapshot, executor.Id);
            }

            return;
        }

        // The output's icon beside the recipe in words: the card draws the recipe in icons alone, and
        // this is where the player learns which icon is which.
        Row("SETUP", Conditions.Setup(condition), ShellPalette.TextPrimary, null,
            condition.Setup is { } setup && ShellContent.Catalog.Schematics.TryGet(setup, out var made)
                ? new IconRef("item", made.Output.Item.Value)
                : null);
        Power(executor);

        if (condition.Standing == ExecutorStanding.ChangingOver)
        {
            var elapsed = condition.ChangeoverTicksTotal - condition.ChangeoverTicksRemaining;
            Row(
                "CHANGEOVER",
                $"{elapsed} / {condition.ChangeoverTicksTotal} ticks",
                ShellPalette.StateWarn,
                ShellMath.Fill(elapsed, condition.ChangeoverTicksTotal),
                new IconRef("status", "time"));
        }

        // Zero total means no run in progress, so the bar renders empty rather than dividing.
        var done = executor.RunTicksTotal - executor.RunTicksRemaining;
        Row(
            "RUN",
            executor.RunTicksTotal == 0 ? "—" : $"{done} / {executor.RunTicksTotal} ticks",
            ShellPalette.TextPrimary,
            ShellMath.Fill(done, executor.RunTicksTotal),
            new IconRef("status", "time"));

        // What the run will deposit (U2): its inputs are already consumed, so until it lands this
        // is the one place that material is anywhere at all.
        if (executor.RunOutput is { } output)
        {
            Row(
                "OUTPUT",
                $"{Labels.Item(output.Item)} {Labels.Quantity(output.Item, output.Quantity)}",
                ShellPalette.TextPrimary,
                null,
                new IconRef("item", output.Item.Value));
        }

        // A room's work is its program and its jobs, which are in no queue (room programs spec, Decision
        // 2): the room's controls show them, and its storage follows under them.
        if (executor.Room is not null && _roomControls is not null
            && RoomReport.For(snapshot, ShellContent.Catalog, executor.Id) is { } report)
        {
            _showRoom = true;
            _showMake = _makeControls?.Refresh(snapshot, executor) ?? false;
            _roomControls.Refresh(snapshot, executor.Id, report);
            Split();
            Heading("LOCAL STORAGE", new IconRef("facility", "storage"));
            Contents(snapshot, executor.LocalStorage);
            return;
        }

        // A facility that is no room (the extractor, whose standing run is all it does) has its RUN and
        // OUTPUT above, and nothing else to list. The old rules' QUEUE of tasks was read here, by plan
        // and priority, until they went (room programs plan, Task 12).
        Heading("LOCAL STORAGE", new IconRef("facility", "storage"));
        Contents(snapshot, executor.LocalStorage);
    }

    /// <summary>A facility's standing draw, the one row a pad and a factory share past STATUS.</summary>
    private void Power(ExecutorState executor) =>
        Row(
            "POWER",
            $"{Units.Format(executor.PowerDraw)} MW",
            ShellPalette.TextPrimary,
            null,
            new IconRef("status", "energy"));

    private void Transport(WorldSnapshot snapshot, string id)
    {
        var line = snapshot.Transports.FirstOrDefault(t => t.Id.Value == id);
        if (line is null)
        {
            Gone(id);
            return;
        }

        Head(line.Label, "TRANSPORT LINE", new IconRef("control", "chevron_right"));

        var (status, color) = Status(line.Status, line.BlockReason);
        Row("STATUS", status, color, null, new IconRef("status", Glyph(line.Status)));
        Row(
            "ROUTE",
            $"{line.From} → {line.To} · {line.LengthTicks}T",
            ShellPalette.TextPrimary,
            null,
            new IconRef("control", "chevron_right"));

        // What is actually on the belt, which is not the same as what the current haul is for: a
        // line takes the next transfer on as soon as the last one is aboard, so two items can be
        // travelling at once. An empty belt still says CARRYING NOTHING and gets no item glyph —
        // an icon there would name a cargo the line is not carrying.
        var carrying = line.Cargo.Count switch
        {
            0 => "NOTHING",
            1 => $"{Labels.Item(line.Cargo[0].Id)} {Labels.Quantity(line.Cargo[0].Id, line.Cargo[0].Amount)}",
            _ => $"{line.Cargo.Count} ITEMS",
        };

        // A line can carry two items at once, and a total of a bot and a tonne of ore has no unit.
        // So the three readings below use the one item's unit when exactly one is aboard, and
        // otherwise say only what has no unit to get wrong: the belt's fill as a percentage, and the
        // flow as a bare number. A summed figure with a unit borrowed from one of the two would be a
        // false reading, not a rounded one.
        var single = line.Cargo.Count == 1 ? line.Cargo[0].Id : (ItemId?)null;
        string Flow(long amount) =>
            single is { } only ? Labels.Quantity(only, amount) : Units.FormatCompact(amount);

        Row(
            "CARRYING",
            carrying,
            ShellPalette.TextPrimary,
            null,
            line.Cargo.Count == 1 ? new IconRef("item", line.Cargo[0].Id.Value) : null);

        // The reading the issue asks for, and the one that stays put when a line freezes: how much
        // of the belt is in flight. Capacity is derived — one tick of throughput per tick of
        // length — so it is shown rather than left for the player to multiply out.
        Row(
            "IN FLIGHT",
            single is { } carried
                ? $"{Labels.Quantity(carried, line.Cargo.Sum(c => c.Amount))} / {Labels.Quantity(carried, line.Capacity)}"
                : Units.FormatPermille(line.CargoFillPermille),
            ShellPalette.TextPrimary,
            line.CargoFillPermille / 1000f,
            new IconRef("status", "queue"));

        Row(
            "POWER",
            $"{Units.Format(line.PowerDraw)} MW",
            ShellPalette.TextPrimary,
            null,
            new IconRef("status", "energy"));

        // Two readings, because a belt makes them differ: a line whose source has run dry is still
        // delivering, and one that has just started is loading without having arrived.
        Row(
            "LOADED",
            $"{Flow(line.LoadedLastTick)} / {Flow(line.ThroughputPerTick)}",
            ShellPalette.TextPrimary,
            ShellMath.Fill(line.LoadedLastTick, line.ThroughputPerTick),
            new IconRef("status", "rate"));
        Row(
            "DELIVERED",
            $"{Flow(line.DeliveredLastTick)} / {Flow(line.ThroughputPerTick)}",
            ShellPalette.TextPrimary,
            ShellMath.Fill(line.DeliveredLastTick, line.ThroughputPerTick),
            new IconRef("status", "rate"));

        Heading("QUEUE", new IconRef("status", "queue"));
        var queued = snapshot.Tasks.Where(t => t.Action is Transfer).Where(t => t.Executor == line.Id).ToList();
        if (queued.Count == 0)
        {
            Row("—", "NOTHING QUEUED", ShellPalette.TextFaint);
        }

        foreach (var task in queued)
        {
            var (state, stateColor) = TaskState(task.State, task.LastReason);
            var transfer = (Transfer)task.Action;

            // Arrived over picked up. A haul entirely aboard has moved nothing yet, and one
            // figure alone would either hide the progress or overstate it.
            var moved = transfer.Quantity is { } requested
                ? $"{Labels.Quantity(transfer.Item, task.MovedQuantity)}+{Labels.Quantity(transfer.Item, task.LoadedQuantity - task.MovedQuantity)}/{Labels.Quantity(transfer.Item, requested)}"
                : $"{Labels.Quantity(transfer.Item, task.MovedQuantity)} · STANDING";

            Row($"{transfer.Item} {moved}", state, stateColor, null, new IconRef("item", transfer.Item.Value));
        }
    }

    private void Storage(WorldSnapshot snapshot, string id)
    {
        var storage = snapshot.Storages.FirstOrDefault(s => s.Id.Value == id);
        if (storage is null)
        {
            Gone(id);
            return;
        }

        Head(storage.Label, "STORAGE", new IconRef("facility", "storage"));
        Row(
            "FILL",
            $"{Units.FormatPermille(storage.FillPermille)} OF ONE HOLD",
            ShellPalette.TextPrimary,
            ShellMath.Fill(storage.FillPermille, StorageArchetype.FullHold),
            new IconRef("status", "capacity"));

        Heading("CONTENTS", new IconRef("status", "queue"));
        Contents(snapshot, storage.Id);

        // Only the main hold ejects (EjectStock withdraws from it alone), any item it has.
        if (storage.Id == snapshot.Hold && _ejectControls is not null)
        {
            _showEject = true;
            _ejectControls.Refresh(storage);
            Split();
        }

        Elsewhere(snapshot, storage);
    }

    /// <summary>
    /// For each item this storage lists, how much of it is anywhere else aboard (U2, over
    /// <see cref="StockLocations.For"/>): in other storages, on belts and in runs. Summed by kind
    /// of place rather than listed place by place, which on the main hold would be a row per item
    /// per buffer; each storage it names can be selected for its own breakdown.
    /// </summary>
    private void Elsewhere(WorldSnapshot snapshot, StorageState storage)
    {
        var rows = new List<(ItemId Item, string Text)>();
        foreach (var item in storage.Items)
        {
            var places = StockLocations.For(snapshot, item.Id).Where(p => p.Storage != storage.Id).ToList();
            if (places.Count == 0)
            {
                continue;
            }

            var parts = new List<string>();
            foreach (var (place, word) in new[]
                     {
                         (StockPlace.Storage, "STORED"), (StockPlace.Belt, "ON BELTS"), (StockPlace.Run, "IN RUNS"),
                     })
            {
                var amount = places.Where(p => p.Place == place).Sum(p => p.Amount);
                if (amount > 0)
                {
                    parts.Add($"{word} {Labels.Quantity(item.Id, amount)}");
                }
            }

            rows.Add((item.Id, string.Join(" · ", parts)));
        }

        if (rows.Count == 0)
        {
            return;
        }

        Heading("ELSEWHERE ABOARD", new IconRef("facility", "storage"));
        foreach (var (item, text) in rows)
        {
            Row(Labels.Item(item), text, ShellPalette.TextDim, null, new IconRef("item", item.Value));
        }
    }

    private void Power(WorldSnapshot snapshot)
    {
        // Deliberately a subset of the Energy Budget panel, which keeps the per-consumer
        // breakdown. Two panels showing the same list would be one panel too many.
        var energy = snapshot.Energy;

        Head("Power", "ENERGY POOL", new IconRef("facility", "power"));
        Row(
            "CAPACITY",
            $"{Units.Format(energy.Capacity)} MW",
            ShellPalette.TextPrimary,
            null,
            new IconRef("status", "capacity"));
        Row(
            "DRAW",
            $"{Units.Format(energy.Draw)} MW",
            ShellPalette.StateWarn,
            ShellMath.Fill(energy.Draw, energy.Capacity),
            new IconRef("status", "energy"));
        Row(
            "RESERVE",
            $"{Units.Format(energy.Reserve)} MW",
            ShellPalette.StateWarn,
            null,
            new IconRef("status", "durability"));
        Row(
            "CAP HITS",
            energy.CapHits.ToString(),
            energy.CapHits > 0 ? ShellPalette.StateFault : ShellPalette.TextFaint,
            null,
            new IconRef("status", "alert"));
        Row(
            "STARVED",
            energy.StarvedTicks.ToString(),
            energy.StarvedTicks > 0 ? ShellPalette.StateFault : ShellPalette.TextFaint,
            null,
            new IconRef("status", "alert"));
    }

    /// <summary>
    /// A storage's items, one row each with its fill. With <paramref name="presentOnly"/>, only what
    /// is there or held there, and EMPTY when nothing is: a pad's hold is listed against every item in
    /// the catalog, and fourteen rows at nothing, bots among them though a pad's hold can take none,
    /// buried the one line a returning craft adds.
    /// </summary>
    private void Contents(WorldSnapshot snapshot, StorageId id, bool presentOnly = false)
    {
        var storage = snapshot.Storages.FirstOrDefault(s => s.Id == id);
        if (storage is null)
        {
            Row("—", "NO SUCH STORAGE", ShellPalette.StateFault);
            return;
        }

        var items = presentOnly
            ? storage.Items.Where(item => item.Amount > 0 || item.Held > 0).ToList()
            : storage.Items.ToList();
        if (items.Count == 0)
        {
            Row("—", "EMPTY", ShellPalette.TextFaint);
        }

        foreach (var item in items)
        {
            // The held part is said beside the amount (U2), because it is the part nothing else can
            // take or eject; the HELD list under the contents says who holds it.
            var held = item.Held > 0 ? $" · {Labels.Quantity(item.Id, item.Held)} HELD" : string.Empty;
            Row(
                Labels.Item(item.Id),
                $"{Labels.Quantity(item.Id, item.Amount)} / {Labels.Quantity(item.Id, item.Capacity)}{held}",
                item.Amount > 0 ? ShellPalette.TextPrimary : ShellPalette.TextFaint,
                ShellMath.Fill(item.Amount, item.Capacity),
                new IconRef("item", item.Id.Value));
        }

        Held(snapshot, id);
        Incoming(snapshot, id);
    }

    /// <summary>
    /// Who holds what here, as <see cref="HeldStock"/> lists it: a room's call or a delivery to a slot.
    /// Per item it sums to the HELD figure beside the amount above it, which once counted calls while
    /// this list named the old plans' claims alone (task 11 addendum, item 11).
    /// </summary>
    private void Held(WorldSnapshot snapshot, StorageId id)
    {
        var held = HeldStock.For(snapshot, ShellContent.Catalog, id);
        if (held.Count == 0)
        {
            return;
        }

        Heading("HELD", new IconRef("status", "durability"));
        foreach (var row in held)
        {
            Row(
                Labels.Item(row.Item),
                $"{Labels.Quantity(row.Item, row.Amount)} · {row.For}",
                ShellPalette.TextPrimary,
                null,
                new IconRef("item", row.Item.Value));
        }
    }

    /// <summary>
    /// What is on its way here (U2): belt cargo bound for this storage, then runs that will deposit
    /// into it, read off <see cref="StockLocations.BoundFor"/> so the inspector and anything else
    /// asking cannot disagree about what counts as coming.
    /// </summary>
    private void Incoming(WorldSnapshot snapshot, StorageId id)
    {
        var incoming = StockLocations.BoundFor(snapshot, id);
        if (incoming.Count == 0)
        {
            return;
        }

        Heading("INCOMING", new IconRef("control", "chevron_right"));
        foreach (var arriving in incoming)
        {
            var from = arriving.Place == StockPlace.Belt
                ? snapshot.Transports.FirstOrDefault(t => t.Id == arriving.From)?.Label
                : snapshot.Executors.FirstOrDefault(e => e.Id == arriving.From)?.Label;
            var how = arriving.Place == StockPlace.Belt ? "ON BELT" : "IN RUN";
            Row(
                from ?? arriving.From.Value,
                $"{Labels.Item(arriving.Item)} {Labels.Quantity(arriving.Item, arriving.Amount)} · {how}",
                ShellPalette.TextPrimary,
                null,
                new IconRef("item", arriving.Item.Value));
        }
    }

    /// <summary>
    /// The quote's rows. Cost is what leaves the hold, and for what reactors make, all of it and where it
    /// comes from: storage's share alone read as the price of a build that needs far more. A shortage reads as a wait, because it never
    /// blocks placing, and a warning as a note, because the order would be placed and might never
    /// deliver. What blocks is named in the fault colour.
    /// </summary>
    private void Quote(WorldSnapshot snapshot, BuildQuote quote)
    {
        if (quote.MadeAt is { } at)
        {
            var label = snapshot.Executors.FirstOrDefault(e => e.Id == at)?.Label ?? at.Value;
            Row("MADE AT", label.ToUpperInvariant(), ShellPalette.TextPrimary, null, new IconRef("status", "active"));
        }

        var held = quote.FromHold.Where(c => quote.Raws.All(r => r.Item != c.Item)).ToList();
        for (var i = 0; i < held.Count; i++)
        {
            var cost = held[i];
            Row(i == 0 ? "COST" : string.Empty, $"{Labels.Quantity(cost.Item, cost.Quantity)} {Labels.Item(cost.Item)}",
                ShellPalette.TextPrimary, null, new IconRef("item", cost.Item.Value));
        }

        foreach (var ((raw, words), i) in quote.Raws.Zip(quote.RawWords).Select((r, i) => (r, i)))
        {
            Row(i == 0 && held.Count == 0 ? "COST" : string.Empty,
                $"{Labels.Quantity(raw.Item, raw.Needed)} {Labels.Item(raw.Item)} · {words}",
                raw.Source is RawSource.MineOrWait or RawSource.MineOnly ? ShellPalette.StateWarn : ShellPalette.TextPrimary,
                null, new IconRef("item", raw.Item.Value));
        }

        foreach (var shortage in quote.Short)
        {
            Row("SHORT", $"WILL WAIT FOR {Labels.Quantity(shortage.Item, shortage.Quantity)} {Labels.Item(shortage.Item)}",
                ShellPalette.StateWarn, null, new IconRef("item", shortage.Item.Value));
        }

        // An order plan's warnings and refusal, in the kernel's words (WaitText.Warnings, ruling R26).
        foreach (var note in quote.Notes)
        {
            Row("NOTE", note, ShellPalette.StateWarn);
        }

        if (quote.Refusal is { } refusal)
        {
            Row("REFUSED", refusal, ShellPalette.StateFault, null, new IconRef("status", "blocked"));
        }

        Row("EST", Units.FormatSimTime(quote.EstimatedTicks), ShellPalette.TextPrimary, null,
            new IconRef("status", "time"));
    }

    /// <summary>
    /// The first press arms; the second plans the order afresh and places it, so anything ordered
    /// or built since the quote is accounted for. A refusal is shown in the kernel's words and
    /// disarms. Acceptance needs no words: the engine rebuilt its snapshot inside the command, so the
    /// next frame shows the slot QUEUED and its order's card in the button's place, paused or not.
    /// </summary>
    private void OnBuildPressed(ConstructionOrder order)
    {
        if (Confirms(_buildGate))
        {
            ShowRefusal(PlaceOrder(order.Request));
        }
    }

    /// <summary>Whether this press of the action is its second, drawing the row for either answer at once,
    /// because a paused game delivers no snapshot to draw it from.</summary>
    private bool Confirms(ConfirmGate gate)
    {
        var confirmed = gate.Press();
        _action.SetArmed(!confirmed);
        return confirmed;
    }

    /// <summary>
    /// Plans <paramref name="request"/> against the world now and places it: BUILD's second press and a
    /// preparing space's ORDER. Answers the refusal in the kernel's words, the planner's or the one placing
    /// met, or null once placed.
    /// </summary>
    private string? PlaceOrder(OrderRequest request)
    {
        if (_context is null)
        {
            return null;
        }

        var plan = _context.PlanOrder(request);
        if (plan.Refusal is { } refused)
        {
            return $"REFUSED: {refused}";
        }

        return _context.Actions.Execute(new Core.Simulation.PlaceOrder(plan)) is CommandRefused placing
            ? Labels.Refusal(placing)
            : null;
    }

    /// <summary>
    /// Records a pressed action's refusal, or clears it, and shows it at once rather than on the
    /// next delivery: a refused command changes nothing, so no new snapshot comes to show it.
    /// </summary>
    private void ShowRefusal(string? refusal)
    {
        _refusal = refusal;
        _actionFeedback.Text = refusal ?? string.Empty;
        _actionFeedback.Visible = refusal is not null;
    }

    /// <summary>
    /// The selected thing is not in this snapshot. Said plainly rather than falling back to an
    /// empty state, which would read as "nothing is selected" and be a different, wrong answer.
    /// </summary>
    private void Gone(string id)
    {
        Head(id.ToUpperInvariant(), string.Empty, new IconRef("status", "blocked"));
        Row(
            "STATUS",
            "NO LONGER PRESENT",
            ShellPalette.StateFault,
            null,
            new IconRef("status", "blocked"));
    }

    /// <summary>
    /// A transport line's status. A production facility reads <see cref="ExecutorCondition"/>
    /// instead (U3); a line needs no such projection, because the engine already sets its blocked
    /// status only for cargo it cannot put down.
    /// </summary>
    private static (string Text, Color Color) Status(ExecutorStatus status, PostponeReason? reason) =>
        status switch
        {
            ExecutorStatus.RunningTask => ("Production", ShellPalette.StateOk),
            ExecutorStatus.SwitchingOver => ("Reconfiguration", ShellPalette.StateWarn),
            ExecutorStatus.AllQueuedTasksBlocked =>
                ($"Blocked — {Conditions.Describe(reason)}", ShellPalette.StateFault),

            // Not a fault. A line with an empty belt is stopping nothing, whatever its queued
            // transfers are waiting on — and each of those says so on its own row below.
            ExecutorStatus.NothingToCarry => ("Nothing to carry", ShellPalette.TextDim),
            _ => ("Idle", ShellPalette.TextDim),
        };

    /// <summary>
    /// The status domain's name for a facility state. It sits beside <see cref="Status"/> rather
    /// than inside it because the two are read at different rates: the word and its colour change
    /// on the tick, the glyph only when the state itself does.
    /// </summary>
    private static string Glyph(ExecutorStatus status) => status switch
    {
        ExecutorStatus.RunningTask => "active",
        ExecutorStatus.SwitchingOver => "time",
        ExecutorStatus.AllQueuedTasksBlocked => "blocked",
        ExecutorStatus.NothingToCarry => "idle",
        _ => "idle",
    };

    private static (string Text, Color Color) TaskState(TaskState state, PostponeReason? reason) =>
        state switch
        {
            Core.Simulation.TaskState.Running => ("RUNNING", ShellPalette.StateOk),
            Core.Simulation.TaskState.Complete => ("COMPLETE", ShellPalette.TextDim),
            Core.Simulation.TaskState.Postponed =>
                ($"POSTPONED — {Conditions.Describe(reason)}", Conditions.Colour(reason)),
            _ => ("NOT STARTED", ShellPalette.TextFaint),
        };

    private void Head(string title, string subtitle, IconRef? icon)
    {
        _title.Text = title.ToUpperInvariant();
        _subtitle.Text = subtitle;

        if (icon is { } reference)
        {
            _icon.SetIcon(reference.Domain, reference.Name);
        }
        else
        {
            _icon.Clear();
        }
    }

    private void Row(string name, string value, bool prose = false) =>
        Row(name, value, ShellPalette.TextPrimary, prose: prose);

    /// <summary>Marks the lines so far as the rows above the persistent controls; the rest go under them.</summary>
    private void Split() => _splitAt = _lines.Count;

    private void Sync()
    {
        var split = _splitAt ?? _lines.Count;
        Sync(_rows, _lines.Take(split).ToList());
        Sync(_tail, _lines.Skip(split).ToList());
    }

    private static void Sync(VBoxContainer rows, IReadOnlyList<Line> lines)
    {
        while (rows.GetChildCount() < lines.Count)
        {
            rows.AddChild(new DetailRow());
        }

        while (rows.GetChildCount() > lines.Count)
        {
            var extra = rows.GetChild(rows.GetChildCount() - 1);
            rows.RemoveChild(extra);
            extra.QueueFree();
        }

        for (var i = 0; i < lines.Count; i++)
        {
            ((DetailRow)rows.GetChild(i)).Update(lines[i]);
        }
    }

    /// <summary>
    /// One rendered line, flattened from whichever kind of thing produced it. A line's value is a
    /// reading, drawn in <see cref="ShellTheme.Value"/>'s fixed-width face, unless
    /// <paramref name="IsProse"/> says it is a sentence.
    /// </summary>
    private readonly record struct Line(
        string Name, string Value, Color Color, float? Fill, bool IsHeading, IconRef? Icon, bool IsProse = false);

    private void Heading(string text, IconRef? icon = null) =>
        _lines.Add(new Line(text.ToUpperInvariant(), string.Empty, ShellPalette.TextFaint, null, true, icon));

    private void Row(
        string name, string value, Color color, float? fill = null, IconRef? icon = null, bool prose = false) =>
        _lines.Add(new Line(name.ToUpperInvariant(), value, color, fill, false, icon, prose));

    /// <summary>
    /// Which icon a line carries, if any. A pair rather than one <c>domain/name</c> string because
    /// that is what <see cref="IconSlot.SetIcon"/> takes, and splitting one back apart on every
    /// row of every snapshot would be work done purely to undo the joining.
    /// </summary>
    private readonly record struct IconRef(string Domain, string Name);

    /// <summary>
    /// A name, a value, and optionally a bar. One row type rather than three keeps the list sync
    /// above a single loop no matter what the selection is.
    /// </summary>
    private sealed partial class DetailRow : VBoxContainer
    {
        /// <summary>These bars are 4px, which is below the height a rounded fill is legible at.</summary>
        private const int BarHeight = 4;

        /// <summary>
        /// The widest a row's name may stand, in pixels, before it is cut with an ellipsis (its whole
        /// text in the tooltip). A name keeps its own width up to this and the value takes the rest,
        /// wrapping there; a 40-letter line's label as an INCOMING row's name once set the width of
        /// the whole panel (ShellRoot.InspectorWidth).
        /// </summary>
        private const int NameMaxWidth = 170;

        private IconSlot _icon = null!;
        private Label _name = null!;
        private Label _value = null!;
        private ProgressBar _bar = null!;
        private Color? _lastColor;
        private bool? _lastHeading;
        private bool? _lastProse;

        public override void _Ready()
        {
            AddThemeConstantOverride("separation", 0);

            var row = new HBoxContainer();
            row.AddThemeConstantOverride("separation", ShellPalette.SpaceSm);
            AddChild(row);

            // Always present, empty when the line has no icon: rows are recycled between
            // selections, and a slot that came and went would step every name in the list
            // sideways as the player clicked from one node to the next.
            _icon = new IconSlot(IconSlot.RowSize, ShellPalette.TextDim);
            row.AddChild(_icon);

            _name = new Label
            {
                TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis,
                MouseFilter = MouseFilterEnum.Pass,
            };
            _name.AddThemeFontSizeOverride("font_size", ShellPalette.FontMicro);
            row.AddChild(_name);

            // The value takes the rest of the row, right-aligned, and wraps there rather than asking
            // for more: the panel is a fixed width (ShellRoot.InspectorWidth), and a reading that
            // widened it moved the whole graph beside it. A label ignores the mouse, so the press on
            // a queue row still lands on the row.
            _value = new Label
            {
                AutowrapMode = TextServer.AutowrapMode.WordSmart,
                HorizontalAlignment = HorizontalAlignment.Right,
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
            };
            _value.AddThemeFontSizeOverride("font_size", ShellPalette.FontMicro);
            row.AddChild(_value);

            _bar = new ProgressBar
            {
                MinValue = 0,
                MaxValue = 1,
                ShowPercentage = false,
                CustomMinimumSize = new Vector2(0, BarHeight),
                MouseFilter = MouseFilterEnum.Ignore,
            };
            _bar.AddThemeStyleboxOverride("background", ShellTheme.MeterTrough(BarHeight));
            AddChild(_bar);
        }

        public void Update(Line line)
        {
            MouseFilter = MouseFilterEnum.Pass;
            if (_name.Text != line.Name)
            {
                _name.Text = line.Name;
                Cap(_name);
            }

            _value.Text = line.Value;

            // Rows are recycled between selections, so the face is set from the line each time,
            // and only when it changes, like the colour below.
            if (_lastProse != line.IsProse)
            {
                _lastProse = line.IsProse;
                _value.ThemeTypeVariation = line.IsProse ? ShellTheme.Prose : ShellTheme.Value;
            }

            if (line.Icon is { } reference)
            {
                _icon.SetIcon(reference.Domain, reference.Name);
            }
            else
            {
                _icon.Clear();
            }

            _bar.Visible = line.Fill.HasValue;
            if (line.Fill is { } fill)
            {
                _bar.Value = fill;
            }

            // Text dedupes internally; the theme overrides do not, so they are skipped whenever
            // nothing about the row's colour or kind has actually changed.
            if (_lastColor != line.Color || _lastHeading != line.IsHeading)
            {
                _lastColor = line.Color;
                _lastHeading = line.IsHeading;
                _name.AddThemeColorOverride(
                    "font_color", line.IsHeading ? ShellPalette.TextFaint : ShellPalette.TextDim);
                _value.AddThemeColorOverride("font_color", line.Color);
                _bar.AddThemeStyleboxOverride("fill", ShellTheme.MeterFill(line.Color, BarHeight));

                // The glyph takes the row's own colour, so a blocked line reads as blocked from
                // its icon as well as from the word and the bar beside it.
                _icon.SetTint(line.IsHeading ? ShellPalette.TextFaint : line.Color);
            }
        }

        /// <summary>
        /// A trimmed label asks for no width of its own, so the name is given its text's width up to
        /// <see cref="NameMaxWidth"/>, and the tooltip carries the whole of it once it is cut.
        /// </summary>
        private static void Cap(Label name)
        {
            var width = name.GetThemeFont("font")
                .GetStringSize(name.Text, HorizontalAlignment.Left, -1, name.GetThemeFontSize("font_size")).X;
            name.CustomMinimumSize = new Vector2(Mathf.Ceil(Mathf.Min(width, NameMaxWidth)), 0);
            name.TooltipText = width > NameMaxWidth ? name.Text : string.Empty;
        }
    }
}
