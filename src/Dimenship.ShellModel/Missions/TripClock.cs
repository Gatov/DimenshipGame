using System.Globalization;
using Dimenship.Core.Content;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;

namespace Dimenship.ShellModel.Missions;

/// <summary>
/// Where a launched trip is, as shares of three spans: how far through its current timed phase it is, how far through
/// the whole trip, and how far on the way to its site, preparing included. All are permille, as every ratio in the kernel
/// is, so the animation that reads them holds no float of the kernel's making and a moment is a pure function
/// of the mission, the site and the tick.
/// <para>
/// <paramref name="TripPermille"/> is null while the field is unseen (<see cref="MissionState.Work"/>; seeded rock field
/// spec, Decision 9): a share of the trip beside the time gone would tell its length. <paramref name="OutPermille"/> is
/// always known, and is a thousand from arrival on.
/// </para>
/// </summary>
public sealed record TripMoment(MissionPhase Phase, int PhasePermille, int? TripPermille, int OutPermille)
{
    /// <summary>
    /// What a bar of the trip shows: the whole trip where its length is known, and until then the way to the site. One
    /// answer for the feed and its card, so the two never measure one craft against different ends.
    /// </summary>
    public int BarPermille => TripPermille ?? OutPermille;

    /// <summary>
    /// Whether a scene may draw the trip's rocks: the craft has arrived. Asked of the phase and not of whether the run is
    /// known, because a replay knows its run from the launch and its rocks still wait for the craft, as they did.
    /// </summary>
    public bool FieldSeen => MissionPhases.HasArrived(Phase);
}

/// <summary>
/// The time a trip has left before the next thing worth waiting for, in ticks: until the craft is <paramref name="Home"/>,
/// or, while its field is unseen, until it is at the site (seeded rock field spec, Decision 9).
/// </summary>
public readonly record struct TripCountdown(bool Home, long Ticks);

/// <summary>
/// Turns a mission and a tick into a <see cref="TripMoment"/>. It exists so the mission animation
/// is drawn from the kernel's own clock and never keeps one of its own: an animation with a timer
/// of its own drifts from the mission the first time the player pauses, changes speed or loads a
/// checkpoint, and then a craft lands on screen while the kernel still has it at sea.
/// <para>
/// A phase's length is what the kernel steps it by (<see cref="SimulationEngine.LaunchPreparationTicks"/>,
/// the site's <c>TransitTicks</c> either way, the trip's <see cref="MissionState.Work"/>), and its start is the stored
/// end tick less that length. The stored end is the one truth about the phase (see
/// <c>AdvanceExpeditions</c>), so a content edit reaches a trip in flight at its next phase here
/// exactly as it does in the kernel. The whole trip is measured from
/// <see cref="MissionState.DepartedAtTick"/>, which is the launch tick: preparation starts there.
/// </para>
/// <para>
/// <paramref name="subTickPermille"/> is how far the view is between this tick and the next
/// (<c>SimulationDriver.TickPhase</c>, in permille), so the animation glides rather than steps. It
/// is zero while paused, which is what makes a paused picture the kernel's exact one.
/// </para>
/// </summary>
public static class TripClock
{
    /// <summary>
    /// The moment of <paramref name="mission"/> at <paramref name="tick"/>, or null for a trip with
    /// nothing to show: <see cref="MissionPhase.Cancelled"/> never left the pad. A landing
    /// (<see cref="MissionPhase.Unloading"/>, <see cref="MissionPhase.Delivered"/>, and <see cref="MissionPhase.Lost"/>, whose craft
    /// came home without its crew) is the end of both spans, and a phase of no length is at its end (<see cref="Through"/>).
    /// </summary>
    public static TripMoment? Of(MissionState mission, StratumDefinition site, long tick, int subTickPermille)
    {
        switch (mission.Phase)
        {
            case MissionPhase.Cancelled:
                return null;
            case MissionPhase.Unloading:
            case MissionPhase.Delivered:
            case MissionPhase.Lost:
                return new TripMoment(mission.Phase, 1000, 1000, 1000);
        }

        var phase = (int)(Through(mission, site, tick, subTickPermille) / 1000);
        var gone = tick - mission.DepartedAtTick;
        int? trip = mission.Work is { } work ? Permille(gone, subTickPermille, TripLength(site, work)) : null;
        return new TripMoment(mission.Phase, phase, trip, Permille(gone, subTickPermille, SimulationEngine.LaunchPreparationTicks + site.TransitTicks));
    }

    /// <summary>
    /// What <paramref name="mission"/> counts down to at <paramref name="tick"/>: home, or the site while its field is
    /// unseen; null with nothing to count, for a trip landed, cancelled or lost. One answer for the feed and the
    /// inspector, so neither says when the craft is home before the craft itself could know.
    /// <para>
    /// The phase's stored end and the lengths of the phases still to come, exact to the tick. The feed once worked it back
    /// from the trip's permille, which on a long trip is a third of a tick wide, and could stand a second out.
    /// </para>
    /// </summary>
    public static TripCountdown? Countdown(MissionState mission, StratumDefinition site, long tick)
    {
        ArgumentNullException.ThrowIfNull(mission);
        ArgumentNullException.ThrowIfNull(site);
        var at = Array.IndexOf(TimedPhases, mission.Phase);
        if (at < 0 || mission.PhaseEndsAtTick is not { } ends)
        {
            return null;
        }

        var home = mission.Work is not null;
        var left = ends - tick;
        foreach (var phase in TimedPhases.Skip(at + 1).Where(p => home || !MissionPhases.HasArrived(p)))
        {
            left += LengthOf(phase, site, mission.Work);
        }

        return new TripCountdown(home, Math.Max(0, left));
    }

    /// <summary>
    /// How far <paramref name="mission"/> is into its current timed phase at <paramref name="tick"/>
    /// and <paramref name="subTickPermille"/> of the next, in milli-ticks, clamped to the phase; null
    /// outside the four timed phases. It is the reading <see cref="TripMoment.PhasePermille"/> is
    /// rounded from, a thousand steps a tick where the permille has a thousand a phase: at one tick a
    /// second the Rift's work moves its permille only every fifth of a second or so, which a craft's shift timed in
    /// real seconds (<see cref="CraftShift.At"/>) would draw as a stutter. Kept off the moment, so a moment
    /// still changes only when something a view shows of it does.
    /// </summary>
    public static long? PhaseMilliTicks(MissionState mission, StratumDefinition site, long tick, int subTickPermille) =>
        mission.Phase is MissionPhase.Preparing or MissionPhase.Outbound or MissionPhase.Working or MissionPhase.Inbound
            ? Elapsed(mission, tick, subTickPermille, LengthOf(mission.Phase, site, mission.Work))
            : null;

    /// <summary>
    /// How far the moment of <see cref="Of"/> is between its <see cref="TripMoment.PhasePermille"/> and the next, in
    /// thousandths of a permille: 0 outside the four timed phases and at a phase's end. Kept off the moment for the
    /// reason <see cref="PhaseMilliTicks"/> is; the featured feed hands it to <see cref="StagePose.At(TripMoment, MissionTimeline, CraftShift, int)"/>
    /// so a drone between two permilles is drawn between them, and not standing on the first until the second comes.
    /// </summary>
    public static int PhaseSubPermille(MissionState mission, StratumDefinition site, long tick, int subTickPermille) =>
        mission.Phase is MissionPhase.Preparing or MissionPhase.Outbound or MissionPhase.Working or MissionPhase.Inbound
            ? (int)(Through(mission, site, tick, subTickPermille) % 1000)
            : 0;

    /// <summary>
    /// Trip time as <c>m:ss</c>: a trip is minutes long, and the player reads it as a duration and not a clock. Here and not
    /// in a view, because the launch screen, the feed and the trip's report all write it and must write it the same.
    /// </summary>
    public static string Text(long ticks) => string.Create(
        CultureInfo.InvariantCulture,
        $"{ticks / Units.TicksPerMinute}:{ticks % Units.TicksPerMinute:00}");

    /// <summary>
    /// Ticks from the launch to the landing: preparation, out, work and home. The work is the
    /// kernel's (<see cref="SiteWork"/>, as the snapshot carries it on the mission), never the
    /// site's authored ticks, which a rock field does not have.
    /// </summary>
    public static long TripLength(StratumDefinition site, SiteWork work)
    {
        long length = 0;
        foreach (var phase in TimedPhases)
        {
            length += LengthOf(phase, site, work);
        }

        return length;
    }

    /// <summary>
    /// The phases that end on a tick, in the order a trip flies them. With <see cref="LengthOf"/> it is
    /// the trip's whole schedule, so <see cref="MissionReplay"/> lays a trip out by the lengths this
    /// clock reads it back with, and cannot put a phase's end where the clock does not.
    /// </summary>
    internal static readonly MissionPhase[] TimedPhases =
    {
        MissionPhase.Preparing, MissionPhase.Outbound, MissionPhase.Working, MissionPhase.Inbound,
    };

    /// <summary>
    /// The length of one of the <see cref="TimedPhases"/>, in ticks, which for the work may be 0. <paramref name="work"/> is null for a trip whose field
    /// is unseen, which has no working phase to ask about yet: asking is a mistake in the caller, and a made-up length would
    /// be drawn as the trip's.
    /// </summary>
    internal static long LengthOf(MissionPhase phase, StratumDefinition site, SiteWork? work) => phase switch
    {
        MissionPhase.Preparing => SimulationEngine.LaunchPreparationTicks,
        MissionPhase.Outbound or MissionPhase.Inbound => site.TransitTicks,
        MissionPhase.Working => work?.WorkTicks
            ?? throw new ArgumentNullException(nameof(work), $"The work at {site.Id} has no length before the craft arrives."),
        _ => throw new ArgumentOutOfRangeException(nameof(phase), phase, "Not a timed phase."),
    };

    /// <summary>
    /// How far through its current timed phase the trip is, in thousandths of a permille, which the permille and the
    /// thousandths past it are both read from.
    /// <para>
    /// <b>A phase of no length is finished</b>, a million: a crew that finds nothing to cut works no ticks, and the kernel
    /// still shows the tick its work began and ended on. Read as a length of one, that tick would be drawn as work half
    /// done.
    /// </para>
    /// </summary>
    private static long Through(MissionState mission, StratumDefinition site, long tick, int subTickPermille)
    {
        var length = LengthOf(mission.Phase, site, mission.Work);
        return length == 0 ? 1_000_000 : Elapsed(mission, tick, subTickPermille, length) * 1000 / length;
    }

    /// <summary>
    /// Milli-ticks since the current phase began, whose start is the stored end less the phase's
    /// <paramref name="length"/>, clamped to the phase for the reason <see cref="Permille"/> is.
    /// </summary>
    private static long Elapsed(MissionState mission, long tick, int subTickPermille, long length) =>
        Math.Clamp(((tick - ((mission.PhaseEndsAtTick ?? tick) - length)) * 1000) + subTickPermille, 0, length * 1000);

    /// <summary>
    /// Whole ticks and the sub-tick share, scaled to a thousand and clamped. Clamping is what keeps
    /// a tick past a stored end (a content edit, a restored checkpoint) from drawing past the end of
    /// its span.
    /// </summary>
    private static int Permille(long elapsedTicks, int subTickPermille, long length) =>
        (int)Math.Clamp((elapsedTicks * 1000 + subTickPermille) / length, 0, 1000);
}

/// <summary>
/// Which trip the stage shows. A pad can be re-launched the moment a craft is home, and two pads
/// can each have one away, so the snapshot can hold several under way; the stage draws one.
/// </summary>
public static class TripOnScreen
{
    /// <summary>
    /// The under-way mission with the highest id whose site has a scene, or null. The newest is the
    /// one the player just sent and is watching, and an older craft still unloading must not take
    /// the stage from it. A site outside <paramref name="sites"/> has no animation to draw, so its
    /// trip is not picked and the stage stays as it was rather than showing the wrong scene.
    /// </summary>
    public static MissionState? Pick(WorldSnapshot snapshot, IReadOnlyCollection<StratumId> sites)
    {
        MissionState? picked = null;
        foreach (var mission in snapshot.Missions)
        {
            if (MissionPhases.IsUnderWay(mission.Phase) && sites.Contains(mission.Site)
                && (picked is null || mission.Id.Value > picked.Id.Value))
            {
                picked = mission;
            }
        }

        return picked;
    }
}
