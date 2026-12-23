using Dimenship.Core.State;
using Dimenship.Shell;

namespace Dimenship.ShellModel.Missions;

/// <summary>What an actor is doing during a timeline event. Members are appended, never inserted.</summary>
/// <see cref="Fly"/>, <see cref="Cut"/>, <see cref="Collect"/> and <see cref="Unload"/> are the
/// space miner's work at a rock (the space mining bot spec; its legs are the run's, mining bot programs spec): it flies
/// to a rock, cuts it with its laser, gathers the spall on its collector, flies back and unloads into the craft.
public enum TimelineEventKind { Move, Hold, Wait, Record, Alarm, Mine, Return, Fly, Cut, Collect, Unload }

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
/// <see cref="BotGlyph"/> names the glyph the stage stands the bot as: the corridor's walker is
/// <c>bot</c> and the Rift's space miner <c>miner</c>, so a site's look is the timeline's to say.
/// <para>
/// <b>A crew is a lane per bot</b> (launch holoscreen spec, step B). <see cref="Bot"/> is the first
/// lane, and <see cref="FurtherLanes"/> the rest, one per bot past the first, in the crew's order;
/// <see cref="Lanes"/> is the whole crew. The further lanes are a defaulted parameter rather than a
/// list replacing <see cref="Bot"/>, so every timeline built before crews (the corridor's, the
/// launch screen's empty one) is the record it was, and a one-bot timeline has no further lanes at
/// all, not an empty list that would compare differently. Every lane shares one bot glyph.
/// </para>
/// <para>
/// <see cref="Cover"/> names the places a still bot is hidden at (the corridor's alcove and corner),
/// so the stage can draw a bot that holds there camouflaged (<see cref="HiddenPermille"/>). It is
/// the site's to say, as the resolver that decides spotting reads the same classes, and none for a
/// site with nowhere to hide.
/// </para>
/// <para>
/// <see cref="Placed"/> is a trip's own named places, in canvas units, for places no sidecar can author because
/// they differ from trip to trip. They are laid over the scene's (<see cref="PlacesOver"/>) and compare by
/// reference, as the lists do. Null, not empty, for a trip with none, so such a timeline is the record it was.
/// </para>
/// </remarks>
public sealed record MissionTimeline(
    IReadOnlyList<TimelineEvent> Bot,
    IReadOnlyList<TimelineEvent> Patrol,
    string BotGlyph = "bot",
    IReadOnlyList<IReadOnlyList<TimelineEvent>>? FurtherLanes = null,
    IReadOnlyList<TimelineEvent>? Cleaner = null,
    IReadOnlyCollection<string>? Cover = null,
    long WorkTicks = 0,
    IReadOnlyDictionary<string, (int X, int Y)>? Placed = null)
{
    /// <summary>
    /// How much of a hold at cover the bot takes to blend in at its start and to come out of hiding at
    /// its end, in permille of the hold: about a second of the corridor's fixed wait at the demo's speed.
    /// </summary>
    public const int CloakRampPermille = 80;

    /// <summary>
    /// How hidden the first bot is at <paramref name="pose"/>, 0 (seen) to 1000 (camouflaged): it is
    /// hidden while it holds position (<see cref="TimelineEventKind.Wait"/>) standing at a place in
    /// <see cref="Cover"/>, which is the resolver's rule for a bot the drone cannot see (at cover and
    /// still), easing in over the hold's first <see cref="CloakRampPermille"/> and out over its last.
    /// <para>
    /// Only a hold: a bot recording at cover is working the Evidence Collector, and the resolver sees
    /// it, which is exactly how a spotted trip fails; drawn hidden there, the alarm would ring over a
    /// bot the audience had been shown was invisible. Read from the pose and the step's own progress
    /// and never from a clock, so a card and a feed shown mid-hold agree.
    /// </para>
    /// </summary>
    public int HiddenPermille(StagePose pose)
    {
        if (Cover is null || pose is not { Doing: TimelineEventKind.Wait, Bot: { } bot } || bot.From != bot.To || !Cover.Contains(bot.From))
            return 0;

        var p = bot.Permille;
        return Math.Clamp(Math.Min(p, 1000 - p) * 1000 / CloakRampPermille, 0, 1000);
    }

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
    public IEnumerable<string> Places => Bot.Concat(Patrol).Concat((FurtherLanes ?? Array.Empty<IReadOnlyList<TimelineEvent>>()).SelectMany(l => l))
        .Concat(Cleaner ?? Array.Empty<TimelineEvent>())
        .SelectMany(e => new[] { e.From, e.To, e.Face }.OfType<string>())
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
    /// Lane 0 is <see cref="BotWithFacing"/> exactly and is never aboard during the work, because it
    /// is the bot every trip has: the corridor's walker stands where its walk ended, and a timeline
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
        // that names nothing to face (the corridor's) faces nothing, as it always did.
        TimelineEventKind.Hold when inside.Face is { } face => new Facing(face, null, 0, Burning: false),
        _ => null,
    };

    /// <summary>Where the bot is <paramref name="progress"/> permille through <paramref name="inside"/>.</summary>
    public static Leg LegIn(TimelineEvent inside, int progress) => new(
        inside.From, inside.To, inside.Kind == TimelineEventKind.Fly ? FlightProfile.Distance(progress) : progress);

    /// <summary>Where the patrol is at <paramref name="permille"/>, or null for a site with none.</summary>
    public Leg? PatrolAt(int permille, int subPermille = 0) => Patrol.Count == 0 ? null : Resolve(Patrol, permille, subPermille).Where;

    /// <summary>
    /// Where the cleaner is at <paramref name="permille"/>, and null outside her walk or on a timeline
    /// with none. Unlike the patrol she has no post to stand at between events: she comes into the
    /// corridor, walks it once and leaves it, and a witness drawn standing at the door before she came
    /// would be someone the recording never saw.
    /// </summary>
    public Leg? CleanerAt(int permille, int subPermille = 0) =>
        Cleaner?.FirstOrDefault(e => e.Start <= permille && permille < e.End) is { } walk
            ? LegIn(walk, ProgressIn(walk, permille, subPermille))
            : null;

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
public sealed record StagePose(CraftShift Craft, Leg? Bot, TimelineEventKind? Doing, Leg? Patrol, Facing? BotFacing = null,
    IReadOnlyList<CrewPose?>? FurtherCrew = null, Leg? Cleaner = null)
{
    /// <summary>The bot has set the alarm off, which is the ring and the header's <c>ALARM</c>.</summary>
    public bool Alarm => Doing == TimelineEventKind.Alarm;

    /// <summary>The bot is recording, which is the viewfinder and the header's <c>RECORDING</c>.</summary>
    public bool Recording => Doing == TimelineEventKind.Record;

    /// <summary>
    /// How far into a wait or an alarm the viewer looks at the patrol, in permille of that step: the
    /// first half, so the glance is a moment and the rest of the step is the bot's again.
    /// </summary>
    public const int PatrolGlancePermille = 500;

    /// <summary>
    /// Whether the patrol is the point of interest at this moment, in place of the bot: through the
    /// first <see cref="PatrolGlancePermille"/> of the step in which the bot meets it, a
    /// <see cref="TimelineEventKind.Wait"/> or an <see cref="TimelineEventKind.Alarm"/>, and never
    /// otherwise (the owner's direction, 2026-12-14).
    /// </summary>
    /// <remarks>
    /// A camera that followed the bot alone kept the patrol at the window's edge or past it: on a
    /// spotted trip the audience saw a ring go up round the bot about a drone that had never been on
    /// screen, and on the uploaded mission the bot
    /// stood at the corner waiting for nothing they could see. The glance is the model's to decide
    /// and not the view's, because which step meets the patrol is the timeline's knowledge, and a
    /// view that guessed it from distances would look away from a bot that merely passed near. It is
    /// a share of the step and not a length of time, so a pose stays a pure function of the moment.
    /// A site with no patrol, and a bot aboard, never glance.
    /// </remarks>
    public bool PatrolInFocus =>
        Patrol is not null
        && Bot is { } bot
        && Doing is TimelineEventKind.Wait or TimelineEventKind.Alarm
        && bot.Permille < PatrolGlancePermille;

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
        && Craft == other.Craft && Bot == other.Bot && Doing == other.Doing && Patrol == other.Patrol
        && BotFacing == other.BotFacing && Cleaner == other.Cleaner
        && (FurtherCrew is null ? other.FurtherCrew is null : other.FurtherCrew is not null && FurtherCrew.SequenceEqual(other.FurtherCrew));

    /// <summary>A hash over the members <see cref="Equals(StagePose?)"/> compares, the further crew by count.</summary>
    public override int GetHashCode() => HashCode.Combine(Craft, Bot, Doing, Patrol, BotFacing, FurtherCrew?.Count, Cleaner);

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
                return new StagePose(craft, null, null, timeline.PatrolAt(0), FurtherCrew: Further(timeline, null));
            case MissionPhase.Working:
                var sub = moment.PhasePermille >= 1000 ? 0 : phaseSubPermille;
                var (where, doing, facing) = timeline.BotWithFacing(moment.PhasePermille, sub);
                return new StagePose(craft, where, doing, timeline.PatrolAt(moment.PhasePermille, sub), facing,
                    Further(timeline, moment.PhasePermille, sub), timeline.CleanerAt(moment.PhasePermille, sub));
            case MissionPhase.Inbound:
            case MissionPhase.Unloading:
            case MissionPhase.Delivered:
                return new StagePose(craft, null, null, timeline.PatrolAt(1000), FurtherCrew: Further(timeline, null));
            default:
                throw new ArgumentOutOfRangeException(nameof(moment), moment.Phase, "A trip with no moment has no pose.");
        }
    }
}
