using System.Text.Json;
using System.Text.Json.Serialization;
using Dimenship.Core.Content;
using Dimenship.Core.Production;
using Dimenship.Core.Programs;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;

namespace Dimenship.Replay;

/// <summary>
/// One scripted demand: at <see cref="Tick"/>, ask for <see cref="Goal"/> as the player's order
/// does, planned with <c>SimulationEngine.PlanOrder</c> and placed with <c>PlaceOrder</c> (room
/// programs spec, Decisions 1 to 3). Scripted demand stands in for the mission system, which does
/// not exist, as the scheduling design's §7 proposes.
/// <para>
/// <see cref="Assemble"/> names an unbuilt facility slot and makes the demand a construction order,
/// which is the inspector's BUILD. Null is an ordinary production demand. A construction demand with
/// no <see cref="Destination"/> delivers into the slot's own buffer, as BUILD does.
/// </para>
/// <para>
/// <see cref="Assign"/> is the player's room pick before approval (Decision 3): every job running a
/// listed recipe goes to the listed room, through <c>OrderRequest.Rooms</c>. Null or empty approves
/// the planner's choice untouched. A pick the plan cannot honour makes planning refuse the order.
/// There is no priority: orders are ranked (Decision 2), and a script that wants an order on top
/// says so with a <c>rank</c> command.
/// </para>
/// <para>
/// <see cref="Recipe"/> is the player asking for a recipe by name (<c>OrderRequest.Recipe</c>). Only a
/// controller sets it; a script has no field for it, because no scripted situation needs one.
/// </para>
/// <para>
/// <see cref="Design"/> is the bot the player asks for (<c>OrderRequest.Design</c>). A script names a frame and a purpose
/// (<c>"bot": { "frame": "hauler", "purpose": "mining" }</c>) and gets the purpose's basic set on that frame, never a list
/// of fittings, so a script goes on asking for the same bot when a set is retuned. It names no program: the bot starts on
/// the one new bots of its purpose start on. A demand that asks for a frame as an <c>item</c> names no design, so planning
/// refuses it and the report says so.
/// </para>
/// </summary>
public sealed record ScriptedDemand(
    string Id, long Tick, ItemAmount Goal, StorageId? Destination, ExecutorId? Assemble,
    IReadOnlyList<ScriptedAssignment>? Assign = null, SchematicId? Recipe = null, BotDesign? Design = null);

/// <summary>
/// One room pick a scripted demand makes before approval: run <see cref="Schematic"/>'s job at
/// <see cref="Facility"/>. It is how a script schedules by hand rather than leaving every job where
/// the planner's estimate put it; after approval a job never moves (Decision 3).
/// </summary>
public sealed record ScriptedAssignment(SchematicId Schematic, ExecutorId Facility);

/// <summary>
/// What a scripted command does. The first four act on the order a demand placed, the last two on
/// the vessel. Priority, amend, move, relinquish and reassign went with the old plans (room programs
/// spec, "What goes away"), and naming one is a parse error.
/// </summary>
public enum ScriptedCommandKind
{
    Hold,
    Release,
    Cancel,

    /// <summary>Moves the demand's order to a place in the rank, 0 the top (Decision 2).</summary>
    Rank,

    /// <summary>Throws an amount of an item out of storage for good (Decision 5).</summary>
    Eject,

    /// <summary>Sets one room's program.</summary>
    Program,
}

/// <summary>
/// One scripted command (C0): at <see cref="Tick"/>, one of the player's presses, through
/// <c>SimulationEngine.Execute</c>, the door a controller uses. A script names demands, never order
/// ids, because an order id depends on how many orders came before.
/// <para>
/// Each kind takes its own fields and no other, and the parser refuses one given to a kind with no
/// use for it: <see cref="Demand"/> to <c>hold</c>, <c>release</c>, <c>cancel</c> and <c>rank</c>;
/// <see cref="Place"/> to <c>rank</c>; <see cref="Item"/> and <see cref="Quantity"/> to <c>eject</c>;
/// <see cref="Facility"/> and <see cref="Program"/> to <c>program</c>. Ids are
/// linked like content; a place, a program or an amount the world cannot take is the kernel's to refuse,
/// because whether it can depends on the world at that tick.
/// </para>
/// <para>
/// A script decides in advance, which is what makes it a fixture rather than a controller: E1 pins a
/// situation with it and E2 compares policies against it.
/// </para>
/// </summary>
public sealed record ScriptedCommand(
    long Tick,
    ScriptedCommandKind Kind,
    string? Demand = null,
    int? Place = null,
    ItemId? Item = null,
    long? Quantity = null,
    ExecutorId? Facility = null,
    ProgramId? Program = null);

/// <summary>
/// A replay: which scenario to open, how long to run it, and what to ask of it along the way.
/// Ticks are the engine clock: a demand at tick <c>t</c> is placed when the clock reads
/// <c>t</c>, before the tick that takes it to <c>t + 1</c>, so a demand at 0 is ranked before
/// anything has run. Commands at a tick follow the demands at that tick, so a command can act on a
/// demand placed the same tick.
/// <para>
/// <see cref="BuildOrder"/> is the order in which a vessel's bare slots are to be prepared and built,
/// and empty when the script names none. It is read by a policy, never by the run itself
/// (<see cref="UnfinishedPlay"/>), because "as soon as the last one is built" is not a tick an
/// author can write down: a script that scheduled the unfinished vessel by demands would be
/// measuring its author's guesses.
/// </para>
/// <para>
/// <see cref="Stock"/> is what the scenario's main hold opens with, in place of the scenario's own,
/// and null when the script names none. A scheduling script asks for far more material than the
/// shipped vessel opens with, and the vessel's opening hold is a campaign's balance, so the script
/// carries the stock its question needs rather than the content being stocked for the script.
/// <see cref="Replay.Run"/> applies it before the game opens.
/// </para>
/// <para>
/// <see cref="Program"/> is what every room of its kind, built or not, runs from the first tick, and
/// <see cref="Batch"/> how much queued work every factory takes at a time: a batch size is part of a program
/// now, so each factory runs a written copy of its own with that number in it. Null leaves the vessel's own
/// (Basic, one batch at a time). They are the vessel
/// the script measures, like its stock, so they are set before the first demand and are not
/// interventions: comparing batch 1 with batch 5 is comparing two vessels, not two players.
/// </para>
/// <para>
/// <see cref="Programs"/> sets one facility each, over <see cref="Program"/>, on a catalog program or one of
/// <see cref="ScriptPrograms"/>, in the scenario's order. The vessel measured too, and no intervention.
/// </para>
/// <para>
/// <see cref="ReadyHull"/> runs the script on the scenario with every slot's space ready
/// (<see cref="Scenario.WithReadyHull"/>). The shipped vessel opens with four slots bare, and a scheduling
/// script builds its second factory at tick 0: without this it would measure the hours of bulkheads
/// before the question it asks.
/// </para>
/// </summary>
public sealed record ReplayScript(
    string Scenario,
    long EndTick,
    IReadOnlyList<ScriptedDemand> Demands,
    IReadOnlyList<ScriptedCommand> Commands,
    IReadOnlyList<ExecutorId> BuildOrder,
    IReadOnlyList<ItemAmount>? Stock = null,
    ProgramId? Program = null,
    int? Batch = null,
    bool ReadyHull = false,
    IReadOnlyList<(ExecutorId Facility, string Program)>? Programs = null)
{
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        ReadCommentHandling = JsonCommentHandling.Disallow,
        AllowTrailingCommas = false,
    };

    /// <summary>
    /// Parses and links a script against the content it will run on. Like the content loader it
    /// runs in two phases, and like the loader it collects errors rather than stopping at the
    /// first: an author with three bad item ids should see three messages.
    /// <para>
    /// The parse phase rejects malformed JSON, an unknown field and a fractional number. A
    /// fractional number has no meaning here for the same reason it has none in content, since every
    /// quantity is already in milli-units. The link phase resolves every id against the catalog and
    /// the named scenario.
    /// </para>
    /// </summary>
    public static ScriptLoadResult Parse(string json, ContentCatalog catalog, IReadOnlyList<Scenario> scenarios)
    {
        ScriptDto? dto;
        try
        {
            dto = JsonSerializer.Deserialize<ScriptDto>(json, Options);
        }
        catch (JsonException e)
        {
            return new ScriptLoadResult(null, new[] { $"script: {e.Message}" });
        }

        if (dto is null)
        {
            return new ScriptLoadResult(null, new[] { "script: the file is empty." });
        }

        var errors = new List<string>();

        Scenario? scenario = null;
        if (dto.Scenario is null)
        {
            errors.Add("scenario: missing.");
        }
        else
        {
            scenario = scenarios.FirstOrDefault(s => s.Id == dto.Scenario);
            if (scenario is null)
            {
                errors.Add($"scenario: no scenario '{dto.Scenario}' in this content.");
            }
            else if (dto.ReadyHull)
            {
                // Before anything is linked to it, so a build order on a ready hull is refused as naming no bare slot.
                scenario = scenario.WithReadyHull();
            }
        }

        if (dto.EndTick is not { } endTick || endTick <= 0)
        {
            errors.Add("endTick: missing, or not a positive number of ticks.");
            endTick = 0;
        }

        var demands = new List<ScriptedDemand>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var list = dto.Demands ?? Array.Empty<DemandDto>();
        if (dto.Demands is null)
        {
            errors.Add("demands: missing. A script with nothing to ask for is an empty list, not an absent one.");
        }

        for (var i = 0; i < list.Count; i++)
        {
            var d = list[i];
            var at = $"demands[{i}]";
            var before = errors.Count;

            if (d.Id is null)
            {
                errors.Add($"{at}.id: missing.");
            }
            else if (!seen.Add(d.Id))
            {
                errors.Add($"{at}.id: '{d.Id}' is used twice; the report could not tell them apart.");
            }

            if (d.Tick is not { } tick)
            {
                errors.Add($"{at}.tick: missing.");
                tick = 0;
            }
            else if (tick < 0 || (endTick > 0 && tick >= endTick))
            {
                errors.Add($"{at}.tick: {tick} is outside the run, which covers ticks 0 to {endTick - 1}.");
            }

            if (d.Bot is { } bot)
            {
                var design = ParseBot(bot, d, at, catalog, errors);
                if (errors.Count == before)
                {
                    demands.Add(new ScriptedDemand(
                        d.Id!, tick, new ItemAmount(design!.Build.Frame, Units.MilliPerUnit), null, null, Design: design));
                }

                continue;
            }

            if (d.Item is null)
            {
                errors.Add($"{at}.item: missing.");
            }
            else if (catalog.Item(new ItemId(d.Item)) is null)
            {
                errors.Add($"{at}.item: no item '{d.Item}' in the catalog.");
            }

            if (d.Quantity is not { } quantity || quantity <= 0)
            {
                errors.Add($"{at}.quantity: missing, or not a positive number of milli-units.");
                quantity = 0;
            }

            if (d.Destination is { } destination && scenario is not null
                && scenario.Storages.All(s => s.Id.Value != destination))
            {
                errors.Add($"{at}.destination: no storage '{destination}' in scenario '{scenario.Id}'.");
            }

            if (d.Assemble is { } assemble && scenario is not null
                && scenario.Facilities.All(f => f.Id.Value != assemble))
            {
                errors.Add($"{at}.assemble: no facility '{assemble}' in scenario '{scenario.Id}'.");
            }

            var assign = ParseAssignments(d.Assign, $"{at}.assign", scenario, catalog, errors);

            if (errors.Count == before)
            {
                demands.Add(new ScriptedDemand(
                    d.Id!,
                    tick,
                    new ItemAmount(new ItemId(d.Item!), quantity),
                    d.Destination is null ? null : new StorageId(d.Destination),
                    d.Assemble is null ? null : new ExecutorId(d.Assemble),
                    assign));
            }
        }

        var commands = ParseCommands(dto.Commands, list, endTick, scenario, catalog, errors);
        var buildOrder = ParseBuildOrder(dto.BuildOrder, scenario, errors);
        var stock = ParseStock(dto.Stock, scenario, catalog, errors);
        var program = ParseProgram(dto.Program, "program", catalog, errors);
        var programs = ParsePrograms(dto.Programs, scenario, catalog, errors);
        if (dto.Batch is { } batch && batch is < 1 or > ProgramCheck.MostBatches)
        {
            // Refused here, not left to the kernel as a command is: a refused setting would
            // leave the run measuring a vessel the script did not describe, with nothing to say so.
            errors.Add($"batch: a batch is 1 to {ProgramCheck.MostBatches} runs, not {batch}.");
        }

        return errors.Count > 0 || scenario is null
            ? new ScriptLoadResult(null, errors)
            : new ScriptLoadResult(
                new ReplayScript(scenario.Id, endTick, demands, commands, buildOrder, stock, program, dto.Batch, dto.ReadyHull, programs), errors);
    }

    /// <summary>
    /// The bot a demand asks for, linked, or null when it names none that can be built. A field that says what is made, how
    /// much or where it goes is refused beside it and not passed over: a bot is one, and it goes to the hangar.
    /// </summary>
    private static BotDesign? ParseBot(BotDto bot, DemandDto demand, string at, ContentCatalog catalog, List<string> errors)
    {
        var given = new (string Name, bool Present)[]
        {
            ("item", demand.Item is not null),
            ("quantity", demand.Quantity is not null),
            ("destination", demand.Destination is not null),
            ("assemble", demand.Assemble is not null),
            ("assign", demand.Assign is not null),
        };
        errors.AddRange(given.Where(g => g.Present).Select(g => $"{at}.{g.Name}: a demand for a bot takes no {g.Name}."));

        var frame = bot.Frame is { } item && catalog.Item(new ItemId(item)) is { Bot: true } known ? known.Id : (ItemId?)null;
        if (frame is null)
        {
            errors.Add($"{at}.bot.frame: {(bot.Frame is null ? "missing." : $"no frame '{bot.Frame}' in the catalog.")}");
        }

        var purpose = bot.Purpose is { } work ? catalog.Purpose(new PurposeId(work)) : null;
        if (purpose is null)
        {
            errors.Add($"{at}.bot.purpose: {(bot.Purpose is null ? "missing." : $"no purpose '{bot.Purpose}' in the catalog.")}");
        }

        if (frame is not { } on || purpose is null)
        {
            return null;
        }

        if (purpose.BasicSet(on) is not { } set)
        {
            errors.Add($"{at}.bot.frame: '{purpose.Id}' has no basic set for '{on}'.");
            return null;
        }

        return new BotDesign(set, null);
    }

    private static ProgramId? ParseProgram(string? id, string at, ContentCatalog catalog, List<string> errors)
    {
        if (id is null)
        {
            return null;
        }

        if (catalog.Program(new ProgramId(id)) is null)
        {
            errors.Add($"{at}: no program '{id}' in the catalog.");
            return null;
        }

        return new ProgramId(id);
    }

    /// <summary>
    /// The programs of single facilities, linked: each facility in the scenario and running programs, each program the
    /// catalog's or one the tool holds, and for that facility's kind. Refused here, as a batch is, because a run on
    /// another program than the script says measures a vessel nobody described. Answered in the scenario's order, never
    /// the object's, whose order JSON gives no meaning.
    /// </summary>
    private static IReadOnlyList<(ExecutorId, string)>? ParsePrograms(
        IReadOnlyDictionary<string, string?>? programs, Scenario? scenario, ContentCatalog catalog, List<string> errors)
    {
        if (programs is null || scenario is null)
        {
            return null;
        }

        foreach (var (facility, name) in programs)
        {
            var at = $"programs.{facility}";
            if (scenario.Facilities.FirstOrDefault(f => f.Id.Value == facility) is not { } authored)
            {
                errors.Add($"{at}: no facility '{facility}' in scenario '{scenario.Id}'.");
            }
            else if (name is null)
            {
                errors.Add($"{at}: missing.");
            }
            else if (catalog.Facility(authored.Archetype) is not { Commandable: true } archetype)
            {
                errors.Add($"{at}: '{facility}' runs no program.");
            }
            else if ((ScriptPrograms.Named(name) ?? catalog.Program(new ProgramId(name))) is not { } program)
            {
                errors.Add($"{at}: no program '{name}' in the catalog, and it is none of {string.Join(", ", ScriptPrograms.Names)}.");
            }
            else if (program.For != archetype.Type)
            {
                errors.Add($"{at}: '{name}' is for a {program.For}, and '{facility}' is a {archetype.Type}.");
            }
        }

        return scenario.Facilities.Where(f => programs.GetValueOrDefault(f.Id.Value) is not null)
            .Select(f => (f.Id, programs[f.Id.Value]!)).ToList();
    }

    /// <summary>
    /// The opening stock of the main hold, linked, or null when the script has none. Each entry is
    /// held to the rules a storage's own <c>initial</c> is in content: a known item, a positive
    /// quantity in milli-units, one entry per item, a hold that accepts the item (so no bot), and an
    /// amount that fits. The last matters here because a script that over-filled
    /// the hold would open a world no save could hold, and nothing downstream would say why.
    /// An empty list is allowed and opens the hold empty, which is a question a script may ask.
    /// </summary>
    private static IReadOnlyList<ItemAmount>? ParseStock(
        IReadOnlyList<StockDto>? list, Scenario? scenario, ContentCatalog catalog, List<string> errors)
    {
        if (list is null)
        {
            return null;
        }

        var acceptance = scenario is null
            ? null
            : ItemAcceptance.For(
                catalog,
                scenario.Facilities.Select(f => (f.LocalStorage, catalog.Facility(f.Archetype)!.Type, f.Hangar)));
        var hold = scenario?.Storages.FirstOrDefault(s => s.Id == scenario.Hold);

        var stock = new List<ItemAmount>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        for (var i = 0; i < list.Count; i++)
        {
            var entry = list[i];
            var at = $"stock[{i}]";
            var before = errors.Count;

            ItemDefinition? item = null;
            if (entry.Item is null)
            {
                errors.Add($"{at}.item: missing.");
            }
            else if (catalog.Item(new ItemId(entry.Item)) is not { } known)
            {
                errors.Add($"{at}.item: no item '{entry.Item}' in the catalog.");
            }
            else if (!seen.Add(entry.Item))
            {
                errors.Add($"{at}.item: '{entry.Item}' is listed twice; one entry gives the hold all of it.");
            }
            else
            {
                item = known;
                if (acceptance is not null && hold is not null && !acceptance.Accepts(hold.Id, known.Id))
                {
                    errors.Add($"{at}.item: {acceptance.Refusal(known.Id, hold.Id)}");
                }
            }

            if (entry.Quantity is not { } quantity || quantity <= 0)
            {
                errors.Add($"{at}.quantity: missing, or not a positive number of milli-units.");
                quantity = 0;
            }
            else if (item is not null && hold is not null)
            {
                var room = item.HoldCapacity * catalog.Storage(hold.Archetype)!.CapacityPermille
                    / StorageArchetype.FullHold;
                if (quantity > room)
                {
                    errors.Add($"{at}: {quantity} {item.Id} but the hold holds at most {room}.");
                }
            }

            if (errors.Count == before)
            {
                stock.Add(new ItemAmount(item!.Id, quantity));
            }
        }

        return stock;
    }

    /// <summary>
    /// The build order, linked: every entry a bare slot of the scenario, none named twice. Optional,
    /// and an absent list means no order at all. A facility that opens built or merely unbuilt is
    /// refused rather than skipped, because the policy prepares each entry's space first, and a
    /// slot with no space to prepare is an author's slip that would otherwise read as a facility
    /// the vessel never finished. An empty list is refused as an empty <c>assign</c> is.
    /// </summary>
    private static IReadOnlyList<ExecutorId> ParseBuildOrder(
        IReadOnlyList<string>? list, Scenario? scenario, List<string> errors)
    {
        if (list is null)
        {
            return Array.Empty<ExecutorId>();
        }

        if (list.Count == 0)
        {
            errors.Add("buildOrder: empty. A script that builds nothing leaves the field out.");
            return Array.Empty<ExecutorId>();
        }

        var order = new List<ExecutorId>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        for (var i = 0; i < list.Count; i++)
        {
            var id = list[i];
            var at = $"buildOrder[{i}]";
            if (id is null)
            {
                errors.Add($"{at}: missing.");
                continue;
            }

            if (scenario is null)
            {
                continue;
            }

            if (scenario.Facilities.All(f => f.Id.Value != id))
            {
                errors.Add($"{at}: no facility '{id}' in scenario '{scenario.Id}'.");
            }
            else if (scenario.Unfinished?.Slots.Any(s => s.Facility.Value == id) != true)
            {
                errors.Add($"{at}: '{id}' is not a bare slot of scenario '{scenario.Id}'.");
            }
            else if (!seen.Add(id))
            {
                errors.Add($"{at}: '{id}' is named twice; a slot is built once.");
            }
            else
            {
                order.Add(new ExecutorId(id));
            }
        }

        return order;
    }

    /// <summary>
    /// The commands, linked against the demands they name. Optional, unlike demands: a script from
    /// before C0 has none, and an absent list means exactly that.
    /// </summary>
    private static List<ScriptedCommand> ParseCommands(
        IReadOnlyList<CommandDto>? list, IReadOnlyList<DemandDto> demands, long endTick, Scenario? scenario,
        ContentCatalog catalog, List<string> errors)
    {
        var commands = new List<ScriptedCommand>();
        var demandTicks = new Dictionary<string, long>(StringComparer.Ordinal);
        foreach (var d in demands)
        {
            if (d.Id is not null && d.Tick is { } t)
            {
                demandTicks.TryAdd(d.Id, t);
            }
        }

        var kinds = Enum.GetNames<ScriptedCommandKind>().Select(n => n.ToLowerInvariant()).ToList();
        var items = list ?? Array.Empty<CommandDto>();
        for (var i = 0; i < items.Count; i++)
        {
            var c = items[i];
            var at = $"commands[{i}]";
            var before = errors.Count;

            if (c.Tick is not { } tick)
            {
                errors.Add($"{at}.tick: missing.");
                tick = 0;
            }
            else if (tick < 0 || (endTick > 0 && tick >= endTick))
            {
                errors.Add($"{at}.tick: {tick} is outside the run, which covers ticks 0 to {endTick - 1}.");
            }

            ScriptedCommandKind kind = default;
            var known = false;
            if (c.Command is null)
            {
                errors.Add($"{at}.command: missing.");
            }
            else if (kinds.IndexOf(c.Command) is var index and >= 0)
            {
                kind = (ScriptedCommandKind)index;
                known = true;
            }
            else
            {
                errors.Add($"{at}.command: '{c.Command}' is not one of {string.Join(", ", kinds)}.");
            }

            if (known)
            {
                var takes = kind switch
                {
                    ScriptedCommandKind.Hold or ScriptedCommandKind.Release or ScriptedCommandKind.Cancel
                        => new[] { "demand" },
                    ScriptedCommandKind.Rank => new[] { "demand", "place" },
                    ScriptedCommandKind.Eject => new[] { "item", "quantity" },
                    ScriptedCommandKind.Program => new[] { "facility", "program" },
                    _ => Array.Empty<string>(),
                };

                var given = new (string Name, bool Present)[]
                {
                    ("demand", c.Demand is not null),
                    ("place", c.Place is not null),
                    ("item", c.Item is not null),
                    ("quantity", c.Quantity is not null),
                    ("facility", c.Facility is not null),
                    ("program", c.Program is not null),
                };

                foreach (var (name, present) in given)
                {
                    if (present && !takes.Contains(name))
                    {
                        errors.Add($"{at}.{name}: the '{c.Command}' command takes no {name}.");
                    }
                    else if (!present && takes.Contains(name))
                    {
                        errors.Add($"{at}.{name}: missing; the '{c.Command}' command needs one.");
                    }
                }
            }

            if (c.Demand is not null)
            {
                RequireDemand(c.Demand, $"{at}.demand", tick, demandTicks, errors);
            }

            if (c.Quantity is <= 0)
            {
                errors.Add($"{at}.quantity: not a positive number of milli-units.");
            }

            if (c.Item is { } item && catalog.Item(new ItemId(item)) is null)
            {
                errors.Add($"{at}.item: no item '{item}' in the catalog.");
            }

            if (c.Facility is { } facility && scenario is not null
                && scenario.Facilities.All(f => f.Id.Value != facility))
            {
                errors.Add($"{at}.facility: no facility '{facility}' in scenario '{scenario.Id}'.");
            }

            var program = ParseProgram(c.Program, $"{at}.program", catalog, errors);

            if (errors.Count == before)
            {
                commands.Add(new ScriptedCommand(
                    tick,
                    kind,
                    c.Demand,
                    c.Place,
                    c.Item is null ? null : new ItemId(c.Item),
                    c.Quantity,
                    c.Facility is null ? null : new ExecutorId(c.Facility),
                    program));
            }
        }

        return commands;
    }

    /// <summary>A command acts on a demand the script names and has placed by then.</summary>
    private static void RequireDemand(
        string demand, string at, long tick, Dictionary<string, long> demandTicks, List<string> errors)
    {
        if (!demandTicks.TryGetValue(demand, out var placed))
        {
            errors.Add($"{at}: no demand '{demand}' in this script.");
        }
        else if (placed > tick)
        {
            errors.Add($"{at}: demand '{demand}' is not placed until tick {placed}.");
        }
    }

    /// <summary>
    /// A demand's room picks, linked. A room whose type cannot run the recipe is refused here rather
    /// than left to planning, because the order planner's picker never offers one: a script that could
    /// make that choice would be scheduling with a control the player lacks. An empty list and a recipe
    /// listed twice are refused as well, being an author's slip rather than a choice.
    /// </summary>
    private static IReadOnlyList<ScriptedAssignment>? ParseAssignments(
        IReadOnlyList<AssignmentDto>? list, string at, Scenario? scenario, ContentCatalog catalog,
        List<string> errors)
    {
        if (list is null)
        {
            return null;
        }

        if (list.Count == 0)
        {
            errors.Add($"{at}: empty. A demand that assigns nothing leaves the field out.");
            return null;
        }

        var assignments = new List<ScriptedAssignment>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        for (var i = 0; i < list.Count; i++)
        {
            var a = list[i];
            var here = $"{at}[{i}]";
            if (a.Schematic is not null && catalog.Schematics.TryGet(new SchematicId(a.Schematic), out _)
                && !seen.Add(a.Schematic))
            {
                errors.Add($"{here}.schematic: '{a.Schematic}' is assigned twice in one demand.");
            }

            RequireRunnable(a.Schematic, a.Facility, here, scenario, catalog, errors);

            if (a.Schematic is not null && a.Facility is not null)
            {
                assignments.Add(new ScriptedAssignment(new SchematicId(a.Schematic), new ExecutorId(a.Facility)));
            }
        }

        return assignments;
    }

    /// <summary>
    /// A recipe and a room to run it in, linked: both named in the content, and the room of the type
    /// the recipe runs at.
    /// </summary>
    private static void RequireRunnable(
        string? schematicId, string? facilityId, string here, Scenario? scenario, ContentCatalog catalog,
        List<string> errors)
    {
        SchematicDefinition? schematic = null;
        if (schematicId is null)
        {
            errors.Add($"{here}.schematic: missing.");
        }
        else if (!catalog.Schematics.TryGet(new SchematicId(schematicId), out schematic))
        {
            errors.Add($"{here}.schematic: no schematic '{schematicId}' in the catalog.");
            schematic = null;
        }

        ScenarioFacility? facility = null;
        if (facilityId is null)
        {
            errors.Add($"{here}.facility: missing.");
        }
        else if (scenario is not null)
        {
            facility = scenario.Facilities.FirstOrDefault(f => f.Id.Value == facilityId);
            if (facility is null)
            {
                errors.Add($"{here}.facility: no facility '{facilityId}' in scenario '{scenario.Id}'.");
            }
        }

        if (schematic is not null && facility is not null
            && catalog.Facility(facility.Archetype)?.Type is { } type && type != schematic.RequiredFacilityType)
        {
            errors.Add(
                $"{here}.facility: '{facilityId}' is a {type}, and '{schematicId}' runs at a "
                + $"{schematic.RequiredFacilityType}.");
        }
    }

    [JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
    private sealed record ScriptDto
    {
        /// <summary>For the author. Read by nobody, as in every content file.</summary>
        public string? Notes { get; init; }

        public string? Scenario { get; init; }

        public long? EndTick { get; init; }

        public IReadOnlyList<DemandDto>? Demands { get; init; }

        public IReadOnlyList<CommandDto>? Commands { get; init; }

        /// <summary>Facility ids, each a bare slot of the scenario, in the order to build them.</summary>
        public IReadOnlyList<string>? BuildOrder { get; init; }

        /// <summary>What the main hold opens with, in place of the scenario's own.</summary>
        public IReadOnlyList<StockDto>? Stock { get; init; }

        /// <summary>The program every room runs from the first tick.</summary>
        public string? Program { get; init; }

        /// <summary>The program of a facility, by its id, over <see cref="Program"/>: a catalog program or one of <see cref="ScriptPrograms"/>.</summary>
        public IReadOnlyDictionary<string, string?>? Programs { get; init; }

        /// <summary>How much queued work every factory takes at a time from the first tick.</summary>
        public int? Batch { get; init; }

        /// <summary>Whether every slot opens with its space ready, so it can be built in at once.</summary>
        public bool ReadyHull { get; init; }
    }

    [JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
    private sealed record StockDto
    {
        public string? Item { get; init; }

        public long? Quantity { get; init; }
    }

    [JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
    private sealed record CommandDto
    {
        public long? Tick { get; init; }

        /// <summary>Lower case: hold, release, cancel, rank, eject or program.</summary>
        public string? Command { get; init; }

        public string? Demand { get; init; }

        public int? Place { get; init; }

        public string? Item { get; init; }

        public long? Quantity { get; init; }

        public string? Facility { get; init; }

        public string? Program { get; init; }
    }

    [JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
    private sealed record DemandDto
    {
        public string? Id { get; init; }

        public long? Tick { get; init; }

        public string? Item { get; init; }

        public long? Quantity { get; init; }

        public string? Destination { get; init; }

        public string? Assemble { get; init; }

        public IReadOnlyList<AssignmentDto>? Assign { get; init; }

        /// <summary>A new bot, in place of <see cref="Item"/> and <see cref="Quantity"/>.</summary>
        public BotDto? Bot { get; init; }
    }

    [JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
    private sealed record BotDto
    {
        public string? Frame { get; init; }

        public string? Purpose { get; init; }
    }

    [JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
    private sealed record AssignmentDto
    {
        public string? Schematic { get; init; }

        public string? Facility { get; init; }
    }
}

/// <summary>A parsed script, or every reason it could not be one.</summary>
public sealed record ScriptLoadResult(ReplayScript? Script, IReadOnlyList<string> Errors)
{
    public bool Succeeded => Script is not null && Errors.Count == 0;
}
