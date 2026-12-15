using Dimenship.Core.Programs;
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
/// director's memory and the Programs screen are shell state, and a save version bumped for them
/// would have the kernel carrying words about a demo. And the publisher demo's design (D9) says a
/// checkpoint is an ordinary save, which a field of shell state in the save would stop being.
/// <para>
/// It follows the save's register rather than the settings file's. Every DTO field is nullable and
/// unknown fields are refused, so a missing field is a reported error and not a zero, and enums are
/// written and read by their exact declared name and checked against <see cref="Enum.GetNames{TEnum}"/>,
/// since a bare parse accepts <c>"42"</c> and would produce a kind no switch has a case for. Errors
/// are collected, each with its path, so a file edited by hand reports everything wrong with it in
/// one read. A newer <c>version</c> is refused before anything else is looked at, because a file
/// from a build that knows more cannot be told apart from a damaged one by reading it with this
/// shape.
/// </para>
/// <para>
/// Some fields are optional values and not optional fields: a rule's <c>when</c>, a condition's or
/// an action's <c>subject</c>, a condition's <c>cargo</c> and a branch's <c>otherwise</c>, plus the
/// director's <c>lastDebrief</c>. Each is written as an explicit
/// <c>null</c> and read back as null, while one that is absent is still an error. A nullable DTO
/// property cannot tell the two apart, so each of those records through its setter that it was
/// stated, which is what lets the format have no silent defaults.
/// </para>
/// </summary>
public static class DemoCheckpointFile
{
    /// <summary>
    /// The only version this build writes or reads. Version 3 is the general mission vocabulary
    /// (subjects, comparisons and numbers where version 2 held waypoints and situation-specific
    /// kinds), so a version-2 file is refused as an older save is, and the checkpoints are
    /// re-recorded rather than converted.
    /// </summary>
    public const int Version = 3;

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
        public ProgramDto? Program { get; set; }
    }

    [JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
    private sealed class DirectorDto
    {
        private long? _lastDebrief;

        public int? Visit { get; set; }
        public int? Index { get; set; }
        public List<TripDto?>? Captured { get; set; }
        public List<long>? Debriefed { get; set; }
        public int? Attempts { get; set; }
        public int? Failures { get; set; }

        public long? LastDebrief
        {
            get => _lastDebrief;
            set { _lastDebrief = value; LastDebriefStated = true; }
        }

        [JsonIgnore] public bool LastDebriefStated { get; private set; }

        private long? _leadSubmittedAt;

        public long? LeadSubmittedAt
        {
            get => _leadSubmittedAt;
            set { _leadSubmittedAt = value; LeadSubmittedAtStated = true; }
        }

        [JsonIgnore] public bool LeadSubmittedAtStated { get; private set; }
    }

    [JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
    private sealed class TripDto
    {
        public long? Mission { get; set; }
        public ProgramDto? Program { get; set; }
    }

    [JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
    private sealed class ProgramDto
    {
        public List<RuleDto?>? Rules { get; set; }
    }

    [JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
    private sealed class RuleDto
    {
        private ConditionDto? _when;

        public ConditionDto? When
        {
            get => _when;
            set { _when = value; WhenStated = true; }
        }

        public List<StatementDto?>? Then { get; set; }
        public int? Priority { get; set; }

        [JsonIgnore] public bool WhenStated { get; private set; }
    }

    [JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
    private sealed class ConditionDto
    {
        private SubjectDto? _subject;
        private string? _cargo;

        public string? Kind { get; set; }

        public SubjectDto? Subject
        {
            get => _subject;
            set { _subject = value; SubjectStated = true; }
        }

        public string? Comparison { get; set; }
        public int? Value { get; set; }

        public string? Cargo
        {
            get => _cargo;
            set { _cargo = value; CargoStated = true; }
        }

        [JsonIgnore] public bool SubjectStated { get; private set; }
        [JsonIgnore] public bool CargoStated { get; private set; }
    }

    [JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
    private sealed class SubjectDto
    {
        public string? Selector { get; set; }
        public string? Class { get; set; }
    }

    [JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
    private sealed class StatementDto
    {
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public ActionDto? Action { get; set; }

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public BranchDto? Branch { get; set; }
    }

    [JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
    private sealed class ActionDto
    {
        private SubjectDto? _subject;

        public string? Kind { get; set; }

        public SubjectDto? Subject
        {
            get => _subject;
            set { _subject = value; SubjectStated = true; }
        }

        [JsonIgnore] public bool SubjectStated { get; private set; }
    }

    [JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
    private sealed class BranchDto
    {
        private List<StatementDto?>? _otherwise;

        public List<ArmDto?>? Arms { get; set; }

        public List<StatementDto?>? Otherwise
        {
            get => _otherwise;
            set { _otherwise = value; OtherwiseStated = true; }
        }

        [JsonIgnore] public bool OtherwiseStated { get; private set; }
    }

    [JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
    private sealed class ArmDto
    {
        public ConditionDto? When { get; set; }
        public List<StatementDto?>? Then { get; set; }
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
                Visit = checkpoint.Director.Visit,
                Index = checkpoint.Director.Index,
                Captured = checkpoint.Director.Captured
                    .Select(t => (TripDto?)new TripDto { Mission = t.Mission, Program = ToDto(t.Program) })
                    .ToList(),
                Debriefed = checkpoint.Director.Debriefed.ToList(),
                Attempts = checkpoint.Director.Attempts,
                Failures = checkpoint.Director.Failures,
                LastDebrief = checkpoint.Director.LastDebrief,
                LeadSubmittedAt = checkpoint.Director.LeadSubmittedAt,
            },
            Program = ToDto(checkpoint.Program),
        };

        return JsonSerializer.Serialize(dto, Options).Replace("\r\n", "\n") + "\n";
    }

    private static ProgramDto ToDto(MissionProgram program) =>
        new() { Rules = program.Rules.Select(rule => (RuleDto?)ToDto(rule)).ToList() };

    private static RuleDto ToDto(MissionRule rule) =>
        new() { When = rule.When is null ? null : ToDto(rule.When), Then = ToDto(rule.Then), Priority = rule.Priority };

    private static ConditionDto ToDto(MissionCondition condition) => new()
    {
        Kind = condition.Kind.ToString(),
        Subject = ToDto(condition.Subject),
        Comparison = condition.Comparison.ToString(),
        Value = condition.Value,
        Cargo = condition.Cargo,
    };

    private static SubjectDto? ToDto(MissionSubject? subject) => subject is null
        ? null
        : new SubjectDto { Selector = subject.Selector.ToString(), Class = subject.Class.ToString() };

    private static List<StatementDto?> ToDto(IReadOnlyList<MissionStatement> statements) =>
        statements.Select(statement => (StatementDto?)ToDto(statement)).ToList();

    private static StatementDto ToDto(MissionStatement statement) => statement switch
    {
        MissionAction action => new StatementDto
        {
            Action = new ActionDto { Kind = action.Kind.ToString(), Subject = ToDto(action.Subject) },
        },
        MissionBranch branch => new StatementDto
        {
            Branch = new BranchDto
            {
                Arms = branch.Arms
                    .Select(arm => (ArmDto?)new ArmDto { When = ToDto(arm.When), Then = ToDto(arm.Then) })
                    .ToList(),
                Otherwise = branch.Otherwise is null ? null : ToDto(branch.Otherwise),
            },
        },
        _ => throw new ArgumentException($"{statement.GetType().Name} is not a statement a checkpoint can hold"),
    };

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

        var reader = new Mapper();
        var beat = reader.Required(dto.Beat, "beat");
        // Only presence is left to check: VersionRefusal has already refused any other number.
        reader.Required(dto.Version, "version");

        var director = reader.Director(dto.Director, "director");
        var program = reader.Program(dto.Program, "program");

        return reader.Errors.Count == 0
            ? new DemoCheckpointRead(new DemoCheckpoint(beat!, director, program), Array.Empty<string>())
            : new DemoCheckpointRead(null, reader.Errors);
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

    /// <summary>
    /// Maps the DTOs to records, collecting an error for each missing field and unknown name. It
    /// returns a placeholder where a value is missing so the walk can go on and find the next
    /// problem; the placeholder never escapes, because <see cref="Read"/> discards the result when
    /// any error was collected.
    /// </summary>
    private sealed class Mapper
    {
        public List<string> Errors { get; } = new();

        public void Error(string message) => Errors.Add(message);

        private void Missing(string path) => Errors.Add($"{path} is missing");

        public T? Required<T>(T? value, string path) where T : struct
        {
            if (value is null)
            {
                Missing(path);
            }

            return value;
        }

        public string? Required(string? value, string path)
        {
            if (value is null)
            {
                Missing(path);
            }

            return value;
        }

        public DirectorMemory Director(DirectorDto? dto, string path)
        {
            if (dto is null)
            {
                Missing(path);
                return new DirectorMemory(0, 0, Array.Empty<CapturedTrip>(), Array.Empty<long>(), 0, 0, null);
            }

            var visit = Required(dto.Visit, $"{path}.visit");
            var index = Required(dto.Index, $"{path}.index");
            var captured = Items(dto.Captured, $"{path}.captured", Trip);
            var debriefed = dto.Debriefed;
            if (debriefed is null)
            {
                Missing($"{path}.debriefed");
            }

            var attempts = Required(dto.Attempts, $"{path}.attempts");
            var failures = Required(dto.Failures, $"{path}.failures");
            if (!dto.LastDebriefStated)
            {
                Missing($"{path}.lastDebrief");
            }

            if (!dto.LeadSubmittedAtStated)
            {
                Missing($"{path}.leadSubmittedAt");
            }

            return new DirectorMemory(
                visit ?? 0,
                index ?? 0,
                captured,
                (IReadOnlyList<long>?)debriefed ?? Array.Empty<long>(),
                attempts ?? 0,
                failures ?? 0,
                dto.LastDebrief,
                dto.LeadSubmittedAt);
        }

        private CapturedTrip Trip(TripDto? dto, string path)
        {
            if (dto is null)
            {
                Missing(path);
                return new CapturedTrip(0, new MissionProgram(Array.Empty<MissionRule>()));
            }

            var mission = Required(dto.Mission, $"{path}.mission");
            return new CapturedTrip(mission ?? 0, Program(dto.Program, $"{path}.program"));
        }

        public MissionProgram Program(ProgramDto? dto, string path)
        {
            if (dto is null)
            {
                Missing(path);
                return new MissionProgram(Array.Empty<MissionRule>());
            }

            return new MissionProgram(Items(dto.Rules, $"{path}.rules", Rule));
        }

        private MissionRule Rule(RuleDto? dto, string path)
        {
            if (dto is null)
            {
                Missing(path);
                return new MissionRule(null, Array.Empty<MissionStatement>());
            }

            if (!dto.WhenStated)
            {
                Missing($"{path}.when");
            }

            var when = dto.When is null ? null : Condition(dto.When, $"{path}.when");
            var then = Items(dto.Then, $"{path}.then", Statement);
            var priority = Required(dto.Priority, $"{path}.priority");
            return new MissionRule(when, then, priority ?? 0);
        }

        private MissionCondition Condition(ConditionDto? dto, string path)
        {
            if (dto is null)
            {
                Missing(path);
                return new MissionCondition(MissionConditionKind.Other);
            }

            var kind = Name<MissionConditionKind>(dto.Kind, $"{path}.kind");
            var subject = Subject(dto.Subject, dto.SubjectStated, $"{path}.subject");
            var comparison = Name<Comparison>(dto.Comparison, $"{path}.comparison");
            var value = Required(dto.Value, $"{path}.value");
            if (!dto.CargoStated)
            {
                Missing($"{path}.cargo");
            }

            return new MissionCondition(kind, subject, comparison, value ?? 0, dto.Cargo);
        }

        /// <summary>A subject that must be stated, as null or as a selector and a class.</summary>
        private MissionSubject? Subject(SubjectDto? dto, bool stated, string path)
        {
            if (!stated)
            {
                Missing(path);
                return null;
            }

            return dto is null
                ? null
                : new MissionSubject(
                    Name<MissionSelector>(dto.Selector, $"{path}.selector"),
                    Name<ContactClass>(dto.Class, $"{path}.class"));
        }

        private MissionStatement Statement(StatementDto? dto, string path)
        {
            if (dto is null)
            {
                Missing(path);
                return new MissionAction(MissionActionKind.Other);
            }

            if (dto.Action is not null && dto.Branch is not null)
            {
                Error($"{path} holds both an action and a branch; a statement is exactly one of them");
            }
            else if (dto.Action is null && dto.Branch is null)
            {
                Error($"{path} holds neither an action nor a branch; a statement is exactly one of them");
            }
            else if (dto.Action is { } action)
            {
                var kind = Name<MissionActionKind>(action.Kind, $"{path}.action.kind");
                return new MissionAction(kind, Subject(action.Subject, action.SubjectStated, $"{path}.action.subject"));
            }
            else if (dto.Branch is { } branch)
            {
                var arms = Items(branch.Arms, $"{path}.branch.arms", Arm);
                if (!branch.OtherwiseStated)
                {
                    Missing($"{path}.branch.otherwise");
                }

                IReadOnlyList<MissionStatement>? otherwise = branch.Otherwise is null
                    ? null
                    : Items(branch.Otherwise, $"{path}.branch.otherwise", Statement);
                return new MissionBranch(arms, otherwise);
            }

            return new MissionAction(MissionActionKind.Other);
        }

        private MissionArm Arm(ArmDto? dto, string path)
        {
            if (dto is null)
            {
                Missing(path);
                return new MissionArm(new MissionCondition(MissionConditionKind.Other), Array.Empty<MissionStatement>());
            }

            return new MissionArm(
                Condition(dto.When, $"{path}.when"),
                Items(dto.Then, $"{path}.then", Statement));
        }

        private IReadOnlyList<TOut> Items<TIn, TOut>(List<TIn?>? list, string path, Func<TIn?, string, TOut> map)
            where TIn : class
        {
            if (list is null)
            {
                Missing(path);
                return Array.Empty<TOut>();
            }

            var items = new List<TOut>(list.Count);
            for (var i = 0; i < list.Count; i++)
            {
                items.Add(map(list[i], $"{path}[{i}]"));
            }

            return items;
        }

        /// <summary>
        /// An enum by its exact declared name. <see cref="Enum.GetNames{TEnum}"/> is the check and
        /// <see cref="Enum.Parse{TEnum}(string)"/> only the conversion after it, because the parse
        /// alone accepts <c>"42"</c> and any casing.
        /// </summary>
        private TEnum Name<TEnum>(string? value, string path) where TEnum : struct, Enum
        {
            if (value is null)
            {
                Missing(path);
                return default;
            }

            if (!Enum.GetNames<TEnum>().Contains(value, StringComparer.Ordinal))
            {
                Error($"{path} names unknown {typeof(TEnum).Name} '{value}'");
                return default;
            }

            return Enum.Parse<TEnum>(value);
        }
    }
}
