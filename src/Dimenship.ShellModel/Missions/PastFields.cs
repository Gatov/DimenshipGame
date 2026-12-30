using Dimenship.Core.Content;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.Core.Trips;

namespace Dimenship.ShellModel.Missions;

/// <summary>
/// A field a real trip found, its rocks or its swarm, named by that trip (trip simulation spec, Decision 4): the one thing a simulation may
/// fly. It is the trip's record and nothing kept beside it, so the field is grown again from <see cref="Seed"/> with
/// today's catalog, as a replay's is, and a field is never offered that no craft of the player's has been to.
/// <para>
/// <paramref name="Dock"/> is the craft of the pad the trip flew from as that pad stands now, or null when the vessel
/// no longer has the pad: the field is still one the player saw, and a simulation over it flies a craft with one bay and
/// no hold of its own, as the kernel reads a dock that authored neither.
/// </para>
/// </summary>
public sealed record PastField(MissionState Trip, StratumDefinition Site, FacilityArchetype? Dock, string PadName)
{
    /// <summary>The seed the trip's field grew from, which is all a simulation needs to grow it again.</summary>
    public ulong Seed => Trip.FieldSeed!.Value;

    /// <summary>The trip as flown, worked out by the kernel from the crew and programs the trip saved.</summary>
    public FieldRun Flown => Trip.Run!;

    /// <summary>Launch to landing, in ticks, of the trip as flown: what a simulation's own length is read beside.</summary>
    public long FlownTicks => TripClock.TripLength(Site, Trip.Work!);

    /// <summary>Whether drones guard the site, so that a simulation over it is <see cref="SimulatedFights"/> and never one flight.</summary>
    public bool IsFight => Site.Field is { Swarm: not null };

    /// <summary>How many drones the trip met: 0 where there is no swarm.</summary>
    public int Drones => Flown.Drones.Count;

    /// <summary>How many rocks the field has.</summary>
    public int Rocks => Flown.Rocks.Count;

    /// <summary>Every rock's load summed, in milli-units: what the field holds, whatever a craft can carry of it.</summary>
    public long Total => Flown.Rocks.Sum(r => r.Load);

    /// <summary>
    /// The bays a simulation over this field may fill: the kernel's own limit (<see cref="SiteWork.MostBots"/>), so a
    /// simulated crew is one the pad could launch.
    /// </summary>
    public int OpenBays => SiteWork.MostBots(Site, Dock);

    /// <summary>
    /// The field in one line, for a picker: when its trip left, from which pad, what it found and how long it was flown.
    /// </summary>
    public string Words => $"{Name} · {Found}";

    /// <summary>The first half of <see cref="Words"/>, which names the field by its trip: <c>T+04:31:02 · PAD 1</c>.</summary>
    public string Name => $"{Units.FormatSimTime(Trip.DepartedAtTick)} · {PadName}";

    /// <summary>
    /// The second half: what the trip found and how long it was flown, <c>9 ROCKS · 14,200 KG · FLOWN IN 3:37</c>, and of a fight whom it met and how it came
    /// out, <c>3 DRONES · WON · FLOWN IN 3:37</c>.
    /// </summary>
    public string Found => IsFight
        ? $"{SimulationWords.Drones(Drones)} · {SimulationWords.Outcome(Flown)} · FLOWN IN {TripClock.Text(FlownTicks)}"
        : $"{Rocks} ROCKS · {ItemQuantity.Digits(Total)} KG · FLOWN IN {TripClock.Text(FlownTicks)}";
}

/// <summary>
/// The fields on offer to a simulation: one for every trip that brought its field home, from the rocks or from a fight.
/// <para>
/// Read off the mission records, which are kept for the life of the campaign, and never listed anywhere else: a list
/// kept beside them would be the trips stored a second way, and would go stale on the first load of an older save.
/// </para>
/// </summary>
public static class PastFields
{
    /// <summary>The name a field's pad goes by when the vessel no longer has it.</summary>
    public const string PadGone = "PAD ?";

    /// <summary>Every field on offer, the latest launch first, since the trip just flown is the one a player comes to try again.</summary>
    public static IReadOnlyList<PastField> Of(WorldSnapshot snapshot, ContentCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        ArgumentNullException.ThrowIfNull(catalog);
        return snapshot.Missions
            .Select(m => FieldOf(m, snapshot, catalog))
            .OfType<PastField>()
            .OrderByDescending(f => f.Trip.DepartedAtTick)
            .ThenByDescending(f => f.Trip.Id.Value)
            .ToList();
    }

    /// <summary>
    /// The trip whose field is the first of <see cref="Of(WorldSnapshot, ContentCatalog)"/>, or null while no field is on
    /// offer: where the computer's SIMULATE opens (Decision 11). Asked of the mission records alone, since it is read on
    /// every snapshot and a whole <see cref="PastField"/> a trip would be made for one id.
    /// </summary>
    public static MissionId? Latest(WorldSnapshot snapshot, ContentCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        ArgumentNullException.ThrowIfNull(catalog);
        return snapshot.Missions
            .Where(m => Offers(m, catalog))
            .MaxBy(m => (m.DepartedAtTick, m.Id.Value))?.Id;
    }

    /// <summary>The field of one trip, or null when it offers none.</summary>
    public static PastField? Of(MissionId trip, WorldSnapshot snapshot, ContentCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        ArgumentNullException.ThrowIfNull(catalog);
        return snapshot.Mission(trip) is { } mission ? FieldOf(mission, snapshot, catalog) : null;
    }

    /// <summary>
    /// Whether <paramref name="mission"/> offers its field. It does once it is home with a run to show: a trip still
    /// away has a field the player is watching for the first time, a trip called back saw none, and a timed site has
    /// none. <b>A lost trip does only when a bot of it came home</b>, one that never left the craft (fighter programs spec, Decision 6; the owner,
    /// 2026-12-29): with nobody back, nobody knows whom they met. The one test, so a trip's line in the log offers a simulation exactly when the setup lists its field.
    /// </summary>
    public static bool Offers(MissionState mission, ContentCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(mission);
        ArgumentNullException.ThrowIfNull(catalog);
        return SiteOf(mission, catalog) is not null && (mission.Phase != MissionPhase.Lost || mission.Run!.Outcomes.Any(outcome => !outcome.Left));
    }

    private static PastField? FieldOf(MissionState mission, WorldSnapshot snapshot, ContentCatalog catalog) =>
        Offers(mission, catalog) ? FoundBy(mission, snapshot, catalog) : null;

    /// <summary>The site of a trip that is home and found a field there, whatever it held.</summary>
    private static StratumDefinition? SiteOf(MissionState mission, ContentCatalog catalog) =>
        MissionPhases.IsHome(mission.Phase) && mission is { Run: not null, Work: not null, FieldSeed: not null }
        && catalog.Stratum(mission.Site) is { Field: not null } site
            ? site
            : null;

    /// <summary>
    /// The field a trip found, offered to a simulation or not, or null for one that found none: what a replay's reasons are traced over. The
    /// setup and its buttons ask <see cref="Offers"/> and <see cref="Of(WorldSnapshot, ContentCatalog)"/>, never this.
    /// </summary>
    internal static PastField? FoundBy(MissionState mission, WorldSnapshot snapshot, ContentCatalog catalog)
    {
        if (SiteOf(mission, catalog) is not { } site)
        {
            return null;
        }

        var pad = snapshot.Executor(mission.Dock);
        return new PastField(
            mission,
            site,
            pad is null ? null : catalog.Facility(pad.Archetype),
            pad is null ? PadGone : LaunchPads.NameOf(snapshot, mission.Dock));
    }
}
