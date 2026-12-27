using System.Collections.Generic;
using System.Linq;
using Dimenship.Core.Content;
using Dimenship.Core.Presentation;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.Shell;
using Dimenship.ShellModel;
using Godot;

namespace Dimenship.Ui;

/// <summary>
/// A room's program, job, wait, time and needs in the inspector (room programs spec, "What the player
/// sees"; facility programs spec, Decisions 2, 9 and 10): a button naming its program, which opens it in Programs, and
/// the text it runs with the line that set the job marked, the job it is on whoever it is for and, under it, what a
/// full run of it loses (<see cref="RecipeLoss"/>, issue #98), the wait in words, the
/// time shares, and what is needed that its kind makes. The work orders have for it is the queue above these
/// (<see cref="MakeControls"/>). A program is chosen and changed on
/// the Programs screen and nowhere else: a second list of programs here was a second place to look for the same thing.
/// <para>
/// Under the WAIT line, a button to what the wait is about (<see cref="RoomReport.WaitSubject"/>, issue #80, UX-05):
/// the storage, the order list, a launch pad or the facility its sentence names. It is the wait's own subject, never a
/// second guess at it, and it is hidden while the wait names nothing.
/// </para>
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
    private readonly HBoxContainer _lossRow;
    private readonly Label _loss;
    private readonly Label _wait;
    private readonly IconSlot _waitIcon;
    private readonly Label _wayOut;
    private readonly Button _waitSubject;
    private readonly VBoxContainer _time;
    private readonly Label _needsHead;
    private readonly VBoxContainer _needs;

    private readonly ContentCatalog _catalog;

    private ExecutorId _room;
    private WaitSubject? _subject;

    public RoomControls(ShellContext context)
    {
        _catalog = context.Catalog;
        AddThemeConstantOverride("separation", ShellPalette.SpaceXs);

        _program = new ProgramButton();
        _program.Pressed += () => context.Actions.ProgramRequested.Invoke(_room);
        AddChild(_program);

        _programText = Listing();
        AddChild(_programText);

        _job = Reading(Row(this, "JOB"));

        // What each run loses, under the job and with no name of its own: it is the job's line, continued. Hidden with
        // no recipe in hand or chosen, and for any recipe that loses nothing it can say (every factory's).
        _lossRow = Row(this, string.Empty);
        _loss = Reading(_lossRow);
        ShellTheme.Tint(_loss, ShellPalette.TextDim);

        // The wait's icon before its name, as the inspector's STATUS row carries its icon: the card
        // shows this icon alone, and this row is where its words stand beside it.
        var waitRow = Row(this, "WAIT");
        _waitIcon = new IconSlot(IconSlot.RowSize, ShellPalette.TextDim);
        waitRow.AddChild(_waitIcon);
        waitRow.MoveChild(_waitIcon, 0);
        _wait = Reading(waitRow);

        // Above the button to what is missing: this is what to do about it, and that only shows where it is lacking.
        _wayOut = ShellTheme.Text(string.Empty, ShellTheme.Caption);
        _wayOut.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _wayOut.Visible = false;
        ShellTheme.Tint(_wayOut, ShellPalette.StateWarn);
        AddChild(_wayOut);

        // Clipped, with its caption as the tooltip: the side zone is a fixed width and nothing in it may ask for more,
        // and INSPECT MATTER REACTOR ALPHA would. Pressed, it goes where the wait's sentence points, from the subject of
        // the last refresh: if the wait has moved on since, the next refresh hides or recaptions it.
        _waitSubject = new Button
        {
            FocusMode = FocusModeEnum.None,
            Visible = false,
            ClipText = true,
            TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis,
            // ExpandFill, as every clipped control in the inspector: a clipped button's minimum width leaves its text out,
            // so a shrinking one is sized to its padding and shows nothing.
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
        };
        ShellTheme.ApplyGlass(_waitSubject);
        _waitSubject.Pressed += () => GoTo(context, _subject);
        AddChild(_waitSubject);

        AddChild(ShellTheme.Text("TIME", ShellTheme.Caption));
        _time = Listing();
        AddChild(_time);

        _needsHead = ShellTheme.Text("NEEDED", ShellTheme.Caption);
        AddChild(_needsHead);
        _needs = Listing();
        AddChild(_needs);
    }

    /// <summary>
    /// Brings every reading in line with <paramref name="report"/> for <paramref name="room"/>; no node is freed unless a
    /// list changed length. <paramref name="standing"/> is the colour of the inspector's STATUS row, which the WAIT line
    /// takes: both word one wait. The line once chose its own, amber for everything but WORKING, so an idle room read as
    /// a warning and a full storage, red in STATUS, as a milder one. <paramref name="wayOut"/> is the line under it that says
    /// how to get the room going, or null.
    /// </summary>
    public void Refresh(WorldSnapshot snapshot, ExecutorId room, RoomReport report, Color standing, string? wayOut)
    {
        _room = room;
        var executor = snapshot.Executor(room)!;
        _program.Refresh(snapshot, executor);
        Fill(_programText, report.ProgramLines.Select(line => line.Text).ToList(), report.CurrentLine);

        _job.Text = report.Job is { } job ? JobText(job) : "NONE";

        var loss = executor.Room!.Recipe is { } recipe && _catalog.Schematics.TryGet(recipe, out var schematic)
            && _catalog.Facility(executor.Archetype)?.Run is { } run
            ? RecipeLoss.FullRun(schematic, run.Of(schematic), _catalog)
            : null;
        _lossRow.Visible = loss is not null;
        _loss.Text = loss ?? string.Empty;

        _wait.Text = report.Wait;
        ShellTheme.Tint(_wait, standing);
        var wait = StageIcons.For(executor.Room!.Wait);
        _waitIcon.SetIcon(wait.Domain, wait.Name);
        _waitIcon.SetTint(standing);

        _wayOut.Visible = wayOut is not null;
        _wayOut.Text = wayOut ?? string.Empty;

        _subject = report.WaitSubject;
        _waitSubject.Visible = _subject is not null;
        var caption = _subject is null ? string.Empty : Labels.WaitSubject(_subject, snapshot);
        _waitSubject.Text = caption;
        _waitSubject.TooltipText = caption;

        Lines(_time, report.Time.Count == 0 ? new[] { ((StageIcon?)null, "NOT MEASURED YET", string.Empty, false) }
            : report.Time.Select(t => ((StageIcon?)StageIcons.For(t.Category), Labels.Time(t.Category), $"{t.Percent}%", false)).ToArray());

        // A reactor always shows its needs, since they are what its program asks first; a factory's are rare, and
        // a standing NOTHING beside its queued work would read as if that were all it looks at.
        var reactor = executor.Type == FacilityType.MatterReactor;
        _needsHead.Visible = _needs.Visible = reactor || report.Needs.Count > 0;
        Lines(_needs, report.Needs.Count == 0 ? new[] { ((StageIcon?)null, "NOTHING", string.Empty, false) }
            : report.Needs.SelectMany(Need).ToArray());
    }

    /// <summary>
    /// Takes the player to what a wait names: a storage or facility is selected, as a click on its card selects it, so
    /// the inspector turns to it and the graph's halo moves there; the order list is the inspector with nothing selected;
    /// a launch pad is GO TO LAUNCH PAD, which picks the pad and brings the base graph forward.
    /// </summary>
    private static void GoTo(ShellContext context, WaitSubject? subject)
    {
        switch (subject)
        {
            case { Kind: WaitSubjectKind.Storage, Storage: { } storage }:
                context.Actions.SelectionChanged(new GraphSelection(GraphNodeKind.Storage, storage.Value));
                break;
            case { Kind: WaitSubjectKind.Facility, Facility: { } facility }:
                context.Actions.SelectionChanged(new GraphSelection(GraphNodeKind.Executor, facility.Value));
                break;
            case { Kind: WaitSubjectKind.Orders }:
                context.Actions.SelectionChanged(null);
                break;
            case { Kind: WaitSubjectKind.LaunchPad }:
                context.Actions.GoToLaunchPadRequested();
                break;
        }
    }

    /// <summary>A job as its row reads it: <c>COMPONENTS 32/80</c>, or the product alone while its source is not chosen.</summary>
    private static string JobText(RoomJobNow job) =>
        $"{Labels.Goods(job.Product)}{(job.Asked > 0 ? $" {Labels.OutOf(job.Product, job.Made, job.Asked)}" : string.Empty)}";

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
            ShellTheme.Tint(label, i == current ? ShellPalette.TextPrimary : ShellPalette.TextDim);
        }
    }

    /// <summary>
    /// Sets a list of icon, name and reading lines, reusing the nodes while the count holds. The icon's
    /// slot keeps its width when it is empty, so every name starts at the same x.
    /// </summary>
    private static void Lines(VBoxContainer body, IReadOnlyList<(StageIcon? Icon, string Name, string Value, bool Now)> lines)
    {
        ShellTheme.Rows(body, lines.Count, static () =>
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
            return row;
        });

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
            ShellTheme.Tint(name, lines[i].Now ? ShellPalette.TextPrimary : ShellPalette.TextDim);
            var value = row.GetChild<Label>(2);
            value.Text = lines[i].Value;
            ShellTheme.Tint(value, lines[i].Now ? ShellPalette.StateOk : ShellPalette.TextPrimary);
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
