using Dimenship.Core.Presentation;

namespace Dimenship.ShellModel.Missions;

/// <summary>
/// Every word a simulation is told apart by (trip simulation spec, Decisions 7 to 11), in one place: the setup, the
/// replay, the report and the doors that open them all read these, so no screen can call a simulation a launch or a
/// copy a bot by wording it itself. A simulation changes nothing in the world, and a player who took one for a trip
/// would wait for cargo that never lands.
/// </summary>
public static class SimulationWords
{
    /// <summary>The setup's confirming command, where a launch has <c>CONFIRM LAUNCH</c>.</summary>
    public const string Run = "RUN SIMULATION";

    /// <summary>The sentence the setup carries in place of what a launch says will leave the hangar.</summary>
    public const string NothingIsSent = "Nothing is sent. Copies of your bots fly a field a past trip found.";

    /// <summary>The feed's source line, where a trip's reads <c>RECONSTRUCTED FROM BOT LOGS</c>.</summary>
    public const string Source = "SIMULATED · NO CRAFT WAS SENT";

    /// <summary>The one word that marks a simulation: in a title, a header and the replay's row of controls.</summary>
    public const string Mark = "SIMULATION";

    /// <summary>Back from a simulation's replay to its setup, with the crew as it was.</summary>
    public const string ChangeCrew = "CHANGE CREW";

    /// <summary>The door: the computer's service button, and a past trip's link.</summary>
    public const string Simulate = "SIMULATE";

    /// <summary>The service's state while no trip has come home from a rock field, and why its button is off.</summary>
    public const string NoFieldYet = "NO FIELD YET";

    /// <inheritdoc cref="NoFieldYet"/>
    public const string NoFieldYetTip = "Fly a trip to a rock field first.";

    /// <summary>The setup's title, <c>SIMULATION · SHALLOW RIFT</c>, where a launch names its pad.</summary>
    public static string Title(string site) => $"{Mark} · {site.ToUpperInvariant()}";

    /// <summary>A copy of a bot by name, <c>HM-K8 (COPY)</c>: nothing in a simulation is named as the bot itself.</summary>
    public static string Copy(string name) => $"{name} (COPY)";

    /// <summary>
    /// The setup's reading, exact where a launch's is a range: this field is known, so its trip's length is.
    /// <c>THIS FIELD 2:29 · AS FLOWN 3:37</c>, both launch to landing in ticks.
    /// </summary>
    public static string Readout(long simulated, long flown) =>
        $"THIS FIELD {TripClock.Text(simulated)} · AS FLOWN {TripClock.Text(flown)}";

    /// <summary>
    /// The report's first line: <c>SIMULATED 2:29 · AS FLOWN 3:37 · LANDED 8,000 KG · AS FLOWN 8,000 KG</c>. Both numbers
    /// of each pair and no verdict, as a trip's own comparison passes none (<see cref="MissionMonitorModel.Compared"/>).
    /// </summary>
    public static string Compared(long simulated, long flown, long landed, long flownLanded) =>
        $"SIMULATED {TripClock.Text(simulated)} · AS FLOWN {TripClock.Text(flown)}"
        + $" · LANDED {ItemQuantity.Digits(landed)} KG · AS FLOWN {ItemQuantity.Digits(flownLanded)} KG";

    /// <summary>The one real command a simulation offers: <c>GIVE BIG ROCKS FIRST TO HM-B3</c>.</summary>
    public static string Give(string program, string bot) => $"GIVE {program.ToUpperInvariant()} TO {bot}";

    /// <summary>Why a bot cannot be given a program now: <c>HM-B3 IS AWAY · PAD 1</c>.</summary>
    public static string IsAway(string bot, string place) => $"{bot} IS AWAY · {place}";
}
