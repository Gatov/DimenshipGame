using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Dimenship.ShellModel.Demo;

/// <summary>
/// What reading a checkpoint file produced. <see cref="Checkpoint"/> is null whenever any error was
/// collected: a half-read checkpoint is never handed back, because the caller would restore it.
/// </summary>
public sealed record DemoCheckpointRead(DemoCheckpoint? Checkpoint, IReadOnlyList<string> Errors)
{
    public bool Succeeded => Errors.Count == 0 && Checkpoint is not null;
}

/// <summary>
/// Reads and writes a <see cref="DemoCheckpoint"/> as JSON. It is a file of its own, beside the
/// world's save and not inside it, for two reasons. The kernel's save stays the kernel's: the
/// director's memory is shell state, and a save version bumped for it would have the kernel carrying words about a demo. And the publisher demo's design (D9) says a
/// checkpoint is an ordinary save, which a field of shell state in the save would stop being.
/// <para>
/// It follows the save's register rather than the settings file's. Every DTO field is nullable and
/// unknown fields are refused, so a missing field is a reported error and not a zero. Errors
/// are collected, each with its path, so a file edited by hand reports everything wrong with it in
/// one read. A newer <c>version</c> is refused before anything else is looked at, because a file
/// from a build that knows more cannot be told apart from a damaged one by reading it with this
/// shape.
/// </para>
/// <para>
/// The director's <c>leadSubmittedAt</c> is an optional value and not an optional field: it is
/// written as an explicit <c>null</c> and read back as null, while one that is absent is still an
/// error. A nullable DTO property cannot tell the two apart, so the record notes through its setter
/// that it was stated, which is what lets the format have no silent defaults.
/// </para>
/// </summary>
public static class DemoCheckpointFile
{
    /// <summary>
    /// The only version this build writes or reads. Version 4 dropped the program on screen and every
    /// trip's program, with the debrief that judged them. An older file is refused as an older save is,
    /// and the checkpoints are re-recorded rather than converted.
    /// </summary>
    public const int Version = 4;

    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    // --- The file's shape. Every field is nullable; a missing one is reported, never defaulted. ---

    [JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
    private sealed class FileDto
    {
        public int? Version { get; set; }
        public string? Beat { get; set; }
        public DirectorDto? Director { get; set; }
    }

    [JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
    private sealed class DirectorDto
    {
        public int? Index { get; set; }

        private long? _leadSubmittedAt;

        public long? LeadSubmittedAt
        {
            get => _leadSubmittedAt;
            set { _leadSubmittedAt = value; LeadSubmittedAtStated = true; }
        }

        [JsonIgnore] public bool LeadSubmittedAtStated { get; private set; }
    }

    // --- Writing ---

    /// <summary>
    /// The checkpoint as indented JSON with properties in declaration order and every line ended in
    /// <c>\n</c>, whatever the platform's newline is, so two recordings of one run are byte-identical
    /// and a diff between checkpoints means something.
    /// </summary>
    public static string Write(DemoCheckpoint checkpoint)
    {
        var dto = new FileDto
        {
            Version = Version,
            Beat = checkpoint.BeatId,
            Director = new DirectorDto
            {
                Index = checkpoint.Director.Index,
                LeadSubmittedAt = checkpoint.Director.LeadSubmittedAt,
            },
        };

        return JsonSerializer.Serialize(dto, Options).Replace("\r\n", "\n") + "\n";
    }

    // --- Reading ---

    /// <summary>
    /// Reads a checkpoint, collecting every problem with its path instead of stopping at the first.
    /// A document that is not JSON, or holds a field this shape does not have, is a single error,
    /// because the deserializer stops there; every other problem is found in one pass over what it
    /// did read. The checkpoint is built only when no error was collected.
    /// </summary>
    public static DemoCheckpointRead Read(string json)
    {
        var refused = VersionRefusal(json);
        if (refused is not null)
        {
            return Failed(refused);
        }

        FileDto? dto;
        try
        {
            dto = JsonSerializer.Deserialize<FileDto>(json, Options);
        }
        catch (JsonException e)
        {
            return Failed($"checkpoint file cannot be read at {e.Path ?? "$"}: {e.Message}");
        }

        if (dto is null)
        {
            return Failed("checkpoint file is empty (null)");
        }

        var errors = new List<string>();
        void Require(bool stated, string path)
        {
            if (!stated)
                errors.Add($"{path} is missing");
        }

        // Only presence is left to check of the version: VersionRefusal has refused any other number.
        Require(dto.Version is not null, "version");
        Require(dto.Beat is not null, "beat");
        Require(dto.Director is not null, "director");
        if (dto.Director is { } director)
        {
            Require(director.Index is not null, "director.index");
            Require(director.LeadSubmittedAtStated, "director.leadSubmittedAt");
        }

        return errors.Count == 0
            ? new DemoCheckpointRead(
                new DemoCheckpoint(dto.Beat!, new DirectorMemory(dto.Director!.Index!.Value, dto.Director.LeadSubmittedAt)),
                Array.Empty<string>())
            : new DemoCheckpointRead(null, errors);
    }

    private static DemoCheckpointRead Failed(string error) => new(null, new[] { error });

    /// <summary>
    /// A version other than this build's is refused before the shape is looked at: a newer file may
    /// hold fields this reader would call unknown, and the useful thing to say is that it is newer.
    /// A document that does not parse, or has no readable version, is left to the real read.
    /// </summary>
    private static string? VersionRefusal(string json)
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            if (document.RootElement.ValueKind == JsonValueKind.Object
                && document.RootElement.TryGetProperty("version", out var version)
                && version.ValueKind == JsonValueKind.Number
                && version.TryGetInt32(out var number)
                && number != Version)
            {
                return number > Version
                    ? $"checkpoint file is version {number}, newer than the version {Version} this build reads; refused rather than half-read"
                    : $"checkpoint file is version {number}, which is not a version this build reads (version {Version})";
            }
        }
        catch (JsonException)
        {
        }

        return null;
    }
}
