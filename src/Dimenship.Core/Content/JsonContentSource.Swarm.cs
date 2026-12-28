using Dimenship.Core.Content.Json;
using Dimenship.Core.Programs;
using Dimenship.Core.State;

namespace Dimenship.Core.Content;

/// <summary>
/// A site's swarm (drone swarm spec, Decisions 1, 9 and 10). What is refused is what a launch would find out: it works its
/// trip out whole, so a drone with no program, or a number <see cref="Steering"/> throws at, would stop the game there.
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
        var kind = kinds.FirstOrDefault(k => k.Id.Value == dto.Kind);
        if (kind is null)
        {
            errors.Add(new ContentError(path, $"{at}.kind", dto.Kind is null
                ? "is required: the kind of target its drones are."
                : $"'{dto.Kind}' is no kind of target in targets.json."));
        }
        else if (kind.Properties.FirstOrDefault(p => !SwarmRules.Carried.Contains(p.Id)) is { } missing)
        {
            errors.Add(new ContentError(path, $"{at}.kind", $"'{kind.Id}' declares '{missing.Id}', which no flier carries."));
        }
        else if (rocks == kind.Id)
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
            : new SwarmRules(kind!.Id, new ProgramId(program!), outward, guarded, few, many, from, to, ticks, drone!);
    }

    private static DroneDefinition? Drone(DroneDto? dto, string path, string at, List<ContentError> errors)
    {
        if (dto is null)
        {
            errors.Add(new ContentError(path, at, "is required: what each drone of the swarm is."));
            return null;
        }

        var acceleration = Positive(dto.Acceleration, path, $"{at}.acceleration", errors);
        if (acceleration is < Steering.LeastAcceleration or > FieldRules.LongestDistance)
        {
            errors.Add(new ContentError(path, $"{at}.acceleration",
                $"is {acceleration}; a flier is steered at {Steering.LeastAcceleration} to {FieldRules.LongestDistance} mm per tick²."));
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

        return acceleration is null || weapon is null ? null : new DroneDefinition(acceleration.Value, weapon);
    }

    private static WeaponPart? Weapon(WeaponDto dto, string path, string at, List<ContentError> errors) =>
        Distance(dto.BestRange, path, $"{at}.bestRange", errors) is { } range ? new WeaponPart(range) : null;

    /// <summary>
    /// What a field asks of the tools, the purposes and the programs, checked when all are linked: whoever is sent can work
    /// there, and the swarm's program is one of its own and for the same work. Said at the site and not at the tool, since a
    /// tool that only shoots is a fault only where there are rocks to cut.
    /// </summary>
    private static void CheckFields(
        StrataFile file, string path, IReadOnlyList<StratumDefinition> strata, IReadOnlyList<PurposeDefinition> purposes,
        IReadOnlyList<FittingDefinition> fittings, ProgramsFile programs, IReadOnlyList<FacilityProgram> swarmPrograms,
        List<ContentError> errors)
    {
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

            if (purposes.FirstOrDefault(p => p.Id == sent) is { } purpose && !purpose.Targets.Contains(swarm.Kind))
            {
                errors.Add(new ContentError(path, $"{at}.purpose",
                    $"'{sent}' does not target {swarm.Kind}; the purpose of a site with a swarm lists its kind in its targets."));
            }

            var program = swarmPrograms.FirstOrDefault(p => p.Id == swarm.Program);
            if (program is null)
            {
                // Read off what the file says, so a program refused for a fault of its own is not also said to be missing.
                if (programs.SwarmPrograms?.Any(p => p.Id == swarm.Program.Value) == true)
                {
                    continue;
                }

                errors.Add(new ContentError(path, $"{at}.field.swarm.program", $"no swarm program '{swarm.Program}' in programs.json."));
            }
            else if (program.For != ProgramFor.OfPurpose(sent))
            {
                errors.Add(new ContentError(path, $"{at}.field.swarm.program", $"'{swarm.Program}' is not for {sent}, which is what the site is for."));
            }
        }
    }
}
