using Dimenship.Core.Content;
using Dimenship.Core.Tests.Content;
using NUnit.Framework;

namespace Dimenship.Replay.Tests;

/// <summary>
/// The harness as these tests use it, each by a <c>using static</c>: a script read against the shipped content, which must parse, and played. The
/// content is the kernel suite's (<see cref="Shipped"/>), loaded once however many classes ask for it.
/// </summary>
internal static class Harness
{
    public static ContentCatalog Catalog => Shipped.Catalog;

    /// <summary>A script as the harness reads it, its errors and all.</summary>
    public static ScriptLoadResult Parse(string json) => ReplayScript.Parse(json, Catalog, Shipped.Scenarios);

    public static ReplayScript Script(string json)
    {
        var result = Parse(json);
        Assert.That(result.Errors, Is.Empty, "the fixture script does not parse");
        return result.Script!;
    }

    /// <summary>A script the harness ships, by its path from <c>scripts/</c> on.</summary>
    public static ReplayScript ShippedScript(string file) => Script(Text(file));

    /// <summary>The same as it is written.</summary>
    public static string Text(string file) => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "scripts", file));

    public static ReplayResult Run(ReplayScript script, IController? controller = null) => Replay.Run(Catalog, script, controller);
}
