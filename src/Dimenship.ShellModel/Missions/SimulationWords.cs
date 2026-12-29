using Dimenship.Core.Content;
using Dimenship.Core.Presentation;
using Dimenship.ShellModel.Computing;

namespace Dimenship.ShellModel.Missions;

/// <summary>
/// Every word a simulation is told apart by (trip simulation spec, Decisions 7 to 11), in one place: the setup, the
/// replay, the report and the doors that open them all read these, so no screen can call a simulation a launch or a
/// virtual bot a bot by wording it itself. A simulation changes nothing in the world, and a player who took one for a
/// trip would wait for cargo that never lands.
/// <para>
/// <b>The bot a simulation flies is a virtual bot, in every word the player reads</b> (the owner's choice of
/// 2026-12-27, <c>docs/art/trip-simulation/notes.md</c>): <see cref="Virtual"/> on a chip beside its name, and after
/// its name where no chip can stand. "Copy" is left to the one sentence that says "virtual" before it, since two words
/// for one thing read as two things.
/// </para>
/// </summary>
public static class SimulationWords
{
    /// <summary>The setup's confirming command, where a launch has <c>CONFIRM LAUNCH</c>.</summary>
    public const string Run = "RUN SIMULATION";

    /// <summary>The sentence the setup carries in place of what a launch says will leave the hangar.</summary>
    public const string NothingIsSent = "Nothing is sent. Virtual copies of your bots fly a field a past trip found.";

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

    /// <summary>The computer's command while a simulation is open, wherever its trip is on screen.</summary>
    public const string Close = "CLOSE SIMULATION";

    /// <summary>The service's state while one is open.</summary>
    public const string Running = "RUNNING";

    /// <summary>
    /// What a trip's line in the log says in place of <see cref="Simulate"/> while the computer has no room for one. It gives no figures:
    /// they change every few ticks, and a log whose text is set again scrolls to its end and drops the link under the pointer.
    /// </summary>
    public const string Busy = "SIMULATE · COMPUTER BUSY";

    /// <summary>What a player can do to free some micro-cores, wherever something lacks them.</summary>
    public const string HoldAnOrder = "HOLD AN ORDER TO FREE SOME.";

    /// <summary>
    /// Why the buttons are off while the computer has no room for a simulation, with what would make some:
    /// <c>NEEDS 8 MICRO-CORES, 3.1 FREE. HOLD AN ORDER TO FREE SOME.</c>
    /// </summary>
    public static ServiceHold NoCoresFree(long needs, long free) => new(
        $"NEEDS {CoreText.Figure(needs)}, {CoreText.Reading(free)} FREE",
        $"NEEDS {CoreText.Figure(needs)} MICRO-CORES, {CoreText.Reading(free)} FREE. {HoldAnOrder}");

    /// <summary>The sentence under the setup's title, where a launch reads <c>Send the craft to the Shallow Rift</c>.</summary>
    public const string Headline = "Try a crew on a field you have seen";

    /// <summary>The caption over the setup's list of bots, where a launch reads <c>IN HANGAR</c>: they are listed wherever they are.</summary>
    public const string YourBots = "YOUR BOTS";

    /// <summary>The chip beside a bot's name wherever a simulation names one: in a bay, a picker's row and the list of bots.</summary>
    public const string Virtual = "VIRTUAL";

    /// <summary>An empty bay that a bot could fill, where a launch reads <c>ADD A BOT</c>.</summary>
    public const string AddAVirtualBot = "ADD A VIRTUAL BOT";

    /// <summary>The setup's reading while no bay holds a bot: there is no trip to show yet.</summary>
    public const string NoBotAboard = "NO BOT ABOARD · FILL A BAY TO RUN";

    /// <summary>A bay's picker with nobody to list, and the list itself when the vessel has no bot for the work.</summary>
    public const string NoBotLeft = "NO BOT LEFT";

    /// <summary>Why a picker is empty while every bot for the work sits in a bay: a virtual bot is one of the player's, one each.</summary>
    public const string OneBotOneBay = "ONE BOT FILLS ONE BAY";

    /// <summary>The list of bots when the vessel has none for the field's work.</summary>
    public const string NoBotForTheField = "NO BOT FOR THIS FIELD";

    /// <summary>The caption over the setup's exact trip length, where a launch reads <c>TYPICAL TRIP</c>.</summary>
    public const string ThisField = "THIS FIELD";

    /// <summary>A program picker's note on the program the bay's virtual bot flies, when the real bot keeps another.</summary>
    public const string VirtualBotFlies = "THE VIRTUAL BOT FLIES THIS";

    /// <summary>The setup's title, <c>SIMULATION · SHALLOW RIFT</c>, where a launch names its pad.</summary>
    public static string Title(string site) => $"{Mark} · {site.ToUpperInvariant()}";

    /// <summary>
    /// A bot's virtual copy by name in running text, <c>HM-K8 (VIRTUAL)</c>, where no chip can stand: a report's line, a
    /// scene's reading. Nothing in a simulation is named as the bot itself.
    /// </summary>
    public static string Copy(string name) => $"{name} ({Virtual})";

    /// <summary>How many fly: <c>1 VIRTUAL BOT</c>, <c>2 VIRTUAL BOTS</c>.</summary>
    public static string Crew(int bots) => bots == 1 ? "1 VIRTUAL BOT" : $"{bots} VIRTUAL BOTS";

    /// <summary>The trip as flown, beside the simulation's own length: <c>AS FLOWN 3:37</c>.</summary>
    public static string AsFlown(long flown) => $"AS FLOWN {TripClock.Text(flown)}";

    /// <summary>
    /// The setup's line over the trip bar (Decision 8): who flies, how long they work, and what lands beside what the
    /// flown trip landed. <c>2 VIRTUAL BOTS · 1:39 AMONG THE ROCKS · LANDS 8,000 KG · AS FLOWN 8,000 KG</c>.
    /// </summary>
    public static string Line(int bots, long work, long landed, long flownLanded) =>
        $"{Crew(bots)} · {TripClock.Text(work)} AMONG THE ROCKS · LANDS {ItemQuantity.Digits(landed)} KG · AS FLOWN {ItemQuantity.Digits(flownLanded)} KG";

    /// <summary>The caption over the setup's list of fields: <c>FIELD · 2 PAST TRIPS</c>.</summary>
    public static string Fields(int trips) => trips == 1 ? "FIELD · 1 PAST TRIP" : $"FIELD · {trips} PAST TRIPS";

    /// <summary>A site's second detail line, where a launch gives the range a field may have: <c>9 ROCKS, AS FOUND</c>.</summary>
    public static string RocksAsFound(int rocks) => rocks == 1 ? "1 ROCK, AS FOUND" : $"{rocks} ROCKS, AS FOUND";

    /// <summary>The site's name over its drawing, which says whose field it is: <c>SHALLOW RIFT · THE FIELD OF T+04:31:02</c>.</summary>
    public static string FieldOf(string site, string launched) => $"{site.ToUpperInvariant()} · THE FIELD OF {launched}";

    /// <summary>Whose craft the bays are, in the craft's caption: <c>AS PAD 1 FLEW IT</c>.</summary>
    public static string FlewIt(string pad) => $"AS {pad} FLEW IT";

    /// <summary>A bay's second picker, which gives the real bot nothing: <c>BAY 2 · CHOOSE A PROGRAM FOR THE VIRTUAL BOT</c>.</summary>
    public static string ProgramPickerTitle(int bay) => $"BAY {bay} · CHOOSE A PROGRAM FOR THE VIRTUAL BOT";

    /// <summary>A program picker's note on the program the real bot keeps: <c>HM-K8 KEEPS THIS</c>.</summary>
    public static string Keeps(string bot) => $"{bot} KEEPS THIS";

    /// <summary>
    /// The setup's reading, exact where a launch's is a range: this field is known, so its trip's length is.
    /// <c>THIS FIELD 2:29 · AS FLOWN 3:37</c>, both launch to landing in ticks.
    /// </summary>
    public static string Readout(long simulated, long flown) =>
        $"{ThisField} {TripClock.Text(simulated)} · {AsFlown(flown)}";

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
