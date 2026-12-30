using System.Text.Encodings.Web;
using System.Text.Json;
using Dimenship.Core.Content;
using Dimenship.Core.Content.Json;
using Dimenship.Core.Programs;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.Core.Tests.Content;
using NUnit.Framework;

namespace Dimenship.Core.Tests.Programs;

/// <summary>
/// A bot's program in the facilities' language (mining bot programs spec, Decision 2): target and return lines,
/// the words they take, and the default a miner ships with.
/// </summary>
public sealed class BotProgramTests
{
    private static readonly ItemId Hauler = new("hauler");

    private static readonly TargetKindId Rock = new("rock");

    private static FacilityProgram NearestRock => Shipped.Catalog.Program(new ProgramId("nearest_rock"))!;

    private static SetTarget Nearest => new(Rock, new TargetStage[] { new SortBy("distance", SortOrder.Low) });

    private static IReadOnlyList<ProgramFault> Faults(ProgramFor type, IReadOnlyList<ProgramRule> rules) =>
        ProgramCheck.Faults(type, rules, Shipped.Catalog.Items, Shipped.Catalog.Schematics.All, Shipped.Catalog.TargetKinds, Shipped.Catalog.Purposes, Shipped.Catalog.Tactics);

    [Test]
    public void NearestRock_Ships_ForTheExtractionBot_AndPrintsAsTheSpecShowsIt()
    {
        Assert.That(NearestRock.For, Is.EqualTo(ProgramFor.OfPurpose(new PurposeId("mining"))));
        Assert.That(RuleText.Lines(NearestRock, Shipped.Catalog).Select(l => l.Text), Is.EqualTo(new[]
        {
            "GO HOME",
            "if this carries cargo",
            "  return to craft",
            "  exit",
            "FIND",
            "if this has no target",
            "  target = rock",
            "    sort by distance low first",
        }));
    }

    [Test]
    public void ATargetsStages_RoundTripThroughJson()
    {
        var rules = new[]
        {
            new ProgramRule("Find", new RuleStep[]
            {
                new Branch(new FactHolds(Fact.HasNoTarget),
                    new RuleStep[]
                    {
                        new SetTarget(Rock, new TargetStage[] { new WhereNumber("locks", Comparison.LessThan, 1), new SortBy("distance", SortOrder.Low) }),
                    }, null),
            }),
        };

        var read = ProgramJson.Read(ProgramJson.Write(rules), (path, message) => Assert.Fail($"{path}: {message}"))!;

        Assert.That(read[0].Body[0], Is.EqualTo(rules[0].Body[0]).Using<RuleStep>(SameStep));
        var program = new FacilityProgram(new ProgramId("user:1"), "Spread Out", ProgramFor.OfPurpose(new PurposeId("mining")), read);
        Assert.That(RuleText.Lines(program, Shipped.Catalog).Skip(2).Select(l => l.Text), Is.EqualTo(new[]
        {
            "  target = rock",
            "    where locks < 1",
            "    sort by distance low first",
        }));
    }

    [Test]
    public void ATargetStep_IsRefused_InAFactoryProgram()
    {
        var rules = new[] { new ProgramRule("Choose a job", new RuleStep[] { Nearest }) };

        Assert.That(Faults(FacilityType.Factory, rules), Is.Not.Empty);
    }

    [Test]
    public void ANeedCondition_IsRefused_InABotProgram()
    {
        var rules = new[]
        {
            new ProgramRule("Find", new RuleStep[]
            {
                new Branch(new NeedIs(DefaultVessel.BasicMetals, Comparison.GreaterThan, 0),
                    new RuleStep[] { Nearest }, null),
            }),
        };

        var faults = Faults(ProgramFor.OfPurpose(new PurposeId("mining")), rules);

        Assert.That(faults.Select(f => f.Path), Does.Contain("rules[0].body[0].if"));
    }

    /// <summary>
    /// The condition a program needs to fill a bot before it goes home (seeded rock field spec, Decision 7): the same
    /// words in the file, in the tree and on the screen. What it reads at 1,599 kg and at 800 kg is
    /// <c>FieldRunTests.ABotIsFull_AtItsCapacityAndNotAKilogramUnder</c>.
    /// </summary>
    [Test]
    public void TheWordsOfAFullBot()
    {
        const string written = """[{"name":"Go home","body":[{"if":"cargo_fill","compare":">=","percent":100,"then":[{"return":"craft"},{"exit":"here"}]}]}]""";
        var full = new CargoFillIs(Comparison.GreaterOrEqual, 100);
        var options = new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        };

        var read = ProgramJson.Read(
            JsonSerializer.Deserialize<IReadOnlyList<RuleDto>>(written, options), (path, message) => Assert.Fail($"{path}: {message}"))!;

        Assert.Multiple(() =>
        {
            Assert.That(((Branch)read[0].Body[0]).If, Is.EqualTo(full));
            Assert.That(JsonSerializer.Serialize(ProgramJson.Write(read), options), Is.EqualTo(written));
            Assert.That(
                RuleText.Lines(new FacilityProgram(new ProgramId("user:1"), "Fill", ProgramFor.OfPurpose(new PurposeId("mining")), read), Shipped.Catalog).Select(l => l.Text),
                Is.EqualTo(new[] { "GO HOME", "if cargo is >= 100 % full", "  return to craft", "  exit" }));
            Assert.That(Faults(ProgramFor.OfPurpose(new PurposeId("mining")), read), Is.Empty);
        });
    }

    /// <summary>What a fight adds to a bot's words (drone swarm spec, Decision 13), in the file and back.</summary>
    [Test]
    public void TheWordsOfAFighter()
    {
        const string written = """[{"name":"Go home","body":[{"if":"armour","compare":"<","percent":30,"then":[{"return":"craft"}]},{"if":"cannot_fire","then":[{"return":"craft"}]}]}]""";
        var options = new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        };

        var read = ProgramJson.Read(
            JsonSerializer.Deserialize<IReadOnlyList<RuleDto>>(written, options), (path, message) => Assert.Fail($"{path}: {message}"))!;

        Assert.That(((Branch)read[0].Body[0]).If, Is.EqualTo(new ArmourIs(Comparison.LessThan, 30)));
        Assert.That(((Branch)read[0].Body[1]).If, Is.EqualTo(new FactHolds(Fact.CannotFire)));
        Assert.That(JsonSerializer.Serialize(ProgramJson.Write(read), options), Is.EqualTo(written));
        Assert.That(Faults(ProgramFor.OfPurpose(new PurposeId("mining")), read), Is.Empty);
        foreach (var type in new[] { FacilityType.Factory, FacilityType.MatterReactor, FacilityType.MissionDock })
        {
            Assert.That(Faults(type, read).Select(f => f.Path), Is.SupersetOf(new[] { "rules[0].body[0].if", "rules[0].body[1].if" }), type.ToString());
        }
    }

    [TestCase(-1)]
    [TestCase(101)]
    public void AnArmourCondition_IsRefused_PastItsPercents(int percent)
    {
        var rules = new[] { new ProgramRule("Ask", new RuleStep[] { new Branch(new ArmourIs(Comparison.LessThan, percent), new RuleStep[] { new ExitProgram() }, null) }) };
        Assert.That(Faults(ProgramFor.OfPurpose(new PurposeId("mining")), rules).Select(f => f.Path), Is.EqualTo(new[] { "rules[0].body[0].percent" }));
    }

    [Test]
    public void AFillCondition_IsRefused_PastItsPercents_AndInTheWrongKindOfProgram()
    {
        var bot = ProgramFor.OfPurpose(new PurposeId("mining"));

        Assert.Multiple(() =>
        {
            Assert.That(Asking(bot, new CargoFillIs(Comparison.GreaterOrEqual, 0)), Is.Empty);
            Assert.That(Asking(bot, new CargoFillIs(Comparison.GreaterOrEqual, -1)), Is.EqualTo(new[] { "rules[0].body[0].percent" }));
            Assert.That(Asking(bot, new CargoFillIs(Comparison.GreaterOrEqual, 101)), Is.EqualTo(new[] { "rules[0].body[0].percent" }));
            Assert.That(Asking(bot, new StorageFillIs(Comparison.LessThan, 80)), Is.EqualTo(new[] { "rules[0].body[0].if" }));
            Assert.That(Asking(FacilityType.MissionDock, new CargoFillIs(Comparison.LessThan, 80)), Is.EqualTo(new[] { "rules[0].body[0].if" }));
            Assert.That(Asking(FacilityType.Factory, new CargoFillIs(Comparison.LessThan, 80)), Is.EqualTo(new[] { "rules[0].body[0].if" }));
        });

        static IEnumerable<string> Asking(ProgramFor type, RuleCondition condition) =>
            Faults(type, new[] { new ProgramRule("Ask", new RuleStep[] { new Branch(condition, new RuleStep[] { new ExitProgram() }, null) }) }).Select(f => f.Path);
    }

    [Test]
    public void ALocksCount_PastEight_IsRefused()
    {
        var rules = new[]
        {
            new ProgramRule("Find", new RuleStep[]
            {
                new SetTarget(Rock, new TargetStage[] { new WhereNumber("locks", Comparison.LessThan, 9) }),
            }),
        };

        Assert.That(Faults(ProgramFor.OfPurpose(new PurposeId("mining")), rules).Select(f => f.Path), Is.EqualTo(new[] { "rules[0].body[0].stages[0].amount" }));
    }

    [Test]
    public void TheRunner_ReturnsAndExits_WhenCarrying_AndOtherwisePicks()
    {
        var carrying = new Facts(Fact.CarriesCargo);
        Assert.That(RuleRunner.Run(NearestRock, carrying).Exited, Is.True);
        Assert.That(carrying.Done, Is.EqualTo(new RuleStep[] { new ReturnToCraft() }));

        var held = new Facts();
        Assert.That(RuleRunner.Run(NearestRock, held).Exited, Is.False);
        Assert.That(held.Done, Is.Empty);

        var free = new Facts(Fact.HasNoTarget);
        RuleRunner.Run(NearestRock, free);
        Assert.That(free.Done, Is.EqualTo(new RuleStep[] { Nearest }));
    }

    private static bool SameStep(RuleStep a, RuleStep b) =>
        a is Branch x && b is Branch y
            ? x.If == y.If && x.Then.Count == y.Then.Count && x.Then.Zip(y.Then).All(p => SameStep(p.First, p.Second))
            : a == b;

    private sealed class Facts(params Fact[] holding) : IProgramCycle
    {
        public List<RuleStep> Done { get; } = new();

        public void Do(RuleStep action) => Done.Add(action);

        public bool Holds(Fact fact) => holding.Contains(fact);

        public long Need(ItemId item) => 0;

        public long Stock(ItemId item) => 0;

        public int StoragePercentFull => 0;

        public int CargoPercentFull => 0;

        public int ArmourPercent => 0;

        public long? TargetDistance => null;

        public bool Any(TargetKindId kind, IReadOnlyList<TargetStage> where) => false;

        public bool? StockCovers(ItemId item, int runs) => false;
    }
}
