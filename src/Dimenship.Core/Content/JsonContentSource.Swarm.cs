using Dimenship.Core.Content.Json;
using Dimenship.Core.Programs;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;

namespace Dimenship.Core.Content;

/// <summary>
/// A site's swarm (drone swarm spec, Decisions 1, 9 and 10). What is refused is what a launch would find out: it works its
/// trip out whole, so a drone with no program, or a number <see cref="Trips.Steering"/> throws at, would stop the game there.
/// </summary>
public sealed partial class JsonContentSource
{
    /// <summary>
    /// Whether a field is written with a swarm and not one of its rocks' numbers. One of them left in is a field of rocks
    /// with the rest forgotten, and is asked for the rest.
    /// </summary>
    private static bool IsWithoutRocks(RockFieldDto dto) =>
        dto is
        {
            Swarm: not null, Kind: null, Sizes: null, LeastTotal: null, Fewest: null, Most: null,
            Near: null, Far: null, Side: null, Gap: null, Stand: null,
        };

    /// <summary>
    /// The numbers of a swarm, each required, and their order: near, far, ring, distance. Its program is only read here:
    /// programs link after sites do, and <see cref="CheckFields"/> looks it up.
    /// </summary>
    private static SwarmRules? Swarm(
        SwarmDto dto, TargetKindId? rocks, string at, IReadOnlyList<TargetKind> kinds, ContentFields read)
    {
        var before = read.Faults;
        var kind = Kind(dto.Kind, SwarmRules.Carried, "drones", $"{at}.kind", kinds, read);
        if (kind is not null && rocks == kind.Id)
        {
            read.Refuse($"{at}.kind", $"'{kind.Id}' is what the field's rocks are; a program could not tell a drone from one.");
        }

        var program = read.Required(dto.Program, $"{at}.program");
        var distance = Distance(dto.Distance, $"{at}.distance", read);
        var ring = Distance(dto.Ring, $"{at}.ring", read);
        var fewest = read.Count(dto.Fewest, $"{at}.fewest");
        var most = read.Count(dto.Most, $"{at}.most");
        read.AtMost(most, SwarmRules.MostDrones, "drones; a swarm has at most", $"{at}.most");
        var near = Distance(dto.Near, $"{at}.near", read);
        var far = Distance(dto.Far, $"{at}.far", read);
        var sprint = read.Positive(dto.SprintTicks, FieldRules.LongestTicks, "ticks; a sprint lasts at most", $"{at}.sprintTicks");
        var scrap = Kind(dto.ScrapKind, FieldRock.Carried, "heaps of scrap", $"{at}.scrapKind", kinds, read);
        if (scrap is not null && (scrap.Id == rocks || scrap.Id == kind?.Id))
        {
            read.Refuse($"{at}.scrapKind", $"'{scrap.Id}' is what something else in the field is; a program could not tell scrap from it.");
        }

        var loads = read.Positive(dto.LoadsPerTick, FieldRules.LargestLoad, "a tick; a bot loads at most", $"{at}.loadsPerTick");
        var drone = Drone(dto.Drone, $"{at}.drone", read);
        if (read.Faults > before || distance is not { } outward || ring is not { } guarded || fewest is not { } few
            || most is not { } many || near is not { } from || far is not { } to || sprint is not { } ticks)
        {
            return null;
        }

        if (guarded >= outward)
        {
            read.Refuse($"{at}.ring", $"is {guarded}; it stops short of the craft, {outward} from the ship.");
        }

        if (to > guarded)
        {
            read.Refuse($"{at}.far", $"is {to}; a drone stands inside the ring it guards, {guarded}.");
        }

        if (from > to)
        {
            read.Refuse($"{at}.near", $"is {from}, further than the furthest a drone stands, {to}.");
        }

        if (few > many)
        {
            read.Refuse($"{at}.fewest", $"is {few}, more than the most drones, {many}.");
        }

        return read.Faults > before
            ? null
            : new SwarmRules(
                kind!.Id, new ProgramId(program!), outward, guarded, few, many, from, to, ticks, scrap!.Id, loads!.Value, drone!);
    }

    private static DroneDefinition? Drone(DroneDto? dto, string at, ContentFields read)
    {
        if (dto is null)
        {
            read.Refuse(at, "is required: what each drone of the swarm is.");
            return null;
        }

        var acceleration = read.Positive(dto.Acceleration, $"{at}.acceleration");
        if (acceleration is < FieldRules.LeastAcceleration or > FieldRules.LongestDistance)
        {
            read.Refuse(
                $"{at}.acceleration",
                $"is {acceleration}; a flier is steered at {FieldRules.LeastAcceleration} to {FieldRules.LongestDistance} mm per tick².");
        }

        WeaponPart? weapon = null;
        if (dto.Weapon is null)
        {
            read.Refuse($"{at}.weapon", "is required: a drone circles its target at its weapon's range.");
        }
        else
        {
            weapon = Weapon(dto.Weapon, $"{at}.weapon", read);
        }

        var strength = Strength(dto.Strength, $"{at}.strength", read);
        var scrap = read.NonNegative(dto.Scrap, $"{at}.scrap");
        read.AtMost(scrap, FieldRules.LargestLoad, "of scrap; a drone leaves at most", $"{at}.scrap");
        if (scrap % Units.MilliPerUnit > 0)
        {
            read.Refuse($"{at}.scrap", $"is {scrap}; a load is a whole number of kilograms.");
        }

        return acceleration is null || weapon is null || strength is null || scrap is null
            ? null
            : new DroneDefinition(acceleration.Value, weapon, strength.Value, scrap.Value);
    }

    private static WeaponPart? Weapon(WeaponDto dto, string at, ContentFields read)
    {
        var best = Distance(dto.BestRange, $"{at}.bestRange", read);
        var far = Distance(dto.FarRange, $"{at}.farRange", read);
        if (far < best && best <= FieldRules.LongestDistance)
        {
            read.Refuse($"{at}.farRange", $"is {far}, nearer than the best range, {best}.");
        }

        var damage = read.Positive(dto.Damage, BotPartLimits.MostStrength, "of damage; a shot does at most", $"{at}.damage");
        var ticks = read.Positive(dto.FireTicks, FieldRules.LongestTicks, "ticks; a weapon fires at least once in", $"{at}.fireTicks");
        var turn = read.Positive(
            dto.TurnSpeed, BotPartLimits.MostTurnSpeed, "millionths of a radian a tick; a gun turns at most at", $"{at}.turnSpeed");
        return best is null || far is null || damage is null || ticks is null || turn is null
            ? null
            : new WeaponPart(best.Value, far.Value, damage.Value, ticks.Value, turn.Value);
    }

    /// <summary>What a fitting or a drone takes before it breaks.</summary>
    private static long? Strength(long? value, string at, ContentFields read) =>
        read.Positive(value, BotPartLimits.MostStrength, "of strength; the most is", at);

    /// <summary>
    /// What a field asks of the tools and the programs, checked when all are linked: whoever is sent can work
    /// there, and the swarm's program is one of its own and for the same work. Said at the site and not at the tool, since a
    /// tool that only shoots is a fault only where there are rocks to cut.
    /// <para>
    /// A strength is the exception, said at the fitting that lacks it. It is asked of each fitting a bot sent to a swarm may
    /// carry, which is any but the tool of other work, and of no other: a tree with no swarm says nothing of strengths.
    /// </para>
    /// </summary>
    private static void CheckFields(
        StrataFile file, IReadOnlyList<StratumDefinition> strata, FittingsFile fittingsFile, IReadOnlyList<FittingDefinition> fittings,
        ProgramsFile programs, IReadOnlyList<FacilityProgram> swarmPrograms, IReadOnlyDictionary<string, ContentFields> read)
    {
        var fighters = strata.Where(s => s.Field?.Swarm is not null).Select(s => s.Purpose).ToHashSet();
        foreach (var fitting in fittings.Where(f => f.Strength is null && fighters.Count > 0 && (f.Tool is not { } tool || fighters.Contains(tool.Purpose))))
        {
            var at = Place("fittings", fittingsFile.Fittings, dto => dto.Id == fitting.Id.Value);
            read["fittings.json"].Refuse(
                $"{at}.strength", "is required: a bot that carries it can be sent to a swarm, and it would never break.");
        }

        var sites = read["strata.json"];
        foreach (var (dto, at) in sites.Each(file.Strata, "strata"))
        {
            // By id and not by place: a site already refused is not among the linked.
            var site = strata.FirstOrDefault(s => s.Id.Value == dto.Id);
            if (site?.Field is not { } field || site.Purpose is not { } sent)
            {
                continue;
            }

            var tools = fittings.Where(f => f.Tool?.Purpose == sent).ToList();
            if (field.HasRocks && tools.FirstOrDefault(f => f.Tool!.CutsPerTick == 0) is { } blunt)
            {
                sites.Refuse($"{at}.purpose", $"'{sent}' has a tool that cuts nothing, {blunt.Label}, and the field has rocks.");
            }

            if (field.Swarm is not { } swarm)
            {
                continue;
            }

            if (tools.FirstOrDefault(f => f.Tool!.Weapon is null) is { } harmless)
            {
                sites.Refuse($"{at}.purpose", $"'{sent}' has a tool that is no weapon, {harmless.Label}, and the field has a swarm.");
            }

            var program = swarmPrograms.FirstOrDefault(p => p.Id == swarm.Program);
            if (program is not null)
            {
                if (program.For != ProgramFor.OfPurpose(sent))
                {
                    sites.Refuse($"{at}.field.swarm.program", $"'{swarm.Program}' is not for {sent}, which is what the site is for.");
                }
            }
            else if (programs.SwarmPrograms?.Any(p => p.Id == swarm.Program.Value) != true)
            {
                // Read off what the file says, so a program refused for a fault of its own is not also said to be missing.
                sites.Refuse($"{at}.field.swarm.program", $"no swarm program '{swarm.Program}' in programs.json.");
            }
        }
    }
}
