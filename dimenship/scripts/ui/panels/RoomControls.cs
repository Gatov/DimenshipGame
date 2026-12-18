using System.Collections.Generic;
using System.Linq;
using Dimenship.Core.Presentation;
using Dimenship.Core.Programs;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.Shell;
using Godot;

namespace Dimenship.Ui;

/// <summary>
/// A room's program, batch, wait, time and jobs in the inspector (room programs spec, "What the player
/// sees" and Decisions 2, 10 and 11): the program's name and the text it runs, CHANGE listing the
/// catalog's programs each with its own text at the room's batch (the current one marked CURRENT), a batch stepper from 1 to 99, the wait in words, the time
/// shares, and the jobs in the order the room works them with the current one marked. A reactor shows what
/// every order needs made above its jobs, which are stock orders only, and the line of its program its batch
/// came from (reactor program spec, Decisions 3 and 6). BATCH is shown only where the program calls the
/// room's batch, and CHANGE only where there is another program to change to.
/// <para>
/// Every reading is <see cref="RoomReport"/>'s, and every change is one <see cref="SetRoomProgram"/>
/// through <see cref="ShellActions.Execute"/>, whose refusal is shown as the kernel worded it. Built
/// once, when the inspector mounts, and refreshed per snapshot, as <see cref="PadControls"/> is: a batch
/// stepper rebuilt every tick would drop the value being typed into it, and the program list would close
/// under the cursor.
/// </para>
/// </summary>
public sealed partial class RoomControls : VBoxContainer
{
    private readonly ShellContext _context;

    private readonly Label _program;
    private readonly Button _change;
    private readonly VBoxContainer _programText;
    private readonly VBoxContainer _choices;
    private readonly HBoxContainer _batchRow;
    private readonly SpinBox _batch;
    private readonly Label _wait;
    private readonly IconSlot _waitIcon;
    private readonly VBoxContainer _time;
    private readonly Label _needsHead;
    private readonly VBoxContainer _needs;
    private readonly Label _jobsHead;
    private readonly VBoxContainer _jobs;
    private readonly Label _feedback;

    private ExecutorId _room;
    private ProgramId _current;
    private List<ProgramId> _choiceIds = new();
    private bool _syncing;

    public RoomControls(ShellContext context)
    {
        _context = context;
        AddThemeConstantOverride("separation", ShellPalette.SpaceXs);

        var programRow = Row("PROGRAM");
        _program = Reading(programRow);
        _change = new Button { Text = "CHANGE", FocusMode = FocusModeEnum.None };
        ShellTheme.ApplyGlass(_change);
        _change.Pressed += () =>
        {
            _choices!.Visible = !_choices.Visible;
            _change.Text = _choices.Visible ? "CLOSE" : "CHANGE";
        };
        programRow.AddChild(_change);

        _programText = Listing();
        AddChild(_programText);

        _choices = new VBoxContainer { Visible = false };
        _choices.AddThemeConstantOverride("separation", ShellPalette.SpaceSm);
        AddChild(_choices);

        _batchRow = Row("BATCH");
        _batchRow.AddChild(new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill });
        _batch = new SpinBox
        {
            MinValue = 1,
            MaxValue = SimulationEngine.MostBatchRuns,
            Step = 1,
            CustomMinimumSize = new Vector2(110, 0),
            UpdateOnTextChanged = false,
        };
        _batch.ValueChanged += value =>
        {
            if (!_syncing)
            {
                Issue(new SetRoomProgram(_room, _current, (int)value));
            }
        };
        _batchRow.AddChild(_batch);

        // The wait's icon before its name, as the inspector's STATUS row carries its icon: the card
        // shows this icon alone, and this row is where its words stand beside it.
        var waitRow = Row("WAIT");
        _waitIcon = new IconSlot(IconSlot.RowSize, ShellPalette.TextDim);
        waitRow.AddChild(_waitIcon);
        waitRow.MoveChild(_waitIcon, 0);
        _wait = Reading(waitRow);
        _wait.AutowrapMode = TextServer.AutowrapMode.WordSmart;

        AddChild(ShellTheme.Text("TIME", ShellTheme.Caption));
        _time = new VBoxContainer();
        _time.AddThemeConstantOverride("separation", 0);
        AddChild(_time);

        _needsHead = ShellTheme.Text("NEEDED", ShellTheme.Caption);
        AddChild(_needsHead);
        _needs = new VBoxContainer();
        _needs.AddThemeConstantOverride("separation", 0);
        AddChild(_needs);

        _jobsHead = ShellTheme.Text("JOBS", ShellTheme.Caption);
        AddChild(_jobsHead);
        _jobs = new VBoxContainer();
        _jobs.AddThemeConstantOverride("separation", 0);
        AddChild(_jobs);

        _feedback = new Label
        {
            Visible = false,
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            ThemeTypeVariation = ShellTheme.Prose,
        };
        _feedback.AddThemeFontSizeOverride("font_size", ShellPalette.FontMicro);
        _feedback.AddThemeColorOverride("font_color", ShellPalette.StateFault);
        AddChild(_feedback);
    }

    /// <summary>Brings every reading in line with <paramref name="report"/> for <paramref name="room"/>; no node is freed unless a list changed length.</summary>
    public void Refresh(WorldSnapshot snapshot, ExecutorId room, RoomReport report)
    {
        if (room != _room)
        {
            _feedback.Visible = false;
            _choices.Visible = false;
            _change.Text = "CHANGE";
        }

        _room = room;
        var executor = snapshot.Executors.First(e => e.Id == room);
        _current = executor.Room!.Program;

        _program.Text = report.Program.ToUpperInvariant() + (report.UsesBatch ? $" · BATCH {report.Batch}" : string.Empty);
        Fill(_programText, report.ProgramLines, report.CurrentLine);
        _programText.TooltipText = string.Join("\n", report.Notes);
        _batchRow.Visible = report.UsesBatch;

        // One program is nothing to change to: a list holding only the current one taught nothing.
        _change.Visible = report.Choices.Count > 1;
        _choices.Visible &= _change.Visible;
        FillChoices(report.Choices);

        if (!_batch.GetLineEdit().HasFocus() && (int)_batch.Value != report.Batch)
        {
            _syncing = true;
            _batch.SetValueNoSignal(report.Batch);
            _syncing = false;
        }

        var waitColor = report.Wait == "WORKING" ? ShellPalette.StateOk : ShellPalette.StateWarn;
        _wait.Text = report.Wait;
        _wait.AddThemeColorOverride("font_color", waitColor);
        var wait = StageIcons.For(executor.Room.Wait);
        _waitIcon.SetIcon(wait.Domain, wait.Name);
        _waitIcon.SetTint(waitColor);

        Lines(_time, report.Time.Count == 0 ? new[] { ((StageIcon?)null, "NOT MEASURED YET", string.Empty, false) }
            : report.Time.Select(t => ((StageIcon?)StageIcons.For(t.Category), Labels.Time(t.Category), $"{t.Percent}%", false)).ToArray());

        var reactor = executor.Type == FacilityType.MatterReactor;
        _needsHead.Visible = _needs.Visible = reactor;
        if (reactor)
        {
            Lines(_needs, report.Needs.Count == 0 ? new[] { ((StageIcon?)null, "NOTHING", string.Empty, false) }
                : report.Needs.SelectMany(Need).ToArray());
        }

        // A reactor's jobs are the stock ordered in it. What it makes for a need is no order's, so an empty
        // list here beside a reactor at work would read as a fault; the needs above say what it is on. Each is
        // named by its whole recipe, since its source is the player's choice and the order's name only repeats the metal.
        _jobsHead.Text = reactor ? "STOCK ORDERED HERE" : "JOBS";
        _jobsHead.Visible = _jobs.Visible = !reactor || report.Jobs.Count > 0;
        Lines(_jobs, report.Jobs.Count == 0 ? new[] { ((StageIcon?)null, "NO JOBS", string.Empty, false) }
            : report.Jobs.Select(j => (
                Output(j.Schematic),
                $"{j.Place + 1}  {(reactor ? Labels.Recipe(j.Schematic) : $"{Labels.Makes(j.Schematic)} · {OrderList.NameOf(snapshot, ShellContent.Catalog, j.Order)}")}{(j.Held ? " · HELD" : string.Empty)}",
                $"{j.Made}/{j.Runs}{(j.Now ? "  ← NOW" : string.Empty)}",
                j.Now)).ToArray());
    }

    /// <summary>
    /// One need as two lines: how much for how many orders, then what of it is coming or what is made first.
    /// Two because the inspector is 320 wide, and one line of it all would cut the item's name to nothing.
    /// </summary>
    private static IEnumerable<(StageIcon? Icon, string Name, string Value, bool Now)> Need(RoomNeedRow need)
    {
        var icon = new StageIcon("item", need.Item.Value);
        var orders = need.Orders == 1 ? "1 ORDER" : $"{need.Orders} ORDERS";
        yield return (icon, Labels.Item(need.Item), need.Needed > 0 ? $"{Labels.ShortQuantity(need.Item, need.Needed)} · {orders}" : "NOTHING MORE", false);
        if (need.Coming > 0)
        {
            yield return (null, string.Empty, $"{Labels.ShortQuantity(need.Item, need.Coming)} BEING MADE", true);
        }
        else if (need.Behind is { } first)
        {
            yield return (null, string.Empty, $"BEHIND {Labels.Item(first)}", false);
        }
    }

    /// <summary>
    /// The programs CHANGE offers, as <see cref="RoomReport.Choices"/> words them: each at the room's batch,
    /// the room's own marked CURRENT with no CHOOSE, since choosing it again would change nothing (task 11
    /// fix round 1, item 7). The rows are built once and refreshed, so the list does not close under the cursor.
    /// </summary>
    private void FillChoices(IReadOnlyList<ProgramChoice> choices)
    {
        if (_choices.GetChildCount() != choices.Count)
        {
            foreach (var child in _choices.GetChildren())
            {
                _choices.RemoveChild(child);
                child.QueueFree();
            }

            for (var i = 0; i < choices.Count; i++)
            {
                _choices.AddChild(Choice(i));
            }
        }

        _choiceIds = choices.Select(c => c.Id).ToList();
        for (var i = 0; i < choices.Count; i++)
        {
            var box = _choices.GetChild(i);
            var head = box.GetChild(0);
            head.GetChild<Label>(0).Text = choices[i].Label.ToUpperInvariant();
            head.GetChild<Label>(1).Visible = choices[i].Current;
            head.GetChild<Button>(2).Visible = !choices[i].Current;
            Fill(box.GetChild<VBoxContainer>(1), choices[i].Lines, null);
        }
    }

    /// <summary>One row of the CHANGE list: a name, CURRENT or CHOOSE, and the program's text.</summary>
    private Control Choice(int index)
    {
        var box = new VBoxContainer();
        box.AddThemeConstantOverride("separation", 0);
        var head = new HBoxContainer();
        head.AddThemeConstantOverride("separation", ShellPalette.SpaceSm);
        head.AddChild(new Label { SizeFlagsHorizontal = SizeFlags.ExpandFill, ThemeTypeVariation = ShellTheme.Strong });
        var current = ShellTheme.Text("CURRENT", ShellTheme.Caption);
        current.AddThemeColorOverride("font_color", ShellPalette.Accent);
        head.AddChild(current);
        var choose = new Button { Text = "CHOOSE", FocusMode = FocusModeEnum.None };
        ShellTheme.ApplyGlass(choose);
        choose.Pressed += () =>
        {
            _choices.Visible = false;
            _change.Text = "CHANGE";
            Issue(new SetRoomProgram(_room, _choiceIds[index], (int)_batch.Value));
        };
        head.AddChild(choose);
        box.AddChild(head);
        box.AddChild(Listing());
        return box;
    }

    /// <summary>An empty program text, filled by <see cref="Fill"/>; a pad's is the same (<see cref="PadControls"/>).</summary>
    internal static VBoxContainer Listing()
    {
        var listing = new VBoxContainer();
        listing.AddThemeConstantOverride("separation", 0);
        return listing;
    }

    /// <summary>
    /// A program's text: fixed-width and left-aligned, each line at the indentation it was printed with,
    /// because its indentation is its structure. The indentation is a margin and not the line's own spaces,
    /// so a line too long for the panel wraps under its own start: one label of the whole text asked for the
    /// width of its longest line, and a reactor's program pushed the inspector into the graph.
    /// <paramref name="current"/> is the line the room's batch came from, marked and drawn brighter.
    /// </summary>
    internal static void Fill(VBoxContainer listing, IReadOnlyList<string> lines, int? current)
    {
        while (listing.GetChildCount() > lines.Count)
        {
            var last = listing.GetChild(listing.GetChildCount() - 1);
            listing.RemoveChild(last);
            last.QueueFree();
        }

        while (listing.GetChildCount() < lines.Count)
        {
            var margin = new MarginContainer();
            var text = new Label { ThemeTypeVariation = ShellTheme.Value, AutowrapMode = TextServer.AutowrapMode.WordSmart };
            text.AddThemeFontSizeOverride("font_size", ShellPalette.FontMicro);
            margin.AddChild(text);
            listing.AddChild(margin);
        }

        for (var i = 0; i < lines.Count; i++)
        {
            var text = lines[i].TrimStart(' ');
            var margin = listing.GetChild<MarginContainer>(i);
            margin.AddThemeConstantOverride("margin_left", (lines[i].Length - text.Length) * ShellPalette.SpaceSm);
            var label = margin.GetChild<Label>(0);
            label.Text = i == current ? $"{text}  ← LAST CHOICE" : text;
            label.AddThemeColorOverride("font_color", i == current ? ShellPalette.TextPrimary : ShellPalette.TextDim);
        }
    }

    /// <summary>A job's output as its item icon, which the card's recipe row ends on.</summary>
    private static StageIcon? Output(SchematicId schematic) =>
        ShellContent.Catalog.Schematics.TryGet(schematic, out var made)
            ? new StageIcon("item", made.Output.Item.Value)
            : null;

    /// <summary>
    /// Sets a list of icon, name and reading lines, reusing the nodes while the count holds. The icon's
    /// slot keeps its width when it is empty, so every name starts at the same x.
    /// </summary>
    private static void Lines(VBoxContainer body, IReadOnlyList<(StageIcon? Icon, string Name, string Value, bool Now)> lines)
    {
        if (body.GetChildCount() != lines.Count)
        {
            foreach (var child in body.GetChildren())
            {
                body.RemoveChild(child);
                child.QueueFree();
            }

            foreach (var _ in lines)
            {
                var row = new HBoxContainer();
                row.AddThemeConstantOverride("separation", ShellPalette.SpaceSm);
                row.AddChild(new IconSlot(IconSlot.RowSize, ShellPalette.TextDim));
                var name = new Label
                {
                    SizeFlagsHorizontal = SizeFlags.ExpandFill,
                    TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis,
                    ClipText = true,
                };
                name.AddThemeFontSizeOverride("font_size", ShellPalette.FontMicro);
                row.AddChild(name);
                var value = new Label { ThemeTypeVariation = ShellTheme.Value };
                value.AddThemeFontSizeOverride("font_size", ShellPalette.FontMicro);
                row.AddChild(value);
                body.AddChild(row);
            }
        }

        for (var i = 0; i < lines.Count; i++)
        {
            var row = body.GetChild(i);
            var icon = row.GetChild<IconSlot>(0);
            if (lines[i].Icon is { } shown)
            {
                icon.SetIcon(shown.Domain, shown.Name);
            }
            else
            {
                icon.Clear();
            }

            var name = row.GetChild<Label>(1);
            name.Text = lines[i].Name;
            name.TooltipText = lines[i].Name;
            name.AddThemeColorOverride("font_color", lines[i].Now ? ShellPalette.TextPrimary : ShellPalette.TextDim);
            var value = row.GetChild<Label>(2);
            value.Text = lines[i].Value;
            value.AddThemeColorOverride("font_color", lines[i].Now ? ShellPalette.StateOk : ShellPalette.TextPrimary);
        }
    }

    private void Issue(Command command)
    {
        var refused = _context.Actions.Execute(command) as CommandRefused;
        _feedback.Text = refused is null ? string.Empty : Labels.Refusal(refused);
        _feedback.Visible = refused is not null;
    }

    private HBoxContainer Row(string name)
    {
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", ShellPalette.SpaceSm);
        AddChild(row);
        row.AddChild(ShellTheme.Text(name, ShellTheme.Caption));
        return row;
    }

    private static Label Reading(HBoxContainer row)
    {
        var label = new Label
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            HorizontalAlignment = HorizontalAlignment.Right,
            ThemeTypeVariation = ShellTheme.Value,
        };
        row.AddChild(label);
        return label;
    }
}
