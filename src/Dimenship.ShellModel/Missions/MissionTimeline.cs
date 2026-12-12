using Dimenship.Core.State;
using Dimenship.Shell;

namespace Dimenship.ShellModel.Missions;

/// <summary>What an actor is doing during a timeline event. Members are appended, never inserted.</summary>
public enum TimelineEventKind { Move, Hold, Wait, Sample, Alarm, Mine, Return }

/// <summary>
/// One thing an actor does during the Working phase. <see cref="Start"/> and <see cref="End"/> are
/// permille of the phase, as every ratio here is, so a pose is a pure function of the moment and
/// holds no float. An event that stands still has <see cref="From"/> equal to <see cref="To"/>.
/// </summary>
public sealed record TimelineEvent(TimelineEventKind Kind, string From, string To, int Start, int End);

/// <summary>
/// A point <see cref="Permille"/> of the way from one place to another. The stage draws it by
/// looking both places up in the scene's sidecar, so a place named here and missing there is a
/// scene bug, not a pose the model could have caught.
/// </summary>
public sealed record Leg(string From, string To, int Permille);

/// <summary>
/// What the bot and the patrol do across a trip's Working phase, as ordered, non-overlapping lists
/// of events. It exists so the animation is read from one authored layout and never decides for
/// itself where anyone stands: an actor that could be anywhere between events would jump on the
/// frame an event ended.
/// </summary>
/// <remarks>
/// The lists compare by reference, as every record holding a list does here; compare them by
/// sequence. An empty bot list is a bot that never left the landing, which is what a program that
/// does nothing at the site looks like, and the bot then stands at the landing for the whole span.
/// </remarks>
public sealed record MissionTimeline(IReadOnlyList<TimelineEvent> Bot, IReadOnlyList<TimelineEvent> Patrol)
{
    /// <summary>Where a bot with no events stands: every scene places the craft's landing.</summary>
    private const string Landing = SceneArtSerializer.Landing;

    /// <summary>
    /// Every place an event starts or ends at, each once. The craft's approach and landing are not
    /// listed: a scene that lacks either is refused when its sidecar is read. Answered here, once,
    /// so the panel that refuses a scene missing one and the test that holds the shipped scenes to
    /// it read the same list.
    /// </summary>
    public IEnumerable<string> Places => Bot.Concat(Patrol).SelectMany(e => new[] { e.From, e.To }).Distinct();

    /// <summary>Where the bot is at <paramref name="permille"/> of the Working phase, and what it is doing.</summary>
    public (Leg Where, TimelineEventKind Doing) BotAt(int permille) =>
        Bot.Count == 0
            ? (new Leg(Landing, Landing, 0), TimelineEventKind.Hold)
            : Resolve(Bot, permille);

    /// <summary>Where the patrol is at <paramref name="permille"/>, or null for a site with none.</summary>
    public Leg? PatrolAt(int permille) => Patrol.Count == 0 ? null : Resolve(Patrol, permille).Where;

    /// <summary>
    /// Inside an event, the way through it. Between events or after the last, standing at the
    /// previous event's end; before the first, at its start. Standing is <see cref="TimelineEventKind.Hold"/>
    /// whatever the neighbouring event was, so a bot that has finished mining is not drawn mining.
    /// </summary>
    private static (Leg Where, TimelineEventKind Doing) Resolve(IReadOnlyList<TimelineEvent> events, int permille)
    {
        TimelineEvent? previous = null;
        foreach (var e in events)
        {
            if (permille < e.Start)
                break;
            if (permille < e.End)
                return (new Leg(e.From, e.To, (permille - e.Start) * 1000 / (e.End - e.Start)), e.Kind);
            previous = e;
        }

        var place = previous?.To ?? events[0].From;
        return (new Leg(place, place, 0), TimelineEventKind.Hold);
    }
}

/// <summary>
/// Where the craft, the bot and the patrol are at one moment of a trip, as legs the stage draws.
/// </summary>
/// <remarks>
/// The bot is null while it is aboard: until the craft has landed and after it has lifted, no bot
/// stands on the ground, and drawing one anyway would put it in two places. The patrol keeps its
/// place through the phases outside the work, at the start of its list before and at the end after,
/// so it never pops in at the landing.
/// </remarks>
public sealed record StagePose(Leg Craft, Leg? Bot, TimelineEventKind? Doing, Leg? Patrol)
{
    private const string Approach = SceneArtSerializer.Approach, Landing = SceneArtSerializer.Landing;

    /// <summary>The bot has set the alarm off, which is the ring and the header's <c>ALARM</c>.</summary>
    public bool Alarm => Doing == TimelineEventKind.Alarm;

    /// <summary>
    /// The pose of a trip at <paramref name="moment"/>. A cancelled or lost trip has no moment (see
    /// <see cref="TripClock"/>), so asking for one is a bug in the caller, not a pose to invent.
    /// </summary>
    public static StagePose At(TripMoment moment, MissionTimeline timeline)
    {
        switch (moment.Phase)
        {
            case MissionPhase.Preparing:
                return new StagePose(new Leg(Approach, Approach, 0), null, null, timeline.PatrolAt(0));
            case MissionPhase.Outbound:
                return new StagePose(new Leg(Approach, Landing, moment.PhasePermille), null, null, timeline.PatrolAt(0));
            case MissionPhase.Working:
                var (where, doing) = timeline.BotAt(moment.PhasePermille);
                return new StagePose(new Leg(Landing, Landing, 0), where, doing, timeline.PatrolAt(moment.PhasePermille));
            case MissionPhase.Inbound:
                return new StagePose(new Leg(Landing, Approach, moment.PhasePermille), null, null, timeline.PatrolAt(1000));
            case MissionPhase.Unloading:
            case MissionPhase.Delivered:
                return new StagePose(new Leg(Approach, Approach, 0), null, null, timeline.PatrolAt(1000));
            default:
                throw new ArgumentOutOfRangeException(nameof(moment), moment.Phase, "A trip with no moment has no pose.");
        }
    }
}
