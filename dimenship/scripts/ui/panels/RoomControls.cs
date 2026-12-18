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
/// shares, and the jobs in the order the room works them with the current one marked.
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
    private readonly Label _programText;
    private readonly VBoxContainer _choices;
    private readonly SpinBox _batch;
    private readonly Label _wait;
    private readonly IconSlot _waitIcon;
    private readonly VBoxContainer _time;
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

        _programText = ProgramLines();
        AddChild(_programText);

        _choices = new VBoxContainer { Visible = false };
        _choices.AddThemeConstantOverride("separation", ShellPalette.SpaceSm);
        AddChild(_choices);

        var batchRow = Row("BATCH");
        batchRow.AddChild(new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill });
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
        batchRow.AddChild(_batch);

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

        AddChild(ShellTheme.Text("JOBS", ShellTheme.Caption));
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
        _current = snapshot.Executors.First(e => e.Id == room).Room!.Program;

        _program.Text = $"{report.Program.ToUpperInvariant()} · BATCH {report.Batch}";
        _programText.Text = string.Join("\n", report.ProgramLines);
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
        var wait = StageIcons.For(snapshot.Executors.First(e => e.Id == room).Room!.Wait);
        _waitIcon.SetIcon(wait.Domain, wait.Name);
        _waitIcon.SetTint(waitColor);

        Lines(_time, report.Time.Count == 0 ? new[] { ((StageIcon?)null, "NOT MEASURED YET", string.Empty, false) }
            : report.Time.Select(t => ((StageIcon?)StageIcons.For(t.Category), Labels.Time(t.Category), $"{t.Percent}%", false)).ToArray());

        Lines(_jobs, report.Jobs.Count == 0 ? new[] { ((StageIcon?)null, "NO JOBS", string.Empty, false) }
            : report.Jobs.Select(j => (
                Output(j.Schematic),
                $"{j.Place + 1}  {Labels.Makes(j.Schematic)} · {OrderList.NameOf(snapshot, ShellContent.Catalog, j.Order)}{(j.Held ? " · HELD" : string.Empty)}",
                $"{j.Made}/{j.Runs}{(j.Now ? "  ← NOW" : string.Empty)}",
                j.Now)).ToArray());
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
            box.GetChild<Label>(1).Text = string.Join("\n", choices[i].Lines);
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
        box.AddChild(ProgramLines());
        return box;
    }

    /// <summary>A program's text: fixed-width, left-aligned and kept as printed, because its indentation is its structure.</summary>
    private static Label ProgramLines()
    {
        var label = new Label { ThemeTypeVariation = ShellTheme.Value, AutowrapMode = TextServer.AutowrapMode.Off };
        label.AddThemeFontSizeOverride("font_size", ShellPalette.FontMicro);
        label.AddThemeColorOverride("font_color", ShellPalette.TextDim);
        return label;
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
