using Dimenship.Core.Content.Json;
using Dimenship.Core.Presentation;
using Dimenship.Core.Simulation;

namespace Dimenship.Core.Content;

public sealed partial class JsonContentSource
{
    /// <summary>
    /// Links one scenario that authors a vessel of its own, a section of the file at a time. A class and not a method,
    /// because the sections share what they collect: a value added to a vessel then has one section to go in.
    /// </summary>
    private sealed class VesselLink(ContentCatalog catalog, ScenarioFile file, string path, List<ContentError> errors)
    {
        private readonly List<ScenarioStorage> _storages = new();
        private readonly HashSet<StorageId> _storageIds = new();
        private readonly List<ScenarioFacility> _facilities = new();
        private readonly Dictionary<ExecutorId, FacilityArchetype> _facilityArchetypes = new();

        /// <summary>The storages some facility works, which are drawn inside its card.</summary>
        private readonly HashSet<StorageId> _buffers = new();

        /// <summary>Ids of facilities and lines alike, which share one id space.</summary>
        private readonly HashSet<string> _seenExecutors = new();

        /// <summary>Each dock's hangar with where the file names it, since one that is refused is reported there.</summary>
        private readonly List<(string At, StorageId Storage)> _hangars = new();
        private readonly List<ScenarioRoute> _routes = new();
        private readonly List<ScenarioTransfer> _transfers = new();
        private readonly List<ScenarioBot> _bots = new();

        /// <summary>
        /// The scenario, or null when anything in it was refused. The order is the order the errors are read in, and each
        /// section uses what the ones before it collected: a route needs the storages it joins and the cards they are on.
        /// </summary>
        public Scenario? Link()
        {
            var before = errors.Count;
            var intro = LinkIntro(file.Intro, path, errors);

            var id = Id(file.Id, path, "id", new HashSet<string>(), errors);
            var label = Required(file.Label, path, "label", errors);
            var capacity = Positive(file.EnergyCapacity, path, "energyCapacity", errors);

            Storages();
            Facilities();
            CheckStoragesHaveOnePlace();
            var power = Power();
            var computing = Computing();
            CheckCells(power, computing?.Placement);
            Routes();
            CheckClamps();
            var sinks = Sinks();
            CheckEnergy(capacity, sinks, computing);
            var unlocked = Unlocked();
            Transfers();
            var hold = Hold();
            if (hold is { } main)
            {
                CheckReach(main);
            }

            CheckAcceptance();
            Bots();

            if (errors.Count > before || id is null || label is null || capacity is null || hold is null
                || power is null)
            {
                return null;
            }

            return new Scenario(
                id, label, capacity.Value, hold.Value, _storages, _facilities, _routes, power,
                sinks.Select(s => s.Id).ToList(), unlocked, _transfers)
            {
                Intro = intro,
                StoryLocks = file.StoryLocks ?? false,
                Bots = _bots,
                Computing = computing,
            };
        }

        private void Storages()
        {
            var seenStorages = new HashSet<string>();
            for (var i = 0; i < (file.Storages?.Count ?? 0); i++)
            {
                var dto = file.Storages![i];
                var at = $"storages[{i}]";
                var storageId = Id(dto.Id, path, at, seenStorages, errors);
                var archetypeId = Required(dto.Archetype, path, $"{at}.archetype", errors);
                var archetype = archetypeId is null
                    ? null
                    : catalog.Storage(new StorageArchetypeId(archetypeId));

                if (archetypeId is not null && archetype is null)
                {
                    errors.Add(new ContentError(
                        path, $"{at}.archetype", $"no storage archetype '{archetypeId}'."));
                }

                var initial = new List<ItemAmount>();
                for (var j = 0; j < (dto.Initial?.Count ?? 0); j++)
                {
                    var stock = Amount(dto.Initial![j], path, $"{at}.initial[{j}]", null, errors);
                    if (stock is not { } value)
                    {
                        continue;
                    }

                    var item = catalog.Item(value.Item);
                    if (item is null)
                    {
                        errors.Add(new ContentError(
                            path, $"{at}.initial[{j}].item", $"no item '{value.Item}'."));
                    }
                    else if (item.Bot)
                    {
                        // Stock says how many and never which, so a bot opened with by its stock would have no fittings.
                        errors.Add(new ContentError(
                            path, $"{at}.initial[{j}].item", $"'{value.Item}' is a bot; a bot aboard from the start is an entry in 'bots'."));
                        continue;
                    }
                    else if (archetype is not null)
                    {
                        // The same arithmetic the engine uses, met where a content author can act on it.
                        var room = item.HoldCapacity * archetype.CapacityPermille
                            / StorageArchetype.FullHold;
                        if (value.Quantity > room)
                        {
                            errors.Add(new ContentError(
                                path,
                                $"{at}.initial[{j}]",
                                $"starts with {value.Quantity} {value.Item} but holds at most {room}."));
                        }
                    }

                    initial.Add(value);
                }

                if (storageId is null || archetype is null)
                {
                    continue;
                }

                var placed = Placement(dto.Placement, path, $"{at}.placement", errors);
                var storage = new ScenarioStorage(
                    new StorageId(storageId), archetype.Id, dto.NameOverride, initial, placed);

                _storages.Add(storage);
                _storageIds.Add(storage.Id);
            }
        }

        private void Facilities()
        {
            for (var i = 0; i < (file.Facilities?.Count ?? 0); i++)
            {
                var dto = file.Facilities![i];
                var at = $"facilities[{i}]";
                var facilityId = Id(dto.Id, path, at, _seenExecutors, errors);
                var archetypeId = Required(dto.Archetype, path, $"{at}.archetype", errors);
                var archetype = archetypeId is null
                    ? null
                    : catalog.Facility(new FacilityArchetypeId(archetypeId));

                if (archetypeId is not null && archetype is null)
                {
                    errors.Add(new ContentError(
                        path, $"{at}.archetype", $"no facility archetype '{archetypeId}'."));
                }

                var local = Required(dto.LocalStorage, path, $"{at}.localStorage", errors);
                if (local is not null && !_storageIds.Contains(new StorageId(local)))
                {
                    errors.Add(new ContentError(
                        path, $"{at}.localStorage", $"no storage '{local}' in this scenario."));
                    local = null;
                }

                var hangar = Hangar(dto, archetype, at);
                var initialSchematic = InitialSchematic(dto, archetype, at);
                var built = Flag(dto.BuiltAtStart, path, $"{at}.builtAtStart", errors);
                var placed = Placement(dto.Placement, path, $"{at}.placement", errors);
                if (dto.Placement is null)
                {
                    errors.Add(new ContentError(
                        path, $"{at}.placement", "a facility has a card, so it needs a cell."));
                }

                if (facilityId is null || archetype is null || local is null || built is null
                    || placed is null)
                {
                    continue;
                }

                var facility = new ScenarioFacility(
                    new ExecutorId(facilityId), archetype.Id, dto.NameOverride, new StorageId(local),
                    initialSchematic, built.Value, placed)
                {
                    Hangar = hangar,
                };

                _facilities.Add(facility);
                _facilityArchetypes[facility.Id] = archetype;
                _buffers.Add(facility.LocalStorage);
            }
        }

        private StorageId? Hangar(ScenarioFacilityDto dto, FacilityArchetype? archetype, string at)
        {
            // A mission dock draws its bots from a hangar and no other facility has one. Required
            // of a dock, so a pad with nobody to send is met here and not at its first launch.
            StorageId? hangar = null;
            if (archetype is { Type: FacilityType.MissionDock })
            {
                var named = Required(dto.Hangar, path, $"{at}.hangar", errors);
                if (named is not null && !_storageIds.Contains(new StorageId(named)))
                {
                    errors.Add(new ContentError(
                        path, $"{at}.hangar", $"no storage '{named}' in this scenario."));
                }
                else if (named is not null)
                {
                    hangar = new StorageId(named);
                    _hangars.Add((at, hangar.Value));
                }
            }
            else if (dto.Hangar is not null && archetype is not null)
            {
                errors.Add(new ContentError(
                    path, $"{at}.hangar", "only a mission_dock has a hangar."));
            }

            return hangar;
        }

        private SchematicId? InitialSchematic(ScenarioFacilityDto dto, FacilityArchetype? archetype, string at)
        {
            SchematicId? initialSchematic = null;
            if (dto.InitialSchematic is { } schematicId)
            {
                if (!catalog.Schematics.TryGet(new SchematicId(schematicId), out var schematic))
                {
                    errors.Add(new ContentError(
                        path, $"{at}.initialSchematic", $"no schematic '{schematicId}'."));
                }
                else
                {
                    if (archetype is not null && schematic.RequiredFacilityType != archetype.Type)
                    {
                        errors.Add(new ContentError(
                            path,
                            $"{at}.initialSchematic",
                            $"'{schematicId}' needs a {schematic.RequiredFacilityType} and " +
                            $"'{archetype.Id}' is a {archetype.Type}."));
                    }

                    initialSchematic = schematic.Id;
                }
            }

            return initialSchematic;
        }

        /// <summary>No hangar is also a facility's own storage, and no storage is left without a card to be drawn on.</summary>
        private void CheckStoragesHaveOnePlace()
        {
            // The hangar is a storage of its own, placed, and nothing a facility works. One that is a
            // facility's local storage would be a buffer with a crew in it.
            foreach (var (at, storage) in _hangars)
            {
                if (_buffers.Contains(storage))
                {
                    errors.Add(new ContentError(
                        path, $"{at}.hangar",
                        $"'{storage}' is a facility's local storage, and a hangar is a storage of its own."));
                }
            }

            // A storage with no cell of its own must be drawn inside some facility's card. One that is
            // neither placed nor claimed would be dropped from the graph silently, which is the failure
            // BaseGraphNodes returns nothing for rather than guessing at.
            foreach (var storage in _storages)
            {
                if (storage.Placement is null && !_buffers.Contains(storage.Id))
                {
                    errors.Add(new ContentError(
                        path,
                        $"storages[{_storages.IndexOf(storage)}].placement",
                        $"'{storage.Id}' has no cell and is no facility's local storage, so nothing " +
                        "would draw it."));
                }
            }
        }

        private NodePlacement? Power()
        {
            var power = Placement(file.Power, path, "power", errors);
            if (file.Power is null)
            {
                errors.Add(new ContentError(
                    path, "power", "the power core has a card, so it needs a cell."));
            }

            return power;
        }

        /// <summary>
        /// The vessel's computer, or null when the scenario has none or the entry was refused.
        /// </summary>
        private ScenarioComputing? Computing()
        {
            if (file.Computing is not { } dto)
            {
                return null;
            }

            var placement = Placement(
                new PlacementDto { Column = dto.Column, Row = dto.Row, Badge = dto.Badge }, path, "computing", errors);
            var named = Required(dto.Model, path, "computing.model", errors);
            var model = named is null ? null : catalog.Computer(new ComputerId(named));
            if (named is not null && model is null)
            {
                errors.Add(new ContentError(path, "computing.model", $"no computer '{named}'."));
            }

            return placement is null || model is null ? null : new ScenarioComputing(placement, model.Id);
        }

        /// <summary>No two cards share a cell.</summary>
        private void CheckCells(NodePlacement? power, NodePlacement? computing)
        {
            var cells = new Dictionary<(int Column, int Row), string>();
            if (power is not null)
            {
                Occupy(cells, power, "power", path, errors);
            }

            if (computing is not null)
            {
                Occupy(cells, computing, "computing", path, errors);
            }

            foreach (var facility in _facilities)
            {
                Occupy(cells, facility.Placement, facility.Id.Value, path, errors);
            }

            foreach (var storage in _storages)
            {
                if (storage.Placement is { } placement)
                {
                    Occupy(cells, placement, storage.Id.Value, path, errors);
                }
            }
        }

        private void Routes()
        {
            for (var i = 0; i < (file.Routes?.Count ?? 0); i++)
            {
                var dto = file.Routes![i];
                var at = $"routes[{i}]";
                var routeId = Id(dto.Id, path, at, _seenExecutors, errors);
                var archetypeId = Required(dto.Archetype, path, $"{at}.archetype", errors);
                var archetype = archetypeId is null
                    ? null
                    : catalog.Transport(new TransportArchetypeId(archetypeId));

                if (archetypeId is not null && archetype is null)
                {
                    errors.Add(new ContentError(
                        path, $"{at}.archetype", $"no transport archetype '{archetypeId}'."));
                }

                var from = Endpoint(dto.From, path, $"{at}.from", _storageIds, errors);
                var to = Endpoint(dto.To, path, $"{at}.to", _storageIds, errors);
                if (from is not null && from == to)
                {
                    errors.Add(new ContentError(
                        path, at, $"runs from '{from}' to itself, which would move nothing."));
                }

                var built = Flag(dto.BuiltAtStart, path, $"{at}.builtAtStart", errors);

                // Absent is one tick, the shortest a belt can be. Zero is not a shorter belt, it is a
                // line with nowhere to put anything, so it is rejected the way a line that moves
                // nothing per tick is.
                var length = dto.LengthTicks ?? 1;
                if (length < 1)
                {
                    errors.Add(new ContentError(
                        path, $"{at}.lengthTicks", $"is {length}; a line has to be at least one tick long."));
                    continue;
                }

                if (routeId is null || archetype is null || from is null || to is null || built is null)
                {
                    continue;
                }

                _routes.Add(new ScenarioRoute(
                    new ExecutorId(routeId), archetype.Id, dto.NameOverride, from.Value, to.Value,
                    length, built.Value));

                if (Card(from.Value, _storages, _facilities) is { } one &&
                    Card(to.Value, _storages, _facilities) is { } other &&
                    Misses(one, other) is var (narrow, wide))
                {
                    errors.Add(new ContentError(
                        path,
                        at,
                        $"'{routeId}' joins '{narrow.Owner}' at column {narrow.Cell.Column} to " +
                        $"'{wide.Owner}', which spans columns {wide.Cell.Column} to " +
                        $"{wide.Cell.Column + wide.Cell.Span - 1}."));
                }
            }
        }

        private void CheckClamps()
        {
            // A docking clamp is drawn from a dock's card to its hangar's, so it is held to the same
            // rule as a line: the pad added without lengthening the hangar is refused here, not drawn
            // with its clamp running sideways under its neighbours.
            foreach (var facility in _facilities)
            {
                if (facility.Hangar is { } dock &&
                    Card(dock, _storages, _facilities) is { } hangarCard &&
                    Misses((facility.Id.Value, facility.Placement), hangarCard) is var (narrow, wide))
                {
                    errors.Add(new ContentError(
                        path,
                        $"{_hangars.First(h => h.Storage == dock).At}.hangar",
                        $"'{narrow.Owner}' at column {narrow.Cell.Column} docks to '{wide.Owner}', " +
                        $"which spans columns {wide.Cell.Column} to {wide.Cell.Column + wide.Cell.Span - 1}."));
                }
            }
        }

        private List<PowerSinkDefinition> Sinks()
        {
            var sinks = new List<PowerSinkDefinition>();
            for (var i = 0; i < (file.Sinks?.Count ?? 0); i++)
            {
                var sinkId = new PowerSinkId(file.Sinks![i]);
                PowerSinkDefinition? sink = null;
                foreach (var candidate in catalog.Sinks)
                {
                    if (candidate.Id == sinkId)
                    {
                        sink = candidate;
                        break;
                    }
                }

                if (sink is null)
                {
                    errors.Add(new ContentError(path, $"sinks[{i}]", $"no power sink '{sinkId}'."));
                    continue;
                }

                sinks.Add(sink);
            }

            return sinks;
        }

        private void CheckEnergy(long? capacity, List<PowerSinkDefinition> sinks, ScenarioComputing? computing)
        {
            // Two sums, because a scenario authors two vessels: the one it opens with and the one it
            // can reach. Unbuilt slots draw nothing until they are commissioned, so the opening sum
            // skips them; the authored sum counts every slot and line the campaign will ever be able to
            // build. A campaign that authors more than it can ever power is a content mistake an author
            // can fix here, not a brownout a player discovers hours in with no way back.
            //
            // The computer is counted with every micro-core busy (micro-cores spec, Decision 5): its draw is paid before any run's
            // and grows with the work, so a vessel that fits only an idle one would lose its power to being used.
            var standing = sinks.Sum(s => s.PowerDraw);
            if (computing is not null && catalog.Computer(computing.Model) is { } computer)
            {
                standing += computer.DrawAt(computer.Capacity);
            }

            var authored = standing;

            foreach (var facility in _facilities)
            {
                var draw = _facilityArchetypes[facility.Id].StandingPowerDraw;
                authored += draw;
                if (facility.BuiltAtStart)
                {
                    standing += draw;
                }
            }

            foreach (var route in _routes)
            {
                var draw = catalog.Transport(route.Archetype)!.StandingPowerDraw;
                authored += draw;
                if (route.BuiltAtStart)
                {
                    standing += draw;
                }
            }

            if (capacity is { } limit)
            {
                if (standing > limit)
                {
                    errors.Add(new ContentError(
                        path,
                        "energyCapacity",
                        $"standing draw is {standing} against a capacity of {limit}. Sinks and idle " +
                        "executors must fit within capacity."));
                }
                else if (authored > limit)
                {
                    // Reported only when the opening draw fits, so an author reads one error about the
                    // vessel they wrote rather than two about the same overdraw.
                    errors.Add(new ContentError(
                        path,
                        "energyCapacity",
                        $"standing draw is {standing} at the opening but {authored} with every " +
                        $"authored facility and route built, against a capacity of {limit}. A campaign " +
                        "may not author more than it can power."));
                }
            }
        }

        private List<SchematicId> Unlocked()
        {
            var unlocked = new List<SchematicId>();
            for (var i = 0; i < (file.UnlockedSchematics?.Count ?? 0); i++)
            {
                var schematicId = new SchematicId(file.UnlockedSchematics![i]);
                if (!catalog.Schematics.TryGet(schematicId, out _))
                {
                    errors.Add(new ContentError(
                        path, $"unlockedSchematics[{i}]", $"no schematic '{schematicId}'."));
                    continue;
                }

                unlocked.Add(schematicId);
            }

            return unlocked;
        }

        private void Transfers()
        {
            for (var i = 0; i < (file.InitialTransfers?.Count ?? 0); i++)
            {
                var dto = file.InitialTransfers![i];
                var at = $"initialTransfers[{i}]";
                var itemId = Required(dto.Item, path, $"{at}.item", errors);
                var executorId = Required(dto.Executor, path, $"{at}.executor", errors);
                var from = Endpoint(dto.From, path, $"{at}.from", _storageIds, errors);
                var to = Endpoint(dto.To, path, $"{at}.to", _storageIds, errors);

                if (dto.Quantity is { } quantity && quantity <= 0)
                {
                    errors.Add(new ContentError(
                        path,
                        $"{at}.quantity",
                        "a transfer must move at least one unit. Omit it for a standing order."));
                }

                if (itemId is not null && catalog.Item(new ItemId(itemId)) is null)
                {
                    errors.Add(new ContentError(path, $"{at}.item", $"no item '{itemId}'."));
                    itemId = null;
                }

                ScenarioRoute? route = null;
                if (executorId is not null)
                {
                    foreach (var candidate in _routes)
                    {
                        if (candidate.Id.Value == executorId)
                        {
                            route = candidate;
                            break;
                        }
                    }

                    if (route is null)
                    {
                        errors.Add(new ContentError(
                            path, $"{at}.executor", $"no transport line '{executorId}' in this scenario."));
                    }
                    else if (!route.BuiltAtStart)
                    {
                        errors.Add(new ContentError(
                            path,
                            $"{at}.executor",
                            $"'{executorId}' is unbuilt. A scenario may not queue a transfer on a " +
                            "line that has not been built."));
                    }
                    else if (from is not null && to is not null
                        && (route.From != from || route.To != to))
                    {
                        // A line runs a fixed route, so a transfer it could never make would sit in a
                        // queue no line aboard can serve — which reads as a stalled vessel rather than
                        // as the authoring mistake it is.
                        errors.Add(new ContentError(
                            path,
                            at,
                            $"'{executorId}' runs '{route.From}' to '{route.To}', not '{from}' to '{to}'."));
                    }
                }

                if (itemId is null || executorId is null || from is null || to is null || route is null)
                {
                    continue;
                }

                _transfers.Add(new ScenarioTransfer(
                    new ItemId(itemId), dto.Quantity, from.Value, to.Value, new ExecutorId(executorId)));
            }
        }

        private StorageId? Hold()
        {
            var hold = Required(file.Hold, path, "hold", errors);
            if (hold is not null && !_storageIds.Contains(new StorageId(hold)))
            {
                errors.Add(new ContentError(
                    path,
                    "hold",
                    $"'{hold}' is not one of this scenario's storages. The hold is the storage every " +
                    "plan routes material through, so it has to be one this vessel has."));
                return null;
            }

            return hold is null ? null : new StorageId(hold);
        }

        /// <summary>Every commandable facility is joined to the hold both ways, and the hold is nobody's hangar.</summary>
        private void CheckReach(StorageId hold)
        {
            foreach (var (at, storage) in _hangars)
            {
                if (storage == hold)
                {
                    errors.Add(new ContentError(
                        path, $"{at}.hangar",
                        $"'{storage}' is the hold, and a hangar is a storage of its own: the hold takes no bot."));
                }
            }

            for (var i = 0; i < _facilities.Count; i++)
            {
                var facility = _facilities[i];
                var archetype = _facilityArchetypes[facility.Id];
                if (!archetype.Commandable)
                {
                    continue;
                }

                var local = facility.LocalStorage;
                var hasFeed = false;
                var hasReturn = false;
                foreach (var route in _routes)
                {
                    if (!route.BuiltAtStart)
                    {
                        continue;
                    }

                    if (route.From == hold && route.To == local)
                    {
                        hasFeed = true;
                    }

                    if (route.From == local && route.To == hold)
                    {
                        hasReturn = true;
                    }
                }

                if (!hasFeed || !hasReturn)
                {
                    // Without both legs the planner reports "no line" at runtime for work that was
                    // authored as reachable. Catching it here makes that a content error.
                    var missing = !hasFeed && !hasReturn
                        ? $"a built route from '{hold}' to '{local}' and a built route back"
                        : !hasFeed
                            ? $"a built route from '{hold}' to '{local}'"
                            : $"a built route from '{local}' to '{hold}'";
                    errors.Add(new ContentError(
                        path,
                        $"facilities[{i}]",
                        $"'{facility.Id}' is commandable and needs {missing}."));
                }
            }
        }

        /// <summary>
        /// The bots the vessel opens with. Each names a hangar a dock draws from, its frame, and what is fitted: a purpose's
        /// basic set or its own fittings, one and not both, since two would leave open which the bot has. A build is held to
        /// the rule the player's are, and each frame's bots to what their hangar holds.
        /// </summary>
        private void Bots()
        {
            for (var i = 0; i < (file.Bots?.Count ?? 0); i++)
            {
                var dto = file.Bots![i];
                var at = $"bots[{i}]";
                var named = Required(dto.Hangar, path, $"{at}.hangar", errors);
                if (named is not null && _hangars.All(h => h.Storage.Value != named))
                {
                    errors.Add(new ContentError(path, $"{at}.hangar", $"'{named}' is no dock's hangar in this scenario."));
                    named = null;
                }

                var frame = Required(dto.Frame, path, $"{at}.frame", errors);
                if (frame is not null && catalog.Item(new ItemId(frame)) is not { Bot: true })
                {
                    errors.Add(new ContentError(path, $"{at}.frame", $"'{frame}' is no frame; a frame is a bot in items.json."));
                    frame = null;
                }

                if (dto.Purpose is null == dto.Fittings is null)
                {
                    errors.Add(new ContentError(path, at, "needs a 'purpose', whose basic set it takes, or its 'fittings', and not both."));
                    continue;
                }

                if (frame is null || BuildOf(dto, new ItemId(frame), at) is not { } build || named is null)
                {
                    continue;
                }

                _bots.Add(new ScenarioBot(new StorageId(named), build));
                CheckHangarHolds(_bots[^1], at);
            }
        }

        private BotBuild? BuildOf(ScenarioBotDto dto, ItemId frame, string at)
        {
            if (dto.Purpose is { } wanted)
            {
                var purpose = catalog.Purpose(new PurposeId(wanted));
                if (purpose?.BasicSet(frame) is { } set)
                {
                    return set;
                }

                errors.Add(new ContentError(path, $"{at}.purpose", purpose is null
                    ? $"no purpose '{wanted}'."
                    : $"'{wanted}' has no basic set for '{frame}'."));
                return null;
            }

            var before = errors.Count;
            var build = BotBuilds.Empty(catalog, frame);
            var filled = new HashSet<string>();
            foreach (var (socket, fitting) in dto.Fittings!)
            {
                var one = $"{at}.fittings.{socket}";
                if (Required(fitting, path, one, errors) is { } id)
                {
                    build = Fit(build, socket, id, filled, catalog.Fittings, path, one, one, errors);
                }
            }

            CheckBuild(build, before, catalog.Items, catalog.Fittings, path, $"{at}.fittings", errors);
            return errors.Count == before ? build : null;
        }

        /// <summary>Reported once, at the first bot too many: the ones after it are the same mistake.</summary>
        private void CheckHangarHolds(ScenarioBot bot, string at)
        {
            if (_storages.FirstOrDefault(s => s.Id == bot.Hangar) is not { } hangar)
            {
                // Refused for its own archetype, so there is no size to hold the bots to.
                return;
            }

            var archetype = catalog.Storage(hangar.Archetype)!;
            var places = catalog.Item(bot.Build.Frame)!.HoldCapacity * archetype.CapacityPermille / StorageArchetype.FullHold / Units.MilliPerUnit;
            if (_bots.Count(b => b.Hangar == bot.Hangar) == places + 1)
            {
                errors.Add(new ContentError(path, at, $"'{bot.Hangar}' holds at most {places} bots."));
            }
        }

        private void CheckAcceptance()
        {
            // A scenario may not open with a bot somewhere that will never accept it, or anything else
            // in a hangar, or queue one there (launch holoscreen Decision 2). Checked by the same
            // derived rule the engine enforces, so a hangar stocked with ore is met here.
            var acceptance = ItemAcceptance.For(
                catalog, _facilities.Select(f => (f.LocalStorage, _facilityArchetypes[f.Id].Type, f.Hangar)));
            for (var i = 0; i < _storages.Count; i++)
            {
                foreach (var stock in _storages[i].Initial)
                {
                    if (!acceptance.Accepts(_storages[i].Id, stock.Item))
                    {
                        errors.Add(new ContentError(
                            path, $"storages[{i}].initial", acceptance.Refusal(stock.Item, _storages[i].Id)));
                    }
                }
            }

            for (var i = 0; i < _transfers.Count; i++)
            {
                if (!acceptance.Accepts(_transfers[i].To, _transfers[i].Item))
                {
                    errors.Add(new ContentError(
                        path, $"initialTransfers[{i}]", acceptance.Refusal(_transfers[i].Item, _transfers[i].To)));
                }
            }
        }
    }
}
