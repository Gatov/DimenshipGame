using Dimenship.Core.State;
using Dimenship.Shell;

namespace Dimenship.ShellModel.Missions;

/// <summary>What an actor is doing during a timeline event. Members are appended, never inserted.
/// <see cref="Fly"/>, <see cref="Cut"/>, <see cref="Collect"/> and <see cref="Unload"/> are the
/// space miner's work at a rock (the space mining bot spec; its legs are the run's, mining bot programs spec): it flies
/// to a rock, cuts it with its laser, gathers the spall on its collector, flies back and unloads into the craft.
/// <see cref="Hover"/> to <see cref="Drop"/> are the evidence bot's (the covert mission's spec): it flies the corridor, looks
/// about, rises to the ceiling, grips it, clings there and lets go. <c>Hover</c> is not <see cref="Fly"/>, whose turn end over
/// end is a miner's in free fall.
/// </summary>
public enum TimelineEventKind { Move, Hold, Fly, Cut, Collect, Unload, Hover, Look, Rise, Grip, Cling, Drop }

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
/// What the bots do across a trip's Working phase, as ordered, non-overlapping lists
/// of events. It exists so the animation is read from one authored layout and never decides for
/// itself where anyone stands: an actor that could be anywhere between events would jump on the
/// frame an event ended.
/// </summary>
/// <remarks>
/// The lists compare by reference, as every record holding a list does here; compare them by
/// sequence. An empty bot list is a bot that never left the landing, which is what a program that
/// does nothing at the site looks like, and the bot then stands at the landing for the whole span.
/// <see cref="BotGlyph"/> names the glyph the stage stands the bot as, so a site's look is the timeline's to say.
/// <para>
/// <b>A crew is a lane per bot</b> (launch holoscreen spec, step B). <see cref="Bot"/> is the first
/// lane, and <see cref="FurtherLanes"/> the rest, one per bot past the first, in the crew's order;
/// <see cref="Lanes"/> is the whole crew. The further lanes are a defaulted parameter rather than a
/// list replacing <see cref="Bot"/>, so every timeline of one bot (the corridor's, the
/// launch screen's empty one) is the record it was, and a one-bot timeline has no further lanes at
/// all, not an empty list that would compare differently. Every lane shares one bot glyph.
/// </para>
/// <para>
/// <see cref="Covert"/> is what a trip that must not be seen has beside its bot's path, and null for every other: the
/// stage then draws the scene's ghost craft and its ripple in place of a craft on station.
/// </para>
/// </remarks>
public sealed record MissionTimeline(
    IReadOnlyList<TimelineEvent> Bot,
    string BotGlyph = "miner",
    IReadOnlyList<IReadOnlyList<TimelineEvent>>? FurtherLanes = null,
    CovertTrip? Covert = null,
    long WorkTicks = 0)
{
    /// <summary>Where a bot with no events stands: every scene places the craft's landing.</summary>
    private const string Landing = SceneArtSerializer.Landing;

    /// <summary>The permille at which the Working phase ends, which a lane flying to the end reaches.</summary>
    private const int WorkEnd = 1000;

    /// <summary>
    /// Every flying bot's events, one list per bot: <see cref="Bot"/> first, then
    /// <see cref="FurtherLanes"/>. At a rock field it is one lane per bot of the run (<c>DemoTimelines.Rift</c>), laid
    /// from each bot's legs; it is one for every timeline with no further lanes.
    /// </summary>
    /// <remarks>
    /// Worked out on each read, not stored, so a <c>with</c> that replaces <see cref="Bot"/> cannot
    /// leave a stale first lane behind it.
    /// </remarks>
    public IReadOnlyList<IReadOnlyList<TimelineEvent>> Lanes =>
        FurtherLanes is null ? new[] { Bot } : FurtherLanes.Prepend(Bot).ToArray();

    /// <summary>
    /// Every place an event starts or ends at or faces, each once, in every lane. The craft's landing
    /// is not listed: a scene that lacks it is refused when its sidecar is read. Answered here, once,
    /// so the panel that refuses a scene missing one and the test that holds the shipped scenes to
    /// it read the same list.
    /// </summary>
    /// <remarks>
    /// A place only faced counts: the stage looks it up as surely as a place stood on, and a
    /// sidecar missing a rock would otherwise pass this guard and fail on every frame the rock is cut.
    /// A second lane's dock counts for the same reason: a scene placing only the first would
    /// stand the second miner nowhere.
    /// </remarks>
    public IEnumerable<string> Places => Bot.Concat((FurtherLanes ?? Array.Empty<IReadOnlyList<TimelineEvent>>()).SelectMany(l => l))
        .Concat(Covert?.Walk ?? Array.Empty<TimelineEvent>())
        .SelectMany(e => new[] { e.From, e.To, e.Face }.OfType<string>())
        .Concat(Covert is null ? Array.Empty<string>() : new[] { CovertTrip.Ripple })
        .Distinct();

    /// <summary>
    /// Where lane <paramref name="lane"/>'s bot is at <paramref name="permille"/> of the Working
    /// phase, what it is doing and which way it faces; null while that bot is aboard.
    /// </summary>
    /// <remarks>
    /// Lane 0 is <see cref="BotWithFacing"/> exactly and is never aboard during the work, because it
    /// is the bot every trip has: the corridor's stands where its flight ended, and a timeline
    /// with no events stands it at the landing. A further lane exists only for a crew member: it is aboard before
    /// its first event and after its last, unless its last runs to the end of the work, when it
    /// stands at its dock as the first lane does. A run's legs tile its work, so a bot is aboard only while the run has
    /// it docked, as one that the full hold sent home early is. Standing such a bot at its dock instead would draw a
    /// miner idling outside the craft for work it never did.
    /// </remarks>
    public (Leg Where, TimelineEventKind Doing, Facing? Facing)? LaneAt(int lane, int permille, int subPermille = 0)
    {
        if (lane == 0)
            return BotWithFacing(permille, subPermille);

        if (FurtherLanes is null || lane < 0 || lane > FurtherLanes.Count)
            throw new ArgumentOutOfRangeException(nameof(lane), lane, $"The timeline has {Lanes.Count} lane(s).");

        var events = FurtherLanes[lane - 1];
        if (events.Count == 0 || permille < events[0].Start || (permille >= events[^1].End && events[^1].End < WorkEnd))
            return null;

        return WithFacing(events, permille, subPermille, WorkTicks);
    }

    /// <summary>Where the bot is at <paramref name="permille"/> of the Working phase, and what it is doing.</summary>
    public (Leg Where, TimelineEventKind Doing) BotAt(int permille)
    {
        var (where, doing, _) = BotWithFacing(permille);
        return (where, doing);
    }

    /// <summary>
    /// <see cref="BotAt"/>, and which way the bot faces: non-null only while it flies, cuts,
    /// collects or unloads, which are the events that name a <see cref="TimelineEvent.Face"/>.
    /// <paramref name="subPermille"/> is how far the moment is between <paramref name="permille"/> and the next
    /// (<see cref="TripClock.PhaseSubPermille"/>), 0 for the permille itself; see <see cref="Resolve"/>.
    /// </summary>
    public (Leg Where, TimelineEventKind Doing, Facing? Facing) BotWithFacing(int permille, int subPermille = 0)
    {
        if (Bot.Count == 0)
            return (new Leg(Landing, Landing, 0), TimelineEventKind.Hold, null);

        return WithFacing(Bot, permille, subPermille, WorkTicks);
    }

    /// <summary>Where a lane with events stands at <paramref name="permille"/>, doing what, facing which way.</summary>
    private static (Leg Where, TimelineEventKind Doing, Facing? Facing) WithFacing(
        IReadOnlyList<TimelineEvent> events, int permille, int subPermille, long workTicks)
    {
        var (where, doing, inside, progress, before) = Resolve(events, permille, subPermille);
        return (where, doing, inside is null ? null : FacingIn(inside, progress, before, workTicks));
    }

    /// <summary>
    /// Which way the bot faces <paramref name="progress"/> permille through <paramref name="inside"/>,
    /// the event after <paramref name="before"/> (null for the first): a flight starts by turning
    /// from whatever the last event faced, so the drone never snaps from the rock to the dock.
    /// </summary>
    /// <remarks>
    /// <paramref name="workTicks"/> is the Working phase's length (<see cref="MissionTimeline.WorkTicks"/>), which gives
    /// a flight its length in milli-ticks, so its turns take their own time (<see cref="FlightProfile.Windows"/>); 0, a
    /// timeline that does not say, keeps the share-of-a-flight turns.
    /// </remarks>
    public static Facing? FacingIn(TimelineEvent inside, int progress, TimelineEvent? before, long workTicks = 0) => inside.Kind switch
    {
        TimelineEventKind.Fly => FlightProfile.FacingAt(inside, progress, before?.Faces, (long)(inside.End - inside.Start) * workTicks),
        TimelineEventKind.Cut or TimelineEventKind.Collect or TimelineEventKind.Unload =>
            new Facing(inside.Faces, null, 0, Burning: false),

        // A miner waiting its turn at a rock faces the rock it waits for, as its flight there left it facing; a hold
        // that names nothing to face faces nothing.
        TimelineEventKind.Hold when inside.Face is { } face => new Facing(face, null, 0, Burning: false),
        _ => null,
    };

    /// <summary>Where the bot is <paramref name="progress"/> permille through <paramref name="inside"/>.</summary>
    public static Leg LegIn(TimelineEvent inside, int progress) => new(
        inside.From, inside.To, inside.Kind == TimelineEventKind.Fly ? FlightProfile.Distance(progress) : progress);

    /// <summary>
    /// Inside an event, the way through it. Between events or after the last, standing at the
    /// previous event's end; before the first, at its start. Standing is <see cref="TimelineEventKind.Hold"/>
    /// whatever the neighbouring event was, so a bot that has finished mining is not drawn mining.
    /// A <see cref="TimelineEventKind.Fly"/> is eased along its leg by
    /// <see cref="FlightProfile.Distance"/>, so the bot speeds up and slows down rather than
    /// gliding; every other kind moves at one speed. The event it is inside, and how far through
    /// it in permille, come back with it, for the facing.
    /// <para>
    /// <paramref name="subPermille"/> places the moment between <paramref name="permille"/> and the next, and only the
    /// way through an event reads it: an event starts and ends on a whole permille, so which event the moment is in is
    /// the permille's alone. Without it the way through a short event moved in steps: the Rift's work is 160 ticks, so
    /// a permille is 32 ms at the demo's ×5, and a flight over forty of them stood still for a frame in every few.
    /// </para>
    /// </summary>
    private static (Leg Where, TimelineEventKind Doing, TimelineEvent? Inside, int Progress, TimelineEvent? Before) Resolve(
        IReadOnlyList<TimelineEvent> events, int permille, int subPermille = 0)
    {
        TimelineEvent? previous = null;
        foreach (var e in events)
        {
            if (permille < e.Start)
                break;
            if (permille < e.End)
            {
                var progress = ProgressIn(e, permille, subPermille);
                return (LegIn(e, progress), e.Kind, e, progress, previous);
            }

            previous = e;
        }

        var place = previous?.To ?? events[0].From;
        return (new Leg(place, place, 0), TimelineEventKind.Hold, null, 0, previous);
    }

    /// <summary>How far through <paramref name="e"/> the moment is, in permille, read to a thousandth of a phase permille.</summary>
    private static int ProgressIn(TimelineEvent e, int permille, int subPermille) =>
        Math.Min(1000, ShellMath.Permille(((long)(permille - e.Start) * 1000) + Math.Clamp(subPermille, 0, 999), (long)(e.End - e.Start) * 1000));
}

/// <summary>
/// One crew member's place, what it is doing and which way it faces, at one moment: a lane of
/// <see cref="MissionTimeline.Lanes"/> as <see cref="StagePose.Crew"/> carries it. A bot aboard has
/// none, and the pose holds null in its place.
/// </summary>
public sealed record CrewPose(Leg Where, TimelineEventKind Doing, Facing? Facing);

/// <summary>
/// Where the craft and the bots are at one moment of a trip: the craft's presence at its
/// station (it stands on <c>landing</c> whenever it is shown), and the bots as legs.
/// </summary>
/// <remarks>
/// The bot is null while it is aboard: until the craft has shifted in and after it has shifted out,
/// no bot stands on the ground, and drawing one anyway would put it in two places. <see cref="Covert"/> is set while a
/// covert bot works and null otherwise, and <see cref="CovertDone"/> from then on: the place stays as the trip left it, where a
/// null alone read as a trip not begun and shut the door the witness had wedged. <see cref="BotFacing"/> is set only while the bot
/// flies, cuts, collects or unloads (see <see cref="FlightProfile"/>); a hovering bot, and one standing
/// between events, faces nothing and is drawn upright. The craft was a leg from <c>approach</c> to
/// <c>landing</c> until it moved by dimensional shift (rift mining animation spec, Decision 7).
/// <para>
/// <b>A crew stands one pose per lane</b> (<see cref="Crew"/>). The first is the bot's own
/// (<see cref="Bot"/>, <see cref="Doing"/>, <see cref="BotFacing"/>), worked out from them and never
/// stored twice, so the two cannot disagree; <see cref="FurtherCrew"/> holds the rest, and is null for
/// a one-bot timeline, so a one-bot pose is the record it was before crews and compares equal to one
/// built without it. Because a list compares by reference, the record compares
/// <see cref="FurtherCrew"/> by sequence (the hand-written <see cref="Equals(StagePose?)"/>): without
/// that, the same moment would be two different poses whenever a crew flies, and a view that redraws
/// on a changed pose would redraw every frame.
/// </para>
/// </remarks>
public sealed record StagePose(CraftShift Craft, Leg? Bot, TimelineEventKind? Doing, Facing? BotFacing = null,
    IReadOnlyList<CrewPose?>? FurtherCrew = null, CovertPose? Covert = null, bool CovertDone = false)
{
    /// <summary>
    /// Every lane's bot, in lane order, one entry per lane and null while that bot is aboard.
    /// <c>Crew[0]</c> is <see cref="Bot"/>, <see cref="Doing"/> and <see cref="BotFacing"/>.
    /// </summary>
    public IReadOnlyList<CrewPose?> Crew
    {
        get
        {
            var first = Bot is { } bot ? new CrewPose(bot, Doing ?? TimelineEventKind.Hold, BotFacing) : null;
            return FurtherCrew is null ? new[] { first } : FurtherCrew.Prepend(first).ToArray();
        }
    }

    /// <summary>
    /// Equal when every member is, the further crew compared pose by pose. A member added to the
    /// record must be added here too, or two poses differing only in it would compare equal.
    /// </summary>
    public bool Equals(StagePose? other) =>
        other is not null
        && Craft == other.Craft && Bot == other.Bot && Doing == other.Doing
        && BotFacing == other.BotFacing && Covert == other.Covert && CovertDone == other.CovertDone
        && (FurtherCrew is null ? other.FurtherCrew is null : other.FurtherCrew is not null && FurtherCrew.SequenceEqual(other.FurtherCrew));

    /// <summary>A hash over the members <see cref="Equals(StagePose?)"/> compares, the further crew by count.</summary>
    public override int GetHashCode() => HashCode.Combine(Craft, Bot, Doing, BotFacing, FurtherCrew?.Count, Covert, CovertDone);

    /// <summary>The further lanes' poses at <paramref name="permille"/>, or every one aboard when null; null with no further lane.</summary>
    private static IReadOnlyList<CrewPose?>? Further(MissionTimeline timeline, int? permille, int subPermille = 0)
    {
        if (timeline.FurtherLanes is not { } lanes)
            return null;

        var poses = new CrewPose?[lanes.Count];
        if (permille is { } p)
        {
            for (var b = 0; b < lanes.Count; b++)
                poses[b] = timeline.LaneAt(b + 1, p, subPermille) is { } l ? new CrewPose(l.Where, l.Doing, l.Facing) : null;
        }

        return poses;
    }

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
    /// <para>
    /// <paramref name="phaseSubPermille"/> is how far the moment is between its phase permille and the next
    /// (<see cref="TripClock.PhaseSubPermille"/>): the featured feed's, which is drawn every frame. A card is a still
    /// and the demo tick-locked, so they leave it 0 and their poses are the moment's alone.
    /// </para>
    public static StagePose At(TripMoment moment, MissionTimeline timeline, CraftShift craft, int phaseSubPermille = 0)
    {
        switch (moment.Phase)
        {
            case MissionPhase.Preparing:
            case MissionPhase.Outbound:
                return new StagePose(craft, null, null, FurtherCrew: Further(timeline, null));
            case MissionPhase.Working:
                var sub = moment.PhasePermille >= 1000 ? 0 : phaseSubPermille;
                var (where, doing, facing) = timeline.BotWithFacing(moment.PhasePermille, sub);
                return new StagePose(craft, where, doing, facing,
                    Further(timeline, moment.PhasePermille, sub), timeline.Covert?.At(moment.PhasePermille, sub));
            case MissionPhase.Inbound:
            case MissionPhase.Unloading:
            case MissionPhase.Delivered:
                return new StagePose(craft, null, null, FurtherCrew: Further(timeline, null), CovertDone: timeline.Covert is not null);
            default:
                throw new ArgumentOutOfRangeException(nameof(moment), moment.Phase, "A trip with no moment has no pose.");
        }
    }
}
