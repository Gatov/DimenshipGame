using System;
using System.Collections.Generic;
using System.Linq;
using Dimenship.Core.Orders;
using Dimenship.Core.Presentation;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.ShellModel;
using Godot;

namespace Dimenship.Ui;

/// <summary>What an order's card shows while it is closed.</summary>
public enum OrderCardRest
{
    /// <summary>A facility's queue: the order's unfinished jobs there.</summary>
    Jobs,

    /// <summary>The whole list, with nothing selected: what the order is doing.</summary>
    Status,

    /// <summary>A slot, whose one order is what the panel is about: it is never closed.</summary>
    AlwaysOpen,
}

/// <summary>
/// A list of orders as cards (<c>docs/superpowers/specs/2026-12-22-facility-queues-design.md</c>, Decisions 3 to
/// 5): the one control for ranking, holding and cancelling, used by a facility's queue, by an unbuilt slot, and by
/// the inspector with nothing selected. Three lists drawn three ways would one day cancel by three rules.
/// <para>
/// A closed card is a reading. Pressed, it opens with every job, its facility, and the commands; one is open at a
/// time, because a list of open cards shows two orders on a 1080-line screen. Cards are recycled by order id, so a
/// button under the cursor survives a tick. The words are <see cref="OrderList"/>'s and where a move lands is
/// <see cref="OrderMoves"/>'; this lays them out and sends the commands.
/// </para>
/// <para>
/// The head is not a <see cref="Button"/>: the rehearsal finds a button by how its text starts
/// (<c>PresenterHands.Button</c>), and an order's name would one day answer for a command.
/// </para>
/// </summary>
public sealed partial class OrderCards : VBoxContainer
{
    private readonly ShellContext _context;
    private readonly OrderCardRest _rest;
    private readonly Label _refusal;
    private readonly VBoxContainer _list;
    private readonly Dictionary<OrderId, Card> _cards = new();

    /// <summary>
    /// The CANCEL ORDER armed, for its order and whether cancelling it scraps a run: a change of either
    /// disarms, so the second press never costs what the first did not say.
    /// </summary>
    private readonly SubjectGate<(OrderId Order, bool Scraps)> _cancelGate = new();

    private OrderId? _open;

    // The last refresh, for a press to redraw from: opening a card or arming its cancel changes no snapshot.
    private WorldSnapshot? _snapshot;
    private IReadOnlyList<OrderRow> _rows = Array.Empty<OrderRow>();
    private IReadOnlyList<OrderRow> _among = Array.Empty<OrderRow>();
    private ExecutorId? _facility;
    private OrderId? _outlined;

    public OrderCards(ShellContext context, OrderCardRest rest)
    {
        _context = context;
        _rest = rest;
        AddThemeConstantOverride("separation", ShellPalette.SpaceSm);

        _refusal = ShellTheme.Text(string.Empty, ShellTheme.Prose);
        _refusal.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _refusal.AddThemeFontSizeOverride("font_size", ShellPalette.FontMicro);
        _refusal.AddThemeColorOverride("font_color", ShellPalette.StateFault);
        _refusal.Visible = false;
        AddChild(_refusal);

        _list = new VBoxContainer();
        _list.AddThemeConstantOverride("separation", ShellPalette.SpaceSm);
        AddChild(_list);
    }

    /// <summary>Brings the cards in line with <paramref name="rows"/>, in their order.</summary>
    /// <param name="among">
    /// The list UP and DOWN trade places in: <paramref name="rows"/> itself, or the vessel's whole ranking for a
    /// slot, whose one card has no neighbour to pass.
    /// </param>
    /// <param name="facility">Whose jobs a closed card lists, with <see cref="OrderCardRest.Jobs"/>.</param>
    /// <param name="outlined">The order just placed, so the player sees where the press went.</param>
    public void Refresh(
        WorldSnapshot snapshot,
        IReadOnlyList<OrderRow> rows,
        IReadOnlyList<OrderRow> among,
        ExecutorId? facility = null,
        OrderId? outlined = null)
    {
        _snapshot = snapshot;
        _rows = rows;
        _among = among;
        _facility = facility;
        _outlined = outlined;
        Redraw();
    }

    /// <summary>
    /// Closes the open card, disarms its cancel and forgets the last refusal: the selection changed, or the list was
    /// hidden. A CANCEL ORDER left armed would cancel on one press when the player came back to it.
    /// </summary>
    public void Reset()
    {
        _open = null;
        _cancelGate.Disarm();
        _refusal.Visible = false;
    }

    private void Redraw()
    {
        if (_snapshot is not { } snapshot)
        {
            return;
        }

        var live = _rows.Select(r => r.Id).ToHashSet();
        foreach (var gone in _cards.Keys.Where(id => !live.Contains(id)).ToList())
        {
            _cards[gone].Root.QueueFree();
            _list.RemoveChild(_cards[gone].Root);
            _cards.Remove(gone);
        }

        // An order that left the list takes its open card with it: the next one slides up closed, under a
        // pointer that may be about to press again.
        if (_open is { } open && !live.Contains(open))
        {
            _open = null;
        }

        // The armed CANCEL follows what its second press would do: gone with its order, and disarmed when
        // the order's Scrap warning would change.
        if (_cancelGate.ArmedFor(out var armed))
        {
            if (!live.Contains(armed.Order))
            {
                _cancelGate.Disarm();
            }
            else
            {
                _cancelGate.See(Subject(snapshot, armed.Order));
            }
        }

        for (var i = 0; i < _rows.Count; i++)
        {
            var row = _rows[i];
            if (!_cards.TryGetValue(row.Id, out var card))
            {
                card = NewCard(row.Id);
                _cards[row.Id] = card;
                _list.AddChild(card.Root);
            }

            _list.MoveChild(card.Root, i);
            Fill(card, row, snapshot);
        }
    }

    private static (OrderId Order, bool Scraps) Subject(WorldSnapshot snapshot, OrderId order) =>
        (order, OrderList.CancelScrapsARun(snapshot, ShellContent.Catalog, order));

    private Card NewCard(OrderId id)
    {
        var root = new PanelContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        var body = new VBoxContainer();
        body.AddThemeConstantOverride("separation", ShellPalette.SpaceXs);
        root.AddChild(body);

        var head = new HBoxContainer();
        head.AddThemeConstantOverride("separation", ShellPalette.SpaceSm);
        body.AddChild(head);

        // The place in a label of its own and first, because a long name is cut at its end and the place is
        // what an UP changes.
        var place = new Label { ThemeTypeVariation = ShellTheme.Value };
        head.AddChild(place);

        // It passes the mouse on: it has to have it for its tooltip, and the head has to have the press.
        var name = new Label
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis,
            ClipText = true,
            ThemeTypeVariation = ShellTheme.Strong,
            MouseFilter = MouseFilterEnum.Pass,
        };
        head.AddChild(name);

        var progress = new Label { ThemeTypeVariation = ShellTheme.Value };
        head.AddChild(progress);

        var held = ShellTheme.Text("HELD", ShellTheme.Caption);
        head.AddChild(held);

        var chevron = new IconSlot(IconSlot.RowSize, ShellPalette.TextDim) { Visible = _rest != OrderCardRest.AlwaysOpen };
        head.AddChild(chevron);

        var about = ShellTheme.Text(string.Empty, ShellTheme.Caption);
        about.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        body.AddChild(about);

        var jobs = new VBoxContainer();
        jobs.AddThemeConstantOverride("separation", 0);
        body.AddChild(jobs);

        // The cancel under the three and not beside them: four in one row ask for more than the panel's width.
        var moves = new HBoxContainer();
        moves.AddThemeConstantOverride("separation", ShellPalette.SpaceXs);
        body.AddChild(moves);

        var card = new Card(id, root, place, name, progress, held, chevron, about, jobs, moves,
            Small("UP"), Small("DOWN"), Small("HOLD"), new ConfirmRow());
        moves.AddChild(card.Up);
        moves.AddChild(card.Down);
        moves.AddChild(card.Hold);
        body.AddChild(card.Cancel);

        if (_rest != OrderCardRest.AlwaysOpen)
        {
            head.MouseDefaultCursorShape = CursorShape.PointingHand;
            head.GuiInput += @event =>
            {
                if (@event is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left })
                {
                    head.AcceptEvent();
                    Toggle(id);
                }
            };
        }

        card.Up.Pressed += () => Rank(id, -1);
        card.Down.Pressed += () => Rank(id, +1);
        card.Hold.Pressed += () => Issue(card.IsHeld ? new ReleaseOrder(id) : new HoldOrder(id));
        card.Cancel.Pressed += () => PressCancel(id);
        card.Cancel.BackPressed += () =>
        {
            _cancelGate.Disarm();
            Redraw();
        };
        return card;
    }

    private static Button Small(string text)
    {
        var button = new Button { Text = text, FocusMode = FocusModeEnum.None };
        ShellTheme.ApplyGlass(button);
        return button;
    }

    private void Toggle(OrderId id)
    {
        _open = _open == id ? null : id;
        _cancelGate.Disarm();
        Redraw();
    }

    private void Fill(Card card, OrderRow row, WorldSnapshot snapshot)
    {
        var open = _rest == OrderCardRest.AlwaysOpen || _open == row.Id;
        var status = open || _rest == OrderCardRest.Status;

        card.IsHeld = row.Held;
        card.Place.Text = $"#{row.Place + 1}";
        card.Name.Text = Labels.Plural(row.Goal.Item).ToUpperInvariant();
        card.Name.TooltipText = card.Name.Text;
        card.Progress.Text = $"{Labels.ShortQuantity(row.Goal.Item, row.Done)} / {Labels.ShortQuantity(row.Goal.Item, row.Goal.Quantity)}";
        card.Held.Visible = row.Held && !status;
        card.Chevron.SetIcon("control", open ? "chevron_up" : "chevron_down");
        card.Root.AddThemeStyleboxOverride("panel", ShellTheme.Block(ShellPalette.BgGlass, highlighted: row.Id == _outlined));

        card.About.Text = string.Join(" · ", new[]
        {
            row.Slot is { } slot ? $"FOR {slot.ToUpperInvariant()}" : null,
            status ? row.Status : null,
        }.OfType<string>());
        card.About.Visible = card.About.Text.Length > 0;
        card.About.AddThemeColorOverride("font_color", status ? StatusColour(row) : ShellPalette.TextDim);

        FillJobs(card.Jobs, open
            ? row.Jobs.Select(j => (j, (string?)j.RoomLabel)).ToList()
            : _rest == OrderCardRest.Jobs
                ? row.Jobs.Where(j => j.Room == _facility && j.Made < j.Runs).Select(j => (j, (string?)null)).ToList()
                : Array.Empty<(OrderJobRow, string?)>());

        var armed = _cancelGate.ArmedFor(out var subject) && subject.Order == row.Id;
        card.Moves.Visible = open && !armed;
        card.Up.Disabled = OrderMoves.Past(_among, row.Id, -1) is null;
        card.Down.Disabled = OrderMoves.Past(_among, row.Id, +1) is null;
        card.Hold.Text = row.Held ? "RELEASE" : "HOLD";
        card.Cancel.Visible = open;
        card.Cancel.Refresh(
            "CANCEL ORDER",
            "CONFIRM CANCEL",
            armed,
            cost: armed ? OrderList.CancelCost(snapshot, ShellContent.Catalog, row.Id) : null,
            resting: CommandLook.Secondary);
    }

    /// <summary>
    /// Jobs, one line each: what is made and, on an open card, in which facility; how many runs of how many, said
    /// as runs because the order's progress above counts goods; and <c>← NOW</c> on the one being worked on.
    /// The line wraps, since a facility's name cut short hides whether it is Alpha or Beta. The labels are
    /// reused while the count holds.
    /// </summary>
    private static void FillJobs(VBoxContainer body, IReadOnlyList<(OrderJobRow Job, string? Room)> jobs)
    {
        body.Visible = jobs.Count > 0;
        if (body.GetChildCount() != jobs.Count)
        {
            ShellTheme.Clear(body);
            foreach (var _ in jobs)
            {
                var line = new HBoxContainer();
                line.AddThemeConstantOverride("separation", ShellPalette.SpaceSm);
                line.AddChild(new Label
                {
                    SizeFlagsHorizontal = SizeFlags.ExpandFill,
                    AutowrapMode = TextServer.AutowrapMode.WordSmart,
                    ThemeTypeVariation = ShellTheme.Caption,
                    MouseFilter = MouseFilterEnum.Pass,
                });
                var runs = new Label { ThemeTypeVariation = ShellTheme.Value, SizeFlagsVertical = SizeFlags.ShrinkBegin };
                runs.AddThemeFontSizeOverride("font_size", ShellPalette.FontMicro);
                line.AddChild(runs);
                var now = ShellTheme.Text("← NOW", ShellTheme.Caption);
                now.SizeFlagsVertical = SizeFlags.ShrinkBegin;
                now.AddThemeColorOverride("font_color", ShellPalette.StateOk);
                line.AddChild(now);
                body.AddChild(line);
            }
        }

        for (var i = 0; i < jobs.Count; i++)
        {
            var (job, room) = jobs[i];
            var line = body.GetChild(i);
            var what = line.GetChild<Label>(0);
            what.Text = room is null ? Labels.Job(job.Schematic) : $"{Labels.Job(job.Schematic)} · {room.ToUpperInvariant()}";
            what.TooltipText = Labels.Recipe(job.Schematic);
            line.GetChild<Label>(1).Text = $"{job.Made}/{job.Runs} RUNS";
            line.GetChild<Label>(2).Visible = job.Now;
        }
    }

    /// <summary>Held reads as routine and waiting as a warning (UX-04's colour vocabulary); making and delivering are working.</summary>
    private static Color StatusColour(OrderRow row) =>
        row.Held ? ShellPalette.TextPrimary
        : row.Status.StartsWith("WAITING", StringComparison.Ordinal) ? ShellPalette.StateWarn
        : ShellPalette.StateOk;

    private void Rank(OrderId id, int by)
    {
        if (OrderMoves.Past(_among, id, by) is { } place)
        {
            Issue(new RankOrder(id, place));
        }
    }

    /// <summary>
    /// CANCEL ORDER arms on its first press, saying what the second will cost (<see cref="OrderList.CancelCost"/>),
    /// and cancels on the second, only if that cost is still what it said. It takes two presses even when it
    /// costs nothing: the card goes and the next one slides up under the pointer, so with one press a
    /// double-click would cancel two orders.
    /// </summary>
    private void PressCancel(OrderId id)
    {
        if (_snapshot is { } snapshot && _cancelGate.Press(Subject(snapshot, id)))
        {
            Issue(new CancelOrder(id));
            return;
        }

        Redraw();
    }

    /// <summary>
    /// Sends one command, and shows the kernel's refusal above the list until the next one. An accepted
    /// command's snapshot comes on the next frame, paused or not; the redraw here is for a refused one.
    /// </summary>
    private void Issue(Command command)
    {
        _cancelGate.Disarm();
        var refused = _context.Actions.Execute(command) as CommandRefused;
        _refusal.Visible = refused is not null;
        _refusal.Text = refused is null ? string.Empty : Labels.Refusal(refused);
        Redraw();
    }

    /// <summary>One order's card: its controls, kept while the order is listed.</summary>
    private sealed class Card(
        OrderId id, PanelContainer root, Label place, Label name, Label progress, Label held, IconSlot chevron,
        Label about, VBoxContainer jobs, Control moves, Button up, Button down, Button hold, ConfirmRow cancel)
    {
        public OrderId Id { get; } = id;
        public PanelContainer Root { get; } = root;
        public Label Place { get; } = place;
        public Label Name { get; } = name;
        public Label Progress { get; } = progress;
        public Label Held { get; } = held;
        public IconSlot Chevron { get; } = chevron;
        public Label About { get; } = about;
        public VBoxContainer Jobs { get; } = jobs;
        public Control Moves { get; } = moves;
        public Button Up { get; } = up;
        public Button Down { get; } = down;
        public Button Hold { get; } = hold;
        public ConfirmRow Cancel { get; } = cancel;
        public bool IsHeld { get; set; }
    }
}
