using System.Collections.Generic;
using System.Linq;
using Dimenship.Core.Simulation;
using Dimenship.Shell;
using Godot;

namespace Dimenship.Ui;

/// <summary>Structured telemetry, filterable by category, honest about what it dropped.</summary>
public sealed partial class EventLogPanel : PanelBase
{
    /// <summary>
    /// Caps the expensive part of a rebuild (formatting, colour lookup, BBCode reshape) to a
    /// number of lines a person can actually read, regardless of how many events are sitting in
    /// the kernel's up-to-512-entry ring buffer.
    /// </summary>
    private const int MaxRenderedEvents = 200;

    /// <summary>
    /// The category filters, each with the glyph for what it selects. The icon is the category's,
    /// not the button's: FAULT carries the same alert triangle the status bar raises, so the two
    /// surfaces cannot end up illustrating the same condition two different ways.
    /// </summary>
    private static readonly (string Label, EventCategory? Category, string Domain, string Icon)[]
        Filters =
        {
            ("all", null, "control", "filter"),
            ("production", EventCategory.Production, "status", "active"),
            ("power", EventCategory.Power, "status", "energy"),
            ("fault", EventCategory.Fault, "status", "alert"),
        };

    private readonly List<Button> _filterButtons = new();

    private EventCategory? _filter;
    private long _lastTotal = -1;
    private EventCategory? _lastAppliedFilter;
    private WorldSnapshot? _lastSnapshot;
    private RichTextLabel _output = null!;

    public override PanelId Id => ShellRoot.EventLogId;

    public override string Title => "Event Log";

    public EventLogPanel()
        : this(embedded: false)
    {
    }

    /// <param name="embedded">
    /// True for the log hosted as the Missions panel's events feed, which has no glass of its own
    /// (<see cref="PanelBase(Color?, bool)"/>).
    /// </param>
    public EventLogPanel(bool embedded)
        : base(embedded: embedded)
    {
    }

    public override void _Ready()
    {
        var column = new VBoxContainer();
        column.AddThemeConstantOverride("separation", ShellPalette.SpaceSm);
        AddChild(column);

        var filterRow = new HBoxContainer();
        filterRow.AddThemeConstantOverride("separation", ShellPalette.SpaceSm);
        column.AddChild(filterRow);

        foreach (var (label, category, domain, icon) in Filters)
        {
            var captured = category;
            var button = new Button { Text = label, Icon = IconSlot.Load(domain, icon) };
            button.Pressed += () =>
            {
                _filter = captured;
                UpdateFilterButtons();

                // OnSnapshot only fires on a new snapshot reference, and the driver stops
                // producing those while paused — so a filter click while paused would otherwise
                // leave the previous filter's contents on screen indefinitely. Rebuild straight
                // from whatever we last saw instead of waiting for a snapshot that may not come
                // for a while (see Zone.Show, which solves the same problem the same way).
                if (_lastSnapshot is not null)
                {
                    Rebuild(_lastSnapshot);
                }
            };
            _filterButtons.Add(button);
            filterRow.AddChild(button);
        }

        _output = new RichTextLabel
        {
            BbcodeEnabled = true,
            ScrollFollowing = true,
            SizeFlagsVertical = SizeFlags.ExpandFill,
            FitContent = false,
        };
        _output.AddThemeFontSizeOverride("normal_font_size", ShellPalette.FontMicro);
        column.AddChild(_output);

        UpdateFilterButtons();
    }

    public override void OnSnapshot(WorldSnapshot snapshot)
    {
        _lastSnapshot = snapshot;

        // The kernel emits an event for a change (a run started or finished, a transfer, a
        // postponement first seen, a launch), not per tick: the shipped vessel left alone emits
        // about 240 an hour, and a busy one more. What keeps a rebuild cheap when the total does
        // move is that its cost is bounded by MaxRenderedEvents rather than by how many events the
        // kernel is holding. The guard skips deliveries that carry nothing new: a tick with no
        // event, a redundant re-delivery of the same totals, or a filter already applied.
        if (snapshot.TotalEventsEmitted == _lastTotal && _filter == _lastAppliedFilter)
        {
            return;
        }

        Rebuild(snapshot);
    }

    private void Rebuild(WorldSnapshot snapshot)
    {
        _lastTotal = snapshot.TotalEventsEmitted;
        _lastAppliedFilter = _filter;

        var dropped = snapshot.TotalEventsEmitted - snapshot.RecentEvents.Count;
        var matched = snapshot.RecentEvents.Where(e => _filter is null || e.Category == _filter).ToList();
        var hiddenByCap = System.Math.Max(0, matched.Count - MaxRenderedEvents);
        var shown = hiddenByCap > 0 ? matched.Skip(hiddenByCap) : matched;

        var text = new System.Text.StringBuilder();

        if (dropped > 0)
        {
            text.AppendLine($"[color=#{ShellPalette.TextFaint.ToHtml(false)}]─ {dropped} earlier events dropped ─[/color]");
        }

        if (hiddenByCap > 0)
        {
            text.AppendLine($"[color=#{ShellPalette.TextFaint.ToHtml(false)}]─ showing last {MaxRenderedEvents} of {matched.Count} matching events ─[/color]");
        }

        foreach (var e in shown)
        {
            text.AppendLine(Render(e));
        }

        if (matched.Count == 0 && dropped == 0)
        {
            text.AppendLine(
                $"[color=#{ShellPalette.TextDim.ToHtml(false)}]{Empty(snapshot)}[/color]");
        }

        _output.Text = text.ToString();
    }

    /// <summary>
    /// What an empty log says instead of nothing. Before the first event it is the campaign's first
    /// move: a new campaign opens paused at tick zero with nothing on screen saying so except a
    /// small PAUSED at the bottom corner, and the log is the largest empty surface in view. After
    /// that, it is a filter that matched nothing, said as such, so an empty pane is never mistaken
    /// for a vessel where nothing is happening.
    /// <para>
    /// The keys are the bindings <see cref="ShellActions"/> holds, and are written out here rather
    /// than read from it because the table carries no display names.
    /// </para>
    /// </summary>
    private string Empty(WorldSnapshot snapshot)
    {
        if (snapshot.TotalEventsEmitted == 0)
        {
            return "Nothing has happened yet: the vessel starts paused. Space runs it and . steps " +
                   "one tick. On the base graph, double-click a dashed slot to plan building it, " +
                   "and press F to fit the whole vessel in view.";
        }

        var name = Filters.First(f => f.Category == _filter).Label;
        return $"No {name} events among the last {snapshot.RecentEvents.Count}.";
    }

    /// <summary>
    /// The log's five-character tag for a postponement. Only the tag lives here: which reason an
    /// event records is the kernel's (<see cref="PostponeReasons.FromEventCode"/>), and the colour
    /// is <see cref="Conditions.Colour"/>'s. A reason with no tag of its own reads as a wait.
    /// </summary>
    private static string PostponeTag(PostponeReason reason) => reason switch
    {
        PostponeReason.InsufficientEnergy => "POWER",
        PostponeReason.Outranked => "RANK ",
        PostponeReason.ConditionNotMet => "COND ",
        PostponeReason.SafetyLock => "HELD ",
        PostponeReason.DestinationFull => "FULL ",
        PostponeReason.OutputRouteUnavailable => "BLOCK",
        _ => "WAIT ",
    };

    private static string Render(SimEvent e)
    {
        var faint = ShellPalette.TextFaint.ToHtml(false);
        var dim = ShellPalette.TextDim.ToHtml(false);
        var (code, color) = Tag(e);

        return $"[color=#{faint}]{Units.FormatSimTime(e.Tick)}[/color] " +
               $"[color=#{color.ToHtml(false)}]{code}[/color] " +
               $"{e.Subject.ToUpperInvariant()}[color=#{dim}]{Data(e)}[/color]";
    }

    /// <summary>
    /// Words <paramref name="latest"/> on <paramref name="label"/> as <see cref="Plain"/> does, in
    /// its <see cref="Tag"/> colour, or empties it in <see cref="ShellPalette.TextPrimary"/> when there
    /// is none: the Missions panel's ticker and its events card, written once so the two never word or
    /// colour one event differently. A label already showing the line is left alone.
    /// </summary>
    public static void ShowLatest(Label label, SimEvent? latest)
    {
        var text = latest is null ? "" : Plain(latest);
        if (label.Text != text)
        {
            label.Text = text;
            label.AddThemeColorOverride("font_color", latest is null ? ShellPalette.TextPrimary : Tag(latest).Colour);
        }
    }

    /// <summary>
    /// One event as the log words it, without the markup: for a single line drawn in one colour
    /// (<see cref="Tag"/>'s), the Missions panel's ticker and its events card. Worded here so a
    /// change to the log's wording reaches both and they never read differently from the log.
    /// </summary>
    public static string Plain(SimEvent e) =>
        $"{Units.FormatSimTime(e.Tick)} {Tag(e).Code.TrimEnd()} {e.Subject.ToUpperInvariant()}{Data(e)}";

    private static string Data(SimEvent e) => e.Data.Count == 0
        ? string.Empty
        : " " + string.Join(" ", e.Data.Select(kv => $"{kv.Key}={Units.Format(kv.Value)}"));

    /// <summary>
    /// An event's five-character code and the colour of its standing: the one table for a log
    /// line, shared with the Missions panel's events card and ticker so the same event never reads
    /// in two colours on one screen. A postponement takes <see cref="Conditions.Colour"/> of its
    /// reason.
    /// </summary>
    public static (string Code, Color Colour) Tag(SimEvent e)
    {
        // Every code has a case. A code that fell through to the default would render as a
        // colourless EVENT, which reads as "nothing happened" for something that did.
        //
        // The colour is the event's standing, in the shell's one vocabulary (UX-06; U3): green for
        // work done, ordinary text for routine events and for work held by a decision, amber for
        // work waiting on input or power, red only for output that cannot be put down. Every
        // postponement used to be red, so a healthy chain briefly short of ore scrolled past as an
        // emergency. A postponement takes the colour Conditions.Colour gives its reason, the one
        // the card and the inspector show for the same condition.
        return e.Code switch
        {
            EventCode.RunStarted => ("RUN  ", ShellPalette.StateOk),
            EventCode.RunCompleted => ("DONE ", ShellPalette.StateOk),
            EventCode.TransferStarted => ("HAUL ", ShellPalette.StateOk),
            EventCode.TransferCompleted => ("DONE ", ShellPalette.StateOk),
            EventCode.TaskCompleted => ("DONE ", ShellPalette.StateOk),
            EventCode.PlanCompleted => ("DONE ", ShellPalette.StateOk),
            EventCode.FacilityBuilt => ("BUILT", ShellPalette.StateOk),
            EventCode.ExpeditionReturned => ("BACK ", ShellPalette.StateOk),
            EventCode.ExpeditionLaunched => ("LAUNC", ShellPalette.TextPrimary),
            EventCode.ExpeditionCancelled => ("CANCL", ShellPalette.TextPrimary),
            EventCode.TaskQueued => ("QUEUE", ShellPalette.TextPrimary),
            EventCode.PlanCommitted => ("PLAN ", ShellPalette.TextPrimary),
            EventCode.PlanAmended => ("AMEND", ShellPalette.TextPrimary),
            EventCode.PriorityChanged => ("PRIO ", ShellPalette.TextPrimary),
            EventCode.Held => ("HELD ", ShellPalette.TextPrimary),
            EventCode.Released => ("RLSE ", ShellPalette.TextPrimary),
            EventCode.Cancelled => ("CANCL", ShellPalette.TextPrimary),
            EventCode.WorkMoved => ("MOVED", ShellPalette.TextPrimary),
            EventCode.StoryFlagRecorded => ("STORY", ShellPalette.TextPrimary),
            EventCode.ClaimAllocated => ("CLAIM", ShellPalette.TextPrimary),
            EventCode.SwitchOverStarted => ("SWTCH", ShellPalette.TextPrimary),
            EventCode.SwitchOverCompleted => ("SWTCH", ShellPalette.TextPrimary),
            EventCode.SwitchOverAbandoned => ("SWTCH", ShellPalette.TextPrimary),
            EventCode.AlertCleared => ("CLEAR", ShellPalette.TextPrimary),
            EventCode.PowerCapReached => ("POWER", ShellPalette.StateWarn),
            EventCode.PlanUnplannable => ("SHORT", ShellPalette.StateWarn),
            EventCode.AlertRaised => ("ALERT", ShellPalette.StateWarn),

            // A frozen belt is cargo it cannot put down, a fault. A facility with nothing it can
            // start is not, by itself: its postponement beside this line names why, in that
            // reason's own colour, and may well be a wait for ore.
            EventCode.AllTasksBlocked when e.Category == EventCategory.Logistics => ("BLOCK", ShellPalette.StateFault),
            EventCode.AllTasksBlocked => ("STALL", ShellPalette.TextPrimary),

            // Every postponement, in its reason's colour. The kernel says which reason an event
            // records, so a reason given an event later is coloured without an edit here.
            _ when PostponeReasons.FromEventCode(e.Code) is { } reason => (PostponeTag(reason), Conditions.Colour(reason)),
            _ => ("EVENT", ShellPalette.TextPrimary),
        };
    }

    private void UpdateFilterButtons()
    {
        for (var i = 0; i < _filterButtons.Count; i++)
        {
            _filterButtons[i].Disabled = Filters[i].Category == _filter;
        }
    }
}
