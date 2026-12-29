using Dimenship.Core.Content;
using Dimenship.Core.Presentation;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.Core.Trips;

namespace Dimenship.ShellModel.Missions;

/// <summary>What an entry of a <see cref="MissionLog"/> records.</summary>
public enum MissionLogStep
{
    /// <summary>The launch was ordered and the craft is preparing at its pad.</summary>
    Launched,

    /// <summary>The craft left the pad.</summary>
    Departed,

    /// <summary>The craft reached the site and the work began.</summary>
    Arrived,

    /// <summary>A bot began something: a flight, a cut, an unload, a wait. Only a rock field's trip has these.</summary>
    Bot,

    /// <summary>The work ended and the craft left for home.</summary>
    LeftSite,

    /// <summary>The craft is back at its pad. Its cargo may still wait for room, which the mission's phase says.</summary>
    Docked,
}

/// <summary>
/// One entry: the vessel's <paramref name="Tick"/> it happened at and what it was. <paramref name="Bay"/>,
/// <paramref name="Leg"/> and <paramref name="Bot"/>, the name of the bot that flew it, are a
/// <see cref="MissionLogStep.Bot"/> entry's, and 0 and null on any other. The leg is the
/// kernel's own, whose ticks count from the arrival and not from the vessel's clock.
/// </summary>
public sealed record MissionLogEntry(long Tick, MissionLogStep Step, int Bay = 0, BotLeg? Leg = null, string? Bot = null);

/// <summary>
/// Everything that happened on one trip, in order: a list of its own, for debugging and analysis (issue #115), apart from
/// the vessel's event log, which says a trip once, as it ends (<see cref="EventNews.IsNews"/>). No screen shows it yet.
/// <para>
/// <b>It is worked out from the mission's record and stored nowhere</b>, as a <see cref="MissionReplay"/> is. A second
/// journal in the save was rejected: it would be a copy of <see cref="MissionState.Run"/> that could disagree with it, and
/// it would have nothing on the trips flown before it. So every trip of the campaign has its log, and one worked out after
/// a retune is the retuned trip's.
/// </para>
/// <para>
/// What the record does not hold is not here: the tick a craft was called back at, and the tick a cargo that waited at the
/// pad was landed at. The journal has both for as long as its window lasts.
/// </para>
/// </summary>
public static class MissionLog
{
    /// <summary>
    /// The log of <paramref name="mission"/> to <paramref name="site"/> up to <paramref name="now"/>'s tick, its bots named
    /// as that snapshot names them. A
    /// trip still away has only what has happened: its run is known whole from the arrival, and a log that listed all of it
    /// would tell the player how the trip ends.
    /// </summary>
    public static IReadOnlyList<MissionLogEntry> Of(MissionState mission, StratumDefinition site, WorldSnapshot now)
    {
        ArgumentNullException.ThrowIfNull(mission);
        ArgumentNullException.ThrowIfNull(site);
        ArgumentNullException.ThrowIfNull(now);
        var tick = mission.DepartedAtTick;
        var log = new List<MissionLogEntry> { new(tick, MissionLogStep.Launched) };
        if (mission.Phase == MissionPhase.Cancelled)
        {
            return log;
        }

        foreach (var phase in TripClock.TimedPhases)
        {
            // The phase the trip is in has not ended. A craft docked or home is in none of them, and has ended them all.
            if (phase == mission.Phase)
            {
                break;
            }

            tick += TripClock.LengthOf(phase, site, mission.Work);
            log.Add(new MissionLogEntry(tick, EndOf(phase)));
            if (phase == MissionPhase.Outbound && mission.Run is { } run)
            {
                log.AddRange(Bots(run, tick, now.Tick, CrewNames.Of(mission, now)));
            }
        }

        return log;
    }

    /// <summary>The crew's legs begun by <paramref name="now"/>, by tick and then by bay.</summary>
    private static IEnumerable<MissionLogEntry> Bots(FieldRun run, long arrived, long now, IReadOnlyDictionary<int, string> crew) =>
        run.Bots
            .SelectMany((legs, bot) => legs.Select(leg =>
                new MissionLogEntry(arrived + leg.Start, MissionLogStep.Bot, run.Bays[bot], leg, crew[run.Bays[bot]])))
            .Where(entry => entry.Tick <= now)
            .OrderBy(entry => entry.Tick)
            .ThenBy(entry => entry.Bay);

    private static MissionLogStep EndOf(MissionPhase phase) => phase switch
    {
        MissionPhase.Preparing => MissionLogStep.Departed,
        MissionPhase.Outbound => MissionLogStep.Arrived,
        MissionPhase.Working => MissionLogStep.LeftSite,
        MissionPhase.Inbound => MissionLogStep.Docked,
        _ => throw new ArgumentOutOfRangeException(nameof(phase), phase, "Not a timed phase."),
    };
}
