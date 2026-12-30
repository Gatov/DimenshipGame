using Dimenship.Core.Content;
using Dimenship.Core.Programs;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.Core.Tests.Trips;

namespace Dimenship.Core.Tests.Simulation;

/// <summary>
/// Mining programs nobody wrote, one a seed: one to four rules of branches over the bot's three facts and how full it is,
/// with target lines of up to six stages over distance, locks and load, returns and exits, nested two deep. For a test that
/// asks something of every program a player could write and not only of the few a fixture names, which are all shaped
/// like Nearest Rock: a return under a target, two target lines in one cycle and an action in an <c>else</c> come up here
/// and nowhere else.
/// <para>
/// A draw <see cref="ProgramCheck"/> faults is thrown away and drawn again, so every program answered is one the editor
/// would save. The check is the game's own on purpose: a generator with rules of its own for what may follow an exit would
/// drift from the language the day it changes.
/// </para>
/// </summary>
internal static class RandomBotPrograms
{
    private static readonly TargetKindId Rock = new("rock");
    private static readonly ContentCatalog Catalog = FieldVessel.Builder().Catalog();
    private static readonly ProgramFor Miners = ProgramFor.OfPurpose(FieldVessel.Mining);
    private static readonly Comparison[] Comparisons = Enum.GetValues<Comparison>();
    private static readonly Fact[] Facts = { Fact.HasNoTarget, Fact.CarriesCargo, Fact.AtCraft, Fact.CannotFire };

    private static readonly ContentCatalog Fights = SwarmVessel.Builder().Catalog();

    /// <summary>The program of <paramref name="seed"/>, the same each time it is asked.</summary>
    public static FacilityProgram Of(ulong seed) => Of(seed, Miners, Catalog, rules => rules);

    /// <summary>
    /// One for a field with a swarm. The same draw as a miner's, its target lines each turned to an enemy, scrap or a rock by the
    /// line's own place, and some of its returns and questions to a fight's own words, so that the miners' programs and the trips written about
    /// them are as they were.
    /// </summary>
    public static FacilityProgram OfFighter(ulong seed)
    {
        var place = (int)(seed % 3);
        var word = (int)(seed % 5);
        return Of(seed, SwarmVessel.Combat, Fights, rules => rules.Select(r => r with { Body = Turned(r.Body) }).ToList());

        IReadOnlyList<RuleStep> Turned(IReadOnlyList<RuleStep> steps) => steps.Select(Turn).ToList();

        RuleStep Turn(RuleStep step) => step switch
        {
            Branch branch => new Branch(Asked(branch.If), Turned(branch.Then), branch.Else is null ? null : Turned(branch.Else)),
            ReturnToCraft when word++ % 3 == 0 => new DropTarget(),
            SetTarget target => (place++ % 3) switch
            {
                0 => new SetTarget(SwarmVessel.Enemy, target.Stages.Select(Worn).ToList()),
                1 => target with { Kind = SwarmVessel.Scrap },
                _ => target,
            },
            _ => step,
        };

        RuleCondition Asked(RuleCondition condition) => condition is not FactHolds ? condition : (word++ % 5) switch
        {
            0 => new TargetDistanceIs(word % 2 == 0 ? Comparison.LessThan : Comparison.GreaterThan, 30_000L * (1 + word % 4)),
            1 => new AnyMatches(SwarmVessel.Enemy, new TargetStage[]
            {
                new WhereTag(SwarmRules.AimsProperty, word % 2 == 0 ? Comparison.Equal : Comparison.NotEqual, SwarmRules.AimsValues[word % 3]),
                new WhereNumber("distance", Comparison.LessThan, 40_000L * (1 + word % 3)),
            }),
            2 => new AnyMatches(SwarmVessel.Scrap, Array.Empty<TargetStage>()),
            _ => condition,
        };

        // An enemy has a strength where a rock has a load.
        static TargetStage Worn(TargetStage stage) => stage switch
        {
            WhereNumber { Property: "load" } where => new WhereNumber("strength", where.Compare, where.Amount / 1_000),
            SortBy { Property: "load" } sort => sort with { Property = "strength" },
            _ => stage,
        };
    }

    private static FacilityProgram Of(ulong seed, ProgramFor bots, ContentCatalog catalog, Func<IReadOnlyList<ProgramRule>, IReadOnlyList<ProgramRule>> turned)
    {
        for (var attempt = 0; ; attempt++)
        {
            var random = new Random(unchecked((int)(seed * 7919 + (ulong)attempt)));
            var rules = Enumerable.Range(1, random.Next(1, 5))
                .Select(n => new ProgramRule($"Rule {n}", Steps(random, depth: 0)))
                .ToList();
            var drawn = turned(rules);
            if (ProgramCheck.Faults(bots, drawn, catalog.Items, catalog.Schematics.All, catalog.TargetKinds, catalog.Purposes, catalog.Tactics).Count == 0)
            {
                return new FacilityProgram(new ProgramId($"drawn_{seed}"), $"Drawn {seed}", bots, drawn);
            }
        }
    }

    private static IReadOnlyList<RuleStep> Steps(Random random, int depth) =>
        Enumerable.Range(0, random.Next(1, 3)).Select(_ => Step(random, depth)).ToList();

    private static RuleStep Step(Random random, int depth)
    {
        // An exit is drawn seldom: it ends the list it is in, and most draws with one after it are thrown away.
        var roll = random.Next(depth < 2 ? 10 : 6);
        return roll switch
        {
            < 3 => new SetTarget(Rock, Stages(random)),
            < 5 => new ReturnToCraft(),
            5 => new ExitProgram(),
            _ => new Branch(Condition(random), Steps(random, depth + 1), random.Next(3) == 0 ? Steps(random, depth + 1) : null),
        };
    }

    private static RuleCondition Condition(Random random) =>
        random.Next(8) switch
        {
            0 or 1 => new CargoFillIs(Comparisons[random.Next(Comparisons.Length)], random.Next(0, 11) * 10),
            2 => new ArmourIs(Comparisons[random.Next(Comparisons.Length)], random.Next(0, 11) * 10),
            _ => new FactHolds(Facts[random.Next(Facts.Length)]),
        };

    /// <summary>Wheres, then sorts: a where after a sort is a fault, and drawn in any order few targets would be kept.</summary>
    private static IReadOnlyList<TargetStage> Stages(Random random)
    {
        var count = random.Next(0, 7);
        var wheres = random.Next(0, count + 1);
        return Enumerable.Range(0, count).Select(i => i < wheres ? Where(random) : Sort(random)).ToList();
    }

    private static TargetStage Where(Random random) => random.Next(3) switch
    {
        0 => new WhereNumber("distance", Comparisons[random.Next(Comparisons.Length)], random.Next(0, 31) * 10_000L),
        1 => new WhereNumber("locks", Comparisons[random.Next(Comparisons.Length)], random.Next(0, 4)),
        _ => new WhereNumber("load", Comparisons[random.Next(Comparisons.Length)], random.Next(0, 11) * 500_000L),
    };

    private static TargetStage Sort(Random random) =>
        new SortBy(new[] { "distance", "locks", "load" }[random.Next(3)], random.Next(2) == 0 ? SortOrder.Low : SortOrder.High);
}
