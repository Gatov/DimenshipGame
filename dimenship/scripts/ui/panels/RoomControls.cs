using System.Collections.Generic;
using System.Linq;
using Dimenship.Core.Presentation;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.Shell;
using Godot;

namespace Dimenship.Ui;

/// <summary>
/// A room's program, job, wait, time and ordered work in the inspector (room programs spec, "What the player
/// sees"; facility programs spec, Decisions 2, 9 and 10): a button naming its program, which opens it in Programs, and
/// the text it runs with the line that set the job marked, the job it is on whoever it is for, the wait in words, the
/// time shares, what is needed that its kind makes, and the work orders have for it. A program is chosen and changed on
/// the Programs screen and nowhere else: a second list of programs here was a second place to look for the same thing.
/// <para>
/// Every reading is <see cref="RoomReport"/>'s. Built once, when the inspector mounts, and refreshed per snapshot, as
/// <see cref="PadControls"/> is, so a button is never taken from under the cursor.
/// </para>
/// </summary>
public sealed partial class RoomControls : VBoxContainer
{
    private readonly ProgramButton _program;
    private readonly VBoxContainer _programText;
    private readonly Label _job;
    private readonly Label _wait;
    private readonly IconSlot _waitIcon;
    private readonly VBoxContainer _time;
    private readonly Label _needsHead;
    private readonly VBoxContainer _needs;
    private readonly Label _jobsHead;
    private readonly VBoxContainer _jobs;

    private ExecutorId _room;

    public RoomControls(ShellContext context)
    {
        AddThemeConstantOverride("separation", ShellPalette.SpaceXs);

        _program = new ProgramButton();
        _program.Pressed += () => context.Actions.ProgramRequested.Invoke(_room);
        AddChild(_program);

        _programText = Listing();
        AddChild(_programText);

        _job = Reading(Row(this, "JOB"));

        // The wait's icon before its name, as the inspector's STATUS row carries its icon: the card
        // shows this icon alone, and this row is where its words stand beside it.
        var waitRow = Row(this, "WAIT");
        _waitIcon = new IconSlot(IconSlot.RowSize, ShellPalette.TextDim);
        waitRow.AddChild(_waitIcon);
        waitRow.MoveChild(_waitIcon, 0);
        _wait = Reading(waitRow);

        AddChild(ShellTheme.Text("TIME", ShellTheme.Caption));
        _time = Listing();
        AddChild(_time);

        _needsHead = ShellTheme.Text("NEEDED", ShellTheme.Caption);
        AddChild(_needsHead);
        _needs = Listing();
        AddChild(_needs);

        _jobsHead = ShellTheme.Text("ORDERED WORK", ShellTheme.Caption);
        AddChild(_jobsHead);
        _jobs = Listing();
        AddChild(_jobs);
    }

    /// <summary>Brings every reading in line with <paramref name="report"/> for <paramref name="room"/>; no node is freed unless a list changed length.</summary>
    public void Refresh(WorldSnapshot snapshot, ExecutorId room, RoomReport report)
    {
        _room = room;
        var executor = snapshot.Executors.First(e => e.Id == room);
        _program.Refresh(snapshot, executor);
        Fill(_programText, report.ProgramLines.Select(line => line.Text).ToList(), report.CurrentLine);

        _job.Text = report.Job is { } job ? JobText(job) : "NONE";

        var waitColor = report.Wait == "WORKING" ? ShellPalette.StateOk : ShellPalette.StateWarn;
        _wait.Text = report.Wait;
        Tint(_wait, waitColor);
        var wait = StageIcons.For(executor.Room!.Wait);
        _waitIcon.SetIcon(wait.Domain, wait.Name);
        _waitIcon.SetTint(waitColor);

        Lines(_time, report.Time.Count == 0 ? new[] { ((StageIcon?)null, "NOT MEASURED YET", string.Empty, false) }
            : report.Time.Select(t => ((StageIcon?)StageIcons.For(t.Category), Labels.Time(t.Category), $"{t.Percent}%", false)).ToArray());

        // A reactor always shows its needs, since they are what its program asks first; a factory's are rare, and
        // a standing NOTHING beside its ordered work would read as if that were all it looks at.
        var reactor = executor.Type == FacilityType.MatterReactor;
        _needsHead.Visible = _needs.Visible = reactor || report.Needs.Count > 0;
        Lines(_needs, report.Needs.Count == 0 ? new[] { ((StageIcon?)null, "NOTHING", string.Empty, false) }
            : report.Needs.SelectMany(Need).ToArray());

        // An empty list beside a facility at work on a job of its own would read as a fault; the JOB row says what
        // it is on. A reactor's is named by its whole recipe, since its source is the player's choice and the
        // order's name only repeats the metal.
        _jobsHead.Visible = _jobs.Visible = report.Ordered.Count > 0;
        Lines(_jobs, report.Ordered.Select(j => (
                Output(j.Schematic),
                $"{j.Place + 1}  {(reactor ? Labels.Recipe(j.Schematic) : $"{Labels.Makes(j.Schematic)} · {OrderList.NameOf(snapshot, ShellContent.Catalog, j.Order)}")}{(j.Held ? " · HELD" : string.Empty)}",
                $"{j.Made}/{j.Runs}{(j.Now ? "  ← NOW" : string.Empty)}",
                j.Now)).ToArray());
    }

    /// <summary>A job as its row reads it: <c>COMPONENTS 2 / 5</c>, or the product alone while its source is not chosen.</summary>
    private static string JobText(RoomJobNow job) =>
        $"{Labels.Plural(job.Product).ToUpperInvariant()}{(job.Batches > 0 ? $" {job.Made} / {job.Batches}" : string.Empty)}";

    /// <summary>
    /// One need as two lines: how much for how many orders and facilities, then what of it is coming or what is made first.
    /// Two because the inspector is 320 wide, and one line of it all would cut the item's name to nothing.
    /// </summary>
    private static IEnumerable<(StageIcon? Icon, string Name, string Value, bool Now)> Need(RoomNeedRow need)
    {
        var icon = new StageIcon("item", need.Item.Value);
        var waiting = new List<string>();
        if (need.Orders > 0)
        {
            waiting.Add(need.Orders == 1 ? "1 ORDER" : $"{need.Orders} ORDERS");
        }

        if (need.Facilities > 0)
        {
            waiting.Add(need.Facilities == 1 ? "1 FACILITY" : $"{need.Facilities} FACILITIES");
        }

        yield return (icon, Labels.Item(need.Item), need.Needed > 0 ? $"{Labels.ShortQuantity(need.Item, need.Needed)} · {string.Join(", ", waiting)}" : "NOTHING MORE", false);
        if (need.Coming > 0)
        {
            yield return (null, string.Empty, $"{Labels.ShortQuantity(need.Item, need.Coming)} BEING MADE", true);
        }
        else if (need.Behind is { } first)
        {
            yield return (null, string.Empty, $"BEHIND {Labels.Item(first)}", false);
        }
    }

    /// <summary>An empty list of lines, closely set: a program's text, filled by <see cref="Fill"/> here and for a pad (<see cref="PadControls"/>), or rows.</summary>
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
            var indent = (lines[i].Length - text.Length) * ShellPalette.SpaceSm;
            if (!margin.HasThemeConstantOverride("margin_left") || margin.GetThemeConstant("margin_left") != indent)
            {
                margin.AddThemeConstantOverride("margin_left", indent);
            }

            var label = margin.GetChild<Label>(0);
            label.Text = i == current ? $"{text}  ← LAST CHOICE" : text;
            Tint(label, i == current ? ShellPalette.TextPrimary : ShellPalette.TextDim);
        }
    }

    /// <summary>
    /// Colours a label, and only when it is another colour: an override is set again however little it changes, and a
    /// room's every line is refreshed on every snapshot. Read off the label, so there is no second copy to go stale.
    /// </summary>
    private static void Tint(Label label, Color colour)
    {
        if (!label.HasThemeColorOverride("font_color") || label.GetThemeColor("font_color") != colour)
        {
            label.AddThemeColorOverride("font_color", colour);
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
            ShellTheme.Clear(body);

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
            Tint(name, lines[i].Now ? ShellPalette.TextPrimary : ShellPalette.TextDim);
            var value = row.GetChild<Label>(2);
            value.Text = lines[i].Value;
            Tint(value, lines[i].Now ? ShellPalette.StateOk : ShellPalette.TextPrimary);
        }
    }

    /// <summary>A name with room for its reading after it, the inspector's own row look; a pad's are the same.</summary>
    internal static HBoxContainer Row(VBoxContainer column, string name)
    {
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", ShellPalette.SpaceSm);
        column.AddChild(row);
        row.AddChild(ShellTheme.Text(name, ShellTheme.Caption));
        return row;
    }

    private static Label Reading(HBoxContainer row)
    {
        var label = new Label
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            HorizontalAlignment = HorizontalAlignment.Right,
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            ThemeTypeVariation = ShellTheme.Value,
        };
        row.AddChild(label);
        return label;
    }
}
