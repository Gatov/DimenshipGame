namespace Dimenship.ShellModel.Missions;

/// <summary>
/// Every word a replay's lanes and marks show (trip simulation spec, Decisions 13 to 15), in one place, as
/// <c>SimulationWords</c> holds a simulation's. A view that wrote its own would be where the legend and a span's
/// tooltip came to name one thing two ways.
/// </summary>
public static class ReplayWords
{
    public const string Flying = "FLYING";
    public const string Cutting = "CUTTING";
    public const string Unloading = "UNLOADING";
    public const string Waiting = "WAITING";
    public const string Holding = "HOLDING CARGO";
    public const string Idle = "IDLE";
    public const string Fighting = "FIGHTING";
    public const string Loading = "LOADING SCRAP";
    public const string Down = "DOWN";
    public const string Patrolling = "PATROLLING";
    public const string Retreating = "RETREATING";

    /// <summary>The preparation and the flights out and home, drawn once across every lane.</summary>
    public const string Transit = "IN TRANSIT";

    /// <summary>What a mark on a lane is, for the legend. Its tooltip is the line itself.</summary>
    public const string Mark = "A LINE OF THE REPORT";

    /// <summary>The chip of a replay whose trip took another length than it plays (<see cref="MissionReplay.UnderNewerRules"/>).</summary>
    public const string NewerRules = "REPLAYED UNDER NEWER RULES";

    /// <summary>That chip's tooltip.</summary>
    public const string NewerRulesTip = "The rules have changed since this trip flew. This is the trip as they fly it today.";

    /// <summary>What stands in the place of a report's lines that did not fit, which are never fewer than two.</summary>
    public static string MoreLines(int count) => $"{count} MORE LINES";

    /// <summary>What a drone is called, by its number from 1, as the report calls it: <c>DRONE 3</c>.</summary>
    public static string Drone(int number) => $"DRONE {number}";

    /// <summary>A kind of span, for the legend.</summary>
    public static string Of(LaneKind kind) => kind switch
    {
        LaneKind.Flying => Flying,
        LaneKind.Cutting => Cutting,
        LaneKind.Unloading => Unloading,
        LaneKind.Waiting => Waiting,
        LaneKind.Holding => Holding,
        LaneKind.Idle => Idle,
        LaneKind.Fighting => Fighting,
        LaneKind.Loading => Loading,
        LaneKind.Down => Down,
        LaneKind.Patrolling => Patrolling,
        LaneKind.Retreating => Retreating,
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "A kind of span with no word."),
    };

    /// <summary>A kind of span with whom it is about: <c>FIGHTING DRONE 2</c>, <c>RETREATING FROM DRONE 2</c>, or the kind alone for nobody.</summary>
    public static string Of(LaneKind kind, string? whom) =>
        whom is null ? Of(kind) : kind == LaneKind.Retreating ? $"{Retreating} FROM {whom}" : $"{Of(kind)} {whom}";

    /// <summary>A span's tooltip: its kind and its length in the report's own unit, <c>WAITING 12 S</c>, and of a fight who with, <c>FIGHTING DRONE 2 · 12 S</c>, whose dot keeps the two numbers apart.</summary>
    public static string Span(LaneKind kind, long ticks, string? whom = null) => $"{Of(kind, whom)}{(whom is null ? "" : " ·")} {ticks} S";
}
