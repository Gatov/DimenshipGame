using Dimenship.Core.Presentation;
using Dimenship.Core.State;
using Dimenship.Shell;

namespace Dimenship.ShellModel.Missions;

/// <summary>What an actor is doing during a timeline event. Members are appended, never inserted.
/// <see cref="Fly"/>, <see cref="Cut"/> and <see cref="Unload"/> are the
/// space miner's work at a rock (the space mining bot spec; its legs are the run's, mining bot programs spec): it flies
/// to a rock, cuts it with its laser while its collector draws the dust in, flies back and unloads into the craft.
/// <see cref="Hover"/> to <see cref="Drop"/> are the evidence bot's (the covert mission's spec): it flies the corridor, looks
/// about, rises to the ceiling, grips it, clings there and lets go. <c>Hover</c> is not <see cref="Fly"/>, whose turn end over
/// end is a miner's in free fall.
/// </summary>
public enum TimelineEventKind { Move, Hold, Fly, Cut, Unload, Hover, Look, Rise, Grip, Cling, Drop }

/// <summary>
/// One thing an actor does during the Working phase. <see cref="Start"/> and <see cref="End"/> are whole numbers, so a
/// pose is a pure function of the moment and holds no float: permille of the phase in an authored timeline, which fits
/// whatever length the work has, and the phase's own ticks in one laid from a run (<see cref="MissionTimeline.WorkTicks"/>),
/// which the kernel worked out in ticks and a permille cannot name. An event that stands still has <see cref="From"/>
/// equal to <see cref="To"/>.
/// <para>
/// <see cref="Face"/> is the place the bot faces at the end of a <see cref="TimelineEventKind.Fly"/>
/// and throughout a <see cref="TimelineEventKind.Cut"/> or <see cref="TimelineEventKind.Unload"/>: the rock it works, or the craft it unloads into. A
/// covert bot's facing is its rig's to work out, and leaves it null. <see cref="TurnTicks"/> is how much of a
/// <see cref="TimelineEventKind.Fly"/> the bot spends turning, which <see cref="FlightProfile"/> asks the kernel's flight with.
/// </para>
/// </summary>
public sealed record TimelineEvent(TimelineEventKind Kind, string From, string To, int Start, int End, string? Face = null, long TurnTicks = 0)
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
/// sequence. An empty bot list is a bot that never left the craft, which is what a program that
/// does nothing at the site looks like, and the bot is then aboard for the whole span.
/// <para>
/// <b>A crew is a lane per bot</b> (launch holoscreen spec, step B). <see cref="Bot"/> is the first
/// lane, and <see cref="FurtherLanes"/> the rest, one per bot past the first, in the crew's order;
/// <see cref="Lanes"/> is the whole crew. The further lanes are a defaulted parameter rather than a
/// list replacing <see cref="Bot"/>, so every timeline of one bot (the corridor's, the
/// launch screen's empty one) is the record it was, and a one-bot timeline has no further lanes at
/// all, not an empty list that would compare differently. Every lane is a miner, but the one of a covert trip.
/// </para>
/// <para>
/// <see cref="Covert"/> is what a trip that must not be seen has beside its bot's path, and null for every other: the
/// stage then draws the scene's ghost craft and its ripple in place of a craft on station.
/// </para>
/// <para>
/// <see cref="Placed"/> is a trip's own named places, in canvas units, for places no sidecar can author because
/// they differ from trip to trip. They are laid over the scene's (<see cref="PlacesOver"/>) and compare by
/// reference, as the lists do. Null, not empty, for a trip with none, so such a timeline is the record it was.
/// </para>
/// <para>
/// <see cref="WorkTicks"/> says what every event's times are counted in: ticks of a work that long, or, when it is null,
/// permille of a work of any length. The reads below take a moment in permille and thousandths of one either way, since
/// that is what a <see cref="TripMoment"/> has. Null and not 0, which is the length of a trip nobody left the craft on:
/// read as permille, the moment its craft arrived was a thousand ticks into its work.
/// </para>
/// <para>
/// <see cref="Fight"/> is a fight's own stage, and null for every other trip. Such a trip has a <see cref="WorkTicks"/> and no event: its fliers
/// steer, and go between no two places an event could name.
/// </para>
/// </remarks>
public sealed record MissionTimeline(
    IReadOnlyList<TimelineEvent> Bot,
    IReadOnlyList<IReadOnlyList<TimelineEvent>>? FurtherLanes = null,
    CovertTrip? Covert = null,
    long? WorkTicks = null,
    IReadOnlyDictionary<string, (int X, int Y)>? Placed = null,
    FightStage? Fight = null)
{
    /// <summary>Where the Working phase ends in the events' own count, which a lane flying to the end reaches.</summary>
    private long WorkEnd => WorkTicks ?? 1000;

    /// <summary>
    /// A moment of the Working phase in thousandths of the events' own count: milli-ticks where they are in ticks, by the
    /// kernel's own reading of a moment (<see cref="MissionProgress.MilliTick"/>), which the header counts by too. A
    /// rounding of its own here once had the header a tick behind the rocks.
    /// </summary>
    private long Into(int permille, int subPermille) => WorkTicks is { } ticks
        ? MissionProgress.MilliTick(ticks, permille, subPermille)
        : ((long)permille * 1000) + Math.Clamp(subPermille, 0, 999);

    /// <summary>
    /// How far into the work a moment of the trip is, in milli-ticks where the events are in ticks (<see cref="WorkTicks"/>):
    /// 0 until the craft is there, or for a trip called back before it left, and all of it once the craft has left, so a rock
    /// that was cut does not grow back for the flight home. It is <see cref="Into"/>'s own reading, so a rock
    /// worn by it is worn at the very instant its miner is drawn at.
    /// </summary>
    public long WorkAt(TripMoment moment, int subPermille = 0) => moment.Phase switch
    {
        MissionPhase.Preparing or MissionPhase.Outbound or MissionPhase.Cancelled => 0,
        MissionPhase.Working => Into(moment.PhasePermille, subPermille),
        _ => WorkEnd * 1000L,
    };

    /// <summary>
    /// How long the craft has been at its field, in milli-ticks: <see cref="WorkAt"/> while there is work, and running on
    /// through the flight home, a transit of <paramref name="transitTicks"/>. It is what the dust of a gone rock thins by:
    /// by the work alone, which ends, the puff of a rock cut near the end would hang there all the way home. Only of a
    /// timeline laid from a run (<see cref="WorkTicks"/>).
    /// </summary>
    public long SinceArrival(TripMoment moment, long transitTicks, int subPermille = 0) => WorkAt(moment, subPermille) + moment.Phase switch
    {
        MissionPhase.Inbound => MissionProgress.MilliTick(transitTicks, moment.PhasePermille, subPermille),
        var phase when MissionPhases.HasDocked(phase) => transitTicks * 1000,
        _ => 0,
    };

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
    /// Every place of this trip on a scene whose sidecar places <paramref name="sidecar"/>: the sidecar's, with
    /// <see cref="Placed"/> over them, so a place in both is the trip's own and a rock the trip put somewhere is
    /// never drawn where the scene's author had one. The sidecar itself when the trip has none of its own.
    /// </summary>
    /// <remarks>Builds a dictionary, so a stage asks once when it binds a trip and never per frame.</remarks>
    public IReadOnlyDictionary<string, (int X, int Y)> PlacesOver(IReadOnlyDictionary<string, (int X, int Y)> sidecar)
    {
        if (Placed is null)
            return sidecar;

        var places = new Dictionary<string, (int X, int Y)>(sidecar);
        foreach (var (name, at) in Placed)
            places[name] = at;

        return places;
    }

    /// <summary>
    /// The places of <see cref="Places"/> that neither <see cref="Placed"/> nor <paramref name="sidecar"/>
    /// places, in the order the trip names them. A check of the sidecar alone would refuse the scene of every
    /// trip with places of its own.
    /// </summary>
    public IEnumerable<string> MissingFrom(IReadOnlyDictionary<string, (int X, int Y)> sidecar) =>
        Places.Where(place => !sidecar.ContainsKey(place) && Placed?.ContainsKey(place) != true);

    /// <summary>
    /// Where lane <paramref name="lane"/>'s bot is at <paramref name="permille"/> of the Working
    /// phase, what it is doing and which way it faces; null while that bot is aboard.
    /// </summary>
    /// <remarks>
    /// A lane with no events is a bot that never leaves, and is aboard throughout, the first as any other: stood at the
    /// landing instead, an idle first miner was drawn outside the craft for the whole of a work it took no part in.
    /// Lane 0 is otherwise never aboard during the work, because it
    /// is the bot every trip has: the corridor's stands where its flight ended.
    /// A further lane exists only for a crew member: it is aboard before
    /// its first event and after its last, unless its last runs to the end of the work, when it
    /// stands at its dock as the first lane does. A run's legs tile its work, so a bot is aboard only while the run has
    /// it docked, as one that the full hold sent home early is. Standing such a bot at its dock instead would draw a
    /// miner idling outside the craft for work it never did.
    /// </remarks>
    public (Leg Where, TimelineEventKind Doing, Facing? Facing)? LaneAt(int lane, int permille, int subPermille = 0)
    {
        var moment = Into(permille, subPermille);
        if (lane == 0)
            return Bot.Count == 0 ? null : WithFacing(Bot, moment);

        if (FurtherLanes is null || lane < 0 || lane > FurtherLanes.Count)
            throw new ArgumentOutOfRangeException(nameof(lane), lane, $"The timeline has {Lanes.Count} lane(s).");

        var events = FurtherLanes[lane - 1];
        if (events.Count == 0 || moment < events[0].Start * 1000L || (moment >= events[^1].End * 1000L && events[^1].End < WorkEnd))
            return null;

        return WithFacing(events, moment);
    }

    /// <summary>Where a lane with events stands at <paramref name="moment"/> (<see cref="Into"/>), doing what, facing which way.</summary>
    private static (Leg Where, TimelineEventKind Doing, Facing? Facing) WithFacing(IReadOnlyList<TimelineEvent> events, long moment)
    {
        var (where, doing, inside, into, before) = Resolve(events, moment);
        return (where, doing, inside is null ? null : FacingIn(inside, into, before));
    }

    /// <summary>
    /// Which way the bot faces <paramref name="into"/> thousandths of the events' count into <paramref name="inside"/>,
    /// the event after <paramref name="before"/> (null for the first): a flight starts by turning
    /// from whatever the last event faced, so the drone never snaps from the rock to the dock.
    /// </summary>
    public static Facing? FacingIn(TimelineEvent inside, long into, TimelineEvent? before) => inside.Kind switch
    {
        TimelineEventKind.Fly => FlightProfile.FacingAt(inside, into, before?.Faces),
        TimelineEventKind.Cut or TimelineEventKind.Unload =>
            new Facing(inside.Faces, null, 0, Burning: false),

        // A miner with nothing to do at a rock faces that rock, as its flight there left it facing; a hold
        // that names nothing to face faces nothing.
        TimelineEventKind.Hold when inside.Face is { } face => new Facing(face, null, 0, Burning: false),
        _ => null,
    };

    /// <summary>
    /// Where the bot is <paramref name="into"/> thousandths of the events' count into <paramref name="inside"/>. A
    /// <see cref="TimelineEventKind.Fly"/> speeds up and slows down as the kernel's flight does
    /// (<see cref="FlightProfile.Distance"/>); every other kind moves at one speed.
    /// </summary>
    public static Leg LegIn(TimelineEvent inside, long into) => new(
        inside.From, inside.To, inside.Kind == TimelineEventKind.Fly
            ? FlightProfile.Distance(inside, into)
            : Math.Min(1000, ShellMath.Permille(into, (inside.End - inside.Start) * 1000L)));

    /// <summary>
    /// Inside an event, the way through it. Between events or after the last, standing at the
    /// previous event's end; before the first, at its start. Standing is <see cref="TimelineEventKind.Hold"/>
    /// whatever the neighbouring event was, so a bot that has finished mining is not drawn mining.
    /// The event it is inside, and how far into it, come back with it, for the facing.
    /// <para>
    /// <paramref name="moment"/> is in thousandths of the events' count (<see cref="Into"/>). In whole permille the way
    /// through a short event moved in steps: a permille of the Rift's work is about 45 ms at the demo's ×5, so a flight
    /// stood still for a frame in every few.
    /// </para>
    /// </summary>
    private static (Leg Where, TimelineEventKind Doing, TimelineEvent? Inside, long Into, TimelineEvent? Before) Resolve(
        IReadOnlyList<TimelineEvent> events, long moment)
    {
        TimelineEvent? previous = null;
        foreach (var e in events)
        {
            if (moment < e.Start * 1000L)
                break;
            if (moment < e.End * 1000L)
            {
                var into = moment - (e.Start * 1000L);
                return (LegIn(e, into), e.Kind, e, into, previous);
            }

            previous = e;
        }

        var place = previous?.To ?? events[0].From;
        return (new Leg(place, place, 0), TimelineEventKind.Hold, null, 0, previous);
    }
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
/// no bot stands on the ground, and drawing one anyway would put it in two places; and all through the work for a bot
/// that never leaves. <see cref="Covert"/> is set while a
/// covert bot works and null otherwise, and <see cref="CovertDone"/> from then on: the place stays as the trip left it, where a
/// null alone read as a trip not begun and shut the door the witness had wedged. <see cref="BotFacing"/> is set only while the bot
/// flies, cuts or unloads (see <see cref="FlightProfile"/>); a hovering bot, and one standing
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
    /// Lane <paramref name="lane"/>'s bot, where nothing at all is a bot aboard. Read from <see cref="FurtherCrew"/> and not
    /// from <see cref="Crew"/>, which makes a list, since a camera asks every frame.
    /// </summary>
    private (Leg? Where, TimelineEventKind? Doing, Facing? Facing) Lane(int lane) =>
        lane == 0 ? (Bot, Doing, BotFacing)
        : FurtherCrew![lane - 1] is { } member ? (member.Where, member.Doing, member.Facing)
        : default;

    /// <summary>
    /// The lane a viewer follows: the first whose bot is out, and the first of all when none is. A camera that kept to the
    /// first lane whatever its bot did stood on one with nothing to do while the other mined out of sight.
    /// <para>
    /// A bot is out at work when it is not aboard and not standing idle at its dock, which is the one hold of a crew's that
    /// faces nothing (a hover faces its rock).
    /// </para>
    /// </summary>
    private int FollowedLane
    {
        get
        {
            for (var lane = 0; lane <= (FurtherCrew?.Count ?? 0); lane++)
            {
                if (Lane(lane) is { Where: not null } bot && !(bot.Doing == TimelineEventKind.Hold && bot.Facing is null))
                    return lane;
            }

            return 0;
        }
    }

    /// <summary>
    /// Where the bot a viewer follows is: the first that is out, or with none out the first bot where it stands, null while
    /// it is aboard. With one bot it is <see cref="Bot"/>.
    /// </summary>
    public Leg? Followed => Lane(FollowedLane).Where;

    /// <summary>
    /// Where the bot of <paramref name="lane"/> is, whatever it does, null while it is aboard; with no lane, or one the
    /// trip has not, <see cref="Followed"/>. A replay's sentence is about the bot the player picked
    /// (<c>MissionMonitorModel.PickedLane</c>), and a viewer left on the first bot out would show another bot's work
    /// under it.
    /// </summary>
    public Leg? FollowedOn(int? lane) => Lane(LaneOn(lane)).Where;

    /// <summary>
    /// The lane <see cref="FollowedOn"/> is on: <paramref name="lane"/> when the trip has it, else the lane a viewer
    /// follows by itself. A replay's sentence asks this and not the first lane, so before any pick it is about the bot
    /// in the picture, which is the first one out.
    /// </summary>
    public int LaneOn(int? lane) => Picked(lane) ?? FollowedLane;

    /// <summary>A lane asked for, when the trip has it.</summary>
    private int? Picked(int? lane) => lane is { } picked && picked >= 0 && picked <= (FurtherCrew?.Count ?? 0) ? picked : null;

    /// <summary>
    /// Fills <paramref name="beside"/> with what a following viewer keeps in view beside <see cref="Followed"/>, in the
    /// order it asks for them: the rock that bot is cutting, then every other bot cutting the same one. Nothing while it
    /// cuts none.
    /// </summary>
    /// <remarks>
    /// The rock, because a miner works 20 metres off it, a quarter of the Rift's window, and a camera that minded the miner
    /// alone could stand with the rock under the header; the others, because two bots at one rock are one thing to watch
    /// and may stand on opposite sides of it. Into the caller's own list, since a camera asks every frame. With a lane
    /// <paramref name="picked"/>, the same beside that lane's bot (<see cref="FollowedOn"/>).
    /// </remarks>
    public void KeptInView(List<Leg> beside, int? picked = null)
    {
        ArgumentNullException.ThrowIfNull(beside);
        beside.Clear();
        var followed = LaneOn(picked);
        if (CutBy(followed) is not { } rock)
            return;

        beside.Add(new Leg(rock, rock, 0));
        for (var lane = 0; lane <= (FurtherCrew?.Count ?? 0); lane++)
        {
            if (lane != followed && CutBy(lane) == rock)
                beside.Add(Lane(lane).Where!);
        }

        string? CutBy(int lane) => Lane(lane) is { Doing: TimelineEventKind.Cut, Facing: { } facing } ? facing.Toward : null;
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
    /// which the feed reads in real time (<see cref="CraftShift.At"/>). A cancelled trip has
    /// no moment (see <see cref="TripClock"/>), so asking for one is a bug in the caller, not a pose
    /// to invent.
    /// <para>
    /// <paramref name="phaseSubPermille"/> is how far the moment is between its phase permille and the next
    /// (<see cref="TripClock.PhaseSubPermille"/>): the featured feed's, which is drawn every frame. A card is a still
    /// and the demo tick-locked, so they leave it 0 and their poses are the moment's alone.
    /// </para>
    /// </summary>
    public static StagePose At(TripMoment moment, MissionTimeline timeline, CraftShift craft, int phaseSubPermille = 0)
    {
        switch (moment.Phase)
        {
            case MissionPhase.Preparing:
            case MissionPhase.Outbound:
                return new StagePose(craft, null, null, FurtherCrew: Further(timeline, null));
            case MissionPhase.Working:
                var sub = moment.PhasePermille >= 1000 ? 0 : phaseSubPermille;
                var bot = timeline.LaneAt(0, moment.PhasePermille, sub);
                return new StagePose(craft, bot?.Where, bot?.Doing, bot?.Facing,
                    Further(timeline, moment.PhasePermille, sub), timeline.Covert?.At(moment.PhasePermille, sub));
            case MissionPhase.Inbound:
            case MissionPhase.Unloading:
            case MissionPhase.Delivered:
            case MissionPhase.Lost:
                return new StagePose(craft, null, null, FurtherCrew: Further(timeline, null), CovertDone: timeline.Covert is not null);
            default:
                throw new ArgumentOutOfRangeException(nameof(moment), moment.Phase, "A trip with no moment has no pose.");
        }
    }
}
