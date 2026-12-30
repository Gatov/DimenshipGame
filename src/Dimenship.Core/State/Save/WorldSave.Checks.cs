using Dimenship.Core.Content;
using Dimenship.Core.Orders;
using Dimenship.Core.Production;
using Dimenship.Core.Simulation;

namespace Dimenship.Core.State.Save;

/// <summary>
/// What a restored world is held to before it is played: that the content still has every id it names, that its lines and
/// cells are the scenario's, and that each space and stock is one play could have left. Every fault is listed and none
/// is mended, because a world loaded with a guess in it is one nobody can trust.
/// </summary>
public static partial class WorldSave
{
    /// <summary>
    /// Every id the world names, checked against the catalog it will run on. Reported together:
    /// a campaign that has drifted from its content has usually drifted in more than one place,
    /// and finding out one id at a time is finding out slowly.
    /// </summary>
    private static void CheckDrift(WorldState state, ContentCatalog catalog, List<SaveError> errors)
    {
        CheckStoryFlags(state, catalog, errors);
        CheckStorages(state, catalog, errors);
        CheckFacilities(state, catalog, errors);
        CheckOrders(state, catalog, errors);
        CheckPrograms(state, catalog, errors);
        CheckProgramBatches(state, catalog, errors);
        CheckPreparation(state, catalog, errors);
        CheckTransports(state, catalog, errors);
        CheckSinks(state, catalog, errors);
        CheckComputer(state, catalog, errors);
        CheckScan(state, catalog, errors);
        CheckLine(state, errors);
        CheckTasks(state, catalog, errors);
        CheckRefits(state, errors);
        CheckMissions(state, catalog, errors);
        CheckRoster(state, catalog, errors);
        CheckNewBotPrograms(state, catalog, errors);
        CheckFinds(state, catalog, errors);
        CheckProgress(state, catalog, errors);
    }

    /// <summary>
    /// Whether a facility of this kind is a room that does this type of work. A kind the catalog lost is none, so a check
    /// that has nothing to say of one asks for the kind first.
    /// </summary>
    private static bool CanRun(FacilityArchetype? kind, FacilityType type) => kind?.IsRoomFor(type) == true;

    /// <summary>Reports an item the catalog no longer has, at the path that names it.</summary>
    private static void CheckItem(ContentCatalog catalog, ItemId item, string at, List<SaveError> errors)
    {
        if (catalog.Item(item) is null)
        {
            errors.Add(at, $"no item '{item}' in the catalog loaded.");
        }
    }

    /// <summary>What to say of a program's id that nothing answers to: the player's own are in the save, and the others in the content.</summary>
    private static string NoProgram(ProgramId id) =>
        id.IsWritten ? $"no program '{id}' in this save." : $"no program '{id}' in the catalog loaded.";

    /// <summary>Holds a program's rules to what they may say on the content loaded, each fault at the step that has it.</summary>
    private static void CheckRules(ContentCatalog catalog, Programs.FacilityProgram program, string at, List<SaveError> errors)
    {
        foreach (var fault in Programs.ProgramCheck.Faults(program.For, program.Rules, catalog))
        {
            errors.Add($"{at}.{fault.Path}", fault.Message);
        }
    }

    /// <summary>
    /// What is wrong with what a facility was saved set up for, or null: a recipe of the catalog, or a frame of it for a room
    /// that builds bots (<see cref="JobRecipe.SetupOf(ItemId)"/>). A frame anywhere else would name a job that room can never
    /// have had.
    /// </summary>
    private static string? SetupDrift(ContentCatalog catalog, FacilityInstance facility, SchematicId configured)
    {
        if (JobRecipe.FrameOf(configured) is not { } frame)
        {
            return catalog.Schematics.TryGet(configured, out _) ? null : $"no schematic '{configured}' in the catalog loaded.";
        }

        if (catalog.Item(frame)?.Frame is null)
        {
            return $"no frame '{frame}' in the catalog loaded.";
        }

        return catalog.Facility(facility.Archetype) is { } kind && !CanRun(kind, JobRecipe.MadeIn)
            ? $"'{facility.Id}' is set up for the frame '{frame}', which it cannot build."
            : null;
    }

    /// <summary>What is wrong with the program a facility was saved on, or null when it is one of its own kind.</summary>
    private static string? ProgramDrift(ContentCatalog catalog, WorldState state, FacilityInstance facility)
    {
        if (catalog.Facility(facility.Archetype) is not { } archetype)
        {
            return null;
        }

        if (facility.Program is not { } id)
        {
            return archetype.Commandable && catalog.FirstProgramFor(archetype.Type) is not null
                ? $"'{facility.Id}' runs no program."
                : null;
        }

        if (state.ProgramOf(catalog, id) is not { } program)
        {
            return NoProgram(id);
        }

        return !archetype.Commandable || program.For != archetype.Type
            ? $"program '{id}' is for {Programs.RuleText.Kind(program.For)}, and '{facility.Id}' is not one."
            : null;
    }

    /// <summary>
    /// A storage, facility or route the scenario has and the save does not is content drift (K4).
    /// The save holds the vessel whole, and nothing builds or removes a node in play, so the only
    /// way to get here is a scenario that gained one after the save was written: K4's treatment
    /// lines were the first. Loading anyway would run a vessel without them and say nothing, and
    /// adding them would put lines aboard a campaign that never had them. Either is a decision a
    /// loader should not take quietly, so every missing node is listed instead, the same as
    /// <c>contentVersion</c> already refuses a save from other content.
    /// </summary>
    private static void CheckLayout(WorldState state, Scenario scenario, List<SaveError> errors)
    {
        var storages = state.Vessel.Storages.Select(s => s.Id).ToHashSet();
        var facilities = state.Vessel.Facilities.Select(f => f.Id).ToHashSet();
        var transports = state.Vessel.Transports.Select(t => t.Id).ToHashSet();

        foreach (var storage in scenario.Storages.Where(s => !storages.Contains(s.Id)))
        {
            errors.Add("vessel.storages", $"the scenario has a storage '{storage.Id}' this save does not.");
        }

        foreach (var facility in scenario.Facilities.Where(f => !facilities.Contains(f.Id)))
        {
            errors.Add("vessel.facilities", $"the scenario has a facility '{facility.Id}' this save does not.");
        }

        // A dock's hangar is the scenario's to say, as its layout is. A saved dock that names another
        // storage, or none, would load as a pad that refuses every launch with nothing said, so the
        // load names the dock instead. A save that is missing the facility is reported above.
        foreach (var (saved, at) in Entries(state.Vessel.Facilities, "vessel.facilities"))
        {
            var authored = scenario.Facilities.FirstOrDefault(f => f.Id == saved.Id);
            if (authored is not null && authored.Hangar != saved.Hangar)
            {
                errors.Add(
                    $"{at}.hangar",
                    $"'{saved.Id}' has hangar '{saved.Hangar?.Value ?? "(none)"}' where the scenario " +
                    $"says '{authored.Hangar?.Value ?? "(none)"}'.");
            }

            // Which slots open bare, and the line that supplies each, are the scenario's to say, as a
            // dock's hangar is. The prices are not compared: they are expected to be retuned, and a
            // game keeps the ones it began with (spec Decision 9).
            var supply = scenario.Unfinished?.Slots.FirstOrDefault(s => s.Facility == saved.Id)?.SupplyLine;
            if (authored is not null && supply != saved.Space.SupplyLine)
            {
                errors.Add(
                    $"{at}.space",
                    $"'{saved.Id}' has supply line '{saved.Space.SupplyLine?.Value ?? "(none)"}' where the " +
                    $"scenario says '{supply?.Value ?? "(none)"}'.");
            }
        }

        foreach (var route in scenario.Routes.Where(r => !transports.Contains(r.Id)))
        {
            errors.Add("vessel.transports", $"the scenario has a route '{route.Id}' this save does not.");
        }

        // Whether the vessel has a computer is the scenario's to say too. Which one it is, is not compared: an upgrade
        // changes it in play.
        if (state.Vessel.Computer is null != scenario.Computing is null)
        {
            errors.Add(
                "vessel.computer",
                state.Vessel.Computer is null
                    ? $"this save has no computer, and scenario '{scenario.Id}' has one."
                    : $"this save has a computer, and scenario '{scenario.Id}' has none.");
        }

        // Story locks are the scenario's to say, as a dock's hangar is. A save that disagreed would
        // open the archive under a campaign that keeps it closed, or close it in Sandbox, with
        // nothing said, so the load names the scenario instead of taking either side.
        if (state.StoryLocks != scenario.StoryLocks)
        {
            errors.Add(
                "storyLocks",
                $"this save has story locks {OnOff(state.StoryLocks)} where scenario '{scenario.Id}' " +
                $"has them {OnOff(scenario.StoryLocks)}.");
        }

        static string OnOff(bool on) => on ? "on" : "off";
    }

    /// <summary>
    /// A space no play could have left is reported, never repaired, as any holding the world cannot
    /// back is. Each rule is one the engine leans on: fitting stops at the price and readies a space
    /// at it, so a space fitted past its price, or ready short of it, was not made by fitting; a
    /// price is fixed at the start, from a list of positive prices, so a bare space has none and one
    /// being prepared has one; commissioning waits for a ready space, so nothing stands in one that
    /// is not; a space is prepared through its supply line and the vessel's preparation, and fits
    /// nothing without them; and the count of starts prices the next one, so it is at least the
    /// spaces already started and at most the prices it indexes.
    /// </summary>
    private static void CheckSpaces(WorldState state, List<SaveError> errors)
    {
        var preparation = state.Vessel.Preparation;
        var started = 0;
        foreach (var (facility, at) in Entries(state.Vessel.Facilities, "vessel.facilities"))
        {
            var space = facility.Space;
            var problem = space.State switch
            {
                _ when space.Price < 0 || space.Fitted < 0 || space.Fitted > space.Price =>
                    $"has {space.Fitted} fitted of a price of {space.Price}.",
                SpaceState.Ready when space.Fitted != space.Price =>
                    $"is ready with {space.Fitted} fitted of a price of {space.Price}.",
                SpaceState.Ready => null,
                _ when preparation is null => $"is {space.State} on a vessel with nothing to prepare.",
                _ when space.SupplyLine is null => $"is {space.State} with no supply line.",
                SpaceState.Bare when space.Price != 0 || space.Fitted != 0 =>
                    $"is bare with a price of {space.Price} fixed, which only a start fixes.",
                SpaceState.Preparing when space.Price == 0 => "is being prepared at a price of nothing.",
                _ => null,
            };

            if (problem is not null)
            {
                errors.Add($"{at}.space", $"'{facility.Id}' {problem}");
            }

            if (facility.Built && space.State != SpaceState.Ready)
            {
                errors.Add($"{at}.space", $"'{facility.Id}' is built in a space that is {space.State}.");
            }

            if (space.SupplyLine is not null && space.State != SpaceState.Bare)
            {
                started++;
            }
        }

        if (preparation is not null && (preparation.Started < started || preparation.Started > preparation.Prices.Count))
        {
            errors.Add(
                "vessel.preparation.started",
                $"is {preparation.Started}, where {started} spaces have been started and {preparation.Prices.Count} prices are listed.");
        }
    }

    /// <summary>
    /// An item somewhere it is not accepted is content drift (launch holoscreen Decision 2): stock in
    /// such a storage, cargo on a belt bound for one, or a transfer task naming one. This is what a
    /// catalog edit that turns an existing item into a bot looks like to a campaign already holding
    /// it in Resource Storage. Every reference is listed, and nothing is moved or dropped, because either would be the vessel silently
    /// changing what material it owns across a load. It asks <see cref="ItemAcceptance"/>, the
    /// engine's own question, so no tier is checked at load that the engine does not enforce, or
    /// the other way round. Run after <see cref="CheckDrift"/> has passed, so every archetype it
    /// reads exists.
    /// </summary>
    private static void CheckAcceptance(WorldState state, ContentCatalog catalog, List<SaveError> errors)
    {
        var acceptance = ItemAcceptance.For(
            catalog,
            state.Vessel.Facilities.Select(f => (f.LocalStorage, catalog.Facility(f.Archetype)!.Type, f.Hangar)));

        foreach (var (storage, at) in Entries(state.Vessel.Storages, "vessel.storages"))
        {
            foreach (var stock in storage.Stock)
            {
                if (stock.Amount > 0 && !acceptance.Accepts(storage.Id, stock.Item))
                {
                    errors.Add($"{at}.stock", acceptance.Refusal(stock.Item, storage.Id));
                }
            }
        }

        foreach (var (line, at) in Entries(state.Vessel.Transports, "vessel.transports"))
        {
            for (var j = 0; j < line.Belt.Count; j++)
            {
                if (line.Belt[j] is { } slot && !acceptance.Accepts(line.To, slot.Item))
                {
                    errors.Add($"{at}.belt[{j}].item", acceptance.Refusal(slot.Item, line.To));
                }
            }
        }

        foreach (var (task, at) in Entries(state.Tasks.All, "tasks.tasks"))
        {
            if (task.Script.Action is Transfer transfer && !acceptance.Accepts(transfer.To, transfer.Item))
            {
                errors.Add($"{at}.action", acceptance.Refusal(transfer.Item, transfer.To));
            }
        }
    }

    /// <summary>
    /// What a facility's queue may hold. A room's holds nothing (ruling R30): it runs its program and
    /// never reads a queue, so a task there is work no tick reaches, and the room's changeover is its
    /// program's and is not checked here. One that is not a room holds at most its standing order
    /// (ruling R31, Task 12 fix round 1): one production of the recipe it is set up for, with no run
    /// count, and it never changes over. Its step starts the first task in its queue and nothing else
    /// (<c>StepProducer</c>), so a second task, a finite one, or one of another recipe would be work no
    /// tick ever reaches, and a changeover under way one no tick ever ends. Each is a state play cannot
    /// leave, so it is refused by path rather than run as something else.
    /// </summary>
    private static void CheckQueue(WorldState state, FacilityInstance facility, bool room, string at, List<SaveError> errors)
    {
        if (room)
        {
            if (facility.Queue.Count > 0)
            {
                errors.Add($"{at}.queue", $"'{facility.Id}' is a room, which runs its program and holds no queue.");
            }

            return;
        }

        if (facility.SwitchOverRemaining > 0)
        {
            errors.Add($"{at}.switchOverRemaining", $"'{facility.Id}' is not a room and never changes over.");
        }

        var standingOnly = facility.Queue.Count == 0
            || (facility.Queue.Count == 1
                && state.Tasks.Task(facility.Queue[0]) is { Script.Action: Produce { Lots: null } produce }
                && produce.Schematic == facility.Configured);
        if (!standingOnly)
        {
            errors.Add(
                $"{at}.queue",
                $"'{facility.Id}' is not a room and holds at most its standing order: one production of the recipe it is set up for, with no run count.");
        }
    }

    private static void CheckStoryFlags(WorldState state, ContentCatalog catalog, List<SaveError> errors)
    {
        // A flag no site or scan waits for is one the catalog lost (an `unlock` renamed or removed). Each is
        // listed, never dropped: dropping one would close again what the player already opened
        // the day the content puts the name back.
        foreach (var flag in state.StoryFlags)
        {
            if (!StoryLock.IsWaitedFor(flag, catalog))
            {
                errors.Add("storyFlags", $"no site or scan in the catalog loaded waits for the story flag '{flag}'.");
            }
        }
    }

    private static void CheckStorages(WorldState state, ContentCatalog catalog, List<SaveError> errors)
    {
        foreach (var (storage, at) in Entries(state.Vessel.Storages, "vessel.storages"))
        {
            if (catalog.Storage(storage.Archetype) is null)
            {
                errors.Add($"{at}.archetype", $"no storage archetype '{storage.Archetype}' in the catalog loaded.");
            }

            foreach (var stock in storage.Stock)
            {
                CheckItem(catalog, stock.Item, $"{at}.stock", errors);
            }
        }
    }

    private static void CheckFacilities(WorldState state, ContentCatalog catalog, List<SaveError> errors)
    {
        foreach (var (facility, at) in Entries(state.Vessel.Facilities, "vessel.facilities"))
        {
            var kind = catalog.Facility(facility.Archetype);
            var room = kind?.IsRoom() == true;
            if (kind is null)
            {
                errors.Add($"{at}.archetype", $"no facility archetype '{facility.Archetype}' in the catalog loaded.");
            }

            if (facility.Hangar is { } hangar && state.Vessel.Storages.All(s => s.Id != hangar))
            {
                errors.Add($"{at}.hangar", $"'{facility.Id}' names a hangar '{hangar}' the vessel has no storage for.");
            }

            if (facility.Configured is { } configured && SetupDrift(catalog, facility, configured) is { } lost)
            {
                errors.Add($"{at}.configured", lost);
            }

            // A program the catalog lost, or one of another kind, is listed, never swapped for the kind's
            // first: the room would then call and send home by rules the player never chose. None at all
            // is right only for a facility no program may touch.
            if (ProgramDrift(catalog, state, facility) is { } drift)
            {
                errors.Add($"{at}.program", drift);
            }

            foreach (var (task, taskAt) in Entries(facility.Standing, $"{at}.programTasks"))
            {
                if (!catalog.Schematics.TryGet(task.Recipe, out var wanted) || !CanRun(kind, wanted.RequiredFacilityType))
                {
                    errors.Add(taskAt, $"'{facility.Id}' has a task to run '{task.Recipe}', which it cannot.");
                }
            }

            // Waiting scrap is put down by the room's own step, as the catalog's Scrap item, and by
            // nothing else. On content that marks no scrap item the room's first tick would name an
            // item that is not there; on a pad or the extractor nothing would ever step it, and the
            // scrap would sit outside every ledger the player reads. Neither is a state play can
            // leave (only a cancel of a factory's run makes scrap), so both are reported here and the
            // load is refused, rather than the first tick throwing.
            if (facility.PendingScrap > 0)
            {
                if (catalog.Scrap is null)
                {
                    errors.Add($"{at}.pendingScrap", $"'{facility.Id}' has scrap waiting and the catalog loaded marks no item as scrap.");
                }

                if (kind is not null && !room)
                {
                    errors.Add($"{at}.pendingScrap", $"'{facility.Id}' has scrap waiting and is not a room; only a room puts scrap down.");
                }
            }

            if (kind is not null)
            {
                CheckQueue(state, facility, room, at, errors);
            }

            if (facility.Missing is { } lacking)
            {
                CheckItem(catalog, lacking.Item, $"{at}.missing.item", errors);
            }

            if (facility.Space.SupplyLine is { } supply && state.Vessel.Transports.All(t => t.Id != supply))
            {
                errors.Add($"{at}.space.supplyLine", $"'{facility.Id}' names a supply line '{supply}' the vessel has no line for.");
            }
        }
    }

    private static void CheckOrders(WorldState state, ContentCatalog catalog, List<SaveError> errors)
    {
        foreach (var (order, at) in Entries(state.Orders.All, "orders.orders"))
        {
            CheckItem(catalog, order.Goal.Item, $"{at}.goalItem", errors);
            if (order.Destination is { } destination && state.Vessel.Storages.All(s => s.Id != destination))
            {
                errors.Add($"{at}.destination", $"names no storage '{destination}' aboard.");
            }

            if (order.AssemblyTarget is { } target && state.Vessel.Facilities.All(f => f.Id != target))
            {
                errors.Add($"{at}.assemblyTarget", $"names no facility '{target}' aboard.");
            }

            // A job runs in its room for good (Decision 2), so a job in a facility that is no room, or in a
            // room of the wrong kind for its recipe, would be called for, set stock aside and never run: the
            // order would wait for ever on work the placing of an order refuses (final fix wave, item 6).
            foreach (var job in order.Jobs)
            {
                switch (state.Tasks.Task(job))
                {
                    case { Script.Action: Produce produce } task when catalog.Schematics.TryGet(produce.Schematic, out var schematic)
                        && !CanWork(task.ExecutorId, schematic.RequiredFacilityType):
                        errors.Add(
                            $"{at}.jobs", $"job {job} runs '{produce.Schematic}' in '{task.ExecutorId}', which is no room that can run it.");
                        break;
                    case { Script.Action: Assemble { Design.Build.Frame: var frame } } task:
                        CheckBotJob(order, task, "builds", frame, at);
                        break;
                    case { Script.Action: Refit { To.Frame: var frame } } task:
                        CheckBotJob(order, task, "refits", frame, at);
                        break;
                }
            }

            // No recipe makes a bot, so with no design to build the order would be ranked and waited on for good.
            if (!order.IsFinished && catalog.Item(order.Goal.Item) is { Bot: true }
                && !order.Jobs.Any(job => state.Tasks.Task(job) is { Script.Action: Assemble or Refit }))
            {
                errors.Add($"{at}.jobs", $"build no bot, and the order asks for '{order.Goal.Item}'.");
            }
        }

        // One job for a new bot and for a refit, but that a refit's bot has to come from the hangar and go back to it.
        void CheckBotJob(Order order, TaskInstance task, string does, ItemId frame, string at)
        {
            if (!CanWork(task.ExecutorId, JobRecipe.MadeIn))
            {
                errors.Add($"{at}.jobs", $"job {task.Id} {does} a bot in '{task.ExecutorId}', which is no room that can.");
            }
            else if (task.Job is Refit && !task.IsFinished && !JoinedToTheHangar(task.ExecutorId))
            {
                errors.Add(
                    $"{at}.jobs", $"job {task.Id} {does} a bot in '{task.ExecutorId}', which no built line joins to the hangar both ways.");
            }

            if (order.Goal != new ItemAmount(frame, Units.MilliPerUnit))
            {
                errors.Add($"{at}.goalItem", $"asks for {order.Goal.Quantity} '{order.Goal.Item}', and job {task.Id} {does} one '{frame}'.");
            }
        }

        bool CanWork(ExecutorId id, FacilityType type) =>
            state.Vessel.Facilities.FirstOrDefault(f => f.Id == id) is { } room && CanRun(catalog.Facility(room.Archetype), type);

        bool JoinedToTheHangar(ExecutorId id)
        {
            var hangar = EngineOrderWorld.HomeHangar(state.Vessel);
            var buffer = state.Vessel.Facilities.First(f => f.Id == id).LocalStorage;
            return state.Vessel.Transports.Any(l => l.Built && l.From == hangar && l.To == buffer)
                && state.Vessel.Transports.Any(l => l.Built && l.From == buffer && l.To == hangar);
        }
    }

    private static void CheckPrograms(WorldState state, ContentCatalog catalog, List<SaveError> errors)
    {
        foreach (var (written, at) in Entries(state.Programs.Written, "programs"))
        {
            if (written.For.Purpose is { } purpose && catalog.Purpose(purpose) is null)
            {
                errors.Add($"{at}.for", $"no purpose '{purpose}' in the catalog loaded.");
                continue;
            }

            CheckRules(catalog, written, at, errors);
        }
    }

    private static void CheckProgramBatches(WorldState state, ContentCatalog catalog, List<SaveError> errors)
    {
        // A batch for no order's job is one the room's program chose, by a recipe the room can run. Never a bot's: a program
        // makes recipes only, so a bot nobody ordered is refused before this, with the batches (IsForBatchAlone).
        foreach (var (facility, at) in Entries(state.Vessel.Facilities, "vessel.facilities"))
        {
            if (facility.Batch is { } batch && state.Orders.Owning(batch.Job) is null
                && state.Tasks.Task(batch.Job) is { Script.Action: Produce produce }
                && catalog.Schematics.TryGet(produce.Schematic, out var made)
                && catalog.Facility(facility.Archetype) is { } kind && !CanRun(kind, made.RequiredFacilityType))
            {
                errors.Add(
                    $"{at}.batch.job",
                    $"job {batch.Job} runs '{produce.Schematic}' in '{facility.Id}' for no order, which only a room that can run it does.");
            }
        }
    }

    private static void CheckPreparation(WorldState state, ContentCatalog catalog, List<SaveError> errors)
    {
        // The preparation's material is what a start prices and fitting takes, and its lines are
        // what readying a space leaves alone: a material the catalog lost, or a line the vessel
        // lacks, is listed rather than left to the first start or the first ready space.
        if (state.Vessel.Preparation is { } preparation)
        {
            CheckItem(catalog, preparation.Material, "vessel.preparation.material", errors);
            foreach (var line in preparation.LinesLeftUnbuilt.Where(l => state.Vessel.Transports.All(t => t.Id != l)))
            {
                errors.Add("vessel.preparation.linesLeftUnbuilt", $"names no line '{line}' aboard.");
            }
        }
    }

    /// <summary>
    /// A computer the catalog lost is listed and never taken for none: the vessel would then have no limit, and draw nothing
    /// for it, with nothing said.
    /// </summary>
    private static void CheckComputer(WorldState state, ContentCatalog catalog, List<SaveError> errors)
    {
        if (state.Vessel.Computer is { } computer && catalog.Computer(computer.Model) is null)
        {
            errors.Add("vessel.computer", $"no computer '{computer.Model}' in the catalog loaded.");
        }
    }

    /// <summary>
    /// The scan under way and the last location found. A scan done further than one takes today is let through: the length is content, a
    /// retune must refuse no campaign, and it ends on the next tick it works. One under way where no site has to be found is not, since its last
    /// tick would have no find to write down.
    /// </summary>
    private static void CheckScan(WorldState state, ContentCatalog catalog, List<SaveError> errors)
    {
        if (state.Vessel.Computer is not { } computer)
        {
            return;
        }

        if (computer.ScanDone is < 0)
        {
            errors.Add("vessel.computer.scanDone", $"is {computer.ScanDone}, below nothing.");
        }
        else if (computer.ScanDone is not null && !catalog.SitesToFind.Any())
        {
            errors.Add("vessel.computer.scanDone", $"is {computer.ScanDone}, and the catalog loaded has no site to scan for.");
        }

        if (computer.Found is not { } found)
        {
            return;
        }

        if (catalog.Stratum(found.Site) is not { } site)
        {
            errors.Add("vessel.computer.found.site", $"no site '{found.Site}' in the catalog loaded.");
        }
        else if (site.Scan is null)
        {
            errors.Add("vessel.computer.found.site", $"'{found.Site}' is no site a scan finds.");
        }
        else if (!SiteLocation.IsFindable(site, state, catalog))
        {
            errors.Add("vessel.computer.found.site", $"'{found.Site}' is found only once something was learned from the drones of '{site.Scan.After}'.");
        }

        if (found.FoundAtTick < 0)
        {
            errors.Add("vessel.computer.found.foundAtTick", $"is {found.FoundAtTick}, before the world began.");
        }
        else if (found.FoundAtTick > state.Clock.Tick)
        {
            errors.Add("vessel.computer.found.foundAtTick", $"is {found.FoundAtTick}, and the save is from tick {state.Clock.Tick}.");
        }
    }

    /// <summary>
    /// A room's place in the line for the computer is the tick its batch asked, so one no play could leave is reported: a tick
    /// from before the world or after the save would put a room ahead of, or behind, every other, and one on a batch that waits for
    /// nothing would hold the line for ever. A facility that is no room has no batch to ask with, which <c>CheckBatches</c> holds.
    /// </summary>
    private static void CheckLine(WorldState state, List<SaveError> errors)
    {
        foreach (var (facility, at) in Entries(state.Vessel.Facilities, "vessel.facilities"))
        {
            if (facility.Batch is not { AskedAtTick: { } asked } batch)
            {
                continue;
            }

            var problem =
                state.Vessel.Computer is null ? "on a vessel with no computer to wait for."
                : batch.StartedLots > 0 ? "on a batch with a run started, which waits for nothing."
                : null;
            var fault = problem is not null ? $"is {asked} {problem}"
                : asked < 0 ? $"is {asked}, before the world began."
                : asked > state.Clock.Tick ? $"is {asked}, and the save is from tick {state.Clock.Tick}."
                : null;
            if (fault is not null)
            {
                errors.Add($"{at}.batch.askedAtTick", fault);
            }
        }
    }

    private static void CheckTransports(WorldState state, ContentCatalog catalog, List<SaveError> errors)
    {
        foreach (var (line, at) in Entries(state.Vessel.Transports, "vessel.transports"))
        {
            if (catalog.Transport(line.Archetype) is null)
            {
                errors.Add($"{at}.archetype", $"no transport archetype '{line.Archetype}' in the catalog loaded.");
            }

            // Cargo in flight is material the vessel owns. An item the catalog has dropped is
            // reported here rather than left on the belt, where the first delivery would try to
            // deposit something that no longer has a capacity.
            for (var j = 0; j < line.Belt.Count; j++)
            {
                if (line.Belt[j] is { } slot)
                {
                    CheckItem(catalog, slot.Item, $"{at}.belt[{j}].item", errors);
                }
            }
        }
    }

    private static void CheckSinks(WorldState state, ContentCatalog catalog, List<SaveError> errors)
    {
        foreach (var (sink, at) in Entries(state.Vessel.Sinks, "vessel.sinks"))
        {
            if (catalog.Sink(sink) is null)
            {
                errors.Add(at, $"no power sink '{sink}' in the catalog loaded.");
            }
        }
    }

    private static void CheckTasks(WorldState state, ContentCatalog catalog, List<SaveError> errors)
    {
        foreach (var (task, at) in Entries(state.Tasks.All, "tasks.tasks"))
        {
            switch (task.Script.Action)
            {
                case Produce produce when !catalog.Schematics.TryGet(produce.Schematic, out _):
                    errors.Add($"{at}.action.schematic", $"no schematic '{produce.Schematic}' in the catalog loaded.");
                    break;
                case Transfer transfer:
                    CheckItem(catalog, transfer.Item, $"{at}.action.item", errors);
                    break;
                case Assemble assemble:
                    // Its program is not looked for: one deleted since the order is play's own doing, and the bot starts on
                    // another (WorldState.Enrol).
                    CheckMadeWhole(catalog, null, assemble.Design.Build, $"{at}.action.design.build", errors);
                    break;
                case Refit refit:
                    CheckBuild(catalog, refit.From, $"{at}.action.fromBuild", errors);
                    CheckMadeWhole(catalog, refit.From, refit.To, $"{at}.action.toBuild", errors);
                    if (refit.To.Frame != refit.From.Frame)
                    {
                        errors.Add($"{at}.action.toBuild.frame", $"is '{refit.To.Frame}', and the bot is a '{refit.From.Frame}'.");
                    }

                    break;
            }
        }
    }

    /// <summary>
    /// Every refit against its bot (bot equipment spec, Decision 13): the bot is on the roster, has no other refit to come, is
    /// still fitted as the job says, since what comes out of it is taken from that, and is at the factory once the job is loaded
    /// and until then in the hangar factories take their bots from. A loaded job whose bot is elsewhere would change a bot that is not there, and one waiting
    /// for a bot that has left would stop the tick that loads it. Nor is one held once its bot has left, as no command would have it.
    /// Only a refit that is done may name a bot a trip has lost since, for the history of the bot's orders.
    /// </summary>
    private static void CheckRefits(WorldState state, List<SaveError> errors)
    {
        var refitted = new HashSet<BotId>();
        foreach (var (task, taskAt) in Entries(state.Tasks.All, "tasks.tasks"))
        {
            if (task.Script.Action is not Refit refit)
            {
                continue;
            }

            var at = $"{taskAt}.action";
            if (state.Bots.Find(refit.Bot) is not { } bot)
            {
                if (!task.IsFinished || !state.FlewLastOnALostTrip(refit.Bot))
                {
                    errors.Add($"{at}.bot", $"names bot {refit.Bot}, which is not on the roster.");
                }

                continue;
            }

            if (task.IsFinished)
            {
                continue;
            }

            if (!refitted.Add(bot.Id))
            {
                errors.Add($"{at}.bot", $"names bot {bot.Id}, which has another refit to come.");
                continue;
            }

            if (bot.Build != refit.From)
            {
                errors.Add($"{at}.fromBuild", $"is not what bot {bot.Id} is fitted with.");
            }

            if (LoadedBy(state, task) is { } factory)
            {
                if (bot.Factory != factory.Id)
                {
                    errors.Add($"{at}.bot", $"names bot {bot.Id}, which is not at '{factory.Id}' with it.");
                }
            }
            else if (bot.Hangar is null)
            {
                errors.Add($"{at}.bot", $"is loaded by no factory and names bot {bot.Id}, which is not in a hangar.");
            }
            else if (EngineOrderWorld.HomeHangar(state.Vessel) is var home && bot.Hangar != home)
            {
                errors.Add($"{at}.bot",
                    $"is loaded by no factory and names bot {bot.Id}, which is in '{bot.Hangar}', and a factory takes its bots from '{home}'.");
            }
        }

        foreach (var (order, at) in Entries(state.Orders.All, "orders.orders"))
        {
            if (order.Held && state.BotAwayFor(order) is { } away)
            {
                errors.Add($"{at}.held", $"holds a refit whose bot {away.Id} has left the hangar.");
            }
        }
    }

    /// <summary>The facility that has loaded a job and is not done with it, or null.</summary>
    private static FacilityInstance? LoadedBy(WorldState state, TaskInstance job) =>
        state.Vessel.Facilities.FirstOrDefault(f => f.Batch?.Job == job.Id);

    /// <summary>The refit of a bot that a factory has loaded and not finished, or null.</summary>
    private static TaskInstance? RefitUnderWay(WorldState state, BotId bot) =>
        state.Tasks.All.FirstOrDefault(t =>
            !t.IsFinished && t.Script.Action is Refit refit && refit.Bot == bot && LoadedBy(state, t) is not null);

    private static void CheckMissions(WorldState state, ContentCatalog catalog, List<SaveError> errors)
    {
        // An expedition away is material the vessel owns, and its return reads the site's yields
        // off the catalog. A site, pad, hold or item that is gone is reported here, never left for
        // the return to trip over or the mission to be dropped in silence: either would be a
        // vessel losing a bot across a load with nothing said.
        foreach (var (mission, at) in Entries(state.Missions.Missions, "missions.missions"))
        {
            var site = catalog.Stratum(mission.Target);
            if (site is null)
            {
                errors.Add($"{at}.target", $"no site '{mission.Target}' in the catalog loaded.");
            }

            var dock = state.Vessel.Facilities.FirstOrDefault(f => f.Id == mission.Dock);
            if (dock is null)
            {
                errors.Add($"{at}.dock", $"names no facility '{mission.Dock}'.");
            }

            if (state.Vessel.Storages.All(s => s.Id != mission.Destination))
            {
                errors.Add($"{at}.destination", $"names no storage '{mission.Destination}'.");
            }

            foreach (var (taken, takenAt) in Entries(mission.Manifest, $"{at}.manifest"))
            {
                CheckItem(catalog, taken.Item, $"{takenAt}.item", errors);
            }

            // A field trip with no seed has no field to fly, and any made up here would not be the one it left for. A seed at
            // a timed site is a trip launched under other rules.
            if (site is not null && (site.Field is null) != (mission.FieldSeed is null))
            {
                errors.Add($"{at}.fieldSeed", mission.FieldSeed is null
                    ? $"is required: {site.Label} is a rock field, grown from the seed its launch drew."
                    : $"is {mission.FieldSeed}, but {site.Label} is no rock field and grows none.");
            }

            // The crew is one program per bot at a field and none elsewhere, or the run would fly a crew nobody launched.
            var frames = mission.Manifest.Where(a => catalog.Item(a.Item) is { Bot: true }).ToList();
            var bots = frames.Sum(a => a.Quantity) / Units.MilliPerUnit;
            var programs = site?.Field is null ? 0 : Math.Max(0, bots);
            if (mission.Crew.Count != programs)
            {
                errors.Add($"{at}.crew", $"names {mission.Crew.Count} programs for a crew of {programs} that flies one each.");
            }

            // One bay per bot, going up, each one the pad's craft has: the run numbers its bots by them, and a bay out of
            // order or past the craft would fly a crew the launch screen never showed.
            var crewCount = Math.Max(1, bots);
            var craftBays = dock is null ? int.MaxValue : FacilityArchetype.BaysOf(catalog.Facility(dock.Archetype));
            if (mission.Bays.Count != crewCount
                || mission.Bays.Zip(mission.Bays.Skip(1)).Any(pair => pair.Second <= pair.First)
                || mission.Bays.Any(bay => bay < 1 || bay > craftBays))
            {
                errors.Add($"{at}.bays",
                    $"names bays {string.Join(", ", mission.Bays)} for a crew of {crewCount}; each bot needs its own bay of 1 to {craftBays}, going up.");
            }

            // Who flies is said twice, by the trip and by each bot, so the two must say the same while it is under way. A
            // trip that is over keeps its names for its report, and its bots are wherever they are now, or nowhere once lost.
            var named = mission.Bots.Select(state.Bots.Find).ToList();
            if (mission.Bots.Count != bots || mission.Bots.Distinct().Count() != mission.Bots.Count)
            {
                errors.Add($"{at}.bots", $"names bots {string.Join(", ", mission.Bots)} for a crew of {bots}, one each.");
            }
            else if (mission.IsUnderWay
                         ? named.Any(b => b?.Mission != mission.Id)
                         : named.Where((b, j) => b is null && !state.FlewLastOnALostTrip(mission.Bots[j])).Any())
            {
                errors.Add($"{at}.bots", $"names bots {string.Join(", ", mission.Bots)}, and the roster does not have each of them on it.");
            }
            else if (frames.Any(a => named.Where((b, j) => (b?.Kind ?? mission.Builds.ElementAtOrDefault(j)?.Frame) == a.Item).Count()
                         != a.Quantity / Units.MilliPerUnit))
            {
                // The manifest is what a landing puts in the hangar's stock, and the names are who it puts on the roster there.
                errors.Add($"{at}.bots", $"names bots {string.Join(", ", mission.Bots)}, which are not the kinds this trip took.");
            }

            CheckBuildsFlown(catalog, mission, named, at, errors);
            CheckNames(state, mission, at, errors);
            CheckLost(state, catalog, mission, at, errors);
            CheckProgramsFlown(catalog, mission, at, errors);
        }
    }

    /// <summary>
    /// What each bot carried is all a trip is worked out from, so a build too few would fly one bot fewer and say
    /// nothing. A bot's frame is its own for good, so a build on another frame was never that bot's. <paramref name="named"/> are
    /// the trip's bots as the roster has them, null for one it does not.
    /// </summary>
    private static void CheckBuildsFlown(
        ContentCatalog catalog, Mission mission, IReadOnlyList<Bot?> named, string at, List<SaveError> errors)
    {
        if (mission.Builds.Count != mission.Bots.Count)
        {
            errors.Add($"{at}.builds", $"holds {mission.Builds.Count} builds for a crew of {mission.Bots.Count}, one each.");
        }

        for (var i = 0; i < mission.Builds.Count; i++)
        {
            var build = mission.Builds[i];
            var before = errors.Count;
            if (!CheckBuild(catalog, build, $"{at}.builds[{i}]", errors) || named.ElementAtOrDefault(i) is not { } flew)
            {
                continue;
            }

            if (flew.Kind != build.Frame)
            {
                errors.Add($"{at}.builds[{i}].frame", $"is '{build.Frame}', and bot {flew.Id} is a '{flew.Kind}'.");
            }
            else if (mission.IsUnderWay && errors.Count == before && flew.Build != build)
            {
                // A trip that is over keeps what its bots had then. One under way cannot differ, for no bot away is refitted.
                errors.Add($"{at}.builds[{i}]", $"is not what bot {flew.Id} is fitted with, and it has not been home since.");
            }
        }
    }

    /// <summary>
    /// Each bay's copy must still be a program the language can run, for the bot the mission carries: the one in the same bay, so it
    /// is for what that bot's tool was as it left. A build that cannot be read has been reported already.
    /// </summary>
    private static void CheckProgramsFlown(ContentCatalog catalog, Mission mission, string at, List<SaveError> errors)
    {
        for (var i = 0; i < mission.Crew.Count; i++)
        {
            var flown = mission.Crew[i];
            CheckRules(catalog, flown, $"{at}.crew[{i}]", errors);
            if (!flown.For.IsBot || (Read(catalog, mission.Builds.ElementAtOrDefault(i)) is { } reading && reading.Purpose != flown.For.Purpose))
            {
                errors.Add($"{at}.crew[{i}].for", $"is for {flown.For}, which is not what the bot flying it was for.");
            }
        }
    }

    /// <summary>
    /// What a trip calls its bots: one name a bot, each one a command would have left, no two the same, and the roster's own while the
    /// trip is under way. One name too few would leave a bot that is gone with none at all, and a view would stop at it.
    /// </summary>
    private static void CheckNames(WorldState state, Mission mission, string at, List<SaveError> errors)
    {
        if (mission.Names.Count != mission.Bots.Count)
        {
            errors.Add($"{at}.names", $"holds {mission.Names.Count} names for a crew of {mission.Bots.Count}, one each.");
            return;
        }

        for (var j = 0; j < mission.Names.Count; j++)
        {
            var name = mission.Names[j];
            if (!BotDesignation.IsKept(name))
            {
                errors.Add($"{at}.names[{j}]", $"is '{name}', which is no name for a bot.");
            }
            else if (mission.Names.Take(j).Any(n => BotDesignation.Same(n, name)))
            {
                errors.Add($"{at}.names[{j}]", $"is '{name}', which another bot of the trip is called too.");
            }
            else if (mission.IsUnderWay && state.Bots.Find(mission.Bots[j]) is { } bot && bot.Name != name)
            {
                errors.Add($"{at}.names[{j}]", $"is '{name}', and bot {bot.Id} is called '{bot.Name}'.");
            }
        }
    }

    /// <summary>
    /// A lost trip was at a site with something to lose a crew to, and lost somebody. Who it lost is not worked out again from its run:
    /// content retuned since would fly another one, and refuse a campaign for it.
    /// </summary>
    private static void CheckLost(WorldState state, ContentCatalog catalog, Mission mission, string at, List<SaveError> errors)
    {
        if (mission.Phase != MissionPhase.Lost)
        {
            return;
        }

        if (catalog.Stratum(mission.Target) is { } site && site.Field?.Swarm is null)
        {
            errors.Add($"{at}.phase", $"is Lost, and there is nothing at {site.Label} to lose a crew to.");
        }
        else if (mission.Bots.All(b => state.Bots.Find(b) is not null))
        {
            errors.Add($"{at}.phase", "is Lost, and every bot it names is on the roster.");
        }
    }

    /// <summary>
    /// The roster's rule (bots are individuals spec, Decision 1): each bot is one of a kind of bot, has an id no other has and
    /// a serial no other of its letters has, both given out by the counters, stands in one place, and keeps a program for what
    /// its tool is for if there is one;
    /// and the bots in a hangar are the whole bots of its stock that no call has set aside. Broken either way round it would be found much later: a
    /// bot too many is one a launch withdraws nothing for, and a bot too few would be enrolled on the first tick under a
    /// new name.
    /// </summary>
    private static void CheckRoster(WorldState state, ContentCatalog catalog, List<SaveError> errors)
    {
        var roster = state.Bots;
        CheckCounters(roster, errors);
        var hangars = state.Vessel.Facilities.Select(f => f.Hangar).OfType<StorageId>().ToHashSet();
        var ids = new HashSet<BotId>();
        var serials = new HashSet<(string, long)>();
        for (var i = 0; i < roster.Bots.Count; i++)
        {
            var bot = roster.Bots[i];
            var at = $"bots.bots[{i}]";
            if (bot.Id.Value < 1 || bot.Id.Value > roster.NextBotId || !ids.Add(bot.Id))
            {
                errors.Add($"{at}.id", $"is {bot.Id}; each bot has its own, of 1 to {roster.NextBotId}.");
            }

            CheckLetters(bot.Letters, at, errors);
            var last = roster.NextSerial.GetValueOrDefault(bot.Letters);
            if (bot.Serial < 1 || bot.Serial > last || !serials.Add((bot.Letters, bot.Serial)))
            {
                errors.Add($"{at}.serial", $"is {bot.Serial}; each {bot.Letters} has its own, of 1 to {last}.");
            }

            // What RenameBot would have refused or mended, so no save holds a name the player could not have given.
            if (!BotDesignation.IsKept(bot.Name))
            {
                errors.Add($"{at}.name", $"is '{bot.Name}', which is no name for a bot.");
            }
            else if (roster.Bots.Take(i).FirstOrDefault(b => BotDesignation.Same(b.Name, bot.Name)) is { } namesake)
            {
                errors.Add($"{at}.name", $"is '{bot.Name}', which bot {namesake.Id} is called too.");
            }

            CheckBuild(catalog, bot.Build, $"{at}.build", errors);
            if (Read(catalog, bot.Build) is { } reading)
            {
                CheckBotProgram(state, catalog, bot, reading.Purpose, at, errors);
            }

            CheckWhereabouts(state, bot, hangars, at, errors);
        }

        CheckHangarStock(state, catalog, hangars, errors);
        CheckHomebound(state, catalog, hangars, errors);
    }

    /// <summary>
    /// How many bots there have been, and how many of each letters. A count below nothing would give the next bot an id or a serial
    /// below 1, which nothing may have.
    /// </summary>
    private static void CheckCounters(BotRoster roster, List<SaveError> errors)
    {
        if (roster.NextBotId < 0)
        {
            errors.Add("bots.nextBotId", $"is {roster.NextBotId}; it counts the bots there have been.");
        }

        foreach (var (count, at) in Entries(roster.NextSerial.OrderBy(pair => pair.Key, StringComparer.Ordinal).ToList(), "bots.serials"))
        {
            CheckLetters(count.Key, at, errors);
            if (count.Value < 0)
            {
                errors.Add($"{at}.last", $"is {count.Value}; it counts the bots of these letters there have been.");
            }
        }
    }

    /// <summary>
    /// The letters that begin a bot's name: a frame's capital, alone or with a purpose's behind it. They are held to their form and never to
    /// the catalog's of today: a name is the bot's own once it is given, so a letter changed in content must not refuse a campaign whose
    /// bots were named before it.
    /// </summary>
    private static void CheckLetters(string letters, string at, List<SaveError> errors)
    {
        if (letters.Length is not (1 or 2) || !letters.All(char.IsAsciiLetterUpper))
        {
            errors.Add($"{at}.letters", $"are '{letters}'; a bot is named by one or two capital letters.");
        }
    }

    /// <summary>The one place a bot stands in: a pad's hangar, a trip under way that names it, or the factory of its refit until it is home.</summary>
    private static void CheckWhereabouts(WorldState state, Bot bot, IReadOnlySet<StorageId> hangars, string at, List<SaveError> errors)
    {
        if ((bot.Hangar is null ? 0 : 1) + (bot.Mission is null ? 0 : 1) + (bot.Factory is null ? 0 : 1) != 1)
        {
            errors.Add(at, "is in a hangar, on a mission or at a factory, and in exactly one of them.");
        }
        else if (bot.Hangar is { } hangar && !hangars.Contains(hangar))
        {
            errors.Add($"{at}.hangar", $"names '{hangar}', which is no pad's hangar.");
        }
        else if (bot.Mission is { } id && !state.Missions.Missions.Any(m => m.Id == id && m.IsUnderWay && m.Bots.Contains(bot.Id)))
        {
            errors.Add($"{at}.mission", $"names mission {id}, which is not under way with bot {bot.Id} aboard.");
        }
        else if (bot.Factory is { } factory)
        {
            if (state.Vessel.Facilities.All(f => f.Id != factory))
            {
                errors.Add($"{at}.factory", $"names '{factory}', which the vessel does not have.");
            }
            else if (RefitUnderWay(state, bot.Id) is { } refit
                ? refit.ExecutorId != factory
                : state.Bots.Homebound.All(h => h.Bot != bot.Id))
            {
                errors.Add($"{at}.factory", $"names '{factory}', where no refit of bot {bot.Id} is under way.");
            }
        }
    }

    /// <summary>The bots in a hangar are its free whole units, kind by kind (<see cref="WorldState.FreeWholeUnitsOf"/>).</summary>
    private static void CheckHangarStock(WorldState state, ContentCatalog catalog, IReadOnlySet<StorageId> hangars, List<SaveError> errors)
    {
        foreach (var (storage, at) in Entries(state.Vessel.Storages, "vessel.storages"))
        {
            if (!hangars.Contains(storage.Id))
            {
                continue;
            }

            foreach (var kind in catalog.Items.Where(item => item.Bot))
            {
                var whole = state.FreeWholeUnitsOf(storage, kind.Id);
                var named = state.Bots.Bots.Count(b => b.Hangar == storage.Id && b.Kind == kind.Id);
                if (whole != named)
                {
                    errors.Add($"{at}.stock", $"holds {whole} whole '{kind.Id}' free, and the roster names {named} there.");
                }
            }
        }
    }

    /// <summary>
    /// The bots on their way to a hangar: each names one the vessel has, a frame, and who the unit will be; and every unit of a
    /// frame that stands whole in no hangar is owed to exactly one of them, or is the bot of a refit not begun, on its way to it. A unit with no entry would reach the hangar and stop
    /// the first tick that met it, and an entry with no unit would name the next bot made for somebody else.
    /// </summary>
    private static void CheckHomebound(WorldState state, ContentCatalog catalog, IReadOnlySet<StorageId> hangars, List<SaveError> errors)
    {
        var home = EngineOrderWorld.HomeHangar(state.Vessel);
        for (var i = 0; i < state.Bots.Homebound.Count; i++)
        {
            var owed = state.Bots.Homebound[i];
            var at = $"bots.homebound[{i}]";
            if (!hangars.Contains(owed.Hangar))
            {
                errors.Add($"{at}.hangar", $"names '{owed.Hangar}', which is no pad's hangar.");
            }
            else if (owed.Hangar != home)
            {
                errors.Add($"{at}.hangar", $"names '{owed.Hangar}', and a factory sends its bots to '{home}'.");
            }

            if (catalog.Item(owed.Frame) is not { Bot: true })
            {
                errors.Add($"{at}.frame", $"names '{owed.Frame}', which is no frame.");
            }

            if (owed.Design is null == owed.Bot is null)
            {
                errors.Add(at, "is a new bot's design or a bot of the roster, and exactly one of them.");
            }
            else if (owed.Design is { } design)
            {
                CheckMadeWhole(catalog, null, design.Build, $"{at}.design.build", errors);
                if (design.Build.Frame != owed.Frame)
                {
                    errors.Add($"{at}.frame", $"is '{owed.Frame}', and its design is for '{design.Build.Frame}'.");
                }
            }
            else if (state.Bots.Find(owed.Bot!.Value) is not { Factory: not null } bot
                || RefitUnderWay(state, bot.Id) is not null
                || state.Bots.Homebound.Take(i).Any(h => h.Bot == bot.Id))
            {
                errors.Add($"{at}.bot", $"names bot {owed.Bot}, which no factory has done with.");
            }
            else if (bot.Kind != owed.Frame)
            {
                errors.Add($"{at}.frame", $"is '{owed.Frame}', and bot {bot.Id} is a '{bot.Kind}'.");
            }
        }

        foreach (var kind in catalog.Items.Where(item => item.Bot))
        {
            var aboard = state.Vessel.Storages.Sum(s => s.Stock.Where(stored => stored.Item == kind.Id).Sum(stored => stored.Amount))
                + state.Vessel.Transports.Sum(line => line.Belt.Where(slot => slot?.Item == kind.Id).Sum(slot => slot!.Quantity));
            var standing = state.Vessel.Storages.Where(s => hangars.Contains(s.Id)).Sum(s => state.FreeWholeUnitsOf(s, kind.Id)) * Units.MilliPerUnit;

            // The run that refits a bot has its unit until it is put down again, as a run has all it took.
            var owed = state.Bots.Homebound.Count(h => h.Frame == kind.Id)
                + state.Bots.Bots.Count(b => b.Kind == kind.Id && b.Factory is not null
                    && RefitUnderWay(state, b.Id) is { RunActive: false });
            if (aboard - standing != owed * Units.MilliPerUnit)
            {
                errors.Add(
                    "bots.homebound", $"names {owed} '{kind.Id}' on the way, and {aboard - standing} milli-units of it stand in no hangar whole.");
            }
        }
    }

    /// <summary>
    /// Holds a build to <see cref="BotBuilds.Faults"/>, the rule a player's is held to, each fault at the part that has it.
    /// Answers whether the frame is one, without which nothing else about the bot can be asked.
    /// </summary>
    private static bool CheckBuild(ContentCatalog catalog, BotBuild build, string at, List<SaveError> errors)
    {
        if (catalog.Item(build.Frame) is not { Frame: { } frame } item)
        {
            errors.Add($"{at}.frame", $"no bot '{build.Frame}' in the catalog loaded.");
            return false;
        }

        foreach (var (part, fault) in BotBuilds.Faults(item, frame, catalog.Fittings, build))
        {
            errors.Add(at + part, fault);
        }

        return true;
    }

    /// <summary>
    /// Holds what a factory makes to <see cref="CheckBuild"/>, and to what a factory can make (<see cref="BotBuilds.BreaksAt"/>), as an
    /// order is.
    /// </summary>
    private static void CheckMadeWhole(ContentCatalog catalog, BotBuild? from, BotBuild to, string at, List<SaveError> errors)
    {
        CheckBuild(catalog, to, at, errors);
        if (BotBuilds.BreaksAt(from, to) is { } broken)
        {
            errors.Add($"{at}.sockets[{broken}].broken", OrderPlanner.NothingBrokenIsMade);
        }
    }

    /// <summary>What a saved build can do, or null for one that names a frame or a fitting the catalog lost, which <see cref="CheckBuild"/> reports.</summary>
    private static BotReading? Read(ContentCatalog catalog, BotBuild? build) =>
        build is not null && catalog.Item(build.Frame)?.Frame is not null
            && build.Sockets.All(s => s.Fitting is not { } fitting || catalog.Fitting(fitting) is not null)
            ? BotReading.Of(catalog, build)
            : null;

    /// <summary>
    /// A bot keeps a program for its <paramref name="purpose"/> whenever some program is for it, and none otherwise: one with no
    /// tool, or a tool no program is for, that kept one would fly it on no launch and hold it back from being deleted.
    /// </summary>
    private static void CheckBotProgram(
        WorldState state, ContentCatalog catalog, Bot bot, PurposeId? purpose, string at, List<SaveError> errors)
    {
        if (bot.Program is not { } id)
        {
            if (purpose is { } work && catalog.FirstProgramFor(Programs.ProgramFor.OfPurpose(work)) is not null)
            {
                errors.Add($"{at}.program", $"is required: a bot for '{work}' always keeps a program.");
            }
        }
        else if (state.ProgramOf(catalog, id) is not { } program)
        {
            errors.Add($"{at}.program", NoProgram(id));
        }
        else if (purpose is not { } work || program.For != Programs.ProgramFor.OfPurpose(work))
        {
            errors.Add($"{at}.program", purpose is null
                ? $"program '{id}' is kept by a bot with no tool, which runs none."
                : $"program '{id}' is for {program.For}, and the bot's tool is for '{purpose}'.");
        }
    }

    private static void CheckNewBotPrograms(WorldState state, ContentCatalog catalog, List<SaveError> errors)
    {
        // A new bots' program for a purpose or a program that is gone would start the next bot on nothing.
        foreach (var (pair, at) in Entries(state.NewBotPrograms.OrderBy(p => p.Key.Value, StringComparer.Ordinal).ToList(), "newBotPrograms"))
        {
            var (purpose, id) = pair;
            if (catalog.Purpose(purpose) is null)
            {
                errors.Add($"{at}.purpose", $"no purpose '{purpose}' in the catalog loaded.");
            }
            else if (state.ProgramOf(catalog, id) is not { } program)
            {
                errors.Add($"{at}.program", NoProgram(id));
            }
            else if (program.For != Programs.ProgramFor.OfPurpose(purpose))
            {
                errors.Add($"{at}.program", $"program '{id}' is for {program.For}, and not for '{purpose}'.");
            }
        }
    }

    /// <summary>
    /// What was found (fighter programs spec, Decision 20): something the catalog has to be found, once, by a trip that came home from a swarm, in a world with story
    /// locks; and no program anywhere that says what was not. Which trip it was is held no closer: what a trip brought is worked out from today's catalog, and a retune
    /// that made an old fight a lost one would otherwise refuse the save.
    /// </summary>
    private static void CheckFinds(WorldState state, ContentCatalog catalog, List<SaveError> errors)
    {
        var all = Programs.ProgramFinds.All(catalog);
        if (!state.StoryLocks && state.Finds.Count > 0)
        {
            errors.Add("finds", "names what was found, and in a world without story locks nothing has to be.");
        }

        var met = new HashSet<Programs.FindId>();
        foreach (var (find, at) in Entries(state.Finds, "finds"))
        {
            if (!all.Contains(find.Id))
            {
                errors.Add($"{at}.id", $"'{find.Id}' is nothing the catalog loaded has to find.");
            }
            else if (!met.Add(find.Id))
            {
                errors.Add($"{at}.id", $"'{find.Id}' was found already.");
            }

            var trip = state.Missions.Missions.FirstOrDefault(m => m.Id == find.Trip);
            if (trip is null)
            {
                errors.Add($"{at}.trip", $"there is no trip {find.Trip}.");
            }
            else if (trip.Phase != MissionPhase.Delivered || catalog.Stratum(trip.Target) is { } site && site.Field?.Swarm is null)
            {
                errors.Add($"{at}.trip", $"trip {find.Trip} brought no scrap of a drone home.");
            }
        }

        var found = state.MayUse(catalog);
        foreach (var (written, at) in Entries(state.Programs.Written, "programs"))
        {
            Check(written, $"{at}.rules");
        }

        foreach (var (pair, at) in Entries(state.NewBotPrograms.OrderBy(p => p.Key.Value, StringComparer.Ordinal).ToList(), "newBotPrograms"))
        {
            Check(pair.Value.IsWritten ? null : catalog.Program(pair.Value), $"{at}.program");
        }

        foreach (var (bot, at) in Entries(state.Bots.Bots, "bots.bots"))
        {
            Check(bot.Program is { IsWritten: false } kept ? catalog.Program(kept) : null, $"{at}.program");
        }

        foreach (var (mission, at) in Entries(state.Missions.Missions, "missions.missions"))
        {
            for (var i = 0; i < mission.Crew.Count; i++)
            {
                Check(mission.Crew[i], $"{at}.crew[{i}].rules");
            }
        }

        void Check(Programs.FacilityProgram? program, string at)
        {
            if (program is not null && Programs.ProgramFinds.Lacking(program.Rules, found, catalog) is [var lacked, ..])
            {
                errors.Add(at, $"says '{Programs.ProgramFinds.Label(lacked, catalog)}', which the vessel has not found.");
            }
        }
    }

    private static void CheckProgress(WorldState state, ContentCatalog catalog, List<SaveError> errors)
    {
        foreach (var unlocked in state.Progress.UnlockedSchematics.OrderBy(s => s.Value, StringComparer.Ordinal))
        {
            if (!catalog.Schematics.TryGet(unlocked, out _))
            {
                errors.Add("progress.unlockedSchematics", $"no schematic '{unlocked}' in the catalog loaded.");
            }
        }
    }
}
