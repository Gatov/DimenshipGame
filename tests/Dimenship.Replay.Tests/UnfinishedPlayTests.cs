using Dimenship.Core.Content;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using NUnit.Framework;

namespace Dimenship.Replay.Tests;

/// <summary>
/// The unfinished vessel played through by the harness by orders
/// (<c>docs/superpowers/specs/2026-12-15-unfinished-vessel-design.md</c> and
/// <c>2026-12-16-room-programs-design.md</c>, "How we know it works"): one script per first choice,
/// under the two fixed ways of playing at two batch sizes, and the build order a script names linked
/// like every other id it names.
/// </summary>
public class UnfinishedPlayTests
{
    private static readonly ContentLoadResult Content =
        new JsonContentSource(new DirectoryContentFileSystem(Path.Combine(AppContext.BaseDirectory, "content")))
            .Load();

    private static readonly string[] Scripts =
    {
        "first-reactor_b.json", "first-factory_b.json", "first-factory_c.json", "first-dock_b.json",
    };

    private static ContentCatalog Catalog =>
        Content.Catalog
        ?? throw new InvalidOperationException(
            "the shipped content does not load:\n" + string.Join("\n", Content.Errors));

    private static ScriptLoadResult Parse(string json) => ReplayScript.Parse(json, Catalog, Content.Scenarios);

    private static ReplayScript Unfinished(string file)
    {
        var result = Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "scripts", "unfinished", file)));
        Assert.That(result.Errors, Is.Empty, "the shipped script does not parse");
        return result.Script!;
    }

    private static ReplayResult Run(ReplayScript script, string policy) =>
        Replay.Run(
            Catalog, Content.Scenarios.Single(s => s.Id == script.Scenario), script, Policies.Create(policy));

    /// <summary>
    /// The four first choices under both ways of playing, at batch 1 (every room's own) and at batch
    /// 5: sixteen runs, none ignored (room programs spec, "How we know it works", item 4).
    /// </summary>
    private static IEnumerable<TestCaseData> EveryFirstChoice()
    {
        foreach (var file in Scripts)
        {
            foreach (var policy in new[] { "attentive", "relaxed" })
            {
                foreach (var batch in new[] { 1, 5 })
                {
                    yield return new TestCaseData(file, policy, batch);
                }
            }
        }
    }

    /// <summary>
    /// How much further a run that is still building goes, each time it is found unfinished at its end.
    /// </summary>
    private const long Further = 100_000;

    /// <summary>
    /// A run that has built nothing for this long is stalled, and fails (room programs plan, Task 9). In
    /// the sixteen runs measured the longest wait between two builds was 13,434 ticks (Launch Pad 2
    /// first, relaxed: Factory Gamma at 36,838 after Factory Beta at 23,404), so the bar sits
    /// 6,566 ticks, under half as much again, above the slowest real wait.
    /// </summary>
    private const long Stalled = 20_000;

    /// <summary>
    /// Every slot can be first and all four are finished, with no limit on when (the owner, 2026-12-16:
    /// "There should be no hard requirement when the player will finish first slot"). No finishing tick
    /// is asserted. A run not finished by its script's <c>endTick</c> fails only if nothing was built in
    /// its last <see cref="Stalled"/> ticks; otherwise it is run again, further. The times are in
    /// <c>docs/reviews/2026-12-16-room-programs-first-measurements.md</c>.
    /// </summary>
    [TestCaseSource(nameof(EveryFirstChoice))]
    [Category("Slow")]
    public void EverySlot_CanBeFirst_AndAllFourAreFinished(string file, string policy, int batch)
    {
        var script = Unfinished(file) with { Batch = batch };

        var result = Run(script, policy);
        while (result.Built.Any(b => b.Tick is null)
               && result.Built.Max(b => b.Tick ?? 0) > result.EndTick - Stalled)
        {
            result = Run(script with { EndTick = result.EndTick + Further }, policy);
        }

        Assert.That(result.Built.Select(b => b.Facility), Is.EqualTo(script.BuildOrder));
        Assert.That(result.Built.Select(b => b.Tick), Has.All.Not.Null, ReplayReport.Format(result));
        var first = result.Built[0].Tick!.Value;
        Assert.That(result.Built.Skip(1).Select(b => b.Tick!.Value), Has.All.GreaterThan(first),
            "the first choice should be the first finished");
        var last = result.Built.Max(b => b.Tick!.Value);
        var ejects = result.Ejected.Where(f => f.Tick <= last).ToList();
        TestContext.Out.WriteLine(
            $"{file} {policy} batch {batch}: " + string.Join(", ", result.Built.Select(b => $"{b.Facility} {b.Tick}"))
            + $"; up to {last}: {ejects.Count} ejects, {ejects.Sum(f => f.Quantity) / Units.MilliPerUnit} kg ejected, "
            + $"{result.Mined.Where(f => f.Tick <= last).Sum(f => f.Quantity) / Units.MilliPerUnit} kg mined");
    }

    /// <summary>
    /// Watches a policy play without changing it: the tick Pad 1 first reads built, and each trip's
    /// launch and landing as the pad's mission ledger shows them.
    /// </summary>
    private sealed class Watch(IController inner) : IController
    {
        public string Name => inner.Name;

        public long? PadBuiltAt { get; private set; }

        /// <summary>The first tick reactor_b's space reads Preparing, which is when the policy started it.</summary>
        public long? PreparingAt { get; private set; }

        public List<(long Departed, MissionPhase Phase)> Trips { get; } = new();

        public void Decide(ControllerContext context)
        {
            inner.Decide(context);
            if (PadBuiltAt is null && context.Snapshot.Executors.Single(e => e.Id == new ExecutorId("dock_a")).Built)
            {
                PadBuiltAt = context.Now;
            }

            if (PreparingAt is null
                && context.Snapshot.Executors.Single(e => e.Id == new ExecutorId("reactor_b")).Space.State
                    != SpaceState.Bare)
            {
                PreparingAt = context.Now;
            }

            Trips.Clear();
            Trips.AddRange(context.Snapshot.Missions.Select(m => (m.DepartedAtTick, m.Phase)));
        }
    }

    [TestCase("attentive", 1)]
    [TestCase("attentive", 5)]
    [TestCase("relaxed", 1)]
    [TestCase("relaxed", 5)]
    public void Pad1IsBuilt_AndTheFirstMinerFlies_WithinThe600Ticks(string policy, int batch)
    {
        // Room programs spec, "How we know it works", item 4: the opening is Pad 1's unit and the first
        // miner, both ordered at tick 0 from the opening hold, which pays for both exactly. At both batch
        // sizes the sixteen runs are measured at, since the measurements review claims both.
        var script = Unfinished("first-reactor_b.json") with { EndTick = 600, Batch = batch };
        var watch = new Watch(Policies.Create(policy)!);

        var result = Replay.Run(
            Catalog, Content.Scenarios.Single(s => s.Id == script.Scenario), script, watch);

        Assert.That(
            result.ControllerOrders.Take(2).Select(o => (o.Demand.Goal.Item.Value, o.PlacedAtTick)),
            Is.EqualTo(new[] { ("mission_dock_construction_unit", (long?)0), ("extraction_bot", (long?)0) }),
            "Pad 1 and the first miner are ordered at once from the opening hold");
        Assert.That(watch.PadBuiltAt, Is.Not.Null.And.LessThanOrEqualTo(600), "Pad 1 is built within 600 ticks");
        Assert.That(watch.Trips, Is.Not.Empty, "the first miner has flown within 600 ticks");
        Assert.That(watch.Trips[0].Departed, Is.LessThanOrEqualTo(600));
        TestContext.Out.WriteLine($"{policy} batch {batch}: Pad 1 built at {watch.PadBuiltAt}, first miner flies at {watch.Trips[0].Departed}");
    }

    [Test]
    public void TheOpening_BuildsPad1_MakesAMiner_FliesIt_AndUnloadsWhatItBrings()
    {
        // This pins the opening alone: Pad 1, the first miner, two trips, and the tick the first space
        // starts, which is after Pad 1 is built (the spec's players start the next space when the last
        // facility is built, and preparing first spent the opening metals' factory time). Run only far
        // enough for the first trip home and the second away. Pad 1's unit lands at 146 and the miner
        // reaches the hangar at 222 and flies that tick; the trip lands at 489, UNLOAD empties the pad's
        // hold by 505, and an attentive player relaunches the tick it is empty.
        var script = Unfinished("first-reactor_b.json") with { EndTick = 507 };
        var watch = new Watch(Policies.Create("attentive")!);

        var result = Replay.Run(
            Catalog, Content.Scenarios.Single(s => s.Id == script.Scenario), script, watch);

        Assert.That(
            result.ControllerOrders.Take(2).Select(o => (o.Demand.Goal.Item.Value, o.PlacedAtTick, o.ReadyAtTick)),
            Is.EqualTo(new[]
            {
                ("mission_dock_construction_unit", (long?)0, (long?)146),
                ("extraction_bot", 0, 222),
            }),
            "Pad 1 and the first miner are ordered at once from the opening hold");
        Assert.That(watch.PadBuiltAt, Is.EqualTo(146), "Pad 1 is built the tick its unit lands");
        Assert.That(watch.Trips, Is.EqualTo(new[] { (222L, MissionPhase.Delivered), (505L, MissionPhase.Preparing) }),
            "one trip home, and the next leaving as soon as the hold is unloaded");
        Assert.That(result.Mined.Select(f => (f.Tick, f.Item.Value)), Is.EqualTo(new[] { (489L, "matter_mix") }),
            "the first trip's yield, counted as it lands");
        Assert.That(result.Ejected, Is.Empty, "nothing is full yet");
        Assert.That(watch.PreparingAt, Is.Not.Null.And.GreaterThanOrEqualTo(watch.PadBuiltAt!.Value),
            "the first space is prepared only once Pad 1 is built");
        Assert.That(
            result.ControllerCommands.Select(c => (c.Kind, c.Accepted, c.Refused)),
            Is.EqualTo(new[] { ("PrepareSpace", 1, 0), ("LaunchExpedition", 2, 0), ("UnloadPad", 1, 0) }),
            "the first slot is prepared, two trips launched, and the first trip's cargo unloaded");
    }

    /// <summary>
    /// The policy names who flies (bots are individuals spec, Decision 4): the first free miners in roster order, as many as
    /// the site takes, so a run says which bots flew and two runs of one script say the same.
    /// </summary>
    [Test]
    public void TheUnfinishedVessel_LaunchesTheFirstFreeBots_InRosterOrder()
    {
        var script = Unfinished("first-reactor_b.json") with { EndTick = 4_000 };
        var watch = new Launches(Policies.Create("attentive")!);

        Replay.Run(Catalog, Content.Scenarios.Single(s => s.Id == script.Scenario), script, watch);

        Assert.That(watch.Seen.Select(l => l.Flew), Is.EqualTo(watch.Seen.Select(l => l.Free.Take(2).ToList())));
        Assert.That(watch.Seen.Select(l => l.Flew.Count).Distinct(), Is.EquivalentTo(new[] { 1, 2 }), "one miner at first, and then both");
    }

    /// <summary>Who was free before each launch of the policy's, in roster order, and who flew.</summary>
    private sealed class Launches(IController inner) : IController
    {
        public string Name => inner.Name;

        public List<(IReadOnlyList<BotId> Free, IReadOnlyList<BotId> Flew)> Seen { get; } = new();

        public void Decide(ControllerContext context)
        {
            var free = context.Snapshot.Bots.Where(b => b.Hangar is not null && b.Kind.Value == "extraction_bot").Select(b => b.Id).ToList();
            var before = context.Snapshot.Missions.Count;
            inner.Decide(context);
            Seen.AddRange(context.Snapshot.Missions.Skip(before).Select(m => ((IReadOnlyList<BotId>)free, m.Bots)));
        }
    }

    /// <summary>What the policy ordered, Pad 1's unit and the miners aside.</summary>
    private static IReadOnlyList<ItemAmount> ForItsSpaces(ReplayResult result) => result.ControllerOrders
        .Select(o => o.Demand.Goal).Where(g => g.Item.Value is not ("mission_dock_construction_unit" or "extraction_bot")).ToList();

    /// <summary>
    /// The way out of the stop, taken before it is met (tasks book their material spec, Decision 4): each ORDER BULKHEADS
    /// follows an order for the Components those Bulkheads take, in whole runs, which so ranks above it. Factory Alpha
    /// is on Basic and makes no part by itself.
    /// </summary>
    [TestCase("attentive")]
    [TestCase("relaxed")]
    public void TheBulkheads_AreOrderedAfterTheComponentsTheyTake_InWholeRuns(string policy)
    {
        var script = Unfinished("first-reactor_b.json") with { EndTick = 600 };

        var result = Run(script, policy);

        var orders = ForItsSpaces(result);
        Assert.That(orders.Select(o => o.Item.Value), Is.EqualTo(new[] { "component", "bulkhead" }));
        var taken = orders[1].Quantity * 4;
        Assert.That(orders[0].Quantity, Is.EqualTo((taken + 15_999) / 16_000 * 16_000), "sixteen Components a run");
        Assert.That(result.ControllerCommands.Select(c => c.Kind), Does.Not.Contain("CancelOrder"));
    }

    /// <summary>Cancels every order for Components the moment it is placed, once, as a player who thinks they are not needed might.</summary>
    private sealed class DropsTheParts(IController inner) : IController
    {
        private bool _dropped;

        public string Name => inner.Name;

        public void Decide(ControllerContext context)
        {
            inner.Decide(context);
            if (!_dropped && context.Orders.FirstOrDefault(o => o.Goal.Item == new ItemId("component")) is { } parts)
            {
                _dropped = true;
                Assert.That(context.Execute(new CancelOrder(parts.Order)), Is.TypeOf<CommandAccepted>(), "fixture");
            }
        }
    }

    /// <summary>
    /// And when a room still says for a minute that nobody is making a part, the policy queues it above the order that
    /// waits, as the screen tells a player to, and cancels nothing: a cancel gives up the order's place and its space's
    /// Bulkheads would lack the same Components again.
    /// </summary>
    [Test]
    public void ARoomToldNobodyMakesItsParts_HasThemQueuedAboveIt_AfterAMinute()
    {
        var script = Unfinished("first-reactor_b.json") with { EndTick = 2_000 };

        var result = Replay.Run(Catalog, Content.Scenarios.Single(s => s.Id == script.Scenario), script,
            new DropsTheParts(Policies.Create("attentive")!));

        Assert.That(ForItsSpaces(result).Take(4).Select(g => g.Item.Value),
            Is.EqualTo(new[] { "component", "bulkhead", "component", "matter_reactor_construction_unit" }),
            "once, for all the Bulkheads take, and the space is then ready to build in");
        Assert.That(result.ControllerCommands.Single(c => c.Kind == "RankOrder"), Is.EqualTo(new ControllerCommands("RankOrder", 1, 0)));
        Assert.That(result.ControllerCommands.Single(c => c.Kind == "CancelOrder").Accepted, Is.EqualTo(1), "the fixture's own");
    }

    /// <summary>
    /// Spends every opening metal on components before the policy's first move, which is the
    /// misspend the reactor's EMERGENCY SYNTHESIS once existed for, and then lets the policy play.
    /// 1,312 Components are 82 pressings of 80 kg, 6,560 kg against the opening's 6,200 and the 300 its
    /// Matter Mix refines to, so not a kilogram of either is left for Pad 1.
    /// </summary>
    private sealed class Misspend(IController inner) : IController
    {
        private bool _spent;

        public string Name => inner.Name;

        public void Decide(ControllerContext context)
        {
            if (!_spent)
            {
                _spent = true;
                context.Order(new ItemAmount(new ItemId("component"), 1_312_000));
            }

            inner.Decide(context);
        }
    }

    /// <summary>Twenty-seven operational hours of play, so it is kept out of the quick suite (issue #101).</summary>
    [Test]
    [Category("Medium")]
    public void AVesselThatMisspentItsMetals_StillGetsAMiner()
    {
        // docs/superpowers/specs/2026-12-18-reactor-program-design.md, Decisions 2 and 3: with no metal and
        // no Matter Mix, the reactor makes what Pad 1 and the miner need from void dust by itself. Nobody
        // orders metal, and nobody cancels an order that waits for it.
        var script = Unfinished("first-reactor_b.json") with { EndTick = 27 * Units.TicksPerHour };
        var watch = new Watch(new Misspend(Policies.Create("attentive")!));

        var result = Replay.Run(
            Catalog, Content.Scenarios.Single(s => s.Id == script.Scenario), script, watch);

        Assert.That(result.ControllerOrders[0].Demand.Goal.Item.Value, Is.EqualTo("component"));
        var miner = result.ControllerOrders.FirstOrDefault(o => o.Demand.Goal.Item.Value == "extraction_bot" && o.ReadyAtTick is not null);
        Assert.That(miner, Is.Not.Null, ReplayReport.Format(result));
        Assert.That(
            result.ControllerOrders.Select(o => o.Demand.Goal.Item.Value), Does.Not.Contain("basic_metals"),
            "the reactor makes the metal unasked");
        Assert.That(
            result.ControllerCommands.Where(c => c.Kind == "CancelOrder"), Is.Empty,
            "a wait for metal the reactor will get to is not a reason to cancel");
        Assert.That(watch.PadBuiltAt, Is.Not.Null, "Pad 1 is built from void dust too");
        Assert.That(watch.Trips, Is.Not.Empty, "and the miner flies");
        TestContext.Out.WriteLine($"miner ready at {miner!.ReadyAtTick}, Pad 1 built at {watch.PadBuiltAt}, first trip {watch.Trips[0].Departed}");
    }

    /// <summary>
    /// Two whole plays of the unfinished vessel, which were two thirds of this suite's time (issue #101),
    /// so it is kept out of the quick suite. The two run side by side: they share the catalog, which is
    /// immutable, and nothing else, and a report that depended on what ran beside it would fail here.
    /// </summary>
    [Test]
    [Category("Medium")]
    public void OneBuildOrder_RunTwice_GivesByteIdenticalReports()
    {
        var script = Unfinished("first-reactor_b.json");

        var reports = new string[2];
        Parallel.For(0, reports.Length, i => reports[i] = ReplayReport.Format(Run(script, "attentive")));
        var (first, second) = (reports[0], reports[1]);

        Assert.That(second, Is.EqualTo(first));
        Assert.That(first, Does.Contain("## Facilities finished"));
    }

    [TestCase("\"nowhere\"", "no facility 'nowhere'")]
    [TestCase("\"dock_a\"", "'dock_a' is not a bare slot")]
    [TestCase("\"reactor_b\", \"reactor_b\"", "'reactor_b' is named twice")]
    public void ABuildOrder_NamingSomethingElse_IsAParseError(string entries, string error)
    {
        var result = Parse($$"""
            {
              "scenario": "default_vessel",
              "endTick": 100,
              "buildOrder": [ {{entries}} ],
              "demands": []
            }
            """);

        Assert.That(result.Succeeded, Is.False);
        Assert.That(result.Errors, Has.Some.StartsWith("buildOrder").And.Contains(error));
    }

    [Test]
    public void AScriptOnAReadyHull_HasNoBareSlotToBuildInOrder()
    {
        var result = Parse("""
            {
              "scenario": "default_vessel",
              "readyHull": true,
              "endTick": 100,
              "buildOrder": [ "reactor_b" ],
              "demands": []
            }
            """);

        Assert.That(result.Errors, Has.Some.StartsWith("buildOrder").And.Contains("'reactor_b' is not a bare slot"));
    }

    [Test]
    public void AScriptWithNoBuildOrder_ReportsNoFacilitiesSection()
    {
        var script = Parse("""
            {
              "scenario": "default_vessel",
              "endTick": 100,
              "demands": []
            }
            """).Script!;

        var result = Run(script, "attentive");

        Assert.That(script.BuildOrder, Is.Empty);
        Assert.That(result.Built, Is.Empty);
        Assert.That(result.Interventions, Is.EqualTo(0), "with no build order the policy decides nothing");
        Assert.That(ReplayReport.Format(result), Does.Not.Contain("Facilities finished"));
    }
}
