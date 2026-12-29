using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.Shell;
using Dimenship.ShellModel.Computing;
using Dimenship.ShellModel.Missions;
using Godot;

namespace Dimenship.Ui;

/// <summary>
/// The vessel's log, filterable by category, at one of two levels (<see cref="LogLevel"/>).
/// <para>
/// <b>Info, the default, is news in words</b>: a landing, a facility built, an order done or
/// short, an alert, a frozen belt (<see cref="EventNews.IsNews"/>), each as the sentence the Missions
/// card and ticker already show, with its time. <b>Verbose is the structured telemetry</b>: every
/// event in the kernel's own terms (<c>RUN FACTORY_A task=0.005 run=0.001</c>), honest about what it
/// dropped, which is where an engineer reads a run. The log once showed only that, so the largest
/// text surface in the console was ids and task numbers in front of whoever was watching; the
/// VERBOSE button beside the filters brings it back, and nothing is lost by the default.
/// </para>
/// <para>
/// <b>A trip has one line, as it ends, and a landing's carries a link to the trip</b> (mission replay spec) at
/// either level. The launch is a line at the verbose level only, and has no link. Every line of the <c>missions</c> filter has one too, which lists the campaign's trips from
/// the mission records (<see cref="TripLog"/>) and not from the events, because the events are a
/// window and a trip worth another look is often older than it.
/// </para>
/// </summary>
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
    private static readonly Filter[] Filters =
    {
        new("all", null, "control", "filter"),
        new("production", EventCategory.Production, "status", "active"),
        new("power", EventCategory.Power, "status", "energy"),
        new("fault", EventCategory.Fault, "status", "alert"),
        new("missions", null, "status", "outgoing", Trips: true),
    };

    /// <summary>
    /// One of the log's filters. <see cref="Trips"/> is the one that is no filter of the events: it lists
    /// the campaign's trips instead of them.
    /// </summary>
    private sealed record Filter(string Label, EventCategory? Category, string Domain, string Icon, bool Trips = false);

    private readonly List<Button> _filterButtons = new();

    private ShellContext? _context;
    private Button _verboseButton = null!;

    private Filter _filter = Filters[0];
    private long _lastTotal = -1;
    private Filter? _lastAppliedFilter;
    private bool _lastAppliedVerbose;
    private bool _lastAppliedHeld;

    /// <summary>The level in force: the context's, and info for a log mounted with none.</summary>
    private bool Verbose => _context?.Verbose == true;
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

    /// <summary>
    /// Keeps the context, on which the level is parked (<see cref="LogLevel"/>), and shows it on the
    /// button. A mount follows <c>_Ready</c>, so the button exists.
    /// </summary>
    public override void OnMount(ShellContext context)
    {
        _context = context;
        _verboseButton.SetPressedNoSignal(context.Verbose);
    }

    public override void _Ready()
    {
        var column = new VBoxContainer();
        column.AddThemeConstantOverride("separation", ShellPalette.SpaceSm);
        AddChild(column);

        var filterRow = new HBoxContainer();
        filterRow.AddThemeConstantOverride("separation", ShellPalette.SpaceSm);
        column.AddChild(filterRow);

        foreach (var filter in Filters)
        {
            var button = new Button { Text = filter.Label, Icon = IconSlot.Load(filter.Domain, filter.Icon) };
            button.Pressed += () =>
            {
                _filter = filter;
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

        // The level, apart from the category filters it combines with: pressed is verbose. A toggle
        // and not a fifth filter, because a filter narrows what is shown and this changes its terms.
        _verboseButton = new Button
        {
            Text = "verbose",
            ToggleMode = true,
            TooltipText = "Every event in the kernel's own terms. Off: news only, in words.",
        };
        _verboseButton.Toggled += pressed =>
        {
            if (_context is not null)
            {
                _context.Parked.Get<LogLevel>().Verbose = pressed;
            }

            // Rebuilt at once for the reason a filter press is: a paused vessel sends no snapshot.
            if (_lastSnapshot is not null)
            {
                Rebuild(_lastSnapshot);
            }
        };
        filterRow.AddChild(new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill });
        filterRow.AddChild(_verboseButton);

        _output = new RichTextLabel
        {
            BbcodeEnabled = true,
            ScrollFollowing = true,
            SizeFlagsVertical = SizeFlags.ExpandFill,
            FitContent = false,
        };
        _output.AddThemeFontSizeOverride("normal_font_size", ShellPalette.FontMicro);
        _output.MetaClicked += OnLink;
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
        // The level is the shell's and another log may have changed it (the console's and the
        // inspector zone's can both show one), so it is compared like the filter and the button
        // follows it.
        // Whether SIMULATE is held is no event's to tell: a run ends, an order is held and a simulation closes without one.
        // Left out, the link would read COMPUTER BUSY beside a panel that says READY for as long as nothing else happened.
        if (snapshot.TotalEventsEmitted == _lastTotal && _filter == _lastAppliedFilter && Verbose == _lastAppliedVerbose
            && SimulationHeld(snapshot) == _lastAppliedHeld)
        {
            return;
        }

        _verboseButton.SetPressedNoSignal(Verbose);

        Rebuild(snapshot);
    }

    private static bool SimulationHeld(WorldSnapshot snapshot) => SimulationGate.Hold(snapshot) is not null;

    private void Rebuild(WorldSnapshot snapshot)
    {
        _lastAppliedHeld = SimulationHeld(snapshot);
        _lastTotal = snapshot.TotalEventsEmitted;
        _lastAppliedFilter = _filter;
        var verbose = _lastAppliedVerbose = Verbose;

        if (_filter.Trips)
        {
            Write(Trips(snapshot));
            return;
        }

        // What the kernel's window no longer holds is said at the verbose level only: at info it is
        // a count of routine events nobody was shown, and the news it may include is still on the
        // Missions card, which keeps the latest past the window.
        var dropped = verbose ? snapshot.TotalEventsEmitted - snapshot.RecentEvents.Count : 0;
        var matched = snapshot.RecentEvents
            .Where(e => (_filter.Category is null || e.Category == _filter.Category) && (verbose || EventNews.IsNews(e)))
            .ToList();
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
            text.AppendLine((verbose ? Render(e) : RenderNews(e, snapshot)) + LinkOf(e, snapshot));
        }

        if (matched.Count == 0 && dropped == 0)
        {
            text.AppendLine(
                $"[color=#{ShellPalette.TextDim.ToHtml(false)}]{Empty(snapshot)}[/color]");
        }

        Write(text.ToString());
    }

    /// <summary>
    /// Puts the lines on screen, and leaves a log that already shows them alone: setting the text
    /// scrolls it to its end and drops the link under the pointer, and the missions filter's lines are
    /// the same through hundreds of events that are not about a trip.
    /// </summary>
    private void Write(string text)
    {
        if (_written != text)
        {
            _written = text;
            _output.Text = text;
        }
    }

    /// <summary>What <see cref="Write"/> last put on screen. Kept because the label hands its text back as a copy.</summary>
    private string? _written;

    /// <summary>
    /// Every trip of the campaign, a line each, whatever the level: the events' cap does not apply,
    /// because a list that dropped its oldest trips would be the window this filter is here to get round.
    /// </summary>
    private string Trips(WorldSnapshot snapshot)
    {
        var rows = TripLog.Of(snapshot, _context!.Catalog);
        if (rows.Count == 0)
        {
            return $"[color=#{ShellPalette.TextDim.ToHtml(false)}]No trips yet. A Launch Pad sends one.[/color]";
        }

        var text = new System.Text.StringBuilder();
        foreach (var row in rows)
        {
            text.AppendLine(
                Line(row.LaunchedAt, ShellPalette.TextPrimary, row.Sentence) + Link(row.Id, row.Link)
                + SimulateOf(row));
        }

        return text.ToString();
    }

    /// <summary>
    /// A trip's SIMULATE, in words with nothing to press while the computer has no room for one (<see cref="TripRow.SimulateBusy"/>): a link
    /// cannot be disabled, and one that did nothing would teach the player that links here do nothing.
    /// </summary>
    private static string SimulateOf(TripRow row) => row switch
    {
        { SimulateBusy: true } => $"  [color=#{ShellPalette.TextFaint.ToHtml(false)}]{SimulationWords.Busy}[/color]",
        { Simulate: true } => Linked($"{SimulatePrefix}{Target(row.Id)}", SimulationWords.Simulate),
        _ => "",
    };

    private string LinkOf(SimEvent e, WorldSnapshot snapshot) =>
        TripLog.LinkOf(e, snapshot, _context!.Catalog) is { } trip ? Link(trip.Id, trip.Link) : "";

    /// <summary>
    /// A line's link to its trip, or nothing. The accent colour as well as the underline, because the
    /// underline alone is a hairline at the log's size and the word has to read as something to press.
    /// </summary>
    private static string Link(MissionId id, TripLink link) => link == TripLink.None
        ? ""
        : Linked(Target(id), link == TripLink.Watch ? "WATCH" : "REPLAY");

    private static string Linked(string target, string word) =>
        $"  {Opens(target)}[color=#{ShellPalette.Accent.ToHtml(false)}]{word}[/color]{Closes}";

    /// <summary>A trip's own link's target, its bare number.</summary>
    private static string Target(MissionId id) => id.Value.ToString(CultureInfo.InvariantCulture);

    /// <summary>How a link to <paramref name="target"/> opens in the text written, and how every link closes: <see cref="LinkPlace"/> looks for both.</summary>
    private static string Opens(string target) => $"[url={target}]";

    private const string Closes = "[/url]";

    /// <summary>
    /// What a SIMULATE link's target starts with, before its trip's number (trip simulation spec, Decision 11). A trip's
    /// own link is the bare number, so the two cannot be taken for each other: a simulation opened where a replay was
    /// asked would be a setup screen over a trip the player meant to watch.
    /// </summary>
    private const string SimulatePrefix = "simulate:";

    /// <summary>
    /// Where the link to <paramref name="trip"/> stands in the log as drawn, in the output's own coordinates, or null
    /// while it is not on screen: no line links to the trip, or the line is scrolled out of the output. For the
    /// rehearsal, whose press of REPLAY has to be a real click at a place, since opening a replay by code would pass
    /// a run over a link no pointer can reach.
    /// <para>
    /// <b>The label is asked what stands under the place before it is answered</b>
    /// (<see cref="Control.GetCursorShape"/>, which a <see cref="RichTextLabel"/> answers with a click's own hit test).
    /// The engine says where a line stands and never where a link does, so the place along the line is reckoned from
    /// the words before the link at the output's font, and a reckoning the label does not confirm is no place: a click
    /// beside the link would be a press that did nothing, reported as one made.
    /// </para>
    /// </summary>
    public (Control Output, Vector2 At)? LinkPlace(MissionId trip)
    {
        if (_written is null || !_output.IsVisibleInTree())
        {
            return null;
        }

        var opening = Opens(Target(trip));
        var written = _written.Split('\n');
        var row = Array.FindIndex(written, line => line.Contains(opening, StringComparison.Ordinal));
        var parsed = _output.GetParsedText();
        var shown = parsed.Split('\n');
        if (row < 0 || row >= shown.Length)
        {
            return null;
        }

        // The words before the link are the line as written with its tags left out, which is how the label counts them.
        var opens = written[row].IndexOf(opening, StringComparison.Ordinal);
        var closes = written[row].IndexOf(Closes, opens, StringComparison.Ordinal);
        if (closes < 0)
        {
            return null;
        }

        var before = Tags().Replace(written[row][..opens], "");
        var word = Tags().Replace(written[row][opens..closes], "");
        if (word.Length == 0 || before.Length + word.Length > shown[row].Length
            || !shown[row].AsSpan(before.Length).StartsWith(word, StringComparison.Ordinal))
        {
            return null;
        }

        // The middle letter of the word, as a character of the whole text: the lines before it and a break each.
        var character = shown.Take(row).Sum(line => line.Length + 1) + before.Length + (word.Length / 2);
        var line = _output.GetCharacterLine(character);
        if (line < 0)
        {
            return null;
        }

        var font = _output.GetThemeFont("normal_font");
        var size = _output.GetThemeFontSize("normal_font_size");
        var from = _output.GetLineRange(line).X;
        var inset = _output.GetThemeStylebox("normal").GetOffset();
        var at = new Vector2(
            inset.X + font.GetStringSize(parsed[from..character], HorizontalAlignment.Left, -1, size).X
                + (font.GetStringSize(parsed.Substring(character, 1), HorizontalAlignment.Left, -1, size).X / 2f),
            inset.Y + _output.GetLineOffset(line) - (float)_output.GetVScrollBar().Value + (_output.GetLineHeight(line) / 2f));

        return at.Y >= 0f && at.Y < _output.Size.Y && _output.GetCursorShape(at) == CursorShape.PointingHand
            ? (_output, at)
            : null;
    }

    /// <summary>A tag of the log's markup, which the label draws none of and counts none of.</summary>
    [System.Text.RegularExpressions.GeneratedRegex(@"\[[^\]]*\]")]
    private static partial System.Text.RegularExpressions.Regex Tags();

    /// <summary>
    /// A link was pressed. The links written are <see cref="Link"/>'s, whose target is a mission's number, and a trip's
    /// SIMULATE, whose target is that number after <see cref="SimulatePrefix"/>.
    /// </summary>
    private void OnLink(Variant meta)
    {
        var target = meta.AsString();
        var simulate = target.StartsWith(SimulatePrefix, StringComparison.Ordinal);
        if (!long.TryParse(simulate ? target[SimulatePrefix.Length..] : target, NumberStyles.None, CultureInfo.InvariantCulture, out var id))
        {
            return;
        }

        if (simulate)
        {
            _context?.Actions.SimulationRequested(new MissionId(id));
        }
        else
        {
            _context?.Actions.MissionRequested(new MissionId(id));
        }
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
                   "one tick. On the base graph, click a dashed slot to build it, " +
                   "and press F to fit the whole vessel in view.";
        }

        var name = _filter.Label;
        if (Verbose)
        {
            return $"No {name} events among the last {snapshot.RecentEvents.Count}.";
        }

        return _filter.Category is null
            ? "Nothing to report yet. VERBOSE shows every event."
            : $"No {name} news yet. VERBOSE shows every event.";
    }

    /// <summary>
    /// One event at the info level: its time, then <see cref="EventNews.Sentence"/>, in the colour
    /// <see cref="Tag"/> gives the event, so a line here and the same news on the Missions card read
    /// alike. Only called for news, which always has a sentence; the raw line is the fallback, never
    /// an empty row.
    /// </summary>
    private string RenderNews(SimEvent e, WorldSnapshot snapshot)
    {
        if (EventNews.Sentence(e, snapshot, _context!.Catalog) is not { } sentence)
        {
            return Render(e);
        }

        return Line(e.Tick, Tag(e).Colour, sentence);
    }

    /// <summary>A line in words: its time, faint, and its sentence. The news and the trips read alike by sharing it.</summary>
    private static string Line(long tick, Color colour, string sentence) =>
        $"[color=#{ShellPalette.TextFaint.ToHtml(false)}]{Units.FormatSimTime(tick)}[/color] " +
        $"[color=#{colour.ToHtml(false)}]{sentence}[/color]";

    /// <summary>
    /// The log's five-character tag for a postponement. Only the tag lives here: which reason an
    /// event records is the kernel's (<see cref="PostponeReasons.FromEventCode"/>), and the colour
    /// is <see cref="Conditions.Colour"/>'s. A reason with no tag of its own reads as a wait.
    /// </summary>
    private static string PostponeTag(PostponeReason reason) => reason switch
    {
        PostponeReason.InsufficientEnergy => "POWER",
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
    /// Shows <paramref name="sentence"/>, the words <c>EventNews.Sentence</c> gives
    /// <paramref name="news"/>, on <paramref name="label"/> in the event's <see cref="Tag"/> colour,
    /// or empties it in <see cref="ShellPalette.TextPrimary"/> when there is none: the Missions panel's
    /// ticker and its events card, written once so the two never colour one event differently. They
    /// once showed the log's own line (<c>T+00:06:43 LAUNC DOCK_A mission=0.001</c>), the engineer's
    /// view, in front of an audience; the log keeps it. A label already showing the line is left alone.
    /// </summary>
    public static void ShowNews(Label label, SimEvent? news, string? sentence)
    {
        var text = news is null ? "" : sentence ?? "";
        if (label.Text != text)
        {
            label.Text = text;
            label.AddThemeColorOverride("font_color", news is null ? ShellPalette.TextPrimary : Tag(news).Colour);
        }
    }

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
            EventCode.OrderCompleted => ("DONE ", ShellPalette.StateOk),
            EventCode.JobStarted => ("JOB  ", ShellPalette.StateOk),
            EventCode.JobFinished => ("DONE ", ShellPalette.StateOk),
            EventCode.FacilityBuilt => ("BUILT", ShellPalette.StateOk),
            EventCode.SpaceReady => ("SPACE", ShellPalette.StateOk),
            EventCode.ExpeditionReturned => ("BACK ", ShellPalette.StateOk),
            EventCode.BotEnrolled => ("BOT  ", ShellPalette.StateOk),
            EventCode.SiteFound => ("FOUND", ShellPalette.StateOk),
            EventCode.ExpeditionLaunched => ("LAUNC", ShellPalette.TextPrimary),
            EventCode.ExpeditionCancelled => ("CANCL", ShellPalette.TextPrimary),
            EventCode.StoryFlagRecorded => ("STORY", ShellPalette.TextPrimary),
            EventCode.SpacePreparationStarted => ("PREP ", ShellPalette.TextPrimary),
            EventCode.AlertCleared => ("CLEAR", ShellPalette.TextPrimary),

            // Ordinary text and not amber: nothing in the vessel waits for a location that ran out.
            EventCode.LocationObsolete => ("OBSOL", ShellPalette.TextPrimary),
            EventCode.PowerCapReached => ("POWER", ShellPalette.StateWarn),
            EventCode.AlertRaised => ("ALERT", ShellPalette.StateWarn),
            EventCode.ExpeditionLost => ("LOST ", ShellPalette.StateFault),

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
            _filterButtons[i].Disabled = Filters[i] == _filter;
        }
    }
}

/// <summary>
/// Whether the shell shows its developer's readings: the event log's every event in the kernel's own terms, the status
/// bar's tick and stratum, and the schematic id beside an unbuilt slot's requirement. Off is <b>info</b>, the default:
/// news alone, in words. One level for the whole shell, so the log and the bar under it cannot differ. Parked because the
/// log is freed on each console switch, and not a setting: a campaign opens at info whoever last looked at the log.
/// </summary>
public sealed class LogLevel : IParked
{
    public static ParkedLifetime Lifetime => ParkedLifetime.Session;

    public bool Verbose { get; set; }
}
