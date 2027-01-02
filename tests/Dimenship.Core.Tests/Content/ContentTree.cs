using Dimenship.Core.Content;

namespace Dimenship.Core.Tests.Content;

/// <summary>
/// A content tree held in a dictionary. Loader tests build one of these and mutate it, so no
/// loader test needs a file on disk — which is what keeps them fast and keeps a failure about the
/// rule under test rather than about a path.
/// </summary>
internal sealed class MemoryContentFileSystem : IContentFileSystem
{
    private readonly Dictionary<string, string> _files = new(StringComparer.Ordinal);

    public MemoryContentFileSystem Write(string path, string text)
    {
        _files[path] = Normalize(text);
        return this;
    }

    /// <summary>
    /// Replaces one JSON fragment, so a test can state the one thing it changed. Both sides are
    /// normalized to line feeds first: the fixtures and the fragments that match them are both
    /// source text, and git hands the working tree whichever line ending the platform prefers.
    /// </summary>
    public MemoryContentFileSystem Edit(string path, string find, string replace)
    {
        var text = _files[path];
        var wanted = Normalize(find);
        if (!text.Contains(wanted, StringComparison.Ordinal))
        {
            throw new ArgumentException($"'{find}' is not in {path}.", nameof(find));
        }

        _files[path] = text.Replace(wanted, Normalize(replace), StringComparison.Ordinal);
        return this;
    }

    private static string Normalize(string text) => text.Replace("\r\n", "\n", StringComparison.Ordinal);

    public MemoryContentFileSystem Remove(string path)
    {
        _files.Remove(path);
        return this;
    }

    public string ReadAllText(string relativePath) => _files[relativePath];

    public bool Exists(string relativePath) => _files.ContainsKey(relativePath);

    public ContentLoadResult Load() => new JsonContentSource(this).Load();
}

/// <summary>
/// The smallest tree that loads clean: two items, one schematic, one facility archetype, one line,
/// two storages, one sink, the two shipped room programs, and a scenario that uses them. Tests take a copy and break exactly one
/// thing, so what a test asserts is what the rule under test rejects — not a pile of unrelated
/// errors from a fixture that was already broken.
/// </summary>
internal static class ContentTree
{
    public const string Manifest = "manifest.json";
    public const string Items = "catalog/items.json";
    public const string Schematics = "catalog/schematics.json";
    public const string Facilities = "catalog/facilities.json";
    public const string Transports = "catalog/transports.json";
    public const string Storages = "catalog/storages.json";
    public const string Sinks = "catalog/sinks.json";
    public const string Reactors = "catalog/reactors.json";
    public const string Programs = "catalog/programs.json";
    public const string Strata = "catalog/strata.json";
    public const string Targets = "catalog/targets.json";
    public const string Tactics = "catalog/tactics.json";
    public const string Fittings = "catalog/fittings.json";
    public const string Purposes = "catalog/purposes.json";
    public const string Computers = "catalog/computers.json";
    public const string Patterns = "catalog/patterns.json";
    public const string Scenario = "scenarios/vessel.json";

    /// <summary>The tree's second item whole, for a test that declares another after it.</summary>
    public const string AlloyItem = """{ "id": "alloy", "label": "Alloy", "holdCapacity": 500000, "bot": false, "unit": "kg" }""";

    /// <summary>
    /// The frame every bot's item authors, for a test that makes one of the tree's items a bot: one tool socket, and free. Two
    /// bots need two letters.
    /// </summary>
    public static string Frame(char letter = 'A') =>
        $"\"frame\": {{ \"letter\": \"{letter}\", \"size\": \"large\", \"volume\": 1000, \"mass\": 1000, \"power\": 0, \"cost\": [], \"energy\": 1, " +
        "\"sockets\": [ { \"name\": \"tool\", \"kind\": \"tool\" } ] }";

    /// <summary>
    /// A strata file of one rock field, the least one the loader takes: worked by <see cref="WithMiners"/>'s bots for <c>ore</c>, two or
    /// three rocks of 1 to 3 kg holding 4 kg at the least, in an area with room for four.
    /// </summary>
    public const string FieldSite = """
        { "strata": [ {
            "id": "shelf", "label": "Shelf", "kind": "mining",
            "purpose": "mining",
            "yields": [ { "item": "ore", "quantity": 4000 } ],
            "transitTicks": 5,
            "field": { "kind": "rock", "sizes": [ 1000, 2000, 3000 ], "leastTotal": 4000, "fewest": 2, "most": 3,
                       "near": 40000, "far": 75000, "side": 20000, "gap": 34000, "stand": 20000, "unloadTicks": 2, "workLimit": 600 },
            "botLimit": 2, "energyCost": 0, "hazardPermille": 0 } ] }
        """;

    /// <summary>
    /// The tree with a third item, the bot <c>digger</c>, and the one purpose <c>mining</c>, which targets rock and has a drill for its basic set:
    /// what a site or a program for a purpose needs. Ore is the Scrap, which every bot's parts come back as.
    /// </summary>
    public static MemoryContentFileSystem WithMiners() => Valid()
        .Edit(Items, "\"holdCapacity\": 1000000, \"bot\": false, \"unit\": \"kg\"", "\"holdCapacity\": 1000000, \"bot\": false, \"unit\": \"kg\", \"scrap\": true")
        .Edit(Items, AlloyItem, $"{AlloyItem}, {{ \"id\": \"digger\", \"label\": \"Digger\", \"holdCapacity\": 500000, \"bot\": true, {Frame()}, \"unit\": \"count\" }}")
        .Write(Fittings, """
            { "fittings": [
                { "id": "drill", "label": "Drill", "kind": "tool", "volume": 100, "mass": 100, "power": 0, "cost": [],
                  "energy": 1, "tool": { "purpose": "mining", "cutsPerTick": 250 } }
            ] }
            """)
        .Write(Purposes, """
            { "purposes": [
                { "id": "mining", "label": "Mining rocks", "letter": "M", "targets": [ "rock" ],
                  "basicSets": [ { "frame": "digger", "fittings": [ { "socket": "tool", "fitting": "drill" } ] } ] }
            ] }
            """);

    /// <summary>
    /// A strata file of one site with a swarm and no rocks, worked by <see cref="WithFighters"/>'s bots: three to five drones
    /// round a ship 250 m out, which guard a ring of 120 m.
    /// </summary>
    public const string SwarmSite = """
        { "strata": [ {
            "id": "wreck", "label": "Wreck", "kind": "scavenging",
            "purpose": "combat",
            "yields": [ { "item": "ore", "quantity": 0 } ],
            "transitTicks": 5,
            "field": { "unloadTicks": 2, "workLimit": 600,
                       "swarm": { "kind": "enemy", "program": "guard", "distance": 250000, "ring": 120000, "fewest": 3, "most": 5,
                                  "near": 20000, "far": 40000, "sprintTicks": 3, "scrapKind": "scrap", "loadsPerTick": 100000,
                                  "drone": { "acceleration": 8000, "strength": 1000000, "scrap": 200000, "weapon": { "bestRange": 40000, "farRange": 80000, "damage": 1, "fireTicks": 4, "turnSpeed": 200000 } } } },
            "botLimit": 2, "energyCost": 0, "hazardPermille": 0 } ] }
        """;

    /// <summary>
    /// <see cref="WithMiners"/> with a purpose for fighting beside the mining one: the kinds <c>enemy</c> and <c>scrap</c>, a gun
    /// that is a digger's tool, a plate of armour, and the two programs the spec writes out: the swarm's, Guard, and a fighter's.
    /// </summary>
    public static MemoryContentFileSystem WithFighters() => WithMiners()
        .Edit(Targets, "\"targetKinds\": [", "\"targetKinds\": [ { \"id\": \"enemy\", \"label\": \"Enemy\", \"properties\": [ { \"id\": \"strength\", \"label\": \"strength\", \"type\": \"number\", \"unit\": \"count\" } ] }, "
            + "{ \"id\": \"scrap\", \"label\": \"Scrap\", \"properties\": [ { \"id\": \"load\", \"label\": \"load\", \"type\": \"number\", \"unit\": \"kg\" } ] },")
        .Edit(Fittings, "\"fittings\": [", """
            "fittings": [
                { "id": "gun", "label": "Gun", "kind": "tool", "volume": 100, "mass": 100, "power": 0, "cost": [],
                  "energy": 1, "strength": 1000000, "tool": { "purpose": "combat", "cutsPerTick": 0, "weapon": { "bestRange": 60000, "farRange": 120000, "damage": 1, "fireTicks": 4, "turnSpeed": 200000 } } },
                { "id": "plate", "label": "Plate", "kind": "defense", "volume": 100, "mass": 100, "power": 0, "cost": [],
                  "energy": 1, "strength": 1000000 },
            """)
        .Edit(Purposes, "\"purposes\": [", """
            "purposes": [
                { "id": "combat", "label": "Fighting", "letter": "F", "targets": [ "enemy", "scrap" ], "tactics": [ "head_on", "circle", "retreat" ],
                  "basicSets": [ { "frame": "digger", "fittings": [ { "socket": "tool", "fitting": "gun" } ] } ] },
            """)
        .Write(Tactics, """
            { "tactics": [
                { "id": "head_on", "label": "head on", "maneuver": "head_on" },
                { "id": "circle", "label": "circle", "maneuver": "circle" },
                { "id": "retreat", "label": "retreat", "maneuver": "retreat" } ] }
            """)
        .Edit(Programs, "\"programs\": [", """
            "swarmPrograms": [
                { "id": "guard", "label": "Guard", "for": "combat", "rules": [
                  { "name": "Guard", "body": [
                    { "if": "no_target", "then": [ { "target": "enemy", "stages": [
                        { "sort": "strength", "order": "low" }, { "sort": "distance", "order": "low" } ] } ] } ] },
                  { "name": "Fly", "body": [ { "tactics": "circle" } ] },
                  { "name": "Home", "body": [
                    { "if": "no_target", "then": [ { "return": "craft" } ] } ] } ] } ],
              "programs": [
                { "id": "fighter", "label": "Fighter", "for": "combat", "rules": [
                  { "name": "Go home", "body": [
                    { "if": "armour", "compare": "<", "percent": 30, "then": [ { "tactics": "retreat" }, { "exit": "here" } ] },
                    { "if": "cannot_fire", "then": [ { "tactics": "retreat" }, { "exit": "here" } ] } ] },
                  { "name": "Fight", "body": [
                    { "if": "no_target", "then": [ { "target": "enemy", "stages": [ { "sort": "distance", "order": "low" } ] } ] } ] },
                  { "name": "Gather", "body": [
                    { "if": "no_target", "then": [ { "target": "scrap", "stages": [ { "sort": "distance", "order": "low" } ] } ] },
                    { "if": "cargo_fill", "compare": ">=", "percent": 100, "then": [ { "return": "craft" } ] } ] } ] },
            """);

    /// <summary>A tree with fighters that know no tactic: neither program says one and their purpose lists none.</summary>
    public static MemoryContentFileSystem WithoutTactics(MemoryContentFileSystem tree) => tree
        .Edit(Purposes, " \"tactics\": [ \"head_on\", \"circle\", \"retreat\" ],", "")
        .Edit(Programs, "\"percent\": 30, \"then\": [ { \"tactics\": \"retreat\" }", "\"percent\": 30, \"then\": [ { \"return\": \"craft\" }")
        .Edit(Programs, "\"cannot_fire\", \"then\": [ { \"tactics\": \"retreat\" }", "\"cannot_fire\", \"then\": [ { \"return\": \"craft\" }")
        .Edit(Programs, "{ \"tactics\": \"circle\" }", "{ \"return\": \"craft\" }");

    /// <summary>
    /// <paramref name="tree"/> with its collector made a dock whose craft is <paramref name="craft"/>, the JSON fields of one. The
    /// lines a dock may not keep go with it: it has no run and is never working.
    /// </summary>
    public static MemoryContentFileSystem WithDock(MemoryContentFileSystem tree, string craft) => tree
        .Edit(Facilities, "\"type\": \"extractor\",\n      \"runTicks\": 16,\n      \"runEnergy\": 200,", $"\"type\": \"mission_dock\", {craft},")
        .Edit(Facilities, "\"coresWorking\": 40,", "\"coresWorking\": 0,");

    /// <summary>The tree with one computer, <c>thinker</c>, that no scenario names. Every figure differs, so none can stand in for another.</summary>
    public static MemoryContentFileSystem WithComputer() => Valid().Write(Computers, """
        { "computers": [
            { "id": "thinker", "label": "Thinker", "capacity": 8000, "powerDraw": 250, "powerPerCore": 30,
              "perProgramStep": 40, "simulation": 3000, "research": 2000, "scan": { "workTicks": 70 } } ] }
        """);

    public static MemoryContentFileSystem Valid() =>
        new MemoryContentFileSystem()
            .Write(Manifest, """
                {
                  "contentVersion": "test-1",
                  "catalog": [
                    "items.json", "schematics.json", "facilities.json", "transports.json",
                    "storages.json", "sinks.json", "reactors.json", "programs.json", "strata.json",
                    "targets.json", "tactics.json", "fittings.json", "purposes.json", "computers.json", "patterns.json"
                  ],
                  "scenarios": [ "vessel.json" ]
                }
                """)
            .Write(Items, """
                {
                  "items": [
                    { "id": "ore", "label": "Ore", "holdCapacity": 1000000, "bot": false, "unit": "kg" },
                    { "id": "alloy", "label": "Alloy", "holdCapacity": 500000, "bot": false, "unit": "kg" }
                  ]
                }
                """)
            .Write(Schematics, """
                {
                  "schematics": [
                    {
                      "id": "smelt",
                      "output": { "item": "alloy", "quantity": 100 },
                      "inputs": [ { "item": "ore", "quantity": 400 } ],
                      "energy": 200,
                      "requiredFacilityType": "matter_reactor"
                    }
                  ]
                }
                """)
            .Write(Facilities, """
                {
                  "facilities": [
                    {
                      "id": "refinery",
                      "label": "Refinery",
                      "type": "matter_reactor",
                      "runTicks": 16,
                      "runEnergy": 200,
                      "standingPowerDraw": 150,
                      "switchOverTicks": 30,
                      "bufferPermille": 25,
                      "coresStanding": 100,
                      "coresWorking": 400,
                      "commandable": true,
                      "constructionUnit": null,
                      "purpose": "Test facility."
                    },
                    {
                      "id": "collector",
                      "label": "Passive Collector",
                      "type": "extractor",
                      "runTicks": 16,
                      "runEnergy": 200,
                      "standingPowerDraw": 150,
                      "switchOverTicks": 30,
                      "bufferPermille": 25,
                      "coresStanding": 10,
                      "coresWorking": 40,
                      "commandable": false,
                      "constructionUnit": null,
                      "purpose": "Test facility."
                    }
                  ]
                }
                """)
            .Write(Transports, """
                {
                  "transports": [
                    { "id": "feed", "label": "Feed Line", "throughputPerTick": 100, "standingPowerDraw": 200 }
                  ]
                }
                """)
            .Write(Storages, """
                {
                  "storages": [
                    { "id": "global_hold", "label": "Hold", "capacityPermille": 1000 },
                    { "id": "facility_buffer", "label": "Buffer", "capacityPermille": 25 }
                  ]
                }
                """)
            .Write(Sinks, """
                {
                  "sinks": [
                    { "id": "stabilization_field", "label": "Stabilization Array", "powerDraw": 4000 }
                  ]
                }
                """)
            .Write(Reactors, """{ "reactors": [] }""")
            .Write(Programs, """
                {
                  "programs": [
                    { "id": "basic", "label": "Basic", "for": "factory", "rules": [
                      { "name": "Choose a job", "body": [
                        { "if": "no_job", "then": [ { "job": "ordered_work", "size": "exactly", "fullRuns": 1 } ] } ] },
                      { "name": "Load for it", "body": [
                        { "if": "job_needs_material", "then": [ { "load": "job_needs" } ] } ] } ] },
                    { "id": "full_load", "label": "Full Load", "for": "factory", "rules": [
                      { "name": "Choose a job", "body": [
                        { "if": "no_job", "then": [ { "job": "ordered_work", "size": "all" } ] } ] },
                      { "name": "Load for it", "body": [
                        { "if": "job_needs_material", "then": [ { "load": "job_needs" } ] } ] } ] },
                    { "id": "basic_reactor", "label": "Basic Reactor", "for": "matter_reactor", "rules": [
                      { "name": "Choose a job", "body": [
                        { "if": "no_job", "then": [
                          { "if": "ordered_work", "then": [ { "job": "ordered_work", "size": "exactly", "fullRuns": 10 } ] } ] } ] },
                      { "name": "Load for it", "body": [
                        { "if": "job_needs_material", "then": [ { "load": "job_needs" } ] } ] } ] },
                    { "id": "empty", "label": "Empty", "for": "mission_dock", "rules": [] }
                  ]
                }
                """)
            .Write(Strata, """{ "strata": [] }""")
            .Write(Targets, """
                { "targetKinds": [
                    { "id": "rock", "label": "Rock", "properties": [ { "id": "load", "label": "load", "type": "number", "unit": "kg" } ] } ] }
                """)
            .Write(Tactics, """{ "tactics": [] }""")
            .Write(Fittings, """{ "fittings": [] }""")
            .Write(Purposes, """{ "purposes": [] }""")
            .Write(Computers, """{ "computers": [] }""")
            .Write(Patterns, """{ "patterns": [] }""")
            .Write(Scenario, """
                {
                  "id": "vessel",
                  "label": "Test Vessel",
                  "energyCapacity": 10000,
                  "hold": "hold",
                  "storages": [
                    {
                      "id": "hold",
                      "archetype": "global_hold",
                      "nameOverride": null,
                      "initial": [ { "item": "ore", "quantity": 1000 } ],
                      "placement": { "column": 1, "row": 0, "badge": "1" }
                    },
                    {
                      "id": "refinery_buffer",
                      "archetype": "facility_buffer",
                      "nameOverride": "Refinery Buffer",
                      "initial": []
                    }
                  ],
                  "facilities": [
                    {
                      "id": "refinery_a",
                      "archetype": "refinery",
                      "nameOverride": "Refinery Alpha",
                      "localStorage": "refinery_buffer",
                      "initialSchematic": "smelt",
                      "builtAtStart": true,
                      "placement": { "column": 0, "row": 0, "badge": "2" }
                    }
                  ],
                  "routes": [
                    {
                      "id": "hold_to_refinery",
                      "archetype": "feed",
                      "nameOverride": "Refinery Feed",
                      "from": "hold",
                      "to": "refinery_buffer",
                      "builtAtStart": true
                    },
                    {
                      "id": "refinery_to_hold",
                      "archetype": "feed",
                      "nameOverride": "Refinery Return",
                      "from": "refinery_buffer",
                      "to": "hold",
                      "builtAtStart": true
                    }
                  ],
                  "power": { "column": 2, "row": 0, "badge": "P" },
                  "sinks": [ "stabilization_field" ],
                  "unlockedSchematics": [ "smelt" ],
                  "initialTransfers": [
                    { "item": "ore", "from": "hold", "to": "refinery_buffer", "executor": "hold_to_refinery" }
                  ]
                }
                """);
}
