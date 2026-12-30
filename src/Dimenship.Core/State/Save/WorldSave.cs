using System.Text.Json;
using System.Text.Json.Serialization;
using Dimenship.Core.Content;

namespace Dimenship.Core.State.Save;

/// <summary>Source-generated serialization for the save file, for the same reason content has one.</summary>
[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    WriteIndented = true,
    // A field a DTO does not have is refused rather than read past, or what it said would be lost without a word. Said here for
    // every DTO at once, so a new one cannot forget it.
    UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
    // The reader's own 64 is fewer than the longest chain of else ifs a program may hold, two levels to a choice: one
    // program the player was allowed to write would have made the whole campaign impossible to save.
    MaxDepth = 256)]
[JsonSerializable(typeof(SaveEnvelope))]
internal sealed partial class SaveJsonContext : JsonSerializerContext;

/// <summary>Why a save could not be loaded. Collected, so one load reports every problem it found.</summary>
public sealed record SaveError(string Path, string Message)
{
    public override string ToString() => Path.Length == 0 ? Message : $"{Path}: {Message}";
}

/// <summary>
/// Reports what is wrong and the path it is at in one call, which is what every check of a save ends in. The list is still the one
/// place a load's errors go to, in the order they are found.
/// </summary>
internal static class SaveErrors
{
    public static void Add(this List<SaveError> errors, string path, string message) => errors.Add(new SaveError(path, message));
}

/// <summary>What a load produced. A partially rebuilt world is worse than none.</summary>
public sealed record SaveLoadResult(WorldState? State, IReadOnlyList<SaveError> Errors)
{
    public bool Succeeded => Errors.Count == 0 && State is not null;

    public static SaveLoadResult Failed(params SaveError[] errors) => new(null, errors);

    public static SaveLoadResult Failed(IReadOnlyList<SaveError> errors) => new(null, errors);
}

/// <summary>
/// Writes a world to text and reads one back.
/// <para>
/// The contract is that <b>(catalog, state) is sufficient</b>: an engine rebuilt from a loaded
/// state and the catalog it names behaves identically to the one that saved it. Anything that
/// breaks that is a missing field here, and the determinism test is what finds it.
/// </para>
/// <para>
/// Nothing the catalog can answer is written. A save carries ids and the deltas a campaign made,
/// so retitling a machine or rebalancing its run reaches a game already in progress. The
/// content-drift check is the other half of that bargain: a save naming an id the catalog no longer
/// has fails, listing every one, rather than quietly loading a vessel with a hole in it.
/// </para>
/// </summary>
public static partial class WorldSave
{
    /// <summary>
    /// The format's version. Version 22 is the one in which a vessel finds words and tactics in the drones it beats
    /// (<c>docs/superpowers/specs/2026-12-29-fighter-programs-worth-writing-design.md</c>, Decision 20) and a save holds what it has found: a version 21 world may have a
    /// bot on a program that says what nobody found. Version 21 was the one in which the computer scans for a site
    /// (<c>docs/superpowers/specs/2026-12-29-computer-scans-for-sites-design.md</c>, Decision 12) and a save holds the scan under way and the last
    /// location found: a version 20 world has a site open that nobody found. Version 20 was the one in which the vessel's computer has a limited number of micro-cores
    /// (<c>docs/superpowers/specs/2026-12-28-central-computing-micro-cores-design.md</c>, Decision 10): a version 19 world names no computer, so nothing in it
    /// would be counted and its power would be short of what the computer now draws. Version 19 was the one in which a trip leaves something behind (drone swarm spec, Decision 18): a fitting may be
    /// broken, a mission <c>Lost</c>, and a mission keeps what its bots were called. A version 18 world may have a fight under way whose
    /// crew was to come home whole. Version 18 was the one in which a job is counted in lots and its run in ticks (batch size spec,
    /// Decision 11): how much a version 17 run was making is in no field of it. Version 17 was the one in which a bot has a frame and fittings, and a mission keeps what its bots
    /// carried (bot equipment spec, Decision 13): what a version 16 bot was fitted with could only be made up.
    /// Version 16 was the one in which every bot is somebody (bots are individuals spec, Decision 1):
    /// a version 15 world has bots by the quantity and trips that name nobody, and which of them flew could only be made up.
    /// Version 15 was the one in which a facility keeps the tasks its program made (tasks book their
    /// material spec, Decision 9), where a version 14 world wrote the one job a room waited to load for, and an order has one
    /// job. Version 14 dropped state nothing used (#108): a version 13 world also wrote a compute budget,
    /// reservations, robots, a mission's robot group, and each facility's efficiency, integrity and installed programs, all
    /// of them empty or at rest. Version 13 was the one in which a rock field is grown from a seed its mission saves (seeded rock
    /// field spec): a version 12 trip was flown among eight fixed rocks and names no seed, and its field could only be made
    /// up. Version 12 was the one in which a program is named rules run in order, with <c>exit</c>
    /// (named rules spec): a version 11 program's rules have kinds (<c>"rule": "job"</c>), which no rule has now, and it is
    /// refused rather than translated. Version 11 was the one in which a bot's target is a kind and the stages that pick one
    /// (target picker spec): a version 10 crew or player program says <c>nearest rock with locks</c>, which no step
    /// reads now, and is refused rather than translated. Version 10 added each mission's crew and bays. Version 9 is the world in which every facility runs rules (facility programs spec): the
    /// player's programs, a room's waiting job, and no batch size of the room's own. Version 8 was the one in which
    /// reactors run on need: a reactor's batch may be for a job no order owns. Version 7 carried the room programs: the orders and
    /// their rank, each room's program, batch size, batch and scrap waiting, and what each kernel haul is
    /// for. <b>Every older save is refused, and nothing upgrades one</b> (the owner, 2026-12-16 and
    /// 2026-12-18): a version 7 world's orders carry reactor jobs, which would be made as stock beside what
    /// the reactors now make for the same orders, while no released build wrote a player save and the
    /// demo's checkpoints are re-recorded by a tool. A newer save is refused too.
    /// </summary>
    public const int CurrentVersion = 22;

    public static string Write(ContentCatalog catalog, WorldState state) =>
        JsonSerializer.Serialize(
            new SaveEnvelope
            {
                SaveVersion = CurrentVersion,
                ContentVersion = catalog.ContentVersion,
                SavedAtTick = state.Clock.Tick,
                State = Capture(state),
            },
            SaveJsonContext.Default.SaveEnvelope);

    private static SaveError OlderVersion(long version) => new(
        "saveVersion",
        $"This save is version {version}. This build plays by new production rules and reads version {CurrentVersion} only.");

    /// <summary>The top-level <c>saveVersion</c> of a save, or null when the text is no object with a whole-number one.</summary>
    private static long? PeekVersion(string json)
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            return document.RootElement.ValueKind == JsonValueKind.Object
                && document.RootElement.TryGetProperty("saveVersion", out var version)
                && version.ValueKind == JsonValueKind.Number && version.TryGetInt64(out var number)
                    ? number
                    : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>Each entry of a list with the path it is at.</summary>
    internal static IEnumerable<(T Entry, string At)> Entries<T>(IReadOnlyList<T> all, string path)
    {
        for (var i = 0; i < all.Count; i++)
        {
            yield return (all[i], $"{path}[{i}]");
        }
    }

    /// <summary>
    /// Reads a world back. The scenario is looked up by the id the save pins rather than restored
    /// from it, which is what lets an edited layout reach an existing campaign.
    /// </summary>
    public static SaveLoadResult Read(
        string json, ContentCatalog catalog, IReadOnlyList<Scenario> scenarios)
    {
        SaveEnvelope? envelope;
        try
        {
            envelope = JsonSerializer.Deserialize(json, SaveJsonContext.Default.SaveEnvelope);
        }
        catch (JsonException failure)
        {
            // An older save carries fields this build has dropped (a version 10 program's locks filter), and is told its
            // version, which is the reason, and not the serializer's words about one of them.
            return SaveLoadResult.Failed(PeekVersion(json) is { } peeked && peeked < CurrentVersion
                ? OlderVersion(peeked)
                : new SaveError(failure.Path ?? string.Empty, failure.Message));
        }

        if (envelope?.SaveVersion is { } older && older < CurrentVersion)
        {
            // Refused, never upgraded (the owner, 2026-12-16): an older world runs by rules this
            // build no longer has, and a vessel loaded half in each would be one nobody can read.
            return SaveLoadResult.Failed(OlderVersion(older));
        }

        if (envelope?.State is not { } dto)
        {
            return SaveLoadResult.Failed(new SaveError("state", "is required; without it the save carries no world."));
        }

        if (envelope.SaveVersion is not { } version)
        {
            return SaveLoadResult.Failed(new SaveError("saveVersion", "is required."));
        }

        if (version > CurrentVersion)
        {
            // Refused rather than attempted. A newer file was written by a build that knew things
            // this one does not, and a best-effort read of it would silently drop them.
            return SaveLoadResult.Failed(new SaveError(
                "saveVersion",
                $"this save is version {version} and this build reads up to {CurrentVersion}. " +
                "It was written by a newer version of the game."));
        }

        var errors = new List<SaveError>();
        var read = new SaveFields(errors);

        // Nothing reads the tick a save was written at, which is exactly why its absence would
        // otherwise go unnoticed: the file says when it is from, or it is not a whole save.
        read.Value(envelope.SavedAtTick, "savedAtTick");
        if (read.Branch(envelope.ContentVersion, "contentVersion") is { } content && content != catalog.ContentVersion)
        {
            // Reported, not absorbed. Drift may be harmless and may not, and the loader is not the
            // place that gets to decide — what it can do is say exactly what changed underneath.
            errors.Add(
                "contentVersion",
                $"this save was made against content '{content}' and the catalog loaded is '{catalog.ContentVersion}'.");
        }

        var scenario = scenarios.FirstOrDefault(s => s.Id == dto.ScenarioId);
        if (scenario is null)
        {
            errors.Add("scenarioId", $"no scenario '{dto.ScenarioId}' in the content loaded.");
        }

        var state = Restore(dto, read);
        if (state is null || scenario is null || errors.Count > 0)
        {
            return SaveLoadResult.Failed(errors);
        }

        CheckDrift(state, catalog, errors);
        CheckLayout(state, scenario, errors);
        CheckSpaces(state, errors);
        if (errors.Count == 0)
        {
            CheckAcceptance(state, catalog, errors);
        }

        return errors.Count > 0 ? SaveLoadResult.Failed(errors) : new SaveLoadResult(state, errors);
    }
}
