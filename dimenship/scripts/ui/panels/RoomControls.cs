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
/// catalog's programs each with its own text, a batch stepper from 1 to 99, the wait in words, the time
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
    private readonly VBoxContainer _time;
    private readonly VBoxContainer _jobs;
    private readonly Label _feedback;

    private ExecutorId _room;
    private ProgramId _current;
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
        foreach (var program in ShellContent.Catalog.Programs)
        {
            _choices.AddChild(Choice(program));
        }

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

        var waitRow = Row("WAIT");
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

        if (!_batch.GetLineEdit().HasFocus() && (int)_batch.Value != report.Batch)
        {
            _syncing = true;
            _batch.SetValueNoSignal(report.Batch);
            _syncing = false;
        }

        _wait.Text = report.Wait;
        _wait.AddThemeColorOverride("font_color", report.Wait == "WORKING" ? ShellPalette.StateOk : ShellPalette.StateWarn);

        Lines(_time, report.Time.Count == 0 ? new[] { ("NOT MEASURED YET", string.Empty, false) }
            : report.Time.Select(t => (Labels.Time(t.Category), $"{t.Percent}%", false)).ToArray());

        Lines(_jobs, report.Jobs.Count == 0 ? new[] { ("NO JOBS", string.Empty, false) }
            : report.Jobs.Select(j => (
                $"{j.Place + 1}  {Labels.Makes(j.Schematic)} · {OrderList.NameOf(snapshot, ShellContent.Catalog, j.Order)}{(j.Held ? " · HELD" : string.Empty)}",
                $"{j.Made}/{j.Runs}{(j.Now ? "  ← NOW" : string.Empty)}",
                j.Now)).ToArray());
    }

    /// <summary>A program the room can be given: its name, CHOOSE, and the text it runs, printed from its own tree at batch 1.</summary>
    private Control Choice(RoomProgram program)
    {
        var box = new VBoxContainer();
        box.AddThemeConstantOverride("separation", 0);
        var head = new HBoxContainer();
        head.AddThemeConstantOverride("separation", ShellPalette.SpaceSm);
        head.AddChild(new Label { Text = program.Label.ToUpperInvariant(), SizeFlagsHorizontal = SizeFlags.ExpandFill, ThemeTypeVariation = ShellTheme.Strong });
        var choose = new Button { Text = "CHOOSE", FocusMode = FocusModeEnum.None };
        ShellTheme.ApplyGlass(choose);
        var id = program.Id;
        choose.Pressed += () =>
        {
            _choices.Visible = false;
            _change.Text = "CHANGE";
            Issue(new SetRoomProgram(_room, id, (int)_batch.Value));
        };
        head.AddChild(choose);
        box.AddChild(head);

        var text = ProgramLines();
        text.Text = string.Join("\n", ProgramText.Lines(program, 1));
        box.AddChild(text);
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

    /// <summary>Sets a list of name-and-reading lines, reusing the labels while the count holds.</summary>
    private static void Lines(VBoxContainer body, IReadOnlyList<(string Name, string Value, bool Now)> lines)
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
            var name = row.GetChild<Label>(0);
            name.Text = lines[i].Name;
            name.TooltipText = lines[i].Name;
            name.AddThemeColorOverride("font_color", lines[i].Now ? ShellPalette.TextPrimary : ShellPalette.TextDim);
            var value = row.GetChild<Label>(1);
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
