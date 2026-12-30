using System.Text.Encodings.Web;
using System.Text.Json;
using Dimenship.Core.Content.Json;
using Dimenship.Core.Programs;
using Dimenship.Core.State.Save;

namespace Dimenship.Core.Tests.Programs;

/// <summary>
/// A program's rules as text and back, the way a save has them. The options are the save's own and not a copy of them, or a test could go on
/// passing while a save writes a program in another way. Only the layout differs: all on one line, with <c>&lt;</c> as it is typed.
/// </summary>
internal static class SavedRules
{
    private static readonly JsonSerializerOptions Options = new(SaveJsonContext.Default.Options)
    {
        WriteIndented = false,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    public static string Write(IReadOnlyList<ProgramRule> rules) => JsonSerializer.Serialize(ProgramJson.Write(rules), Options);

    /// <summary>The rules, or null when any was <paramref name="refused"/>, each at its path.</summary>
    public static IReadOnlyList<ProgramRule>? Read(string json, out List<string> refused)
    {
        var paths = new List<string>();
        var rules = ProgramJson.Read(JsonSerializer.Deserialize<IReadOnlyList<RuleDto>>(json, Options), (path, _) => paths.Add(path));
        refused = paths;
        return rules;
    }
}
