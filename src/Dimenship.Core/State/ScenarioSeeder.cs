using Dimenship.Core.Content;
using Dimenship.Core.Production;
using Dimenship.Core.Simulation;

namespace Dimenship.Core.State;

/// <summary>
/// Turns a scenario into the world it describes. The only thing that ever reads a
/// <see cref="Scenario"/>.
/// <para>
/// The scenario itself is retained rather than consumed: it authors every node slot the campaign
/// will ever show, including the ones nothing is built in yet, and the graph is projected from the
/// scenario and the state together. What the seeder produces is only the half that changes.
/// </para>
/// </summary>
public static class ScenarioSeeder
{
    /// <summary>
    /// The seed every new game starts from until something chooses one. Fixed rather than drawn
    /// from a clock: the engine never calls a clock, a Guid, or an unseeded generator, and a new
    /// game that replays identically is worth more than one that surprises.
    /// </summary>
    public const ulong DefaultSeed = 0xD1_4E_45_41_1D_1E_51_00UL;

    public static WorldState Seed(ContentCatalog catalog, Scenario scenario, ulong seed = DefaultSeed)
    {
        var unfinished = scenario.Unfinished;
        var vessel = new VesselState
        {
            Hold = scenario.Hold,
            Energy = new EnergyLedger { Capacity = scenario.EnergyCapacity },
            Computer = scenario.Computing is { } computing ? new ComputerInstance { Model = computing.Model } : null,

            // Copied, as a dock's hangar is: the prices are indexed by starts the world has made, so
            // a list read back from content could re-price a campaign already under way.
            Preparation = unfinished is null
                ? null
                : new VesselPreparation
                {
                    Material = unfinished.Material,
                    Prices = unfinished.Prices.ToArray(),
                    LinesLeftUnbuilt = unfinished.LinesLeftUnbuilt.ToArray(),
                },
        };

        // The buffers of the slots that open as bare hull. A line touching one starts unbuilt, below.
        var bareBuffers = new HashSet<StorageId>();
        var supplyLines = unfinished?.Slots.Select(slot => slot.SupplyLine).ToHashSet()
            ?? new HashSet<ExecutorId>();

        foreach (var authored in scenario.Storages)
        {
            var storage = new StorageInstance
            {
                Id = authored.Id,
                Archetype = authored.Archetype,
                NameOverride = authored.NameOverride,
            };

            // Opening stock is a campaign's starting position, so it is copied into the instance
            // once and never read from the scenario again. Editing it in content changes what a
            // new game starts with and leaves an existing one alone, which is the point.
            foreach (var amount in authored.Initial)
            {
                storage.Stock.Add(new StoredItem(amount.Item, amount.Quantity));
            }

            vessel.Storages.Add(storage);
        }

        foreach (var authored in scenario.Facilities)
        {
            var bare = unfinished?.Slots.FirstOrDefault(slot => slot.Facility == authored.Id);
            if (bare is not null)
            {
                bareBuffers.Add(authored.LocalStorage);
            }

            vessel.Facilities.Add(new FacilityInstance
            {
                Space = bare is null
                    ? new FacilitySpace()
                    : new FacilitySpace { State = SpaceState.Bare, SupplyLine = bare.SupplyLine },
                Id = authored.Id,
                Archetype = authored.Archetype,
                NameOverride = authored.NameOverride,
                LocalStorage = authored.LocalStorage,
                Hangar = authored.Hangar,
                Built = authored.BuiltAtStart,
                Configured = authored.InitialSchematic,
                Utilization = UtilizationWindow.Empty(),
                Program = FirstProgram(catalog, authored),
            });
        }

        foreach (var authored in scenario.Routes)
        {
            var line = new TransportInstance
            {
                Id = authored.Id,
                Archetype = authored.Archetype,
                NameOverride = authored.NameOverride,
                From = authored.From,
                To = authored.To,
                LengthTicks = authored.LengthTicks,

                // A line into or out of bare hull has nothing to carry to or from, and a line that
                // authored itself built would be drawing standing power for a slot that does not
                // exist yet. The supply line is among them, since it ends at that buffer; starting
                // preparation builds it.
                Built = authored.BuiltAtStart
                    && !supplyLines.Contains(authored.Id)
                    && !bareBuffers.Contains(authored.From)
                    && !bareBuffers.Contains(authored.To),
            };

            line.SizeBelt();
            vessel.Transports.Add(line);
        }

        foreach (var sink in scenario.Sinks)
        {
            vessel.Sinks.Add(sink);
        }

        var state = new WorldState
        {
            ScenarioId = scenario.Id,
            Clock = new OperationalClock(),
            Random = RandomState.FromSeed(seed),
            Vessel = vessel,
            Tasks = new TaskRegistry(),
            Progress = new ProgressLedger(),
            Orders = new OrderBook(),
            Missions = new MissionLedger(),
            Alerts = new AlertLedger(),
            Journal = new JournalLedger(),
            Programs = new ProgramLedger(),

            // Locks are the scenario's, and a new campaign has told the story nothing yet.
            StoryLocks = scenario.StoryLocks,
            StoryFlags = new SortedSet<string>(StringComparer.Ordinal),
        };

        foreach (var unlocked in scenario.UnlockedSchematics)
        {
            state.Progress.UnlockedSchematics.Add(unlocked);
        }

        // A passive facility is scheduled by nobody, so it carries no authored task — and it still
        // has to work. What it is configured with is its standing order, which is the read-only
        // source the GDD describes rather than a job nobody ordered.
        //
        // These are seeded before the scenario's standing hauls, in facility declaration order,
        // because that is what they are: a standing order is what an executor does absent
        // instruction, so it exists before any instruction does. A scenario authors no other task:
        // rooms make what orders ask for, and initial tasks went with the old plans (room programs
        // plan, Task 12).
        foreach (var facility in state.Vessel.Facilities)
        {
            var archetype = catalog.Facility(facility.Archetype);
            if (archetype is null || archetype.Commandable || !facility.Built)
            {
                continue;
            }

            if (facility.Configured is { } configured)
            {
                Queue(state, configured, facility.Id);
            }
        }

        foreach (var authored in scenario.InitialTransfers)
        {
            var task = new TaskInstance
            {
                Id = state.Tasks.Mint(),
                Script = new TaskScript(new Transfer(authored.Item, authored.Quantity, authored.From, authored.To)),
                ExecutorId = authored.Executor,
                EnqueuedAtTick = state.Clock.Tick,
            };

            state.Tasks.Add(task);
            Line(state, authored.Executor)?.Queue.Add(task.Id);
        }

        // The bots a campaign opens with are named before its first tick and with no event: they were always aboard, and a
        // roster empty until the clock ran would show a paused new game a hangar of nobody.
        foreach (var bot in scenario.Bots)
        {
            var hangar = state.Vessel.Storages.First(s => s.Id == bot.Hangar);
            var at = hangar.Stock.FindIndex(s => s.Item == bot.Build.Frame);
            if (at < 0)
            {
                hangar.Stock.Add(new StoredItem(bot.Build.Frame, Units.MilliPerUnit));
            }
            else
            {
                hangar.Stock[at] = hangar.Stock[at] with { Amount = hangar.Stock[at].Amount + Units.MilliPerUnit };
            }

            state.Enrol(catalog, new BotDesign(bot.Build, null), bot.Hangar);
        }

        return state;
    }

    private static void Queue(WorldState state, SchematicId schematic, ExecutorId executor)
    {
        var task = new TaskInstance
        {
            Id = state.Tasks.Mint(),
            Script = new TaskScript(new Produce(schematic, null)),
            ExecutorId = executor,
            EnqueuedAtTick = state.Clock.Tick,
        };

        state.Tasks.Add(task);
        Facility(state, executor)?.Queue.Add(task.Id);
    }

    private static FacilityInstance? Facility(WorldState state, ExecutorId id)
    {
        foreach (var facility in state.Vessel.Facilities)
        {
            if (facility.Id == id)
            {
                return facility;
            }
        }

        return null;
    }

    private static TransportInstance? Line(WorldState state, ExecutorId id)
    {
        foreach (var line in state.Vessel.Transports)
        {
            if (line.Id == id)
            {
                return line;
            }
        }

        return null;
    }

    /// <summary>
    /// The program a facility opens a campaign on: the first of its kind (reactor program spec, Decision 8),
    /// and none for one no program may touch. The loader refuses a catalog with no program for a kind it
    /// needs one for, so only a hand-built catalog can reach the throw.
    /// </summary>
    private static ProgramId? FirstProgram(ContentCatalog catalog, ScenarioFacility authored)
    {
        if (catalog.Facility(authored.Archetype) is not { Commandable: true } archetype)
        {
            return null;
        }

        return catalog.FirstProgramFor(archetype.Type)?.Id
            ?? (Programs.ProgramCheck.HasPrograms(archetype.Type)
                ? throw new InvalidOperationException($"The catalog has no program for '{authored.Id}' to start on.")
                : null);
    }
}
