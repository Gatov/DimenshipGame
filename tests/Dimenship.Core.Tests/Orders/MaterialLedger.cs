using Dimenship.Core.Content;
using Dimenship.Core.Production;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using NUnit.Framework;

namespace Dimenship.Core.Tests.Orders;

/// <summary>
/// Where the vessel's material is, per item, and the check that none of it appears or vanishes while
/// time passes (room programs spec, "How we know it works", item 1). Test support, the backbone of the
/// random play that follows: it is written apart from the kernel, so a place the kernel forgets to put
/// material is found here and not agreed with. What a new bot and a refit take, and the Scrap a refit leaves, are added up
/// here from the content too (<see cref="Recipe"/>, <see cref="ScrapOf"/>): asked of the kernel, a fitting it left out of a
/// job's cost would be missing from both sides of the sum.
/// <para>
/// <b>Every place material can be</b> is counted by <see cref="Weigh"/>: each storage's stock (the
/// rooms' own included), each belt slot, each run in progress (its inputs left the room when it started
/// and its output is not down yet, so it is counted as the inputs until it is, a refit's bot with them), the Scrap a cancel
/// or a refit left waiting in a room, and the bots aboard a craft that is away. A tick then changes the tally only by
/// what the runs that finished in it made (their output in, their inputs out, and the Scrap of what a refit took out), by what a trip
/// landed or, by its shots, lost (<see cref="FightSums"/>), by the construction unit a slot commissioned from (one whole unit out), and by the
/// preparation material a space fitted (out, as much as it fitted); <see cref="Advance"/> asserts
/// exactly that, every tick. A command's change (an eject, a cancel's scrap) is the test's to check,
/// after which it calls <see cref="Rebase"/>.
/// </para>
/// <para>
/// <b>A run in hand is asked about too</b> (batch size spec, Decisions 3 and 6): it makes no more than the machine's energy
/// allows, and one that makes less is the last of its load. A run cut short in the middle of a load would lose no material, so the
/// tally alone would pass it.
/// </para>
/// </summary>
internal sealed class MaterialLedger
{
    private readonly SimulationEngine _engine;
    private Dictionary<ItemId, long> _weighed = new();
    private Dictionary<TaskId, (TaskAction Job, int? Lots, int Made)> _runs = new();
    private HashSet<TaskId> _closed = new();
    private HashSet<MissionId> _away = new();
    private HashSet<ExecutorId> _built = new();
    private Dictionary<ExecutorId, long> _fitted = new();

    public MaterialLedger(SimulationEngine engine)
    {
        _engine = engine;
        Rebase();
    }

    /// <summary>The tally as it stood at the last check.</summary>
    public IReadOnlyDictionary<ItemId, long> Last => _weighed;

    /// <summary>
    /// The vessel's material per item, in milli-units: storages, belts, runs in progress as their
    /// inputs, Scrap waiting to be put down, and bots on a trip. An item of none is left out.
    /// </summary>
    public static Dictionary<ItemId, long> Weigh(SimulationEngine engine)
    {
        var state = engine.State;
        var catalog = engine.Catalog;
        var tally = new Dictionary<ItemId, long>();

        void Add(ItemId item, long quantity)
        {
            var sum = tally.GetValueOrDefault(item) + quantity;
            if (sum == 0)
            {
                tally.Remove(item);
            }
            else
            {
                tally[item] = sum;
            }
        }

        foreach (var storage in state.Vessel.Storages)
        {
            foreach (var stored in storage.Stock)
            {
                Add(stored.Item, stored.Amount);
            }
        }

        foreach (var line in state.Vessel.Transports)
        {
            foreach (var slot in line.Belt)
            {
                if (slot is not null)
                {
                    Add(slot.Item, slot.Quantity);
                }
            }
        }

        foreach (var task in state.Tasks.All)
        {
            if (task.IsJob && (task.RunActive || task.RunAwaitingDeposit))
            {
                foreach (var input in Recipe(catalog, task.Job).Inputs)
                {
                    Add(input.Item, task.RunLots * input.Quantity);
                }

                if (task.Job is Refit refit)
                {
                    Add(refit.To.Frame, 1_000);
                }
            }
        }

        foreach (var facility in state.Vessel.Facilities)
        {
            if (facility.PendingScrap != 0)
            {
                Add(catalog.Scrap ?? throw new AssertionException("scrap is waiting in a catalog with no Scrap"), facility.PendingScrap);
            }
        }

        foreach (var mission in state.Missions.Missions)
        {
            if (mission.IsUnderWay)
            {
                foreach (var amount in mission.Manifest)
                {
                    Add(amount.Item, amount.Quantity);
                }
            }
        }

        return tally;
    }

    /// <summary>
    /// What a job takes, makes and costs: the catalog's recipe, or, for a bot, one unit of its frame for what the frame and
    /// every fitting put in it cost. A refit's bot is not among the inputs, since no recipe is given one.
    /// </summary>
    public static SchematicDefinition Recipe(ContentCatalog catalog, TaskAction job)
    {
        if (job is Produce produce)
        {
            return catalog.Schematics.Get(produce.Schematic);
        }

        var (frame, parts, whole) = job switch
        {
            Assemble { Design.Build: var build } => (build.Frame, build.Sockets.Select(s => s.Fitting).OfType<FittingId>().ToList(), true),
            Refit refit => (refit.To.Frame, Changed(refit.To, refit.From), false),
            _ => throw new ArgumentException($"{job} makes nothing.", nameof(job)),
        };
        var built = whole ? catalog.Item(frame)!.Frame! : null;
        var fittings = parts.Select(id => catalog.Fittings.Single(f => f.Id == id)).ToList();
        var takes = new Dictionary<ItemId, long>();
        foreach (var cost in (built?.Cost ?? Array.Empty<ItemAmount>()).Concat(fittings.SelectMany(f => f.Cost)))
        {
            takes[cost.Item] = takes.GetValueOrDefault(cost.Item) + cost.Quantity;
        }

        return new SchematicDefinition
        {
            Id = new SchematicId($"frame:{frame}"),
            Inputs = takes.Select(t => new ItemAmount(t.Key, t.Value)).ToList(),
            Output = new ItemAmount(frame, 1_000),
            Energy = new EnergyAmount((built?.Energy.Value ?? 0) + fittings.Sum(f => f.Energy.Value)),
            RequiredFacilityType = FacilityType.Factory,
        };
    }

    /// <summary>The Scrap a refit leaves: what the material of each fitting taken out weighs, a piece by its piece weight.</summary>
    public static long ScrapOf(ContentCatalog catalog, Refit refit)
    {
        var scrap = 0L;
        foreach (var cost in Changed(refit.From, refit.To).SelectMany(id => catalog.Fittings.Single(f => f.Id == id).Cost))
        {
            var item = catalog.Items.Single(i => i.Id == cost.Item);
            scrap += item.Unit == ItemUnit.Kilogram ? cost.Quantity : cost.Quantity * item.PieceWeight!.Value / 1_000;
        }

        return scrap;
    }

    /// <summary>
    /// The fittings <paramref name="build"/> has in a socket where <paramref name="other"/> has something else, or the same one and only
    /// one of them broken: a whole part in a broken one's place is another part.
    /// </summary>
    private static List<FittingId> Changed(BotBuild build, BotBuild other) => build.Sockets
        .Where(s => s.Fitting is not null && other.Sockets.Single(o => o.Socket == s.Socket) is var there
            && (there.Fitting != s.Fitting || there.Broken != s.Broken))
        .Select(s => s.Fitting!.Value)
        .ToList();

    /// <summary>What changed between two tallies, per item, leaving out every item that did not.</summary>
    public static Dictionary<ItemId, long> Change(IReadOnlyDictionary<ItemId, long> before, IReadOnlyDictionary<ItemId, long> after)
    {
        var change = new Dictionary<ItemId, long>();
        foreach (var item in before.Keys.Union(after.Keys))
        {
            var delta = after.GetValueOrDefault(item) - before.GetValueOrDefault(item);
            if (delta != 0)
            {
                change[item] = delta;
            }
        }

        return change;
    }

    /// <summary>A change as a fault prints it.</summary>
    public static string Show(IReadOnlyDictionary<ItemId, long> change) => string.Join(", ", change.Select(c => $"{c.Key} {c.Value:+#;-#}"));

    /// <summary>The most lots a machine has the energy for in one run of a recipe, and one of a recipe that takes more than it has.</summary>
    public static long FullRun(SimulationEngine engine, FacilityInstance room, SchematicDefinition recipe) =>
        Math.Max(1, engine.Catalog.Facility(room.Archetype)!.Run!.Value.Energy / Math.Max(1, recipe.Energy.Value));

    /// <summary>Takes the world as it stands as the new starting point, after a command the test checked itself.</summary>
    public void Rebase()
    {
        _weighed = Weigh(_engine);
        _runs = _engine.State.Tasks.All.Where(t => t.IsJob).ToDictionary(t => t.Id, t => (t.Job, t.Lots, t.LotsDone));
        _closed = _engine.State.Orders.All.Where(o => o.IsFinished).SelectMany(o => o.Jobs).ToHashSet();
        _away = _engine.State.Missions.Missions.Where(m => m.IsUnderWay).Select(m => m.Id).ToHashSet();
        _built = _engine.State.Vessel.Facilities.Where(f => f.Built).Select(f => f.Id).ToHashSet();
        _fitted = _engine.State.Vessel.Facilities.ToDictionary(f => f.Id, f => f.Space.Fitted);
    }

    /// <summary>Advances one tick at a time, asserting at each that nothing appeared or vanished.</summary>
    public void Advance(long ticks)
    {
        for (var i = 0L; i < ticks; i++)
        {
            Step();
        }
    }

    /// <summary>
    /// Advances one tick at a time, checking each, until <paramref name="done"/> holds; fails when
    /// <paramref name="limit"/> ticks pass first.
    /// </summary>
    public void AdvanceUntil(Func<bool> done, long limit, string what)
    {
        for (var i = 0L; i < limit; i++)
        {
            if (done())
            {
                return;
            }

            Step();
        }

        Assert.That(done(), Is.True, $"{what} within {limit} ticks");
    }

    private void Step()
    {
        if (StepAndCheck() is { } fault)
        {
            Assert.Fail(fault);
        }
    }

    /// <summary>A run larger than its machine's energy allows, or a short one with more of its load behind it; null when there is none.</summary>
    private string? RunFault()
    {
        foreach (var facility in _engine.State.Vessel.Facilities)
        {
            if (facility.Batch is not { } batch || _engine.State.Tasks.Task(batch.Job) is not { RunActive: true } task)
            {
                continue;
            }

            var most = FullRun(_engine, facility, Recipe(_engine.Catalog, task.Job));
            if (task.RunLots > most || task.RunLots <= 0)
            {
                return $"tick {_engine.State.Clock.Tick}: {facility.Id} makes {task.RunLots} lots in a run that has energy for {most}";
            }

            if (task.RunLots < most && batch.StartedLots < batch.Lots)
            {
                return $"tick {_engine.State.Clock.Tick}: {facility.Id} makes {task.RunLots} lots of {most} with {batch.Lots - batch.StartedLots} more of its load to make";
            }
        }

        return null;
    }

    /// <summary>
    /// Advances one tick and answers what appeared or vanished in it, or null when nothing did. The
    /// check <see cref="Advance"/> asserts, answered as text for a caller that must add its own
    /// context to a failure (random play names its seed and its actions) before it fails.
    /// </summary>
    public string? StepAndCheck()
    {
        _engine.Advance(1);
        var expected = new Dictionary<ItemId, long>(_weighed);

        void Add(ItemId item, long quantity) => expected[item] = expected.GetValueOrDefault(item) + quantity;

        // A reactor's job for a need is forgotten in the tick its last run is made, so one that is gone made
        // all it had left. Not so the job of an order already finished or cancelled: it goes when the book drops
        // the order, and a cancelled one never made the rest.
        var gone = _runs.Where(r => r.Value.Lots is not null && !_closed.Contains(r.Key) && _engine.State.Tasks.Task(r.Key) is null)
            .Select(r => (r.Value.Job, Made: r.Value.Lots!.Value - r.Value.Made));
        var worked = _engine.State.Tasks.All.Where(t => t.IsJob)
            .Select(t => (t.Job, Made: t.LotsDone - _runs.GetValueOrDefault(t.Id).Made));
        foreach (var (job, made) in worked.Concat(gone))
        {
            if (made == 0)
            {
                continue;
            }

            var schematic = Recipe(_engine.Catalog, job);
            Add(schematic.Output.Item, made * schematic.Output.Quantity);
            foreach (var input in schematic.Inputs)
            {
                Add(input.Item, -made * input.Quantity);
            }

            // A refit gives back the bot it took in, and what came out of it leaves as Scrap of its material's weight.
            if (job is Refit refit)
            {
                Add(refit.To.Frame, -made * 1_000);
                if (_engine.Catalog.Scrap is { } scrap)
                {
                    Add(scrap, made * ScrapOf(_engine.Catalog, refit));
                }
            }
        }

        foreach (var mission in _engine.State.Missions.Missions)
        {
            if (_away.Contains(mission.Id) && mission.Phase is MissionPhase.Delivered or MissionPhase.Lost)
            {
                // A crew that fell to the last bot is material that is gone, and brings nothing.
                var reading = _engine.Snapshot.Missions.Single(m => m.Id == mission.Id);
                var home = FightSums.Homecoming(_engine.Catalog, reading);
                if (home.Contains(null))
                {
                    foreach (var frame in mission.Builds.Where((_, i) => home[i] is null).Select(b => b.Frame))
                    {
                        Add(frame, -1_000);
                    }

                    continue;
                }

                // A field's run lands what its crew mined; a timed site lands its yields whole.
                var site = _engine.Catalog.Stratum(mission.Target)!;
                foreach (var landed in reading.Run is { Item: { } mined } run ? new[] { new ItemAmount(mined, run.Landed) } : site.Yields)
                {
                    Add(landed.Item, landed.Quantity);
                }
            }
        }

        foreach (var facility in _engine.State.Vessel.Facilities)
        {
            // Commissioning withdraws one whole unit from the slot's buffer and the unit becomes the facility.
            if (facility.Built && !_built.Contains(facility.Id)
                && _engine.Catalog.Facility(facility.Archetype)!.ConstructionUnit is { } unit)
            {
                Add(unit, -SimulationEngine.WholeConstructionUnit);
            }

            // A space fits the preparation material it takes out of its buffer, and it becomes hull.
            var fitted = facility.Space.Fitted - _fitted.GetValueOrDefault(facility.Id);
            if (fitted != 0)
            {
                Add(_engine.State.Vessel.Preparation!.Material, -fitted);
            }
        }

        var before = _weighed;
        Rebase();
        var change = Change(expected, _weighed);
        return change.Count == 0
            ? RunFault()
            : $"tick {_engine.State.Clock.Tick}: material appeared or vanished: {Show(change)}; it changed by {Show(Change(before, _weighed))}";
    }
}
