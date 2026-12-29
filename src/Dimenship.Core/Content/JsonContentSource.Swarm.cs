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
        SwarmDto dto, TargetKindId? rocks, string path, string at, IReadOnlyList<TargetKind> kinds, List<ContentError> errors)
    {
        var before = errors.Count;
        var kind = Kind(dto.Kind, SwarmRules.Carried, "drones", path, $"{at}.kind", kinds, errors);
        if (kind is not null && rocks == kind.Id)
        {
            errors.Add(new ContentError(path, $"{at}.kind", $"'{kind.Id}' is what the field's rocks are; a program could not tell a drone from one."));
        }

        var program = Required(dto.Program, path, $"{at}.program", errors);
        var distance = Distance(dto.Distance, path, $"{at}.distance", errors);
        var ring = Distance(dto.Ring, path, $"{at}.ring", errors);
        var fewest = Count(dto.Fewest, path, $"{at}.fewest", errors);
        var most = Count(dto.Most, path, $"{at}.most", errors);
        AtMost(most, SwarmRules.MostDrones, "drones; a swarm has at most", path, $"{at}.most", errors);
        var near = Distance(dto.Near, path, $"{at}.near", errors);
        var far = Distance(dto.Far, path, $"{at}.far", errors);
        var sprint = Positive(dto.SprintTicks, path, $"{at}.sprintTicks", errors);
        AtMost(sprint, FieldRules.LongestTicks, "ticks; a sprint lasts at most", path, $"{at}.sprintTicks", errors);
        var scrap = Kind(dto.ScrapKind, FieldRock.Carried, "heaps of scrap", path, $"{at}.scrapKind", kinds, errors);
        if (scrap is not null && (scrap.Id == rocks || scrap.Id == kind?.Id))
        {
            errors.Add(new ContentError(path, $"{at}.scrapKind", $"'{scrap.Id}' is what something else in the field is; a program could not tell scrap from it."));
        }

        var loads = Positive(dto.LoadsPerTick, path, $"{at}.loadsPerTick", errors);
        AtMost(loads, FieldRules.LargestLoad, "a tick; a bot loads at most", path, $"{at}.loadsPerTick", errors);
        var drone = Drone(dto.Drone, path, $"{at}.drone", errors);
        if (errors.Count > before || distance is not { } outward || ring is not { } guarded || fewest is not { } few
            || most is not { } many || near is not { } from || far is not { } to || sprint is not { } ticks)
        {
            return null;
        }

        if (guarded >= outward)
        {
            errors.Add(new ContentError(path, $"{at}.ring", $"is {guarded}; it stops short of the craft, {outward} from the ship."));
        }

        if (to > guarded)
        {
            errors.Add(new ContentError(path, $"{at}.far", $"is {to}; a drone stands inside the ring it guards, {guarded}."));
        }

        if (from > to)
        {
            errors.Add(new ContentError(path, $"{at}.near", $"is {from}, further than the furthest a drone stands, {to}."));
        }

        if (few > many)
        {
            errors.Add(new ContentError(path, $"{at}.fewest", $"is {few}, more than the most drones, {many}."));
        }

        return errors.Count > before
            ? null
            : new SwarmRules(
                kind!.Id, new ProgramId(program!), outward, guarded, few, many, from, to, ticks, scrap!.Id, loads!.Value, drone!);
    }

    private static DroneDefinition? Drone(DroneDto? dto, string path, string at, List<ContentError> errors)
    {
        if (dto is null)
        {
            errors.Add(new ContentError(path, at, "is required: what each drone of the swarm is."));
            return null;
        }

        var acceleration = Positive(dto.Acceleration, path, $"{at}.acceleration", errors);
        if (acceleration is < FieldRules.LeastAcceleration or > FieldRules.LongestDistance)
        {
            errors.Add(new ContentError(path, $"{at}.acceleration",
                $"is {acceleration}; a flier is steered at {FieldRules.LeastAcceleration} to {FieldRules.LongestDistance} mm per tick²."));
        }

        WeaponPart? weapon = null;
        if (dto.Weapon is null)
        {
            errors.Add(new ContentError(path, $"{at}.weapon", "is required: a drone circles its target at its weapon's range."));
        }
        else
        {
            weapon = Weapon(dto.Weapon, path, $"{at}.weapon", errors);
        }

        var strength = Strength(dto.Strength, path, $"{at}.strength", errors);
        var scrap = NonNegative(dto.Scrap, path, $"{at}.scrap", errors);
        AtMost(scrap, FieldRules.LargestLoad, "of scrap; a drone leaves at most", path, $"{at}.scrap", errors);
        if (scrap % Units.MilliPerUnit > 0)
        {
            errors.Add(new ContentError(path, $"{at}.scrap", $"is {scrap}; a load is a whole number of kilograms."));
        }

        return acceleration is null || weapon is null || strength is null || scrap is null
            ? null
            : new DroneDefinition(acceleration.Value, weapon, strength.Value, scrap.Value);
    }

    private static WeaponPart? Weapon(WeaponDto dto, string path, string at, List<ContentError> errors)
    {
        var best = Distance(dto.BestRange, path, $"{at}.bestRange", errors);
        var far = Distance(dto.FarRange, path, $"{at}.farRange", errors);
        if (far < best && best <= FieldRules.LongestDistance)
        {
            errors.Add(new ContentError(path, $"{at}.farRange", $"is {far}, nearer than the best range, {best}."));
        }

        var damage = Positive(dto.Damage, path, $"{at}.damage", errors);
        AtMost(damage, BotPartLimits.MostStrength, "of damage; a shot does at most", path, $"{at}.damage", errors);
        var ticks = Positive(dto.FireTicks, path, $"{at}.fireTicks", errors);
        AtMost(ticks, FieldRules.LongestTicks, "ticks; a weapon fires at least once in", path, $"{at}.fireTicks", errors);
        var turn = Positive(dto.TurnSpeed, path, $"{at}.turnSpeed", errors);
        AtMost(turn, BotPartLimits.MostTurnSpeed, "millionths of a radian a tick; a gun turns at most at", path, $"{at}.turnSpeed", errors);
        return best is null || far is null || damage is null || ticks is null || turn is null
            ? null
            : new WeaponPart(best.Value, far.Value, damage.Value, ticks.Value, turn.Value);
    }

    /// <summary>What a fitting or a drone takes before it breaks.</summary>
    private static long? Strength(long? value, string path, string at, List<ContentError> errors)
    {
        var strength = Positive(value, path, at, errors);
        AtMost(strength, BotPartLimits.MostStrength, "of strength; the most is", path, at, errors);
        return strength;
    }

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
        StrataFile file, string path, IReadOnlyList<StratumDefinition> strata, FittingsFile fittingsFile, string fittingsPath,
        IReadOnlyList<FittingDefinition> fittings, ProgramsFile programs, IReadOnlyList<FacilityProgram> swarmPrograms, List<ContentError> errors)
    {
        var fighters = strata.Where(s => s.Field?.Swarm is not null).Select(s => s.Purpose).ToHashSet();
        foreach (var fitting in fittings.Where(f => f.Strength is null && fighters.Count > 0 && (f.Tool is not { } tool || fighters.Contains(tool.Purpose))))
        {
            var place = (fittingsFile.Fittings ?? Array.Empty<FittingDto>()).TakeWhile(f => f.Id != fitting.Id.Value).Count();
            errors.Add(new ContentError(
                fittingsPath, $"fittings[{place}].strength", "is required: a bot that carries it can be sent to a swarm, and it would never break."));
        }

        for (var i = 0; i < (file.Strata?.Count ?? 0); i++)
        {
            // By id and not by place: a site already refused is not among the linked.
            var site = strata.FirstOrDefault(s => s.Id.Value == file.Strata![i].Id);
            if (site?.Field is not { } field || site.Purpose is not { } sent)
            {
                continue;
            }

            var at = $"strata[{i}]";
            var tools = fittings.Where(f => f.Tool?.Purpose == sent).ToList();
            if (field.HasRocks && tools.FirstOrDefault(f => f.Tool!.CutsPerTick == 0) is { } blunt)
            {
                errors.Add(new ContentError(path, $"{at}.purpose", $"'{sent}' has a tool that cuts nothing, {blunt.Label}, and the field has rocks."));
            }

            if (field.Swarm is not { } swarm)
            {
                continue;
            }

            if (tools.FirstOrDefault(f => f.Tool!.Weapon is null) is { } harmless)
            {
                errors.Add(new ContentError(path, $"{at}.purpose", $"'{sent}' has a tool that is no weapon, {harmless.Label}, and the field has a swarm."));
            }

            var program = swarmPrograms.FirstOrDefault(p => p.Id == swarm.Program);
            if (program is not null)
            {
                if (program.For != ProgramFor.OfPurpose(sent))
                {
                    errors.Add(new ContentError(path, $"{at}.field.swarm.program", $"'{swarm.Program}' is not for {sent}, which is what the site is for."));
                }
            }
            else if (programs.SwarmPrograms?.Any(p => p.Id == swarm.Program.Value) != true)
            {
                // Read off what the file says, so a program refused for a fault of its own is not also said to be missing.
                errors.Add(new ContentError(path, $"{at}.field.swarm.program", $"no swarm program '{swarm.Program}' in programs.json."));
            }
        }
    }
}
