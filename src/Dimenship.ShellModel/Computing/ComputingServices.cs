namespace Dimenship.ShellModel.Computing;

/// <summary>
/// One thing Central Computing does for the player, as its card and its panel word it
/// (<c>docs/superpowers/specs/2026-12-26-central-computing-card-design.md</c>, Decision 6).
/// </summary>
/// <param name="Label">The service's name, upper-cased where it is drawn.</param>
/// <param name="Does">One sentence on what a press does, or on why there is nothing to press yet.</param>
/// <param name="Command">The words on its button.</param>
/// <param name="Installed">
/// Whether the button does anything. False is a service the vessel is drawn with before it exists: its button is
/// disabled and says so, since a live button that did nothing would teach the player that buttons here do nothing.
/// </param>
public sealed record ComputingService(string Label, StageIcon Icon, string Does, string Command, bool Installed)
{
    public const string Ready = "READY";

    public const string NotInstalled = "NOT INSTALLED";

    /// <summary>Why a button that is not installed cannot be pressed, for its tooltip.</summary>
    public const string NotInstalledTip = "Not installed yet.";

    /// <summary>The chip beside the service's name.</summary>
    public string State => Installed ? Ready : NotInstalled;

    /// <summary>The service's row on the card: <c>SIMULATION · NOT INSTALLED</c>.</summary>
    public string CardLine => $"{Label.ToUpperInvariant()} · {State}";
}

/// <summary>
/// The one table of what Central Computing offers, read by its card and its panel alike, so the card can never list a
/// service the panel has no button for.
/// <para>
/// It is a table in the shell's model and not content, because a service is a screen and a command of this build: an
/// author who added a row would add a button nothing answers. The change that builds a service marks it installed
/// here and wires its button in the same commit; a test holds that none is installed without that edit.
/// </para>
/// </summary>
public static class ComputingServices
{
    /// <summary>The id the card is selected by. The vessel has one computer, so it names no instance.</summary>
    public const string NodeId = "computing";

    public static readonly StageIcon Icon = new("facility", "computing");

    /// <summary>In the order the card and the panel list them.</summary>
    public static IReadOnlyList<ComputingService> All { get; } = new ComputingService[]
    {
        new(
            "Simulation",
            new StageIcon("status", "active"),
            "Fly a copy of your crew over a field a past trip found. Nothing aboard changes.",
            "SIMULATE",
            Installed: false),
        new(
            "Research",
            new StageIcon("control", "search"),
            "Nothing to research yet.",
            "RESEARCH",
            Installed: false),
    };
}
