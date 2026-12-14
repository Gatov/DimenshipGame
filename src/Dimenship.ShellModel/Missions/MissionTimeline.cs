using Dimenship.Core.State;
using Dimenship.Shell;

namespace Dimenship.ShellModel.Missions;

/// <summary>What an actor is doing during a timeline event. Members are appended, never inserted.</summary>
/// <see cref="Fly"/>, <see cref="Cut"/>, <see cref="Collect"/> and <see cref="Unload"/> are the
/// space miner's sortie (the space mining bot spec): it flies to a rock, cuts it with its laser,
/// gathers the spall on its collector, flies back and unloads into the craft.
public enum TimelineEventKind { Move, Hold, Wait, Sample, Alarm, Mine, Return, Fly, Cut, Collect, Unload }

/// <summary>
/// One thing an actor does during the Working phase. <see cref="Start"/> and <see cref="End"/> are
/// permille of the phase, as every ratio here is, so a pose is a pure function of the moment and
/// holds no float. An event that stands still has <see cref="From"/> equal to <see cref="To"/>.
/// <para>
/// <see cref="Face"/> is the place the bot faces at the end of a <see cref="TimelineEventKind.Fly"/>
/// and throughout a <see cref="TimelineEventKind.Cut"/>, <see cref="TimelineEventKind.Collect"/>
/// or <see cref="TimelineEventKind.Unload"/>: the rock it works, or the craft it unloads into. A
/// walking bot faces nothing, and leaves it null.
/// </para>
/// </summary>
public sealed record TimelineEvent(TimelineEventKind Kind, string From, string To, int Start, int End, string? Face = null)
{
    /// <summary>What the bot faces through this event: its <see cref="Face"/>, or else where it goes.</summary>
    public string Faces => Face ?? To;
}

/// <summary>
/// A point <see cref="Permille"/> of the way from one place to another. The stage draws it by
/// looking both places up in the scene's sidecar, so a place named here and missing there is a
/// scene bug, not a pose the model could have caught.
/// </summary>
public sealed record Leg(string From, string To, int Permille)
{
    /// <summary>
    /// The place the bot looks at <paramref name="place"/> from. Each end of a leg is looked at
    /// from the other, so facing ahead and facing back are the leg's own direction and its exact
    /// reverse, and the flip between them is a true half turn. Any other place is looked at from
    /// the end the bot is nearer: the stand-off for the rock it turns to face, the dock for the
    /// craft.
    /// </summary>
    /// <remarks>
    /// The final review found the stage looking from where the bot is drawn, a point rounded to
    /// whole scene units: in the flip the two places lie either side of it, so the two headings
    /// came out a hair over and under a half turn by turns, and the drone swung one way on one
    /// frame and the other way on the next. Places named here are fixed for a whole turn, so a turn
    /// goes one way from its start to its end.
    /// </remarks>
    public string Viewpoint(string place) =>
        From == To ? From
        : place == To ? From
        : place == From ? To
        : Permille < 500 ? From : To;
}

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
/// <see cref="BotGlyph"/> names the glyph the stage stands the bot as: the archive's walker is
/// <c>bot</c> and the Rift's space miner <c>miner</c>, so a site's look is the timeline's to say.
/// </remarks>
public sealed record MissionTimeline(IReadOnlyList<TimelineEvent> Bot, IReadOnlyList<TimelineEvent> Patrol, string BotGlyph = "bot")
{
    /// <summary>Where a bot with no events stands: every scene places the craft's landing.</summary>
    private const string Landing = SceneArtSerializer.Landing;

    /// <summary>
    /// Every place an event starts or ends at or faces, each once. The craft's landing is not
    /// listed: a scene that lacks it is refused when its sidecar is read. Answered here, once,
    /// so the panel that refuses a scene missing one and the test that holds the shipped scenes to
    /// it read the same list.
    /// </summary>
    /// A place only faced counts: the stage looks it up as surely as a place stood on, and a
    /// sidecar missing a rock would otherwise pass this guard and fail on every frame of a sortie.
    public IEnumerable<string> Places => Bot.Concat(Patrol)
        .SelectMany(e => new[] { e.From, e.To, e.Face }.OfType<string>())
        .Distinct();

    /// <summary>Where the bot is at <paramref name="permille"/> of the Working phase, and what it is doing.</summary>
    public (Leg Where, TimelineEventKind Doing) BotAt(int permille)
    {
        var (where, doing, _) = BotWithFacing(permille);
        return (where, doing);
    }

    /// <summary>
    /// <see cref="BotAt"/>, and which way the bot faces: non-null only while it flies, cuts,
    /// collects or unloads, which are the events that name a <see cref="TimelineEvent.Face"/>.
    /// </summary>
    public (Leg Where, TimelineEventKind Doing, Facing? Facing) BotWithFacing(int permille)
    {
        if (Bot.Count == 0)
            return (new Leg(Landing, Landing, 0), TimelineEventKind.Hold, null);

        var (where, doing, inside, progress, before) = Resolve(Bot, permille);
        return (where, doing, inside is null ? null : FacingIn(inside, progress, before));
    }

    /// <summary>
    /// Which way the bot faces <paramref name="progress"/> permille through <paramref name="inside"/>,
    /// the event after <paramref name="before"/> (null for the first): a flight starts by turning
    /// from whatever the last event faced, so the drone never snaps from the rock to the dock.
    /// </summary>
    public static Facing? FacingIn(TimelineEvent inside, int progress, TimelineEvent? before) => inside.Kind switch
    {
        TimelineEventKind.Fly => FlightProfile.FacingAt(inside, progress, before?.Faces),
        TimelineEventKind.Cut or TimelineEventKind.Collect or TimelineEventKind.Unload =>
            new Facing(inside.Faces, null, 0, Burning: false),
        _ => null,
    };

    /// <summary>Where the bot is <paramref name="progress"/> permille through <paramref name="inside"/>.</summary>
    public static Leg LegIn(TimelineEvent inside, int progress) => new(
        inside.From, inside.To, inside.Kind == TimelineEventKind.Fly ? FlightProfile.Distance(progress) : progress);

    /// <summary>Where the patrol is at <paramref name="permille"/>, or null for a site with none.</summary>
    public Leg? PatrolAt(int permille) => Patrol.Count == 0 ? null : Resolve(Patrol, permille).Where;

    /// <summary>
    /// Inside an event, the way through it. Between events or after the last, standing at the
    /// previous event's end; before the first, at its start. Standing is <see cref="TimelineEventKind.Hold"/>
    /// whatever the neighbouring event was, so a bot that has finished mining is not drawn mining.
    /// A <see cref="TimelineEventKind.Fly"/> is eased along its leg by
    /// <see cref="FlightProfile.Distance"/>, so the bot speeds up and slows down rather than
    /// gliding; every other kind moves at one speed. The event it is inside, and how far through
    /// it in permille, come back with it, for the facing.
    /// </summary>
    private static (Leg Where, TimelineEventKind Doing, TimelineEvent? Inside, int Progress, TimelineEvent? Before) Resolve(
        IReadOnlyList<TimelineEvent> events, int permille)
    {
        TimelineEvent? previous = null;
        foreach (var e in events)
        {
            if (permille < e.Start)
                break;
            if (permille < e.End)
            {
                var progress = ShellMath.Permille(permille - e.Start, e.End - e.Start);
                return (LegIn(e, progress), e.Kind, e, progress, previous);
            }

            previous = e;
        }

        var place = previous?.To ?? events[0].From;
        return (new Leg(place, place, 0), TimelineEventKind.Hold, null, 0, previous);
    }
}

/// <summary>
/// Where the craft, the bot and the patrol are at one moment of a trip: the craft's presence at its
/// station (it stands on <c>landing</c> whenever it is shown), and the bot and the patrol as legs.
/// </summary>
/// <remarks>
/// The bot is null while it is aboard: until the craft has shifted in and after it has shifted out,
/// no bot stands on the ground, and drawing one anyway would put it in two places. The patrol keeps
/// its place through the phases outside the work, at the start of its list before and at the end
/// after, so it never pops in at the landing. <see cref="BotFacing"/> is set only while the bot
/// flies, cuts, collects or unloads (see <see cref="FlightProfile"/>); a walker, and a bot standing
/// between events, faces nothing and is drawn upright. The craft was a leg from <c>approach</c> to
/// <c>landing</c> until it moved by dimensional shift (rift mining animation spec, Decision 7).
/// </remarks>
public sealed record StagePose(CraftShift Craft, Leg? Bot, TimelineEventKind? Doing, Leg? Patrol, Facing? BotFacing = null)
{
    /// <summary>The bot has set the alarm off, which is the ring and the header's <c>ALARM</c>.</summary>
    public bool Alarm => Doing == TimelineEventKind.Alarm;

    /// <summary>
    /// The pose of a trip at <paramref name="moment"/>, its craft shifting by the moment alone
    /// (<see cref="CraftShift.Of"/>): a card's, or the demo's, which is tick-locked.
    /// </summary>
    public static StagePose At(TripMoment moment, MissionTimeline timeline) => At(moment, timeline, CraftShift.Of(moment));

    /// <summary>
    /// The pose of a trip at <paramref name="moment"/> with its craft at <paramref name="craft"/>,
    /// which the feed reads in real time (<see cref="CraftShift.At"/>). A cancelled or lost trip has
    /// no moment (see <see cref="TripClock"/>), so asking for one is a bug in the caller, not a pose
    /// to invent.
    /// </summary>
    public static StagePose At(TripMoment moment, MissionTimeline timeline, CraftShift craft)
    {
        switch (moment.Phase)
        {
            case MissionPhase.Preparing:
            case MissionPhase.Outbound:
                return new StagePose(craft, null, null, timeline.PatrolAt(0));
            case MissionPhase.Working:
                var (where, doing, facing) = timeline.BotWithFacing(moment.PhasePermille);
                return new StagePose(craft, where, doing, timeline.PatrolAt(moment.PhasePermille), facing);
            case MissionPhase.Inbound:
            case MissionPhase.Unloading:
            case MissionPhase.Delivered:
                return new StagePose(craft, null, null, timeline.PatrolAt(1000));
            default:
                throw new ArgumentOutOfRangeException(nameof(moment), moment.Phase, "A trip with no moment has no pose.");
        }
    }
}
