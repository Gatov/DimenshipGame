using Dimenship.Core.Content.Json;
using Dimenship.Core.Simulation;

namespace Dimenship.Core.Content;

public sealed partial class JsonContentSource
{
    /// <summary>
    /// Links one scenario that authors a vessel of its own, a section of the file at a time. A class and not a method,
    /// because the sections share what they collect: a value added to a vessel then has one section to go in.
    /// </summary>
    private sealed class VesselLink(ContentCatalog catalog, ScenarioFile file, ContentFields read)
    {
        private readonly List<ScenarioStorage> _storages = new();
        private readonly List<ScenarioFacility> _facilities = new();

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
            var before = read.Faults;
            var intro = LinkIntro(file.Intro, read);

            var id = read.Id(file.Id, "id", new HashSet<string>());
            var label = read.Required(file.Label, "label");
            var capacity = read.Positive(file.EnergyCapacity, "energyCapacity");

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

            if (read.Faults > before)
            {
                return null;
            }

            return new Scenario(
                id!, label!, capacity!.Value, hold!.Value, _storages, _facilities, _routes, power!,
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
            foreach (var (dto, at) in read.Each(file.Storages, "storages"))
            {
                var storageId = read.Id(dto.Id, at, seenStorages);
                var archetype = read.Known(
                    dto.Archetype, "storage archetype", $"{at}.archetype", name => catalog.Storage(new StorageArchetypeId(name)));
                var initial = new List<ItemAmount>();
                foreach (var (written, where) in read.Each(dto.Initial, $"{at}.initial"))
                {
                    if (read.Amount(written, where, null) is not { } value)
                    {
                        continue;
                    }

                    var item = catalog.Item(value.Item);
                    if (item is null)
                    {
                        read.Refuse($"{where}.item", $"no item '{value.Item}'.");
                    }
                    else if (item.Bot)
                    {
                        // Stock says how many and never which, so a bot opened with by its stock would have no fittings.
                        read.Refuse($"{where}.item", $"'{value.Item}' is a bot; a bot aboard from the start is an entry in 'bots'.");
                        continue;
                    }
                    else if (archetype is not null)
                    {
                        // The same arithmetic the engine uses, met where a content author can act on it.
                        var room = item.HoldCapacity * archetype.CapacityPermille / StorageArchetype.FullHold;
                        if (value.Quantity > room)
                        {
                            read.Refuse(where, $"starts with {value.Quantity} {value.Item} but holds at most {room}.");
                        }
                    }

                    initial.Add(value);
                }

                if (storageId is null || archetype is null)
                {
                    continue;
                }

                var placed = Placement(dto.Placement, $"{at}.placement");
                _storages.Add(new ScenarioStorage(
                    new StorageId(storageId), archetype.Id, dto.NameOverride, initial, placed));
            }
        }

        private void Facilities()
        {
            foreach (var (dto, at) in read.Each(file.Facilities, "facilities"))
            {
                var facilityId = read.Id(dto.Id, at, _seenExecutors);
                var archetype = read.Known(
                    dto.Archetype, "facility archetype", $"{at}.archetype", name => catalog.Facility(new FacilityArchetypeId(name)));
                var local = Endpoint(dto.LocalStorage, $"{at}.localStorage");
                var hangar = Hangar(dto, archetype, at);
                var initialSchematic = InitialSchematic(dto, archetype, at);
                var built = read.Required(dto.BuiltAtStart, $"{at}.builtAtStart");
                var placed = Placement(dto.Placement, $"{at}.placement");
                if (dto.Placement is null)
                {
                    read.Refuse($"{at}.placement", "a facility has a card, so it needs a cell.");
                }

                if (facilityId is null || archetype is null || local is null || built is null
                    || placed is null)
                {
                    continue;
                }

                _facilities.Add(new ScenarioFacility(
                    new ExecutorId(facilityId), archetype.Id, dto.NameOverride, local.Value,
                    initialSchematic, built.Value, placed)
                {
                    Hangar = hangar,
                });
            }
        }

        private FacilityArchetype ArchetypeOf(ScenarioFacility facility) => catalog.Facility(facility.Archetype)!;

        /// <summary>Whether some facility works the storage, which is then drawn inside its card.</summary>
        private bool IsBuffer(StorageId storage) => _facilities.Any(f => f.LocalStorage == storage);

        private StorageId? Hangar(ScenarioFacilityDto dto, FacilityArchetype? archetype, string at)
        {
            // A mission dock draws its bots from a hangar and no other facility has one. Required
            // of a dock, so a pad with nobody to send is met here and not at its first launch.
            if (archetype is { Type: FacilityType.MissionDock })
            {
                var hangar = Endpoint(dto.Hangar, $"{at}.hangar");
                if (hangar is { } named)
                {
                    _hangars.Add((at, named));
                }

                return hangar;
            }

            if (dto.Hangar is not null && archetype is not null)
            {
                read.Refuse($"{at}.hangar", "only a mission_dock has a hangar.");
            }

            return null;
        }

        private SchematicId? InitialSchematic(ScenarioFacilityDto dto, FacilityArchetype? archetype, string at)
        {
            if (dto.InitialSchematic is not { } schematicId)
            {
                return null;
            }

            if (!catalog.Schematics.TryGet(new SchematicId(schematicId), out var schematic))
            {
                read.Refuse($"{at}.initialSchematic", $"no schematic '{schematicId}'.");
                return null;
            }

            if (archetype is not null && schematic.RequiredFacilityType != archetype.Type)
            {
                read.Refuse(
                    $"{at}.initialSchematic",
                    $"'{schematicId}' needs a {schematic.RequiredFacilityType} and " +
                    $"'{archetype.Id}' is a {archetype.Type}.");
            }

            return schematic.Id;
        }

        /// <summary>No hangar is also a facility's own storage, and no storage is left without a card to be drawn on.</summary>
        private void CheckStoragesHaveOnePlace()
        {
            // The hangar is a storage of its own, placed, and nothing a facility works. One that is a
            // facility's local storage would be a buffer with a crew in it.
            foreach (var (at, storage) in _hangars)
            {
                if (IsBuffer(storage))
                {
                    read.Refuse($"{at}.hangar", $"'{storage}' is a facility's local storage, and a hangar is a storage of its own.");
                }
            }

            // A storage with no cell of its own must be drawn inside some facility's card. One that is
            // neither placed nor claimed would be dropped from the graph silently, which is the failure
            // BaseGraphNodes returns nothing for rather than guessing at.
            foreach (var (storage, at) in read.Each(_storages, "storages"))
            {
                if (storage.Placement is null && !IsBuffer(storage.Id))
                {
                    read.Refuse(
                        $"{at}.placement",
                        $"'{storage.Id}' has no cell and is no facility's local storage, so nothing " +
                        "would draw it.");
                }
            }
        }

        private NodePlacement? Power()
        {
            var power = Placement(file.Power, "power");
            if (file.Power is null)
            {
                read.Refuse("power", "the power core has a card, so it needs a cell.");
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

            var placement = Placement(new PlacementDto { Column = dto.Column, Row = dto.Row, Badge = dto.Badge }, "computing");
            var model = read.Known(dto.Model, "computer", "computing.model", name => catalog.Computer(new ComputerId(name)));
            return placement is null || model is null ? null : new ScenarioComputing(placement, model.Id);
        }

        /// <summary>A card's cell, or null when there is none or it was refused.</summary>
        private NodePlacement? Placement(PlacementDto? dto, string at)
        {
            if (dto is null)
            {
                return null;
            }

            var badge = read.Required(dto.Badge, $"{at}.badge");
            var column = read.Required(dto.Column, $"{at}.column");
            var row = read.Required(dto.Row, $"{at}.row");

            // Absent is one column, which is every card but a hub. Below one is no card at all.
            var span = dto.Span ?? 1;
            if (span < 1)
            {
                read.Refuse($"{at}.span", "a span is at least one column.");
            }

            return badge is null || column is null || row is null || span < 1
                ? null
                : new NodePlacement(column.Value, row.Value, badge, span);
        }

        /// <summary>No two cards share a cell.</summary>
        private void CheckCells(NodePlacement? power, NodePlacement? computing)
        {
            var cells = new Dictionary<(int Column, int Row), string>();
            Occupy(power, "power");
            Occupy(computing, "computing");
            foreach (var facility in _facilities)
            {
                Occupy(facility.Placement, facility.Id.Value);
            }

            foreach (var storage in _storages)
            {
                Occupy(storage.Placement, storage.Id.Value);
            }

            void Occupy(NodePlacement? placement, string owner)
            {
                if (placement is null)
                {
                    return;
                }

                // Every column the card covers, so a spanning card and one standing in its third column
                // are reported as the overlap they are, by the column they share.
                for (var column = placement.Column; column < placement.Column + placement.Span; column++)
                {
                    if (cells.TryGetValue((column, placement.Row), out var taken))
                    {
                        read.Refuse("placement", $"'{owner}' and '{taken}' both sit at column {column}, row {placement.Row}.");
                        return;
                    }
                }

                for (var column = placement.Column; column < placement.Column + placement.Span; column++)
                {
                    cells[(column, placement.Row)] = owner;
                }
            }
        }

        private void Routes()
        {
            foreach (var (dto, at) in read.Each(file.Routes, "routes"))
            {
                var routeId = read.Id(dto.Id, at, _seenExecutors);
                var archetype = read.Known(
                    dto.Archetype, "transport archetype", $"{at}.archetype", name => catalog.Transport(new TransportArchetypeId(name)));
                var from = Endpoint(dto.From, $"{at}.from");
                var to = Endpoint(dto.To, $"{at}.to");
                if (from is not null && from == to)
                {
                    read.Refuse(at, $"runs from '{from}' to itself, which would move nothing.");
                }

                var built = read.Required(dto.BuiltAtStart, $"{at}.builtAtStart");

                // Absent is one tick, the shortest a belt can be. Zero is not a shorter belt, it is a
                // line with nowhere to put anything, so it is rejected the way a line that moves
                // nothing per tick is.
                var length = dto.LengthTicks ?? 1;
                if (length < 1)
                {
                    read.Refuse($"{at}.lengthTicks", $"is {length}; a line has to be at least one tick long.");
                    continue;
                }

                if (routeId is null || archetype is null || from is null || to is null || built is null)
                {
                    continue;
                }

                _routes.Add(new ScenarioRoute(
                    new ExecutorId(routeId), archetype.Id, dto.NameOverride, from.Value, to.Value,
                    length, built.Value));

                if (Card(from.Value) is { } one &&
                    Card(to.Value) is { } other &&
                    Misses(one, other) is var (narrow, wide))
                {
                    read.Refuse(
                        at,
                        $"'{routeId}' joins '{narrow.Owner}' at column {narrow.Cell.Column} to " +
                        $"'{wide.Owner}', which spans columns {wide.Cell.Column} to " +
                        $"{wide.Cell.Column + wide.Cell.Span - 1}.");
                }
            }
        }

        /// <summary>A storage of this scenario that a field names.</summary>
        private StorageId? Endpoint(string? value, string at) =>
            read.Known(value, "storage", at, name => _storages.FirstOrDefault(s => s.Id.Value == name), " in this scenario")?.Id;

        /// <summary>
        /// The card a storage is drawn on, and whose it is: its own if it is placed, else the card of
        /// the facility that works it, which is the rule <see cref="Presentation.BaseGraphNodes"/> draws by. Null
        /// for a storage nothing draws, which is reported where it is found and not again here.
        /// </summary>
        private (string Owner, NodePlacement Cell)? Card(StorageId storage)
        {
            if (_storages.FirstOrDefault(s => s.Id == storage)?.Placement is { } placement)
            {
                return (storage.Value, placement);
            }

            return _facilities.FirstOrDefault(f => f.LocalStorage == storage) is { } facility
                ? (facility.Id.Value, facility.Placement)
                : null;
        }

        /// <summary>
        /// Whether one of two joined cards stands against the other, a spanning one, outside its span,
        /// and which is which. Two cards in neighbouring rows, exactly one of them spanning, are joined
        /// by a straight stub from the narrow card's own column, so that column has to be one the wide
        /// card covers; outside it there is no stub to draw and the line would run sideways along the
        /// card it is meant to drop onto. Cards in one row, or two rows and more apart, are the
        /// router's to take round whatever stands between and are not this rule's business, and nor are two spanning
        /// cards, which no shipped layout joins.
        /// </summary>
        private static ((string Owner, NodePlacement Cell) Narrow, (string Owner, NodePlacement Cell) Wide)? Misses(
            (string Owner, NodePlacement Cell) one, (string Owner, NodePlacement Cell) other)
        {
            if (Math.Abs(one.Cell.Row - other.Cell.Row) != 1 || (one.Cell.Span > 1) == (other.Cell.Span > 1))
            {
                return null;
            }

            var (narrow, wide) = one.Cell.Span > 1 ? (other, one) : (one, other);
            var inside = narrow.Cell.Column >= wide.Cell.Column &&
                         narrow.Cell.Column < wide.Cell.Column + wide.Cell.Span;

            return inside ? null : (narrow, wide);
        }

        private void CheckClamps()
        {
            // A docking clamp is drawn from a dock's card to its hangar's, so it is held to the same
            // rule as a line: the pad added without lengthening the hangar is refused here, not drawn
            // with its clamp running sideways under its neighbours.
            foreach (var facility in _facilities)
            {
                if (facility.Hangar is { } dock &&
                    Card(dock) is { } hangarCard &&
                    Misses((facility.Id.Value, facility.Placement), hangarCard) is var (narrow, wide))
                {
                    read.Refuse(
                        $"{_hangars.First(h => h.Storage == dock).At}.hangar",
                        $"'{narrow.Owner}' at column {narrow.Cell.Column} docks to '{wide.Owner}', " +
                        $"which spans columns {wide.Cell.Column} to {wide.Cell.Column + wide.Cell.Span - 1}.");
                }
            }
        }

        private List<PowerSinkDefinition> Sinks()
        {
            var sinks = new List<PowerSinkDefinition>();
            foreach (var (name, at) in read.Each(file.Sinks, "sinks"))
            {
                if (catalog.Sinks.FirstOrDefault(s => s.Id.Value == name) is { } sink)
                {
                    sinks.Add(sink);
                }
                else
                {
                    read.Refuse(at, $"no power sink '{name}'.");
                }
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
                var draw = ArchetypeOf(facility).StandingPowerDraw;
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
                    read.Refuse(
                        "energyCapacity",
                        $"standing draw is {standing} against a capacity of {limit}. Sinks and idle " +
                        "executors must fit within capacity.");
                }
                else if (authored > limit)
                {
                    // Reported only when the opening draw fits, so an author reads one error about the
                    // vessel they wrote rather than two about the same overdraw.
                    read.Refuse(
                        "energyCapacity",
                        $"standing draw is {standing} at the opening but {authored} with every " +
                        $"authored facility and route built, against a capacity of {limit}. A campaign " +
                        "may not author more than it can power.");
                }
            }
        }

        private List<SchematicId> Unlocked()
        {
            var unlocked = new List<SchematicId>();
            foreach (var (name, at) in read.Each(file.UnlockedSchematics, "unlockedSchematics"))
            {
                var schematicId = new SchematicId(name);
                if (catalog.Schematics.TryGet(schematicId, out _))
                {
                    unlocked.Add(schematicId);
                }
                else
                {
                    read.Refuse(at, $"no schematic '{name}'.");
                }
            }

            return unlocked;
        }

        private void Transfers()
        {
            foreach (var (dto, at) in read.Each(file.InitialTransfers, "initialTransfers"))
            {
                var itemId = read.Required(dto.Item, $"{at}.item");
                var executorId = read.Required(dto.Executor, $"{at}.executor");
                var from = Endpoint(dto.From, $"{at}.from");
                var to = Endpoint(dto.To, $"{at}.to");

                if (dto.Quantity is { } quantity && quantity <= 0)
                {
                    read.Refuse($"{at}.quantity", "a transfer must move at least one unit. Omit it for a standing order.");
                }

                if (itemId is not null && catalog.Item(new ItemId(itemId)) is null)
                {
                    read.Refuse($"{at}.item", $"no item '{itemId}'.");
                    itemId = null;
                }

                var route = _routes.FirstOrDefault(r => r.Id.Value == executorId);
                if (executorId is not null)
                {
                    if (route is null)
                    {
                        read.Refuse($"{at}.executor", $"no transport line '{executorId}' in this scenario.");
                    }
                    else if (!route.BuiltAtStart)
                    {
                        read.Refuse(
                            $"{at}.executor",
                            $"'{executorId}' is unbuilt. A scenario may not queue a transfer on a " +
                            "line that has not been built.");
                    }
                    else if (from is not null && to is not null
                        && (route.From != from || route.To != to))
                    {
                        // A line runs a fixed route, so a transfer it could never make would sit in a
                        // queue no line aboard can serve — which reads as a stalled vessel rather than
                        // as the authoring mistake it is.
                        read.Refuse(at, $"'{executorId}' runs '{route.From}' to '{route.To}', not '{from}' to '{to}'.");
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
            var hold = read.Required(file.Hold, "hold");
            if (hold is not null && !_storages.Any(s => s.Id.Value == hold))
            {
                read.Refuse(
                    "hold",
                    $"'{hold}' is not one of this scenario's storages. The hold is the storage every " +
                    "plan routes material through, so it has to be one this vessel has.");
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
                    read.Refuse($"{at}.hangar", $"'{storage}' is the hold, and a hangar is a storage of its own: the hold takes no bot.");
                }
            }

            bool Runs(StorageId from, StorageId to) => _routes.Any(r => r.BuiltAtStart && r.From == from && r.To == to);

            foreach (var (facility, at) in read.Each(_facilities, "facilities"))
            {
                if (!ArchetypeOf(facility).Commandable)
                {
                    continue;
                }

                var local = facility.LocalStorage;
                var hasFeed = Runs(hold, local);
                var hasReturn = Runs(local, hold);
                if (!hasFeed || !hasReturn)
                {
                    // Without both legs the planner reports "no line" at runtime for work that was
                    // authored as reachable. Catching it here makes that a content error.
                    var missing = !hasFeed && !hasReturn
                        ? $"a built route from '{hold}' to '{local}' and a built route back"
                        : !hasFeed
                            ? $"a built route from '{hold}' to '{local}'"
                            : $"a built route from '{local}' to '{hold}'";
                    read.Refuse(at, $"'{facility.Id}' is commandable and needs {missing}.");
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
            foreach (var (dto, at) in read.Each(file.Bots, "bots"))
            {
                var named = read.Required(dto.Hangar, $"{at}.hangar");
                if (named is not null && _hangars.All(h => h.Storage.Value != named))
                {
                    read.Refuse($"{at}.hangar", $"'{named}' is no dock's hangar in this scenario.");
                    named = null;
                }

                var frame = read.Required(dto.Frame, $"{at}.frame");
                if (frame is not null && catalog.Item(new ItemId(frame)) is not { Bot: true })
                {
                    read.Refuse($"{at}.frame", $"'{frame}' is no frame; a frame is a bot in items.json.");
                    frame = null;
                }

                if (dto.Purpose is null == dto.Fittings is null)
                {
                    read.Refuse(at, "needs a 'purpose', whose basic set it takes, or its 'fittings', and not both.");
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

                read.Refuse(
                    $"{at}.purpose",
                    purpose is null ? $"no purpose '{wanted}'." : $"'{wanted}' has no basic set for '{frame}'.");
                return null;
            }

            var before = read.Faults;
            var build = BotBuilds.Empty(catalog, frame);
            var filled = new HashSet<string>();
            foreach (var (socket, fitting) in dto.Fittings!)
            {
                var one = $"{at}.fittings.{socket}";
                if (read.Required(fitting, one) is { } id)
                {
                    build = Fit(build, socket, id, filled, catalog.Fittings, one, one, read);
                }
            }

            CheckBuild(build, before, catalog.Items, catalog.Fittings, $"{at}.fittings", read);
            return read.Faults == before ? build : null;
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
                read.Refuse(at, $"'{bot.Hangar}' holds at most {places} bots.");
            }
        }

        private void CheckAcceptance()
        {
            // A scenario may not open with a bot somewhere that will never accept it, or anything else
            // in a hangar, or queue one there (launch holoscreen Decision 2). Checked by the same
            // derived rule the engine enforces, so a hangar stocked with ore is met here.
            var acceptance = ItemAcceptance.For(
                catalog, _facilities.Select(f => (f.LocalStorage, ArchetypeOf(f).Type, f.Hangar)));
            foreach (var (storage, at) in read.Each(_storages, "storages"))
            {
                foreach (var stock in storage.Initial.Where(s => !acceptance.Accepts(storage.Id, s.Item)))
                {
                    read.Refuse($"{at}.initial", acceptance.Refusal(stock.Item, storage.Id));
                }
            }

            foreach (var (transfer, at) in read.Each(_transfers, "initialTransfers"))
            {
                if (!acceptance.Accepts(transfer.To, transfer.Item))
                {
                    read.Refuse(at, acceptance.Refusal(transfer.Item, transfer.To));
                }
            }
        }
    }
}
