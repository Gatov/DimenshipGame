using Dimenship.Core.Content;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;

namespace Dimenship.ShellModel.Missions;

/// <summary>Where a trip's craft is, seen from its station at the site (rift mining animation spec, Decision 7).</summary>
public enum CraftPresence
{
    /// <summary>Not there, and not on its way: preparing at the pad, or home again. The station is dark.</summary>
    Absent,

    /// <summary>On its way: the station has woken, and a lit arc turns on it.</summary>
    Awaited,

    /// <summary>Shifting in at its station.</summary>
    ShiftingIn,

    /// <summary>Holding station while the work goes on.</summary>
    Present,

    /// <summary>Shifting out of its station.</summary>
    ShiftingOut,

    /// <summary>Gone home: the station's arc fades as it goes.</summary>
    Departed,
}

/// <summary>
/// The craft's presence at its station, and how far through it in permille: a shift's progress, or
/// for <see cref="CraftPresence.Departed"/> how far the station's arc has faded. The craft moves by
/// dimensional shift, so it appears at its station and leaves it in place; it never slides down a
/// corridor, which said it flew in.
/// <para>
/// <b>A shift lasts <see cref="ShiftMs"/> of real time</b>, measured from the kernel's clock: the real time into a
/// transit, or left in it, is its milli-ticks at the clock's speed. So it is a pure function, and a feed shown mid-transit, a resume
/// and a speed change agree. With no real-time reading (a demo shell, which is tick-locked, or a
/// card), or a transit too short in real time to hold a shift (every transit at ×30), it takes the
/// transit's last <see cref="FallbackPermille"/> to shift in and its first to shift out; at the demo's
/// ×5 a 20-tick transit is four seconds, so 300 permille is exactly 1.2 seconds and the demo looks as a
/// campaign does. Integers only, as everything in this project.
/// </para>
/// </summary>
public readonly record struct CraftShift(CraftPresence Presence, int Permille)
{
    /// <summary>Real milliseconds a shift in or out takes, when the clock's speed is known.</summary>
    public const int ShiftMs = 1200;

    /// <summary>The share of a transit a shift takes when its real time is not known, in permille.</summary>
    public const int FallbackPermille = 300;

    /// <summary>Whether the craft is drawn at all: shifting in, holding station, or shifting out.</summary>
    public bool Shown => Presence is CraftPresence.ShiftingIn or CraftPresence.Present or CraftPresence.ShiftingOut;

    /// <summary>Whether the station is lit: from the launch's departure until the craft has gone home.</summary>
    public bool StationAwake => Presence is not CraftPresence.Absent;

    /// <summary>The craft at <paramref name="moment"/> with no real-time reading: the shift takes <see cref="FallbackPermille"/> of the transit.</summary>
    public static CraftShift Of(TripMoment moment) => At(moment, transitTicks: 0, phaseMilliTicks: null, msPerTick: 0);

    /// <summary>
    /// The craft of <paramref name="mission"/> at <paramref name="tick"/> and <paramref name="subTickPermille"/> of the
    /// next, whose <paramref name="moment"/> that is: a feed's, a tick lasting <paramref name="msPerTick"/>.
    /// <para>
    /// <b>A craft whose work is over is on its way home</b>, though the kernel shows it working until the tick is out: only
    /// a work of no length ends inside a tick (<c>AdvanceExpeditions</c>), and the flight home is counted from that end.
    /// Held at its station until the phase changed, the craft was by then a tick into its shift, which at ×1 is nearly all
    /// of it, and it was gone in one frame.
    /// </para>
    /// </summary>
    public static CraftShift At(
        TripMoment moment, MissionState mission, StratumDefinition site, long tick, int subTickPermille, int msPerTick)
    {
        ArgumentNullException.ThrowIfNull(mission);
        ArgumentNullException.ThrowIfNull(site);
        var over = mission is { Phase: MissionPhase.Working, PhaseEndsAtTick: { } end } ? ((tick - end) * 1000) + subTickPermille : 0;
        return over > 0
            ? At(moment with { Phase = MissionPhase.Inbound, PhasePermille = Share(over, site.TransitTicks * 1000) }, site.TransitTicks, over, msPerTick)
            : At(moment, site.TransitTicks, TripClock.PhaseMilliTicks(mission, site, tick, subTickPermille), msPerTick);
    }

    /// <summary>
    /// The craft at <paramref name="moment"/>, a transit of <paramref name="transitTicks"/> being
    /// <paramref name="phaseMilliTicks"/> in (<see cref="TripClock.PhaseMilliTicks"/>) with a tick
    /// lasting <paramref name="msPerTick"/>. A null reading or a speed of 0 falls back to permille.
    /// </summary>
    public static CraftShift At(TripMoment moment, long transitTicks, long? phaseMilliTicks, int msPerTick)
    {
        var p = moment.PhasePermille;

        switch (moment.Phase)
        {
            case MissionPhase.Working:
                return new CraftShift(CraftPresence.Present, 0);
            case MissionPhase.Outbound:
                if (RealTime(transitTicks, phaseMilliTicks, msPerTick) is { } outbound)
                {
                    var left = outbound.PhaseMs - outbound.InMs;
                    return left < ShiftMs
                        ? new CraftShift(CraftPresence.ShiftingIn, Share(ShiftMs - Math.Max(0, left), ShiftMs))
                        : new CraftShift(CraftPresence.Awaited, 0);
                }

                return p < 1000 - FallbackPermille
                    ? new CraftShift(CraftPresence.Awaited, 0)
                    : new CraftShift(CraftPresence.ShiftingIn, Share(p - (1000 - FallbackPermille), FallbackPermille));
            case MissionPhase.Inbound:
                if (RealTime(transitTicks, phaseMilliTicks, msPerTick) is { } inbound)
                {
                    return inbound.InMs < ShiftMs
                        ? new CraftShift(CraftPresence.ShiftingOut, Share(Math.Max(0, inbound.InMs), ShiftMs))
                        : new CraftShift(CraftPresence.Departed, Share(inbound.InMs - ShiftMs, inbound.PhaseMs - ShiftMs));
                }

                return p < FallbackPermille
                    ? new CraftShift(CraftPresence.ShiftingOut, Share(p, FallbackPermille))
                    : new CraftShift(CraftPresence.Departed, Share(p - FallbackPermille, 1000 - FallbackPermille));
            default:
                return new CraftShift(CraftPresence.Absent, 0);
        }
    }

    /// <summary>
    /// The transit's whole length and the time into it in real milliseconds, or null when there is no
    /// reading or the transit is too short in real time to hold a shift.
    /// </summary>
    private static (long PhaseMs, long InMs)? RealTime(long transitTicks, long? phaseMilliTicks, int msPerTick)
    {
        if (phaseMilliTicks is not { } at || msPerTick <= 0 || transitTicks <= 0)
        {
            return null;
        }

        var phaseMs = transitTicks * msPerTick;
        return phaseMs <= ShiftMs ? null : (phaseMs, at * msPerTick / 1000);
    }

    private static int Share(long part, long whole) => whole <= 0 ? 1000 : (int)Math.Clamp(part * 1000 / whole, 0, 1000);
}
