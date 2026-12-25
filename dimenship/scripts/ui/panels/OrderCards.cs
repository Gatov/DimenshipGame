using System;
using System.Collections.Generic;
using System.Linq;
using Dimenship.Core.Orders;
using Dimenship.Core.Presentation;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.ShellModel;
using Dimenship.ShellModel.Inspector;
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
/// button under the cursor survives a tick. In a facility's queue the tasks its program made stand between them, each a
/// reading with nothing to press (tasks book their material spec, Decision 7). The words are <see cref="OrderList"/>'s and where a move lands is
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
    private readonly Label? _none;
    private readonly VBoxContainer _list;
    private readonly Dictionary<OrderId, Card> _cards = new();
    private readonly List<ProgramTaskRow> _byProgram = new();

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
    private IReadOnlyList<QueueLine> _tasks = Array.Empty<QueueLine>();
    private ExecutorId? _facility;
    private OrderId? _outlined;

    /// <param name="none">What the list says with no order in it, or null for one that is hidden then.</param>
    public OrderCards(ShellContext context, OrderCardRest rest, string? none = null)
    {
        _context = context;
        _rest = rest;
        AddThemeConstantOverride("separation", ShellPalette.SpaceSm);

        _refusal = ShellTheme.RefusalLine();
        AddChild(_refusal);

        if (none is not null)
        {
            _none = ShellTheme.Text(none, ShellTheme.Note);
            _none.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            AddChild(_none);
        }

        _list = new VBoxContainer();
        _list.AddThemeConstantOverride("separation", ShellPalette.SpaceSm);
        AddChild(_list);
    }

    /// <summary>Brings the cards in line with <paramref name="rows"/>, in their order.</summary>
    /// <param name="facility">Whose jobs a closed card lists, with <see cref="OrderCardRest.Jobs"/>.</param>
    /// <param name="outlined">The order just placed, so the player sees where the press went.</param>
    /// <param name="among">
    /// The list UP and DOWN trade places in, when it is not <paramref name="rows"/>: the vessel's whole ranking for a
    /// slot, whose one card has no neighbour to pass.
    /// </param>
    /// <param name="tasks">
    /// A facility's queue, each of <paramref name="rows"/> in it and the tasks its program made in their places among them.
    /// None for a list of orders alone.
    /// </param>
    public void Refresh(
        WorldSnapshot snapshot,
        IReadOnlyList<OrderRow> rows,
        ExecutorId? facility = null,
        OrderId? outlined = null,
        IReadOnlyList<OrderRow>? among = null,
        IReadOnlyList<QueueLine>? tasks = null)
    {
        _snapshot = snapshot;
        _rows = rows;
        _among = among ?? rows;
        _tasks = tasks ?? Array.Empty<QueueLine>();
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

        // With no order left, the last refusal is about none of them, and the empty list's sentence stands alone.
        var made = _tasks.Where(t => t.Order is null).ToList();
        var any = _rows.Count > 0 || made.Count > 0;
        _list.Visible = any;
        _refusal.Visible &= _rows.Count > 0;
        if (_none is not null)
        {
            _none.Visible = !any;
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

        // The armed CANCEL follows what its second press would do: gone with its order, or once the order can no longer be
        // cancelled, and disarmed when the order's Scrap warning would change.
        if (_cancelGate.ArmedFor(out var armed))
        {
            if (_rows.All(r => r.Id != armed.Order || r.Locked is not null))
            {
                _cancelGate.Disarm();
            }
            else
            {
                _cancelGate.See(Subject(snapshot, armed.Order));
            }
        }

        foreach (var row in _rows)
        {
            if (!_cards.TryGetValue(row.Id, out var card))
            {
                card = NewCard(row.Id);
                _cards[row.Id] = card;
                _list.AddChild(card.Root);
            }

            Fill(card, row, snapshot);
        }

        while (_byProgram.Count > made.Count)
        {
            var last = _byProgram[^1];
            _byProgram.RemoveAt(_byProgram.Count - 1);
            _list.RemoveChild(last.Root);
            last.Root.QueueFree();
        }

        while (_byProgram.Count < made.Count)
        {
            var task = NewTask();
            _byProgram.Add(task);
            _list.AddChild(task.Root);
        }

        // In the order they get material. A list of orders alone has no tasks, and stands in the order it was given.
        var order = _tasks.Count > 0 ? _tasks : _rows.Select(r => new QueueLine(r.Id, string.Empty, string.Empty));
        var (at, next) = (0, 0);
        foreach (var line in order)
        {
            if (line.Order is null)
            {
                var task = _byProgram[next++];
                task.What.Text = line.What;
                task.Standing.Text = line.Standing;
                _list.MoveChild(task.Root, at++);
            }
            else if (_cards.TryGetValue(line.Order.Value, out var card))
            {
                _list.MoveChild(card.Root, at++);
            }
        }
    }

    /// <summary>
    /// A task a program made, set in from the cards so that it reads as part of the one under it. Two lines, because its name
    /// and what it lacks side by side ask for more than the panel's width. Labels and no <see cref="Button"/>, for the
    /// reason the head is none.
    /// </summary>
    private static ProgramTaskRow NewTask()
    {
        var root = new MarginContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        root.AddThemeConstantOverride("margin_left", ShellPalette.SpaceLg);
        var lines = new VBoxContainer();
        lines.AddThemeConstantOverride("separation", 0);
        root.AddChild(lines);

        var what = ShellTheme.Text(string.Empty, ShellTheme.Micro);
        what.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        lines.AddChild(what);
        var standing = ShellTheme.Text(string.Empty, ShellTheme.Caption);
        standing.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        lines.AddChild(standing);
        return new ProgramTaskRow(root, what, standing);
    }

    private (OrderId Order, bool Scraps) Subject(WorldSnapshot snapshot, OrderId order) =>
        (order, OrderList.CancelScrapsARun(snapshot, _context.Catalog, order));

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

        var jobs = RoomControls.Listing();
        body.AddChild(jobs);

        // The cancel under the three and not beside them: four in one row ask for more than the panel's width.
        var moves = new HBoxContainer();
        moves.AddThemeConstantOverride("separation", ShellPalette.SpaceXs);
        body.AddChild(moves);

        var card = new Card(root, place, name, progress, held, chevron, about, jobs, moves,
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
        card.Hold.Pressed += () => Issue(_rows.Any(r => r.Id == id && r.Held) ? new ReleaseOrder(id) : new HoldOrder(id));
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

        card.Place.Text = $"#{row.Place + 1}";
        // A refit's goal is a unit of its bot's frame, and named by it the card read as an order for a new bot.
        var refit = BotOrder.RefitTitle(snapshot, row.Id);
        card.Name.Text = refit ?? Labels.Goods(row.Goal.Item);
        card.Name.TooltipText = card.Name.Text;
        card.Progress.Text = $"{Labels.ShortQuantity(row.Goal.Item, row.Done)} / {Labels.ShortQuantity(row.Goal.Item, row.Goal.Quantity)}";
        card.Held.Visible = row.Held && !status;
        card.Chevron.SetIcon("control", open ? "chevron_up" : "chevron_down");
        var outlined = row.Id == _outlined;
        if (card.Outlined != outlined)
        {
            // Only when it changes: an override is set again however little it changes, and this runs for every card
            // on every snapshot.
            card.Outlined = outlined;
            card.Root.AddThemeStyleboxOverride("panel", ShellTheme.Block(ShellPalette.BgGlass, outlined));
        }

        card.About.Text = string.Join(" · ", new[]
        {
            row.Slot is { } slot ? $"FOR {slot.ToUpperInvariant()}" : null,
            status ? row.Status : null,
            open ? row.Locked : null,
            _tasks.FirstOrDefault(t => t.Order == row.Id) is { Standing.Length: > 0 } task ? task.Standing : null,
        }.OfType<string>());
        card.About.Visible = card.About.Text.Length > 0;
        ShellTheme.Tint(card.About, status ? Conditions.Colour(row.Tone) : ShellPalette.TextDim);

        FillJobs(card.Jobs, open
            ? row.Jobs.Select(j => (j, (string?)j.RoomLabel)).ToList()
            : _rest == OrderCardRest.Jobs
                ? row.Jobs.Where(j => j.Room == _facility && j.Unfinished).Select(j => (j, (string?)null)).ToList()
                : Array.Empty<(OrderJobRow, string?)>(),
            refit is null ? null : BotOrder.RefitWord);

        var armed = _cancelGate.ArmedFor(out var subject) && subject.Order == row.Id;
        card.Moves.Visible = open && !armed;
        card.Cancel.Visible = open;
        if (!open)
        {
            return;
        }

        card.Up.Disabled = OrderMoves.Past(_among, row.Id, -1) is null;
        card.Down.Disabled = OrderMoves.Past(_among, row.Id, +1) is null;
        card.Hold.Text = row.Held ? "RELEASE" : "HOLD";
        card.Hold.Disabled = row.Locked is not null;
        card.Hold.TooltipText = row.Locked ?? string.Empty;
        card.Cancel.Refresh(
            "CANCEL ORDER",
            "CONFIRM CANCEL",
            armed,
            cost: armed ? OrderList.CancelCost(snapshot, _context.Catalog, row.Id) : null,
            disabled: row.Locked is not null,
            resting: CommandLook.Secondary,
            tooltip: row.Locked);
    }

    /// <summary>
    /// Jobs, one line each: what is made and, on an open card, in which facility; how many runs of how many, said
    /// as runs because the order's progress above counts goods; and <c>← NOW</c> on the one being worked on.
    /// The line wraps, since a facility's name cut short hides whether it is Alpha or Beta. The labels are
    /// reused while the count holds.
    /// </summary>
    /// <param name="word">What each job is called in place of its recipe, for a refit, which has none.</param>
    private static void FillJobs(VBoxContainer body, IReadOnlyList<(OrderJobRow Job, string? Room)> jobs, string? word)
    {
        body.Visible = jobs.Count > 0;
        ShellTheme.Rows(body, jobs.Count, static () =>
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
            return line;
        });

        for (var i = 0; i < jobs.Count; i++)
        {
            var (job, room) = jobs[i];
            var line = body.GetChild(i);
            var what = line.GetChild<Label>(0);
            var name = word ?? Labels.Job(job.Schematic);
            what.Text = room is null ? name : $"{name} · {room.ToUpperInvariant()}";
            what.TooltipText = word ?? Labels.Recipe(job.Schematic);
            line.GetChild<Label>(1).Text = $"{job.Made}/{job.Runs} RUNS";
            line.GetChild<Label>(2).Visible = job.Now;
        }
    }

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

    /// <summary>One of a program's tasks: its two lines, reused by position, since nothing in it can be pressed.</summary>
    private sealed record ProgramTaskRow(MarginContainer Root, Label What, Label Standing);

    /// <summary>One order's card: its controls, kept while the order is listed.</summary>
    private sealed record Card(
        PanelContainer Root, Label Place, Label Name, Label Progress, Label Held, IconSlot Chevron,
        Label About, VBoxContainer Jobs, Control Moves, Button Up, Button Down, Button Hold, ConfirmRow Cancel)
    {
        /// <summary>The outline drawn, or null before the first.</summary>
        public bool? Outlined { get; set; }
    }
}
